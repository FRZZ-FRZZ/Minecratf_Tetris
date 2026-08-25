using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// 音频总控：下挂独立的 BGM 控制器与音效控制器。
/// 总音量/总静音作用于 AudioListener；BGM 与音效各自保留独立音量。
/// </summary>
public class AudioController : MonoBehaviour
{
    [Header("子控制器")]
    [ChineseLabel("BGM控制器")]
    [SerializeField] private BgmController bgm;
    [ChineseLabel("音效控制器")]
    [SerializeField] private SfxController sfx;

    [Header("总控")]
    [ChineseLabel("总音量")]
    [SerializeField, Range(0f, 1f)] private float masterVolume = 1f;
    [ChineseLabel("总静音")]
    [SerializeField] private bool masterMuted;

    public BgmController Bgm => bgm;
    public SfxController Sfx => sfx;

    public float MasterVolume
    {
        get => masterVolume;
        set
        {
            masterVolume = Mathf.Clamp01(value);
            ApplyMaster();
        }
    }

    public bool MasterMuted
    {
        get => masterMuted;
        set
        {
            masterMuted = value;
            ApplyMaster();
        }
    }

    private void Awake()
    {
        ResolveChildren();
        AudioListener.pause = false;
        ApplyMaster();
    }

    private void OnEnable()
    {
        AudioListener.pause = false;
        ApplyMaster();
    }

    private void Start()
    {
        ResolveChildren();
        // Game 视图点过静音会留下 AudioListener.pause=true，启动时清掉
        AudioListener.pause = false;
        ApplyMaster();
        if (bgm != null && bgm.Count > 0 && !bgm.IsPlaying)
            bgm.EnsurePlaying();
    }

    private void OnValidate()
    {
        // 仅运行时写入 AudioListener，避免编辑器域重载把音量打成 0 后残留
        if (!Application.isPlaying)
            return;
        ApplyMaster();
    }

    public void ResolveChildren()
    {
        if (bgm == null)
        {
            bgm = GetComponentInChildren<BgmController>();
            if (bgm == null)
            {
                var go = new GameObject("BgmController");
                go.transform.SetParent(transform, false);
                bgm = go.AddComponent<BgmController>();
            }
        }

        if (sfx == null)
        {
            sfx = GetComponentInChildren<SfxController>();
            if (sfx == null)
            {
                var go = new GameObject("SfxController");
                go.transform.SetParent(transform, false);
                sfx = go.AddComponent<SfxController>();
            }
        }

        bgm.ResolveSource();
        sfx.ResolveSource();
    }

    public void PlayBgm(AudioClip clip, bool restart = true)
    {
        if (bgm != null)
            bgm.Play(clip, restart);
    }

    public void PlayBgm(int index, bool restart = true)
    {
        if (bgm != null)
            bgm.PlayByIndex(index, restart);
    }

    public void PlayBgmRandomNext()
    {
        if (bgm != null)
            bgm.PlayRandomNext();
    }

    public void StopBgm()
    {
        if (bgm != null)
            bgm.Stop();
    }

    public void PlaySfx(AudioClip clip, float pitch = 1f)
    {
        if (sfx != null)
            sfx.Play(clip, pitch);
    }

    public void PlaySfxRandom(IList<AudioClip> clips, float pitch = 1f)
    {
        if (sfx != null)
            sfx.PlayRandom(clips, pitch);
    }

    public void PlaySfxRandomOverlay(IList<AudioClip> clips, float pitch = 1f)
    {
        if (sfx != null)
            sfx.PlayRandomOverlay(clips, pitch, 1f, priorityOverLineClear: false);
    }

    public void PlaySfxRandomOverlay(IList<AudioClip> clips, float pitch, float volumeScale)
    {
        if (sfx != null)
            sfx.PlayRandomOverlay(clips, pitch, volumeScale, priorityOverLineClear: false);
    }

    /// <summary>破碎音效：与消行同帧时压低破碎音量，消行正常播放。</summary>
    public void PlaySfxBreakOverlay(IList<AudioClip> clips, float pitch = 1f)
    {
        if (sfx != null)
            sfx.PlayRandomOverlay(clips, pitch, priorityOverLineClear: true);
    }

    public void PlaySfxRandomFromPaths(IList<string> audioPaths, float pitch = 1f)
    {
        if (sfx != null)
            sfx.PlayRandomFromPaths(audioPaths, pitch);
    }

    public void PlayLineClearSfx(int clearedLines, float pitch = 1f)
    {
        if (sfx != null)
            sfx.PlayLineClear(clearedLines, pitch);
    }

    public void StopSfx()
    {
        if (sfx != null)
            sfx.Stop();
    }

    private void ApplyMaster()
    {
        float v = masterMuted ? 0f : Mathf.Clamp01(masterVolume);
        // 未显式静音时，避免 masterVolume 序列化为 0 导致全局无声
        if (!masterMuted && v <= 0.0001f)
            v = 1f;
        AudioListener.volume = v;
    }
}
