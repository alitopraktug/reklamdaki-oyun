using System.Collections.Generic;
using System.Text;
using RO.War;
using UnityEditor;
using UnityEngine;

/// Çağlar Boyu Savaş: iyi oynayan bot her savaşı kazanmalı, hiç çağ atlamayan tembel bot ileri savaşları kaybetmeli;
/// çağ atlama, özel saldırı, öldürme ödülü, nüfus sınırı, kuleler, 4. asker ve düşmanın karşı asker seçmesi.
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

        // 4. asker: her çağın en pahalı ve en güçlü askeri
        bool legends = true;
        for (int a = 0; a < AgeWarSim.Ages.Length; a++)
        {
            var u = AgeWarSim.Units[a];
            legends &= u.Length == AgeWarSim.Kinds && u[3].cost > u[2].cost * 2 && u[3].hp > u[2].hp && u[3].dmg > u[2].dmg;
            if (a > 0) legends &= u[3].hp > AgeWarSim.Units[a - 1][3].hp && u[3].dmg > AgeWarSim.Units[a - 1][3].dmg;
        }
        Check("every age has a 4th, priciest and strongest unit", legends);

        // kuleler
        var k = new AgeWarSim(0, 1) { gold = 1000 };
        int changed = 0;
        k.TowerChanged += (side, slot) => changed++;
        bool built = k.BuildTower(0);
        Check("tower costs gold and fills the slot", built && (int)k.gold == 1000 - AgeWarSim.Towers[0].cost && k.towers[0][0] != null && changed == 1);
        Check("same-age tower can't be rebuilt in a full slot", !k.CanBuildTower(0) && !k.BuildTower(0) && k.CanBuildTower(1));
        int before = (int)k.gold, refund = k.SellTower(0);
        Check("selling gives half back and empties the slot", refund == AgeWarSim.Towers[0].cost / 2 && (int)k.gold == before + refund && k.towers[0][0] == null && k.SellTower(0) == 0);
        k.BuildTower(0);
        k.xp = AgeWarSim.EvolveXp[0];
        k.Evolve();
        int upCost = k.TowerCostFor(0);
        Check("new age: old tower trades in for the stronger one", upCost == AgeWarSim.Towers[1].cost - AgeWarSim.Towers[0].cost / 2 && k.BuildTower(0) && k.towers[0][0].age == 1);
        bool towersGrow = true;
        for (int a = 1; a < AgeWarSim.Towers.Length; a++)
            towersGrow &= AgeWarSim.Towers[a].dmg > AgeWarSim.Towers[a - 1].dmg && AgeWarSim.Towers[a].cost > AgeWarSim.Towers[a - 1].cost;
        Check("towers get stronger every age", towersGrow && AgeWarSim.Towers.Length == AgeWarSim.Ages.Length);
        var (killsWith, hpWith, shots) = TowerOnly(true);
        var (_, hpWithout, _) = TowerOnly(false);
        Check($"a tower alone shoots attackers ({shots} shots, {killsWith} kills, base {hpWith:0} vs {hpWithout:0} without)", shots > 0 && killsWith >= 3 && hpWith > hpWithout);
        var e = new AgeWarSim(12, 1) { enemyAge = 1, enemyGold = 10000 };
        e.Step(1 / 30f);
        var early = new AgeWarSim(2, 1) { enemyAge = 1, enemyGold = 10000 };
        early.Step(1 / 30f);
        Check("enemy builds towers in later battles only", e.towers[1][0] != null && early.towers[1][0] == null);

        // düşman karşı asker yollar
        Check("counter table: giant vs melee, melee vs ranged, ranged vs giant", AgeWarSim.CounterOf(0) == 2 && AgeWarSim.CounterOf(1) == 0 && AgeWarSim.CounterOf(2) == 1);
        var vsMelee = EnemyMix(0);
        var vsRanged = EnemyMix(1);
        var vsGiant = EnemyMix(2);
        sb.AppendLine($"VERIFY war enemy mix (melee/ranged/giant/legend) vs melee {Mix(vsMelee)} | vs ranged {Mix(vsRanged)} | vs giants {Mix(vsGiant)}");
        Check("player spams ranged -> enemy rushes melee", vsRanged[0] >= 0.85f);
        Check("player spams giants -> enemy sends ranged", vsGiant[1] >= 0.5f);
        Check("player spams melee -> enemy sends more giants", vsMelee[2] >= 0.12f && vsMelee[2] > vsGiant[2] * 2 && vsMelee[2] > vsRanged[2] * 2);

        // denge: akıllı bot her savaşı 3 denemenin en az 2'sinde (boss'ta en az 1'inde) kazanmalı
        int smartWins = 0, lazyLosses = 0, lazyEarly = 0, simpleLateLosses = 0, counters = 0;
        for (int l = 0; l < AgeWarSim.Levels; l++)
        {
            int wins = 0;
            var (won, hp, ages, secs, cnt) = Play(l, 0, 7 + l);
            if (won) wins++;
            if (Play(l, 0, 1007 + l).won) wins++;
            if (Play(l, 0, 2007 + l).won) wins++;
            bool boss = l % 10 == 9;
            if (wins >= (boss ? 1 : 2)) smartWins++;
            counters += cnt;
            var sp = Play(l, 1, 7 + l);
            var lp = Play(l, 2, 7 + l);
            if (!lp.won) lazyLosses++;
            if (sp.won && l < 5) lazyEarly++;
            if (!sp.won && l >= 10) simpleLateLosses++;
            sb.AppendLine($"VERIFY war {l + 1,2}{(boss ? " BOSS" : "     ")}: smart {wins}/3 (first: {(won ? "WIN " : "LOSE")} base {hp:P0} age {ages} in {secs:0}s, {cnt} counter units) | simple {(sp.won ? "win" : "lose")} {sp.hp:P0} | lazy {(lp.won ? "win" : "lose")}");
        }
        Check($"smart player wins every battle ({smartWins}/{AgeWarSim.Levels})", smartWins == AgeWarSim.Levels);
        Check($"lazy player loses later battles ({lazyLosses}/{AgeWarSim.Levels})", lazyLosses >= 10);
        Check($"first battles forgiving: simple player wins {lazyEarly}/5", lazyEarly >= 3);
        Check($"later battles need real tactics: simple player loses {simpleLateLosses}/10", simpleLateLosses >= 4);
        Check($"enemy actually counters during battles ({counters} counter units)", counters >= 50);

        sb.AppendLine(bad == 0 ? "VERIFY ALL OK" : "VERIFY FAILED " + bad);
        Debug.Log(sb.ToString());
        if (Application.isBatchMode && bad > 0) EditorApplication.Exit(2);
    }

    static string Mix(float[] m) => $"{m[0]:P0}/{m[1]:P0}/{m[2]:P0}/{m[3]:P0}";

    /// İlk savaşta hiç asker basmadan, yalnızca bir kuleyle 60 sn dayanmak.
    static (int kills, float hp, int shots) TowerOnly(bool tower)
    {
        var s = new AgeWarSim(0, 1) { gold = 1000 };
        int shots = 0;
        s.TowerShot += (t, u) => shots++;
        if (tower) s.BuildTower(0);
        for (int i = 0; i < 60 * 30 && s.state == WState.Play; i++) s.Step(1 / 30f);
        return (s.kills, s.baseHp, shots);
    }

    /// Oyuncu 150 sn boyunca hep aynı türde asker basarsa düşman hangi türleri yollar (12. savaş, 3 deneme).
    static float[] EnemyMix(int kind)
    {
        var count = new int[AgeWarSim.Kinds];
        int n = 0;
        for (int seed = 3; seed <= 5; seed++)
        {
            var s = new AgeWarSim(11, seed);
            s.Spawned += u => { if (u.side == 1) { count[u.kind]++; n++; } };
            for (int i = 0; i < 150 * 30 && s.state == WState.Play; i++)
            {
                if (s.gold < 1000) s.gold = 1000;
                s.Buy(kind);
                s.Step(1 / 30f);
            }
        }
        var m = new float[AgeWarSim.Kinds];
        for (int i = 0; i < m.Length; i++) m[i] = count[i] / (float)Mathf.Max(1, n);
        return m;
    }

    /// 0 akıllı: çağ atlar, özel saldırıyı kalabalığa kullanır, kule kurup çağ atlayınca yeniler,
    ///   3 yakın / 2 nişancı / 1 dev / 1 efsane oranında üretir, sıranın yarısında düşmanın ordusuna karşı asker basar,
    ///   ordusu boşken pahalı asker için para biriktirmez.
    /// 1 basit: çağ atlar ama yalnızca yakın dövüşçü basar, özel ve kule kullanmaz.
    /// 2 tembel: hep en ucuz yakın dövüşçü, hiç çağ atlamaz.
    static (bool won, float hp, int age, float secs, int counters) Play(int level, int mode, int seed)
    {
        var s = new AgeWarSim(level, seed);
        int n = 0;
        for (int i = 0; i < 60 * 600 && s.state == WState.Play; i++)
        {
            if (mode == 1) { if (s.CanEvolve) s.Evolve(); s.Buy(0); }
            else if (mode == 0)
            {
                if (s.CanEvolve) s.Evolve();
                if (s.SpecialReady && s.Population(1) >= 3) s.UseSpecial();
                for (int slot = 0; slot < (s.age >= 2 ? 2 : 1); slot++)
                {
                    int c = s.TowerCostFor(slot);
                    if (c < int.MaxValue && s.gold >= c + AgeWarSim.Units[s.age][1].cost * 2) s.BuildTower(slot);
                }
                int want = n % 7 < 3 ? 0 : n % 7 < 5 ? 1 : n % 7 < 6 ? 2 : 3;
                int ef = s.Focus(1);
                if (ef >= 0 && n % 2 == 1) want = AgeWarSim.CounterOf(ef);
                if (want == 3 && s.gold < AgeWarSim.Units[s.age][3].cost) want = 0;
                if (s.gold < AgeWarSim.Units[s.age][want].cost && s.Population(0) < 3) want = 0;
                if (s.Buy(want)) n++;
            }
            else s.Buy(0);
            s.Step(1 / 30f);
        }
        return (s.state == WState.Won, s.baseHp / AgeWarSim.BaseHp, s.age, s.t, s.counterSpawns);
    }
}
