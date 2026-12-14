using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 开屏面板：放置开屏动画内容（如白色方块等）。
/// 支持长按出现 / 松开缩小交互。
/// 冲击波播放时用剪贴蒙版裁掉面板内容，露出下层对局。
/// </summary>
[AddComponentMenu("Tetris/Splash Opening Panel")]
public class SplashOpeningPanel : MonoBehaviour
{
    [Header("显示")]
    [ChineseLabel("面板根（可空=自身）")]
    [SerializeField] private GameObject panelRoot;

    [ChineseLabel("动画内容根（可空）")]
    [Tooltip("把要做开屏动画的物体放在此节点下")]
    [SerializeField] private Transform contentRoot;

    [Header("遮挡")]
    [ChineseLabel("遮挡渲染器")]
    [Tooltip("可空：运行时自动创建 Occlusion")]
    [SerializeField] private SpriteRenderer occlusionRenderer;

    [ChineseLabel("遮挡贴图")]
    [SerializeField] private Sprite occlusionSprite;

    [ChineseLabel("遮挡颜色")]
    [SerializeField] private Color occlusionColor = Color.white;

    [ChineseLabel("遮挡世界宽度")]
    [SerializeField, Min(0.01f)] private float occlusionWorldWidth = 40f;

    [ChineseLabel("遮挡世界高度")]
    [SerializeField, Min(0.01f)] private float occlusionWorldHeight = 24f;

    [ChineseLabel("遮挡排序")]
    [Tooltip("须高于成就墙蒙版前排序(400)，低于开屏标题；默认 450")]
    [SerializeField] private int occlusionSortingOrder = 450;

    [Header("标题")]
    [ChineseLabel("标题文字组件")]
    [SerializeField] private SplashTitleText titleText;

    [ChineseLabel("自动创建标题")]
    [Tooltip("没有标题时在面板下自动生成 Minecartf_Tertris")]
    [SerializeField] private bool autoCreateTitle = true;

    [Header("进度条")]
    [ChineseLabel("汇合线段")]
    [SerializeField] private SplashProgressMeetLines progressMeetLines;

    [ChineseLabel("自动创建汇合线段")]
    [SerializeField] private bool autoCreateProgressMeetLines = true;

    [Header("持续方形圈")]
    [ChineseLabel("持续外扩圈")]
    [SerializeField] private SplashContinuousSquareRings continuousSquareRings;

    [ChineseLabel("自动创建持续外扩圈")]
    [SerializeField] private bool autoCreateContinuousSquareRings = true;

    [Header("边滚方块")]
    [ChineseLabel("边滚方块")]
    [SerializeField] private SplashEdgeRollingSquare edgeRollingSquare;

    [ChineseLabel("自动创建边滚方块")]
    [SerializeField] private bool autoCreateEdgeRollingSquare = true;

    [Header("兜底")]
    [ChineseLabel("无动画时默认时长(秒)")]
    [SerializeField, Min(0f)] private float defaultDurationSeconds = 1.5f;

    private static Sprite _fallbackOcclusionSprite;
    private readonly List<SpriteRenderer> _clippedRenderers = new List<SpriteRenderer>(64);
    private readonly List<SpriteMaskInteraction> _clippedRendererPrevious = new List<SpriteMaskInteraction>(64);
    private readonly List<int> _clippedRendererPreviousLayer = new List<int>(64);
    private readonly List<TextMesh> _clippedTextMeshes = new List<TextMesh>(8);
    private readonly List<int> _clippedTextPreviousLayer = new List<int>(8);
    private readonly List<Bounds> _excludeBoundsScratch = new List<Bounds>(1);
    private bool _shockwaveClipping;

    public const string SplashSortingLayerName = "Splash";

    /// <summary>成就墙蒙版前排序为 400；开屏遮挡须整体高于该区间。</summary>
    public const int MinOcclusionSortingOrder = 450;

    public Transform ContentRoot => contentRoot != null ? contentRoot : transform;
    public GameObject PanelRoot => panelRoot != null ? panelRoot : gameObject;
    public int OcclusionSortingOrder => Mathf.Max(MinOcclusionSortingOrder, occlusionSortingOrder);

    public void SetupRoots(GameObject root, Transform content)
    {
        panelRoot = root != null ? root : gameObject;
        contentRoot = content != null ? content : transform;
    }

    /// <summary>确保遮挡贴图存在并铺满配置尺寸。</summary>
    public SpriteRenderer EnsureOcclusion()
    {
        GameObject root = PanelRoot;
        if (root == null)
            return null;

        if (occlusionRenderer == null)
        {
            Transform existing = root.transform.Find("Occlusion");
            if (existing != null)
                occlusionRenderer = existing.GetComponent<SpriteRenderer>();
        }

        if (occlusionRenderer == null)
        {
            var go = new GameObject("Occlusion");
            go.transform.SetParent(root.transform, false);
            go.transform.SetAsFirstSibling();
            occlusionRenderer = go.AddComponent<SpriteRenderer>();
        }

        ApplyOcclusionVisual();
        return occlusionRenderer;
    }

    private void ApplyOcclusionVisual()
    {
        if (occlusionRenderer == null)
            return;

        Sprite sprite = occlusionSprite != null ? occlusionSprite : GetFallbackOcclusionSprite();
        occlusionRenderer.sprite = sprite;
        occlusionRenderer.color = occlusionColor;
        occlusionRenderer.sortingOrder = OcclusionSortingOrder;
        occlusionRenderer.maskInteraction = _shockwaveClipping
            ? SpriteMaskInteraction.VisibleOutsideMask
            : SpriteMaskInteraction.None;

        if (sprite == null)
            return;

        Vector3 spriteSize = sprite.bounds.size;
        float sx = spriteSize.x > 1e-4f ? occlusionWorldWidth / spriteSize.x : occlusionWorldWidth;
        float sy = spriteSize.y > 1e-4f ? occlusionWorldHeight / spriteSize.y : occlusionWorldHeight;
        occlusionRenderer.transform.localPosition = Vector3.zero;
        occlusionRenderer.transform.localRotation = Quaternion.identity;
        occlusionRenderer.transform.localScale = new Vector3(sx, sy, 1f);
        if (!occlusionRenderer.enabled)
            occlusionRenderer.enabled = true;
        if (!occlusionRenderer.gameObject.activeSelf)
            occlusionRenderer.gameObject.SetActive(true);
    }

    private static Sprite GetFallbackOcclusionSprite()
    {
        if (_fallbackOcclusionSprite != null)
            return _fallbackOcclusionSprite;

        Texture2D tex = Texture2D.whiteTexture;
        _fallbackOcclusionSprite = Sprite.Create(
            tex,
            new Rect(0f, 0f, tex.width, tex.height),
            new Vector2(0.5f, 0.5f),
            tex.width);
        _fallbackOcclusionSprite.name = "SplashPanelOcclusionPixel";
        return _fallbackOcclusionSprite;
    }

    /// <summary>
    /// 冲击波开始：仅裁切开屏 Panel 内容。
    /// 把参与剪贴的精灵临时挪到 Splash 排序层，RevealMask 也只作用该层，不影响成就墙/棋盘 Default 蒙版。
    /// </summary>
    public void BeginShockwaveClip(SpriteMask mask, int backOrder, int frontOrder)
    {
        EndShockwaveClip();
        EnsureOcclusion();
        if (mask == null)
            return;

        int splashLayerId = ResolveSplashSortingLayerId();
        mask.isCustomRangeActive = true;
        mask.frontSortingLayerID = splashLayerId;
        mask.backSortingLayerID = splashLayerId;
        mask.backSortingOrder = backOrder;
        mask.frontSortingOrder = frontOrder;

        CollectClipTargets();
        for (int i = 0; i < _clippedRenderers.Count; i++)
        {
            SpriteRenderer sr = _clippedRenderers[i];
            if (sr == null)
                continue;
            sr.sortingLayerID = splashLayerId;
            sr.maskInteraction = SpriteMaskInteraction.VisibleOutsideMask;
        }

        for (int i = 0; i < _clippedTextMeshes.Count; i++)
        {
            TextMesh mesh = _clippedTextMeshes[i];
            if (mesh == null)
                continue;
            Renderer renderer = mesh.GetComponent<Renderer>();
            if (renderer != null)
                renderer.sortingLayerID = splashLayerId;
        }

        // 边滚：同 Splash 层 + VisibleOutsideMask，随冲击波洞扩大被裁切（不要 Promote 成 None）
        EnsureEdgeRollingInClipList(splashLayerId);

        _shockwaveClipping = true;
        UpdateShockwaveClipBounds(mask.bounds);
    }

    /// <summary>确保边滚精灵已进剪贴列表并设为洞外可见。</summary>
    private void EnsureEdgeRollingInClipList(int splashLayerId)
    {
        if (edgeRollingSquare == null)
            edgeRollingSquare = GetComponentInChildren<SplashEdgeRollingSquare>(true);
        if (edgeRollingSquare == null)
            edgeRollingSquare = FindObjectOfType<SplashEdgeRollingSquare>();
        if (edgeRollingSquare == null)
            return;

        SpriteRenderer[] renderers = edgeRollingSquare.GetComponentsInChildren<SpriteRenderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            SpriteRenderer sr = renderers[i];
            if (sr == null)
                continue;

            bool already = false;
            for (int j = 0; j < _clippedRenderers.Count; j++)
            {
                if (_clippedRenderers[j] == sr)
                {
                    already = true;
                    break;
                }
            }

            if (!already)
            {
                _clippedRenderers.Add(sr);
                _clippedRendererPrevious.Add(sr.maskInteraction);
                _clippedRendererPreviousLayer.Add(sr.sortingLayerID);
            }

            sr.sortingLayerID = splashLayerId;
            sr.maskInteraction = SpriteMaskInteraction.VisibleOutsideMask;
            sr.sortingOrder = Mathf.Max(sr.sortingOrder, OcclusionSortingOrder + 10);
        }
    }

    /// <summary>每帧刷新文字排除区域（洞内裁掉标题等 TextMesh）。</summary>
    public void UpdateShockwaveClipBounds(Bounds worldBounds)
    {
        if (!_shockwaveClipping)
            return;

        _excludeBoundsScratch.Clear();
        if (worldBounds.size.x > 0.0001f && worldBounds.size.y > 0.0001f)
            _excludeBoundsScratch.Add(worldBounds);

        for (int i = 0; i < _clippedTextMeshes.Count; i++)
        {
            TextMesh mesh = _clippedTextMeshes[i];
            if (mesh == null)
                continue;
            if (_excludeBoundsScratch.Count == 0)
                TextMeshToastExcludeClip.Clear(mesh);
            else
                TextMeshToastExcludeClip.Apply(mesh, _excludeBoundsScratch);
        }
    }

    /// <summary>冲击波结束：只恢复开屏精灵的排序层与蒙版交互，不动成就/棋盘蒙版。</summary>
    public void EndShockwaveClip()
    {
        for (int i = 0; i < _clippedRenderers.Count; i++)
        {
            SpriteRenderer sr = _clippedRenderers[i];
            if (sr == null)
                continue;
            SpriteMaskInteraction previous = i < _clippedRendererPrevious.Count
                ? _clippedRendererPrevious[i]
                : SpriteMaskInteraction.None;
            sr.maskInteraction = previous;
            if (i < _clippedRendererPreviousLayer.Count)
                sr.sortingLayerID = _clippedRendererPreviousLayer[i];
        }

        for (int i = 0; i < _clippedTextMeshes.Count; i++)
        {
            TextMesh mesh = _clippedTextMeshes[i];
            if (mesh == null)
                continue;
            TextMeshToastExcludeClip.Clear(mesh);
            Renderer renderer = mesh.GetComponent<Renderer>();
            if (renderer != null && i < _clippedTextPreviousLayer.Count)
                renderer.sortingLayerID = _clippedTextPreviousLayer[i];
        }

        _clippedRenderers.Clear();
        _clippedRendererPrevious.Clear();
        _clippedRendererPreviousLayer.Clear();
        _clippedTextMeshes.Clear();
        _clippedTextPreviousLayer.Clear();
        _excludeBoundsScratch.Clear();
        _shockwaveClipping = false;
    }

    private void CollectClipTargets()
    {
        _clippedRenderers.Clear();
        _clippedRendererPrevious.Clear();
        _clippedRendererPreviousLayer.Clear();
        _clippedTextMeshes.Clear();
        _clippedTextPreviousLayer.Clear();

        GameObject root = PanelRoot;
        if (root == null)
            return;

        SpriteRenderer[] renderers = root.GetComponentsInChildren<SpriteRenderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            SpriteRenderer sr = renderers[i];
            if (sr == null)
                continue;
            // 冲击波环/粒子不参与洞裁切
            if (sr.GetComponentInParent<SplashExpandingSquareRings>() != null)
                continue;
            // 持续外扩圈可整段保留；标题(TextMesh)与边滚随洞裁切
            if (sr.GetComponentInParent<SplashContinuousSquareRings>() != null)
                continue;

            _clippedRenderers.Add(sr);
            _clippedRendererPrevious.Add(sr.maskInteraction);
            _clippedRendererPreviousLayer.Add(sr.sortingLayerID);
        }

        TextMesh[] texts = root.GetComponentsInChildren<TextMesh>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            TextMesh mesh = texts[i];
            if (mesh == null)
                continue;
            _clippedTextMeshes.Add(mesh);
            Renderer renderer = mesh.GetComponent<Renderer>();
            _clippedTextPreviousLayer.Add(renderer != null ? renderer.sortingLayerID : 0);
        }
    }

    public static int ResolveSplashSortingLayerId()
    {
        SortingLayer[] layers = SortingLayer.layers;
        for (int i = 0; i < layers.Length; i++)
        {
            if (string.Equals(layers[i].name, SplashSortingLayerName, System.StringComparison.Ordinal))
                return layers[i].id;
        }

        Debug.LogWarning(
            $"[SplashOpeningPanel] 未找到排序层「{SplashSortingLayerName}」，开屏剪贴将回退到 Default（可能干扰其它蒙版）。请确认 Project Settings → Tags and Layers 中已添加该层。");
        return 0;
    }

    public void Show()
    {
        GameObject root = PanelRoot;
        if (root != null && !root.activeSelf)
            root.SetActive(true);
        EnsureOcclusion();
        // 只保证标题存在/样式，不重播打字机（避免长按时重播）
        EnsureTitle(playTypewriter: false);
    }

    /// <summary>
    /// 立刻盖住下层棋盘：只开遮挡、藏标题，不碰边滚/持续外扩圈。
    /// 用于 Unity 闪屏刚结束、正式开屏尚未 Prepare 的空隙，避免 APK 闪棋盘。
    /// </summary>
    public void ShowCoverImmediate()
    {
        GameObject root = PanelRoot;
        if (root != null && !root.activeSelf)
            root.SetActive(true);

        EnsureOcclusion();
        if (occlusionRenderer != null)
        {
            occlusionRenderer.enabled = true;
            if (!occlusionRenderer.gameObject.activeSelf)
                occlusionRenderer.gameObject.SetActive(true);
        }

        // 只藏标题：不要 Stop 边滚/外扩圈，否则 PrepareHold 前会被误杀且难恢复
        if (titleText == null)
            titleText = GetComponentInChildren<SplashTitleText>(true);
        SplashTitleText[] titles = GetComponentsInChildren<SplashTitleText>(true);
        for (int i = 0; i < titles.Length; i++)
        {
            if (titles[i] != null)
                titles[i].HideImmediate();
        }

        if (edgeRollingSquare == null)
            edgeRollingSquare = GetComponentInChildren<SplashEdgeRollingSquare>(true);
        if (edgeRollingSquare != null)
            edgeRollingSquare.PreloadHidden();

        if (continuousSquareRings == null)
            continuousSquareRings = GetComponentInChildren<SplashContinuousSquareRings>(true);
        if (continuousSquareRings != null)
            continuousSquareRings.PreloadHidden();

        SplashWhiteBlock[] blocks = GetComponentsInChildren<SplashWhiteBlock>(true);
        for (int i = 0; i < blocks.Length; i++)
        {
            if (blocks[i] != null)
                blocks[i].HideImmediate();
        }
    }

    /// <summary>隐藏标题、进度条、边滚、持续外扩圈等开屏装饰（保留遮挡与冲击波）。</summary>
    public void HideSplashChrome()
    {
        if (titleText == null)
            titleText = GetComponentInChildren<SplashTitleText>(true);
        if (titleText != null)
            titleText.HideImmediate();

        SplashTitleText[] titles = GetComponentsInChildren<SplashTitleText>(true);
        for (int i = 0; i < titles.Length; i++)
        {
            if (titles[i] != null)
                titles[i].HideImmediate();
        }

        if (progressMeetLines == null)
            progressMeetLines = GetComponentInChildren<SplashProgressMeetLines>(true);
        if (progressMeetLines != null)
            progressMeetLines.Stop();

        SplashProgressMeetLines[] lines = GetComponentsInChildren<SplashProgressMeetLines>(true);
        for (int i = 0; i < lines.Length; i++)
        {
            if (lines[i] != null)
                lines[i].Stop();
        }

        HideContinuousSquareRings();

        if (edgeRollingSquare == null)
            edgeRollingSquare = GetComponentInChildren<SplashEdgeRollingSquare>(true);
        if (edgeRollingSquare != null)
            edgeRollingSquare.Stop();

        SplashEdgeRollingSquare[] rolling = GetComponentsInChildren<SplashEdgeRollingSquare>(true);
        for (int i = 0; i < rolling.Length; i++)
        {
            if (rolling[i] != null)
                rolling[i].Stop();
        }
    }

    public void Hide()
    {
        EndShockwaveClip();
        HideSplashChrome();
        GameObject root = PanelRoot;
        if (root != null && root.activeSelf)
            root.SetActive(false);
    }

    /// <summary>确保标题存在；可选开始打字机（仅开屏准备时）。</summary>
    public SplashTitleText EnsureTitle(bool playTypewriter = false)
    {
        if (titleText == null)
            titleText = GetComponentInChildren<SplashTitleText>(true);

        if (titleText == null && autoCreateTitle)
        {
            Transform parent = ContentRoot;
            var go = new GameObject("Title");
            go.transform.SetParent(parent, false);
            go.AddComponent<TextMesh>();
            titleText = go.AddComponent<SplashTitleText>();
        }

        if (titleText != null)
        {
            if (!titleText.gameObject.activeSelf)
                titleText.gameObject.SetActive(true);
            titleText.EnsureReady();
            titleText.RefreshStyleOnly();
            if (playTypewriter)
                titleText.PlayTypewriter(forceRestart: true);
        }

        return titleText;
    }

    /// <summary>
    /// Unity 闪屏期间预加载开屏内容（创建组件、读贴图），保持隐藏，不播放。
    /// </summary>
    public void PreloadSplashVisuals()
    {
        EnsureOcclusion();
        EnsureTitle(playTypewriter: false);
        EnsureProgressMeetLines(play: false);
        EnsureContinuousSquareRings(play: false);
        EnsureEdgeRollingSquare(play: false);

        if (continuousSquareRings != null)
            continuousSquareRings.PreloadHidden();
        if (edgeRollingSquare != null)
            edgeRollingSquare.PreloadHidden();

        SplashWhiteBlock[] blocks = GetComponentsInChildren<SplashWhiteBlock>(true);
        for (int i = 0; i < blocks.Length; i++)
        {
            if (blocks[i] != null)
                blocks[i].HideImmediate();
        }

        HideContinuousSquareRingsUntilPlay();
    }

    private void HideContinuousSquareRingsUntilPlay()
    {
        SplashContinuousSquareRings[] all = GetComponentsInChildren<SplashContinuousSquareRings>(true);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] != null)
                all[i].PreloadHidden();
        }
    }

    /// <summary>准备长按交互：显示面板，隐藏白色方块，标题打字机播一次。</summary>
    public void PrepareHoldInteraction()
    {
        GameObject root = PanelRoot;
        if (root != null && !root.activeSelf)
            root.SetActive(true);

        EnsureOcclusion();
        EnsureTitle(playTypewriter: true);
        EnsureProgressMeetLines(play: true);
        EnsureContinuousSquareRings(play: true);
        EnsureEdgeRollingSquare(play: true);

        SplashWhiteBlock[] blocks = GetComponentsInChildren<SplashWhiteBlock>(true);
        for (int i = 0; i < blocks.Length; i++)
        {
            if (blocks[i] != null)
                blocks[i].HideImmediate();
        }
    }

    /// <summary>确保左右向中间延伸的线段组件存在（物体需在 Inspector 里自己拖引用）。</summary>
    public SplashProgressMeetLines EnsureProgressMeetLines(bool play = false)
    {
        if (progressMeetLines == null)
            progressMeetLines = GetComponentInChildren<SplashProgressMeetLines>(true);

        if (progressMeetLines == null && autoCreateProgressMeetLines)
        {
            Transform parent = ContentRoot;
            var go = new GameObject("ProgressMeetLines");
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                UnityEditor.Undo.RegisterCreatedObjectUndo(go, "Create ProgressMeetLines");
                go.transform.SetParent(parent, false);
                progressMeetLines = UnityEditor.Undo.AddComponent<SplashProgressMeetLines>(go);
                UnityEditor.EditorUtility.SetDirty(this);
                UnityEditor.EditorUtility.SetDirty(go);
                if (!Application.isPlaying)
                    UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(go.scene);
            }
            else
#endif
            {
                go.transform.SetParent(parent, false);
                progressMeetLines = go.AddComponent<SplashProgressMeetLines>();
            }
        }

        if (progressMeetLines != null)
        {
            if (!Application.isPlaying)
                progressMeetLines.RefreshEditorPreview();
            else if (play)
                progressMeetLines.Play();
        }

        return progressMeetLines;
    }

    /// <summary>确保中心实心方块 + 持续外扩圈存在，并在开屏时开始循环播放。</summary>
    public SplashContinuousSquareRings EnsureContinuousSquareRings(bool play = false)
    {
        if (continuousSquareRings == null)
            continuousSquareRings = GetComponentInChildren<SplashContinuousSquareRings>(true);

        if (continuousSquareRings == null && autoCreateContinuousSquareRings)
        {
            Transform parent = ContentRoot;
            var go = new GameObject("ContinuousSquareRings");
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                UnityEditor.Undo.RegisterCreatedObjectUndo(go, "Create ContinuousSquareRings");
                go.transform.SetParent(parent, false);
                continuousSquareRings = UnityEditor.Undo.AddComponent<SplashContinuousSquareRings>(go);
                UnityEditor.EditorUtility.SetDirty(this);
                UnityEditor.EditorUtility.SetDirty(go);
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(go.scene);
            }
            else
#endif
            {
                go.transform.SetParent(parent, false);
                continuousSquareRings = go.AddComponent<SplashContinuousSquareRings>();
            }
        }

        if (continuousSquareRings != null && Application.isPlaying && play)
            continuousSquareRings.Play();

        return continuousSquareRings;
    }

    /// <summary>确保左边滚方块存在，并在开屏时开始循环播放。</summary>
    public SplashEdgeRollingSquare EnsureEdgeRollingSquare(bool play = false)
    {
        if (edgeRollingSquare == null)
            edgeRollingSquare = GetComponentInChildren<SplashEdgeRollingSquare>(true);
        if (edgeRollingSquare == null)
            edgeRollingSquare = FindObjectOfType<SplashEdgeRollingSquare>();

        if (edgeRollingSquare == null && autoCreateEdgeRollingSquare)
        {
            Transform parent = ContentRoot;
            var go = new GameObject("EdgeRollingSquare");
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                UnityEditor.Undo.RegisterCreatedObjectUndo(go, "Create EdgeRollingSquare");
                go.transform.SetParent(parent, false);
                edgeRollingSquare = UnityEditor.Undo.AddComponent<SplashEdgeRollingSquare>(go);
                UnityEditor.EditorUtility.SetDirty(this);
                UnityEditor.EditorUtility.SetDirty(go);
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(go.scene);
            }
            else
#endif
            {
                go.transform.SetParent(parent, false);
                edgeRollingSquare = go.AddComponent<SplashEdgeRollingSquare>();
            }
        }

        if (edgeRollingSquare != null && Application.isPlaying && play)
        {
            if (!edgeRollingSquare.gameObject.activeSelf)
                edgeRollingSquare.gameObject.SetActive(true);
            edgeRollingSquare.Stop();
            edgeRollingSquare.Play();
        }

        return edgeRollingSquare;
    }

    public void BeginHoldAt(Vector3 worldPosition)
    {
        SplashWhiteBlock[] blocks = GetComponentsInChildren<SplashWhiteBlock>(true);
        bool started = false;
        for (int i = 0; i < blocks.Length; i++)
        {
            SplashWhiteBlock block = blocks[i];
            if (block == null || !block.IsInsideMoveBounds(worldPosition))
                continue;

            if (!started)
            {
                Show();
                HideContinuousSquareRings();
                started = true;
            }

            block.BeginHoldAt(worldPosition);
        }
    }

    /// <summary>该世界坐标是否允许开始长按白块（无块或任一块范围内为真）。</summary>
    public bool CanBeginHoldAt(Vector3 worldPosition)
    {
        SplashWhiteBlock[] blocks = GetComponentsInChildren<SplashWhiteBlock>(true);
        if (blocks == null || blocks.Length == 0)
            return true;

        for (int i = 0; i < blocks.Length; i++)
        {
            if (blocks[i] != null && blocks[i].IsInsideMoveBounds(worldPosition))
                return true;
        }

        return false;
    }

    /// <summary>2s 后长按出现白块时隐藏持续外扩圈。</summary>
    public void HideContinuousSquareRings()
    {
        if (continuousSquareRings == null)
            continuousSquareRings = GetComponentInChildren<SplashContinuousSquareRings>(true);

        if (continuousSquareRings != null)
            continuousSquareRings.Hide();

        SplashContinuousSquareRings[] all = GetComponentsInChildren<SplashContinuousSquareRings>(true);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] != null && all[i] != continuousSquareRings)
                all[i].Hide();
        }
    }

    public void UpdateHoldWorldPosition(Vector3 worldPosition)
    {
        SplashWhiteBlock[] blocks = GetComponentsInChildren<SplashWhiteBlock>(true);
        for (int i = 0; i < blocks.Length; i++)
        {
            if (blocks[i] != null)
                blocks[i].UpdateHoldWorldPosition(worldPosition);
        }
    }

    public void ReleaseHold()
    {
        SplashWhiteBlock[] blocks = GetComponentsInChildren<SplashWhiteBlock>(true);
        for (int i = 0; i < blocks.Length; i++)
        {
            if (blocks[i] != null)
                blocks[i].ReleaseHold();
        }
    }

    public bool AnyHolding()
    {
        SplashWhiteBlock[] blocks = GetComponentsInChildren<SplashWhiteBlock>(true);
        for (int i = 0; i < blocks.Length; i++)
        {
            if (blocks[i] != null && blocks[i].IsHolding)
                return true;
        }

        return false;
    }

    /// <summary>旧接口：自动抬起+落下。</summary>
    public void Play()
    {
        Show();
        SplashWhiteBlock[] blocks = GetComponentsInChildren<SplashWhiteBlock>(true);
        for (int i = 0; i < blocks.Length; i++)
        {
            if (blocks[i] != null)
                blocks[i].Play();
        }
    }

    public void Stop()
    {
        SplashWhiteBlock[] blocks = GetComponentsInChildren<SplashWhiteBlock>(true);
        for (int i = 0; i < blocks.Length; i++)
        {
            if (blocks[i] != null)
                blocks[i].Stop();
        }
    }

    /// <summary>停止面板内全部开屏内容并隐藏。</summary>
    public void DisableAllSplashContent()
    {
        // 先藏标题/边滚，再结束剪贴，避免蒙版一关它们闪回一帧
        HideSplashChrome();
        EndShockwaveClip();
        Stop();

        if (occlusionRenderer != null)
        {
            occlusionRenderer.enabled = false;
            if (occlusionRenderer.gameObject.activeSelf)
                occlusionRenderer.gameObject.SetActive(false);
        }

        Hide();
    }

    public IEnumerator WaitUntilFinished()
    {
        SplashWhiteBlock[] blocks = GetComponentsInChildren<SplashWhiteBlock>(true);
        bool hasBlock = false;
        for (int i = 0; i < blocks.Length; i++)
        {
            if (blocks[i] != null)
                hasBlock = true;
        }

        if (hasBlock)
        {
            while (true)
            {
                bool anyPlaying = false;
                for (int i = 0; i < blocks.Length; i++)
                {
                    if (blocks[i] != null && (blocks[i].IsPlaying || blocks[i].IsHolding))
                    {
                        anyPlaying = true;
                        break;
                    }
                }

                if (!anyPlaying)
                    break;
                yield return null;
            }

            yield break;
        }

        float duration = ResolveFallbackDuration();
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
    }

    public float ResolveFallbackDuration()
    {
        float maxBlock = 0f;
        SplashWhiteBlock[] blocks = GetComponentsInChildren<SplashWhiteBlock>(true);
        for (int i = 0; i < blocks.Length; i++)
        {
            if (blocks[i] != null)
                maxBlock = Mathf.Max(maxBlock, blocks[i].TotalDuration);
        }

        if (maxBlock > 0.0001f)
            return maxBlock;

        return Mathf.Max(0f, defaultDurationSeconds);
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (defaultDurationSeconds < 0f)
            defaultDurationSeconds = 0f;
        if (occlusionWorldWidth < 0.01f)
            occlusionWorldWidth = 0.01f;
        if (occlusionWorldHeight < 0.01f)
            occlusionWorldHeight = 0.01f;
        if (occlusionSortingOrder < MinOcclusionSortingOrder)
            occlusionSortingOrder = MinOcclusionSortingOrder;

        if (panelRoot == null)
            panelRoot = gameObject;
        if (contentRoot == null)
        {
            Transform existing = transform.Find("Content");
            if (existing != null)
                contentRoot = existing;
        }

        if (occlusionRenderer != null)
            ApplyOcclusionVisual();

        // 编辑器常驻：自动生成 ProgressMeetLines 并预览汇合态
        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this == null || Application.isPlaying)
                return;
            if (autoCreateProgressMeetLines)
                EnsureProgressMeetLines(play: false);
        };
    }

    [ContextMenu("Ensure Progress Meet Lines")]
    private void ContextEnsureProgressMeetLines()
    {
        EnsureProgressMeetLines(play: false);
        UnityEditor.EditorUtility.SetDirty(this);
    }

    [ContextMenu("Ensure Content Child")]
    private void ContextEnsureContent()
    {
        if (contentRoot != null)
            return;
        var go = new GameObject("Content");
        go.transform.SetParent(transform, false);
        contentRoot = go.transform;
        UnityEditor.EditorUtility.SetDirty(this);
    }
#endif
}
