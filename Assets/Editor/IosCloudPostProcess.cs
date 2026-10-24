#if UNITY_IOS
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;

/// iOS derlemesinden sonra Xcode projesine iCloud > Key-value storage yetkisini ekler (bulut kaydı için).
/// Not: Bu dosya yalnızca iOS Build Support modülü kuruluyken ve hedef iOS iken derlenir.
public static class IosCloudPostProcess
{
    [PostProcessBuild(100)]
    public static void OnPostProcessBuild(BuildTarget target, string path)
    {
        if (target != BuildTarget.iOS) return;
        string projPath = PBXProject.GetPBXProjectPath(path);
        var proj = new PBXProject();
        proj.ReadFromFile(projPath);
        string targetGuid = proj.GetUnityMainTargetGuid();
        var caps = new ProjectCapabilityManager(projPath, "Unity-iPhone/ReklamdakiOyun.entitlements", null, targetGuid);
        caps.AddiCloud(true, false, false, false, new string[0]);
        caps.WriteToFile();
    }
}
#endif
