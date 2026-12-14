using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 音量页 Icon：蓄力 0°→60°、底部黑色蒙版随蓄力增高；蓄满后再按住一段时间左右摇晃；松手抛物线飞出 Thumb。
/// </summary>
[AddComponentMenu("Tetris/Volume Icon Hold Adjust")]
public class VolumeIconHoldAdjust : MonoBehaviour
{
    private const int MousePointerId = -1;

    private static readonly List<VolumeIconHoldAdjust> ActiveIcons = new List<VolumeIconHoldAdjust>();
    private static readonly Dictionary<int, VolumeIconHoldAdjust> PointerOwners =
        new Dictionary<int, VolumeIconHoldAdjust>();
    private static bool IgnoreMouseUntilRelease;

    [Header("通道")]
    [ChineseLabel("音量通道")]
    [SerializeField] private VolumeChannel channel = VolumeChannel.Master;

    [Header("长按调音")]
    [Tooltip("由 VolumePanel 的「升到最大所需秒数」下发，勿在 Icon 上单独改")]
    [SerializeField, Min(0.05f)] private float secondsToMax = 2f;

    [Header("抛物线发射")]
    [ChineseLabel("飞行时长(秒)")]
    [SerializeField, Min(0.05f)] private float flightDuration = 0.55f;

    [ChineseLabel("控制点距离比例")]
    [Tooltip("控制点沿发射方向的距离 = 起点到终点距离 × 该比例")]
    [SerializeField, Min(0.05f)] private float controlDistanceFactor = 0.55f;

    [ChineseLabel("蓄力起始角")]
    [Tooltip("刚按下时相对静止姿态的转角（度）")]
    [SerializeField] private float chargeAngleStartDeg;

    [ChineseLabel("蓄力满角")]
    [Tooltip("蓄满时相对静止姿态的转角（度），逆时针为正")]
    [SerializeField] private float chargeAngleFullDeg = 60f;

    [ChineseLabel("蓄力角逆时针转")]
    [SerializeField] private bool chargeAngleCounterClockwise = true;

    [ChineseLabel("Icon瞄准角偏移")]
    [SerializeField] private float aimSpriteAngleOffset;

    [ChineseLabel("飞行曲线")]
    [SerializeField] private AnimationCurve flightCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("蓄力变黑")]
    [ChineseLabel("启用底部变黑")]
    [SerializeField] private bool enableChargeBlackFill = true;

    [Tooltip("由 VolumePanel 的「变黑全覆盖秒数」下发，勿在 Icon 上单独改")]
    [SerializeField, Min(0.05f)] private float chargeBlackFullSeconds = 2f;

    [ChineseLabel("黑色贴图")]
    [Tooltip("为空则用 Icon 同款贴图并染黑")]
    [SerializeField] private Sprite chargeBlackSprite;

    [ChineseLabel("黑色颜色")]
    [SerializeField] private Color chargeBlackColor = new Color(0f, 0f, 0f, 0.92f);

    [ChineseLabel("蓄满等待透明度")]
    [Tooltip("蓄满后再按住的等待时间内，黑色层透明度从「黑色颜色」渐变到该值；开始摇晃后也保持")]
    [SerializeField, Range(0f, 1f)] private float overchargeBlackAlpha = 1f;

    [Header("蓄满摇晃")]
    [ChineseLabel("蓄满后再按多久开始摇(秒)")]
    [SerializeField, Min(0f)] private float overchargeShakeDelay = 0.5f;

    [ChineseLabel("左右摇晃幅度")]
    [SerializeField, Min(0f)] private float shakeAmplitude = 0.06f;

    [ChineseLabel("左右摇晃频率")]
    [SerializeField, Min(0.1f)] private float shakeFrequency = 18f;

    [Header("Box")]
    [ChineseLabel("碰撞盒")]
    [SerializeField] private BoxCollider2D hitBox;

    [ChineseLabel("碰撞尺寸(本地)")]
    [SerializeField] private Vector2 boxSize = new Vector2(0.45f, 0.45f);

    [ChineseLabel("生成可见方框")]
    [SerializeField] private bool createVisualBox;

    [ChineseLabel("方框精灵")]
    [SerializeField] private Sprite boxSprite;

    [ChineseLabel("方框颜色")]
    [SerializeField] private Color boxColor = new Color(1f, 1f, 1f, 0.85f);

    [ChineseLabel("方框排序")]
    [SerializeField] private int boxSortingOrder = 29;

    [ChineseLabel("方框缩放")]
    [SerializeField] private Vector3 boxLocalScale = new Vector3(1.15f, 1.15f, 1f);

    [Header("引用")]
    [ChineseLabel("可见方框")]
    [SerializeField] private Transform visualBox;

    [Header("调试")]
    [ChineseLabel("输出调试日志")]
    [SerializeField] private bool debugLog;

    public void SetDebugLog(bool enabled) => debugLog = enabled;

    private bool _holding;
    private float _pressStartUnscaled;
    private float _volumeAtPress;
    private float _aimAngleRad;
    private Quaternion _iconRestLocalRotation = Quaternion.identity;
    private Vector3 _iconRestLocalPosition = Vector3.zero;
    private bool _iconRestCaptured;
    private Coroutine _flightRoutine;
    private GameObject _flyingThumb;

    private Transform _chargeRoot;
    private SpriteMask _chargeMask;
    private SpriteRenderer _chargeBlackRenderer;
    private Transform _chargeMaskTransform;
    private Vector3 _chargeMaskBaseScale = Vector3.one;
    private float _chargeMaskFullHeight = 1f;
    private bool _shaking;
    private float _reachedMaxUnscaled = -1f;
    private bool _tearingDown;
    private bool _debugLoggedVolumeFull;
    private bool _debugLoggedBlackFull;

    private static Sprite _unitSprite;

    public VolumeChannel Channel => channel;

    /// <summary>运行时给 VolumePanel 下三行 Icon 补齐长按调音组件。</summary>
    public static void EnsureUnder(
        Transform panelRoot,
        float secondsToMaxVolume = 2f,
        float chargeBlackFullSeconds = 2f,
        bool enableDebugLog = false)
    {
        if (panelRoot == null)
            return;

        EnsureRowIcon(panelRoot, "Row_Master", VolumeChannel.Master, secondsToMaxVolume, chargeBlackFullSeconds, enableDebugLog);
        EnsureRowIcon(panelRoot, "Row_Bgm", VolumeChannel.Bgm, secondsToMaxVolume, chargeBlackFullSeconds, enableDebugLog);
        EnsureRowIcon(panelRoot, "Row_Sfx", VolumeChannel.Sfx, secondsToMaxVolume, chargeBlackFullSeconds, enableDebugLog);
    }

    private static void EnsureRowIcon(
        Transform panelRoot,
        string rowName,
        VolumeChannel channel,
        float secondsToMaxVolume,
        float chargeBlackFullSeconds,
        bool enableDebugLog)
    {
        Transform row = panelRoot.Find(rowName);
        if (row == null)
            return;

        Transform icon = row.Find("Icon");
        if (icon == null)
            return;

        VolumeIconHoldAdjust adjust = icon.GetComponent<VolumeIconHoldAdjust>();
        if (adjust == null)
            adjust = icon.gameObject.AddComponent<VolumeIconHoldAdjust>();

        adjust.SetDebugLog(enableDebugLog);
        adjust.Configure(channel, secondsToMaxVolume, chargeBlackFullSeconds);
        if (enableDebugLog)
        {
            adjust.Log(
                $"已绑定 | 面板下发 升满={secondsToMaxVolume:F2}s 变黑={chargeBlackFullSeconds:F2}s " +
                $"→ 生效 升满={adjust.secondsToMax:F2}s 变黑={adjust.chargeBlackFullSeconds:F2}s " +
                $"| go={adjust.gameObject.name}");
        }
    }

    public void Configure(
        VolumeChannel volumeChannel,
        float secondsToMaxVolume = -1f,
        float blackFullSeconds = -1f)
    {
        float beforeMax = secondsToMax;
        float beforeBlack = chargeBlackFullSeconds;
        channel = volumeChannel;
        if (secondsToMaxVolume > 0f)
            secondsToMax = Mathf.Max(0.05f, secondsToMaxVolume);
        if (blackFullSeconds > 0f)
            chargeBlackFullSeconds = Mathf.Max(0.05f, blackFullSeconds);
        EnsureBox();

        if (debugLog)
        {
            Log(
                $"Configure | 通道={channel} | 升满 {beforeMax:F2}→{secondsToMax:F2}s (入参={secondsToMaxVolume:F2}) | " +
                $"变黑 {beforeBlack:F2}→{chargeBlackFullSeconds:F2}s (入参={blackFullSeconds:F2})");
        }
    }

    private void Awake()
    {
        EnsureBox();
    }

    private void OnEnable()
    {
        _tearingDown = false;
        if (!ActiveIcons.Contains(this))
            ActiveIcons.Add(this);
        VolumeSettingsMode.Changed += OnVolumeSettingsModeChanged;
        EnsureBox();
        SyncColliderEnabled(VolumeSettingsMode.IsOpen);
    }

    private void OnDisable()
    {
        _tearingDown = true;
        ActiveIcons.Remove(this);
        VolumeSettingsMode.Changed -= OnVolumeSettingsModeChanged;
        ReleaseAllPointersFor(this);
        // 禁用过程中禁止创建/挂载子物体
        EndHold(applyFinal: false);
        CancelFlightAndShowThumb(allowCreateChargeVisuals: false);
    }

    private void OnDestroy()
    {
        _tearingDown = true;
        if (_flightRoutine != null)
        {
            StopCoroutine(_flightRoutine);
            _flightRoutine = null;
        }

        DestroyFlyingThumb();
        DestroyChargeVisuals();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        secondsToMax = Mathf.Max(0.05f, secondsToMax);
        chargeBlackFullSeconds = Mathf.Max(0.05f, chargeBlackFullSeconds);
        flightDuration = Mathf.Max(0.05f, flightDuration);
        controlDistanceFactor = Mathf.Max(0.05f, controlDistanceFactor);
        overchargeShakeDelay = Mathf.Max(0f, overchargeShakeDelay);
        shakeAmplitude = Mathf.Max(0f, shakeAmplitude);
        shakeFrequency = Mathf.Max(0.1f, shakeFrequency);
        if (boxSize.x < 0.01f)
            boxSize.x = 0.01f;
        if (boxSize.y < 0.01f)
            boxSize.y = 0.01f;
        if (flightCurve == null || flightCurve.length == 0)
            flightCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        if (hitBox != null)
        {
            hitBox.size = boxSize;
            hitBox.offset = Vector2.zero;
        }
    }
#endif

    private void OnVolumeSettingsModeChanged(bool open)
    {
        SyncColliderEnabled(open);
        if (!open)
        {
            EndHold(applyFinal: false);
            CancelFlightAndShowThumb(allowCreateChargeVisuals: false);
        }
    }

    private void CancelFlightAndShowThumb(bool allowCreateChargeVisuals = true)
    {
        if (_flightRoutine != null)
        {
            StopCoroutine(_flightRoutine);
            _flightRoutine = null;
        }

        DestroyFlyingThumb();
        _shaking = false;
        _reachedMaxUnscaled = -1f;
        RestoreIconPose();
        SetChargeFill(0f, allowCreateChargeVisuals);
        SetRowThumbVisible(true);
    }

    private void SyncColliderEnabled(bool enabled)
    {
        EnsureBox();
        if (hitBox != null)
            hitBox.enabled = enabled;
    }

    /// <summary>由 GameUI 在音量设置打开时每帧调用。</summary>
    public static void ProcessPointerInput(Camera camera)
    {
        if (camera == null)
            camera = Camera.main;
        if (camera == null || ActiveIcons.Count == 0)
            return;

        if (!VolumeSettingsMode.IsOpen)
        {
            CancelAllInteraction();
            return;
        }

        // 音量页打开时强制保证 Icon 可点（避免被 Panel 列表漏掉后一直禁用）
        for (int i = 0; i < ActiveIcons.Count; i++)
        {
            VolumeIconHoldAdjust icon = ActiveIcons[i];
            if (icon != null)
                icon.SyncColliderEnabled(true);
        }

        for (int i = 0; i < Input.touchCount; i++)
        {
            Touch touch = Input.GetTouch(i);
            if (touch.phase == TouchPhase.Began)
                BeginPointer(camera, touch.fingerId, touch.position);
            else if (touch.phase == TouchPhase.Moved || touch.phase == TouchPhase.Stationary)
                TickHoldPose(touch.fingerId);
            else if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
                EndPointer(touch.fingerId);
        }

        if (Input.touchCount > 0)
        {
            IgnoreMouseUntilRelease = true;
            return;
        }

        if (IgnoreMouseUntilRelease)
        {
            if (!Input.GetMouseButton(0))
                IgnoreMouseUntilRelease = false;
            return;
        }

        if (Input.GetMouseButtonDown(0))
            BeginPointer(camera, MousePointerId, Input.mousePosition);

        if (Input.GetMouseButton(0))
            TickHoldPose(MousePointerId);

        if (Input.GetMouseButtonUp(0))
            EndPointer(MousePointerId);
    }

    /// <summary>退出音量设置时取消全部长按。</summary>
    public static void CancelAllInteraction() => ClearAllHolds();

    private static void ClearAllHolds()
    {
        if (PointerOwners.Count == 0)
            return;

        foreach (KeyValuePair<int, VolumeIconHoldAdjust> pair in PointerOwners)
        {
            if (pair.Value != null)
                pair.Value.EndHold(applyFinal: false);
        }

        PointerOwners.Clear();
    }

    public void EnsureBox()
    {
        if (hitBox == null)
            hitBox = GetComponent<BoxCollider2D>();
        if (hitBox == null)
            hitBox = gameObject.AddComponent<BoxCollider2D>();

        SpriteRenderer iconSr = GetComponent<SpriteRenderer>();
        if (iconSr != null && iconSr.sprite != null)
        {
            Vector2 spriteSize = iconSr.sprite.bounds.size;
            boxSize = new Vector2(
                Mathf.Max(boxSize.x, spriteSize.x * 2f),
                Mathf.Max(boxSize.y, spriteSize.y * 2f));
        }

        hitBox.size = boxSize;
        hitBox.offset = Vector2.zero;

        if (!createVisualBox)
            return;

        if (visualBox == null)
        {
            Transform existing = transform.Find("Box");
            if (existing != null)
                visualBox = existing;
            else
            {
                visualBox = new GameObject("Box").transform;
                visualBox.SetParent(transform, false);
                visualBox.SetAsFirstSibling();
            }
        }

        visualBox.localPosition = Vector3.zero;
        visualBox.localRotation = Quaternion.identity;
        visualBox.localScale = boxLocalScale;

        SpriteRenderer boxSr = visualBox.GetComponent<SpriteRenderer>();
        if (boxSr == null)
            boxSr = visualBox.gameObject.AddComponent<SpriteRenderer>();

        if (boxSprite != null)
            boxSr.sprite = boxSprite;

        boxSr.color = boxColor;
        boxSr.sortingOrder = boxSortingOrder;
    }

    private static void BeginPointer(Camera camera, int pointerId, Vector2 screenPosition)
    {
        if (PointerOwners.ContainsKey(pointerId))
            return;

        Vector2 world2D = ScreenToWorld2D(camera, screenPosition);
        VolumeIconHoldAdjust icon = HitTestIcon(world2D);
        if (icon == null || !icon.isActiveAndEnabled)
        {
            LogAny($"未命中 Icon | screen={screenPosition} world={world2D} | 音量页打开={VolumeSettingsMode.IsOpen} | ActiveIcons={ActiveIcons.Count}");
            return;
        }

        PointerOwners[pointerId] = icon;
        icon.BeginHold();
        icon.RefreshLaunchPose();
        icon.Log($"命中 | pointer={pointerId} | 通道={icon.channel} | world={world2D}");
    }

    private static void TickHoldPose(int pointerId)
    {
        if (!PointerOwners.TryGetValue(pointerId, out VolumeIconHoldAdjust icon) || icon == null)
            return;
        icon.RefreshLaunchPose();
    }

    private static void EndPointer(int pointerId)
    {
        if (!PointerOwners.TryGetValue(pointerId, out VolumeIconHoldAdjust icon))
            return;

        PointerOwners.Remove(pointerId);
        if (icon != null)
        {
            float elapsed = Time.unscaledTime - icon._pressStartUnscaled;
            icon.EndHold(applyFinal: true);
            icon.Log($"抬起 | pointer={pointerId} | 通道={icon.channel} | 按住{elapsed:F3}s | 发射角={icon._aimAngleRad * Mathf.Rad2Deg:F1}°(向右逆时针)");
        }
    }

    private static void ReleaseAllPointersFor(VolumeIconHoldAdjust icon)
    {
        if (icon == null)
            return;

        var remove = new List<int>();
        foreach (KeyValuePair<int, VolumeIconHoldAdjust> pair in PointerOwners)
        {
            if (pair.Value == icon)
                remove.Add(pair.Key);
        }

        for (int i = 0; i < remove.Count; i++)
            PointerOwners.Remove(remove[i]);
    }

    /// <summary>优先用各 Icon 自己的碰撞/包围盒判定，避免被滑条大碰撞盒抢走或 collider 被禁用。</summary>
    private static VolumeIconHoldAdjust HitTestIcon(Vector2 world2D)
    {
        VolumeIconHoldAdjust best = null;
        int bestOrder = int.MinValue;

        for (int i = 0; i < ActiveIcons.Count; i++)
        {
            VolumeIconHoldAdjust icon = ActiveIcons[i];
            if (icon == null || !icon.isActiveAndEnabled)
                continue;

            icon.EnsureBox();
            if (!icon.ContainsWorldPoint(world2D))
                continue;

            int order = icon.ResolveSortOrder();
            if (best == null || order >= bestOrder)
            {
                best = icon;
                bestOrder = order;
            }
        }

        return best;
    }

    private bool ContainsWorldPoint(Vector2 world2D)
    {
        if (hitBox != null)
        {
            // 即使 collider 被禁用，也用世界包围盒判断
            Bounds b = hitBox.bounds;
            b.Expand(0.05f);
            if (b.Contains(new Vector3(world2D.x, world2D.y, b.center.z)))
                return true;
        }

        SpriteRenderer sr = GetComponent<SpriteRenderer>();
        if (sr != null)
        {
            Bounds b = sr.bounds;
            b.Expand(0.08f);
            if (b.Contains(new Vector3(world2D.x, world2D.y, b.center.z)))
                return true;
        }

        return false;
    }

    private int ResolveSortOrder()
    {
        SpriteRenderer sr = GetComponent<SpriteRenderer>();
        if (sr != null)
            return sr.sortingOrder;
        return boxSortingOrder;
    }

    private static Vector2 ScreenToWorld2D(Camera camera, Vector2 screenPosition)
    {
        float depth = Mathf.Abs(camera.transform.position.z);
        if (depth < 0.01f)
            depth = 10f;
        Vector3 world = camera.ScreenToWorldPoint(new Vector3(screenPosition.x, screenPosition.y, depth));
        return new Vector2(world.x, world.y);
    }

    private void BeginHold()
    {
        SyncSettingsFromPanel();
        _holding = true;
        _pressStartUnscaled = Time.unscaledTime;
        _volumeAtPress = ReadVolume();
        _reachedMaxUnscaled = -1f;
        _shaking = false;
        _debugLoggedVolumeFull = false;
        _debugLoggedBlackFull = false;
        CaptureIconRestPose();
        EnsureChargeVisuals();
        SetChargeFill(0f);
        SetRowThumbVisible(false);
        HideBottomText();
        RefreshLaunchPose();
        Log(
            $"按下 | 通道={channel} | 当前音量={_volumeAtPress:F3} | " +
            $"升满秒数={secondsToMax:F2} | 变黑全覆盖秒数={chargeBlackFullSeconds:F2} | " +
            $"启用变黑={enableChargeBlackFill} | mask高={_chargeMaskFullHeight:F3}");
    }

    /// <summary>每次按下前从 VolumePanel 拉最新时长，避免改面板后仍用旧值。</summary>
    private void SyncSettingsFromPanel()
    {
        VolumePanelElement panel = GetComponentInParent<VolumePanelElement>();
        if (panel == null)
            return;

        float newMax = panel.IconSecondsToMax;
        float newBlack = panel.IconChargeBlackFullSeconds;
        bool newDebug = panel.IconDebugLog;

        if (debugLog || newDebug)
        {
            Debug.Log(
                $"[VolumeIconHold][{name}/{channel}] 同步面板 | 升满 {secondsToMax:F2}→{newMax:F2}s | " +
                $"变黑 {chargeBlackFullSeconds:F2}→{newBlack:F2}s",
                this);
        }

        secondsToMax = newMax;
        chargeBlackFullSeconds = newBlack;
        debugLog = newDebug;
    }

    /// <summary>
    /// 按住时：更新蓄力角、底部变黑蒙版；蓄满并再按住一段时间后左右摇晃。
    /// </summary>
    private void RefreshLaunchPose()
    {
        if (!_holding)
            return;

        float charge = GetChargeProgress();
        float black = GetBlackFillProgress();
        float elapsed = GetHoldElapsed();
        _aimAngleRad = ComputeChargeAimAngleRad(charge);
        UpdateOverchargeShake(charge);
        SetChargeFill(black);
        ApplyIconAimRotation();
        ApplyIconShakePosition();

        if (!debugLog)
            return;

        if (!_debugLoggedVolumeFull && charge >= 0.999f)
        {
            _debugLoggedVolumeFull = true;
            Log($"里程碑 | 音量蓄满 @ {elapsed:F3}s（配置升满={secondsToMax:F2}s）");
        }

        if (!_debugLoggedBlackFull && black >= 0.999f)
        {
            _debugLoggedBlackFull = true;
            float maskH = _chargeMaskTransform != null ? _chargeMaskTransform.localScale.y : -1f;
            Log(
                $"里程碑 | 变黑全覆盖 @ {elapsed:F3}s（配置变黑={chargeBlackFullSeconds:F2}s） | " +
                $"mask.y={maskH:F3}/{_chargeMaskFullHeight:F3}");
        }

        if (Time.frameCount % 15 == 0)
        {
            float maskH = _chargeMaskTransform != null ? _chargeMaskTransform.localScale.y : -1f;
            float alpha = _chargeBlackRenderer != null ? _chargeBlackRenderer.color.a : -1f;
            Log(
                $"蓄力中 | 已按={elapsed:F2}s | 音量={charge:P0}(/{secondsToMax:F2}s) | " +
                $"变黑={black:P0}(/{chargeBlackFullSeconds:F2}s) | mask.y={maskH:F3} | α={alpha:F2} | " +
                $"角={_aimAngleRad * Mathf.Rad2Deg:F1}° | 摇晃={_shaking}");
        }
    }

    private void EndHold(bool applyFinal)
    {
        if (!_holding)
        {
            if (_flightRoutine == null)
                SetRowThumbVisible(true);
            RestoreIconPose();
            SetChargeFill(0f, allowCreate: false);
            return;
        }

        float elapsed = GetHoldElapsed();
        float charge = GetChargeProgress();
        float black = GetBlackFillProgress();
        Log(
            $"松开 | applyFinal={applyFinal} | 已按={elapsed:F2}s | 音量进度={charge:P0} | 变黑进度={black:P0} | " +
            $"升满秒数={secondsToMax:F2} | 变黑秒数={chargeBlackFullSeconds:F2}");

        _holding = false;
        _shaking = false;
        _reachedMaxUnscaled = -1f;

        if (applyFinal)
        {
            float pending = ComputePendingVolume();
            float finalCharge = Mathf.Clamp01(pending);
            _aimAngleRad = ComputeChargeAimAngleRad(finalCharge);
            ApplyIconAimRotation();
            ApplyIconShakePosition();
            transform.localPosition = _iconRestLocalPosition;
            CommitVolume(pending);
            SetChargeFill(0f);
            LaunchThumbParabola(pending);
            Log($"提交音量 | pending={pending:F3} → 通道={channel}");
        }
        else
        {
            RestoreIconPose();
            SetChargeFill(0f, allowCreate: false);
            if (_flightRoutine == null)
                SetRowThumbVisible(true);
        }
    }

    private void UpdateOverchargeShake(float charge01)
    {
        if (charge01 < 0.999f)
        {
            _reachedMaxUnscaled = -1f;
            _shaking = false;
            return;
        }

        if (_reachedMaxUnscaled < 0f)
            _reachedMaxUnscaled = Time.unscaledTime;

        float heldAtMax = Time.unscaledTime - _reachedMaxUnscaled;
        _shaking = heldAtMax >= Mathf.Max(0f, overchargeShakeDelay);
    }

    private void ApplyIconShakePosition()
    {
        if (!_iconRestCaptured)
            return;

        if (_shaking && _holding)
        {
            float wave = Mathf.Sin(Time.unscaledTime * shakeFrequency * Mathf.PI * 2f);
            float x = wave * shakeAmplitude;
            transform.localPosition = _iconRestLocalPosition + new Vector3(x, 0f, 0f);
        }
        else
        {
            transform.localPosition = _iconRestLocalPosition;
        }
    }

    private void EnsureChargeVisuals()
    {
        if (!enableChargeBlackFill)
            return;
        // 父物体正在启用/禁用时禁止 SetParent / new GameObject
        if (_tearingDown || !isActiveAndEnabled || !gameObject.activeInHierarchy)
            return;

        SpriteRenderer iconSr = GetComponent<SpriteRenderer>();
        if (iconSr == null || iconSr.sprite == null)
            return;

        if (_chargeRoot == null)
        {
            Transform existing = transform.Find("ChargeFill");
            if (existing != null)
                _chargeRoot = existing;
            else
            {
                var go = new GameObject("ChargeFill");
                _chargeRoot = go.transform;
                _chargeRoot.SetParent(transform, false);
            }

            _chargeRoot.localPosition = Vector3.zero;
            _chargeRoot.localRotation = Quaternion.identity;
            _chargeRoot.localScale = Vector3.one;
        }

        // 蒙版：底部 pivot 的白方块，高度随蓄力增长
        if (_chargeMask == null)
        {
            Transform maskT = _chargeRoot.Find("ChargeMask");
            GameObject maskGo;
            if (maskT != null)
            {
                maskGo = maskT.gameObject;
            }
            else
            {
                maskGo = new GameObject("ChargeMask");
                maskGo.transform.SetParent(_chargeRoot, false);
            }

            _chargeMaskTransform = maskGo.transform;
            _chargeMask = maskGo.GetComponent<SpriteMask>();
            if (_chargeMask == null)
                _chargeMask = maskGo.AddComponent<SpriteMask>();
            _chargeMask.sprite = GetUnitBottomPivotSprite();
            _chargeMask.alphaCutoff = 0.1f;
        }

        // 黑色贴图：与 Icon 同造型，仅在蒙版内可见
        if (_chargeBlackRenderer == null)
        {
            Transform blackT = _chargeRoot.Find("ChargeBlack");
            GameObject blackGo;
            if (blackT != null)
            {
                blackGo = blackT.gameObject;
            }
            else
            {
                blackGo = new GameObject("ChargeBlack");
                blackGo.transform.SetParent(_chargeRoot, false);
            }

            blackGo.transform.localPosition = new Vector3(0f, 0f, -0.01f);
            blackGo.transform.localRotation = Quaternion.identity;
            blackGo.transform.localScale = Vector3.one;

            _chargeBlackRenderer = blackGo.GetComponent<SpriteRenderer>();
            if (_chargeBlackRenderer == null)
                _chargeBlackRenderer = blackGo.AddComponent<SpriteRenderer>();
        }

        Sprite blackSprite = chargeBlackSprite != null ? chargeBlackSprite : iconSr.sprite;
        _chargeBlackRenderer.sprite = blackSprite;
        _chargeBlackRenderer.color = chargeBlackColor;
        _chargeBlackRenderer.sortingLayerID = iconSr.sortingLayerID;
        _chargeBlackRenderer.sortingOrder = iconSr.sortingOrder + 1;
        _chargeBlackRenderer.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;

        Bounds iconBounds = iconSr.sprite.bounds;
        float width = Mathf.Max(0.01f, iconBounds.size.x);
        float height = Mathf.Max(0.01f, iconBounds.size.y);
        float bottom = iconBounds.center.y - iconBounds.size.y * 0.5f;

        _chargeMaskFullHeight = height;
        _chargeMaskBaseScale = new Vector3(width, height, 1f);
        _chargeMaskTransform.localPosition = new Vector3(iconBounds.center.x, bottom, -0.02f);
        _chargeMaskTransform.localRotation = Quaternion.identity;
        _chargeMaskTransform.localScale = new Vector3(width, 0.0001f, 1f);

        _chargeMask.isCustomRangeActive = true;
        _chargeMask.frontSortingLayerID = iconSr.sortingLayerID;
        _chargeMask.backSortingLayerID = iconSr.sortingLayerID;
        _chargeMask.frontSortingOrder = _chargeBlackRenderer.sortingOrder;
        _chargeMask.backSortingOrder = iconSr.sortingOrder;
    }

    private void SetChargeFill(float charge01, bool allowCreate = true)
    {
        if (allowCreate && !_tearingDown && isActiveAndEnabled)
            EnsureChargeVisuals();

        float t = Mathf.Clamp01(charge01);

        if (_chargeBlackRenderer != null)
        {
            _chargeBlackRenderer.enabled = enableChargeBlackFill && t > 0.001f;
            Color c = chargeBlackColor;
            c.a = ResolveChargeBlackAlpha(t);
            _chargeBlackRenderer.color = c;
        }

        if (_chargeMaskTransform != null)
        {
            float h = Mathf.Max(0.0001f, _chargeMaskFullHeight * t);
            _chargeMaskTransform.localScale = new Vector3(_chargeMaskBaseScale.x, h, 1f);
        }

        if (_chargeMask != null)
            _chargeMask.enabled = enableChargeBlackFill && t > 0.001f;
    }

    /// <summary>
    /// 未蓄满：用黑色颜色透明度。
    /// 蓄满后的等待时间内：渐变到「蓄满等待透明度」；摇晃后保持该值。
    /// </summary>
    private float ResolveChargeBlackAlpha(float charge01)
    {
        float baseAlpha = chargeBlackColor.a;
        if (charge01 < 0.999f || _reachedMaxUnscaled < 0f)
            return baseAlpha;

        float delay = Mathf.Max(0f, overchargeShakeDelay);
        float heldAtMax = Time.unscaledTime - _reachedMaxUnscaled;
        if (delay <= 0.0001f)
            return overchargeBlackAlpha;

        float u = Mathf.Clamp01(heldAtMax / delay);
        return Mathf.Lerp(baseAlpha, overchargeBlackAlpha, u);
    }

    private void DestroyChargeVisuals()
    {
        if (_chargeRoot != null)
        {
            Destroy(_chargeRoot.gameObject);
            _chargeRoot = null;
        }
        else
        {
            Transform existing = transform != null ? transform.Find("ChargeFill") : null;
            if (existing != null)
                Destroy(existing.gameObject);
        }

        _chargeMask = null;
        _chargeMaskTransform = null;
        _chargeBlackRenderer = null;
    }

    private static Sprite GetUnitBottomPivotSprite()
    {
        if (_unitSprite != null)
            return _unitSprite;

        Texture2D tex = Texture2D.whiteTexture;
        _unitSprite = Sprite.Create(
            tex,
            new Rect(0f, 0f, tex.width, tex.height),
            new Vector2(0.5f, 0f),
            1f);
        return _unitSprite;
    }

    private float GetChargeProgress()
    {
        float duration = Mathf.Max(0.05f, secondsToMax);
        return Mathf.Clamp01(GetHoldElapsed() / duration);
    }

    /// <summary>黑色蒙版覆盖进度，由「变黑全覆盖秒数」单独控制。</summary>
    private float GetBlackFillProgress()
    {
        float duration = Mathf.Max(0.05f, chargeBlackFullSeconds);
        return Mathf.Clamp01(GetHoldElapsed() / duration);
    }

    private float GetHoldElapsed()
    {
        float elapsed = Time.unscaledTime - _pressStartUnscaled;
        return Mathf.Max(elapsed, Time.unscaledDeltaTime);
    }

    /// <summary>蓄力进度 → 相对静止姿态的转角（弧度）。起止角由 Inspector 配置。</summary>
    private float ComputeChargeAimAngleRad(float charge01)
    {
        float t = Mathf.Clamp01(charge01);
        float from = chargeAngleStartDeg;
        float to = chargeAngleFullDeg;
        float deg;
        if (chargeAngleCounterClockwise)
        {
            float delta = Mathf.Repeat(to - from, 360f);
            deg = from + delta * t;
        }
        else
        {
            deg = Mathf.LerpAngle(from, to, t);
        }

        return deg * Mathf.Deg2Rad;
    }

    private float ComputePendingVolume()
    {
        return GetChargeProgress();
    }

    private void CommitVolume(float value)
    {
        if (!VolumeSettingsMode.IsOpen)
            return;

        float before = ReadVolume();
        WriteVolume(value);
        float after = ReadVolume();
        Log($"松手写入音量 | 通道={channel} | {before:F3}→{after:F3} ({Mathf.RoundToInt(after * 100f)}%) | 动画另行飞行");
    }

    private void LaunchThumbParabola(float volume)
    {
        VolumeSlider slider = ResolveRowSlider();
        if (slider == null)
        {
            RestoreIconRotation();
            SetRowThumbVisible(true);
            return;
        }

        Vector3 start = transform.position;
        Vector3 end = slider.GetThumbWorldPositionForVolume(volume);
        // 写入后真实 Thumb 已就位但保持隐藏；飞行物从 Icon 沿抛物线落到 end
        slider.SetThumbVisible(false);

        if (_flightRoutine != null)
            StopCoroutine(_flightRoutine);
        DestroyFlyingThumb();

        _flyingThumb = slider.CreateFlyingThumbClone(start);
        // 发射方向用 Icon 当前朝向（静止姿态 ⊕ 0～60°），不要把相对角当成世界角
        Vector2 launchDir = transform.right;
        if (launchDir.sqrMagnitude < 1e-6f)
            launchDir = Vector2.right;
        float launchAim = Mathf.Atan2(launchDir.y, launchDir.x);
        _flightRoutine = StartCoroutine(CoFlyParabola(_flyingThumb, start, end, launchAim, slider));
        Log($"发射 | 相对蓄力角={_aimAngleRad * Mathf.Rad2Deg:F1}° | 世界发射角={launchAim * Mathf.Rad2Deg:F1}° | 时长={flightDuration:F2}s");
    }

    private IEnumerator CoFlyParabola(
        GameObject flyer,
        Vector3 start,
        Vector3 end,
        float aimAngleRad,
        VolumeSlider slider)
    {
        float duration = Mathf.Max(0.05f, flightDuration);
        Vector3 control = ComputeAimControl(start, end, aimAngleRad);
        float t = 0f;

        while (t < 1f && flyer != null)
        {
            t += Time.unscaledDeltaTime / duration;
            float u = Mathf.Clamp01(t);
            if (flightCurve != null && flightCurve.length > 0)
                u = Mathf.Clamp01(flightCurve.Evaluate(u));

            flyer.transform.position = EvaluateQuadraticBezier(start, control, end, u);

            Vector3 next = EvaluateQuadraticBezier(start, control, end, Mathf.Min(1f, u + 0.02f));
            Vector2 dir = (Vector2)(next - flyer.transform.position);
            if (dir.sqrMagnitude > 1e-6f)
            {
                float ang = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                flyer.transform.rotation = Quaternion.Euler(0f, 0f, ang);
            }

            yield return null;
        }

        if (flyer != null)
            flyer.transform.position = end;

        DestroyFlyingThumb();
        _flightRoutine = null;
        RestoreIconRotation();

        if (slider != null)
        {
            slider.RefreshFromStore();
            slider.SetThumbVisible(true);
        }
        else
        {
            SetRowThumbVisible(true);
        }

        Log("飞行结束，显示 Thumb");
    }

    /// <summary>控制点在发射方向上，保证轨迹与蓄力朝向一致，并落到终点。</summary>
    private Vector3 ComputeAimControl(Vector3 start, Vector3 end, float aimAngleRad)
    {
        Vector2 chord = (Vector2)(end - start);
        float dist = Mathf.Max(0.01f, chord.magnitude);
        Vector2 aimDir = new Vector2(Mathf.Cos(aimAngleRad), Mathf.Sin(aimAngleRad));
        float factor = Mathf.Max(0.05f, controlDistanceFactor);
        return start + (Vector3)(aimDir * (dist * factor));
    }

    private static Vector3 EvaluateQuadraticBezier(Vector3 p0, Vector3 p1, Vector3 p2, float t)
    {
        float u = 1f - t;
        return (u * u * p0) + (2f * u * t * p1) + (t * t * p2);
    }

    private void ApplyIconAimRotation()
    {
        float deg = _aimAngleRad * Mathf.Rad2Deg + aimSpriteAngleOffset;
        transform.localRotation = _iconRestLocalRotation * Quaternion.Euler(0f, 0f, deg);
    }

    private void CaptureIconRestPose()
    {
        if (_iconRestCaptured)
        {
            transform.localRotation = _iconRestLocalRotation;
            transform.localPosition = _iconRestLocalPosition;
        }
        else
        {
            _iconRestLocalRotation = transform.localRotation;
            _iconRestLocalPosition = transform.localPosition;
            _iconRestCaptured = true;
        }
    }

    private void RestoreIconPose()
    {
        if (!_iconRestCaptured)
            return;
        transform.localRotation = _iconRestLocalRotation;
        transform.localPosition = _iconRestLocalPosition;
    }

    private void RestoreIconRotation()
    {
        RestoreIconPose();
    }

    private void DestroyFlyingThumb()
    {
        if (_flyingThumb == null)
            return;
        Destroy(_flyingThumb);
        _flyingThumb = null;
    }

    private void SetRowThumbVisible(bool visible)
    {
        VolumeSlider slider = ResolveRowSlider();
        if (slider != null)
            slider.SetThumbVisible(visible);
    }

    private void HideBottomText()
    {
        BottomText bottomText = ResolveBottomText();
        if (bottomText != null)
            bottomText.Hide();
    }

    private BottomText ResolveBottomText()
    {
        // 优先 VolumePanel 下的 BottomText，其次 GameUI / 场景
        Transform t = transform;
        while (t != null)
        {
            if (t.name == "VolumePanel")
            {
                BottomText underPanel = t.GetComponentInChildren<BottomText>(true);
                if (underPanel != null)
                    return underPanel;
                break;
            }

            t = t.parent;
        }

        GameUI ui = FindObjectOfType<GameUI>();
        if (ui != null && ui.BottomText != null)
            return ui.BottomText;

        return FindObjectOfType<BottomText>();
    }

    private VolumeSlider ResolveRowSlider()
    {
        Transform row = transform.parent;
        if (row == null)
            return null;

        Transform sliderT = row.Find("Slider");
        if (sliderT != null)
        {
            VolumeSlider slider = sliderT.GetComponent<VolumeSlider>();
            if (slider != null)
                return slider;
        }

        VolumeSlider[] sliders = row.GetComponentsInChildren<VolumeSlider>(true);
        for (int i = 0; i < sliders.Length; i++)
        {
            if (sliders[i] != null && sliders[i].Channel == channel)
                return sliders[i];
        }

        return null;
    }

    private float ReadVolume()
    {
        switch (channel)
        {
            case VolumeChannel.Bgm: return AudioVolumeStore.Bgm;
            case VolumeChannel.Sfx: return AudioVolumeStore.Sfx;
            default: return AudioVolumeStore.Master;
        }
    }

    private void WriteVolume(float value)
    {
        switch (channel)
        {
            case VolumeChannel.Bgm:
                AudioVolumeStore.SetBgm(value);
                break;
            case VolumeChannel.Sfx:
                AudioVolumeStore.SetSfx(value);
                break;
            default:
                AudioVolumeStore.SetMaster(value);
                break;
        }
    }

    private void Log(string message)
    {
        if (!debugLog)
            return;
        Debug.Log($"[VolumeIconHold][{name}/{channel}] {message}", this);
    }

    private static void LogAny(string message)
    {
        for (int i = 0; i < ActiveIcons.Count; i++)
        {
            if (ActiveIcons[i] != null && ActiveIcons[i].debugLog)
            {
                Debug.Log($"[VolumeIconHold] {message}", ActiveIcons[i]);
                return;
            }
        }
    }
}
