using TMPro;
using UnityEngine;

/// <summary>
/// 选关地图上的一个关卡节点：圆形底盘 + 当前高亮圈 + 关卡编号与名称。
/// 视觉全部在运行时生成，不需要额外贴图资源；由 LevelSelectController 创建并调用 Init。
/// </summary>
[DisallowMultipleComponent]
public class LevelMapNode : MonoBehaviour
{
    public LevelMapData.Node Data { get; private set; }

    private SpriteRenderer disc;
    private SpriteRenderer ring;
    private TextMeshPro numberLabel;
    private TextMeshPro nameLabel;
    private bool isCurrent;
    private Vector3 baseScale;

    private static Sprite circleSprite;
    private static Sprite ringSprite;

    public void Init(LevelMapData.Node data, TMP_FontAsset font,
                     Color nodeColor, Color currentColor, Color ringColor)
    {
        Data = data;
        transform.position = new Vector3(data.x, data.y, 0f);
        baseScale = Vector3.one;

        EnsureSprites();

        ring = CreateSprite("Ring", ringSprite, ringColor, new Vector3(0f, 0f, 0.02f), 1.6f);
        ring.enabled = false;

        disc = CreateSprite("Disc", circleSprite, nodeColor, new Vector3(0f, 0f, 0.01f), 1.1f);

        numberLabel = CreateLabel("Number", data.levelId.ToString(), font, 3.4f,
            new Vector3(0f, 0f, -0.01f), new Color(0.12f, 0.16f, 0.24f));
        nameLabel = CreateLabel("Name", string.IsNullOrWhiteSpace(data.name) ? $"关卡 {data.levelId}" : data.name,
            font, 2.1f, new Vector3(0f, -0.95f, -0.01f), Color.white);

        NodeColor = nodeColor;
        CurrentColor = currentColor;
        RingColor = ringColor;
    }

    private Color NodeColor { get; set; }
    private Color CurrentColor { get; set; }
    private Color RingColor { get; set; }

    /// <summary>切换“当前所在节点”状态：高亮圈 + 变色 + 呼吸缩放。</summary>
    public void SetCurrent(bool current)
    {
        isCurrent = current;
        if (ring != null)
        {
            ring.enabled = current;
            ring.color = RingColor;
        }
        if (disc != null)
            disc.color = current ? CurrentColor : NodeColor;
        if (!current)
            transform.localScale = baseScale;
    }

    private void Update()
    {
        if (!isCurrent)
            return;
        float pulse = 1f + 0.06f * Mathf.Sin(Time.time * 4f);
        transform.localScale = baseScale * pulse;
    }

    private SpriteRenderer CreateSprite(string childName, Sprite sprite, Color color,
                                        Vector3 localPosition, float scale)
    {
        var child = new GameObject(childName);
        child.transform.SetParent(transform, false);
        child.transform.localPosition = localPosition;
        child.transform.localScale = Vector3.one * scale;
        var renderer = child.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.color = color;
        return renderer;
    }

    private TextMeshPro CreateLabel(string childName, string text, TMP_FontAsset font,
                                    float fontSize, Vector3 localPosition, Color color)
    {
        var child = new GameObject(childName);
        child.transform.SetParent(transform, false);
        child.transform.localPosition = localPosition;
        var label = child.AddComponent<TextMeshPro>();
        if (font != null)
            label.font = font;
        label.text = text;
        label.fontSize = fontSize;
        label.alignment = TextAlignmentOptions.Center;
        label.color = color;
        label.rectTransform.sizeDelta = new Vector2(6f, 1.6f);
        label.enableWordWrapping = false;
        label.overflowMode = TextOverflowModes.Overflow;
        return label;
    }

    private static void EnsureSprites()
    {
        if (circleSprite == null)
            circleSprite = CreateCircleSprite(128, filled: true);
        if (ringSprite == null)
            ringSprite = CreateCircleSprite(128, filled: false);
    }

    /// <summary>生成抗锯齿圆形贴图：filled 为实心圆，否则为圆环。</summary>
    private static Sprite CreateCircleSprite(int size, bool filled)
    {
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            name = filled ? "MapNodeCircle" : "MapNodeRing"
        };

        float center = (size - 1) * 0.5f;
        float outer = size * 0.48f;
        float inner = size * 0.36f;
        var pixels = new Color[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float distance = Mathf.Sqrt((x - center) * (x - center) + (y - center) * (y - center));
                float alpha;
                if (filled)
                {
                    alpha = Mathf.Clamp01(outer - distance + 0.5f);
                }
                else
                {
                    float outside = Mathf.Clamp01(outer - distance + 0.5f);
                    float inside = Mathf.Clamp01(distance - inner + 0.5f);
                    alpha = outside * inside;
                }
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        texture.SetPixels(pixels);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0f, 0f, size, size),
            new Vector2(0.5f, 0.5f), size);
    }
}