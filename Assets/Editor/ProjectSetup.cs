using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

/// Projeyi tek komutla kurar: oyuncu ayarları, sprite içe aktarma, ana sahne.
/// Menü: Reklamdaki Oyun → Projeyi Kur. Komut satırı: -executeMethod ProjectSetup.Run
public static class ProjectSetup
{
    const string ScenePath = "Assets/Scenes/Main.unity";

    [MenuItem("Reklamdaki Oyun/Projeyi Kur")]
    public static void Run()
    {
        PlayerSettings.companyName = "Reklamdaki Oyun";
        PlayerSettings.productName = "Reklamdaki Oyun";
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, "com.reklamdakioyun.app");
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.reklamdakioyun.app");
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 540;
        PlayerSettings.defaultScreenHeight = 1170;
        PlayerSettings.resizableWindow = true;
        // telefonda arka planda çalışmasın (pil, mağaza incelemesi); masaüstü sürümü etkilenmez
        PlayerSettings.runInBackground = false;
        PlayerSettings.SplashScreen.showUnityLogo = false;
        PlayerSettings.SplashScreen.backgroundColor = new Color32(22, 36, 122, 255);
        if (PlayerSettings.bundleVersion == "0.1" || PlayerSettings.bundleVersion == "1.0") PlayerSettings.bundleVersion = "1.0.0";

        FixImports();
        SetIcons();
        BuildScene();
        AssetDatabase.SaveAssets();
        Debug.Log("SETUP OK");
    }

    static void FixImports()
    {
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Resources/Art" }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            if (ti == null) continue;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.spritePixelsPerUnit = 128;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.filterMode = FilterMode.Bilinear;
            // sıkıştırılmış (telefonda ASTC/ETC2): indirme boyutu ~8 kat küçülür, Kenney çizimlerinde fark görünmez
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            var s = new TextureImporterSettings();
            ti.ReadTextureSettings(s);
            s.spriteMeshType = SpriteMeshType.FullRect;
            s.spriteAlignment = (int)SpriteAlignment.Center;
            ti.SetTextureSettings(s);

            var name = Path.GetFileNameWithoutExtension(path);
            if (path.Contains("/UI/") && (name.StartsWith("button_rectangle") || name.StartsWith("button_square")))
                ti.spriteBorder = name.Contains("depth") ? new Vector4(26, 34, 26, 24) : new Vector4(26, 26, 26, 26);
            else
                ti.spriteBorder = Vector4.zero;
            ti.SaveAndReimport();
        }
    }

    /// Uygulama ikonu (Tools/store_art.py üretir). Android'de uyarlanabilir ikon katmanları da ayarlanır;
    /// bunun için Android hedefi seçiliyken "Projeyi Kur" bir kez daha çalıştırılmalı.
    static void SetIcons()
    {
        Texture2D Icon(string path)
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            if (ti == null) return null;
            ti.textureType = TextureImporterType.Default;
            ti.mipmapEnabled = false;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.maxTextureSize = 1024;
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        var main = Icon("Assets/Icon/icon.png");
        if (main == null) { Debug.LogWarning("İkon yok: python Tools/store_art.py çalıştır."); return; }
        PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { main }, IconKind.Any);

        var bg = Icon("Assets/Icon/icon_android_bg.png");
        var fg = Icon("Assets/Icon/icon_android_fg.png");
#if UNITY_ANDROID
        if (bg != null && fg != null)
        {
            var kind = UnityEditor.Android.AndroidPlatformIconKind.Adaptive;
            var icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
            foreach (var ic in icons) ic.SetTextures(bg, fg);
            PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, icons);
        }
#endif
    }

    static void BuildScene()
    {
        Directory.CreateDirectory("Assets/Scenes");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 10;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color32(26, 44, 134, 255);
        camGo.transform.position = new Vector3(0, 0, -10);
        camGo.AddComponent<AudioListener>();
        new GameObject("App").AddComponent<RO.App>();
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
    }

    /// Test için Windows sürümü: -executeMethod ProjectSetup.BuildWindows
    public static void BuildWindows()
    {
        var opts = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = "Builds/Win/ReklamdakiOyun.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };
        var r = BuildPipeline.BuildPlayer(opts);
        Debug.Log("BUILD " + r.summary.result + " errors=" + r.summary.totalErrors);
        if (r.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
    }
}
