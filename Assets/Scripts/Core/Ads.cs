using System;
using Unity.Services.LevelPlay;
using UnityEngine;
using UnityEngine.UI;

namespace RO
{
    /// Ödüllü reklam ağı. Telefonda Unity LevelPlay, editörde sahte bir deneme reklamı.
    public interface IAdProvider
    {
        string Name { get; }
        /// Bu cihazda reklam ağı kurulu mu (anahtarlar girilmiş mi)? Değilse ödül düğmeleri yalnızca destekçiye görünür.
        bool Configured { get; }
        bool Ready { get; }
        /// İzin alındıktan sonra çağrılır; izin yoksa reklam SDK'sı hiç başlatılmaz. Tercih değişince yeniden çağrılır.
        void Init(bool personalized);
        /// Reklamı gösterir; sonuna kadar izlendiyse true.
        void Show(Action<bool> done);
    }

    /// LevelPlay panelinden (https://platform.ironsrc.com → Apps) alınan anahtarlar. Boş kalan platformda reklam kapalıdır.
    public static class AdsConfig
    {
        public const string AndroidAppKey = "";
        public const string AndroidRewardedUnit = "";
        public const string IosAppKey = "";
        public const string IosRewardedUnit = "";

        public static string AppKey => Application.platform == RuntimePlatform.IPhonePlayer ? IosAppKey : AndroidAppKey;
        public static string RewardedUnit => Application.platform == RuntimePlatform.IPhonePlayer ? IosRewardedUnit : AndroidRewardedUnit;

        public static IAdProvider Create()
        {
            if (Application.isEditor) return new EditorAds();
            bool mobile = Application.platform == RuntimePlatform.Android || Application.platform == RuntimePlatform.IPhonePlayer;
            if (!mobile || AppKey.Length == 0 || RewardedUnit.Length == 0) return new NoAds();
            return new LevelPlayAds(AppKey, RewardedUnit);
        }
    }

    public class NoAds : IAdProvider
    {
        public string Name => "yok";
        public bool Configured => false;
        public bool Ready => false;
        public void Init(bool personalized) { }
        public void Show(Action<bool> done) => done(false);
    }

    /// Unity LevelPlay ödüllü reklamı. İzin bilgisi SDK başlamadan önce verilir; reklam kapanınca yenisi yüklenir.
    public class LevelPlayAds : IAdProvider
    {
        readonly string appKey, unitId;
        LevelPlayRewardedAd ad;
        float backoff = 15f;
        bool started, rewarded;
        Action<bool> pending;

        public LevelPlayAds(string appKey, string unitId) { this.appKey = appKey; this.unitId = unitId; }

        public string Name => "Unity LevelPlay";
        public bool Configured => true;
        public bool Ready => ad != null && ad.IsAdReady();

        public void Init(bool personalized)
        {
            // GDPR/KVKK izni ve "kişisel verimi satma/paylaşma" tercihi; çocuklara yönelik değil
            LevelPlay.SetConsent(personalized);
            LevelPlay.SetMetaData("do_not_sell", personalized ? "false" : "true");
            LevelPlay.SetMetaData("is_child_directed", "false");
            if (started) return;
            started = true;
            LevelPlay.SetPauseGame(true);
            LevelPlay.OnInitSuccess += _ => CreateAd();
            LevelPlay.OnInitFailed += e => Debug.LogWarning("LevelPlay başlatılamadı: " + e);
            LevelPlay.Init(appKey);
        }

        void CreateAd()
        {
            ad = new LevelPlayRewardedAd(unitId);
            ad.OnAdRewarded += (info, reward) => rewarded = true;
            ad.OnAdClosed += info => Closed();
            ad.OnAdDisplayFailed += (info, err) => { Debug.LogWarning("Reklam gösterilemedi: " + err); Finish(false); };
            ad.OnAdLoadFailed += err => { backoff = Mathf.Min(backoff * 2, 300f); Monetize.Later(backoff, () => ad.LoadAd()); };
            ad.OnAdLoaded += _ => backoff = 15f;
            ad.LoadAd();
            // yükleme hatasında geri çekilme: 30, 60, 120… en çok 5 dk
        }

        public void Show(Action<bool> done)
        {
            if (!Ready) { done(false); return; }
            rewarded = false;
            pending = done;
            ad.ShowAd();
        }

        // bazı ağlarda ödül olayı kapanıştan biraz sonra gelir: kısa bir süre bekle
        void Closed() => Monetize.Later(0.6f, () => Finish(rewarded));

        void Finish(bool ok)
        {
            var p = pending;
            pending = null;
            ad?.LoadAd();
            p?.Invoke(ok);
        }
    }

    /// Editörde gerçek reklam yerine: 3 saniyelik bir deneme ekranı. "Ödülü al" ödül verir, "Kapat" vermez.
    public class EditorAds : IAdProvider
    {
        public string Name => "deneme reklamı";
        public bool Configured => true;
        public bool Ready => true;
        public void Init(bool personalized) => Debug.Log("Deneme reklamı başlatıldı, kişiselleştirilmiş: " + personalized);
        public void Show(Action<bool> done) => FakeAdScreen.Show(App.I.Canvas.transform, done);
    }

    public class FakeAdScreen : MonoBehaviour
    {
        Action<bool> done;
        Button claim;
        Text count;
        float t = 3f;

        public static void Show(Transform canvas, Action<bool> done)
        {
            var root = UI.Node(canvas, "FakeAd").Fill(0, 0, 1, 1);
            root.SetAsLastSibling();
            var bg = root.gameObject.AddComponent<Image>();
            bg.color = new Color(0.03f, 0.03f, 0.06f, 0.96f);
            var f = root.gameObject.AddComponent<FakeAdScreen>();
            f.done = done;

            var title = UI.Txt(root, "DENEME REKLAMI", 80, UI.Sun);
            title.rectTransform.At(.5f, .62f, .5f, .5f, 0, 0, 1000, 140);
            var sub = UI.Txt(root, "Reklam oynuyor…", 40, UI.Soft, TextAnchor.MiddleCenter, false);
            sub.rectTransform.At(.5f, .54f, .5f, .5f, 0, 0, 900, 120);
            f.count = UI.Txt(root, "3", 120, Color.white);
            f.count.rectTransform.At(.5f, .42f, .5f, .5f, 0, 0, 300, 180);

            f.claim = UI.Btn(root, Art.Ui("Green", "button_rectangle_depth_gradient"), "Ödülü al", 54, UI.Ink, () => f.Finish(true));
            f.claim.GetComponent<RectTransform>().At(.5f, .25f, .5f, .5f, 0, 0, 600, 150);
            f.claim.interactable = false;
            var close = UI.Btn(root, Art.Ui("Grey", "button_square_depth_gradient"), "X", 56, UI.Ink, () => f.Finish(false));
            close.GetComponent<RectTransform>().At(1, 1, 1, 1, -60, -120, 120, 120);
        }

        void Update()
        {
            if (t <= 0) return;
            t -= Time.unscaledDeltaTime;
            count.text = t > 0 ? Mathf.CeilToInt(t).ToString() : "";
            if (t <= 0) claim.interactable = true;
        }

        void Finish(bool ok)
        {
            var d = done;
            done = null;
            Destroy(gameObject);
            d?.Invoke(ok);
        }
    }
}
