using UnityEngine;

/// <summary>
/// 音量通道（主音量 / 背景音乐 / 音效）。
/// </summary>
public enum VolumeChannel
{
    [InspectorName("主音量")] Master = 0,
    [InspectorName("背景音乐")] Bgm = 1,
    [InspectorName("音效")] Sfx = 2,
}

public static class VolumeChannelNames
{
    public static string GetTitle(VolumeChannel channel)
    {
        switch (channel)
        {
            case VolumeChannel.Bgm: return "背景音乐";
            case VolumeChannel.Sfx: return "音效";
            default: return "主音量";
        }
    }
}
