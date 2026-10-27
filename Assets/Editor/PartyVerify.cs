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

        // ---------------- arabalar ----------------
        // Drag: doğru anda vites atan, hep erken basanı yener.
        var dr = new CarSim(2, CarGameKind.Drag, 4);
        for (int i = 0; i < 60 * 120 && dr.phase != CPhase.End; i++)
        {
            dr.Step(1 / 60f);
            if (dr.cars[0].rpm >= 0.8f) dr.Tap(0);
            if (dr.cars[1].rpm >= 0.4f) dr.Tap(1);
        }
        Check($"drag good shifter wins ({dr.scores[0]}-{dr.scores[1]})", dr.winner == 0 && dr.scores[0] == dr.goal);
        var idle = new CarSim(2, CarGameKind.Drag, 5);
        float tIdle = 0;
        for (int i = 0; i < 60 * 120 && idle.phase != CPhase.RoundEnd && idle.phase != CPhase.End; i++) { idle.Step(1 / 60f); tIdle += 1 / 60f; }
        Check($"drag finishes even without shifting ({tIdle:0}s)", idle.phase != CPhase.Play && tIdle < 60);

        // Park: duvara en yakın frenleyen kazanır, hiç frenlemeyen çarpar.
        var pk = new CarSim(3, CarGameKind.Park, 6);
        int crashes = 0;
        for (int i = 0; i < 60 * 120 && pk.phase != CPhase.End; i++)
        {
            pk.Step(1 / 60f);
            var c0 = pk.cars[0];
            if (pk.phase == CPhase.Play && c0.pos + c0.speed * c0.speed / 3.2f >= 0.96f) pk.Tap(0);
            var c2 = pk.cars[2];
            if (pk.phase == CPhase.Play && c2.pos >= 0.4f) pk.Tap(2);
            if (pk.cars[1].crashed && pk.phase == CPhase.RoundEnd) crashes++;
        }
        Check($"park closest stop wins, no brake crashes ({pk.scores[0]}-{pk.scores[1]}-{pk.scores[2]})", pk.winner == 0 && pk.scores[1] == 0 && crashes > 0);

        // Şerit Kaç: engel görünce boş şeride geçen, hiç kıpırdamayanı yener; her sırada bir şerit hep açık.
        var dg = new CarSim(2, CarGameKind.Dodge, 7);
        for (int i = 0; i < 60 * 300 && dg.phase != CPhase.End; i++)
        {
            dg.Step(1 / 60f);
            var me = dg.cars[0];
            if (dg.phase != CPhase.Play || me.out_) continue;
            bool Danger(int lane) => dg.obstacles.Exists(o => o.lane == lane && o.y > CarSim.CarY - 0.08f && o.y < CarSim.CarY + 0.3f);
            if (Danger(me.lane))
            {
                for (int d = -1; d <= 1; d += 2)
                    if (me.lane + d >= 0 && me.lane + d < CarSim.Lanes && !Danger(me.lane + d)) { dg.Tap(0, d); break; }
            }
        }
        Check($"dodge dodger wins ({dg.scores[0]}-{dg.scores[1]})", dg.winner == 0);
        var rows = new CarSim(2, CarGameKind.Dodge, 8);
        bool blocked = false;
        for (int i = 0; i < 60 * 40; i++)
        {
            rows.Step(1 / 60f);
            foreach (var g in System.Linq.Enumerable.GroupBy(rows.obstacles, o => System.Math.Round(o.y, 3)))
                if (System.Linq.Enumerable.Count(g) >= CarSim.Lanes) blocked = true;
        }
        Check("dodge always leaves a free lane", !blocked);
        Check("car taps before start ignored", new CarSim(2, CarGameKind.Park, 1) is var early && Tapped(early));

        // ---------------- Tabu ----------------
        var cards = TabuWords.Cards;
        var names = new System.Collections.Generic.HashSet<string>();
        bool shape = true, dupBanned = false, selfBanned = false;
        foreach (var c in cards)
        {
            if (c.Length != 6 || System.Array.Exists(c, w => string.IsNullOrWhiteSpace(w))) shape = false;
            if (!names.Add(c[0])) dupBanned = true;
            var bset = new System.Collections.Generic.HashSet<string>();
            for (int k = 1; k < 6; k++)
            {
                if (!bset.Add(c[k].ToLowerInvariant())) dupBanned = true;
                if (string.Equals(c[k], c[0], System.StringComparison.OrdinalIgnoreCase)) selfBanned = true;
            }
        }
        Check($"tabu has {cards.Length} cards x 5 banned words", cards.Length == 200 && shape);
        Check("tabu no duplicate cards or banned words", !dupBanned && !selfBanned);

        var tb = new TabuSim(6, 9);
        Check("tabu teams 3 vs 3", tb.perTeam == 3 && tb.phase == TPhase.Ready && tb.team == 0);
        tb.StartTurn();
        int first = tb.card;
        tb.Correct(); tb.Correct(); tb.Correct(); tb.Taboo();
        bool p1 = tb.Pass(), p2 = tb.Pass(), p3 = tb.Pass(), p4 = tb.Pass();
        Check("tabu correct +1, taboo -1, 3 passes", tb.scores[0] == 2 && p1 && p2 && p3 && !p4 && tb.card != first);
        for (int i = 0; i < 60 * 61; i++) tb.Step(1 / 60f);
        Check("tabu turn ends after 60s", tb.phase == TPhase.TurnEnd && tb.turnCorrect == 3 && tb.turnTaboo == 1);
        tb.Correct();
        Check("tabu no points between turns", tb.scores[0] == 2);
        tb.Continue();
        Check("tabu blue team next, narrator 1", tb.team == 1 && tb.Narrator == 1 && tb.phase == TPhase.Ready);
        tb.StartTurn(); tb.Correct(); tb.FinishTurnNow(); tb.Continue();
        Check("tabu red's 2nd narrator", tb.team == 0 && tb.Narrator == 2);
        var seen = new System.Collections.Generic.HashSet<int>();
        while (tb.phase != TPhase.End)
        {
            tb.StartTurn();
            for (int k = 0; k < 20; k++) { seen.Add(tb.card); tb.Correct(); }
            tb.FinishTurnNow();
            tb.Continue();
        }
        Check($"tabu ends after {tb.TotalTurns} turns, red wins {tb.scores[0]}-{tb.scores[1]}", tb.turn == tb.TotalTurns && tb.winner == 0);
        Check($"tabu cards do not repeat in a game ({seen.Count} seen)", seen.Count >= 6 * 20 - 1);
        Check("tabu odd player count rounds down", new TabuSim(5, 1).players == 4 && new TabuSim(9, 1).players == 8);

        // ---------------- Parti Odası: köşe oyunları ----------------
        Check($"party hub lists at least 10 games ({PartyCatalog.All.Length})", PartyCatalog.All.Length >= 10);
        bool iconsOk = true, catsOk = true;
        foreach (var e in PartyCatalog.All)
        {
            if (Resources.Load<Sprite>("Art/" + e.icon) == null) { iconsOk = false; sb.AppendLine("  missing icon " + e.icon); }
            if (System.Array.IndexOf(PartyCatalog.Categories, e.cat) < 0) catsOk = false;
        }
        Check("every party game has an icon and a category", iconsOk && catsOk);

        // her köşe oyunu 2, 3 ve 4 kişiyle sonuna kadar oynanır ve bir kazanan çıkar
        foreach (var e in PartyCatalog.All)
        {
            if (e.index < PartyCatalog.ZoneFirst) continue;
            for (int n = 2; n <= 4; n++)
            {
                var z = PartyCatalog.Create(e.index, n, 11 + n);
                var rnd = new System.Random(n);
                float secs = 0;
                while (!z.ended && secs < 600)
                {
                    z.Step(1 / 30f); secs += 1 / 30f;
                    // Hızlı Hesap'ta rastgele basan her yanlışta puan kaybeder; orada bot yalnızca doğruya basar
                    bool smart = z is MathSim;
                    for (int i = 0; i < n; i++)
                        if (rnd.NextDouble() < .06 && (!smart || ((MathSim)z).correct)) z.Tap(i, (float)rnd.NextDouble(), (float)rnd.NextDouble());
                }
                Check($"{e.name} {n}p ends with a winner ({secs:0}s)", z.ended && z.winner >= 0 && z.winner < n && z.big.Length == n);
            }
        }

        // Anahtar Kapma: herkeste aynı kilit sırası, yanlış kilit kilitler, doğru kilit puan
        {
            var ks = new KeySim(3, 5);
            ZRun(ks, ZoneSim.LeadIn + 0.1f);
            int g = 0;
            while (ks.key < 0 && g++ < 2000) { if (ks.bomb) { ZRun(ks, KeySim.BombShow + .05f); continue; } ks.Step(1 / 60f); }
            int right = System.Array.IndexOf(ks.order, ks.key), wrong = (right + 1) % 4;
            ks.Tap(1, KeySim.LockX(wrong), KeySim.LockY);
            Check("key: wrong lock locks you out", ks.locked[1] && ks.scores[1] == 0);
            ks.Tap(0, KeySim.LockX(right), KeySim.LockY);
            Check("key: first on the right lock scores", ks.scores[0] == 1);
        }
        // Kasa Düellosu: üçlü tablo, aynı kart üçüncü kez seçilemez, yenilen rakip başına puan
        {
            bool table = DuelSim.Beats(0, 1) && DuelSim.Beats(1, 2) && DuelSim.Beats(2, 0) && !DuelSim.Beats(1, 0) && !DuelSim.Beats(0, 0);
            Check("duel: key > lock > bomb > key", table);
            var du = new DuelSim(3, 7);
            ZRun(du, ZoneSim.LeadIn + 0.1f);
            for (int rr = 0; rr < 2; rr++)
            {
                du.Tap(0, DuelSim.CardX(0), DuelSim.CardY); du.Tap(1, DuelSim.CardX(1), DuelSim.CardY); du.Tap(2, DuelSim.CardX(1), DuelSim.CardY);
                du.Step(1 / 60f);
                if (rr == 0) Check($"duel: key beats two locks = +2 ({du.scores[0]})", du.scores[0] == 2 && du.scores[1] == 0);
                ZRun(du, DuelSim.ShowTime + .05f);
            }
            Check("duel: same card can't be picked a third time", !du.Allowed(0, 0) && du.Allowed(0, 1));
        }
        // Halat Çek: ritimde çekmek güçlü, kalabalık takım avantajsız, bayrağı getiren takım turu alır
        {
            var tg = new TugSim(2, 3);
            ZRun(tg, ZoneSim.LeadIn + 0.05f);
            while (!tg.OnBeat) tg.Step(1 / 120f);
            float r0 = tg.rope; tg.Tap(0); float onBeat = tg.rope - r0;
            while (tg.OnBeat) tg.Step(1 / 120f);
            r0 = tg.rope; tg.Tap(0); float offBeat = tg.rope - r0;
            Check($"tug: pulling on the beat is stronger ({onBeat:0.000} vs {offBeat:0.000})", onBeat > offBeat * 2.5f);
            var t4 = new TugSim(4, 3); ZRun(t4, ZoneSim.LeadIn + 0.05f);
            while (!t4.OnBeat) t4.Step(1 / 120f);
            t4.Tap(0); float half = t4.rope;
            Check("tug: in 4 players each pull is half (teams of 2)", System.Math.Abs(half - onBeat / 2) < 1e-4f);
            tg.rope = 1.01f; tg.Step(1 / 60f);
            Check("tug: flag on our side wins the round for the team", tg.scores[0] == 1 && tg.scores[1] == 0);
        }

        // Bomba Pası: yalnızca bombayı tutan pas verebilir, pas sıradakine gider
        var bomb = new BombSim(3, 1);
        ZRun(bomb, ZoneSim.LeadIn + 1.2f);
        int h = bomb.holder;
        bomb.Tap((h + 1) % 3, bomb.CodeX, BombSim.ButtonY);
        Check("bomb: only the holder can pass", bomb.holder == h);
        float wrongX = BombSim.ButtonX((System.Array.IndexOf(bomb.order, bomb.code) + 1) % 3);
        bomb.Tap(h, wrongX, BombSim.ButtonY);
        Check("bomb: wrong digit doesn't pass", bomb.holder == h);
        ZRun(bomb, .55f);
        bomb.Tap(h, bomb.CodeX, BombSim.ButtonY);
        Check("bomb: pass goes to the next player", bomb.holder == (h + 1) % 3);
        int h2 = bomb.holder;
        bomb.Tap(h2, bomb.CodeX, BombSim.ButtonY);
        Check("bomb: can't throw it straight back (must hold a moment)", bomb.holder == h2);
        ZRun(bomb, BombSim.MinHold + .05f);
        bomb.fuse = .01f;
        int victim = bomb.holder;
        ZRun(bomb, .1f);
        Check("bomb: holder is out when it blows", !bomb.alive[victim] && bomb.big[victim] == "BUM!");

        // Tam Zamanında: hedefe en yakın duran puan alır
        var tm = new TimerSim(2, 2);
        ZRun(tm, ZoneSim.LeadIn + 1.2f);
        while (tm.clock < tm.target - .05f) tm.Step(1 / 60f);
        tm.Tap(1);
        while (tm.clock < tm.target + 1.5f) tm.Step(1 / 60f);
        tm.Tap(0);
        tm.Step(1 / 60f);
        Check($"timer: closest to {TimerSim.Sec(tm.target)} scores", tm.scores[1] == 1 && tm.scores[0] == 0);

        // Hızlı Hesap: yanlışa basan puan kaybeder ve kilitlenir, doğruya ilk basan puan alır
        var mt = new MathSim(2, 3);
        ZRun(mt, ZoneSim.LeadIn + 1.2f);
        int guard = 0;
        while (mt.correct && guard++ < 60 * 60) mt.Step(1 / 60f);   // yanlış bir işlem gelene kadar bekle (yeni tur başladığı an)
        mt.Tap(0);
        Check($"math: tapping a wrong sum locks ({mt.big[0]})", mt.locked[0]);
        guard = 0;
        while (!mt.correct && guard++ < 60 * 60) mt.Step(1 / 60f);
        int s1 = mt.scores[1];
        mt.Tap(1);
        Check("math: first tap on a right sum scores", mt.scores[1] == s1 + 1);

        // Köstebek Avı: köstebeğe dokunan puan alır, boşa dokunmak bir şey yapmaz, herkese aynı köstebekler çıkar
        var ml = new MoleSim(2, 4);
        ZRun(ml, ZoneSim.LeadIn + 1.2f);
        guard = 0;
        while (ml.pops[0].Count == 0 && guard++ < 600) ml.Step(1 / 60f);
        var mole = ml.pops[0][0];
        Check("mole: same moles for everyone", ml.pops[1].Count == ml.pops[0].Count && ml.pops[1][0].x == mole.x);
        ml.Tap(0, mole.x > .5f ? .05f : .95f, .97f);
        Check("mole: tapping empty ground does nothing", ml.scores[0] == 0);
        ml.Tap(0, mole.x, mole.y);
        Check("mole: tapping a mole scores (or a bomb costs)", mole.bomb ? ml.scores[0] == 0 : ml.scores[0] == 1);

        // Balon Şişir: sınırı geçen balon patlar
        var bl = new BalloonSim(2, 5);
        ZRun(bl, ZoneSim.LeadIn + 1.2f);
        for (int i = 0; i <= bl.limit; i++) bl.Tap(0);
        bl.Tap(1);
        Check($"balloon: pumping past {bl.limit} pops it", bl.popped[0] && !bl.popped[1]);
        ZRun(bl, BalloonSim.RoundTime);
        Check("balloon: the unpopped balloon takes the round", bl.scores[1] == 1);

        // Son Kalan: erken basan elenir; BAS! sonrası en son basan elenir
        var ls = new LastSim(3, 6);
        ZRun(ls, ZoneSim.LeadIn + .1f);   // oyun başladı, BAS! en erken 1,2 sn sonra
        ls.Tap(2);
        Check("last: early tap is out", !ls.alive[2]);
        var ls2 = new LastSim(3, 7);
        ZRun(ls2, ZoneSim.LeadIn + .1f);
        guard = 0;
        while (!ls2.go && guard++ < 600) ls2.Step(1 / 60f);
        ls2.Tap(0); ls2.Tap(1);
        Check("last: slowest is out", !ls2.alive[2] && ls2.alive[0] && ls2.alive[1]);

        // Kaç Tane?: doğru sayıyı tutturan turu alır
        var ct = new CountSim(2, 8);
        ZRun(ct, ZoneSim.LeadIn + .5f + CountSim.ShowTime);
        Check("count: guessing opens after the stars hide", ct.Guessing);
        for (int i = 0; i < ct.answer; i++) ct.Tap(0, CountSim.BtnX[2], CountSim.BtnY);
        ct.Tap(1, CountSim.BtnX[2], CountSim.BtnY);
        ct.Tap(1, CountSim.BtnX[2], CountSim.BtnY);
        ct.Tap(1, CountSim.BtnX[0], CountSim.BtnY);
        Check("count: minus lowers the guess", ct.guess[1] == 1);
        ct.Tap(0, CountSim.BtnX[1], CountSim.BtnY);
        ct.Tap(0, CountSim.BtnX[2], CountSim.BtnY);
        Check("count: locked guess can't change", ct.locked[0] && ct.guess[0] == ct.answer);
        ZRun(ct, CountSim.GuessTime);
        Check($"count: exact guess ({ct.answer}) locked first wins the round with a bonus", ct.scores[0] == 2 && ct.scores[1] == 0);

        sb.AppendLine(bad == 0 ? "VERIFY ALL OK" : "VERIFY FAILED " + bad);
        Debug.Log(sb.ToString());
        if (Application.isBatchMode && bad > 0) EditorApplication.Exit(2);
    }

    static bool Tapped(CarSim c) { c.Tap(0); return !c.cars[0].braking; }

    static void Run(PartySim s, float seconds) { for (float t = 0; t < seconds; t += 1 / 60f) s.Step(1 / 60f); }
    static void ZRun(ZoneSim s, float seconds) { for (float t = 0; t < seconds; t += 1 / 60f) s.Step(1 / 60f); }
    static void Until(PartySim s, Phase p) { for (int i = 0; i < 60 * 10 && s.phase != p && s.phase != Phase.End; i++) s.Step(1 / 60f); }
}
