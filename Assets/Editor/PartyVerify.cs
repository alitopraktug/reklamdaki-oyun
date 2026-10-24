using System.Text;
using RO.Party;
using UnityEditor;
using UnityEngine;

/// Parti modu kurallarının senaryo testleri.
public static class PartyVerify
{
    [MenuItem("Reklamdaki Oyun/Parti modunu doğrula")]
    public static void Run()
    {
        var sb = new StringBuilder();
        int bad = 0;
        void Check(string name, bool ok) { if (!ok) bad++; sb.AppendLine($"VERIFY party {name}: {(ok ? "OK" : "FAIL")}"); }

        // Hızlı Parmak: erken basan puan kaybeder ve o tur kilitlenir; yeşilde ilk basan puan alır.
        var r = new PartySim(3, PGame.Reflex, 1);
        Run(r, 4.6f);                     // giriş + geri sayım
        Check("reflex starts waiting", r.phase == Phase.Wait);
        r.Tap(1);
        Check("reflex early tap locks", r.locked[1] && r.style[1] == ZStyle.Bad && r.scores[1] == 0);
        Until(r, Phase.Go);
        r.Tap(1);
        Check("reflex locked player ignored", r.scores[1] == 0 && r.phase == Phase.Go);
        r.Tap(2);
        Check("reflex first on green scores", r.scores[2] == 1 && r.phase == Phase.Result);
        for (int k = 0; k < 10 && r.phase != Phase.End; k++) { Until(r, Phase.Go); r.Tap(0); }
        Check("reflex player 1 wins at 5", r.winner == 0 && r.scores[0] == 5);

        // Tıklama Yarışı: 40'a ilk ulaşan kazanır; geri sayımda basmak sayılmaz.
        var m = new PartySim(4, PGame.Mash, 2);
        m.Tap(3);
        Check("mash taps before start ignored", m.scores[3] == 0);
        Run(m, 4.6f);
        for (int k = 0; k < 39; k++) { m.Tap(0); m.Tap(3); }
        m.Tap(3);
        Check("mash first to 40 wins", m.winner == 3 && m.phase == Phase.End);
        m.Tap(0);
        Check("mash no taps after end", m.scores[0] == 39);

        // Renk Tuzağı: eşleşmede basan puan alır, tuzakta basan puan kaybeder.
        var s = new PartySim(2, PGame.Stroop, 3);
        Run(s, 4.6f);
        int trapsSeen = 0, matchesSeen = 0;
        for (int round = 0; round < 60 && s.phase != Phase.End; round++)
        {
            Until(s, Phase.Show);
            if (s.match) { matchesSeen++; s.Tap(0); }
            else
            {
                trapsSeen++;
                if (PartySim.Words[s.bigColor] == s.big[0]) bad++; // tuzakta yazı kendi renginde olmamalı
                int before = s.scores[1];
                s.Tap(1);
                if (!(s.locked[1] && s.scores[1] == System.Math.Max(0, before - 1))) bad++;
                Run(s, 2.5f);
            }
        }
        Check($"stroop matches={matchesSeen} traps={trapsSeen}", matchesSeen > 0 && trapsSeen > 0);
        Check("stroop player 1 wins", s.winner == 0 && s.scores[0] == 5);

        sb.AppendLine(bad == 0 ? "VERIFY ALL OK" : "VERIFY FAILED " + bad);
        Debug.Log(sb.ToString());
        if (Application.isBatchMode && bad > 0) EditorApplication.Exit(2);
    }

    static void Run(PartySim s, float seconds) { for (float t = 0; t < seconds; t += 1 / 60f) s.Step(1 / 60f); }
    static void Until(PartySim s, Phase p) { for (int i = 0; i < 60 * 10 && s.phase != p && s.phase != Phase.End; i++) s.Step(1 / 60f); }
}
