using UnityEngine;

/// <summary>
/// 世界空间 TextMesh 点采样：对抗动态字体图集重建与 Android 上的发糊。
/// </summary>
public static class TextMeshPointFilter
{
    public static void Apply(TextMesh textMesh)
    {
        if (textMesh == null || textMesh.font == null)
            return;

        var renderer = textMesh.GetComponent<Renderer>();

        // 运行时实例化 material，保证真机 Point 过滤；编辑模式用 sharedMaterial 避免泄漏
        if (Application.isPlaying)
        {
            ForcePoint(textMesh.font.material);
            if (renderer != null)
                ForcePoint(renderer.material);
            return;
        }

        if (renderer != null)
            ForcePoint(renderer.sharedMaterial);
    }

    private static void ForcePoint(Material mat)
    {
        if (mat == null)
            return;

        Texture tex = mat.mainTexture;
        if (tex == null)
            return;

        if (tex.filterMode != FilterMode.Point)
            tex.filterMode = FilterMode.Point;
        if (tex.anisoLevel != 0)
            tex.anisoLevel = 0;
    }
}
