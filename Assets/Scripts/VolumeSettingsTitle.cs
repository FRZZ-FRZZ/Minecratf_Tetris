using UnityEngine;

/// <summary>
/// 音量页总标题：挂 TextMesh，默认显示「音量设置」。
/// </summary>
[RequireComponent(typeof(TextMesh))]
[AddComponentMenu("Tetris/Volume Settings Title")]
public class VolumeSettingsTitle : MonoBehaviour
{
    [Header("显示")]
    [ChineseLabel("标题文案")]
    [SerializeField] private string title = "音量设置";

    [ChineseLabel("标题 TextMesh")]
    [SerializeField] private TextMesh titleText;

    private void Awake()
    {
        ApplyTitle();
    }

    private void OnEnable()
    {
        Font.textureRebuilt += OnFontTextureRebuilt;
        ApplyTitle();
    }

    private void OnDisable()
    {
        Font.textureRebuilt -= OnFontTextureRebuilt;
    }

    private void LateUpdate()
    {
        if (!VolumeSettingsMode.IsOpen)
            return;
        TextMeshPointFilter.Apply(titleText);
    }

    public void ApplyTitle()
    {
        ResolveText();
        if (titleText == null)
            return;

        titleText.text = string.IsNullOrWhiteSpace(title) ? "音量设置" : title.Trim();
        TextMeshPointFilter.Apply(titleText);
    }

    private void OnFontTextureRebuilt(Font font)
    {
        if (titleText != null && titleText.font == font)
            TextMeshPointFilter.Apply(titleText);
    }

    private void ResolveText()
    {
        if (titleText == null)
            titleText = GetComponent<TextMesh>();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        ResolveText();
        ApplyTitle();
    }
#endif
}
