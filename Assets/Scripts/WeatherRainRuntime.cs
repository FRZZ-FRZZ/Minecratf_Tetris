using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// 下雨天气：仿 MC 的 raining 标志 + rainLevel 渐变 + 雨视觉。
/// 与 <see cref="WeatherThunderRuntime"/> 计时独立；雷标志开启时也会拉起降水（雷暴必下雨）。
/// </summary>
[AddComponentMenu("Tetris/Weather Rain Runtime")]
[DisallowMultipleComponent]
[DefaultExecutionOrder(50)]
public sealed class WeatherRainRuntime : MonoBehaviour
{
    public const float DefaultVisualThreshold = 0.2f;

    [Header("调试")]
    [ChineseLabel("强制雨天")]
    [SerializeField] private bool forceRain;

    [ChineseLabel("强制强度")]
    [SerializeField, Range(0f, 1f)] private float forceIntensity = 1f;

    [ChineseLabel("切换快捷键")]
    [Tooltip("调试：立刻切换下雨标志，并重置雨时段计时")]
    [FormerlySerializedAs("toggleKey")]
    [SerializeField] private KeyCode toggleKey = KeyCode.R;

    [Header("雨循环")]
    [ChineseLabel("启用雨循环")]
    [Tooltip("仿 MC rainTime：到期翻转 raining，并重抽时长")]
    [SerializeField] private bool cycleEnabled = true;

    [ChineseLabel("晴最短(秒)")]
    [Tooltip("rain 关闭时长；仿 MC RAIN_DELAY")]
    [SerializeField, Min(1f)] private float clearDurationMin = 90f;

    [ChineseLabel("晴最长(秒)")]
    [SerializeField, Min(1f)] private float clearDurationMax = 300f;

    [ChineseLabel("雨最短(秒)")]
    [Tooltip("rain 开启时长；仿 MC RAIN_DURATION")]
    [SerializeField, Min(1f)] private float rainDurationMin = 45f;

    [ChineseLabel("雨最长(秒)")]
    [SerializeField, Min(1f)] private float rainDurationMax = 120f;

    [Header("雨强渐变")]
    [ChineseLabel("渐变时长(秒)")]
    [SerializeField, Min(0.1f)] private float fadeSeconds = 5f;

    [ChineseLabel("雨可见阈值")]
    [SerializeField, Range(0f, 1f)] private float visualThreshold = DefaultVisualThreshold;

    [Header("引用")]
    [ChineseLabel("棋盘边框")]
    [SerializeField] private TetrisBoardBorder boardBorder;

    [ChineseLabel("雨视觉")]
    [SerializeField] private BoardRainVisual rainVisual;

    [ChineseLabel("雷暴运行时")]
    [SerializeField] private WeatherThunderRuntime thunderRuntime;

    private bool _wantRain;
    private float _rainLevel;
    private float _timeRemaining;
    private bool _cycleInited;
    private bool _thunderDriveActive;
    private float _thunderDriveIntensity = 1f;
    private bool _cycleSuppressedByExclusive;

    /// <summary>下雨标志（强制或循环）。</summary>
    public bool WantRain => forceRain || _wantRain;

    /// <summary>
    /// 是否应降水：下雨标志，或雷暴模块正在驱动降水（雷暴必下雨）。
    /// </summary>
    public bool WantPrecipitation =>
        WantRain || _thunderDriveActive || IsLinkedThunderWanted();

    public float RainLevel => _rainLevel;
    public bool IsVisuallyRaining => _rainLevel > visualThreshold;
    public float VisualThreshold => visualThreshold;
    public bool CycleEnabled => cycleEnabled;
    public bool ForceRain => forceRain;
    public float RainDurationMin => rainDurationMin;
    public float RainDurationMax => rainDurationMax;

    public void SetCycleSuppressedByExclusive(bool suppressed) =>
        _cycleSuppressedByExclusive = suppressed;

    /// <summary>由雷暴模块每帧调用：开启时强制降水目标。</summary>
    public void SetThunderPrecipitationDrive(bool active, float intensity = 1f)
    {
        _thunderDriveActive = active;
        _thunderDriveIntensity = Mathf.Clamp01(intensity);
        if (active)
        {
            EnsureVisual();
            EnsureThunderRef();
        }
    }

    /// <summary>调试强制雷暴时立刻拉高雨强，避免等 5 秒渐变才看见雨。</summary>
    public void SnapRainLevel(float level)
    {
        _rainLevel = Mathf.Clamp01(level);
        EnsureVisual();
        float thunderFactor = thunderRuntime != null ? thunderRuntime.EffectiveThunderLevel : 0f;
        if (rainVisual != null)
            rainVisual.SetRainLevel(_rainLevel, visualThreshold, thunderFactor);
    }

    public static WeatherRainRuntime EnsureOn(GameObject host, TetrisBoardBorder border = null)
    {
        if (host == null)
            return null;

        var rain = host.GetComponentInChildren<WeatherRainRuntime>(true);
        if (rain == null)
            rain = host.AddComponent<WeatherRainRuntime>();
        rain.ResolveBorder(border);
        rain.EnsureVisual();
        rain.EnsureThunderRef();
        return rain;
    }

    public void ResolveBorder(TetrisBoardBorder preferred)
    {
        if (preferred != null)
            boardBorder = preferred;
        if (boardBorder == null)
            boardBorder = FindObjectOfType<TetrisBoardBorder>();
    }

    public void SetWantRain(bool raining)
    {
        if (_wantRain == raining)
            return;
        _wantRain = raining;
        if (cycleEnabled)
            _timeRemaining = RollDurationSeconds(raining);
    }

    public void ToggleRain()
    {
        if (!MoreSettingsStore.DebugKeys)
            return;

        WeatherRuntime weather = GetComponent<WeatherRuntime>();
        if (weather == null)
            weather = FindObjectOfType<WeatherRuntime>();
        if (weather != null && weather.ExclusiveWeatherEnabled)
        {
            weather.ToggleExclusiveKind(WeatherRuntime.ExclusiveWeatherKind.Rain);
            return;
        }

        if (!MoreSettingsStore.WeatherEffects)
            return;

        SetWantRain(!_wantRain);
    }

    private void Awake()
    {
        ResolveBorder(boardBorder);
        EnsureVisual();
        EnsureThunderRef();
        EnsureCycleStarted();
    }

    private void OnEnable()
    {
        ResolveBorder(boardBorder);
        EnsureVisual();
        EnsureThunderRef();
        EnsureCycleStarted();
    }

    private void OnValidate()
    {
        fadeSeconds = Mathf.Max(0.1f, fadeSeconds);
        forceIntensity = Mathf.Clamp01(forceIntensity);
        visualThreshold = Mathf.Clamp01(visualThreshold);
        clearDurationMin = Mathf.Max(1f, clearDurationMin);
        clearDurationMax = Mathf.Max(clearDurationMin, clearDurationMax);
        rainDurationMin = Mathf.Max(1f, rainDurationMin);
        rainDurationMax = Mathf.Max(rainDurationMin, rainDurationMax);
    }

    private void Update()
    {
        if (GameplayClock.Instance != null && GameplayClock.Instance.IsFocusPaused)
            return;

        if (MoreSettingsStore.DebugKeys &&
            toggleKey != KeyCode.None &&
            Input.GetKeyDown(toggleKey))
            ToggleRain();

        TickCycle();

        float target = 0f;
        if (WantPrecipitation)
        {
            if (forceRain)
                target = Mathf.Clamp01(forceIntensity);
            else if (_thunderDriveActive)
                target = Mathf.Max(_thunderDriveIntensity, 0.95f);
            else
                target = 1f;
        }

        float rate = 1f / Mathf.Max(0.1f, fadeSeconds);
        _rainLevel = Mathf.MoveTowards(_rainLevel, target, rate * Time.deltaTime);

        EnsureVisual();
        EnsureThunderRef();
        float thunderFactor = thunderRuntime != null ? thunderRuntime.EffectiveThunderLevel : 0f;
        if (rainVisual != null)
        {
            rainVisual.enabled = true;
            rainVisual.SetRainLevel(_rainLevel, visualThreshold, thunderFactor);
        }
    }

    private void EnsureCycleStarted()
    {
        if (_cycleInited)
            return;
        _cycleInited = true;
        _wantRain = false;
        _timeRemaining = RollDurationSeconds(raining: false);
    }

    private void TickCycle()
    {
        if (!cycleEnabled || _cycleSuppressedByExclusive || forceRain)
            return;

        EnsureCycleStarted();
        _timeRemaining -= Time.deltaTime;
        if (_timeRemaining > 0f)
            return;

        _wantRain = !_wantRain;
        _timeRemaining = RollDurationSeconds(_wantRain);
    }

    private float RollDurationSeconds(bool raining)
    {
        float min = raining ? rainDurationMin : clearDurationMin;
        float max = raining
            ? Mathf.Max(rainDurationMin, rainDurationMax)
            : Mathf.Max(clearDurationMin, clearDurationMax);
        return Random.Range(min, max);
    }

    private bool IsLinkedThunderWanted()
    {
        EnsureThunderRef();
        return thunderRuntime != null && thunderRuntime.WantThunder;
    }

    private void EnsureThunderRef()
    {
        if (thunderRuntime != null && thunderRuntime.isActiveAndEnabled && thunderRuntime.WantThunder)
            return;

        // 优先绑定正在打雷的实例，避免场景里多份雷暴时绑到未开启的那份
        WeatherThunderRuntime[] all = FindObjectsOfType<WeatherThunderRuntime>();
        WeatherThunderRuntime firstAlive = null;
        for (int i = 0; i < all.Length; i++)
        {
            WeatherThunderRuntime t = all[i];
            if (t == null || !t.isActiveAndEnabled)
                continue;
            if (firstAlive == null)
                firstAlive = t;
            if (t.WantThunder)
            {
                thunderRuntime = t;
                return;
            }
        }

        if (thunderRuntime != null)
            return;

        thunderRuntime = GetComponent<WeatherThunderRuntime>();
        if (thunderRuntime == null && boardBorder != null)
            thunderRuntime = boardBorder.GetComponent<WeatherThunderRuntime>();
        if (thunderRuntime == null)
            thunderRuntime = firstAlive != null ? firstAlive : FindObjectOfType<WeatherThunderRuntime>();
    }

    /// <summary>供雷暴模块反绑，避免两边引用都为空。</summary>
    public void EnsureThunderRefPublic(WeatherThunderRuntime thunder)
    {
        if (thunder != null)
            thunderRuntime = thunder;
        else
            EnsureThunderRef();
    }

    private void EnsureVisual()
    {
        if (rainVisual != null)
            return;

        ResolveBorder(boardBorder);
        GameObject host = boardBorder != null ? boardBorder.gameObject : gameObject;
        rainVisual = GetComponent<BoardRainVisual>();
        if (rainVisual == null && boardBorder != null)
            rainVisual = boardBorder.GetComponent<BoardRainVisual>();
        if (rainVisual == null)
            rainVisual = FindObjectOfType<BoardRainVisual>();
        if (rainVisual == null)
        {
            rainVisual = host.GetComponent<BoardRainVisual>();
            if (rainVisual == null)
                rainVisual = host.AddComponent<BoardRainVisual>();
        }
    }
}
