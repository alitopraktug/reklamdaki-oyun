using System.Text;
using RO.Run;
using UnityEditor;
using UnityEngine;

/// Ordu Koşusu: otomatik pilot en iyi yolu izlediğinde her bölüm kazanılmalı,
/// hep sağdan giden tembel oyuncu ise en az birkaç bölümü kaybetmeli.
public static class RunVerify
{
    [MenuItem("Reklamdaki Oyun/Ordu Koşusu bölümlerini doğrula")]
    public static void Run()
    {
        var sb = new StringBuilder();
        int bad = 0, lazyLosses = 0;
        for (int l = 0; l < RunLevels.Count; l++)
        {
            var best = Play(l, true);
            var lazy = Play(l, false);
            if (!best.won) bad++;
            if (!lazy.won) lazyLosses++;
            var probe = RunLevels.Create(l);
            sb.AppendLine($"VERIFY run {l + 1,2}: gates/foes {probe.items.Count,2} boss {probe.bossMax,5} par {probe.par,5} | best {(best.won ? "WIN" : "LOSE")} left={best.count,5} | lazy {(lazy.won ? "win" : "lose")}");
        }
        if (lazyLosses < 4) bad++;
        sb.AppendLine($"VERIFY lazy losses {lazyLosses}/{RunLevels.Count}");
        sb.AppendLine(bad == 0 ? "VERIFY ALL OK" : "VERIFY FAILED " + bad);
        Debug.Log(sb.ToString());
        if (Application.isBatchMode && bad > 0) EditorApplication.Exit(2);
    }

    static (bool won, int count) Play(int level, bool smart)
    {
        var sim = RunLevels.Create(level);
        bool won = false;
        sim.Won += () => won = true;
        sim.Begin();
        for (int i = 0; i < 60 * 60 && sim.state != RunState.End; i++)
        {
            sim.px = smart ? sim.AutoSteer() : 0.5f;
            sim.Step(1f / 60f);
        }
        return (won, sim.count);
    }
}
