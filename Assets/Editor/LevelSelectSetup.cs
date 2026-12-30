using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 一键搭建选关界面（Tools/ExpressWar/一键搭建选关界面）：
///   1. 把 SampleScene 的手动摆放导出为 Gamemap02.json；
///   2. SampleScene 切换为 JSON 驱动：激活 MapLoader，隐藏已导出的手动摆放物体（不删除，可随时恢复）；
///   3. 生成 LevelSelect 选关场景（相机 + 灯光 + LevelSelectController，角色用 Player1，字体用中文 SDF）；
///   4. 把 LevelSelect、SampleScene 加入 Build Settings；
///   5. 按 Resources/LevelMap.json 的节点补全 LevelDatabase 关卡条目。
///
/// 批处理入口：LevelSelectSetup.RunAll（Unity -executeMethod）。
/// </summary>
public static class LevelSelectSetup
{
    private const string MenuRoot = "Tools/ExpressWar/";
    private const string SampleScenePath = "Assets/Scenes/SampleScene.unity";
    private const string LevelSelectScenePath = "Assets/Scenes/LevelSelect.unity";
    private const string PlayerPrefabPath = "Assets/Perfabs/Player1.prefab";
    private const string FontAssetPath = "Assets/AaDeGuLaJian-2 SDF.asset";
    private const string DatabasePath = "Assets/Resources/LevelDatabase.asset";
    private const string LevelMapPath = "Assets/Resources/LevelMap.json";
    private const string Gamemap01Path = "Assets/Scripts/JasonMap/Gamemap01.json";

    [MenuItem(MenuRoot + "一键搭建选关界面（导出JSON+场景+配置）", false, 21)]
    public static void RunAll()
    {
        // 在编辑器里手动执行时，先让用户保存未保存的场景，避免 OpenScene 丢掉改动。
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            Debug.Log("[LevelSelectSetup] 已取消：请先保存或放弃当前场景的修改。");
            return;
        }

        // ---------- 1. 导出场景摆放 ----------
        SceneMapJsonExporter.ExportResult export = SceneMapJsonExporter.ExportSampleSceneBatch();
        if (!export.Success)
        {
            Debug.LogError("[LevelSelectSetup] 场景导出失败，终止搭建。\n" + export.Report);
            return;
        }

        // ---------- 2. SampleScene 切换为 JSON 驱动 ----------
        Scene sampleScene = SceneManager.GetActiveScene();
        JsonMapLoader loader = FindLoader(sampleScene);
        if (loader != null)
        {
            loader.gameObject.SetActive(true);
            foreach (GameObject root in export.MatchedRoots)
            {
                if (root != null)
                    root.SetActive(false);
            }
            EditorSceneManager.MarkSceneDirty(sampleScene);
            EditorSceneManager.SaveScene(sampleScene);
            Debug.Log($"[LevelSelectSetup] SampleScene 已切换为 JSON 驱动：MapLoader 激活，" +
                      $"{export.MatchedRoots.Count} 个手动摆放物体已隐藏（未删除，可在 Hierarchy 重新启用）。");
        }

        // ---------- 3. 生成选关场景 ----------
        Scene selectScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var cameraGo = new GameObject("Main Camera");
        cameraGo.tag = "MainCamera";
        cameraGo.AddComponent<AudioListener>();
        Camera camera = cameraGo.AddComponent<Camera>();
        camera.orthographic = true;
        camera.orthographicSize = 5.5f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.09f, 0.13f, 0.22f);
        camera.nearClipPlane = 0.1f;
        camera.farClipPlane = 100f;
        cameraGo.transform.position = new Vector3(0f, 0f, -10f);

        var lightGo = new GameObject("Directional Light");
        Light light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.1f;
        lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

        var rootGo = new GameObject("LevelSelect");
        var controller = rootGo.AddComponent<LevelSelectController>();
        var serialized = new SerializedObject(controller);
        serialized.FindProperty("playerPrefab").objectReferenceValue =
            AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        serialized.FindProperty("font").objectReferenceValue =
            AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
        serialized.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.SaveScene(selectScene, LevelSelectScenePath);
        Debug.Log($"[LevelSelectSetup] 选关场景已生成：{LevelSelectScenePath}");

        // ---------- 4. Build Settings ----------
        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(LevelSelectScenePath, true),
            new EditorBuildSettingsScene(SampleScenePath, true),
        };

        // ---------- 5. 补全 LevelDatabase ----------
        var database = AssetDatabase.LoadAssetAtPath<LevelDatabase>(DatabasePath);
        var levelMapText = AssetDatabase.LoadAssetAtPath<TextAsset>(LevelMapPath);
        var map01 = AssetDatabase.LoadAssetAtPath<TextAsset>(Gamemap01Path);
        var map02 = AssetDatabase.LoadAssetAtPath<TextAsset>(SceneMapJsonExporter.DefaultExportPath);
        if (database == null || levelMapText == null)
        {
            Debug.LogError("[LevelSelectSetup] 缺少 LevelDatabase.asset 或 LevelMap.json，无法补全关卡条目。");
            return;
        }

        LevelMapData mapData = JsonUtility.FromJson<LevelMapData>(levelMapText.text);
        Vector3 cameraPosition = database.levels.Count > 0
            ? database.levels[0].cameraPosition
            : new Vector3(0f, 20f, -10f);
        Vector3 cameraRotation = database.levels.Count > 0
            ? database.levels[0].cameraRotation
            : new Vector3(35f, 0f, 0f);

        int added = 0;
        int fixedCount = 0;
        foreach (LevelMapData.Node node in mapData.nodes)
        {
            LevelDatabase.LevelEntry existing = database.Find(node.levelId);
            if (existing != null)
            {
                // 关卡 2 固定绑定刚导出的场景地图，避免误绑成 Gamemap01 导致看起来还是第一关。
                if (node.levelId == 2 && existing.mapJsonAsset != map02)
                {
                    existing.mapJsonAsset = map02;
                    existing.streamingAssetsMapPath = "";
                    fixedCount++;
                }
                continue;
            }

            database.levels.Add(new LevelDatabase.LevelEntry
            {
                id = node.levelId,
                displayName = node.name,
                // 关卡 2 使用刚导出的场景地图；其余关卡暂用 Gamemap01 占位，可在 LevelDatabase 里替换。
                mapJsonAsset = node.levelId == 2 ? map02 : map01,
                streamingAssetsMapPath = "",
                cameraPosition = cameraPosition,
                cameraRotation = cameraRotation,
            });
            added++;
        }

        EditorUtility.SetDirty(database);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"[LevelSelectSetup] 完成：LevelDatabase 新增 {added} 个关卡条目，修正 {fixedCount} 个。" +
                  "打开 Assets/Scenes/LevelSelect.unity 进入 Play：\n" +
                  "  WASD / 手柄十字键：沿连线移动到相邻关卡节点；\n" +
                  "  Enter / 手柄 A：进入当前节点的关卡（按 levelId 读取对应 JSON）。");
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
}