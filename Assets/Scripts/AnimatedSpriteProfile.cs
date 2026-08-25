using UnityEngine;

/// <summary>
/// 序列帧/GIF 动画配置：编辑器下从 Sprite 图集自动烘焙帧列表，构建后可直接播放。
/// 创建：右键 → Create → Tetris → 序列帧动画配置
/// </summary>
[CreateAssetMenu(
    fileName = "AnimatedSpriteProfile",
    menuName = "Tetris/序列帧动画配置",
    order = 1)]
public class AnimatedSpriteProfile : ScriptableObject
{
    [Header("动画")]
    [ChineseLabel("首帧贴图")]
    [SerializeField] private Sprite sourceSprite;

    [ChineseLabel("GIF动图贴图")]
    [SerializeField] private Sprite gifSourceSprite;

    [ChineseLabel("动画帧率")]
    [SerializeField, Min(0.1f)] private float animationFps = 8f;

    [Header("蒙版")]
    [ChineseLabel("剪贴蒙版贴图")]
    [SerializeField] private Sprite maskSprite;

    [SerializeField, HideInInspector] private byte[] embeddedGifBytes;
    [SerializeField, HideInInspector] private Sprite[] bakedFrames;

    public float AnimationFps => animationFps;

    public Sprite SourceSprite => sourceSprite;

    public Sprite MaskSprite => maskSprite;

    /// <summary>未指定蒙版时由调用方回退为方块贴图或整格方块。</summary>
    public Sprite GetMaskSprite() => maskSprite;

    public Sprite[] GetFrames()
    {
        if (bakedFrames != null && bakedFrames.Length > 0)
            return bakedFrames;

        Sprite primary = gifSourceSprite != null ? gifSourceSprite : sourceSprite;
        if (primary == null)
            return System.Array.Empty<Sprite>();

        Sprite[] loaded = GifSpriteLoader.LoadFramesFromSprite(primary, embeddedGifBytes);
        if (loaded != null && loaded.Length > 1)
        {
            GifSpriteLoader.SortSpriteFrames(loaded);
            return loaded;
        }

        if (loaded != null && loaded.Length == 1)
            return loaded;

        if (sourceSprite != null)
            return new[] { sourceSprite };

        return new[] { primary };
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (animationFps < 0.1f)
            animationFps = 0.1f;

        BakeFramesIfNeeded();
    }

    [ContextMenu("重新烘焙序列帧")]
    private void RebakeFramesMenu() => BakeFramesIfNeeded(force: true);

    private void BakeFramesIfNeeded(bool force = false)
    {
        Sprite primary = gifSourceSprite != null ? gifSourceSprite : sourceSprite;
        if (primary == null)
        {
            if (bakedFrames != null && bakedFrames.Length > 0)
            {
                bakedFrames = null;
                UnityEditor.EditorUtility.SetDirty(this);
            }

            return;
        }

        GifSpriteLoader.TryRefreshEmbeddedGifBytes(gifSourceSprite, ref embeddedGifBytes);

        Sprite[] loaded = GifSpriteLoader.LoadFramesFromSprite(primary, embeddedGifBytes);
        if (loaded == null || loaded.Length == 0)
            loaded = new[] { primary };
        else if (loaded.Length > 1)
            GifSpriteLoader.SortSpriteFrames(loaded);

        if (!force && FramesEqual(bakedFrames, loaded))
            return;

        bakedFrames = loaded;
        UnityEditor.EditorUtility.SetDirty(this);
    }

    private static bool FramesEqual(Sprite[] a, Sprite[] b)
    {
        if (a == null || b == null)
            return a == b;
        if (a.Length != b.Length)
            return false;

        for (int i = 0; i < a.Length; i++)
        {
            if (a[i] != b[i])
                return false;
        }

        return true;
    }
#endif
}
