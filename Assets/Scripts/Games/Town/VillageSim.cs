using System;
using System.Globalization;
using System.Linq;

namespace RO.Town
{
    public enum Effect { Coins, Residents, Market, Storage }

    public class Building
    {
        public int id;
        public string name, desc;
        public Effect effect;
        public int baseCost, stars;   // ilk kurulum bedeli ve açılması için gereken toplam yıldız
        public float rate;            // seviye başına saatte altın (Effect.Coins için)
        public string color;          // çizim rengi
    }

    /// Kasabam: oyunlarda kazanılan altınla bina kurulur ve geliştirilir; binalar gerçek zamanda altın biriktirir.
    /// Birikim Saat Kulesi'ne göre birkaç saatte dolar (oyuncu ara ara gelsin diye). Sakin Evi ve Pazar bütün üretimi artırır.
    /// Her gün bir hediye sandığı, kasaba seviyesi belli eşiklere gelince tek seferlik ödül.
    /// Unity'den bağımsızdır; zaman (unix saniye) ve gün numarası dışarıdan verilir.
    public class VillageSim
    {
        public const int MaxLevel = 5;
        public const float BaseStorageHours = 8, StoragePerLevel = 1;

        public static readonly Building[] Buildings =
        {
            new Building { id = 0, name = "Fırın",        effect = Effect.Coins,     baseCost = 50,  stars = 0,  rate = 12, color = "#E8833A", desc = "Taze ekmek: saatte altın getirir." },
            new Building { id = 1, name = "Sakin Evi",    effect = Effect.Residents, baseCost = 40,  stars = 0,  color = "#4FA3E8", desc = "Her seviye bir sakin: bütün üretim +%5." },
            new Building { id = 2, name = "Çiftlik",      effect = Effect.Coins,     baseCost = 120, stars = 6,  rate = 20, color = "#D9473F", desc = "Süt, yumurta, sebze: saatte daha çok altın." },
            new Building { id = 3, name = "Saat Kulesi",  effect = Effect.Storage,   baseCost = 150, stars = 10, color = "#8E7CC3", desc = "Altın daha uzun birikir: seviye başına +2 saat." },
            new Building { id = 4, name = "Değirmen",     effect = Effect.Coins,     baseCost = 220, stars = 15, rate = 32, color = "#C9A05A", desc = "Un öğütür, bol altın getirir." },
            new Building { id = 5, name = "Pazar",        effect = Effect.Market,    baseCost = 300, stars = 22, color = "#E05FA0", desc = "Tezgahlar kurulur: bütün üretim +%10." },
            new Building { id = 6, name = "Maden",        effect = Effect.Coins,     baseCost = 420, stars = 32, rate = 35, color = "#6F7A8A", desc = "Yerin altından altın çıkar." },
            new Building { id = 7, name = "Altın Çeşme",  effect = Effect.Coins,     baseCost = 800, stars = 50, rate = 45, color = "#F2C230", desc = "Kasabanın gözbebeği: en çok altın." },
        };

        /// Kasaba seviyesi bu eşiklere gelince bir kerelik ödül.
        public static readonly int[] Milestones = { 3, 6, 10, 15, 20, 25, 30, 35, 40 };
        public static int MilestoneReward(int m) => 60 + m * 25;

        public readonly int[] levels = new int[Buildings.Length];
        public long lastCollect;     // unix saniye
        public int chestDay = -1, milestonesClaimed;
        public int coins, stars;

        public VillageSim(int coins, int stars, string saved, long now)
        {
            this.coins = coins; this.stars = stars;
            lastCollect = now;
            Load(saved);
            // saat geri alındıysa üretim donmasın
            if (lastCollect > now + 60) lastCollect = now;
        }

        public int TownLevel => levels.Sum();

        // ---------- kasabanın oyunlara verdiği güçler ----------
        /// Fırın: bölümlerden kazanılan altın her seviyede +%5.
        public float CoinBonus => 0.05f * levels[0];
        /// Çiftlik 3. seviye: Silahşör'de fazladan 1 can.
        public int ExtraHearts => levels[2] >= 3 ? 1 : 0;
        /// Değirmen: Renkli Su'da her seviyede 1 bedava ipucu.
        public int ExtraHints => levels[4];
        /// Maden: boss ödülü her seviyede +%10.
        public float BossBonus => 0.10f * levels[6];
        /// Altın Çeşme: sandık ve günlük ödüller her seviyede +%10.
        public float ChestBonus => 0.10f * levels[7];

        /// Kahraman kostümleri: kasaba seviyesi bu eşiklere gelince açılır (Kenney karakter renkleri).
        public static readonly string[] Skins = { "beige", "green", "pink", "purple", "yellow" };
        public static readonly string[] SkinNames = { "Klasik", "Yeşil", "Pembe", "Mor", "Sarı" };
        public static readonly int[] SkinLevels = { 0, 5, 10, 20, 30 };
        public bool SkinOpen(int i) => TownLevel >= SkinLevels[i];

        /// Binanın oyunlara verdiği güç (bina kartında gösterilir).
        public static string Perk(int id, int lv) => id switch
        {
            0 => "Bölüm altını +%" + 5 * lv,
            2 => lv >= 3 ? "Silahşör'de +1 can" : "3. seviyede Silahşör'de +1 can",
            4 => "Renkli Su'da +" + lv + " bedava ipucu",
            6 => "Boss ödülü +%" + 10 * lv,
            7 => "Sandık ve günlük ödül +%" + 10 * lv,
            _ => "",
        };
        public int Residents => levels[1];
        public bool Unlocked(int id) => stars >= Buildings[id].stars;
        public bool Built(int id) => levels[id] > 0;

        /// Bir sonraki seviyenin bedeli; en yüksek seviyedeyse -1.
        public int Cost(int id)
        {
            int l = levels[id];
            if (l >= MaxLevel) return -1;
            return (int)Math.Round(Buildings[id].baseCost * Math.Pow(1.9, l) / 5.0) * 5;
        }

        public float Multiplier => 1f + 0.05f * Residents + 0.10f * levels[5];
        public float StorageHours => BaseStorageHours + StoragePerLevel * levels[3];

        /// Saatte üretilen altın.
        public float PerHour
        {
            get
            {
                float r = 0;
                for (int i = 0; i < Buildings.Length; i++) if (Buildings[i].effect == Effect.Coins) r += Buildings[i].rate * levels[i];
                return r * Multiplier;
            }
        }

        public float Capacity => PerHour * StorageHours;

        /// Toplanmayı bekleyen altın (depo dolunca artmaz).
        public int Pending(long now)
        {
            double hours = Math.Max(0, now - lastCollect) / 3600.0;
            return (int)Math.Floor(Math.Min(PerHour * hours, Capacity));
        }

        public float Fill(long now) => Capacity <= 0 ? 0 : Math.Min(1f, Pending(now) / Capacity);

        public int Collect(long now)
        {
            int p = Pending(now);
            coins += p;
            lastCollect = now;
            return p;
        }

        /// Neden yapılamıyor? Yapılabiliyorsa null.
        public string WhyNot(int id)
        {
            if (levels[id] >= MaxLevel) return "En yüksek seviyede";
            if (!Unlocked(id)) return Buildings[id].stars + " yıldızla açılır";
            if (coins < Cost(id)) return (Cost(id) - coins) + " altın eksik";
            return null;
        }

        /// Kurar ya da bir seviye geliştirir. Önce birikmiş altın kaybolmasın diye toplanır (üretim hızı değişeceği için).
        public bool Upgrade(int id, long now)
        {
            if (WhyNot(id) != null) return false;
            Collect(now);
            coins -= Cost(id);
            levels[id]++;
            return true;
        }

        public bool ChestReady(int today) => today > chestDay;   // saat geri alınınca yeniden açılmasın
        public int ChestReward => 30 + 12 * TownLevel;

        public int OpenChest(int today)
        {
            if (!ChestReady(today)) return 0;
            chestDay = today;
            coins += ChestReward;
            return ChestReward;
        }

        /// Hak edilmiş ama alınmamış kasaba seviyesi ödülü var mı?
        public bool MilestoneReady => milestonesClaimed < Milestones.Length && TownLevel >= Milestones[milestonesClaimed];
        public int NextMilestone => milestonesClaimed < Milestones.Length ? Milestones[milestonesClaimed] : -1;

        public int ClaimMilestone()
        {
            if (!MilestoneReady) return 0;
            int r = MilestoneReward(Milestones[milestonesClaimed]);
            milestonesClaimed++;
            coins += r;
            return r;
        }

        /// Menüdeki rozet için: toplanacak altın, sandık ya da ödül var mı?
        public int Alerts(long now, int today) => (Pending(now) >= 10 ? 1 : 0) + (ChestReady(today) ? 1 : 0) + (MilestoneReady ? 1 : 0);

        // biçim: "l0,l1,...,l7|lastCollect|chestDay|milestones"
        public string Serialize() =>
            string.Join(",", levels) + "|" + lastCollect.ToString(CultureInfo.InvariantCulture) + "|" + chestDay + "|" + milestonesClaimed;

        void Load(string s)
        {
            if (string.IsNullOrEmpty(s)) return;
            var p = s.Split('|');
            if (p.Length != 4) return;
            var ls = p[0].Split(',');
            if (ls.Length != levels.Length) return;
            var tmp = new int[levels.Length];
            for (int i = 0; i < ls.Length; i++)
                if (!int.TryParse(ls[i], out tmp[i]) || tmp[i] < 0 || tmp[i] > MaxLevel) return;
            if (!long.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var lc)) return;
            if (!int.TryParse(p[2], out var cd) || !int.TryParse(p[3], out var mc)) return;
            Array.Copy(tmp, levels, levels.Length);
            lastCollect = lc; chestDay = cd; milestonesClaimed = Math.Max(0, Math.Min(Milestones.Length, mc));
        }
    }
}
