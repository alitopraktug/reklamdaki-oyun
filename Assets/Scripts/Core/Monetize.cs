using System;
using System.Collections;
using UnityEngine;

namespace RO
{
    /// Para kazanma: SupportSim kurallarını PlayerPrefs'e, reklam ağına ve mağazaya bağlar.
    /// Reklam izni ilk ödül düğmesine basılınca sorulur; izin gelmeden reklam SDK'sı başlatılmaz.
    /// Destekçi olmak buluta da gider (SaveSnapshot); izin ve günlük bonus sayacı cihazda kalır.
    public class Monetize : MonoBehaviour
    {
        public static Monetize I;
        public readonly SupportSim sim = new SupportSim();
        public IAdProvider ads;
        public IStoreProvider store;
        public event Action Changed;
        bool adsStarted;

        /// Buluta gitmeyen, bu cihaza ait anahtarlar.
        public static readonly string[] LocalKeys = { "consent", "bonusDay", "bonusUsed" };

        public static int Today => SupportSim.Day(DateTime.Now);

        public static Monetize Init(GameObject host)
        {
            I = host.AddComponent<Monetize>();
            I.Load();
            I.ads = AdsConfig.Create();
            I.store = StoreFactory.Create();
            I.store.Init(I.OnPurchased);
            I.StartAdsIfAllowed();
            return I;
        }

        public void Load()
        {
            sim.supporter = PlayerPrefs.GetInt("supporter", 0) == 1;
            sim.thanked = PlayerPrefs.GetInt("supThanks", 0) == 1;
            sim.consent = (Consent)PlayerPrefs.GetInt("consent", 0);
            sim.att = AttBridge.Status;
            sim.bonusDay = PlayerPrefs.GetInt("bonusDay", 0);
            sim.bonusUsed = PlayerPrefs.GetInt("bonusUsed", 0);
        }

        void SaveState()
        {
            PlayerPrefs.SetInt("supporter", sim.supporter ? 1 : 0);
            PlayerPrefs.SetInt("supThanks", sim.thanked ? 1 : 0);
            PlayerPrefs.SetInt("consent", (int)sim.consent);
            PlayerPrefs.SetInt("bonusDay", sim.bonusDay);
            PlayerPrefs.SetInt("bonusUsed", sim.bonusUsed);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        /// Bulut kaydı başka cihazdaki desteği getirdiyse yeniden oku.
        public void Reload()
        {
            bool was = sim.supporter;
            Load();
            if (sim.supporter != was) Changed?.Invoke();
        }

        void StartAdsIfAllowed()
        {
            if (adsStarted || !sim.CanInitAds || !ads.Configured) return;
            adsStarted = true;
            ads.Init(sim.Personalized);
        }

        public bool CanOffer(Reward r) => sim.CanOffer(r, Today, ads.Configured, ads.Ready);

        /// Ödül düğmesi: destekçiye hemen verir; diğerlerine gerekirse önce izin ekranını, sonra reklamı gösterir.
        /// granted(altın) yalnızca ödül hak edildiyse çağrılır.
        public void Offer(Reward r, int winReward, Action<int> granted)
        {
            if (!CanOffer(r)) return;
            if (!sim.NeedsAd) { Give(r, winReward, granted); return; }
            if (sim.NeedsConsent)
            {
                ConsentPanel.Show(App.I.Canvas.transform, () =>
                {
                    if (sim.NeedsConsent) return; // vazgeçti
                    if (ads.Ready) Watch(r, winReward, granted);
                    else Toast.Show("Reklam hazırlanıyor, birazdan tekrar dene.");
                });
                return;
            }
            if (!ads.Ready) { Toast.Show("Şu an reklam yok, birazdan tekrar dene."); return; }
            Watch(r, winReward, granted);
        }

        void Watch(Reward r, int winReward, Action<int> granted)
        {
            Music.Duck(true);
            App.ExternalUi = true;
            ads.Show(ok =>
            {
                Music.Duck(false);
                if (ok) Give(r, winReward, granted);
                else Toast.Show("Ödül için reklamın sonuna kadar izlenmesi gerekiyor.");
            });
        }

        void Give(Reward r, int winReward, Action<int> granted)
        {
            int coins = sim.Grant(r, Today, winReward);
            if (coins > 0) Save.Coins += coins;
            SaveState();
            granted?.Invoke(coins);
        }

        /// İzin ekranından gelen seçim. iOS'ta kişiselleştirilmiş seçildiyse ATT sorusu da sorulur.
        public void SetConsent(bool personalized, Action done)
        {
            sim.ChooseConsent(personalized);
            SaveState();
            if (sim.ShouldAskAtt)
            {
                AttBridge.Request(st =>
                {
                    sim.att = st;
                    ApplyConsent();
                    done?.Invoke();
                });
                return;
            }
            ApplyConsent();
            done?.Invoke();
        }

        void ApplyConsent()
        {
            if (adsStarted) ads.Init(sim.Personalized);
            else StartAdsIfAllowed();
        }

        /// iOS'tan UnitySendMessage ile gelir (RoAtt.mm).
        public void OnAttResult(string status) => AttBridge.Answer(status);

        public void LevelStarted() => sim.LevelStarted();

        public void Buy(Action<bool, string> done) => store.Buy(done);

        /// Geri yükleme bitince mağaza önceki satın alımları biraz gecikmeli bildirebilir: kısa bekleyip sonucu söyle.
        public void Restore(Action<bool> done)
        {
            store.Restore((ok, err) =>
            {
                if (!ok) { Toast.Show(err); done?.Invoke(false); return; }
                Later(1.5f, () =>
                {
                    Toast.Show(sim.supporter ? "Desteğin geri yüklendi. Teşekkürler!" : "Bu hesapta geri yüklenecek satın alım bulunamadı.");
                    done?.Invoke(sim.supporter);
                });
            });
        }

        void OnPurchased(string id)
        {
            bool was = sim.supporter;
            int coins = sim.Purchased(id);
            if (coins > 0) Save.Coins += coins;
            SaveState();
            if (!was && sim.supporter) Toast.Show(coins > 0 ? "Teşekkürler! +" + coins + " altın hediye" : "Teşekkürler, artık destekçisin!");
            if (CloudSync.I != null) CloudSync.I.PushIfChanged();
        }

        public static void Later(float s, Action a)
        {
            if (I != null) I.StartCoroutine(I.Wait(s, a));
        }

        IEnumerator Wait(float s, Action a)
        {
            yield return new WaitForSecondsRealtime(s);
            a();
        }
    }
}
