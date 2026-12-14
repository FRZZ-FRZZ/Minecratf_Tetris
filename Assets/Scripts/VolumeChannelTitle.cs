using UnityEngine;

/// <summary>
/// 音量通道标题：挂 TextMesh，按通道显示「主音量 / 背景音乐 / 音效」。
/// </summary>
[RequireComponent(typeof(TextMesh))]
[AddComponentMenu("Tetris/Volume Channel Title")]
public class VolumeChannelTitle : MonoBehaviour
{
    [Header("显示")]
    [ChineseLabel("通道")]
    [SerializeField] private VolumeChannel channel = VolumeChannel.Master;

    [ChineseLabel("标题 TextMesh")]
    [SerializeField] private TextMesh titleText;

    [ChineseLabel("自定义标题(空则用通道名)")]
    [SerializeField] private string customTitle;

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

        titleText.text = string.IsNullOrWhiteSpace(customTitle)
            ? VolumeChannelNames.GetTitle(channel)
            : customTitle.Trim();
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
