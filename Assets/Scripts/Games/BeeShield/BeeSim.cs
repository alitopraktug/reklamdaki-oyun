using System;
using System.Collections.Generic;
using UnityEngine;

namespace RO.Bee
{
    public class BeeLevel
    {
        public Vector2[] hives;
        public Vector2 hero;   // ayak noktası
        public float ink;
        public Rect[] plats = new Rect[0];
        public float time = 7f;
        public int beesPerHive = 11;
    }

    public enum BeeState { Draw, Defend, End }

    /// Arı Kalkanı'nın kuralları ve fiziği. Mantıksal dünya 400×600, y aşağı doğru artar; zemin y=520.
    public class BeeSim
    {
        public const float Ground = 520, HeroR = 26, BeeR = 7, LineHW = 4.5f, MaxSpeed = 190;

        public class Bee { public Vector2 p, v; public float ph, f; }

        public readonly int level;
        public readonly BeeLevel L;
        /// Çizgiler: oyuncu mürekkep bitene kadar birden çok çizgi çizebilir; pts şu an çizilen çizgidir.
        public readonly List<List<Vector2>> strokes = new List<List<Vector2>> { new List<Vector2>() };
        public List<Vector2> pts => strokes[strokes.Count - 1];
        public readonly List<Bee> bees = new List<Bee>();
        public readonly List<Rect> solids = new List<Rect>();
        public float inkUsed, timer, t;
        public int spawned;
        public BeeState state = BeeState.Draw;
        public Vector2 heroC;
        readonly System.Random rnd;

        /// Kalkan dayanıklılığı: her arı çarpması aşındırır, biterse çizgi kırılır ve arılar kahramana ulaşır.
        /// 0: sınırsız (ilk bölümler ve ölçüm).
        public float shieldMax, shield;
        public bool broken;
        public float ShieldFrac => shieldMax <= 0 ? 1 : Math.Max(0, shield / shieldMax);
        public int hits;
        public event Action LineBroken;
        public event Action<Vector2> LineHit;
        public event Action Won, Started;
        public event Action<string> Lost;

        public BeeSim(int level, BeeLevel l, int seed)
        {
            this.level = level; L = l; rnd = new System.Random(seed);
            timer = l.time;
            shieldMax = shield = level >= 0 ? BeeLevels.ShieldFor(level) : 0;
            heroC = new Vector2(l.hero.x, l.hero.y - HeroR);
            solids.Add(new Rect(-200, Ground, 800, 400));
            solids.AddRange(l.plats);
        }

        float R() => (float)rnd.NextDouble();
        public float InkLeft => Mathf.Max(0, L.ink - inkUsed);

        /// Çizime nokta ekler. Mürekkep biterse savunma kendiliğinden başlar.
        public void AddPoint(Vector2 p)
        {
            if (state != BeeState.Draw) return;
            if (Vector2.Distance(p, heroC) < HeroR + 10) return;
            if (pts.Count > 0)
            {
                float d = Vector2.Distance(p, pts[pts.Count - 1]);
                if (d < 5) return;
                if (inkUsed + d > L.ink)
                {
                    // kalan mürekkep kadar uzat ve bitir
                    var last = pts[pts.Count - 1];
                    pts.Add(last + (p - last).normalized * (L.ink - inkUsed));
                    inkUsed = L.ink;
                    return;   // Başla düğmesini bekler; Sil ile yeniden çizilebilir
                }
                inkUsed += d;
            }
            pts.Add(p);
        }

        /// Parmak kalktı: sonraki dokunuş yeni bir çizgi başlatır.
        public void BreakStroke()
        {
            if (state != BeeState.Draw) return;
            if (pts.Count < 2) pts.Clear();
            else strokes.Add(new List<Vector2>());
        }

        /// Sil: bütün çizgiler gider, mürekkep geri gelir.
        public void ClearInk()
        {
            if (state != BeeState.Draw) return;
            strokes.Clear(); strokes.Add(new List<Vector2>());
            inkUsed = 0;
        }

        public bool HasLine { get { foreach (var st in strokes) if (st.Count >= 2) return true; return false; } }

        public void StartDefense()
        {
            if (state != BeeState.Draw) return;
            if (pts.Count < 2) pts.Clear();
            if (!HasLine) { ClearInk(); return; }
            state = BeeState.Defend;
            Started?.Invoke();
        }

        void Spawn()
        {
            var hv = L.hives[spawned % L.hives.Length];
            spawned++;
            float a = R() * Mathf.PI * 2;
            bees.Add(new Bee { p = hv + new Vector2(Mathf.Cos(a) * 6, 14), v = new Vector2(Mathf.Cos(a) * 60, 60 + R() * 40), ph = R() * Mathf.PI * 2, f = 3 + R() * 3 });
        }

        bool Collide(Bee b)
        {
            bool hitLine = false;
            float rad = BeeR + LineHW;
            if (!broken)
            foreach (var st in strokes)
            for (int i = 0; i < st.Count - 1; i++)
            {
                Vector2 a = st[i], c = st[i + 1], e = c - a;
                float l2 = Mathf.Max(e.sqrMagnitude, 1e-4f);
                float u = Mathf.Clamp01(Vector2.Dot(b.p - a, e) / l2);
                Vector2 q = a + e * u, d = b.p - q;
                float dist = d.magnitude;
                if (dist < rad)
                {
                    Vector2 n = dist > 1e-4f ? d / dist : Vector2.up * -1;
                    b.p = q + n * rad;
                    float vn = Vector2.Dot(b.v, n);
                    if (vn < 0)
                    {
                        b.v -= 1.6f * vn * n; hitLine = true; hits++;
                        if (shieldMax > 0 && --shield <= 0 && !broken) { broken = true; LineBroken?.Invoke(); }
                    }
                }
            }
            foreach (var r in solids)
            {
                float qx = Mathf.Clamp(b.p.x, r.xMin, r.xMax), qy = Mathf.Clamp(b.p.y, r.yMin, r.yMax);
                Vector2 d = b.p - new Vector2(qx, qy);
                float dist = d.magnitude;
                if (dist < BeeR)
                {
                    if (dist < 1e-4f) { b.p.y = r.yMin - BeeR; b.v.y = -Mathf.Abs(b.v.y); }
                    else
                    {
                        Vector2 n = d / dist;
                        b.p = new Vector2(qx, qy) + n * BeeR;
                        float vn = Vector2.Dot(b.v, n);
                        if (vn < 0) b.v -= 1.6f * vn * n;
                    }
                }
            }
            b.p.x = Mathf.Clamp(b.p.x, BeeR, 400 - BeeR);
            b.p.y = Mathf.Clamp(b.p.y, BeeR, 600 - BeeR);
            return hitLine;
        }

        public void Step(float dt)
        {
            t += dt;
            if (state == BeeState.End)
            {
                // kazanınca arılar yukarı kaçar
                foreach (var b in bees) { b.v += new Vector2(0, -400) * dt; b.p += b.v * dt; }
                return;
            }
            if (state != BeeState.Defend) return;
            timer -= dt;
            int want = Mathf.Min(L.hives.Length * L.beesPerHive, Mathf.FloorToInt((L.time - timer) * 18));
            while (spawned < want) Spawn();
            const int steps = 4;
            float h = dt / steps;
            for (int s = 0; s < steps; s++)
            foreach (var b in bees)
            {
                Vector2 d = heroC - b.p;
                float len = Mathf.Max(d.magnitude, 1);
                b.v += (d / len * 520 + new Vector2(Mathf.Cos(t * b.f + b.ph), Mathf.Sin(t * b.f * 1.3f + b.ph)) * 380) * h;
                float sp = b.v.magnitude;
                if (sp > MaxSpeed) b.v *= MaxSpeed / sp;
                b.p += b.v * h;
                if (Collide(b) && s == 0) LineHit?.Invoke(b.p);
                if (Vector2.Distance(b.p, heroC) < BeeR + HeroR * 0.8f)
                {
                    state = BeeState.End;
                    Lost?.Invoke("Arılar kahramanı soktu. Kalkanı kapalı bir kubbe gibi çiz.");
                    return;
                }
            }
            if (timer <= 0)
            {
                state = BeeState.End;
                foreach (var b in bees) b.v = new Vector2(b.v.x * 0.3f, -120 - R() * 120);
                Won?.Invoke();
            }
        }

        /// Harcanan mürekkebe göre 1-3 yıldız; reklamla devam edildiyse en çok 2.
        public int Stars => Mathf.Min(revived ? 2 : 3, ShieldFrac >= .35f && inkUsed <= L.ink * .9f ? 3 : ShieldFrac >= .12f ? 2 : 1);
        public bool revived;

        public bool CanRevive => state == BeeState.End && timer > 0;

        /// Reklamla kaldığın yerden devam: o ana kadar çıkan arılar kovana kaçar, kalan süre ve henüz çıkmamış arılar sürer.
        public void Revive()
        {
            if (!CanRevive) return;
            // kaçan arılar geri gelmez: reklamla alınan devam gerçekten kurtarsın (yıldız en çok 2)
            bees.Clear();
            broken = false; shield = shieldMax;
            state = BeeState.Defend;
            revived = true;
        }
    }

    public static class BeeLevels
    {
        static Vector2 V(float x, float y) => new Vector2(x, y);
        const float G = BeeSim.Ground;

        public const int ShieldFrom = 3;   // ilk 3 bölüm öğretici: kalkan aşınmaz
        static readonly Dictionary<int, float> shieldCache = new Dictionary<int, float>();

        /// Dayanıklılık, kahramanı saran düzgün bir kubbeye gelen çarpma sayısından ölçülür; pay bölüm ilerledikçe daralır.
        public static float ShieldFor(int level)
        {
            if (level < ShieldFrom) return 0;
            if (shieldCache.TryGetValue(level, out var v)) return v;
            shieldCache[level] = 0;   // ölçüm simülasyonu sınırsız kalkanla oynar
            int most = 0;
            var L = All[level];
            for (int seed = 1; seed <= 3; seed++)
            {
                var s = new BeeSim(level, L, seed * 131);
                for (int i = 0; i <= 40; i++)
                {
                    float a = Mathf.PI * i / 40f;
                    s.AddPoint(new Vector2(L.hero.x + 62 * Mathf.Cos(a), L.hero.y - 62 * Mathf.Sin(a)));
                }
                s.StartDefense();
                for (int i = 0; i < 60 * 25 && s.state != BeeState.End; i++) s.Step(1f / 60f);
                most = Math.Max(most, s.hits);
            }
            v = most * Mathf.Lerp(1.7f, 1.12f, level / 29f);
            shieldCache[level] = v;
            return v;
        }

        static BeeLevel[] all;
        public static BeeLevel[] All => all ??= Build();

        static BeeLevel[] Build()
        {
            var l = new List<BeeLevel>(Hand);
            for (int i = Hand.Length; i < 30; i++) l.Add(Generate(i));
            // zorluk eğrisi bütün bölümlerde tek elden: süre uzar, arı çoğalır, mürekkep daralır
            for (int i = 0; i < l.Count; i++)
            {
                float d = i / 29f;
                var L = l[i];
                float boss = i % 10 == 9 ? 1.25f : 1f;
                L.time = Mathf.Lerp(7f, 15f, d) * boss;
                L.beesPerHive = Mathf.RoundToInt(Mathf.Lerp(9, 30, d) * boss / Mathf.Sqrt(L.hives.Length));
                L.ink = Mathf.Min(L.ink, Mathf.Lerp(520, 250, d));
            }
            return l.ToArray();
        }

        /// 21-30: tohumdan üretilir. Kovan sayısı, arı sayısı ve süre artar, mürekkep daralır;
        /// kovanlar kahramanın kubbesinden uzakta ve zemin/platform içinde olmayacak şekilde seçilir.
        static BeeLevel Generate(int i)
        {
            var r = new System.Random(i * 733 + 9);
            int k = i - Hand.Length;
            bool onPlat = k % 3 == 2;
            float hx = 90 + (float)r.NextDouble() * 220;
            var plats = new List<Rect>();
            Vector2 hero;
            if (onPlat) { float py = 260 + (float)r.NextDouble() * 120; plats.Add(new Rect(hx - 70, py, 140, 26)); hero = V(hx, py); }
            else hero = V(hx, G);
            var hives = new List<Vector2>();
            int n = 2 + k / 3;
            for (int tries = 0; hives.Count < n && tries < 500; tries++)
            {
                var p = V(40 + (float)r.NextDouble() * 320, 70 + (float)r.NextDouble() * 400);
                if (Vector2.Distance(p, hero - V(0, 26)) < 150) continue;
                if (plats.Exists(pl => pl.Contains(p) || Vector2.Distance(p, pl.center) < 60)) continue;
                if (hives.Exists(h => Vector2.Distance(h, p) < 90)) continue;
                hives.Add(p);
            }
            return new BeeLevel { hives = hives.ToArray(), hero = hero, ink = Mathf.Max(300, 520 - k * 22), plats = plats.ToArray(), time = 8 + k * 0.15f, beesPerHive = 10 + k / 2 };
        }

        static readonly BeeLevel[] Hand =
        {
            new BeeLevel { hives = new[] { V(90, 120) }, hero = V(220, G), ink = 560 },
            new BeeLevel { hives = new[] { V(320, 120) }, hero = V(130, 380), ink = 480, plats = new[] { new Rect(50, 380, 170, 28) } },
            new BeeLevel { hives = new[] { V(70, 120), V(330, 120) }, hero = V(200, G), ink = 620 },
            new BeeLevel { hives = new[] { V(350, 280) }, hero = V(140, G), ink = 430, plats = new[] { new Rect(300, 300, 100, 24) } },
            new BeeLevel { hives = new[] { V(60, 110), V(200, 90), V(340, 110) }, hero = V(200, 330), ink = 700, plats = new[] { new Rect(135, 330, 130, 28) } },
            new BeeLevel { hives = new[] { V(200, 90) }, hero = V(200, G), ink = 380, time = 8, beesPerHive = 16 },
            new BeeLevel { hives = new[] { V(40, 380), V(360, 380) }, hero = V(200, G), ink = 520, plats = new[] { new Rect(0, 400, 80, 24), new Rect(320, 400, 80, 24) } },
            new BeeLevel { hives = new[] { V(70, 470), V(330, 470), V(200, 80) }, hero = V(200, 300), ink = 620, plats = new[] { new Rect(140, 300, 120, 26), new Rect(30, 490, 80, 30), new Rect(290, 490, 80, 30) }, time = 8 },
            // 9-20: arılar her yönden, mürekkep daralıyor, süre ve arı sayısı artıyor
            new BeeLevel { hives = new[] { V(100, 100), V(300, 100) }, hero = V(100, G), ink = 520 },
            new BeeLevel { hives = new[] { V(200, 300) }, hero = V(200, G), ink = 450, beesPerHive = 14 },
            new BeeLevel { hives = new[] { V(60, 250), V(340, 250) }, hero = V(200, 380), ink = 600, plats = new[] { new Rect(135, 380, 130, 26) } },
            new BeeLevel { hives = new[] { V(330, 440) }, hero = V(100, G), ink = 420, beesPerHive = 16 },
            new BeeLevel { hives = new[] { V(80, 90), V(320, 90), V(200, 60) }, hero = V(200, G), ink = 520, time = 8, beesPerHive = 13 },
            new BeeLevel { hives = new[] { V(250, 150), V(350, 420) }, hero = V(90, 300), ink = 560, plats = new[] { new Rect(25, 300, 130, 26) } },
            new BeeLevel { hives = new[] { V(40, 450), V(360, 450) }, hero = V(200, G), ink = 420, beesPerHive = 14 },
            new BeeLevel { hives = new[] { V(60, 480), V(340, 480), V(200, 80) }, hero = V(200, 250), ink = 650, time = 8, plats = new[] { new Rect(135, 250, 130, 24) } },
            new BeeLevel { hives = new[] { V(200, 200) }, hero = V(200, G), ink = 340, time = 8, beesPerHive = 18 },
            new BeeLevel { hives = new[] { V(60, 120), V(340, 120), V(60, 420), V(340, 420) }, hero = V(200, G), ink = 600, beesPerHive = 9 },
            new BeeLevel { hives = new[] { V(60, 100), V(80, 470) }, hero = V(310, 340), ink = 520, time = 9, plats = new[] { new Rect(245, 340, 135, 26) } },
            new BeeLevel { hives = new[] { V(60, 100), V(200, 70), V(340, 100), V(200, 420) }, hero = V(200, G), ink = 560, time = 9, beesPerHive = 12 },
        };

        public static int Count => All.Length;
    }
}
