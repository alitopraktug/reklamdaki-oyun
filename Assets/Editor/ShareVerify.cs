using System.IO;
using RO;
using UnityEditor;
using UnityEngine;

/// Paylaşım kartı: 1080x1920 PNG üretilmeli. Görsel kontrol için StoreArt/raw/qa/share_card.png'ye kopyalanır.
/// Grafik gerektirir: -nographics olmadan çalıştır.
public static class ShareVerify
{
    [MenuItem("Reklamdaki Oyun/Paylaşım kartını doğrula")]
    public static void Run()
    {
        int bad = 0;
        string log = "";
        if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            log += "VERIFY share: skipped (no graphics)\n";
        else
        {
            UI.Init();
            string path = ShareCard.Render("Çağlar Boyu Savaş", "Boss üssü yıkıldı!", "Bölüm 20 · 3 yıldız", Art.Hex("#E8554A"));
            var tex = new Texture2D(2, 2);
            bool ok = File.Exists(path) && tex.LoadImage(File.ReadAllBytes(path)) && tex.width == ShareCard.W && tex.height == ShareCard.H;
            if (!ok) bad++;
            log += $"VERIFY share card {tex.width}x{tex.height}: {(ok ? "OK" : "FAIL")}\n";
            Directory.CreateDirectory("StoreArt/raw/qa");
            if (ok) File.Copy(path, "StoreArt/raw/qa/share_card.png", true);
        }
        log += bad == 0 ? "VERIFY ALL OK" : "VERIFY FAILED " + bad;
        Debug.Log(log);
        if (Application.isBatchMode) EditorApplication.Exit(bad > 0 ? 2 : 0);
    }
}
