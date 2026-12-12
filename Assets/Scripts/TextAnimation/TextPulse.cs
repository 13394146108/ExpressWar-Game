using UnityEngine;
using UnityEngine.UI; // 注意这里换成了 UI 命名空间

public class TextPulse : MonoBehaviour
{
    public float speed = 2f;
    public float minScale = 0.9f;
    public float maxScale = 1.1f;

    private Text textComponent; // 改成老版 Text
    private Vector3 baseScale = Vector3.one;

    void Start()
    {
        // 截图里脚本大概率挂在 Button 上，所以用 InChildren 获取子物体的 Text
        textComponent = GetComponentInChildren<Text>();

        if (textComponent == null)
        {
            Debug.LogError("找不到 Text 组件！");
            enabled = false;
            return;
        }

        // 记录原始大小，脚本被暂停时用来还原，避免文字卡在放大/缩小的中间状态
        baseScale = textComponent.transform.localScale;
    }

    void Update()
    {
        if (textComponent == null) return;

        float scale = Mathf.Lerp(minScale, maxScale, (Mathf.Sin(Time.time * speed) + 1f) / 2f);
        textComponent.transform.localScale = new Vector3(scale, scale, 1f);
    }

    void OnDisable()
    {
        // 被 TextSelect 暂停时把尺寸复位，恢复播放时从原始大小开始
        if (textComponent != null)
            textComponent.transform.localScale = baseScale;
    }
}