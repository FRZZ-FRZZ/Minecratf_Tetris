using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// BGM 控制器：独占 BGM 通道，与音效互不共用 AudioSource。
/// </summary>
public class BgmController : MonoBehaviour
{
    [Header("BGM")]
    [ChineseLabel("BGM 音源")]
    [SerializeField] private AudioSource bgmSource;
    [ChineseLabel("BGM 列表")]
    [SerializeField] private List<AudioClip> bgmList = new List<AudioClip>();
    [ChineseLabel("音量")]
    [SerializeField, Range(0f, 1f)] private float volume = 1f;
    [ChineseLabel("静音")]
    [SerializeField] private bool muted;
    [ChineseLabel("单曲循环")]
    [SerializeField] private bool loop;
    [ChineseLabel("曲终随机下一首")]
    [SerializeField] private bool randomNextOnEnd = true;
    [ChineseLabel("启动时播放")]
    [SerializeField] private bool playOnStart = true;
    [ChineseLabel("启动播放索引")]
    [SerializeField, Min(0)] private int startIndex = 0;

    private bool _expectPlaying;
    private bool _paused;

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

    public IReadOnlyList<AudioClip> BgmList => bgmList;

    /// <summary>开屏预加载：BGM 列表。</summary>
    public void CollectWarmupClips(List<AudioClip> dst)
    {
        if (dst == null || bgmList == null)
            return;

        for (int i = 0; i < bgmList.Count; i++)
        {
            if (bgmList[i] != null)
                dst.Add(bgmList[i]);
        }
    }
    public int Count => bgmList != null ? bgmList.Count : 0;
    public bool IsPlaying => bgmSource != null && bgmSource.isPlaying;
    public AudioClip CurrentClip => bgmSource != null ? bgmSource.clip : null;
    public int CurrentIndex { get; private set; } = -1;

    private void Awake()
    {
        ResolveSource();
    }

    private void Start()
    {
        if (!playOnStart)
            return;

        if (bgmList == null || bgmList.Count == 0)
        {
            Debug.LogWarning("[BgmController] BGM 列表为空，无法播放。请在 Inspector 中拖入 AudioClip。", this);
            return;
        }

        if (startIndex >= 0 && startIndex < bgmList.Count && IsPlayableBgmQuiet(bgmList[startIndex]))
            PlayByIndex(startIndex);
        else
            PlayRandomNext();
    }

    private void Update()
    {
        // 曲终随机下一首时，不依赖 Inspector 的「单曲循环」开关（否则会既不循环也不切歌）
        if (!randomNextOnEnd || bgmSource == null)
            return;
        if (!_expectPlaying || _paused)
            return;
        if (bgmSource.isPlaying)
            return;

        PlayRandomNext();
    }

    public void ResolveSource()
    {
        if (bgmSource == null)
        {
            bgmSource = GetComponent<AudioSource>();
            if (bgmSource == null)
                bgmSource = gameObject.AddComponent<AudioSource>();
        }

        bgmSource.playOnAwake = false;
        bgmSource.loop = loop;
        bgmSource.spatialBlend = 0f;
        ApplyVolume();
    }

    public void Play(AudioClip clip, bool restart = true)
    {
        if (clip == null || bgmSource == null)
            return;

        if (!IsPlayableBgm(clip))
            return;

        if (!restart && bgmSource.isPlaying && bgmSource.clip == clip)
            return;

        CurrentIndex = IndexOf(clip);
        // 曲终随机下一首时不能单曲循环，否则永远到不了下一首
        bgmSource.loop = loop && !randomNextOnEnd;
        EnsureClipLoaded(clip);
        bgmSource.clip = clip;
        ApplyVolume();
        bgmSource.Play();
        _expectPlaying = true;
        _paused = false;
    }

    /// <summary>若当前未在播，按启动配置重新开始。</summary>
    public void EnsurePlaying()
    {
        ResolveSource();
        if (bgmSource != null && bgmSource.isPlaying)
            return;

        if (bgmList == null || bgmList.Count == 0)
            return;

        if (startIndex >= 0 && startIndex < bgmList.Count && IsPlayableBgmQuiet(bgmList[startIndex]))
            PlayByIndex(startIndex);
        else
            PlayRandomNext();
    }

    private static void EnsureClipLoaded(AudioClip clip)
    {
        if (clip == null)
            return;
        if (clip.loadState == AudioDataLoadState.Loaded)
            return;
        clip.LoadAudioData();
    }

    public void PlayByIndex(int index, bool restart = true)
    {
        if (bgmList == null || index < 0 || index >= bgmList.Count)
            return;
        if (bgmList[index] == null)
            return;
        Play(bgmList[index], restart);
    }

    /// <summary>随机播放下一首，排除当前正在播的索引；列表仅 1 首时仍播该首。</summary>
    public void PlayRandomNext()
    {
        if (bgmList == null || bgmList.Count == 0)
            return;

        int next = PickRandomIndexExcludingCurrent();
        if (next < 0)
        {
            Debug.LogWarning("[BgmController] 没有可播放的普通立体声/单声道 BGM（Ambisonic 会被跳过）。", this);
            _expectPlaying = false;
            return;
        }

        PlayByIndex(next);
    }

    public void Stop()
    {
        _expectPlaying = false;
        _paused = false;
        if (bgmSource != null)
            bgmSource.Stop();
    }

    public void Pause()
    {
        if (bgmSource == null || !bgmSource.isPlaying)
            return;
        _paused = true;
        bgmSource.Pause();
    }

    public void Resume()
    {
        if (bgmSource == null)
            return;
        _paused = false;
        bgmSource.UnPause();
        _expectPlaying = true;
    }

    /// <summary>普通 AudioSource 不能播 Ambisonic，需在导入设置关掉 Ambisonic 或换立体声文件。</summary>
    private bool IsPlayableBgm(AudioClip clip)
    {
        if (clip == null)
            return false;
        if (clip.ambisonic)
        {
            Debug.LogWarning(
                $"[BgmController] 「{clip.name}」是 Ambisonic 格式，普通 AudioSource 无法播放。" +
                "请选中该音频 → Inspector 取消 Ambisonic，或换用立体声/单声道文件。",
                this);
            return false;
        }

        return true;
    }

    private int PickRandomIndexExcludingCurrent()
    {
        int count = bgmList.Count;
        if (count <= 0)
            return -1;

        int available = 0;
        for (int i = 0; i < count; i++)
        {
            if (!IsPlayableBgmQuiet(bgmList[i]))
                continue;
            if (i == CurrentIndex && count > 1)
                continue;
            available++;
        }

        if (available <= 0)
            return -1;

        int pick = Random.Range(0, available);
        for (int i = 0; i < count; i++)
        {
            if (!IsPlayableBgmQuiet(bgmList[i]))
                continue;
            if (i == CurrentIndex && count > 1)
                continue;
            if (pick == 0)
                return i;
            pick--;
        }

        return -1;
    }

    private static bool IsPlayableBgmQuiet(AudioClip clip)
    {
        return clip != null && !clip.ambisonic;
    }

    private int IndexOf(AudioClip clip)
    {
        if (bgmList == null || clip == null)
            return -1;
        for (int i = 0; i < bgmList.Count; i++)
        {
            if (bgmList[i] == clip)
                return i;
        }

        return -1;
    }

    private void ApplyVolume()
    {
        if (bgmSource == null)
            return;
        bgmSource.volume = muted ? 0f : volume;
        bgmSource.mute = muted;
    }

    private void OnValidate()
    {
        if (bgmSource != null)
        {
            bgmSource.loop = loop && !randomNextOnEnd;
            ApplyVolume();
        }
    }
}
