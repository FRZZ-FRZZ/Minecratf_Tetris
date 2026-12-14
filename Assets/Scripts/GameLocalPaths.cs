using System.IO;
using UnityEngine;

/// <summary>
/// 运行时生成文件的根目录。
/// 桌面 / Editor：与 exe 同目录（Editor 播放时为项目根），便于查看 MatchLogs 等。
/// 手机等不可写安装目录的平台：使用 <see cref="Application.persistentDataPath"/>，否则存档无法跨启动保留。
/// </summary>
public static class GameLocalPaths
{
    /// <summary>可写根目录（分数/成就/音量/布局/对局日志共用）。</summary>
    public static string ExecutableDirectory
    {
        get
        {
            if (UsesPersistentDataPath)
                return Application.persistentDataPath;

            string dataPath = Application.dataPath;
            string parent = Directory.GetParent(dataPath)?.FullName;
            return string.IsNullOrEmpty(parent) ? dataPath : parent;
        }
    }

    /// <summary>
    /// Android / iOS 等：安装包目录只读，必须写到 persistentDataPath。
    /// </summary>
    public static bool UsesPersistentDataPath =>
        Application.platform == RuntimePlatform.Android ||
        Application.platform == RuntimePlatform.IPhonePlayer ||
        Application.platform == RuntimePlatform.tvOS ||
        Application.isMobilePlatform;

    /// <summary>确保目录存在；<paramref name="subFolder"/> 为空则使用根目录。</summary>
    public static string EnsureDirectory(string subFolder = null)
    {
        string dir = string.IsNullOrWhiteSpace(subFolder)
            ? ExecutableDirectory
            : Path.Combine(ExecutableDirectory, subFolder.Trim());

        Directory.CreateDirectory(dir);
        return dir;
    }

    /// <summary>返回可写文件的完整路径（必要时创建子目录）。</summary>
    public static string GetFilePath(string fileName, string subFolder = null)
    {
        return Path.Combine(EnsureDirectory(subFolder), fileName);
    }
}
