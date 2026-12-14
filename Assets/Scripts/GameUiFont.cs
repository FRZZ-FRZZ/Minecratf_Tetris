using UnityEngine;

/// <summary>
/// 全项目统一 UI 字体：优先用场景中已有 TextMesh 的字体，
/// 否则加载 Assets/Font 下的像素字体。
/// </summary>
public static class GameUiFont
{
    private const string ProjectFontAssetPath = "Assets/Font/ark-pixel-12px-monospaced-zh_tw.ttf";
    private const string ProjectFontResourceName = "ark-pixel-12px-monospaced-zh_tw";

    private static Font _cached;

    /// <summary>解析项目统一字体。</summary>
    public static Font Resolve(Font preferred = null)
    {
        if (preferred != null)
        {
            _cached = preferred;
            return preferred;
        }

        if (_cached != null)
            return _cached;

        _cached = FindFontFromSceneTextMeshes();
        if (_cached != null)
            return _cached;

        _cached = Resources.Load<Font>(ProjectFontResourceName);
        if (_cached != null)
            return _cached;

#if UNITY_EDITOR
        _cached = UnityEditor.AssetDatabase.LoadAssetAtPath<Font>(ProjectFontAssetPath);
        if (_cached != null)
            return _cached;
#endif

        _cached = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (_cached == null)
            _cached = Resources.GetBuiltinResource<Font>("Arial.ttf");
        return _cached;
    }

    /// <summary>把 TextMesh 设为统一字体。</summary>
    public static void ApplyTo(TextMesh textMesh, Font preferred = null)
    {
        if (textMesh == null)
            return;

        Font font = Resolve(preferred);
        if (font != null)
            textMesh.font = font;

        TextMeshPointFilter.Apply(textMesh);
    }

    private static Font FindFontFromSceneTextMeshes()
    {
        TextMesh[] meshes = Object.FindObjectsOfType<TextMesh>();
        for (int i = 0; i < meshes.Length; i++)
        {
            TextMesh mesh = meshes[i];
            if (mesh == null || mesh.font == null)
                continue;
            // 跳过尚未赋对字体的开屏标题，避免自引用 builtin
            if (mesh.GetComponent<SplashTitleText>() != null)
                continue;
            return mesh.font;
        }

        return null;
    }
}
