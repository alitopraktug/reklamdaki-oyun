using System.Text;
using RO.Shoot;
using UnityEditor;
using UnityEngine;

/// Silahşör: otomatik pilot her bölümü kazanmalı; ortada hiç kıpırdamayan oyuncu çoğunu kaybetmeli.
public static class ShootVerify
{
    [MenuItem("Reklamdaki Oyun/Silahşör bölümlerini doğrula")]
    public static void Run()
    {
        var sb = new StringBuilder();
        int bad = 0, idleLosses = 0;
        for (int l = 0; l < ShootLevels.Count; l++)
        {
            var best = Play(l, true);
            var idle = Play(l, false);
            if (!best.won) bad++;
            if (!idle.won) idleLosses++;
            sb.AppendLine($"VERIFY shoot {l + 1}: best {(best.won ? "WIN" : "LOSE")} hearts={best.hearts} gap={best.gap:0.0} weapon={best.weapon} | idle {(idle.won ? "win" : "lose")} hearts={idle.hearts} {idle.weapon} ({idle.why})");
        }
        if (idleLosses < 16) bad++;
        sb.AppendLine($"VERIFY idle losses {idleLosses}/{ShootLevels.Count}");
        sb.AppendLine(bad == 0 ? "VERIFY ALL OK" : "VERIFY FAILED " + bad);
        Debug.Log(sb.ToString());
        if (Application.isBatchMode && bad > 0) EditorApplication.Exit(2);
    }

    static (bool won, int hearts, float gap, string weapon, string why) Play(int level, bool smart)
    {
        var sim = ShootLevels.Create(level);
        bool won = false;
        string why = "";
        sim.Won += () => won = true;
        sim.Lost += m => why = m;
        sim.Begin();
        float px = 0;
        for (int i = 0; i < 60 * 120 && sim.state != ShootState.End; i++)
        {
            if (smart) px += (sim.AutoSteer() - px) * 0.2f;
            sim.px = Mathf.Clamp(px, -ShootSim.MaxX, ShootSim.MaxX);
            sim.Step(1f / 60f);
        }
        return (won, sim.hearts, sim.bossZ - sim.dist, sim.W.name + " r" + sim.rateLvl + " d" + sim.dmgLvl + " at " + sim.dist.ToString("0") + " boss " + sim.bossHp, why);
    }
}
