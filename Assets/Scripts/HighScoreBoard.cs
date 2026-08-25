using UnityEngine;

/// <summary>
/// 历史最高分显示：世界空间 TextMesh，六位数字，数据来自 ScoreHistoryStore。
/// </summary>
[RequireComponent(typeof(TextMesh))]
[AddComponentMenu("Tetris/HighScoreBoard")]
public class HighScoreBoard : MonoBehaviour
{
    private const int DisplayDigits = 6;

    [Header("显示")]
    [ChineseLabel("最高分 TextMesh")]
    [SerializeField] private TextMesh scoreText;

    private int _highScore;

    public int HighScore => _highScore;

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
        RefreshFromStore();
    }

    private void LateUpdate()
    {
        TextMeshPointFilter.Apply(scoreText);
    }

    private void OnValidate()
    {
        ResolveText();
        if (Application.isPlaying)
            RefreshDisplay();
    }

    public void RefreshFromStore()
    {
        _highScore = ScoreHistoryStore.HighScore;
        RefreshDisplay();
    }

    public void SetHighScore(int highScore)
    {
        _highScore = Mathf.Max(0, highScore);
        RefreshDisplay();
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
        scoreText.text = _highScore.ToString($"D{DisplayDigits}");
        TextMeshPointFilter.Apply(scoreText);
    }
}
