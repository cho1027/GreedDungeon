using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

/// <summary>
/// 빌드한 게임에 들어가는 그림 (exe 아이콘, 게임을 켤 때 나오는 시작 화면).
///  - 그림: Assets/Art/Build/GameIcon.png, SplashBackground.png, SplashLogo.png
///  - 메뉴: Tools/GreedDungeon/빌드 아이콘·시작 화면 적용
///  - 프로젝트를 열었을 때 아직 적용이 안 되어 있으면 한 번 저절로 적용한다
/// </summary>
[InitializeOnLoad]
public static class BuildBranding
{
    private const string Folder = "Assets/Art/Build/";
    private const string IconPath = Folder + "GameIcon.png";
    private const string BackgroundPath = Folder + "SplashBackground.png";
    private const string LogoPath = Folder + "SplashLogo.png";

    static BuildBranding()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
            if (icon == null) return;
            Texture2D[] current = PlayerSettings.GetIcons(NamedBuildTarget.Unknown, IconKind.Any);
            if (current == null || current.Length == 0 || current[0] != icon) Apply();
        };
    }

    [MenuItem("Tools/GreedDungeon/빌드 아이콘·시작 화면 적용")]
    public static void Apply()
    {
        SetImporter(IconPath, false);
        SetImporter(BackgroundPath, true);
        SetImporter(LogoPath, true);

        var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
        var background = AssetDatabase.LoadAssetAtPath<Sprite>(BackgroundPath);
        var logo = AssetDatabase.LoadAssetAtPath<Sprite>(LogoPath);
        if (icon == null || background == null || logo == null)
        {
            Debug.LogWarning("[BuildBranding] Assets/Art/Build 의 그림을 찾지 못했습니다.");
            return;
        }

        // exe 아이콘 (모든 플랫폼 기본 아이콘)
        PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);

        // 시작 화면: 어두운 타이틀 그림 위에 게임 이름
        PlayerSettings.SplashScreen.show = true;
        PlayerSettings.SplashScreen.showUnityLogo = false; // 라이선스가 허용하지 않으면 Unity 가 알아서 무시한다
        PlayerSettings.SplashScreen.backgroundColor = new Color(0.055f, 0.04f, 0.045f, 1f);
        PlayerSettings.SplashScreen.background = background;
        PlayerSettings.SplashScreen.unityLogoStyle = PlayerSettings.SplashScreen.UnityLogoStyle.LightOnDark;
        PlayerSettings.SplashScreen.animationMode = PlayerSettings.SplashScreen.AnimationMode.Dolly;
        PlayerSettings.SplashScreen.drawMode = PlayerSettings.SplashScreen.DrawMode.AllSequential;
        PlayerSettings.SplashScreen.overlayOpacity = 0f;
        PlayerSettings.SplashScreen.logos = new[] { PlayerSettings.SplashScreenLogo.Create(2.5f, logo) };

        AssetDatabase.SaveAssets();
        Debug.Log("[BuildBranding] 빌드 아이콘과 시작 화면을 적용했습니다.");
    }

    private static void SetImporter(string path, bool sprite)
    {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) return;
        bool changed = false;
        TextureImporterType type = sprite ? TextureImporterType.Sprite : TextureImporterType.Default;
        if (importer.textureType != type) { importer.textureType = type; changed = true; }
        if (sprite && importer.spriteImportMode != SpriteImportMode.Single) { importer.spriteImportMode = SpriteImportMode.Single; changed = true; }
        if (importer.mipmapEnabled) { importer.mipmapEnabled = false; changed = true; }
        if (!importer.alphaIsTransparency) { importer.alphaIsTransparency = true; changed = true; }
        if (importer.textureCompression != TextureImporterCompression.Uncompressed) { importer.textureCompression = TextureImporterCompression.Uncompressed; changed = true; }
        if (importer.maxTextureSize < 2048) { importer.maxTextureSize = 2048; changed = true; }
        if (importer.npotScale != TextureImporterNPOTScale.None) { importer.npotScale = TextureImporterNPOTScale.None; changed = true; }
        if (changed) importer.SaveAndReimport();
    }
}
