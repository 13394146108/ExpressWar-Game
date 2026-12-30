using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 把当前场景里手动摆放的地图物体导出成 JsonMapLoader 能读取的网格 JSON。
///
/// 识别规则（编号 ↔ Prefab 映射直接取自场景中的 JsonMapLoader）：
///   1. Prefab 实例：来源 Prefab 与某个映射的 Prefab 一致 → 用该编号；
///   2. 普通物体按名字兜底：jiazi* → 货架，Cube* → 墙，Ground → 地面，BoxOut1/2… → 出货口。
///
/// 占地与朝向按 JsonMapLoader 的规则反推：多格物体写编号 + 99，
/// 旋转由物体 Y 角相对映射 RotationEuler 的差值推断；
/// 地面 / 墙这类单格映射若被拉成大尺寸，按渲染包围盒铺满一片格子。
///
/// 用法：菜单 Tools/ExpressWar/导出当前场景摆放为地图 JSON，
/// 或由 LevelSelectSetup.RunAll 在批处理中调用 ExportScene。
/// </summary>
public static class SceneMapJsonExporter
{
    private const string MenuRoot = "Tools/ExpressWar/";
    public const string DefaultExportPath = "Assets/Scripts/JasonMap/Gamemap02.json";

    public class ExportResult
    {
        public bool Success;
        public string Report;
        public string JsonPath;
        public List<GameObject> MatchedRoots = new List<GameObject>();
    }

    private struct Placement
    {
        public int Id;
        public Vector2Int Anchor;
        public Vector2Int Min;
        public Vector2Int Max;
        public string Label;
    }

    [MenuItem(MenuRoot + "导出当前场景摆放为地图 JSON", false, 20)]
    private static void ExportActiveSceneMenu()
    {
        Scene scene = SceneManager.GetActiveScene();
        string path = EditorUtility.SaveFilePanelInProject(
            "导出地图 JSON", scene.name + "Map", "json",
            "选择地图 JSON 的保存位置", "Assets/Scripts/JasonMap");
        if (string.IsNullOrEmpty(path))
            return;

        ExportResult result = ExportScene(scene, path);
        EditorUtility.DisplayDialog("导出地图 JSON", result.Report, "好");
    }

    /// <summary>批处理入口：打开 SampleScene 并导出到默认路径。</summary>
    public static ExportResult ExportSampleSceneBatch()
    {
        Scene scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        return ExportScene(scene, DefaultExportPath);
    }

    public static ExportResult ExportScene(Scene scene, string exportPath)
    {
        var result = new ExportResult { JsonPath = exportPath };
        var report = new StringBuilder();

        JsonMapLoader loader = FindLoader(scene);
        if (loader == null)
        {
            result.Report = $"场景 {scene.name} 中没有 JsonMapLoader，无法确定编号 ↔ Prefab 映射。";
            Debug.LogError("[SceneExport] " + result.Report);
            return result;
        }

        JsonMapLoader.TilePrefabMapping[] mappings = ReadMappings(loader);
        float cellSize = ReadCellSize(loader);
        if (mappings == null || mappings.Length == 0 || cellSize <= 0f)
        {
            result.Report = "JsonMapLoader 的 Tile Mappings 为空或 Cell Size 无效。";
            Debug.LogError("[SceneExport] " + result.Report);
            return result;
        }

        report.AppendLine($"场景：{scene.name}，格子边长 {F(cellSize)}，映射 {mappings.Length} 条。");

        // ---------- 收集匹配的物体（递归整棵场景树，含隐藏物体与子物体） ----------
        var matched = new List<(GameObject root, JsonMapLoader.TilePrefabMapping mapping)>();
        foreach (GameObject root in scene.GetRootGameObjects())
            ScanRecursive(root.transform, mappings, matched, result.MatchedRoots, report);

        if (matched.Count == 0)
        {
            result.Report = report.ToString() + "\n没有匹配到任何可导出的地图物体。";
            Debug.LogWarning("[SceneExport] " + result.Report);
            return result;
        }

        // ---------- 计算占位 ----------
        var placements = new List<Placement>();
        var groundRects = new List<(RectInt rect, int id, string label)>();

        foreach ((GameObject root, JsonMapLoader.TilePrefabMapping mapping) in matched)
        {
            string label = $"{root.name}（编号 {mapping.Id}）";
            Bounds bounds = EncapsulateBounds(root);

            bool oversizedSingleCell = mapping.Footprint.x <= 1 && mapping.Footprint.y <= 1 &&
                (bounds.size.x > cellSize * 1.5f || bounds.size.z > cellSize * 1.5f);

            if (mapping.Id == 1 || oversizedSingleCell)
            {
                // 大地面 / 拉长成一条的墙：按包围盒铺满一片格子。
                int minC = Mathf.CeilToInt(bounds.min.x / cellSize - 0.5f);
                int maxC = Mathf.FloorToInt(bounds.max.x / cellSize + 0.5f);
                int minR = Mathf.CeilToInt(-bounds.max.z / cellSize - 0.5f);
                int maxR = Mathf.FloorToInt(-bounds.min.z / cellSize + 0.5f);
                if (maxC < minC || maxR < minR)
                {
                    report.AppendLine($"警告：{label} 包围盒不足一格，已跳过。");
                    continue;
                }
                var rect = new RectInt(minC, minR, maxC - minC + 1, maxR - minR + 1);
                groundRects.Add((rect, mapping.Id, label));
                report.AppendLine($"铺片：{label} → 列 {minC}..{maxC}，行 {minR}..{maxR}");
                continue;
            }

            if (TryComputePlacement(root, mapping, cellSize, out Placement placement))
            {
                placement.Label = label;
                placements.Add(placement);
                report.AppendLine(
                    $"物体：{label} → 锚点 ({placement.Anchor.x}, {placement.Anchor.y})，" +
                    $"占位 ({placement.Min.x}, {placement.Min.y})..({placement.Max.x}, {placement.Max.y})");
            }
            else
            {
                report.AppendLine($"警告：{label} 无法计算占位，已跳过。");
            }
        }

        // ---------- 汇总网格范围 ----------
        int gridMinC = int.MaxValue, gridMinR = int.MaxValue;
        int gridMaxC = int.MinValue, gridMaxR = int.MinValue;
        foreach (Placement placement in placements)
        {
            gridMinC = Mathf.Min(gridMinC, placement.Min.x);
            gridMinR = Mathf.Min(gridMinR, placement.Min.y);
            gridMaxC = Mathf.Max(gridMaxC, placement.Max.x);
            gridMaxR = Mathf.Max(gridMaxR, placement.Max.y);
        }
        foreach ((RectInt rect, int _, string _) in groundRects)
        {
            // RectInt.xMax / yMax 是开区间（不含），换算成含端点要减 1。
            gridMinC = Mathf.Min(gridMinC, rect.xMin);
            gridMinR = Mathf.Min(gridMinR, rect.yMin);
            gridMaxC = Mathf.Max(gridMaxC, rect.xMax - 1);
            gridMaxR = Mathf.Max(gridMaxR, rect.yMax - 1);
        }

        if (gridMaxC < gridMinC || gridMaxR < gridMinR)
        {
            result.Report = report.ToString() + "\n没有生成任何格子。";
            Debug.LogError("[SceneExport] " + result.Report);
            return result;
        }

        int columns = gridMaxC - gridMinC + 1;
        int rows = gridMaxR - gridMinR + 1;
        var grid = new int[rows, columns];

        // 先铺地面（编号 1），再铺墙等其它片状物体，避免地面把墙覆盖掉。
        groundRects.Sort((a, b) => (a.id == 1 ? 0 : 1).CompareTo(b.id == 1 ? 0 : 1));
        foreach ((RectInt rect, int id, string label) in groundRects)
        {
            for (int r = rect.yMin; r < rect.yMax; r++)
                for (int c = rect.xMin; c < rect.xMax; c++)
                    grid[r - gridMinR, c - gridMinC] = id;
        }

        // 地面铺底后再放物体；物体之间重叠则跳过后者并警告。
        placements.Sort((a, b) => string.CompareOrdinal(a.Label, b.Label));
        foreach (Placement placement in placements)
        {
            bool conflict = false;
            for (int r = placement.Min.y; r <= placement.Max.y && !conflict; r++)
                for (int c = placement.Min.x; c <= placement.Max.x; c++)
                {
                    int cell = grid[r - gridMinR, c - gridMinC];
                    if (cell != 0 && cell != 1)
                    {
                        conflict = true;
                        break;
                    }
                }

            if (conflict)
            {
                report.AppendLine($"警告：{placement.Label} 与其他物体重叠，已跳过。请调整场景摆放后重新导出。");
                continue;
            }

            for (int r = placement.Min.y; r <= placement.Max.y; r++)
                for (int c = placement.Min.x; c <= placement.Max.x; c++)
                    grid[r - gridMinR, c - gridMinC] =
                        (r == placement.Anchor.y && c == placement.Anchor.x) ? placement.Id : 99;
        }

        // ---------- 写 JSON ----------
        // origin 平移使所有格子坐标非负：世界坐标 = origin + (列*cellSize, 0, -行*cellSize)。
        Vector3 origin = new Vector3(gridMinC * cellSize, 0f, -gridMinR * cellSize);
        var json = new StringBuilder();
        json.AppendLine("{");
        json.AppendLine($"    \"mapName\": \"{scene.name}\",");
        json.AppendLine($"    \"cellSize\": {F(cellSize)},");
        json.AppendLine($"    \"origin\": {{ \"x\": {F(origin.x)}, \"y\": {F(origin.y)}, \"z\": {F(origin.z)} }},");
        json.AppendLine("    \"grid\": [");
        for (int r = 0; r < rows; r++)
        {
            json.Append("        [");
            for (int c = 0; c < columns; c++)
            {
                if (c > 0) json.Append(", ");
                json.Append(grid[r, c].ToString(CultureInfo.InvariantCulture));
            }
            json.Append(r < rows - 1 ? "]," : "]");
            json.AppendLine();
        }
        json.AppendLine("    ]");
        json.AppendLine("}");

        string directory = Path.GetDirectoryName(exportPath);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);
        File.WriteAllText(exportPath, json.ToString());
        AssetDatabase.ImportAsset(exportPath);

        report.AppendLine($"导出完成：{rows} 行 × {columns} 列 → {exportPath}");
        result.Success = true;
        result.Report = report.ToString();
        Debug.Log("[SceneExport] " + result.Report);
        return result;
    }

    // ---------- 辅助 ----------

    /// <summary>
    /// 递归扫描：匹配到的物体整体记录（不再深入其子级，避免把 prefab 内部零件当独立物体）；
    /// 未匹配的 prefab 实例（玩家、箱子、猫等）整棵跳过；UI / 相机 / 灯光跳过。
    /// 不过滤 activeSelf：摆放导出关心位置，隐藏物体也要导出去。
    /// </summary>
    private static void ScanRecursive(Transform node, JsonMapLoader.TilePrefabMapping[] mappings,
        List<(GameObject root, JsonMapLoader.TilePrefabMapping mapping)> matched,
        List<GameObject> matchedObjects, StringBuilder report)
    {
        GameObject go = node.gameObject;
        if (go.GetComponent<Camera>() != null || go.GetComponent<Light>() != null ||
            go.GetComponent<Canvas>() != null || go.GetComponent<JsonMapLoader>() != null)
            return;

        JsonMapLoader.TilePrefabMapping mapping = MatchMapping(go, mappings);
        if (mapping != null)
        {
            matched.Add((go, mapping));
            matchedObjects.Add(go);
            return;
        }

        bool isPrefabInstance = PrefabUtility.GetCorrespondingObjectFromSource(go) != null;
        if (isPrefabInstance)
            return;

        if (node.childCount == 0 && go.GetComponentInChildren<Renderer>(true) != null)
            report.AppendLine($"忽略（未匹配映射）：{go.name}");

        foreach (Transform child in node)
            ScanRecursive(child, mappings, matched, matchedObjects, report);
    }

    private static JsonMapLoader FindLoader(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            JsonMapLoader loader = root.GetComponentInChildren<JsonMapLoader>(true);
            if (loader != null)
                return loader;
        }
        return null;
    }

    private static JsonMapLoader.TilePrefabMapping[] ReadMappings(JsonMapLoader loader)
    {
        FieldInfo field = typeof(JsonMapLoader).GetField("tileMappings",
            BindingFlags.NonPublic | BindingFlags.Instance);
        return field?.GetValue(loader) as JsonMapLoader.TilePrefabMapping[];
    }

    private static float ReadCellSize(JsonMapLoader loader)
    {
        FieldInfo field = typeof(JsonMapLoader).GetField("fallbackCellSize",
            BindingFlags.NonPublic | BindingFlags.Instance);
        return field != null ? (float)field.GetValue(loader) : 1f;
    }

    private static JsonMapLoader.TilePrefabMapping MatchMapping(
        GameObject root, JsonMapLoader.TilePrefabMapping[] mappings)
    {
        var source = PrefabUtility.GetCorrespondingObjectFromSource(root) as GameObject;
        if (source != null)
        {
            foreach (JsonMapLoader.TilePrefabMapping mapping in mappings)
                if (mapping.Prefab == source)
                    return mapping;
        }

        string name = root.name;
        foreach (JsonMapLoader.TilePrefabMapping mapping in mappings)
        {
            string prefabName = mapping.Prefab != null ? mapping.Prefab.name : "";
            if (name.StartsWith("jiazi") && prefabName == "jiazi") return mapping;
            if (name.StartsWith("Cube") && prefabName == "Wall") return mapping;
            if (name == "Ground" && mapping.Id == 1) return mapping;
            if (name.StartsWith("BoxOut") && name != "BoxOutPlane" && prefabName == "OutExit") return mapping;
        }
        return null;
    }

    private static Bounds EncapsulateBounds(GameObject root)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length > 0)
        {
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);
            return bounds;
        }

        // 没有渲染器时（例如纯碰撞体地面）用碰撞体包围盒。
        Collider[] colliders = root.GetComponentsInChildren<Collider>(true);
        if (colliders.Length > 0)
        {
            Bounds bounds = colliders[0].bounds;
            for (int i = 1; i < colliders.Length; i++)
                bounds.Encapsulate(colliders[i].bounds);
            return bounds;
        }

        return new Bounds(root.transform.position, Vector3.zero);
    }

    /// <summary>JsonMapLoader.SpawnTile / PlanGrid 的逆运算：由世界位姿反推锚点与占位。</summary>
    private static bool TryComputePlacement(GameObject root, JsonMapLoader.TilePrefabMapping mapping,
                                            float cellSize, out Placement placement)
    {
        placement = default;
        Vector3 position = root.transform.position - mapping.PositionOffset;

        float yaw = Mathf.DeltaAngle(mapping.RotationEuler.y, root.transform.eulerAngles.y);
        int turns = ((Mathf.RoundToInt(yaw / 90f) % 4) + 4) % 4;

        int dx = Mathf.Max(1, mapping.Footprint.x) - 1;
        int dy = Mathf.Max(1, mapping.Footprint.y) - 1;
        Vector2Int diagonal;
        switch (turns)
        {
            case 1: diagonal = new Vector2Int(-dy, dx); break;
            case 2: diagonal = new Vector2Int(-dx, -dy); break;
            case 3: diagonal = new Vector2Int(dy, -dx); break;
            default: diagonal = new Vector2Int(dx, dy); break;
        }

        var centerCell = new Vector2(position.x / cellSize, -position.z / cellSize);
        Vector2 anchorCell = mapping.CenterOnFootprint
            ? centerCell - (Vector2)diagonal * 0.5f
            : centerCell;
        var anchor = new Vector2Int(Mathf.RoundToInt(anchorCell.x), Mathf.RoundToInt(anchorCell.y));
        Vector2Int opposite = anchor + diagonal;

        placement = new Placement
        {
            Id = mapping.Id,
            Anchor = anchor,
            Min = Vector2Int.Min(anchor, opposite),
            Max = Vector2Int.Max(anchor, opposite)
        };
        return true;
    }

    private static string F(float value)
    {
        return value.ToString("0.####", CultureInfo.InvariantCulture);
    }
}