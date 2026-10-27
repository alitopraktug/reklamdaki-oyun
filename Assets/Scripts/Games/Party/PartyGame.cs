using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RO.Party
{
    /// Parti modunun ekranı: her oyuncunun kendi köşesi, karşıdakiler için ters dönmüş yazılar.
    /// level = oyun * 10 + oyuncu sayısı (App.StartGame tek bir tamsayı taşıdığı için).
    public class PartyGame : MonoBehaviour, IMiniGame
    {
        public static readonly Color[] PlayerColors = { Art.Hex("#FF5A4E"), Art.Hex("#3EA6FF"), Art.Hex("#FFC83A"), Art.Hex("#33D17A") };
        static readonly string[] PlayerNames = { "Kırmızı", "Mavi", "Sarı", "Yeşil" };
        public static readonly Color[] WordColors = { Art.Hex("#FF5A4E"), Art.Hex("#3EA6FF"), Art.Hex("#FFC83A"), Art.Hex("#33D17A"), Art.Hex("#B57CFF") };

        PartySim sim;
        RectTransform root, again;
        readonly List<Zone> zones = new List<Zone>();
        bool celebrated;

        class Zone
        {
            public RectTransform rt, inner;
            public Image face, bar;
            public Text big, rule, score;
            public string lastBig;
            public float pop;
        }

        /// Bölgeye dokunulduğunda (her parmak ayrı) sim'e bildirir.
        class Tapper : MonoBehaviour, IPointerDownHandler
        {
            public System.Action onTap;
            public void OnPointerDown(PointerEventData e) => onTap?.Invoke();
        }

        public void Begin(int level)
        {
            int game = level / 10;
            if (game >= 3)
            {
                // arabalı oyunlar, Tabu ve köşe oyunları kendi bileşenlerinde; bu nesne yalnızca onları taşır
                delegated = game >= PartyCatalog.ZoneFirst ? gameObject.AddComponent<ZoneGame>()
                    : game == TabuGame.Index ? (IMiniGame)gameObject.AddComponent<TabuGame>() : gameObject.AddComponent<CarGame>();
                delegated.Begin(level);
                return;
            }
            int players = Mathf.Clamp(level % 10, 2, 4);
            sim = new PartySim(players, (PGame)game, Random.Range(1, int.MaxValue));
            sim.Sound += OnSound;
            App.I.SetBackground(Art.Hex("#1B2A7A"), Art.Hex("#0B1240"));

            root = UI.Node(App.I.Safe, "Party").Fill(0, 0, 1, 1, 24, 24, 24, 24);
            BuildZones(players);

            var exit = UI.Btn(root, Art.Ui("Blue", "button_round_depth_gradient"), null, 0, Color.white, PartyKit.ExitTap);
            exit.GetComponent<RectTransform>().At(.5f, .5f, .5f, .5f, -90, 0, 140, 140);
            var x = UI.Img(exit.transform, Art.Ui("Extra", "icon_cross"), Color.white);
            x.rectTransform.Fill(0, 0, 1, 1, 38, 44, 38, 30);

            var ag = UI.Btn(root, Art.Ui("Yellow", "button_rectangle_depth_gradient"), "Rövanş", 50, UI.Ink, () => App.I.Restart());
            again = ag.GetComponent<RectTransform>().At(.5f, .5f, .5f, .5f, 110, 0, 280, 120);
            again.gameObject.SetActive(false);
            Render(true);
        }

        IMiniGame delegated;

        public void Stop()
        {
            if (delegated != null) { delegated.Stop(); return; }
            if (root) Destroy(root.gameObject);
            Destroy(gameObject);
        }

        void BuildZones(int n)
        {
            const float gap = 10;
            for (int i = 0; i < n; i++)
            {
                ZoneAnchors(n, i, out float x0, out float y0, out float x1, out float y1, out bool flip);

                var host = UI.Node(root, "zone" + i).Fill(x0, y0, x1, y1, gap, gap, gap, gap);
                var z = new Zone { rt = host };
                var col = PlayerColors[i];
                z.face = UI.Img(host, Art.RoundRect("zone", 160, 160, 56, Color.white, Color.white, Color.white, 0, 100), Art.Hex("#13205E"), "face");
                z.face.rectTransform.Fill(0, 0, 1, 1);
                z.face.raycastTarget = true;
                var border = UI.Img(host, Art.RoundRect("zoneborder", 160, 160, 56, new Color(1, 1, 1, 0), new Color(1, 1, 1, 0), Color.white, 9, 100), col, "border");
                border.rectTransform.Fill(0, 0, 1, 1);
                int idx = i;
                host.gameObject.AddComponent<Tapper>().onTap = () => sim.Tap(idx);

                z.inner = UI.Node(host, "inner").Fill(0, 0, 1, 1, 30, 30, 30, 30);
                if (flip) z.inner.localRotation = Quaternion.Euler(0, 0, 180);
                var name = UI.Txt(z.inner, UI.Upper(PlayerNames[i]), 44, col);
                name.rectTransform.Fill(0, 1, 1, 1, 0, -90, 0, 20);
                z.big = UI.Stroke(UI.Txt(z.inner, "", n == 4 ? 104 : 140, Color.white), new Color(0, 0, 0, .35f), 4);
                z.big.rectTransform.Fill(0, .35f, 1, .8f);
                z.big.resizeTextForBestFit = true;
                z.big.resizeTextMinSize = 40;
                z.big.resizeTextMaxSize = n == 4 ? 104 : 140;
                z.big.horizontalOverflow = HorizontalWrapMode.Wrap;
                z.rule = UI.Txt(z.inner, "", 36, UI.Soft, TextAnchor.MiddleCenter, false);
                z.rule.rectTransform.Fill(0, .12f, 1, .38f);
                var barBg = UI.Img(z.inner, Art.RoundRect("pbar", 64, 32, 16, Color.white, Color.white, Color.clear, 0), new Color(1, 1, 1, .14f), "barbg");
                barBg.rectTransform.Fill(.1f, .1f, .9f, .1f, 0, -12, 0, -12);
                var fh = UI.Node(barBg.transform, "fill").Fill(0, 0, 1, 1, 4, 4, 4, 4);
                z.bar = UI.Img(fh, Art.RoundRect("pbarfill", 64, 32, 12, Color.white, Color.white, Color.clear, 0), col, "fill");
                z.bar.rectTransform.Fill(0, 0, 0, 1);
                z.score = UI.Txt(z.inner, "", n == 4 ? 64 : 84, Color.white);
                z.score.rectTransform.Fill(0, 0, 1, 0, 0, -20, 0, -90);
                zones.Add(z);
            }
        }

        /// Oyuncu köşeleri: 2 → üst/alt; 3 → üst tam genişlik, alt ikiye bölünmüş; 4 → 2×2. Üsttekiler ters döner.
        public static void ZoneAnchors(int n, int i, out float x0, out float y0, out float x1, out float y1, out bool flip)
        {
            x0 = 0; x1 = 1;
            if (n == 2) { y0 = i == 0 ? .5f : 0; y1 = i == 0 ? 1 : .5f; flip = i == 0; }
            else if (n == 3)
            {
                if (i == 0) { y0 = .5f; y1 = 1; flip = true; }
                else { y0 = 0; y1 = .5f; x0 = i == 1 ? 0 : .5f; x1 = i == 1 ? .5f : 1; flip = false; }
            }
            else { y0 = i < 2 ? .5f : 0; y1 = i < 2 ? 1 : .5f; x0 = i % 2 == 0 ? 0 : .5f; x1 = i % 2 == 0 ? .5f : 1; flip = i < 2; }
        }

        void OnSound(string s)
        {
            switch (s)
            {
                case "go": Sfx.Play("jump-high", 0.6f); break;
                case "good": Sfx.Play("coin", 0.7f, 1.2f); break;
                case "bad": Sfx.Play("hurt", 0.6f, 1.2f); break;
                case "tick": Sfx.Play("select", 0.6f, 0.9f); break;
                case "tap": Sfx.Play("select", 0.35f, 1.6f); break;
                case "win": Sfx.Play("magic", 0.9f); break;
            }
        }

        void Update()
        {
            if (sim == null) return;
            sim.Step(Mathf.Min(Time.deltaTime, .05f));
            Render(false);
        }

        void Render(bool snap)
        {
            for (int i = 0; i < zones.Count; i++)
            {
                var z = zones[i];
                var col = PlayerColors[i];
                if (z.lastBig != sim.big[i]) { z.lastBig = sim.big[i]; z.big.text = sim.big[i]; z.pop = 1; }
                z.pop = Mathf.Max(0, z.pop - Time.deltaTime * 5f);
                z.big.rectTransform.localScale = Vector3.one * (1 + z.pop * 0.18f);
                z.big.color = sim.bigColor >= 0 ? WordColors[sim.bigColor] : sim.style[i] == ZStyle.Win ? UI.Ink : Color.white;

                Color face = sim.style[i] switch
                {
                    ZStyle.Go => Art.Hex("#17804A"),
                    ZStyle.Bad => Art.Hex("#86202E"),
                    ZStyle.Win => col,
                    _ => Art.Hex("#13205E"),
                };
                z.face.color = snap ? face : Color.Lerp(z.face.color, face, Time.deltaTime * 14f);
                z.rule.text = sim.rule;
                z.score.text = sim.scores[i] + " / " + sim.goal;
                z.bar.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(sim.scores[i] / (float)sim.goal), 1);
                if (sim.style[i] == ZStyle.Win) z.rt.localScale = Vector3.one * (1 + Mathf.Sin(Time.time * 6) * 0.015f);
            }

            if (sim.phase == Phase.End && !celebrated)
            {
                celebrated = true;
                Quests.Report(QuestSim.Kind.PlayParty);
                again.gameObject.SetActive(true);
                again.gameObject.AddComponent<Pop>().delay = 1.5f;   // hâlâ basan biri kutlamayı atlayıp yeni maç başlatmasın
                PartyKit.Celebrate();
                Confetti.Burst(App.I.Canvas.transform, 160);
            }
        }
    }
}
