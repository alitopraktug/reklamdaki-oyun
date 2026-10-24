using System.Text;
using RO.Bee;
using UnityEditor;
using UnityEngine;

/// Arı Kalkanı: kahramanın üstüne çizilen kubbe her bölümü kazandırmalı, kısa ve uzak bir çizgi kaybettirmeli.
public static class BeeVerify
{
    [MenuItem("Reklamdaki Oyun/Arı Kalkanı bölümlerini doğrula")]
    public static void Run()
    {
        var sb = new StringBuilder();
        int bad = 0;
        for (int l = 0; l < BeeLevels.Count; l++)
        {
            int domeWins = 0, badWins = 0;
            float inkFrac = 0;
            for (int seed = 1; seed <= 3; seed++)
            {
                var a = Play(l, seed, true, out var ink);
                inkFrac = ink;
                if (a) domeWins++;
                if (Play(l, seed, false, out _)) badWins++;
            }
            bool ok = domeWins == 3 && badWins == 0;
            if (!ok) bad++;
            sb.AppendLine($"VERIFY bee {l + 1}: dome wins {domeWins}/3 (ink {inkFrac:P0}), stray line wins {badWins}/3 {(ok ? "OK" : "FAIL")}");
        }
        sb.AppendLine(bad == 0 ? "VERIFY ALL OK" : "VERIFY FAILED " + bad);
        Debug.Log(sb.ToString());
        if (Application.isBatchMode && bad > 0) EditorApplication.Exit(2);
    }

    static bool Play(int level, int seed, bool dome, out float inkFrac)
    {
        var L = BeeLevels.All[level];
        var sim = new BeeSim(level, L, seed * 131);
        bool won = false;
        sim.Won += () => won = true;
        if (dome)
            for (int i = 0; i <= 40; i++)
            {
                float a = Mathf.PI * i / 40f;
                sim.AddPoint(new Vector2(L.hero.x + 62 * Mathf.Cos(a), L.hero.y - 62 * Mathf.Sin(a)));
            }
        else
        {
            sim.AddPoint(new Vector2(20, 40));
            sim.AddPoint(new Vector2(60, 40));
        }
        sim.StartDefense();
        for (int i = 0; i < 60 * 12 && sim.state != BeeState.End; i++) sim.Step(1f / 60f);
        inkFrac = sim.inkUsed / L.ink;
        return won;
    }
}
