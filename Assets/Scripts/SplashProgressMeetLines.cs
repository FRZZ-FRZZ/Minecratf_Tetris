using System.Collections;
using UnityEngine;

/// <summary>
/// 开屏进度条：用列表记录每个物体的引用、X 起止尺寸与延伸时长；只改 localScale.x。
/// 位置/轴心请在场景里自己摆好。
/// </summary>
[ExecuteAlways]
[AddComponentMenu("Tetris/Splash Progress Meet Lines")]
public class SplashProgressMeetLines : MonoBehaviour
{
    [System.Serializable]
    public class MeetLineEntry
    {
        [ChineseLabel("物体")]
        public Transform target;

        [ChineseLabel("起始长度(X)")]
        public float startLengthX;

        [ChineseLabel("延伸长度(X)")]
        public float fullLengthX = 4f;

        [ChineseLabel("延伸时长(秒)")]
        public float extendSeconds = 0.55f;
    }

    [Header("线段列表")]
    [ChineseLabel("线段条目")]
    [Tooltip("每项：物体引用、起始/延伸 X 长度、延伸时长")]
    [SerializeField] private MeetLineEntry[] lines =
    {
        new MeetLineEntry { startLengthX = 0f, fullLengthX = 4f, extendSeconds = 0.55f },
        new MeetLineEntry { startLengthX = 0f, fullLengthX = 4f, extendSeconds = 0.55f },
    };

    [Header("动画")]
    [ChineseLabel("延伸曲线")]
    [SerializeField] private AnimationCurve extendCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [ChineseLabel("启用时自动播放")]
    [SerializeField] private bool playOnEnable;

    [Header("显示")]
    [ChineseLabel("编辑器预览汇合态")]
    [SerializeField] private bool editorPreviewComplete = true;

    [ChineseLabel("线段排序层级")]
    [Tooltip("应高于白色方块，避免被盖住")]
    [SerializeField] private int lineSortingOrder = 510;

    // 旧字段：仅用于从场景旧序列化数据迁移到 lines
    [SerializeField, HideInInspector] private Transform leftObject;
    [SerializeField, HideInInspector] private Transform rightObject;
    [SerializeField, HideInInspector] private Transform extraObject;
    [SerializeField, HideInInspector] private float fullLengthX = 4f;
    [SerializeField, HideInInspector] private float startLengthX;
    [SerializeField, HideInInspector] private float extraFullLengthX = 4f;
    [SerializeField, HideInInspector] private float extraStartLengthX;
    [SerializeField, HideInInspector] private float extendSeconds = 0.55f;
    [SerializeField, HideInInspector] private bool _migratedFromLegacy;

    private Coroutine _playCo;
    private bool _playing;
    private float[] _baseY;
    private float[] _baseZ;
    private bool _basesCaptured;

    public bool IsPlaying => _playing;

    public float Duration
    {
        get
        {
            MeetLineEntry[] list = GetLines();
            float max = 0.01f;
            for (int i = 0; i < list.Length; i++)
            {
                if (list[i] == null || list[i].target == null)
                    continue;
                max = Mathf.Max(max, Mathf.Max(0.01f, list[i].extendSeconds));
            }

            return max;
        }
    }

    private void Awake()
    {
        TryMigrateLegacyFields();
        CaptureBaseScales();
        ApplyLineSortingOrders();
        if (Application.isPlaying)
            ApplyElapsed(0f);
        else
            RefreshEditorPreview();
    }

    private void OnEnable()
    {
        TryMigrateLegacyFields();
        CaptureBaseScales();
        ApplyLineSortingOrders();
        if (!Application.isPlaying)
        {
            RefreshEditorPreview();
            return;
        }

        if (playOnEnable)
            Play();
    }

    private void OnDisable()
    {
        if (!Application.isPlaying)
            return;
        StopCoroutineIfAny();
        _playing = false;
    }

    /// <summary>播放：列表中每个物体按各自起止 X 与时长延伸。</summary>
    public void Play()
    {
        if (!Application.isPlaying)
        {
            RefreshEditorPreview();
            return;
        }

        TryMigrateLegacyFields();
        if (!HasAnyTarget())
        {
            Debug.LogWarning("[SplashProgressMeetLines] 线段列表中未指定任何物体引用。", this);
            return;
        }

        CaptureBaseScales();
        ApplyLineSortingOrders();
        StopCoroutineIfAny();
        gameObject.SetActive(true);
        ApplyElapsed(0f);
        _playCo = StartCoroutine(CoExtend());
    }

    public void Stop()
    {
        StopCoroutineIfAny();
        _playing = false;
        if (!Application.isPlaying)
        {
            RefreshEditorPreview();
            return;
        }

        ApplyElapsed(0f);
    }

    public void SnapComplete()
    {
        StopCoroutineIfAny();
        CaptureBaseScales();
        ApplyElapsed(Duration);
        _playing = false;
    }

    public void RefreshEditorPreview()
    {
        if (Application.isPlaying)
            return;

        TryMigrateLegacyFields();
        CaptureBaseScales();
        ApplyElapsed(editorPreviewComplete ? Duration : 0f);
    }

    public IEnumerator WaitUntilFinished()
    {
        while (_playing)
            yield return null;
    }

    private IEnumerator CoExtend()
    {
        _playing = true;
        float total = Duration;
        float elapsed = 0f;
        ApplyElapsed(0f);
        while (elapsed < total)
        {
            elapsed += Time.unscaledDeltaTime;
            ApplyElapsed(elapsed);
            yield return null;
        }

        ApplyElapsed(total);
        _playing = false;
        _playCo = null;
    }

    private MeetLineEntry[] GetLines()
    {
        return lines != null ? lines : System.Array.Empty<MeetLineEntry>();
    }

    private bool HasAnyTarget()
    {
        MeetLineEntry[] list = GetLines();
        for (int i = 0; i < list.Length; i++)
        {
            if (list[i] != null && list[i].target != null)
                return true;
        }

        return false;
    }

    private void CaptureBaseScales()
    {
        MeetLineEntry[] list = GetLines();
        if (_baseY == null || _baseY.Length != list.Length)
        {
            _baseY = new float[list.Length];
            _baseZ = new float[list.Length];
        }

        for (int i = 0; i < list.Length; i++)
        {
            MeetLineEntry entry = list[i];
            if (entry == null || entry.target == null)
            {
                _baseY[i] = 1f;
                _baseZ[i] = 1f;
                continue;
            }

            Vector3 s = entry.target.localScale;
            _baseY[i] = s.y;
            _baseZ[i] = s.z;
        }

        _basesCaptured = true;
    }

    private void ApplyLineSortingOrders()
    {
        MeetLineEntry[] list = GetLines();
        for (int i = 0; i < list.Length; i++)
        {
            MeetLineEntry entry = list[i];
            if (entry == null || entry.target == null)
                continue;
            var sr = entry.target.GetComponent<SpriteRenderer>();
            if (sr != null)
                sr.sortingOrder = lineSortingOrder;
        }
    }

    private void ApplyElapsed(float elapsed)
    {
        if (!_basesCaptured)
            CaptureBaseScales();

        MeetLineEntry[] list = GetLines();
        AnimationCurve curve = extendCurve != null && extendCurve.length > 0
            ? extendCurve
            : AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        for (int i = 0; i < list.Length; i++)
        {
            MeetLineEntry entry = list[i];
            if (entry == null || entry.target == null)
                continue;

            float dur = Mathf.Max(0.01f, entry.extendSeconds);
            float u = Mathf.Clamp01(elapsed / dur);
            float w = Mathf.Clamp01(curve.Evaluate(u));
            float x = Mathf.Lerp(
                Mathf.Max(0f, entry.startLengthX),
                Mathf.Max(0.01f, entry.fullLengthX),
                w);

            float by = _baseY != null && i < _baseY.Length ? _baseY[i] : entry.target.localScale.y;
            float bz = _baseZ != null && i < _baseZ.Length ? _baseZ[i] : entry.target.localScale.z;
            entry.target.localScale = new Vector3(x, by, bz);
        }
    }

    private void StopCoroutineIfAny()
    {
        if (_playCo == null)
            return;
        StopCoroutine(_playCo);
        _playCo = null;
        _playing = false;
    }

    private void TryMigrateLegacyFields()
    {
        if (_migratedFromLegacy)
            return;

        bool hasLegacy =
            leftObject != null ||
            rightObject != null ||
            extraObject != null;

        if (!hasLegacy)
        {
            _migratedFromLegacy = true;
            return;
        }

        // 若列表已有有效引用，只标记完成，避免覆盖用户新配置
        if (HasAnyTarget())
        {
            _migratedFromLegacy = true;
            return;
        }

        int count = 0;
        if (leftObject != null)
            count++;
        if (rightObject != null)
            count++;
        if (extraObject != null)
            count++;

        var migrated = new MeetLineEntry[count];
        int idx = 0;
        float sideStart = Mathf.Max(0f, startLengthX);
        float sideFull = Mathf.Max(0.01f, fullLengthX);
        float sideDur = Mathf.Max(0.01f, extendSeconds);

        if (leftObject != null)
        {
            migrated[idx++] = new MeetLineEntry
            {
                target = leftObject,
                startLengthX = sideStart,
                fullLengthX = sideFull,
                extendSeconds = sideDur,
            };
        }

        if (rightObject != null)
        {
            migrated[idx++] = new MeetLineEntry
            {
                target = rightObject,
                startLengthX = sideStart,
                fullLengthX = sideFull,
                extendSeconds = sideDur,
            };
        }

        if (extraObject != null)
        {
            migrated[idx] = new MeetLineEntry
            {
                target = extraObject,
                startLengthX = Mathf.Max(0f, extraStartLengthX),
                fullLengthX = Mathf.Max(0.01f, extraFullLengthX),
                extendSeconds = sideDur,
            };
        }

        lines = migrated;
        _migratedFromLegacy = true;

#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            UnityEditor.EditorUtility.SetDirty(this);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
        }
#endif
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (lines != null)
        {
            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i] == null)
                    continue;
                if (lines[i].fullLengthX < 0.01f)
                    lines[i].fullLengthX = 0.01f;
                if (lines[i].startLengthX < 0f)
                    lines[i].startLengthX = 0f;
                if (lines[i].extendSeconds < 0.01f)
                    lines[i].extendSeconds = 0.01f;
            }
        }

        if (extendCurve == null || extendCurve.length == 0)
            extendCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        TryMigrateLegacyFields();

        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this == null)
                return;
            if (!Application.isPlaying)
                RefreshEditorPreview();
        };
    }
#endif
}
