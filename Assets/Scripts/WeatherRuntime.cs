using UnityEngine;

    /// <summary>
    /// 天气总控：湿反光配置 + 雨/雷/雪模块；默认用状态机互斥调度（同时仅一种天气）。
    /// 互斥循环在按开始键进入对局后才计时切换；开屏/等待开局仍可显示当前天气。
    /// 雨见 <see cref="WeatherRainRuntime"/>，雷见 <see cref="WeatherThunderRuntime"/>，雪见 <see cref="WeatherSnowRuntime"/>。
    /// </summary>
[AddComponentMenu("Tetris/Weather Runtime")]
[DisallowMultipleComponent]
[DefaultExecutionOrder(49)]
public sealed class WeatherRuntime : MonoBehaviour
{
    public const float DefaultVisualThreshold = WeatherRainRuntime.DefaultVisualThreshold;
    public const float DefaultThunderVisualThreshold = WeatherThunderRuntime.DefaultThunderVisualThreshold;

    /// <summary>对外天气种类（与 <see cref="WeatherStateMachine.State"/> 数值一致）。</summary>
    public enum ExclusiveWeatherKind
    {
        Clear = 0,
        Rain = 1,
        Thunder = 2,
        Snow = 3,
    }

    private static readonly int NoiseTexId = Shader.PropertyToID("_NoiseTex");
    private static readonly int NoiseScaleId = Shader.PropertyToID("_NoiseScale");
    private static readonly int RevealSoftnessId = Shader.PropertyToID("_RevealSoftness");

    [Header("互斥天气")]
    [ChineseLabel("启用互斥天气")]
    [Tooltip("开启后由状态机控制：同时只能有一种晴/雨/雷暴/雪")]
    [SerializeField] private bool exclusiveWeatherEnabled = true;

    [ChineseLabel("启用互斥循环")]
    [Tooltip("开启后：按开始键进入对局才开始计时切换；开屏/等待开局期间保持当前天气不切换")]
    [SerializeField] private bool exclusiveCycleEnabled = true;

    [ChineseLabel("切换最短(分钟)")]
    [Tooltip("任意天气状态持续时间下限")]
    [SerializeField, Min(0.1f)] private float exclusiveSwitchDurationMinMinutes = 4f;

    [ChineseLabel("切换最长(分钟)")]
    [Tooltip("任意天气状态持续时间上限")]
    [SerializeField, Min(0.1f)] private float exclusiveSwitchDurationMaxMinutes = 8f;

    [Header("湿反光")]
    [ChineseLabel("启用湿反光")]
    [SerializeField] private bool wetReflectEnabled = true;

    [ChineseLabel("棋盘上停留(秒)")]
    [Tooltip("固体方块出现在棋盘上持续该时间后挂上湿反光（含沙子/脚手架等非锁定写入的格）")]
    [SerializeField, Min(0f)] private float wetReflectDelayAfterLock = 1f;

    [ChineseLabel("反光材质")]
    [SerializeField] private Material wetReflectMaterial;

    [ChineseLabel("强反光形状库")]
    [Tooltip("拖入的材质形状库视为强反光；未命中的固体格均为弱反光。只记录强反光格。")]
    [SerializeField] private PieceShapeLibrary[] strongReflectLibraries;

    [ChineseLabel("强反光强度")]
    [SerializeField, Min(0f)] private float strongReflectIntensity = 0.85f;

    [ChineseLabel("弱反光强度")]
    [SerializeField, Min(0f)] private float weakReflectIntensity = 0.25f;

    [Header("噪波显现")]
    [ChineseLabel("噪波溶解动画")]
    [Tooltip("材质模块挂上湿格后：开启则由噪波模块播 0→1 溶解；关闭则立刻满显现常驻")]
    [SerializeField] private bool wetAppearNoiseEnabled;

    [ChineseLabel("显现时长(秒)")]
    [SerializeField, Min(0.01f)] private float wetAppearDuration = 0.7f;

    [ChineseLabel("噪波纹理")]
    [SerializeField] private Texture2D wetNoiseTexture;

    [ChineseLabel("噪波平铺")]
    [SerializeField] private Vector2 wetNoiseTiling = Vector2.one;

    [ChineseLabel("噪波偏移")]
    [SerializeField] private Vector2 wetNoiseOffset = Vector2.zero;

    [ChineseLabel("噪波缩放大小")]
    [SerializeField, Range(0.01f, 8f)] private float wetNoiseScale = 0.15f;

    [ChineseLabel("显现软边")]
    [SerializeField, Range(0.001f, 0.5f)] private float wetRevealSoftness = 0.06f;

    [Header("引用")]
    [ChineseLabel("棋盘边框")]
    [SerializeField] private TetrisBoardBorder boardBorder;

    [ChineseLabel("下雨运行时")]
    [SerializeField] private WeatherRainRuntime rainRuntime;

    [ChineseLabel("雷暴运行时")]
    [SerializeField] private WeatherThunderRuntime thunderRuntime;

    [ChineseLabel("下雪运行时")]
    [SerializeField] private WeatherSnowRuntime snowRuntime;

    private WeatherStateMachine _weatherFsm;
    private WeatherStateMachine.State _appliedState = WeatherStateMachine.State.Clear;
    private bool _forceLatchActive;
    private bool _exclusiveCycleArmed;
    private bool _initialWeatherPicked;

    public bool ExclusiveWeatherEnabled => exclusiveWeatherEnabled && MoreSettingsStore.WeatherEffects;

    /// <summary>Inspector 互斥开关且玩家「天气更迭」均为开时，才跑互斥天气切换。</summary>
    private bool RuntimeExclusiveActive => exclusiveWeatherEnabled && MoreSettingsStore.WeatherEffects;
    public ExclusiveWeatherKind ExclusiveKind => ToExclusiveKind(CurrentState);
    public WeatherStateMachine.State CurrentState =>
        _weatherFsm != null ? _weatherFsm.Current : WeatherStateMachine.State.Clear;

    /// <summary>开屏期间粒子跟随摄像机视野，便于开屏也能看到天气。</summary>
    public static bool PreferCameraSpawnBounds => SplashOpeningController.BlocksGameplay;

    /// <summary>互斥循环是否已在计时（按开始键进入对局后为 true）。</summary>
    public bool ExclusiveCycleArmed => _exclusiveCycleArmed;

    public bool WantRain => rainRuntime != null && rainRuntime.WantRain;
    public bool WantThunder => thunderRuntime != null && thunderRuntime.WantThunder;
    public bool WantSnow => snowRuntime != null && snowRuntime.WantSnow;
    public float RainLevel => rainRuntime != null ? rainRuntime.RainLevel : 0f;
    public float ThunderLevel => thunderRuntime != null ? thunderRuntime.ThunderLevel : 0f;
    public float SnowLevel => snowRuntime != null ? snowRuntime.SnowLevel : 0f;
    public float EffectiveThunderLevel => thunderRuntime != null ? thunderRuntime.EffectiveThunderLevel : 0f;
    public bool IsVisuallyRaining => rainRuntime != null && rainRuntime.IsVisuallyRaining;
    public bool IsVisuallyThundering => thunderRuntime != null && thunderRuntime.IsVisuallyThundering;
    public bool IsVisuallySnowing => snowRuntime != null && snowRuntime.IsVisuallySnowing;

    public bool WetReflectEnabled => wetReflectEnabled && MoreSettingsStore.WetReflect;
    public float WetReflectDelayAfterLock => Mathf.Max(0f, wetReflectDelayAfterLock);
    public float WetReflectBoardDelay => WetReflectDelayAfterLock;
    public Material WetReflectMaterial => wetReflectMaterial;
    public float WetStrongReflectIntensity => Mathf.Max(0f, strongReflectIntensity);
    public float WetWeakReflectIntensity => Mathf.Max(0f, weakReflectIntensity);
    public bool WetAppearNoiseEnabled => wetAppearNoiseEnabled;
    public float WetAppearDuration => Mathf.Max(0.01f, wetAppearDuration);
    public Texture2D WetNoiseTexture => wetNoiseTexture;
    public Vector2 WetNoiseTiling => wetNoiseTiling;
    public Vector2 WetNoiseOffset => wetNoiseOffset;
    public float WetNoiseScale => Mathf.Max(0.01f, wetNoiseScale);
    public float WetRevealSoftness => Mathf.Clamp(wetRevealSoftness, 0.001f, 0.5f);

    public WeatherRainRuntime Rain => rainRuntime;
    public WeatherThunderRuntime Thunder => thunderRuntime;
    public WeatherSnowRuntime Snow => snowRuntime;

    public bool IsStrongWetReflectCell(TetrisBoard board, int x, int y)
    {
        if (board == null || strongReflectLibraries == null || strongReflectLibraries.Length == 0)
            return false;

        string libName = board.GetSourceLibraryName(x, y);
        string effectId = board.GetEffectId(x, y);

        for (int i = 0; i < strongReflectLibraries.Length; i++)
        {
            PieceShapeLibrary lib = strongReflectLibraries[i];
            if (lib == null)
                continue;

            if (!string.IsNullOrEmpty(libName) &&
                string.Equals(lib.LibraryName, libName, System.StringComparison.OrdinalIgnoreCase))
                return true;

            string libEffect = lib.EffectId;
            if (!string.IsNullOrEmpty(libEffect) &&
                !string.IsNullOrEmpty(effectId) &&
                string.Equals(libEffect, effectId, System.StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    public void ApplyNoiseConfigToMaterial(Material material)
    {
        if (material == null)
            return;

        if (wetNoiseTexture != null)
            material.SetTexture(NoiseTexId, wetNoiseTexture);
        material.SetTextureScale(NoiseTexId, wetNoiseTiling);
        material.SetTextureOffset(NoiseTexId, wetNoiseOffset);
        material.SetFloat(NoiseScaleId, WetNoiseScale);
        material.SetFloat(RevealSoftnessId, WetRevealSoftness);
    }

    public static WeatherRuntime EnsureInScene(TetrisBoardBorder border = null)
    {
        var existing = FindObjectOfType<WeatherRuntime>();
        if (existing != null)
        {
            if (border != null)
                existing.ResolveBorder(border);
            existing.EnsureModules();
            existing.EnsureWetReflectMaterial();
            return existing;
        }

        if (border == null)
            border = FindObjectOfType<TetrisBoardBorder>();

        GameObject host = border != null ? border.gameObject : new GameObject("WeatherRuntime");
        var runtime = host.GetComponent<WeatherRuntime>();
        if (runtime == null)
            runtime = host.AddComponent<WeatherRuntime>();
        runtime.ResolveBorder(border);
        runtime.EnsureModules();
        runtime.EnsureWetReflectMaterial();
        return runtime;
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
        EnsureModules();
        if (!MoreSettingsStore.WeatherEffects)
            return;

        if (RuntimeExclusiveActive)
        {
            TransitionTo(
                raining ? WeatherStateMachine.State.Rain : WeatherStateMachine.State.Clear,
                resetTimer: true);
            return;
        }

        rainRuntime?.SetWantRain(raining);
    }

    public void SetWantThunder(bool thundering)
    {
        EnsureModules();
        if (!MoreSettingsStore.WeatherEffects)
            return;

        if (RuntimeExclusiveActive)
        {
            TransitionTo(
                thundering ? WeatherStateMachine.State.Thunder : WeatherStateMachine.State.Clear,
                resetTimer: true);
            return;
        }

        thunderRuntime?.SetWantThunder(thundering);
    }

    public void ToggleRain()
    {
        if (!MoreSettingsStore.DebugKeys)
            return;

        EnsureModules();
        if (!MoreSettingsStore.WeatherEffects)
            return;

        if (RuntimeExclusiveActive)
        {
            ToggleExclusiveKind(ExclusiveWeatherKind.Rain);
            return;
        }

        rainRuntime?.ToggleRain();
    }

    public void ToggleThunder()
    {
        if (!MoreSettingsStore.DebugKeys)
            return;

        EnsureModules();
        if (!MoreSettingsStore.WeatherEffects)
            return;

        if (RuntimeExclusiveActive)
        {
            ToggleExclusiveKind(ExclusiveWeatherKind.Thunder);
            return;
        }

        thunderRuntime?.ToggleThunder();
    }

    public void SetWantSnow(bool snowing)
    {
        EnsureModules();
        if (!MoreSettingsStore.WeatherEffects)
            return;

        if (RuntimeExclusiveActive)
        {
            TransitionTo(
                snowing ? WeatherStateMachine.State.Snow : WeatherStateMachine.State.Clear,
                resetTimer: true);
            return;
        }

        snowRuntime?.SetWantSnow(snowing);
    }

    public void ToggleSnow()
    {
        if (!MoreSettingsStore.DebugKeys)
            return;

        EnsureModules();
        if (!MoreSettingsStore.WeatherEffects)
            return;

        if (RuntimeExclusiveActive)
        {
            ToggleExclusiveKind(ExclusiveWeatherKind.Snow);
            return;
        }

        snowRuntime?.ToggleSnow();
    }

    /// <summary>子模块快捷键：在互斥模式下切换指定天气。</summary>
    public void ToggleExclusiveKind(ExclusiveWeatherKind kind)
    {
        if (!MoreSettingsStore.DebugKeys)
            return;

        if (!MoreSettingsStore.WeatherEffects)
            return;

        EnsureWeatherFsm();
        _weatherFsm.Toggle(ToFsmState(kind));
        ApplyWeatherState(_weatherFsm.Current, forceApply: true);
    }

    /// <summary>
    /// 按开始键进入对局：开始互斥天气计时切换（重置当前状态剩余时间）。
    /// </summary>
    public void NotifyGameplayStarted()
    {
        if (!RuntimeExclusiveActive || !exclusiveCycleEnabled)
            return;

        EnsureWeatherFsm();
        EnsureInitialWeatherPicked();
        _exclusiveCycleArmed = true;
        TransitionTo(_weatherFsm.Current, resetTimer: true);
    }

    /// <summary>
    /// 回到等待开局：暂停互斥天气计时，保留当前天气视觉（开屏/等待仍可显示）。
    /// </summary>
    public void NotifyWaitingToStart()
    {
        _exclusiveCycleArmed = false;
    }

    private void Awake()
    {
        ResolveBorder(boardBorder);
        EnsureModules();
        EnsureWetReflectMaterial();
        EnsureWeatherFsm();
        _weatherFsm.EnsureStarted();
        EnsureInitialWeatherPicked();
        ApplyPlayerWeatherPreference(force: true);
    }

    private void OnEnable()
    {
        MoreSettingsStore.Changed += OnMoreSettingsChanged;
        ResolveBorder(boardBorder);
        EnsureModules();
        EnsureWetReflectMaterial();
        EnsureWeatherFsm();
        _weatherFsm.EnsureStarted();
        EnsureInitialWeatherPicked();
        ApplyPlayerWeatherPreference(force: true);
    }

    private void OnDisable()
    {
        MoreSettingsStore.Changed -= OnMoreSettingsChanged;
    }

    private void OnMoreSettingsChanged() => ApplyPlayerWeatherPreference(force: true);

    /// <summary>玩家关闭「天气更迭」时锁定当前天气；开启则恢复互斥/模块调度。</summary>
    private void ApplyPlayerWeatherPreference(bool force)
    {
        EnsureModules();
        SyncExclusiveSuppression();

        if (!MoreSettingsStore.WeatherEffects)
            return;

        if (!RuntimeExclusiveActive)
            return;

        EnsureWeatherFsm();
        EnsureInitialWeatherPicked();
        ApplyWeatherState(_weatherFsm.Current, forceApply: force);
    }

    private void OnValidate()
    {
        wetReflectDelayAfterLock = Mathf.Max(0f, wetReflectDelayAfterLock);
        wetAppearDuration = Mathf.Max(0.01f, wetAppearDuration);
        if (wetNoiseTiling.x == 0f && wetNoiseTiling.y == 0f)
            wetNoiseTiling = Vector2.one;
        wetNoiseScale = Mathf.Clamp(wetNoiseScale, 0.01f, 8f);
        wetRevealSoftness = Mathf.Clamp(wetRevealSoftness, 0.001f, 0.5f);
        strongReflectIntensity = Mathf.Max(0f, strongReflectIntensity);
        weakReflectIntensity = Mathf.Max(0f, weakReflectIntensity);
        exclusiveSwitchDurationMinMinutes = Mathf.Max(0.1f, exclusiveSwitchDurationMinMinutes);
        exclusiveSwitchDurationMaxMinutes = Mathf.Max(
            exclusiveSwitchDurationMinMinutes,
            exclusiveSwitchDurationMaxMinutes);
        EnsureWetReflectMaterial();
        TryInitNoiseDefaultsFromMaterial();
    }

    private void Update()
    {
        EnsureModules();
        SyncExclusiveSuppression();

        if (GameplayClock.Instance != null && GameplayClock.Instance.IsFocusPaused)
            return;

        if (!MoreSettingsStore.WeatherEffects)
        {
            // 关闭更迭：不再强制晴天，保持当前天气，只停切换
            NotifyWeatherAchievements(Time.deltaTime);
            return;
        }

        if (RuntimeExclusiveActive)
        {
            EnsureWeatherFsm();

            if (TryResolveForcedState(out WeatherStateMachine.State forced))
            {
                _forceLatchActive = true;
                TransitionTo(forced, resetTimer: false);
            }
            else
            {
                // 强制结束后回到状态机当前态并重置计时，避免立刻又切走
                if (_forceLatchActive)
                {
                    _forceLatchActive = false;
                    TransitionTo(_weatherFsm.Current, resetTimer: true);
                }

                if (exclusiveCycleEnabled && _exclusiveCycleArmed)
                    _weatherFsm.TickCycle(Time.deltaTime);

                ApplyWeatherState(_weatherFsm.Current, forceApply: false);
            }
        }

        NotifyWeatherAchievements(Time.deltaTime);
    }

    private void NotifyWeatherAchievements(float deltaSeconds)
    {
        EnsureModules();

        // 下雨成就：纯雨或雷暴驱动降水均计入（雷暴也解锁下雨）
        bool rainActive =
            WantThunder ||
            (rainRuntime != null && rainRuntime.WantPrecipitation);
        bool snowActive = WantSnow;

        AchievementSystem.Instance?.NotifyWeatherHoldTick(rainActive, snowActive, deltaSeconds);
    }

    private void EnsureModules()
    {
        ResolveBorder(boardBorder);

        // 场景把雨/雷/雪挂在子物体上；切勿对父物体 EnsureOn 再 AddComponent，否则会多出一套仍自行循环的模块。
        rainRuntime = ResolveModule(rainRuntime);
        thunderRuntime = ResolveModule(thunderRuntime);
        snowRuntime = ResolveModule(snowRuntime);

        if (rainRuntime == null || thunderRuntime == null || snowRuntime == null)
        {
            GameObject host = boardBorder != null ? boardBorder.gameObject : gameObject;
            if (rainRuntime == null)
                rainRuntime = WeatherRainRuntime.EnsureOn(host, boardBorder);
            if (thunderRuntime == null)
                thunderRuntime = WeatherThunderRuntime.EnsureOn(host, boardBorder);
            if (snowRuntime == null)
                snowRuntime = WeatherSnowRuntime.EnsureOn(host, boardBorder);
        }

        rainRuntime?.ResolveBorder(boardBorder);
        thunderRuntime?.ResolveBorder(boardBorder);
        snowRuntime?.ResolveBorder(boardBorder);
        DisableOrphanModules(rainRuntime);
        DisableOrphanModules(thunderRuntime);
        DisableOrphanModules(snowRuntime);
        SyncExclusiveSuppression();
    }

    private void DisableOrphanModules<T>(T keep) where T : Behaviour
    {
        if (keep == null)
            return;

        T[] all = GetComponentsInChildren<T>(true);
        for (int i = 0; i < all.Length; i++)
        {
            T other = all[i];
            if (other != null && other != keep && other.enabled)
            {
                Debug.LogWarning(
                    $"[WeatherRuntime] 禁用重复的 {typeof(T).Name}（{other.gameObject.name}），只保留 {keep.gameObject.name}",
                    other);
                other.enabled = false;
            }
        }
    }

    private T ResolveModule<T>(T existing) where T : Component
    {
        if (existing != null)
            return existing;

        T onSelf = GetComponent<T>();
        if (onSelf != null)
            return onSelf;

        T inChildren = GetComponentInChildren<T>(true);
        if (inChildren != null)
            return inChildren;

        return FindObjectOfType<T>();
    }

    private void SyncExclusiveSuppression()
    {
        // 玩家关天气更迭：压制各模块自循环以锁定当前天气；互斥开时同样压制，改由状态机调度
        bool suppress = !MoreSettingsStore.WeatherEffects || RuntimeExclusiveActive;
        rainRuntime?.SetCycleSuppressedByExclusive(suppress);
        thunderRuntime?.SetCycleSuppressedByExclusive(suppress);
        snowRuntime?.SetCycleSuppressedByExclusive(suppress);
    }

    private void EnsureWeatherFsm()
    {
        if (_weatherFsm != null)
            return;

        _weatherFsm = new WeatherStateMachine(ResolveStateDuration, WeatherStateMachine.PickUniformActiveWeather);
    }

    /// <summary>开屏即可显示天气：第一次进入时 75% 晴天，其余在雨/雷暴/雪中均分；不开始切换计时。</summary>
    private void EnsureInitialWeatherPicked()
    {
        if (_initialWeatherPicked)
            return;

        EnsureWeatherFsm();
        _weatherFsm.EnsureStarted();
        _initialWeatherPicked = true;

        WeatherStateMachine.State initial =
            UnityEngine.Random.value < 0.75f
                ? WeatherStateMachine.State.Clear
                : WeatherStateMachine.PickUniformActiveWeather();

        TransitionTo(initial, resetTimer: true);
    }

    private void TransitionTo(WeatherStateMachine.State next, bool resetTimer)
    {
        EnsureWeatherFsm();
        _weatherFsm.Enter(next, resetTimer);
        ApplyWeatherState(_weatherFsm.Current, forceApply: true);
    }

    private void ApplyWeatherState(WeatherStateMachine.State state, bool forceApply)
    {
        EnsureModules();

        if (!forceApply && state == _appliedState)
        {
            // 同态维持：只关冲突 want，让强度按 fadeSeconds 渐弱（不再每帧 Snap 到 0）
            ReleaseConflictingWeatherVisuals(state);
            return;
        }

        _appliedState = state;

        if (rainRuntime != null)
            rainRuntime.SetWantRain(state == WeatherStateMachine.State.Rain);
        if (thunderRuntime != null)
            thunderRuntime.SetWantThunder(state == WeatherStateMachine.State.Thunder);
        if (snowRuntime != null)
            snowRuntime.SetWantSnow(state == WeatherStateMachine.State.Snow);

        ReleaseConflictingWeatherVisuals(state);
    }

    /// <summary>
    /// 退出/冲突天气：关闭 want，由子模块 MoveTowards 渐弱；进入侧仍自然渐强，不在此 Snap 抬高。
    /// </summary>
    private void ReleaseConflictingWeatherVisuals(WeatherStateMachine.State state)
    {
        switch (state)
        {
            case WeatherStateMachine.State.Snow:
                rainRuntime?.SetThunderPrecipitationDrive(false);
                rainRuntime?.SetWantRain(false);
                thunderRuntime?.SetWantThunder(false);
                break;
            case WeatherStateMachine.State.Rain:
                rainRuntime?.SetThunderPrecipitationDrive(false);
                snowRuntime?.SetWantSnow(false);
                thunderRuntime?.SetWantThunder(false);
                break;
            case WeatherStateMachine.State.Thunder:
                snowRuntime?.SetWantSnow(false);
                break;
            case WeatherStateMachine.State.Clear:
                rainRuntime?.SetThunderPrecipitationDrive(false);
                rainRuntime?.SetWantRain(false);
                snowRuntime?.SetWantSnow(false);
                thunderRuntime?.SetWantThunder(false);
                break;
        }
    }

    private bool TryResolveForcedState(out WeatherStateMachine.State forced)
    {
        // 强制优先级：雷 > 雨 > 雪
        if (thunderRuntime != null && thunderRuntime.ForceThunder)
        {
            forced = WeatherStateMachine.State.Thunder;
            return true;
        }

        if (rainRuntime != null && rainRuntime.ForceRain)
        {
            forced = WeatherStateMachine.State.Rain;
            return true;
        }

        if (snowRuntime != null && snowRuntime.ForceSnow)
        {
            forced = WeatherStateMachine.State.Snow;
            return true;
        }

        forced = WeatherStateMachine.State.Clear;
        return false;
    }

    private float ResolveStateDuration(WeatherStateMachine.State state)
    {
        float minMinutes = exclusiveSwitchDurationMinMinutes;
        float maxMinutes = Mathf.Max(exclusiveSwitchDurationMinMinutes, exclusiveSwitchDurationMaxMinutes);
        float min = minMinutes * 60f;
        float max = maxMinutes * 60f;
        return UnityEngine.Random.Range(min, max);
    }

    private static ExclusiveWeatherKind ToExclusiveKind(WeatherStateMachine.State state) =>
        (ExclusiveWeatherKind)(int)state;

    private static WeatherStateMachine.State ToFsmState(ExclusiveWeatherKind kind) =>
        (WeatherStateMachine.State)(int)kind;

    private void EnsureWetReflectMaterial()
    {
        if (wetReflectMaterial != null)
        {
            TryInitNoiseDefaultsFromMaterial();
            return;
        }

        wetReflectMaterial = RainWetReflectAssets.ResolveDefaultTemplate();
        TryInitNoiseDefaultsFromMaterial();
    }

    private void TryInitNoiseDefaultsFromMaterial()
    {
        if (wetReflectMaterial == null)
            return;

        if (wetNoiseTexture == null && wetReflectMaterial.HasProperty("_NoiseTex"))
            wetNoiseTexture = wetReflectMaterial.GetTexture("_NoiseTex") as Texture2D;
    }
}
