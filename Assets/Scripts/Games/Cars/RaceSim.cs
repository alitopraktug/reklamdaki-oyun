using System;
using System.Collections.Generic;

namespace RO.Cars
{
    public enum RState { Count, Run, Done }

    /// Araba Dünyası'nın tek bir yarışı. Yol 3 şeritli, mesafeler metre, hızlar m/sn.
    /// Arabanın değerleri (GarageSim.Speed/Accel/Grip/NitroPower) yarışı gerçekten etkiler.
    /// Girdi: Steer(-1/+1) şerit değiştirir, Action() moda göre nitro / vites / fren. Unity'den bağımsızdır.
    public class RaceSim
    {
        public const int Lanes = 3;
        public class Thing { public int lane, kind; public float z, speed; public bool hit; }   // kind: 0 trafik, 1 nitro, 2 altın, 3 koni
        public class Rival { public float z, v, target; public int lane; }

        public readonly EventDef ev;
        public readonly Mode mode;
        public readonly float top, accel, grip, nitroPower, diff;
        public readonly float length, timeLimit;
        readonly Random rnd;

        public RState state = RState.Count;
        public float t, count = 3, z, v, laneX = 1, flash, nitro, nitroLeft;
        public int lane = 1, place, coins, coinsSpawned, stars, perfect, gear = 1;
        public float rpm = .2f, policeGap = 60, parkPos, parkSpeed;
        public bool braking, crashed, caught;
        public string result = "", tag = "";
        public float tagT;
        public readonly List<Thing> things = new List<Thing>();
        public readonly List<Rival> rivals = new List<Rival>();
        float spawnZ;

        public event Action<string> Sound;

        public RaceSim(EventDef e, GarageSim g, int seed)
        {
            ev = e; mode = e.mode; diff = e.difficulty; rnd = new Random(seed);
            top = 28 + 34 * g.Speed;
            accel = 6 + 12 * g.Accel;
            grip = 3 + 9 * g.Grip;
            nitroPower = g.NitroPower;
            length = mode == Mode.Sprint ? 900 + 400 * diff : mode == Mode.Drag ? 400 : 0;
            timeLimit = mode == Mode.Chase ? 28 + 14 * diff : mode == Mode.Coins ? 30 : 0;
            if (mode == Mode.Sprint)
                for (int i = 0; i < 3; i++)
                {
                    // rakipler: zorluk arttıkça hızlı; biri hep oyuncunun taban hızına yakın
                    float target = 24 + 34 * (0.2f + diff * 0.7f) * (0.9f + 0.08f * i);
                    rivals.Add(new Rival { z = -6 * (i + 1), lane = i, target = target });
                }
            if (mode == Mode.Drag) rivals.Add(new Rival { z = 0, lane = 2 });
            spawnZ = 60;
            nitroLeft = mode == Mode.Sprint || mode == Mode.Chase ? 1 : 0;
        }

        float R() => (float)rnd.NextDouble();
        public float Progress => mode == Mode.Sprint || mode == Mode.Drag ? Math.Min(1, z / length) : timeLimit > 0 ? Math.Min(1, t / timeLimit) : parkPos;
        public float TimeLeft => Math.Max(0, timeLimit - t);
        public bool Boosting => nitro > 0;

        public void Steer(int dir)
        {
            if (state != RState.Run || mode == Mode.Drag || mode == Mode.Park) return;
            lane = Math.Max(0, Math.Min(Lanes - 1, lane + dir));
        }

        public void Action()
        {
            if (state != RState.Run) return;
            switch (mode)
            {
                case Mode.Drag:
                    if (gear >= 5) return;
                    if (rpm >= .7f && rpm <= .92f) { gear++; rpm = .3f; v += 2; perfect++; Tag("Süper vites!"); Sound?.Invoke("shift"); }
                    else if (rpm < .7f) { gear++; rpm = .1f; v *= .7f; Tag("Erken!"); Sound?.Invoke("bad"); }
                    else { gear++; rpm = .25f; v *= .9f; Tag("Geç!"); Sound?.Invoke("shift"); }
                    break;
                case Mode.Park:
                    if (!braking) { braking = true; Sound?.Invoke("brake"); }
                    break;
                default:
                    if (nitroLeft > 0 && nitro <= 0) { nitroLeft -= 1; nitro = 1.6f + nitroPower * 3f; Tag("NİTRO!"); Sound?.Invoke("nitro"); }
                    break;
            }
        }

        void Tag(string s) { tag = s; tagT = 1.1f; }

        public void Step(float dt)
        {
            if (state == RState.Done) return;
            flash = Math.Max(0, flash - dt);
            tagT = Math.Max(0, tagT - dt);
            if (state == RState.Count)
            {
                float before = count;
                count -= dt;
                if (Math.Ceiling(count) != Math.Ceiling(before)) Sound?.Invoke(count <= 0 ? "go" : "tick");
                if (count <= 0) state = RState.Run;
                return;
            }
            t += dt;
            laneX += (lane - laneX) * Math.Min(1, dt * grip);
            switch (mode)
            {
                case Mode.Drag: StepDrag(dt); break;
                case Mode.Park: StepPark(dt); break;
                default: StepRoad(dt); break;
            }
        }

        // ------------------------------------------------------------ şeritli yol: Sprint, Polis Kaçışı, Altın Yolu

        void StepRoad(float dt)
        {
            float boost = nitro > 0 ? 1 + nitroPower : 1;
            nitro = Math.Max(0, nitro - dt);
            float target = top * boost * (mode == Mode.Coins ? .8f : 1);
            v += Math.Sign(target - v) * Math.Min(Math.Abs(target - v), accel * dt * (v > target ? 3 : 1));
            z += v * dt;

            // önde yeni sıra: trafik / nitro / altın; her sırada en az bir şerit açık
            while (spawnZ < z + 160)
            {
                spawnZ += Math.Max(14, 34 - diff * 18) * Math.Max(1f, top / 40f) * (0.8f + R() * 0.5f);   // hızlı arabada sıralar seyrekleşir
                int free = rnd.Next(Lanes);
                for (int l = 0; l < Lanes; l++)
                {
                    if (l == free)
                    {
                        if (mode == Mode.Coins) { for (int k = 0; k < 3; k++) things.Add(new Thing { lane = l, kind = 2, z = spawnZ + k * 4 }); coinsSpawned += 3; }
                        else if (R() < 0.12f) things.Add(new Thing { lane = l, kind = 1, z = spawnZ });
                        continue;
                    }
                    if (R() < 0.35f + diff * 0.35f)
                        things.Add(new Thing { lane = l, kind = mode == Mode.Coins ? 3 : 0, z = spawnZ, speed = mode == Mode.Coins ? 0 : 12 + R() * 8 });
                }
            }
            foreach (var th in things)
            {
                th.z += th.speed * dt;
                if (th.hit || Math.Abs(th.z - z) > 3.2f || Math.Abs(th.lane - laneX) > 0.55f) continue;
                th.hit = true;
                switch (th.kind)
                {
                    case 0: case 3: v *= .45f; flash = .5f; nitro = 0; Tag("Çarptın!"); Sound?.Invoke("crash"); break;
                    case 1: nitroLeft = Math.Min(3, nitroLeft + 1); Tag("+Nitro"); Sound?.Invoke("pickup"); break;
                    case 2: coins++; Sound?.Invoke("coin"); break;
                }
            }
            things.RemoveAll(th => th.z < z - 20 || (th.hit && th.kind != 0 && th.kind != 3));

            if (mode == Mode.Sprint)
            {
                foreach (var r in rivals)
                {
                    float rt = r.target * (1 + 0.04f * (float)Math.Sin(t * 0.7 + r.lane));
                    r.v += Math.Sign(rt - r.v) * Math.Min(Math.Abs(rt - r.v), 9 * dt);
                    r.z += r.v * dt;
                }
                if (z >= length) EndSprint();
            }
            else if (mode == Mode.Chase)
            {
                float vp = 22 + 34 * (0.2f + diff * 0.45f);   // polis hızı sabit: hızlı araba gerçekten kaçar
                policeGap += (v - vp) * dt;
                policeGap = Math.Min(policeGap, 80);
                if (policeGap <= 0) { caught = true; End(0, "Yakalandın! Trafiğe çarpmamaya çalış, nitroyu kaçış için sakla."); return; }
                if (t >= timeLimit) End(policeGap > 40 ? 3 : policeGap > 18 ? 2 : 1, "Polisi atlattın!");
            }
            else if (mode == Mode.Coins && t >= timeLimit)
            {
                float f = coinsSpawned == 0 ? 0 : coins / (float)coinsSpawned;
                End(f >= .7f ? 3 : f >= .45f ? 2 : f >= .2f ? 1 : 0, coins + " altın topladın.");
            }
        }

        void EndSprint()
        {
            place = 1;
            foreach (var r in rivals) if (r.z > z) place++;
            End(Math.Max(0, 4 - place), place == 1 ? "Birinci geldin!" : place + ". oldun.");
        }

        // ------------------------------------------------------------ Drag

        public static float GearTop(int gear) => 0.18f + gear * 0.16f;

        void StepDrag(float dt)
        {
            rpm = Math.Min(1f, rpm + dt * (1.1f - gear * 0.11f) * (0.8f + accel / 18f * 0.5f));
            float target = top * GearTop(gear) * (0.35f + 0.65f * rpm) * (rpm >= .999f ? .7f : 1);
            v += (target - v) * Math.Min(1, dt * 3f);
            z += v * dt;
            // rakip: zorluğa göre iyi vites atar
            var r = rivals[0];
            float rTop = 20 + 34 * (0.2f + diff * 0.65f);
            r.v += (rTop * (0.55f + 0.45f * Math.Min(1, t / 9f)) - r.v) * Math.Min(1, dt * 2f);
            r.z += r.v * dt;
            if (z >= length || r.z >= length)
            {
                bool win = z >= length && z >= r.z;
                End(win ? (perfect >= 3 ? 3 : 2) : 0, win ? "Drag'i kazandın! " + perfect + " süper vites." : "Rakip senden önce bitirdi. Vitesleri yeşilde at.");
            }
        }

        // ------------------------------------------------------------ Park

        void StepPark(float dt)
        {
            float a = 0.25f + diff * 0.35f;
            if (braking) parkSpeed = Math.Max(0, parkSpeed - dt * (1.1f + grip * 0.08f));
            else parkSpeed += a * dt;
            parkPos += parkSpeed * dt;
            if (parkPos >= 1) { parkPos = 1; crashed = true; flash = .6f; Sound?.Invoke("crash"); End(0, "Duvara çarptın! Biraz daha erken fren yap."); return; }
            if (braking && parkSpeed <= 0)
            {
                int cm = (int)Math.Round((1 - parkPos) * 100);
                End(cm <= 6 ? 3 : cm <= 16 ? 2 : cm <= 35 ? 1 : 0, "Duvara " + cm + " cm kala durdun.");
            }
        }

        void End(int s, string msg)
        {
            if (state == RState.Done) return;
            state = RState.Done;
            stars = s;
            result = msg;
            Sound?.Invoke(s > 0 ? "win" : "lose");
        }
    }
}
