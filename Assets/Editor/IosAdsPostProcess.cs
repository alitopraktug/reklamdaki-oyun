#if UNITY_IOS
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;

/// iOS derlemesinden sonra reklam için gerekenleri ekler: ATT açıklama metni, AppTrackingTransparency çerçevesi
/// ve SKAdNetwork kimlikleri. Tam SKAdNetwork listesi LevelPlay belgelerinde; ağ ekledikçe buraya eklenmeli.
/// Not: Bu dosya yalnızca iOS Build Support modülü kuruluyken ve hedef iOS iken derlenir.
public static class IosAdsPostProcess
{
    public const string TrackingText =
        "İzin verirsen sana ilgi alanlarına uygun reklamlar gösterilir. Reklamlar her zaman isteğe bağlıdır; izin vermesen de bütün oyun açık.";

    static readonly string[] SkAdNetworks =
    {
        "su67r6k2v3.skadnetwork", // ironSource
        "4dzt52r2t5.skadnetwork", // Unity Ads
    };

    [PostProcessBuild(110)]
    public static void OnPostProcessBuild(BuildTarget target, string path)
    {
        if (target != BuildTarget.iOS) return;

        string projPath = PBXProject.GetPBXProjectPath(path);
        var proj = new PBXProject();
        proj.ReadFromFile(projPath);
        proj.AddFrameworkToProject(proj.GetUnityFrameworkTargetGuid(), "AppTrackingTransparency.framework", true);
        proj.WriteToFile(projPath);

        string plistPath = path + "/Info.plist";
        var plist = new PlistDocument();
        plist.ReadFromFile(plistPath);
        plist.root.SetString("NSUserTrackingUsageDescription", TrackingText);
        // paylaşım menüsünde "Görseli kaydet" seçilirse bu açıklama olmadan uygulama çöker
        plist.root.SetString("NSPhotoLibraryAddUsageDescription", "Sonuç kartını fotoğraflarına kaydetmek için.");
        // yalnızca standart HTTPS: ihracat şifreleme beyanı gerekmez
        plist.root.SetBoolean("ITSAppUsesNonExemptEncryption", false);
        var items = plist.root["SKAdNetworkItems"] as PlistElementArray ?? plist.root.CreateArray("SKAdNetworkItems");
        foreach (var id in SkAdNetworks)
        {
            bool has = false;
            foreach (var v in items.values)
                if (v is PlistElementDict d && d["SKAdNetworkIdentifier"]?.AsString() == id) has = true;
            if (!has) items.AddDict().SetString("SKAdNetworkIdentifier", id);
        }
        plist.WriteToFile(plistPath);
    }
}
#endif
