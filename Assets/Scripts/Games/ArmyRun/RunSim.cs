using System;
using System.Collections.Generic;

namespace RO.Run
{
    public enum Op { Add, Sub, Mul, Div }

    public class Gate
    {
        public Op op;
        public int v;
        public bool Good => op == Op.Add || op == Op.Mul;
        public string Label => (op == Op.Add ? "+" : op == Op.Sub ? "−" : op == Op.Mul ? "×" : "÷") + v;

        public int Apply(int c)
        {
            switch (op)
            {
                case Op.Add: return c + v;
                case Op.Sub: return c - v;
                case Op.Mul: return c * v;
                default: return (int)Math.Ceiling(c / (double)v);
            }
        }
    }

    public class Item
    {
        public bool isGate;
        public float z;
        public Gate l, r;  // kapı
        public float x, w; // düşman kalabalığı: yol ekseninde konum (-1..1) ve genişlik
        public int n;
        public bool done, hit;
    }

    public enum RunState { Ready, Run, Boss, End }

    /// Ordu Koşusu'nun kuralları. Görünümden bağımsızdır; editörde başsız test edilir.
    /// px: oyuncunun yol üzerindeki yeri, -1 sol kenar, +1 sağ kenar.
    public class RunSim
    {
        public const float Speed = 9.5f;
        public readonly int level, start;
        public readonly float end;
        public readonly List<Item> items;
        public int count, boss, bossMax;
        public float dist, px;
        public RunState state = RunState.Ready;
        float bt;

        public event Action<Item, Gate, bool> GatePassed;
        public event Action<Item> EnemyHit;
        public event Action BossTick, Won;
        public event Action<string> Lost;

        public RunSim(int level, int start, int boss, float end, List<Item> items)
        {
            this.level = level; this.start = start; this.end = end; this.items = items;
            count = start; this.boss = bossMax = boss;
        }

        public void Begin() { if (state == RunState.Ready) state = RunState.Run; }

        public void Step(float dt)
        {
            if (state == RunState.Run)
            {
                dist += Speed * dt;
                foreach (var it in items)
                {
                    if (it.done) continue;
                    float d = it.z - dist;
                    if (it.isGate && d <= 0)
                    {
                        it.done = true;
                        var g = px < 0 ? it.l : it.r;
                        int before = count;
                        count = g.Apply(count);
                        GatePassed?.Invoke(it, g, count >= before);
                    }
                    else if (!it.isGate && d <= 0.2f)
                    {
                        it.done = true;
                        if (Math.Abs(px - it.x) < it.w) { it.hit = true; count -= it.n; EnemyHit?.Invoke(it); }
                    }
                }
                peak = Math.Max(peak, count);
                if (count <= 0) { count = 0; End(false, "Ordun eridi. Kırmızı kapılardan ve kalabalıklardan uzak dur."); return; }
                if (end - dist <= 1.4f) { state = RunState.Boss; bt = 0; preFight = count; }
            }
            else if (state == RunState.Boss)
            {
                bt += dt;
                while (bt >= 0.05f && state == RunState.Boss)
                {
                    bt -= 0.05f;
                    int s = Math.Max(1, (int)Math.Ceiling(Math.Min(count, boss) / 25.0));
                    count -= s; boss -= s;
                    BossTick?.Invoke();
                    if (boss <= 0 && count > 0) { boss = 0; End(true, null); }
                    else if (count <= 0) { count = 0; End(false, "Dev daha güçlüydü. Daha büyük bir orduyla gel."); }
                }
            }
        }

        /// Dev savaşında ekrana dokunmak deve ek vuruş yapar (en çok canının %20'si kadar): savaş seyirlik kalmasın.
        public int tapDamage;
        public bool BossTap()
        {
            if (state != RunState.Boss || boss <= 0) return false;
            int cap = bossMax / 5;
            if (tapDamage >= cap) return false;
            int d = Math.Min(Math.Max(1, bossMax / 150), cap - tapDamage);
            tapDamage += d;
            boss -= d;
            BossTick?.Invoke();
            if (boss <= 0) { boss = 0; End(true, null); }
            return true;
        }

        /// En iyi oyunla devin önüne gelinebilecek ordu (RunLevels.Create hesaplar) ve oyuncunun gerçekte getirdiği.
        public int par = 1, preFight;

        /// Devin önüne getirilen ordunun en iyi olası orduya oranına göre 1-3 yıldız; reklamla devam edildiyse en çok 2.
        public int Stars => Math.Min(revived ? 2 : 3, preFight >= par * 0.9f ? 3 : preFight >= par * 0.7f ? 2 : 1);

        /// Kaybedilen an: koşuda mı, devin karşısında mı? Reklamla devam bunu kullanır.
        public RunState lostAt = RunState.Ready;
        public bool revived;
        int peak;

        void End(bool win, string msg)
        {
            if (!win) lostAt = state;
            state = RunState.End;
            if (win) Won?.Invoke(); else Lost?.Invoke(msg);
        }

        public bool CanRevive => state == RunState.End && count <= 0 && lostAt != RunState.Ready;

        /// Reklamla kaldığın yerden devam: koşuda ordu o ana kadarki en büyük hâline döner ve hemen önündeki
        /// kalabalık zararsız geçer; devin karşısında ise ordu devi yenecek kadar toparlanır.
        public void Revive()
        {
            if (!CanRevive) return;
            if (lostAt == RunState.Boss)
            {
                count = Math.Max(start, Math.Max(preFight, boss + boss / 5 + 1));
                bt = 0;
            }
            else
            {
                count = Math.Max(start, peak);
                foreach (var it in items) if (!it.done && !it.isGate && it.z - dist < 3f) it.done = true;
            }
            state = lostAt;
            lostAt = RunState.Ready;
            revived = true;
        }

        /// En iyi yolu seçen otomatik pilot (test ve tanıtım için).
        public float AutoSteer()
        {
            foreach (var it in items)
            {
                if (it.done) continue;
                if (it.isGate) return it.l.Apply(count) >= it.r.Apply(count) ? -0.5f : 0.5f;
                return it.w > 1 ? 0 : (it.x > 0 ? -0.5f : 0.5f);
            }
            return 0;
        }
    }

    public static class RunLevels
    {
        static Item G(float z, char lo, int lv, char ro, int rv) => new Item { isGate = true, z = z, l = new Gate { op = O(lo), v = lv }, r = new Gate { op = O(ro), v = rv } };
        static Item F(float z, float x, int n, float w) => new Item { z = z, x = x, n = n, w = w };
        static Op O(char c) => c == '+' ? Op.Add : c == '-' ? Op.Sub : c == 'x' ? Op.Mul : Op.Div;

        static readonly Func<RunSim>[] Defs =
        {
            () => new RunSim(0, 5, 40, 66, new List<Item> { G(8,'+',5,'x',2), G(16,'-',3,'+',12), F(24,-0.45f,8,0.5f), G(32,'x',3,'+',20), G(40,'/',2,'+',15), F(48,0.45f,15,0.5f), G(56,'+',25,'x',2) }),
            () => new RunSim(1, 3, 100, 70, new List<Item> { G(8,'x',3,'+',4), F(16,0,5,1.2f), G(22,'+',10,'-',2), G(30,'x',2,'/',2), F(38,-0.45f,20,0.5f), G(44,'-',10,'x',3), F(52,0,30,1.2f), G(60,'+',30,'x',2) }),
            () => new RunSim(2, 4, 200, 78, new List<Item> { G(8,'+',6,'x',2), G(14,'x',2,'+',5), F(20,0,8,1.2f), G(26,'x',3,'+',20), G(32,'-',15,'+',10), F(38,0.45f,40,0.5f), G(44,'x',2,'/',3), F(50,0,25,1.2f), G(56,'+',40,'x',2), G(62,'/',2,'x',2), F(68,0,30,1.2f) }),
            () => new RunSim(3, 5, 110, 68, new List<Item> { G(8,'x',2,'+',8), F(14,0.45f,10,0.5f), G(20,'-',5,'x',2), G(28,'+',15,'/',2), F(34,0,12,1.2f), G(40,'x',3,'-',10), F(46,-0.45f,30,0.5f), G(52,'+',20,'x',2), F(58,0,40,1.2f) }),
            () => new RunSim(4, 2, 140, 76, new List<Item> { G(8,'+',8,'x',3), G(14,'x',2,'+',5), F(20,-0.45f,15,0.5f), F(24,0.45f,15,0.5f), G(30,'x',3,'-',8), F(36,0,20,1.2f), G(42,'/',2,'x',2), G(48,'+',30,'-',20), F(54,0.45f,50,0.5f), G(60,'x',2,'+',50), F(66,0,60,1.2f) }),
            () => new RunSim(5, 6, 300, 82, new List<Item> { G(8,'x',2,'+',4), F(13,0,6,1.2f), G(18,'+',14,'x',3), G(24,'x',3,'+',25), F(30,-0.45f,25,0.5f), G(36,'-',20,'/',2), G(42,'x',4,'+',60), F(48,0,50,1.2f), G(54,'/',2,'x',2), F(60,0.45f,80,0.5f), G(66,'+',80,'x',2), F(72,0,100,1.2f) }),
            () => new RunSim(6, 3, 250, 82, new List<Item> { G(8,'x',3,'x',2), G(14,'+',7,'-',4), F(20,0,6,1.2f), G(26,'x',4,'+',30), F(32,-0.45f,20,0.5f), F(36,0.45f,20,0.5f), G(42,'+',35,'x',2), G(48,'-',30,'/',4), F(54,0,25,1.2f), G(60,'x',5,'+',100), G(66,'x',3,'/',2), F(72,0,90,1.2f) }),
            () => new RunSim(7, 1, 900, 98, new List<Item> { G(8,'+',9,'x',5), G(14,'x',3,'+',15), F(20,-0.45f,20,0.5f), F(24,0.45f,20,0.5f), G(30,'x',2,'+',50), F(36,0,30,1.2f), G(42,'-',25,'x',4), F(48,-0.45f,120,0.5f), G(54,'/',2,'+',100), F(60,0,80,1.2f), G(66,'x',3,'-',100), F(72,0.45f,300,0.5f), F(76,-0.45f,300,0.5f), G(82,'+',150,'x',2), F(88,0,250,1.2f) }),
        };

        public const int Total = 30;
        public static int Count => Total;
        public static RunSim Create(int level)
        {
            var sim = Make(level);
            // en iyi oyunla devin önüne kaç askerle gelinebileceği: yıldızların ölçütü
            var probe = Make(level);
            probe.Begin();
            for (int i = 0; i < 60 * 60 && probe.state == RunState.Run; i++) { probe.px = probe.AutoSteer(); probe.Step(1f / 60f); }
            sim.par = Math.Max(1, probe.count);
            return sim;
        }

        static RunSim Make(int level)
        {
            if (level < Defs.Length) return Defs[level]();
            if (level % 10 != 9) return Generate(level, 0);
            // dev boss bölümü: bir önceki bölümün devinden en az 1.4 kat güçlü olan ilk düzen seçilir
            int prev = Make(level - 1).bossMax;
            RunSim best = null;
            for (int salt = 0; salt < 40; salt++)
            {
                var g = Generate(level, salt);
                if (g.bossMax >= prev * 1.4f) return g;
                if (best == null || g.bossMax > best.bossMax) best = g;
            }
            return best;
        }

        /// 9-20. bölümler: tohumdan üretilir. Üretici en iyi oyuncuyu adım adım takip eder;
        /// böylece her kapı o anki ordu büyüklüğüne göre anlamlı bir seçim olur ve dev, en iyi sonucun belli bir oranına ayarlanır.
        static RunSim Generate(int level, int salt)
        {
            var r = new System.Random(level * 7349 + 11 + salt * 104729);
            int k = level - Defs.Length;                 // 0..11
            bool giant = level % 10 == 9;   // dev boss bölümü: daha uzun yol, daha büyük ordu, daha güçlü dev
            float end = (90 + k * 5) * (giant ? 1.35f : 1f);
            int c = 3 + r.Next(5);
            int start = c;
            var items = new List<Item>();
            bool lastFull = false;
            for (float z = 8; z < end - 7; z += 7f + (float)r.NextDouble() * 2f)   // kapı yazısını okumaya zaman kalsın
            {
                double roll = r.NextDouble();
                if (roll < 0.58 || items.Count == 0)
                {
                    // kapı: bir iyi bir kötü, ya da (bazen) iki iyi seçenek arasında karar
                    Gate good = Good(c, r), other;
                    if (r.NextDouble() < 0.3 + k * 0.02) { other = Good(c, r); if (other.Apply(c) == good.Apply(c)) other.v += 3; }
                    else other = Bad(c, r);
                    bool leftGood = r.NextDouble() < 0.5;
                    var it = new Item { isGate = true, z = z, l = leftGood ? good : other, r = leftGood ? other : good };
                    items.Add(it);
                    c = Math.Max(it.l.Apply(c), it.r.Apply(c));
                    lastFull = false;
                }
                else if (roll < 0.82 || lastFull)
                {
                    // kaçılabilir kalabalık: tembel oyuncuyu cezalandırır
                    float x = r.NextDouble() < 0.5 ? -0.45f : 0.45f;
                    items.Add(new Item { z = z, x = x, n = Math.Max(5, (int)(c * (0.45 + r.NextDouble() * 0.3))), w = 0.5f });
                    lastFull = false;
                }
                else
                {
                    // kaçılamaz duvar: herkes bir bedel öder
                    int n = Math.Max(3, (int)(c * (0.18 + r.NextDouble() * 0.15)));
                    items.Add(new Item { z = z, x = 0, n = n, w = 1.2f });
                    c -= n;
                    lastFull = true;
                }
            }
            float ratio = 0.6f + 0.26f * k / (Total - Defs.Length - 1f) + (giant ? 0.05f : 0);   // 0.60 → 0.86 (+0.05 devde)
            int boss = Math.Max(20, (int)(c * ratio));
            return new RunSim(level, start, boss, end, items);
        }

        static Gate Good(int c, System.Random r)
        {
            if (c < 60 && r.NextDouble() < 0.55) return new Gate { op = Op.Mul, v = 2 + (r.NextDouble() < 0.3 ? 1 : 0) };
            // büyük orduda da arada bir çarpan: reklamdaki "ekran dolar" anı (2000 askere kadar)
            if (c >= 150 && c < 2000 && r.NextDouble() < 0.2) return new Gate { op = Op.Mul, v = 2 + (r.NextDouble() < 0.3 ? 1 : 0) };
            if (c >= 150) return new Gate { op = Op.Add, v = Round(c * (0.15 + r.NextDouble() * 0.25)) };
            if (r.NextDouble() < 0.4) return new Gate { op = Op.Mul, v = 2 };
            return new Gate { op = Op.Add, v = Round(5 + c * (0.3 + r.NextDouble() * 0.5)) };
        }

        static Gate Bad(int c, System.Random r)
        {
            if (c > 8 && r.NextDouble() < 0.35) return new Gate { op = Op.Div, v = 2 + (r.NextDouble() < 0.25 ? 1 : 0) };
            return new Gate { op = Op.Sub, v = Math.Max(2, Round(c * (0.3 + r.NextDouble() * 0.4))) };
        }

        static int Round(double v) => v < 20 ? (int)Math.Round(v) : (int)(Math.Round(v / 5) * 5);
    }
}
