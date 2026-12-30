using System;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 关卡会话：跨场景保存「当前选中的关卡」，让选关界面和游戏场景共享同一份状态。
///
/// 本脚本会在进入 Play 时自动创建并常驻（DontDestroyOnLoad），无需手动摆到场景里。
/// 选关按钮调用 StartLevel(id) → 记录 Id 并加载 Game Scene；
/// 游戏场景中的 JsonMapLoader（Json Source = CurrentLevel）读取该 Id 对应的 JSON 生成地图。
/// </summary>
public class LevelManager : MonoBehaviour
{
    /// <summary>关卡库在 Resources 下的名字：Assets/Resources/LevelDatabase.asset。</summary>
    public const string DatabaseResourcePath = "LevelDatabase";

    private static LevelManager instance;
    public static LevelManager Instance => instance;

    [Tooltip("留空时自动加载 Resources/LevelDatabase。")]
    [SerializeField] private LevelDatabase database;

    /// <summary>当前关卡 Id；未选关时为 -1。</summary>
    public int CurrentLevelId { get; private set; } = -1;

    public LevelDatabase Database => database;

    /// <summary>当前关卡条目；未选关或 Id 无效时为 null。</summary>
    public LevelDatabase.LevelEntry CurrentLevel =>
        database != null ? database.Find(CurrentLevelId) : null;

    public bool HasCurrentLevel => CurrentLevel != null;

    // 场景加载后再初始化：这样能检测到开发者手动放进场景的 LevelManager，
    // 又早于 JsonMapLoader.Start()，保证第一帧就能读到当前关卡。
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (instance != null)
            return;

        if (FindFirstObjectByType<LevelManager>() != null)
            return;

        // AddComponent 会立即触发 Awake，instance 与 database 都在那里初始化。
        var holder = new GameObject("LevelManager");
        holder.AddComponent<LevelManager>();
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);
        Initialize();
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }

    private void Initialize()
    {
        if (database != null)
            return;

        database = Resources.Load<LevelDatabase>(DatabaseResourcePath);
        if (database == null)
        {
            Debug.LogWarning(
                $"[LevelManager] 未找到 Resources/{DatabaseResourcePath}.asset。" +
                "请在 Unity 中 Create → ExpressWar → Level Database，并保存到 Assets/Resources 目录。", this);
        }
    }

    /// <summary>
    /// 选关入口：记录关卡 Id 并加载对应场景。
    /// 优先级：配置了地图 JSON → 进入游戏场景按 JSON 生成；没有 JSON 但指定了场景 → 进入该场景；
    /// 两者都没有 → 进入默认场景。成功返回 true。
    /// </summary>
    public bool StartLevel(int levelId)
    {
        if (database == null)
        {
            Debug.LogError("[LevelManager] 没有关卡配置，无法开始关卡。", this);
            return false;
        }

        LevelDatabase.LevelEntry entry = database.Find(levelId);
        if (entry == null)
        {
            Debug.LogError($"[LevelManager] 关卡 Id {levelId} 不在 LevelDatabase 中。", this);
            return false;
        }

        LevelDatabase.LevelStartMode mode = entry.ResolveStartMode();
        string sceneName;
        switch (mode)
        {
            case LevelDatabase.LevelStartMode.MapJson:
                // 优先读 JSON：进入游戏场景，由 JsonMapLoader 读取该关绑定的 JSON。
                sceneName = database.gameSceneName;
                break;

            case LevelDatabase.LevelStartMode.AssignedScene:
                // 没有 JSON：直接进入条目里拖入的场景。
                sceneName = entry.sceneName;
                break;

            default:
                // JSON 和场景都没有：进入默认场景。
                sceneName = database.gameSceneName;
                break;
        }

        if (!TryGetBuildIndex(sceneName, out int buildIndex))
        {
            if (mode == LevelDatabase.LevelStartMode.AssignedScene)
            {
                // 指定场景无效（不在 Build Settings 或已被删除）→ 退回默认场景。
                Debug.LogWarning(
                    $"[LevelManager] 关卡 {levelId} 指定的场景 \"{sceneName}\" 不在 Build Settings 中，" +
                    $"改为进入默认场景 \"{database.gameSceneName}\"。", this);
                mode = LevelDatabase.LevelStartMode.DefaultScene;
                sceneName = database.gameSceneName;
            }

            if (!TryGetBuildIndex(sceneName, out buildIndex))
            {
                Debug.LogError(
                    $"[LevelManager] 场景 \"{sceneName}\" 不在 Build Settings 中。" +
                    "请打开 File → Build Settings，把游戏场景加入 Scenes In Build。", this);
                return false;
            }
        }

        // 先记录，再切场景；新场景里 JsonMapLoader.Start() 时就能读到当前关卡。
        CurrentLevelId = levelId;

        switch (mode)
        {
            case LevelDatabase.LevelStartMode.MapJson:
                Debug.Log($"[LevelManager] 关卡 {levelId}：读取地图 JSON，进入游戏场景 \"{sceneName}\"。", this);
                break;
            case LevelDatabase.LevelStartMode.AssignedScene:
                Debug.Log($"[LevelManager] 关卡 {levelId}：未配置地图 JSON，进入指定场景 \"{sceneName}\"。", this);
                break;
            default:
                Debug.Log($"[LevelManager] 关卡 {levelId}：未配置地图 JSON 与场景，进入默认场景 \"{sceneName}\"。", this);
                break;
        }

        SceneManager.LoadScene(buildIndex);
        return true;
    }

    /// <summary>重新加载当前关卡（例如失败后重试）。</summary>
    public bool RestartCurrentLevel()
    {
        if (CurrentLevelId < 0)
        {
            Debug.LogWarning("[LevelManager] 还没有选中任何关卡，无法重开。", this);
            return false;
        }

        return StartLevel(CurrentLevelId);
    }

    /// <summary>清除选中状态，回到选关界面时调用。</summary>
    public void ClearCurrentLevel()
    {
        CurrentLevelId = -1;
    }

    /// <summary>
    /// 供 JsonMapLoader 读取当前关卡的地图来源。
    /// TextAsset 优先；都没有时返回 false。
    /// </summary>
    public bool TryGetCurrentMapSource(out TextAsset mapJsonAsset,
                                       out string streamingAssetsRelativePath)
    {
        mapJsonAsset = null;
        streamingAssetsRelativePath = null;

        LevelDatabase.LevelEntry entry = CurrentLevel;
        if (entry == null || !entry.HasMap)
            return false;

        mapJsonAsset = entry.mapJsonAsset;
        streamingAssetsRelativePath = entry.streamingAssetsMapPath;
        return true;
    }

    /// <summary>Build Settings 中按场景名（或路径）查找索引。</summary>
    private static bool TryGetBuildIndex(string sceneName, out int buildIndex)
    {
        buildIndex = -1;
        if (string.IsNullOrWhiteSpace(sceneName))
            return false;

        for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
        {
            string path = SceneUtility.GetScenePathByBuildIndex(i);
            string name = Path.GetFileNameWithoutExtension(path);

            if (string.Equals(name, sceneName, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(path, sceneName, StringComparison.OrdinalIgnoreCase))
            {
                buildIndex = i;
                return true;
            }
        }

        return false;
    }
}
