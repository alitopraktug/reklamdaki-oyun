using System;
using System.Collections.Generic;

namespace RO.Party
{
    /// Bir oyuncu köşesinde çizilecek işaret (resim). x, y köşenin içinde 0-1 arası, oyuncuya göre düz.
    public struct Mark
    {
        public string sprite;      // Resources/Art altındaki yol; "@balloon" gibi özel adlar görünümde çizilir
        public float x, y, size, rot, alpha;
        public int tint;           // -1: renksiz, 0-3: oyuncu rengi
        public Mark(string s, float x, float y, float size, int tint = -1, float rot = 0, float alpha = 1)
        { sprite = s; this.x = x; this.y = y; this.size = size; this.tint = tint; this.rot = rot; this.alpha = alpha; }
    }

    /// Aynı telefonda 2-4 kişilik "köşe" oyunlarının ortak kuralları: giriş, 3-2-1, puan, kazanan.
    /// Her oyuncunun kendi köşesi var; görünüm big/small/style/marks dizilerini çizer. Unity'den bağımsızdır.
    public abstract class ZoneSim
    {
        public readonly int n;
        public readonly int[] scores;
        public readonly string[] big, small;
        public readonly ZStyle[] style;
        public readonly List<Mark>[] marks;
        public int goal;
        public string rule;
        public bool ended, playing;
        public int winner = -1;
        public float t;
        protected readonly Random rnd;
        /// Kural ekranda kalma süresi ve oyunun başladığı an (kural + 3-2-1).
        public const float IntroTime = 3.5f, LeadIn = IntroTime + 1.5f;
        public static readonly string[] Names = { "KIRMIZI", "MAVİ", "SARI", "YEŞİL" };
        float introT = IntroTime, countT;
        int count = 3;

        public event Action<string> Sound;   // "tick", "go", "good", "bad", "win", "tap", "boom"
        protected void Snd(string s) => Sound?.Invoke(s);

        protected ZoneSim(int players, int seed, int goal, string rule)
        {
            n = Math.Max(2, Math.Min(4, players));
            rnd = new Random(seed);
            this.goal = goal;
            this.rule = rule;
            scores = new int[n]; big = new string[n]; small = new string[n]; style = new ZStyle[n];
            marks = new List<Mark>[n];
            for (int i = 0; i < n; i++) marks[i] = new List<Mark>();
            All("", ZStyle.None);
        }

        public void Step(float dt)
        {
            if (ended) return;
            t += dt;
            if (!playing)
            {
                if (introT > 0) { introT -= dt; if (introT <= 0) { rule = ""; All("3", ZStyle.None); countT = .5f; Snd("tick"); } return; }
                countT -= dt;
                if (countT > 0) return;
                count--;
                if (count > 0) { All(count.ToString(), ZStyle.None); countT = .5f; Snd("tick"); return; }
                playing = true;
                Snd("go");
                Begin();
                return;
            }
            Play(dt);
        }

        /// x, y: dokunulan yer, oyuncunun köşesinde 0-1 arası (oyuncuya göre düz).
        public void Tap(int i, float x = .5f, float y = .5f)
        {
            if (ended || !playing || i < 0 || i >= n) return;
            OnTap(i, x, y);
        }

        protected abstract void Begin();
        protected abstract void Play(float dt);
        protected abstract void OnTap(int i, float x, float y);

        protected void All(string s, ZStyle st) { for (int i = 0; i < n; i++) { big[i] = s; style[i] = st; } }
        protected void ClearMarks() { foreach (var m in marks) m.Clear(); }
        protected float R() => (float)rnd.NextDouble();

        /// Tur puanı; hedefe ulaşan maçı kazanır. Maç bitti mi döner.
        protected bool Point(int i)
        {
            scores[i]++;
            if (scores[i] >= goal) { Finish(i); return true; }
            return false;
        }

        /// Beraberlikte sıra avantajı olmasın: eşit olanların hepsi puan alır.
        protected bool PointAll(List<int> who)
        {
            foreach (var i in who) scores[i]++;
            foreach (var i in who) if (scores[i] >= goal) { Finish(i); return true; }
            return false;
        }

        protected void Finish(int w)
        {
            winner = w;
            ended = true;
            ClearMarks();
            for (int k = 0; k < n; k++) { big[k] = k == w ? "KAZANDIN!" : Names[w] + " KAZANDI"; style[k] = k == w ? ZStyle.Win : ZStyle.None; small[k] = ""; }
            Snd("win");
        }

        public static string Sec(float s) => s.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',') + " sn";
    }

    // ------------------------------------------------------------ Bomba Pası

    /// Bomba birinin elinde; elinde tutan kendi köşesine basınca sıradakine geçer. Fitil gizli; patladığında
    /// elinde tutan turdan elenir. Turda tek kalan puan alır.
    public class BombSim : ZoneSim
    {
        public int holder;
        public readonly bool[] alive;
        public float fuse;          // kalan süre (oyuncu görmez)
        public const float MinHold = .3f;   // bomba hemen geri fırlatılamaz: elde biraz durmalı
        /// Pas için bombanın üstündeki rakama dokunmak gerekir: yanlış rakam yarım saniye kilitler. Şans değil beceri.
        public int code;
        public readonly int[] order = { 1, 2, 3 };
        float lockT;
        public static float ButtonX(int k) => .2f + .3f * k;
        public const float ButtonY = .16f;
        /// Doğru rakamın düğmesinin x konumu (test ve bot için).
        public float CodeX => ButtonX(Array.IndexOf(order, code));
        public float held;
        float pause;

        public BombSim(int players, int seed) : base(players, seed, players == 2 ? 3 : 2,
            "Bomba sendeyken köşene bas, sıradakine geçsin. Elinde patlarsa elenirsin!")
        { alive = new bool[n]; }

        protected override void Begin() => NewRound();

        void NewRound()
        {
            for (int i = 0; i < n; i++) alive[i] = true;
            holder = rnd.Next(n);
            held = 0;
            fuse = 6 + R() * 8;
            pause = 0;
            Show();
        }

        int Next(int i)
        {
            for (int k = 1; k <= n; k++) { int j = (i + k) % n; if (alive[j]) return j; }
            return i;
        }

        int Alive() { int a = 0; foreach (var b in alive) if (b) a++; return a; }

        void Show()
        {
            code = 1 + rnd.Next(3);
            for (int k = 2; k > 0; k--) { int j = rnd.Next(k + 1); (order[k], order[j]) = (order[j], order[k]); }
            ClearMarks();
            for (int i = 0; i < n; i++)
            {
                if (!alive[i]) { big[i] = "Elendin"; style[i] = ZStyle.Bad; small[i] = ""; continue; }
                bool h = i == holder;
                big[i] = h ? "TUT…" : "";
                style[i] = h ? ZStyle.Bad : ZStyle.None;
                small[i] = h ? "Biraz tut, sonra pasla" : "Bomba " + (holder == Next(i) ? "sıradakinde" : "geliyor…");
                if (h)
                {
                    marks[i].Add(new Mark("Tiles/bomb_active", .5f, .58f, .36f));
                    marks[i].Add(new Mark("Tiles/hud_character_" + code, .5f, .56f, .13f));
                    for (int k = 0; k < 3; k++) marks[i].Add(new Mark("Tiles/hud_character_" + order[k], ButtonX(k), ButtonY, .17f));
                }
            }
        }

        protected override void Play(float dt)
        {
            if (pause > 0)
            {
                pause -= dt;
                if (pause <= 0)
                {
                    if (Alive() <= 1) { int w = Array.IndexOf(alive, true); if (!Point(w)) NewRound(); }
                    else { holder = Next(holder); held = 0; fuse = 5 + R() * 7; Show(); }
                }
                return;
            }
            fuse -= dt;
            held += dt;
            lockT -= dt;
            if (held >= MinHold && lockT <= 0 && big[holder] != "PASLA!") { big[holder] = "PASLA!"; small[holder] = "Bombadaki rakama dokun!"; }
            if (fuse > 0)
            {
                // bomba elde kaldıkça titrer: görünüm için işaretin açısı
                if (marks[holder].Count > 0) { var m = marks[holder][0]; m.rot = (float)Math.Sin(t * (20 + 30 / Math.Max(.5f, fuse))) * 12; marks[holder][0] = m; }
                return;
            }
            // patladı
            alive[holder] = false;
            Snd("boom");
            ClearMarks();
            for (int i = 0; i < n; i++) { big[i] = i == holder ? "BUM!" : alive[i] ? "Kurtuldun" : big[i]; style[i] = i == holder ? ZStyle.Bad : style[i]; small[i] = ""; }
            marks[holder].Add(new Mark("Tiles/fireball", .5f, .42f, .5f));
            pause = 1.4f;
        }

        protected override void OnTap(int i, float x, float y)
        {
            if (pause > 0 || i != holder || !alive[i] || held < MinHold || lockT > 0) return;
            if (y > ButtonY + .14f) return;   // yalnızca alttaki rakam düğmeleri
            int k = -1;
            for (int q = 0; q < 3; q++) if (Math.Abs(x - ButtonX(q)) < .14f) k = q;
            if (k < 0) return;
            if (order[k] != code) { lockT = .5f; big[i] = "YANLIŞ!"; small[i] = "Bombadaki rakam " + code; Snd("bad"); return; }
            holder = Next(i);
            held = 0;
            Snd("tap");
            Show();
        }
    }

    // ------------------------------------------------------------ Tam Zamanında

    /// Hedef süre gösterilir, sayaç başlar ve 2 sn sonra gizlenir. Herkes kendi köşesine bir kez basıp durdurur.
    /// Hedefe en yakın duran turu alır.
    public class TimerSim : ZoneSim
    {
        public float target, clock;
        public readonly float[] stopped;
        float pause;
        public const float Visible = 2f;

        public TimerSim(int players, int seed) : base(players, seed, 3,
            "Sayaç 2 saniye sonra gizlenir. Hedef süreye en yakın anda köşene bas!")
        { stopped = new float[n]; }

        protected override void Begin() => NewRound();

        void NewRound()
        {
            target = 4 + rnd.Next(11) * .5f;   // 4,0 - 9,0 sn
            clock = 0;
            pause = 0;
            for (int i = 0; i < n; i++) { stopped[i] = -1; style[i] = ZStyle.None; small[i] = "Hedef: " + Sec(target); }
            Render();
        }

        void Render()
        {
            for (int i = 0; i < n; i++)
                if (stopped[i] < 0) big[i] = clock < Visible ? Sec(clock) : "? ? ?";
        }

        protected override void Play(float dt)
        {
            if (pause > 0) { pause -= dt; if (pause <= 0) NewRound(); return; }
            clock += dt;
            Render();
            bool all = true;
            foreach (var s in stopped) if (s < 0) all = false;
            if (all || clock > target + 4) Settle();
        }

        void Settle()
        {
            float bd = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                if (stopped[i] < 0) { big[i] = "Basmadın"; style[i] = ZStyle.Bad; continue; }
                float d = Math.Abs(stopped[i] - target);
                big[i] = Sec(stopped[i]);
                small[i] = "Fark: " + Sec(d);
                bd = Math.Min(bd, d);
            }
            var best = new List<int>();
            for (int i = 0; i < n; i++) if (stopped[i] >= 0 && Math.Abs(Math.Abs(stopped[i] - target) - bd) < .005f) best.Add(i);
            if (best.Count > 0)
            {
                foreach (var b in best) { style[b] = ZStyle.Go; small[b] = "En yakın! Fark: " + Sec(bd); }
                Snd("good");
                if (PointAll(best)) return;
            }
            pause = 2.2f;
        }

        protected override void OnTap(int i, float x, float y)
        {
            if (pause > 0 || stopped[i] >= 0) return;
            stopped[i] = clock;
            big[i] = "Durdu";
            small[i] = "Diğerleri bekleniyor";
            Snd("tap");
        }
    }

    // ------------------------------------------------------------ Hızlı Hesap

    /// İşlem gösterilir; doğruysa ilk basan puan alır, yanlışsa basan puan kaybeder ve o tur kilitlenir.
    public class MathSim : ZoneSim
    {
        public bool correct;
        public string expr;
        public readonly bool[] locked;
        float showT, pause;

        public MathSim(int players, int seed) : base(players, seed, 5,
            "İşlem doğruysa ilk sen bas! Yanlışsa sakın basma, puan kaybedersin.")
        { locked = new bool[n]; }

        protected override void Begin() => NewRound();

        void NewRound()
        {
            Array.Clear(locked, 0, n);
            int op = rnd.Next(3), a, b, r;
            if (op == 0) { a = 2 + rnd.Next(18); b = 2 + rnd.Next(18); r = a + b; expr = a + " + " + b; }
            else if (op == 1) { a = 10 + rnd.Next(20); b = 1 + rnd.Next(a - 1); r = a - b; expr = a + " - " + b; }
            else { a = 2 + rnd.Next(8); b = 2 + rnd.Next(8); r = a * b; expr = a + " × " + b; }
            correct = R() < .6f;
            int shown = r;
            if (!correct) { int off = 1 + rnd.Next(3); shown = r + (R() < .5f ? -off : off); if (op == 2 && R() < .4f) shown = r + (R() < .5f ? -a : a); }
            for (int i = 0; i < n; i++) { big[i] = expr + " = " + shown; style[i] = ZStyle.None; small[i] = "Doğruysa bas!"; }
            showT = correct ? 2.4f : 2.2f;
            pause = 0;
        }

        protected override void Play(float dt)
        {
            if (pause > 0) { pause -= dt; if (pause <= 0) NewRound(); return; }
            showT -= dt;
            if (showT <= 0)
            {
                for (int i = 0; i < n; i++) small[i] = correct ? "Doğruydu, kimse basmadı" : "Yanlıştı, iyi ki basmadın";
                pause = .9f;
            }
        }

        protected override void OnTap(int i, float x, float y)
        {
            if (pause > 0 || locked[i]) return;
            if (correct)
            {
                for (int k = 0; k < n; k++) { style[k] = k == i ? ZStyle.Go : ZStyle.None; small[k] = k == i ? "Doğru! +1" : "Geç kaldın"; }
                Snd("good");
                if (!Point(i)) pause = 1.0f;
            }
            else
            {
                locked[i] = true;
                scores[i] = Math.Max(-3, scores[i] - 1);   // sıfırdayken de ceza işlesin (en çok -3)
                style[i] = ZStyle.Bad;
                small[i] = "Tuzak! -1";
                for (int k = 0; k < n; k++) if (k != i && !locked[k]) small[k] = Names[i] + " tuzağa düştü!";   // herkes görsün
                Snd("bad");
            }
        }
    }

    // ------------------------------------------------------------ Köstebek Avı

    /// 20 saniye boyunca her köşede aynı sırayla köstebekler çıkar; vuran puan alır. Arada bomba çıkar: vuran 2 puan kaybeder.
    public class MoleSim : ZoneSim
    {
        public const float Length = 20, HitRadius = .17f;
        public class Pop { public float x, y, life, born; public bool bomb; }
        public readonly List<Pop>[] pops;
        readonly List<Pop> plan = new List<Pop>();
        float clock;
        int next;

        public MoleSim(int players, int seed) : base(players, seed, 999,
            "20 saniye! Çıkan köstebeklere dokun. Bombaya dokunma: −2.")
        {
            pops = new List<Pop>[n];
            for (int i = 0; i < n; i++) pops[i] = new List<Pop>();
            // herkes için aynı sıra: adil yarış
            float at = .4f;
            while (at < Length - .5f)
            {
                int cell = rnd.Next(9);
                plan.Add(new Pop { x = .2f + (cell % 3) * .3f, y = .22f + (cell / 3) * .26f, born = at, life = 1.1f - Math.Min(.5f, at / Length * .5f), bomb = R() < .16f });
                at += .45f + R() * .35f - Math.Min(.2f, at / Length * .2f);
            }
        }

        protected override void Begin() { clock = 0; Render(); }

        protected override void Play(float dt)
        {
            clock += dt;
            while (next < plan.Count && plan[next].born <= clock)
            {
                var p = plan[next++];
                for (int i = 0; i < n; i++) pops[i].Add(new Pop { x = p.x, y = p.y, life = p.life, born = p.born, bomb = p.bomb });
            }
            for (int i = 0; i < n; i++) pops[i].RemoveAll(p => clock - p.born > p.life);
            Render();
            if (clock >= Length) End();
        }

        void Render()
        {
            ClearMarks();
            for (int i = 0; i < n; i++)
            {
                big[i] = "";
                small[i] = Math.Max(0, Math.Ceiling(Length - clock)) + " sn · " + scores[i] + " vuruş";
                for (int c = 0; c < 9; c++) marks[i].Add(new Mark("Tiles/terrain_dirt_block_top", .2f + (c % 3) * .3f, .16f + (c / 3) * .26f, .2f, -1, 0, .55f));
                foreach (var p in pops[i])
                {
                    float age = (clock - p.born) / p.life, rise = Math.Min(1, age * 5) * Math.Min(1, (1 - age) * 5);
                    marks[i].Add(new Mark(p.bomb ? "Tiles/bomb" : "Enemies/mouse_rest", p.x, p.y + .04f * rise, .2f * rise));
                }
            }
        }

        void End()
        {
            int best = 0;
            for (int i = 1; i < n; i++) if (scores[i] > scores[best]) best = i;
            Finish(best);
            for (int i = 0; i < n; i++) small[i] = scores[i] + " vuruş";
            // berabere kalanlar da kazanmış sayılır
            for (int i = 0; i < n; i++) if (scores[i] == scores[best]) { big[i] = "KAZANDIN!"; style[i] = ZStyle.Win; }
        }

        protected override void OnTap(int i, float x, float y)
        {
            Pop hit = null;
            float bd = HitRadius;
            foreach (var p in pops[i])
            {
                float d = (float)Math.Sqrt((p.x - x) * (p.x - x) + (p.y - y) * (p.y - y));
                if (d < bd) { bd = d; hit = p; }
            }
            if (hit == null) return;
            pops[i].Remove(hit);
            if (hit.bomb) { scores[i] = Math.Max(0, scores[i] - 2); Snd("bad"); }
            else { scores[i]++; Snd("good"); }
            Render();
        }
    }

    // ------------------------------------------------------------ Balon Şişir

    /// Herkes kendi balonunu şişirir; her dokunuş balonu büyütür. Gizli sınırı geçen balon patlar.
    /// Süre bitince patlamamış en büyük balon turu alır. Sınır o tur için herkeste aynı.
    public class BalloonSim : ZoneSim
    {
        public const float RoundTime = 7;
        public readonly int[] size;
        public readonly bool[] popped;
        public int limit;
        float clock, pause;

        public BalloonSim(int players, int seed) : base(players, seed, 3,
            "Bastıkça balon büyür ama bir yerde patlar! Süre bitince en büyük sağlam balon kazanır.")
        { size = new int[n]; popped = new bool[n]; }

        protected override void Begin() => NewRound();

        void NewRound()
        {
            limit = 8 + rnd.Next(14);   // 8-21 pompa
            clock = 0;
            pause = 0;
            for (int i = 0; i < n; i++) { size[i] = 0; popped[i] = false; style[i] = ZStyle.None; }
            Render();
        }

        void Render()
        {
            ClearMarks();
            for (int i = 0; i < n; i++)
            {
                big[i] = popped[i] ? "PATLADI" : size[i].ToString();
                small[i] = pause > 0 ? small[i] : Math.Max(0, Math.Ceiling(RoundTime - clock)) + " sn";
                if (!popped[i]) marks[i].Add(new Mark("@balloon", .5f, .45f, .12f + size[i] * .022f, i));
            }
        }

        protected override void Play(float dt)
        {
            if (pause > 0) { pause -= dt; if (pause <= 0) NewRound(); return; }
            clock += dt;
            Render();
            if (clock < RoundTime) return;
            int best = -1;
            for (int i = 0; i < n; i++) if (!popped[i] && (best < 0 || size[i] > size[best])) best = i;
            int ties = 0;
            if (best >= 0) for (int i = 0; i < n; i++) if (!popped[i] && size[i] == size[best]) ties++;
            for (int i = 0; i < n; i++) small[i] = "Sınır " + limit + " idi";
            if (best >= 0 && ties == 1 && size[best] > 0)
            {
                style[best] = ZStyle.Go;
                small[best] = "En büyük balon! +1";
                Snd("good");
                if (Point(best)) return;
            }
            pause = 2f;
        }

        protected override void OnTap(int i, float x, float y)
        {
            if (pause > 0 || popped[i]) return;
            size[i]++;
            if (size[i] > limit) { popped[i] = true; style[i] = ZStyle.Bad; Snd("boom"); }
            else Snd("tap");
            Render();
        }
    }

    // ------------------------------------------------------------ Son Kalan

    /// "BAS!" yazınca herkes basar; en son basan (ya da erken basan) turdan elenir. Turda tek kalan puan alır.
    public class LastSim : ZoneSim
    {
        public readonly bool[] alive, tapped;
        public bool go;
        float wait, goT, pause;

        public LastSim(int players, int seed) : base(players, seed, players == 2 ? 3 : 2,
            "BAS! yazınca bas. En son basan da, erken basan da elenir!")
        { alive = new bool[n]; tapped = new bool[n]; }

        protected override void Begin() { for (int i = 0; i < n; i++) alive[i] = true; Arm(); }

        int Alive() { int a = 0; foreach (var b in alive) if (b) a++; return a; }

        void Arm()
        {
            go = false;
            wait = 1.2f + R() * 2.8f;
            pause = 0;
            for (int i = 0; i < n; i++)
            {
                tapped[i] = false;
                big[i] = alive[i] ? "Bekle…" : "Elendin";
                style[i] = alive[i] ? ZStyle.None : ZStyle.Bad;
                small[i] = alive[i] ? Alive() + " kişi kaldı" : "";
            }
        }

        void Out(int i, string why)
        {
            alive[i] = false;
            big[i] = why; style[i] = ZStyle.Bad;
            Snd("bad");
            pause = 1.3f;
        }

        protected override void Play(float dt)
        {
            if (pause > 0)
            {
                pause -= dt;
                if (pause > 0) return;
                if (Alive() <= 1)
                {
                    int w = Array.IndexOf(alive, true);
                    if (w >= 0 && Point(w)) return;
                    for (int i = 0; i < n; i++) alive[i] = true;
                }
                Arm();
                return;
            }
            if (!go)
            {
                wait -= dt;
                if (wait <= 0) { go = true; goT = 0; for (int i = 0; i < n; i++) if (alive[i]) { big[i] = "BAS!"; style[i] = ZStyle.Go; } Snd("go"); }
                return;
            }
            goT += dt;
            if (goT > 2.5f)
            {
                // hâlâ basmayan varsa en son o
                for (int i = 0; i < n; i++) if (alive[i] && !tapped[i]) { Out(i, "Uyudun!"); return; }
            }
        }

        protected override void OnTap(int i, float x, float y)
        {
            if (pause > 0 || !alive[i] || tapped[i]) return;
            if (!go) { Out(i, "Erken!"); return; }
            tapped[i] = true;
            big[i] = "Tamam";
            style[i] = ZStyle.None;
            Snd("tap");
            int left = 0, last = -1;
            for (int k = 0; k < n; k++) if (alive[k] && !tapped[k]) { left++; last = k; }
            if (left == 1) Out(last, "En son sen!");
        }
    }

    // ------------------------------------------------------------ Kaç Tane?

    /// Herkesin köşesinde aynı sayıda yıldız 2,5 sn görünür, sonra kaybolur. Sonra 4 sn boyunca her dokunuş
    /// tahmini bir artırır. Doğru sayıya en yakın tahmin turu alır.
    public class CountSim : ZoneSim
    {
        public int answer;
        public readonly int[] guess;
        public readonly bool[] locked;
        int firstLock = -1;
        /// Köşenin altındaki düğmeler: sol azalt, orta kilitle, sağ artır.
        public static readonly float[] BtnX = { .18f, .5f, .82f };
        public const float BtnY = .15f;
        public const float ShowTime = 2.5f, GuessTime = 7f;
        float clock, pause;
        readonly List<Mark> stars = new List<Mark>();

        public CountSim(int players, int seed) : base(players, seed, 3,
            "Yıldızları say! Kaybolunca tahminin kadar köşene dokun. En yakın tahmin kazanır.")
        { guess = new int[n]; locked = new bool[n]; }

        protected override void Begin() => NewRound();

        void NewRound()
        {
            firstLock = -1;
            for (int i = 0; i < n; i++) locked[i] = false;
            answer = 6 + rnd.Next(13);   // 6-18
            stars.Clear();
            int tries = 0;
            while (stars.Count < answer && tries++ < 500)
            {
                float x = .12f + R() * .76f, y = .14f + R() * .66f;
                bool ok = true;
                foreach (var s in stars) if ((s.x - x) * (s.x - x) + (s.y - y) * (s.y - y) < .012f) ok = false;
                if (ok) stars.Add(new Mark("Tiles/star", x, y, .1f + R() * .04f, -1, R() * 40 - 20));
            }
            answer = stars.Count;
            clock = 0;
            pause = 0;
            for (int i = 0; i < n; i++) { guess[i] = 0; style[i] = ZStyle.None; }
            Render();
        }

        public bool Guessing => clock >= ShowTime && clock < ShowTime + GuessTime && pause <= 0;

        void Render()
        {
            ClearMarks();
            for (int i = 0; i < n; i++)
            {
                if (clock < ShowTime) { big[i] = ""; small[i] = "Say!"; marks[i].AddRange(stars); }
                else if (pause <= 0)
                {
                    big[i] = guess[i].ToString();
                    small[i] = locked[i] ? "Kilitlendi" : "Azalt · Kilitle · Artır  (" + Math.Max(0, Math.Ceiling(ShowTime + GuessTime - clock)) + " sn)";
                    if (!locked[i])
                    {
                        marks[i].Add(new Mark("UI/Blue/arrow_basic_w", BtnX[0], BtnY, .16f));
                        marks[i].Add(new Mark("UI/Green/icon_checkmark", BtnX[1], BtnY, .16f));
                        marks[i].Add(new Mark("UI/Blue/arrow_basic_e", BtnX[2], BtnY, .16f));
                    }
                }
            }
        }

        protected override void Play(float dt)
        {
            if (pause > 0) { pause -= dt; if (pause <= 0) NewRound(); return; }
            clock += dt;
            Render();
            if (clock < ShowTime + GuessTime && Array.IndexOf(locked, false) >= 0) return;   // herkes kilitlediyse beklemeden bitir
            int best = -1, bd = int.MaxValue, ties = 0;
            for (int i = 0; i < n; i++)
            {
                int d = Math.Abs(guess[i] - answer);
                if (d < bd) { bd = d; best = i; ties = 1; } else if (d == bd) ties++;
            }
            for (int i = 0; i < n; i++) { big[i] = guess[i] + " / " + answer; small[i] = guess[i] == answer ? "Tam bildin!" : "Fark: " + Math.Abs(guess[i] - answer); }
            MarksAnswer();
            pause = 2.4f;
            // beraberlikte en yakınların hepsi puan alır; hiç dokunmayan (0) puan almaz
            var win = new List<int>();
            for (int i = 0; i < n; i++) if (Math.Abs(guess[i] - answer) == bd && guess[i] > 0) win.Add(i);
            foreach (var w in win) style[w] = ZStyle.Go;
            // tam bilip ilk kilitleyene ek puan
            if (firstLock >= 0 && guess[firstLock] == answer && win.Contains(firstLock)) { small[firstLock] = "İlk kilitleyen! +2"; scores[firstLock]++; }
            if (win.Count > 0) { Snd("good"); if (PointAll(win)) return; }
            else if (firstLock >= 0 && scores[firstLock] >= goal) { Finish(firstLock); return; }
        }

        void MarksAnswer() { ClearMarks(); for (int i = 0; i < n; i++) marks[i].AddRange(stars); }

        protected override void OnTap(int i, float x, float y)
        {
            if (!Guessing || locked[i] || y > BtnY + .15f) return;
            int k = -1;
            for (int q = 0; q < 3; q++) if (Math.Abs(x - BtnX[q]) < .15f) k = q;
            if (k == 0) guess[i] = Math.Max(0, guess[i] - 1);
            else if (k == 2) guess[i]++;
            else if (k == 1) { locked[i] = true; if (firstLock < 0) firstLock = i; }
            else return;
            Snd("tap");
            Render();
        }
    }
}
