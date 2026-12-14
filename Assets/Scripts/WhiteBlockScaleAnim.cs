using System.Collections;
using UnityEngine;

/// <summary>
/// 白色方块：按曲线从大到小变速缩小。
/// 放在开屏面板 Content 下，由面板 Play 时触发。
/// </summary>
[AddComponentMenu("Tetris/白色方块")]
[RequireComponent(typeof(SpriteRenderer))]
public class WhiteBlockScaleAnim : MonoBehaviour
{
    private static Sprite _whiteSprite;

    [Header("渲染")]
    [ChineseLabel("方块渲染")]
    [SerializeField] private SpriteRenderer spriteRenderer;

    [ChineseLabel("颜色")]
    [SerializeField] private Color color = Color.white;

    [ChineseLabel("排序顺序")]
    [SerializeField] private int sortingOrder = 5000;

    [Header("缩放动画")]
    [ChineseLabel("起始缩放")]
    [SerializeField] private Vector3 startScale = new Vector3(20f, 20f, 1f);

    [ChineseLabel("结束缩放")]
    [SerializeField] private Vector3 endScale = Vector3.zero;

    [ChineseLabel("时长(秒)")]
    [SerializeField, Min(0.01f)] private float duration = 1.2f;

    [ChineseLabel("缩放曲线")]
    [Tooltip("横轴=时间归一化，纵轴=插值权重；曲线决定变速")]
    [SerializeField] private AnimationCurve scaleCurve = CreateDefaultShrinkCurve();

    [ChineseLabel("启用时自动播放")]
    [SerializeField] private bool playOnEnable;

    [ChineseLabel("播完后隐藏")]
    [SerializeField] private bool hideWhenFinished = true;

    private Coroutine _playing;
    private bool _finished = true;

    public bool IsPlaying => _playing != null;
    public bool IsFinished => _finished;
    public float Duration => Mathf.Max(0.01f, duration);

    private void Awake()
    {
        EnsureRenderer();
        ApplyVisual();
        transform.localScale = startScale;
    }

    private void OnEnable()
    {
        if (playOnEnable)
            Play();
    }

    private void OnDisable()
    {
        StopPlay(keepScale: true);
    }

    /// <summary>从头播放缩小动画。</summary>
    public void Play()
    {
        EnsureRenderer();
        ApplyVisual();
        gameObject.SetActive(true);
        if (spriteRenderer != null)
            spriteRenderer.enabled = true;

        StopPlay(keepScale: false);
        transform.localScale = startScale;
        _finished = false;
        _playing = StartCoroutine(PlayRoutine());
    }

    public void Stop()
    {
        StopPlay(keepScale: true);
        _finished = true;
    }

    public IEnumerator WaitUntilFinished()
    {
        while (!_finished)
            yield return null;
    }

    private IEnumerator PlayRoutine()
    {
        float dur = Duration;
        float elapsed = 0f;
        AnimationCurve curve = scaleCurve != null && scaleCurve.length > 0
            ? scaleCurve
            : CreateDefaultShrinkCurve();

        transform.localScale = startScale;
        while (elapsed < dur)
        {
            elapsed += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(elapsed / dur);
            float w = Mathf.Clamp01(curve.Evaluate(u));
            transform.localScale = Vector3.LerpUnclamped(startScale, endScale, w);
            yield return null;
        }

        transform.localScale = endScale;
        _playing = null;
        _finished = true;

        if (hideWhenFinished && spriteRenderer != null)
            spriteRenderer.enabled = false;
    }

    private void StopPlay(bool keepScale)
    {
        if (_playing != null)
        {
            StopCoroutine(_playing);
            _playing = null;
        }

        if (!keepScale)
            transform.localScale = startScale;
    }

    private void EnsureRenderer()
    {
        if (spriteRenderer == null)
            spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer == null)
            spriteRenderer = gameObject.AddComponent<SpriteRenderer>();

        if (spriteRenderer.sprite == null)
            spriteRenderer.sprite = GetWhiteSprite();
    }

    private void ApplyVisual()
    {
        if (spriteRenderer == null)
            return;

        spriteRenderer.color = color;
        spriteRenderer.sortingOrder = sortingOrder;
        if (spriteRenderer.sprite == null)
            spriteRenderer.sprite = GetWhiteSprite();
    }

    private static Sprite GetWhiteSprite()
    {
        if (_whiteSprite != null)
            return _whiteSprite;

        Texture2D tex = Texture2D.whiteTexture;
        _whiteSprite = Sprite.Create(
            tex,
            new Rect(0f, 0f, tex.width, tex.height),
            new Vector2(0.5f, 0.5f),
            tex.width);
        return _whiteSprite;
    }

    /// <summary>默认：先慢后快再收住（EaseInOut 偏向后段加速缩小）。</summary>
    private static AnimationCurve CreateDefaultShrinkCurve()
    {
        return new AnimationCurve(
            new Keyframe(0f, 0f, 0f, 0f),
            new Keyframe(0.35f, 0.15f, 0.5f, 0.5f),
            new Keyframe(1f, 1f, 2f, 0f));
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (duration < 0.01f)
            duration = 0.01f;
        if (scaleCurve == null || scaleCurve.length == 0)
            scaleCurve = CreateDefaultShrinkCurve();

        if (spriteRenderer == null)
            spriteRenderer = GetComponent<SpriteRenderer>();
        if (!Application.isPlaying)
        {
            EnsureRenderer();
            ApplyVisual();
            transform.localScale = startScale;
        }
    }
#endif
}
