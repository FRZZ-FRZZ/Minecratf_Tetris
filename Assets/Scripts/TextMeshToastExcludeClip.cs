using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 世界空间 TextMesh：裁掉落在其他成就弹窗 Background 矩形内的像素。
/// </summary>
public static class TextMeshToastExcludeClip
{
    private const string ShaderName = "Tetris/TextMesh Toast Exclude Clip";
    private const int MaxExcludes = 8;

    private static readonly int ExcludeCountId = Shader.PropertyToID("_ExcludeCount");
    private static readonly string[] ExcludeMinNames =
    {
        "_ExcludeMin0", "_ExcludeMin1", "_ExcludeMin2", "_ExcludeMin3",
        "_ExcludeMin4", "_ExcludeMin5", "_ExcludeMin6", "_ExcludeMin7",
    };
    private static readonly string[] ExcludeMaxNames =
    {
        "_ExcludeMax0", "_ExcludeMax1", "_ExcludeMax2", "_ExcludeMax3",
        "_ExcludeMax4", "_ExcludeMax5", "_ExcludeMax6", "_ExcludeMax7",
    };

    private static Shader _excludeShader;

    public static void Apply(TextMesh textMesh, IList<Bounds> excludeBounds)
    {
        if (textMesh == null || textMesh.font == null)
            return;

        Renderer renderer = textMesh.GetComponent<Renderer>();
        if (renderer == null)
            return;

        if (excludeBounds == null || excludeBounds.Count == 0)
        {
            Clear(textMesh);
            return;
        }

        Shader shader = ResolveShader();
        if (shader == null)
        {
            Clear(textMesh);
            return;
        }

        TextMeshPointFilter.Apply(textMesh);

        Material fontMat = textMesh.font.material;
        if (fontMat == null)
        {
            Clear(textMesh);
            return;
        }

        Material mat = renderer.material;
        if (mat.shader != shader)
        {
            mat.CopyPropertiesFromMaterial(fontMat);
            mat.shader = shader;
        }

        // 与 TextMeshRectClip 相同：动态字体图集重建后必须同步实例材质贴图。
        if (fontMat.mainTexture != null)
            mat.mainTexture = fontMat.mainTexture;

        int count = Mathf.Min(excludeBounds.Count, MaxExcludes);
        mat.SetInt(ExcludeCountId, count);
        for (int i = 0; i < count; i++)
        {
            Bounds bounds = excludeBounds[i];
            mat.SetVector(ExcludeMinNames[i], new Vector4(
                bounds.min.x,
                bounds.min.y,
                0f,
                0f));
            mat.SetVector(ExcludeMaxNames[i], new Vector4(
                bounds.max.x,
                bounds.max.y,
                0f,
                0f));
        }

        for (int i = count; i < MaxExcludes; i++)
        {
            mat.SetVector(ExcludeMinNames[i], Vector4.zero);
            mat.SetVector(ExcludeMaxNames[i], Vector4.zero);
        }

        renderer.SetPropertyBlock(null);

        Color displayColor = textMesh.color;
        textMesh.color = displayColor;
    }

    public static void Clear(TextMesh textMesh)
    {
        if (textMesh == null)
            return;

        Renderer renderer = textMesh.GetComponent<Renderer>();
        if (renderer == null || textMesh.font == null)
            return;

        renderer.SetPropertyBlock(null);
        renderer.sharedMaterial = textMesh.font.material;
        TextMeshPointFilter.Apply(textMesh);

        Color displayColor = textMesh.color;
        textMesh.color = displayColor;
    }

    private static Shader ResolveShader()
    {
        if (_excludeShader != null)
            return _excludeShader;

        _excludeShader = Shader.Find(ShaderName);
        if (_excludeShader == null)
            Debug.LogWarning($"[TextMeshToastExcludeClip] 未找到 Shader：{ShaderName}，文字将不做排除裁切。");

        return _excludeShader;
    }
}
