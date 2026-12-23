using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 放下控制（由 PlayerInput 的 UP（键盘 E）/ Up（手柄 Y）触发）：
/// 只在「自己正被另一个玩家举在头顶」时生效 —— 从对方身上下来，按 DismountOffset
/// 放到对方身侧（默认 X 轴方向）并回到与对方相同的高度（地面），同时恢复双方物理与输入。
/// 举人由 Grab 动作（键盘 Q / 手柄 A）转到 ClimbController.OnClimb 负责，这里不负责举人。
/// 两人共用同一套逻辑：键盘 E 控制 Player1，手柄 Y 控制 Player2。
/// </summary>
[RequireComponent(typeof(ClimbController))]
[RequireComponent(typeof(PlayerInput))]
public class UPControl : MonoBehaviour
{
    [Header("下来后的相对位置")]
    [Tooltip("相对于下方玩家的本地坐标偏移；默认沿 X 轴放到对方身侧，Y = 0 表示与对方同高（回到地面）")]
    public Vector3 DismountOffset = new Vector3(0.8f, 0f, 0f);

    private ClimbController climb;
    private PlayerInput playerInput;
    private InputAction upAction;
    private InputActionMap cachedMap;
    private int lastHandledFrame = -1;

    void Awake()
    {
        climb = GetComponent<ClimbController>();
        playerInput = GetComponent<PlayerInput>();
    }

    void Update()
    {
        RefreshAction();

        if (upAction != null && upAction.WasPressedThisFrame())
            HandleUp();
    }

    /// <summary>
    /// 由 PlayerInput 的 UP / Up 事件调用（如果已在 Inspector 里绑定事件）。
    /// 内部带同帧去重，即使同时启用了 Update 轮询也不会触发两次。
    /// </summary>
    public void OnUp(InputAction.CallbackContext ctx)
    {
        if (!ctx.performed) return;
        HandleUp();
    }

    /// <summary>从当前底座身上下来并放到其身侧，成功返回 true</summary>
    public bool Dismount()
    {
        if (climb == null || !climb.IsRiding) return false;
        return climb.DismountBeside(DismountOffset);
    }

    private void HandleUp()
    {
        if (climb == null) return;

        // 同一次按键可能同时走事件和 Update，保证一帧只处理一次
        if (Time.frameCount == lastHandledFrame) return;
        lastHandledFrame = Time.frameCount;

        // 只有被举在头顶时才响应，下来后交给 ClimbController.DismountBeside
        if (climb.IsRiding)
            Dismount();
    }

    /// <summary>按当前 Action Map 找到 UP / Up 动作（两个 map 的动作名大小写不同）</summary>
    private void RefreshAction()
    {
        if (playerInput == null) playerInput = GetComponent<PlayerInput>();
        if (playerInput == null) return;

        InputActionMap map = playerInput.currentActionMap;
        if (map == cachedMap && upAction != null) return;

        cachedMap = map;
        upAction = null;

        if (map != null)
        {
            upAction = map.FindAction("UP");
            if (upAction == null) upAction = map.FindAction("Up");
        }

        if (upAction == null && playerInput.actions != null)
        {
            upAction = playerInput.actions.FindAction("UP");
            if (upAction == null) upAction = playerInput.actions.FindAction("Up");
        }
    }
}
