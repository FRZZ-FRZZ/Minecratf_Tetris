using UnityEngine;

/// <summary>
/// 世界空间 TextMesh 矩形裁切（配合成就墙 SpriteMask 区域）。
/// </summary>
public static class TextMeshRectClip
{
    private const string ShaderName = "Tetris/TextMesh Rect Clip";
    private const string ResourcesShaderPath = "TextMeshRectClip";

    private static readonly int ClipMinId = Shader.PropertyToID("_ClipMin");
    private static readonly int ClipMaxId = Shader.PropertyToID("_ClipMax");

    private static Shader _clipShader;

    public static void RegisterShader(Shader shader)
    {
        if (shader != null)
            _clipShader = shader;
    }

    public static void Apply(TextMesh textMesh, Bounds worldClipBounds)
    {
        if (textMesh == null || textMesh.font == null)
            return;

        Renderer renderer = textMesh.GetComponent<Renderer>();
        if (renderer == null)
            return;

        Shader shader = ResolveShader();
        if (shader == null || !IsValidBounds(worldClipBounds))
        {
            RestoreDefault(renderer, textMesh);
            return;
        }

        TextMeshPointFilter.Apply(textMesh);

        Material fontMat = textMesh.font.material;
        if (fontMat == null)
        {
            RestoreDefault(renderer, textMesh);
            return;
        }

        Material mat = renderer.material;
        if (mat.shader != shader)
        {
            mat.CopyPropertiesFromMaterial(fontMat);
            mat.shader = shader;
        }

        // 动态字体会重建图集；裁切材质是实例，必须每帧跟上 font.material.mainTexture，
        // 否则手机上改成就描述后仍显示旧字形/错字（PC 编辑器常因回退字库不易察觉）。
        if (fontMat.mainTexture != null)
            mat.mainTexture = fontMat.mainTexture;

        renderer.SetPropertyBlock(null);
        mat.SetVector(ClipMinId, new Vector4(
            worldClipBounds.min.x,
            worldClipBounds.min.y,
            0f,
            0f));
        mat.SetVector(ClipMaxId, new Vector4(
            worldClipBounds.max.x,
            worldClipBounds.max.y,
            0f,
            0f));

        Color displayColor = textMesh.color;
        textMesh.color = displayColor;
    }

    public static void Clear(TextMesh textMesh)
    {
        if (textMesh == null)
            return;

        Renderer renderer = textMesh.GetComponent<Renderer>();
        if (renderer == null)
            return;

        RestoreDefault(renderer, textMesh);
    }

    private static void RestoreDefault(Renderer renderer, TextMesh textMesh)
    {
        if (renderer == null || textMesh == null || textMesh.font == null)
            return;

        renderer.SetPropertyBlock(null);
        renderer.sharedMaterial = textMesh.font.material;
        TextMeshPointFilter.Apply(textMesh);

        Color displayColor = textMesh.color;
        textMesh.color = displayColor;
    }

    private static bool IsValidBounds(Bounds bounds)
    {
        Vector3 size = bounds.size;
        return size.x > 1e-4f && size.y > 1e-4f;
    }

    private static Shader ResolveShader()
    {
        if (_clipShader != null)
            return _clipShader;

        _clipShader = Resources.Load<Shader>(ResourcesShaderPath);
        if (_clipShader != null)
            return _clipShader;

        _clipShader = Shader.Find(ShaderName);
        if (_clipShader == null)
            Debug.LogWarning($"[TextMeshRectClip] 未找到 Shader：{ShaderName}，文字将不做矩形裁切。");

        return _clipShader;
    }
}
