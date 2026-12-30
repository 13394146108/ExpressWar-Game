using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 选关界面主控制器（马里奥惊奇式世界地图）。
///
/// 运行时读取 Resources/LevelMap.json 生成节点与连线：前几关一条直线，后面出现分支。
/// 玩家用 WASD / 手柄十字键选择相邻节点，角色沿连线跑到该节点；
/// 按 Enter / 手柄 A 把当前节点的 levelId 交给 LevelManager.StartLevel，
/// 游戏场景中的 JsonMapLoader（Json Source = CurrentLevel）据此读取对应关卡 JSON。
///
/// 用法：挂在选关场景的空物体上（Tools/ExpressWar 菜单可一键生成整个场景），
/// Player Prefab 指定角色 prefab（ gameplay 组件会被自动剥离，只保留外观）。
/// </summary>
[DisallowMultipleComponent]
public class LevelSelectController : MonoBehaviour
{
    [Header("引用")]
    [Tooltip("地图上的角色 prefab。实例化后会自动剥离 gameplay 脚本、碰撞体和刚体，只保留外观。")]
    [SerializeField] private GameObject playerPrefab;

    [Tooltip("中文字体（TMP）。留空时使用 TMP 默认字体，中文可能缺字。")]
    [SerializeField] private TMP_FontAsset font;

    [Header("移动")]
    [Tooltip("角色在节点之间跑动的速度（世界单位/秒）。")]
    [Min(0.5f)] [SerializeField] private float runSpeed = 6f;

    [Tooltip("按住方向键多久后开始连续跳格。")]
    [Min(0.1f)] [SerializeField] private float inputRepeatDelay = 0.32f;

    [Tooltip("连续跳格时每次移动的间隔。")]
    [Min(0.05f)] [SerializeField] private float inputRepeatInterval = 0.16f;

    [Tooltip("角色 prefab 的缩放。")]
    [Min(0.05f)] [SerializeField] private float tokenScale = 0.8f;

    [Tooltip("角色相对节点的站立偏移（站在节点上方）。")]
    [SerializeField] private Vector3 tokenOffset = new Vector3(0f, 0.55f, -0.05f);

    [Header("相机")]
    [Min(1f)] [SerializeField] private float cameraSize = 5.5f;
    [Min(0.5f)] [SerializeField] private float cameraFollowSpeed = 5f;

    [Header("配色")]
    [SerializeField] private Color backgroundColor = new Color(0.09f, 0.13f, 0.22f);
    [SerializeField] private Color pathColor = new Color(0.62f, 0.71f, 0.82f, 0.85f);
    [SerializeField] private Color nodeColor = new Color(0.85f, 0.9f, 0.96f);
    [SerializeField] private Color currentNodeColor = new Color(1f, 0.83f, 0.35f);
    [SerializeField] private Color ringColor = new Color(1f, 0.92f, 0.6f, 0.9f);

    private LevelMapData mapData;
    private readonly Dictionary<int, LevelMapNode> nodeViews = new Dictionary<int, LevelMapNode>();
    private LevelMapData.Node currentNode;
    private LevelMapData.Node targetNode;
    private Transform token;
    private Camera mapCamera;
    private TextMeshProUGUI currentLevelLabel;
    private TextMeshProUGUI hintLabel;

    private Vector2 lastInputDirection;
    private float repeatTimer;
    private bool running;
    private float runPhase;
    private Vector3 tokenBasePosition;

    private void Start()
    {
        mapData = LevelMapData.LoadFromResources();
        if (mapData == null)
        {
            Debug.LogError("[LevelSelect] 地图数据无效，选关界面无法生成。", this);
            return;
        }

        BuildNodes();
        BuildPaths();
        currentNode = mapData.StartNode;
        SpawnToken();
        SetupCamera();
        SetupLight();
        BuildUI();
        RefreshCurrentNode();
    }

    private void Update()
    {
        if (mapData == null)
            return;

        HandleMovementInput();
        UpdateToken();
        HandleConfirmInput();
        UpdateCamera();
    }

    // ---------- 地图生成 ----------

    private void BuildNodes()
    {
        var root = new GameObject("Nodes");
        root.transform.SetParent(transform, false);

        foreach (LevelMapData.Node data in mapData.nodes)
        {
            var go = new GameObject($"Node_{data.id}_{data.name}");
            go.transform.SetParent(root.transform, false);
            var view = go.AddComponent<LevelMapNode>();
            view.Init(data, font, nodeColor, currentNodeColor, ringColor);
            nodeViews[data.id] = view;
        }
    }

    private void BuildPaths()
    {
        if (mapData.edges == null)
            return;

        var root = new GameObject("Paths");
        root.transform.SetParent(transform, false);

        // Sprites/Default 在 URP 下可用；LineRenderer 自带的默认材质不兼容 URP。
        var lineMaterial = new Material(Shader.Find("Sprites/Default"));

        foreach (LevelMapData.Edge edge in mapData.edges)
        {
            LevelMapData.Node a = mapData.FindNode(edge.a);
            LevelMapData.Node b = mapData.FindNode(edge.b);
            if (a == null || b == null)
                continue;

            var go = new GameObject($"Path_{edge.a}_{edge.b}");
            go.transform.SetParent(root.transform, false);
            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = lineMaterial;
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.SetPosition(0, new Vector3(a.x, a.y, 0.03f));
            line.SetPosition(1, new Vector3(b.x, b.y, 0.03f));
            line.startWidth = 0.14f;
            line.endWidth = 0.14f;
            line.numCapVertices = 4;
            line.startColor = pathColor;
            line.endColor = pathColor;
        }
    }

    private void SpawnToken()
    {
        if (playerPrefab != null)
        {
            GameObject instance = Instantiate(playerPrefab, transform);
            instance.name = "MapToken";

            // 只保留外观：剥离 gameplay 脚本、PlayerInput、碰撞体与刚体，避免在选关界面里跑游戏逻辑。
            foreach (MonoBehaviour behaviour in instance.GetComponentsInChildren<MonoBehaviour>(true))
                Destroy(behaviour);
            foreach (Collider collider in instance.GetComponentsInChildren<Collider>(true))
                Destroy(collider);
            foreach (Rigidbody body in instance.GetComponentsInChildren<Rigidbody>(true))
                Destroy(body);

            token = instance.transform;
            token.localScale = Vector3.one * tokenScale;
        }
        else
        {
            // 没有配置角色时用简易替代物，保证选关流程可用。
            GameObject fallback = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            fallback.name = "MapToken";
            Destroy(fallback.GetComponent<Collider>());
            fallback.transform.SetParent(transform, false);
            fallback.transform.localScale = Vector3.one * 0.7f;
            token = fallback.transform;
            Debug.LogWarning("[LevelSelect] 未指定 Player Prefab，使用临时胶囊体代替。", this);
        }

        tokenBasePosition = TokenPositionFor(currentNode);
        token.position = tokenBasePosition;
        token.rotation = Quaternion.identity;
    }

    private void SetupCamera()
    {
        mapCamera = Camera.main;
        if (mapCamera == null)
        {
            var go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            go.AddComponent<AudioListener>();
            mapCamera = go.AddComponent<Camera>();
        }

        mapCamera.orthographic = true;
        mapCamera.orthographicSize = cameraSize;
        mapCamera.clearFlags = CameraClearFlags.SolidColor;
        mapCamera.backgroundColor = backgroundColor;
        mapCamera.nearClipPlane = 0.1f;
        mapCamera.farClipPlane = 100f;
        mapCamera.transform.position = new Vector3(currentNode.x, currentNode.y, -10f);
        mapCamera.transform.rotation = Quaternion.identity;
    }

    private void SetupLight()
    {
        if (FindFirstObjectByType<Light>() != null)
            return;

        var go = new GameObject("Directional Light");
        Light light = go.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.1f;
        go.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
    }

    // ---------- UI ----------

    private void BuildUI()
    {
        var canvasGo = new GameObject("LevelSelectUI");
        canvasGo.transform.SetParent(transform, false);
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.AddComponent<UnityEngine.UI.CanvasScaler>();
        scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<UnityEngine.UI.GraphicRaycaster>();

        CreateUIText(canvasGo.transform, "Title", $"{mapData.mapName} · 选关",
            TextAlignmentOptions.Left, 42f,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(48f, -36f),
            new Vector2(900f, 70f), Color.white);

        currentLevelLabel = CreateUIText(canvasGo.transform, "CurrentLevel", "",
            TextAlignmentOptions.Center, 56f,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 110f),
            new Vector2(1200f, 80f), currentNodeColor);

        hintLabel = CreateUIText(canvasGo.transform, "Hint",
            "WASD / 十字键：移动到相邻节点　　Enter / A：进入关卡",
            TextAlignmentOptions.Center, 27f,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 52f),
            new Vector2(1400f, 50f), new Color(0.8f, 0.86f, 0.93f));
    }

    private TextMeshProUGUI CreateUIText(Transform parent, string name, string text,
        TextAlignmentOptions alignment, float fontSize,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPosition, Vector2 sizeDelta, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var label = go.AddComponent<TextMeshProUGUI>();
        if (font != null)
            label.font = font;
        label.text = text;
        label.fontSize = fontSize;
        label.alignment = alignment;
        label.color = color;
        label.enableWordWrapping = false;
        label.overflowMode = TextOverflowModes.Overflow;
        RectTransform rect = label.rectTransform;
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = sizeDelta;
        return label;
    }

    private void RefreshCurrentNode()
    {
        foreach (KeyValuePair<int, LevelMapNode> pair in nodeViews)
            pair.Value.SetCurrent(pair.Key == currentNode.id);

        if (currentLevelLabel != null)
            currentLevelLabel.text = $"{currentNode.name}（关卡 {currentNode.levelId}）";
    }

    // ---------- 输入与移动 ----------

    private void HandleMovementInput()
    {
        Vector2 direction = ReadDirection();

        if (direction.sqrMagnitude < 0.01f)
        {
            lastInputDirection = Vector2.zero;
            repeatTimer = 0f;
            return;
        }

        if (direction != lastInputDirection)
        {
            lastInputDirection = direction;
            repeatTimer = inputRepeatDelay;
            TryMove(direction);
            return;
        }

        repeatTimer -= Time.deltaTime;
        if (repeatTimer <= 0f)
        {
            repeatTimer = inputRepeatInterval;
            TryMove(direction);
        }
    }

    /// <summary>键盘 WASD / 方向键 + 手柄十字键，返回归一化方向。</summary>
    private static Vector2 ReadDirection()
    {
        Gamepad gamepad = Gamepad.current;
        if (gamepad != null)
        {
            Vector2 dpad = gamepad.dpad.ReadValue();
            if (dpad.sqrMagnitude > 0.01f)
                return dpad.normalized;
        }

        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return Vector2.zero;

        Vector2 direction = Vector2.zero;
        if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) direction.y += 1f;
        if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) direction.y -= 1f;
        if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) direction.x -= 1f;
        if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) direction.x += 1f;
        return direction.sqrMagnitude > 0.01f ? direction.normalized : Vector2.zero;
    }

    /// <summary>在逻辑节点的相邻节点中，选与输入方向最接近的一个开始跑动。</summary>
    private void TryMove(Vector2 direction)
    {
        LevelMapData.Node logical = running && targetNode != null ? targetNode : currentNode;

        LevelMapData.Node best = null;
        float bestScore = 0.5f; // 夹角大于 60° 的邻居不响应，避免斜向误跳。
        foreach (LevelMapData.Node neighbor in mapData.Neighbors(logical.id))
        {
            Vector3 delta = new Vector3(neighbor.x - logical.x, neighbor.y - logical.y, 0f);
            if (delta.sqrMagnitude < 0.0001f)
                continue;
            float score = Vector2.Dot(direction, ((Vector2)delta).normalized);
            if (score > bestScore)
            {
                bestScore = score;
                best = neighbor;
            }
        }

        if (best == null)
            return;

        targetNode = best;
        running = true;
    }

    private void UpdateToken()
    {
        if (token == null)
            return;

        if (running && targetNode != null)
        {
            Vector3 destination = TokenPositionFor(targetNode);
            Vector3 previous = tokenBasePosition;
            tokenBasePosition = Vector3.MoveTowards(previous, destination, runSpeed * Time.deltaTime);

            Vector3 delta = tokenBasePosition - previous;
            if (delta.sqrMagnitude > 0.000001f)
            {
                // 水平移动时侧身，垂直移动时面向镜头；跑动时轻微跳跃。
                float targetYaw = Mathf.Abs(delta.x) > Mathf.Abs(delta.y)
                    ? (delta.x > 0f ? -90f : 90f)
                    : 0f;
                float yaw = Mathf.MoveTowardsAngle(token.eulerAngles.y, targetYaw, 540f * Time.deltaTime);
                token.rotation = Quaternion.Euler(0f, yaw, 0f);

                runPhase += Time.deltaTime * 12f;
            }

            // 跳跃只是视觉偏移，不参与到达判定。
            float bob = running ? Mathf.Abs(Mathf.Sin(runPhase)) * 0.12f : 0f;
            token.position = tokenBasePosition + new Vector3(0f, bob, 0f);

            if ((tokenBasePosition - destination).sqrMagnitude < 0.0001f)
            {
                tokenBasePosition = destination;
                token.position = destination;
                currentNode = targetNode;
                targetNode = null;
                running = false;
                RefreshCurrentNode();
            }
        }
    }

    private void HandleConfirmInput()
    {
        bool confirm = false;
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
            confirm |= keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame;
        Gamepad gamepad = Gamepad.current;
        if (gamepad != null)
            confirm |= gamepad.buttonSouth.wasPressedThisFrame;

        if (!confirm || running)
            return;

        LevelManager manager = LevelManager.Instance;
        if (manager == null)
        {
            Debug.LogError("[LevelSelect] LevelManager 不存在，无法进入关卡。", this);
            return;
        }

        if (hintLabel != null)
            hintLabel.text = $"正在进入 {currentNode.name} …";
        manager.StartLevel(currentNode.levelId);
    }

    private Vector3 TokenPositionFor(LevelMapData.Node node)
    {
        return new Vector3(node.x, node.y, 0f) + tokenOffset;
    }

    private void UpdateCamera()
    {
        if (mapCamera == null || token == null)
            return;
        Vector3 target = new Vector3(tokenBasePosition.x, tokenBasePosition.y - tokenOffset.y, -10f);
        mapCamera.transform.position = Vector3.Lerp(mapCamera.transform.position, target,
            1f - Mathf.Exp(-cameraFollowSpeed * Time.deltaTime));
    }
}