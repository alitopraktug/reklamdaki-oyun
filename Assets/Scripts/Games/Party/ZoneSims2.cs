using System;
using System.Collections.Generic;

namespace RO.Party
{
    // ------------------------------------------------------------ Anahtar Kapma

    /// Ortada bir anahtar belirir; her köşede 4 renkli kilit (her tur karışır, herkeste aynı sıra).
    /// Anahtarın rengindeki kilide ilk dokunan puan alır, yanlış kilide dokunan o tur kilitlenir.
    /// Bazı turlarda anahtar yerine bomba çıkar: dokunan −1. 5 puan alan kazanır.
    public class KeySim : ZoneSim
    {
        public static readonly string[] Colors = { "red", "blue", "green", "yellow" };
        public const float LockY = .44f, HitX = .12f, HitY = .16f, BombChance = .2f, BombShow = 1.6f;
        public readonly int[] order = { 0, 1, 2, 3 };
        public readonly bool[] locked;
        public int key = -1;           // anahtarın rengi; -1 bekleme
        public bool bomb;
        float waitT, showT;

        public KeySim(int players, int seed) : base(players, seed, 5,
            "Anahtarın rengindeki kilide ilk sen dokun! Yanlış kilit: turu kaçırırsın. Bomba çıkarsa dokunma: −1.")
        { locked = new bool[n]; }

        public static float LockX(int slot) => .14f + slot * .24f;

        protected override void Begin() { NextRound(); }

        void NextRound()
        {
            key = -1; bomb = false;
            Array.Clear(locked, 0, n);
            waitT = .9f + R() * 1.2f;   // ne zaman çıkacağı bilinmesin
            // karıştır (herkes için aynı)
            for (int k = 3; k > 0; k--) { int j = rnd.Next(k + 1); int tmp = order[k]; order[k] = order[j]; order[j] = tmp; }
            Render();
        }

        protected override void Play(float dt)
        {
            if (key < 0 && !bomb)
            {
                waitT -= dt;
                if (waitT <= 0)
                {
                    if (R() < BombChance) { bomb = true; showT = BombShow; Snd("bad"); }
                    else { key = rnd.Next(4); Snd("go"); }
                    Render();
                }
                return;
            }
            if (bomb) { showT -= dt; if (showT <= 0) NextRound(); return; }
            // herkes yanlış kilide dokunduysa tur geçer
            bool all = true;
            for (int i = 0; i < n; i++) if (!locked[i]) all = false;
            if (all) NextRound();
        }

        void Render()
        {
            ClearMarks();
            for (int i = 0; i < n; i++)
            {
                small[i] = scores[i] + " / " + goal;
                big[i] = locked[i] ? "KİLİTLENDİN" : bomb ? "DOKUNMA!" : key < 0 ? "Bekle…" : "";
                style[i] = locked[i] || bomb ? ZStyle.Bad : key >= 0 ? ZStyle.Go : ZStyle.None;
                for (int s = 0; s < 4; s++)
                    marks[i].Add(new Mark("Tiles/lock_" + Colors[order[s]], LockX(s), LockY, .2f, -1, 0, locked[i] ? .35f : 1));
                if (bomb) marks[i].Add(new Mark("Tiles/bomb_active", .5f, .82f, .26f));
                else if (key >= 0 && !locked[i]) marks[i].Add(new Mark("Tiles/key_" + Colors[key], .5f, .82f, .26f));
            }
        }

        protected override void OnTap(int i, float x, float y)
        {
            if (locked[i]) return;
            if (bomb) { if (scores[i] > 0) scores[i]--; locked[i] = true; Snd("boom"); Render(); return; }
            if (key < 0) return;
            if (Math.Abs(y - LockY) > HitY) return;
            int slot = -1;
            for (int s = 0; s < 4; s++) if (Math.Abs(x - LockX(s)) < HitX) slot = s;
            if (slot < 0) return;
            if (order[slot] != key) { locked[i] = true; Snd("bad"); Render(); return; }
            Snd("good");
            if (Point(i)) return;
            NextRound();
        }
    }

    // ------------------------------------------------------------ Kasa Düellosu

    /// Her tur herkes gizlice bir kart seçer: Anahtar kilidi açar, Kilit bombayı kasaya kapatır, Bomba anahtarı uçurur.
    /// Kartlar birlikte açılır; her oyuncu yendiği rakip sayısı kadar puan alır. Aynı kart üst üste 3 kez seçilemez.
    public class DuelSim : ZoneSim
    {
        public static readonly string[] Cards = { "Anahtar", "Kilit", "Bomba" };
        public static readonly string[] Sprites = { "Tiles/key_yellow", "Tiles/lock_blue", "Tiles/bomb" };
        public const float PickTime = 4f, ShowTime = 2.2f, CardY = .43f;
        public readonly int[] pick, last, streak;
        public bool reveal;
        float clock;

        public DuelSim(int players, int seed) : base(players, seed, 6,
            "Gizlice kart seç! Anahtar kilidi açar, kilit bombayı kapatır, bomba anahtarı uçurur. Aynı kart en çok 2 kez üst üste.")
        {
            pick = new int[n]; last = new int[n]; streak = new int[n];
            for (int i = 0; i < n; i++) { pick[i] = -1; last[i] = -1; }
        }

        public static float CardX(int c) => .2f + c * .3f;
        /// a, b'yi yener mi: Anahtar(0) > Kilit(1) > Bomba(2) > Anahtar(0)
        public static bool Beats(int a, int b) => (a == 0 && b == 1) || (a == 1 && b == 2) || (a == 2 && b == 0);
        public bool Allowed(int i, int c) => !(c == last[i] && streak[i] >= 2);

        protected override void Begin() { NewRound(); }

        void NewRound()
        {
            reveal = false; clock = PickTime;
            for (int i = 0; i < n; i++) pick[i] = -1;
            Render();
        }

        protected override void Play(float dt)
        {
            clock -= dt;
            if (!reveal)
            {
                bool all = true;
                for (int i = 0; i < n; i++) if (pick[i] < 0) all = false;
                if (all || clock <= 0) Reveal();
                else Render();
                return;
            }
            if (clock <= 0) NewRound();
        }

        void Reveal()
        {
            // seçmeyen için rastgele (izinli) kart
            for (int i = 0; i < n; i++)
                if (pick[i] < 0) { int c; do c = rnd.Next(3); while (!Allowed(i, c)); pick[i] = c; }
            reveal = true; clock = ShowTime;
            var gained = new int[n];
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                    if (i != j && Beats(pick[i], pick[j])) gained[i]++;
            for (int i = 0; i < n; i++)
            {
                streak[i] = pick[i] == last[i] ? streak[i] + 1 : 1;
                last[i] = pick[i];
            }
            Snd(Array.Exists(gained, g => g > 0) ? "good" : "tap");
            Render(gained);
            // puanlar birlikte işlenir; hedefi geçen en yüksek puanlı kazanır (eşitlikte hepsi)
            int best = -1;
            for (int i = 0; i < n; i++) { scores[i] += gained[i]; if (scores[i] >= goal && (best < 0 || scores[i] > scores[best])) best = i; }
            if (best >= 0)
            {
                Finish(best);
                for (int i = 0; i < n; i++) if (scores[i] == scores[best]) { big[i] = "KAZANDIN!"; style[i] = ZStyle.Win; }
            }
        }

        void Render(int[] gained = null)
        {
            ClearMarks();
            for (int i = 0; i < n; i++)
            {
                small[i] = scores[i] + " / " + goal + " puan";
                if (reveal)
                {
                    big[i] = gained != null && gained[i] > 0 ? "+" + gained[i] : "0";
                    style[i] = gained != null && gained[i] > 0 ? ZStyle.Go : ZStyle.Bad;
                    // herkesin kartı: kendi kartın büyük, rakiplerinki üstte küçük
                    marks[i].Add(new Mark(Sprites[pick[i]], .5f, CardY, .24f));
                    int k = 0;
                    for (int j = 0; j < n; j++)
                        if (j != i) marks[i].Add(new Mark(Sprites[pick[j]], .3f + .2f * k++, .84f, .12f, j));
                    continue;
                }
                style[i] = ZStyle.None;
                if (pick[i] >= 0) { big[i] = "HAZIR"; continue; }
                big[i] = Math.Max(0, Math.Ceiling(clock)) + "";
                for (int c = 0; c < 3; c++)
                    marks[i].Add(new Mark(Sprites[c], CardX(c), CardY, .22f, -1, 0, Allowed(i, c) ? 1 : .25f));
            }
        }

        protected override void OnTap(int i, float x, float y)
        {
            if (reveal || pick[i] >= 0 || Math.Abs(y - CardY) > .18f) return;
            for (int c = 0; c < 3; c++)
                if (Math.Abs(x - CardX(c)) < .14f && Allowed(i, c)) { pick[i] = c; Snd("tap"); Render(); return; }
        }
    }

    // ------------------------------------------------------------ Halat Çek

    /// İki takım (çift ve tek köşeler) halatı çeker. Lamba yeşilken çekiş 3 kat güçlü: körlemesine değil ritimle çek.
    /// Bayrağı kendi tarafına getiren takım turu alır; süre biterse bayrak hangi yarıdaysa. 3 tur alan kazanır.
    public class TugSim : ZoneSim
    {
        public const float Beat = .9f, OnWindow = .3f, Strong = .045f, Weak = .012f, RoundTime = 20f;
        public float rope;     // +1: çift takım (0, 2), −1: tek takım (1, 3)
        float clock, roundT;
        public readonly int[] teamScore = new int[2];

        public TugSim(int players, int seed) : base(players, seed, 3,
            "Halatı kendi tarafına çek! Lamba YEŞİLKEN dokunmak 3 kat güçlü. Çift köşeler bir takım, tek köşeler bir takım.")
        { }

        public static int Team(int i) => i % 2;
        public bool OnBeat => (clock % Beat) < OnWindow;

        protected override void Begin() { rope = 0; roundT = RoundTime; Render(); }

        protected override void Play(float dt)
        {
            clock += dt;
            roundT -= dt;
            if (rope >= 1 || rope <= -1 || roundT <= 0) { EndRound(); return; }
            Render();
        }

        void EndRound()
        {
            int team = rope > 0 ? 0 : rope < 0 ? 1 : -1;
            var who = new List<int>();
            for (int i = 0; i < n; i++) if (team < 0 || Team(i) == team) who.Add(i);
            if (team >= 0) teamScore[team]++;
            Snd("good");
            if (PointAll(who))
            {
                // takımın hepsi kazanır
                for (int i = 0; i < n; i++) if (team < 0 || Team(i) == team) { big[i] = "KAZANDINIZ!"; style[i] = ZStyle.Win; }
                return;
            }
            rope = 0; roundT = RoundTime;
            Render();
        }

        void Render()
        {
            ClearMarks();
            bool on = OnBeat;
            for (int i = 0; i < n; i++)
            {
                float mine = Team(i) == 0 ? rope : -rope;   // her köşede kendi takımı solda
                big[i] = on ? "ÇEK!" : "";
                style[i] = on ? ZStyle.Go : ZStyle.None;
                small[i] = (Team(i) == 0 ? "ÇİFT" : "TEK") + " takım · " + scores[i] + "/" + goal + " · " + Math.Max(0, Math.Ceiling(roundT)) + " sn";
                for (int k = 0; k < 7; k++) marks[i].Add(new Mark("Tiles/rope", .1f + k * .133f, .78f, .14f, -1, 90));
                marks[i].Add(new Mark("Tiles/flag_" + (mine >= 0 ? "green" : "red") + "_a", .5f - mine * .4f, .8f, .12f));
                marks[i].Add(new Mark(on ? "Tiles/gem_green" : "Tiles/gem_red", .5f, .44f, on ? .22f : .15f, -1, 0, on ? 1 : .5f));
            }
        }

        protected override void OnTap(int i, float x, float y)
        {
            float p = OnBeat ? Strong : Weak;
            // kalabalık takım avantajı olmasın: kişi başı güç takım büyüklüğüne bölünür
            int size = 0;
            for (int k = 0; k < n; k++) if (Team(k) == Team(i)) size++;
            rope += (Team(i) == 0 ? 1 : -1) * p * 2f / Math.Max(1, size);
            Snd(OnBeat ? "tap" : "tick");
        }
    }
}
