using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 关卡清单：把「关卡 Id」映射到地图 JSON / 指定场景，并指定选关后的进入方式。
///
/// 进入优先级（每关独立判断）：
///   1. 配置了地图 JSON（TextAsset 或 StreamingAssets 路径）→ 进入 Game Scene Name 游戏场景，
///      由场景里的 JsonMapLoader（Json Source = CurrentLevel）按 Id 读取该 JSON 生成地图；
///   2. 没有 JSON 但拖入了指定场景 → 直接进入该场景；
///   3. 两者都没有 → 进入默认场景（Game Scene Name）。
///
/// 用法：
///   1. 在 Assets/Resources 下右键 Create → ExpressWar → Level Database，命名为 LevelDatabase。
///   2. 填入 Game Scene Name（如 SampleScene，且该场景必须已加入 Build Settings）。
///   3. 添加关卡条目，为每关指定一个地图 JSON 或一个场景（都留空即使用默认场景）。
/// </summary>
[CreateAssetMenu(fileName = "LevelDatabase", menuName = "ExpressWar/Level Database")]
public class LevelDatabase : ScriptableObject
{
    /// <summary>该关卡进入时采用的来源，决定加载哪个场景。</summary>
    public enum LevelStartMode
    {
        /// <summary>优先：按地图 JSON 生成地图（进入 Game Scene Name）。</summary>
        MapJson,
        /// <summary>没有 JSON：直接进入条目里拖入的场景。</summary>
        AssignedScene,
        /// <summary>JSON 和场景都没有：进入默认场景（Game Scene Name）。</summary>
        DefaultScene
    }

    /// <summary>单个关卡：Id 唯一，地图来源三选一（JSON 优先），并绑定该关的摄像头位姿。</summary>
    [Serializable]
    public class LevelEntry
    {
        [Tooltip("关卡唯一编号，从 1 开始。选关按钮按这个 Id 启动关卡。")]
        [Min(1)] public int id = 1;

        [Tooltip("选关界面上显示的关卡名。")]
        public string displayName = "关卡 1";

        [Tooltip("优先级 1：直接引用的地图 JSON。拖入后按 JSON 生成地图；留空则尝试使用指定场景。注意 StreamingAssets 下的文件无法作为 TextAsset 引用。")]
        public TextAsset mapJsonAsset;

        [Tooltip("优先级 1 备用：相对 Assets/StreamingAssets 的路径，如 Maps/WarehouseMap.json。留空表示没有配置 JSON。")]
        public string streamingAssetsMapPath = "";

        [Tooltip("优先级 2：没有配置地图 JSON 时进入的场景名（在 Inspector 里直接拖入 .unity 场景文件即可）。")]
        public string sceneName = "";

        [Header("摄像头")]
        [Tooltip("进入本关时摄像头的世界位置。")]
        public Vector3 cameraPosition = new Vector3(0f, 10f, -10f);

        [Tooltip("进入本关时摄像头的旋转（欧拉角，单位：度）。")]
        public Vector3 cameraRotation = new Vector3(35f, 0f, 0f);

        public bool HasMap => mapJsonAsset != null ||
                              !string.IsNullOrWhiteSpace(streamingAssetsMapPath);

        public bool HasScene => !string.IsNullOrWhiteSpace(sceneName);

        /// <summary>按优先级给出本关的进入方式：JSON → 指定场景 → 默认场景。</summary>
        public LevelStartMode ResolveStartMode()
        {
            if (HasMap)
                return LevelStartMode.MapJson;
            if (HasScene)
                return LevelStartMode.AssignedScene;
            return LevelStartMode.DefaultScene;
        }
    }

    [Tooltip("默认游戏场景名：有地图 JSON 的关卡在这里按 JSON 生成地图；JSON 和指定场景都没有的关卡也进入这里。必须已加入 Build Settings → Scenes In Build。")]
    public string gameSceneName = "SampleScene";

    [Tooltip("关卡列表。Id 不可重复；新增关卡只需在这里加一条。")]
    public List<LevelEntry> levels = new List<LevelEntry>
    {
        new LevelEntry { id = 1, displayName = "关卡 1" }
    };

    /// <summary>按 Id 查关卡，找不到返回 null。</summary>
    public LevelEntry Find(int levelId)
    {
        if (levels == null)
            return null;

        for (int i = 0; i < levels.Count; i++)
        {
            LevelEntry entry = levels[i];
            if (entry != null && entry.id == levelId)
                return entry;
        }

        return null;
    }

    public bool TryFind(int levelId, out LevelEntry entry)
    {
        entry = Find(levelId);
        return entry != null;
    }

    private void OnValidate()
    {
        if (levels == null)
            return;

        var seen = new HashSet<int>();
        for (int i = 0; i < levels.Count; i++)
        {
            LevelEntry entry = levels[i];
            if (entry == null)
                continue;

            if (entry.id < 1)
                entry.id = 1;

            if (!seen.Add(entry.id))
                Debug.LogWarning(
                    $"[LevelDatabase] 关卡 Id {entry.id} 重复（第 {i + 1} 项），选关按钮可能无法正确选关。", this);

            if (string.IsNullOrWhiteSpace(entry.displayName))
                entry.displayName = $"关卡 {entry.id}";
        }
    }
}
