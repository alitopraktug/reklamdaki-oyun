using UnityEngine;
using UnityEngine.UI;

namespace RO.Party
{
    /// Tabu (beta) ekranı. Telefon anlatıcıda durur: takım şeridi, skor, süre, kart ve Tabu / Pas / Doğru.
    /// level = Index * 10 + oyuncu sayısı (4, 6 ya da 8).
    public class TabuGame : MonoBehaviour, IMiniGame
    {
        public const int Index = 6;
        public static readonly Color Red = Art.Hex("#FF5A4E"), Blue = Art.Hex("#3EA6FF");

        TabuSim sim;
        RectTransform root, page;
        Text timer, scoreR, scoreB, teamLine, passLabel;
        Image band, ring;
        TPhase shown = (TPhase)(-1);
        int shownCard = -2;
        float pop;
        RectTransform cardRt;

        Color TeamColor(int t) => t == 0 ? Red : Blue;

        public void Begin(int level)
        {
            int players = Mathf.Clamp(level % 10, 4, 8);
            sim = new TabuSim(players, Random.Range(1, int.MaxValue));
            sim.Sound += s =>
            {
                switch (s)
                {
                    case "good": Sfx.Play("coin", 0.8f, 1.1f); break;
                    case "bad": Sfx.Play("hurt", 0.7f, 1.1f); Haptics.Buzz(); break;
                    case "pass": Sfx.Play("throw", 0.5f, 1.2f); break;
                    case "tick": Sfx.Play("select", 0.5f, 1.3f); break;
                    case "end": Sfx.Play("bump", 0.8f, 0.7f); Haptics.Buzz(); break;
                    case "win": Sfx.Play("magic", 0.9f); break;
                }
            };
            App.I.SetBackground(Art.Hex("#2A1F5E"), Art.Hex("#120C30"));
            root = UI.Node(App.I.Safe, "Tabu").Fill(0, 0, 1, 1, 30, 30, 30, 30);

            // üst şerit: çıkış, takım, beta etiketi, skorlar
            band = UI.Img(root, Art.RoundRect("tabuband", 128, 96, 40, Color.white, Color.white, Color.clear, 0), Red, "band");
            band.rectTransform.Fill(0, 1, 1, 1, 0, -220, 0, 0);
            var exit = UI.Btn(band.transform, Art.Ui("Blue", "button_square_depth_gradient"), null, 0, Color.white, App.I.ShowMenu);
            exit.GetComponent<RectTransform>().At(0, .5f, 0, .5f, 20, 4, 120, 120);
            var ar = UI.Img(exit.transform, Art.Ui("Yellow", "arrow_basic_w"), Color.white);
            ar.rectTransform.Fill(0, 0, 1, 1, 30, 36, 30, 24);
            teamLine = UI.Stroke(UI.Txt(band.transform, "", 50, Color.white), new Color(0, 0, 0, .35f), 3);
            teamLine.rectTransform.Fill(0, 0, 1, 1, 160, 20, 200, 20);
            Beta.Badge(band.transform).At(1, .5f, 1, .5f, -20, 0, 170, 76);

            var scores = UI.Node(root, "Scores").Fill(0, 1, 1, 1, 0, -380, 0, 240);
            scoreR = ScorePill(scores, 0, Red, "KIRMIZI");
            scoreB = ScorePill(scores, 1, Blue, "MAVİ");
            ring = UI.Img(scores, Art.Dot(), new Color(1, 1, 1, .12f), "timerbg");
            ring.rectTransform.At(.5f, .5f, .5f, .5f, 0, 0, 120, 120);
            timer = UI.Txt(ring.transform, "", 56, Color.white);
            timer.rectTransform.Fill(0, 0, 1, 1, 0, 6, 0, 0);

            page = UI.Node(root, "Page").Fill(0, 0, 1, 1, 0, 0, 0, 400);
            Render();
        }

        Text ScorePill(Transform parent, int side, Color c, string label)
        {
            var p = UI.Img(parent, Art.RoundRect("tabupill", 128, 96, 40, Color.white, Color.white, Color.clear, 0), new Color(c.r, c.g, c.b, .25f), "pill");
            p.rectTransform.Fill(side == 0 ? 0 : .58f, 0, side == 0 ? .42f : 1, 1);
            var l = UI.Txt(p.transform, label, 30, c, TextAnchor.UpperCenter);
            l.rectTransform.Fill(0, 0, 1, 1, 0, 0, 0, 8);
            var s = UI.Txt(p.transform, "0", 60, Color.white, TextAnchor.LowerCenter);
            s.rectTransform.Fill(0, 0, 1, 1, 0, 4, 0, 0);
            return s;
        }

        public void Stop()
        {
            if (root) Destroy(root.gameObject);
            Destroy(gameObject);
        }

        void Update()
        {
            if (sim == null) return;
            sim.Step(Time.deltaTime);
            Render();
        }

        void Render()
        {
            band.color = Color.Lerp(band.color, TeamColor(sim.team), Time.deltaTime * 8f);
            teamLine.text = sim.phase == TPhase.End ? "OYUN BİTTİ" : TabuSim.TeamNames[sim.team].ToUpper(new System.Globalization.CultureInfo("tr-TR")) + " TAKIM · " + sim.Narrator + ". anlatıcı";
            scoreR.text = sim.scores[0].ToString();
            scoreB.text = sim.scores[1].ToString();
            timer.text = sim.phase == TPhase.Turn ? Mathf.CeilToInt(sim.timeLeft).ToString() : (sim.turn + (sim.phase == TPhase.End ? 0 : 1)) + "/" + sim.TotalTurns;
            timer.fontSize = sim.phase == TPhase.Turn ? 56 : 34;
            timer.color = sim.phase == TPhase.Turn && sim.timeLeft <= 10 ? UI.Red : Color.white;

            if (sim.phase != shown) { shown = sim.phase; shownCard = -2; Build(); }
            if (sim.phase == TPhase.Turn && sim.card != shownCard) { shownCard = sim.card; FillCard(); }
            if (cardRt != null)
            {
                pop = Mathf.Max(0, pop - Time.deltaTime * 5f);
                cardRt.localScale = Vector3.one * (1 + pop * 0.06f);
            }
            if (passLabel != null) passLabel.text = "PAS (" + sim.passesLeft + ")";
        }

        Text word;
        Text[] banned;

        void Build()
        {
            UI.Clear(page);
            cardRt = null; passLabel = null;
            var tc = TeamColor(sim.team);
            switch (sim.phase)
            {
                case TPhase.Ready:
                {
                    var msg = UI.Stroke(UI.Txt(page, "Telefonu " + TabuSim.TeamNames[sim.team] + " takımın " + sim.Narrator + ". oyuncusuna ver", 64, Color.white), new Color(0, 0, 0, .4f), 3);
                    msg.rectTransform.Fill(0, .55f, 1, .9f, 30, 0, 30, 0);
                    var info = UI.Txt(page, "Anlatıcı kartı yasaklı kelimeleri söylemeden anlatır. Karşı takım kartı izler, yasaklı kelime söylenirse \"TABU!\" der.\n60 saniye · 3 pas · doğru +1 · tabu −1", 38, UI.Soft, TextAnchor.UpperCenter, false);
                    info.rectTransform.Fill(0, .25f, 1, .55f, 40, 0, 40, 0);
                    var go = UI.Btn(page, Art.Ui(sim.team == 0 ? "Red" : "Blue", "button_rectangle_depth_gradient"), "Başla", 70, Color.white, sim.StartTurn);
                    go.GetComponent<RectTransform>().At(.5f, .12f, .5f, .5f, 0, 0, 640, 180);
                    go.gameObject.AddComponent<Breathe>();
                    break;
                }
                case TPhase.Turn:
                {
                    var card = UI.Panel(page, "card", Color.white, Art.Hex("#E9ECF8"), Art.Hex("#1B1446"), 18);
                    cardRt = (RectTransform)card.transform.parent;
                    cardRt.Fill(0, .24f, 1, 1, 20, 0, 20, 10);
                    var head = UI.Img(card.transform, Art.RoundRect("tabuhead", 128, 96, 40, Color.white, Color.white, Color.white, 6), Color.Lerp(tc, Color.black, .18f), "head");
                    head.rectTransform.Fill(0, 1, 1, 1, 18, -250, 18, -18);
                    word = UI.Stroke(UI.Txt(head.transform, "", 84, Color.white), new Color(0, 0, 0, .3f), 4);
                    word.rectTransform.Fill(0, 0, 1, 1, 20, 10, 20, 10);
                    word.resizeTextForBestFit = true; word.resizeTextMinSize = 40; word.resizeTextMaxSize = 84;
                    var list = UI.Node(card.transform, "banned").Fill(0, 0, 1, 1, 40, 40, 40, 290);
                    var vl = list.gameObject.AddComponent<VerticalLayoutGroup>();
                    vl.spacing = 10; vl.childControlWidth = vl.childControlHeight = true; vl.childForceExpandHeight = true;
                    banned = new Text[5];
                    for (int i = 0; i < 5; i++)
                    {
                        banned[i] = UI.Txt(list, "", 58, Art.Hex("#B3263A"));
                        var x = UI.Img(banned[i].transform, Art.Pixel(), new Color(.7f, .15f, .23f, .15f), "line");
                        x.rectTransform.Fill(0, 0, 1, 0, 60, 0, 60, -4);
                    }
                    var row = UI.Node(page, "buttons").Fill(0, 0, 1, .2f, 10, 20, 10, 10);
                    var hl = row.gameObject.AddComponent<HorizontalLayoutGroup>();
                    hl.spacing = 20; hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = hl.childForceExpandHeight = true;
                    UI.Btn(row, Art.Ui("Red", "button_rectangle_depth_gradient"), "TABU", 56, Color.white, () => { sim.Taboo(); App.I.Shake(0.3f); });
                    var pass = UI.Btn(row, Art.Ui("Grey", "button_rectangle_depth_gradient"), "PAS", 48, UI.Ink, () => { if (!sim.Pass()) Sfx.Play("bump", 0.4f); });
                    passLabel = pass.GetComponentInChildren<Text>();
                    UI.Btn(row, Art.Ui("Green", "button_rectangle_depth_gradient"), "DOĞRU", 56, UI.Ink, sim.Correct);
                    break;
                }
                case TPhase.TurnEnd:
                {
                    var t = UI.Stroke(UI.Txt(page, "Süre doldu!", 110, tc), new Color(0, 0, 0, .4f), 4);
                    t.rectTransform.Fill(0, .62f, 1, .85f);
                    var s = UI.Txt(page, sim.turnCorrect + " doğru · " + sim.turnTaboo + " tabu", 60, Color.white);
                    s.rectTransform.Fill(0, .45f, 1, .6f);
                    int next = 1 - sim.team;
                    var b = UI.Btn(page, Art.Ui(next == 0 ? "Red" : "Blue", "button_rectangle_depth_gradient"), "Sıra " + TabuSim.TeamNames[next] + " takımda", 54, Color.white, sim.Continue);
                    b.GetComponent<RectTransform>().At(.5f, .2f, .5f, .5f, 0, 0, 760, 170);
                    b.gameObject.AddComponent<Breathe>();
                    break;
                }
                case TPhase.End:
                {
                    Quests.Report(QuestSim.Kind.PlayParty);
                    string w = sim.winner < 0 ? "Berabere!" : TabuSim.TeamNames[sim.winner] + " takım kazandı!";
                    var t = UI.Stroke(UI.Txt(page, w, 96, sim.winner < 0 ? Color.white : TeamColor(sim.winner)), new Color(0, 0, 0, .45f), 4);
                    t.rectTransform.Fill(0, .55f, 1, .85f, 20, 0, 20, 0);
                    var s = UI.Txt(page, sim.scores[0] + "  –  " + sim.scores[1], 110, Color.white);
                    s.rectTransform.Fill(0, .4f, 1, .55f);
                    var row = UI.Node(page, "end").Fill(0, .1f, 1, .26f, 40, 0, 40, 0);
                    var hl = row.gameObject.AddComponent<HorizontalLayoutGroup>();
                    hl.spacing = 30; hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = hl.childForceExpandHeight = true;
                    UI.Btn(row, Art.Ui("Grey", "button_rectangle_depth_gradient"), "Menü", 52, UI.Ink, App.I.ShowMenu);
                    UI.Btn(row, Art.Ui("Yellow", "button_rectangle_depth_gradient"), "Rövanş", 52, UI.Ink, () => App.I.Restart());
                    string score = sim.scores[0] + " – " + sim.scores[1];
                    var shareCol = sim.winner < 0 ? Art.Hex("#7B4BD6") : TeamColor(sim.winner);
                    UI.Btn(row, Art.Ui("Blue", "button_rectangle_depth_gradient"), "Paylaş", 52, Color.white, () => ShareCard.Share("Tabu", w, "Skor " + score, shareCol));
                    if (sim.winner >= 0) Confetti.Burst(App.I.Canvas.transform, 160);
                    break;
                }
            }
        }

        void FillCard()
        {
            var c = sim.Card;
            if (c == null || word == null) return;
            word.text = c[0];
            for (int i = 0; i < 5; i++) banned[i].text = c[i + 1].ToUpper(new System.Globalization.CultureInfo("tr-TR"));
            pop = 1;
        }
    }

    /// Dikkat çeken "BETA" etiketi: eğik, turuncu-pembe, hafifçe nefes alır.
    public static class Beta
    {
        public static RectTransform Badge(Transform parent)
        {
            var img = UI.Img(parent, Art.RoundRect("beta", 128, 64, 30, Art.Hex("#FF7A2F"), Art.Hex("#FF2E7E"), Color.white, 5), Color.white, "beta");
            var t = UI.Stroke(UI.Txt(img.transform, "BETA", 40, Color.white), new Color(.4f, 0, .2f, .6f), 3);
            t.rectTransform.Fill(0, 0, 1, 1, 0, 4, 0, 0);
            img.rectTransform.localRotation = Quaternion.Euler(0, 0, -8);
            img.gameObject.AddComponent<Breathe>();
            return img.rectTransform;
        }
    }
}
