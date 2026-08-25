using System;
using UnityEngine;

/// <summary>
/// 在 SpriteRenderer 上循环播放 GIF 帧（静态图仅显示首帧）。
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("Tetris/GIF 精灵动画")]
public class GifSpriteAnimator : MonoBehaviour
{
    [ChineseLabel("目标精灵")]
    [SerializeField] private SpriteRenderer targetRenderer;

    [ChineseLabel("动画帧率")]
    [SerializeField, Min(0.1f)] private float fps = 10f;

    private Sprite[] _frames = Array.Empty<Sprite>();
    private int _frameIndex;
    private float _accum;
    private bool _playing;
    private float _fitSquareSize;
    private float _fitCellSize;
    private bool _centerInCell;

    private void Awake()
    {
        if (targetRenderer == null)
            targetRenderer = GetComponent<SpriteRenderer>();
    }

    private void OnEnable()
    {
        if (_playing && _frames != null && _frames.Length > 1)
            enabled = true;
    }

    public void Play(Sprite sourceSprite, byte[] embeddedGifBytes, float animFps = -1f)
    {
        Sprite[] frames = GifSpriteLoader.LoadFramesFromSprite(sourceSprite, embeddedGifBytes);
        Play(frames, animFps);
    }

    public void Play(Sprite[] frames, float animFps = -1f, float fitCellSize = 0f, int initialFrameIndex = 0, bool centerInCell = false)
    {
        if (animFps > 0f)
            fps = animFps;

        _fitCellSize = fitCellSize;
        _centerInCell = centerInCell;
        _frames = frames ?? Array.Empty<Sprite>();
        if (_frames.Length == 0)
        {
            Stop();
            return;
        }

        _frameIndex = ((initialFrameIndex % _frames.Length) + _frames.Length) % _frames.Length;
        _accum = 0f;
        _playing = _frames.Length > 1;
        ApplyFrame(_frames[_frameIndex]);
        enabled = _playing;
    }

    public void Stop()
    {
        _playing = false;
        enabled = false;
    }

    private void Update()
    {
        if (!_playing || _frames.Length < 2 || targetRenderer == null)
            return;

        _accum += Time.unscaledDeltaTime;
        float interval = 1f / Mathf.Max(0.1f, fps);
        if (_accum < interval)
            return;

        int steps = Mathf.FloorToInt(_accum / interval);
        _accum -= steps * interval;
        _frameIndex = (_frameIndex + steps) % _frames.Length;
        ApplyFrame(_frames[_frameIndex]);
    }

    private void ApplyFrame(Sprite frame)
    {
        if (targetRenderer == null || frame == null)
            return;

        targetRenderer.sprite = frame;

        Transform clipRoot = targetRenderer.transform.parent;
        if (clipRoot != null && clipRoot.GetComponent<LiquidCellVisualDriver>() != null)
            return;

        if (_fitCellSize > 0f)
        {
            if (_centerInCell)
                TetrisBoard.FitToCellCentered(targetRenderer, _fitCellSize);
            else
                TetrisBoard.FitToCell(targetRenderer, _fitCellSize);
        }
        else if (_fitSquareSize > 0f)
            AchievementIconFitUtility.FitSquare(targetRenderer, _fitSquareSize);
    }

    /// <summary>GIF 换帧后保持正方形 fit；0 表示关闭。</summary>
    public void SetFitSquareSize(float targetSquareSize)
    {
        _fitSquareSize = targetSquareSize;
        if (_fitSquareSize > 0f && targetRenderer != null && targetRenderer.sprite != null)
            AchievementIconFitUtility.FitSquare(targetRenderer, _fitSquareSize);
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (targetRenderer == null)
            targetRenderer = GetComponent<SpriteRenderer>();
        if (fps < 0.1f)
            fps = 0.1f;
    }
#endif
}
