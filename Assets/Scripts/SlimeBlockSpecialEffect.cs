using UnityEngine;

/// <summary>
/// 粘液块（已与普通块下落隔离）：
/// 1) 普通下落块：仅正下方是场上粘液 → 立刻锁定；
/// 2) 粘液下落块：四向碰到场上粘液，或上下/左右碰到固体 → 立刻锁定；
///    但「不受粘液影响的形状库」的场上格：粘液落下时不因左右相邻而粘住。
/// 自然下落 / 软降 / 硬降（硬降逐格检测）均生效。
/// 创建：Tools → Tetris → 特殊效果 → 粘液块
/// </summary>
public class SlimeBlockSpecialEffect : PieceEffect
{
    [Header("标签")]
    [ChineseLabel("粘液块标签")]
    [SerializeField] private string slimeTag = PieceShape.EffectSlime;

    [Header("免疫")]
    [ChineseLabel("不受粘液影响的形状库")]
    [Tooltip("粘液下落时，不会因左右贴到这些库的方块而立刻粘住")]
    [SerializeField] private PieceShapeLibrary[] slimeImmuneLibraries;

    public override string EffectId =>
        string.IsNullOrWhiteSpace(slimeTag)
            ? PieceShape.EffectSlime
            : slimeTag.Trim();

    public override BoardCellKind PlaceCellKind => BoardCellKind.Solid;

    public string SlimeTag => EffectId;

    public PieceShapeLibrary[] SlimeImmuneLibraries => slimeImmuneLibraries;

    /// <summary>场上格的来源库名是否在免疫列表中（用于粘液左右不粘）。</summary>
    public bool IsSourceLibraryImmune(string sourceLibraryName)
    {
        if (string.IsNullOrEmpty(sourceLibraryName) ||
            slimeImmuneLibraries == null ||
            slimeImmuneLibraries.Length == 0)
            return false;

        for (int i = 0; i < slimeImmuneLibraries.Length; i++)
        {
            PieceShapeLibrary lib = slimeImmuneLibraries[i];
            if (lib == null)
                continue;

            if (string.Equals(lib.name, sourceLibraryName, System.StringComparison.OrdinalIgnoreCase))
                return true;
            if (string.Equals(lib.LibraryName, sourceLibraryName, System.StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    /// <summary>从选择器中取当前配置的粘液效果（带免疫列表的那份）。</summary>
    public static SlimeBlockSpecialEffect FindConfigured(PieceShape fallingSlime = null)
    {
        if (fallingSlime != null &&
            fallingSlime.sourceLibrary != null &&
            fallingSlime.sourceLibrary.TryGetEffect(out SlimeBlockSpecialEffect onSource) &&
            onSource != null)
            return onSource;

        PieceShapeLibrarySelector selector = Object.FindObjectOfType<PieceShapeLibrarySelector>();
        if (selector != null)
            return selector.FindSlimeEffect();

        return null;
    }

    private void OnValidate()
    {
        if (string.IsNullOrWhiteSpace(slimeTag))
            slimeTag = PieceShape.EffectSlime;
    }
}
