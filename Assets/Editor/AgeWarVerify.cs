using System.Collections.Generic;
using System.Text;
using RO.War;
using UnityEditor;
using UnityEngine;

/// Çağlar Boyu Savaş: iyi oynayan bot her savaşı kazanmalı, hiç çağ atlamayan tembel bot ileri savaşları kaybetmeli;
/// çağ atlama, özel saldırı, öldürme ödülü, nüfus sınırı, kuleler, 4. asker, düşmanın karşı asker seçmesi,
/// dalgalar, düşman üs topu, uzatma ve uzun savaş.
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
        Check("population cap", s.Population(0) == AgeWarSim.MaxPop && !s.CanBuy(0) && s.BuyBlock(0).Contains("dolu"));
        Check("legends don't count toward the cap, at most 2", s.CanBuy(3) && s.Buy(3) && s.Buy(3) && !s.CanBuy(3) && s.Population(0) == AgeWarSim.MaxPop + 2 && s.Legends(0) == AgeWarSim.MaxLegends);
        Check("buy refusal says why", new AgeWarSim(0, 1).BuyBlock(3).Contains("Altın"));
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

        // dalgalar: 3. savaştan itibaren, belli aralıklarla
        int WavesIn(int level, float secs)
        {
            var w = new AgeWarSim(level, 1);
            for (int i = 0; i < secs * 30 && w.state == WState.Play; i++) { w.gold = 0; w.baseHp = w.baseMax; w.Step(1 / 30f); }   // yalnızca dalgaları say
            return w.waves;
        }
        Check($"no enemy waves in the first 2 battles ({WavesIn(1, 100)})", WavesIn(0, 100) == 0 && WavesIn(1, 100) == 0);
        Check($"enemy waves from battle 3 ({WavesIn(2, 100)} in 100 s)", WavesIn(2, 100) == 2);

        // düşman üs topu: 6. savaştan sonra dibine gelen askeri vurur
        int GunHits(int level)
        {
            var w = new AgeWarSim(level, 1) { gold = 100000 };
            int hits = 0;
            w.Hit += (from, to) => { if (from == null && to != null && to.side == 0) hits++; };
            w.Buy(1);
            w.units[0].x = AgeWarSim.Length - AgeWarSim.BaseRange - 20;   // düşman üssünün 20 birim önünde bir nişancı
            for (int i = 0; i < 30; i++) w.Step(1 / 30f);
            return hits;
        }
        Check("enemy base gun from battle 6 hits archers at its door", GunHits(4) == 0 && GunHits(5) > 0);

        // uzatma: kimse kazanamazsa iki üs de çöker, savaş biter
        var o = new AgeWarSim(0, 1) { enemyGold = -1000000 };
        float hp0 = o.baseHp;
        for (int i = 0; i < (AgeWarSim.OvertimeAt + 10) * 30 && o.state == WState.Play; i++) { o.gold = 0; o.Step(1 / 30f); }
        Check("overtime wears both bases down", o.InOvertime && o.baseHp < hp0 && o.enemyBaseHp < o.enemyBaseMax);
        for (int i = 0; i < 400 * 30 && o.state == WState.Play; i++) { o.gold = 0; o.Step(1 / 30f); }
        Check($"overtime always ends the battle ({o.t / 60:0.0} min)", o.state != WState.Play && o.t < AgeWarSim.OvertimeAt + 260);

        // uzun savaş
        var lw = new AgeWarSim(0, 1, true);
        Check("long war: sturdier bases, more xp per age, long reward", lw.baseMax == AgeWarSim.BaseHp * AgeWarSim.LongBaseMul && lw.enemyBaseMax > new AgeWarSim(0, 1).enemyBaseMax * 5 && lw.EvolveNeed > new AgeWarSim(0, 1).EvolveNeed * 2 && AgeWarGame.LongReward >= AgeWarGame.ShortReward * 5);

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
        float shortSecs = 0, lateHp = 0;
        for (int l = 0; l < AgeWarSim.Levels; l++)
        {
            int wins = 0;
            var (won, hp, ages, secs, cnt) = Play(l, 0, 7 + l);
            shortSecs += secs;
            if (l >= 10) lateHp += hp;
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
        Check($"short war lasts a few minutes (avg {shortSecs / AgeWarSim.Levels / 60:0.0} min)", shortSecs / AgeWarSim.Levels > 90 && shortSecs / AgeWarSim.Levels < 300);
        Check($"later battles hurt: smart player's base ends at {lateHp / 10:P0} on average", lateHp / 10 < 0.97f);

        // uzun savaş dengesi: 1., 10. ve 20. savaş, 3 deneme
        foreach (int l in new[] { 0, 9, 19 })
        {
            int wins = 0;
            float mins = 0;
            int maxAge = 0;
            foreach (int b in new[] { 7, 1007, 2007 })
            {
                var r = Play(l, 0, b + l, true);
                if (r.won) wins++;
                mins += r.secs / 60f / 3;
                maxAge = Mathf.Max(maxAge, r.age);
            }
            bool boss = l % 10 == 9;
            Check($"long war {l + 1}{(boss ? " BOSS" : "")}: smart wins {wins}/3, ~{mins:0.0} min, reaches {AgeWarSim.Ages[maxAge]}", wins >= (boss ? 1 : 2) && mins > 5 && mins < 22 && maxAge >= 1);
        }
        var lazyLong = Play(0, 2, 7, true);
        Check($"long war never hangs: idle player's war ends in {lazyLong.secs / 60:0.0} min", lazyLong.secs < AgeWarSim.LongOvertimeAt + 300);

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

    /// 0 akıllı: çağ atlar, özel saldırıyı kalabalığa kullanır, Orta Çağ'dan sonra iki kuleyi de güncel tutar, parası yetince efsane alır,
    ///   3 yakın / 2 nişancı / 1 dev / 1 efsane oranında üretir, sıranın yarısında düşmanın ordusuna karşı asker basar,
    ///   ordusu boşken pahalı asker için para biriktirmez.
    /// 1 basit: çağ atlar ama yalnızca yakın dövüşçü basar, özel ve kule kullanmaz.
    /// 2 tembel: hep en ucuz yakın dövüşçü, hiç çağ atlamaz.
    static (bool won, float hp, int age, float secs, int counters) Play(int level, int mode, int seed, bool longWar = false)
    {
        var s = new AgeWarSim(level, seed, longWar);
        int n = 0;
        for (int i = 0; i < 60 * (longWar ? 1800 : 600) && s.state == WState.Play; i++)
        {
            if (mode == 1) { if (s.CanEvolve) s.Evolve(); if (!s.XpReady) s.Buy(0); }   // tecrübe dolunca çağ için biriktirir
            else if (mode == 0)
            {
                if (s.CanEvolve) s.Evolve();
                bool saving = s.XpReady && s.Population(0) >= 4;   // çağ altınını biriktir (ordu çok azsa yine asker al)
                if (s.SpecialReady && s.Population(1) >= 3) s.UseSpecial();
                if (!saving)
                {
                    for (int slot = 0; slot < (s.age >= 1 ? 2 : 1); slot++)
                    {
                        int c = s.TowerCostFor(slot);
                        if (c < int.MaxValue && s.gold >= c + AgeWarSim.Units[s.age][1].cost) s.BuildTower(slot);
                    }
                    if (s.gold >= AgeWarSim.Units[s.age][3].cost && s.CanBuy(3)) s.Buy(3);
                }
                int want = n % 7 < 3 ? 0 : n % 7 < 5 ? 1 : n % 7 < 6 ? 2 : 3;
                int ef = s.Focus(1);
                if (ef >= 0 && n % 2 == 1) want = AgeWarSim.CounterOf(ef);
                if (want == 3 && s.gold < AgeWarSim.Units[s.age][3].cost) want = 0;
                if (s.gold < AgeWarSim.Units[s.age][want].cost && s.Population(0) < 3) want = 0;
                if (!saving && s.Buy(want)) n++;
            }
            else s.Buy(0);
            s.Step(1 / 30f);
        }
        return (s.state == WState.Won, s.baseHp / s.baseMax, s.age, s.t, s.counterSpawns);
    }
}
