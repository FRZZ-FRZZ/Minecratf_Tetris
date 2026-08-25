using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 根据路径加载 AudioClip。编辑器可用 Assets 路径；打包后请放在 Resources 下。
/// </summary>
public static class AudioPathLoader
{
    public static AudioClip Load(string audioPath)
    {
        if (string.IsNullOrWhiteSpace(audioPath))
            return null;

        string normalized = audioPath.Replace('\\', '/');

#if UNITY_EDITOR
        var editorClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(normalized);
        if (editorClip != null)
            return editorClip;
#endif

        string resourcesPath = normalized;
        if (resourcesPath.StartsWith("Assets/"))
            resourcesPath = resourcesPath.Substring("Assets/".Length);
        if (resourcesPath.StartsWith("Resources/"))
            resourcesPath = resourcesPath.Substring("Resources/".Length);

        int ext = resourcesPath.LastIndexOf('.');
        if (ext >= 0)
            resourcesPath = resourcesPath.Substring(0, ext);

        return Resources.Load<AudioClip>(resourcesPath);
    }

    public static List<AudioClip> LoadAll(IList<string> audioPaths)
    {
        var result = new List<AudioClip>();
        if (audioPaths == null)
            return result;

        for (int i = 0; i < audioPaths.Count; i++)
        {
            AudioClip clip = Load(audioPaths[i]);
            if (clip != null)
                result.Add(clip);
        }

        return result;
    }
}
