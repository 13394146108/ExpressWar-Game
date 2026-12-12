using System;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>游戏阶段</summary>
public enum GameState
{
    Ready,      // 等待开始（开始界面）
    Playing,    // 游戏进行中
    Paused,     // 暂停
    GameOver    // 已结束
}

/// <summary>
/// 游戏流程管理：
///   1. 开始界面的按钮 OnClick 调用 StartGame()：先播放开始过场（如猫咪盖章），
///      过场播完才隐藏开始界面、显示游戏 HUD、启用玩法脚本；
///   2. 可选倒计时，归零自动 EndGame()；
///   3. 提供暂停 / 继续 / 重开，以后加暂停菜单和结算界面直接复用。
/// 用法：场景里新建空物体 PlayManager 挂上本脚本；
///       在「开始派件」按钮的 OnClick 里拖入 PlayManager，选择 StartGame。
/// </summary>
[DisallowMultipleComponent]
public class PlayManagerControl : MonoBehaviour
{
    /// <summary>全局单例，方便别的脚本直接 PlayManagerControl.Instance.EndGame()</summary>
    public static PlayManagerControl Instance { get; private set; }

    [Header("界面")]
    [Tooltip("开始界面上的物体（开始按钮、标题等），只有等待开始时显示")]
    public GameObject[] StartPanels;

    [Tooltip("游戏中的界面（倒计时、分数等），进行中和暂停时显示")]
    public GameObject[] GamePanels;

    [Tooltip("结算界面，游戏结束后显示")]
    public GameObject[] EndPanels;

    [Header("玩法开关")]
    [Tooltip("只有游戏进行中才启用的脚本（例如 customer 上的 CustomerOrder / CustomerPatience）；" +
             "留空表示不管理，这些脚本从进入场景就一直运行")]
    public MonoBehaviour[] GameplayBehaviours;

    [Header("开始过场")]
    [Tooltip("按下开始后先播放的过场动画（猫咪盖章）；播完才真正开始游戏，留空则立即开始")]
    public StampIntro StartIntro;

    [Header("倒计时（可选）")]
    [Tooltip("勾选后按 GameDuration 倒计时，归零自动结束游戏")]
    public bool UseCountdown = false;

    [Min(1f)]
    [Tooltip("一局游戏时长（秒）")]
    public float GameDuration = 120f;

    [Tooltip("显示剩余时间的文字（mm:ss）；留空则不更新")]
    public TMP_Text TimeLabel;

    /// <summary>当前阶段（只读）</summary>
    public GameState State { get; private set; } = GameState.Ready;

    /// <summary>剩余时间（只读）</summary>
    public float RemainingTime { get; private set; }

    public bool IsPlaying => State == GameState.Playing;

    /// <summary>阶段变化：准备开始 / 开始 / 暂停 / 结束</summary>
    public event Action<GameState> StateChanged;

    /// <summary>游戏开始</summary>
    public event Action GameStarted;

    /// <summary>游戏结束</summary>
    public event Action GameOver;

    private float timeScaleBeforePause = 1f;
    private bool starting;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("[PlayManagerControl] 场景里已经有 PlayManager，销毁重复的", this);
            Destroy(gameObject);
            return;
        }

        Instance = this;
        RemainingTime = GameDuration;

        // 进入场景先停在开始界面
        SwitchState(GameState.Ready, false);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>开始游戏（绑定到开始按钮的 OnClick）</summary>
    public void StartGame()
    {
        // 进行中 / 暂停中 / 过场动画播放中，重复点击直接忽略
        if (State == GameState.Playing || State == GameState.Paused || starting) return;

        // 配了开始过场就先播它，播完再真正开始
        if (StartIntro != null)
        {
            starting = true;
            StartIntro.Play(BeginGame);
            return;
        }

        BeginGame();
    }

    /// <summary>过场结束 / 没有过场时，真正进入游戏</summary>
    private void BeginGame()
    {
        starting = false;

        if (State == GameState.Playing) return;

        Time.timeScale = 1f;
        RemainingTime = GameDuration;
        SwitchState(GameState.Playing, true);
        GameStarted?.Invoke();
    }

    /// <summary>结束游戏：时间到，或以后由失败条件调用</summary>
    public void EndGame()
    {
        if (State == GameState.GameOver) return;

        Time.timeScale = 0f;
        SwitchState(GameState.GameOver, false);
        GameOver?.Invoke();
    }

    /// <summary>暂停：冻结时间并停掉玩法脚本</summary>
    public void PauseGame()
    {
        if (State != GameState.Playing) return;

        timeScaleBeforePause = Time.timeScale > 0f ? Time.timeScale : 1f;
        Time.timeScale = 0f;
        SwitchState(GameState.Paused, false);
    }

    /// <summary>继续：恢复暂停前的时间缩放并重新启用玩法脚本</summary>
    public void ResumeGame()
    {
        if (State != GameState.Paused) return;

        Time.timeScale = timeScaleBeforePause;
        SwitchState(GameState.Playing, true);
    }

    /// <summary>重开一局：直接把当前场景重新加载</summary>
    public void RestartGame()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    void Update()
    {
        if (State != GameState.Playing || !UseCountdown) return;

        // 用不受 timeScale 影响的时间，别处调慢速度也不会影响倒计时
        RemainingTime = Mathf.Max(0f, RemainingTime - Time.unscaledDeltaTime);
        RefreshTimeLabel();

        if (RemainingTime <= 0f) EndGame();
    }

    /// <summary>统一切换阶段：界面显隐 + 玩法脚本开关 + 通知外部</summary>
    private void SwitchState(GameState state, bool gameplayActive)
    {
        State = state;

        SetPanelsActive(StartPanels, state == GameState.Ready);
        SetPanelsActive(GamePanels, state == GameState.Playing || state == GameState.Paused);
        SetPanelsActive(EndPanels, state == GameState.GameOver);
        SetBehavioursEnabled(gameplayActive);

        RefreshTimeLabel();
        StateChanged?.Invoke(state);
    }

    private static void SetPanelsActive(GameObject[] panels, bool active)
    {
        if (panels == null) return;

        for (int i = 0; i < panels.Length; i++)
        {
            if (panels[i] != null && panels[i].activeSelf != active)
                panels[i].SetActive(active);
        }
    }

    private void SetBehavioursEnabled(bool value)
    {
        if (GameplayBehaviours == null) return;

        for (int i = 0; i < GameplayBehaviours.Length; i++)
        {
            if (GameplayBehaviours[i] != null)
                GameplayBehaviours[i].enabled = value;
        }
    }

    private void RefreshTimeLabel()
    {
        if (TimeLabel == null) return;

        int total = Mathf.CeilToInt(RemainingTime);
        TimeLabel.text = $"{total / 60:00}:{total % 60:00}";
    }
}
