using UnityEngine;

/// <summary>
/// 成就墙单条预制体：挂在 Achievement 条目根物体上，供 AchievementWallView 绑定数据。
/// </summary>
[AddComponentMenu("Tetris/Achievement Wall Item")]
public class AchievementWallItem : MonoBehaviour
{
    [Header("引用")]
    [ChineseLabel("背景精灵")]
    [SerializeField] private SpriteRenderer backgroundRenderer;

    [ChineseLabel("图标精灵")]
    [SerializeField] private SpriteRenderer iconRenderer;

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

    [ChineseLabel("标题文字")]
    [SerializeField] private TextMesh titleText;

    [ChineseLabel("描述文字")]
    [SerializeField] private TextMesh descriptionText;

    [ChineseLabel("完成日期")]
    [SerializeField] private TextMesh dateText;

    [Header("文字")]
    [ChineseLabel("标题颜色")]
    [SerializeField] private Color titleColor = new Color(1f, 1f, 1f, 1f);

    [ChineseLabel("描述颜色")]
    [SerializeField] private Color descriptionColor = new Color(0.85f, 0.85f, 0.85f, 1f);

    [ChineseLabel("日期颜色")]
    [SerializeField] private Color dateColor = Color.white;

    [Header("完成日期")]
    [ChineseLabel("日期本地位置")]
    [SerializeField] private Vector3 dateLocalPosition = new Vector3(2.35f, 0.25f, 0f);

    [ChineseLabel("字符大小")]
    [SerializeField, Min(0.01f)] private float dateCharacterSize = 0.1f;

    [ChineseLabel("字体大小")]
    [SerializeField, Min(1)] private int dateFontSize = 24;

    [ChineseLabel("行间距")]
    [SerializeField, Min(0.01f)] private float dateLineSpacing = 1f;

    [ChineseLabel("制表符大小")]
    [SerializeField, Min(0.01f)] private float dateTabSize = 4f;

    [ChineseLabel("富文本")]
    [SerializeField] private bool dateRichText = true;

    [Header("未解锁")]
    [ChineseLabel("未解锁透明度")]
    [SerializeField, Range(0f, 1f)] private float lockedAlpha = 0.75f;

    [ChineseLabel("未解锁隐藏描述")]
    [SerializeField] private bool hideDescriptionWhenLocked;

    private AchievementDefinition _definition;
    private bool _lastUnlocked;
    private float _targetIconSize;
    private bool _targetIconSizeResolved;
    private GifSpriteAnimator _iconAnimator;

    private void Awake()
    {
        ResolveTargetIconSize();
    }

    private void OnEnable()
    {
        Font.textureRebuilt += OnFontTextureRebuilt;

        if (!Application.isPlaying || _definition == null)
            return;

        ApplyIcon(_definition);
        ApplyUnlockedVisual(_lastUnlocked);
    }

    private void OnDisable()
    {
        Font.textureRebuilt -= OnFontTextureRebuilt;
    }

    private void OnFontTextureRebuilt(Font font)
    {
        if (font == null)
            return;

        // 图集重建后强制重写 text，刷新 UV；否则手机端易残留错字。
        RefreshTextMeshIfFont(titleText, font);
        RefreshTextMeshIfFont(descriptionText, font);
        RefreshTextMeshIfFont(dateText, font);
    }

    private static void RefreshTextMeshIfFont(TextMesh textMesh, Font font)
    {
        if (textMesh == null || textMesh.font != font)
            return;

        string text = textMesh.text;
        textMesh.text = string.Empty;
        textMesh.text = text ?? string.Empty;
        TextMeshPointFilter.Apply(textMesh);
    }

    /// <summary>写入 TextMesh，并预请求字形进动态字体图集（手机端改描述后尤其需要）。</summary>
    private static void ApplyTextMeshContent(TextMesh textMesh, string content)
    {
        if (textMesh == null)
            return;

        string text = content ?? string.Empty;
        if (textMesh.font != null && !string.IsNullOrEmpty(text))
            textMesh.font.RequestCharactersInTexture(text, textMesh.fontSize, textMesh.fontStyle);

        textMesh.text = text;
        TextMeshPointFilter.Apply(textMesh);
    }

    public bool HasDefinition => _definition != null;

    public string BoundDefinitionId => _definition != null ? _definition.Id : null;

    public AchievementDefinition BoundDefinition => _definition;

    public void ApplyLockedStyle(float alpha, bool hideDescription)
    {
        lockedAlpha = Mathf.Clamp01(alpha);
        hideDescriptionWhenLocked = hideDescription;
        if (_definition != null)
            ApplyUnlockedVisual(_lastUnlocked);
    }

    private void Start()
    {
        if (_definition == null)
            return;

        ApplyIcon(_definition);
        ApplyUnlockedVisual(_lastUnlocked);
    }

    public void RefreshUnlocked(AchievementSystem system)
    {
        if (_definition == null || system == null)
            return;

        Bind(_definition, system.IsUnlocked(_definition), system);
    }

    public void Bind(AchievementDefinition definition, bool unlocked, AchievementSystem system = null)
    {
        if (definition == null)
            return;

        _definition = definition;
        _lastUnlocked = unlocked;
        ApplyIcon(definition);

        if (titleText != null)
        {
            ApplyTextMeshContent(titleText, definition.Title);
        }

        if (descriptionText != null)
        {
            bool showDescription = unlocked || !hideDescriptionWhenLocked;
            string description = showDescription
                ? (system != null ? system.GetDisplayDescription(definition) : definition.Description)
                : string.Empty;
            ApplyTextMeshContent(descriptionText, description);
        }

        ApplyDateText(definition, unlocked);
        ApplyUnlockedVisual(unlocked);
    }

    private void ApplyIcon(AchievementDefinition definition)
    {
        if (iconRenderer == null || definition == null)
            return;

        Sprite[] frames = definition.GetIconFrames();
        Sprite first = frames.Length > 0 ? frames[0] : definition.Icon;

        iconRenderer.sprite = first;
        iconRenderer.enabled = first != null;

        if (adaptiveIconSize && first != null)
        {
            ResolveTargetIconSize();
            float targetSize = GetEffectiveTargetIconSize();
            if (targetSize > 0f)
                AchievementIconFitUtility.FitSquare(iconRenderer, targetSize);
        }

        EnsureIconAnimator();
        if (_iconAnimator != null)
            _iconAnimator.Play(frames, definition.IconAnimFps);
    }

    private void EnsureIconAnimator()
    {
        if (_iconAnimator != null || iconRenderer == null)
            return;

        _iconAnimator = iconRenderer.GetComponent<GifSpriteAnimator>();
        if (_iconAnimator == null)
            _iconAnimator = iconRenderer.gameObject.AddComponent<GifSpriteAnimator>();
    }

    private float GetEffectiveTargetIconSize()
    {
        ResolveTargetIconSize();

        float target = _targetIconSize;
        float backgroundCap = MeasureBackgroundIconCap();
        if (backgroundCap > 0f)
            target = target > 0f ? Mathf.Min(target, backgroundCap) : backgroundCap;

        return target;
    }

    private float MeasureBackgroundIconCap()
    {
        if (backgroundRenderer == null || backgroundRenderer.sprite == null)
            return 0f;

        Vector3 bgScale = backgroundRenderer.transform.localScale;
        Vector2 bgSize = AchievementIconFitUtility.GetSpriteUnitSize(backgroundRenderer.sprite);
        float bgHeight = Mathf.Abs(bgSize.y * bgScale.y);
        return bgHeight * backgroundHeightRatio;
    }

    private void ResolveTargetIconSize()
    {
        if (_targetIconSizeResolved)
            return;

        if (referenceIconSize > 0f)
        {
            _targetIconSize = referenceIconSize;
            _targetIconSizeResolved = true;
            return;
        }

        if (referenceIconSprite != null)
        {
            Vector3 templateScale = referenceIconLocalScale;
            if (templateScale == Vector3.zero)
                templateScale = Vector3.one;

            _targetIconSize = AchievementIconFitUtility.MeasureSquareSize(referenceIconSprite, templateScale);
            if (_targetIconSize > 0f)
            {
                _targetIconSizeResolved = true;
                return;
            }
        }

        _targetIconSize = MeasureBackgroundIconCap();
        _targetIconSizeResolved = _targetIconSize > 0f;
    }

    private void ApplyDateText(AchievementDefinition definition, bool unlocked)
    {
        EnsureDateText();
        if (dateText == null)
            return;

        if (unlocked)
        {
            ApplyTextMeshContent(dateText, AchievementStore.GetUnlockDateText(definition.Id));
            dateText.gameObject.SetActive(!string.IsNullOrEmpty(dateText.text));
        }
        else
        {
            ApplyTextMeshContent(dateText, string.Empty);
            dateText.gameObject.SetActive(false);
        }

        TextMeshPointFilter.Apply(dateText);
    }

    private void EnsureDateText()
    {
        if (dateText != null)
            return;

        Transform existing = transform.Find("Date");
        if (existing != null)
        {
            dateText = existing.GetComponent<TextMesh>();
            if (dateText != null)
                ApplyDateStyle(dateText, existing);
            return;
        }

        var dateGo = new GameObject("Date");
        dateGo.transform.SetParent(transform, false);
        dateGo.transform.localPosition = dateLocalPosition;

        dateText = dateGo.AddComponent<TextMesh>();
        dateText.font = ResolveReferenceFont();
        ApplyDateStyle(dateText, dateGo.transform);

        MeshRenderer dateRenderer = dateText.GetComponent<MeshRenderer>();
        MeshRenderer referenceRenderer = ResolveReferenceTextRenderer();
        if (dateRenderer != null && referenceRenderer != null)
        {
            dateRenderer.sortingLayerID = referenceRenderer.sortingLayerID;
            dateRenderer.sortingOrder = referenceRenderer.sortingOrder;
        }
    }

    private void ApplyDateStyle(TextMesh text, Transform textTransform)
    {
        if (text == null)
            return;

        textTransform.localPosition = dateLocalPosition;
        text.anchor = TextAnchor.MiddleRight;
        text.alignment = TextAlignment.Right;
        text.offsetZ = 0f;
        text.characterSize = dateCharacterSize;
        text.lineSpacing = dateLineSpacing;
        text.tabSize = dateTabSize;
        text.fontSize = dateFontSize;
        text.fontStyle = FontStyle.Normal;
        text.richText = dateRichText;
        text.color = dateColor;
    }

    private Font ResolveReferenceFont()
    {
        if (descriptionText != null && descriptionText.font != null)
            return descriptionText.font;
        if (titleText != null && titleText.font != null)
            return titleText.font;
        return dateText != null ? dateText.font : null;
    }

    private MeshRenderer ResolveReferenceTextRenderer()
    {
        if (descriptionText != null)
            return descriptionText.GetComponent<MeshRenderer>();
        if (titleText != null)
            return titleText.GetComponent<MeshRenderer>();
        return null;
    }

    private void ApplyUnlockedVisual(bool unlocked)
    {
        float alpha = unlocked ? 1f : lockedAlpha;

        if (backgroundRenderer != null)
        {
            Color c = backgroundRenderer.color;
            c.a = alpha;
            backgroundRenderer.color = c;
        }

        if (iconRenderer != null)
        {
            Color c = iconRenderer.color;
            c.a = alpha;
            iconRenderer.color = c;
        }

        if (titleText != null)
        {
            Color c = titleColor;
            c.a = alpha;
            titleText.color = c;
        }

        if (descriptionText != null)
        {
            Color c = descriptionColor;
            if (unlocked)
                c.a = 1f;
            else if (hideDescriptionWhenLocked)
                c.a = 0f;
            else
                c.a = lockedAlpha;
            descriptionText.color = c;
        }

        if (dateText != null && dateText.gameObject.activeSelf)
        {
            Color c = dateColor;
            c.a = 1f;
            dateText.color = c;
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (backgroundRenderer == null)
            backgroundRenderer = transform.Find("Background")?.GetComponent<SpriteRenderer>();
        if (iconRenderer == null)
            iconRenderer = transform.Find("Icon")?.GetComponent<SpriteRenderer>();
        if (titleText == null)
            titleText = transform.Find("Title")?.GetComponent<TextMesh>();
        if (descriptionText == null)
            descriptionText = transform.Find("Description")?.GetComponent<TextMesh>();
        if (dateText == null)
            dateText = transform.Find("Date")?.GetComponent<TextMesh>();

        if (lockedAlpha < 0f)
            lockedAlpha = 0f;

        if (!Application.isPlaying)
        {
            if (iconRenderer != null)
                referenceIconLocalScale = iconRenderer.transform.localScale;

            Sprite templateSprite = referenceIconSprite != null
                ? referenceIconSprite
                : iconRenderer != null ? iconRenderer.sprite : null;

            if (templateSprite != null)
            {
                Vector3 scale = referenceIconLocalScale;
                if (scale == Vector3.zero)
                    scale = Vector3.one;

                float measured = AchievementIconFitUtility.MeasureSquareSize(templateSprite, scale);
                if (measured > 0f)
                    referenceIconSize = measured;
            }

            ApplyUnlockedVisual(false);
            return;
        }

        RefreshVisualFromUnlockState();
    }

    private void RefreshVisualFromUnlockState()
    {
        if (_definition == null)
        {
            ApplyUnlockedVisual(false);
            return;
        }

        AchievementSystem system = AchievementSystem.Instance;
        bool unlocked = system != null && system.IsUnlocked(_definition);
        ApplyUnlockedVisual(unlocked);
    }
#endif
}
