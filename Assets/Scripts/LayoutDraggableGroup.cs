using UnityEngine;

/// <summary>
/// 挂在 OreUI 父物体上：编辑模式下拖动父物体（点到子物体也会拖父级），绿框标出碰撞箱。
/// 非编辑模式关闭父碰撞箱，避免挡住子按钮。
/// </summary>
[AddComponentMenu("Tetris/Layout Draggable Group")]
public class LayoutDraggableGroup : MonoBehaviour
{
    public static bool IsAnyDragging => _dragTarget != null;

    private static LayoutDraggableGroup _dragTarget;
    private static bool _pointerWasHeld;
    private static int _activeTouchId = -1;
    private static bool _ignoreMouseUntilRelease;

    [Header("拖动")]
    [ChineseLabel("拖动摄像机")]
    [SerializeField] private Camera dragCamera;

    [Header("存档")]
    [ChineseLabel("存档键名(可空=用层级路径)")]
    [SerializeField] private string layoutSaveKey;

    [Header("描边")]
    [ChineseLabel("描边颜色")]
    [SerializeField] private Color outlineColor = Color.green;

    [ChineseLabel("描边宽度")]
    [SerializeField, Min(0.001f)] private float outlineWidth = 0.06f;

    [ChineseLabel("描边排序层")]
    [SerializeField] private string outlineSortingLayer = "Default";

    [ChineseLabel("描边排序顺序")]
    [SerializeField] private int outlineSortingOrder = 200;

    private Collider _collider3D;
    private Collider2D _collider2D;
    private Collider[] _childColliders3D;
    private Collider2D[] _childColliders2D;
    private LineRenderer _outline;
    private Vector3 _grabOffset;
    private bool _allowEditModeSave;
    private bool _loadedSavedPosition;
    private Vector3 _sceneLocalPosition;

    private void Awake()
    {
        if (dragCamera == null)
            dragCamera = Camera.main;
        _sceneLocalPosition = transform.localPosition;
        CacheColliders();
        EnsureOutline();
        SetOutlineVisible(false);
        // 进入 Play 时强制退出编辑，避免 Domain Reload 关闭时残留编辑态
        if (LayoutEditMode.IsEditing)
            LayoutEditMode.SetEditing(false);
    }

    private void Start()
    {
        LoadSavedPosition();
        _allowEditModeSave = true;
    }

    private void OnEnable()
    {
        LayoutEditMode.Changed += OnLayoutEditModeChanged;
        // 首次启用只同步碰撞/描边，不写存档（避免盖掉尚未加载的存档）
        ApplyEditMode(LayoutEditMode.IsEditing, saveWhenLeaving: false);
    }

    private void OnDisable()
    {
        LayoutEditMode.Changed -= OnLayoutEditModeChanged;
        if (_dragTarget == this)
            StopDrag();
        SetChildCollidersEnabled(true);
        SetColliderEnabled(false);
        SetOutlineVisible(false);
    }

    private void OnLayoutEditModeChanged(bool editing)
    {
        ApplyEditMode(editing, saveWhenLeaving: true);
    }

    private void Update()
    {
        bool held = ReadPointerHeld();

        if (!LayoutEditMode.IsEditing)
        {
            if (_dragTarget == this)
                StopDrag();
            // 仅由第一个活跃组推进边沿，避免多组把边沿冲掉
            SyncPointerEdge(held);
            return;
        }

        // 任意松手都结束拖动（不依赖 OnMouseUp / 是否仍在碰撞箱内）
        if (_dragTarget != null && !held)
            _dragTarget.StopDrag();

        if (_dragTarget == this && held)
            transform.position = PointerWorldOnPlane() + _grabOffset;

        // 按下沿：全局只挑一次
        if (held && !_pointerWasHeld && _dragTarget == null)
        {
            LayoutDraggableGroup picked = PickGroupUnderPointer();
            if (picked != null)
                picked.BeginDrag();
        }

        SyncPointerEdge(held);
    }

    private void LateUpdate()
    {
        if (LayoutEditMode.IsEditing)
            RefreshOutlineShape();
    }

    /// <summary>所有实例都会调用；结果一致，用作全局边沿。</summary>
    private static void SyncPointerEdge(bool held)
    {
        _pointerWasHeld = held;
    }

    private void ApplyEditMode(bool editing, bool saveWhenLeaving)
    {
        if (!editing && _dragTarget == this)
            StopDrag();
        SetColliderEnabled(editing);
        // 编辑时关掉子碰撞箱，避免 OnMouse / 点选抢事件；只靠父级碰撞箱拖动
        SetChildCollidersEnabled(!editing);
        SetOutlineVisible(editing);
        if (editing)
            RefreshOutlineShape();
        else if (saveWhenLeaving && _allowEditModeSave)
            SavePosition();
    }

    private void BeginDrag()
    {
        _dragTarget = this;
        Vector3 world = PointerWorldOnPlane();
        _grabOffset = transform.position - world;
        SetOutlineVisible(true);
        RefreshOutlineShape();
    }

    private void StopDrag()
    {
        bool wasDragging = _dragTarget == this;
        if (wasDragging)
            _dragTarget = null;
        SetOutlineVisible(LayoutEditMode.IsEditing);
        if (wasDragging)
            SavePosition();
    }

    /// <summary>
    /// 存档键必须以层级路径区分。
    /// 场景里多个组曾都填「Oreui」，若只用该字符串会读到同一坐标而重叠。
    /// </summary>
    private string ResolveSaveKey()
    {
        string path = BuildHierarchyPath(transform);
        if (string.IsNullOrWhiteSpace(layoutSaveKey))
            return path;

        string custom = layoutSaveKey.Trim();
        // 自定义段仅作附加，绝不单独作为键（防止多组填成同一个 Oreui）
        if (string.Equals(custom, gameObject.name, System.StringComparison.OrdinalIgnoreCase))
            return path;

        return path + "|" + custom;
    }

    private static string BuildHierarchyPath(Transform t)
    {
        if (t == null)
            return "Unknown";

        var parts = new System.Collections.Generic.List<string>(8);
        while (t != null)
        {
            parts.Add(t.name);
            t = t.parent;
        }

        parts.Reverse();
        return string.Join("/", parts);
    }

    private void LoadSavedPosition()
    {
        if (_loadedSavedPosition)
            return;
        _loadedSavedPosition = true;
        LayoutPositionStore.TryLoad(ResolveSaveKey(), transform, _sceneLocalPosition);
    }

    private void SavePosition()
    {
        LayoutPositionStore.Save(ResolveSaveKey(), transform);
    }

    /// <summary>场景初始 localPosition（Awake 时从场景记录，早于存档加载）。</summary>
    public Vector3 SceneLocalPosition => _sceneLocalPosition;

    /// <summary>恢复为场景初始布局，并删除该组本地存档。</summary>
    public void ResetToSceneLayout()
    {
        if (_dragTarget == this)
            _dragTarget = null;

        transform.localPosition = _sceneLocalPosition;
        LayoutPositionStore.Delete(ResolveSaveKey());

        if (LayoutEditMode.IsEditing)
        {
            SetOutlineVisible(true);
            RefreshOutlineShape();
        }
    }

    /// <summary>全部 OreUI 可拖组恢复为场景初始布局。</summary>
    public static void ResetAllToSceneLayout()
    {
        LayoutDraggableGroup[] groups = FindObjectsOfType<LayoutDraggableGroup>();
        for (int i = 0; i < groups.Length; i++)
        {
            if (groups[i] != null)
                groups[i].ResetToSceneLayout();
        }
    }

    /// <summary>
    /// 触摸手势优先；触摸结束后忽略合成的鼠标按下，直到鼠标真正松开。
    /// 避免第一次拖完后 GetMouseButton(0) 仍为 true，导致无法再出现“按下沿”。
    /// </summary>
    private static bool ReadPointerHeld()
    {
        if (_activeTouchId >= 0)
        {
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch t = Input.GetTouch(i);
                if (t.fingerId != _activeTouchId)
                    continue;

                if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
                {
                    _activeTouchId = -1;
                    _ignoreMouseUntilRelease = true;
                    return false;
                }

                return true;
            }

            // 手指记录丢失
            _activeTouchId = -1;
            _ignoreMouseUntilRelease = true;
            return false;
        }

        if (Input.touchCount > 0)
        {
            Touch t = Input.GetTouch(0);
            if (t.phase == TouchPhase.Began ||
                t.phase == TouchPhase.Moved ||
                t.phase == TouchPhase.Stationary)
            {
                _activeTouchId = t.fingerId;
                _ignoreMouseUntilRelease = false;
                return true;
            }

            if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
            {
                _ignoreMouseUntilRelease = true;
                return false;
            }
        }

        if (_ignoreMouseUntilRelease)
        {
            if (!Input.GetMouseButton(0))
                _ignoreMouseUntilRelease = false;
            return false;
        }

        return Input.GetMouseButton(0);
    }

    private static Vector3 PointerScreenPosition()
    {
        if (_activeTouchId >= 0)
        {
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch t = Input.GetTouch(i);
                if (t.fingerId == _activeTouchId)
                    return t.position;
            }
        }

        if (Input.touchCount > 0)
            return Input.GetTouch(0).position;

        return Input.mousePosition;
    }

    private LayoutDraggableGroup PickGroupUnderPointer()
    {
        Camera cam = dragCamera != null ? dragCamera : Camera.main;
        if (cam == null)
            return null;

        Vector3 screen = PointerScreenPosition();
        Vector2 world2D = ScreenToWorld2D(cam, screen);

        var filter = new ContactFilter2D
        {
            useTriggers = true,
            useDepth = false,
            useLayerMask = false,
        };
        Collider2D[] hit2D = new Collider2D[16];
        int count = Physics2D.OverlapPoint(world2D, filter, hit2D);

        LayoutDraggableGroup best2D = null;
        int bestOrder = int.MinValue;
        for (int i = 0; i < count; i++)
        {
            Collider2D col = hit2D[i];
            if (col == null)
                continue;

            var btn = col.GetComponentInParent<GameControlButton>();
            if (IsLayoutEditChrome(btn))
                return null;

            var group = col.GetComponentInParent<LayoutDraggableGroup>();
            if (group == null || !group.isActiveAndEnabled)
                continue;

            int order = 0;
            var sr = col.GetComponentInParent<SpriteRenderer>();
            if (sr != null)
                order = sr.sortingOrder;

            if (best2D == null || order >= bestOrder)
            {
                best2D = group;
                bestOrder = order;
            }
        }

        if (best2D != null)
            return best2D;

        Ray ray = cam.ScreenPointToRay(screen);
        if (!Physics.Raycast(ray, out RaycastHit hit, 5000f))
            return null;

        var btn3 = hit.collider.GetComponentInParent<GameControlButton>();
        if (IsLayoutEditChrome(btn3))
            return null;

        return hit.collider.GetComponentInParent<LayoutDraggableGroup>();
    }

    private static bool IsLayoutEditChrome(GameControlButton btn)
    {
        if (btn == null)
            return false;

        GameControlButton.ActionType action = btn.Action;
        return action == GameControlButton.ActionType.ToggleLayoutEdit ||
               action == GameControlButton.ActionType.ToggleOreuiVisibility;
    }

    private static Vector2 ScreenToWorld2D(Camera cam, Vector3 screen)
    {
        float depth = Mathf.Abs(cam.transform.position.z);
        if (depth < 0.01f)
            depth = 10f;
        screen.z = depth;
        Vector3 world = cam.ScreenToWorldPoint(screen);
        return new Vector2(world.x, world.y);
    }

    private void CacheColliders()
    {
        _collider3D = GetComponent<Collider>();
        _collider2D = GetComponent<Collider2D>();
        _childColliders3D = GetComponentsInChildren<Collider>(true);
        _childColliders2D = GetComponentsInChildren<Collider2D>(true);
    }

    private void SetColliderEnabled(bool enabled)
    {
        CacheColliders();
        if (_collider3D != null)
            _collider3D.enabled = enabled;
        if (_collider2D != null)
            _collider2D.enabled = enabled;
    }

    private void SetChildCollidersEnabled(bool enabled)
    {
        CacheColliders();

        if (_childColliders2D != null)
        {
            for (int i = 0; i < _childColliders2D.Length; i++)
            {
                Collider2D c = _childColliders2D[i];
                if (c == null || c == _collider2D)
                    continue;
                c.enabled = enabled;
            }
        }

        if (_childColliders3D != null)
        {
            for (int i = 0; i < _childColliders3D.Length; i++)
            {
                Collider c = _childColliders3D[i];
                if (c == null || c == _collider3D)
                    continue;
                c.enabled = enabled;
            }
        }
    }

    private void EnsureOutline()
    {
        if (_outline != null)
            return;

        Transform existing = transform.Find("LayoutEditOutline");
        GameObject go;
        if (existing != null)
        {
            go = existing.gameObject;
            _outline = go.GetComponent<LineRenderer>();
        }
        else
        {
            go = new GameObject("LayoutEditOutline");
            go.transform.SetParent(transform, false);
            _outline = go.AddComponent<LineRenderer>();
        }

        if (_outline == null)
            _outline = go.AddComponent<LineRenderer>();

        _outline.useWorldSpace = true;
        _outline.loop = true;
        _outline.positionCount = 4;
        _outline.startWidth = outlineWidth;
        _outline.endWidth = outlineWidth;
        _outline.numCornerVertices = 0;
        _outline.numCapVertices = 0;
        _outline.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _outline.receiveShadows = false;

        Shader shader = Shader.Find("Sprites/Default");
        if (shader != null)
            _outline.material = new Material(shader);

        _outline.startColor = outlineColor;
        _outline.endColor = outlineColor;
        _outline.sortingOrder = outlineSortingOrder;
        if (!string.IsNullOrEmpty(outlineSortingLayer))
            _outline.sortingLayerName = outlineSortingLayer;
    }

    private void SetOutlineVisible(bool visible)
    {
        EnsureOutline();
        if (_outline != null)
            _outline.enabled = visible;
    }

    private void RefreshOutlineShape()
    {
        EnsureOutline();
        if (_outline == null)
            return;

        _outline.startWidth = outlineWidth;
        _outline.endWidth = outlineWidth;
        _outline.startColor = outlineColor;
        _outline.endColor = outlineColor;

        if (!TryGetColliderWorldRect(out float minX, out float maxX, out float minY, out float maxY))
            return;

        float z = transform.position.z;
        _outline.positionCount = 4;
        _outline.SetPosition(0, new Vector3(minX, minY, z));
        _outline.SetPosition(1, new Vector3(maxX, minY, z));
        _outline.SetPosition(2, new Vector3(maxX, maxY, z));
        _outline.SetPosition(3, new Vector3(minX, maxY, z));
    }

    private bool TryGetColliderWorldRect(
        out float minX,
        out float maxX,
        out float minY,
        out float maxY)
    {
        minX = maxX = minY = maxY = 0f;
        CacheColliders();

        if (_collider2D != null && _collider2D.enabled)
        {
            Bounds b = _collider2D.bounds;
            minX = b.min.x;
            maxX = b.max.x;
            minY = b.min.y;
            maxY = b.max.y;
            return true;
        }

        if (_collider3D != null && _collider3D.enabled)
        {
            Bounds b = _collider3D.bounds;
            minX = b.min.x;
            maxX = b.max.x;
            minY = b.min.y;
            maxY = b.max.y;
            return true;
        }

        return false;
    }

    private Vector3 PointerWorldOnPlane()
    {
        Camera cam = dragCamera != null ? dragCamera : Camera.main;
        if (cam == null)
            return transform.position;

        Vector3 screen = PointerScreenPosition();
        float depth = Mathf.Abs(cam.transform.position.z - transform.position.z);
        if (depth < 0.01f)
            depth = Mathf.Abs(cam.transform.position.z);
        if (depth < 0.01f)
            depth = 10f;
        screen.z = depth;
        Vector3 world = cam.ScreenToWorldPoint(screen);
        world.z = transform.position.z;
        return world;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (outlineWidth < 0.001f)
            outlineWidth = 0.001f;
        if (GetComponent<Collider>() == null && GetComponent<Collider2D>() == null)
            Debug.LogWarning("LayoutDraggableGroup 需要 Collider 或 Collider2D。", this);
    }
#endif
}
