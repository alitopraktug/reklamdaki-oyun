using System;
using System.Globalization;
using System.Linq;

namespace RO.Cars
{
    public enum Mode { Sprint, Drag, Chase, Coins, Park }
    public enum Part { Engine, Tires, Nitro }

    public class CarDef
    {
        public string name;
        public int price;
        public float speed, accel, grip;   // 0..1 arası taban değerler; geliştirmeler üstüne eklenir
        public string color;
    }

    public class EventDef
    {
        public int id, district;
        public string name;
        public Mode mode;
        public float difficulty;   // 0..1: rakip hızı, trafik yoğunluğu, polis sayısı
        public int reward;         // ilk 3 yıldızlı bitirişte tam ödül
    }

    /// Araba Dünyası'nın kalıcı tarafı: arabalar, geliştirmeler, boyalar, kariyer yarışları ve yıldızlar.
    /// Altın oyunun ortak altınıdır (Save.Coins); burada yalnızca harcanır ve kazanılır. Unity'den bağımsızdır.
    public class GarageSim
    {
        public const int MaxPart = 5;
        public static readonly string[] Districts = { "Şehir", "Çöl Otobanı", "Dağ Yolu" };
        public static readonly int[] DistrictStars = { 0, 8, 20 };
        public static readonly string[] PartNames = { "Motor", "Lastik", "Nitro" };
        public static readonly string[] PartDesc = { "En yüksek hız ve hızlanma", "Şerit değiştirme ve fren", "Nitro süresi ve gücü" };
        public static readonly string[] ModeNames = { "Sprint", "Drag", "Polis Kaçışı", "Altın Yolu", "Park Ustası" };
        public static readonly string[] ModeRules =
        {
            "3 rakiple yarış. Sola-sağa dokunup trafikten kaç, mavi nitroları topla. İlk gelen kazanır.",
            "İbre yeşile gelince vites at. Rakipten önce bitiş çizgisine ulaş.",
            "Polisler peşinde! Süre dolana kadar yakalanma; trafiğe çarparsan yavaşlarsın.",
            "Süre bitmeden yoldaki altınları topla, engellere çarpma.",
            "Araba hızlanarak gidiyor: doğru anda frene bas, çizgiye en yakın dur.",
        };

        public static readonly CarDef[] Cars =
        {
            new CarDef { name = "Minik",  price = 0,    speed = .30f, accel = .35f, grip = .40f, color = "#FFC83A" },
            new CarDef { name = "Sokak",  price = 400,  speed = .42f, accel = .42f, grip = .45f, color = "#3EA6FF" },
            new CarDef { name = "Spor",   price = 1200, speed = .55f, accel = .55f, grip = .55f, color = "#FF5A4E" },
            new CarDef { name = "Kas",    price = 2500, speed = .66f, accel = .70f, grip = .48f, color = "#9B5BFF" },
            new CarDef { name = "Süper",  price = 7000, speed = .78f, accel = .72f, grip = .68f, color = "#33D17A" },
            new CarDef { name = "Efsane", price = 14000, speed = .90f, accel = .85f, grip = .80f, color = "#F2F2F2" },
        };

        public static readonly string[] Paints = { "#FFC83A", "#FF5A4E", "#3EA6FF", "#33D17A", "#9B5BFF", "#FF7AC8", "#1E2233", "#F2F2F2", "#FF8A2B", "#2EE6D6" };
        public const int PaintPrice = 150;

        static EventDef E(int id, int d, string n, Mode m, float diff, int reward) => new EventDef { id = id, district = d, name = n, mode = m, difficulty = diff, reward = reward };

        public static readonly EventDef[] Events =
        {
            E(0,  0, "İlk Tur",          Mode.Sprint, .05f, 80),
            E(1,  0, "Işıklar Yandı",    Mode.Drag,   .10f, 100),
            E(2,  0, "Altın Sokak",      Mode.Coins,  .10f, 100),
            E(3,  0, "Dar Park",         Mode.Park,   .15f, 120),
            E(4,  0, "İlk Kaçış",        Mode.Chase,  .20f, 160),
            E(5,  1, "Kum Fırtınası",    Mode.Sprint, .35f, 180),
            E(6,  1, "Otoban Drag",      Mode.Drag,   .40f, 200),
            E(7,  1, "Serap Altınları",  Mode.Coins,  .40f, 200),
            E(8,  1, "Benzinlik Park",   Mode.Park,   .45f, 220),
            E(9,  1, "Çöl Takibi",       Mode.Chase,  .50f, 300),
            E(10, 2, "Viraj Yarışı",     Mode.Sprint, .65f, 320),
            E(11, 2, "Dağda Drag",         Mode.Drag,   .70f, 340),
            E(12, 2, "Zirve Altınları",  Mode.Coins,  .70f, 340),
            E(13, 2, "Uçurumda Park",      Mode.Park,   .80f, 380),
            E(14, 2, "Büyük Kaçış",      Mode.Chase,  .90f, 520),
        };

        public int owned = 1;            // bit maskesi: hangi arabalar alındı (Minik baştan)
        public int car;                  // seçili araba
        public readonly int[,] parts = new int[Cars.Length, 3];
        public readonly int[] paint = new int[Cars.Length];
        public int paintsOwned = 1;      // bit maskesi: hangi boyalar alındı (ilk boya baştan)
        public readonly int[] stars = new int[Events.Length];
        public int coins;

        public GarageSim(int coins, string saved)
        {
            this.coins = coins;
            for (int i = 0; i < Cars.Length; i++) paint[i] = Array.IndexOf(Paints, Cars[i].color) is var k && k >= 0 ? k : 0;
            paintsOwned = 0;
            foreach (var c in Cars) { int k = Array.IndexOf(Paints, c.color); if (k >= 0) paintsOwned |= 1 << k; }
            Load(saved);
        }

        /// Her bölgenin son yarışı boss yarışıdır (Polis Kaçışı); ödülü en büyüktür.
        public static bool IsBoss(int e) => e % 5 == 4;

        public static readonly int[] DistrictBonus = { 300, 600, 1000 };
        public bool DistrictDone(int d) => Events.Where(x => x.district == d).All(x => stars[x.id] > 0);

        public bool Owns(int c) => (owned & (1 << c)) != 0;
        public int TotalStars => stars.Sum();
        public bool DistrictOpen(int d) => TotalStars >= DistrictStars[d];
        public bool EventOpen(int e) => DistrictOpen(Events[e].district) && (e == 0 || Events[e].district != Events[e - 1].district || stars[e - 1] > 0 || stars[e] > 0);

        public int PartCost(int p) => parts[car, p] >= MaxPart ? -1 : (int)(Math.Round(60 * Math.Pow(1.8, parts[car, p]) * (1 + car * 0.6) / 10.0) * 10);

        /// Seçili arabanın gerçek değerleri (0..1+): taban + geliştirme.
        public float Speed => Cars[car].speed + parts[car, 0] * 0.035f;
        public float Accel => Cars[car].accel + parts[car, 0] * 0.03f;
        public float Grip => Cars[car].grip + parts[car, 1] * 0.06f;
        public float NitroPower => 0.25f + parts[car, 2] * 0.06f;
        public float Rating => (Speed + Accel + Grip + NitroPower) / 4f;

        public string BuyCar(int c)
        {
            if (Owns(c)) { car = c; return null; }
            if (coins < Cars[c].price) return (Cars[c].price - coins) + " altın eksik";
            coins -= Cars[c].price;
            owned |= 1 << c;
            car = c;
            return null;
        }

        public string Upgrade(int p)
        {
            int cost = PartCost(p);
            if (cost < 0) return "En yüksek seviye";
            if (coins < cost) return (cost - coins) + " altın eksik";
            coins -= cost;
            parts[car, p]++;
            return null;
        }

        public bool PaintOwned(int k) => (paintsOwned & (1 << k)) != 0;

        public string Paint(int k)
        {
            if (!PaintOwned(k))
            {
                if (coins < PaintPrice) return (PaintPrice - coins) + " altın eksik";
                coins -= PaintPrice;
                paintsOwned |= 1 << k;
            }
            paint[car] = k;
            return null;
        }

        /// Yarış bitti: yıldızı kaydet, altını ver. İlk kez kazanılan her yıldız ödülün üçte biri; tekrarlar küçük harçlık.
        public int Finish(int e, int s)
        {
            s = Math.Max(0, Math.Min(3, s));
            int before = stars[e];
            int reward = Events[e].reward;
            int got = s > before ? reward * (s - before) / 3 : 0;
            if (s > 0) got += 15 + reward / 6;
            // bölgenin bütün yarışlarını ilk kez yıldızla bitirince bölge ödülü
            int d = Events[e].district;
            bool doneBefore = DistrictDone(d);
            stars[e] = Math.Max(before, s);
            if (!doneBefore && DistrictDone(d)) got += DistrictBonus[d];
            stars[e] = Math.Max(before, s);
            coins += got;
            return got;
        }

        // biçim: owned|car|parts(18 sayı)|paint(6)|paintsOwned|stars(15)
        public string Serialize()
        {
            var p = new int[Cars.Length * 3];
            for (int c = 0; c < Cars.Length; c++) for (int k = 0; k < 3; k++) p[c * 3 + k] = parts[c, k];
            return owned + "|" + car + "|" + string.Join(",", p) + "|" + string.Join(",", paint) + "|" + paintsOwned + "|" + string.Join(",", stars);
        }

        void Load(string s)
        {
            if (string.IsNullOrEmpty(s)) return;
            var f = s.Split('|');
            if (f.Length != 6) return;
            int[] Ints(string x, int n) { var a = x.Split(','); if (a.Length != n) return null; var r = new int[n]; for (int i = 0; i < n; i++) if (!int.TryParse(a[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out r[i])) return null; return r; }
            var pr = Ints(f[2], Cars.Length * 3); var pa = Ints(f[3], Cars.Length); var st = Ints(f[5], Events.Length);
            if (pr == null || pa == null || st == null || !int.TryParse(f[0], out var ow) || !int.TryParse(f[1], out var c) || !int.TryParse(f[4], out var po)) return;
            owned = ow | 1; car = Owns(c) ? c : 0; paintsOwned = po;
            for (int i = 0; i < Cars.Length; i++) { for (int k = 0; k < 3; k++) parts[i, k] = Math.Max(0, Math.Min(MaxPart, pr[i * 3 + k])); paint[i] = Math.Max(0, Math.Min(Paints.Length - 1, pa[i])); }
            for (int i = 0; i < Events.Length; i++) stars[i] = Math.Max(0, Math.Min(3, st[i]));
        }
    }
}
