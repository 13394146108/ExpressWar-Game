using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// 鼠标悬停时把按钮放大，同时暂停按钮上其它循环动画（如 TextPulse），
/// 鼠标移出后恢复原大小并重新播放那些动画。挂在按钮根物体上。
/// </summary>
[DisallowMultipleComponent]
public class TextSelect : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [Tooltip("鼠标悬停时的放大倍数")]
    [SerializeField] private float hoverScale = 1.2f;

    [Tooltip("放大的过渡时间，越小越干脆")]
    [SerializeField] private float transitionTime = 0.08f;

    [Tooltip("留空则放大挂载脚本的这个物体")]
    [SerializeField] private Transform scaleTarget;

    [Tooltip("悬停时要暂停的动画，留空则自动查找子物体上的 TextPulse")]
    [SerializeField] private MonoBehaviour[] animationsToStop;

    [Header("音效")]
    [Tooltip("鼠标移入按钮时播放的音效；留空则不播放")]
    [SerializeField] private AudioClip hoverSound;

    [Range(0f, 1f)]
    [Tooltip("音效音量")]
    [SerializeField] private float hoverVolume = 1f;

    [Range(0f, 0.5f)]
    [Tooltip("每次播放的音调随机浮动，避免重复听腻；0 = 固定音调")]
    [SerializeField] private float pitchVariation = 0.05f;

    private Vector3 baseScale;
    private Vector3 targetScale;
    private Vector3 scaleVelocity;
    private bool isHovered;
    private AudioSource audioSource;

    private void Awake()
    {
        if (scaleTarget == null) scaleTarget = transform;

        // 记录原始大小，鼠标移出时还原
        baseScale = scaleTarget.localScale;
        targetScale = baseScale;

        // 没有手动指定时，自动收集按钮上的脉冲动画
        if (animationsToStop == null || animationsToStop.Length == 0)
            animationsToStop = GetComponentsInChildren<TextPulse>(true);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        SetHover(true);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        SetHover(false);
    }

    private void SetHover(bool hovered)
    {
        if (isHovered == hovered) return;
        isHovered = hovered;

        targetScale = baseScale * (hovered ? hoverScale : 1f);
        SetAnimationsRunning(!hovered);

        if (hovered) PlayHoverSound();
    }

    /// <summary>悬停音效：自动补一个 2D 的 AudioSource，用 PlayOneShot 支持快速反复触发</summary>
    private void PlayHoverSound()
    {
        if (hoverSound == null) return;

        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();

            audioSource.playOnAwake = false;
            audioSource.loop = false;
            audioSource.spatialBlend = 0f;   // 纯 2D，跟随摄像机音量、没有空间衰减
        }

        audioSource.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
        audioSource.PlayOneShot(hoverSound, hoverVolume);
    }

    private void SetAnimationsRunning(bool running)
    {
        if (animationsToStop == null) return;

        for (int i = 0; i < animationsToStop.Length; i++)
        {
            if (animationsToStop[i] != null)
                animationsToStop[i].enabled = running;
        }
    }

    private void Update()
    {
        if (scaleTarget == null) return;

        scaleTarget.localScale = Vector3.SmoothDamp(
            scaleTarget.localScale, targetScale, ref scaleVelocity, transitionTime,
            Mathf.Infinity, Time.unscaledDeltaTime);
    }

    private void OnDisable()
    {
        // 悬停状态下按钮被隐藏/销毁时，保证状态与大小都被还原
        if (scaleTarget != null) scaleTarget.localScale = baseScale;
        scaleVelocity = Vector3.zero;

        if (isHovered)
        {
            isHovered = false;
            SetAnimationsRunning(true);
        }
    }
}
