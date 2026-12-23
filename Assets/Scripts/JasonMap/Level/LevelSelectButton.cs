using UnityEngine;

/// <summary>
/// 选关按钮：把 levelId 交给 LevelManager 并进入游戏场景。
/// 用法：挂在 UI Button 所在物体上，在 Button 的 OnClick() 中绑定本脚本的 OnClick。
/// 也可以不挂本脚本，直接在按钮事件里调用 LevelManager.Instance.StartLevel(id)。
/// </summary>
public class LevelSelectButton : MonoBehaviour
{
    [Tooltip("要启动的关卡 Id，对应 LevelDatabase 中的条目。")]
    [Min(1)] public int levelId = 1;

    /// <summary>绑定到 Button 的 OnClick()。</summary>
    public void OnClick()
    {
        LevelManager manager = LevelManager.Instance;
        if (manager == null)
        {
            Debug.LogError("[LevelSelectButton] LevelManager 不存在，无法选关。", this);
            return;
        }

        manager.StartLevel(levelId);
    }
}
