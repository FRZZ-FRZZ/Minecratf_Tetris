using UnityEngine;

/// <summary>
/// 积分板：消行每格得分，上限封顶后不再增加；常驻六位数字显示。
/// 字体由 TextMesh 自行配置。
/// </summary>
[RequireComponent(typeof(TextMesh))]
[AddComponentMenu("Tetris/ScoreBoard")]
public class ScoreBoard : MonoBehaviour
{
    public const int DefaultMaxScore = 999999;
    public const int DefaultPointsPerBlock = 10;
    private const int DisplayDigits = 6;

    [Header("显示")]
    [ChineseLabel("分数 TextMesh")]
    [SerializeField] private TextMesh scoreText;

    [Header("计分")]
    [ChineseLabel("每格得分")]
    [SerializeField, Min(0)] private int pointsPerBlock = DefaultPointsPerBlock;

    [ChineseLabel("最高分")]
    [SerializeField, Min(0)] private int maxScore = DefaultMaxScore;

    private int _score;

    public int Score => _score;
    public int MaxScore => maxScore;

    private void OnEnable()
    {
        Font.textureRebuilt += OnFontTextureRebuilt;
    }

    private void OnDisable()
    {
        Font.textureRebuilt -= OnFontTextureRebuilt;
    }

    private void Awake()
    {
        ResolveText();
        RefreshDisplay();
    }

    private void LateUpdate()
    {
        TextMeshPointFilter.Apply(scoreText);
    }

    private void OnValidate()
    {
        ResolveText();
        if (pointsPerBlock < 0)
            pointsPerBlock = 0;
        if (maxScore < 0)
            maxScore = 0;
        if (Application.isPlaying)
            RefreshDisplay();
    }

    public void ResetScore() => SetScore(0);

    /// <summary>直接设置当前得分（0～最高分），并刷新显示与成就通知。</summary>
    public void SetScore(int score, bool notifyAchievements = true)
    {
        _score = Mathf.Clamp(score, 0, maxScore);
        RefreshDisplay();
        if (notifyAchievements)
            AchievementSystem.Instance?.NotifyScoreChanged(_score);
    }

    /// <summary>按消灭方块格数加分；已达最高分则数字不再变化。</summary>
    public void AddClearedBlocks(int blockCount)
    {
        if (blockCount <= 0)
            return;
        if (_score >= maxScore)
            return;

        long add = (long)blockCount * pointsPerBlock;
        long next = _score + add;
        _score = next >= maxScore ? maxScore : (int)next;
        RefreshDisplay();
        AchievementSystem.Instance?.NotifyScoreChanged(_score);
    }

    private void OnFontTextureRebuilt(Font font)
    {
        if (scoreText != null && scoreText.font == font)
            TextMeshPointFilter.Apply(scoreText);
    }

    private void ResolveText()
    {
        if (scoreText == null)
            scoreText = GetComponent<TextMesh>();
    }

    private void RefreshDisplay()
    {
        ResolveText();
        if (scoreText == null)
            return;
        scoreText.text = _score.ToString($"D{DisplayDigits}");
        TextMeshPointFilter.Apply(scoreText);
    }
}
