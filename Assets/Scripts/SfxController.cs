using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 音效控制器：独占 SFX 通道，与音乐互不共用 AudioSource。
/// 另有叠加音源，用于锁定 + 碎玻璃等需同时播放的音效。
/// 破碎优先音效与消行同帧时：消行正常播，破碎音量降低。
/// </summary>
public class SfxController : MonoBehaviour
{
    private struct PendingOverlay
    {
        public AudioClip Clip;
        public float Pitch;
        public float VolumeScale;
    }

    [Header("音效")]
    [ChineseLabel("音效音源")]
    [SerializeField] private AudioSource sfxSource;
    [ChineseLabel("叠加音效音源")]
    [SerializeField] private AudioSource sfxOverlaySource;
    [ChineseLabel("音量")]
    [SerializeField, Range(0f, 1f)] private float volume = 1f;
    [ChineseLabel("静音")]
    [SerializeField] private bool muted;
    [Header("消除行")]
    [ChineseLabel("消除单行音效")]
    [SerializeField] private AudioClip lineClearSingleSfx;
    [ChineseLabel("消除多行音效")]
    [SerializeField] private AudioClip lineClearMultiSfx;
    [ChineseLabel("与消行同帧时破碎音量")]
    [SerializeField, Range(0f, 1f)] private float breakVolumeWhenLineClear = 0.35f;

    /// <summary>本帧已播消行音效。</summary>
    private int _lineClearFrame = -1;

    /// <summary>本帧待播的破碎优先叠加（LateUpdate 再出声，以便与消行对齐压低）。</summary>
    private int _pendingBreakFrame = -1;
    private readonly List<PendingOverlay> _pendingBreakOverlays = new List<PendingOverlay>(4);

    public float Volume
    {
        get => volume;
        set
        {
            volume = Mathf.Clamp01(value);
            ApplyVolume();
        }
    }

    public bool Muted
    {
        get => muted;
        set
        {
            muted = value;
            ApplyVolume();
        }
    }

    public void ResolveSource()
    {
        if (sfxSource == null)
        {
            sfxSource = GetComponent<AudioSource>();
            if (sfxSource == null)
                sfxSource = gameObject.AddComponent<AudioSource>();
        }

        ConfigureSource(sfxSource);

        if (sfxOverlaySource == null)
        {
            Transform existing = transform.Find("SfxOverlay");
            if (existing != null)
                sfxOverlaySource = existing.GetComponent<AudioSource>();

            if (sfxOverlaySource == null)
            {
                var go = new GameObject("SfxOverlay");
                go.transform.SetParent(transform, false);
                sfxOverlaySource = go.AddComponent<AudioSource>();
            }
        }

        ConfigureSource(sfxOverlaySource);
        ApplyVolume();
    }

    /// <summary>开屏预加载：消行等常用音效。</summary>
    public void CollectWarmupClips(List<AudioClip> dst)
    {
        if (dst == null)
            return;
        if (lineClearSingleSfx != null)
            dst.Add(lineClearSingleSfx);
        if (lineClearMultiSfx != null)
            dst.Add(lineClearMultiSfx);
    }

    private static void ConfigureSource(AudioSource source)
    {
        if (source == null)
            return;
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = 0f;
    }

    public void Play(AudioClip clip, float pitch = 1f)
    {
        if (sfxSource == null)
            ResolveSource();
        PlayOn(sfxSource, clip, pitch, 1f);
    }

    /// <summary>在叠加音源播放，可与主音效同时出声（如碎玻璃）。</summary>
    public void PlayOverlay(AudioClip clip, float pitch = 1f)
    {
        PlayOverlay(clip, pitch, priorityOverLineClear: false);
    }

    /// <param name="priorityOverLineClear">为 true 时：与消行同帧则压低本音效，消行正常播。</param>
    public void PlayOverlay(AudioClip clip, float pitch, bool priorityOverLineClear)
    {
        PlayOverlay(clip, pitch, 1f, priorityOverLineClear);
    }

    public void PlayOverlay(AudioClip clip, float pitch, float volumeScale, bool priorityOverLineClear)
    {
        if (clip == null || muted)
            return;

        if (sfxOverlaySource == null)
            ResolveSource();

        if (!priorityOverLineClear)
        {
            PlayOn(sfxOverlaySource, clip, pitch, volumeScale);
            return;
        }

        // 延迟到 LateUpdate：同一帧若随后播了消行，则破碎用较低音量
        if (_pendingBreakFrame != Time.frameCount)
        {
            _pendingBreakOverlays.Clear();
            _pendingBreakFrame = Time.frameCount;
        }

        _pendingBreakOverlays.Add(new PendingOverlay
        {
            Clip = clip,
            Pitch = pitch,
            VolumeScale = Mathf.Clamp01(volumeScale),
        });
    }

    private void LateUpdate()
    {
        FlushPendingBreakOverlays();
    }

    private void FlushPendingBreakOverlays()
    {
        if (_pendingBreakFrame != Time.frameCount || _pendingBreakOverlays.Count == 0)
            return;

        if (sfxOverlaySource == null)
            ResolveSource();

        float duck = _lineClearFrame == Time.frameCount
            ? Mathf.Clamp01(breakVolumeWhenLineClear)
            : 1f;

        for (int i = 0; i < _pendingBreakOverlays.Count; i++)
        {
            PendingOverlay p = _pendingBreakOverlays[i];
            PlayOn(sfxOverlaySource, p.Clip, p.Pitch, p.VolumeScale * duck);
        }

        _pendingBreakOverlays.Clear();
        _pendingBreakFrame = -1;
    }

    private void PlayOn(AudioSource source, AudioClip clip, float pitch, float volumeScale)
    {
        if (clip == null || source == null || muted)
            return;

        if (clip.loadState != AudioDataLoadState.Loaded)
            clip.LoadAudioData();

        source.pitch = Mathf.Clamp(pitch, 0.1f, 3f);
        // 音量只走 source.volume，避免与 volumeScale 叠乘过暗
        source.PlayOneShot(clip, Mathf.Clamp01(volumeScale));
    }

    /// <summary>从列表中随机抽一首播放；空列表不播。</summary>
    public void PlayRandom(IList<AudioClip> clips, float pitch = 1f)
    {
        Play(PickRandom(clips), pitch);
    }

    public void PlayRandomOverlay(IList<AudioClip> clips, float pitch = 1f)
    {
        PlayRandomOverlay(clips, pitch, 1f, priorityOverLineClear: false);
    }

    public void PlayRandomOverlay(IList<AudioClip> clips, float pitch, bool priorityOverLineClear)
    {
        PlayRandomOverlay(clips, pitch, 1f, priorityOverLineClear);
    }

    public void PlayRandomOverlay(
        IList<AudioClip> clips,
        float pitch,
        float volumeScale,
        bool priorityOverLineClear)
    {
        PlayOverlay(PickRandom(clips), pitch, volumeScale, priorityOverLineClear);
    }

    /// <summary>从路径列表加载后随机播放（用于形状锁定音效）。</summary>
    public void PlayRandomFromPaths(IList<string> audioPaths, float pitch = 1f)
    {
        PlayRandom(AudioPathLoader.LoadAll(audioPaths), pitch);
    }

    /// <param name="clearedLines">本次消除行数；1 用单行音效，≥2 用多行音效。</param>
    public void PlayLineClear(int clearedLines, float pitch = 1f)
    {
        if (clearedLines <= 0)
            return;

        _lineClearFrame = Time.frameCount;

        if (sfxSource == null)
            ResolveSource();

        AudioClip clip = clearedLines == 1 ? lineClearSingleSfx : lineClearMultiSfx;
        PlayOn(sfxSource, clip, pitch, 1f);
    }

    public void Stop()
    {
        if (sfxSource != null)
            sfxSource.Stop();
        if (sfxOverlaySource != null)
            sfxOverlaySource.Stop();
    }

    public static AudioClip PickRandom(IList<AudioClip> clips)
    {
        if (clips == null || clips.Count == 0)
            return null;

        int available = 0;
        for (int i = 0; i < clips.Count; i++)
        {
            if (clips[i] != null)
                available++;
        }

        if (available <= 0)
            return null;

        int pick = Random.Range(0, available);
        for (int i = 0; i < clips.Count; i++)
        {
            if (clips[i] == null)
                continue;
            if (pick == 0)
                return clips[i];
            pick--;
        }

        return null;
    }

    private void ApplyVolume()
    {
        ApplyVolumeTo(sfxSource);
        ApplyVolumeTo(sfxOverlaySource);
    }

    private void ApplyVolumeTo(AudioSource source)
    {
        if (source == null)
            return;
        source.volume = muted ? 0f : volume;
        source.mute = muted;
    }

    private void OnValidate()
    {
        breakVolumeWhenLineClear = Mathf.Clamp01(breakVolumeWhenLineClear);
        ApplyVolume();
    }
}
