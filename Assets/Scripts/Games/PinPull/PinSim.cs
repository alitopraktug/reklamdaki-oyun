using System;
using System.Collections.Generic;

namespace RO.Pin
{
    public struct Box
    {
        public int x0, y0, x1, y1;
        public bool valid;

        public void Add(int x, int y)
        {
            if (!valid) { x0 = x1 = x; y0 = y1 = y; valid = true; return; }
            x0 = Math.Min(x0, x); y0 = Math.Min(y0, y);
            x1 = Math.Max(x1, x); y1 = Math.Max(y1, y);
        }
    }

    public enum Mood { Idle, Scared, Happy, Dead }

    /// Pim Çek'in hücresel sıvı simülasyonu. Unity'den bağımsızdır; editörde başsız test edilebilir.
    /// Her harita karakteri SC×SC hücredir. y aşağı doğru artar.
    public class PinSim
    {
        public const byte E = 0, WALL = 1, PIN = 2, WATER = 3, LAVA = 4, GOLD = 5, STONE = 6;
        public const int SC = 2;

        public readonly int W, H, Cols, Rows;
        public readonly string[] Map;
        public readonly byte[] g;
        public readonly float[] noise;
        readonly uint[] upd;
        readonly Random rnd;

        public Box hero, mon;
        public readonly SortedDictionary<int, Box> pins = new SortedDictionary<int, Box>();
        public int goldTotal, need, collected, goldLeft, tick, still, winT, pulled;
        public bool done, won, monsterDead, danger;
        public Mood mood = Mood.Idle;
        public string loseReason;

        /// x, y, tür (0 kor, 1 buhar, 2 altın)
        public event Action<int, int, int> Spark;
        public event Action Collected, MonsterDied, Won;
        public event Action<string> Lost;

        public PinSim(string[] map, float needRatio, int seed)
        {
            Map = map;
            rnd = new Random(seed);
            Rows = map.Length; Cols = map[0].Length;
            W = Cols * SC; H = Rows * SC;
            g = new byte[W * H]; upd = new uint[W * H]; noise = new float[W * H];
            for (int i = 0; i < noise.Length; i++) noise[i] = R();
            for (int r = 0; r < Rows; r++)
            for (int c = 0; c < Cols; c++)
            {
                char ch = map[r][c];
                for (int dy = 0; dy < SC; dy++)
                for (int dx = 0; dx < SC; dx++)
                {
                    int x = c * SC + dx, y = r * SC + dy, i = y * W + x;
                    byte t = E;
                    switch (ch)
                    {
                        case '#': t = WALL; break;
                        case 'W': t = WATER; break;
                        case 'L': t = LAVA; break;
                        case 'S': t = STONE; break;
                        case 'G': t = GOLD; goldTotal++; break;
                        case 'H': hero.Add(x, y); break;
                        case 'E': mon.Add(x, y); break;
                        default:
                            if (ch >= '1' && ch <= '9')
                            {
                                t = PIN;
                                int id = ch - '0';
                                pins.TryGetValue(id, out var b);
                                b.Add(x, y);
                                pins[id] = b;
                            }
                            break;
                    }
                    g[i] = t;
                }
            }
            need = (int)Math.Ceiling(goldTotal * needRatio);
            goldLeft = goldTotal;
        }

        PinSim(PinSim o, int seed)
        {
            Map = o.Map; W = o.W; H = o.H; Cols = o.Cols; Rows = o.Rows;
            g = (byte[])o.g.Clone(); upd = (uint[])o.upd.Clone(); noise = o.noise;
            rnd = new Random(seed);
            hero = o.hero; mon = o.mon;
            foreach (var kv in o.pins) pins[kv.Key] = kv.Value;
            goldTotal = o.goldTotal; need = o.need; collected = o.collected; goldLeft = o.goldLeft;
            tick = o.tick; still = o.still; winT = o.winT; pulled = o.pulled;
            done = o.done; won = o.won; monsterDead = o.monsterDead; danger = o.danger; mood = o.mood;
        }

        /// Olay dinleyicileri olmadan bağımsız kopya (testlerde hamle ağacını taramak için).
        public PinSim Clone(int seed) => new PinSim(this, seed);

        float R() => (float)rnd.NextDouble();

        void Sw(int a, int b, uint tk)
        {
            byte t = g[a]; g[a] = g[b]; g[b] = t;
            upd[a] = tk; upd[b] = tk;
        }

        bool Quench(int j, uint tk)
        {
            if (g[j] != LAVA) return false;
            g[j] = STONE; upd[j] = tk;
            if (R() < 0.35f) Spark?.Invoke(j % W, j / W, 1);
            return true;
        }

        /// Bir simülasyon adımı (60 Hz). Aşağı düşen hücre sayısını döndürür.
        int StepFluid()
        {
            uint tk = (uint)(++tick);
            int down = 0;
            for (int y = H - 2; y >= 1; y--)
            {
                bool ltr = R() < 0.5f;
                for (int k = 1; k < W - 1; k++)
                {
                    int x = ltr ? k : W - 1 - k, i = y * W + x;
                    byte t = g[i];
                    if (t < WATER || upd[i] == tk) continue;
                    int b = i + W, d = R() < 0.5f ? -1 : 1;
                    if (t == WATER || t == LAVA)
                    {
                        if (t == WATER)
                        {
                            bool q = Quench(i - 1, tk) | Quench(i + 1, tk) | Quench(i - W, tk) | Quench(b, tk);
                            if (q) { if (R() < 0.1f) g[i] = E; continue; }
                        }
                        else if ((tk & 1) == 1) continue;
                        if (g[b] == E) { Sw(i, b, tk); down++; continue; }
                        if (g[b + d] == E) { Sw(i, b + d, tk); down++; continue; }
                        if (g[b - d] == E) { Sw(i, b - d, tk); down++; continue; }
                        if (g[i + d] == E) { Sw(i, i + d, tk); continue; }
                        if (g[i - d] == E) { Sw(i, i - d, tk); continue; }
                    }
                    else
                    {
                        if (t == GOLD && (g[b] == LAVA || g[i - 1] == LAVA || g[i + 1] == LAVA || g[i - W] == LAVA))
                        {
                            if (R() < 0.08f) { g[i] = E; Spark?.Invoke(x, y, 0); down++; }
                            continue;
                        }
                        byte bt = g[b];
                        if (bt == E || bt == WATER || (t == STONE && bt == LAVA)) { Sw(i, b, tk); down++; continue; }
                        bool moved = false;
                        for (int s2 = 0; s2 < 2 && !moved; s2++)
                        {
                            int s = s2 == 0 ? d : -d;
                            byte tt = g[b + s], side = g[i + s];
                            if ((tt == E || tt == WATER) && side != WALL && side != PIN) { Sw(i, b + s, tk); down++; moved = true; }
                        }
                        if (moved) continue;
                        if (R() < 0.4f && g[i + d] == E) Sw(i, i + d, tk);
                    }
                }
            }
            return down;
        }

        public void Tick()
        {
            int d = StepFluid();
            still = d > 0 ? 0 : still + 1;
            if (done) return;
            HeroCheck();
            if (!done) MonsterCheck();
            if (!done) CheckEnd();
        }

        void HeroCheck()
        {
            int got = 0;
            for (int y = hero.y0 - 1; y <= hero.y1; y++)
            for (int x = hero.x0; x <= hero.x1; x++)
            {
                int i = y * W + x;
                byte t = g[i];
                if (t == LAVA) { mood = Mood.Dead; Lose("Lav kahramana değdi!"); return; }
                if (y < hero.y0) continue;
                if (t == GOLD) { g[i] = E; collected++; got++; if (R() < 0.5f) Spark?.Invoke(x, y, 2); }
                else if (t == WATER || t == STONE) g[i] = E;
            }
            if (got > 0) Collected?.Invoke();
            if (tick % 8 == 0)
            {
                danger = false;
                for (int y = Math.Max(0, hero.y0 - 16); y < hero.y0 && !danger; y++)
                for (int x = Math.Max(0, hero.x0 - 8); x <= Math.Min(W - 1, hero.x1 + 8); x++)
                    if (g[y * W + x] == LAVA) { danger = true; break; }
            }
        }

        void MonsterCheck()
        {
            if (!mon.valid || monsterDead) return;
            for (int y = mon.y0 - 1; y <= mon.y1 + 1; y++)
            for (int x = mon.x0 - 1; x <= mon.x1 + 1; x++)
            {
                byte t = g[y * W + x];
                if (t == LAVA || t == STONE) { monsterDead = true; MonsterDied?.Invoke(); return; }
            }
            if (tick % 12 == 0 && Reachable()) { mood = Mood.Dead; Lose("Canavar kahramanı yakaladı!"); }
        }

        /// Canavar açık bir yoldan kahramana ulaşabiliyor mu?
        bool Reachable()
        {
            var seen = new bool[W * H];
            var st = new Stack<int>();
            for (int y = mon.y0; y <= mon.y1; y++)
            for (int x = mon.x0; x <= mon.x1; x++) { int i = y * W + x; seen[i] = true; st.Push(i); }
            while (st.Count > 0)
            {
                int i = st.Pop(), x = i % W, y = i / W;
                if (x >= hero.x0 && x <= hero.x1 && y >= hero.y0 && y <= hero.y1) return true;
                int[] nb = { i - 1, i + 1, i - W, i + W };
                foreach (int j in nb)
                {
                    if (j < 0 || j >= W * H || seen[j]) continue;
                    byte t = g[j];
                    if (t == E || t == WATER || t == GOLD) { seen[j] = true; st.Push(j); }
                }
            }
            return false;
        }

        void CheckEnd()
        {
            if (tick % 10 == 0)
            {
                int c = 0;
                for (int i = 0; i < g.Length; i++) if (g[i] == GOLD) c++;
                goldLeft = c;
            }
            if (collected >= need)
            {
                mood = Mood.Happy;
                winT++;
                if (winT > 40 && (still > 25 || winT > 200)) { done = true; won = true; Won?.Invoke(); }
                return;
            }
            if (goldLeft + collected < need) { Lose("Altın yandı, yetmedi."); return; }
            if (pins.Count == 0 && still > 120) Lose("Altın kahramana ulaşamadı.");
        }

        /// Kurtarılan altın oranına göre 1-3 yıldız.
        public int Stars => collected >= goldTotal * 0.9f ? 3 : collected >= goldTotal * 0.7f ? 2 : 1;

        void Lose(string msg)
        {
            if (done) return;
            done = true;
            loseReason = msg;
            Lost?.Invoke(msg);
        }

        /// Dokunulan noktaya (hücre koordinatı) en yakın pimi bulur; yoksa 0.
        public int FindPin(float gx, float gy)
        {
            int best = 0;
            float bd = 1e9f;
            foreach (var kv in pins)
            {
                var b = kv.Value;
                float dx = Math.Max(Math.Max(b.x0 - gx, 0), gx - (b.x1 + 1));
                float dy = Math.Max(Math.Max(b.y0 - gy, 0), gy - (b.y1 + 1));
                float dd = (float)Math.Sqrt(dx * dx + dy * dy);
                float hx = b.x1 + 2.6f, hy = (b.y0 + b.y1 + 1) / 2f;
                float hd = (float)Math.Sqrt((gx - hx) * (gx - hx) + (gy - hy) * (gy - hy)) - 2.2f;
                dd = Math.Min(dd, Math.Max(0, hd));
                if (dd < bd) { bd = dd; best = kv.Key; }
            }
            return bd <= 3.5f ? best : 0;
        }

        public void RemovePin(int id)
        {
            if (!pins.TryGetValue(id, out var b)) return;
            for (int y = b.y0; y <= b.y1; y++)
            for (int x = b.x0; x <= b.x1; x++)
                if (g[y * W + x] == PIN) g[y * W + x] = E;
            pins.Remove(id);
            pulled++;
        }
    }
}
