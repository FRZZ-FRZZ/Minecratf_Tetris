using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 成就完成时弹出条：支持多条堆叠显示，以场景中放置的位置为落点
/// （可跟随摄像机 X/Y，设置/音量平移与开屏归位后仍保持视口位置）。
/// </summary>
[AddComponentMenu("Tetris/Achievement Toast View")]
public class AchievementToastView : MonoBehaviour
{
    private struct ToastPayload
    {
        public string Title;
        public string Description;
        public Sprite Icon;
        public Sprite[] IconFrames;
        public float IconAnimFps;
    }

    private sealed class ToastEntry
    {
        public GameObject Root;
        public SpriteRenderer Background;
        public SpriteRenderer Icon;
        public TextMesh Title;
        public TextMesh Description;
        public GifSpriteAnimator IconAnimator;
        public AchievementToastClipMask ClipMask;
        public float LocalY;
    }

    [Header("位置")]
    [ChineseLabel("弹出前Y偏移")]
    [SerializeField] private float hiddenYOffset = -1.5f;

    [ChineseLabel("堆叠间距")]
    [SerializeField] private float stackSpacing = 1.5f;

    [ChineseLabel("跟随摄像机Y")]
    [Tooltip("设置/成就墙等 Y 平移时，弹窗保持相对视口位置")]
    [SerializeField] private bool followCameraY = true;

    [ChineseLabel("跟随摄像机X")]
    [Tooltip("音量设置等 X 平移时，弹窗保持相对视口位置")]
    [SerializeField] private bool followCameraX = true;

    [ChineseLabel("锚点摄像机")]
    [SerializeField] private Camera anchorCamera;

    [Header("面板")]
    [ChineseLabel("面板预制体")]
    [SerializeField] private GameObject panelPrefab;

    [ChineseLabel("使用预制体排版")]
    [SerializeField] private bool usePrefabLayout = true;

    [ChineseLabel("面板根节点(可空)")]
    [SerializeField] private Transform panelRoot;

    [ChineseLabel("背景精灵")]
    [SerializeField] private SpriteRenderer backgroundRenderer;

    [ChineseLabel("图标精灵")]
    [SerializeField] private SpriteRenderer iconRenderer;

    [ChineseLabel("标题文字")]
    [SerializeField] private TextMesh titleText;

    [ChineseLabel("描述文字")]
    [SerializeField] private TextMesh descriptionText;

    [Header("尺寸")]
    [ChineseLabel("面板宽度")]
    [SerializeField, Min(0.1f)] private float panelWidth = 4.2f;

    [ChineseLabel("面板高度")]
    [SerializeField, Min(0.1f)] private float panelHeight = 1.4f;

    [ChineseLabel("内边距")]
    [SerializeField, Min(0f)] private float padding = 0.15f;

    [ChineseLabel("图标尺寸")]
    [SerializeField, Min(0.1f)] private float iconSize = 1f;

    [Header("图标")]
    [ChineseLabel("自适应图标大小")]
    [SerializeField] private bool adaptiveIconSize = true;

    [ChineseLabel("标准图标边长")]
    [SerializeField, Min(0f)] private float referenceIconSize;

    [ChineseLabel("标准图标缩放")]
    [SerializeField] private Vector3 referenceIconLocalScale = new Vector3(3f, 3f, 1f);

    [ChineseLabel("标准占位图标")]
    [SerializeField] private Sprite referenceIconSprite;

    [ChineseLabel("相对背景高度比例")]
    [SerializeField, Range(0.2f, 1f)] private float backgroundHeightRatio = 0.52f;

    [ChineseLabel("标题描述间距")]
    [SerializeField, Min(0f)] private float titleDescriptionGap = 0.08f;

    [Header("图层")]
    [ChineseLabel("排序层")]
    [SerializeField] private string sortingLayerName = "Default";

    [ChineseLabel("排序顺序")]
    [SerializeField] private int sortingOrder = 320;

    [ChineseLabel("弹窗排序跨度")]
    [SerializeField, Min(1)] private int toastSortingOrderSpan = 32;

    [Header("动画")]
    [ChineseLabel("滑入时长(秒)")]
    [SerializeField, Min(0.01f)] private float slideInDuration = 0.35f;

    [ChineseLabel("停留时长(秒)")]
    [SerializeField, Min(0.05f)] private float holdDuration = 2.5f;

    [ChineseLabel("滑出时长(秒)")]
    [SerializeField, Min(0.01f)] private float slideOutDuration = 0.3f;

    [ChineseLabel("滑入曲线")]
    [SerializeField] private AnimationCurve slideInCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [ChineseLabel("滑出曲线")]
    [SerializeField] private AnimationCurve slideOutCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    private readonly Queue<ToastPayload> _queue = new Queue<ToastPayload>();
    private readonly List<ToastEntry> _activeToasts = new List<ToastEntry>();
    private readonly List<Bounds> _clipBoundsBuffer = new List<Bounds>(8);

    private Vector3 _panelRestLocalPos;
    private bool _hasRestLocalPos;
    private Vector3 _shownWorldPosition;
    private bool _hasShownWorldPosition;
    private float _anchorCameraX;
    private float _anchorCameraY;
    private bool _hasAnchorCameraX;
    private bool _hasAnchorCameraY;
    private GameObject _templatePanelInstance;
    private bool _ready;
    private bool _isPlaying;
    private bool _clipMasksDirty;
    private float _resolvedReferenceIconSize;
    private bool _referenceIconSizeResolved;

    private void Awake()
    {
        EnsureReady();
        HideAllImmediate();
    }

    private void Start()
    {
        if (!_isPlaying && _queue.Count == 0 && _activeToasts.Count == 0)
            HideAllImmediate();
    }

    private void OnEnable()
    {
        Font.textureRebuilt += OnFontTextureRebuilt;
    }

    private void OnDisable()
    {
        Font.textureRebuilt -= OnFontTextureRebuilt;
        _isPlaying = false;
        StopAllCoroutines();
    }

    private void OnFontTextureRebuilt(Font font)
    {
        if (font == null)
            return;

        for (int i = 0; i < _activeToasts.Count; i++)
        {
            ToastEntry entry = _activeToasts[i];
            if (entry == null)
                continue;
            RefreshToastTextMesh(entry.Title, font);
            RefreshToastTextMesh(entry.Description, font);
        }

        _clipMasksDirty = true;
    }

    private static void RefreshToastTextMesh(TextMesh textMesh, Font font)
    {
        if (textMesh == null || textMesh.font != font)
            return;

        string text = textMesh.text;
        textMesh.text = string.Empty;
        textMesh.text = text ?? string.Empty;
        TextMeshPointFilter.Apply(textMesh);
    }

    private void LateUpdate()
    {
        if ((followCameraX || followCameraY) && _hasShownWorldPosition)
            ApplyShownAnchorPosition();

        if (_clipMasksDirty)
        {
            _clipMasksDirty = false;
            ApplyStackClipMasks();
        }
    }

    private void OnDestroy()
    {
        ClearSpawnedPanels();
        if (_templatePanelInstance != null)
            Destroy(_templatePanelInstance);
        _ready = false;
        _isPlaying = false;
    }

    public void Enqueue(AchievementDefinition definition)
    {
        if (definition == null || !MoreSettingsStore.AchievementToast)
            return;

        EnsureReady();

        _queue.Enqueue(new ToastPayload
        {
            Title = definition.Title ?? string.Empty,
            Description = definition.Description ?? string.Empty,
            Icon = definition.Icon,
            IconFrames = definition.GetIconFrames(),
            IconAnimFps = definition.IconAnimFps
        });

        if (!_isPlaying)
            StartCoroutine(PlayQueueRoutine());
    }

    public void Enqueue(string title, string description, Sprite icon)
    {
        if (!MoreSettingsStore.AchievementToast)
            return;

        EnsureReady();

        _queue.Enqueue(new ToastPayload
        {
            Title = title ?? string.Empty,
            Description = description ?? string.Empty,
            Icon = icon,
            IconFrames = icon != null ? new[] { icon } : null,
            IconAnimFps = 10f
        });

        if (!_isPlaying)
            StartCoroutine(PlayQueueRoutine());
    }

    private void EnsureReady()
    {
        if (!gameObject.activeSelf)
            gameObject.SetActive(true);

        if (!_ready)
        {
            EnsureTemplatePanel();
            ResolveTemplateReferences();
            ApplySortingToTemplate();
            CachePanelRestLocalPos();
            CaptureShownWorldPositionOnce();
            if (!ShouldUsePrefabLayout())
                ApplyLayoutToTemplate();
            HideTemplateVisuals();
            _ready = true;
        }

        ApplyShownAnchorPosition();
    }

    private void ApplyShownAnchorPosition()
    {
        CaptureShownWorldPositionOnce();
        Vector3 pos = _shownWorldPosition;
        pos.x += GetCameraXOffset();
        pos.y += GetCameraYOffset();
        transform.position = pos;
    }

    private float GetCameraXOffset()
    {
        if (!followCameraX)
            return 0f;

        Camera cam = ResolveAnchorCamera();
        if (cam == null)
            return 0f;

        return cam.transform.position.x - ResolveAnchorCameraX(cam);
    }

    private float GetCameraYOffset()
    {
        if (!followCameraY)
            return 0f;

        Camera cam = ResolveAnchorCamera();
        if (cam == null)
            return 0f;

        return cam.transform.position.y - ResolveAnchorCameraY(cam);
    }

    /// <summary>优先用开屏结束后锁定的游戏态摄像机基准，避免弹窗锚在开屏机位上。</summary>
    private float ResolveAnchorCameraX(Camera cam)
    {
        if (UiCameraPanState.HasGameplayRestX)
            return UiCameraPanState.GameplayRestX;
        if (_hasAnchorCameraX)
            return _anchorCameraX;
        return cam.transform.position.x;
    }

    private float ResolveAnchorCameraY(Camera cam)
    {
        if (UiCameraPanState.HasGameplayRestY)
            return UiCameraPanState.GameplayRestY;
        if (_hasAnchorCameraY)
            return _anchorCameraY;
        return cam.transform.position.y;
    }

    private Camera ResolveAnchorCamera()
    {
        if (anchorCamera != null)
            return anchorCamera;

        return Camera.main;
    }

    private IEnumerator PlayQueueRoutine()
    {
        _isPlaying = true;

        while (true)
        {
            while (_queue.Count > 0)
            {
                ToastPayload payload = _queue.Dequeue();
                yield return IntroduceToast(payload);
            }

            if (_activeToasts.Count == 0)
                break;

            yield return WaitHoldOrNewToast();

            if (_queue.Count > 0)
                continue;

            yield return CascadeDownAndExitAll();
            break;
        }

        _isPlaying = false;
        HideAllImmediate();
    }

    /// <summary>等待最新一条的停留时长；期间若有新成就入队则立即结束等待。</summary>
    private IEnumerator WaitHoldOrNewToast()
    {
        float elapsed = 0f;
        float hold = Mathf.Max(0.05f, holdDuration);
        while (elapsed < hold)
        {
            if (_queue.Count > 0)
                yield break;

            elapsed += Time.deltaTime;
            yield return null;
        }
    }

    private IEnumerator IntroduceToast(ToastPayload payload)
    {
        if (panelPrefab == null)
        {
            Debug.LogWarning("[AchievementToastView] 未配置面板预制体，无法弹出成就。", this);
            yield break;
        }

        ApplyShownAnchorPosition();

        yield return null;

        ToastEntry entry = CreateToastEntry(payload);
        _activeToasts.Add(entry);
        ApplyStackVisualOrder();

        float spacing = GetStackSpacing();
        float inDur = Mathf.Max(0.01f, slideInDuration);
        float shownY = GetShownLocalY();
        float hiddenY = GetHiddenLocalY();

        if (_activeToasts.Count == 1)
        {
            entry.LocalY = hiddenY;
            SetEntryLocalY(entry, entry.LocalY);
            entry.Root.SetActive(true);
            yield return AnimateEntryLocalY(entry, hiddenY, shownY, inDur, slideInCurve);
            ApplyStackVisualOrder();
            yield break;
        }

        int newIndex = _activeToasts.Count - 1;
        var moves = new List<(ToastEntry entry, float from, float to)>(_activeToasts.Count);

        for (int i = 0; i < newIndex; i++)
        {
            ToastEntry existing = _activeToasts[i];
            float from = existing.LocalY;
            float to = from + spacing;
            moves.Add((existing, from, to));
        }

        entry.LocalY = hiddenY;
        SetEntryLocalY(entry, entry.LocalY);
        entry.Root.SetActive(true);
        moves.Add((entry, hiddenY, shownY));

        yield return AnimateMovesParallel(moves, inDur, slideInCurve);
        ApplyStackVisualOrder();
    }

    private IEnumerator CascadeDownAndExitAll()
    {
        int count = _activeToasts.Count;
        if (count == 0)
            yield break;

        float spacing = GetStackSpacing();
        float outDur = Mathf.Max(0.01f, slideOutDuration);
        float hiddenY = GetHiddenLocalY();

        for (int step = 0; step < count - 1; step++)
        {
            var moves = new List<(ToastEntry entry, float from, float to)>(step + 1);
            for (int i = 0; i <= step; i++)
            {
                ToastEntry toast = _activeToasts[i];
                float from = toast.LocalY;
                float to = from - spacing;
                moves.Add((toast, from, to));
            }

            yield return AnimateMovesParallel(moves, outDur, slideOutCurve);
            ApplyStackVisualOrder();
        }

        var exitMoves = new List<(ToastEntry entry, float from, float to)>(count);
        for (int i = 0; i < count; i++)
        {
            ToastEntry toast = _activeToasts[i];
            exitMoves.Add((toast, toast.LocalY, hiddenY));
        }

        yield return AnimateMovesParallel(exitMoves, outDur, slideOutCurve);
        DestroyActiveToasts();
    }

    private IEnumerator AnimateMovesParallel(
        List<(ToastEntry entry, float from, float to)> moves,
        float duration,
        AnimationCurve curve)
    {
        if (moves == null || moves.Count == 0)
            yield break;

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float u = Mathf.Clamp01(elapsed / duration);
            if (curve != null && curve.length > 0)
                u = curve.Evaluate(u);

            for (int i = 0; i < moves.Count; i++)
            {
                (ToastEntry entry, float from, float to) = moves[i];
                SetEntryLocalY(entry, Mathf.Lerp(from, to, u));
            }

            yield return null;
        }

        for (int i = 0; i < moves.Count; i++)
        {
            (ToastEntry entry, _, float to) = moves[i];
            SetEntryLocalY(entry, to);
        }
    }

    private IEnumerator AnimateEntryLocalY(
        ToastEntry entry,
        float from,
        float to,
        float duration,
        AnimationCurve curve)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float u = Mathf.Clamp01(elapsed / duration);
            if (curve != null && curve.length > 0)
                u = curve.Evaluate(u);
            SetEntryLocalY(entry, Mathf.Lerp(from, to, u));
            yield return null;
        }

        SetEntryLocalY(entry, to);
    }

    private ToastEntry CreateToastEntry(ToastPayload payload)
    {
        GameObject instance = Instantiate(panelPrefab, transform);
        instance.name = $"{panelPrefab.name}_{_activeToasts.Count}";
        Transform t = instance.transform;
        t.localPosition = _hasRestLocalPos ? _panelRestLocalPos : Vector3.zero;
        t.localRotation = Quaternion.identity;
        t.localScale = Vector3.one;
        instance.SetActive(false);

        ToastEntry entry = BuildEntry(instance);
        ApplyContent(entry, payload);
        if (!ShouldUsePrefabLayout())
            ApplyLayout(entry);
        ApplySorting(entry, _activeToasts.Count);
        EnsureClipMask(entry);
        return entry;
    }

    private void EnsureClipMask(ToastEntry entry)
    {
        if (entry?.Root == null)
            return;

        if (entry.ClipMask == null)
            entry.ClipMask = entry.Root.GetComponent<AchievementToastClipMask>();
        if (entry.ClipMask == null)
            entry.ClipMask = entry.Root.AddComponent<AchievementToastClipMask>();
    }

    private ToastEntry BuildEntry(GameObject instance)
    {
        var entry = new ToastEntry { Root = instance };

        var panel = instance.GetComponent<AchievementToastPanel>();
        if (panel != null)
        {
            entry.Background = panel.Background;
            entry.Icon = panel.Icon;
            entry.Title = panel.Title;
            entry.Description = panel.Description;
            return entry;
        }

        Transform root = instance.transform;
        entry.Background = FindChild<SpriteRenderer>(root, "Background");
        entry.Icon = FindChild<SpriteRenderer>(root, "Icon");
        entry.Title = FindChild<TextMesh>(root, "Title");
        entry.Description = FindChild<TextMesh>(root, "Description");
        return entry;
    }

    private void ApplyContent(ToastEntry entry, ToastPayload payload)
    {
        ApplyToastText(entry.Title, payload.Title);
        ApplyToastText(entry.Description, payload.Description);

        if (entry.Icon != null)
        {
            Sprite[] frames = payload.IconFrames;
            if (frames == null || frames.Length == 0)
                frames = payload.Icon != null ? new[] { payload.Icon } : System.Array.Empty<Sprite>();

            Sprite first = frames.Length > 0 ? frames[0] : payload.Icon;
            entry.Icon.sprite = first;
            entry.Icon.enabled = first != null;

            if (entry.IconAnimator == null)
            {
                entry.IconAnimator = entry.Icon.GetComponent<GifSpriteAnimator>();
                if (entry.IconAnimator == null)
                    entry.IconAnimator = entry.Icon.gameObject.AddComponent<GifSpriteAnimator>();
            }

            entry.IconAnimator.Play(frames, payload.IconAnimFps);
            ApplyAdaptiveIconFit(entry);
        }

        if (entry.Background != null)
            entry.Background.enabled = true;
        SetTextEnabled(entry.Title, true);
        SetTextEnabled(entry.Description, true);
    }

    private static void ApplyToastText(TextMesh textMesh, string content)
    {
        if (textMesh == null)
            return;

        string text = content ?? string.Empty;
        if (textMesh.font != null && !string.IsNullOrEmpty(text))
            textMesh.font.RequestCharactersInTexture(text, textMesh.fontSize, textMesh.fontStyle);

        textMesh.text = text;
        TextMeshPointFilter.Apply(textMesh);
    }

    private void ApplyLayout(ToastEntry entry)
    {
        float left = -panelWidth * 0.5f + padding;
        float iconCenterX = left + iconSize * 0.5f;
        float textLeftX = left + iconSize + padding;

        if (entry.Icon != null)
        {
            entry.Icon.transform.localPosition = new Vector3(iconCenterX, 0f, 0f);
            entry.Icon.transform.localScale = Vector3.one;
            FitSpriteSquare(entry.Icon, iconSize);
        }

        if (entry.Title != null)
        {
            entry.Title.anchor = TextAnchor.UpperLeft;
            entry.Title.alignment = TextAlignment.Left;
            entry.Title.transform.localPosition = new Vector3(
                textLeftX,
                panelHeight * 0.5f - padding,
                0f);
            entry.Title.characterSize = 0.12f;
            entry.Title.lineSpacing = 1f;
            TextMeshPointFilter.Apply(entry.Title);
        }

        if (entry.Description != null)
        {
            entry.Description.anchor = TextAnchor.UpperLeft;
            entry.Description.alignment = TextAlignment.Left;
            float titleHeight = entry.Title != null ? entry.Title.characterSize * 1.2f : 0.15f;
            entry.Description.transform.localPosition = new Vector3(
                textLeftX,
                panelHeight * 0.5f - padding - titleHeight - titleDescriptionGap,
                0f);
            entry.Description.characterSize = 0.09f;
            entry.Description.lineSpacing = 1f;
            TextMeshPointFilter.Apply(entry.Description);
        }
    }

    private void ApplyLayoutToTemplate()
    {
        ApplyLayout(new ToastEntry
        {
            Background = backgroundRenderer,
            Icon = iconRenderer,
            Title = titleText,
            Description = descriptionText
        });
    }

    private static void FitSpriteSquare(SpriteRenderer sr, float size)
    {
        if (sr == null || sr.sprite == null)
            return;

        AchievementIconFitUtility.FitSquare(sr, size);
    }

    private void ApplyAdaptiveIconFit(ToastEntry entry)
    {
        if (!adaptiveIconSize || entry?.Icon == null || entry.Icon.sprite == null)
        {
            entry?.IconAnimator?.SetFitSquareSize(0f);
            return;
        }

        float targetSize = GetEffectiveIconTargetSize(entry);
        if (targetSize <= 0f)
            return;

        AchievementIconFitUtility.FitSquare(entry.Icon, targetSize);
        entry.IconAnimator?.SetFitSquareSize(targetSize);
    }

    private float GetEffectiveIconTargetSize(ToastEntry entry)
    {
        ResolveReferenceIconSize();

        float target = _resolvedReferenceIconSize;
        if (!ShouldUsePrefabLayout())
            target = iconSize;

        float backgroundCap = MeasureBackgroundIconCap(entry?.Background);
        if (backgroundCap > 0f)
            target = target > 0f ? Mathf.Min(target, backgroundCap) : backgroundCap;

        return target;
    }

    private float MeasureBackgroundIconCap(SpriteRenderer background)
    {
        if (background == null || background.sprite == null)
            return 0f;

        Vector3 bgScale = background.transform.localScale;
        Vector2 bgSize = AchievementIconFitUtility.GetSpriteUnitSize(background.sprite);
        float bgHeight = Mathf.Abs(bgSize.y * bgScale.y);
        return bgHeight * backgroundHeightRatio;
    }

    private void ResolveReferenceIconSize()
    {
        if (_referenceIconSizeResolved)
            return;

        if (referenceIconSize > 0f)
        {
            _resolvedReferenceIconSize = referenceIconSize;
            _referenceIconSizeResolved = true;
            return;
        }

        if (referenceIconSprite != null)
        {
            Vector3 templateScale = referenceIconLocalScale;
            if (templateScale == Vector3.zero)
                templateScale = Vector3.one;

            _resolvedReferenceIconSize =
                AchievementIconFitUtility.MeasureSquareSize(referenceIconSprite, templateScale);
            if (_resolvedReferenceIconSize > 0f)
            {
                _referenceIconSizeResolved = true;
                return;
            }
        }

        if (iconRenderer != null)
        {
            _resolvedReferenceIconSize = AchievementIconFitUtility.MeasureSquareSize(iconRenderer);
            if (_resolvedReferenceIconSize > 0f)
            {
                _referenceIconSizeResolved = true;
                return;
            }
        }

        _resolvedReferenceIconSize = MeasureBackgroundIconCap(backgroundRenderer);
        _referenceIconSizeResolved = _resolvedReferenceIconSize > 0f;
    }

    private float GetStackSpacing() =>
        Mathf.Max(0.01f, stackSpacing);

    private float GetShownLocalY() =>
        _hasRestLocalPos ? _panelRestLocalPos.y : 0f;

    private float GetHiddenLocalY() =>
        GetShownLocalY() + hiddenYOffset;

    private void SetEntryLocalY(ToastEntry entry, float localY)
    {
        if (entry?.Root == null)
            return;

        entry.LocalY = localY;

        Vector3 pos = _hasRestLocalPos ? _panelRestLocalPos : entry.Root.transform.localPosition;
        pos.y = localY;
        pos.z = localY;
        entry.Root.transform.localPosition = pos;
        _clipMasksDirty = true;
    }

    private void ApplyStackVisualOrder()
    {
        ApplyStackSorting();
        ApplyStackClipMasks();
    }

    private void ApplyStackSorting()
    {
        for (int i = 0; i < _activeToasts.Count; i++)
            ApplySorting(_activeToasts[i], i);
    }

    /// <summary>
    /// Background 蒙版 + 文字裁切；运动过程中也会每帧刷新（LateUpdate）。
    /// </summary>
    private void ApplyStackClipMasks()
    {
        if (_activeToasts.Count == 0)
            return;

        int orderBack = sortingOrder;
        int orderFront = sortingOrder + Mathf.Max(toastSortingOrderSpan, _activeToasts.Count * 2 + 2);

        for (int i = 0; i < _activeToasts.Count; i++)
        {
            ToastEntry entry = _activeToasts[i];
            EnsureClipMask(entry);
            if (entry.ClipMask != null)
                entry.ClipMask.Configure(entry.Background, orderBack, orderFront);
        }

        for (int i = 0; i < _activeToasts.Count; i++)
        {
            ToastEntry entry = _activeToasts[i];
            ApplySpriteMaskInteraction(entry.Background, SpriteMaskInteraction.VisibleOutsideMask);
            ApplySpriteMaskInteraction(entry.Icon, SpriteMaskInteraction.VisibleOutsideMask);
        }

        for (int i = 0; i < _activeToasts.Count; i++)
        {
            ToastEntry entry = _activeToasts[i];
            ApplySpriteMaskInteraction(entry.Background, SpriteMaskInteraction.None);
            ApplySpriteMaskInteraction(entry.Icon, SpriteMaskInteraction.None);

            CollectBackgroundBoundsBelow(i, _clipBoundsBuffer);
            TextMeshToastExcludeClip.Apply(entry.Title, _clipBoundsBuffer);
            TextMeshToastExcludeClip.Apply(entry.Description, _clipBoundsBuffer);
        }

        _clipMasksDirty = false;
    }

    /// <summary>
    /// 仅裁切伸入「下方弹窗」Background 内的文字；下方弹窗文字始终保留。
    /// </summary>
    private void CollectBackgroundBoundsBelow(int selfIndex, List<Bounds> buffer)
    {
        buffer.Clear();
        for (int i = selfIndex + 1; i < _activeToasts.Count; i++)
        {
            Bounds bounds = GetToastBackgroundBounds(_activeToasts[i]);
            if (IsValidClipBounds(bounds))
                buffer.Add(bounds);
        }
    }

    private static void ApplySpriteMaskInteraction(SpriteRenderer renderer, SpriteMaskInteraction interaction)
    {
        if (renderer == null)
            return;

        renderer.maskInteraction = interaction;
    }

    private static Bounds GetToastBackgroundBounds(ToastEntry entry)
    {
        if (entry?.ClipMask != null)
        {
            Bounds maskBounds = entry.ClipMask.WorldBounds;
            if (IsValidClipBounds(maskBounds))
                return maskBounds;
        }

        if (entry?.Background != null && entry.Background.sprite != null)
            return entry.Background.bounds;

        return default;
    }

    private static bool IsValidClipBounds(Bounds bounds)
    {
        Vector3 size = bounds.size;
        return size.x > 1e-4f && size.y > 1e-4f;
    }

    private void DestroyActiveToasts()
    {
        for (int i = 0; i < _activeToasts.Count; i++)
        {
            ToastEntry entry = _activeToasts[i];
            if (entry == null)
                continue;

            TextMeshToastExcludeClip.Clear(entry.Title);
            TextMeshToastExcludeClip.Clear(entry.Description);
            if (entry.Root != null)
                Destroy(entry.Root);
        }

        _activeToasts.Clear();
        _clipBoundsBuffer.Clear();
    }

    private void ClearSpawnedPanels()
    {
        DestroyActiveToasts();
    }

    private void CaptureShownWorldPositionOnce()
    {
        if (_hasShownWorldPosition)
            return;

        _shownWorldPosition = transform.position;

        Camera cam = ResolveAnchorCamera();
        if (cam != null)
        {
            _anchorCameraX = UiCameraPanState.HasGameplayRestX
                ? UiCameraPanState.GameplayRestX
                : cam.transform.position.x;
            _anchorCameraY = UiCameraPanState.HasGameplayRestY
                ? UiCameraPanState.GameplayRestY
                : cam.transform.position.y;
            _hasAnchorCameraX = true;
            _hasAnchorCameraY = true;
        }

        _hasShownWorldPosition = true;
    }

    private void CachePanelRestLocalPos()
    {
        if (_hasRestLocalPos)
            return;

        if (panelRoot != null)
        {
            _panelRestLocalPos = panelRoot.localPosition;
        }
        else
        {
            Transform scenePanel = transform.Find("Panel");
            _panelRestLocalPos = scenePanel != null ? scenePanel.localPosition : Vector3.zero;
        }

        _hasRestLocalPos = true;
    }

    private void HideAllImmediate()
    {
        DestroyActiveToasts();
        HideTemplateVisuals();
        ApplyShownAnchorPosition();

        Transform legacyPanel = transform.Find("Panel");
        if (legacyPanel != null)
            legacyPanel.gameObject.SetActive(false);
    }

    private void HideTemplateVisuals()
    {
        if (_templatePanelInstance != null)
            _templatePanelInstance.SetActive(false);

        if (panelRoot != null && panelRoot != transform)
            panelRoot.gameObject.SetActive(false);

        Transform scenePanel = transform.Find("Panel");
        if (scenePanel != null)
            scenePanel.gameObject.SetActive(false);
    }

    private bool ShouldUsePrefabLayout() =>
        usePrefabLayout && panelPrefab != null;

    private static void SetTextEnabled(TextMesh tm, bool enabled)
    {
        if (tm == null)
            return;

        tm.gameObject.SetActive(enabled);
    }

    private void ApplySortingToTemplate()
    {
        ApplySorting(new ToastEntry
        {
            Background = backgroundRenderer,
            Icon = iconRenderer,
            Title = titleText,
            Description = descriptionText
        }, 0);
    }

    private void ApplySorting(ToastEntry entry, int stackIndex)
    {
        int order = sortingOrder + stackIndex;
        ApplySorting(entry.Background, order);
        ApplySorting(entry.Icon, order);
        ApplyTextSorting(entry.Title, order);
        ApplyTextSorting(entry.Description, order);
    }

    private void ApplySorting(SpriteRenderer sr, int order)
    {
        if (sr == null)
            return;
        sr.sortingOrder = order;
        if (!string.IsNullOrEmpty(sortingLayerName))
            sr.sortingLayerName = sortingLayerName;
    }

    private void ApplyTextSorting(TextMesh tm, int order)
    {
        if (tm == null)
            return;

        var mr = tm.GetComponent<MeshRenderer>();
        if (mr == null)
            return;

        mr.sortingOrder = order + 1;
        if (!string.IsNullOrEmpty(sortingLayerName))
            mr.sortingLayerName = sortingLayerName;
        TextMeshPointFilter.Apply(tm);
    }

    private void ResolveTemplateReferences()
    {
        EnsureTemplatePanel();

        if (panelRoot == null)
        {
            Transform panel = transform.Find("Panel");
            panelRoot = panel != null ? panel : transform;
        }

        BindTemplateReferences();
    }

    private void EnsureTemplatePanel()
    {
        if (panelRoot != null || panelPrefab == null)
            return;

#if UNITY_EDITOR
        if (!Application.isPlaying)
            return;
#endif

        if (_templatePanelInstance == null)
        {
            _templatePanelInstance = Instantiate(panelPrefab, transform);
            _templatePanelInstance.name = panelPrefab.name + "_Template";
            Transform t = _templatePanelInstance.transform;
            t.localPosition = Vector3.zero;
            t.localRotation = Quaternion.identity;
            t.localScale = Vector3.one;
            _templatePanelInstance.SetActive(false);
        }

        panelRoot = _templatePanelInstance.transform;
        _hasRestLocalPos = false;

        Transform legacyPanel = transform.Find("Panel");
        if (legacyPanel != null && legacyPanel != panelRoot)
            legacyPanel.gameObject.SetActive(false);
    }

    private void BindTemplateReferences()
    {
        if (panelRoot == null)
            return;

        var panel = panelRoot.GetComponent<AchievementToastPanel>();
        if (panel != null)
        {
            backgroundRenderer = panel.Background;
            iconRenderer = panel.Icon;
            titleText = panel.Title;
            descriptionText = panel.Description;
            return;
        }

        if (backgroundRenderer == null)
            backgroundRenderer = FindChild<SpriteRenderer>(panelRoot, "Background");

        if (iconRenderer == null)
            iconRenderer = FindChild<SpriteRenderer>(panelRoot, "Icon");

        if (titleText == null)
            titleText = FindChild<TextMesh>(panelRoot, "Title");

        if (descriptionText == null)
            descriptionText = FindChild<TextMesh>(panelRoot, "Description");
    }

    private static T FindChild<T>(Transform root, string childName) where T : Component
    {
        if (root == null)
            return null;

        Transform t = root.Find(childName);
        return t != null ? t.GetComponent<T>() : null;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (panelWidth < 0.1f)
            panelWidth = 0.1f;
        if (panelHeight < 0.1f)
            panelHeight = 0.1f;
        if (iconSize < 0.1f)
            iconSize = 0.1f;
        if (stackSpacing < 0.01f)
            stackSpacing = 0.01f;
        if (toastSortingOrderSpan < 1)
            toastSortingOrderSpan = 1;
        EditorRefreshLayout();
    }

    public void EditorRefreshLayout()
    {
        EnsureTemplatePanel();
        ResolveTemplateReferences();
        ApplySortingToTemplate();
        if (!ShouldUsePrefabLayout())
            ApplyLayoutToTemplate();
    }
#endif
}
