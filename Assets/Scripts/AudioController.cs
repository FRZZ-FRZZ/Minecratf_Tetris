using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// 音频总控：下挂独立的 BGM 控制器与音效控制器。
/// 总音量/总静音作用于 AudioListener；BGM 与音效各自保留独立音量。
/// </summary>
public class AudioController : MonoBehaviour
{
    private static AudioController _instance;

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

    public static AudioController Instance
    {
        get
        {
            if (_instance != null)
                return _instance;
            _instance = FindObjectOfType<AudioController>();
            return _instance;
        }
    }

    public BgmController Bgm => bgm;
    public SfxController Sfx => sfx;

    public float MasterVolume
    {
        get => masterVolume;
        set => AudioVolumeStore.SetMaster(value);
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
        _instance = this;
        ResolveChildren();
        AudioListener.pause = false;
        ApplyVolumesFromStore();
        AudioVolumeStore.Changed += OnVolumeStoreChanged;
    }

    private void OnEnable()
    {
        AudioListener.pause = false;
        ApplyVolumesFromStore();
    }

    private void OnDestroy()
    {
        AudioVolumeStore.Changed -= OnVolumeStoreChanged;
        if (_instance == this)
            _instance = null;
    }

    private void Start()
    {
        ResolveChildren();
        // Game 视图点过静音会留下 AudioListener.pause=true，启动时清掉
        AudioListener.pause = false;
        ApplyVolumesFromStore();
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

    private void OnVolumeStoreChanged() => ApplyVolumesFromStore();

    /// <summary>从存档同步三项音量到 AudioListener / BGM / SFX。</summary>
    public void ApplyVolumesFromStore()
    {
        masterVolume = AudioVolumeStore.Master;
        ApplyMaster();
        if (bgm != null)
            bgm.Volume = AudioVolumeStore.Bgm;
        if (sfx != null)
            sfx.Volume = AudioVolumeStore.Sfx;
    }

    public void AdjustMasterVolume(float delta) => AudioVolumeStore.AdjustMaster(delta);

    public void AdjustBgmVolume(float delta) => AudioVolumeStore.AdjustBgm(delta);

    public void AdjustSfxVolume(float delta) => AudioVolumeStore.AdjustSfx(delta);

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

    /// <summary>开屏预加载：收集 BGM / 消行等音效。</summary>
    public void CollectWarmupClips(List<AudioClip> dst)
    {
        if (dst == null)
            return;

        ResolveChildren();
        if (bgm != null)
            bgm.CollectWarmupClips(dst);
        if (sfx != null)
            sfx.CollectWarmupClips(dst);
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
        AudioListener.volume = v;
    }
}
