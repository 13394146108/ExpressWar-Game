using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 开始前的盖章过场：图片从上方加速砸到当前位置，压出一点回弹、停一下再淡出，
/// 播完才通知 PlayManagerControl 真正开始游戏。
///
/// 用法：挂在 cat 这个 Image 上（物体保持未激活即可），
///       然后把 cat 拖到 PlayManager 的 Start Intro 里，开始按钮依然绑 StartGame。
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
public class StampIntro : MonoBehaviour
{
    [Header("引用")]
    [Tooltip("印章图片；留空时使用自身的 Image")]
    public Image StampImage;

    [Tooltip("做动画的 RectTransform；留空时使用图片自身的 RectTransform")]
    public RectTransform StampRect;

    [Header("落章动画")]
    [Tooltip("从最终位置上方向下落的距离（像素）")]
    public float DropHeight = 320f;

    [Tooltip("刚出现时放大到多少倍")]
    public float StartScale = 2.4f;

    [Tooltip("刚出现时相对最终角度再倾斜多少度")]
    public float StartRotation = -20f;

    [Tooltip("下落时间（秒）")]
    [Min(0.01f)]
    public float FallTime = 0.22f;

    [Tooltip("砸下后的压扁回弹时间（秒）")]
    [Min(0.01f)]
    public float ImpactTime = 0.16f;

    [Tooltip("盖好后停留多久再淡出（秒）")]
    [Min(0f)]
    public float HoldTime = 0.35f;

    [Tooltip("淡出时间（秒）")]
    [Min(0.01f)]
    public float FadeTime = 0.3f;

    [Header("外观")]
    [Range(0f, 1f)]
    [Tooltip("显示时的额外透明度乘数：1 = 保持 Image 上设置的透明度；小于 1 会更淡")]
    public float StampAlpha = 1f;

    [Tooltip("播完是否自动隐藏，隐藏后下次还能再播")]
    public bool HideWhenDone = true;

    [Header("音效")]
    [Tooltip("印章砸到图片上时播放的音效；留空则不播放")]
    public AudioClip StampSound;

    [Range(0f, 1f)]
    [Tooltip("音效音量")]
    public float StampVolume = 1f;

    [Range(0f, 0.5f)]
    [Tooltip("音调随机浮动，避免每次完全一样；0 = 固定音调")]
    public float StampPitchVariation = 0.05f;

    public bool IsPlaying { get; private set; }

    private CanvasGroup group;
    private Vector2 basePosition;
    private Vector3 baseScale;
    private Vector3 baseEuler;
    private AudioSource audioSource;

    private void Awake()
    {
        if (StampImage == null) StampImage = GetComponent<Image>();
        if (StampRect == null)
            StampRect = StampImage != null ? StampImage.rectTransform : (RectTransform)transform;

        group = GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();

        CaptureBaseState();
        HideInstant();
    }

    /// <summary>播放盖章动画，播完调用 onFinished（PlayManagerControl 用它来开始游戏）</summary>
    public void Play(Action onFinished = null)
    {
        if (IsPlaying) return;

        // 物体可能一开始是未激活的
        if (!gameObject.activeSelf) gameObject.SetActive(true);

        IsPlaying = true;
        StartCoroutine(PlayRoutine(onFinished));
    }

    private IEnumerator PlayRoutine(Action onFinished)
    {
        // ---------- 准备：从高处、放大、倾斜、透明开始 ----------
        Vector2 fromPosition = basePosition + Vector2.up * DropHeight;
        Vector3 fromScale = baseScale * StartScale;
        Vector3 fromEuler = baseEuler + new Vector3(0f, 0f, StartRotation);

        group.alpha = 0f;
        group.blocksRaycasts = false;

        StampRect.anchoredPosition = fromPosition;
        StampRect.localScale = fromScale;
        StampRect.localEulerAngles = fromEuler;

        // ---------- 1. 加速下落 ----------
        float t = 0f;
        while (t < FallTime)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / FallTime);
            float ease = k * k;   // 越落越快，像被按下去

            StampRect.anchoredPosition = Vector2.LerpUnclamped(fromPosition, basePosition, ease);
            StampRect.localScale = Vector3.LerpUnclamped(fromScale, baseScale, ease);
            StampRect.localEulerAngles = Vector3.LerpUnclamped(fromEuler, baseEuler, ease);
            group.alpha = Mathf.Lerp(0f, StampAlpha, Mathf.Clamp01(k * 2.5f));

            yield return null;
        }

        // 落点精确对齐，避免浮点误差
        StampRect.anchoredPosition = basePosition;
        StampRect.localScale = baseScale;
        StampRect.localEulerAngles = baseEuler;
        group.alpha = StampAlpha;

        // ---------- 2. 砸下的瞬间：音效 + 压扁回弹 + 轻微抖动 ----------
        PlayStampSound();

        t = 0f;
        while (t < ImpactTime)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / ImpactTime);

            float squash = 1f - 0.12f * Mathf.Sin(k * Mathf.PI);
            StampRect.localScale = baseScale * squash;

            float shake = 4f * (1f - k);
            StampRect.anchoredPosition = basePosition + new Vector2(
                UnityEngine.Random.Range(-shake, shake),
                UnityEngine.Random.Range(-shake, shake));

            yield return null;
        }

        StampRect.anchoredPosition = basePosition;
        StampRect.localScale = baseScale;

        // ---------- 3. 停留 ----------
        if (HoldTime > 0f)
            yield return new WaitForSecondsRealtime(HoldTime);

        // ---------- 4. 淡出 ----------
        Vector3 outScale = baseScale * 1.06f;
        t = 0f;
        while (t < FadeTime)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / FadeTime);

            group.alpha = Mathf.Lerp(StampAlpha, 0f, k);
            StampRect.localScale = Vector3.Lerp(baseScale, outScale, k);

            yield return null;
        }

        // ---------- 收尾 ----------
        IsPlaying = false;
        HideInstant();

        if (HideWhenDone) gameObject.SetActive(false);

        onFinished?.Invoke();
    }

    /// <summary>落章瞬间的 2D 音效；AudioSource 首次播放时自动补上</summary>
    private void PlayStampSound()
    {
        if (StampSound == null) return;

        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();

            audioSource.playOnAwake = false;
            audioSource.loop = false;
            audioSource.spatialBlend = 0f;   // 纯 2D，不随距离衰减
        }

        audioSource.pitch = 1f + UnityEngine.Random.Range(-StampPitchVariation, StampPitchVariation);
        audioSource.PlayOneShot(StampSound, StampVolume);
    }

    private void CaptureBaseState()
    {
        basePosition = StampRect.anchoredPosition;
        baseScale = StampRect.localScale;
        baseEuler = StampRect.localEulerAngles;
    }

    /// <summary>回到「不可见、原尺寸、原角度」的状态</summary>
    private void HideInstant()
    {
        if (StampRect != null)
        {
            StampRect.anchoredPosition = basePosition;
            StampRect.localScale = baseScale;
            StampRect.localEulerAngles = baseEuler;
        }

        group.alpha = 0f;
        group.blocksRaycasts = false;
    }
}
