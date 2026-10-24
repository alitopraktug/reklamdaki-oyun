using System;
using System.Collections.Generic;
using System.Linq;

namespace RO.Town
{
    public class Block
    {
        public byte id;
        public string name, sprite;
        public int cost, stars;   // altın bedeli ve açılması için gereken toplam yıldız
        public bool plant;
    }

    public class Quest
    {
        public string id, title;
        public int reward, goal;
        public Func<TownSim, int> progress;
    }

    /// Kasabanı Kur: yandan görünen blok dünyası. Bloklar altınla konur, silinince yarısı geri gelir;
    /// yeni blok türleri diğer oyunlarda toplanan yıldızlarla açılır; görevler altın ve yeni sakin kazandırır.
    /// Izgara: x sağa, y yukarı; y=0..GroundTop-1 hazır zemindir ve silinemez.
    public class TownSim
    {
        public const int W = 64, H = 26, GroundTop = 4;

        public static readonly Block[] Blocks =
        {
            null,
            new Block { id = 1,  name = "Çimen",      sprite = "terrain_grass_block_top",    cost = 1, stars = 0 },
            new Block { id = 2,  name = "Toprak",     sprite = "terrain_grass_block_center", cost = 1, stars = 0 },
            new Block { id = 3,  name = "Kum",        sprite = "terrain_sand_block",         cost = 1, stars = 3 },
            new Block { id = 4,  name = "Taş",        sprite = "terrain_stone_block",        cost = 2, stars = 3 },
            new Block { id = 5,  name = "Tahta",      sprite = "block_planks",               cost = 2, stars = 6 },
            new Block { id = 6,  name = "Tuğla",      sprite = "bricks_brown",               cost = 2, stars = 8 },
            new Block { id = 7,  name = "Gri Tuğla",  sprite = "bricks_grey",                cost = 2, stars = 12 },
            new Block { id = 8,  name = "Kapı",       sprite = "door_closed",                cost = 4, stars = 10 },
            new Block { id = 9,  name = "Merdiven",   sprite = "ladder_middle",              cost = 2, stars = 14 },
            new Block { id = 10, name = "Çalı",       sprite = "bush",                       cost = 2, stars = 0, plant = true },
            new Block { id = 11, name = "Mantar",     sprite = "mushroom_red",               cost = 2, stars = 5, plant = true },
            new Block { id = 12, name = "Çiçek Otu",  sprite = "grass_purple",               cost = 2, stars = 16, plant = true },
            new Block { id = 13, name = "Çit",        sprite = "fence",                      cost = 2, stars = 18 },
            new Block { id = 14, name = "Kırmızı",    sprite = "block_red",                  cost = 3, stars = 20 },
            new Block { id = 15, name = "Mavi",       sprite = "block_blue",                 cost = 3, stars = 20 },
            new Block { id = 16, name = "Yeşil",      sprite = "block_green",                cost = 3, stars = 24 },
            new Block { id = 17, name = "Sarı",       sprite = "block_yellow",               cost = 3, stars = 24 },
            new Block { id = 18, name = "Kar",        sprite = "terrain_snow_block",         cost = 3, stars = 30 },
            new Block { id = 19, name = "Mor Kaya",   sprite = "terrain_purple_block",       cost = 3, stars = 34 },
            new Block { id = 20, name = "Bayrak",     sprite = "flag_red_a",                 cost = 6, stars = 38 },
            new Block { id = 21, name = "Altın Blok", sprite = "block_coin",                 cost = 5, stars = 45 },
            new Block { id = 22, name = "Kütük Köprü",sprite = "bridge_logs",                cost = 3, stars = 50 },
        };

        public static readonly Quest[] Quests =
        {
            new Quest { id = "first",  title = "İlk bloğunu koy",            goal = 1,   reward = 20,  progress = s => s.placedTotal },
            new Quest { id = "door",   title = "Bir kapı tak",               goal = 1,   reward = 40,  progress = s => s.Count(8) },
            new Quest { id = "garden", title = "6 bitki dik",                goal = 6,   reward = 50,  progress = s => s.Plants },
            new Quest { id = "mix",    title = "5 farklı blok kullan",       goal = 5,   reward = 60,  progress = s => s.Kinds },
            new Quest { id = "wall",   title = "30 blok koy",                goal = 30,  reward = 60,  progress = s => s.placedTotal },
            new Quest { id = "tower",  title = "10 blok yüksek kule yap",    goal = 10,  reward = 80,  progress = s => s.TallestColumn },
            new Quest { id = "bridge", title = "Havada 12 blokluk köprü kur", goal = 12, reward = 90,  progress = s => s.LongestBridge },
            new Quest { id = "gold",   title = "3 altın blok koy",           goal = 3,   reward = 70,  progress = s => s.Count(21) },
            new Quest { id = "build",  title = "150 blok koy",               goal = 150, reward = 150, progress = s => s.placedTotal },
            new Quest { id = "castle", title = "8 blokluk 3 kule yap",       goal = 3,   reward = 200, progress = s => s.TowersAtLeast(8) },
        };

        public readonly byte[] grid = new byte[W * H];
        public int coins, stars, placedTotal;
        public readonly HashSet<string> claimed = new HashSet<string>();

        public TownSim(int coins, int stars, string saved)
        {
            this.coins = coins; this.stars = stars;
            for (int x = 0; x < W; x++)
            for (int y = 0; y < GroundTop; y++)
                grid[y * W + x] = (byte)(y == GroundTop - 1 ? 1 : 2);
            Load(saved);
        }

        public byte At(int x, int y) => x < 0 || y < 0 || x >= W || y >= H ? (byte)0 : grid[y * W + x];
        public static Block B(int id) => id > 0 && id < Blocks.Length ? Blocks[id] : null;
        public bool Unlocked(int id) => B(id) != null && stars >= B(id).stars;

        public string WhyNot(int x, int y, int id)
        {
            var b = B(id);
            if (b == null) return "Blok seç";
            if (x < 0 || x >= W || y < GroundTop || y >= H) return "Buraya konmaz";
            if (!Unlocked(id)) return b.stars + " yıldızla açılır";
            if (At(x, y) != 0) return "Dolu";
            if (b.plant && At(x, y - 1) == 0) return "Bitki yere dikilir";
            if (coins < b.cost) return "Altın yetmiyor";
            return null;
        }

        public bool Place(int x, int y, int id)
        {
            if (WhyNot(x, y, id) != null) return false;
            coins -= B(id).cost;
            grid[y * W + x] = (byte)id;
            placedTotal++;
            return true;
        }

        /// Siler; bedelin yarısı (aşağı yuvarlanmış, en az 0) geri verilir. Üstündeki bitki de düşer.
        public int Erase(int x, int y)
        {
            if (y < GroundTop || At(x, y) == 0) return -1;
            int refund = B(At(x, y)).cost / 2;
            grid[y * W + x] = 0;
            coins += refund;
            var above = B(At(x, y + 1));
            if (above != null && above.plant) { grid[(y + 1) * W + x] = 0; coins += above.cost / 2; refund += above.cost / 2; }
            return refund;
        }

        // ---------- görev ölçümleri (zemin hariç) ----------

        public int Count(int id) { int n = 0; for (int i = GroundTop * W; i < grid.Length; i++) if (grid[i] == id) n++; return n; }
        public int Plants { get { int n = 0; for (int i = GroundTop * W; i < grid.Length; i++) if (B(grid[i])?.plant == true) n++; return n; } }
        public int Kinds => grid.Skip(GroundTop * W).Where(v => v != 0).Distinct().Count();

        int Column(int x)
        {
            int best = 0, run = 0;
            for (int y = GroundTop; y < H; y++)
            {
                var b = B(At(x, y));
                if (b != null && !b.plant) { run++; best = Math.Max(best, run); } else run = 0;
            }
            return best;
        }

        public int TallestColumn { get { int m = 0; for (int x = 0; x < W; x++) m = Math.Max(m, Column(x)); return m; } }

        /// Birbirine değmeyen (aralarında en az bir boş sütun olan) en az h yüksekliğinde kule sayısı.
        public int TowersAtLeast(int h)
        {
            int n = 0;
            bool inTower = false;
            for (int x = 0; x < W; x++)
            {
                bool tall = Column(x) >= h;
                if (tall && !inTower) n++;
                inTower = tall;
            }
            return n;
        }

        /// Altı boş olan (zeminden en az bir blok yukarıda) en uzun yatay blok dizisi.
        public int LongestBridge
        {
            get
            {
                int best = 0;
                for (int y = GroundTop + 1; y < H; y++)
                {
                    int run = 0;
                    for (int x = 0; x < W; x++)
                    {
                        var b = B(At(x, y));
                        bool ok = b != null && !b.plant && At(x, y - 1) == 0;
                        bool solid = b != null && !b.plant;
                        if (ok || (solid && run > 0 && At(x, y - 1) == 0)) { run++; best = Math.Max(best, run); }
                        else run = 0;
                    }
                }
                return best;
            }
        }

        public int Progress(Quest q) => Math.Min(q.goal, q.progress(this));
        public bool Done(Quest q) => Progress(q) >= q.goal;
        public int Claimable => Quests.Count(q => Done(q) && !claimed.Contains(q.id));

        public bool Claim(Quest q)
        {
            if (!Done(q) || claimed.Contains(q.id)) return false;
            claimed.Add(q.id);
            coins += q.reward;
            return true;
        }

        public int Residents => claimed.Count;

        // ---------- kayıt ----------

        public string Serialize()
        {
            var bytes = new List<byte>();
            bytes.AddRange(BitConverter.GetBytes(placedTotal));
            bytes.AddRange(grid);
            return Convert.ToBase64String(bytes.ToArray()) + "|" + string.Join(",", claimed);
        }

        void Load(string s)
        {
            if (string.IsNullOrEmpty(s)) return;
            try
            {
                var parts = s.Split('|');
                var bytes = Convert.FromBase64String(parts[0]);
                if (bytes.Length != 4 + W * H) return;
                placedTotal = BitConverter.ToInt32(bytes, 0);
                for (int i = 0; i < W * H; i++) grid[i] = B(bytes[4 + i]) != null ? bytes[4 + i] : (byte)0;
                for (int x = 0; x < W; x++)
                for (int y = 0; y < GroundTop; y++)
                    grid[y * W + x] = (byte)(y == GroundTop - 1 ? 1 : 2);
                if (parts.Length > 1)
                    foreach (var id in parts[1].Split(','))
                        if (Quests.Any(q => q.id == id)) claimed.Add(id);
            }
            catch (FormatException) { }
        }
    }
}
