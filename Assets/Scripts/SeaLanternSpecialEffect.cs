using UnityEngine;

/// <summary>
/// 海晶灯：锁定后与下落中按配置的多张贴图循环播放。
/// 创建：Tools → Tetris → 特殊效果 → 海晶灯
/// </summary>
public class SeaLanternSpecialEffect : PieceEffect
{
    [Header("动画")]
    [ChineseLabel("循环贴图（建议 5 张）")]
    [SerializeField] private Sprite[] animationFrames;

    [ChineseLabel("动画帧率")]
    [SerializeField, Min(0.1f)] private float animationFps = 8f;

    [ChineseLabel("剪贴蒙版（可空）")]
    [SerializeField] private Sprite maskSprite;

    public override string EffectId => PieceShape.EffectSeaLantern;

    public override BoardCellKind PlaceCellKind => BoardCellKind.Solid;

    public float AnimationFps => animationFps;

    public Sprite[] GetAnimationFrames()
    {
        if (animationFrames == null || animationFrames.Length == 0)
            return System.Array.Empty<Sprite>();

        int valid = 0;
        for (int i = 0; i < animationFrames.Length; i++)
        {
            if (animationFrames[i] != null)
                valid++;
        }

        if (valid == 0)
            return System.Array.Empty<Sprite>();

        if (valid == animationFrames.Length)
            return animationFrames;

        var compact = new Sprite[valid];
        int write = 0;
        for (int i = 0; i < animationFrames.Length; i++)
        {
            if (animationFrames[i] == null)
                continue;
            compact[write++] = animationFrames[i];
        }

        return compact;
    }

    /// <summary>写入序列帧运行时字段（由形状库 StampRuntimeMeta 调用）。</summary>
    public void StampRuntimeMeta(PieceShape shape)
    {
        if (shape == null)
            return;

        shape.animatedFrames = null;
        shape.animatedFps = 10f;
        shape.animatedMaskSprite = null;
        shape.useAnimatedGrayscaleTint = false;
        shape.animatedGrayscaleTintId = null;

        Sprite[] frames = GetAnimationFrames();
        if (frames == null || frames.Length == 0)
            return;

        shape.animatedFrames = frames;
        shape.animatedFps = animationFps;
        shape.animatedMaskSprite = maskSprite != null ? maskSprite : frames[0];
        if (shape.stampedSprite == null)
            shape.stampedSprite = frames[0];
    }

    private void OnValidate()
    {
        if (animationFps < 0.1f)
            animationFps = 0.1f;
    }
}
