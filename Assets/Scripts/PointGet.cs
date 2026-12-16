using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 计分：挂在 customer 上，和 CustomerOrder 同一物体。
///   1. 每次交付由 CustomerOrder 判定，尺寸和颜色都对才加 PointsPerCorrectDelivery 分（默认 10）；
///   2. 尺寸或颜色任一对不上都不加分，也不扣分；
///   3. 分数实时写进 PointText（TMP_Text）或 LegacyPointText（UI.Text）。
/// 两个文字都不指定时，会自动在场景里找名为 Text / PointText 的文字。
/// </summary>
[DisallowMultipleComponent]
public class PointGet : MonoBehaviour
{
    [Header("计分")]
    [Tooltip("尺寸和颜色都正确时加多少分")]
    [Min(1)] public int PointsPerCorrectDelivery = 10;

    [Tooltip("开局分数")]
    public int StartPoints = 0;

    [Header("显示")]
    [Tooltip("显示分数的 TMP 文字；留空时自动找名为 Text 的 TMP_Text")]
    public TMP_Text PointText;

    [Tooltip("可选：老版 UI Text，和上面的 TMP 二选一即可")]
    public Text LegacyPointText;

    [Header("运行时（只读）")]
    [Tooltip("当前分数")]
    [System.NonSerialized] public int Points;

    /// <summary>分数变化：参数为当前分数</summary>
    public event System.Action<int> PointsChanged;

    private CustomerOrder order;

    void Awake()
    {
        order = GetComponent<CustomerOrder>();
        if (order == null)
            Debug.LogWarning("[PointGet] 需要和 CustomerOrder 挂在同一个物体上", this);

        if (PointText == null && LegacyPointText == null) ResolveText();

        Points = StartPoints;
        RefreshText();
    }

    void OnEnable()
    {
        if (order == null) order = GetComponent<CustomerOrder>();
        if (order != null) order.DeliveryJudged += OnDeliveryJudged;
    }

    void OnDisable()
    {
        if (order != null) order.DeliveryJudged -= OnDeliveryJudged;
    }

    /// <summary>CustomerOrder 交付判定后回调：尺寸和颜色都对才加分，否则什么都不做</summary>
    private void OnDeliveryJudged(bool sizeCorrect, bool colorCorrect)
    {
        if (sizeCorrect && colorCorrect) AddPoints(PointsPerCorrectDelivery);
    }

    /// <summary>加分并刷新文字</summary>
    public void AddPoints(int amount)
    {
        if (amount == 0) return;

        Points = Mathf.Max(0, Points + amount);
        RefreshText();
        PointsChanged?.Invoke(Points);
    }

    /// <summary>直接设成指定分数（重开一局 / 调试用）</summary>
    public void SetPoints(int value)
    {
        Points = Mathf.Max(0, value);
        RefreshText();
        PointsChanged?.Invoke(Points);
    }

    private void RefreshText()
    {
        string value = Points.ToString("D2");

        if (PointText != null) PointText.text = value;
        else if (LegacyPointText != null) LegacyPointText.text = value;
    }

    /// <summary>没手动指定文字时，按名字自动找一个</summary>
    private void ResolveText()
    {
        TMP_Text[] tmpTexts = FindObjectsOfType<TMP_Text>(true);
        for (int i = 0; i < tmpTexts.Length; i++)
        {
            if (IsScoreTextName(tmpTexts[i].gameObject.name))
            {
                PointText = tmpTexts[i];
                return;
            }
        }

        Text[] uiTexts = FindObjectsOfType<Text>(true);
        for (int i = 0; i < uiTexts.Length; i++)
        {
            if (IsScoreTextName(uiTexts[i].gameObject.name))
            {
                LegacyPointText = uiTexts[i];
                return;
            }
        }

        Debug.LogWarning(
            "[PointGet] 没找到分数文字：请新建一个名为 Text 的 TMP 文字，" +
            "或把已有文字拖到 PointText / LegacyPointText", this);
    }

    private static bool IsScoreTextName(string name)
    {
        if (string.IsNullOrEmpty(name)) return false;

        if (name == "Text" || name == "PointText") return true;

        return name.IndexOf("Score", System.StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Point", System.StringComparison.OrdinalIgnoreCase) >= 0
            || name.Contains("分数")
            || name.Contains("得分");
    }
}
