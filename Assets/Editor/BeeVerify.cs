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
        // zorluk eğrisi: sonraki bölümler daha uzun, daha kalabalık, daha az mürekkepli; kalkan 4. bölümden sonra aşınır
        {
            var a0 = BeeLevels.All[0]; var a1 = BeeLevels.All[28];
            bool harder = a1.time > a0.time * 1.5f && a1.ink < a0.ink && a1.hives.Length * a1.beesPerHive > a0.hives.Length * a0.beesPerHive * 1.5f;
            bool wear = BeeLevels.ShieldFor(0) == 0 && BeeLevels.ShieldFor(10) > 0;
            var w = new BeeSim(10, BeeLevels.All[10], 5);
            w.shield = 1; w.broken = false;
            for (int i = 0; i <= 40; i++) { float a = Mathf.PI * i / 40f; w.AddPoint(new Vector2(BeeLevels.All[10].hero.x + 62 * Mathf.Cos(a), BeeLevels.All[10].hero.y - 62 * Mathf.Sin(a))); }
            bool wonWeak = false; w.Won += () => wonWeak = true;
            w.StartDefense();
            for (int i = 0; i < 60 * 25 && w.state != BeeState.End; i++) w.Step(1f / 60f);
            bool ok = harder && wear && w.broken && !wonWeak;
            if (!ok) bad++;
            sb.AppendLine($"VERIFY bee difficulty curve and shield wear (harder {harder}, wear {wear}, weak shield breaks {w.broken}, lost {!wonWeak}) {(ok ? "OK" : "FAIL")}");
        }
        // çoklu çizgi: iki yarım kubbe (iki ayrı çizgi) de korur; Sil mürekkebi geri verir
        {
            int wins = 0;
            for (int seed = 1; seed <= 3; seed++)
            {
                var L = BeeLevels.All[0];
                var sim = new BeeSim(0, L, seed * 131);
                bool won = false; sim.Won += () => won = true;
                sim.AddPoint(new Vector2(5, 5)); sim.AddPoint(new Vector2(40, 5));
                sim.ClearInk();
                bool cleared = sim.inkUsed == 0 && !sim.HasLine;
                for (int half = 0; half < 2; half++)
                {
                    for (int i = 0; i <= 20; i++)
                    {
                        float a = Mathf.PI * (half * 20 + i) / 40f;
                        sim.AddPoint(new Vector2(L.hero.x + 62 * Mathf.Cos(a), L.hero.y - 62 * Mathf.Sin(a)));
                    }
                    sim.BreakStroke();
                }
                bool two = sim.strokes.Count >= 2 && sim.state == BeeState.Draw;
                sim.StartDefense();
                for (int i = 0; i < 60 * 25 && sim.state != BeeState.End; i++) sim.Step(1f / 60f);
                if (won && cleared && two) wins++;
            }
            bool ok = wins == 3;
            if (!ok) bad++;
            sb.AppendLine($"VERIFY bee multi-line: two strokes win {wins}/3, clear refunds ink {(ok ? "OK" : "FAIL")}");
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
        for (int i = 0; i < 60 * 25 && sim.state != BeeState.End; i++) sim.Step(1f / 60f);
        inkFrac = sim.inkUsed / L.ink;
        return won;
    }
}
