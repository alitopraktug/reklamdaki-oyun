using System;

namespace RO
{
    /// Reklam izni: henüz sorulmadı, kişiselleştirilmiş reklama izin verildi ya da yalnızca kişiselleştirilmemiş reklam.
    public enum Consent { Unknown = 0, Personalized = 1, NonPersonalized = 2 }

    /// iOS App Tracking Transparency durumu. Android'de ve editörde NotNeeded.
    public enum Att { NotNeeded = 0, NotDetermined = 1, Authorized = 2, Denied = 3 }

    /// İsteğe bağlı ödüller: kazanınca altını ikiye katla, kaybedince kaldığın yerden devam, menüde günlük bonus altın.
    public enum Reward { DoubleCoins, Continue, Bonus, Streak }

    /// Para kazanma kuralları. Oyunun tamamı ücretsiz; hiçbir bölüm ya da mod kilitli değil.
    /// Gelir iki yoldan gelir: isteğe bağlı ödüllü reklam ve tek seferlik "Reklamsız + Destek" satın alımı.
    /// Destekçi aynı ödülleri reklam izlemeden alır, menüde rozet görür ve bir kereye mahsus teşekkür altını kazanır.
    /// Unity'den bağımsızdır; Monetize bileşeni bunu PlayerPrefs'e, reklam ağına ve mağazaya bağlar.
    public class SupportSim
    {
        public const string ProductId = "com.reklamdakioyun.app.destek";
        public const int BonusCoins = 50, BonusPerDay = 5, ThanksCoins = 300;

        public bool supporter, thanked;
        public Consent consent;
        public Att att;
        public int bonusDay, bonusUsed;

        // tek bir denemeye ait: devam deneme başına bir kez, ikiye katlama kazanç başına bir kez
        public bool continueUsed, doubleUsed;

        /// Reklam göstermeden önce izin ekranı gerekiyor mu? Destekçi hiç reklam görmez, ona sorulmaz.
        public bool NeedsConsent => !supporter && consent == Consent.Unknown;

        /// Reklam ağına kişiselleştirilmiş reklam izni verilir mi? iOS'ta ATT izni de şart.
        public bool Personalized => consent == Consent.Personalized && (att == Att.NotNeeded || att == Att.Authorized);

        /// ATT sorusu sorulmalı mı? Yalnızca kullanıcı kişiselleştirilmiş reklamı seçtiyse ve iOS henüz sormadıysa.
        public bool ShouldAskAtt => consent == Consent.Personalized && att == Att.NotDetermined;

        /// Reklam ağı başlatılabilir mi? İzin alınmadan reklam SDK'sı hiç çalışmaz; destekçi için hiç başlatılmaz.
        public bool CanInitAds => !supporter && consent != Consent.Unknown;

        /// Ödül için reklam izlemek gerekiyor mu?
        public bool NeedsAd => !supporter;

        public int BonusLeft(int today) => today != bonusDay ? BonusPerDay : Math.Max(0, BonusPerDay - bonusUsed);

        /// Ödül düğmesi gösterilsin mi? Destekçi için her zaman (reklamsız). Diğerleri için reklam ağı bu cihazda
        /// kuruluysa ve ya reklam hazırsa ya da izin henüz sorulmadıysa (dokununca önce izin ekranı açılır).
        public bool CanOffer(Reward r, int today, bool adsConfigured, bool adReady)
        {
            if (!Available(r, today)) return false;
            if (supporter) return true;
            return adsConfigured && (NeedsConsent || adReady);
        }

        bool Available(Reward r, int today)
        {
            switch (r)
            {
                case Reward.Continue: return !continueUsed;
                case Reward.DoubleCoins: return !doubleUsed;
                case Reward.Streak: return true;   // seri kurtarma: hakkı DailySim sayar
                default: return BonusLeft(today) > 0;
            }
        }

        /// Reklam sonuna kadar izlendi (ya da destekçi düğmeye bastı): hakkı düş, verilecek altını döndür.
        /// winReward: DoubleCoins için az önce kazanılan altın. Hak kalmadıysa 0 döner ve hiçbir şey değişmez.
        public int Grant(Reward r, int today, int winReward = 0)
        {
            if (!Available(r, today)) return 0;
            switch (r)
            {
                case Reward.Continue: continueUsed = true; return 0;
                case Reward.DoubleCoins: doubleUsed = true; return Math.Max(0, winReward);
                case Reward.Streak: return 0;
                default:
                    if (today != bonusDay) { bonusDay = today; bonusUsed = 0; }
                    bonusUsed++;
                    return BonusCoins;
            }
        }

        /// Her yeni denemede (bölüm başı ya da tekrar) devam ve ikiye katlama hakkı yenilenir.
        public void LevelStarted() { continueUsed = false; doubleUsed = false; }

        /// Mağazadan satın alma ya da geri yükleme geldi. Teşekkür altını yalnızca bir kez verilir; dönen değer eklenecek altın.
        public int Purchased(string productId)
        {
            if (productId != ProductId) return 0;
            supporter = true;
            if (thanked) return 0;
            thanked = true;
            return ThanksCoins;
        }

        public void ChooseConsent(bool personalized) => consent = personalized ? Consent.Personalized : Consent.NonPersonalized;

        /// Günlük bonus sayacı için gün numarası (yerel saatle gece yarısı yenilenir).
        public static int Day(DateTime local) => (int)(local.Date - new DateTime(2020, 1, 1)).TotalDays;
    }
}
