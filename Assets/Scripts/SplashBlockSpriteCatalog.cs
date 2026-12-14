using UnityEngine;

/// <summary>
/// 开屏边滚方块用的贴图目录（放 Resources，供 APK 运行时随机抽取）。
/// 由编辑器从 Assets/Sprites/Block 同步生成。
/// </summary>
[CreateAssetMenu(menuName = "Tetris/开屏方块贴图目录", fileName = "SplashBlockSpriteCatalog")]
public class SplashBlockSpriteCatalog : ScriptableObject
{
    public const string ResourcesAssetName = "SplashBlockSpriteCatalog";
    public const string ResourcesAssetPath = "Assets/Resources/SplashBlockSpriteCatalog.asset";
    public const string SourceFolder = "Assets/Sprites/Block";

    [ChineseLabel("方块贴图")]
    public Sprite[] sprites;
}
