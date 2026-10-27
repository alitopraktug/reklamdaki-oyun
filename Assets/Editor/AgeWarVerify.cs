using System.Text;
using RO.War;
using UnityEditor;
using UnityEngine;

/// Çağlar Boyu Savaş: iyi oynayan bot her savaşı kazanmalı, hiç çağ atlamayan tembel bot ileri savaşları kaybetmeli;
/// çağ atlama, özel saldırı, öldürme ödülü ve nüfus sınırı kuralları.
public static class AgeWarVerify
{
    [MenuItem("Reklamdaki Oyun/Çağlar Boyu Savaşı doğrula")]
    public static void Run()
    {
        var sb = new StringBuilder();
        int bad = 0;
        void Check(string n, bool ok) { if (!ok) bad++; sb.AppendLine($"VERIFY war {n}: {(ok ? "OK" : "FAIL")}"); }

        // kurallar
        var s = new AgeWarSim(0, 1);
        Check("starts in stone age with gold for a few units", s.age == 0 && s.CanBuy(0) && !s.CanEvolve && s.SpecialReady);
        int g0 = (int)s.gold;
        s.Buy(0);
        Check("buying costs gold and spawns at our base", (int)s.gold == g0 - AgeWarSim.Units[0][0].cost && s.Population(0) == 1);
        s.gold = 100000;
        for (int i = 0; i < 40; i++) s.Buy(0);
        Check("population cap", s.Population(0) == AgeWarSim.MaxPop && !s.CanBuy(0));
        s.xp = AgeWarSim.EvolveXp[0];
        Check("evolve with enough xp", s.CanEvolve && s.Evolve() && s.age == 1 && s.xp == 0 && !s.CanEvolve);
        Check("units get stronger every age", AgeWarSim.Units[3][0].hp > AgeWarSim.Units[2][0].hp && AgeWarSim.Units[2][0].hp > AgeWarSim.Units[1][0].hp && AgeWarSim.Units[1][0].hp > AgeWarSim.Units[0][0].hp);
        Check("special has a cooldown", s.UseSpecial() && !s.SpecialReady && !s.UseSpecial());
        Check("boss battles 10 and 20", new AgeWarSim(9, 1).boss && new AgeWarSim(19, 1).boss && !new AgeWarSim(4, 1).boss);

        // denge
        int smartWins = 0, lazyLosses = 0, lazyEarly = 0, simpleLateLosses = 0;
        float minHp = 1;
        for (int l = 0; l < AgeWarSim.Levels; l++)
        {
            var (won, hp, ages, secs) = Play(l, 0);
            var (sw, shp, _, ssecs) = Play(l, 1);
            var (lw, lhp, _, lsecs) = Play(l, 2);
            if (won) smartWins++;
            if (!lw) lazyLosses++;
            if (sw && l < 5) lazyEarly++;
            if (!sw && l >= 10) simpleLateLosses++;
            if (won) minHp = Mathf.Min(minHp, hp);
            sb.AppendLine($"VERIFY war {l + 1,2}{(l % 10 == 9 ? " BOSS" : "     ")}: smart {(won ? "WIN " : "LOSE")} base {hp:P0} age {ages} in {secs:0}s | simple {(sw ? "win" : "lose")} {shp:P0} | lazy {(lw ? "win" : "lose")}");
        }
        Check($"smart player wins every battle ({smartWins}/{AgeWarSim.Levels})", smartWins == AgeWarSim.Levels);
        Check($"lazy player loses later battles ({lazyLosses}/{AgeWarSim.Levels})", lazyLosses >= 10);
        Check($"first battles forgiving: simple player wins {lazyEarly}/5", lazyEarly >= 3);
        Check($"later battles need real tactics: simple player loses {simpleLateLosses}/10", simpleLateLosses >= 4);

        sb.AppendLine(bad == 0 ? "VERIFY ALL OK" : "VERIFY FAILED " + bad);
        Debug.Log(sb.ToString());
        if (Application.isBatchMode && bad > 0) EditorApplication.Exit(2);
    }

    /// 0 akıllı: çağ atlar, özel saldırıyı kalabalığa kullanır, 3 yakın / 2 nişancı / 1 dev oranında üretir.
    /// 1 basit: çağ atlar ama yalnızca yakın dövüşçü basar, özel kullanmaz.
    /// 2 tembel: hep en ucuz yakın dövüşçü, hiç çağ atlamaz.
    static (bool won, float hp, int age, float secs) Play(int level, int mode)
    {
        var s = new AgeWarSim(level, 7 + level);
        int n = 0;
        for (int i = 0; i < 60 * 600 && s.state == WState.Play; i++)
        {
            if (mode == 1) { if (s.CanEvolve) s.Evolve(); s.Buy(0); }
            else if (mode == 0)
            {
                if (s.CanEvolve) s.Evolve();
                if (s.SpecialReady && s.Population(1) >= 3) s.UseSpecial();
                int want = n % 6 < 3 ? 0 : n % 6 < 5 ? 1 : 2;
                if (s.Buy(want)) n++;
            }
            else s.Buy(0);
            s.Step(1 / 30f);
        }
        return (s.state == WState.Won, s.baseHp / AgeWarSim.BaseHp, s.age, s.t);
    }
}
