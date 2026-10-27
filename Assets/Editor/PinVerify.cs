using System.Collections.Generic;
using System.Linq;
using System.Text;
using RO.Pin;
using UnityEditor;
using UnityEngine;

/// Pim Çek: her bölümde pimlerin çekilebileceği bütün sıraları (yarıda bırakmak dahil) dener.
/// Bir bölüm geçerli sayılır, eğer en az bir sıra kazandırıyorsa; bulmaca sayılır, eğer sıraların çoğu kaybettiriyorsa.
/// Komut satırı: -executeMethod PinVerify.Run   (yalnız bazı bölümler: -pinLevels 7,8,9)
public static class PinVerify
{
    const int Gap = 150, Tail = 600;

    [MenuItem("Reklamdaki Oyun/Pim Çek bölümlerini doğrula")]
    public static void Run()
    {
        var only = ParseLevels();
        var sb = new StringBuilder();
        int bad = 0;
        for (int l = 0; l < PinLevels.All.Length; l++)
        {
            if (only != null && !only.Contains(l + 1)) continue;
            var L = PinLevels.All[l];
            var root = new PinSim(L.map, L.need, 7919 * (l + 1));
            for (int i = 0; i < 20; i++) root.Tick();
            var wins = new List<string>();
            int leaves = 0;
            Explore(root, "", wins, ref leaves, l);
            float ratio = leaves == 0 ? 0 : wins.Count / (float)leaves;
            string best = wins.OrderBy(w => w.Length).FirstOrDefault() ?? "-";
            // öğretici ilk iki bölüm dışında tek hamlede çözülen bölüm olmasın: sıra kararı gereksin
            bool ok = wins.Count > 0 && (l < 2 || (ratio <= 0.6f && best.Length >= 2));
            if (!ok) bad++;
            sb.AppendLine($"VERIFY pin {l + 1,2}: pins {root.pins.Count} winning {wins.Count}/{leaves} ({ratio:P0}) shortest [{best}] {(ok ? "OK" : "FAIL")}");
        }
        sb.AppendLine(bad == 0 ? "VERIFY ALL OK" : "VERIFY FAILED " + bad);
        Debug.Log(sb.ToString());
        if (Application.isBatchMode && bad > 0) EditorApplication.Exit(2);
    }

    static void Explore(PinSim s, string seq, List<string> wins, ref int leaves, int salt)
    {
        // seçenek: daha fazla pim çekmeden bekle
        var stay = s.Clone(seq.Length * 31 + salt);
        Tick(stay, Tail);
        leaves++;
        if (stay.won && seq.Length > 0) wins.Add(seq);

        foreach (var id in s.pins.Keys.ToList())
        {
            var c = s.Clone(seq.Length * 17 + id + salt);
            c.RemovePin(id);
            Tick(c, Gap);
            string ns = seq + id;
            if (c.done) { leaves++; if (c.won) wins.Add(ns); continue; }
            Explore(c, ns, wins, ref leaves, salt);
        }
    }

    static void Tick(PinSim s, int n) { for (int i = 0; i < n && !s.done; i++) s.Tick(); }

    static HashSet<int> ParseLevels()
    {
        var args = System.Environment.GetCommandLineArgs();
        int i = System.Array.IndexOf(args, "-pinLevels");
        if (i < 0 || i + 1 >= args.Length) return null;
        return new HashSet<int>(args[i + 1].Split(',').Select(int.Parse));
    }
}
