using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 命令方块运行时：闪白预告、锁定后生成随机非流体格、以及每次锁定后命令方块换贴图。
/// 场上每个命令方块贡献 1 个生成格；任一块四邻有红石充能时全体双倍。
/// </summary>
[AddComponentMenu("Tetris/Command Block Runtime")]
public class CommandBlockRuntime : MonoBehaviour
{
    private const string PreviewRootName = "CommandBlockSpawnPreviews";

    private struct CellSlot
    {
        public int X;
        public int Y;
    }

    private TetrisBoard _board;
    private CommandBlockSpecialEffect _effect;
    private Transform _previewRoot;
    private readonly List<SpriteRenderer> _previews = new List<SpriteRenderer>(8);
    private readonly List<CellSlot> _pending = new List<CellSlot>(8);
    private readonly List<CellSlot> _commit = new List<CellSlot>(8);
    private float _flashPhase;
    private static Sprite _whiteSprite;

    public static CommandBlockRuntime GetOrCreate(TetrisBoard board)
    {
        if (board == null)
            return null;

        var runtime = board.GetComponent<CommandBlockRuntime>();
        if (runtime == null)
            runtime = board.gameObject.AddComponent<CommandBlockRuntime>();
        runtime._board = board;
        return runtime;
    }

    public static CommandBlockRuntime Find(TetrisBoard board)
    {
        if (board == null)
            return null;
        return board.GetComponent<CommandBlockRuntime>();
    }

    public void BindEffect(CommandBlockSpecialEffect effect)
    {
        if (effect != null)
            _effect = effect;
    }

    private void Awake()
    {
        if (_board == null)
            _board = GetComponent<TetrisBoard>();
    }

    private void Update()
    {
        if (_previews.Count == 0)
            return;

        float freq = _effect != null ? _effect.FlashFrequency : 2f;
        _flashPhase += Time.deltaTime * Mathf.Max(0.1f, freq) * Mathf.PI * 2f;
        float alpha = 0.25f + 0.75f * (0.5f + 0.5f * Mathf.Sin(_flashPhase));
        for (int i = 0; i < _previews.Count; i++)
        {
            SpriteRenderer preview = _previews[i];
            if (preview == null || !preview.enabled)
                continue;
            Color c = preview.color;
            c.a = alpha;
            preview.color = c;
        }
    }

    /// <summary>锁定流程开始前：记下当前预告格，供本次锁定结束后结算。</summary>
    public void NotifyLockBegin()
    {
        _commit.Clear();
        for (int i = 0; i < _pending.Count; i++)
            _commit.Add(_pending[i]);
    }

    /// <summary>锁定与消行结束后：若提交格仍空则生成；命令方块换贴图；再刷新下一预告。</summary>
    public void NotifyLockEnd(PieceShapeLibrarySelector selector)
    {
        if (!MoreSettingsStore.PieceSpecialEffects)
        {
            ClearPreview();
            return;
        }

        if (_commit.Count > 0)
        {
            bool placedAny = false;
            for (int i = 0; i < _commit.Count; i++)
            {
                CellSlot slot = _commit[i];
                if (_board == null || !_board.IsCommandBlockSpawnSlot(slot.X, slot.Y))
                    continue;

                if (TrySpawnRandomNonFluidAt(slot.X, slot.Y, selector, finishBoard: false))
                    placedAny = true;
            }

            _commit.Clear();
            if (placedAny && _board != null)
            {
                _board.FinishBatchBoardEdit();
                GameController game = Object.FindObjectOfType<GameController>();
                if (game != null)
                    game.ClearFullLinesWithRewards();
                else if (_board.ClearFullLines(out bool clearedUniqueRow) > 0 && clearedUniqueRow)
                    AchievementSystem.Instance?.NotifyUniqueLineCleared();
            }
        }

        RandomizeAllCommandBlockSprites();
        RefreshPreview();
    }

    /// <summary>场上每个命令方块各自随机换一张切换列表贴图。</summary>
    private void RandomizeAllCommandBlockSprites()
    {
        if (_board == null || _board.Border == null || _effect == null)
            return;

        string tag = _effect.CommandBlockTag;
        int w = _board.Border.Width;
        int h = _board.Border.Height;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                if (!_board.HasEffectTag(x, y, tag))
                    continue;

                Sprite sprite = _effect.PickRandomCycleSprite();
                if (sprite == null)
                    continue;

                _board.SetCommandBlockCellSprite(x, y, sprite);
            }
        }
    }

    public void RefreshPreview()
    {
        if (_board == null || _board.Border == null || !MoreSettingsStore.PieceSpecialEffects)
        {
            ClearPreview();
            return;
        }

        int commandBlockCount = CountCommandBlocks();
        if (commandBlockCount <= 0)
        {
            ClearPreview();
            return;
        }

        bool redstoneBoost = AnyCommandBlockAdjacentToRedstone();
        if (redstoneBoost)
            AchievementSystem.Instance?.NotifyCommandBlockRedstoneBoosted();

        int fillCount = ResolveFillCount(commandBlockCount, redstoneBoost);
        _pending.Clear();
        CollectEmptySlots(fillCount, _pending);
        if (_pending.Count == 0)
        {
            ClearPreview();
            return;
        }

        EnsurePreviewCount(_pending.Count);
        for (int i = 0; i < _pending.Count; i++)
            PlacePreviewAt(_previews[i], _pending[i].X, _pending[i].Y);

        for (int i = _pending.Count; i < _previews.Count; i++)
        {
            if (_previews[i] != null)
                _previews[i].enabled = false;
        }
    }

    /// <summary>
    /// 每个命令方块生成 1 格；任一块邻接红石充能时全体 ×2。
    /// </summary>
    private static int ResolveFillCount(int commandBlockCount, bool redstoneBoost)
    {
        int count = Mathf.Max(0, commandBlockCount);
        if (count <= 0)
            return 0;
        return redstoneBoost ? count * 2 : count;
    }

    private int CountCommandBlocks()
    {
        if (_board == null || _board.Border == null)
            return 0;

        string tag = _effect != null ? _effect.CommandBlockTag : PieceShape.EffectCommandBlock;
        int w = _board.Border.Width;
        int h = _board.Border.Height;
        int count = 0;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                if (_board.HasEffectTag(x, y, tag))
                    count++;
            }
        }

        return count;
    }

    private bool AnyCommandBlockAdjacentToRedstone()
    {
        if (_board == null || _board.Border == null)
            return false;

        string commandTag = _effect != null ? _effect.CommandBlockTag : PieceShape.EffectCommandBlock;
        int w = _board.Border.Width;
        int h = _board.Border.Height;
        int[] dx = { 0, 0, -1, 1 };
        int[] dy = { -1, 1, 0, 0 };

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                if (!_board.HasEffectTag(x, y, commandTag))
                    continue;

                for (int i = 0; i < 4; i++)
                {
                    int nx = x + dx[i];
                    int ny = y + dy[i];
                    if (!_board.IsInside(nx, ny))
                        continue;
                    if (_board.HasEffectTag(nx, ny, PieceShape.EffectRedstone))
                        return true;
                }
            }
        }

        return false;
    }

    /// <summary>左→右、下→上收集最多 maxCount 个可生成空位。</summary>
    private void CollectEmptySlots(int maxCount, List<CellSlot> results)
    {
        results.Clear();
        if (_board == null || _board.Border == null || maxCount <= 0)
            return;

        int w = _board.Border.Width;
        int h = _board.Border.Height;
        for (int y = 0; y < h && results.Count < maxCount; y++)
        {
            for (int x = 0; x < w && results.Count < maxCount; x++)
            {
                if (!_board.IsCommandBlockSpawnSlot(x, y))
                    continue;

                results.Add(new CellSlot { X = x, Y = y });
            }
        }
    }

    private bool TrySpawnRandomNonFluidAt(
        int x,
        int y,
        PieceShapeLibrarySelector selector,
        bool finishBoard)
    {
        if (_board == null || selector == null)
            return false;

        PieceShape shape = selector.CreateRandomNonFluidClone();
        if (shape == null)
            return false;

        if (!_board.TryPlaceCommandBlockSpawnCell(x, y, shape))
            return false;

        if (!finishBoard)
            return true;

        _board.FinishBatchBoardEdit();
        GameController game = Object.FindObjectOfType<GameController>();
        if (game != null)
            game.ClearFullLinesWithRewards();
        else if (_board.ClearFullLines(out bool clearedUniqueRow) > 0 && clearedUniqueRow)
            AchievementSystem.Instance?.NotifyUniqueLineCleared();

        return true;
    }

    private void EnsurePreviewCount(int count)
    {
        EnsurePreviewRoot();
        while (_previews.Count < count)
        {
            var go = new GameObject($"Preview_{_previews.Count}");
            go.transform.SetParent(_previewRoot, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = GetWhiteSprite();
            sr.color = new Color(1f, 1f, 1f, 0.8f);
            sr.enabled = false;
            _previews.Add(sr);
        }
    }

    private void EnsurePreviewRoot()
    {
        if (_previewRoot != null)
            return;

        Transform parent = _board != null ? _board.transform : transform;
        Transform existing = parent.Find(PreviewRootName);
        if (existing != null)
        {
            _previewRoot = existing;
            _previews.Clear();
            for (int i = 0; i < existing.childCount; i++)
            {
                SpriteRenderer sr = existing.GetChild(i).GetComponent<SpriteRenderer>();
                if (sr != null)
                    _previews.Add(sr);
            }

            return;
        }

        var rootGo = new GameObject(PreviewRootName);
        rootGo.transform.SetParent(parent, false);
        _previewRoot = rootGo.transform;
    }

    private void PlacePreviewAt(SpriteRenderer preview, int x, int y)
    {
        if (preview == null || _board == null || _board.Border == null)
            return;

        float cellSize = _board.Border.CellSize;
        Vector3 anchor = _board.Border.CellToLocal(x, y);
        preview.enabled = true;
        preview.sortingOrder = 80 - y;
        TetrisBoard.FitToCellCenteredAt(preview, cellSize, anchor);
        TetrisBoard.ApplyPlayfieldMask(preview);
    }

    private void ClearPreview()
    {
        _pending.Clear();
        for (int i = 0; i < _previews.Count; i++)
        {
            if (_previews[i] != null)
                _previews[i].enabled = false;
        }
    }

    private static Sprite GetWhiteSprite()
    {
        if (_whiteSprite != null)
            return _whiteSprite;

        Texture2D texture = Texture2D.whiteTexture;
        _whiteSprite = Sprite.Create(
            texture,
            new Rect(0f, 0f, texture.width, texture.height),
            new Vector2(0.5f, 0.5f),
            texture.width);
        _whiteSprite.name = "CommandBlockPreviewWhite";
        return _whiteSprite;
    }
}
