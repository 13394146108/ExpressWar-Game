using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 倒计时：挂在任意物体上，把显示时间的文字拖到 TimeText。
/// 玩家按下开始、PlayManagerControl 进入游戏后，从 Duration（默认 2:00）开始倒计时；
/// 走到 00:00 就停住，只停倒计时，不结束游戏。
/// </summary>
[DisallowMultipleComponent]
public class TimeGo : MonoBehaviour
{
    [Header("倒计时")]
    [Tooltip("倒计时总秒数，120 = 2:00")]
    [Min(1f)] public float Duration = 120f;

    [Header("显示")]
    [Tooltip("显示倒计时的 TMP 文字；到时候把新建的 Text 拖到这里")]
    public TMP_Text TimeText;

    [Tooltip("可选：老版 UI Text，和上面的 TMP 二选一")]
    public Text LegacyTimeText;

    [Header("运行时（只读）")]
    [Tooltip("剩余秒数")]
    [System.NonSerialized] public float RemainingTime;

    /// <summary>是否正在倒计时（到 00:00 后变 false）</summary>
    public bool IsRunning { get; private set; }

    private PlayManagerControl playManager;

    void Awake()
    {
        RemainingTime = Duration;
        RefreshText();
    }

    void OnEnable()
    {
        ResolveManager();
        if (playManager != null) playManager.GameStarted += OnGameStarted;

        // 脚本如果比开始键更晚启用，游戏已经进行中时也要直接跑起来
        if (playManager != null && playManager.IsPlaying) RestartCountdown();
    }

    void OnDisable()
    {
        if (playManager != null) playManager.GameStarted -= OnGameStarted;
    }

    /// <summary>开始游戏时由 PlayManagerControl.GameStarted 触发</summary>
    private void OnGameStarted()
    {
        RestartCountdown();
    }

    void Update()
    {
        if (!IsRunning) return;

        RemainingTime -= Time.deltaTime;
        if (RemainingTime <= 0f)
        {
            RemainingTime = 0f;
            IsRunning = false;   // 时间到只停倒计时，不调用 EndGame
        }

        RefreshText();
    }

    /// <summary>重新从 Duration 开始倒计时</summary>
    public void RestartCountdown()
    {
        RemainingTime = Duration;
        IsRunning = true;
        RefreshText();
    }

    /// <summary>停在当前时间</summary>
    public void StopCountdown()
    {
        IsRunning = false;
    }

    private void ResolveManager()
    {
        if (playManager != null) return;

        playManager = PlayManagerControl.Instance;
        if (playManager == null) playManager = FindObjectOfType<PlayManagerControl>();
    }

    private void RefreshText()
    {
        int total = Mathf.CeilToInt(RemainingTime);
        string value = $"{total / 60:00}:{total % 60:00}";

        if (TimeText != null) TimeText.text = value;
        else if (LegacyTimeText != null) LegacyTimeText.text = value;
    }
}
