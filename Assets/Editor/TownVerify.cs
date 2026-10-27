using System.Linq;
using System.Text;
using RO;
using RO.Town;
using UnityEditor;
using UnityEngine;

/// Kasabam: kurma/geliştirme, gerçek zamanlı birikim ve depo sınırı, sakin ve pazar çarpanı,
/// günlük sandık, seviye ödülleri, kayıt biçimi ve oyun ekonomisiyle uyum.
public static class TownVerify
{
    [MenuItem("Reklamdaki Oyun/Kasabamı doğrula")]
    public static void Run()
    {
        var sb = new StringBuilder();
        int bad = 0;
        void Check(string n, bool ok) { if (!ok) bad++; sb.AppendLine($"VERIFY town {n}: {(ok ? "OK" : "FAIL")}"); }
        const long T0 = 1_800_000_000;
        const long Hour = 3600;

        var v = new VillageSim(60, 0, "", T0);
        Check("empty town: level 0, no income", v.TownLevel == 0 && v.PerHour == 0 && v.Pending(T0 + 10 * Hour) == 0);
        Check("bakery buildable with welcome gift", v.WhyNot(0) == null && v.Cost(0) == 50);
        Check("farm locked behind stars", v.WhyNot(2) != null && v.WhyNot(2).Contains("yıldız"));
        Check("build bakery", v.Upgrade(0, T0) && v.levels[0] == 1 && v.coins == 10);
        Check("cannot afford level 2", !v.Upgrade(0, T0) && v.WhyNot(0).Contains("eksik"));
        Check("1 hour = 12 coins", v.Pending(T0 + Hour) == 12);
        Check($"storage caps at {VillageSim.BaseStorageHours} hours", v.Pending(T0 + 100 * Hour) == (int)(12 * VillageSim.BaseStorageHours));
        int got = v.Collect(T0 + 2 * Hour);
        Check("collect adds coins and resets", got == 24 && v.coins == 34 && v.Pending(T0 + 2 * Hour) == 0);
        Check("clock moved back does not give coins", v.Pending(T0) == 0);

        // çarpanlar ve kule
        var rich = new VillageSim(100000, 999, "", T0);
        rich.Upgrade(0, T0); rich.Upgrade(1, T0); rich.Upgrade(1, T0); rich.Upgrade(5, T0); rich.Upgrade(3, T0);
        Check($"residents and market multiply ({rich.Multiplier:0.00})", Mathf.Approximately(rich.Multiplier, 1.2f) && Mathf.Approximately(rich.PerHour, 12 * 1.2f));
        Check("clock tower extends storage", Mathf.Approximately(rich.StorageHours, VillageSim.BaseStorageHours + VillageSim.StoragePerLevel));
        long tb = T0 + 5 * Hour;
        int pend = rich.Pending(tb);
        int before = rich.coins, cost = rich.Cost(0);
        rich.Upgrade(0, tb);
        Check("upgrading collects first, nothing lost", pend > 0 && rich.coins == before + pend - cost && rich.Pending(tb) == 0);
        for (int i = 0; i < VillageSim.Buildings.Length; i++) while (rich.Upgrade(i, tb)) { }
        Check($"max level everywhere (town level {rich.TownLevel})", rich.TownLevel == VillageSim.Buildings.Length * VillageSim.MaxLevel && rich.Cost(0) == -1 && rich.WhyNot(0).Contains("En yüksek"));
        Check("costs grow every level", VillageSim.Buildings.All(b => { var x = new VillageSim(0, 999, "", T0); int last = 0; for (int l = 0; l < VillageSim.MaxLevel; l++) { int c = x.Cost(b.id); if (c <= last) return false; last = c; x.levels[b.id]++; } return true; }));

        // sandık ve seviye ödülleri
        var c = new VillageSim(0, 0, "", T0);
        int day = 2500;
        Check("chest once a day", c.OpenChest(day) == 30 && c.OpenChest(day) == 0 && c.ChestReady(day + 1));
        Check("no milestone at level 0", !c.MilestoneReady && c.ClaimMilestone() == 0);
        c.levels[1] = 3; // kasaba seviyesi 3
        Check("milestone at level 3 once", c.MilestoneReady && c.ClaimMilestone() == VillageSim.MilestoneReward(3) && !c.MilestoneReady);
        Check("alerts for menu badge", c.Alerts(T0, day) == 0 && c.Alerts(T0, day + 1) == 1);

        // kayıt
        var re = new VillageSim(0, 0, rich.Serialize(), tb);
        Check("save roundtrip", re.levels.SequenceEqual(rich.levels) && re.lastCollect == rich.lastCollect && re.milestonesClaimed == rich.milestonesClaimed);
        Check("corrupt save ignored", new VillageSim(0, 0, "9,9,9|x|y|z", T0).TownLevel == 0 && new VillageSim(0, 0, "1,2|3", T0).TownLevel == 0);
        Check("village is in the cloud save", SaveSnapshot.StringKeys().Contains(TownGame.Key));

        // ekonomi: tamamen geliştirmek bölüm kazançlarıyla ulaşılabilir ama hemen değil
        int total = VillageSim.Buildings.Sum(b => { var x = new VillageSim(0, 999, "", T0); int s = 0; for (int l = 0; l < VillageSim.MaxLevel; l++) { s += x.Cost(b.id); x.levels[b.id]++; } return s; });
        int fromLevels = 150 * 45;
        sb.AppendLine($"VERIFY town economy: full town costs {total} coins, 150 first wins give ~{fromLevels}, max income {rich.PerHour:0}/h");
        Check("full town is a long goal (more than all first wins)", total > fromLevels && total < fromLevels * 12);
        Check("first building affordable after ~2 wins", VillageSim.Buildings[0].baseCost <= 2 * 45);

        // kasabanın oyunlara verdiği güçler ve kostümler
        var pk = new VillageSim(0, 999, "", T0);
        Check("empty town gives no perks", pk.CoinBonus == 0 && pk.ExtraHints == 0 && pk.ExtraHearts == 0 && pk.BossBonus == 0 && pk.ChestBonus == 0);
        pk.levels[0] = 3; pk.levels[2] = 3; pk.levels[4] = 2; pk.levels[6] = 4; pk.levels[7] = 1;
        Check("perks: bakery +15% coins, farm +1 heart, mill +2 hints, mine +40% boss, fountain +10% chests",
            Mathf.Approximately(pk.CoinBonus, .15f) && pk.ExtraHearts == 1 && pk.ExtraHints == 2 && Mathf.Approximately(pk.BossBonus, .4f) && Mathf.Approximately(pk.ChestBonus, .1f));
        Check("every perk building explains its perk", new[] { 0, 2, 4, 6, 7 }.All(i => VillageSim.Perk(i, 1).Length > 5));
        Check("skins unlock with town level", pk.SkinOpen(0) && pk.SkinOpen(1) && pk.SkinOpen(2) && !pk.SkinOpen(3));
        Check("skin pictures exist", VillageSim.Skins.All(s => new[] { "front", "jump", "hit", "duck", "climb_a", "climb_b" }.All(p => Resources.Load<Sprite>("Art/Characters/character_" + s + "_" + p) != null)));
        Check("hero skin goes to the cloud", SaveSnapshot.StringKeys().Contains("heroSkin"));

        // çizimler
        bool art = true;
        for (int i = 0; i < VillageSim.Buildings.Length; i++) for (int l = 0; l <= VillageSim.MaxLevel; l++) if (VillageArt.Building(i, l) == null) art = false;
        Check("all building pictures draw", art && VillageArt.MillBlades() != null);

        sb.AppendLine(bad == 0 ? "VERIFY ALL OK" : "VERIFY FAILED " + bad);
        Debug.Log(sb.ToString());
        if (Application.isBatchMode && bad > 0) EditorApplication.Exit(2);
    }
}
