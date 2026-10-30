using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.UI;

namespace RO
{
    /// Paylaşılabilir sonuç kartı: 1080x1920 görsel (oyun adı, kazanan, skor, #ReklamdakiOyun) üretip
    /// telefonun paylaşım menüsünü açar. Kişisel bilgi (ad, fotoğraf, cihaz) içermez.
    public static class ShareCard
    {
        public const int W = 1080, H = 1920;
        public const string Tag = "#ReklamdakiOyun";

        /// game: "Çağlar Boyu Savaş", headline: "BOSS YENİLDİ!", detail: "Kum Solucanı · 3 yıldız"
        public static void Share(string game, string headline, string detail, Color accent)
        {
            string path = Render(game, headline, detail, accent);
            string text = headline + " " + game + " · " + detail + " " + Tag;
            Open(path, text);
        }

        public static string Render(string game, string headline, string detail, Color accent)
        {
            var rt = new RenderTexture(W, H, 24);
            var camGo = new GameObject("ShareCam");
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Art.Hex("#14246E");
            cam.cullingMask = 1 << 5;   // yalnızca bu kartın tuvali (UI katmanı)
            cam.targetTexture = rt;
            cam.enabled = false;

            var cvGo = new GameObject("ShareCanvas");
            cvGo.layer = 5;
            var cv = cvGo.AddComponent<Canvas>();
            cv.renderMode = RenderMode.ScreenSpaceCamera;
            cv.worldCamera = cam;
            cv.planeDistance = 1;
            var sc = cvGo.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(W, H);
            sc.matchWidthOrHeight = 0.5f;
            var root = (RectTransform)cvGo.transform;

            var bg = UI.Img(root, Art.Gradient("share", Art.Hex("#4A8BFF"), Art.Hex("#14246E")), Color.white, "bg");
            bg.rectTransform.Fill(0, 0, 1, 1);
            var glow = UI.Img(root, Art.Dot(), new Color(accent.r, accent.g, accent.b, 0.35f), "glow");
            glow.rectTransform.At(.5f, .55f, .5f, .5f, 0, 0, 1400, 1400);

            var l1 = UI.Stroke(UI.Drop(UI.Txt(root, "REKLAMDAKİ", 120, Color.white), Art.Hex("#0B1D63"), 10), Art.Hex("#0B1D63"), 4);
            l1.rectTransform.Fill(0, .86f, 1, .95f);
            var l2 = UI.Stroke(UI.Drop(UI.Txt(root, "OYUN", 160, UI.Sun), Art.Hex("#7A4A00"), 10), Art.Hex("#7A4A00"), 4);
            l2.rectTransform.Fill(0, .77f, 1, .87f);

            var panel = UI.Panel(root, "panel", accent, Color.Lerp(accent, Color.black, .3f), Art.Hex("#0B1D63"), 26);
            ((RectTransform)panel.transform.parent).At(.5f, .45f, .5f, .5f, 0, 0, 920, 860);
            var g = UI.Txt(panel.transform, game, 64, Color.white);
            g.rectTransform.Fill(0, .78f, 1, .95f, 40, 0, 40, 0);
            var h = UI.Stroke(UI.Drop(UI.Txt(panel.transform, headline, 110, UI.Sun), Art.Hex("#0B1D63"), 8), Art.Hex("#0B1D63"), 4);
            h.rectTransform.Fill(0, .42f, 1, .78f, 40, 0, 40, 0);
            h.resizeTextForBestFit = true; h.resizeTextMinSize = 50; h.resizeTextMaxSize = 110;
            var d = UI.Txt(panel.transform, detail, 56, Color.white);
            d.rectTransform.Fill(0, .08f, 1, .42f, 50, 0, 50, 0);
            d.resizeTextForBestFit = true; d.resizeTextMinSize = 30; d.resizeTextMaxSize = 56;

            var tag = UI.Txt(root, Tag, 72, Color.white);
            tag.rectTransform.Fill(0, .06f, 1, .14f);
            var sub = UI.Txt(root, "Reklamda gördüğün o oyunlar. Bu sefer gerçekten öyle.", 36, UI.Soft);
            sub.rectTransform.Fill(0, .02f, 1, .07f, 40, 0, 40, 0);

            Canvas.ForceUpdateCanvases();
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;

            string path = Path.Combine(Application.temporaryCachePath, "reklamdaki_oyun_sonuc.png");
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.Destroy(tex);
            Object.Destroy(cvGo);
            Object.Destroy(camGo);
            rt.Release();
            Object.Destroy(rt);
            return path;
        }

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void RO_Share(string path, string text);
#endif

        static void Open(string path, string text)
        {
            App.ExternalUi = true;
#if UNITY_IOS && !UNITY_EDITOR
            RO_Share(path, text);
#elif UNITY_ANDROID && !UNITY_EDITOR
            try { AndroidShare(path, text); }
            catch (System.Exception e) { Debug.LogWarning("share: " + e.Message); Toast.Show("Paylaşım açılamadı."); }
#else
            Debug.Log("share card: " + path + " | " + text);
            Toast.Show("Kart hazır: " + Path.GetFileName(path));
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        /// Android: görseli herkese açık önbelleğe (MediaStore) koymadan, dosya Uri'siyle ACTION_SEND.
        /// Uri.fromFile için StrictMode'un dosya Uri yasağı bu çağrı için gevşetilir; görsel okunamazsa metin yine gider.
        static void AndroidShare(string path, string text)
        {
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var act = player.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var intentC = new AndroidJavaClass("android.content.Intent"))
            using (var intent = new AndroidJavaObject("android.content.Intent"))
            {
                // görseli herkesin okuyabileceği dış önbelleğe kopyala
                using (var ext = act.Call<AndroidJavaObject>("getExternalCacheDir"))
                {
                    if (ext != null)
                    {
                        string dst = ext.Call<string>("getAbsolutePath") + "/reklamdaki_oyun_sonuc.png";
                        File.Copy(path, dst, true);
                        path = dst;
                    }
                }
                using (var sm = new AndroidJavaClass("android.os.StrictMode"))
                using (var vb = new AndroidJavaObject("android.os.StrictMode$VmPolicy$Builder"))
                    sm.CallStatic("setVmPolicy", vb.Call<AndroidJavaObject>("build"));
                intent.Call<AndroidJavaObject>("setAction", intentC.GetStatic<string>("ACTION_SEND"));
                intent.Call<AndroidJavaObject>("setType", "image/png");
                intent.Call<AndroidJavaObject>("putExtra", intentC.GetStatic<string>("EXTRA_TEXT"), text);
                using (var uriC = new AndroidJavaClass("android.net.Uri"))
                using (var file = new AndroidJavaObject("java.io.File", path))
                using (var uri = uriC.CallStatic<AndroidJavaObject>("fromFile", file))
                    intent.Call<AndroidJavaObject>("putExtra", intentC.GetStatic<string>("EXTRA_STREAM"), uri);
                intent.Call<AndroidJavaObject>("addFlags", 1);   // FLAG_GRANT_READ_URI_PERMISSION
                using (var chooser = intentC.CallStatic<AndroidJavaObject>("createChooser", intent, "Paylaş"))
                    act.Call("startActivity", chooser);
            }
        }
#endif
    }
}
