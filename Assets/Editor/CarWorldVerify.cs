using System.Linq;
using System.Text;
using RO;
using RO.Cars;
using UnityEditor;
using UnityEngine;

/// Araba Dünyası: garaj (araba, geliştirme, boya), kariyer ödülleri, kayıt ve denge.
/// Denge: iyi oynayan bot temel arabayla Şehir'i geçer ama Dağ Yolu'nda zorlanır; geliştirilmiş arabayla her yarış kazanılır.
public static class CarWorldVerify
{
    [MenuItem("Reklamdaki Oyun/Araba Dünyasını doğrula")]
    public static void Run()
    {
        var sb = new StringBuilder();
        int bad = 0;
        void Check(string n, bool ok) { if (!ok) bad++; sb.AppendLine($"VERIFY cars {n}: {(ok ? "OK" : "FAIL")}"); }

        // garaj
        var g = new GarageSim(500, "");
        Check("start with Minik only", g.Owns(0) && !g.Owns(1) && g.car == 0 && g.TotalStars == 0);
        Check("buy Sokak for 400", g.BuyCar(1) == null && g.Owns(1) && g.car == 1 && g.coins == 100);
        Check("cannot buy Spor", g.BuyCar(2) != null && g.car == 1);
        Check("select owned car is free", g.BuyCar(0) == null && g.car == 0 && g.coins == 100);
        int c0 = g.PartCost(0);
        float sp = g.Speed;
        Check("engine upgrade raises speed", g.Upgrade(0) == null && g.Speed > sp && g.PartCost(0) > c0);
        g.coins = 100000;
        while (g.Upgrade(0) == null) { }
        Check("parts cap at 5", g.parts[0, 0] == GarageSim.MaxPart && g.PartCost(0) == -1);
        int k = Enumerable.Range(0, GarageSim.Paints.Length).First(i => !g.PaintOwned(i));
        int before = g.coins;
        Check("paint costs once", g.Paint(k) == null && g.coins == before - GarageSim.PaintPrice && g.Paint(k) == null && g.coins == before - GarageSim.PaintPrice);
        Check("better cars are faster", GarageSim.Cars.Zip(GarageSim.Cars.Skip(1), (a, b) => b.speed > a.speed && b.price > a.price).All(x => x));

        // kariyer
        var cr = new GarageSim(0, "");
        Check("city open, desert locked", cr.EventOpen(0) && !cr.EventOpen(1) && !cr.DistrictOpen(1));
        int r1 = cr.Finish(0, 2), r2 = cr.Finish(0, 3), r3 = cr.Finish(0, 3), r4 = cr.Finish(0, 0);
        Check($"rewards: first stars pay, replays small ({r1},{r2},{r3},{r4})", r1 > r2 && r2 > 0 && r3 == 15 + GarageSim.Events[0].reward / 6 && r4 == 0 && cr.stars[0] == 3 && cr.EventOpen(1));
        for (int e = 0; e < 5; e++) cr.stars[e] = 2;
        Check("8 stars open the desert", cr.DistrictOpen(1) && cr.EventOpen(5) && !cr.EventOpen(6));

        var re = new GarageSim(0, g.Serialize());
        Check("save roundtrip", re.Serialize() == g.Serialize());
        Check("corrupt save ignored", new GarageSim(0, "1|2|x|y|z|w").TotalStars == 0 && new GarageSim(0, "").Owns(0));
        Check("garage is in the cloud save", SaveSnapshot.StringKeys().Contains(CarWorldGame.Key));

        // denge: bot her yarışı temel ve geliştirilmiş arabayla oynar
        var basic = new GarageSim(0, "");
        var maxed = new GarageSim(1000000, "");
        maxed.BuyCar(4);
        for (int p = 0; p < 3; p++) while (maxed.Upgrade(p) == null) { }
        int cityBasic = 0, mountainBasic = 0, maxedWins = 0;
        foreach (var e in GarageSim.Events)
        {
            int sb0 = Bot(e, basic, 11), sm = Bot(e, maxed, 11);
            sb.AppendLine($"VERIFY cars   {e.id + 1,2}. {e.name,-16} {GarageSim.ModeNames[(int)e.mode],-12} temel {sb0}★  geliştirilmiş {sm}★");
            if (e.district == 0 && sb0 > 0) cityBasic++;
            if (e.district == 2 && sb0 > 0) mountainBasic++;
            if (sm > 0) maxedWins++;
        }
        Check($"basic car clears the city ({cityBasic}/5)", cityBasic == 5);
        Check($"mountain needs upgrades ({mountainBasic}/5 with basic car)", mountainBasic <= 3);
        Check($"upgraded car wins everything ({maxedWins}/{GarageSim.Events.Length})", maxedWins == GarageSim.Events.Length);

        // ekonomi: bütün garaj bölüm ve yarış kazançlarıyla uzun bir hedef
        int allCars = GarageSim.Cars.Sum(c => c.price);
        int racesFull = GarageSim.Events.Sum(e => e.reward);
        sb.AppendLine($"VERIFY cars economy: all cars {allCars} coins, full career pays {racesFull}");
        Check("garage is a long goal", allCars > racesFull * 3);

        sb.AppendLine(bad == 0 ? "VERIFY ALL OK" : "VERIFY FAILED " + bad);
        Debug.Log(sb.ToString());
        if (Application.isBatchMode && bad > 0) EditorApplication.Exit(2);
    }

    /// İyi oynayan bot: önündeki boş şeride geçer, altına yönelir, nitroyu hemen kullanır, vitesi yeşilde atar, freni zamanında basar.
    static int Bot(EventDef e, GarageSim g, int seed)
    {
        var r = new RaceSim(e, g, seed);
        for (int i = 0; i < 60 * 120 && r.state != RState.Done; i++)
        {
            float dt = 1 / 60f;
            if (r.state == RState.Run)
            {
                switch (r.mode)
                {
                    case Mode.Drag: if (r.rpm >= 0.8f) r.Action(); break;
                    case Mode.Park:
                    {
                        float decel = 1.1f + (3 + 9 * g.Grip) * 0.08f;
                        if (r.parkPos + r.parkSpeed * r.parkSpeed / (2 * decel) >= 0.975f) r.Action();
                        break;
                    }
                    default:
                    {
                        float Score(int lane)
                        {
                            float s = 0;
                            foreach (var th in r.things)
                            {
                                float dz = th.z - r.z;
                                if (th.lane != lane || th.hit || dz < -2 || dz > 30) continue;
                                if (th.kind == 0 || th.kind == 3) s -= 100 - dz;
                                else s += 5;
                            }
                            return s - System.Math.Abs(lane - r.lane) * 0.5f;
                        }
                        int best = r.lane;
                        for (int l = 0; l < RaceSim.Lanes; l++) if (Score(l) > Score(best) && System.Math.Abs(l - r.lane) == 1) best = l;
                        if (best != r.lane) r.Steer(best > r.lane ? 1 : -1);
                        if (r.nitroLeft >= 1) r.Action();
                        break;
                    }
                }
            }
            r.Step(dt);
        }
        return r.stars;
    }
}
