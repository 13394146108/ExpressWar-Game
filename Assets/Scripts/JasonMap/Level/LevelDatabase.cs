using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 关卡清单：把「关卡 Id」映射到一张地图 JSON，并指定选关后进入的游戏场景。
///
/// 所有关卡共用一个游戏场景：选关按钮只负责记录关卡 Id 并加载该场景，
/// 场景里的 JsonMapLoader 把 Json Source 设为 CurrentLevel，即可按 Id 读取对应地图。
///
/// 用法：
///   1. 在 Assets/Resources 下右键 Create → ExpressWar → Level Database，命名为 LevelDatabase。
///   2. 填入 Game Scene Name（如 SampleScene，且该场景必须已加入 Build Settings）。
///   3. 添加关卡条目，为每关指定一个地图 JSON（TextAsset 或 StreamingAssets 路径）。
/// </summary>
[CreateAssetMenu(fileName = "LevelDatabase", menuName = "ExpressWar/Level Database")]
public class LevelDatabase : ScriptableObject
{
    /// <summary>单个关卡：Id 唯一，地图来源二选一（TextAsset 优先），并绑定该关的摄像头位姿。</summary>
    [Serializable]
    public class LevelEntry
    {
        [Tooltip("关卡唯一编号，从 1 开始。选关按钮按这个 Id 启动关卡。")]
        [Min(1)] public int id = 1;

        [Tooltip("选关界面上显示的关卡名。")]
        public string displayName = "关卡 1";

        [Tooltip("优先使用：直接引用的 JSON 文件。注意 StreamingAssets 下的文件无法作为 TextAsset 引用。")]
        public TextAsset mapJsonAsset;

        [Tooltip("备用：相对 Assets/StreamingAssets 的路径，如 Maps/WarehouseMap.json。")]
        public string streamingAssetsMapPath = "Maps/WarehouseMap.json";

        [Header("摄像头")]
        [Tooltip("进入本关时摄像头的世界位置。")]
        public Vector3 cameraPosition = new Vector3(0f, 10f, -10f);

        [Tooltip("进入本关时摄像头的旋转（欧拉角，单位：度）。")]
        public Vector3 cameraRotation = new Vector3(35f, 0f, 0f);

        public bool HasMap => mapJsonAsset != null ||
                              !string.IsNullOrWhiteSpace(streamingAssetsMapPath);
    }

    [Tooltip("选关后加载的游戏场景名，必须已加入 Build Settings → Scenes In Build。")]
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
