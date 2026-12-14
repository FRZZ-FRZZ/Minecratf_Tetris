using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 控制本局启用哪些材质形状库（拖入 PieceShapeLibrary 资源）。
/// 可切换为仅使用测试形状库。
/// </summary>
[AddComponentMenu("Tetris/Piece Shape Library Selector")]
public class PieceShapeLibrarySelector : MonoBehaviour
{
    private struct FollowUpRequest
    {
        public PieceShape PendingShape;
        public int RemainingSlots;
    }

    [Header("形状库")]
    [ChineseLabel("启用的形状库")]
    [SerializeField] private PieceShapeLibrary[] libraries;

    [Header("测试库")]
    [ChineseLabel("启用测试库")]
    [SerializeField] private bool useTestLibraries;

    [ChineseLabel("测试形状库")]
    [SerializeField] private PieceShapeLibrary[] testLibraries;

    [ChineseLabel("测试库可连续相同")]
    [SerializeField] private bool testLibraryAllowConsecutiveSame = true;

    [Header("标识符抽取")]
    [ChineseLabel("避开相同标识概率")]
    [SerializeField, Range(0f, 1f)] private float sameIdAvoidChance = 0.8f;

    [ChineseLabel("相同标识最多连续")]
    [SerializeField, Min(1)] private int maxSameIdStreak = 3;

    [ChineseLabel("同一形状库最多连续")]
    [SerializeField, Min(1)] private int maxSameLibraryStreak = 2;

    private readonly List<FollowUpRequest> _followUps = new List<FollowUpRequest>();
    private readonly List<PieceShape> _readyFollowUps = new List<PieceShape>();
    private string _lastTrailingId = string.Empty;
    private int _sameIdStreak;
    private PieceShapeLibrary _lastLibrary;
    private int _sameLibraryStreak;
    private bool _drawPoolInitialized;
    private bool _cachedUseTestLibraries;
    private int _drawPoolVersion = 1;
    private bool _warnedEmptyTestPool;

    /// <summary>当前用于随机抽取的形状库（测试开关打开时为测试库）。</summary>
    public IReadOnlyList<PieceShapeLibrary> Libraries => GetDrawLibraries();

    public bool UseTestLibraries => useTestLibraries;

    public bool TestLibraryAllowConsecutiveSame => testLibraryAllowConsecutiveSame;

    /// <summary>测试库且允许连续相同，或可抽库/形状不足两种时，跳过标识/库连续限制。</summary>
    private bool UseDrawRestrictions =>
        !(useTestLibraries && testLibraryAllowConsecutiveSame) &&
        !HasInsufficientVarietyForDrawRestrictions();

    /// <summary>
    /// 自定义形状库筛后只剩一个库，或可抽形状只剩一个时：无法也不应禁止连续相同。
    /// </summary>
    private bool HasInsufficientVarietyForDrawRestrictions()
    {
        EnsureReady();
        PieceShapeLibrary[] draw = GetDrawLibraries();
        if (draw == null || draw.Length == 0)
            return true;

        int eligibleLibraries = 0;
        int eligibleShapes = 0;
        for (int i = 0; i < draw.Length; i++)
        {
            PieceShapeLibrary lib = draw[i];
            if (!IsLibraryEligible(lib, null, null))
                continue;

            eligibleLibraries++;
            var shapes = lib.Shapes;
            for (int s = 0; s < shapes.Count; s++)
            {
                PieceShape shape = shapes[s];
                if (shape == null)
                    continue;
                if (!MoreSettingsStore.FluidSystem &&
                    PieceShape.TryGetFluidPieceKind(shape, out _))
                    continue;
                eligibleShapes++;
            }

            if (eligibleLibraries > 1 && eligibleShapes > 1)
                return false;
        }

        return eligibleLibraries <= 1 || eligibleShapes <= 1;
    }

    /// <summary>抽取池版本；开关测试库时递增，供预抽队列失效。</summary>
    public int DrawPoolVersion
    {
        get
        {
            SyncDrawPoolMode();
            return _drawPoolVersion;
        }
    }

    private void Update()
    {
        SyncDrawPoolMode();
    }

    /// <summary>随机抽取用的形状库。</summary>
    private PieceShapeLibrary[] GetDrawLibraries()
    {
        SyncDrawPoolMode();
        return useTestLibraries ? testLibraries : libraries;
    }

    private void SyncDrawPoolMode()
    {
        if (!_drawPoolInitialized)
        {
            _drawPoolInitialized = true;
            _cachedUseTestLibraries = useTestLibraries;
            WarnEmptyTestPoolIfNeeded();
            return;
        }

        if (useTestLibraries == _cachedUseTestLibraries)
        {
            WarnEmptyTestPoolIfNeeded();
            return;
        }

        _cachedUseTestLibraries = useTestLibraries;
        _drawPoolVersion++;
        // 切换抽取池后旧跟随/连续计数不再适用
        _followUps.Clear();
        _readyFollowUps.Clear();
        _lastTrailingId = string.Empty;
        _sameIdStreak = 0;
        _lastLibrary = null;
        _sameLibraryStreak = 0;
        _warnedEmptyTestPool = false;
        WarnEmptyTestPoolIfNeeded();
    }

    private void WarnEmptyTestPoolIfNeeded()
    {
        if (!useTestLibraries || _warnedEmptyTestPool)
            return;

        EnsureLibrariesReady(testLibraries);
        if (CountNonEmptyLibraries(testLibraries) > 0)
            return;

        _warnedEmptyTestPool = true;
        Debug.LogWarning(
            "[PieceShapeLibrarySelector] 已启用测试库，但测试形状库为空或未加载到形状。",
            this);
    }

    public void EnsureReady()
    {
        EnsureLibrariesReady(libraries);
        EnsureLibrariesReady(testLibraries);
        SyncDrawPoolMode();
    }

    private static void EnsureLibrariesReady(PieceShapeLibrary[] libs)
    {
        if (libs == null)
            return;

        for (int i = 0; i < libs.Length; i++)
        {
            if (libs[i] != null)
                libs[i].EnsureLoaded();
        }
    }

    private static int CountNonEmptyLibraries(PieceShapeLibrary[] libs)
    {
        if (libs == null)
            return 0;

        int n = 0;
        for (int i = 0; i < libs.Length; i++)
        {
            if (libs[i] != null && libs[i].Count > 0)
                n++;
        }

        return n;
    }

    public int TotalShapeCount
    {
        get
        {
            EnsureReady();
            PieceShapeLibrary[] draw = GetDrawLibraries();
            if (draw == null)
                return 0;

            int total = 0;
            for (int i = 0; i < draw.Length; i++)
            {
                if (draw[i] == null)
                    continue;
                total += draw[i].Count;
            }

            return total;
        }
    }

    /// <summary>
    /// 双重权重抽形状（每次独立完整抽一次）：
    /// 1) 第一层：按各库「第一层-库权重」抽中一个形状库；
    /// 2) 第二层：在该库内按形状 JSON 权重抽形状。
    /// 「启用随机形状」开启时：忽略全部权重，在所有合格形状中等概率抽取。
    /// 另：名称末尾数字为标识符；默认 80% 避开与上一颗相同标识，且相同标识最多连续 3 次；
    /// 同一形状库最多连续抽 2 次。
    /// 自定义形状库筛后仅剩一个库，或可抽形状仅一个时，不启用上述连续限制。
    /// </summary>
    public PieceShape CreateWeightedRandomClone()
    {
        if (!UseDrawRestrictions)
            return CreateRandomCloneFiltered(null, null);

        string excludeId = null;
        if (!string.IsNullOrEmpty(_lastTrailingId))
        {
            if (_sameIdStreak >= Mathf.Max(1, maxSameIdStreak) ||
                Random.value < Mathf.Clamp01(sameIdAvoidChance))
            {
                excludeId = _lastTrailingId;
            }
        }

        PieceShapeLibrary excludeLib = null;
        if (_lastLibrary != null &&
            _sameLibraryStreak >= Mathf.Max(1, maxSameLibraryStreak))
        {
            excludeLib = _lastLibrary;
        }

        return CreateWeightedRandomCloneFilteredWithFallback(excludeId, excludeLib);
    }

    /// <summary>抽取非流体形状（排除水/熔岩）；供命令方块等场上生成使用，不改抽取历史。</summary>
    public PieceShape CreateRandomNonFluidClone()
    {
        EnsureReady();
        for (int attempt = 0; attempt < 48; attempt++)
        {
            PieceShape shape = CreateRandomCloneFiltered(null, null);
            if (shape == null)
                break;
            if (!PieceShape.TryGetFluidPieceKind(shape, out _))
                return shape;
        }

        PieceShapeLibrary[] draw = GetDrawLibraries();
        if (draw == null)
            return null;

        var pool = new System.Collections.Generic.List<PieceShape>(64);
        for (int i = 0; i < draw.Length; i++)
        {
            PieceShapeLibrary lib = draw[i];
            if (!IsLibraryEligible(lib, null, null))
                continue;
            if (lib.TryGetEffect<WaterSpecialEffect>(out _) ||
                lib.TryGetEffect<LavaSpecialEffect>(out _))
                continue;

            var shapes = lib.Shapes;
            for (int s = 0; s < shapes.Count; s++)
            {
                PieceShape shape = shapes[s];
                if (shape == null || PieceShape.TryGetFluidPieceKind(shape, out _))
                    continue;
                PieceShape clone = shape.Clone();
                lib.StampRuntimeMeta(clone);
                pool.Add(clone);
            }
        }

        if (pool.Count == 0)
            return null;

        return pool[UnityEngine.Random.Range(0, pool.Count)];
    }

    /// <summary>若候选打破标识/形状库连续硬限制，则改抽合规形状。</summary>
    public PieceShape EnforceDrawHardCaps(PieceShape candidate)
    {
        if (candidate == null)
            return CreateWeightedRandomClone();

        if (!UseDrawRestrictions)
            return candidate;

        // Follow-Up 插入件必须原样交付，否则同库连续上限会吞掉传送门等跟随效果
        if (candidate.isFollowUpInsert)
            return candidate;

        bool idViolates =
            !string.IsNullOrEmpty(_lastTrailingId) &&
            _sameIdStreak >= Mathf.Max(1, maxSameIdStreak) &&
            GetTrailingId(candidate.name) == _lastTrailingId;

        bool libViolates =
            _lastLibrary != null &&
            _sameLibraryStreak >= Mathf.Max(1, maxSameLibraryStreak) &&
            IsSameLibrary(candidate.sourceLibrary, _lastLibrary);

        if (!idViolates && !libViolates)
            return candidate;

        string excludeId = idViolates ? _lastTrailingId : null;
        PieceShapeLibrary excludeLib = libViolates ? _lastLibrary : null;

        // 优先保住「同库连续」硬限制，再放宽标识排除
        PieceShape redraw = CreateWeightedRandomCloneFilteredWithFallback(excludeId, excludeLib);
        return redraw != null ? redraw : candidate;
    }

    /// <summary>
    /// 带回退的抽取：无结果时逐步放宽，但尽量先保持排除形状库，
    /// 避免「同库已达上限 + 标识也排除」时直接放开同库。
    /// </summary>
    private PieceShape CreateWeightedRandomCloneFilteredWithFallback(
        string excludeTrailingId,
        PieceShapeLibrary excludeLibrary)
    {
        PieceShape shape = CreateRandomCloneFiltered(excludeTrailingId, excludeLibrary);
        if (shape != null)
            return shape;

        if (excludeLibrary != null && !string.IsNullOrEmpty(excludeTrailingId))
        {
            // 先只排除库（允许同标识），保证「抽满 2 个必须换库」
            shape = CreateRandomCloneFiltered(null, excludeLibrary);
            if (shape != null)
                return shape;
            // 再只排除标识（允许同库）——仅当场上没有其它可用库时才会走到
            shape = CreateRandomCloneFiltered(excludeTrailingId, null);
            if (shape != null)
                return shape;
        }
        else if (excludeLibrary != null)
        {
            shape = CreateRandomCloneFiltered(null, null);
            if (shape != null)
                return shape;
        }
        else if (!string.IsNullOrEmpty(excludeTrailingId))
        {
            shape = CreateRandomCloneFiltered(null, null);
            if (shape != null)
                return shape;
        }

        return null;
    }

    /// <summary>兼容旧名，等同 <see cref="EnforceDrawHardCaps"/>。</summary>
    public PieceShape EnforceTrailingIdHardCap(PieceShape candidate) =>
        EnforceDrawHardCaps(candidate);

    /// <summary>按当前设置抽形状：随机形状=等概率；否则双重权重。</summary>
    private PieceShape CreateRandomCloneFiltered(
        string excludeTrailingId,
        PieceShapeLibrary excludeLibrary)
    {
        if (MoreSettingsStore.RandomShapes)
            return CreateUniformRandomCloneFiltered(excludeTrailingId, excludeLibrary);

        return CreateWeightedRandomCloneFiltered(excludeTrailingId, excludeLibrary);
    }

    private PieceShape CreateWeightedRandomCloneFiltered(
        string excludeTrailingId,
        PieceShapeLibrary excludeLibrary)
    {
        PieceShapeLibrary pickedLib = PickLibraryByFirstLayerWeight(excludeTrailingId, excludeLibrary);
        if (pickedLib == null)
            return null;

        return CreateWeightedCloneFromLibrary(pickedLib, excludeTrailingId);
    }

    /// <summary>忽略库/形状权重，在所有合格形状中等概率抽取。</summary>
    private PieceShape CreateUniformRandomCloneFiltered(
        string excludeTrailingId,
        PieceShapeLibrary excludeLibrary)
    {
        EnsureReady();
        PieceShapeLibrary[] draw = GetDrawLibraries();
        if (draw == null)
            return null;

        int total = 0;
        for (int i = 0; i < draw.Length; i++)
        {
            PieceShapeLibrary lib = draw[i];
            if (!IsLibraryEligible(lib, excludeTrailingId, excludeLibrary))
                continue;
            total += CountEligibleShapesInLibrary(lib, excludeTrailingId);
        }

        if (total <= 0)
            return null;

        int roll = Random.Range(0, total);
        for (int i = 0; i < draw.Length; i++)
        {
            PieceShapeLibrary lib = draw[i];
            if (!IsLibraryEligible(lib, excludeTrailingId, excludeLibrary))
                continue;

            var shapes = lib.Shapes;
            for (int s = 0; s < shapes.Count; s++)
            {
                if (!IsShapeEligibleForDraw(shapes[s], excludeTrailingId))
                    continue;
                if (roll == 0)
                {
                    PieceShape clone = shapes[s].Clone();
                    lib.StampRuntimeMeta(clone);
                    return clone;
                }

                roll--;
            }
        }

        return null;
    }

    private static int CountEligibleShapesInLibrary(PieceShapeLibrary lib, string excludeTrailingId)
    {
        if (lib == null)
            return 0;

        var shapes = lib.Shapes;
        int count = 0;
        for (int s = 0; s < shapes.Count; s++)
        {
            if (IsShapeEligibleForDraw(shapes[s], excludeTrailingId))
                count++;
        }

        return count;
    }

    private static bool IsShapeEligibleForDraw(PieceShape shape, string excludeTrailingId)
    {
        if (shape == null)
            return false;
        if (!string.IsNullOrEmpty(excludeTrailingId) &&
            GetTrailingId(shape.name) == excludeTrailingId)
            return false;
        if (!MoreSettingsStore.FluidSystem && PieceShape.TryGetFluidPieceKind(shape, out _))
            return false;
        return true;
    }

    /// <summary>第一层：按库权重抽库（每次调用独立重抽）。</summary>
    private PieceShapeLibrary PickLibraryByFirstLayerWeight(
        string excludeTrailingId = null,
        PieceShapeLibrary excludeLibrary = null)
    {
        EnsureReady();
        PieceShapeLibrary[] draw = GetDrawLibraries();
        if (draw == null)
            return null;

        float totalLibWeight = 0f;
        for (int i = 0; i < draw.Length; i++)
        {
            PieceShapeLibrary lib = draw[i];
            if (!IsLibraryEligible(lib, excludeTrailingId, excludeLibrary))
                continue;
            totalLibWeight += lib.LibraryWeight;
        }

        if (totalLibWeight <= 0f)
            return null;

        float libRoll = Random.Range(0f, totalLibWeight);
        if (libRoll >= totalLibWeight)
            libRoll = totalLibWeight * (1f - 1e-6f);

        PieceShapeLibrary pickedLib = null;
        for (int i = 0; i < draw.Length; i++)
        {
            PieceShapeLibrary lib = draw[i];
            if (!IsLibraryEligible(lib, excludeTrailingId, excludeLibrary))
                continue;

            float w = lib.LibraryWeight;
            if (libRoll < w)
                return lib;

            libRoll -= w;
            pickedLib = lib; // 浮点边界兜底
        }

        return pickedLib;
    }

    /// <summary>自定义形状库总开关打开，且当前抽取池里每个有形状的库都被禁用。</summary>
    public bool AreAllShapeLibrariesDrawDisabled()
    {
        if (!MoreSettingsStore.ShapeLibrary)
            return false;

        PieceShapeLibrary[] draw = GetDrawLibraries();
        if (draw == null || draw.Length == 0)
            return false;

        bool any = false;
        for (int i = 0; i < draw.Length; i++)
        {
            PieceShapeLibrary lib = draw[i];
            if (lib == null || lib.Count <= 0)
                continue;

            any = true;
            if (ShapeLibraryDrawStore.AllowsDraw(lib.LibraryName))
                return false;
        }

        return any;
    }

    private static bool IsLibraryEligible(
        PieceShapeLibrary lib,
        string excludeTrailingId,
        PieceShapeLibrary excludeLibrary)
    {
        if (lib == null || lib.Count == 0)
            return false;
        if (!ShapeLibraryDrawStore.AllowsDraw(lib.LibraryName))
            return false;
        // 纯随机模式忽略库权重；权重模式仍要求库权重 > 0
        if (!MoreSettingsStore.RandomShapes && lib.LibraryWeight <= 0f)
            return false;
        if (excludeLibrary != null && IsSameLibrary(lib, excludeLibrary))
            return false;
        if (!MoreSettingsStore.FluidSystem && !LibraryHasNonFluidShape(lib, excludeTrailingId))
            return false;
        if (string.IsNullOrEmpty(excludeTrailingId))
            return true;
        return LibraryHasShapeOutsideTrailingId(lib, excludeTrailingId);
    }

    private static bool LibraryHasNonFluidShape(PieceShapeLibrary lib, string excludeTrailingId)
    {
        var shapes = lib.Shapes;
        for (int s = 0; s < shapes.Count; s++)
        {
            PieceShape shape = shapes[s];
            if (shape == null)
                continue;
            if (!string.IsNullOrEmpty(excludeTrailingId) &&
                GetTrailingId(shape.name) == excludeTrailingId)
                continue;
            if (PieceShape.TryGetFluidPieceKind(shape, out _))
                continue;
            return true;
        }

        return false;
    }

    private static bool IsSameLibrary(PieceShapeLibrary a, PieceShapeLibrary b)
    {
        if (a == null || b == null)
            return false;
        if (a == b)
            return true;
        return !string.IsNullOrEmpty(a.LibraryName) &&
               string.Equals(a.LibraryName, b.LibraryName, System.StringComparison.OrdinalIgnoreCase);
    }

    private static bool LibraryHasShapeOutsideTrailingId(PieceShapeLibrary lib, string excludeTrailingId)
    {
        var shapes = lib.Shapes;
        for (int s = 0; s < shapes.Count; s++)
        {
            if (shapes[s] == null)
                continue;
            if (GetTrailingId(shapes[s].name) != excludeTrailingId)
                return true;
        }

        return false;
    }

    /// <summary>第二层：在指定库内按形状权重抽形状。</summary>
    private static PieceShape CreateWeightedCloneFromLibrary(
        PieceShapeLibrary lib,
        string excludeTrailingId = null)
    {
        if (lib == null || lib.Count == 0)
            return null;

        var shapes = lib.Shapes;
        int totalWeight = 0;
        for (int s = 0; s < shapes.Count; s++)
        {
            if (shapes[s] == null)
                continue;
            if (!string.IsNullOrEmpty(excludeTrailingId) &&
                GetTrailingId(shapes[s].name) == excludeTrailingId)
                continue;
            if (!MoreSettingsStore.FluidSystem && PieceShape.TryGetFluidPieceKind(shapes[s], out _))
                continue;
            totalWeight += lib.GetWeight(s);
        }

        if (totalWeight <= 0)
            return null;

        int roll = Random.Range(0, totalWeight);
        for (int s = 0; s < shapes.Count; s++)
        {
            if (shapes[s] == null)
                continue;
            if (!string.IsNullOrEmpty(excludeTrailingId) &&
                GetTrailingId(shapes[s].name) == excludeTrailingId)
                continue;
            if (!MoreSettingsStore.FluidSystem && PieceShape.TryGetFluidPieceKind(shapes[s], out _))
                continue;

            int w = lib.GetWeight(s);
            if (roll < w)
            {
                PieceShape clone = shapes[s].Clone();
                lib.StampRuntimeMeta(clone);
                return clone;
            }

            roll -= w;
        }

        return null;
    }

    /// <summary>解析形状名末尾连续数字，如 dirt1→1、oak_wood12→12。</summary>
    public static string GetTrailingId(string shapeName)
    {
        if (string.IsNullOrEmpty(shapeName))
            return string.Empty;

        int end = shapeName.Length - 1;
        if (end < 0 || !char.IsDigit(shapeName[end]))
            return string.Empty;

        int start = end;
        while (start > 0 && char.IsDigit(shapeName[start - 1]))
            start--;

        return shapeName.Substring(start, end - start + 1);
    }

    private void RecordDrawnHistory(PieceShape drawn)
    {
        if (drawn == null)
            return;

        string id = GetTrailingId(drawn.name);
        if (!string.IsNullOrEmpty(id) && id == _lastTrailingId)
            _sameIdStreak++;
        else
        {
            _lastTrailingId = id;
            _sameIdStreak = string.IsNullOrEmpty(id) ? 0 : 1;
        }

        PieceShapeLibrary lib = drawn.sourceLibrary;
        if (lib != null && IsSameLibrary(lib, _lastLibrary))
            _sameLibraryStreak++;
        else
        {
            _lastLibrary = lib;
            _sameLibraryStreak = lib != null ? 1 : 0;
        }
    }

    /// <summary>兼容旧接口：收集每种形状各一份（不再按权重复制多份）。</summary>
    public void CollectShapesForBag(List<PieceShape> dst)
    {
        PieceShapeLibrary[] draw = GetDrawLibraries();
        if (dst == null || draw == null)
            return;

        EnsureReady();
        for (int i = 0; i < draw.Length; i++)
        {
            if (draw[i] != null)
                draw[i].CollectShapesForBag(dst);
        }
    }

    public void NotifyBeforeLock(TetrisBoard board, PieceShape lockingShape, int originX, int originY)
    {
        if (!MoreSettingsStore.PieceSpecialEffects)
            return;
        if (board == null || lockingShape == null)
            return;

        // 棋盘效果仍通知全部已配置库（含未参与抽取的正式库），避免测试模式下火焰/玻璃/TNT 失效
        ForEachUniqueConfiguredLibrary(lib =>
            lib.NotifyBeforeLock(board, lockingShape, originX, originY));
    }

    /// <summary>取任一已配置库上的粘液特殊效果。</summary>
    public SlimeBlockSpecialEffect FindSlimeEffect()
    {
        EnsureReady();
        SlimeBlockSpecialEffect found = FindSlimeEffectIn(libraries);
        if (found != null)
            return found;
        return FindSlimeEffectIn(testLibraries);
    }

    /// <summary>取任一已配置库上的硫方怪特殊效果。</summary>
    public SulfurMonsterSpecialEffect FindSulfurMonsterEffect()
    {
        EnsureReady();
        SulfurMonsterSpecialEffect found = FindSulfurMonsterEffectIn(libraries);
        if (found != null)
            return found;
        return FindSulfurMonsterEffectIn(testLibraries);
    }

    private static SlimeBlockSpecialEffect FindSlimeEffectIn(PieceShapeLibrary[] libs)
    {
        if (libs == null)
            return null;

        for (int i = 0; i < libs.Length; i++)
        {
            if (libs[i] != null &&
                libs[i].TryGetEffect(out SlimeBlockSpecialEffect slime) &&
                slime != null)
                return slime;
        }

        return null;
    }

    private static SulfurMonsterSpecialEffect FindSulfurMonsterEffectIn(PieceShapeLibrary[] libs)
    {
        if (libs == null)
            return null;

        for (int i = 0; i < libs.Length; i++)
        {
            if (libs[i] != null &&
                libs[i].TryGetEffect(out SulfurMonsterSpecialEffect sulfur) &&
                sulfur != null)
                return sulfur;
        }

        return null;
    }

    public void NotifyAfterBoardChanged(TetrisBoard board)
    {
        if (!MoreSettingsStore.PieceSpecialEffects)
            return;
        if (board == null)
            return;

        ForEachUniqueConfiguredLibrary(lib => lib.NotifyAfterBoardChanged(board));
    }

    /// <summary>遍历正式库 + 测试库（引用去重）。</summary>
    public void CollectConfiguredLibraries(List<PieceShapeLibrary> dst)
    {
        if (dst == null)
            return;

        dst.Clear();
        EnsureReady();
        var seen = new HashSet<PieceShapeLibrary>();
        AppendUniqueLibraries(libraries, seen, lib => dst.Add(lib));
        AppendUniqueLibraries(testLibraries, seen, lib => dst.Add(lib));
    }

    /// <summary>遍历正式库 + 测试库（引用去重）。</summary>
    private void ForEachUniqueConfiguredLibrary(System.Action<PieceShapeLibrary> action)
    {
        if (action == null)
            return;

        EnsureReady();
        var seen = new HashSet<PieceShapeLibrary>();
        AppendUniqueLibraries(libraries, seen, action);
        AppendUniqueLibraries(testLibraries, seen, action);
    }

    private static void AppendUniqueLibraries(
        PieceShapeLibrary[] libs,
        HashSet<PieceShapeLibrary> seen,
        System.Action<PieceShapeLibrary> action)
    {
        if (libs == null)
            return;

        for (int i = 0; i < libs.Length; i++)
        {
            PieceShapeLibrary lib = libs[i];
            if (lib == null || !seen.Add(lib))
                continue;
            action(lib);
        }
    }

    public void NotifyShapeDrawn(PieceShape drawn)
    {
        if (drawn == null)
            return;

        RecordDrawnHistory(drawn);

        if (!MoreSettingsStore.PieceSpecialEffects)
            return;

        PieceShapeLibrary library = drawn.sourceLibrary;
        if (library != null)
            library.NotifyShapeDrawn(drawn, this);
    }

    /// <summary>推进跟随倒计时，取出已到期的跟随形状（可能连续多颗排队）。</summary>
    public PieceShape TakeReadyFollowUp()
    {
        // 已有就绪跟随则先取完，避免同一帧内重复推进倒计时
        if (_readyFollowUps.Count == 0)
            AdvanceFollowUps();

        while (_readyFollowUps.Count > 0)
        {
            int last = _readyFollowUps.Count - 1;
            PieceShape shape = _readyFollowUps[last];
            _readyFollowUps.RemoveAt(last);

            if (!MoreSettingsStore.FluidSystem && PieceShape.TryGetFluidPieceKind(shape, out _))
                continue;

            return shape;
        }

        return null;
    }

    /// <summary>预览：已就绪的跟随，或下一抽就会到期的跟随。</summary>
    public PieceShape PeekNextFollowUp()
    {
        if (!MoreSettingsStore.FluidSystem)
        {
            for (int i = _readyFollowUps.Count - 1; i >= 0; i--)
            {
                PieceShape ready = _readyFollowUps[i];
                if (ready != null && !PieceShape.TryGetFluidPieceKind(ready, out _))
                    return ready;
            }

            PieceShape imminent = PeekImminentFollowUp();
            if (imminent != null && !PieceShape.TryGetFluidPieceKind(imminent, out _))
                return imminent;
            return null;
        }

        if (_readyFollowUps.Count > 0)
            return _readyFollowUps[_readyFollowUps.Count - 1];
        return PeekImminentFollowUp();
    }

    private void AdvanceFollowUps()
    {
        if (_followUps.Count == 0)
            return;

        for (int i = _followUps.Count - 1; i >= 0; i--)
        {
            FollowUpRequest req = _followUps[i];
            req.RemainingSlots--;
            if (req.RemainingSlots > 0)
            {
                _followUps[i] = req;
                continue;
            }

            _followUps.RemoveAt(i);
            if (req.PendingShape != null)
                _readyFollowUps.Add(req.PendingShape);
        }
    }

    /// <summary>若下一抽就会插入跟随形状，返回它（不消耗）；否则 null。</summary>
    public PieceShape PeekImminentFollowUp()
    {
        for (int i = 0; i < _followUps.Count; i++)
        {
            if (_followUps[i].RemainingSlots == 1)
                return _followUps[i].PendingShape;
        }

        return null;
    }

    public void ScheduleFollowUpShape(PieceShapeLibrary library, string excludeName, int slots)
    {
        if (library == null || slots < 1)
            return;

        PieceShape follow = library.CreateRandomOtherShapeClone(excludeName);
        if (follow == null)
            return;

        follow.isFollowUpInsert = true;
        _followUps.Add(new FollowUpRequest
        {
            PendingShape = follow,
            RemainingSlots = slots
        });
    }

    public void ClearFollowUps()
    {
        _followUps.Clear();
        _readyFollowUps.Clear();
        _lastTrailingId = string.Empty;
        _sameIdStreak = 0;
        _lastLibrary = null;
        _sameLibraryStreak = 0;
    }

    /// <summary>本局开始：为所有已配置水效果按权重抽取灰度映射色（资源去重）。</summary>
    public void RollWaterSessionTints()
    {
        EnsureReady();
        var seenWater = new HashSet<WaterSpecialEffect>();
        RollWaterInArray(libraries, seenWater);
        RollWaterInArray(testLibraries, seenWater);

        var seenLava = new HashSet<LavaSpecialEffect>();
        RollLavaInArray(libraries, seenLava);
        RollLavaInArray(testLibraries, seenLava);
    }

    /// <summary>将所有水效果的本局水色与群系 ID 设为同一值（群系切换用）。</summary>
    public void ApplyWaterSessionTintToAll(Color color, string tintId)
    {
        EnsureReady();
        var seen = new HashSet<WaterSpecialEffect>();
        ApplyWaterTintInArray(libraries, seen, color, tintId);
        ApplyWaterTintInArray(testLibraries, seen, color, tintId);
    }

    private static void RollLavaInArray(PieceShapeLibrary[] libs, HashSet<LavaSpecialEffect> seen)
    {
        if (libs == null)
            return;

        for (int i = 0; i < libs.Length; i++)
        {
            PieceShapeLibrary library = libs[i];
            if (library == null || !library.TryGetEffect(out LavaSpecialEffect lava) || lava == null)
                continue;

            if (!seen.Add(lava))
                continue;

            lava.RollSessionTintColor();
        }
    }

    private static void RollWaterInArray(PieceShapeLibrary[] libs, HashSet<WaterSpecialEffect> seen)
    {
        if (libs == null)
            return;

        for (int i = 0; i < libs.Length; i++)
        {
            PieceShapeLibrary library = libs[i];
            if (library == null || !library.TryGetEffect(out WaterSpecialEffect water) || water == null)
                continue;

            if (!seen.Add(water))
                continue;

            water.RollSessionTintColor();
        }
    }

    private static void ApplyWaterTintInArray(
        PieceShapeLibrary[] libs,
        HashSet<WaterSpecialEffect> seen,
        Color color,
        string tintId)
    {
        if (libs == null)
            return;

        for (int i = 0; i < libs.Length; i++)
        {
            PieceShapeLibrary library = libs[i];
            if (library == null || !library.TryGetEffect(out WaterSpecialEffect water) || water == null)
                continue;

            if (!seen.Add(water))
                continue;

            water.ApplySessionTint(color, tintId);
        }
    }

    /// <summary>
    /// 下落碎玻璃（特殊效果接口的一部分；关闭「启用方块特殊效果」时不执行）。
    /// </summary>
    public void BreakGlassAlongFall(TetrisBoard board, PieceShape shape, int originX, int originY)
    {
        if (!MoreSettingsStore.PieceSpecialEffects)
            return;

        GlassPieceEffect glass = FindGlassEffect();
        if (glass == null || board == null || shape == null)
            return;

        int broken = GlassPieceEffect.BreakGlassOverlapping(board, shape, originX, originY);
        if (broken > 0)
            glass.PlayBreakSfx();
    }

    /// <summary>打碎落点格与四邻玻璃（锁定落稳后补碎用）。</summary>
    public void BreakGlassAffectedByLock(TetrisBoard board, PieceShape shape, int originX, int originY)
    {
        if (!MoreSettingsStore.PieceSpecialEffects)
            return;

        GlassPieceEffect glass = FindGlassEffect();
        if (glass == null || board == null || shape == null)
            return;

        int broken = GlassPieceEffect.BreakGlassAffectedByLock(board, shape, originX, originY);
        if (broken > 0)
            glass.PlayBreakSfx();
    }

    public void BreakGlassAlongFallPath(
        TetrisBoard board,
        PieceShape shape,
        int originX,
        int fromY,
        int toY)
    {
        if (!MoreSettingsStore.PieceSpecialEffects)
            return;

        GlassPieceEffect glass = FindGlassEffect();
        if (glass == null || board == null || shape == null)
            return;

        int lo = Mathf.Min(fromY, toY);
        int hi = Mathf.Max(fromY, toY);
        int broken = 0;
        for (int y = lo; y <= hi; y++)
            broken += GlassPieceEffect.BreakGlassOverlapping(board, shape, originX, y);

        if (broken > 0)
            glass.PlayBreakSfx();
    }

    private GlassPieceEffect FindGlassEffect()
    {
        EnsureReady();
        if (TryFindGlassEffect(libraries, out GlassPieceEffect glass))
            return glass;
        if (TryFindGlassEffect(testLibraries, out glass))
            return glass;
        return null;
    }

    public WaterSpecialEffect FindWaterEffect()
    {
        EnsureReady();
        if (TryFindWaterEffect(libraries, out WaterSpecialEffect water))
            return water;
        if (TryFindWaterEffect(testLibraries, out water))
            return water;
        return null;
    }

    public LavaSpecialEffect FindLavaEffect()
    {
        EnsureReady();
        if (TryFindLavaEffect(libraries, out LavaSpecialEffect lava))
            return lava;
        if (TryFindLavaEffect(testLibraries, out lava))
            return lava;
        return null;
    }

    private static bool TryFindLavaEffect(PieceShapeLibrary[] libs, out LavaSpecialEffect lava)
    {
        lava = null;
        if (libs == null)
            return false;

        for (int i = 0; i < libs.Length; i++)
        {
            if (libs[i] != null && libs[i].TryGetEffect(out lava))
                return true;
        }

        return false;
    }

    private static bool TryFindWaterEffect(PieceShapeLibrary[] libs, out WaterSpecialEffect water)
    {
        water = null;
        if (libs == null)
            return false;

        for (int i = 0; i < libs.Length; i++)
        {
            if (libs[i] != null && libs[i].TryGetEffect(out water))
                return true;
        }

        return false;
    }

    private static bool TryFindGlassEffect(PieceShapeLibrary[] libs, out GlassPieceEffect glass)
    {
        glass = null;
        if (libs == null)
            return false;

        for (int i = 0; i < libs.Length; i++)
        {
            if (libs[i] != null && libs[i].TryGetEffect(out glass))
                return true;
        }

        return false;
    }

    private void Awake()
    {
        EnsureReady();
    }

    private void OnValidate()
    {
        if (maxSameIdStreak < 1)
            maxSameIdStreak = 1;
        if (maxSameLibraryStreak < 1)
            maxSameLibraryStreak = 1;
        sameIdAvoidChance = Mathf.Clamp01(sameIdAvoidChance);
        SyncDrawPoolMode();
    }
}
