using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RO.Party
{
    /// Köşe oyunlarının (Bomba Pası, Tam Zamanında, Hızlı Hesap, Köstebek Avı, Balon Şişir, Son Kalan, Kaç Tane?) ortak ekranı.
    /// Her oyuncunun kendi köşesi; karşıdakiler için ters döner. Dokunulan yer köşeye göre 0-1 olarak kurallara gider.
    /// level = oyun * 10 + oyuncu sayısı.
    public class ZoneGame : MonoBehaviour, IMiniGame
    {
        static readonly string[] PlayerNames = { "Kırmızı", "Mavi", "Sarı", "Yeşil" };

        ZoneSim sim;
        RectTransform root, again;
        readonly List<Zone> zones = new List<Zone>();
        bool celebrated;

        class Zone
        {
            public RectTransform rt, inner, markHost;
            public Image face;
            public Text big, small, rule, score;
            public string lastBig;
            public float pop;
            public readonly List<Image> pool = new List<Image>();
        }

        /// Köşeye dokunuşu (her parmak ayrı) köşe içindeki konumuyla bildirir.
        class Tapper : MonoBehaviour, IPointerDownHandler
        {
            public System.Action<Vector2> onTap;
            public RectTransform area;
            public void OnPointerDown(PointerEventData e)
            {
                Vector2 p = new Vector2(.5f, .5f);
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(area, e.position, e.pressEventCamera, out var local))
                {
                    var r = area.rect;
                    p = new Vector2((local.x - r.xMin) / r.width, (local.y - r.yMin) / r.height);
                }
                onTap?.Invoke(p);
            }
        }

        public void Begin(int level)
        {
            int game = level / 10, players = Mathf.Clamp(level % 10, 2, 4);
            sim = PartyCatalog.Create(game, players, Random.Range(1, int.MaxValue));
            if (sim == null) { App.I.ShowMenu(); return; }
            sim.Sound += OnSound;
            App.I.SetBackground(Art.Hex("#1B2A7A"), Art.Hex("#0B1240"));
            root = UI.Node(App.I.Safe, "ZoneParty").Fill(0, 0, 1, 1, 24, 24, 24, 24);

            for (int i = 0; i < players; i++) BuildZone(players, i, PartyCatalog.Find(game)?.name ?? "");

            var exit = UI.Btn(root, Art.Ui("Blue", "button_round_depth_gradient"), null, 0, Color.white, PartyKit.ExitTap);
            exit.GetComponent<RectTransform>().At(.5f, .5f, .5f, .5f, -90, 0, 140, 140);
            var x = UI.Img(exit.transform, Art.Ui("Extra", "icon_cross"), Color.white);
            x.rectTransform.Fill(0, 0, 1, 1, 38, 44, 38, 30);
            var ag = UI.Btn(root, Art.Ui("Yellow", "button_rectangle_depth_gradient"), "Rövanş", 50, UI.Ink, () => App.I.Restart());
            again = ag.GetComponent<RectTransform>().At(.5f, .5f, .5f, .5f, 110, 0, 280, 120);
            again.gameObject.SetActive(false);
            Render(true);
        }

        public void Stop()
        {
            if (root) Destroy(root.gameObject);
            Destroy(gameObject);
        }

        void BuildZone(int n, int i, string gameName)
        {
            const float gap = 10;
            PartyGame.ZoneAnchors(n, i, out float x0, out float y0, out float x1, out float y1, out bool flip);
            var host = UI.Node(root, "zone" + i).Fill(x0, y0, x1, y1, gap, gap, gap, gap);
            var z = new Zone { rt = host };
            var col = PartyGame.PlayerColors[i];
            z.face = UI.Img(host, Art.RoundRect("zone", 160, 160, 56, Color.white, Color.white, Color.white, 0, 100), Art.Hex("#13205E"), "face");
            z.face.rectTransform.Fill(0, 0, 1, 1);
            z.face.raycastTarget = true;
            var border = UI.Img(host, Art.RoundRect("zoneborder", 160, 160, 56, new Color(1, 1, 1, 0), new Color(1, 1, 1, 0), Color.white, 9, 100), col, "border");
            border.rectTransform.Fill(0, 0, 1, 1);

            z.inner = UI.Node(host, "inner").Fill(0, 0, 1, 1, 30, 30, 30, 30);
            if (flip) z.inner.localRotation = Quaternion.Euler(0, 0, 180);
            int idx = i;
            var tap = host.gameObject.AddComponent<Tapper>();
            tap.area = z.inner;
            tap.onTap = p => sim.Tap(idx, p.x, p.y);

            z.markHost = UI.Node(z.inner, "marks").Fill(0, 0, 1, 1);
            var name = UI.Txt(z.inner, UI.Upper(PlayerNames[i]) + "  ·  " + gameName, 36, col);
            name.rectTransform.Fill(0, 1, 1, 1, 0, -70, 0, 14);
            z.big = UI.Stroke(UI.Txt(z.inner, "", n == 4 ? 96 : 130, Color.white), new Color(0, 0, 0, .35f), 4);
            z.big.rectTransform.Fill(0, .4f, 1, .82f);
            z.big.resizeTextForBestFit = true;
            z.big.resizeTextMinSize = 36;
            z.big.resizeTextMaxSize = n == 4 ? 96 : 130;
            z.big.verticalOverflow = VerticalWrapMode.Truncate;
            z.small = UI.Txt(z.inner, "", n == 4 ? 30 : 38, UI.Soft, TextAnchor.MiddleCenter, false);
            z.small.rectTransform.Fill(0, .22f, 1, .4f);
            z.rule = UI.Txt(z.inner, "", n == 4 ? 30 : 36, Color.white, TextAnchor.MiddleCenter, false);
            z.rule.rectTransform.Fill(0, .1f, 1, .4f);
            z.score = UI.Txt(z.inner, "", n == 4 ? 56 : 72, Color.white);
            z.score.rectTransform.Fill(0, 0, 1, 0, 0, -10, 0, -80);
            zones.Add(z);
        }

        void OnSound(string s)
        {
            switch (s)
            {
                case "go": Sfx.Play("jump-high", 0.6f); break;
                case "good": Sfx.Play("coin", 0.7f, 1.2f); break;
                case "bad": Sfx.Play("hurt", 0.6f, 1.2f); break;
                case "boom": Sfx.Play("hurt", 1f, .6f); App.I.Shake(.6f); Haptics.Buzz(); break;
                case "tick": Sfx.Play("select", 0.6f, 0.9f); break;
                case "tap": Sfx.Play("select", 0.35f, 1.6f); break;
                case "win": Sfx.Play("magic", 0.9f); break;
            }
        }

        void Update()
        {
            if (sim == null) return;
            sim.Step(Mathf.Min(Time.deltaTime, .05f));   // takılmadan sonra fitil/süre bir anda dolmasın
            Render(false);
        }

        void Render(bool snap)
        {
            for (int i = 0; i < zones.Count; i++)
            {
                var z = zones[i];
                var col = PartyGame.PlayerColors[i];
                string b = sim.big[i] ?? "";
                if (z.lastBig != b) { z.lastBig = b; z.big.text = b; z.pop = 1; }
                z.pop = Mathf.Max(0, z.pop - Time.deltaTime * 5f);
                z.big.rectTransform.localScale = Vector3.one * (1 + z.pop * 0.18f);
                z.big.color = sim.style[i] == ZStyle.Win ? UI.Ink : Color.white;
                Color face = sim.style[i] switch
                {
                    ZStyle.Go => Art.Hex("#17804A"),
                    ZStyle.Bad => Art.Hex("#86202E"),
                    ZStyle.Win => col,
                    _ => Art.Hex("#13205E"),
                };
                z.face.color = snap ? face : Color.Lerp(z.face.color, face, Time.deltaTime * 14f);
                z.rule.text = sim.rule;
                z.small.text = sim.playing || sim.ended ? sim.small[i] ?? "" : "";
                bool matchPoint = sim.goal < 999 && !sim.ended && sim.scores[i] == sim.goal - 1;
                z.score.text = sim.goal >= 999 ? "" : sim.scores[i] + " / " + sim.goal + (matchPoint ? "  MAÇ SAYISI!" : "");
                z.score.color = matchPoint ? UI.Sun : Color.white;
                DrawMarks(z, sim.marks[i], i);
                if (sim.style[i] == ZStyle.Win) z.rt.localScale = Vector3.one * (1 + Mathf.Sin(Time.time * 6) * 0.015f);
            }

            if (sim.ended && !celebrated)
            {
                celebrated = true;
                Quests.Report(QuestSim.Kind.PlayParty);
                again.gameObject.SetActive(true);
                again.gameObject.AddComponent<Pop>().delay = 1.5f;   // hâlâ basan biri kutlamayı atlayıp yeni maç başlatmasın
                PartyKit.Celebrate();
                Confetti.Burst(App.I.Canvas.transform, 160);
            }
        }

        /// İşaretleri havuzdaki resimlerle çizer; boyut köşenin kısa kenarına göre.
        void DrawMarks(Zone z, List<Mark> marks, int player)
        {
            var r = z.markHost.rect;
            float unit = Mathf.Min(r.width, r.height);
            while (z.pool.Count < marks.Count) z.pool.Add(UI.Img(z.markHost, null, Color.white, "mark"));
            for (int k = 0; k < z.pool.Count; k++)
            {
                var im = z.pool[k];
                bool on = k < marks.Count;
                if (im.gameObject.activeSelf != on) im.gameObject.SetActive(on);
                if (!on) continue;
                var m = marks[k];
                var spr = m.sprite == "@balloon" ? Art.Dot() : Art.Load(m.sprite);
                if (im.sprite != spr) { im.sprite = spr; im.preserveAspect = true; }
                var c = m.tint >= 0 ? PartyGame.PlayerColors[m.tint] : Color.white;
                c.a = m.alpha;
                im.color = c;
                float s = m.size * unit;
                im.rectTransform.At(0, 0, .5f, .5f, m.x * r.width, m.y * r.height, s, m.sprite == "@balloon" ? s * 1.15f : s);
                im.rectTransform.localRotation = Quaternion.Euler(0, 0, m.rot);
            }
        }
    }
}
