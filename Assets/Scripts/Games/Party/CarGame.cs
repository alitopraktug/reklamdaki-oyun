using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RO.Party
{
    /// Arabalı parti oyunlarının ekranı (Drag Yarışı, Park Et, Şerit Kaç). Her oyuncunun köşesinde kendi yolu,
    /// kendi arabası. Kurallar CarSim'de. level = (3 + oyun) * 10 + oyuncu sayısı.
    public class CarGame : MonoBehaviour, IMiniGame
    {
        public const int FirstIndex = 3;

        CarSim sim;
        RectTransform root, again;
        readonly List<Zone> zones = new List<Zone>();
        bool celebrated;

        class Zone
        {
            public RectTransform inner, road, car, gaugeFill, green;
            public Image face, carImg;
            public Text big, score, gear, tagText;
            public readonly List<Image> obs = new List<Image>();
            public RectTransform[] dashes;
            public float tagT;
            public string lastTag = "";
        }

        class Tapper : MonoBehaviour, IPointerDownHandler
        {
            public System.Action<PointerEventData> onTap;
            public void OnPointerDown(PointerEventData e) => onTap?.Invoke(e);
        }

        public void Begin(int level)
        {
            int game = level / 10 - FirstIndex, players = Mathf.Clamp(level % 10, 2, 4);
            sim = new CarSim(players, (CarGameKind)game, Random.Range(1, int.MaxValue));
            sim.Sound += OnSound;
            App.I.SetBackground(Art.Hex("#232A4A"), Art.Hex("#0D1024"));

            root = UI.Node(App.I.Safe, "CarParty").Fill(0, 0, 1, 1, 24, 24, 24, 24);
            for (int i = 0; i < players; i++) BuildZone(players, i);

            var exit = UI.Btn(root, Art.Ui("Blue", "button_round_depth_gradient"), null, 0, Color.white, PartyKit.ExitTap);
            exit.GetComponent<RectTransform>().At(.5f, .5f, .5f, .5f, -90, 0, 140, 140);
            var x = UI.Img(exit.transform, Art.Ui("Extra", "icon_cross"), Color.white);
            x.rectTransform.Fill(0, 0, 1, 1, 38, 44, 38, 30);
            var ag = UI.Btn(root, Art.Ui("Yellow", "button_rectangle_depth_gradient"), "Rövanş", 50, UI.Ink, () => App.I.Restart());
            again = ag.GetComponent<RectTransform>().At(.5f, .5f, .5f, .5f, 110, 0, 280, 120);
            again.gameObject.SetActive(false);
            Render();
        }

        public void Stop()
        {
            if (root) Destroy(root.gameObject);
            Destroy(gameObject);
        }

        void BuildZone(int n, int i)
        {
            PartyGame.ZoneAnchors(n, i, out float x0, out float y0, out float x1, out float y1, out bool flip);
            var col = PartyGame.PlayerColors[i];
            var host = UI.Node(root, "zone" + i).Fill(x0, y0, x1, y1, 10, 10, 10, 10);
            var z = new Zone();
            z.face = UI.Img(host, Art.RoundRect("zone", 160, 160, 56, Color.white, Color.white, Color.white, 0, 100), Art.Hex("#151A33"), "face");
            z.face.rectTransform.Fill(0, 0, 1, 1);
            z.face.raycastTarget = true;
            var border = UI.Img(host, Art.RoundRect("zoneborder", 160, 160, 56, new Color(1, 1, 1, 0), new Color(1, 1, 1, 0), Color.white, 9, 100), col, "border");
            border.rectTransform.Fill(0, 0, 1, 1);

            z.inner = UI.Node(host, "inner").Fill(0, 0, 1, 1, 26, 26, 26, 26);
            if (flip) z.inner.localRotation = Quaternion.Euler(0, 0, 180);
            int idx = i;
            var inner = z.inner;
            host.gameObject.AddComponent<Tapper>().onTap = e =>
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(inner, e.position, e.pressEventCamera, out var lp);
                sim.Tap(idx, lp.x < 0 ? -1 : 1);
            };

            // yol: koyu asfalt, kenar çizgileri, oyuna göre şerit çizgileri, bitiş ya da duvar
            z.road = UI.Img(z.inner, Art.RoundRect("road", 128, 128, 28, Art.Hex("#3A3F55"), Art.Hex("#2C3044"), Art.Hex("#E9EDF7"), 5), Color.white, "road").rectTransform;
            z.road.Fill(.28f, .08f, .72f, .92f);
            if (sim.kind == CarGameKind.Dodge)
            {
                z.road.Fill(.12f, .04f, .88f, .9f);
                z.dashes = new RectTransform[12];
                for (int k = 0; k < z.dashes.Length; k++)
                {
                    var d = UI.Img(z.road, Art.Pixel(), new Color(1, 1, 1, .55f), "dash");
                    z.dashes[k] = d.rectTransform;
                }
            }
            else if (sim.kind == CarGameKind.Drag)
            {
                var finish = UI.Img(z.road, Checker(), Color.white, "finish");
                finish.rectTransform.Fill(0, 1, 1, 1, 6, -40, 6, -4);
                z.dashes = new RectTransform[6];
                for (int k = 0; k < z.dashes.Length; k++)
                    z.dashes[k] = UI.Img(z.road, Art.Pixel(), new Color(1, 1, 1, .4f), "dash").rectTransform;
                // devir göstergesi: sağda dikey çubuk, yeşil bölge
                var g = UI.Img(z.inner, Art.RoundRect("gauge", 64, 128, 24, Art.Hex("#0C0F22"), Art.Hex("#0C0F22"), Color.white, 4), Color.white, "gauge").rectTransform;
                g.Fill(.78f, .2f, .92f, .8f);
                var green = UI.Img(g, Art.Pixel(), new Color(.2f, .85f, .45f, .55f), "green").rectTransform;
                green.Fill(0, CarSim.GreenLo, 1, CarSim.GreenHi, 6, 0, 6, 0);
                z.green = green;
                var red = UI.Img(g, Art.Pixel(), new Color(1f, .3f, .3f, .5f), "red").rectTransform;
                red.Fill(0, CarSim.GreenHi, 1, 1, 6, 0, 6, 6);
                z.gaugeFill = UI.Img(g, Art.Pixel(), Color.white, "needle").rectTransform;
                z.gear = UI.Txt(z.inner, "", 34, Color.white);
                z.gear.rectTransform.Fill(.72f, .08f, 1, .2f);
            }
            else
            {
                var wall = UI.Img(z.road, Art.Tile("bricks_grey"), Color.white, "wall");
                wall.type = Image.Type.Tiled;
                wall.rectTransform.Fill(0, 1, 1, 1, 0, -46, 0, 0);
                var line = UI.Img(z.road, Art.Pixel(), UI.Sun, "target");
                line.rectTransform.Fill(0, 1, 1, 1, 0, -60, 0, 48);
            }

            z.car = UI.Node(z.road, "car");
            z.carImg = UI.Img(z.car, CarSprite(col), Color.white, "body");
            z.carImg.rectTransform.Fill(0, 0, 1, 1);

            var name = UI.Txt(z.inner, new[] { "KIRMIZI", "MAVİ", "SARI", "YEŞİL" }[i], 36, col, TextAnchor.UpperLeft);
            name.rectTransform.Fill(0, 1, .5f, 1, 0, -60, 0, 0);
            z.score = UI.Stroke(UI.Txt(z.inner, "", n == 4 ? 48 : 60, UI.Sun, TextAnchor.UpperRight), new Color(0, 0, 0, .5f), 3);
            z.score.rectTransform.Fill(.5f, 1, 1, 1, 0, -60, 0, 0);
            z.big = UI.Stroke(UI.Txt(z.inner, "", n == 4 ? 80 : 110, Color.white), new Color(0, 0, 0, .5f), 4);
            z.big.rectTransform.Fill(0, .42f, 1, .68f);
            z.big.resizeTextForBestFit = true;
            z.big.resizeTextMinSize = 30;
            z.big.resizeTextMaxSize = n == 4 ? 80 : 110;
            z.tagText = UI.Stroke(UI.Txt(z.inner, "", 50, UI.Sun), new Color(0, 0, 0, .6f), 3);
            z.tagText.rectTransform.Fill(0, .24f, 1, .38f);
            zones.Add(z);
        }

        static readonly Dictionary<Color, Sprite> carCache = new Dictionary<Color, Sprite>();

        /// Kuşbakışı araba: gövde, cam, tavan, farlar, dört teker; oyuncunun renginde.
        public static Sprite CarSprite(Color c)
        {
            if (carCache.TryGetValue(c, out var s)) return s;
            const int W = 64, H = 112;
            var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[W * H];
            Color dark = Color.Lerp(c, Color.black, .35f), light = Color.Lerp(c, Color.white, .35f);
            bool InRound(int x, int y, int x0, int y0, int x1, int y1, int r)
            {
                if (x < x0 || x > x1 || y < y0 || y > y1) return false;
                int cx = Mathf.Clamp(x, x0 + r, x1 - r), cy = Mathf.Clamp(y, y0 + r, y1 - r);
                return (x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r;
            }
            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                Color o = Color.clear;
                bool wheel = (x < 12 || x > W - 13) && ((y > 14 && y < 34) || (y > 76 && y < 96));
                if (wheel && InRound(x, y, 2, 12, W - 3, 98, 4)) o = Art.Hex("#15171F");
                if (InRound(x, y, 8, 4, W - 9, H - 5, 16)) o = dark;
                if (InRound(x, y, 10, 6, W - 11, H - 8, 14)) o = Color.Lerp(c, light, Mathf.InverseLerp(0, W, x) * 0.5f);
                if (InRound(x, y, 16, 62, W - 17, 80, 6)) o = Art.Hex("#1C2440");          // ön cam
                if (InRound(x, y, 17, 30, W - 18, 40, 5)) o = Art.Hex("#1C2440");          // arka cam
                if (InRound(x, y, 18, 42, W - 19, 60, 6)) o = Color.Lerp(c, Color.white, .15f); // tavan
                if ((x > 14 && x < 22 || x > W - 23 && x < W - 15) && y > H - 14 && y < H - 8) o = Art.Hex("#FFF4B0"); // farlar
                if ((x > 14 && x < 22 || x > W - 23 && x < W - 15) && y > 7 && y < 11) o = Art.Hex("#FF4040");         // stoplar
                if (x > W / 2 - 3 && x < W / 2 + 3 && y > 82 && y < H - 12 && o.a > 0) o = Color.Lerp(o, Color.white, .5f); // şerit
                px[y * W + x] = o;
            }
            t.SetPixels32(px);
            t.Apply(false, false);   // okunabilir kalsın: polis arabası bundan türetilir
            s = Sprite.Create(t, new Rect(0, 0, W, H), new Vector2(.5f, .5f), 100);
            carCache[c] = s;
            return s;
        }

        static Sprite checker;
        public static Sprite Checker()
        {
            if (checker != null) return checker;
            const int W = 64, H = 16;
            var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) px[y * W + x] = ((x / 8 + y / 8) % 2 == 0) ? new Color32(255, 255, 255, 255) : new Color32(20, 20, 30, 255);
            t.SetPixels32(px);
            t.Apply(false, true);
            return checker = Sprite.Create(t, new Rect(0, 0, W, H), new Vector2(.5f, .5f), 100);
        }

        void OnSound(string s)
        {
            switch (s)
            {
                case "go": Sfx.Play("jump-high", 0.6f); break;
                case "good": Sfx.Play("coin", 0.7f, 1.2f); break;
                case "bad": Sfx.Play("hurt", 0.5f, 1.3f); break;
                case "crash": Sfx.Play("bump", 0.8f, 0.8f); Haptics.Buzz(); break;
                case "shift": Sfx.Play("select", 0.6f, 1.4f); break;
                case "brake": Sfx.Play("throw", 0.5f, 0.7f); break;
                case "tick": Sfx.Play("select", 0.6f, 0.9f); break;
                case "win": Sfx.Play("magic", 0.9f); break;
            }
        }

        void Update()
        {
            if (sim == null) return;
            sim.Step(Mathf.Min(Time.deltaTime, 0.05f));
            Render();
        }

        void Render()
        {
            for (int i = 0; i < zones.Count; i++)
            {
                var z = zones[i];
                var c = sim.cars[i];
                var rr = z.road.rect;
                float carW = Mathf.Min(rr.width * (sim.kind == CarGameKind.Dodge ? 0.26f : 0.62f), 150), carH = carW * 1.75f;

                if (sim.kind == CarGameKind.Dodge)
                {
                    float laneW = rr.width / CarSim.Lanes;
                    float cx = -rr.width / 2 + laneW * (c.lane + .5f);
                    var p = z.car.anchoredPosition;
                    float tx = cx;
                    z.car.anchorMin = z.car.anchorMax = new Vector2(.5f, 0);
                    z.car.sizeDelta = new Vector2(carW, carH);
                    z.car.anchoredPosition = new Vector2(Mathf.Lerp(p.x, tx, Time.deltaTime * 18f), rr.height * CarSim.CarY);
                    z.car.localRotation = Quaternion.Euler(0, 0, (p.x - tx) * 0.08f);
                    // akan şerit çizgileri
                    float off = (sim.t * sim.roadSpeed * rr.height) % (rr.height / 6f);
                    for (int k = 0; k < z.dashes.Length; k++)
                    {
                        int lane = k % 2, row = k / 2;
                        var d = z.dashes[k];
                        d.anchorMin = d.anchorMax = new Vector2(0, 0);
                        d.sizeDelta = new Vector2(8, rr.height / 14f);
                        d.anchoredPosition = new Vector2(laneW * (lane + 1), rr.height - (row * rr.height / 6f + (sim.phase == CPhase.Play ? off : 0)));
                    }
                    int used = 0;
                    foreach (var o in sim.obstacles)
                    {
                        if (used >= z.obs.Count)
                        {
                            var im = UI.Img(z.road, Art.Tile("block_strong_danger"), Color.white, "obs");
                            im.preserveAspect = true;
                            im.rectTransform.anchorMin = im.rectTransform.anchorMax = new Vector2(0, 0);
                            z.obs.Add(im);
                        }
                        var ob = z.obs[used++];
                        ob.enabled = true;
                        ob.rectTransform.sizeDelta = Vector2.one * laneW * 0.7f;
                        ob.rectTransform.anchoredPosition = new Vector2(laneW * (o.lane + .5f), rr.height * o.y);
                    }
                    for (int k = used; k < z.obs.Count; k++) z.obs[k].enabled = false;
                    z.car.SetAsLastSibling();
                }
                else
                {
                    float travel = rr.height - carH - (sim.kind == CarGameKind.Park ? 60 : 46);
                    z.car.anchorMin = z.car.anchorMax = new Vector2(.5f, 0);
                    z.car.sizeDelta = new Vector2(carW, carH);
                    float shake = c.crashed ? Mathf.Sin(sim.t * 60) * 6 * c.flash : 0;
                    z.car.anchoredPosition = new Vector2(shake, carH / 2 + 8 + c.pos * travel);
                    z.car.localRotation = Quaternion.identity;
                    if (sim.kind == CarGameKind.Drag)
                    {
                        z.gaugeFill.Fill(0, Mathf.Clamp01(c.rpm) - 0.015f, 1, Mathf.Clamp01(c.rpm) + 0.015f);
                        z.green.anchorMin = new Vector2(0, CarSim.GreenLoAt(c.gear));
                        z.gear.text = c.done ? "" : c.gear + ". vites";
                        float off = (c.pos * 40f) % 1f;
                        for (int k = 0; k < z.dashes.Length; k++)
                        {
                            var d = z.dashes[k];
                            d.anchorMin = d.anchorMax = new Vector2(.5f, 0);
                            d.sizeDelta = new Vector2(6, rr.height / 16f);
                            d.anchoredPosition = new Vector2(0, ((k + 1 - off) / (z.dashes.Length + 1)) * rr.height);
                        }
                        z.car.SetAsLastSibling();
                    }
                }
                z.carImg.color = c.out_ ? new Color(1, 1, 1, .45f) : Color.Lerp(Color.white, new Color(1, .5f, .5f), c.flash);

                string big = sim.phase switch
                {
                    CPhase.Intro => CarSim.Names[(int)sim.kind],
                    CPhase.Count => sim.count.ToString(),
                    CPhase.RoundEnd => sim.roundWinner == i ? "Tur senin!" : sim.roundWinner < 0 ? "Kimse alamadı" : "",
                    CPhase.End => sim.winner == i ? "KAZANDIN!" : "Kaybettin",
                    _ => c.out_ ? "Elendin" : sim.kind == CarGameKind.Park && !c.braking ? "BAS!" : "",
                };
                z.big.text = big;
                z.big.color = sim.phase == CPhase.End && sim.winner == i ? UI.Sun : Color.white;
                if (sim.phase == CPhase.Intro) z.tagText.text = CarSim.Short[(int)sim.kind];
                else
                {
                    if (c.tag != z.lastTag) { z.lastTag = c.tag; z.tagT = 1.2f; }
                    z.tagT -= Time.deltaTime;
                    z.tagText.text = z.tagT > 0 || sim.kind == CarGameKind.Park ? c.tag : "";
                }
                z.score.text = sim.scores[i] + " / " + sim.goal;
                Color face = sim.phase == CPhase.End && sim.winner == i ? Color.Lerp(PartyGame.PlayerColors[i], Color.black, .35f) : Art.Hex("#151A33");
                z.face.color = Color.Lerp(z.face.color, face, Time.deltaTime * 10f);
            }

            if (sim.phase == CPhase.End && !celebrated)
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
