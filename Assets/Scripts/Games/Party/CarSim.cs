using System;

namespace RO.Party
{
    public enum CarGameKind { Drag, Park, Dodge }
    public enum CPhase { Intro, Count, Play, RoundEnd, End }

    /// Aynı telefonda 2-4 kişilik arabalı mini oyunların kuralları (Unity'den bağımsız).
    /// Drag Yarışı: devir yeşil bölgedeyken bas, vites at; önce bitiren yarışı alır.
    /// Park Et: araba duvara doğru hızlanır, bas ve fren yap; çizgiye en yakın duran turu alır, duvara değen elenir.
    /// Şerit Kaç: üç şeritli yolda sola/sağa geç, engellere çarpma; en son kalan turu alır.
    /// Zamanı Step(dt) ilerletir; dokunuşları Tap(oyuncu, taraf) bildirir (taraf: -1 sol, +1 sağ).
    public class CarSim
    {
        public static readonly string[] Names = { "Drag Yarışı", "Park Et", "Şerit Kaç" };
        public static readonly string[] Rules =
        {
            "İbre yeşile gelince bas, vites at. Erken basarsan yavaşlarsın. Önce bitiren kazanır.",
            "Araba duvara gidiyor: bas ve fren yap. Çizgiye en yakın duran kazanır, duvara değen elenir.",
            "Sola ya da sağa dokunup şerit değiştir. Engellere çarpma, en son kalan kazanır.",
        };
        public static readonly string[] Short = { "Doğru anda vites at, önce bitir.", "Duvara en yakın dur, çarpma.", "Engellerden kaç, en son sen kal." };

        public const int Gears = 5, Lanes = 3;
        public const float GreenLo = 0.70f, GreenHi = 0.92f;
        /// Yeşil bölge vites yükseldikçe daralır: son vitesler ustalık ister.
        public static float GreenLoAt(int gear) => Math.Min(0.84f, GreenLo + 0.035f * (gear - 1));

        public class Car
        {
            public float pos, speed, rpm = 0.2f, flash;
            public int gear = 1, lane = 1, perfect;
            public bool done, out_, braking, crashed;
            public string tag = "";   // görünümde kısa yazı: "Süper!", "Erken!" ...
        }

        public class Obstacle { public int lane; public float y; }

        public readonly int n;
        public readonly CarGameKind kind;
        public readonly int goal;
        public readonly int[] scores;
        public readonly Car[] cars;
        public readonly System.Collections.Generic.List<Obstacle> obstacles = new System.Collections.Generic.List<Obstacle>();
        public CPhase phase = CPhase.Intro;
        public int winner = -1, roundWinner = -1, count, round;
        public float timer, roadSpeed, parkAccel, t;
        float spawnT;
        int finishOrder;
        readonly Random rnd;

        public event Action<string> Sound;   // "tick", "go", "good", "bad", "crash", "win", "shift", "brake"

        public CarSim(int players, CarGameKind k, int seed)
        {
            n = players; kind = k; rnd = new Random(seed);
            goal = 3;
            scores = new int[n];
            cars = new Car[n];
            ResetCars();
            timer = 1.8f;
        }

        float R() => (float)rnd.NextDouble();

        void ResetCars()
        {
            for (int i = 0; i < n; i++) cars[i] = new Car();
            obstacles.Clear();
            finishOrder = 0;
            roundWinner = -1;
        }

        public void Step(float dt)
        {
            if (phase == CPhase.End) return;
            t += dt;
            foreach (var c in cars) c.flash = Math.Max(0, c.flash - dt);
            if (phase == CPhase.Play) { Play(dt); return; }
            timer -= dt;
            if (timer > 0) return;
            switch (phase)
            {
                case CPhase.Intro: phase = CPhase.Count; count = 3; timer = 0.5f; Sound?.Invoke("tick"); break;
                case CPhase.Count:
                    count--;
                    if (count > 0) { timer = 0.5f; Sound?.Invoke("tick"); }
                    else StartRound();
                    break;
                case CPhase.RoundEnd:
                    ResetCars();
                    phase = CPhase.Count; count = 3; timer = 0.5f; Sound?.Invoke("tick");
                    break;
            }
        }

        void StartRound()
        {
            phase = CPhase.Play;
            round++;
            roadSpeed = 0.55f;
            parkAccel = 0.35f + R() * 0.35f;
            spawnT = 0.4f;
            Sound?.Invoke("go");
        }

        /// Vitese göre en yüksek hız (pist boyu 1 kabul edilir).
        public static float TopSpeed(int gear) => 0.035f + gear * 0.03f;

        void Play(float dt)
        {
            switch (kind)
            {
                case CarGameKind.Drag:
                    for (int i = 0; i < n; i++)
                    {
                        var c = cars[i];
                        if (c.done) continue;
                        // devir vitese göre giderek yavaş yükselir; tepede kalırsa motor zorlanır ve araba yavaşlar
                        c.rpm = Math.Min(1f, c.rpm + dt * (1.05f - c.gear * 0.11f));
                        float target = TopSpeed(c.gear) * (0.35f + 0.65f * c.rpm) * (c.rpm >= 0.999f ? 0.7f : 1f);
                        c.speed += (target - c.speed) * Math.Min(1, dt * 3f);
                        c.pos += c.speed * dt;
                        if (c.pos >= 1) { c.pos = 1; c.done = true; if (finishOrder++ == 0) EndRound(i); }
                    }
                    break;

                case CarGameKind.Park:
                    bool allStopped = true;
                    for (int i = 0; i < n; i++)
                    {
                        var c = cars[i];
                        if (c.done) continue;
                        allStopped = false;
                        if (c.braking) c.speed = Math.Max(0, c.speed - dt * 1.6f);
                        else c.speed += parkAccel * dt;
                        c.pos += c.speed * dt;
                        if (c.pos >= 1) { c.pos = 1; c.crashed = c.out_ = c.done = true; c.tag = "Çarptı!"; c.flash = 0.6f; Sound?.Invoke("crash"); }
                        else if (c.braking && c.speed <= 0) { c.done = true; c.tag = Math.Round((1 - c.pos) * 100) + " cm"; }
                    }
                    if (allStopped || Array.TrueForAll(cars, c => c.done))
                    {
                        int best = -1;
                        for (int i = 0; i < n; i++)
                            if (!cars[i].crashed && (best < 0 || cars[i].pos > cars[best].pos)) best = i;
                        EndRound(best);
                    }
                    break;

                case CarGameKind.Dodge:
                    roadSpeed += dt * 0.05f;
                    spawnT -= dt;
                    if (spawnT <= 0)
                    {
                        // her zaman en az bir şerit açık kalır
                        int free = rnd.Next(Lanes);
                        for (int l = 0; l < Lanes; l++)
                            if (l != free && R() < 0.55f) obstacles.Add(new Obstacle { lane = l, y = 1.1f });
                        spawnT = Math.Max(0.5f, 1.05f - round * 0.04f - t * 0.004f) / (roadSpeed / 0.55f);
                    }
                    foreach (var o in obstacles) o.y -= roadSpeed * dt;
                    obstacles.RemoveAll(o => o.y < -0.2f);
                    int alive = 0, last = -1;
                    for (int i = 0; i < n; i++)
                    {
                        var c = cars[i];
                        if (c.out_) continue;
                        foreach (var o in obstacles)
                            if (o.lane == c.lane && o.y < CarY + 0.06f && o.y > CarY - 0.06f)
                            {
                                c.out_ = c.crashed = true; c.tag = "Çarptı!"; c.flash = 0.6f; Sound?.Invoke("crash");
                                break;
                            }
                        if (!c.out_) { alive++; last = i; }
                    }
                    if (alive <= 1) EndRound(alive == 1 ? last : -1);
                    break;
            }
        }

        /// Şerit Kaç'ta arabaların yoldaki yüksekliği (0 alt, 1 üst).
        public const float CarY = 0.16f;

        public void Tap(int i, int side = 0)
        {
            if (i < 0 || i >= n || phase != CPhase.Play) return;
            var c = cars[i];
            switch (kind)
            {
                case CarGameKind.Drag:
                    if (c.done || c.gear >= Gears) return;
                    if (c.rpm >= GreenLoAt(c.gear) && c.rpm <= GreenHi)
                    {
                        c.gear++; c.rpm = 0.3f; c.speed += 0.02f; c.perfect++; c.tag = "Süper vites!"; c.flash = 0.35f;
                        Sound?.Invoke("shift");
                    }
                    else if (c.rpm < GreenLoAt(c.gear))
                    {
                        // erken: vites geçer ama araba boğulur
                        c.gear++; c.rpm = 0.1f; c.speed *= 0.6f; c.tag = "Erken!"; c.flash = 0.35f;
                        Sound?.Invoke("bad");
                    }
                    else
                    {
                        c.gear++; c.rpm = 0.25f; c.speed *= 0.85f; c.tag = "Geç!"; c.flash = 0.35f;
                        Sound?.Invoke("shift");
                    }
                    break;
                case CarGameKind.Park:
                    if (c.done || c.braking) return;
                    c.braking = true;
                    Sound?.Invoke("brake");
                    break;
                case CarGameKind.Dodge:
                    if (c.out_ || side == 0) return;
                    c.lane = Math.Max(0, Math.Min(Lanes - 1, c.lane + side));
                    break;
            }
        }

        void EndRound(int w)
        {
            if (phase != CPhase.Play) return;
            roundWinner = w;
            if (w >= 0)
            {
                scores[w]++;
                cars[w].tag = "Tur senin!";
                Sound?.Invoke("good");
                if (scores[w] >= goal) { winner = w; phase = CPhase.End; Sound?.Invoke("win"); return; }
            }
            phase = CPhase.RoundEnd;
            timer = 1.8f;
        }
    }
}
