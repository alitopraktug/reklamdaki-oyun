using System.Linq;
using System.Text;
using RO.Town;
using UnityEditor;
using UnityEngine;

/// Kasaba (blok inşa): koyma/silme kuralları, kilitler, görev ölçümleri, ödüller ve kayıt.
public static class TownVerify
{
    [MenuItem("Reklamdaki Oyun/Kasabayı doğrula")]
    public static void Run()
    {
        var sb = new StringBuilder();
        int bad = 0;
        void Check(string n, bool ok) { if (!ok) bad++; sb.AppendLine($"VERIFY town {n}: {(ok ? "OK" : "FAIL")}"); }
        int G = TownSim.GroundTop;

        var t = new TownSim(10, 0, "");
        Check("ground is preset", t.At(5, G - 1) == 1 && t.At(5, G) == 0);
        Check("cannot dig ground", t.Erase(5, G - 1) < 0 && t.WhyNot(5, G - 1, 2) != null);
        Check("locked block refused", t.WhyNot(5, G, 6) == "8 yıldızla açılır");
        Check("place costs coins", t.Place(5, G, 2) && t.coins == 9 && t.placedTotal == 1);
        Check("cell must be empty", t.WhyNot(5, G, 2) == "Dolu");
        Check("plant needs ground", t.WhyNot(10, G + 3, 10) == "Bitki yere dikilir" && t.Place(10, G, 10));
        t.coins = 0;
        Check("no coins, no block", t.WhyNot(6, G, 1) == "Altın yetmiyor");
        t.coins = 100;
        t.stars = 99;
        t.Place(20, G, 4);
        t.Place(20, G + 1, 10);
        int before = t.coins;
        Check("erase refunds half and drops plant", t.Erase(20, G) == 2 && t.coins == before + 2 && t.At(20, G + 1) == 0);

        // görevler
        var q = TownSim.Quests;
        var first = q.First(x => x.id == "first");
        Check("first quest done", t.Done(first));
        int c0 = t.coins;
        Check("claim once", t.Claim(first) && t.coins == c0 + first.reward && !t.Claim(first) && t.Residents == 1);

        var tw = new TownSim(10000, 999, "");
        for (int y = G; y < G + 10; y++) tw.Place(30, y, 4);
        Check("tower measured", tw.TallestColumn == 10 && tw.Done(q.First(x => x.id == "tower")));
        for (int y = G; y < G + 8; y++) { tw.Place(40, y, 4); tw.Place(50, y, 4); }
        Check("three towers", tw.TowersAtLeast(8) == 3);
        for (int x = 31; x < 40; x++) tw.Place(x, G + 6, 5);   // kuleler arasında havada köprü
        Check($"bridge measured ({tw.LongestBridge})", tw.LongestBridge >= 9);
        for (int x = 0; x < 12; x++) tw.Place(x, G + 4, 5);
        Check("bridge quest", tw.Done(q.First(x => x.id == "bridge")));
        tw.Place(60, G, 8);
        Check("door quest", tw.Done(q.First(x => x.id == "door")));
        Check("kinds counted", tw.Kinds >= 3);

        var saved = tw.Serialize();
        tw.Claim(q.First(x => x.id == "tower"));
        var re = new TownSim(0, 0, tw.Serialize());
        Check("save/load roundtrip", re.Serialize() == tw.Serialize() && re.TallestColumn == 10 && re.claimed.Contains("tower"));
        Check("corrupt save ignored", new TownSim(0, 0, "!!!|zzz").placedTotal == 0);

        int rewards = q.Sum(x => x.reward);
        sb.AppendLine($"VERIFY town quests: {q.Length} quests, {rewards} coins of rewards, {TownSim.Blocks.Count(b => b != null)} block types");

        sb.AppendLine(bad == 0 ? "VERIFY ALL OK" : "VERIFY FAILED " + bad);
        Debug.Log(sb.ToString());
        if (Application.isBatchMode && bad > 0) EditorApplication.Exit(2);
    }
}
