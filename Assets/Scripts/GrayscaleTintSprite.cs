using UnityEngine;

/// <summary>
/// 灰度矢量贴图按亮度映射为指定颜色（用于 water 等序列帧动画内容层）。
/// </summary>
public static class GrayscaleTintSprite
{
    public const string ShaderName = "Tetris/Grayscale Tint Sprite";

    /// <summary>水方块默认着色 #0E4ECF。</summary>
    public static readonly Color DefaultWaterTint = new Color(0x0E / 255f, 0x4E / 255f, 0xCF / 255f, 1f);

    public static readonly Color DefaultLavaTint = new Color(0xCF / 255f, 0x4A / 255f, 0x0A / 255f, 1f);

    private static readonly int TintColorId = Shader.PropertyToID("_TintColor");

    private static Shader _shader;

    public static void RegisterShader(Shader shader)
    {
        if (shader != null)
            _shader = shader;
    }

    public static void Apply(SpriteRenderer renderer, Color tintColor)
    {
        if (renderer == null)
            return;

        Shader shader = ResolveShader();
        if (shader == null)
        {
            renderer.color = tintColor;
            return;
        }

        Material mat = renderer.material;
        if (mat.shader != shader)
            mat.shader = shader;

        mat.SetColor(TintColorId, tintColor);
        renderer.color = Color.white;
    }

    public static void Clear(SpriteRenderer renderer)
    {
        if (renderer == null)
            return;

        renderer.color = Color.white;
    }

    /// <summary>从已着色的水动画内容层读取映射色。</summary>
    public static bool TryReadTint(SpriteRenderer renderer, out Color tintColor)
    {
        tintColor = DefaultWaterTint;
        if (renderer == null || renderer.material == null)
            return false;

        Shader shader = ResolveShader();
        if (shader == null || renderer.material.shader != shader)
            return false;

        tintColor = renderer.material.GetColor(TintColorId);
        return tintColor.a > 0.0001f;
    }

    private static Shader ResolveShader()
    {
        if (_shader != null)
            return _shader;

        _shader = Shader.Find(ShaderName);
        if (_shader == null)
            Debug.LogWarning($"[GrayscaleTintSprite] 未找到 Shader：{ShaderName}，将回退为 SpriteRenderer.color 乘色。");

        return _shader;
    }
}
