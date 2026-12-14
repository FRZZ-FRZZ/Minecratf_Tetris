using UnityEngine;

/// <summary>
/// 雷暴天气：仿 MC 的 thundering 标志 + thunderLevel 渐变 + 闪白/落雷视觉 + 雷声列表。
/// 与 <see cref="WeatherRainRuntime"/> 计时独立；可见雷暴需有效雷等级 = thunder×rain &gt; 阈值。
/// </summary>
[AddComponentMenu("Tetris/Weather Thunder Runtime")]
[DisallowMultipleComponent]
[DefaultExecutionOrder(51)]
public sealed class WeatherThunderRuntime : MonoBehaviour
{
    public const float DefaultThunderVisualThreshold = 0.9f;

    [Header("调试")]
    [ChineseLabel("强制雷暴")]
    [Tooltip("强制 thundering；开启时雨模块会同步降水（雷暴必下雨）")]
    [SerializeField] private bool forceThunder;

    [ChineseLabel("强制强度")]
    [SerializeField, Range(0f, 1f)] private float forceIntensity = 1f;

    [ChineseLabel("切换快捷键")]
    [Tooltip("调试：立刻切换打雷标志，并重置雷时段计时")]
    [SerializeField] private KeyCode toggleKey = KeyCode.T;

    [ChineseLabel("落雷快捷键")]
    [Tooltip("调试：立刻触发一次落雷（闪白+闪电+雷声），不依赖当前是否雷暴")]
    [SerializeField] private KeyCode strikeKey = KeyCode.N;

    [ChineseLabel("落雷链路Debug")]
    [Tooltip("输出雷暴→可见→落雷→播声各节点日志")]
    [SerializeField] private bool debugThunderChain;

    [Header("雷循环")]
    [ChineseLabel("启用雷循环")]
    [Tooltip("仿 MC thunderTime：到期翻转 thundering，并重抽时长")]
    [SerializeField] private bool cycleEnabled = true;

    [ChineseLabel("无雷最短(秒)")]
    [Tooltip("thunder 关闭时长；仿 MC THUNDER_DELAY")]
    [SerializeField, Min(1f)] private float thunderOffDurationMin = 60f;

    [ChineseLabel("无雷最长(秒)")]
    [SerializeField, Min(1f)] private float thunderOffDurationMax = 240f;

    [ChineseLabel("雷暴最短(秒)")]
    [Tooltip("thunder 开启时长；仿 MC THUNDER_DURATION")]
    [SerializeField, Min(1f)] private float thunderOnDurationMin = 20f;

    [ChineseLabel("雷暴最长(秒)")]
    [SerializeField, Min(1f)] private float thunderOnDurationMax = 60f;

    [Header("雷强渐变")]
    [ChineseLabel("渐变时长(秒)")]
    [SerializeField, Min(0.1f)] private float fadeSeconds = 5f;

    [ChineseLabel("雷可见阈值")]
    [Tooltip("仿 MC：thunderLevel × rainLevel > 此值才算可见雷暴")]
    [SerializeField, Range(0f, 1f)] private float thunderVisualThreshold = DefaultThunderVisualThreshold;

    [Header("雷声")]
    [ChineseLabel("雷声音效列表")]
    [Tooltip("落雷时从此列表随机播放一条")]
    [SerializeField] private AudioClip[] thunderSfxClips;

    [ChineseLabel("雷声音量")]
    [SerializeField, Range(0f, 1f)] private float thunderVolume = 0.85f;

    [ChineseLabel("音高下限")]
    [SerializeField, Range(0.5f, 1.5f)] private float pitchMin = 0.85f;

    [ChineseLabel("音高上限")]
    [SerializeField, Range(0.5f, 1.5f)] private float pitchMax = 1.05f;

    [Header("引用")]
    [ChineseLabel("棋盘边框")]
    [SerializeField] private TetrisBoardBorder boardBorder;

    [ChineseLabel("下雨运行时")]
    [SerializeField] private WeatherRainRuntime rainRuntime;

    [ChineseLabel("雷暴视觉")]
    [SerializeField] private BoardThunderVisual thunderVisual;

    private bool _wantThunder;
    private float _thunderLevel;
    private float _timeRemaining;
    private bool _cycleInited;
    private AudioSource _thunderAudio;
    private bool _dbgLastWant;
    private bool _dbgLastVisual;
    private float _dbgStatusAccum;
    private int _dbgStrikeCount;
    private bool _cycleSuppressedByExclusive;

    public bool WantThunder => forceThunder || _wantThunder;
    public float ThunderLevel => _thunderLevel;

    /// <summary>仿 MC getThunderLevel：thunderLevel × rainLevel。</summary>
    public float EffectiveThunderLevel
    {
        get
        {
            EnsureRainRef();
            float rain = rainRuntime != null ? rainRuntime.RainLevel : 0f;
            return _thunderLevel * rain;
        }
    }

    public bool IsVisuallyThundering => EffectiveThunderLevel > thunderVisualThreshold;
    public bool CycleEnabled => cycleEnabled;
    public bool ForceThunder => forceThunder;
    public float ThunderOnDurationMin => thunderOnDurationMin;
    public float ThunderOnDurationMax => thunderOnDurationMax;

    public void SetCycleSuppressedByExclusive(bool suppressed) =>
        _cycleSuppressedByExclusive = suppressed;

    /// <summary>立刻设定雷强度（互斥切天气时掐掉残留视觉）。</summary>
    public void SnapThunderLevel(float level)
    {
        _thunderLevel = Mathf.Clamp01(level);
        EnsureVisual();
        if (thunderVisual != null)
            thunderVisual.SetThunderActive(IsVisuallyThundering);
    }

    public static WeatherThunderRuntime EnsureOn(GameObject host, TetrisBoardBorder border = null)
    {
        if (host == null)
            return null;

        var thunder = host.GetComponentInChildren<WeatherThunderRuntime>(true);
        if (thunder == null)
            thunder = host.AddComponent<WeatherThunderRuntime>();
        thunder.ResolveBorder(border);
        thunder.EnsureRainRef();
        thunder.EnsureVisual();
        return thunder;
    }

    public void ResolveBorder(TetrisBoardBorder preferred)
    {
        if (preferred != null)
            boardBorder = preferred;
        if (boardBorder == null)
            boardBorder = FindObjectOfType<TetrisBoardBorder>();
    }

    public void SetWantThunder(bool thundering)
    {
        if (_wantThunder == thundering)
            return;
        _wantThunder = thundering;
        if (cycleEnabled)
            _timeRemaining = RollDurationSeconds(thundering);
    }

    public void ToggleThunder()
    {
        if (!MoreSettingsStore.DebugKeys)
            return;

        WeatherRuntime weather = GetComponent<WeatherRuntime>();
        if (weather == null)
            weather = FindObjectOfType<WeatherRuntime>();
        if (weather != null && weather.ExclusiveWeatherEnabled)
        {
            weather.ToggleExclusiveKind(WeatherRuntime.ExclusiveWeatherKind.Thunder);
            return;
        }

        if (!MoreSettingsStore.WeatherEffects)
            return;

        SetWantThunder(!_wantThunder);
    }

    /// <summary>调试：立刻触发一次落雷视觉与雷声。</summary>
    public void TriggerManualStrike()
    {
        if (!MoreSettingsStore.DebugKeys)
            return;

        EnsureVisual();
        if (thunderVisual == null)
        {
            if (debugThunderChain)
                Debug.LogWarning("[ThunderChain] TriggerManualStrike: thunderVisual == NULL", this);
            return;
        }

        thunderVisual.enabled = true;
        if (debugThunderChain)
            thunderVisual.SetDebugThunderChain(true);

        thunderVisual.TriggerAmbientStrike();
        _dbgStrikeCount++;
        if (debugThunderChain)
            Debug.Log($"[ThunderChain] manual strike key → STRIKE #{_dbgStrikeCount}", this);
        PlayRandomThunderSfx();
        AchievementSystem.Instance?.NotifyLightningStrike();
    }

    private void Awake()
    {
        ResolveBorder(boardBorder);
        EnsureRainRef();
        EnsureVisual();
        EnsureCycleStarted();
    }

    private void OnEnable()
    {
        ResolveBorder(boardBorder);
        EnsureRainRef();
        EnsureVisual();
        EnsureCycleStarted();
    }

    private void OnValidate()
    {
        fadeSeconds = Mathf.Max(0.1f, fadeSeconds);
        forceIntensity = Mathf.Clamp01(forceIntensity);
        thunderVisualThreshold = Mathf.Clamp01(thunderVisualThreshold);
        thunderOffDurationMin = Mathf.Max(1f, thunderOffDurationMin);
        thunderOffDurationMax = Mathf.Max(thunderOffDurationMin, thunderOffDurationMax);
        thunderOnDurationMin = Mathf.Max(1f, thunderOnDurationMin);
        thunderOnDurationMax = Mathf.Max(thunderOnDurationMin, thunderOnDurationMax);
    }

    private void Update()
    {
        if (GameplayClock.Instance != null && GameplayClock.Instance.IsFocusPaused)
            return;

        if (MoreSettingsStore.DebugKeys &&
            toggleKey != KeyCode.None &&
            Input.GetKeyDown(toggleKey))
            ToggleThunder();

        if (MoreSettingsStore.DebugKeys &&
            strikeKey != KeyCode.None &&
            Input.GetKeyDown(strikeKey))
            TriggerManualStrike();

        TickCycle();

        // 雷暴必下雨：强制/循环打雷时自动创建并驱动雨模块
        if (WantThunder)
        {
            EnsureRainModuleActive();
            if (rainRuntime != null)
            {
                float drive = forceThunder ? Mathf.Max(forceIntensity, 0.95f) : 1f;
                rainRuntime.SetThunderPrecipitationDrive(true, drive);
                // 强制雷暴：立刻抬雨强，不等 5 秒渐变
                if (forceThunder && rainRuntime.RainLevel < 0.95f)
                    rainRuntime.SnapRainLevel(drive);
            }
        }
        else if (rainRuntime != null)
        {
            rainRuntime.SetThunderPrecipitationDrive(false);
        }

        float target = WantThunder ? 1f : 0f;
        if (forceThunder)
            target = Mathf.Clamp01(forceIntensity);

        // 强制雷暴：立刻抬雷强，否则 thunder×rain 长时间达不到可见阈值，闪白/落雷都不出现
        if (forceThunder && _thunderLevel < target)
            _thunderLevel = target;
        else
        {
            float rate = 1f / Mathf.Max(0.1f, fadeSeconds);
            _thunderLevel = Mathf.MoveTowards(_thunderLevel, target, rate * Time.deltaTime);
        }

        EnsureVisual();
        bool visual = IsVisuallyThundering;
        float rainLv = rainRuntime != null ? rainRuntime.RainLevel : -1f;
        float effective = _thunderLevel * Mathf.Max(0f, rainLv < 0f ? 0f : rainLv);

        if (debugThunderChain)
        {
            bool want = WantThunder;
            if (want != _dbgLastWant)
            {
                Debug.Log(
                    $"[ThunderChain] WantThunder {_dbgLastWant}→{want} force={forceThunder} cycleWant={_wantThunder} rain={(rainRuntime != null ? rainRuntime.name : "NULL")}",
                    this);
                _dbgLastWant = want;
            }

            if (visual != _dbgLastVisual)
            {
                Debug.Log(
                    $"[ThunderChain] IsVisuallyThundering {_dbgLastVisual}→{visual} thunderLv={_thunderLevel:F3} rainLv={rainLv:F3} effective={effective:F3} threshold={thunderVisualThreshold:F3} visualComp={(thunderVisual != null ? thunderVisual.name : "NULL")}",
                    this);
                _dbgLastVisual = visual;
            }

            _dbgStatusAccum += Time.deltaTime;
            if (_dbgStatusAccum >= 1f)
            {
                _dbgStatusAccum = 0f;
                int clipCount = thunderSfxClips != null ? thunderSfxClips.Length : 0;
                Debug.Log(
                    $"[ThunderChain] status want={WantThunder} visual={visual} thunderLv={_thunderLevel:F3} rainLv={rainLv:F3} effective={effective:F3}>{thunderVisualThreshold:F3}? {effective > thunderVisualThreshold} clips={clipCount} strikes={_dbgStrikeCount} visualEnabled={(thunderVisual != null && thunderVisual.enabled)} visualGO={(thunderVisual != null && thunderVisual.gameObject.activeInHierarchy)}",
                    this);
            }
        }

        if (thunderVisual != null)
        {
            if (forceThunder && visual)
                thunderVisual.enabled = true;
            if (debugThunderChain)
                thunderVisual.SetDebugThunderChain(true);
            thunderVisual.SetThunderActive(visual);
            int sfxCount = thunderVisual.Tick(visual, Time.deltaTime);
            for (int i = 0; i < sfxCount; i++)
            {
                _dbgStrikeCount++;
                if (debugThunderChain)
                    Debug.Log($"[ThunderChain] Tick SFX #{_dbgStrikeCount} (batch {i + 1}/{sfxCount}) → PlayRandomThunderSfx", this);
                PlayRandomThunderSfx();
                AchievementSystem.Instance?.NotifyLightningStrike();
            }
        }
        else if (debugThunderChain && WantThunder)
        {
            Debug.LogWarning("[ThunderChain] thunderVisual == NULL，无法落雷/闪白", this);
        }
    }

    /// <summary>从雷声音效列表随机播放一条。</summary>
    public void PlayRandomThunderSfx()
    {
        if (thunderSfxClips == null || thunderSfxClips.Length == 0)
        {
            if (debugThunderChain)
                Debug.LogWarning("[ThunderChain] SFX skip: thunderSfxClips 为空，请在 WeatherThunderRuntime 挂载列表", this);
            return;
        }

        AudioClip clip = SfxController.PickRandom(thunderSfxClips);
        if (clip == null)
        {
            if (debugThunderChain)
                Debug.LogWarning("[ThunderChain] SFX skip: PickRandom 得到 null（列表项可能未赋值）", this);
            return;
        }

        EnsureThunderAudio();
        _thunderAudio.pitch = Random.Range(
            Mathf.Min(pitchMin, pitchMax),
            Mathf.Max(pitchMin, pitchMax));
        _thunderAudio.PlayOneShot(clip, Mathf.Clamp01(thunderVolume));
        if (debugThunderChain)
            Debug.Log($"[ThunderChain] SFX play clip={clip.name} vol={thunderVolume:F2} pitch={_thunderAudio.pitch:F2}", this);
    }

    private void EnsureThunderAudio()
    {
        if (_thunderAudio != null)
            return;

        _thunderAudio = GetComponent<AudioSource>();
        if (_thunderAudio == null)
            _thunderAudio = gameObject.AddComponent<AudioSource>();
        _thunderAudio.playOnAwake = false;
        _thunderAudio.spatialBlend = 0f;
        _thunderAudio.loop = false;
    }

    private void EnsureCycleStarted()
    {
        if (_cycleInited)
            return;
        _cycleInited = true;
        _wantThunder = false;
        _timeRemaining = RollDurationSeconds(thundering: false);
    }

    private void TickCycle()
    {
        if (!cycleEnabled || _cycleSuppressedByExclusive || forceThunder)
            return;

        EnsureCycleStarted();
        _timeRemaining -= Time.deltaTime;
        if (_timeRemaining > 0f)
            return;

        _wantThunder = !_wantThunder;
        _timeRemaining = RollDurationSeconds(_wantThunder);
    }

    private float RollDurationSeconds(bool thundering)
    {
        float min = thundering ? thunderOnDurationMin : thunderOffDurationMin;
        float max = thundering
            ? Mathf.Max(thunderOnDurationMin, thunderOnDurationMax)
            : Mathf.Max(thunderOffDurationMin, thunderOffDurationMax);
        return Random.Range(min, max);
    }

    private void EnsureRainRef()
    {
        if (rainRuntime != null)
            return;

        rainRuntime = GetComponent<WeatherRainRuntime>();
        if (rainRuntime == null)
            rainRuntime = GetComponentInChildren<WeatherRainRuntime>(true);
        if (rainRuntime == null && transform.parent != null)
            rainRuntime = transform.parent.GetComponentInChildren<WeatherRainRuntime>(true);
        if (rainRuntime == null && boardBorder != null)
            rainRuntime = boardBorder.GetComponentInChildren<WeatherRainRuntime>(true);
        if (rainRuntime == null)
            rainRuntime = FindObjectOfType<WeatherRainRuntime>();
    }

    /// <summary>雷暴开启时确保雨模块存在（优先复用场景里已有实例，避免再挂一套）。</summary>
    private void EnsureRainModuleActive()
    {
        EnsureRainRef();
        if (rainRuntime == null)
        {
            ResolveBorder(boardBorder);
            GameObject host = boardBorder != null ? boardBorder.gameObject : gameObject;
            if (transform.parent != null)
                host = transform.parent.gameObject;
            rainRuntime = WeatherRainRuntime.EnsureOn(host, boardBorder);
        }

        if (rainRuntime == null)
            return;

        if (!rainRuntime.enabled)
            rainRuntime.enabled = true;
        if (!rainRuntime.gameObject.activeInHierarchy)
            rainRuntime.gameObject.SetActive(true);
        rainRuntime.EnsureThunderRefPublic(this);
    }

    private void EnsureVisual()
    {
        if (thunderVisual != null)
            return;

        ResolveBorder(boardBorder);
        GameObject host = boardBorder != null ? boardBorder.gameObject : gameObject;
        thunderVisual = GetComponent<BoardThunderVisual>();
        if (thunderVisual == null && boardBorder != null)
            thunderVisual = boardBorder.GetComponent<BoardThunderVisual>();
        if (thunderVisual == null)
            thunderVisual = FindObjectOfType<BoardThunderVisual>();
        if (thunderVisual == null)
        {
            thunderVisual = host.GetComponent<BoardThunderVisual>();
            if (thunderVisual == null)
                thunderVisual = host.AddComponent<BoardThunderVisual>();
        }
    }
}
