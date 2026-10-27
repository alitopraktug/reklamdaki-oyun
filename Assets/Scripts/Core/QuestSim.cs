using System;
using System.Linq;

namespace RO
{
    /// Günlük 3 görev: her gün, gün numarasından türeyen aynı üç görev gelir (her oyuncuda aynı).
    /// Görev ilerlemesi olaylarla artar (bölüm kazan, yarış kazan, kasabadan topla...). Her görev 60 altın,
    /// üçü de bitince 150 altın daha. Unity'den bağımsızdır; gün numarası dışarıdan gelir.
    public class QuestSim
    {
        public enum Kind { WinLevels, WinGame, BeatBoss, Collect, EarnStars, PlayParty }

        public class Quest { public Kind kind; public string game; public int goal; public string text; }

        public const int Reward = 60, AllBonus = 150;
        static readonly string[] Games = { "pin", "run", "shoot", "sort", "bee" };
        // bulunma ekiyle (Türkçe ses uyumu oyun adına göre)
        static readonly string[] GameIn = { "Pim Çek'te", "Ordu Koşusu'nda", "Silahşör'de", "Renkli Su'da", "Arı Kalkanı'nda" };

        public int day = -1;
        public readonly int[] progress = new int[3];
        public int claimed;               // bit maskesi; bit 3 = hepsi bonusu
        public Quest[] quests = new Quest[3];

        public QuestSim(int day, string saved) { Load(saved); Roll(day); }

        /// Gün değiştiyse yeni görevler, ilerleme sıfır.
        public void Roll(int today)
        {
            // yalnızca ileri giden gün yeniler (saat geri alınınca ödüller tekrar açılmasın)
            if (today < day) day = today;   // saat geri alındıysa görevler günlerce kilitlenmesin
            if (today > day) { day = today; Array.Clear(progress, 0, 3); claimed = 0; }
            quests = For(today);
        }

        public static Quest[] For(int day)
        {
            var r = new Random(day * 7919 + 17);
            int g1 = r.Next(Games.Length), g2 = (g1 + 1 + r.Next(Games.Length - 1)) % Games.Length;
            Quest Q(Kind k, int goal, string text, string game = null) => new Quest { kind = k, goal = goal, text = text, game = game };
            var pool = new[]
            {
                Q(Kind.WinGame, 2, GameIn[g1] + " 2 bölüm kazan", Games[g1]),
                Q(Kind.WinGame, 2, GameIn[g2] + " 2 bölüm kazan", Games[g2]),
                Q(Kind.WinLevels, 4, "Herhangi bir oyunda 4 bölüm kazan"),
                Q(Kind.EarnStars, 6, "6 yıldız topla"),
                Q(Kind.EarnStars, 10, "10 yıldız topla"),
                Q(Kind.Collect, 1, "Kasabam'dan altın topla"),
                Q(Kind.PlayParty, 1, "Arkadaşlarınla 1 parti oyunu oyna"),
                Q(Kind.BeatBoss, 1, "Bir boss yen"),
            };
            // ilki her zaman belli bir oyunda bölüm görevi; diğer ikisi kalanlardan karışık
            var rest = Enumerable.Range(2, pool.Length - 2).OrderBy(_ => r.Next()).Take(2).ToArray();
            return new[] { pool[r.Next(2)], pool[rest[0]], pool[rest[1]] };
        }

        /// Olay bildirimi: ilgili görevlerin ilerlemesi artar (hedefi aşmaz).
        public void Event(Kind kind, int amount = 1, string game = null)
        {
            for (int i = 0; i < 3; i++)
            {
                var q = quests[i];
                bool match = q.kind == kind || (q.kind == Kind.WinLevels && kind == Kind.WinGame);
                if (!match) continue;
                if (q.kind == Kind.WinGame && q.game != game) continue;
                progress[i] = Math.Min(q.goal, progress[i] + amount);
            }
        }

        public bool Done(int i) => progress[i] >= quests[i].goal;
        public bool Claimed(int i) => (claimed & (1 << i)) != 0;
        public bool CanClaim(int i) => Done(i) && !Claimed(i);
        public bool AllDone => Enumerable.Range(0, 3).All(Claimed);
        public bool CanClaimBonus => AllDone && (claimed & 8) == 0;

        public int Claim(int i)
        {
            if (!CanClaim(i)) return 0;
            claimed |= 1 << i;
            return Reward;
        }

        public int ClaimBonus()
        {
            if (!CanClaimBonus) return 0;
            claimed |= 8;
            return AllBonus;
        }

        public int Ready => Enumerable.Range(0, 3).Count(CanClaim) + (CanClaimBonus ? 1 : 0);

        // biçim: gün|p0,p1,p2|claimed
        public string Serialize() => day + "|" + string.Join(",", progress) + "|" + claimed;

        void Load(string s)
        {
            if (string.IsNullOrEmpty(s)) return;
            var f = s.Split('|');
            if (f.Length != 3 || !int.TryParse(f[0], out var d) || !int.TryParse(f[2], out var c)) return;
            var p = f[1].Split(',');
            if (p.Length != 3) return;
            for (int i = 0; i < 3; i++) if (!int.TryParse(p[i], out progress[i])) { Array.Clear(progress, 0, 3); return; }
            day = d; claimed = c;
        }
    }
}
