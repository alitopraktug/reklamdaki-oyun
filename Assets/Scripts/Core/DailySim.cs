using System;

namespace RO
{
    /// Her oyunun yıldız sandığı: her 15 yıldızda bir sandık (100 altın). Açılan sandık sayısı buluta gider.
    public static class StarChest
    {
        public const int Every = 15;
        /// Sandıklar giderek büyür: 100, 150, 200 ...
        public static int RewardFor(int index) => 100 + 50 * index;
        public static int Earned(int stars) => stars / Every;
        public static bool Ready(int stars, int opened) => Earned(stars) > opened;
        /// Sonraki sandığa kalan yıldızın çubuğu (0..1).
        public static float Progress(int stars, int opened) => Ready(stars, opened) ? 1f : (stars - opened * Every) / (float)Every;
    }

    /// 7 günlük giriş ödülü: her gün bir kutu açılır, 7. gün büyük ödül. Bir gün kaçırılırsa seri baştan başlar;
    /// seri bir kez reklamla (destekçiye reklamsız) kurtarılabilir. Unity'den bağımsızdır; gün numarası dışarıdan gelir.
    public class DailySim
    {
        public static readonly int[] Rewards = { 50, 75, 100, 150, 200, 250, 500 };

        public int day;          // bugün alınacak kutunun sırası (0..6)
        public int lastClaim = -1;

        public DailySim(int day, int lastClaim)
        {
            this.day = Math.Max(0, Math.Min(Rewards.Length - 1, day));
            this.lastClaim = lastClaim;
        }

        // saat geri alınırsa ödül yeniden açılmasın
        public bool Ready(int today) => today > lastClaim;

        /// Saat ileri alınıp geri getirildiyse oyuncu günlerce kilitli kalmasın: son alım en çok bugüne çekilir.
        public void ClampClock(int today) { if (lastClaim > today) lastClaim = today; }

        /// Dün alınmadıysa seri koptu (ilk kez oynayan için kopmuş sayılmaz).
        public bool Broken(int today) => lastClaim >= 0 && today > lastClaim + 1;

        /// Bugün gösterilecek kutu: seri koptuysa (ve kurtarılmadıysa) 1. gün.
        public int Slot(int today) => Broken(today) ? 0 : day;

        public int Claim(int today)
        {
            if (!Ready(today)) return 0;
            int s = Slot(today);
            int r = Rewards[s];
            lastClaim = today;
            day = (s + 1) % Rewards.Length;
            return r;
        }

        /// Kopan seriyi kurtar: dün alınmış gibi sayılır, sıra korunur.
        public bool Save(int today)
        {
            if (!Broken(today)) return false;
            lastClaim = today - 1;
            return true;
        }
    }
}
