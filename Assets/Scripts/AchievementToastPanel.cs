using UnityEngine;

/// <summary>
/// 成就弹出面板预制体：挂在 Panel 根物体上，供 AchievementToastView 绑定引用。
/// </summary>
[AddComponentMenu("Tetris/Achievement Toast Panel")]
public class AchievementToastPanel : MonoBehaviour
{
    [Header("引用")]
    [ChineseLabel("背景精灵")]
    [SerializeField] private SpriteRenderer backgroundRenderer;

    [ChineseLabel("图标精灵")]
    [SerializeField] private SpriteRenderer iconRenderer;

    [ChineseLabel("标题文字")]
    [SerializeField] private TextMesh titleText;

    [ChineseLabel("描述文字")]
    [SerializeField] private TextMesh descriptionText;

    public SpriteRenderer Background => backgroundRenderer;

    public SpriteRenderer Icon => iconRenderer;

    public TextMesh Title => titleText;

    public TextMesh Description => descriptionText;

    private void OnValidate()
    {
        if (backgroundRenderer == null)
            backgroundRenderer = transform.Find("Background")?.GetComponent<SpriteRenderer>();
        if (iconRenderer == null)
            iconRenderer = transform.Find("Icon")?.GetComponent<SpriteRenderer>();
        if (titleText == null)
            titleText = transform.Find("Title")?.GetComponent<TextMesh>();
        if (descriptionText == null)
            descriptionText = transform.Find("Description")?.GetComponent<TextMesh>();
    }
}
