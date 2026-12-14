using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 娓告垙鍖哄崰鐢ㄧ姸鎬佷笌宸查攣瀹氭牸瀛愮殑 Sprite 鏄剧ず銆?/// </summary>
public partial class TetrisBoard : MonoBehaviour
{
    [ChineseLabel("棋盘边框")]
    [SerializeField] private TetrisBoardBorder boardBorder;

    private BoardCellKind[,] _kinds;
    private bool[,] _solidEntity;
    private bool[,] _combustible;
    private bool[,] _containsWater;
    private byte[,] _liquidAmount;
    private byte[,] _leafFillProgress;
    private Color[,] _waterUnderlayTints;
    private WaterSpecialEffect _waterEffect;
    private LavaSpecialEffect _lavaEffect;
    private NetherrackSpecialEffect _netherrackEffect;
    private bool[,] _obsidian;
    private bool[,] _netherrackFireDoused;
    private bool[,] _portalFill;
    private bool[,] _animatedFill;
    private readonly HashSet<long> _commandBlockSpawnKeys = new HashSet<long>();
    private bool[,] _burning;
    private float[,] _burnRemain;
    private float[,] _fireLifeRemain;
    private string[,] _effectIds;
    private string[,] _sourceLibraryNames;
    private string[,] _sourceLibraryTags;
    private int[,] _cellLockSerial;
    private int _nextCellLockSerial = 1;
    private int[,] _cellLockSerialRewrite;
    private Sprite[,] _baseSprites;
    private Sprite[,] _topExposedSprites;
    private SpriteRenderer[,] _renderers;
    private SpriteRenderer[,] _waterUnderlayRenderers;
    private SpriteRenderer[,] _sulfurDevouredUnderlayRenderers;
    private SulfurDevouredReleaseData[,] _sulfurDevouredReleaseData;
    private SpriteRenderer[,] _liquidRenderers;
    private Transform _lockedRoot;
    private Transform _liquidRoot;
    private Transform _lavaRoot;
    private bool _initialized;
    private bool _lineClearEnabled = true;
    private int _boardChangeDepth;
    private bool _clearingAllPortalFills;
    private bool _portalBreakSfxPending;
    private readonly List<PortalRect> _suppressedPortalRects = new List<PortalRect>();
    /// <summary>批量静默清格：推迟沙子/脚手架扫描，并记录脏区供局部顶面刷新。</summary>
    private int _silentClearBatchDepth;
    private bool _batchDirtyBoundsValid;
    private int _batchDirtyMinX;
    private int _batchDirtyMaxX;
    private int _batchDirtyMinY;
    private int _batchDirtyMaxY;
    private bool _skipIdleFluidFullVisualRefresh;
    private bool[,] _redstoneLampWasPowered;
    private bool _deferRedstoneLampAchievementNotify;
    private int _pendingRedstoneLampActivations;
    private HashSet<long> _devouredUseCustomSpriteCells;
    private HashSet<long> _sulfurDevourUnderlayLocalCells;
    private Dictionary<long, Sprite> _sulfurDevouredUnderlaySprites;
    private Sprite _devourDisplaySprite;
    private int _wholePieceDevourDrop;
    private static Sprite _fallbackSprite;

    private struct PortalRect : System.IEquatable<PortalRect>
    {
        public int MinX;
        public int MaxX;
        public int MinY;
        public int MaxY;

        public PortalRect(int minX, int maxX, int minY, int maxY)
        {
            MinX = minX;
            MaxX = maxX;
            MinY = minY;
            MaxY = maxY;
        }

        public bool Equals(PortalRect other) =>
            MinX == other.MinX && MaxX == other.MaxX &&
            MinY == other.MinY && MaxY == other.MaxY;

        public override bool Equals(object obj) =>
            obj is PortalRect other && Equals(other);

        public override int GetHashCode() =>
            (((MinX * 397) ^ MaxX) * 397 ^ MinY) * 397 ^ MaxY;
    }

    private Sprite[] _fillAnimFrames;
    private float _fillAnimFps = 10f;
    private int _fillAnimFrame;
    private float _fillAnimTimer;

    private Sprite[] _fireAnimFrames;
    private FireProfile _boundFireProfile;
    private float _fireAnimFps = 10f;
    private int _fireAnimFrame;
    private float _fireAnimTimer;

    private AudioSource[] _fireAmbientSources;
    private AudioClip[] _fireBurnClips;
    private float _fireAmbientTickAccum;
    private float _fireAmbientTickSeconds = 0.5f;
    private int _fireAmbientChanceDenom = 24;
    private int _fireAmbientMaxOverlap = 3;
    private float _fireAmbientPitchMin = 0.3f;
    private float _fireAmbientPitchMax = 1f;
    private float _fireAmbientVolumeMin = 0.5f;
    private float _fireAmbientVolumeMax = 1f;
    private float[] _fireAmbientSlotEndTimes = new float[3];
    private WeatherRuntime _weatherRuntime;

    /// <summary>妫嬬洏鏍煎彉鍖栧悗锛堥攣瀹?/ 娑堣 / 娓呯┖鏍肩瓑锛夈€?/summary>
    public event System.Action<TetrisBoard> BoardChanged;

    /// <summary>锁定流体形状方块后触发（Debug / 统计用）。</summary>
    public event System.Action<FluidPieceLockRecord> FluidPieceLocked;

    public TetrisBoardBorder Border => boardBorder;
    public int Width => boardBorder != null ? boardBorder.Width : 0;
    public int Height => boardBorder != null ? boardBorder.Height : 0;

    private void Awake()
    {
        ResolveBorder(null);
        Initialize();
    }

    public void ResolveBorder(TetrisBoardBorder preferred)
    {
        if (boardBorder == null && preferred != null)
            boardBorder = preferred;

        if (boardBorder == null)
            boardBorder = GetComponent<TetrisBoardBorder>();

        if (boardBorder == null)
            boardBorder = FindObjectOfType<TetrisBoardBorder>();
    }

    public void Initialize()
    {
        ResolveBorder(null);

        if (boardBorder == null)
        {
            Debug.LogError("[TetrisBoard] Missing TetrisBoardBorder.", this);
            return;
        }

        if (_initialized &&
            _kinds != null &&
            _kinds.GetLength(0) == boardBorder.Width &&
            _kinds.GetLength(1) == boardBorder.Height)
        {
            EnsureLockedRoot();
            EnsureLiquidRoot();
            EnsureLiquidArrays();
            return;
        }

        int w = boardBorder.Width;
        int h = boardBorder.Height;
        _kinds = new BoardCellKind[w, h];
        _solidEntity = new bool[w, h];
        _combustible = new bool[w, h];
        _containsWater = new bool[w, h];
        _liquidAmount = new byte[w, h];
        _leafFillProgress = new byte[w, h];
        _waterUnderlayTints = new Color[w, h];
        _obsidian = new bool[w, h];
        _netherrackFireDoused = new bool[w, h];
        _portalFill = new bool[w, h];
        _animatedFill = new bool[w, h];
        _commandBlockSpawnKeys.Clear();
        _burning = new bool[w, h];
        _burnRemain = new float[w, h];
        _fireLifeRemain = new float[w, h];
        _effectIds = new string[w, h];
        _sourceLibraryNames = new string[w, h];
        _sourceLibraryTags = new string[w, h];
        _cellLockSerial = new int[w, h];
        _baseSprites = new Sprite[w, h];
        _topExposedSprites = new Sprite[w, h];
        _renderers = new SpriteRenderer[w, h];
        _waterUnderlayRenderers = new SpriteRenderer[w, h];
        _sulfurDevouredUnderlayRenderers = new SpriteRenderer[w, h];
        _sulfurDevouredReleaseData = new SulfurDevouredReleaseData[w, h];
        _liquidRenderers = new SpriteRenderer[w, h];
        _redstoneLampWasPowered = new bool[w, h];
        _suppressedPortalRects.Clear();
        EnsureLockedRoot();
        EnsureLiquidRoot();
        _initialized = true;
    }

    private void Start()
    {
        if (_boundFireProfile != null)
            return;

        var runtime = GetComponent<FireRuntime>();
        if (runtime != null && runtime.Profile != null)
            BindFireProfile(runtime.Profile);
    }

    private void Update()
    {
        TickFillAnimation();
        TickFireAnimation();
        TickFireAmbientSfx();
        if (GameplayClock.Instance == null || !GameplayClock.Instance.IsDriving)
            TickBurnSimulation(Time.deltaTime);
    }

    /// <summary>统一 tick 棋盘逻辑（燃烧倒计时等）。</summary>
    public void SimulationTick(float dt)
    {
        TickBurnSimulation(dt);
    }

    private void OnDisable()
    {
        StopFireAmbientSfx();
    }

    private void EnsureLockedRoot()
    {
        if (_lockedRoot != null)
            return;

        Transform parent = boardBorder != null ? boardBorder.transform : transform;
        var existing = parent.Find("LockedCells");
        _lockedRoot = existing != null
            ? existing
            : new GameObject("LockedCells").transform;
        _lockedRoot.SetParent(parent, false);
        _lockedRoot.localPosition = Vector3.zero;
        _lockedRoot.localRotation = Quaternion.identity;
        _lockedRoot.localScale = Vector3.one;
    }

    public bool IsInside(int x, int y) =>
        boardBorder != null &&
        x >= 0 && x < boardBorder.Width &&
        y >= 0 && y < boardBorder.Height;

    public BoardCellKind GetCellKind(int x, int y) =>
        IsInside(x, y) && _kinds != null ? _kinds[x, y] : BoardCellKind.Empty;

    /// <summary>含水方块标签格且尚未带水层（已废弃，保留兼容）。</summary>
    public bool IsWaterFilledWithoutLayer(int x, int y) => false;

    private void EnsureLiquidRoot()
    {
        if (_liquidRoot != null)
            return;

        Transform parent = boardBorder != null ? boardBorder.transform : transform;
        var existing = parent.Find("LiquidCells");
        _liquidRoot = existing != null
            ? existing
            : new GameObject("LiquidCells").transform;
        _liquidRoot.SetParent(parent, false);
        _liquidRoot.localPosition = Vector3.zero;
        _liquidRoot.localRotation = Quaternion.identity;
        _liquidRoot.localScale = Vector3.one;
    }

    private void EnsureLavaRoot()
    {
        if (_lavaRoot != null)
            return;

        Transform parent = boardBorder != null ? boardBorder.transform : transform;
        var existing = parent.Find("LavaCells");
        _lavaRoot = existing != null
            ? existing
            : new GameObject("LavaCells").transform;
        _lavaRoot.SetParent(parent, false);
        _lavaRoot.localPosition = Vector3.zero;
        _lavaRoot.localRotation = Quaternion.identity;
        _lavaRoot.localScale = Vector3.one;
    }

    private void EnsureLiquidArrays()
    {
        if (boardBorder == null)
            return;

        int w = boardBorder.Width;
        int h = boardBorder.Height;
        if (_liquidAmount == null ||
            _liquidAmount.GetLength(0) != w ||
            _liquidAmount.GetLength(1) != h)
        {
            _liquidAmount = new byte[w, h];
        }

        if (_liquidRenderers == null ||
            _liquidRenderers.GetLength(0) != w ||
            _liquidRenderers.GetLength(1) != h)
        {
            _liquidRenderers = new SpriteRenderer[w, h];
        }

        if (_leafFillProgress == null ||
            _leafFillProgress.GetLength(0) != w ||
            _leafFillProgress.GetLength(1) != h)
        {
            _leafFillProgress = new byte[w, h];
        }
    }

    private byte[,] _lavaAmount;
    private Color[,] _lavaTints;
    private SpriteRenderer[,] _lavaRenderers;

    private void EnsureLavaArrays()
    {
        if (boardBorder == null)
            return;

        int w = boardBorder.Width;
        int h = boardBorder.Height;
        if (_lavaAmount == null ||
            _lavaAmount.GetLength(0) != w ||
            _lavaAmount.GetLength(1) != h)
        {
            _lavaAmount = new byte[w, h];
        }

        if (_lavaRenderers == null ||
            _lavaRenderers.GetLength(0) != w ||
            _lavaRenderers.GetLength(1) != h)
        {
            _lavaRenderers = new SpriteRenderer[w, h];
        }

        if (_lavaTints == null ||
            _lavaTints.GetLength(0) != w ||
            _lavaTints.GetLength(1) != h)
        {
            _lavaTints = new Color[w, h];
        }
    }

    private byte[,] GetFluidAmountArray(FluidKind kind)
    {
        switch (kind)
        {
            case FluidKind.Water:
                EnsureLiquidArrays();
                return _liquidAmount;
            case FluidKind.Lava:
                EnsureLavaArrays();
                return _lavaAmount;
            default:
                return null;
        }
    }

    private Color[,] GetFluidTintArray(FluidKind kind)
    {
        switch (kind)
        {
            case FluidKind.Water:
                return _waterUnderlayTints;
            case FluidKind.Lava:
                EnsureLavaArrays();
                return _lavaTints;
            default:
                return null;
        }
    }

    private SpriteRenderer[,] GetFluidRendererArray(FluidKind kind)
    {
        switch (kind)
        {
            case FluidKind.Water:
                EnsureLiquidArrays();
                return _liquidRenderers;
            case FluidKind.Lava:
                EnsureLavaArrays();
                return _lavaRenderers;
            default:
                return null;
        }
    }

    public byte GetFluidAmount(FluidKind kind, int x, int y)
    {
        byte[,] amounts = GetFluidAmountArray(kind);
        return IsInside(x, y) && amounts != null ? amounts[x, y] : (byte)0;
    }

    public void SetFluidAmount(FluidKind kind, int x, int y, byte amount)
    {
        byte[,] amounts = GetFluidAmountArray(kind);
        if (!IsInside(x, y) || amounts == null)
            return;

        if (amount < FluidConstants.MinAmount)
        {
            ClearFluidSilent(kind, x, y);
            return;
        }

        if (kind == FluidKind.Lava && IsWaterCapableOccupiedCell(x, y))
        {
            ClearFluidSilent(kind, x, y);
            return;
        }

        amounts[x, y] = amount;
    }

    public bool CanReceiveFluid(FluidKind kind, int x, int y)
    {
        if (kind == FluidKind.Water)
            return CanReceiveLiquid(x, y);

        if (!IsInside(x, y) || _kinds == null)
            return false;

        // 熔岩仅可进入纯空格/火格；含水方块（树叶、脚手架等）不可含熔岩。
        if (IsWaterCapableOccupiedCell(x, y))
            return false;

        return _kinds[x, y] == BoardCellKind.Empty || _kinds[x, y] == BoardCellKind.Fire;
    }

    /// <summary>
    /// 该格可承载 kind 流体：正上/正下不得有异种流体（≥ MinAmount）；同格异种共存仍走反应逻辑。
    /// </summary>
    public bool CanStackFluidAt(FluidKind kind, int x, int y)
    {
        if (!IsInside(x, y))
            return false;

        if (IsSulfurAlreadyDevouredCell(x, y))
            return false;

        if (GetFluidAmount(kind, x, y) >= FluidConstants.MinAmount)
            return true;

        FluidKind opposite = kind == FluidKind.Water ? FluidKind.Lava : FluidKind.Water;

        int belowY = y - 1;
        if (IsInside(x, belowY) &&
            GetFluidAmount(opposite, x, belowY) >= FluidConstants.MinAmount)
            return false;

        int aboveY = y + 1;
        if (IsInside(x, aboveY) &&
            GetFluidAmount(opposite, x, aboveY) >= FluidConstants.MinAmount)
            return false;

        return true;
    }

    /// <summary>
    /// 横向扩散用堆叠规则：仅禁止目标格正上方已有异种流体。
    /// 目标格正下方可有异种流体（如熔岩侧向流入水柱上方空格，交由接触反应处理）。
    /// </summary>
    public bool CanStackFluidAtForHorizontalSpread(FluidKind kind, int x, int y)
    {
        if (!IsInside(x, y))
            return false;

        if (IsSulfurAlreadyDevouredCell(x, y))
            return false;

        if (GetFluidAmount(kind, x, y) >= FluidConstants.MinAmount)
            return true;

        FluidKind opposite = kind == FluidKind.Water ? FluidKind.Lava : FluidKind.Water;

        int aboveY = y + 1;
        if (IsInside(x, aboveY) &&
            GetFluidAmount(opposite, x, aboveY) >= FluidConstants.MinAmount)
            return false;

        return true;
    }

    private bool IsWaterCapableSolidCell(int x, int y) =>
        IsInside(x, y) &&
        _effectIds != null &&
        PieceShape.IsWaterCapableEffectTag(_effectIds[x, y]) &&
        !IsLeafCell(x, y);

    /// <summary>可存水的已占用格（树叶、脚手架、铁砧等固体，非空格/火格）；被吞噬态不算。</summary>
    private bool IsWaterCapableOccupiedCell(int x, int y)
    {
        if (!IsInside(x, y) || _kinds == null || _effectIds == null)
            return false;

        if (IsSulfurAlreadyDevouredCell(x, y))
            return false;

        if (_kinds[x, y] == BoardCellKind.Empty || _kinds[x, y] == BoardCellKind.Fire)
            return false;

        return PieceShape.IsWaterCapableEffectTag(_effectIds[x, y]);
    }

    /// <summary>含水方块（树叶、脚手架等）内不应保留熔岩；清除数据与渲染。</summary>
    public void PurgeLavaFromWaterCapableCell(int x, int y)
    {
        if (!IsWaterCapableOccupiedCell(x, y))
            return;

        if (GetFluidAmount(FluidKind.Lava, x, y) > 0)
            ClearFluidSilent(FluidKind.Lava, x, y);
    }

    /// <summary>
    /// 固体（含树叶）占用格前：挤开并清除格内熔岩，避免熔岩留在树叶中。
    /// 关闭特殊效果时不挤开、不因占位清熔岩（碰撞侧已把池流体当实心挡）。
    /// </summary>
    private void DisplaceAndClearLavaForSolidLock(int x, int y)
    {
        if (!MoreSettingsStore.PieceSpecialEffects)
            return;

        if (!IsInside(x, y))
            return;

        if (GetFluidAmount(FluidKind.Lava, x, y) > 0)
            DisplaceFluidUpward(FluidKind.Lava, x, y, ResolveLavaTint(x, y));

        ClearFluidSilent(FluidKind.Lava, x, y);
    }

    public int GetFluidFallCapacity(FluidKind kind, int x, int y)
    {
        if (!IsInside(x, y))
            return 0;

        int targetY = FindFluidFallTargetY(kind, x, y);
        if (targetY < 0)
            return 0;

        return FluidConstants.MaxAmount - GetFluidAmount(kind, x, targetY);
    }

    /// <summary>
    /// 该格能否作为池流体下方的固体支撑（含反应生成的圆石/石头/黑曜石等实体固体）。
    /// </summary>
    public bool ProvidesPoolFluidSolidSupport(int x, int y)
    {
        if (!IsInside(x, y) || _kinds == null)
            return false;

        if (IsGlass(x, y))
            return true;

        if (_kinds[x, y] == BoardCellKind.Solid)
            return true;

        if (IsSolidEntity(x, y))
            return true;

        if (_effectIds != null)
        {
            string effectId = _effectIds[x, y];
            if (PieceShape.IsLavaWaterReactionSolidEffect(effectId))
                return true;
        }

        return false;
    }

    /// <summary>正下方是否有同种流体或固体/玻璃支撑（盘底 y=0 视为有支撑）。</summary>
    public bool HasPoolFluidSupportBelow(FluidKind kind, int x, int y)
    {
        if (!IsInside(x, y) || _kinds == null)
            return true;

        int belowY = y - 1;
        if (belowY < 0)
            return true;

        if (GetFluidAmount(kind, x, belowY) >= FluidConstants.MinAmount)
            return true;

        if (ProvidesPoolFluidSolidSupport(x, belowY))
            return true;

        return false;
    }

    /// <summary>
    /// 悬浮池流体：下方无同种流体或固体支撑，且当前无法竖直下落（如被异种流体/规则挡住落点）。
    /// </summary>
    public bool IsSuspendedPoolFluid(FluidKind kind, int x, int y)
    {
        if (!IsInside(x, y) || _kinds == null)
            return false;

        if (GetFluidAmount(kind, x, y) < FluidConstants.MinAmount)
            return false;

        if (_kinds[x, y] != BoardCellKind.Empty && _kinds[x, y] != BoardCellKind.Fire)
            return false;

        if (HasPoolFluidSupportBelow(kind, x, y))
            return false;

        if (GetFluidFallCapacity(kind, x, y) > 0)
            return false;

        return true;
    }

    /// <summary>棋盘上是否存在指定种类的悬浮池流体。</summary>
    public bool HasSuspendedPoolFluid(FluidKind kind)
    {
        if (!_initialized || boardBorder == null)
            return false;

        int w = boardBorder.Width;
        int h = boardBorder.Height;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                if (IsSuspendedPoolFluid(kind, x, y))
                    return true;
            }
        }

        return false;
    }

    /// <summary>
    /// 该列 fromY 下方是否仍有可接收且合法堆叠的流体空间（含满池下方的空格，用于抑制不该发生的横向寻路）。
    /// </summary>
    public bool ColumnHasReceivableFluidSpaceBelow(FluidKind kind, int x, int fromY)
    {
        if (!IsInside(x, fromY))
            return false;

        for (int ty = fromY - 1; ty >= 0; ty--)
        {
            if (!CanReceiveFluid(kind, x, ty))
                return false;

            if (!CanStackFluidAt(kind, x, ty))
                continue;

            if (FluidConstants.MaxAmount - GetFluidAmount(kind, x, ty) > 0)
                return true;
        }

        return false;
    }

    /// <summary>自 fromY 向下找首个可灌入且尚有空间的格。</summary>
    public int FindFluidFallTargetY(FluidKind kind, int x, int fromY)
    {
        if (!IsInside(x, fromY))
            return -1;

        for (int ty = fromY - 1; ty >= 0; ty--)
        {
            if (BlocksVerticalFluidPassage(x, ty))
                return -1;

            if (!CanReceiveFluid(kind, x, ty))
                return -1;

            if (!CanStackFluidAt(kind, x, ty))
                continue;

            int space = FluidConstants.MaxAmount - GetFluidAmount(kind, x, ty);
            if (space > 0)
                return ty;

            if (GetFluidAmount(kind, x, ty) >= FluidConstants.MinAmount)
                return -1;
        }

        return -1;
    }

    /// <summary>竖直方向不可穿透的占用格（玻璃、黑曜石/反应固体/普通固体等；树叶、可含水固体除外）。</summary>
    internal bool BlocksVerticalFluidPassage(int x, int y)
    {
        if (!IsInside(x, y) || _kinds == null)
            return false;

        if (_kinds[x, y] == BoardCellKind.Empty || _kinds[x, y] == BoardCellKind.Fire)
            return false;

        if (IsGlass(x, y))
            return true;

        if (IsLeafCell(x, y) || IsWaterCapableSolidCell(x, y))
            return false;

        if (IsSulfurAlreadyDevouredCell(x, y))
            return true;

        return true;
    }

    /// <summary>尝试将 (x,y) 液量竖直落入 FindFluidFallTargetY 目标格；maxMove 限制单次转移量。</summary>
    public bool TryFallFluid(FluidKind kind, int x, int y, int maxMove = FluidConstants.MaxAmount)
    {
        byte amount = GetFluidAmount(kind, x, y);
        if (amount < FluidConstants.MinAmount)
            return false;

        int targetY = FindFluidFallTargetY(kind, x, y);
        if (targetY < 0)
            return false;

        int space = FluidConstants.MaxAmount - GetFluidAmount(kind, x, targetY);
        int move = ResolveVerticalFallMove(amount, space, maxMove);
        if (move <= 0)
            return false;

        return TransferFluid(kind, x, y, x, targetY, (byte)move);
    }

    /// <summary>竖直下落按半格大块剥离；可动量 ≤ 半格或会排空源格时一次落光。</summary>
    private static int ResolveVerticalFallMove(int srcAmount, int space, int maxMove)
    {
        int move = Mathf.Min(srcAmount, space);
        if (maxMove > 0)
            move = Mathf.Min(move, maxMove);
        if (move < FluidConstants.MinAmount)
            return 0;

        if (srcAmount - move < FluidConstants.MinAmount)
            return move;

        int chunk = FluidConstants.FallChunkAmount;
        if (move <= chunk)
            return move;

        return chunk;
    }

    public void AddFluid(FluidKind kind, int x, int y, byte amount, Color tint, SpriteRenderer adoptVisual = null)
    {
        if (kind == FluidKind.Water)
        {
            AddLiquid(x, y, amount, tint, adoptVisual);
            return;
        }

        AddFluidInternal(kind, x, y, amount, tint, adoptVisual, requireStackRule: true);
    }

    /// <summary>固体占用挤开时灌入流体：不校验 CanStackFluidAt，返回实际灌入量。</summary>
    private int AddFluidDisplaced(FluidKind kind, int x, int y, byte amount, Color tint)
    {
        if (kind == FluidKind.Water)
            return AddLiquidDisplaced(x, y, amount, tint);

        return AddFluidInternal(kind, x, y, amount, tint, adoptVisual: null, requireStackRule: false);
    }

    private int AddFluidInternal(
        FluidKind kind,
        int x,
        int y,
        byte amount,
        Color tint,
        SpriteRenderer adoptVisual,
        bool requireStackRule)
    {
        byte[,] amounts = GetFluidAmountArray(kind);
        if (!IsInside(x, y) || amounts == null || amount == 0)
            return 0;

        if (kind == FluidKind.Lava && IsWaterCapableOccupiedCell(x, y))
            return 0;

        if (IsSulfurAlreadyDevouredCell(x, y))
            return 0;

        if (!CanReceiveFluid(kind, x, y) && GetFluidAmount(kind, x, y) < FluidConstants.MinAmount)
            return 0;

        if (requireStackRule && !CanStackFluidAt(kind, x, y))
            return 0;

        byte current = amounts[x, y];
        int space = FluidConstants.MaxAmount - current;
        if (space <= 0)
            return 0;

        int move = Mathf.Min(amount, space);
        if (move <= 0)
            return 0;

        // 水/熔岩进入火格时灭火（熔岩保留液量，见 ClearFireCellPreservingPoolLava）
        if (_kinds[x, y] == BoardCellKind.Fire)
        {
            if (kind == FluidKind.Lava)
                ClearFireCellPreservingPoolLava(x, y);
            else
                ClearCellContentSilent(x, y);
        }

        if (kind == FluidKind.Lava)
            EnsureLavaRoot();
        else
            EnsureLiquidRoot();

        amounts[x, y] = (byte)(current + move);

        Color[,] tints = GetFluidTintArray(kind);
        if (tints != null && tint.a > 0.0001f)
            tints[x, y] = tint;

        if (adoptVisual != null)
            AdoptFluidCellRenderer(kind, x, y, adoptVisual);
        else
            RefreshFluidCellVisual(kind, x, y);

        FluidRuntime fluid = FluidRuntime.Find(this);
        if (fluid != null)
            fluid.EnqueueFluidCell(kind, x, y);

        if (kind == FluidKind.Water || kind == FluidKind.Lava)
            QueueLavaWaterReactionScan();

        return move;
    }

    /// <summary>锁定流体方块时灌入：忽略 CanStackFluidAt，便于硬降入水/熔岩后触发反应。</summary>
    private void AddFluidFromPieceLock(FluidKind kind, int x, int y, byte amount, Color tint, SpriteRenderer adoptVisual)
    {
        if (kind == FluidKind.Water)
        {
            AddLiquidDisplaced(x, y, amount, tint, adoptVisual);
            return;
        }

        AddFluidInternal(kind, x, y, amount, tint, adoptVisual, requireStackRule: false);
    }

    public void ClearFluidSilent(FluidKind kind, int x, int y)
    {
        if (kind == FluidKind.Water)
        {
            ClearLiquidSilent(x, y);
            return;
        }

        if (!IsInside(x, y))
            return;

        bool hadPool = GetFluidAmount(kind, x, y) >= FluidConstants.MinAmount;

        byte[,] amounts = GetFluidAmountArray(kind);
        if (amounts != null)
            amounts[x, y] = 0;

        SpriteRenderer[,] renderers = GetFluidRendererArray(kind);
        if (renderers != null && renderers[x, y] != null)
        {
            Destroy(renderers[x, y].gameObject);
            renderers[x, y] = null;
        }

        Color[,] tints = GetFluidTintArray(kind);
        if (tints != null)
            tints[x, y] = default;

        if (hadPool)
            FluidRuntime.Find(this)?.EnqueueFluidColumnAbove(kind, x, y);
    }

    /// <summary>清除棋盘上全部水/熔岩流体（不含固体方块），并瞬时结算模拟队列。</summary>
    public void ClearAllFluids()
    {
        if (!_initialized || boardBorder == null)
            return;

        FluidRuntime runtime = FluidRuntime.Find(this);
        if (runtime != null)
            runtime.FallVisual.CompleteAllImmediately();

        int w = Width;
        int h = Height;
        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++)
            {
                ClearFluidAmountAndVisualOnly(FluidKind.Water, x, y);
                ClearFluidAmountAndVisualOnly(FluidKind.Lava, x, y);
            }
        }

        runtime?.InstantSettleAll();
        RaiseBoardChanged();
    }

    /// <summary>只清液量与渲染，不入队邻列重算（批量清场用）。</summary>
    private void ClearFluidAmountAndVisualOnly(FluidKind kind, int x, int y)
    {
        if (!IsInside(x, y))
            return;

        if (kind == FluidKind.Water)
        {
            if (_liquidAmount != null)
                _liquidAmount[x, y] = 0;
            if (_leafFillProgress != null)
                _leafFillProgress[x, y] = 0;

            SpriteRenderer[,] waterRenderers = GetFluidRendererArray(FluidKind.Water);
            if (waterRenderers != null && waterRenderers[x, y] != null)
            {
                Destroy(waterRenderers[x, y].gameObject);
                waterRenderers[x, y] = null;
            }

            if (_waterUnderlayTints != null &&
                (_containsWater == null || !_containsWater[x, y]))
            {
                _waterUnderlayTints[x, y] = default;
            }

            SyncLeafCombustibleFlag(x, y);
            return;
        }

        byte[,] amounts = GetFluidAmountArray(kind);
        if (amounts != null)
            amounts[x, y] = 0;

        SpriteRenderer[,] renderers = GetFluidRendererArray(kind);
        if (renderers != null && renderers[x, y] != null)
        {
            Destroy(renderers[x, y].gameObject);
            renderers[x, y] = null;
        }

        Color[,] tints = GetFluidTintArray(kind);
        if (tints != null)
            tints[x, y] = default;
    }

    /// <summary>液量近似满格（≥ FullLineClearMin）且该格流体已停稳时计入消行（不要求全盘停流）。</summary>
    public bool IsSettledFullFluidForLineClear(FluidKind kind, int x, int y)
    {
        if (!IsInside(x, y) || GetFluidAmountArray(kind) == null)
            return false;

        FluidRuntime runtime = FluidRuntime.Find(this);
        if (runtime != null)
            return runtime.IsCellFluidSettledForLineClear(kind, x, y);

        return GetFluidAmount(kind, x, y) >= FluidConstants.FullLineClearMin;
    }

    /// <summary>液量 ≥ FullLineClearMin：消行/支撑等视为完整方块；流动仍走逐步模拟。</summary>
    public bool IsFullFluidCell(FluidKind kind, int x, int y) =>
        IsInside(x, y) && GetFluidAmount(kind, x, y) >= FluidConstants.FullLineClearMin;

    /// <summary>下方尚可容纳的液量。</summary>
    public int GetLiquidFallCapacity(int x, int y)
    {
        if (!IsInside(x, y))
            return 0;

        int belowY = y - 1;
        if (!IsInside(x, belowY))
            return 0;

        if (!CanReceiveLiquid(x, belowY))
            return 0;

        return WaterRuntime.MaxLiquid - GetLiquidAmount(x, belowY);
    }

    public byte GetLiquidAmount(int x, int y) =>
        IsInside(x, y) && _liquidAmount != null ? _liquidAmount[x, y] : (byte)0;

    public void SetLiquidAmount(int x, int y, byte amount)
    {
        if (!IsInside(x, y) || _liquidAmount == null)
            return;

        if (amount < WaterRuntime.MinLiquid)
        {
            ClearLiquidSilent(x, y);
            return;
        }

        _liquidAmount[x, y] = amount;
    }

    public bool CanReceiveLiquid(int x, int y)
    {
        if (!IsInside(x, y) || _kinds == null)
            return false;

        if (IsSulfurAlreadyDevouredCell(x, y))
            return false;

        if (_kinds[x, y] == BoardCellKind.Empty || _kinds[x, y] == BoardCellKind.Fire)
            return true;

        return IsLeafCell(x, y) || IsWaterCapableSolidCell(x, y);
    }

    /// <summary>固体方块占用此格时，将液体向上（及必要时向旁）挤出，而非清除。</summary>
    public void DisplaceLiquidUpward(int x, int y, Color tint)
    {
        DisplaceFluidUpward(FluidKind.Water, x, y, tint);
    }

    /// <summary>
    /// 固体方块占用此格时，将流体向上（及必要时向旁）挤出，而非清除。
    /// 属于特殊效果行为：关闭「启用方块特殊效果」时在此切断，不挤开。
    /// </summary>
    public void DisplaceFluidUpward(FluidKind kind, int x, int y, Color tint)
    {
        if (!MoreSettingsStore.PieceSpecialEffects)
            return;

        if (!IsInside(x, y) || boardBorder == null)
            return;

        byte amount = GetFluidAmount(kind, x, y);
        if (amount == 0)
            return;

        if (tint.a <= 0.0001f)
        {
            if (kind == FluidKind.Water)
            {
                if (!TryReadLiquidCellTint(x, y, out tint))
                    tint = ResolveWaterUnderlayTint(x, y);
            }
            else
            {
                tint = ResolveLavaTint(x, y);
            }
        }

        ClearFluidSilent(kind, x, y);
        int remaining = amount;
        int h = boardBorder.Height;
        int firstUp = y + 1;

        for (int ty = firstUp; ty < h && remaining > 0; ty++)
        {
            if (!CanReceiveFluid(kind, x, ty))
                continue;

            int space = FluidConstants.MaxAmount - GetFluidAmount(kind, x, ty);
            if (space <= 0)
                continue;

            int move = Mathf.Min(remaining, space);
            remaining -= AddFluidDisplaced(kind, x, ty, (byte)move, tint);
        }

        if (remaining <= 0)
            return;

        int spillY = firstUp < h ? firstUp : h - 1;
        int receivers = 0;
        for (int dx = -1; dx <= 1; dx += 2)
        {
            int nx = x + dx;
            if (!IsInside(nx, spillY) || !CanReceiveFluid(kind, nx, spillY))
                continue;

            int belowSpillY = spillY - 1;
            if (IsInside(nx, belowSpillY) &&
                GetFluidAmount(kind, nx, belowSpillY) >= FluidConstants.MinAmount)
                continue;

            receivers++;
        }

        if (receivers > 0)
        {
            int basePour = remaining / receivers;
            int extra = remaining % receivers;
            for (int dx = -1; dx <= 1; dx += 2)
            {
                if (remaining <= 0)
                    break;

                int nx = x + dx;
                if (!IsInside(nx, spillY) || !CanReceiveFluid(kind, nx, spillY))
                    continue;

                int belowSpillY = spillY - 1;
                if (IsInside(nx, belowSpillY) &&
                    GetFluidAmount(kind, nx, belowSpillY) >= FluidConstants.MinAmount)
                    continue;

                int pour = basePour + (extra > 0 ? 1 : 0);
                if (extra > 0)
                    extra--;

                int space = FluidConstants.MaxAmount - GetFluidAmount(kind, nx, spillY);
                pour = Mathf.Min(pour, space);
                if (pour <= 0)
                    continue;

                remaining -= AddFluidDisplaced(kind, nx, spillY, (byte)pour, tint);
            }
        }

        if (remaining > 0 && firstUp < h && CanReceiveFluid(kind, x, firstUp))
            remaining -= AddFluidDisplaced(kind, x, firstUp, (byte)Mathf.Min(remaining, FluidConstants.MaxAmount), tint);

        if (remaining <= 0)
            return;

        for (int ty = firstUp; ty < h && remaining > 0; ty++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if (remaining <= 0)
                    break;

                int nx = x + dx;
                if (!IsInside(nx, ty) || !CanReceiveFluid(kind, nx, ty))
                    continue;

                int space = FluidConstants.MaxAmount - GetFluidAmount(kind, nx, ty);
                if (space <= 0)
                    continue;

                int move = Mathf.Min(remaining, space);
                remaining -= AddFluidDisplaced(kind, nx, ty, (byte)move, tint);
            }
        }
    }

    private int AddLiquidDisplaced(int x, int y, byte amount, Color tint, SpriteRenderer adoptVisual = null)
    {
        if (!IsInside(x, y) || _liquidAmount == null || amount == 0)
            return 0;

        if (IsWaterCapableOccupiedCell(x, y) && GetFluidAmount(FluidKind.Lava, x, y) > 0)
            ClearFluidSilent(FluidKind.Lava, x, y);

        if (IsSulfurAlreadyDevouredCell(x, y))
            return 0;

        if (!CanReceiveLiquid(x, y) && GetLiquidAmount(x, y) < WaterRuntime.MinLiquid)
            return 0;

        byte current = _liquidAmount[x, y];
        int space = WaterRuntime.MaxLiquid - current;
        if (space <= 0)
            return 0;

        int move = Mathf.Min(amount, space);
        if (move <= 0)
            return 0;

        if (_kinds[x, y] == BoardCellKind.Fire)
            ClearFireCellByWater(x, y);

        EnsureLiquidRoot();
        _liquidAmount[x, y] = (byte)(current + move);
        if (_waterUnderlayTints != null && tint.a > 0.0001f)
            _waterUnderlayTints[x, y] = tint;
        TryExtinguishBurningByWater(x, y);
        TryExtinguishBurningLeafBelowByWaterAbove(x, y);

        if (adoptVisual != null)
            AdoptFluidCellRenderer(FluidKind.Water, x, y, adoptVisual);
        else
            RefreshLiquidCellVisual(x, y);

        SyncLeafCombustibleFlag(x, y);

        FluidRuntime fluid = FluidRuntime.Find(this);
        if (fluid != null)
            fluid.EnqueueFluidCell(FluidKind.Water, x, y);

        QueueLavaWaterReactionScan();
        return move;
    }

    public void AddLiquid(int x, int y, byte amount, Color tint, SpriteRenderer adoptVisual = null)
    {
        if (!IsInside(x, y) || _liquidAmount == null || amount == 0)
            return;

        if (IsWaterCapableOccupiedCell(x, y) && GetFluidAmount(FluidKind.Lava, x, y) > 0)
            ClearFluidSilent(FluidKind.Lava, x, y);

        if (IsSulfurAlreadyDevouredCell(x, y))
            return;

        if (!CanReceiveLiquid(x, y) && GetLiquidAmount(x, y) < WaterRuntime.MinLiquid)
            return;

        if (!CanStackFluidAt(FluidKind.Water, x, y))
            return;

        if (_kinds[x, y] == BoardCellKind.Fire)
            ClearFireCellByWater(x, y);

        EnsureLiquidRoot();
        byte current = _liquidAmount[x, y];
        _liquidAmount[x, y] = (byte)Mathf.Min(WaterRuntime.MaxLiquid, current + amount);
        if (_waterUnderlayTints != null && tint.a > 0.0001f)
            _waterUnderlayTints[x, y] = tint;
        TryExtinguishBurningByWater(x, y);
        TryExtinguishBurningLeafBelowByWaterAbove(x, y);

        if (adoptVisual != null)
            AdoptFluidCellRenderer(FluidKind.Water, x, y, adoptVisual);
        else
            RefreshLiquidCellVisual(x, y);

        SyncLeafCombustibleFlag(x, y);

        FluidRuntime fluid = FluidRuntime.Find(this);
        if (fluid != null)
            fluid.EnqueueFluidCell(FluidKind.Water, x, y);
    }

    /// <summary>下落中的水方块经过格：熄灭路径上的空格火与着火树叶（尚未锁定为液体时）。</summary>
    public void ExtinguishBurningAlongFallingWaterPiece(PieceShape shape, int originX, int originY)
    {
        if (shape == null || _kinds == null || boardBorder == null)
            return;
        if (!string.Equals(shape.effectId, PieceShape.EffectWater, System.StringComparison.Ordinal))
            return;

        shape.EnsureCells();
        int w = boardBorder.Width;
        int h = boardBorder.Height;

        for (int lx = 0; lx < PieceShape.Size; lx++)
        {
            for (int ly = 0; ly < PieceShape.Size; ly++)
            {
                if (!shape.GetCell(lx, ly))
                    continue;

                int bx = originX + lx;
                int by = originY + ly;
                if (bx < 0 || bx >= w || by < 0 || by >= h)
                    continue;

                TouchFallingWaterExtinguishAt(bx, by);
                if (by > 0)
                    TouchFallingWaterExtinguishAt(bx, by - 1);
                if (by + 1 < h)
                    TouchFallingWaterExtinguishAt(bx, by + 1);
            }
        }
    }

    private void TouchFallingWaterExtinguishAt(int x, int y)
    {
        if (!IsInside(x, y))
            return;

        if (_kinds[x, y] == BoardCellKind.Fire)
        {
            ClearFireCellByWater(x, y);
            return;
        }

        if (!IsBurning(x, y))
            return;

        Extinguish(x, y);
        if (_combustible != null && IsLeafCell(x, y))
            _combustible[x, y] = false;
    }

    /// <summary>鏄惁鏈変换鎰忛攣瀹氬唴瀹癸紙鍚伀鐒帮級銆?/summary>
    public bool IsOccupied(int x, int y) =>
        IsInside(x, y) && _kinds != null && _kinds[x, y] != BoardCellKind.Empty;

    /// <summary>是否计入消行（火焰不计；固体计；本格停稳且近似满格的水/熔岩计）。</summary>
    public bool CountsForLineClear(int x, int y)
    {
        if (!IsInside(x, y) || _kinds == null)
            return false;
        if (_kinds[x, y] == BoardCellKind.Fire)
            return false;
        if (_kinds[x, y] != BoardCellKind.Empty)
            return true;

        return IsSettledFullFluidForLineClear(FluidKind.Water, x, y)
            || IsSettledFullFluidForLineClear(FluidKind.Lava, x, y);
    }

    /// <summary>液体已停流且液量近似满格（≥ FullLineClearMin）时可消行。</summary>
    public bool IsSettledFullLiquidForLineClear(int x, int y) =>
        IsSettledFullFluidForLineClear(FluidKind.Water, x, y);

    /// <summary>璇ユ牸鏄惁鏍囪涓哄疄浣撴柟鍧楋紙鐢ㄤ簬椤堕儴闇插嚭绛夊垽瀹氾級銆?/summary>
    public bool IsSolidEntity(int x, int y) =>
        IsInside(x, y) &&
        _kinds != null &&
        _kinds[x, y] != BoardCellKind.Empty &&
        _kinds[x, y] != BoardCellKind.Fire &&
        _solidEntity != null &&
        _solidEntity[x, y];

    /// <summary>固体碰撞规则：玻璃不挡固体下落占位；固体挡碰撞。</summary>
    public bool BlocksCollision(int x, int y)
    {
        if (!IsInside(x, y) || _kinds == null)
            return false;

        bool effectsOn = MoreSettingsStore.PieceSpecialEffects;

        // 玻璃：有效果时可穿过（由碎裂效果处理）；关闭特殊效果时按实心挡，避免被直接覆盖
        if (IsGlass(x, y))
            return !effectsOn;

        // 池流体：仅空格/火格/旧版水标签可穿过。含水固体（铁砧、脚手架等）格内有水仍挡碰撞。
        bool holdsWaterAsSolid = IsWaterCapableOccupiedCell(x, y);
        if (!holdsWaterAsSolid && HasFluidAt(x, y))
            return !effectsOn;

        if (!holdsWaterAsSolid && IsWater(x, y))
            return !effectsOn;

        if (IsLeafCell(x, y))
            return false;

        // 未吞噬硫格：有效果时可落入/吞噬；关闭特殊效果时按实心挡
        if (IsDevourableSulfurLandingCell(x, y))
            return !effectsOn;

        // 吞噬态硫方怪（含已吞玻璃）始终挡碰撞，不依赖 _kinds 是否为 Solid/Glass
        if (IsSulfurMonsterCell(x, y))
            return true;

        return _kinds[x, y] == BoardCellKind.Solid;
    }

    /// <summary>绑定水效果配置（含水方块底层动画用）。</summary>
    public void BindWaterEffect(WaterSpecialEffect effect)
    {
        if (effect != null)
            _waterEffect = effect;
    }

    public void BindLavaEffect(LavaSpecialEffect effect)
    {
        if (effect != null)
            _lavaEffect = effect;
    }

    public void BindNetherrackEffect(NetherrackSpecialEffect effect)
    {
        if (effect != null)
            _netherrackEffect = effect;
    }

    public LavaSpecialEffect GetLavaEffect() => _lavaEffect;

    public WaterSpecialEffect GetWaterEffect() => _waterEffect;

    public Transform GetFluidCellsRoot(FluidKind kind)
    {
        if (kind == FluidKind.Water)
        {
            EnsureLiquidRoot();
            return _liquidRoot;
        }

        EnsureLavaRoot();
        return _lavaRoot;
    }

    public void QueueLavaWaterReactionScan()
    {
        LavaWaterReactionRuntime.GetOrCreate(this)?.QueueScan();
    }

    /// <summary>
    /// 熔岩-水接触反应（可多轮直到稳定）。
    /// </summary>
    public bool ProcessLavaWaterReactions(LavaSpecialEffect effect)
    {
        if (effect == null)
            effect = _lavaEffect;

        if (effect == null || !_initialized || boardBorder == null)
            return false;

        bool any = false;
        for (int pass = 0; pass < 64; pass++)
        {
            if (!ProcessLavaWaterReactionsOnce(effect))
                break;

            any = true;
        }

        if (any)
            RefreshTopExposedVisuals();

        return any;
    }

    /// <summary>
    /// 雪天结冰：每列取最高的池满水（≥ FullLineClearMin），若正上方露空则清除并生成不可燃冰块。
    /// </summary>
    public bool ProcessSnowFreezeTopPoolWater(Sprite iceSprite)
    {
        if (iceSprite == null || !_initialized || boardBorder == null || _kinds == null)
            return false;

        int w = boardBorder.Width;
        int h = boardBorder.Height;
        bool changed = false;

        for (int x = 0; x < w; x++)
        {
            int topWaterY = -1;
            for (int y = h - 1; y >= 0; y--)
            {
                if (!IsPoolWaterCell(x, y, FluidConstants.FullLineClearMin))
                    continue;
                topWaterY = y;
                break;
            }

            if (topWaterY < 0)
                continue;

            if (!IsSkyOpenAbove(x, topWaterY))
                continue;

            PlaceReactionSolidSilent(x, topWaterY, iceSprite, PieceShape.EffectIce, obsidian: false);
            changed = true;
        }

        if (changed)
            RefreshTopExposedVisuals();

        return changed;
    }

    /// <summary>正上方露空：越界，或为空格且无任何流体。</summary>
    private bool IsSkyOpenAbove(int x, int y)
    {
        int aboveY = y + 1;
        if (!IsInside(x, aboveY))
            return true;

        if (_kinds == null || _kinds[x, aboveY] != BoardCellKind.Empty)
            return false;

        if (GetFluidAmount(FluidKind.Water, x, aboveY) >= FluidConstants.MinAmount)
            return false;

        return GetFluidAmount(FluidKind.Lava, x, aboveY) < FluidConstants.MinAmount;
    }

    /// <summary>定时扫描：同一格内水与熔岩共存时变为石头（任意液量）。</summary>
    public bool ProcessCoexistingFluidStoneScan(LavaSpecialEffect effect)
    {
        if (effect == null)
            effect = _lavaEffect;

        if (effect == null || effect.StoneSprite == null || !_initialized || boardBorder == null)
            return false;

        int w = boardBorder.Width;
        int h = boardBorder.Height;
        bool changed = false;

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                if (TryConvertCoexistingFluidToStone(x, y, effect.StoneSprite))
                    changed = true;
            }
        }

        if (changed)
            RefreshTopExposedVisuals();

        return changed;
    }

    /// <summary>
    /// 熔岩引火：清除熔岩池上/同格空格火；开启引火时毗邻可燃固体按概率着火。
    /// 清火不依赖「启用引火」，避免关引火后火仍留在岩浆上。
    /// </summary>
    public bool TickLavaFireSpawn(LavaSpecialEffect effect)
    {
        if (!_initialized || boardBorder == null)
            return false;

        bool changed = PurgeAirFireAboveLavaPool();

        if (effect == null)
            effect = _lavaEffect;

        if (effect == null || !effect.EnableLavaFire)
            return changed;

        FireProfile profile = effect.FireProfile;
        if (profile == null)
            return changed;

        if (TickLavaIgniteAdjacentCombustibles(effect, profile))
            changed = true;

        return changed;
    }

    /// <summary>清除熔岩池同格或正上方一格的空格火（熔岩不托火）。</summary>
    private bool PurgeAirFireAboveLavaPool()
    {
        if (!_initialized || _kinds == null || boardBorder == null)
            return false;

        int w = boardBorder.Width;
        int h = boardBorder.Height;
        bool changed = false;

        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++)
            {
                if (_kinds[x, y] != BoardCellKind.Fire)
                    continue;

                // 同格：火在岩浆中 → 灭火保留熔岩
                if (HasLavaForSpecialEffect(x, y))
                {
                    ClearFireCellPreservingPoolLava(x, y);
                    changed = true;
                    continue;
                }

                int belowY = y - 1;
                if (!IsInside(x, belowY) || !HasLavaForSpecialEffect(x, belowY))
                    continue;

                ClearCellContentSilent(x, y);
                changed = true;
            }
        }

        return changed;
    }

    /// <summary>熔岩毗邻的可燃固体按概率直接着火（不依赖空格火传播）。</summary>
    private bool TickLavaIgniteAdjacentCombustibles(LavaSpecialEffect effect, FireProfile profile)
    {
        if (profile == null || !_initialized || boardBorder == null)
            return false;

        float chance = Mathf.Clamp01(profile.SpreadChancePerCell);
        if (chance <= 0f && effect != null)
            chance = effect.LavaFireSpawnChance;
        if (chance <= 0f)
            return false;

        int w = boardBorder.Width;
        int h = boardBorder.Height;
        bool changed = false;

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                if (!HasLavaForSpecialEffect(x, y))
                    continue;

                for (int i = 0; i < LavaFireAdjacentOffsets.Length; i++)
                {
                    int tx = x + LavaFireAdjacentOffsets[i].x;
                    int ty = y + LavaFireAdjacentOffsets[i].y;
                    if (!IsCombustible(tx, ty) || IsBurning(tx, ty))
                        continue;
                    if (Random.value > chance)
                        continue;

                    if (IgniteCombustible(tx, ty, profile))
                        changed = true;
                }
            }
        }

        return changed;
    }

    private static readonly Vector2Int[] LavaFireAdjacentOffsets =
    {
        new Vector2Int(-1, 0),
        new Vector2Int(1, 0),
        new Vector2Int(0, -1),
        new Vector2Int(0, 1),
        new Vector2Int(-1, -1),
        new Vector2Int(1, -1),
        new Vector2Int(-1, 1),
        new Vector2Int(1, 1),
    };

    private bool ProcessLavaWaterReactionsOnce(LavaSpecialEffect effect)
    {
        int w = boardBorder.Width;
        int h = boardBorder.Height;
        bool changed = false;
        Sprite obsidianSprite = effect.ResolveObsidianSprite();

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                if (!IsPoolLavaCell(x, y, FluidConstants.FullLineClearMin))
                    continue;

                if (!HasPoolWaterContactForFullLava(x, y, FluidConstants.LavaWaterReactionMinAmount))
                    continue;

                if (obsidianSprite == null)
                    continue;

                if (TryConvertFullLavaToObsidian(x, y, obsidianSprite, FluidConstants.LavaWaterReactionMinAmount))
                    changed = true;
            }
        }

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                byte lavaAmount = GetFluidAmount(FluidKind.Lava, x, y);
                if (!IsPoolFluidCell(x, y, FluidKind.Water, FluidConstants.LavaWaterReactionMinAmount) ||
                    !IsPoolFluidCell(x, y, FluidKind.Lava, FluidConstants.LavaWaterReactionMinAmount) ||
                    lavaAmount >= FluidConstants.FullLineClearMin)
                    continue;

                if (effect.StoneSprite == null)
                    continue;

                if (TryConvertCoexistingFluidToStone(x, y, effect.StoneSprite))
                    changed = true;
            }
        }

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                if (!IsPoolLavaCell(x, y, FluidConstants.LavaWaterReactionMinAmount))
                    continue;

                int aboveY = y + 1;
                if (aboveY >= h || !IsPoolWaterCell(x, aboveY, FluidConstants.FullLineClearMin))
                    continue;

                if (effect.StoneSprite == null)
                    continue;

                if (TryConvertLavaToStoneFromWaterAbove(x, y, aboveY, effect.StoneSprite))
                    changed = true;
            }
        }

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                byte lava = GetFluidAmount(FluidKind.Lava, x, y);
                if (!IsPoolLavaCell(x, y, FluidConstants.LavaWaterReactionMinAmount) ||
                    lava >= FluidConstants.FullLineClearMin)
                    continue;

                if (!HasPoolWaterSideOrAbove(x, y, FluidConstants.LavaWaterReactionMinAmount))
                    continue;

                if (effect.CobblestoneSprite == null)
                    continue;

                if (TryConvertPoolLavaToReactionSolid(
                        x,
                        y,
                        effect.CobblestoneSprite,
                        PieceShape.EffectLavaWaterCobble,
                        obsidian: false))
                    changed = true;
            }
        }

        return changed;
    }

    /// <summary>满熔岩反应：同格、左、右、上、下方的水源/水流。</summary>
    private bool HasPoolWaterContactForFullLava(int x, int y, byte minAmount)
    {
        if (IsPoolWaterCell(x, y, minAmount))
            return true;

        if (HasPoolWaterSideOrAbove(x, y, minAmount))
            return true;

        return IsPoolWaterCell(x, y - 1, minAmount);
    }

    private bool IsPoolFluidCell(int x, int y, FluidKind kind, byte minAmount)
    {
        if (!IsInside(x, y) || _kinds == null)
            return false;

        if (_kinds[x, y] != BoardCellKind.Empty && _kinds[x, y] != BoardCellKind.Fire)
            return false;

        return GetFluidAmount(kind, x, y) >= minAmount;
    }

    private bool IsPoolWaterCell(int x, int y, byte minAmount) =>
        IsPoolFluidCell(x, y, FluidKind.Water, minAmount);

    private bool IsPoolLavaCell(int x, int y, byte minAmount) =>
        IsPoolFluidCell(x, y, FluidKind.Lava, minAmount);

    private bool HasLavaForSpecialEffect(int x, int y) =>
        GetFluidAmount(FluidKind.Lava, x, y) >= FluidConstants.LavaWaterReactionMinAmount;

    /// <summary>该格含流体时不允许在同格生成火焰方块。</summary>
    private bool CellHasFluidBlockingFireBlock(int x, int y)
    {
        if (!IsInside(x, y))
            return false;

        if (GetFluidAmount(FluidKind.Water, x, y) >= FluidConstants.MinAmount)
            return true;

        return GetFluidAmount(FluidKind.Lava, x, y) >= FluidConstants.MinAmount;
    }

    /// <summary>火焰方块下方须为完整方块（<see cref="CountsForLineClear"/>）；玻璃、空、火格、熔岩池不算。</summary>
    private bool HasFireSupportBelow(int x, int belowY)
    {
        if (!IsInside(x, belowY) || _kinds == null)
            return false;

        if (IsGlass(x, belowY) || _kinds[x, belowY] == BoardCellKind.Glass)
            return false;

        if (_kinds[x, belowY] == BoardCellKind.Empty || _kinds[x, belowY] == BoardCellKind.Fire)
            return false;

        // 熔岩池不托火（与 CanPlaceFireOnLavaSurface 一致）
        if (HasLavaForSpecialEffect(x, belowY))
            return false;

        return CountsForLineClear(x, belowY);
    }

    /// <summary>该格可承载空格火：下方须为固体/地狱岩/可燃块，不能在熔岩池正上方。</summary>
    private bool CanPlaceFireOnLavaSurface(int x, int y)
    {
        if (!IsInside(x, y) || _kinds == null)
            return false;

        if (_kinds[x, y] != BoardCellKind.Empty && _kinds[x, y] != BoardCellKind.Fire)
            return false;

        if (CellHasFluidBlockingFireBlock(x, y))
            return false;

        if (HasLavaForSpecialEffect(x, y))
            return false;

        int belowY = y - 1;
        if (IsInside(x, belowY) && HasLavaForSpecialEffect(x, belowY))
            return false;

        if (SupportsPersistentFireBelow(x, belowY))
            return true;

        return HasFireSupportBelow(x, belowY);
    }

    private bool HasPoolWaterSideOrAbove(int x, int y, byte minAmount)
    {
        if (IsPoolWaterCell(x - 1, y, minAmount))
            return true;
        if (IsPoolWaterCell(x + 1, y, minAmount))
            return true;
        if (IsPoolWaterCell(x, y + 1, minAmount))
            return true;

        return false;
    }

    /// <summary>正上方为满水时，在熔岩格生成石头并清除上方的水。</summary>
    private bool TryConvertLavaToStoneFromWaterAbove(int lavaX, int lavaY, int waterY, Sprite sprite)
    {
        if (sprite == null ||
            !IsPoolLavaCell(lavaX, lavaY, FluidConstants.LavaWaterReactionMinAmount) ||
            !IsPoolWaterCell(lavaX, waterY, FluidConstants.FullLineClearMin))
            return false;

        ClearFluidSilent(FluidKind.Water, lavaX, waterY);
        PlaceReactionSolidSilent(lavaX, lavaY, sprite, PieceShape.EffectLavaWaterStone, obsidian: false);
        return true;
    }

    /// <summary>同一格内水与熔岩共存时变为石头。</summary>
    private bool TryConvertCoexistingFluidToStone(int x, int y, Sprite sprite)
    {
        if (sprite == null ||
            !IsPoolFluidCell(x, y, FluidKind.Water, FluidConstants.LavaWaterReactionMinAmount) ||
            !IsPoolFluidCell(x, y, FluidKind.Lava, FluidConstants.LavaWaterReactionMinAmount))
            return false;

        PlaceReactionSolidSilent(x, y, sprite, PieceShape.EffectLavaWaterStone, obsidian: false);
        return true;
    }

    private bool TryConvertPoolLavaToReactionSolid(int x, int y, Sprite sprite, string effectId, bool obsidian)
    {
        if (!IsPoolLavaCell(x, y, FluidConstants.LavaWaterReactionMinAmount))
            return false;

        PlaceReactionSolidSilent(x, y, sprite, effectId, obsidian);
        return true;
    }

    private bool TryConvertFullLavaToObsidian(int x, int y, Sprite sprite, byte minWaterAmount)
    {
        if (sprite == null ||
            !IsPoolLavaCell(x, y, FluidConstants.FullLineClearMin) ||
            !HasPoolWaterContactForFullLava(x, y, minWaterAmount))
            return false;

        if (!TryConvertPoolLavaToReactionSolid(x, y, sprite, PieceShape.EffectObsidian, obsidian: true))
            return false;

        ConsumeFullLavaObsidianWaterContact(x, y, minWaterAmount);
        AchievementSystem.Instance?.NotifyLavaWaterObsidianCreated();
        return true;
    }

    /// <summary>黑曜石生成后清除触发接触的水（同格已在 PlaceReactionSolidSilent 中清除）。</summary>
    private void ConsumeFullLavaObsidianWaterContact(int x, int y, byte minAmount)
    {
        int belowY = y - 1;
        if (IsInside(x, belowY) && IsPoolWaterCell(x, belowY, minAmount))
            ClearFluidSilent(FluidKind.Water, x, belowY);

        if (IsPoolWaterCell(x, y + 1, minAmount))
            ClearFluidSilent(FluidKind.Water, x, y + 1);

        if (IsPoolWaterCell(x - 1, y, minAmount))
            ClearFluidSilent(FluidKind.Water, x - 1, y);

        if (IsPoolWaterCell(x + 1, y, minAmount))
            ClearFluidSilent(FluidKind.Water, x + 1, y);
    }

    /// <summary>将流体格转为不可燃实体方块（不触发 BoardChanged）。</summary>
    private void PlaceReactionSolidSilent(int x, int y, Sprite sprite, string effectId, bool obsidian)
    {
        if (!IsInside(x, y) || sprite == null || _kinds == null)
            return;

        if (!_initialized)
            Initialize();

        EnsureLockedRoot();
        ClearFluidSilent(FluidKind.Water, x, y);
        ClearFluidSilent(FluidKind.Lava, x, y);

        _kinds[x, y] = BoardCellKind.Solid;
        if (_solidEntity != null)
            _solidEntity[x, y] = true;
        if (_combustible != null)
            _combustible[x, y] = false;
        if (_containsWater != null)
            _containsWater[x, y] = false;
        if (_obsidian != null)
            _obsidian[x, y] = obsidian;
        if (_portalFill != null)
            _portalFill[x, y] = false;
        if (_animatedFill != null)
            _animatedFill[x, y] = false;
        if (_burning != null)
            _burning[x, y] = false;
        if (_burnRemain != null)
            _burnRemain[x, y] = 0f;
        if (_fireLifeRemain != null)
            _fireLifeRemain[x, y] = 0f;
        if (_effectIds != null)
            _effectIds[x, y] = effectId ?? string.Empty;
        if (_sourceLibraryNames != null)
            _sourceLibraryNames[x, y] = string.Empty;
        if (_sourceLibraryTags != null)
            _sourceLibraryTags[x, y] = string.Empty;
        if (_baseSprites != null)
            _baseSprites[x, y] = sprite;
        if (_topExposedSprites != null)
            _topExposedSprites[x, y] = null;

        SetLockedVisual(x, y, sprite);
        WakeAdjacentFluidAfterReaction(x, y);
    }

    /// <summary>反应固体生成后：刷新并重新唤醒相邻流体格，避免模拟误判为已稳定。</summary>
    private void WakeAdjacentFluidAfterReaction(int x, int y)
    {
        FluidRuntime fluid = FluidRuntime.Find(this);
        if (fluid == null)
            return;

        int[] dx = { -1, 1, 0, 0 };
        int[] dy = { 0, 0, -1, 1 };
        for (int i = 0; i < dx.Length; i++)
        {
            int nx = x + dx[i];
            int ny = y + dy[i];
            if (!IsInside(nx, ny))
                continue;

            if (GetFluidAmount(FluidKind.Water, nx, ny) >= FluidConstants.MinAmount)
            {
                RefreshLiquidCellVisual(nx, ny);
                fluid.EnqueueFluidCell(FluidKind.Water, nx, ny);
            }

            if (GetFluidAmount(FluidKind.Lava, nx, ny) >= FluidConstants.MinAmount)
            {
                RefreshFluidCellVisual(FluidKind.Lava, nx, ny);
                fluid.EnqueueFluidCell(FluidKind.Lava, nx, ny);
            }
        }
    }

    /// <summary>固体/占用格被清除后：唤醒正上方同列与四邻流体格。</summary>
    private void WakeFluidAfterSupportCleared(int x, int y)
    {
        FluidRuntime fluid = FluidRuntime.Find(this);
        if (fluid == null)
            return;

        fluid.EnqueueFluidColumnAbove(FluidKind.Water, x, y);
        fluid.EnqueueFluidColumnAbove(FluidKind.Lava, x, y);
        WakeAdjacentFluidAfterReaction(x, y);
    }

    /// <summary>固体/占用格被清除后：唤醒流体、沙子/脚手架下落扫描。</summary>
    private void WakeAfterSupportCleared(int x, int y)
    {
        WakeFluidAfterSupportCleared(x, y);

        // 批量清格（如 TNT）只唤醒流体；沙子/脚手架扫描延到 FinishBatchBoardEdit
        if (_silentClearBatchDepth > 0)
            return;

        SandRuntime.Find(this)?.ScanAndStartFalling();
        ScaffoldingRuntime.Find(this)?.ScanAndStartFalling();
    }

    /// <summary>棋盘批量编辑结束后：重新结算流体、下落与火焰状态。</summary>
    public void RefreshPhysicsAfterBoardChange()
    {
        FluidRuntime fluid = FluidRuntime.Find(this);
        fluid?.EnqueueUnsettledFluid(FluidKind.Water);
        fluid?.EnqueueUnsettledFluid(FluidKind.Lava);

        // 流动进行中由 FlushChangedVisuals 逐格刷新；停流后再重建池面，避免打断模拟
        // TNT 等批量编辑已入队 unsettled，可跳过整盘流体重建，交给后续模拟 tick
        if (!_skipIdleFluidFullVisualRefresh &&
            (fluid == null || !fluid.IsAnyFluidFlowing()))
        {
            RefreshAllFluidVisuals(FluidKind.Water);
            RefreshAllFluidVisuals(FluidKind.Lava);
        }

        SandRuntime.Find(this)?.ScanAndStartFalling();
        ScaffoldingRuntime.Find(this)?.ScanAndStartFalling();

        RefreshFireAfterBoardChange();
    }

    /// <summary>棋盘变更后：清除无效燃烧/火焰并刷新地狱岩自燃。</summary>
    public void RefreshFireAfterBoardChange()
    {
        FireProfile profile = ResolveActiveFireProfile();
        if (profile == null)
            return;

        EnsureFireRuntime(profile);
        ClearBurningOnAirCells();
        PurgeAirFireAboveLavaPool();
        TickFireLifeCountdowns(0f, profile);

        if (_netherrackEffect != null)
            RefreshNetherrackFires(_netherrackEffect);
    }

    /// <summary>含水：可存水格内留有液体；被吞噬态视为非含水。</summary>
    public bool IsWaterFilled(int x, int y) =>
        IsInside(x, y) &&
        !IsSulfurAlreadyDevouredCell(x, y) &&
        GetLiquidAmount(x, y) >= WaterRuntime.MinLiquid &&
        (IsLeafCell(x, y) || IsWaterCapableSolidCell(x, y));

    /// <summary>树叶 / 樱花树叶格（硫吞噬态不算树叶）。</summary>
    public bool IsLeafCell(int x, int y) =>
        IsInside(x, y) &&
        _effectIds != null &&
        PieceShape.IsLeafEffectTag(_effectIds[x, y]) &&
        !IsSulfurAlreadyDevouredCell(x, y);

    /// <summary>可积雪的普通树叶（不含樱花树叶）。</summary>
    public bool IsSnowCoverableLeafCell(int x, int y)
    {
        if (!IsInside(x, y) || IsSulfurAlreadyDevouredCell(x, y))
            return false;

        // 樱花树叶保持原贴图，不参与积雪换图
        if (HasEffectTag(x, y, PieceShape.EffectCherryLeaf))
            return false;

        if (!HasEffectTag(x, y, PieceShape.EffectLeaf))
            return false;

        // 兼容旧数据：曾误标为「树叶」的樱花库树叶
        string libName = GetSourceLibraryName(x, y);
        if (string.Equals(libName, "cherry_wood", System.StringComparison.OrdinalIgnoreCase))
            return false;

        return true;
    }

    /// <summary>水格：液量达标或旧版「水」标签占用格。</summary>
    public bool IsWater(int x, int y)
    {
        if (!IsInside(x, y) || _kinds == null)
            return false;

        if (GetLiquidAmount(x, y) >= WaterRuntime.MinLiquid)
            return true;

        return _kinds[x, y] != BoardCellKind.Empty &&
               _kinds[x, y] != BoardCellKind.Fire &&
               HasEffectTag(x, y, PieceShape.EffectWater);
    }

    /// <summary>格内是否有可见液体（水/岩浆）。</summary>
    public bool HasFluidAt(int x, int y)
    {
        if (!IsInside(x, y))
            return false;

        return GetFluidAmount(FluidKind.Water, x, y) >= FluidConstants.MinAmount ||
               GetFluidAmount(FluidKind.Lava, x, y) >= FluidConstants.MinAmount;
    }

    /// <summary>棋盘上是否存在空格/火格内的池流体（水 or 熔岩 ≥ MinAmount）。</summary>
    public bool HasPoolFluidOnBoard()
    {
        if (!_initialized || boardBorder == null || _kinds == null)
            return false;

        int w = boardBorder.Width;
        int h = boardBorder.Height;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                if (_kinds[x, y] != BoardCellKind.Empty && _kinds[x, y] != BoardCellKind.Fire)
                    continue;

                if (GetFluidAmount(FluidKind.Water, x, y) >= FluidConstants.MinAmount ||
                    GetFluidAmount(FluidKind.Lava, x, y) >= FluidConstants.MinAmount)
                    return true;
            }
        }

        return false;
    }

    /// <summary>空格/火格内是否有池流体（消行压缩时须随列下落）。</summary>
    private bool HasPoolFluidCell(int x, int y)
    {
        if (!IsInside(x, y) || _kinds == null)
            return false;

        if (_kinds[x, y] != BoardCellKind.Empty && _kinds[x, y] != BoardCellKind.Fire)
            return false;

        return GetFluidAmount(FluidKind.Water, x, y) >= FluidConstants.MinAmount
            || GetFluidAmount(FluidKind.Lava, x, y) >= FluidConstants.MinAmount;
    }

    /// <summary>1×1 实体 AABB 是否与流体格重叠（TNT 爆炸瞬间浸没判定）。</summary>
    public bool OverlapsFluid(float gridX, float gridY)
    {
        const float eps = 1e-4f;
        int x0 = Mathf.FloorToInt(gridX + eps);
        int x1 = Mathf.FloorToInt(gridX + 1f - eps);
        int y0 = Mathf.FloorToInt(gridY + eps);
        int y1 = Mathf.FloorToInt(gridY + 1f - eps);

        for (int x = x0; x <= x1; x++)
        {
            for (int y = y0; y <= y1; y++)
            {
                if (HasFluidAt(x, y))
                    return true;
            }
        }

        return false;
    }

    /// <summary>1×1 实体 AABB 是否与水重叠（水中 TNT 不破坏/不连锁；岩浆中可连锁）。</summary>
    public bool OverlapsWater(float gridX, float gridY)
    {
        const float eps = 1e-4f;
        int x0 = Mathf.FloorToInt(gridX + eps);
        int x1 = Mathf.FloorToInt(gridX + 1f - eps);
        int y0 = Mathf.FloorToInt(gridY + eps);
        int y1 = Mathf.FloorToInt(gridY + 1f - eps);

        for (int x = x0; x <= x1; x++)
        {
            for (int y = y0; y <= y1; y++)
            {
                if (!IsInside(x, y))
                    continue;
                if (GetFluidAmount(FluidKind.Water, x, y) >= FluidConstants.MinAmount)
                    return true;
            }
        }

        return false;
    }

    /// <summary>玻璃格：类型为 Glass 或效果标签为 glass；被吞噬态不算玻璃（无易碎）。</summary>
    public bool IsGlass(int x, int y)
    {
        if (!IsInside(x, y) || _kinds == null)
            return false;
        if (IsSulfurMonsterCell(x, y))
            return false;
        if (IsSulfurAlreadyDevouredCell(x, y))
            return false;

        return _kinds[x, y] == BoardCellKind.Glass ||
               HasEffectTag(x, y, PieceShape.EffectGlass);
    }

    /// <summary>不参与玻璃碎裂：处于被吞噬态的方块。</summary>
    public bool IsProtectedFromGlassBreak(int x, int y)
    {
        if (!IsInside(x, y))
            return false;
        return IsSulfurAlreadyDevouredCell(x, y);
    }

    /// <summary>硫方怪即将在本格锁定时吞噬该格（同格或整 piece 下移覆盖；玻璃仅碎不吞）。</summary>
    public bool IsSulfurDevourTargetAtLock(PieceShape shape, int originX, int originY, int x, int y)
    {
        if (shape == null || !PieceShape.IsSulfurMonsterEffect(shape.effectId) || !IsInside(x, y))
            return false;

        shape.EnsureCells();
        for (int lx = 0; lx < PieceShape.Size; lx++)
        {
            for (int ly = 0; ly < PieceShape.Size; ly++)
            {
                if (!shape.GetCell(lx, ly))
                    continue;

                int bx = originX + lx;
                int cellY = originY + ly;
                if (bx == x && cellY == y && CanSulfurDevourTargetCell(x, y))
                    return true;
            }
        }

        int drop = ResolveSulfurWholePieceDevourDrop(shape, originX, originY);
        if (drop <= 0)
            return false;

        for (int lx = 0; lx < PieceShape.Size; lx++)
        {
            for (int ly = 0; ly < PieceShape.Size; ly++)
            {
                if (!shape.GetCell(lx, ly))
                    continue;

                int bx = originX + lx;
                int lockY = originY + ly - drop;
                if (bx == x && lockY == y && CanSulfurDevourTargetCell(x, y))
                    return true;
            }
        }

        return false;
    }

    /// <summary>硫块碎玻璃前：将被吞噬格的 release 数据写入落点坐标，以便碎裂后 Lock/消行仍可还原。</summary>
    public void CaptureSulfurDevouredReleaseBeforeGlassBreak(
        PieceShape shape,
        int originX,
        int originY,
        int x,
        int y)
    {
        if (!IsSulfurDevourTargetAtLock(shape, originX, originY, x, y))
            return;
        if (!ShouldCaptureSulfurDevouredReleaseAt(x, y))
            return;

        Sprite capturedSprite = CaptureDevouredCellDisplaySprite(x, y);
        CaptureSulfurDevouredReleaseData(x, y, x, y, capturedSprite, allowWithoutSprite: true);
    }

    public bool IsFire(int x, int y) =>
        IsInside(x, y) && _kinds != null && _kinds[x, y] == BoardCellKind.Fire;

    public bool IsPortalFill(int x, int y) =>
        IsInside(x, y) && _portalFill != null && _portalFill[x, y];

    /// <summary>鐖嗙偢绛夋墦纰庝紶閫侀棬鍚庯細渚涢粦鏇滅煶鏁堟灉鎾斁娑堝け闊虫晥锛堜竴娆℃€э級銆?/summary>
    public bool ConsumePortalBreakSfxPending()
    {
        if (!_portalBreakSfxPending)
            return false;
        _portalBreakSfxPending = false;
        return true;
    }

    /// <summary>
    /// 鐖嗙偢鍛戒腑浼犻€侀棬鏍硷細鎵撶璇ヨ繛閫氫紶閫侀棬鏁寸墖锛堝悓闂ㄥ叏纰庯級锛屽苟鎶戝埗閲嶅～锛涗笉娉㈠強鑼冨洿澶栧叾瀹冮棬銆?    /// </summary>
    public void BreakPortalRegionContaining(int x, int y)
    {
        if (!IsPortalFill(x, y) || boardBorder == null || _portalFill == null)
            return;

        int w = boardBorder.Width;
        int h = boardBorder.Height;
        var visited = new bool[w, h];
        var queue = new Queue<Vector2Int>();
        var cells = new List<Vector2Int>();
        queue.Enqueue(new Vector2Int(x, y));
        visited[x, y] = true;
        int minX = x, maxX = x, minY = y, maxY = y;

        while (queue.Count > 0)
        {
            Vector2Int p = queue.Dequeue();
            cells.Add(p);
            if (p.x < minX) minX = p.x;
            if (p.x > maxX) maxX = p.x;
            if (p.y < minY) minY = p.y;
            if (p.y > maxY) maxY = p.y;

            void Step(int nx, int ny)
            {
                if (nx < 0 || nx >= w || ny < 0 || ny >= h)
                    return;
                if (!_portalFill[nx, ny] || visited[nx, ny])
                    return;
                visited[nx, ny] = true;
                queue.Enqueue(new Vector2Int(nx, ny));
            }

            Step(p.x + 1, p.y);
            Step(p.x - 1, p.y);
            Step(p.x, p.y + 1);
            Step(p.x, p.y - 1);
        }

        AddSuppressedPortalRect(new PortalRect(minX, maxX, minY, maxY));
        _portalBreakSfxPending = true;

        bool prev = _clearingAllPortalFills;
        _clearingAllPortalFills = true;
        try
        {
            for (int i = 0; i < cells.Count; i++)
                ClearCellContentSilent(cells[i].x, cells[i].y);
        }
        finally
        {
            _clearingAllPortalFills = prev;
        }
    }

    private void AddSuppressedPortalRect(PortalRect rect)
    {
        for (int i = 0; i < _suppressedPortalRects.Count; i++)
        {
            if (_suppressedPortalRects[i].Equals(rect))
                return;
        }

        _suppressedPortalRects.Add(rect);
    }

    private bool IsPortalEnclosureSuppressed(int minX, int maxX, int minY, int maxY)
    {
        for (int i = 0; i < _suppressedPortalRects.Count; i++)
        {
            PortalRect s = _suppressedPortalRects[i];
            // 重叠即视为同一被炸区域，避免 AABB 略变后错误重填
            if (minX <= s.MaxX && maxX >= s.MinX &&
                minY <= s.MaxY && maxY >= s.MinY)
                return true;
        }

        return false;
    }

    /// <summary>妗嗗凡涓嶆垚绔嬶紙涓庢姂鍒跺尯鏃犻噸鍙狅級鏃惰В闄ゆ姂鍒讹紝渚夸簬浠ュ悗閲嶅缓銆?/summary>
    private void PruneSuppressedPortalRects(HashSet<PortalRect> stillValid)
    {
        for (int i = _suppressedPortalRects.Count - 1; i >= 0; i--)
        {
            PortalRect s = _suppressedPortalRects[i];
            bool stillThere = false;
            if (stillValid != null)
            {
                foreach (PortalRect v in stillValid)
                {
                    if (v.MinX <= s.MaxX && v.MaxX >= s.MinX &&
                        v.MinY <= s.MaxY && v.MaxY >= s.MinY)
                    {
                        stillThere = true;
                        break;
                    }
                }
            }

            if (!stillThere)
                _suppressedPortalRects.RemoveAt(i);
        }
    }

    public void ClearSuppressedPortalRects() => _suppressedPortalRects.Clear();

    public string GetSourceLibraryName(int x, int y) =>
        IsInside(x, y) && _sourceLibraryNames != null
            ? (_sourceLibraryNames[x, y] ?? string.Empty)
            : string.Empty;

    public string GetSourceLibraryTag(int x, int y) =>
        IsInside(x, y) && _sourceLibraryTags != null
            ? (_sourceLibraryTags[x, y] ?? string.Empty)
            : string.Empty;

    /// <summary>统计棋盘上指定标签方块的不同底图贴图数量。</summary>
    public int CountDistinctBaseSpritesWithTag(string libraryTag)
    {
        if (string.IsNullOrWhiteSpace(libraryTag) || !_initialized || boardBorder == null)
            return 0;

        string tag = libraryTag.Trim();
        int w = boardBorder.Width;
        int h = boardBorder.Height;
        var seen = new HashSet<int>();

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                if (!IsOccupied(x, y) || IsFire(x, y))
                    continue;

                if (!string.Equals(GetSourceLibraryTag(x, y), tag, System.StringComparison.OrdinalIgnoreCase))
                    continue;

                if (_baseSprites == null)
                    continue;

                Sprite sprite = _baseSprites[x, y];
                if (sprite == null)
                    continue;

                seen.Add(sprite.GetInstanceID());
            }
        }

        return seen.Count;
    }

    /// <summary>缁熻妫嬬洏涓婃寚瀹氭爣绛剧殑涓嶅悓鏉ユ簮褰㈢姸搴撴暟閲忥紙鎸夊簱鍚嶇О鍖哄垎锛夈€?/summary>
    public int CountDistinctSourceLibrariesWithTag(string libraryTag)
    {
        if (string.IsNullOrWhiteSpace(libraryTag) || !_initialized || boardBorder == null)
            return 0;

        string tag = libraryTag.Trim();
        int w = boardBorder.Width;
        int h = boardBorder.Height;
        var seen = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                if (!IsOccupied(x, y) || IsFire(x, y))
                    continue;

                if (!string.Equals(GetSourceLibraryTag(x, y), tag, System.StringComparison.OrdinalIgnoreCase))
                    continue;

                string libName = GetSourceLibraryName(x, y);
                if (string.IsNullOrWhiteSpace(libName))
                    continue;

                seen.Add(libName.Trim());
            }
        }

        return seen.Count;
    }

    /// <summary>鐖嗙偢鍏嶇柅锛氭潵婧愬舰鐘跺簱鍚嶆垨 EffectId 鍛戒腑鍒楄〃涓换涓€搴撱€?/summary>
    public bool IsImmuneToExplosion(int x, int y, PieceShapeLibrary[] libraries)
    {
        if (libraries == null || libraries.Length == 0 || !IsInside(x, y))
            return false;

        string libName = GetSourceLibraryName(x, y);
        string effectId = GetEffectId(x, y);

        for (int i = 0; i < libraries.Length; i++)
        {
            PieceShapeLibrary lib = libraries[i];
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

    /// <summary>閿佸畾涓洪粦鏇滅煶澧欐牸锛堢敤浜庡洿鎴愮┖娲炲垽瀹氾級銆?/summary>
    public bool IsObsidian(int x, int y) =>
        IsInside(x, y) &&
        _kinds != null &&
        _kinds[x, y] != BoardCellKind.Empty &&
        _obsidian != null &&
        _obsidian[x, y];

    /// <summary>閿佸畾鏍兼晥鏋滄爣绛撅紙褰㈢姸搴?EffectId锛屼緵 TNT 绛夋娴嬶級銆?/summary>
    public string GetEffectId(int x, int y) =>
        IsInside(x, y) && _effectIds != null ? (_effectIds[x, y] ?? string.Empty) : string.Empty;

    public bool HasEffectTag(int x, int y, string tag)
    {
        if (string.IsNullOrEmpty(tag) || !IsInside(x, y))
            return false;

        if (string.Equals(tag, PieceShape.EffectWaterFilled, System.StringComparison.OrdinalIgnoreCase))
            return IsWaterFilled(x, y);

        return string.Equals(GetEffectId(x, y), tag, System.StringComparison.OrdinalIgnoreCase);
    }

    public bool IsSlime(int x, int y) =>
        HasEffectTag(x, y, PieceShape.EffectSlime);

    public bool IsCactus(int x, int y) =>
        HasEffectTag(x, y, PieceShape.EffectCactus);

    public bool IsSpongeCell(int x, int y, string spongeTag = null)
    {
        if (!IsInside(x, y) || _kinds == null || _kinds[x, y] == BoardCellKind.Empty)
            return false;

        string tag = string.IsNullOrWhiteSpace(spongeTag)
            ? PieceShape.EffectSponge
            : spongeTag.Trim();
        return SpongeSpecialEffect.IsSpongeEffectId(GetEffectId(x, y), tag);
    }

    public bool IsWetSpongeCell(int x, int y, string spongeTag = null)
    {
        if (!IsInside(x, y))
            return false;

        string tag = string.IsNullOrWhiteSpace(spongeTag)
            ? PieceShape.EffectSponge
            : spongeTag.Trim();
        return SpongeSpecialEffect.IsWetSpongeEffectId(GetEffectId(x, y), tag);
    }

    /// <summary>
    /// 干海绵碰到水时：以该格为中心清除范围内水，并切换湿海绵贴图（每格独立）。
    /// </summary>
    public void TryProcessSpongeAbsorption(SpongeSpecialEffect effect)
    {
        if (effect == null || !_initialized || _kinds == null || boardBorder == null)
            return;
        if (!MoreSettingsStore.PieceSpecialEffects)
            return;

        string tag = effect.SpongeTag;
        if (string.IsNullOrEmpty(tag))
            return;

        int w = boardBorder.Width;
        int h = boardBorder.Height;
        int half = effect.ClearHalfExtent;
        var pending = new System.Collections.Generic.List<Vector2Int>(16);

        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++)
            {
                if (_kinds[x, y] == BoardCellKind.Empty || _kinds[x, y] == BoardCellKind.Fire)
                    continue;
                if (!SpongeSpecialEffect.IsSpongeEffectId(GetEffectId(x, y), tag))
                    continue;
                if (SpongeSpecialEffect.IsWetSpongeEffectId(GetEffectId(x, y), tag))
                    continue;
                if (!SpongeCellTouchesWater(x, y))
                    continue;

                pending.Add(new Vector2Int(x, y));
            }
        }

        if (pending.Count == 0)
            return;

        for (int i = 0; i < pending.Count; i++)
        {
            int sx = pending[i].x;
            int sy = pending[i].y;
            ClearWaterInSquare(sx, sy, half);
            ApplySpongeWet(sx, sy, tag, effect);
        }
    }

    private bool SpongeCellTouchesWater(int x, int y)
    {
        if (CellHasAbsorbableWater(x, y))
            return true;

        if (CellHasAbsorbableWater(x - 1, y) ||
            CellHasAbsorbableWater(x + 1, y) ||
            CellHasAbsorbableWater(x, y - 1) ||
            CellHasAbsorbableWater(x, y + 1))
            return true;

        return false;
    }

    private bool CellHasAbsorbableWater(int x, int y)
    {
        if (!IsInside(x, y))
            return false;

        if (GetFluidAmount(FluidKind.Water, x, y) >= FluidConstants.MinAmount)
            return true;

        // 旧版「水」标签占用格
        return _kinds != null &&
               _kinds[x, y] != BoardCellKind.Empty &&
               _kinds[x, y] != BoardCellKind.Fire &&
               HasEffectTag(x, y, PieceShape.EffectWater);
    }

    private void ClearWaterInSquare(int centerX, int centerY, int halfExtent)
    {
        for (int dy = -halfExtent; dy <= halfExtent; dy++)
        {
            for (int dx = -halfExtent; dx <= halfExtent; dx++)
            {
                int x = centerX + dx;
                int y = centerY + dy;
                if (!IsInside(x, y))
                    continue;

                if (GetFluidAmount(FluidKind.Water, x, y) > 0)
                    ClearFluidSilent(FluidKind.Water, x, y);

                // 旧版水标签固体格：静默清格，避免吸水过程中再次触发 BoardChanged
                if (_kinds != null &&
                    _kinds[x, y] != BoardCellKind.Empty &&
                    _kinds[x, y] != BoardCellKind.Fire &&
                    HasEffectTag(x, y, PieceShape.EffectWater))
                {
                    ClearCellContentSilent(x, y);
                }
            }
        }
    }

    private void ApplySpongeWet(int x, int y, string tag, SpongeSpecialEffect effect)
    {
        if (!IsInside(x, y) || effect == null)
            return;
        if (IsSulfurAlreadyDevouredCell(x, y))
            return;

        if (_effectIds != null)
            _effectIds[x, y] = SpongeSpecialEffect.MakeWetEffectId(tag);

        Sprite sprite = effect.WetSprite;
        if (sprite != null)
        {
            if (_baseSprites != null)
                _baseSprites[x, y] = sprite;

            SpriteRenderer sr = _renderers != null ? _renderers[x, y] : null;
            if (sr != null && sr.sprite != sprite)
            {
                sr.sprite = sprite;
                FitToCell(sr, boardBorder.CellSize);
            }
        }

        AchievementSystem.Instance?.NotifySpongeBecameWet();
    }

    /// <summary>
    /// 仙人掌格左右是否贴到占用格（固体碰撞；不含本形状自身格）。
    /// 仅检查非底部沙子位。
    /// </summary>
    public bool CactusTouchesLateralSolid(PieceShape shape, int originX, int originY)
    {
        if (shape == null || !CactusSpecialEffect.IsCactusShape(shape) || !_initialized || _kinds == null)
            return false;

        shape.EnsureCells();
        for (int lx = 0; lx < PieceShape.Size; lx++)
        {
            for (int ly = 0; ly < PieceShape.Size; ly++)
            {
                if (!shape.GetCell(lx, ly))
                    continue;

                int bx = originX + lx;
                int by = originY + ly;
                string cactusTag = string.IsNullOrEmpty(shape.effectId)
                    ? PieceShape.EffectCactus
                    : shape.effectId;
                if (HasCactusPrickNeighbor(bx - 1, by, ignoreCactus: true, cactusTag: cactusTag) ||
                    HasCactusPrickNeighbor(bx + 1, by, ignoreCactus: true, cactusTag: cactusTag))
                    return true;
            }
        }

        return false;
    }

    /// <summary>仙人掌左右「有方块」：非空且非火焰。可贴 ignoreCactus 忽略另一株仙人掌。</summary>
    private bool HasCactusPrickNeighbor(int x, int y, bool ignoreCactus = false, string cactusTag = null)
    {
        if (!IsInside(x, y) || _kinds == null)
            return false;
        if (_kinds[x, y] == BoardCellKind.Empty || _kinds[x, y] == BoardCellKind.Fire)
            return false;
        if (ignoreCactus && IsCactusCell(x, y, cactusTag))
            return false;
        return true;
    }

    private bool IsCactusCell(int x, int y, string cactusTag = null)
    {
        if (HasEffectTag(x, y, PieceShape.EffectCactus))
            return true;
        return !string.IsNullOrEmpty(cactusTag) &&
               HasEffectTag(x, y, cactusTag);
    }

    /// <summary>左右贴到非仙人掌方块则清除；贴到仙人掌时只清更早锁定的那一株。</summary>
    private bool ShouldClearCactusForLateralContact(int x, int y, string cactusTag)
    {
        return LateralCactusContactClears(x, y, x - 1, y, cactusTag) ||
               LateralCactusContactClears(x, y, x + 1, y, cactusTag);
    }

    private bool LateralCactusContactClears(int x, int y, int nx, int ny, string cactusTag)
    {
        if (!HasCactusPrickNeighbor(nx, ny))
            return false;
        if (!IsCactusCell(nx, ny, cactusTag))
            return true;

        return CellLockSerial(x, y) < CellLockSerial(nx, ny);
    }

    private int AllocateCellLockSerial()
    {
        EnsureCellLockSerial();
        if (_nextCellLockSerial == int.MaxValue)
            _nextCellLockSerial = 1;
        return _nextCellLockSerial++;
    }

    private void StampCellLockSerial(int x, int y, int serial)
    {
        EnsureCellLockSerial();
        if (_cellLockSerial != null && IsInside(x, y))
            _cellLockSerial[x, y] = serial;
    }

    private int CellLockSerial(int x, int y)
    {
        if (_cellLockSerial == null || !IsInside(x, y))
            return 0;
        return _cellLockSerial[x, y];
    }

    private void EnsureCellLockSerial()
    {
        if (boardBorder == null)
            return;

        int w = boardBorder.Width;
        int h = boardBorder.Height;
        if (_cellLockSerial != null &&
            _cellLockSerial.GetLength(0) == w &&
            _cellLockSerial.GetLength(1) == h)
            return;

        _cellLockSerial = new int[w, h];
    }

    private void BeginCellLockSerialRewrite(int w, int h)
    {
        EnsureCellLockSerial();
        _cellLockSerialRewrite = new int[w, h];
    }

    /// <summary>清除左右贴邻的场上仙人掌格。返回是否清过。</summary>
    public bool ClearCactusWithLateralNeighbors(string cactusTag = null)
    {
        if (!_initialized || boardBorder == null || _kinds == null || _effectIds == null)
            return false;

        string tag = string.IsNullOrEmpty(cactusTag) ? PieceShape.EffectCactus : cactusTag;
        int w = boardBorder.Width;
        int h = boardBorder.Height;
        var toClear = new System.Collections.Generic.List<Vector2Int>(16);

        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++)
            {
                if (!HasEffectTag(x, y, tag))
                    continue;
                if (IsSulfurAlreadyDevouredCell(x, y))
                    continue;
                if (!ShouldClearCactusForLateralContact(x, y, tag))
                    continue;

                toClear.Add(new Vector2Int(x, y));
            }
        }

        if (toClear.Count == 0)
            return false;

        BeginSilentClearBatch();
        for (int i = 0; i < toClear.Count; i++)
            ClearCellContentSilent(toClear[i].x, toClear[i].y);
        EndSilentClearBatch();
        FinishBatchBoardEdit();
        return true;
    }

    /// <summary>正下方不是仙人掌也不是沙子时清除。从下往上，整列失去支撑会一并清掉。</summary>
    public bool ClearCactusWithoutCactusOrSandBelow(string cactusTag, string sandTag)
    {
        if (!_initialized || boardBorder == null || _kinds == null || _effectIds == null)
            return false;

        string cactus = string.IsNullOrEmpty(cactusTag) ? PieceShape.EffectCactus : cactusTag;
        string sand = string.IsNullOrEmpty(sandTag) ? PieceShape.EffectSand : sandTag;
        int w = boardBorder.Width;
        int h = boardBorder.Height;
        bool any = false;

        BeginSilentClearBatch();
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                if (!HasEffectTag(x, y, cactus))
                    continue;
                if (IsSulfurAlreadyDevouredCell(x, y))
                    continue;
                if (IsCactusOrSandCell(x, y - 1, cactus, sand))
                    continue;

                ClearCellContentSilent(x, y);
                any = true;
            }
        }
        EndSilentClearBatch();

        if (!any)
            return false;

        FinishBatchBoardEdit();
        return true;
    }

    private bool IsCactusOrSandCell(int x, int y, string cactusTag, string sandTag)
    {
        if (!IsInside(x, y) || IsSulfurAlreadyDevouredCell(x, y))
            return false;

        if (HasEffectTag(x, y, cactusTag))
            return true;
        if (HasEffectTag(x, y, sandTag))
            return true;
        return HasEffectTag(x, y, PieceShape.EffectSand);
    }

    /// <summary>活动形状是否为粘液块（只认已 stamp 的 effectId，避免误伤其它库）。</summary>
    public static bool IsSlimeShape(PieceShape shape)
    {
        if (shape == null || string.IsNullOrEmpty(shape.effectId))
            return false;

        if (string.Equals(shape.effectId, PieceShape.EffectSlime, System.StringComparison.OrdinalIgnoreCase))
            return true;

        // 浠呭綋 effectId 涓庤搴撶矘娑叉晥鏋滄爣绛句竴鑷存椂鎵嶇畻锛堢姝⑩€滃簱閲屾寕浜嗙矘娑茬粍浠跺氨鍏ㄥ憳绮樻恫鈥濓級
        if (shape.sourceLibrary != null &&
            shape.sourceLibrary.TryGetEffect<SlimeBlockSpecialEffect>(out var slime) &&
            slime != null &&
            string.Equals(shape.effectId, slime.EffectId, System.StringComparison.OrdinalIgnoreCase))
            return true;

        return false;
    }

    /// <summary>娲诲姩褰㈢姸鏄惁涓庢寚瀹氭爣绛炬牸鍥涘悜鐩搁偦銆?/summary>
    public bool TouchesSlime(PieceShape shape, int originX, int originY, string slimeTag = null)
    {
        return TouchesEffectTag(shape, originX, originY, slimeTag, orthogonalOnly: true);
    }

    /// <summary>娲诲姩褰㈢姸姝ｄ笅鏂规槸鍚︿负鎸囧畾鏍囩銆?/summary>
    public bool TouchesSlimeBelow(PieceShape shape, int originX, int originY, string slimeTag = null)
    {
        return TouchesEffectTag(shape, originX, originY, slimeTag, orthogonalOnly: false);
    }

    private bool TouchesEffectTag(
        PieceShape shape,
        int originX,
        int originY,
        string slimeTag,
        bool orthogonalOnly)
    {
        if (shape == null || !_initialized || _kinds == null || boardBorder == null)
            return false;

        string tag = string.IsNullOrEmpty(slimeTag) ? PieceShape.EffectSlime : slimeTag;
        shape.EnsureCells();

        for (int lx = 0; lx < PieceShape.Size; lx++)
        {
            for (int ly = 0; ly < PieceShape.Size; ly++)
            {
                if (!shape.GetCell(lx, ly))
                    continue;

                int bx = originX + lx;
                int by = originY + ly;
                if (HasEffectTag(bx, by - 1, tag))
                    return true;

                if (!orthogonalOnly)
                    continue;

                if (HasEffectTag(bx + 1, by, tag) ||
                    HasEffectTag(bx - 1, by, tag) ||
                    HasEffectTag(bx, by + 1, tag))
                    return true;
            }
        }

        return false;
    }

    /// <summary>娲诲姩褰㈢姸鏄惁涓庡浐浣撴牸鍥涘悜鐩搁偦銆?/summary>
    public bool TouchesSolid(PieceShape shape, int originX, int originY)
    {
        if (shape == null || !_initialized || _kinds == null || boardBorder == null)
            return false;

        shape.EnsureCells();
        for (int lx = 0; lx < PieceShape.Size; lx++)
        {
            for (int ly = 0; ly < PieceShape.Size; ly++)
            {
                if (!shape.GetCell(lx, ly))
                    continue;

                int bx = originX + lx;
                int by = originY + ly;
                if (BlocksCollision(bx + 1, by) ||
                    BlocksCollision(bx - 1, by) ||
                    BlocksCollision(bx, by + 1) ||
                    BlocksCollision(bx, by - 1))
                    return true;
            }
        }

        return false;
    }

    /// <summary>
    /// 绮樻恫涓嬭惤鐢ㄥ浐浣撴帴瑙︼細涓婁笅鍥轰綋浠嶄細绮樹綇锛涘乏鍙宠嫢涓恒€屼笉鍙楃矘娑插奖鍝嶇殑褰㈢姸搴撱€嶅垯蹇界暐銆?    /// </summary>
    public bool TouchesSolidForSlimeStick(
        PieceShape shape,
        int originX,
        int originY,
        SlimeBlockSpecialEffect slimeEffect)
    {
        if (shape == null || !_initialized || _kinds == null || boardBorder == null)
            return false;

        shape.EnsureCells();
        for (int lx = 0; lx < PieceShape.Size; lx++)
        {
            for (int ly = 0; ly < PieceShape.Size; ly++)
            {
                if (!shape.GetCell(lx, ly))
                    continue;

                int bx = originX + lx;
                int by = originY + ly;

                if (BlocksCollision(bx, by - 1) || BlocksCollision(bx, by + 1))
                    return true;

                if (BlocksCollision(bx + 1, by) &&
                    !IsSlimeLateralImmuneCell(bx + 1, by, slimeEffect))
                    return true;

                if (BlocksCollision(bx - 1, by) &&
                    !IsSlimeLateralImmuneCell(bx - 1, by, slimeEffect))
                    return true;
            }
        }

        return false;
    }

    private bool IsSlimeLateralImmuneCell(int x, int y, SlimeBlockSpecialEffect slimeEffect)
    {
        if (slimeEffect == null || !IsInside(x, y))
            return false;
        return slimeEffect.IsSourceLibraryImmune(GetSourceLibraryName(x, y));
    }

    /// <summary>
    /// 绮樻恫绔嬪埢閿佸畾锛堝凡闅旂锛岄伩鍏嶆薄鏌撴櫘閫氬潡锛夛細
    /// 1) 闈炵矘娑蹭笅钀藉潡锛氫粎姝ｄ笅鏂规槸鍦轰笂绮樻恫鎵嶇珛鍒婚攣锛?    /// 2) 绮樻恫涓嬭惤鍧楋細鍥涘悜纰板埌鍦轰笂绮樻恫锛屾垨纰板埌鍥轰綋 鈫?绔嬪埢閿侊紱
    ///    宸﹀彸璐村埌銆屼笉鍙楃矘娑插奖鍝嶇殑褰㈢姸搴撱€嶆柟鍧楁椂涓嶅洜姝ょ矘浣忋€?    /// </summary>
    public bool ShouldSlimeInstantLock(PieceShape shape, int originX, int originY)
    {
        if (shape == null)
            return false;

        string customTag = shape.effectId;
        bool isSlime = IsSlimeShape(shape);

        if (isSlime)
        {
            if (TouchesSlime(shape, originX, originY, PieceShape.EffectSlime))
                return true;
            if (!string.IsNullOrEmpty(customTag) &&
                TouchesSlime(shape, originX, originY, customTag))
                return true;

            SlimeBlockSpecialEffect slimeEffect = SlimeBlockSpecialEffect.FindConfigured(shape);
            if (TouchesSolidForSlimeStick(shape, originX, originY, slimeEffect))
                return true;
            return false;
        }

        // 普通块：不再因侧贴粘液而悬空锁定
        if (TouchesSlimeBelow(shape, originX, originY, PieceShape.EffectSlime))
            return true;
        if (!string.IsNullOrEmpty(customTag) &&
            TouchesSlimeBelow(shape, originX, originY, customTag))
            return true;

        return false;
    }

    /// <summary>硫/非硫：正下方有可吞噬物或硫格时立刻锁定。</summary>
    public bool ShouldDevourInstantLock(PieceShape shape, int originX, int originY)
    {
        if (!MoreSettingsStore.PieceSpecialEffects)
            return false;
        if (shape == null)
            return false;

        if (PieceShape.IsSulfurMonsterEffect(shape.effectId))
            return HasSulfurDevourBelow(shape, originX, originY);

        return HasSulfurBelowForNonSulfurDevour(shape, originX, originY);
    }

    public bool ShouldSulfurInstantLock(PieceShape shape, int originX, int originY) =>
        ShouldDevourInstantLock(shape, originX, originY);

    /// <summary>流体块下落占位：同种流体已占满格、固体碰撞，或（熔岩）含水方块则不可进入。</summary>
    public bool BlocksFluidPiecePlacement(FluidKind kind, int x, int y)
    {
        if (!IsInside(x, y))
            return true;

        if (GetFluidAmount(kind, x, y) >= FluidConstants.MinAmount)
            return true;

        if (kind == FluidKind.Lava && IsWaterCapableOccupiedCell(x, y))
            return true;

        if (IsGlass(x, y))
            return true;

        return BlocksCollision(x, y);
    }

    /// <summary>水块下落占位：已有液体的格不可进入（须叠在液面之上）。</summary>
    public bool BlocksWaterPiecePlacement(int x, int y) =>
        BlocksFluidPiecePlacement(FluidKind.Water, x, y);

    public bool Fits(PieceShape shape, int originX, int originY)
    {
        if (shape == null || boardBorder == null || _kinds == null)
            return false;

        shape.EnsureCells();
        int w = boardBorder.Width;
        int h = boardBorder.Height;
        bool isFluidPiece = PieceShape.TryGetFluidPieceKind(shape, out FluidKind fluidKind);
        bool isSulfurMonsterPiece = PieceShape.IsSulfurMonsterEffect(shape.effectId);

        for (int lx = 0; lx < PieceShape.Size; lx++)
        {
            for (int ly = 0; ly < PieceShape.Size; ly++)
            {
                if (!shape.GetCell(lx, ly))
                    continue;

                int bx = originX + lx;
                int by = originY + ly;

                if (bx < 0 || bx >= w || by < 0)
                    return false;
                if (by >= h)
                    continue;

                if (isFluidPiece)
                {
                    if (BlocksFluidPiecePlacement(fluidKind, bx, by))
                        return false;
                }
                else if (BlocksCollision(bx, by) || IsLeafCell(bx, by) ||
                         (isSulfurMonsterPiece && BlocksSulfurMonsterPiecePlacement(bx, by)))
                {
                    return false;
                }
            }
        }

        if (shape.sandFootLocalY != null)
        {
            int n = Mathf.Min(shape.sandFootLocalY.Length, PieceShape.Size);
            for (int lx = 0; lx < n; lx++)
            {
                int ly = shape.sandFootLocalY[lx];
                if (ly == int.MinValue)
                    continue;

                int bx = originX + lx;
                int by = originY + ly;
                if (bx < 0 || bx >= w || by < 0)
                    return false;
                if (by >= h)
                    continue;

                if (BlocksCollision(bx, by) || IsLeafCell(bx, by) ||
                    (isSulfurMonsterPiece && BlocksSulfurMonsterPiecePlacement(bx, by)))
                    return false;
            }
        }

        return true;
    }

    /// <summary>锁定前：整形状下移覆盖下方可吞噬物或硫格。</summary>
    public void PrepareLockDevour(PieceShape shape, int originX, int originY, Sprite devouredSprite)
    {
        if (!MoreSettingsStore.PieceSpecialEffects)
        {
            ClearDevourState();
            return;
        }

        if (!_initialized || _kinds == null || shape == null)
        {
            ClearDevourState();
            return;
        }

        shape.EnsureCells();

        // 先算本轮捕获再整体替换，避免二次 Notify 时先 Clear 导致贴图丢失/错捕
        Sprite nextDevourSprite = devouredSprite != null ? devouredSprite : _devourDisplaySprite;
        if (nextDevourSprite != null)
            SpritePointFilter.Apply(nextDevourSprite);

        Dictionary<long, Sprite> previousUnderlaySprites = _sulfurDevouredUnderlaySprites;
        var nextCustomSpriteCells = new HashSet<long>();
        var nextUnderlayLocalCells = new HashSet<long>();
        var nextUnderlaySprites = new Dictionary<long, Sprite>();
        int nextDrop = 0;

        bool lockingSulfur = PieceShape.IsSulfurMonsterEffect(shape.effectId);

        if (lockingSulfur && HasSulfurDevourBelow(shape, originX, originY))
        {
            int sulfurDrop = ResolveSulfurWholePieceDevourDrop(shape, originX, originY);
            if (sulfurDrop > 0)
                nextDrop = sulfurDrop;
        }
        else if (!lockingSulfur && CanNonSulfurWholePieceDropBy(shape, originX, originY, 1) &&
                 HasNonSulfurDevourAfterDrop(shape, originX, originY, 1))
        {
            nextDrop = 1;
        }
        else if (!lockingSulfur && HasNonSulfurDevourAfterDrop(shape, originX, originY, 0))
        {
            nextDrop = 0;
        }

        if (lockingSulfur && nextDrop > 0)
        {
            for (int lx = 0; lx < PieceShape.Size; lx++)
            {
                for (int ly = 0; ly < PieceShape.Size; ly++)
                {
                    if (!shape.GetCell(lx, ly))
                        continue;

                    int bx = originX + lx;
                    int lockY = originY + ly - nextDrop;
                    if (!IsInside(bx, lockY) || !CanSulfurDevourTargetCell(bx, lockY))
                        continue;

                    long packed = PackDevourLocalCell(lx, ly);
                    nextUnderlayLocalCells.Add(packed);
                    nextCustomSpriteCells.Add(packed);
                    Sprite captured = CaptureDevouredCellDisplaySprite(bx, lockY);
                    if (captured == null &&
                        previousUnderlaySprites != null &&
                        previousUnderlaySprites.TryGetValue(packed, out Sprite prev) &&
                        prev != null)
                        captured = prev;
                    if (captured != null)
                    {
                        SpritePointFilter.Apply(captured);
                        nextUnderlaySprites[packed] = captured;
                    }
                }
            }
        }

        if (!lockingSulfur && HasNonSulfurDevourAfterDrop(shape, originX, originY, nextDrop))
        {
            for (int lx = 0; lx < PieceShape.Size; lx++)
            {
                for (int ly = 0; ly < PieceShape.Size; ly++)
                {
                    if (!shape.GetCell(lx, ly))
                        continue;

                    if (!UsesNonSulfurDevourSpriteAtLock(shape, originX, originY, lx, ly, nextDrop))
                        continue;

                    long packed = PackDevourLocalCell(lx, ly);
                    nextCustomSpriteCells.Add(packed);
                    nextUnderlayLocalCells.Add(packed);
                }
            }
        }

        for (int lx = 0; lx < PieceShape.Size; lx++)
        {
            for (int ly = 0; ly < PieceShape.Size; ly++)
            {
                if (!shape.GetCell(lx, ly))
                    continue;

                if (lockingSulfur)
                    continue;

                int bx = originX + lx;
                int cellY = originY + ly;
                if (!IsInside(bx, cellY))
                    continue;

                if (IsDevourableSulfurLandingCell(bx, cellY) &&
                    nextDrop <= 0 &&
                    nextCustomSpriteCells.Count == 0)
                {
                    long packed = PackDevourLocalCell(lx, ly);
                    nextCustomSpriteCells.Add(packed);
                    nextUnderlayLocalCells.Add(packed);
                }
            }
        }

        if (nextCustomSpriteCells.Count == 0 &&
            nextDrop == 0 &&
            nextUnderlayLocalCells.Count == 0)
        {
            ClearDevourState();
            return;
        }

        ClearDevourState();
        _devourDisplaySprite = nextDevourSprite;
        _devouredUseCustomSpriteCells = nextCustomSpriteCells;
        _sulfurDevourUnderlayLocalCells = nextUnderlayLocalCells;
        _sulfurDevouredUnderlaySprites = nextUnderlaySprites;
        _wholePieceDevourDrop = nextDrop;

        if (lockingSulfur && nextDrop > 0)
            BreakGlassBlockingSulfurDevour(shape, originX, originY, nextDrop);
    }

    /// <summary>非硫块锁定格落在未吞噬硫格上时使用吞噬贴图（整形状下移后或已重叠硫格）。</summary>
    private bool UsesNonSulfurDevourSpriteAtLock(
        PieceShape shape,
        int originX,
        int originY,
        int lx,
        int ly,
        int drop)
    {
        if (shape == null || drop < 0 || PieceShape.IsSulfurMonsterEffect(shape.effectId))
            return false;

        int bx = originX + lx;
        int lockY = originY + ly - drop;
        return IsInside(bx, lockY) && IsDevourableSulfurLandingCell(bx, lockY);
    }

    private bool HasNonSulfurDevourAfterDrop(PieceShape shape, int originX, int originY, int drop)
    {
        if (PieceShape.IsSulfurMonsterEffect(shape?.effectId))
            return false;

        shape.EnsureCells();
        for (int lx = 0; lx < PieceShape.Size; lx++)
        {
            for (int ly = 0; ly < PieceShape.Size; ly++)
            {
                if (!shape.GetCell(lx, ly))
                    continue;

                if (UsesNonSulfurDevourSpriteAtLock(shape, originX, originY, lx, ly, drop))
                    return true;
            }
        }

        return false;
    }

    private bool HasNonSulfurWholePieceDevourBelow(PieceShape shape, int originX, int originY)
    {
        if (PieceShape.IsSulfurMonsterEffect(shape?.effectId))
            return false;

        if (CanNonSulfurWholePieceDropBy(shape, originX, originY, 1) &&
            HasNonSulfurDevourAfterDrop(shape, originX, originY, 1))
            return true;

        return HasNonSulfurDevourAfterDrop(shape, originX, originY, 0);
    }

    private bool HasSulfurBelowForNonSulfurDevour(PieceShape shape, int originX, int originY) =>
        HasNonSulfurWholePieceDevourBelow(shape, originX, originY);

    private bool TryGetSulfurDevourUnderlaySprite(
        PieceShape shape,
        int lx,
        int ly,
        int originX,
        int originY,
        out Sprite underlaySprite)
    {
        underlaySprite = null;
        if (shape == null || !PieceShape.IsSulfurMonsterEffect(shape.effectId))
            return false;

        long packed = PackDevourLocalCell(lx, ly);
        if (_sulfurDevourUnderlayLocalCells == null || !_sulfurDevourUnderlayLocalCells.Contains(packed))
            return false;

        if (_sulfurDevouredUnderlaySprites != null &&
            _sulfurDevouredUnderlaySprites.TryGetValue(packed, out underlaySprite) &&
            underlaySprite != null)
            return true;

        int drop = ResolveWholePieceDevourDrop(shape, originX, originY);
        if (drop <= 0)
            return false;

        int bx = originX + lx;
        int lockY = originY + ly - drop;
        if (!IsInside(bx, lockY) || !CanSulfurDevourTargetCell(bx, lockY))
            return false;

        underlaySprite = CaptureDevouredCellDisplaySprite(bx, lockY);
        return underlaySprite != null;
    }

    public int ResolveDevourLockY(PieceShape shape, int lx, int ly, int originX, int originY)
    {
        if (shape == null)
            return originY + ly;

        int drop = ResolveWholePieceDevourDrop(shape, originX, originY);
        return originY + ly - drop;
    }

    public int ResolveSulfurLockY(PieceShape shape, int lx, int ly, int originX, int originY) =>
        ResolveDevourLockY(shape, lx, ly, originX, originY);

    private int ResolveWholePieceDevourDrop(PieceShape shape, int originX, int originY)
    {
        if (!MoreSettingsStore.PieceSpecialEffects)
            return 0;

        if (_wholePieceDevourDrop > 0)
            return _wholePieceDevourDrop;

        if (PieceShape.IsSulfurMonsterEffect(shape.effectId))
            return ResolveSulfurWholePieceDevourDrop(shape, originX, originY);

        if (_wholePieceDevourDrop > 0)
            return _wholePieceDevourDrop;

        if (CanNonSulfurWholePieceDropBy(shape, originX, originY, 1) &&
            HasNonSulfurDevourAfterDrop(shape, originX, originY, 1))
            return 1;

        return 0;
    }

    private bool UsesDevourSpriteLocalCell(PieceShape shape, int originX, int originY, int lx, int ly)
    {
        long packed = PackDevourLocalCell(lx, ly);
        if (_devouredUseCustomSpriteCells != null && _devouredUseCustomSpriteCells.Contains(packed))
            return true;

        shape.EnsureCells();
        if (!shape.GetCell(lx, ly))
            return false;

        int drop = ResolveWholePieceDevourDrop(shape, originX, originY);
        int bx = originX + lx;

        if (PieceShape.IsSulfurMonsterEffect(shape.effectId))
        {
            if (_sulfurDevourUnderlayLocalCells != null && _sulfurDevourUnderlayLocalCells.Contains(packed))
                return true;

            if (drop <= 0)
                return false;

            int lockY = originY + ly - drop;
            return IsInside(bx, lockY) && CanSulfurDevourTargetCell(bx, lockY);
        }

        if (drop >= 0 && UsesNonSulfurDevourSpriteAtLock(shape, originX, originY, lx, ly, drop))
            return true;

        int cellY = originY + ly;
        if (IsInside(bx, cellY) && IsDevourableSulfurLandingCell(bx, cellY))
            return true;

        int belowY = originY + ly - 1;
        return IsInside(bx, belowY) &&
               !IsCellInLockingShape(shape, originX, originY, bx, belowY) &&
               IsDevourableSulfurLandingCell(bx, belowY);
    }

    private bool HasSulfurDevourBelow(PieceShape shape, int originX, int originY)
    {
        shape.EnsureCells();
        for (int lx = 0; lx < PieceShape.Size; lx++)
        {
            for (int ly = 0; ly < PieceShape.Size; ly++)
            {
                if (!shape.GetCell(lx, ly))
                    continue;

                int bx = originX + lx;
                int belowY = originY + ly - 1;
                if (!IsInside(bx, belowY))
                    continue;
                if (IsCellInLockingShape(shape, originX, originY, bx, belowY))
                    continue;

                if (TryFindSulfurDevourTargetBelow(bx, belowY, out _))
                    return true;
            }
        }

        return false;
    }

    /// <summary>硫吞噬目标：可吞噬且非玻璃、非火焰、非池流体/流体方块（含水固体可吞，水会挤出）。</summary>
    private bool CanSulfurDevourTargetCell(int x, int y)
    {
        if (!CanDevourTargetCell(x, y))
            return false;

        if (IsFire(x, y) || IsGlass(x, y))
            return false;

        if (HasPoolFluidCell(x, y))
            return false;

        if (IsFluidDevourSourceCell(x, y))
            return false;

        return true;
    }

    /// <summary>自 startY 向下穿透玻璃，找到首个硫可吞噬格（不穿透空格，避免空中误锁）。</summary>
    private bool TryFindSulfurDevourTargetBelow(int x, int startY, out int targetY)
    {
        targetY = -1;
        if (!IsInside(x, startY))
            return false;

        for (int y = startY; y >= 0; y--)
        {
            if (!IsInside(x, y))
                break;

            if (IsGlass(x, y))
                continue;

            if (CanSulfurDevourTargetCell(x, y))
            {
                targetY = y;
                return true;
            }

            // 仅穿透玻璃；空格或其它阻挡格均停止，避免高空误探测到底部方块。
            break;
        }

        return false;
    }

    private int ResolveSulfurWholePieceDevourDrop(PieceShape shape, int originX, int originY)
    {
        if (shape == null || !PieceShape.IsSulfurMonsterEffect(shape.effectId))
            return 0;

        shape.EnsureCells();
        int maxDrop = 0;
        for (int lx = 0; lx < PieceShape.Size; lx++)
        {
            for (int ly = 0; ly < PieceShape.Size; ly++)
            {
                if (!shape.GetCell(lx, ly))
                    continue;

                int bx = originX + lx;
                int cellY = originY + ly;
                int belowY = cellY - 1;
                if (!IsInside(bx, belowY))
                    continue;
                if (IsCellInLockingShape(shape, originX, originY, bx, belowY))
                    continue;
                if (!TryFindSulfurDevourTargetBelow(bx, belowY, out int targetY))
                    continue;

                int neededDrop = cellY - targetY;
                if (neededDrop > maxDrop)
                    maxDrop = neededDrop;
            }
        }

        if (maxDrop <= 0 || !CanSulfurWholePieceDropBy(shape, originX, originY, maxDrop))
            return 0;

        return maxDrop;
    }

    /// <summary>硫整 piece 下移吞噬前：清空各列落点与硫块之间的玻璃（仅碎不吞）。</summary>
    private void BreakGlassBlockingSulfurDevour(PieceShape shape, int originX, int originY, int drop)
    {
        if (shape == null || drop <= 0)
            return;

        shape.EnsureCells();
        bool changed = false;
        for (int lx = 0; lx < PieceShape.Size; lx++)
        {
            for (int ly = 0; ly < PieceShape.Size; ly++)
            {
                if (!shape.GetCell(lx, ly))
                    continue;

                int bx = originX + lx;
                int cellY = originY + ly;
                int belowY = cellY - 1;
                if (!TryFindSulfurDevourTargetBelow(bx, belowY, out int targetY))
                    continue;

                for (int y = belowY; y > targetY; y--)
                {
                    if (!IsInside(bx, y) || !IsGlass(bx, y))
                        continue;

                    ClearCellSilent(bx, y);
                    changed = true;
                }
            }
        }

        if (changed)
            FinishBatchBoardEdit();
    }

    private bool CanSulfurWholePieceDropBy(PieceShape shape, int originX, int originY, int drop)
    {
        if (shape == null || drop <= 0 || boardBorder == null)
            return false;

        shape.EnsureCells();
        int h = boardBorder.Height;

        for (int lx = 0; lx < PieceShape.Size; lx++)
        {
            for (int ly = 0; ly < PieceShape.Size; ly++)
            {
                if (!shape.GetCell(lx, ly))
                    continue;

                int bx = originX + lx;
                int by = originY + ly - drop;
                if (bx < 0 || bx >= boardBorder.Width || by < 0)
                    return false;
                if (by >= h)
                    continue;

                if (IsSulfurAlreadyDevouredCell(bx, by))
                    return false;

                if (BlocksSulfurMonsterPiecePlacement(bx, by))
                    return false;

                if (IsGlass(bx, by))
                    continue;

                if (CanSulfurDevourTargetCell(bx, by))
                    continue;

                if (BlocksCollision(bx, by))
                    return false;
            }
        }

        return true;
    }

    private bool CanNonSulfurWholePieceDropBy(PieceShape shape, int originX, int originY, int drop)
    {
        if (shape == null || drop <= 0 || boardBorder == null ||
            PieceShape.IsSulfurMonsterEffect(shape.effectId))
            return false;

        shape.EnsureCells();
        int h = boardBorder.Height;

        for (int lx = 0; lx < PieceShape.Size; lx++)
        {
            for (int ly = 0; ly < PieceShape.Size; ly++)
            {
                if (!shape.GetCell(lx, ly))
                    continue;

                int bx = originX + lx;
                int by = originY + ly - drop;
                if (bx < 0 || bx >= boardBorder.Width || by < 0)
                    return false;
                if (by >= h)
                    continue;

                if (IsDevourableSulfurLandingCell(bx, by))
                    continue;

                if (IsSulfurAlreadyDevouredCell(bx, by))
                    return false;

                if (BlocksCollision(bx, by) || IsLeafCell(bx, by))
                    return false;
            }
        }

        return true;
    }

    private Sprite ResolveDevourLockSprite(
        PieceShape shape,
        int lx,
        int ly,
        int originX,
        int originY,
        Sprite defaultSprite)
    {
        if (!UsesDevourSpriteLocalCell(shape, originX, originY, lx, ly))
            return defaultSprite;

        return _devourDisplaySprite != null ? _devourDisplaySprite : defaultSprite;
    }

    private void ClearDevourState()
    {
        _devouredUseCustomSpriteCells = null;
        _sulfurDevourUnderlayLocalCells = null;
        _sulfurDevouredUnderlaySprites = null;
        _devourDisplaySprite = null;
        _wholePieceDevourDrop = 0;
    }

    private static long PackDevourLocalCell(int lx, int ly) => ((long)lx << 32) | (uint)ly;

    public bool IsSulfurMonsterCell(int x, int y) =>
        HasEffectTag(x, y, PieceShape.EffectSulfurMonster);

    /// <summary>方块处于被吞噬态：本质仍是原方块，仅贴图/展示为吞噬。</summary>
    public bool IsSulfurAlreadyDevouredCell(int x, int y)
    {
        EnsureSulfurDevouredReleaseData();
        if (_sulfurDevouredReleaseData != null &&
            IsInside(x, y) &&
            _sulfurDevouredReleaseData[x, y].HasData &&
            !IsFluidDevouredRelease(_sulfurDevouredReleaseData[x, y]))
        {
            return true;
        }

        if (!IsInside(x, y) || _kinds == null || _kinds[x, y] == BoardCellKind.Empty)
            return false;

        return _sulfurDevouredUnderlayRenderers != null &&
               _sulfurDevouredUnderlayRenderers[x, y] != null;
    }

    /// <summary>玻璃方块处于被吞噬态（按 release 缓存或当前标签判定）。</summary>
    public bool IsGlassInDevourState(int x, int y)
    {
        if (!IsSulfurAlreadyDevouredCell(x, y))
            return false;

        EnsureSulfurDevouredReleaseData();
        if (_sulfurDevouredReleaseData != null &&
            IsInside(x, y) &&
            _sulfurDevouredReleaseData[x, y].HasData)
        {
            SulfurDevouredReleaseData release = _sulfurDevouredReleaseData[x, y];
            if (release.Kind == BoardCellKind.Glass)
                return true;
            if (PieceShape.IsGlassEffect(release.EffectId ?? string.Empty))
                return true;
        }

        return _kinds[x, y] == BoardCellKind.Glass ||
               HasEffectTag(x, y, PieceShape.EffectGlass);
    }

    /// <summary>史莱姆方块处于被硫方怪吞噬态。</summary>
    public bool IsSlimeInDevourState(int x, int y)
    {
        if (!IsSulfurAlreadyDevouredCell(x, y))
            return false;

        EnsureSulfurDevouredReleaseData();
        if (_sulfurDevouredReleaseData != null &&
            IsInside(x, y) &&
            _sulfurDevouredReleaseData[x, y].HasData)
        {
            string effectId = _sulfurDevouredReleaseData[x, y].EffectId ?? string.Empty;
            if (string.Equals(effectId, PieceShape.EffectSlime, System.StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return IsSlime(x, y);
    }

    /// <summary>场上是否存在处于被吞噬态的史莱姆格。</summary>
    public bool HasSlimeInDevourState()
    {
        if (!_initialized || boardBorder == null)
            return false;

        int w = boardBorder.Width;
        int h = boardBorder.Height;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                if (IsSlimeInDevourState(x, y))
                    return true;
            }
        }

        return false;
    }

    /// <summary>场上是否存在任意被硫方怪吞噬态的方块（不含纯流体吞噬）。</summary>
    public bool HasAnySulfurDevouredCell()
    {
        if (!_initialized || boardBorder == null)
            return false;

        int w = boardBorder.Width;
        int h = boardBorder.Height;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                if (IsSulfurAlreadyDevouredCell(x, y))
                    return true;
            }
        }

        return false;
    }

    /// <summary>可被非硫块下落覆盖的硫格（未吞噬过其他方块）。硫方怪形状不可穿过或吞噬。</summary>
    public bool IsDevourableSulfurLandingCell(int x, int y) =>
        IsSulfurMonsterCell(x, y) && !IsSulfurAlreadyDevouredCell(x, y);

    private bool BlocksSulfurMonsterPiecePlacement(int x, int y) =>
        IsDevourableSulfurLandingCell(x, y);

    private bool CanDevourTargetCell(int x, int y)
    {
        if (!IsInside(x, y) || _kinds == null)
            return false;

        if (IsBedrock(x, y) || IsSulfurMonsterCell(x, y) || IsSulfurAlreadyDevouredCell(x, y))
            return false;

        if (CommandBlockSpecialEffect.IsCommandBlockCell(this, x, y))
            return false;

        // 火焰不可被吞噬（硫落上可覆盖熄灭，但不进入吞噬态）
        if (_kinds[x, y] == BoardCellKind.Fire)
            return false;

        if (IsLeafCell(x, y))
            return true;

        if (_kinds[x, y] != BoardCellKind.Empty)
            return true;

        if (GetFluidAmount(FluidKind.Water, x, y) >= FluidConstants.MinAmount)
            return true;

        return GetFluidAmount(FluidKind.Lava, x, y) >= FluidConstants.MinAmount;
    }

    private static bool IsCellInLockingShape(PieceShape shape, int originX, int originY, int bx, int by)
    {
        int lx = bx - originX;
        int ly = by - originY;
        if (!PieceShape.IsValid(lx, ly))
            return false;

        shape.EnsureCells();
        return shape.GetCell(lx, ly);
    }

    /// <summary>
    /// 閿佸畾鏂瑰潡锛氬啓鍏ユ牸绫诲瀷 / 瀹炰綋鏍囩 / 椤堕儴闇插嚭璐村浘锛屽苟鍒锋柊闇插嚭鐘舵€併€?    /// </summary>
    public void Lock(
        PieceShape shape,
        int originX,
        int originY,
        List<SpriteRenderer> activeCells,
        Sprite sprite)
    {
        if (shape == null || boardBorder == null)
            return;

        if (!_initialized || _kinds == null)
            Initialize();

        EnsureLockedRoot();
        shape.EnsureCells();

        BoardCellKind placeKind = shape.IsGlass ? BoardCellKind.Glass : BoardCellKind.Solid;
        Sprite lockSprite = sprite != null ? sprite : GetFallbackSprite();
        bool animateBlock = shape.animatedFrames != null && shape.animatedFrames.Length > 1;
        if (animateBlock && shape.animatedFrames[0] != null && shape.animatedMaskSprite == null)
            lockSprite = shape.animatedFrames[0];

        bool isFluidPiece = PieceShape.TryGetFluidPieceKind(shape, out FluidKind fluidKind);
        int fluidLockCells = 0;
        int fluidLockAmount = 0;

        int visualIndex = 0;
        int cactusLockSerial = CactusSpecialEffect.IsCactusShape(shape) ? AllocateCellLockSerial() : 0;

        for (int lx = 0; lx < PieceShape.Size; lx++)
        {
            for (int ly = 0; ly < PieceShape.Size; ly++)
            {
                if (!shape.GetCell(lx, ly))
                    continue;

                int bx = originX + lx;
                int by = ResolveDevourLockY(shape, lx, ly, originX, originY);
                Sprite cellLockSprite = ResolveDevourLockSprite(shape, lx, ly, originX, originY, lockSprite);
                SulfurDevouredReleaseData preservedSulfurDevouredRelease = default;
                if (_sulfurDevouredReleaseData != null && IsInside(bx, by))
                    preservedSulfurDevouredRelease = _sulfurDevouredReleaseData[bx, by];

                // 涓?RefreshActiveVisuals 鍚屽簭锛氭瘡涓舰鐘舵牸瀵瑰簲涓€涓椿璺冩牸瀛愶紝鍚竟鐣屽
                SpriteRenderer sr = null;
                if (activeCells != null && visualIndex < activeCells.Count)
                    sr = activeCells[visualIndex];
                visualIndex++;

                if (!IsInside(bx, by))
                {
                    // 杈圭晫澶栦笉鍐欏叆妫嬬洏锛岄攢姣佸搴旀椿璺冩牸瀛愶紝閬垮厤娈嬬暀鍒颁笅涓€灞€
                    if (sr != null)
                        Destroy(sr.gameObject);
                    continue;
                }

                if (isFluidPiece)
                {
                    if (!MoreSettingsStore.FluidSystem)
                    {
                        if (sr != null)
                            Destroy(sr.gameObject);
                        continue;
                    }

                    if (fluidKind == FluidKind.Lava && IsWaterCapableOccupiedCell(bx, by))
                    {
                        if (sr != null)
                            Destroy(sr.gameObject);
                        continue;
                    }

                    Color fluidTint = fluidKind == FluidKind.Water
                        ? ResolveWaterUnderlayTint(bx, by)
                        : ResolveLavaTint(bx, by);
                    if (sr != null && TryReadTintFromRenderer(sr, out Color readTint))
                        fluidTint = readTint;

                    if (CanReceiveFluid(fluidKind, bx, by) ||
                        GetFluidAmount(fluidKind, bx, by) >= FluidConstants.MinAmount)
                    {
                        byte beforeAmt = GetFluidAmount(fluidKind, bx, by);
                        AddFluidFromPieceLock(fluidKind, bx, by, FluidConstants.MaxAmount, fluidTint, sr);
                        int added = GetFluidAmount(fluidKind, bx, by) - beforeAmt;
                        if (added > 0)
                        {
                            fluidLockCells++;
                            fluidLockAmount += added;
                        }
                    }
                    else if (sr != null)
                        Destroy(sr.gameObject);

                    continue;
                }

                bool retainsCellLiquid = PieceShape.IsWaterCapableEffectTag(shape.effectId);
                bool isLeaf = PieceShape.IsLeafEffectTag(shape.effectId);
                bool hadWater = GetLiquidAmount(bx, by) >= WaterRuntime.MinLiquid;
                TryGetSulfurDevourUnderlaySprite(shape, lx, ly, originX, originY, out Sprite sulfurDevouredUnderlaySprite);

                bool useDevourTopSprite = UsesDevourSpriteLocalCell(shape, originX, originY, lx, ly) &&
                                          _devourDisplaySprite != null;
                Sprite devourUnderlaySprite = sulfurDevouredUnderlaySprite;
                if (devourUnderlaySprite == null &&
                    useDevourTopSprite &&
                    !PieceShape.IsSulfurMonsterEffect(shape.effectId))
                {
                    devourUnderlaySprite = CaptureActiveCellDisplaySprite(sr, lockSprite);
                }

                if (PieceShape.IsSulfurMonsterEffect(shape.effectId) &&
                    useDevourTopSprite &&
                    devourUnderlaySprite == null)
                {
                    int sourceY = ResolveDevourLockY(shape, lx, ly, originX, originY);
                    devourUnderlaySprite = CaptureDevouredCellDisplaySprite(bx, sourceY);
                    if (devourUnderlaySprite == null &&
                        preservedSulfurDevouredRelease.HasData &&
                        preservedSulfurDevouredRelease.BaseSprite != null)
                        devourUnderlaySprite = preservedSulfurDevouredRelease.BaseSprite;
                }

                if (devourUnderlaySprite != null &&
                    _devourDisplaySprite != null &&
                    ReferenceEquals(devourUnderlaySprite, _devourDisplaySprite))
                    devourUnderlaySprite = null;

                if (devourUnderlaySprite != null)
                    SpritePointFilter.Apply(devourUnderlaySprite);

                bool retainExistingBlockIdentity = false;

                if (PieceShape.IsSulfurMonsterEffect(shape.effectId))
                {
                    int devourSourceY = ResolveDevourLockY(shape, lx, ly, originX, originY);
                    if (ShouldCaptureSulfurDevouredReleaseAt(bx, devourSourceY))
                    {
                        retainExistingBlockIdentity = true;
                        Sprite captureUnderlay = devourUnderlaySprite;
                        if (captureUnderlay == null)
                            captureUnderlay = CaptureDevouredCellDisplaySprite(bx, devourSourceY);
                        CaptureSulfurDevouredReleaseData(
                            bx,
                            by,
                            bx,
                            devourSourceY,
                            captureUnderlay,
                            allowWithoutSprite: true);
                    }
                }
                else if (ShouldCaptureSulfurDevouredReleaseFromLockingOntoSulfur(
                             shape,
                             originX,
                             originY,
                             lx,
                             ly,
                             bx,
                             by,
                             useDevourTopSprite))
                {
                    CaptureSulfurDevouredReleaseFromLockingPiece(bx, by, shape, sr, lockSprite);
                }

                ClearSulfurDevouredUnderlay(bx, by);

                if (!retainExistingBlockIdentity)
                    DisplaceAndClearLavaForSolidLock(bx, by);

                if (!retainExistingBlockIdentity &&
                    !retainsCellLiquid &&
                    GetFluidAmount(FluidKind.Water, bx, by) > 0)
                {
                    Color waterTint = default;
                    if (!TryReadLiquidCellTint(bx, by, out waterTint))
                        waterTint = ResolveWaterUnderlayTint(bx, by);
                    DisplaceLiquidUpward(bx, by, waterTint);
                }

                if (_renderers[bx, by] != null &&
                    _renderers[bx, by] != sr)
                {
                    Destroy(_renderers[bx, by].gameObject);
                    _renderers[bx, by] = null;
                }

                if (!retainExistingBlockIdentity)
                {
                    _kinds[bx, by] = placeKind;
                    if (PieceShape.IsSulfurMonsterEffect(shape.effectId))
                        _kinds[bx, by] = BoardCellKind.Solid;
                    _solidEntity[bx, by] = shape.isSolidEntity;
                    if (_containsWater != null)
                        _containsWater[bx, by] = false;
                    if (_combustible != null)
                    {
                        _combustible[bx, by] = isLeaf
                            ? GetLiquidAmount(bx, by) < WaterRuntime.MinLiquid
                            : shape.isCombustible;
                    }
                    if (_obsidian != null)
                        _obsidian[bx, by] = shape.IsObsidianCell;
                    if (_portalFill != null)
                        _portalFill[bx, by] = false;
                    if (_animatedFill != null)
                        _animatedFill[bx, by] = false;
                    if (_burning != null)
                        _burning[bx, by] = false;
                    if (_burnRemain != null)
                        _burnRemain[bx, by] = 0f;
                    if (_effectIds != null)
                        _effectIds[bx, by] = shape.effectId ?? string.Empty;
                    if (cactusLockSerial != 0)
                        StampCellLockSerial(bx, by, cactusLockSerial);

                    if (_sourceLibraryNames != null)
                    {
                        _sourceLibraryNames[bx, by] = shape.sourceLibrary != null
                            ? shape.sourceLibrary.LibraryName
                            : string.Empty;
                    }

                    if (_sourceLibraryTags != null)
                    {
                        _sourceLibraryTags[bx, by] = shape.sourceLibrary != null
                            ? shape.sourceLibrary.LibraryTag
                            : string.Empty;
                    }
                }

                bool applyAnimatedBlock = animateBlock && !useDevourTopSprite && !retainExistingBlockIdentity;

                // 硫锁定吞噬：顶图必须是吞噬贴图。若只 retain 底图身份却不改 _baseSprites，
                // 末尾 RefreshTopExposedVisuals 会把主渲染刷回被吞方块（日志里会出现「被吞噬态+红石灯贴图」）。
                bool sulfurDevourLock = PieceShape.IsSulfurMonsterEffect(shape.effectId) &&
                                       retainExistingBlockIdentity;
                if (useDevourTopSprite || sulfurDevourLock)
                {
                    Sprite devourTop = _devourDisplaySprite != null ? _devourDisplaySprite : cellLockSprite;
                    if (devourTop != null)
                        _baseSprites[bx, by] = devourTop;
                    _topExposedSprites[bx, by] = null;
                }
                else if (!retainExistingBlockIdentity)
                {
                    Sprite lockBaseSprite = shape.stampedSprite != null ? shape.stampedSprite : cellLockSprite;
                    _baseSprites[bx, by] = applyAnimatedBlock && shape.stampedSprite != null
                        ? shape.stampedSprite
                        : lockBaseSprite;
                    _topExposedSprites[bx, by] = shape.topExposedSprite;
                }

                if (sr != null)
                {
                    if (useDevourTopSprite || sulfurDevourLock)
                        MaskedSpriteCellVisual.RemoveImmediate(sr);
                    Sprite absorbSprite = shape.stampedSprite != null ? shape.stampedSprite : cellLockSprite;
                    if ((useDevourTopSprite || sulfurDevourLock) &&
                        _baseSprites != null &&
                        _baseSprites[bx, by] != null)
                        absorbSprite = _baseSprites[bx, by];
                    AbsorbActiveCell(sr, bx, by, absorbSprite);
                    if (useDevourTopSprite || sulfurDevourLock)
                        ApplyDevourTopPixelPerfect(bx, by);
                }
                else
                {
                    Sprite placeSprite = shape.stampedSprite != null ? shape.stampedSprite : cellLockSprite;
                    if ((useDevourTopSprite || sulfurDevourLock) &&
                        _baseSprites != null &&
                        _baseSprites[bx, by] != null)
                        placeSprite = _baseSprites[bx, by];
                    SetLockedVisual(bx, by, placeSprite);
                    if (useDevourTopSprite || sulfurDevourLock)
                        ApplyDevourTopPixelPerfect(bx, by);
                }

                if (applyAnimatedBlock)
                {
                    MaskedSpriteCellVisual.Apply(
                        _renderers[bx, by],
                        shape.stampedSprite,
                        shape.animatedMaskSprite,
                        shape.animatedFrames,
                        shape.animatedFps,
                        boardBorder.CellSize,
                        bx,
                        by,
                        boardBorder,
                        shape.useAnimatedGrayscaleTint,
                        shape.animatedGrayscaleTintColor);
                }

                if (devourUnderlaySprite != null)
                    ApplySulfurDevouredUnderlay(bx, by, devourUnderlaySprite);

                if (preservedSulfurDevouredRelease.HasData &&
                    !IsFluidDevouredRelease(preservedSulfurDevouredRelease))
                {
                    EnsureSulfurDevouredReleaseData();
                    if (!_sulfurDevouredReleaseData[bx, by].HasData)
                        _sulfurDevouredReleaseData[bx, by] = preservedSulfurDevouredRelease;
                }

                if (_sulfurDevouredReleaseData != null &&
                    IsInside(bx, by) &&
                    _sulfurDevouredReleaseData[bx, by].HasData &&
                    !IsFluidDevouredRelease(_sulfurDevouredReleaseData[bx, by]))
                {
                    ApplyDevouredStateGameplay(bx, by);
                }
                else if (!retainExistingBlockIdentity && retainsCellLiquid &&
                         GetLiquidAmount(bx, by) >= WaterRuntime.MinLiquid)
                {
                    RefreshLiquidCellVisual(bx, by);
                }

                if (!retainExistingBlockIdentity && retainsCellLiquid)
                    DisplaceAndClearLavaForSolidLock(bx, by);
            }
        }

        // 销毁未被消耗的活动格子（防漏）。先写入仙人掌下方附加的沙子。
        PlaceCactusSandFeet(shape, originX, originY, activeCells, ref visualIndex, lockSprite);

        if (activeCells != null)
        {
            for (int i = visualIndex; i < activeCells.Count; i++)
            {
                if (activeCells[i] != null)
                    Destroy(activeCells[i].gameObject);
            }
        }

        RefreshTopExposedVisuals();

        ClearDevourState();

        if (isFluidPiece && fluidLockAmount > 0)
        {
            FluidPieceLocked?.Invoke(new FluidPieceLockRecord(
                fluidKind,
                originX,
                originY,
                fluidLockCells,
                fluidLockAmount,
                shape.effectId));
        }

        RaiseBoardChanged();

        if (isFluidPiece &&
            fluidKind == FluidKind.Lava &&
            ProcessLavaWaterReactions(_lavaEffect))
        {
            FinishBatchBoardEdit();
        }
    }

    /// <summary>仙人掌形状下方附加的沙子格。仙人掌格本身不改标签。</summary>
    private void PlaceCactusSandFeet(
        PieceShape shape,
        int originX,
        int originY,
        System.Collections.Generic.List<SpriteRenderer> activeCells,
        ref int visualIndex,
        Sprite fallbackSprite)
    {
        if (!MoreSettingsStore.PieceSpecialEffects || shape == null || shape.sandFootLocalY == null)
            return;

        CactusSpecialEffect cactus = CactusSpecialEffect.FindConfigured(shape);
        if (cactus == null)
            return;

        Sprite sandSprite = cactus.ResolveSandSprite() ?? fallbackSprite;
        if (sandSprite == null)
            return;

        string libraryName = shape.sourceLibrary != null ? shape.sourceLibrary.LibraryName : string.Empty;
        string libraryTag = shape.sourceLibrary != null ? shape.sourceLibrary.LibraryTag : string.Empty;
        int n = Mathf.Min(shape.sandFootLocalY.Length, PieceShape.Size);
        for (int lx = 0; lx < n; lx++)
        {
            int ly = shape.sandFootLocalY[lx];
            if (ly == int.MinValue)
                continue;

            int bx = originX + lx;
            int by = originY + ly;
            SpriteRenderer sr = null;
            if (activeCells != null && visualIndex < activeCells.Count)
                sr = activeCells[visualIndex];
            visualIndex++;

            if (!IsInside(bx, by))
            {
                if (sr != null)
                    Destroy(sr.gameObject);
                continue;
            }

            PlaceAppendedSandCell(bx, by, sandSprite, cactus.SandTag, libraryName, libraryTag, sr);
        }
    }

    private void PlaceAppendedSandCell(
        int x,
        int y,
        Sprite sprite,
        string effectId,
        string libraryName,
        string libraryTag,
        SpriteRenderer activeRenderer)
    {
        if (!IsInside(x, y) || sprite == null || _kinds == null)
            return;

        if (!_initialized)
            Initialize();
        EnsureLockedRoot();

        DisplaceAndClearLavaForSolidLock(x, y);
        if (GetFluidAmount(FluidKind.Water, x, y) > 0)
            ClearFluidSilent(FluidKind.Water, x, y);

        _kinds[x, y] = BoardCellKind.Solid;
        if (_solidEntity != null)
            _solidEntity[x, y] = true;
        if (_combustible != null)
            _combustible[x, y] = false;
        if (_containsWater != null)
            _containsWater[x, y] = false;
        if (_obsidian != null)
            _obsidian[x, y] = false;
        if (_portalFill != null)
            _portalFill[x, y] = false;
        if (_animatedFill != null)
            _animatedFill[x, y] = false;
        if (_burning != null)
            _burning[x, y] = false;
        if (_burnRemain != null)
            _burnRemain[x, y] = 0f;
        if (_effectIds != null)
            _effectIds[x, y] = effectId ?? string.Empty;
        if (_sourceLibraryNames != null)
            _sourceLibraryNames[x, y] = libraryName ?? string.Empty;
        if (_sourceLibraryTags != null)
            _sourceLibraryTags[x, y] = libraryTag ?? string.Empty;
        if (_baseSprites != null)
            _baseSprites[x, y] = sprite;
        if (_topExposedSprites != null)
            _topExposedSprites[x, y] = null;

        if (activeRenderer != null)
            AbsorbActiveCell(activeRenderer, x, y, sprite);
        else
            SetLockedVisual(x, y, sprite);
    }

    /// <summary>命令方块预告可占用的空位：无锁定内容（纯视觉预告不占格）。</summary>
    public bool IsCommandBlockSpawnSlot(int x, int y) =>
        IsInside(x, y) && !IsOccupied(x, y);

    /// <summary>
    /// 在空位写入一格带形状库特效的方块（命令方块生成）。成功返回 true，不自动 RaiseBoardChanged。
    /// </summary>
    public bool TryPlaceCommandBlockSpawnCell(int x, int y, PieceShape shape)
    {
        if (shape == null || !IsCommandBlockSpawnSlot(x, y) || boardBorder == null)
            return false;

        if (PieceShape.TryGetFluidPieceKind(shape, out _))
            return false;

        if (!_initialized || _kinds == null)
            Initialize();
        EnsureLockedRoot();

        shape.sourceLibrary?.StampRuntimeMeta(shape);

        BoardCellKind placeKind = shape.IsGlass ? BoardCellKind.Glass : BoardCellKind.Solid;
        Sprite sprite = shape.stampedSprite != null ? shape.stampedSprite : GetFallbackSprite();
        if (sprite == null)
            return false;

        DisplaceAndClearLavaForSolidLock(x, y);
        if (GetFluidAmount(FluidKind.Water, x, y) > 0)
        {
            Color waterTint = default;
            if (!TryReadLiquidCellTint(x, y, out waterTint))
                waterTint = ResolveWaterUnderlayTint(x, y);
            DisplaceLiquidUpward(x, y, waterTint);
        }

        bool isLeaf = PieceShape.IsLeafEffectTag(shape.effectId);
        _kinds[x, y] = placeKind;
        if (_solidEntity != null)
            _solidEntity[x, y] = shape.isSolidEntity;
        if (_combustible != null)
        {
            _combustible[x, y] = isLeaf
                ? GetLiquidAmount(x, y) < WaterRuntime.MinLiquid
                : shape.isCombustible;
        }
        if (_containsWater != null)
            _containsWater[x, y] = false;
        if (_obsidian != null)
            _obsidian[x, y] = shape.IsObsidianCell;
        if (_portalFill != null)
            _portalFill[x, y] = false;
        if (_animatedFill != null)
            _animatedFill[x, y] = false;
        MarkCommandBlockSpawnedCell(x, y);
        if (_burning != null)
            _burning[x, y] = false;
        if (_burnRemain != null)
            _burnRemain[x, y] = 0f;
        if (_fireLifeRemain != null)
            _fireLifeRemain[x, y] = 0f;
        if (_effectIds != null)
            _effectIds[x, y] = shape.effectId ?? string.Empty;
        if (_sourceLibraryNames != null)
        {
            _sourceLibraryNames[x, y] = shape.sourceLibrary != null
                ? shape.sourceLibrary.LibraryName
                : string.Empty;
        }

        if (_sourceLibraryTags != null)
        {
            _sourceLibraryTags[x, y] = shape.sourceLibrary != null
                ? shape.sourceLibrary.LibraryTag
                : string.Empty;
        }

        if (_baseSprites != null)
            _baseSprites[x, y] = sprite;
        if (_topExposedSprites != null)
            _topExposedSprites[x, y] = shape.topExposedSprite;

        SetLockedVisual(x, y, sprite);

        bool animateBlock = shape.animatedFrames != null && shape.animatedFrames.Length > 1;
        if (animateBlock)
        {
            MaskedSpriteCellVisual.Apply(
                _renderers[x, y],
                shape.stampedSprite,
                shape.animatedMaskSprite,
                shape.animatedFrames,
                shape.animatedFps,
                boardBorder.CellSize,
                x,
                y,
                boardBorder,
                shape.useAnimatedGrayscaleTint,
                shape.animatedGrayscaleTintColor);
        }

        MarkSilentClearDirtyCell(x, y);
        WakeAdjacentFluidAfterReaction(x, y);
        return true;
    }

    /// <summary>清空指定格（占用与显示）。供材质效果模块调用。</summary>
    public void ClearCell(int x, int y)
    {
        if (!IsInside(x, y) || _kinds == null)
            return;

        ClearCellContentSilent(x, y);
        FinishBatchBoardEdit();
    }

    /// <summary>
    /// 冰块融化：清除冰块实体，写入满格流体水（不自动 Finish；由调用方批量结束）。
    /// </summary>
    public bool TryMeltIceCellToWater(int x, int y, string iceTag)
    {
        if (!MoreSettingsStore.FluidSystem)
            return false;
        if (!IsInside(x, y) || _kinds == null || string.IsNullOrEmpty(iceTag))
            return false;
        if (!HasEffectTag(x, y, iceTag))
            return false;

        if (!_initialized)
            Initialize();

        ClearCellContentSilent(x, y);

        Color tint = _waterEffect != null
            ? _waterEffect.SessionTintColor
            : GrayscaleTintSprite.DefaultWaterTint;
        AddFluid(FluidKind.Water, x, y, FluidConstants.MaxAmount, tint);
        return true;
    }

    /// <summary>清空整盘占用与显示（重新开局）。</summary>
    public void ClearAll()
    {
        if (!_initialized || boardBorder == null || _kinds == null)
            return;

        int w = boardBorder.Width;
        int h = boardBorder.Height;
        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++)
                ClearCellContentSilent(x, y);
        }

        ClearDevourState();
        PurgeLockedRootOrphans();
        ClearSuppressedPortalRects();
        StopFireAmbientSfx();
        CommandBlockRuntime.Find(this)?.RefreshPreview();
        FinishBatchBoardEdit();
    }

    /// <summary>
    /// 清掉 LockedCells 下已脱离数组登记的残留（含硫吞噬 underlay），避免第二局仍叠着旧贴图。
    /// </summary>
    private void PurgeLockedRootOrphans()
    {
        EnsureLockedRoot();
        if (_lockedRoot == null)
            return;

        for (int i = _lockedRoot.childCount - 1; i >= 0; i--)
        {
            Transform child = _lockedRoot.GetChild(i);
            if (child == null)
                continue;
            Destroy(child.gameObject);
        }

        if (_sulfurDevouredUnderlayRenderers != null)
        {
            int w = _sulfurDevouredUnderlayRenderers.GetLength(0);
            int h = _sulfurDevouredUnderlayRenderers.GetLength(1);
            for (int x = 0; x < w; x++)
            {
                for (int y = 0; y < h; y++)
                    _sulfurDevouredUnderlayRenderers[x, y] = null;
            }
        }
    }

    /// <summary>
    /// 积雪覆盖视觉：已积雪土露空时用积雪草；上方有方块时改为土底图（仍记为已积雪，雪期内再露空会立刻回积雪草）。
    /// 先刷新泥土顶面，再覆盖仍处于积雪态的格。
    /// </summary>
    public void ApplySnowCoverVisuals(
        Sprite snowGrassSprite,
        Sprite snowLeafSprite,
        HashSet<long> readySnowGrassCells,
        HashSet<long> readySnowLeafCells)
    {
        if (!_initialized || _kinds == null || _renderers == null || boardBorder == null)
            return;

        RefreshTopExposedVisuals();

        int w = boardBorder.Width;
        int h = boardBorder.Height;
        float cellSize = boardBorder.CellSize;

        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++)
            {
                if (_kinds[x, y] == BoardCellKind.Empty)
                    continue;
                if (IsSulfurAlreadyDevouredCell(x, y))
                    continue;

                SpriteRenderer sr = _renderers[x, y];
                if (sr == null)
                    continue;

                long key = PackCellKey(x, y);
                Sprite target = null;
                if (readySnowGrassCells != null &&
                    readySnowGrassCells.Contains(key) &&
                    HasEffectTag(x, y, PieceShape.EffectDirt))
                {
                    // 上方有方块：显示土底图；露空：积雪草
                    if (IsOpenAboveForGrass(x, y))
                        target = snowGrassSprite;
                    else if (_baseSprites != null)
                        target = _baseSprites[x, y];
                }
                else if (snowLeafSprite != null &&
                         readySnowLeafCells != null &&
                         readySnowLeafCells.Contains(key) &&
                         IsSnowCoverableLeafCell(x, y))
                {
                    target = snowLeafSprite;
                }

                if (target == null || sr.sprite == target)
                    continue;

                sr.sprite = target;
                FitToCell(sr, cellSize);
            }
        }
    }

    /// <summary>棋盘格坐标打包键（供积雪草计时等外部跟踪）。</summary>
    public static long MakeCellKey(int x, int y) => PackCellKey(x, y);

    public static void UnpackCellKey(long key, out int x, out int y)
    {
        x = (int)(key >> 32);
        y = (int)(key & 0xffffffffL);
    }

    /// <summary>单格恢复积雪前贴图：土走顶面逻辑，普通树叶恢复底图。</summary>
    public void RestoreSnowCoverCellVisual(int x, int y)
    {
        if (!_initialized || _kinds == null || _renderers == null || boardBorder == null)
            return;
        if (!IsInside(x, y) || _kinds[x, y] == BoardCellKind.Empty)
            return;
        if (IsSulfurAlreadyDevouredCell(x, y))
            return;

        SpriteRenderer sr = _renderers[x, y];
        if (sr == null)
            return;

        Sprite target = null;
        if (HasEffectTag(x, y, PieceShape.EffectDirt))
        {
            if (IsOpenAboveForGrass(x, y) &&
                _topExposedSprites != null &&
                _topExposedSprites[x, y] != null)
                target = _topExposedSprites[x, y];
            else if (_baseSprites != null)
                target = _baseSprites[x, y];
        }
        else if (IsLeafCell(x, y))
        {
            target = _baseSprites != null ? _baseSprites[x, y] : null;
        }

        if (target == null || sr.sprite == target)
            return;

        sr.sprite = target;
        FitToCell(sr, boardBorder.CellSize);
    }

    /// <summary>清除积雪覆盖视觉：泥土恢复顶面逻辑，普通树叶恢复底图。</summary>
    public void ClearSnowCoverVisuals()
    {
        if (!_initialized || _kinds == null || _renderers == null || boardBorder == null)
            return;

        RefreshTopExposedVisuals();

        int w = boardBorder.Width;
        int h = boardBorder.Height;
        float cellSize = boardBorder.CellSize;

        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++)
            {
                if (!IsSnowCoverableLeafCell(x, y))
                    continue;

                SpriteRenderer sr = _renderers[x, y];
                if (sr == null)
                    continue;

                Sprite target = _baseSprites != null ? _baseSprites[x, y] : null;
                if (target == null || sr.sprite == target)
                    continue;

                sr.sprite = target;
                FitToCell(sr, cellSize);
            }
        }
    }

    /// <summary>土判定为草：正上方越界，或为空格/火格（无固体/玻璃/树叶等方块）。</summary>
    public bool IsOpenAboveForGrass(int x, int y)
    {
        int aboveY = y + 1;
        if (!IsInside(x, aboveY))
            return true;

        if (_kinds == null)
            return false;

        BoardCellKind kind = _kinds[x, aboveY];
        return kind == BoardCellKind.Empty || kind == BoardCellKind.Fire;
    }

    /// <summary>
    /// 有顶部露出效果的锁定格：上方无实体则用露出贴图，有实体则用原贴图。
    /// </summary>
    public void RefreshTopExposedVisuals()
    {
        if (!_initialized || boardBorder == null)
            return;

        RefreshTopExposedVisualsInBounds(0, boardBorder.Width - 1, 0, boardBorder.Height - 1);
    }

    /// <summary>仅刷新矩形范围内的顶面露出贴图（含边界，用于爆炸等局部变更）。</summary>
    public void RefreshTopExposedVisualsInBounds(int minX, int maxX, int minY, int maxY)
    {
        if (!_initialized || _kinds == null || _renderers == null || boardBorder == null)
            return;

        int w = boardBorder.Width;
        int h = boardBorder.Height;
        minX = Mathf.Clamp(minX, 0, w - 1);
        maxX = Mathf.Clamp(maxX, 0, w - 1);
        minY = Mathf.Clamp(minY, 0, h - 1);
        maxY = Mathf.Clamp(maxY, 0, h - 1);
        if (minX > maxX || minY > maxY)
            return;

        for (int x = minX; x <= maxX; x++)
        {
            for (int y = minY; y <= maxY; y++)
            {
                if (_kinds[x, y] == BoardCellKind.Empty)
                    continue;
                if (string.Equals(
                        GetEffectId(x, y),
                        PieceShape.EffectScaffolding,
                        System.StringComparison.Ordinal))
                    continue;
                if (_topExposedSprites == null || _topExposedSprites[x, y] == null)
                    continue;

                SpriteRenderer sr = _renderers[x, y];
                if (sr == null)
                    continue;

                bool solidAbove = IsSolidEntity(x, y + 1);
                Sprite target = solidAbove
                    ? _baseSprites[x, y]
                    : _topExposedSprites[x, y];
                if (target == null)
                    target = _baseSprites[x, y];

                // 被吞噬态只有顶图（吞噬贴图），禁止被顶面逻辑刷回旧底图
                if (IsSulfurAlreadyDevouredCell(x, y) && _baseSprites[x, y] != null)
                    target = _baseSprites[x, y];

                if (sr.sprite == target)
                    continue;

                sr.sprite = target;
                FitToCell(sr, boardBorder.CellSize);
            }
        }
    }

    /// <summary>
/// 下方有方块或触及盘底边界时使用落地贴图，否则使用基础贴图。
/// 正下方仍是脚手架时不切换落地贴图。
/// </summary>
    public void RefreshScaffoldingVisuals(ScaffoldingSpecialEffect effect)
    {
        if (effect == null || !_initialized || _kinds == null || _renderers == null || boardBorder == null)
            return;

        string tag = effect.EffectId;
        if (string.IsNullOrEmpty(tag))
            return;

        int w = boardBorder.Width;
        int h = boardBorder.Height;
        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++)
            {
                if (_kinds[x, y] == BoardCellKind.Empty)
                    continue;
                if (!HasEffectTag(x, y, tag))
                    continue;
                // 硫吞噬后仍 retain 脚手架标签，禁止刷回落地/悬空贴图
                if (IsSulfurAlreadyDevouredCell(x, y))
                    continue;

                SpriteRenderer sr = _renderers[x, y];
                if (sr == null)
                    continue;

                bool useSupportedSprite =
                    ShouldUseScaffoldingSupportedSprite(x, y, tag) &&
                    _topExposedSprites != null &&
                    _topExposedSprites[x, y] != null;

                Sprite target = useSupportedSprite
                    ? _topExposedSprites[x, y]
                    : _baseSprites[x, y];
                if (target == null)
                    target = _baseSprites[x, y];

                if (sr.sprite == target)
                    continue;

                sr.sprite = target;
                FitToCell(sr, boardBorder.CellSize);
            }
        }
    }

    /// <summary>脚手架判定：正下方是否有方块（盘底视为有支撑）。</summary>
    public bool HasScaffoldingSupportBelow(int x, int y)
    {
        if (y <= 0)
            return true;

        return IsSandSupportCell(x, y - 1);
    }

    /// <summary>
    /// 脚手架贴图：盘底边界，或正下方为非脚手架方块时用落地贴图；
    /// 正下方仍是脚手架时不切换。
    /// </summary>
    public bool ShouldUseScaffoldingSupportedSprite(int x, int y, string tag)
    {
        if (y <= 0)
            return true;

        int belowY = y - 1;
        if (!IsSandSupportCell(x, belowY))
            return false;

        return !HasEffectTag(x, belowY, tag);
    }

    /// <summary>脚手架判定：左右是否至少一侧有方块。</summary>
    public bool HasScaffoldingHorizontalBlock(int x, int y) =>
        IsSandSupportCell(x - 1, y) || IsSandSupportCell(x + 1, y);

    private enum ScaffoldingStabilityState
    {
        Unknown,
        Stable,
        Unstable,
    }

    /// <summary>
    /// 脚手架是否稳固：下方非脚手架方块、盘底、或经下方/左右脚手架链接到稳固支撑。
    /// </summary>
    public bool IsScaffoldingStable(int x, int y, string tag)
    {
        if (!IsInside(x, y) || string.IsNullOrEmpty(tag))
            return false;

        if (!HasEffectTag(x, y, tag))
            return IsSandSupportCell(x, y);

        var memo = new Dictionary<long, ScaffoldingStabilityState>();
        var stack = new HashSet<long>();
        return IsScaffoldingStableCore(x, y, tag, memo, stack);
    }

    private static long PackCellKey(int x, int y) => ((long)x << 32) | (uint)y;

    private bool IsScaffoldingStableCore(
        int x,
        int y,
        string tag,
        Dictionary<long, ScaffoldingStabilityState> memo,
        HashSet<long> stack)
    {
        long key = PackCellKey(x, y);
        if (memo.TryGetValue(key, out ScaffoldingStabilityState known) &&
            known != ScaffoldingStabilityState.Unknown)
            return known == ScaffoldingStabilityState.Stable;

        if (!stack.Add(key))
            return false;

        bool stable = false;
        if (y <= 0)
        {
            stable = true;
        }
        else
        {
            int belowY = y - 1;
            if (IsSandSupportCell(x, belowY))
            {
                if (!HasEffectTag(x, belowY, tag))
                    stable = true;
                else if (IsScaffoldingStableCore(x, belowY, tag, memo, stack))
                    stable = true;
            }

            if (!stable &&
                HasEffectTag(x - 1, y, tag) &&
                IsScaffoldingStableCore(x - 1, y, tag, memo, stack))
                stable = true;

            if (!stable &&
                HasEffectTag(x + 1, y, tag) &&
                IsScaffoldingStableCore(x + 1, y, tag, memo, stack))
                stable = true;
        }

        stack.Remove(key);
        memo[key] = stable
            ? ScaffoldingStabilityState.Stable
            : ScaffoldingStabilityState.Unstable;
        return stable;
    }

    /// <summary>
    /// 绾㈢煶鐏細鍥涢偦锛堜笂涓嬪乏鍙筹級鑷冲皯涓€鏍间负绾㈢煶鍏呰兘鍒欑敤鐐逛寒璐村浘锛屽惁鍒欑唲鐏创鍥?搴曞浘銆?    /// </summary>
    /// <returns>鏈鏂扮偣浜殑绾㈢煶鐏暟閲忋€?/returns>
    public int RefreshRedstoneLampVisuals(RedstoneLampSpecialEffect effect)
    {
        if (effect == null || effect.OnSprite == null)
            return 0;
        if (!_initialized || _kinds == null || _renderers == null || boardBorder == null)
            return 0;

        string lampTag = effect.EffectId;
        string chargeTag = effect.ChargeTag;
        if (string.IsNullOrEmpty(lampTag) || string.IsNullOrEmpty(chargeTag))
            return 0;

        int activated = 0;
        int w = boardBorder.Width;
        int h = boardBorder.Height;
        EnsureRedstoneLampPoweredCache(w, h);
        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++)
            {
                if (_kinds[x, y] == BoardCellKind.Empty)
                    continue;
                if (!HasEffectTag(x, y, lampTag))
                    continue;
                // 硫吞噬后仍 retain 红石灯 effectId，点亮刷新绝不能盖回灯贴图
                if (IsSulfurAlreadyDevouredCell(x, y))
                    continue;

                SpriteRenderer sr = _renderers[x, y];
                if (sr == null)
                    continue;

                bool powered =
                    HasEffectTag(x + 1, y, chargeTag) ||
                    HasEffectTag(x - 1, y, chargeTag) ||
                    HasEffectTag(x, y + 1, chargeTag) ||
                    HasEffectTag(x, y - 1, chargeTag);

                bool wasPowered = _redstoneLampWasPowered[x, y];
                if (powered && !wasPowered)
                    activated++;

                _redstoneLampWasPowered[x, y] = powered;

                Sprite target = powered
                    ? effect.OnSprite
                    : (effect.OffSprite != null ? effect.OffSprite : _baseSprites[x, y]);
                if (target == null)
                    target = _baseSprites[x, y];
                if (target == null || sr.sprite == target)
                    continue;

                sr.sprite = target;
                // 同步底图，供吞噬衬底 Capture 取到当前亮/灭态
                if (_baseSprites != null)
                    _baseSprites[x, y] = target;
                FitToCell(sr, boardBorder.CellSize);
            }
        }

        return activated;
    }

    public bool DeferRedstoneLampAchievementNotify => _deferRedstoneLampAchievementNotify;

    public void SetDeferRedstoneLampAchievementNotify(bool defer) =>
        _deferRedstoneLampAchievementNotify = defer;

    public void AddPendingRedstoneLampActivations(int count)
    {
        if (count > 0)
            _pendingRedstoneLampActivations += count;
    }

    public int ConsumePendingRedstoneLampActivations()
    {
        int pending = _pendingRedstoneLampActivations;
        _pendingRedstoneLampActivations = 0;
        return pending;
    }

    private void EnsureRedstoneLampPoweredCache(int w, int h)
    {
        if (_redstoneLampWasPowered != null &&
            _redstoneLampWasPowered.GetLength(0) == w &&
            _redstoneLampWasPowered.GetLength(1) == h)
        {
            return;
        }

        _redstoneLampWasPowered = new bool[w, h];
    }

    /// <summary>是否为铜块格（标签本身或「标签:阶段:进度」编码）。已被硫方怪吞噬的格不算。</summary>
    public bool IsCopperCell(int x, int y, string copperTag)
    {
        if (string.IsNullOrEmpty(copperTag) || !IsInside(x, y) || _effectIds == null)
            return false;
        // 硫吞噬后仍可能 retain 铜块 effectId，氧化刷新绝不能盖回铜块贴图
        if (IsSulfurAlreadyDevouredCell(x, y))
            return false;
        string id = _effectIds[x, y];
        if (string.IsNullOrEmpty(id))
            return false;
        if (string.Equals(id, copperTag, System.StringComparison.OrdinalIgnoreCase))
            return true;
        return id.StartsWith(copperTag + ":", System.StringComparison.OrdinalIgnoreCase);
    }

    private int _copperWeatherTickFrame = -1;

    /// <summary>浠绘剰閿佸畾鍓嶏細鍦轰笂閾滃潡閿佸畾璁℃暟 +1锛屾弧鍒欏崌姘у寲闃舵骞舵崲璐村浘銆?/summary>
    public void TickCopperWeathering(CopperSpecialEffect effect)
    {
        if (effect == null || !_initialized || _kinds == null || boardBorder == null)
            return;

        // 同一帧多次 BeforeLock（多库）只推进一次
        if (_copperWeatherTickFrame == Time.frameCount)
            return;
        _copperWeatherTickFrame = Time.frameCount;

        string tag = effect.CopperTag;
        if (string.IsNullOrEmpty(tag))
            return;

        int need = effect.LocksPerStage;
        int w = boardBorder.Width;
        int h = boardBorder.Height;

        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++)
            {
                if (_kinds[x, y] == BoardCellKind.Empty)
                    continue;
                if (!IsCopperCell(x, y, tag))
                    continue;

                ParseCopperState(_effectIds[x, y], tag, out int stage, out int progress);
                if (stage >= CopperSpecialEffect.StageCount - 1)
                {
                    // 宸插埌姘у寲缁堢偣锛屼粎瑙勮寖 id / 璐村浘
                    ApplyCopperState(x, y, tag, stage, 0, effect);
                    continue;
                }

                progress++;
                if (progress >= need)
                {
                    stage++;
                    progress = 0;
                    if (stage > CopperSpecialEffect.StageCount - 1)
                        stage = CopperSpecialEffect.StageCount - 1;
                }

                ApplyCopperState(x, y, tag, stage, progress, effect);
            }
        }
    }

    /// <summary>灏嗙函鏍囩閾滃潡瑙勮寖涓?闃舵0锛屽苟濂椾笂褰撳墠闃舵璐村浘銆?/summary>
    public void EnsureCopperCellsInitialized(CopperSpecialEffect effect)
    {
        if (effect == null || !_initialized || _kinds == null || boardBorder == null)
            return;

        string tag = effect.CopperTag;
        if (string.IsNullOrEmpty(tag))
            return;

        int w = boardBorder.Width;
        int h = boardBorder.Height;
        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++)
            {
                if (_kinds[x, y] == BoardCellKind.Empty)
                    continue;
                if (!IsCopperCell(x, y, tag))
                    continue;

                ParseCopperState(_effectIds[x, y], tag, out int stage, out int progress);
                ApplyCopperState(x, y, tag, stage, progress, effect);
            }
        }
    }

    private static void ParseCopperState(string effectId, string tag, out int stage, out int progress)
    {
        stage = 0;
        progress = 0;
        if (string.IsNullOrEmpty(effectId) || string.IsNullOrEmpty(tag))
            return;

        if (string.Equals(effectId, tag, System.StringComparison.OrdinalIgnoreCase))
            return;

        string prefix = tag + ":";
        if (!effectId.StartsWith(prefix, System.StringComparison.OrdinalIgnoreCase))
            return;

        string rest = effectId.Substring(prefix.Length);
        string[] parts = rest.Split(':');
        if (parts.Length >= 1)
            int.TryParse(parts[0], out stage);
        if (parts.Length >= 2)
            int.TryParse(parts[1], out progress);

        if (stage < 0)
            stage = 0;
        if (stage > CopperSpecialEffect.StageCount - 1)
            stage = CopperSpecialEffect.StageCount - 1;
        if (progress < 0)
            progress = 0;
    }

    private void ApplyCopperState(
        int x,
        int y,
        string tag,
        int stage,
        int progress,
        CopperSpecialEffect effect)
    {
        if (IsSulfurAlreadyDevouredCell(x, y))
            return;

        stage = Mathf.Clamp(stage, 0, CopperSpecialEffect.StageCount - 1);
        if (progress < 0)
            progress = 0;

        if (_effectIds != null)
            _effectIds[x, y] = $"{tag}:{stage}:{progress}";

        Sprite sprite = effect != null ? effect.GetStageSprite(stage) : null;
        if (sprite == null)
            return;

        if (_baseSprites != null)
            _baseSprites[x, y] = sprite;

        SpriteRenderer sr = _renderers != null ? _renderers[x, y] : null;
        if (sr == null)
            return;

        // 有顶部露出且上方无实体时仍用露出贴图
        Sprite draw = sprite;
        if (_topExposedSprites != null &&
            _topExposedSprites[x, y] != null &&
            !IsSolidEntity(x, y + 1))
            draw = _topExposedSprites[x, y];

        if (sr.sprite != draw)
        {
            sr.sprite = draw;
            FitToCell(sr, boardBorder.CellSize);
        }
    }

    public HashSet<int> PredictFullRowsAfterLock(PieceShape shape, int originX, int originY)
    {
        var result = new HashSet<int>();
        if (!_initialized || _kinds == null || boardBorder == null || shape == null)
            return result;

        int w = boardBorder.Width;
        int h = boardBorder.Height;
        shape.EnsureCells();

        for (int y = 0; y < h; y++)
        {
            bool full = true;
            for (int x = 0; x < w; x++)
            {
                // 已计入消行的格（固体/玻璃）视为已填；空与火焰需被本次锁定盖住
                if (CountsForLineClear(x, y))
                    continue;

                bool filledByPiece = false;
                for (int lx = 0; lx < PieceShape.Size && !filledByPiece; lx++)
                {
                    for (int ly = 0; ly < PieceShape.Size; ly++)
                    {
                        if (!shape.GetCell(lx, ly))
                            continue;
                        if (originX + lx == x && ResolveDevourLockY(shape, lx, ly, originX, originY) == y)
                        {
                            filledByPiece = true;
                            break;
                        }
                    }
                }

                if (!filledByPiece)
                {
                    full = false;
                    break;
                }
            }

            if (full)
                result.Add(y);
        }

        return result;
    }

    /// <summary>该行是否已满（锁定后消行判定，用于跳过将被消除格的闪白）。</summary>
    public bool IsRowFullForLineClear(int rowY)
    {
        if (!_initialized || _kinds == null || boardBorder == null)
            return false;

        int w = boardBorder.Width;
        int h = boardBorder.Height;
        if (rowY < 0 || rowY >= h)
            return false;

        for (int x = 0; x < w; x++)
        {
            if (!CountsForLineClear(x, rowY))
                return false;
        }

        return true;
    }

    /// <summary>鍩哄博鏍硷紙娑堣鍚庝笉涓嬭惤锛夈€傝鏁堟灉鏍囩銆屽熀宀┿€嶃€?/summary>
    public bool IsBedrock(int x, int y) =>
        HasEffectTag(x, y, PieceShape.EffectBedrock);

    /// <summary>屏障格：来源形状库名为 Barrier（屏障资源亦常挂基岩标签）。</summary>
    public bool IsBarrier(int x, int y)
    {
        if (!IsInside(x, y))
            return false;

        string libName = GetSourceLibraryName(x, y);
        return !string.IsNullOrEmpty(libName) &&
               string.Equals(libName, "Barrier", System.StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>铁砧不可砸穿的支撑：基岩、屏障或命令方块。</summary>
    public bool IsAnvilIndestructibleSupport(int x, int y) =>
        IsBedrock(x, y) || IsBarrier(x, y) || CommandBlockSpecialEffect.IsCommandBlockCell(this, x, y);

    /// <summary>
    /// 清除指定整行（与消行相同），上方方块不压缩下沉。供测试用。
    /// </summary>
    public void ClearRowsWithoutCompact(HashSet<int> clearSet)
    {
        if (clearSet == null || clearSet.Count == 0 || !_initialized || boardBorder == null)
            return;

        int w = boardBorder.Width;
        int h = boardBorder.Height;
        ClearRowsInPlace(clearSet, w, h);
        RefreshAllLiquidVisuals();
        RefreshTopExposedVisuals();
        RaiseBoardChanged();
    }

    /// <summary>清除棋盘最下方若干整行，不压缩上方行。</summary>
    public void ClearBottomRows(int rowCount)
    {
        if (rowCount <= 0 || !_initialized || boardBorder == null)
            return;

        int h = boardBorder.Height;
        int clearCount = Mathf.Min(rowCount, h);
        if (clearCount <= 0)
            return;

        var clearSet = new HashSet<int>(clearCount);
        for (int y = 0; y < clearCount; y++)
            clearSet.Add(y);

        ClearRowsWithoutCompact(clearSet);
    }

    /// <summary>是否允许消满行（由 GameController 同步）。</summary>
    public bool LineClearEnabled
    {
        get => _lineClearEnabled;
        set => _lineClearEnabled = value;
    }

    /// <summary>
    /// 娑堣锛氬悓涓€甯у唴鎵惧嚭褰撳墠鎵€鏈夋弧琛屼竴骞舵秷闄ゅ苟娌夐檷锛屾矇闄嶅悗鑻ュ啀鎴愯鍒欑户缁紝
    /// 鐩村埌娌℃湁婊¤涓烘锛堜笉鏄秷瀹屼竴琛屽啀闅斿抚绠椾笅涓€琛岋級銆?    /// </summary>
    public int ClearFullLines() => ClearFullLines(out _);

    /// <summary>
    /// 娑堣锛涜嫢浠讳竴琛屽湪娑堥櫎鍓嶆弧瓒炽€岃琛屾柟鍧椾簰涓嶉噸澶嶃€嶏紝<paramref name="clearedUniqueRow"/> 涓?true銆?    /// </summary>
    public int ClearFullLines(out bool clearedUniqueRow)
    {
        clearedUniqueRow = false;
        if (!_lineClearEnabled || !_initialized || _kinds == null || boardBorder == null)
            return 0;

        int totalCleared = 0;
        int guard = 0;
        int maxPasses = boardBorder.Height + 2;

        while (guard++ < maxPasses)
        {
            int cleared = ClearFullLinesOnce(ref clearedUniqueRow);
            if (cleared <= 0)
                break;
            totalCleared += cleared;
        }

        if (totalCleared <= 0)
            return 0;

        RefreshTopExposedVisuals();
        RaiseBoardChanged();

        return totalCleared;
    }

    /// <summary>璇ヨ婊¤涓旇鍏ユ秷琛岀殑姣忔牸鏂瑰潡璐村浘鍧囦笉鐩稿悓銆?/summary>
    public bool RowBlocksAreAllUnique(int rowY)
    {
        if (!IsInside(0, rowY) || boardBorder == null || _kinds == null)
            return false;

        int w = boardBorder.Width;
        var seen = new HashSet<int>(w);
        for (int x = 0; x < w; x++)
        {
            if (!CountsForLineClear(x, rowY))
                return false;

            if (!seen.Add(GetBlockIdentityKey(x, rowY)))
                return false;
        }

        return seen.Count == w;
    }

    /// <summary>消行成就「各行贴图互不重复」用的方块身份贴图（随机羊毛/玻璃按底图区分）。</summary>
    private Sprite ResolveLineClearBlockIdentitySprite(int x, int y)
    {
        if (_sulfurDevouredReleaseData != null && IsInside(x, y))
        {
            SulfurDevouredReleaseData release = _sulfurDevouredReleaseData[x, y];
            if (release.HasData &&
                !IsFluidDevouredRelease(release) &&
                release.BaseSprite != null &&
                !IsSulfurDevourDisplaySprite(release.BaseSprite))
                return release.BaseSprite;
        }

        Sprite fromBase = _baseSprites != null ? _baseSprites[x, y] : null;
        if (fromBase != null && !IsSulfurDevourDisplaySprite(fromBase))
            return fromBase;

        return CaptureDevouredCellDisplaySprite(x, y);
    }

    private int GetBlockIdentityKey(int x, int y)
    {
        Sprite sprite = ResolveLineClearBlockIdentitySprite(x, y);
        if (sprite != null)
            return sprite.GetInstanceID();

        unchecked
        {
            int hash = 17;
            string effectId = GetEffectId(x, y);
            string libraryName = GetSourceLibraryName(x, y);
            if (!string.IsNullOrEmpty(effectId))
                hash = hash * 31 + effectId.GetHashCode();
            if (!string.IsNullOrEmpty(libraryName))
                hash = hash * 31 + libraryName.GetHashCode();
            return hash;
        }
    }

    /// <summary>鍗曟锛氭敹闆嗗綋鍓嶆墍鏈夋弧琛岋紝鍚屼竴鏃跺埢娑堥櫎骞舵矇闄嶏紙涓?RaiseBoardChanged锛夈€?/summary>
    private int ClearFullLinesOnce(ref bool clearedUniqueRow)
    {
        int w = boardBorder.Width;
        int h = boardBorder.Height;
        var fullRows = new List<int>();

        for (int y = 0; y < h; y++)
        {
            bool full = true;
            for (int x = 0; x < w; x++)
            {
                if (!CountsForLineClear(x, y))
                {
                    full = false;
                    break;
                }
            }

            if (full)
                fullRows.Add(y);
        }

        if (fullRows.Count == 0)
            return 0;

        for (int i = 0; i < fullRows.Count; i++)
        {
            if (RowBlocksAreAllUnique(fullRows[i]))
                clearedUniqueRow = true;
        }

        var clearSet = new HashSet<int>(fullRows);
        bool glassDevourLine = RowSetHasGlassDevourCell(clearSet, w);
        bool commandBlockSpawnLine = RowSetHasCommandBlockSpawnCell(clearSet, w);
        bool hasBedrock = BoardHasBedrockOutside(clearSet, w, h);

        if (hasBedrock)
            CompactBoardAfterLineClearWithBedrock(clearSet, w, h);
        else
            CompactBoardAfterLineClear(clearSet, w, h);

        if (glassDevourLine)
            AchievementSystem.Instance?.NotifyGlassDevourLineCleared();
        if (commandBlockSpawnLine)
            AchievementSystem.Instance?.NotifyCommandBlockSpawnLineCleared();

        return fullRows.Count;
    }

    private bool RowSetHasCommandBlockSpawnCell(HashSet<int> clearSet, int w)
    {
        if (clearSet == null || clearSet.Count == 0 || _commandBlockSpawnKeys.Count == 0)
            return false;

        foreach (int y in clearSet)
        {
            for (int x = 0; x < w; x++)
            {
                if (IsCommandBlockSpawnedCell(x, y))
                    return true;
            }
        }

        return false;
    }

    public bool IsCommandBlockSpawnedCell(int x, int y) =>
        IsInside(x, y) && _commandBlockSpawnKeys.Contains(PackBoardCellKey(x, y));

    private static long PackBoardCellKey(int x, int y) =>
        ((long)x << 32) | (uint)y;

    private void MarkCommandBlockSpawnedCell(int x, int y)
    {
        if (IsInside(x, y))
            _commandBlockSpawnKeys.Add(PackBoardCellKey(x, y));
    }

    private void UnmarkCommandBlockSpawnedCell(int x, int y) =>
        _commandBlockSpawnKeys.Remove(PackBoardCellKey(x, y));

    private void RemapCommandBlockSpawnedCell(int fromX, int fromY, int toX, int toY)
    {
        if (!IsCommandBlockSpawnedCell(fromX, fromY))
            return;

        UnmarkCommandBlockSpawnedCell(fromX, fromY);
        MarkCommandBlockSpawnedCell(toX, toY);
    }

    private bool RowSetHasGlassDevourCell(HashSet<int> clearSet, int w)
    {
        if (clearSet == null || clearSet.Count == 0)
            return false;

        foreach (int y in clearSet)
        {
            for (int x = 0; x < w; x++)
            {
                if (IsGlassInDevourState(x, y))
                    return true;

                if (!IsSulfurAlreadyDevouredCell(x, y) || _sulfurDevouredReleaseData == null)
                    continue;

                SulfurDevouredReleaseData release = _sulfurDevouredReleaseData[x, y];
                if (!release.HasData || IsFluidDevouredRelease(release))
                    continue;

                if (release.Kind == BoardCellKind.Glass ||
                    PieceShape.IsGlassEffect(release.EffectId ?? string.Empty))
                    return true;
            }
        }

        return false;
    }

    private bool BoardHasBedrockOutside(HashSet<int> clearSet, int w, int h)
    {
        for (int y = 0; y < h; y++)
        {
            if (clearSet != null && clearSet.Contains(y))
                continue;
            for (int x = 0; x < w; x++)
            {
                if (IsBedrock(x, y))
                    return true;
            }
        }

        return false;
    }

    private void ClearRowsInPlace(HashSet<int> clearSet, int w, int h)
    {
        ClearRowsForLineClear(clearSet, w, h);
    }

    /// <summary>消行清格：清除待消行内所有格子（被吞噬态与普通格相同）。</summary>
    private void ClearRowsForLineClear(HashSet<int> clearSet, int w, int h)
    {
        for (int y = 0; y < h; y++)
        {
            if (!clearSet.Contains(y))
                continue;

            for (int x = 0; x < w; x++)
                ClearCellContentSilent(x, y);
        }
    }

    private static int ResolveLineClearDestY(int sourceY, HashSet<int> clearSet)
    {
        int fall = 0;
        for (int y = 0; y < sourceY; y++)
        {
            if (clearSet.Contains(y))
                fall++;
        }

        return sourceY - fall;
    }

    private void DestroyOrphanedLineClearRenderers(int w, int h)
    {
        if (_renderers != null)
        {
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (_renderers[x, y] == null)
                        continue;
                    Destroy(_renderers[x, y].gameObject);
                    _renderers[x, y] = null;
                }
            }
        }

        if (_waterUnderlayRenderers != null)
        {
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (_waterUnderlayRenderers[x, y] == null)
                        continue;
                    Destroy(_waterUnderlayRenderers[x, y].gameObject);
                    _waterUnderlayRenderers[x, y] = null;
                }
            }
        }

        if (_sulfurDevouredUnderlayRenderers != null)
        {
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (_sulfurDevouredUnderlayRenderers[x, y] == null)
                        continue;
                    Destroy(_sulfurDevouredUnderlayRenderers[x, y].gameObject);
                    _sulfurDevouredUnderlayRenderers[x, y] = null;
                }
            }
        }

        if (_liquidRenderers != null)
        {
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (_liquidRenderers[x, y] == null)
                        continue;
                    Destroy(_liquidRenderers[x, y].gameObject);
                    _liquidRenderers[x, y] = null;
                }
            }
        }

        if (_lavaRenderers != null)
        {
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (_lavaRenderers[x, y] == null)
                        continue;
                    Destroy(_lavaRenderers[x, y].gameObject);
                    _lavaRenderers[x, y] = null;
                }
            }
        }
    }

    /// <summary>鏃犲熀宀╋細鏁磋涓嬪帇锛堝師閫昏緫锛夈€?/summary>
    private void CompactBoardAfterLineClear(HashSet<int> clearSet, int w, int h)
    {
        EnsureSulfurDevouredReleaseData();
        ClearRowsForLineClear(clearSet, w, h);
        BeginCellLockSerialRewrite(w, h);

        var newKinds = new BoardCellKind[w, h];
        var newSolid = new bool[w, h];
        var newCombustible = new bool[w, h];
        var newContainsWater = new bool[w, h];
        var newWaterTints = new Color[w, h];
        var newObsidian = new bool[w, h];
        var newNetherrackFireDoused = new bool[w, h];
        var newPortal = new bool[w, h];
        var newAnimated = new bool[w, h];
        var newBurning = new bool[w, h];
        var newBurnRemain = new float[w, h];
        var newFireLife = new float[w, h];
        var newEffectIds = new string[w, h];
        var newLibNames = new string[w, h];
        var newLibTags = new string[w, h];
        var newBase = new Sprite[w, h];
        var newTop = new Sprite[w, h];
        var newRenderers = new SpriteRenderer[w, h];
        var newWaterUnderlayRenderers = new SpriteRenderer[w, h];
        var newSulfurDevouredUnderlayRenderers = new SpriteRenderer[w, h];
        var newSulfurDevouredReleaseData = new SulfurDevouredReleaseData[w, h];
        var newLiquidAmount = new byte[w, h];
        var newLeafFillProgress = new byte[w, h];
        var newLiquidRenderers = new SpriteRenderer[w, h];
        var newLavaAmount = new byte[w, h];
        var newLavaTints = new Color[w, h];
        var newLavaRenderers = new SpriteRenderer[w, h];
        var occupied = new bool[w, h];

        for (int x = 0; x < w; x++)
        {
            CopyLineClearColumnToBuffers(
                x,
                clearSet,
                w,
                h,
                occupied,
                newKinds, newSolid, newCombustible, newContainsWater, newWaterTints, newObsidian, newNetherrackFireDoused,
                newPortal, newAnimated, newBurning, newBurnRemain, newFireLife,
                newEffectIds, newLibNames, newLibTags, newBase, newTop, newRenderers, newWaterUnderlayRenderers, newSulfurDevouredUnderlayRenderers,
                newSulfurDevouredReleaseData,
                newLiquidAmount, newLeafFillProgress, newLiquidRenderers,
                newLavaAmount, newLavaTints, newLavaRenderers);
        }

        DestroyOrphanedLineClearRenderers(w, h);

        ApplyBoardBuffers(
            newKinds, newSolid, newCombustible, newContainsWater, newWaterTints, newObsidian, newNetherrackFireDoused,
            newPortal, newAnimated, newBurning, newBurnRemain, newFireLife,
            newEffectIds, newLibNames, newLibTags, newBase, newTop, newRenderers, newWaterUnderlayRenderers, newSulfurDevouredUnderlayRenderers,
            newSulfurDevouredReleaseData,
            newLiquidAmount, newLeafFillProgress, newLiquidRenderers,
            newLavaAmount, newLavaTints, newLavaRenderers);
        RefreshTopExposedVisuals();
        RefreshAllLiquidVisuals();
        RefreshAllFluidVisuals(FluidKind.Lava);
    }

    /// <summary>单列消行压缩：上方方块整行下落。</summary>
    private void CopyLineClearColumnToBuffers(
        int x,
        HashSet<int> clearSet,
        int w,
        int h,
        bool[,] occupied,
        BoardCellKind[,] newKinds,
        bool[,] newSolid,
        bool[,] newCombustible,
        bool[,] newContainsWater,
        Color[,] newWaterTints,
        bool[,] newObsidian,
        bool[,] newNetherrackFireDoused,
        bool[,] newPortal,
        bool[,] newAnimated,
        bool[,] newBurning,
        float[,] newBurnRemain,
        float[,] newFireLife,
        string[,] newEffectIds,
        string[,] newLibNames,
        string[,] newLibTags,
        Sprite[,] newBase,
        Sprite[,] newTop,
        SpriteRenderer[,] newRenderers,
        SpriteRenderer[,] newWaterUnderlayRenderers,
        SpriteRenderer[,] newSulfurDevouredUnderlayRenderers,
        SulfurDevouredReleaseData[,] newSulfurDevouredReleaseData,
        byte[,] newLiquidAmount,
        byte[,] newLeafFillProgress,
        SpriteRenderer[,] newLiquidRenderers,
        byte[,] newLavaAmount,
        Color[,] newLavaTints,
        SpriteRenderer[,] newLavaRenderers)
    {
        for (int sourceY = 0; sourceY < h; sourceY++)
        {
            if (_kinds[x, sourceY] == BoardCellKind.Empty && !HasPoolFluidCell(x, sourceY))
                continue;

            int destY = ResolveLineClearDestY(sourceY, clearSet);
            if (destY < 0 || destY >= h)
                continue;

            while (destY < h && occupied[x, destY])
                destY++;

            if (destY >= h)
                continue;

            CopyCellToBuffers(
                x, sourceY, x, destY,
                newKinds, newSolid, newCombustible, newContainsWater, newWaterTints, newObsidian, newNetherrackFireDoused,
                newPortal, newAnimated, newBurning, newBurnRemain, newFireLife,
                newEffectIds, newLibNames, newLibTags, newBase, newTop, newRenderers, newWaterUnderlayRenderers, newSulfurDevouredUnderlayRenderers,
                newSulfurDevouredReleaseData,
                newLiquidAmount, newLeafFillProgress, newLiquidRenderers,
                newLavaAmount, newLavaTints, newLavaRenderers);
            occupied[x, destY] = true;
        }
    }

    private static string SanitizeReleasedEffectId(string effectId)
    {
        if (string.IsNullOrEmpty(effectId) || PieceShape.IsSulfurMonsterEffect(effectId))
            return string.Empty;

        return effectId;
    }

    /// <summary>
    /// 鏈夊熀宀╋細浠嶆寜銆屾暣琛屼笅绉汇€嶈绠楄惤宸紙涓庢棤鍩哄博涓€鑷达級锛屼絾锛?    /// 1) 鍩哄博閽夊湪鍘熼珮搴︼紱
    /// 2) 鍙粺璁°€屾湰鍒椾笅鏂规渶杩戝熀宀┿€嶄箣涓婄殑娑堣鏁帮紝鏁呭熀宀╀笂鏂逛笉浼氳鍩哄博涓嬫柟娑堣鎷戒笅锛?    /// 3) 钀界偣涓嶄細钀藉埌鍩哄博鍙婁互涓嬨€?    /// </summary>
    private void CompactBoardAfterLineClearWithBedrock(HashSet<int> clearSet, int w, int h)
    {
        EnsureSulfurDevouredReleaseData();
        ClearRowsForLineClear(clearSet, w, h);
        BeginCellLockSerialRewrite(w, h);

        var newKinds = new BoardCellKind[w, h];
        var newSolid = new bool[w, h];
        var newCombustible = new bool[w, h];
        var newContainsWater = new bool[w, h];
        var newWaterTints = new Color[w, h];
        var newObsidian = new bool[w, h];
        var newNetherrackFireDoused = new bool[w, h];
        var newPortal = new bool[w, h];
        var newAnimated = new bool[w, h];
        var newBurning = new bool[w, h];
        var newBurnRemain = new float[w, h];
        var newFireLife = new float[w, h];
        var newEffectIds = new string[w, h];
        var newLibNames = new string[w, h];
        var newLibTags = new string[w, h];
        var newBase = new Sprite[w, h];
        var newTop = new Sprite[w, h];
        var newRenderers = new SpriteRenderer[w, h];
        var newWaterUnderlayRenderers = new SpriteRenderer[w, h];
        var newSulfurDevouredUnderlayRenderers = new SpriteRenderer[w, h];
        var newSulfurDevouredReleaseData = new SulfurDevouredReleaseData[w, h];
        var newLiquidAmount = new byte[w, h];
        var newLeafFillProgress = new byte[w, h];
        var newLiquidRenderers = new SpriteRenderer[w, h];
        var newLavaAmount = new byte[w, h];
        var newLavaTints = new Color[w, h];
        var newLavaRenderers = new SpriteRenderer[w, h];
        var occupied = new bool[w, h];

        // 1) 基岩钉在原坐标
        for (int y = 0; y < h; y++)
        {
            if (clearSet.Contains(y))
                continue;
            for (int x = 0; x < w; x++)
            {
                if (!IsBedrock(x, y))
                    continue;

                CopyCellToBuffers(
                    x, y, x, y,
                    newKinds, newSolid, newCombustible, newContainsWater, newWaterTints, newObsidian, newNetherrackFireDoused,
                    newPortal, newAnimated, newBurning, newBurnRemain, newFireLife,
                    newEffectIds, newLibNames, newLibTags, newBase, newTop, newRenderers, newWaterUnderlayRenderers, newSulfurDevouredUnderlayRenderers,
                    newSulfurDevouredReleaseData,
                    newLiquidAmount, newLeafFillProgress, newLiquidRenderers,
                    newLavaAmount, newLavaTints, newLavaRenderers);
                occupied[x, y] = true;
            }
        }

        // 2) 其它格：整行下落，再被本列基岩托住
        for (int y = 0; y < h; y++)
        {
            if (clearSet.Contains(y))
                continue;

            for (int x = 0; x < w; x++)
            {
                if (_kinds[x, y] == BoardCellKind.Empty && !HasPoolFluidCell(x, y))
                    continue;
                if (IsBedrock(x, y))
                    continue;

                int bedrockFloor = FindHighestBedrockBelowInColumn(x, y, clearSet);
                int fall = CountClearedRowsBetween(clearSet, bedrockFloor, y);
                int targetY = y - fall;
                if (targetY <= bedrockFloor)
                    targetY = bedrockFloor + 1;
                if (targetY < 0)
                    targetY = 0;

                while (targetY < h && occupied[x, targetY])
                    targetY++;

                if (targetY >= h)
                {
                    if (_renderers != null && _renderers[x, y] != null)
                    {
                        Destroy(_renderers[x, y].gameObject);
                        _renderers[x, y] = null;
                    }

                    if (_waterUnderlayRenderers != null && _waterUnderlayRenderers[x, y] != null)
                    {
                        Destroy(_waterUnderlayRenderers[x, y].gameObject);
                        _waterUnderlayRenderers[x, y] = null;
                    }

                    if (_sulfurDevouredUnderlayRenderers != null && _sulfurDevouredUnderlayRenderers[x, y] != null)
                    {
                        Destroy(_sulfurDevouredUnderlayRenderers[x, y].gameObject);
                        _sulfurDevouredUnderlayRenderers[x, y] = null;
                    }

                    if (_liquidRenderers != null && _liquidRenderers[x, y] != null)
                    {
                        Destroy(_liquidRenderers[x, y].gameObject);
                        _liquidRenderers[x, y] = null;
                    }

                    continue;
                }

                CopyCellToBuffers(
                    x, y, x, targetY,
                    newKinds, newSolid, newCombustible, newContainsWater, newWaterTints, newObsidian, newNetherrackFireDoused,
                    newPortal, newAnimated, newBurning, newBurnRemain, newFireLife,
                    newEffectIds, newLibNames, newLibTags, newBase, newTop, newRenderers, newWaterUnderlayRenderers, newSulfurDevouredUnderlayRenderers,
                    newSulfurDevouredReleaseData,
                    newLiquidAmount, newLeafFillProgress, newLiquidRenderers,
                    newLavaAmount, newLavaTints, newLavaRenderers);
                occupied[x, targetY] = true;
            }
        }

        DestroyOrphanedLineClearRenderers(w, h);

        ApplyBoardBuffers(
            newKinds, newSolid, newCombustible, newContainsWater, newWaterTints, newObsidian, newNetherrackFireDoused,
            newPortal, newAnimated, newBurning, newBurnRemain, newFireLife,
            newEffectIds, newLibNames, newLibTags, newBase, newTop, newRenderers, newWaterUnderlayRenderers, newSulfurDevouredUnderlayRenderers,
            newSulfurDevouredReleaseData,
            newLiquidAmount, newLeafFillProgress, newLiquidRenderers,
            newLavaAmount, newLavaTints, newLavaRenderers);
        RefreshTopExposedVisuals();
        RefreshAllLiquidVisuals();
        RefreshAllFluidVisuals(FluidKind.Lava);
    }

    /// <summary>鏈垪涓綆浜?cellY 鐨勬渶楂樺熀宀?Y锛涙病鏈夊垯 -1銆?/summary>
    private int FindHighestBedrockBelowInColumn(int x, int cellY, HashSet<int> clearSet)
    {
        int best = -1;
        for (int y = 0; y < cellY; y++)
        {
            if (clearSet != null && clearSet.Contains(y))
                continue;
            if (!IsBedrock(x, y))
                continue;
            if (y > best)
                best = y;
        }

        return best;
    }

    /// <summary>缁熻 (floorExclusive, cellY) 寮€鍖洪棿鍐呰娑堥櫎鐨勮鏁般€?/summary>
    private static int CountClearedRowsBetween(HashSet<int> clearSet, int floorExclusive, int cellY)
    {
        if (clearSet == null || cellY <= floorExclusive + 1)
            return 0;

        int fall = 0;
        for (int y = floorExclusive + 1; y < cellY; y++)
        {
            if (clearSet.Contains(y))
                fall++;
        }

        return fall;
    }

    private void CopyCellToBuffers(
        int fromX,
        int fromY,
        int toX,
        int toY,
        BoardCellKind[,] newKinds,
        bool[,] newSolid,
        bool[,] newCombustible,
        bool[,] newContainsWater,
        Color[,] newWaterTints,
        bool[,] newObsidian,
        bool[,] newNetherrackFireDoused,
        bool[,] newPortal,
        bool[,] newAnimated,
        bool[,] newBurning,
        float[,] newBurnRemain,
        float[,] newFireLife,
        string[,] newEffectIds,
        string[,] newLibNames,
        string[,] newLibTags,
        Sprite[,] newBase,
        Sprite[,] newTop,
        SpriteRenderer[,] newRenderers,
        SpriteRenderer[,] newWaterUnderlayRenderers,
        SpriteRenderer[,] newSulfurDevouredUnderlayRenderers,
        SulfurDevouredReleaseData[,] newSulfurDevouredReleaseData,
        byte[,] newLiquidAmount,
        byte[,] newLeafFillProgress,
        SpriteRenderer[,] newLiquidRenderers,
        byte[,] newLavaAmount,
        Color[,] newLavaTints,
        SpriteRenderer[,] newLavaRenderers)
    {
        newKinds[toX, toY] = _kinds[fromX, fromY];
        newSolid[toX, toY] = _solidEntity != null && _solidEntity[fromX, fromY];
        newCombustible[toX, toY] = _combustible != null && _combustible[fromX, fromY];
        newContainsWater[toX, toY] = _containsWater != null && _containsWater[fromX, fromY];
        newWaterTints[toX, toY] = _waterUnderlayTints != null ? _waterUnderlayTints[fromX, fromY] : default;
        newLiquidAmount[toX, toY] = _liquidAmount != null ? _liquidAmount[fromX, fromY] : (byte)0;
        newLeafFillProgress[toX, toY] = _leafFillProgress != null ? _leafFillProgress[fromX, fromY] : (byte)0;
        newObsidian[toX, toY] = _obsidian != null && _obsidian[fromX, fromY];
        newNetherrackFireDoused[toX, toY] =
            _netherrackFireDoused != null && _netherrackFireDoused[fromX, fromY];
        newPortal[toX, toY] = _portalFill != null && _portalFill[fromX, fromY];
        newAnimated[toX, toY] = _animatedFill != null && _animatedFill[fromX, fromY];
        newBurning[toX, toY] = _burning != null && _burning[fromX, fromY];
        newBurnRemain[toX, toY] = _burnRemain != null ? _burnRemain[fromX, fromY] : 0f;
        newFireLife[toX, toY] = _fireLifeRemain != null ? _fireLifeRemain[fromX, fromY] : 0f;
        string copiedEffectId = _effectIds != null ? _effectIds[fromX, fromY] : null;
        if (!IsSulfurMonsterCell(fromX, fromY))
            copiedEffectId = SanitizeReleasedEffectId(copiedEffectId ?? string.Empty);
        newEffectIds[toX, toY] = copiedEffectId;
        newLibNames[toX, toY] = _sourceLibraryNames != null ? _sourceLibraryNames[fromX, fromY] : null;
        newLibTags[toX, toY] = _sourceLibraryTags != null ? _sourceLibraryTags[fromX, fromY] : null;
        newBase[toX, toY] = _baseSprites != null ? _baseSprites[fromX, fromY] : null;
        newTop[toX, toY] = _topExposedSprites != null ? _topExposedSprites[fromX, fromY] : null;
        RemapCommandBlockSpawnedCell(fromX, fromY, toX, toY);

        SpriteRenderer sr = _renderers != null ? _renderers[fromX, fromY] : null;
        newRenderers[toX, toY] = sr;
        if (sr != null)
        {
            sr.gameObject.name = $"Cell_{toX}_{toY}";
            sr.sortingOrder = 64 - toY;
            sr.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
            RefreshBurnOverlaySorting(sr, toY);

            bool hasMaskedAnim = MaskedSpriteCellVisual.HasMaskedAnimation(sr);
            if (hasMaskedAnim)
            {
                // 蒙版动画格根节点 scale=1、sprite=null；勿按底图重 fit，否则闪白/动画会被拆坏
                sr.transform.localScale = Vector3.one;
                sr.transform.localPosition = boardBorder.CellToLocal(toX, toY);
                MaskedSpriteCellVisual.RefreshSorting(sr);
                MaskedSpriteCellVisual.EnsurePlayfieldTopClip(
                    sr,
                    boardBorder,
                    boardBorder.CellSize);
            }
            else if (_baseSprites != null &&
                     _baseSprites[fromX, fromY] != null &&
                     !IsSulfurMonsterCell(fromX, fromY) &&
                     !(_animatedFill != null && _animatedFill[fromX, fromY]) &&
                     sr.sprite != _baseSprites[fromX, fromY])
            {
                MaskedSpriteCellVisual.Remove(sr);
                sr.sprite = _baseSprites[fromX, fromY];
                FitToCellCenteredAt(sr, boardBorder.CellSize, boardBorder.CellToLocal(toX, toY));
            }
            else
            {
                // 保留 FitToCellCentered 的 pivot 补偿，只下移格心
                Vector3 anchor = boardBorder.CellToLocal(toX, toY);
                if (sr.sprite != null)
                {
                    Vector3 center = sr.sprite.bounds.center;
                    Vector3 scale = sr.transform.localScale;
                    sr.transform.localPosition = anchor + new Vector3(
                        -center.x * scale.x,
                        -center.y * scale.y,
                        0f);
                }
                else
                {
                    sr.transform.localPosition = anchor;
                }
            }

            if (_renderers != null)
                _renderers[fromX, fromY] = null;
        }

        bool containsWater = _containsWater != null && _containsWater[fromX, fromY];
        SpriteRenderer underlaySr = _waterUnderlayRenderers != null ? _waterUnderlayRenderers[fromX, fromY] : null;
        if (containsWater && underlaySr != null)
        {
            newWaterUnderlayRenderers[toX, toY] = underlaySr;
            underlaySr.gameObject.name = $"{WaterFilledCellVisual.UnderlayRootName}_{toX}_{toY}";
            Vector3 cellLocal = boardBorder.CellToLocal(toX, toY);
            WaterFilledCellVisual.SyncUnderlayTransform(
                underlaySr,
                cellLocal,
                64 - toY,
                boardBorder,
                boardBorder.CellSize);
            if (_waterUnderlayRenderers != null)
                _waterUnderlayRenderers[fromX, fromY] = null;
        }
        else if (underlaySr != null)
        {
            Destroy(underlaySr.gameObject);
            if (_waterUnderlayRenderers != null)
                _waterUnderlayRenderers[fromX, fromY] = null;
        }

        SpriteRenderer sulfurUnderlaySr = _sulfurDevouredUnderlayRenderers != null
            ? _sulfurDevouredUnderlayRenderers[fromX, fromY]
            : null;
        bool keepSulfurDevouredUnderlay = sulfurUnderlaySr != null &&
                                          sr != null &&
                                          newKinds[toX, toY] != BoardCellKind.Empty &&
                                          (IsSulfurAlreadyDevouredCell(fromX, fromY) ||
                                           IsGlassInDevourState(fromX, fromY));
        if (keepSulfurDevouredUnderlay)
        {
            newSulfurDevouredUnderlayRenderers[toX, toY] = sulfurUnderlaySr;
            sulfurUnderlaySr.gameObject.name = $"{SulfurDevouredUnderlayVisual.UnderlayRootName}_{toX}_{toY}";
            SulfurDevouredUnderlayVisual.SyncUnderlayTransform(
                sulfurUnderlaySr,
                boardBorder.CellToLocal(toX, toY),
                sr,
                64 - toY,
                boardBorder.CellSize);
            if (_sulfurDevouredUnderlayRenderers != null)
                _sulfurDevouredUnderlayRenderers[fromX, fromY] = null;

            SpritePointFilter.FitToCellCenteredPixelPerfect(
                sr,
                boardBorder.CellSize,
                boardBorder.CellToLocal(toX, toY));
        }
        else if (sulfurUnderlaySr != null)
        {
            Destroy(sulfurUnderlaySr.gameObject);
            if (_sulfurDevouredUnderlayRenderers != null)
                _sulfurDevouredUnderlayRenderers[fromX, fromY] = null;
        }

        if (newSulfurDevouredReleaseData != null && _sulfurDevouredReleaseData != null)
        {
            newSulfurDevouredReleaseData[toX, toY] = _sulfurDevouredReleaseData[fromX, fromY];
            _sulfurDevouredReleaseData[fromX, fromY] = default;
        }

        byte liquidAmount = _liquidAmount != null ? _liquidAmount[fromX, fromY] : (byte)0;
        SpriteRenderer liquidSr = _liquidRenderers != null ? _liquidRenderers[fromX, fromY] : null;
        if (liquidAmount >= WaterRuntime.MinLiquid && liquidSr != null)
        {
            newLiquidRenderers[toX, toY] = liquidSr;
            liquidSr.gameObject.name = $"{WaterLiquidVisual.LiquidRootPrefix}_{toX}_{toY}";
            liquidSr.transform.localPosition = boardBorder.CellToLocal(toX, toY);
            liquidSr.sortingOrder = 64 - toY;
            MaskedSpriteCellVisual.RefreshSorting(liquidSr);
            if (_liquidRenderers != null)
                _liquidRenderers[fromX, fromY] = null;

            float fill01 = liquidAmount / (float)WaterRuntime.MaxLiquid;
            WaterLiquidVisual.EnsureFillDriver(liquidSr, boardBorder.CellSize, fill01, boardBorder, this, toX, toY);
            WaterLiquidVisual.ApplyLiquidFillClip(liquidSr, boardBorder.CellSize, fill01, boardBorder);
        }
        else if (liquidSr != null)
        {
            Destroy(liquidSr.gameObject);
            if (_liquidRenderers != null)
                _liquidRenderers[fromX, fromY] = null;
        }

        EnsureLavaArrays();
        byte lavaAmount = _lavaAmount != null ? _lavaAmount[fromX, fromY] : (byte)0;
        bool destBlocksLava = IsWaterCapableOccupiedAt(newKinds, newEffectIds, toX, toY);
        if (destBlocksLava)
            lavaAmount = 0;

        newLavaAmount[toX, toY] = lavaAmount;
        newLavaTints[toX, toY] = destBlocksLava ? default : (_lavaTints != null ? _lavaTints[fromX, fromY] : default);

        SpriteRenderer lavaSr = _lavaRenderers != null ? _lavaRenderers[fromX, fromY] : null;
        if (lavaAmount >= FluidConstants.MinAmount && lavaSr != null)
        {
            newLavaRenderers[toX, toY] = lavaSr;
            lavaSr.gameObject.name = $"{LavaLiquidVisual.LiquidRootPrefix}_{toX}_{toY}";
            lavaSr.transform.localPosition = boardBorder.CellToLocal(toX, toY);
            lavaSr.sortingOrder = 64 - toY;
            MaskedSpriteCellVisual.RefreshSorting(lavaSr);
            if (_lavaRenderers != null)
                _lavaRenderers[fromX, fromY] = null;

            float lavaFill01 = lavaAmount / (float)FluidConstants.MaxAmount;
            WaterLiquidVisual.EnsureFillDriver(
                lavaSr,
                boardBorder.CellSize,
                lavaFill01,
                boardBorder,
                this,
                toX,
                toY,
                FluidKind.Lava);
            WaterLiquidVisual.ApplyLiquidFillClip(lavaSr, boardBorder.CellSize, lavaFill01, boardBorder);
        }
        else if (lavaSr != null)
        {
            Destroy(lavaSr.gameObject);
            if (_lavaRenderers != null)
                _lavaRenderers[fromX, fromY] = null;
        }

        if (_cellLockSerial != null &&
            _cellLockSerialRewrite != null &&
            fromX >= 0 &&
            fromY >= 0 &&
            fromX < _cellLockSerial.GetLength(0) &&
            fromY < _cellLockSerial.GetLength(1) &&
            toX >= 0 &&
            toY >= 0 &&
            toX < _cellLockSerialRewrite.GetLength(0) &&
            toY < _cellLockSerialRewrite.GetLength(1))
            _cellLockSerialRewrite[toX, toY] = _cellLockSerial[fromX, fromY];
    }

    private static bool IsWaterCapableOccupiedAt(
        BoardCellKind[,] kinds,
        string[,] effectIds,
        int x,
        int y)
    {
        if (kinds == null || effectIds == null)
            return false;

        if (kinds[x, y] == BoardCellKind.Empty || kinds[x, y] == BoardCellKind.Fire)
            return false;

        return PieceShape.IsWaterCapableEffectTag(effectIds[x, y]);
    }

    private void ApplyBoardBuffers(
        BoardCellKind[,] newKinds,
        bool[,] newSolid,
        bool[,] newCombustible,
        bool[,] newContainsWater,
        Color[,] newWaterTints,
        bool[,] newObsidian,
        bool[,] newNetherrackFireDoused,
        bool[,] newPortal,
        bool[,] newAnimated,
        bool[,] newBurning,
        float[,] newBurnRemain,
        float[,] newFireLife,
        string[,] newEffectIds,
        string[,] newLibNames,
        string[,] newLibTags,
        Sprite[,] newBase,
        Sprite[,] newTop,
        SpriteRenderer[,] newRenderers,
        SpriteRenderer[,] newWaterUnderlayRenderers,
        SpriteRenderer[,] newSulfurDevouredUnderlayRenderers,
        SulfurDevouredReleaseData[,] newSulfurDevouredReleaseData,
        byte[,] newLiquidAmount,
        byte[,] newLeafFillProgress,
        SpriteRenderer[,] newLiquidRenderers,
        byte[,] newLavaAmount,
        Color[,] newLavaTints,
        SpriteRenderer[,] newLavaRenderers)
    {
        _kinds = newKinds;
        _solidEntity = newSolid;
        _combustible = newCombustible;
        _containsWater = newContainsWater;
        _waterUnderlayTints = newWaterTints;
        _liquidAmount = newLiquidAmount;
        _leafFillProgress = newLeafFillProgress;
        _obsidian = newObsidian;
        _netherrackFireDoused = newNetherrackFireDoused;
        _portalFill = newPortal;
        _animatedFill = newAnimated;
        _burning = newBurning;
        _burnRemain = newBurnRemain;
        _fireLifeRemain = newFireLife;
        _effectIds = newEffectIds;
        _sourceLibraryNames = newLibNames;
        _sourceLibraryTags = newLibTags;
        _baseSprites = newBase;
        _topExposedSprites = newTop;
        _renderers = newRenderers;
        _waterUnderlayRenderers = newWaterUnderlayRenderers;
        _sulfurDevouredUnderlayRenderers = newSulfurDevouredUnderlayRenderers;
        _sulfurDevouredReleaseData = newSulfurDevouredReleaseData;
        _liquidRenderers = newLiquidRenderers;
        _lavaAmount = newLavaAmount;
        _lavaTints = newLavaTints;
        _lavaRenderers = newLavaRenderers;
        if (_cellLockSerialRewrite != null)
        {
            _cellLockSerial = _cellLockSerialRewrite;
            _cellLockSerialRewrite = null;
        }
    }

    /// <summary>褰撳墠浼犻€侀棬濉厖鏍兼暟閲忋€?/summary>
    public int CountPortalFills()
    {
        if (!_initialized || _portalFill == null || boardBorder == null)
            return 0;

        int w = boardBorder.Width;
        int h = boardBorder.Height;
        int count = 0;
        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++)
            {
                if (_portalFill[x, y])
                    count++;
            }
        }

        return count;
    }

    /// <summary>
    /// 榛戞洔鐭冲皝闂暱鏂瑰舰鍐呴儴锛氬厛娓呬腑闂存柟鍧楋紝鍐嶆暣鐗囧～鍏呯壒娈婃牸锛涙潯浠朵笉婊¤冻鍒欏～鍏呮秷澶便€?    /// 琚垎鐐告姂鍒剁殑灏侀棴鍖哄湪妗嗘媶鎺夊墠涓嶄細閲嶅～锛涘叾瀹冩柊灏侀棴浠嶅彲鐢熸垚銆?    /// </summary>
    public int FillObsidianEnclosedVoids(
        Sprite fillSprite,
        int minWidth,
        int minHeight,
        Sprite[] animFrames = null,
        float animFps = 10f)
    {
        if (!_initialized || _kinds == null || boardBorder == null || fillSprite == null)
            return 0;

        int w = boardBorder.Width;
        int h = boardBorder.Height;
        if (_portalFill == null)
            _portalFill = new bool[w, h];
        if (_animatedFill == null)
            _animatedFill = new bool[w, h];

        bool animate = animFrames != null && animFrames.Length > 1;
        if (animate)
        {
            _fillAnimFrames = animFrames;
            _fillAnimFps = animFps > 0.01f ? animFps : 10f;
        }

        ClearPortalFillsSilent();

        var outside = new bool[w, h];
        var queue = new Queue<Vector2Int>();

        void TryEnqueueOutside(int x, int y)
        {
            if (x < 0 || x >= w || y < 0 || y >= h)
                return;
            if (outside[x, y])
                return;
            if (IsObsidian(x, y))
                return;

            outside[x, y] = true;
            queue.Enqueue(new Vector2Int(x, y));
        }

        for (int x = 0; x < w; x++)
        {
            TryEnqueueOutside(x, 0);
            TryEnqueueOutside(x, h - 1);
        }

        for (int y = 0; y < h; y++)
        {
            TryEnqueueOutside(0, y);
            TryEnqueueOutside(w - 1, y);
        }

        while (queue.Count > 0)
        {
            Vector2Int p = queue.Dequeue();
            TryEnqueueOutside(p.x + 1, p.y);
            TryEnqueueOutside(p.x - 1, p.y);
            TryEnqueueOutside(p.x, p.y + 1);
            TryEnqueueOutside(p.x, p.y - 1);
        }

        // 内部 = 外边界达不到、且不是黑曜石（可含其他方块 / 空格）
        var interior = new bool[w, h];
        bool anyInterior = false;
        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++)
            {
                if (outside[x, y] || IsObsidian(x, y))
                    continue;
                interior[x, y] = true;
                anyInterior = true;
            }
        }

        if (!anyInterior)
        {
            RefreshTopExposedVisuals();
            return 0;
        }

        var visited = new bool[w, h];
        int filled = 0;
        var component = new List<Vector2Int>();
        var candidates = new List<(List<Vector2Int> Cells, PortalRect Rect)>();
        Sprite display = animate && _fillAnimFrames != null && _fillAnimFrame < _fillAnimFrames.Length
            ? _fillAnimFrames[_fillAnimFrame]
            : fillSprite;

        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++)
            {
                if (!interior[x, y] || visited[x, y])
                    continue;

                component.Clear();
                queue.Clear();
                queue.Enqueue(new Vector2Int(x, y));
                visited[x, y] = true;
                int minX = x, maxX = x, minY = y, maxY = y;

                while (queue.Count > 0)
                {
                    Vector2Int p = queue.Dequeue();
                    component.Add(p);
                    if (p.x < minX) minX = p.x;
                    if (p.x > maxX) maxX = p.x;
                    if (p.y < minY) minY = p.y;
                    if (p.y > maxY) maxY = p.y;

                    void Step(int nx, int ny)
                    {
                        if (nx < 0 || nx >= w || ny < 0 || ny >= h)
                            return;
                        if (!interior[nx, ny] || visited[nx, ny])
                            return;
                        visited[nx, ny] = true;
                        queue.Enqueue(new Vector2Int(nx, ny));
                    }

                    Step(p.x + 1, p.y);
                    Step(p.x - 1, p.y);
                    Step(p.x, p.y + 1);
                    Step(p.x, p.y - 1);
                }

                int interiorW = maxX - minX + 1;
                int interiorH = maxY - minY + 1;
                if (interiorW < minWidth || interiorH < minHeight)
                    continue;

                // 必须是实心长方形：无凸、无凹（组件格数 = AABB 面积）
                if (component.Count != interiorW * interiorH)
                    continue;

                candidates.Add((new List<Vector2Int>(component), new PortalRect(minX, maxX, minY, maxY)));
            }
        }

        var stillValid = new HashSet<PortalRect>();
        for (int i = 0; i < candidates.Count; i++)
            stillValid.Add(candidates[i].Rect);
        PruneSuppressedPortalRects(stillValid);

        for (int c = 0; c < candidates.Count; c++)
        {
            PortalRect rect = candidates[c].Rect;
            List<Vector2Int> cells = candidates[c].Cells;

            if (IsPortalEnclosureSuppressed(rect.MinX, rect.MaxX, rect.MinY, rect.MaxY))
            {
                // 琚偢鎶戝埗锛氭竻鎺夋畫鐣欏～鍏咃紝缁濅笉閲嶅～锛堥伩鍏嶃€岀湅璧锋潵娌′簡浣嗕粛鍗犳秷琛屻€嶏級
                for (int i = 0; i < cells.Count; i++)
                {
                    int cx = cells[i].x;
                    int cy = cells[i].y;
                    if (IsPortalFill(cx, cy))
                        ClearCellContentSilent(cx, cy);
                }

                continue;
            }

            // 鍏堟竻闄や腑闂存墍鏈夐潪榛戞洔鐭虫牸锛屽啀鏁寸墖濉厖
            for (int i = 0; i < cells.Count; i++)
            {
                int cx = cells[i].x;
                int cy = cells[i].y;
                ClearCellContentSilent(cx, cy);
            }

            for (int i = 0; i < cells.Count; i++)
            {
                int cx = cells[i].x;
                int cy = cells[i].y;

                _kinds[cx, cy] = BoardCellKind.Solid;
                if (_solidEntity != null)
                    _solidEntity[cx, cy] = true;
                if (_combustible != null)
                    _combustible[cx, cy] = false;
                if (_obsidian != null)
                    _obsidian[cx, cy] = false;
                if (_portalFill != null)
                    _portalFill[cx, cy] = true;
                if (_animatedFill != null)
                    _animatedFill[cx, cy] = animate;
                if (_effectIds != null)
                    _effectIds[cx, cy] = string.Empty;
                if (_baseSprites != null)
                    _baseSprites[cx, cy] = fillSprite;
                if (_topExposedSprites != null)
                    _topExposedSprites[cx, cy] = null;
                SetLockedVisual(cx, cy, display);
                filled++;
            }
        }

        RefreshTopExposedVisuals();
        return filled;
    }

    /// <summary>娓呴櫎鎵€鏈変紶閫侀棬濉厖鏍硷紙涓嶈Е鍙?BoardChanged锛屼緵閲嶇畻/鍏ㄧ鏃朵娇鐢級銆?/summary>
    private void ClearPortalFillsSilent()
    {
        if (!_initialized || _kinds == null || boardBorder == null || _portalFill == null)
            return;

        bool prev = _clearingAllPortalFills;
        _clearingAllPortalFills = true;
        try
        {
            int w = boardBorder.Width;
            int h = boardBorder.Height;
            for (int x = 0; x < w; x++)
            {
                for (int y = 0; y < h; y++)
                {
                    if (!_portalFill[x, y])
                        continue;
                    // 已被硫吞噬的格仍可能带 portal 标记残留；不可整格清掉
                    if (IsSulfurAlreadyDevouredCell(x, y))
                    {
                        _portalFill[x, y] = false;
                        if (_animatedFill != null)
                            _animatedFill[x, y] = false;
                        continue;
                    }

                    ClearCellContentSilent(x, y);
                }
            }
        }
        finally
        {
            _clearingAllPortalFills = prev;
        }
    }

    /// <summary>娓呯┖鍗曟牸鍐呭涓庢樉绀猴紝涓嶈Е鍙?BoardChanged銆?/summary>
    private void ClearCellContentSilent(int x, int y)
    {
        if (!IsInside(x, y) || _kinds == null)
            return;

        if (_kinds[x, y] == BoardCellKind.Fire)
        {
            ClearFireCellPreservingPoolLava(x, y);
            return;
        }

        ClearCellContentSilentCore(x, y);
    }

    /// <summary>清除格内火；池面熔岩（与火同格共存）保留液量。</summary>
    private void ClearFireCellPreservingPoolLava(int x, int y)
    {
        if (!IsInside(x, y) || _kinds == null || _kinds[x, y] != BoardCellKind.Fire)
            return;

        if (!HasLavaForSpecialEffect(x, y))
        {
            ClearCellContentSilentCore(x, y);
            return;
        }

        _kinds[x, y] = BoardCellKind.Empty;
        if (_solidEntity != null)
            _solidEntity[x, y] = false;
        if (_combustible != null)
            _combustible[x, y] = false;
        if (_obsidian != null)
            _obsidian[x, y] = false;
        if (_portalFill != null)
            _portalFill[x, y] = false;
        if (_animatedFill != null)
            _animatedFill[x, y] = false;
        if (_effectIds != null)
            _effectIds[x, y] = null;
        if (_sourceLibraryNames != null)
            _sourceLibraryNames[x, y] = null;
        if (_sourceLibraryTags != null)
            _sourceLibraryTags[x, y] = null;
        if (_baseSprites != null)
            _baseSprites[x, y] = null;
        if (_topExposedSprites != null)
            _topExposedSprites[x, y] = null;
        if (_fireLifeRemain != null)
            _fireLifeRemain[x, y] = 0f;

        if (_renderers != null && _renderers[x, y] != null)
        {
            WaterFilledCellVisual.RemoveLegacyChildUnderlay(_renderers[x, y].transform);
            Destroy(_renderers[x, y].gameObject);
            _renderers[x, y] = null;
        }

        RefreshFluidCellVisual(FluidKind.Lava, x, y);

        FireProfile profile = ResolveActiveFireProfile();
        if (profile != null)
        {
            int belowY = y - 1;
            if (IsInside(x, belowY))
                SyncBurnOverlayVisibility(x, belowY, profile);
        }
    }

    private void ClearCellContentSilentCore(int x, int y)
    {
        if (!IsInside(x, y) || _kinds == null)
            return;

        BoardCellKind previousKind = _kinds[x, y];

        // 非火焰内容消失时，正上方的火焰格一并清除（叠火层不算火焰格）
        bool clearedSupport =
            previousKind != BoardCellKind.Empty &&
            previousKind != BoardCellKind.Fire;

        _kinds[x, y] = BoardCellKind.Empty;
        if (_solidEntity != null)
            _solidEntity[x, y] = false;
        if (_combustible != null)
            _combustible[x, y] = false;
        if (_containsWater != null)
            _containsWater[x, y] = false;
        if (_waterUnderlayTints != null)
            _waterUnderlayTints[x, y] = default;
        if (_portalFill != null)
            _portalFill[x, y] = false;
        if (_animatedFill != null)
            _animatedFill[x, y] = false;
        UnmarkCommandBlockSpawnedCell(x, y);
        if (_obsidian != null)
            _obsidian[x, y] = false;
        if (_netherrackFireDoused != null)
            _netherrackFireDoused[x, y] = false;
        if (_burning != null)
            _burning[x, y] = false;
        if (_burnRemain != null)
            _burnRemain[x, y] = 0f;
        if (_fireLifeRemain != null)
            _fireLifeRemain[x, y] = 0f;
        if (_effectIds != null)
            _effectIds[x, y] = null;
        if (_cellLockSerial != null && IsInside(x, y))
            _cellLockSerial[x, y] = 0;
        if (_sourceLibraryNames != null)
            _sourceLibraryNames[x, y] = null;
        if (_sourceLibraryTags != null)
            _sourceLibraryTags[x, y] = null;
        if (_baseSprites != null)
            _baseSprites[x, y] = null;
        if (_topExposedSprites != null)
            _topExposedSprites[x, y] = null;

        ClearSulfurDevouredReleaseData(x, y);

        ClearLiquidSilent(x, y);
        ClearFluidSilent(FluidKind.Lava, x, y);

        if (_renderers != null && _renderers[x, y] != null)
        {
            WaterFilledCellVisual.RemoveLegacyChildUnderlay(_renderers[x, y].transform);
            DestroyCellVisualImmediate(_renderers[x, y].gameObject);
            _renderers[x, y] = null;
        }

        if (_waterUnderlayRenderers != null && _waterUnderlayRenderers[x, y] != null)
        {
            DestroyCellVisualImmediate(_waterUnderlayRenderers[x, y].gameObject);
            _waterUnderlayRenderers[x, y] = null;
        }

        ClearSulfurDevouredUnderlay(x, y);

        if (_redstoneLampWasPowered != null)
            _redstoneLampWasPowered[x, y] = false;

        MarkSilentClearDirtyCell(x, y);

        if (clearedSupport)
        {
            int ax = x;
            int ay = y + 1;
            if (IsInside(ax, ay) && _kinds[ax, ay] == BoardCellKind.Fire)
                ClearCellContentSilent(ax, ay);

            WakeAfterSupportCleared(x, y);
        }

        if (previousKind == BoardCellKind.Fire)
        {
            FireProfile profile = ResolveActiveFireProfile();
            if (profile != null)
            {
                int belowY = y - 1;
                if (IsInside(x, belowY))
                    SyncBurnOverlayVisibility(x, belowY, profile);
            }
        }
    }

    /// <summary>
    /// 地狱岩自然上方生火：上方无固体/玻璃时在正上方刷空格火。
    /// 不清除「着火可燃块」上方生成的火。不触发 BoardChanged。
    /// 被水浇灭过的地狱岩不再自燃；雨天仍可燃烧（雨不浇灭地狱岩火）。
    /// </summary>
    public void RefreshNetherrackFires(NetherrackSpecialEffect effect)
    {
        if (effect == null || !_initialized || _kinds == null || boardBorder == null)
            return;

        int w = boardBorder.Width;
        int h = boardBorder.Height;

        // 仅清除下方已空的孤儿火（保留地狱岩 / 可燃块上方有效火焰）
        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++)
            {
                if (_kinds[x, y] != BoardCellKind.Fire)
                    continue;

                if (HasLavaForSpecialEffect(x, y))
                {
                    ClearFireCellPreservingPoolLava(x, y);
                    continue;
                }

                int belowY = y - 1;
                if (!HasFireSupportBelow(x, belowY) && !SupportsPersistentFireBelow(x, belowY))
                    ClearCellContentSilent(x, y);
            }
        }

        Sprite[] frames = effect.GetFireFrames();
        if (frames == null || frames.Length == 0)
            return;

        ApplyFireVisualProfile(frames, effect.FireAnimFps);
        Sprite first = frames[0];
        string tag = effect.FireTag;

        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++)
            {
                if (!HasEffectTag(x, y, PieceShape.EffectNetherrack))
                    continue;

                int ax = x;
                int ay = y + 1;
                if (!IsInside(ax, ay))
                    continue;

                if (IsNetherrackFireDoused(x, y))
                {
                    if (_kinds[ax, ay] == BoardCellKind.Fire)
                        ClearCellContentSilent(ax, ay);
                    continue;
                }

                if (CellHasFluidBlockingFireBlock(ax, ay))
                {
                    if (GetFluidAmount(FluidKind.Water, ax, ay) >= FluidConstants.MinAmount)
                        SetNetherrackFireDoused(x, y);
                    if (_kinds[ax, ay] == BoardCellKind.Fire)
                        ClearCellContentSilent(ax, ay);
                    continue;
                }

                if (_kinds[ax, ay] == BoardCellKind.Solid ||
                    _kinds[ax, ay] == BoardCellKind.Glass ||
                    IsGlass(ax, ay))
                {
                    if (_kinds[ax, ay] == BoardCellKind.Fire)
                        ClearCellContentSilent(ax, ay);
                    continue;
                }

                if (_kinds[ax, ay] != BoardCellKind.Fire &&
                    HasFireSupportBelow(ax, ay - 1))
                {
                    PlaceFireSilent(ax, ay, first, tag, immortal: true);
                }
            }
        }
    }

    /// <summary>水熄灭地狱岩正上方火焰时，标记该地狱岩不再自燃。</summary>
    private void MarkNetherrackDousedIfFireAboveNetherrack(int fireX, int fireY)
    {
        int belowY = fireY - 1;
        if (!IsInside(fireX, belowY))
            return;
        if (!HasEffectTag(fireX, belowY, PieceShape.EffectNetherrack))
            return;

        SetNetherrackFireDoused(fireX, belowY);
    }

    private void SetNetherrackFireDoused(int x, int y)
    {
        if (!IsInside(x, y) || _netherrackFireDoused == null)
            return;
        if (!HasEffectTag(x, y, PieceShape.EffectNetherrack))
            return;

        _netherrackFireDoused[x, y] = true;
    }

    private bool IsNetherrackFireDoused(int x, int y) =>
        IsInside(x, y) && _netherrackFireDoused != null && _netherrackFireDoused[x, y];

    public void ApplyFireVisualProfile(Sprite[] frames, float fps)
    {
        if (frames == null || frames.Length == 0)
            return;
        _fireAnimFrames = frames;
        _fireAnimFps = fps > 0.01f ? fps : 10f;
    }

    public void BindFireProfile(FireProfile profile)
    {
        if (profile == null)
            return;

        _boundFireProfile = profile;
        ApplyFireVisualProfile(profile.GetFireFrames(), profile.FireAnimFps);
    }

    public void EnsureFireRuntime(FireProfile profile)
    {
        if (profile == null)
            return;

        BindFireProfile(profile);

        var runtime = GetComponent<FireRuntime>();
        if (runtime == null)
            runtime = gameObject.AddComponent<FireRuntime>();
        runtime.Bind(this, profile);
    }

    private FireProfile ResolveActiveFireProfile()
    {
        if (_boundFireProfile != null)
            return _boundFireProfile;

        var runtime = GetComponent<FireRuntime>();
        return runtime != null ? runtime.Profile : null;
    }

    /// <summary>
    /// 鏀剧疆闈炲疄浣撴爲鍙讹紙鍥轰綋鏄剧ず/娑堣锛屼絾涓嶆爣璁颁负瀹炰綋鏂瑰潡锛夈€?    /// 鍙啓鍏ョ┖鏍硷紝涔熷彲瑕嗙洊鐏劙銆?    /// </summary>
    public void PlaceNonSolidLeaf(int x, int y, Sprite sprite, string effectTag, string sourceLibraryName = null)
    {
        if (!IsInside(x, y) || sprite == null || _kinds == null)
            return;

        DisplaceAndClearLavaForSolidLock(x, y);

        BoardCellKind kind = _kinds[x, y];
        bool hasLiquid = GetLiquidAmount(x, y) >= WaterRuntime.MinLiquid;
        if (kind != BoardCellKind.Empty && kind != BoardCellKind.Fire && !hasLiquid && !IsLeafCell(x, y))
            return;

        if (!_initialized)
            Initialize();
        EnsureLockedRoot();

        byte savedLiquid = GetLiquidAmount(x, y);
        Color savedTint = default;
        if (savedLiquid >= WaterRuntime.MinLiquid &&
            !TryReadLiquidCellTint(x, y, out savedTint))
        {
            savedTint = ResolveWaterUnderlayTint(x, y);
        }

        if (kind == BoardCellKind.Fire)
        {
            ClearCellContentSilent(x, y);
            savedLiquid = 0;
        }
        else if (kind == BoardCellKind.Empty && savedLiquid >= WaterRuntime.MinLiquid)
        {
            if (_renderers != null && _renderers[x, y] != null)
            {
                Destroy(_renderers[x, y].gameObject);
                _renderers[x, y] = null;
            }
        }
        else if (kind != BoardCellKind.Empty)
        {
            return;
        }

        _kinds[x, y] = BoardCellKind.Solid;
        if (_solidEntity != null)
            _solidEntity[x, y] = false;
        if (_containsWater != null)
            _containsWater[x, y] = false;
        if (_combustible != null)
            _combustible[x, y] = savedLiquid < WaterRuntime.MinLiquid;
        if (_obsidian != null)
            _obsidian[x, y] = false;
        if (_portalFill != null)
            _portalFill[x, y] = false;
        if (_animatedFill != null)
            _animatedFill[x, y] = false;
        if (_burning != null)
            _burning[x, y] = false;
        if (_burnRemain != null)
            _burnRemain[x, y] = 0f;
        if (_effectIds != null)
            _effectIds[x, y] = effectTag ?? PieceShape.EffectLeaf;
        if (_sourceLibraryNames != null)
            _sourceLibraryNames[x, y] = sourceLibraryName ?? string.Empty;
        if (_sourceLibraryTags != null)
            _sourceLibraryTags[x, y] = string.Empty;
        if (_baseSprites != null)
            _baseSprites[x, y] = sprite;
        if (_topExposedSprites != null)
            _topExposedSprites[x, y] = null;

        SetLockedVisual(x, y, sprite);

        DisplaceAndClearLavaForSolidLock(x, y);

        if (savedLiquid >= WaterRuntime.MinLiquid)
        {
            if (_liquidAmount != null)
                _liquidAmount[x, y] = savedLiquid;
            if (_waterUnderlayTints != null)
                _waterUnderlayTints[x, y] = savedTint;
            RefreshLiquidCellVisual(x, y);
        }
    }

    public bool PlaceFireFromProfile(int x, int y, FireProfile profile)
    {
        if (profile == null)
            return false;

        Sprite[] frames = profile.GetFireFrames();
        if (frames == null || frames.Length == 0)
            return false;

        ApplyFireVisualProfile(frames, profile.FireAnimFps);
        if (!IsInside(x, y) || _kinds == null)
            return false;
        if (_kinds[x, y] != BoardCellKind.Empty && _kinds[x, y] != BoardCellKind.Fire)
            return false;

        if (CellHasFluidBlockingFireBlock(x, y))
            return false;

        if (!CanPlaceFireOnLavaSurface(x, y))
            return false;

        bool persistentBelow = SupportsPersistentFireBelow(x, y - 1);
        float life = persistentBelow ? -1f : profile.RollFireLifeDuration();
        PlaceFireSilent(x, y, frames[0], profile.FireTag, immortal: persistentBelow, lifeSeconds: life);
        if (_kinds[x, y] == BoardCellKind.Fire)
        {
            if (persistentBelow)
                TryIgnitePersistentFireSupport(x, y, profile);
            TrySpreadIgnitionFromSource(x, y, profile);
            int belowY = y - 1;
            if (IsInside(x, belowY) && IsBurning(x, belowY))
                ClearBurnOverlay(x, belowY);
        }

        return _kinds[x, y] == BoardCellKind.Fire;
    }

    /// <summary>地狱岩或可燃块可「托住」空格火不因超时熄灭；熔岩池不托火。</summary>
    private bool SupportsPersistentFireBelow(int belowX, int belowY)
    {
        if (!IsInside(belowX, belowY) || _kinds == null)
            return false;

        if (_kinds[belowX, belowY] == BoardCellKind.Empty ||
            _kinds[belowX, belowY] == BoardCellKind.Fire)
            return false;
        if (HasEffectTag(belowX, belowY, PieceShape.EffectNetherrack))
            return !IsNetherrackFireDoused(belowX, belowY);
        return IsCombustible(belowX, belowY);
    }

    /// <summary>永续火焰下方为可燃格（含干燥树叶）时，确保其进入燃烧倒计时。</summary>
    private void TryIgnitePersistentFireSupport(int fireX, int fireY, FireProfile profile)
    {
        if (profile == null)
            return;

        int belowY = fireY - 1;
        if (!IsInside(fireX, belowY))
            return;
        if (!SupportsPersistentFireBelow(fireX, belowY))
            return;

        IgniteCombustible(fireX, belowY, profile);
    }

    private void PlaceFireSilent(
        int x,
        int y,
        Sprite sprite,
        string effectTag,
        bool immortal = false,
        float lifeSeconds = 0f)
    {
        if (!IsInside(x, y) || sprite == null)
            return;

        // 覆盖空格或旧火焰
        if (_kinds[x, y] != BoardCellKind.Empty && _kinds[x, y] != BoardCellKind.Fire)
            return;

        if (!CanPlaceFireOnLavaSurface(x, y))
            return;

        if (_kinds[x, y] == BoardCellKind.Fire)
            ClearFireCellPreservingPoolLava(x, y);

        EnsureLockedRoot();
        _kinds[x, y] = BoardCellKind.Fire;
        if (_solidEntity != null)
            _solidEntity[x, y] = false;
        if (_combustible != null)
            _combustible[x, y] = false;
        if (_obsidian != null)
            _obsidian[x, y] = false;
        if (_portalFill != null)
            _portalFill[x, y] = false;
        if (_animatedFill != null)
            _animatedFill[x, y] = false;
        if (_effectIds != null)
            _effectIds[x, y] = effectTag ?? PieceShape.EffectFire;
        if (_sourceLibraryNames != null)
            _sourceLibraryNames[x, y] = string.Empty;
        if (_sourceLibraryTags != null)
            _sourceLibraryTags[x, y] = string.Empty;
        if (_baseSprites != null)
            _baseSprites[x, y] = sprite;
        if (_topExposedSprites != null)
            _topExposedSprites[x, y] = null;
        if (_fireLifeRemain != null)
            _fireLifeRemain[x, y] = immortal ? -1f : Mathf.Max(0.05f, lifeSeconds);

        SetLockedVisual(x, y, sprite);
        if (_renderers[x, y] != null)
            _renderers[x, y].sortingOrder = 70 - y; // 鐣ラ珮浜庢櫘閫氶攣瀹氭牸

        int belowY = y - 1;
        if (IsInside(x, belowY) && IsBurning(x, belowY))
            ClearBurnOverlay(x, belowY);
    }

    public bool IsCombustible(int x, int y)
    {
        if (!IsInside(x, y) || _combustible == null)
            return false;

        if (IsSulfurAlreadyDevouredCell(x, y))
            return false;

        // 仿 MC 雨打露天：每列最上方方块临时不可燃
        if (IsRainExposedColumnTop(x, y))
            return false;

        if (IsLeafCell(x, y))
            return GetLiquidAmount(x, y) < WaterRuntime.MinLiquid;

        return _combustible[x, y];
    }

    /// <summary>
    /// 雨天时，每列最高的实体方块视为露天（仿 MC canSeeSky），临时不可燃并熄灭其上火焰。
    /// 地狱岩正上方火焰例外：雨天仍可燃烧（未被水永久浇灭时）。
    /// </summary>
    public bool TickRainExposedColumnTops()
    {
        if (!_initialized || boardBorder == null || _kinds == null)
            return false;
        if (!IsVisuallyRainingNow())
            return false;

        int w = boardBorder.Width;
        int h = boardBorder.Height;
        bool changed = false;

        for (int x = 0; x < w; x++)
        {
            if (!TryGetColumnTopBlockY(x, h, out int topY))
                continue;

            // 露天空格火：顶格正上方的火焰格也应被雨熄灭（仿 MC 雨淋火）
            // 地狱岩火除外：雨浇不灭（水浇灭仍走永久 doused）
            int aboveY = topY + 1;
            if (IsInside(x, aboveY) &&
                _kinds[x, aboveY] == BoardCellKind.Fire &&
                !IsRainImmuneNetherrackFireSupport(x, topY))
            {
                ClearCellContentSilent(x, aboveY);
                changed = true;
            }

            if (IsBurning(x, topY))
            {
                Extinguish(x, topY);
                changed = true;
            }
        }

        return changed;
    }

    /// <summary>未永久浇灭的地狱岩：雨天仍可托住正上方火焰。</summary>
    private bool IsRainImmuneNetherrackFireSupport(int x, int y) =>
        HasEffectTag(x, y, PieceShape.EffectNetherrack) && !IsNetherrackFireDoused(x, y);

    /// <summary>该格是否为当前列最上方的方块（雨天露天判定）。</summary>
    public bool IsRainExposedColumnTop(int x, int y)
    {
        if (!IsInside(x, y) || !IsVisuallyRainingNow())
            return false;
        if (!IsColumnBlockCell(x, y))
            return false;

        int h = boardBorder != null ? boardBorder.Height : 0;
        for (int yy = y + 1; yy < h; yy++)
        {
            if (IsColumnBlockCell(x, yy))
                return false;
        }

        return true;
    }

    private bool TryGetColumnTopBlockY(int x, int height, out int topY)
    {
        topY = -1;
        for (int y = height - 1; y >= 0; y--)
        {
            if (!IsColumnBlockCell(x, y))
                continue;
            topY = y;
            return true;
        }

        return false;
    }

    private bool IsColumnBlockCell(int x, int y)
    {
        if (!IsInside(x, y) || _kinds == null)
            return false;
        BoardCellKind kind = _kinds[x, y];
        if (kind == BoardCellKind.Empty || kind == BoardCellKind.Fire)
            return false;
        return true;
    }

    private bool IsVisuallyRainingNow()
    {
        if (_weatherRuntime == null)
            _weatherRuntime = FindObjectOfType<WeatherRuntime>();
        if (_weatherRuntime == null)
            _weatherRuntime = WeatherRuntime.EnsureInScene(boardBorder);
        return _weatherRuntime != null && _weatherRuntime.IsVisuallyRaining;
    }

    public bool IsBurning(int x, int y)
    {
        if (!IsInside(x, y) || _burning == null || !_burning[x, y])
            return false;

        if (_kinds == null)
            return false;

        // 空气格 / 火焰格不算着火状态（仅固体可燃块）
        if (_kinds[x, y] == BoardCellKind.Empty || _kinds[x, y] == BoardCellKind.Fire)
        {
            Extinguish(x, y);
            return false;
        }

        return true;
    }

    public bool IgniteCombustible(int x, int y, FireProfile profile)
    {
        if (profile == null || !IsCombustible(x, y) || IsBurning(x, y))
            return false;
        if (_kinds == null || _kinds[x, y] == BoardCellKind.Empty || _kinds[x, y] == BoardCellKind.Fire)
            return false;

        if (_burning == null || _burnRemain == null)
            return false;

        if (IsLeafCell(x, y) && _combustible != null)
            _combustible[x, y] = GetLiquidAmount(x, y) < WaterRuntime.MinLiquid;

        _burning[x, y] = true;
        _burnRemain[x, y] = profile.RollBurnDuration(IsLeafCell(x, y));
        ApplyFireVisualProfile(profile.GetFireFrames(), profile.FireAnimFps);
        SyncBurnOverlayVisibility(x, y, profile);
        return true;
    }

    public void Extinguish(int x, int y)
    {
        if (!IsInside(x, y))
            return;
        if (_burning != null)
            _burning[x, y] = false;
        if (_burnRemain != null)
            _burnRemain[x, y] = 0f;
        ClearBurnOverlay(x, y);
    }

    /// <summary>清除空气格 / 火焰格上残留的着火标记。</summary>
    private void ClearBurningOnAirCells()
    {
        if (!_initialized || _burning == null || _kinds == null || boardBorder == null)
            return;

        int w = boardBorder.Width;
        int h = boardBorder.Height;
        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++)
            {
                if (!_burning[x, y])
                    continue;

                if (_kinds[x, y] == BoardCellKind.Empty || _kinds[x, y] == BoardCellKind.Fire)
                    Extinguish(x, y);
            }
        }
    }

    /// <summary>鐑ф瘉锛氭竻闄ゅ彲鐕冨潡鍙婄噧鐑ф爣璁帮紝涓嶈蛋閿欒浼犻€侀棬閫昏緫銆?/summary>
    public void ClearBurningCell(int x, int y)
    {
        if (!IsInside(x, y))
            return;
        Extinguish(x, y);
        // ClearCellContentSilent 会连带清除正上方火焰格
        ClearCellContentSilent(x, y);
    }

    /// <summary>鐑ф瘉鍊掕鏃躲€傝繑鍥炴湰甯ц鐑ф瘉鐨勬柟鍧楁暟閲忋€?/summary>
    public int TickBurnCountdowns(float dt)
    {
        if (!_initialized || _burning == null || _burnRemain == null || boardBorder == null)
            return 0;

        ClearBurningOnAirCells();

        int burnedCount = 0;
        int w = boardBorder.Width;
        int h = boardBorder.Height;
        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++)
            {
                if (!_burning[x, y])
                    continue;

                _burnRemain[x, y] -= dt;
                if (_burnRemain[x, y] > 0f)
                    continue;

                ClearBurningCell(x, y);
                burnedCount++;
            }
        }

        return burnedCount;
    }

    /// <summary>
    /// 绌烘牸鐏細涓嬫柟宸茬┖鍒欑珛鍗崇唲鐏紱涓嬫柟涓轰笉鍙噧锛堜笖闈炲湴鐙卞博锛夋椂鍊掕鏃剁唲鐏紱鍙噧/鍦扮嫳宀╂墭浣忓垯涓嶈秴鏃躲€?    /// </summary>
    public bool TickFireLifeCountdowns(float dt, FireProfile profile)
    {
        if (!_initialized || _kinds == null || _fireLifeRemain == null || boardBorder == null)
            return false;

        bool anyCleared = false;
        int w = boardBorder.Width;
        int h = boardBorder.Height;
        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++)
            {
                if (_kinds[x, y] != BoardCellKind.Fire)
                    continue;

                // 火与岩浆同格：灭火保留熔岩（不永续托火）
                if (HasLavaForSpecialEffect(x, y))
                {
                    ClearFireCellPreservingPoolLava(x, y);
                    anyCleared = true;
                    continue;
                }

                int belowY = y - 1;
                if (SupportsPersistentFireBelow(x, belowY))
                {
                    _fireLifeRemain[x, y] = -1f;
                    TryIgnitePersistentFireSupport(x, y, profile);
                    continue;
                }

                if (!HasFireSupportBelow(x, belowY))
                {
                    ClearCellContentSilent(x, y);
                    anyCleared = true;
                    continue;
                }

                // 下方变为不可燃：若此前为永续，开始随机倒计时
                if (_fireLifeRemain[x, y] < 0f)
                {
                    _fireLifeRemain[x, y] = profile != null
                        ? profile.RollFireLifeDuration()
                        : 5f;
                }

                _fireLifeRemain[x, y] -= dt;
                if (_fireLifeRemain[x, y] > 0f)
                    continue;

                ClearCellContentSilent(x, y);
                anyCleared = true;
            }
        }

        return anyCleared;
    }

    /// <summary>
    /// 鐏劙鐐圭噧鑼冨洿锛堢浉瀵圭伀婧愶級锛氳嚜韬€佸乏銆佸彸銆佷笅銆佸乏涓娿€佷笂銆佸彸涓娿€?    /// 瀵硅棰濆锛氭涓?姝ｅ彸鎸″彸涓婏紱姝ｄ笂+姝ｅ乏鎸″乏涓娿€?    /// </summary>
    private static readonly Vector2Int[] FireSpreadOffsets =
    {
        new Vector2Int(0, 0),
        new Vector2Int(-1, 0),
        new Vector2Int(1, 0),
        new Vector2Int(0, -1),
        new Vector2Int(-1, 1),
        new Vector2Int(0, 1),
        new Vector2Int(1, 1),
    };

    /// <summary>绌烘牸鐏笌鐕冪儳鏍煎悜涓冩牸鍐呭彲鐕冩牸浼犳挱鐐圭噧銆傝繑鍥炴湰 tick 鏂扮潃鐏殑鏂瑰潡鏁般€?/summary>
    public int TickFireSpread(FireProfile profile)
    {
        if (profile == null || !_initialized || _kinds == null || boardBorder == null)
            return 0;

        if (profile.SpreadChancePerCell <= 0f)
            return 0;

        ClearBurningOnAirCells();

        int w = boardBorder.Width;
        int h = boardBorder.Height;
        var sources = new List<Vector2Int>();
        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++)
            {
                if (_kinds[x, y] == BoardCellKind.Fire || IsBurning(x, y))
                    sources.Add(new Vector2Int(x, y));
            }
        }

        int ignitedCount = 0;
        for (int i = 0; i < sources.Count; i++)
            ignitedCount += TrySpreadIgnitionFromSource(sources[i].x, sources[i].y, profile);

        return ignitedCount;
    }

    /// <summary>从火源/燃烧格向七格范围尝试点燃可燃物。</summary>
    private int TrySpreadIgnitionFromSource(int sx, int sy, FireProfile profile)
    {
        if (profile == null)
            return 0;

        float chance = Mathf.Clamp01(profile.SpreadChancePerCell);
        if (chance <= 0f)
            return 0;

        bool blockUpperLeft = BlocksUpperLeftFireIgnition(sx, sy);
        bool blockUpperRight = BlocksUpperRightFireIgnition(sx, sy);
        int ignitedCount = 0;

        for (int o = 0; o < FireSpreadOffsets.Length; o++)
        {
            int dx = FireSpreadOffsets[o].x;
            int dy = FireSpreadOffsets[o].y;
            if (dx == 0 && dy == 0)
                continue;
            if (dx == -1 && dy == 1 && blockUpperLeft)
                continue;
            if (dx == 1 && dy == 1 && blockUpperRight)
                continue;

            int tx = sx + dx;
            int ty = sy + dy;
            if (!IsCombustible(tx, ty) || IsBurning(tx, ty))
                continue;
            if (Random.value > chance)
                continue;

            if (IgniteCombustible(tx, ty, profile))
                ignitedCount++;
        }

        return ignitedCount;
    }

    /// <summary>鐏簮姝ｄ笂涓庢宸﹂兘鏄笉鍙噧鏂瑰潡鏃讹紝鎸″乏涓婅鐐圭噧銆?/summary>
    private bool BlocksUpperLeftFireIgnition(int fireX, int fireY) =>
        IsNonCombustibleBlock(fireX, fireY + 1) &&
        IsNonCombustibleBlock(fireX - 1, fireY);

    /// <summary>鐏簮姝ｄ笂涓庢鍙抽兘鏄笉鍙噧鏂瑰潡鏃讹紝鎸″彸涓婅鐐圭噧銆?/summary>
    private bool BlocksUpperRightFireIgnition(int fireX, int fireY) =>
        IsNonCombustibleBlock(fireX, fireY + 1) &&
        IsNonCombustibleBlock(fireX + 1, fireY);

    /// <summary>鍗犳牸涓斾笉鍙噧锛堢┖/鐏劙涓嶇畻鎸¤矾鏂瑰潡锛夈€?/summary>
    private bool IsNonCombustibleBlock(int x, int y)
    {
        if (!IsInside(x, y) || _kinds == null)
            return false;
        if (_kinds[x, y] == BoardCellKind.Empty || _kinds[x, y] == BoardCellKind.Fire)
            return false;
        return !IsCombustible(x, y);
    }

    /// <summary>
    /// 鍙噧鍧椾笂鏂圭敓鐏細浠呭綋鑷韩宸茬潃鐏椂锛屾涓婃柟涓虹┖鎵嶆湁姒傜巼鏀剧┖鏍肩伀銆?    /// 鑷劧涓婃柟鐢熺伀鍙敱鍦扮嫳宀?RefreshNetherrackFires 璐熻矗銆?    /// </summary>
    public bool TickCombustibleSpawnFireAbove(FireProfile profile)
    {
        if (profile == null || !_initialized || _kinds == null || boardBorder == null)
            return false;

        float chance = Mathf.Clamp01(profile.SpawnAboveChance);
        if (chance <= 0f)
            return false;

        Sprite[] frames = profile.GetFireFrames();
        if (frames == null || frames.Length == 0)
            return false;

        bool any = false;
        int w = boardBorder.Width;
        int h = boardBorder.Height;
        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++)
            {
                if (!IsCombustible(x, y) || !IsBurning(x, y))
                    continue;

                int ax = x;
                int ay = y + 1;
                if (!IsInside(ax, ay))
                    continue;
                if (_kinds[ax, ay] != BoardCellKind.Empty)
                    continue;
                if (Random.value > chance)
                    continue;

                if (PlaceFireFromProfile(ax, ay, profile))
                    any = true;
            }
        }

        return any;
    }

    private const string BurnOverlayName = "BurnFire";

    private bool HasAirFireAbove(int x, int y) =>
        IsInside(x, y + 1) && _kinds != null && _kinds[x, y + 1] == BoardCellKind.Fire;

    /// <summary>正上方已有空格火时隐藏叠火，否则显示叠火。</summary>
    private void SyncBurnOverlayVisibility(int x, int y, FireProfile profile)
    {
        if (!IsBurning(x, y))
        {
            ClearBurnOverlay(x, y);
            return;
        }

        if (HasAirFireAbove(x, y))
        {
            ClearBurnOverlay(x, y);
            return;
        }

        EnsureBurnOverlay(x, y, profile);
    }

    private void EnsureBurnOverlay(int x, int y, FireProfile profile)
    {
        if (HasAirFireAbove(x, y))
        {
            ClearBurnOverlay(x, y);
            return;
        }

        if (_renderers == null || _renderers[x, y] == null || profile == null)
            return;

        Sprite[] frames = profile.GetFireFrames();
        if (frames == null || frames.Length == 0)
            return;

        SpriteRenderer parent = _renderers[x, y];
        Transform child = parent.transform.Find(BurnOverlayName);
        SpriteRenderer overlay;
        if (child == null)
        {
            var go = new GameObject(BurnOverlayName);
            go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            overlay = go.AddComponent<SpriteRenderer>();
        }
        else
        {
            overlay = child.GetComponent<SpriteRenderer>();
            if (overlay == null)
                overlay = child.gameObject.AddComponent<SpriteRenderer>();
        }

        overlay.sprite = frames[0];
        overlay.enabled = true;
        overlay.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
        overlay.sortingOrder = MaskedSpriteCellVisual.GetTopOverlaySortOrder(parent);
        FitBurnOverlayToParent(overlay, parent, boardBorder.CellSize);
    }

    /// <summary>
    /// 鍙犵伀鎸傚湪閿佸畾鏍煎瓙涓嬶細鐖剁墿浣撳凡 FitToCell锛屽瓙鐗╀綋闇€鍙嶉櫎鐖剁缉鏀撅紝閬垮厤鍙犱箻鍙樺ぇ銆?    /// </summary>
    private static void FitBurnOverlayToParent(SpriteRenderer overlay, SpriteRenderer parent, float cellSize)
    {
        if (overlay == null || overlay.sprite == null || parent == null)
            return;

        Vector3 size = overlay.sprite.bounds.size;
        if (size.x <= 0.0001f || size.y <= 0.0001f)
            return;

        Vector2 hostSize = MaskedSpriteCellVisual.GetCellVisualLocalSize(parent, cellSize);
        Vector3 parentScale = parent.transform.localScale;
        float px = Mathf.Abs(parentScale.x) > 1e-6f ? parentScale.x : 1f;
        float py = Mathf.Abs(parentScale.y) > 1e-6f ? parentScale.y : 1f;
        overlay.transform.localScale = new Vector3(
            hostSize.x / size.x / px,
            hostSize.y / size.y / py,
            1f);
        overlay.transform.localPosition = MaskedSpriteCellVisual.GetCellVisualLocalCenter(parent);
    }

    private void ClearBurnOverlay(int x, int y)
    {
        if (_renderers == null || _renderers[x, y] == null)
            return;

        StripBurnOverlayFromRenderer(_renderers[x, y]);
    }

    /// <summary>从任意渲染器上移除燃烧火焰子物体（脱离下落时用）。</summary>
    public static void StripBurnOverlayFromRenderer(SpriteRenderer parent)
    {
        if (parent == null)
            return;

        Transform child = parent.transform.Find(BurnOverlayName);
        if (child != null)
            Object.Destroy(child.gameObject);
    }

    private static void RefreshBurnOverlaySorting(SpriteRenderer parent, int y)
    {
        if (parent == null)
            return;
        Transform child = parent.transform.Find(BurnOverlayName);
        if (child == null)
            return;
        var overlay = child.GetComponent<SpriteRenderer>();
        if (overlay != null)
            overlay.sortingOrder = MaskedSpriteCellVisual.GetTopOverlaySortOrder(parent);
    }

    public void BindFireBurnSfx(FireProfile profile)
    {
        if (profile == null)
        {
            _fireBurnClips = null;
            return;
        }

        _fireBurnClips = profile.FireBurnSfxClips;
        _fireAmbientTickSeconds = Mathf.Max(0.01f, profile.FireAmbientTickSeconds);
        _fireAmbientChanceDenom = Mathf.Max(1, profile.FireAmbientChanceDenom);
        _fireAmbientMaxOverlap = Mathf.Max(1, profile.FireAmbientMaxOverlap);
        if (_fireAmbientSlotEndTimes == null || _fireAmbientSlotEndTimes.Length != _fireAmbientMaxOverlap)
            _fireAmbientSlotEndTimes = new float[_fireAmbientMaxOverlap];
        _fireAmbientPitchMin = profile.FireAmbientPitchMin;
        _fireAmbientPitchMax = Mathf.Max(profile.FireAmbientPitchMin, profile.FireAmbientPitchMax);
        _fireAmbientVolumeMin = Mathf.Clamp01(profile.FireAmbientVolumeMin);
        _fireAmbientVolumeMax = Mathf.Clamp01(Mathf.Max(profile.FireAmbientVolumeMin, profile.FireAmbientVolumeMax));
    }

    public void BindFireBurnSfx(NetherrackSpecialEffect effect)
    {
        if (effect == null)
        {
            _fireBurnClips = null;
            return;
        }

        if (effect.Profile != null)
        {
            BindFireBurnSfx(effect.Profile);
            return;
        }

        _fireBurnClips = effect.FireBurnSfxClips;
        _fireAmbientTickSeconds = Mathf.Max(0.01f, effect.FireAmbientTickSeconds);
        _fireAmbientChanceDenom = Mathf.Max(1, effect.FireAmbientChanceDenom);
        _fireAmbientMaxOverlap = Mathf.Max(1, effect.FireAmbientMaxOverlap);
        if (_fireAmbientSlotEndTimes == null || _fireAmbientSlotEndTimes.Length != _fireAmbientMaxOverlap)
            _fireAmbientSlotEndTimes = new float[_fireAmbientMaxOverlap];
        _fireAmbientPitchMin = effect.FireAmbientPitchMin;
        _fireAmbientPitchMax = Mathf.Max(effect.FireAmbientPitchMin, effect.FireAmbientPitchMax);
        _fireAmbientVolumeMin = Mathf.Clamp01(effect.FireAmbientVolumeMin);
        _fireAmbientVolumeMax = Mathf.Clamp01(Mathf.Max(effect.FireAmbientVolumeMin, effect.FireAmbientVolumeMax));
    }

    /// <summary>鍏煎鏃ц皟鐢細浠呯粦瀹氬壀杈戯紝鍙傛暟鐢ㄩ粯璁や豢 MC 鍊笺€?/summary>
    public void BindFireBurnSfx(AudioClip[] clips)
    {
        _fireBurnClips = clips;
    }

    public int CountBurningBlocks()
    {
        if (!_initialized || _burning == null || boardBorder == null)
            return 0;

        int n = 0;
        int w = boardBorder.Width;
        int h = boardBorder.Height;
        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++)
            {
                if (_burning[x, y])
                    n++;
            }
        }

        return n;
    }

    public int CountFireCells()
    {
        if (!_initialized || _kinds == null || boardBorder == null)
            return 0;

        int n = 0;
        int w = boardBorder.Width;
        int h = boardBorder.Height;
        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++)
            {
                if (_kinds[x, y] == BoardCellKind.Fire || IsBurning(x, y))
                    n++;
            }
        }

        return n;
    }

    /// <summary>
    /// 浠?MC锛氱害姣?0.5 绉掓壂鍦轰笂鐏劙锛涙瘡鏍肩嫭绔?1/N 鎾煭闊筹紱鏈€澶氶噸鍙犺嫢骞茶矾銆?    /// </summary>
    private void TickFireAmbientSfx()
    {
        if (_fireBurnClips == null || _fireBurnClips.Length == 0)
            return;
        if (!_initialized || _kinds == null || boardBorder == null)
            return;

        _fireAmbientTickAccum += Time.deltaTime;
        float interval = Mathf.Max(0.01f, _fireAmbientTickSeconds);
        int guard = 0;
        while (_fireAmbientTickAccum >= interval && guard++ < 4)
        {
            _fireAmbientTickAccum -= interval;
            EmitFireAmbientTick();
        }
    }

    private void EmitFireAmbientTick()
    {
        int denom = Mathf.Max(1, _fireAmbientChanceDenom);
        int w = boardBorder.Width;
        int h = boardBorder.Height;
        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++)
            {
                if (_kinds[x, y] != BoardCellKind.Fire && !IsBurning(x, y))
                    continue;
                if (Random.Range(0, denom) != 0)
                    continue;
                PlayFireAmbientOneShot();
            }
        }
    }

    private void PlayFireAmbientOneShot()
    {
        if (!TryReserveFireAmbientSlot(out int slot))
            return;

        AudioClip clip = SfxController.PickRandom(_fireBurnClips);
        if (clip == null)
            return;

        EnsureFireAmbientSources();
        if (_fireAmbientSources == null || slot < 0 || slot >= _fireAmbientSources.Length)
            return;

        AudioSource source = _fireAmbientSources[slot];
        if (source == null)
            return;

        if (clip.loadState != AudioDataLoadState.Loaded)
            clip.LoadAudioData();

        float pitchMin = _fireAmbientPitchMin;
        float pitchMax = Mathf.Max(pitchMin, _fireAmbientPitchMax);
        float volMin = _fireAmbientVolumeMin;
        float volMax = Mathf.Max(volMin, _fireAmbientVolumeMax);

        float pitch = Random.Range(pitchMin, pitchMax);
        float vol = Random.Range(volMin, volMax);
        float duration = clip.length / Mathf.Max(0.1f, pitch);
        _fireAmbientSlotEndTimes[slot] = Time.time + duration;

        source.pitch = pitch;
        source.PlayOneShot(clip, vol);
    }

    private bool TryReserveFireAmbientSlot(out int slot)
    {
        slot = -1;
        int n = Mathf.Max(1, _fireAmbientMaxOverlap);
        if (_fireAmbientSlotEndTimes == null || _fireAmbientSlotEndTimes.Length != n)
            _fireAmbientSlotEndTimes = new float[n];

        float now = Time.time;
        for (int i = 0; i < _fireAmbientSlotEndTimes.Length; i++)
        {
            if (_fireAmbientSlotEndTimes[i] <= now)
            {
                slot = i;
                return true;
            }
        }

        return false;
    }

    private void StopFireAmbientSfx()
    {
        _fireAmbientTickAccum = 0f;
        if (_fireAmbientSlotEndTimes != null)
        {
            for (int i = 0; i < _fireAmbientSlotEndTimes.Length; i++)
                _fireAmbientSlotEndTimes[i] = 0f;
        }

        if (_fireAmbientSources == null)
            return;
        for (int i = 0; i < _fireAmbientSources.Length; i++)
        {
            if (_fireAmbientSources[i] != null && _fireAmbientSources[i].isPlaying)
                _fireAmbientSources[i].Stop();
        }
    }

    private void EnsureFireAmbientSources()
    {
        int n = Mathf.Max(1, _fireAmbientMaxOverlap);
        if (_fireAmbientSources != null && _fireAmbientSources.Length == n)
        {
            bool ok = true;
            for (int i = 0; i < n; i++)
            {
                if (_fireAmbientSources[i] == null)
                {
                    ok = false;
                    break;
                }
            }
            if (ok)
                return;
        }

        Transform root = transform.Find("FireBurnSfx");
        if (root == null)
        {
            var go = new GameObject("FireBurnSfx");
            go.transform.SetParent(transform, false);
            root = go.transform;
        }

        _fireAmbientSources = new AudioSource[n];
        for (int i = 0; i < n; i++)
        {
            string childName = $"Slot_{i}";
            Transform child = root.Find(childName);
            AudioSource src = null;
            if (child != null)
                src = child.GetComponent<AudioSource>();
            if (src == null)
            {
                var slotGo = child != null ? child.gameObject : new GameObject(childName);
                if (child == null)
                    slotGo.transform.SetParent(root, false);
                src = slotGo.GetComponent<AudioSource>();
                if (src == null)
                    src = slotGo.AddComponent<AudioSource>();
            }

            src.playOnAwake = false;
            src.loop = false;
            src.spatialBlend = 0f;
            src.volume = 1f;
            _fireAmbientSources[i] = src;
        }

        if (_fireAmbientSlotEndTimes == null || _fireAmbientSlotEndTimes.Length != n)
            _fireAmbientSlotEndTimes = new float[n];
    }

    private void TickBurnSimulation(float dt)
    {
        if (!_initialized)
            return;

        FireProfile profile = ResolveActiveFireProfile();
        if (profile == null)
            return;

        int burnedCount = TickBurnCountdowns(dt);
        if (burnedCount > 0)
            FinishBatchBoardEdit();
    }

    private void TickFireAnimation()
    {
        if (!_initialized ||
            _kinds == null ||
            _renderers == null ||
            _fireAnimFrames == null ||
            _fireAnimFrames.Length < 2 ||
            boardBorder == null)
            return;

        _fireAnimTimer += Time.deltaTime;
        float interval = 1f / Mathf.Max(0.1f, _fireAnimFps);
        if (_fireAnimTimer < interval)
            return;

        int steps = Mathf.FloorToInt(_fireAnimTimer / interval);
        _fireAnimTimer -= steps * interval;
        _fireAnimFrame = (_fireAnimFrame + steps) % _fireAnimFrames.Length;
        Sprite frame = _fireAnimFrames[_fireAnimFrame];
        if (frame == null)
            return;

        int w = boardBorder.Width;
        int h = boardBorder.Height;
        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++)
            {
                if (_kinds[x, y] == BoardCellKind.Fire)
                {
                    SpriteRenderer sr = _renderers[x, y];
                    if (sr != null && sr.sprite != frame)
                    {
                        sr.sprite = frame;
                        FitToCell(sr, boardBorder.CellSize);
                        if (_baseSprites != null)
                            _baseSprites[x, y] = frame;
                    }
                }

                if (!IsBurning(x, y) || _renderers[x, y] == null)
                    continue;

                if (HasAirFireAbove(x, y))
                {
                    ClearBurnOverlay(x, y);
                    continue;
                }

                Transform child = _renderers[x, y].transform.Find(BurnOverlayName);
                if (child == null)
                    continue;
                var overlay = child.GetComponent<SpriteRenderer>();
                if (overlay == null || overlay.sprite == frame)
                    continue;

                overlay.sprite = frame;
                FitBurnOverlayToParent(overlay, _renderers[x, y], boardBorder.CellSize);
            }
        }
    }

    private void TickFillAnimation()
    {
        if (!_initialized ||
            _animatedFill == null ||
            _renderers == null ||
            _fillAnimFrames == null ||
            _fillAnimFrames.Length < 2 ||
            boardBorder == null)
            return;

        _fillAnimTimer += Time.deltaTime;
        float interval = 1f / _fillAnimFps;
        if (_fillAnimTimer < interval)
            return;

        int steps = Mathf.FloorToInt(_fillAnimTimer / interval);
        _fillAnimTimer -= steps * interval;
        _fillAnimFrame = (_fillAnimFrame + steps) % _fillAnimFrames.Length;
        Sprite frame = _fillAnimFrames[_fillAnimFrame];
        if (frame == null)
            return;

        int w = boardBorder.Width;
        int h = boardBorder.Height;
        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++)
            {
                if (!_animatedFill[x, y])
                    continue;
                if (IsSulfurAlreadyDevouredCell(x, y))
                    continue;

                SpriteRenderer sr = _renderers[x, y];
                if (sr == null)
                    continue;

                if (sr.sprite == frame)
                    continue;

                sr.sprite = frame;
                FitToCell(sr, boardBorder.CellSize);
                if (_baseSprites != null)
                    _baseSprites[x, y] = frame;
            }
        }
    }

    public void RaiseBoardChanged()
    {
        if (_boardChangeDepth > 0)
            return;

        _boardChangeDepth++;
        try
        {
            BoardChanged?.Invoke(this);
            RefreshPhysicsAfterBoardChange();
        }
        finally
        {
            _boardChangeDepth--;
        }
    }

    private void AbsorbActiveCell(SpriteRenderer sr, int x, int y, Sprite sprite)
    {
        if (_renderers[x, y] != null && _renderers[x, y] != sr)
            Destroy(_renderers[x, y].gameObject);

        // 进入锁定/吞噬前立刻清掉蒙版动画子物体，避免延迟 Destroy 叠在新贴图上
        MaskedSpriteCellVisual.RemoveImmediate(sr);

        sr.gameObject.name = $"Cell_{x}_{y}";
        sr.transform.SetParent(_lockedRoot, false);
        sr.sprite = sprite != null ? sprite : sr.sprite;
        sr.color = Color.white;
        sr.sortingOrder = 64 - y;
        sr.enabled = true;
        sr.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
        FitToCellCenteredAt(sr, boardBorder.CellSize, boardBorder.CellToLocal(x, y));
        _renderers[x, y] = sr;
    }

    public SpriteRenderer GetLockedCell(int x, int y)
    {
        if (!IsInside(x, y) || _renderers == null)
            return null;
        return _renderers[x, y];
    }

    /// <summary>
    /// 娌欏瓙鏄惁琚笅鏂规墭浣忥細鐩樺簳涓烘敮鎾戯紱鐏劙涓嶇畻鏀拺锛涘叾瀹冨崰鐢紙鍥轰綋/鐜荤拑/鏍戝彾绛夛級绠楁敮鎾戙€?    /// </summary>
    public bool HasSandSupportBelow(int x, int y)
    {
        if (!IsInside(x, y))
            return true;

        int belowY = y - 1;
        if (belowY < 0)
            return true;

        return IsSandSupportCell(x, belowY);
    }

    /// <summary>娌欏瓙鍙惤绌跨伀鐒帮紱绌?鐏劙閮戒笉鏄敮鎾戙€?/summary>
    public bool IsSandSupportCell(int x, int y)
    {
        if (!IsInside(x, y) || _kinds == null)
            return false;
        if (_kinds[x, y] == BoardCellKind.Empty || _kinds[x, y] == BoardCellKind.Fire)
            return false;
        return true;
    }

    /// <summary>鑷?startY 璧峰悜涓嬭惤鍒版渶浣庡彲绔欑ǔ鐨勭┖鏍硷紙娌欏瓙锛氬彲绌胯繃鐏劙锛夈€?/summary>
    public int FindFallLandY(int x, int startY)
    {
        if (!IsInside(x, startY))
            return startY;

        int y = startY;
        while (y > 0 && !IsSandSupportCell(x, y - 1))
            y--;
        return y;
    }

    /// <summary>鍙栧嚭閿佸畾鏍肩殑娓叉煋骞舵竻绌哄崰鐢紙涓?RaiseBoardChanged锛夈€?/summary>
    public bool TryDetachCell(int x, int y, out Sprite sprite, out SpriteRenderer renderer)
    {
        sprite = null;
        renderer = null;
        if (!TryDetachCellFull(x, y, out DetachedBoardCell data, out renderer))
            return false;

        sprite = data.BaseSprite;
        return true;
    }

    /// <summary>鍙栧嚭閿佸畾鏍煎畬鏁存暟鎹笌娓叉煋骞舵竻绌哄崰鐢紙涓?RaiseBoardChanged锛夈€?/summary>
    public bool TryDetachCellFull(
        int x,
        int y,
        out DetachedBoardCell data,
        out SpriteRenderer renderer)
    {
        data = default;
        renderer = null;
        if (!IsInside(x, y) || _kinds == null || _kinds[x, y] == BoardCellKind.Empty)
            return false;

        data = new DetachedBoardCell
        {
            Kind = _kinds[x, y],
            SolidEntity = _solidEntity != null && _solidEntity[x, y],
            Combustible = _combustible != null && _combustible[x, y],
            ContainsWater = _containsWater != null && _containsWater[x, y],
            WaterUnderlayTint = _waterUnderlayTints != null ? _waterUnderlayTints[x, y] : default,
            Obsidian = _obsidian != null && _obsidian[x, y],
            EffectId = _effectIds != null ? (_effectIds[x, y] ?? string.Empty) : string.Empty,
            SourceLibraryName = _sourceLibraryNames != null
                ? (_sourceLibraryNames[x, y] ?? string.Empty)
                : string.Empty,
            SourceLibraryTag = _sourceLibraryTags != null
                ? (_sourceLibraryTags[x, y] ?? string.Empty)
                : string.Empty,
            BaseSprite = _baseSprites != null ? _baseSprites[x, y] : null,
            TopExposedSprite = _topExposedSprites != null ? _topExposedSprites[x, y] : null,
        };

        // 脱离前熄灭燃烧贴图，避免下落物带着静止 BurnFire
        if (IsBurning(x, y))
            Extinguish(x, y);

        renderer = _renderers != null ? _renderers[x, y] : null;
        if (renderer != null)
            StripBurnOverlayFromRenderer(renderer);

        if (_renderers != null)
            _renderers[x, y] = null;

        ClearCellContentSilent(x, y);
        return true;
    }

    /// <summary>
    /// 将脱离的锁定格写回（不 RaiseBoardChanged）。可覆盖火焰；可落入未吞噬硫格并进入被吞噬态；其它占用则失败。
    /// </summary>
    public bool TryPlaceDetachedCell(
        int x,
        int y,
        in DetachedBoardCell data,
        SpriteRenderer renderer)
    {
        if (!IsInside(x, y) || _kinds == null || data.Kind == BoardCellKind.Empty)
            return false;

        if (IsDevourableSulfurLandingCell(x, y))
            return TryPlaceDetachedCellOntoDevourableSulfur(x, y, in data, renderer);

        if (_kinds[x, y] != BoardCellKind.Empty && _kinds[x, y] != BoardCellKind.Fire)
            return false;

        if (!_initialized)
            Initialize();
        EnsureLockedRoot();

        if (_kinds[x, y] == BoardCellKind.Fire)
            ClearCellContentSilent(x, y);

        // 与方块锁定一致：固体占格前先挤开水/熔岩，避免沙子落入流体后液体仍困在格内
        DisplaceAndClearLavaForSolidLock(x, y);

        bool retainsCellLiquid = PieceShape.IsWaterCapableEffectTag(data.EffectId);
        if (!retainsCellLiquid && GetFluidAmount(FluidKind.Water, x, y) > 0)
        {
            Color waterTint = default;
            if (!TryReadLiquidCellTint(x, y, out waterTint))
                waterTint = ResolveWaterUnderlayTint(x, y);
            DisplaceLiquidUpward(x, y, waterTint);
        }

        _kinds[x, y] = data.Kind;
        if (_solidEntity != null)
            _solidEntity[x, y] = data.SolidEntity;
        if (_combustible != null)
            _combustible[x, y] = data.Combustible;
        if (_containsWater != null)
            _containsWater[x, y] = data.ContainsWater;
        if (_waterUnderlayTints != null)
            _waterUnderlayTints[x, y] = data.WaterUnderlayTint;
        if (_obsidian != null)
            _obsidian[x, y] = data.Obsidian;
        if (_portalFill != null)
            _portalFill[x, y] = false;
        if (_animatedFill != null)
            _animatedFill[x, y] = false;
        if (_burning != null)
            _burning[x, y] = false;
        if (_burnRemain != null)
            _burnRemain[x, y] = 0f;
        if (_fireLifeRemain != null)
            _fireLifeRemain[x, y] = 0f;
        if (_effectIds != null)
            _effectIds[x, y] = data.EffectId ?? string.Empty;
        if (_sourceLibraryNames != null)
            _sourceLibraryNames[x, y] = data.SourceLibraryName ?? string.Empty;
        if (_sourceLibraryTags != null)
            _sourceLibraryTags[x, y] = data.SourceLibraryTag ?? string.Empty;
        if (_baseSprites != null)
            _baseSprites[x, y] = data.BaseSprite;
        if (_topExposedSprites != null)
            _topExposedSprites[x, y] = data.TopExposedSprite;

        bool isPureWater = string.Equals(
            data.EffectId,
            PieceShape.EffectWater,
            System.StringComparison.Ordinal);
        bool hasMaskedAnim = renderer != null &&
            renderer.transform.Find(MaskedSpriteCellVisual.ContentChildName) != null;
        Sprite sprite = data.BaseSprite != null ? data.BaseSprite : GetFallbackSprite();

        if (renderer != null)
        {
            StripBurnOverlayFromRenderer(renderer);
            if (isPureWater && hasMaskedAnim)
                AbsorbActiveCell(renderer, x, y, null);
            else
                AbsorbActiveCell(renderer, x, y, sprite);
        }
        else
        {
            SetLockedVisual(x, y, sprite);
        }

        if (isPureWater && hasMaskedAnim && boardBorder != null)
        {
            MaskedSpriteCellVisual.RefreshSorting(renderer);
            MaskedSpriteCellVisual.EnsurePlayfieldTopClip(
                renderer,
                boardBorder,
                boardBorder.CellSize);
        }

        if (data.ContainsWater)
            ApplyWaterFilledVisual(x, y, data.WaterUnderlayTint);

        return true;
    }

    /// <summary>
    /// 脱离格落入未吞噬硫格：与非硫块锁定覆盖硫格相同，进入被吞噬态（顶图吞噬贴图 + underlay 原方块）。
    /// </summary>
    private bool TryPlaceDetachedCellOntoDevourableSulfur(
        int x,
        int y,
        in DetachedBoardCell data,
        SpriteRenderer renderer)
    {
        if (!IsDevourableSulfurLandingCell(x, y))
            return false;

        if (!_initialized)
            Initialize();
        EnsureLockedRoot();
        EnsureSulfurDevouredReleaseData();

        Sprite underlaySprite = CaptureActiveCellDisplaySprite(renderer, data.BaseSprite);
        if (underlaySprite == null)
            underlaySprite = data.BaseSprite;
        if (underlaySprite == null)
            underlaySprite = CaptureDevouredCellDisplaySprite(x, y);

        Sprite devourTop = ResolveConfiguredSulfurDevourSprite();
        if (devourTop != null)
            SpritePointFilter.Apply(devourTop);
        if (underlaySprite != null)
            SpritePointFilter.Apply(underlaySprite);

        if (devourTop != null &&
            underlaySprite != null &&
            ReferenceEquals(underlaySprite, devourTop))
            underlaySprite = data.BaseSprite;

        CaptureSulfurDevouredReleaseFromDetachedCell(x, y, in data, underlaySprite);

        if (_renderers != null &&
            _renderers[x, y] != null &&
            _renderers[x, y] != renderer)
        {
            Destroy(_renderers[x, y].gameObject);
            _renderers[x, y] = null;
        }

        ClearSulfurDevouredUnderlay(x, y);
        DisplaceAndClearLavaForSolidLock(x, y);

        if (GetFluidAmount(FluidKind.Water, x, y) > 0)
        {
            Color waterTint = default;
            if (!TryReadLiquidCellTint(x, y, out waterTint))
                waterTint = ResolveWaterUnderlayTint(x, y);
            DisplaceLiquidUpward(x, y, waterTint);
        }

        _kinds[x, y] = data.Kind;
        if (_solidEntity != null)
            _solidEntity[x, y] = data.SolidEntity;
        if (_combustible != null)
            _combustible[x, y] = false;
        if (_containsWater != null)
            _containsWater[x, y] = false;
        if (_waterUnderlayTints != null)
            _waterUnderlayTints[x, y] = default;
        if (_obsidian != null)
            _obsidian[x, y] = data.Obsidian;
        if (_portalFill != null)
            _portalFill[x, y] = false;
        if (_animatedFill != null)
            _animatedFill[x, y] = false;
        if (_burning != null)
            _burning[x, y] = false;
        if (_burnRemain != null)
            _burnRemain[x, y] = 0f;
        if (_fireLifeRemain != null)
            _fireLifeRemain[x, y] = 0f;
        if (_effectIds != null)
            _effectIds[x, y] = data.EffectId ?? string.Empty;
        if (_sourceLibraryNames != null)
            _sourceLibraryNames[x, y] = data.SourceLibraryName ?? string.Empty;
        if (_sourceLibraryTags != null)
            _sourceLibraryTags[x, y] = data.SourceLibraryTag ?? string.Empty;

        Sprite topSprite = devourTop != null ? devourTop : (data.BaseSprite != null ? data.BaseSprite : GetFallbackSprite());
        if (_baseSprites != null)
            _baseSprites[x, y] = topSprite;
        if (_topExposedSprites != null)
            _topExposedSprites[x, y] = null;

        if (renderer != null)
        {
            MaskedSpriteCellVisual.RemoveImmediate(renderer);
            AbsorbActiveCell(renderer, x, y, topSprite);
            if (devourTop != null)
                ApplyDevourTopPixelPerfect(x, y);
        }
        else
        {
            SetLockedVisual(x, y, topSprite);
            if (devourTop != null)
                ApplyDevourTopPixelPerfect(x, y);
        }

        if (underlaySprite != null)
            ApplySulfurDevouredUnderlay(x, y, underlaySprite);

        ApplyDevouredStateGameplay(x, y);
        return true;
    }

    private void CaptureSulfurDevouredReleaseFromDetachedCell(
        int bx,
        int by,
        in DetachedBoardCell data,
        Sprite capturedSprite)
    {
        EnsureSulfurDevouredReleaseData();
        if (_sulfurDevouredReleaseData == null || !IsInside(bx, by))
            return;

        if (capturedSprite != null)
            SpritePointFilter.Apply(capturedSprite);

        _sulfurDevouredReleaseData[bx, by] = new SulfurDevouredReleaseData
        {
            HasData = true,
            BaseSprite = capturedSprite,
            Kind = data.Kind,
            SolidEntity = data.SolidEntity,
            Combustible = data.Combustible,
            Obsidian = data.Obsidian,
            EffectId = SanitizeReleasedEffectId(data.EffectId ?? string.Empty),
            SourceLibraryName = data.SourceLibraryName ?? string.Empty,
            SourceLibraryTag = data.SourceLibraryTag ?? string.Empty,
            TopExposedSprite = data.TopExposedSprite,
        };
    }

    private Sprite ResolveConfiguredSulfurDevourSprite()
    {
        GameController game = Object.FindObjectOfType<GameController>();
        SulfurMonsterSpecialEffect sulfur = game != null
            ? game.ShapeLibrarySelector?.FindSulfurMonsterEffect()
            : null;
        if (sulfur == null)
        {
            PieceShapeLibrarySelector selector = Object.FindObjectOfType<PieceShapeLibrarySelector>();
            sulfur = selector != null ? selector.FindSulfurMonsterEffect() : null;
        }

        Sprite sprite = sulfur != null ? sulfur.DevouredSprite : null;
        if (sprite == null)
            sprite = _devourDisplaySprite;
        return sprite;
    }

    /// <summary>被吞噬态：暂存原方块贴图与属性。</summary>
    private struct SulfurDevouredReleaseData
    {
        public bool HasData;
        public BoardCellKind Kind;
        public bool SolidEntity;
        public bool Combustible;
        public bool Obsidian;
        public string EffectId;
        public string SourceLibraryName;
        public string SourceLibraryTag;
        public Sprite BaseSprite;
        public Sprite TopExposedSprite;
    }

    /// <summary>閿佸畾鏍艰劚绂绘鐩樻椂鎼哄甫鐨勬暟鎹紙娌欏瓙涓嬭惤绛夛級銆?/summary>
    public struct DetachedBoardCell
    {
        public BoardCellKind Kind;
        public bool SolidEntity;
        public bool Combustible;
        public bool ContainsWater;
        public Color WaterUnderlayTint;
        public bool Obsidian;
        public string EffectId;
        public string SourceLibraryName;
        public string SourceLibraryTag;
        public Sprite BaseSprite;
        public Sprite TopExposedSprite;
    }

    /// <summary>闈欓粯娓呯┖鏍硷紙鐖嗙偢鎵瑰鐞嗙敤锛夈€?/summary>
    public void ClearCellSilent(int x, int y)
    {
        ClearCellContentSilent(x, y);
    }

    /// <summary>碎玻璃专用：清空格内容但保留硫吞噬 release 缓存（供随后 Lock 写入硫格、消行还原）。</summary>
    public void ClearCellSilentPreservingSulfurDevouredRelease(int x, int y)
    {
        EnsureSulfurDevouredReleaseData();
        SulfurDevouredReleaseData preserved = _sulfurDevouredReleaseData != null && IsInside(x, y)
            ? _sulfurDevouredReleaseData[x, y]
            : default;

        ClearCellContentSilentCore(x, y);

        if (preserved.HasData &&
            !IsFluidDevouredRelease(preserved) &&
            _sulfurDevouredReleaseData != null &&
            IsInside(x, y))
        {
            _sulfurDevouredReleaseData[x, y] = preserved;
        }
    }

    /// <summary>开始批量静默清格：推迟沙子/脚手架扫描，并累积脏矩形。</summary>
    public void BeginSilentClearBatch()
    {
        if (_silentClearBatchDepth == 0)
            _batchDirtyBoundsValid = false;
        _silentClearBatchDepth++;
    }

    /// <summary>结束批量静默清格（不自动 Finish；由调用方 FinishBatchBoardEdit）。</summary>
    public void EndSilentClearBatch()
    {
        if (_silentClearBatchDepth <= 0)
            return;
        _silentClearBatchDepth--;
    }

    /// <summary>
    /// 批量编辑收尾。TNT 等可传 skipIdleFluidFullVisualRefresh，避免爆炸帧整盘刷流体视觉。
    /// </summary>
    public void FinishBatchBoardEdit(bool skipIdleFluidFullVisualRefresh = false)
    {
        if (_batchDirtyBoundsValid)
        {
            // 清格后：正下方格顶面露出可能变化；正上方格也可能变（maxY+1）
            RefreshTopExposedVisualsInBounds(
                _batchDirtyMinX,
                _batchDirtyMaxX,
                _batchDirtyMinY - 1,
                _batchDirtyMaxY + 1);
            _batchDirtyBoundsValid = false;
        }
        else
        {
            RefreshTopExposedVisuals();
        }

        bool prevSkip = _skipIdleFluidFullVisualRefresh;
        _skipIdleFluidFullVisualRefresh = skipIdleFluidFullVisualRefresh;
        try
        {
            RaiseBoardChanged();
        }
        finally
        {
            _skipIdleFluidFullVisualRefresh = prevSkip;
        }
    }

    private void MarkSilentClearDirtyCell(int x, int y)
    {
        if (!IsInside(x, y))
            return;

        if (!_batchDirtyBoundsValid)
        {
            _batchDirtyMinX = x;
            _batchDirtyMaxX = x;
            _batchDirtyMinY = y;
            _batchDirtyMaxY = y;
            _batchDirtyBoundsValid = true;
            return;
        }

        if (x < _batchDirtyMinX) _batchDirtyMinX = x;
        if (x > _batchDirtyMaxX) _batchDirtyMaxX = x;
        if (y < _batchDirtyMinY) _batchDirtyMinY = y;
        if (y > _batchDirtyMaxY) _batchDirtyMaxY = y;
    }

    private static void DestroyCellVisualImmediate(GameObject go)
    {
        if (go == null)
            return;

        // 先禁用，减轻同帧大量销毁时的渲染/更新开销
        go.SetActive(false);
        Object.Destroy(go);
    }

    private static Sprite CaptureActiveCellDisplaySprite(SpriteRenderer activeSr, Sprite fallbackSprite)
    {
        if (activeSr != null &&
            MaskedSpriteCellVisual.TryGetDisplaySprite(activeSr, out Sprite visibleSprite) &&
            visibleSprite != null)
            return visibleSprite;

        return fallbackSprite;
    }

    private Sprite CaptureDevouredCellDisplaySprite(int x, int y)
    {
        if (!IsInside(x, y))
            return null;

        // 优先取当前屏幕显示（红石灯亮灭、积雪覆盖、填充动画等只改 sr.sprite 的块）
        if (_renderers != null && _renderers[x, y] != null &&
            MaskedSpriteCellVisual.TryGetDisplaySprite(_renderers[x, y], out Sprite visibleSprite) &&
            visibleSprite != null &&
            !IsSulfurDevourDisplaySprite(visibleSprite))
            return visibleSprite;

        // 与 RefreshTopExposedVisuals 一致：有顶面贴图时按上方是否实体选用顶面/底面
        Sprite baseSprite = _baseSprites != null ? _baseSprites[x, y] : null;
        Sprite topSprite = _topExposedSprites != null ? _topExposedSprites[x, y] : null;
        if (topSprite != null || baseSprite != null)
        {
            Sprite stored = null;
            if (topSprite != null)
            {
                bool solidAbove = IsSolidEntity(x, y + 1);
                stored = solidAbove ? baseSprite : topSprite;
                if (stored == null)
                    stored = baseSprite != null ? baseSprite : topSprite;
            }
            else
                stored = baseSprite;

            if (stored != null && !IsSulfurDevourDisplaySprite(stored))
                return stored;
        }

        if (baseSprite != null && !IsSulfurDevourDisplaySprite(baseSprite))
            return baseSprite;

        if (topSprite != null && !IsSulfurDevourDisplaySprite(topSprite))
            return topSprite;

        return null;
    }

    private bool IsSulfurDevourDisplaySprite(Sprite sprite)
    {
        return sprite != null &&
               _devourDisplaySprite != null &&
               ReferenceEquals(sprite, _devourDisplaySprite);
    }

    /// <summary>进入被吞噬态：不可燃、非含水、取消玻璃易碎；格内水向上挤出。</summary>
    private void ApplyDevouredStateGameplay(int x, int y)
    {
        if (!IsInside(x, y))
            return;

        if (_combustible != null)
            _combustible[x, y] = false;
        if (_containsWater != null)
            _containsWater[x, y] = false;

        // retain 身份时不会走普通锁定清标志；须停掉传送门填充动画，避免盖吞噬顶图
        if (_portalFill != null)
            _portalFill[x, y] = false;
        if (_animatedFill != null)
            _animatedFill[x, y] = false;

        if (IsBurning(x, y))
            Extinguish(x, y);

        if (GetFluidAmount(FluidKind.Water, x, y) > 0)
        {
            // 含水方块（树叶/脚手架等）被吞时，格内水挤出而非消失。
            Color waterTint = default;
            if (!TryReadLiquidCellTint(x, y, out waterTint))
                waterTint = ResolveWaterUnderlayTint(x, y);
            DisplaceLiquidUpward(x, y, waterTint);
        }

        if (GetFluidAmount(FluidKind.Lava, x, y) > 0)
            ClearFluidSilent(FluidKind.Lava, x, y);

        CancelDevouredGlassSpecialEffectAt(x, y);
    }

    /// <summary>被吞噬态：取消玻璃易碎（Kind/标签）。</summary>
    private void CancelDevouredGlassSpecialEffectAt(int x, int y)
    {
        if (!IsInside(x, y))
            return;

        bool isGlass = _kinds != null && _kinds[x, y] == BoardCellKind.Glass;
        bool hasGlassEffect = _effectIds != null &&
                              PieceShape.IsGlassEffect(_effectIds[x, y] ?? string.Empty);
        if (!isGlass && !hasGlassEffect)
            return;

        if (_kinds != null && isGlass)
            _kinds[x, y] = BoardCellKind.Solid;
        if (_effectIds != null && hasGlassEffect)
            _effectIds[x, y] = string.Empty;
    }

    /// <summary>方块进入被吞噬态：缓存原方块贴图与属性。</summary>
    private void CaptureSulfurDevouredReleaseData(
        int storeX,
        int storeY,
        int sourceX,
        int sourceY,
        Sprite underlaySprite,
        bool allowWithoutSprite = false)
    {
        EnsureSulfurDevouredReleaseData();
        if (_sulfurDevouredReleaseData == null || !IsInside(storeX, storeY))
            return;
        if (underlaySprite == null && !allowWithoutSprite)
            return;

        Sprite capturedSprite = underlaySprite;
        if (capturedSprite == null && IsInside(sourceX, sourceY))
            capturedSprite = CaptureDevouredCellDisplaySprite(sourceX, sourceY);

        var data = new SulfurDevouredReleaseData
        {
            HasData = true,
            BaseSprite = capturedSprite,
            Kind = BoardCellKind.Solid,
        };

        if (_kinds != null &&
            IsInside(sourceX, sourceY) &&
            _kinds[sourceX, sourceY] != BoardCellKind.Empty &&
            _kinds[sourceX, sourceY] != BoardCellKind.Fire &&
            !IsSulfurMonsterCell(sourceX, sourceY))
        {
            data.Kind = _kinds[sourceX, sourceY];
            data.SolidEntity = _solidEntity != null && _solidEntity[sourceX, sourceY];
            data.Combustible = _combustible != null && _combustible[sourceX, sourceY];
            data.Obsidian = _obsidian != null && _obsidian[sourceX, sourceY];
            data.EffectId = SanitizeReleasedEffectId(
                _effectIds != null ? (_effectIds[sourceX, sourceY] ?? string.Empty) : string.Empty);
            data.SourceLibraryName = _sourceLibraryNames != null
                ? (_sourceLibraryNames[sourceX, sourceY] ?? string.Empty)
                : string.Empty;
            data.SourceLibraryTag = _sourceLibraryTags != null
                ? (_sourceLibraryTags[sourceX, sourceY] ?? string.Empty)
                : string.Empty;
            data.TopExposedSprite = _topExposedSprites != null ? _topExposedSprites[sourceX, sourceY] : null;
        }

        _sulfurDevouredReleaseData[storeX, storeY] = data;
    }

    private void EnsureSulfurDevouredReleaseData()
    {
        if (!_initialized || boardBorder == null)
            return;

        int w = boardBorder.Width;
        int h = boardBorder.Height;
        if (_sulfurDevouredReleaseData != null &&
            _sulfurDevouredReleaseData.GetLength(0) == w &&
            _sulfurDevouredReleaseData.GetLength(1) == h)
        {
            return;
        }

        _sulfurDevouredReleaseData = new SulfurDevouredReleaseData[w, h];
    }

    private void ClearSulfurDevouredReleaseData(int x, int y)
    {
        if (_sulfurDevouredReleaseData != null && IsInside(x, y))
            _sulfurDevouredReleaseData[x, y] = default;
    }

    private bool ShouldCaptureSulfurDevouredReleaseAt(int x, int sourceY)
    {
        if (!IsInside(x, sourceY) || IsSulfurMonsterCell(x, sourceY))
            return false;

        if (IsFluidDevourSourceCell(x, sourceY))
            return false;

        if (_kinds == null)
            return false;

        if (_kinds[x, sourceY] == BoardCellKind.Empty || _kinds[x, sourceY] == BoardCellKind.Fire)
            return false;

        return CanSulfurDevourTargetCell(x, sourceY);
    }

    /// <summary>非硫块以吞噬贴图锁在未吞噬硫格上：写入锁定方块的 release（统一为硫吞噬）。</summary>
    private bool ShouldCaptureSulfurDevouredReleaseFromLockingOntoSulfur(
        PieceShape shape,
        int originX,
        int originY,
        int lx,
        int ly,
        int bx,
        int by,
        bool useDevourTopSprite)
    {
        if (shape == null || !useDevourTopSprite)
            return false;

        if (PieceShape.IsSulfurMonsterEffect(shape.effectId))
            return false;

        if (CommandBlockSpecialEffect.IsCommandBlockShape(shape))
            return false;

        if (PieceShape.TryGetFluidPieceKind(shape, out _))
            return false;

        if (!IsInside(bx, by) || !IsSulfurMonsterCell(bx, by))
            return false;

        if (IsFluidDevourSourceCell(bx, by))
            return false;

        return true;
    }

    /// <summary>非硫块锁在硫格上进入被吞噬态：缓存该方块本体数据。</summary>
    private void CaptureSulfurDevouredReleaseFromLockingPiece(
        int bx,
        int by,
        PieceShape shape,
        SpriteRenderer sr,
        Sprite defaultLockSprite)
    {
        EnsureSulfurDevouredReleaseData();
        if (_sulfurDevouredReleaseData == null || !IsInside(bx, by) || shape == null)
            return;

        Sprite capturedSprite = CaptureActiveCellDisplaySprite(sr, defaultLockSprite);
        if (capturedSprite != null &&
            _devourDisplaySprite != null &&
            ReferenceEquals(capturedSprite, _devourDisplaySprite) &&
            defaultLockSprite != null)
        {
            capturedSprite = defaultLockSprite;
        }
        if (capturedSprite != null)
            SpritePointFilter.Apply(capturedSprite);

        var data = new SulfurDevouredReleaseData
        {
            HasData = true,
            BaseSprite = capturedSprite,
            Kind = shape.IsGlass ? BoardCellKind.Glass : BoardCellKind.Solid,
            SolidEntity = shape.isSolidEntity,
            Combustible = shape.isCombustible,
            Obsidian = shape.IsObsidianCell,
            EffectId = SanitizeReleasedEffectId(shape.effectId ?? string.Empty),
            SourceLibraryName = shape.sourceLibrary != null
                ? (shape.sourceLibrary.LibraryName ?? string.Empty)
                : string.Empty,
            SourceLibraryTag = shape.sourceLibrary != null
                ? (shape.sourceLibrary.LibraryTag ?? string.Empty)
                : string.Empty,
            TopExposedSprite = shape.topExposedSprite,
        };

        _sulfurDevouredReleaseData[bx, by] = data;
    }

    private bool IsFluidDevourSourceCell(int x, int y)
    {
        // 树叶/脚手架等含水固体可被硫吞噬（格内水另挤出），不算「流体源格」。
        if (IsWaterCapableOccupiedCell(x, y))
            return false;

        if (GetFluidAmount(FluidKind.Water, x, y) >= FluidConstants.MinAmount ||
            GetFluidAmount(FluidKind.Lava, x, y) >= FluidConstants.MinAmount)
        {
            return true;
        }

        string effectId = GetEffectId(x, y);
        if (string.IsNullOrEmpty(effectId))
            return false;

        return string.Equals(effectId, PieceShape.EffectWater, System.StringComparison.Ordinal) ||
               string.Equals(effectId, PieceShape.EffectLava, System.StringComparison.Ordinal);
    }

    private static bool IsFluidDevouredRelease(SulfurDevouredReleaseData release)
    {
        if (!release.HasData)
            return false;

        string effectId = release.EffectId ?? string.Empty;
        return string.Equals(effectId, PieceShape.EffectWater, System.StringComparison.Ordinal) ||
               string.Equals(effectId, PieceShape.EffectLava, System.StringComparison.Ordinal);
    }

    private void ApplySulfurDevouredUnderlay(int x, int y, Sprite devouredSprite)
    {
        if (!_initialized || boardBorder == null || devouredSprite == null)
        {
            ClearSulfurDevouredUnderlay(x, y);
            return;
        }

        EnsureLockedRoot();
        SpriteRenderer hostRenderer = _renderers != null ? _renderers[x, y] : null;
        int fallbackOrder = 64 - y;
        SpriteRenderer existing = _sulfurDevouredUnderlayRenderers != null
            ? _sulfurDevouredUnderlayRenderers[x, y]
            : null;
        if (_sulfurDevouredUnderlayRenderers == null)
            return;

        _sulfurDevouredUnderlayRenderers[x, y] = SulfurDevouredUnderlayVisual.ApplyUnderlay(
            _lockedRoot,
            boardBorder.CellToLocal(x, y),
            hostRenderer,
            fallbackOrder,
            devouredSprite,
            boardBorder,
            x,
            y,
            boardBorder.CellSize,
            existing);
    }

    private void ApplyDevourTopPixelPerfect(int x, int y)
    {
        if (boardBorder == null || _renderers == null)
            return;

        SpriteRenderer sr = _renderers[x, y];
        if (sr == null || sr.sprite == null)
            return;

        SpritePointFilter.FitToCellCenteredPixelPerfect(
            sr,
            boardBorder.CellSize,
            boardBorder.CellToLocal(x, y));
    }

    private void ClearSulfurDevouredUnderlay(int x, int y)
    {
        if (_sulfurDevouredUnderlayRenderers == null || !IsInside(x, y))
            return;

        SpriteRenderer underlaySr = _sulfurDevouredUnderlayRenderers[x, y];
        if (underlaySr == null)
            return;

        SulfurDevouredUnderlayVisual.DestroyUnderlay(ref underlaySr);
        _sulfurDevouredUnderlayRenderers[x, y] = null;
    }

    private void SetLockedVisual(int x, int y, Sprite sprite)
    {
        var sr = _renderers[x, y];
        if (sr == null)
        {
            var go = new GameObject($"Cell_{x}_{y}");
            go.transform.SetParent(_lockedRoot, false);
            sr = go.AddComponent<SpriteRenderer>();
            _renderers[x, y] = sr;
        }

        sr.sprite = sprite;
        sr.enabled = true;
        sr.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
        sr.sortingOrder = 64 - y;
        FitToCellCenteredAt(sr, boardBorder.CellSize, boardBorder.CellToLocal(x, y));
    }

    /// <summary>更新命令方块格子贴图（底图 + 显示），不改效果标签。</summary>
    public void SetCommandBlockCellSprite(int x, int y, Sprite sprite)
    {
        if (!IsInside(x, y) || sprite == null || _kinds == null || boardBorder == null)
            return;
        if (_kinds[x, y] == BoardCellKind.Empty)
            return;

        if (_baseSprites != null)
            _baseSprites[x, y] = sprite;

        if (_renderers == null || _renderers[x, y] == null)
        {
            EnsureLockedRoot();
            SetLockedVisual(x, y, sprite);
            return;
        }

        SpriteRenderer sr = _renderers[x, y];
        MaskedSpriteCellVisual.RemoveImmediate(sr);
        sr.sprite = sprite;
        sr.enabled = true;
        sr.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
        sr.sortingOrder = 64 - y;
        FitToCellCenteredAt(sr, boardBorder.CellSize, boardBorder.CellToLocal(x, y));
    }

    public static void FitToCell(SpriteRenderer sr, float cellSize)
    {
        if (sr == null || sr.sprite == null)
            return;

        Vector3 size = sr.sprite.bounds.size;
        if (size.x <= 0.0001f || size.y <= 0.0001f)
            return;

        sr.transform.localScale = new Vector3(cellSize / size.x, cellSize / size.y, 1f);
    }

    /// <summary>缩放并对齐到格子中心（兼容左下角等非中心 pivot 的精灵）。</summary>
    public static void FitToCellCentered(SpriteRenderer sr, float cellSize)
    {
        FitToCellCenteredAt(sr, cellSize, Vector3.zero);
    }

    /// <summary>在 anchorLocal（通常为格心）处居中 fit 精灵，不覆盖锚点以外的布局意图。</summary>
    public static void FitToCellCenteredAt(SpriteRenderer sr, float cellSize, Vector3 anchorLocal)
    {
        if (sr == null || sr.sprite == null || cellSize <= 0.0001f)
            return;

        Vector3 size = sr.sprite.bounds.size;
        if (size.x <= 0.0001f || size.y <= 0.0001f)
            return;

        float sx = cellSize / size.x;
        float sy = cellSize / size.y;
        sr.transform.localScale = new Vector3(sx, sy, 1f);
        Vector3 center = sr.sprite.bounds.center;
        sr.transform.localPosition = anchorLocal + new Vector3(-center.x * sx, -center.y * sy, 0f);
    }

    public static void FitTransformToCellCentered(Transform target, Sprite sprite, float cellSize)
    {
        if (target == null || sprite == null || cellSize <= 0.0001f)
            return;

        Vector3 size = sprite.bounds.size;
        if (size.x <= 0.0001f || size.y <= 0.0001f)
            return;

        float sx = cellSize / size.x;
        float sy = cellSize / size.y;
        target.localScale = new Vector3(sx, sy, 1f);
        Vector3 center = sprite.bounds.center;
        target.localPosition = new Vector3(-center.x * sx, -center.y * sy, 0f);
    }

    public static void ApplyPlayfieldMask(SpriteRenderer sr)
    {
        if (sr != null)
            sr.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
    }

    private static Sprite GetFallbackSprite()
    {
        if (_fallbackSprite != null)
            return _fallbackSprite;

        var texture = Texture2D.whiteTexture;
        _fallbackSprite = Sprite.Create(
            texture,
            new Rect(0f, 0f, texture.width, texture.height),
            new Vector2(0.5f, 0.5f),
            texture.width);
        return _fallbackSprite;
    }

    private Color ResolveWaterUnderlayTint(int x, int y)
    {
        if (_waterUnderlayTints != null && _waterUnderlayTints[x, y].a > 0.0001f)
            return _waterUnderlayTints[x, y];

        if (_waterEffect != null)
            return _waterEffect.SessionTintColor;

        return GrayscaleTintSprite.DefaultWaterTint;
    }

    private Color ResolveLavaTint(int x, int y)
    {
        if (_lavaTints != null && _lavaTints[x, y].a > 0.0001f)
            return _lavaTints[x, y];

        if (_lavaEffect != null)
            return _lavaEffect.SessionTintColor;

        return GrayscaleTintSprite.DefaultLavaTint;
    }

    private bool TryReadWaterCellTint(int x, int y, out Color tint)
    {
        tint = default;
        if (_liquidAmount != null && _liquidAmount[x, y] >= WaterRuntime.MinLiquid)
            return TryReadLiquidCellTint(x, y, out tint);

        if (_renderers == null)
            return false;

        SpriteRenderer cellRoot = _renderers[x, y];
        return cellRoot != null && TryReadTintFromRenderer(cellRoot, out tint);
    }

    private bool TryReadLiquidCellTint(int x, int y, out Color tint)
    {
        tint = default;
        if (_waterUnderlayTints != null && _waterUnderlayTints[x, y].a > 0.0001f)
        {
            tint = _waterUnderlayTints[x, y];
            return true;
        }

        if (_liquidRenderers != null && _liquidRenderers[x, y] != null)
            return TryReadTintFromRenderer(_liquidRenderers[x, y], out tint);

        return false;
    }

    private static bool TryReadTintFromRenderer(SpriteRenderer cellRoot, out Color tint)
    {
        tint = default;
        if (cellRoot == null)
            return false;

        Transform content = cellRoot.transform.Find(MaskedSpriteCellVisual.ContentChildName);
        if (content == null)
            return false;

        return GrayscaleTintSprite.TryReadTint(content.GetComponent<SpriteRenderer>(), out tint);
    }

    private void ApplyWaterFilledVisual(int x, int y, Color? tintOverride = null)
    {
        if (_renderers == null || _containsWater == null || !_containsWater[x, y])
            return;

        if (_waterEffect == null || boardBorder == null)
            return;

        EnsureLockedRoot();

        Color tint = ResolveWaterUnderlayTint(x, y);
        if (tintOverride.HasValue && tintOverride.Value.a > 0.0001f)
            tint = tintOverride.Value;
        Vector3 cellLocal = boardBorder.CellToLocal(x, y);
        int blockOrder = 64 - y;
        SpriteRenderer existing = _waterUnderlayRenderers != null ? _waterUnderlayRenderers[x, y] : null;

        if (_waterUnderlayRenderers != null)
        {
            _waterUnderlayRenderers[x, y] = WaterFilledCellVisual.ApplyUnderlay(
                _lockedRoot,
                cellLocal,
                blockOrder,
                _waterEffect,
                tint,
                boardBorder,
                x,
                y,
                boardBorder.CellSize,
                existing);
        }

        if (_renderers[x, y] != null)
            WaterFilledCellVisual.RemoveLegacyChildUnderlay(_renderers[x, y].transform);

        if (IsBurning(x, y))
            Extinguish(x, y);
    }
}
