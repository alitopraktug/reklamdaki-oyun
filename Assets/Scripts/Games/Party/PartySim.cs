using System;

namespace RO.Party
{
    public enum PGame { Reflex, Mash, Stroop }
    public enum Phase { Intro, Count, Wait, Go, Show, Gap, Result, End }
    public enum ZStyle { None, Go, Bad, Win }

    /// Aynı telefonda 2-4 kişilik parti oyunlarının kuralları. Zamanı Step(dt) ilerletir, dokunuşları Tap(i) bildirir.
    /// Görünüm yalnızca big/style/bigColor dizilerini çizer; böylece kurallar başsız test edilebilir.
    public class PartySim
    {
        public static readonly string[] Names = { "Hızlı Parmak", "Tıklama Yarışı", "Renk Tuzağı" };
        public static readonly string[] Rules =
        {
            "Alanın yeşile dönünce ilk sen bas. Erken basan puan kaybeder.",
            "Başla deyince alanına durmadan bas. 40'a ilk ulaşan kazanır.",
            "Yazı ile rengi aynıysa ilk sen bas. Farklıysa basarsan puan kaybedersin.",
        };
        public static readonly string[] Words = { "KIRMIZI", "MAVİ", "SARI", "YEŞİL", "MOR" };

        public readonly int n;
        public readonly PGame game;
        public readonly int goal;
        public readonly int[] scores;
        public readonly string[] big;
        public readonly ZStyle[] style;
        public readonly bool[] locked;
        public int bigColor = -1;     // Renk Tuzağı'nda yazının boyandığı renk (Words dizini)
        public Phase phase = Phase.Intro;
        public int winner = -1, count;
        public bool match;
        public string rule;
        float timer;
        readonly Random rnd;

        public event Action<string> Sound;   // "go", "good", "bad", "tick", "win", "tap"
        public event Action Changed;

        public PartySim(int players, PGame g, int seed)
        {
            n = players; game = g; rnd = new Random(seed);
            goal = g == PGame.Mash ? 40 : 5;
            scores = new int[n]; big = new string[n]; style = new ZStyle[n]; locked = new bool[n];
            rule = Rules[(int)g];
            All(Names[(int)g], ZStyle.None);
            timer = 2.6f;
        }

        void All(string s, ZStyle st) { for (int i = 0; i < n; i++) { big[i] = s; style[i] = st; } }

        public void Step(float dt)
        {
            if (phase == Phase.End) return;
            timer -= dt;
            if (timer > 0) return;
            switch (phase)
            {
                case Phase.Intro: rule = ""; count = 3; phase = Phase.Count; All("3", ZStyle.None); bigColor = -1; timer = 0.65f; Sound?.Invoke("tick"); break;
                case Phase.Count:
                    count--;
                    if (count > 0) { All(count.ToString(), ZStyle.None); timer = 0.65f; Sound?.Invoke("tick"); }
                    else Begin();
                    break;
                case Phase.Wait: phase = Phase.Go; for (int i = 0; i < n; i++) { big[i] = locked[i] ? "Kilitli" : "BAS!"; style[i] = locked[i] ? ZStyle.Bad : ZStyle.Go; } Sound?.Invoke("go"); break;
                case Phase.Result: NextRound(); break;
                case Phase.Show: phase = Phase.Gap; All("…", ZStyle.None); bigColor = -1; timer = 0.45f; break;
                case Phase.Gap: NextRound(); break;
            }
            Changed?.Invoke();
        }

        void Begin()
        {
            if (game == PGame.Mash) { phase = Phase.Go; All("BAS!", ZStyle.Go); timer = float.MaxValue; Sound?.Invoke("go"); }
            else NextRound();
        }

        void NextRound()
        {
            Array.Clear(locked, 0, n);
            if (game == PGame.Reflex)
            {
                phase = Phase.Wait;
                All("Bekle…", ZStyle.None);
                timer = 1.4f + (float)rnd.NextDouble() * 2.6f;
            }
            else
            {
                phase = Phase.Show;
                int w = rnd.Next(Words.Length);
                match = rnd.NextDouble() < 0.45;
                int c = w;
                if (!match) { c = rnd.Next(Words.Length - 1); if (c >= w) c++; }
                All(Words[w], ZStyle.None);
                bigColor = c;
                timer = match ? 2.0f : 1.7f;
            }
        }

        public void Tap(int i)
        {
            if (i < 0 || i >= n || phase == Phase.End) return;
            if (game == PGame.Reflex)
            {
                if (phase == Phase.Wait && !locked[i])
                {
                    locked[i] = true;
                    scores[i] = Math.Max(0, scores[i] - 1);
                    big[i] = "Erken!"; style[i] = ZStyle.Bad;
                    Sound?.Invoke("bad");
                }
                else if (phase == Phase.Go && !locked[i]) Point(i, "+1", "Geç!", 1.2f);
                else return;
            }
            else if (game == PGame.Mash)
            {
                if (phase != Phase.Go) return;
                scores[i]++;
                if (scores[i] % 5 == 0) Sound?.Invoke("tap");
                if (scores[i] >= goal) Finish(i);
            }
            else
            {
                if (phase != Phase.Show || locked[i]) return;
                if (match) { bigColor = -1; Point(i, "Doğru!", "Geç!", 0.9f); }
                else
                {
                    locked[i] = true;
                    scores[i] = Math.Max(0, scores[i] - 1);
                    big[i] = "Tuzak!"; style[i] = ZStyle.Bad;
                    Sound?.Invoke("bad");
                }
            }
            Changed?.Invoke();
        }

        void Point(int i, string me, string others, float pause)
        {
            scores[i]++;
            for (int k = 0; k < n; k++) { big[k] = k == i ? me : others; style[k] = k == i ? ZStyle.Go : ZStyle.None; }
            Sound?.Invoke("good");
            if (scores[i] >= goal) { Finish(i); return; }
            phase = Phase.Result;
            timer = pause;
        }

        void Finish(int w)
        {
            winner = w;
            phase = Phase.End;
            bigColor = -1;
            for (int k = 0; k < n; k++) { big[k] = k == w ? "KAZANDIN!" : "Kaybettin"; style[k] = k == w ? ZStyle.Win : ZStyle.None; }
            Sound?.Invoke("win");
        }
    }
}
