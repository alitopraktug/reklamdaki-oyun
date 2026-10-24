using System.Linq;
using System.Text;
using RO.Sort;
using UnityEditor;
using UnityEngine;

/// Renkli Su: her bölüm çözülebilir olmalı; geri alma ve ek tüp kuralları beklendiği gibi çalışmalı.
public static class SortVerify
{
    [MenuItem("Reklamdaki Oyun/Renkli Su bölümlerini doğrula")]
    public static void Run()
    {
        var sb = new StringBuilder();
        int bad = 0;
        for (int l = 0; l < SortSim.Count; l++)
        {
            var sim = SortSim.Create(l);
            bool ok = SortSim.Solvable(sim.tubes);
            if (!ok) bad++;
            sb.AppendLine($"VERIFY sort {l + 1}: colors {SortSim.LevelColors[l]} tubes {sim.tubes.Count} first [{string.Join(",", sim.tubes[0])}] solvable {ok}");
        }

        // kural testleri
        var s = SortSim.Create(0);
        int empty = s.tubes.FindIndex(t => t.Count == 0);
        int moved = s.Pour(0, empty);
        bool undoOk = moved > 0 && s.Undo() && s.tubes[empty].Count == 0 && s.tubes[0].Count == SortSim.Cap;
        bool tubeOk = s.AddTube() && !s.AddTube() && s.tubes.Count == SortSim.LevelColors[0] + 3;
        if (!undoOk) bad++;
        if (!tubeOk) bad++;
        sb.AppendLine($"VERIFY rules undo {undoOk} extraTube {tubeOk}");

        // ipucu: yalnızca ipuçlarını izleyerek her bölüm bitmeli ve her ipucu hızlı gelmeli
        for (int l = 0; l < SortSim.Count; l++)
        {
            var h = SortSim.Create(l);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            long worst = 0;
            int steps = 0;
            while (!h.Solved && steps < 300)
            {
                var t0 = sw.ElapsedMilliseconds;
                var (a, b) = h.Hint();
                worst = System.Math.Max(worst, sw.ElapsedMilliseconds - t0);
                if (a < 0 || h.Pour(a, b) == 0) break;
                steps++;
            }
            bool ok = h.Solved && worst < 1500;
            if (!ok) bad++;
            sb.AppendLine($"VERIFY hint {l + 1}: solved {h.Solved} in {steps} moves, slowest hint {worst} ms");
        }
        sb.AppendLine(bad == 0 ? "VERIFY ALL OK" : "VERIFY FAILED " + bad);
        Debug.Log(sb.ToString());
        if (Application.isBatchMode && bad > 0) EditorApplication.Exit(2);
    }
}
