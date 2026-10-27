using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RO.Cars
{
    /// Araba Dünyası: vitrin + Yarışlar / Garaj sekmeleri ve kuşbakışı yarış ekranı.
    /// Kurallar GarageSim (kalıcı) ve RaceSim (tek yarış) içinde. Kayıt PlayerPrefs "garage".
    public class CarWorldGame : MonoBehaviour, IMiniGame
    {
        public const string Key = "garage";
        static readonly string[] DistrictGround = { "#5E6B7D", "#E3B36B", "#6FA35C" };
        static readonly string[] DistrictSide = { "#8C97A8", "#F2CF8C", "#8CC66E" };

        GarageSim g;
        RectTransform root, page, tabRace, tabGarage;
        Text coinText;
        bool garageTab;

        public static GarageSim Load() => new GarageSim(Save.Coins, PlayerPrefs.GetString(Key, ""));

        public void Begin(int level)
        {
            g = Load();
            ShowHub();
        }

        public void Stop()
        {
            if (root) Destroy(root.gameObject);
            Destroy(gameObject);
        }

        void Persist()
        {
            Save.Coins = g.coins;
            PlayerPrefs.SetString(Key, g.Serialize());
            PlayerPrefs.Save();
        }

        Color CarColor(int c) => Art.Hex(GarageSim.Paints[g.paint[c]]);

        // ============================================================ hub

        void ShowHub()
        {
            CancelInvoke(nameof(ShowResult));   // önceki yarışın gecikmeli sonucu yeni ekrana düşmesin
            race = null;
            if (root) Destroy(root.gameObject);
            App.I.SetBackground(Art.Hex("#2B2F5E"), Art.Hex("#0E1030"));
            root = UI.Node(App.I.Safe, "CarWorld").Fill(0, 0, 1, 1);

            var top = UI.Node(root, "Top").Fill(0, 1, 1, 1, 24, -150, 24, 20);
            var back = UI.Btn(top, Art.Ui("Blue", "button_square_depth_gradient"), null, 0, Color.white, App.I.ShowMenu);
            back.GetComponent<RectTransform>().At(0, .5f, 0, .5f, 0, 0, 124, 124);
            var ar = UI.Img(back.transform, Art.Ui("Yellow", "arrow_basic_w"), Color.white);
            ar.rectTransform.Fill(0, 0, 1, 1, 32, 38, 32, 24);
            var title = UI.Stroke(UI.Drop(UI.Txt(top, "ARABA DÜNYASI", 64, Color.white), Art.Hex("#0B0E2E"), 8), Art.Hex("#0B0E2E"), 4);
            title.rectTransform.Fill(0, 0, 1, 1, 150, 0, 300, 0);
            var pill = UI.Img(top, Art.RoundRect("pill", 128, 96, 48, Art.Hex("#10267A"), Art.Hex("#0B1D63"), Art.Hex("#081650"), 4), Color.white, "coins");
            pill.rectTransform.At(1, .5f, 1, .5f, 0, 0, 280, 100);
            var coin = UI.Img(pill.transform, Art.Tile("hud_coin"), Color.white);
            coin.rectTransform.At(0, .5f, 0, .5f, 10, 0, 80, 80);
            coinText = UI.Txt(pill.transform, "", 50, Color.white, TextAnchor.MiddleRight);
            coinText.rectTransform.Fill(0, 0, 1, 1, 90, 4, 28, 0);

            BuildShowcase();

            var tabs = UI.Node(root, "Tabs").Fill(0, 1, 1, 1, 24, -720, 24, 600);
            var hl = tabs.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 20; hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = hl.childForceExpandHeight = true;
            tabRace = UI.Btn(tabs, Art.Ui("Yellow", "button_rectangle_depth_gradient"), "Yarışlar", 46, UI.Ink, () => { garageTab = false; RefreshPage(); }).GetComponent<RectTransform>();
            tabGarage = UI.Btn(tabs, Art.Ui("Grey", "button_rectangle_depth_gradient"), "Garaj", 46, UI.Ink, () => { garageTab = true; RefreshPage(); }).GetComponent<RectTransform>();

            var scroll = UI.Node(root, "Scroll").Fill(0, 0, 1, 1, 24, 24, 24, 740);
            var sr = scroll.gameObject.AddComponent<ScrollRect>();
            sr.horizontal = false; sr.scrollSensitivity = 40;
            var vp = UI.Node(scroll, "Viewport").Fill(0, 0, 1, 1);
            vp.gameObject.AddComponent<RectMask2D>();
            vp.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0);
            page = UI.Node(vp, "Content");
            page.anchorMin = new Vector2(0, 1); page.anchorMax = new Vector2(1, 1); page.pivot = new Vector2(.5f, 1);
            page.anchoredPosition = Vector2.zero; page.sizeDelta = Vector2.zero;
            var vl = page.gameObject.AddComponent<VerticalLayoutGroup>();
            vl.spacing = 22; vl.padding = new RectOffset(0, 0, 10, 60);
            vl.childControlWidth = vl.childControlHeight = true; vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;
            page.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            sr.viewport = vp; sr.content = page;
            RefreshPage();
        }

        Image showcaseCar;
        Text showcaseName;
        RectTransform[] statFills = new RectTransform[4];

        void BuildShowcase()
        {
            var card = UI.Panel(root, "showcase", Art.Hex("#3A3F7A"), Art.Hex("#20245A"), Art.Hex("#0B0E2E"), 14);
            ((RectTransform)card.transform.parent).Fill(0, 1, 1, 1, 24, -580, 24, 170);
            var glow = UI.Img(card.transform, Art.Dot(), new Color(1, .85f, .4f, .25f), "glow");
            glow.rectTransform.At(0, .5f, .5f, .5f, 200, 0, 380, 380);
            showcaseCar = UI.Img(card.transform, null, Color.white, "car");
            showcaseCar.preserveAspect = true;
            showcaseCar.rectTransform.At(0, .5f, .5f, .5f, 200, 0, 190, 330);
            showcaseCar.rectTransform.localRotation = Quaternion.Euler(0, 0, -20);
            showcaseName = UI.Stroke(UI.Txt(card.transform, "", 56, Color.white, TextAnchor.UpperLeft), new Color(0, 0, 0, .4f), 3);
            showcaseName.rectTransform.Fill(0, 1, 1, 1, 410, -100, 30, 30);
            string[] labels = { "Hız", "Hızlanma", "Yol tutuş", "Nitro" };
            for (int i = 0; i < 4; i++)
            {
                var l = UI.Txt(card.transform, labels[i], 30, UI.Soft, TextAnchor.MiddleLeft);
                l.rectTransform.Fill(0, 1, 1, 1, 410, -160 - i * 62, 30, 112 + i * 62);
                var bg = UI.Img(card.transform, Art.RoundRect("barbg", 64, 32, 16, Art.Hex("#06123F"), Art.Hex("#06123F"), Color.clear, 0), Color.white, "bar");
                bg.rectTransform.Fill(0, 1, 1, 1, 590, -150 - i * 62, 40, 124 + i * 62);
                var fh = UI.Node(bg.transform, "fh").Fill(0, 0, 1, 1, 4, 4, 4, 4);
                statFills[i] = UI.Img(fh, Art.RoundRect("barfill", 64, 32, 12, Art.Hex("#FFE27A"), Art.Hex("#F0A800"), Color.clear, 0), Color.white, "f").rectTransform;
            }
        }

        void RefreshShowcase()
        {
            coinText.text = g.coins.ToString();
            showcaseCar.sprite = Party.CarGame.CarSprite(CarColor(g.car));
            showcaseName.text = GarageSim.Cars[g.car].name;
            float[] v = { g.Speed, g.Accel, g.Grip / 1.1f, g.NitroPower / 0.55f };
            for (int i = 0; i < 4; i++) statFills[i].Fill(0, 0, Mathf.Clamp01(v[i]), 1);
        }

        void RefreshPage()
        {
            RefreshShowcase();
            tabRace.GetComponent<Image>().sprite = Art.Ui(garageTab ? "Grey" : "Yellow", "button_rectangle_depth_gradient");
            tabGarage.GetComponent<Image>().sprite = Art.Ui(garageTab ? "Yellow" : "Grey", "button_rectangle_depth_gradient");
            UI.Clear(page);
            if (garageTab) GaragePage(); else RacesPage();
        }

        void RacesPage()
        {
            for (int d = 0; d < GarageSim.Districts.Length; d++)
            {
                bool open = g.DistrictOpen(d);
                var head = UI.Drop(UI.Txt(page, GarageSim.Districts[d].ToUpper(new System.Globalization.CultureInfo("tr-TR")) + (open ? "" : "  ·  " + GarageSim.DistrictStars[d] + " yıldızla açılır"), 42, open ? UI.Sun : new Color(1, 1, 1, .45f), TextAnchor.LowerLeft), Art.Hex("#0B0E2E"), 4);
                UI.Size(head, 70);
                foreach (var e in GarageSim.Events)
                {
                    if (e.district != d) continue;
                    bool can = g.EventOpen(e.id);
                    var row = UI.Btn(page, Art.RoundRect("evrow", 160, 120, 40, Art.Hex(can ? "#3A3F7A" : "#2A2D52"), Art.Hex(can ? "#262A63" : "#1E2042"), Art.Hex("#0B0E2E"), 5), null, 0, Color.white, () => { if (can) StartRace(e); }, false);
                    UI.Size(row, 150);
                    var mode = UI.Img(row.transform, Art.RoundRect("modepill", 96, 48, 24, Art.Hex(ModeColor(e.mode)), Art.Hex(ModeColor(e.mode)), Color.clear, 0), Color.white, "mode");
                    mode.rectTransform.At(0, 1, 0, 1, 24, -18, 230, 48);
                    var mt = UI.Txt(mode.transform, GarageSim.ModeNames[(int)e.mode], 28, Color.white);
                    mt.rectTransform.Fill(0, 0, 1, 1, 0, 2, 0, 0);
                    var nm = UI.Txt(row.transform, e.name, 44, can ? Color.white : new Color(1, 1, 1, .4f), TextAnchor.LowerLeft);
                    if (GarageSim.IsBoss(e.id))
                    {
                        var bt = UI.Img(row.transform, Art.RoundRect("bosstag", 64, 40, 20, UI.Red, Art.Hex("#C8302A"), Color.white, 3), Color.white, "boss");
                        bt.rectTransform.At(0, 1, 0, 1, 270, -20, 120, 44);
                        var btt = UI.Txt(bt.transform, "BOSS", 28, Color.white);
                        btt.rectTransform.Fill(0, 0, 1, 1, 0, 2, 0, 0);
                    }
                    nm.rectTransform.Fill(0, 0, 1, 1, 28, 18, 300, 70);
                    for (int k = 0; k < 3; k++)
                    {
                        var si = UI.Img(row.transform, Art.Ui("Yellow", k < g.stars[e.id] ? "star" : "star_outline"), k < g.stars[e.id] ? Color.white : new Color(1, 1, 1, .3f), "s");
                        si.rectTransform.At(1, .5f, 1, .5f, -230 + k * 48, 26, 46, 46);
                    }
                    string lockText = !g.DistrictOpen(e.district) ? GarageSim.DistrictStars[e.district] + " yıldız gerekli" : "Öncekini bitir";
                    var rw = UI.Txt(row.transform, can ? "+" + e.reward + " altın" : lockText, 30, can ? UI.Sun : new Color(1, 1, 1, .45f), TextAnchor.MiddleRight);
                    rw.rectTransform.At(1, .5f, 1, .5f, -30, -30, 260, 44);
                }
            }
        }

        static string ModeColor(Mode m) => m switch
        {
            Mode.Sprint => "#2F7BFF",
            Mode.Drag => "#E0572E",
            Mode.Chase => "#C62F55",
            Mode.Coins => "#D59A12",
            _ => "#2EA87A",
        };

        void GaragePage()
        {
            // arabalar
            var h = UI.Drop(UI.Txt(page, "ARABALAR", 42, UI.Sun, TextAnchor.LowerLeft), Art.Hex("#0B0E2E"), 4);
            UI.Size(h, 64);
            var grid = UI.Node(page, "Cars");
            UI.Size(grid, 2 * 300 + 20);
            var gl = grid.gameObject.AddComponent<GridLayoutGroup>();
            gl.cellSize = new Vector2(320, 300); gl.spacing = new Vector2(16, 20); gl.childAlignment = TextAnchor.UpperCenter;
            gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount; gl.constraintCount = 3;
            for (int c = 0; c < GarageSim.Cars.Length; c++)
            {
                int cc = c;
                var def = GarageSim.Cars[c];
                bool own = g.Owns(c), sel = g.car == c;
                var b = UI.Btn(grid, Art.RoundRect(sel ? "carsel" : "carcell", 128, 128, 36, Art.Hex(sel ? "#5560C8" : "#3A3F7A"), Art.Hex(sel ? "#3A43A8" : "#262A63"), sel ? UI.Sun : Art.Hex("#0B0E2E"), sel ? 7 : 5), null, 0, Color.white, () =>
                {
                    string err = g.BuyCar(cc);
                    if (err != null) { Toast.Show(err); Sfx.Play("bump", .5f); return; }
                    Sfx.Play(own ? "select" : "magic"); if (!own) { Toast.Show(def.name + " senin!"); Confetti.Burst(App.I.Canvas.transform, 60); }
                    Persist(); RefreshPage();
                }, false);
                var im = UI.Img(b.transform, Party.CarGame.CarSprite(CarColor(c)), own ? Color.white : new Color(1, 1, 1, .55f), "car");
                if (!own)
                {
                    var lk = UI.Img(b.transform, Art.Tile("lock_yellow"), Color.white, "lock");
                    lk.rectTransform.At(.5f, .5f, .5f, .5f, 0, 10, 64, 64);
                }
                im.preserveAspect = true;
                im.rectTransform.Fill(0, 0, 1, 1, 90, 80, 90, 50);
                im.rectTransform.localRotation = Quaternion.Euler(0, 0, -90);
                var n = UI.Txt(b.transform, def.name, 36, Color.white, TextAnchor.UpperCenter);
                n.rectTransform.Fill(0, 1, 1, 1, 0, -60, 0, 14);
                var p = UI.Txt(b.transform, own ? (sel ? "Seçili" : "Seç") : def.price + " altın", 32, own ? UI.Soft : UI.Sun, TextAnchor.LowerCenter);
                p.rectTransform.Fill(0, 0, 1, 0, 0, 16, 0, -60);
            }

            // geliştirmeler (seçili araba için)
            var h2 = UI.Drop(UI.Txt(page, "GELİŞTİRME · " + GarageSim.Cars[g.car].name, 42, UI.Sun, TextAnchor.LowerLeft), Art.Hex("#0B0E2E"), 4);
            UI.Size(h2, 70);
            for (int pt = 0; pt < 3; pt++)
            {
                int pp = pt;
                var row = UI.Img(page, Art.RoundRect("evrow", 160, 120, 40, Art.Hex("#3A3F7A"), Art.Hex("#262A63"), Art.Hex("#0B0E2E"), 5), Color.white, "part");
                UI.Size(row, 150);
                var nm = UI.Txt(row.transform, GarageSim.PartNames[pt], 44, Color.white, TextAnchor.UpperLeft);
                nm.rectTransform.Fill(0, 0, 1, 1, 30, 70, 330, 20);
                var ds = UI.Txt(row.transform, GarageSim.PartDesc[pt], 28, UI.Soft, TextAnchor.LowerLeft, false);
                ds.rectTransform.Fill(0, 0, 1, 1, 30, 20, 330, 80);
                for (int k = 0; k < GarageSim.MaxPart; k++)
                {
                    var pip = UI.Img(row.transform, Art.Dot(), k < g.parts[g.car, pt] ? UI.Sun : new Color(1, 1, 1, .2f), "pip");
                    pip.rectTransform.At(1, .5f, 1, .5f, -310 - (GarageSim.MaxPart - 1 - k) * 34, 30, 26, 26);
                }
                int cost = g.PartCost(pt);
                var up = UI.Btn(row.transform, Art.Ui(cost < 0 ? "Grey" : g.coins >= cost ? "Green" : "Grey", "button_rectangle_depth_gradient"), cost < 0 ? "Tam" : cost + " altın", 34, UI.Ink, () =>
                {
                    string err = g.Upgrade(pp);
                    if (err != null) { Toast.Show(err); Sfx.Play("bump", .5f); return; }
                    Sfx.Play("jump-high", .7f); Persist(); RefreshPage();
                });
                up.GetComponent<RectTransform>().At(1, .5f, 1, .5f, -24, -14, 250, 100);
            }

            // boyalar
            var h3 = UI.Drop(UI.Txt(page, "BOYA · her renk " + GarageSim.PaintPrice + " altın", 42, UI.Sun, TextAnchor.LowerLeft), Art.Hex("#0B0E2E"), 4);
            UI.Size(h3, 70);
            var sw = UI.Node(page, "Paints");
            UI.Size(sw, 2 * 120 + 16);
            var sg = sw.gameObject.AddComponent<GridLayoutGroup>();
            sg.cellSize = new Vector2(150, 120); sg.spacing = new Vector2(30, 16); sg.childAlignment = TextAnchor.UpperCenter;
            sg.constraint = GridLayoutGroup.Constraint.FixedColumnCount; sg.constraintCount = 5;
            for (int k = 0; k < GarageSim.Paints.Length; k++)
            {
                int kk = k;
                bool sel = g.paint[g.car] == k, own = g.PaintOwned(k);
                var b = UI.Btn(sw, Art.RoundRect("swatch", 96, 96, 40, Color.white, Color.white, sel ? UI.Sun : Art.Hex("#0B0E2E"), sel ? 8 : 5), own ? null : "+", 54, new Color(0, 0, 0, .5f), () =>
                {
                    string err = g.Paint(kk);
                    if (err != null) { Toast.Show(err); Sfx.Play("bump", .5f); return; }
                    Sfx.Play("select"); Persist(); RefreshPage();
                }, false);
                b.GetComponent<Image>().color = Art.Hex(GarageSim.Paints[k]);
            }
        }

        // ============================================================ yarış

        RaceSim race;
        RectTransform road, playerCar, gauge, gaugeNeedle, wall;
        readonly List<RectTransform> dashes = new List<RectTransform>();
        readonly List<Image> pool = new List<Image>();
        readonly List<Image> rivalImgs = new List<Image>();
        readonly List<(Image img, int side, float phase)> deco = new List<(Image, int, float)>();
        readonly List<RectTransform> speedLines = new List<RectTransform>();
        static readonly string[][] DistrictDeco =
        {
            new[] { "bush", "fence", "sign", "bush", "grass" },
            new[] { "cactus", "rock", "cactus", "sign", "rock" },
            new[] { "mushroom_red", "bush", "rock", "mushroom_brown", "grass_purple" },
        };
        Image policeA, policeB;
        Text hudTop, hudTag, countText, actionLabel;
        RectTransform progressFill, resultRoot;
        bool resultShown;
        EventDef current;

        class Side : MonoBehaviour, IPointerDownHandler
        {
            public System.Action<PointerEventData> down;
            public void OnPointerDown(PointerEventData e) => down?.Invoke(e);
        }

        void StartRace(EventDef e)
        {
            current = e;
            CancelInvoke(nameof(ShowResult));
            if (root) Destroy(root.gameObject);
            dashes.Clear(); pool.Clear(); rivalImgs.Clear(); deco.Clear(); speedLines.Clear(); resultShown = false;
            race = new RaceSim(e, g, Random.Range(1, int.MaxValue));
            race.Sound += OnSound;
            Monetize.I.LevelStarted();
            App.I.SetBackground(Art.Hex(DistrictSide[e.district]), Art.Hex(DistrictSide[e.district]));
            root = UI.Node(App.I.Safe, "Race").Fill(0, 0, 1, 1);

            // dokunma alanı: ekranın sol yarısı sola, sağ yarısı sağa (eylem düğmesi ayrı)
            var touch = UI.Img(root, Art.Pixel(), new Color(0, 0, 0, 0), "touch");
            touch.rectTransform.Fill(0, 0, 1, 1);
            touch.raycastTarget = true;
            touch.gameObject.AddComponent<Side>().down = ev =>
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(root, ev.position, ev.pressEventCamera, out var lp);
                if (race.mode == Mode.Drag || race.mode == Mode.Park) race.Action();
                else race.Steer(lp.x < 0 ? -1 : 1);
            };

            // yol
            var side = UI.Img(root, Art.Pixel(), Art.Hex(DistrictSide[e.district]), "side");
            side.rectTransform.Fill(0, 0, 1, 1);
            side.raycastTarget = false;
            var names = DistrictDeco[e.district];
            for (int k = 0; k < 16; k++)
            {
                var im = UI.Img(root, Art.Tile(names[k % names.Length]), Color.white, "deco");
                im.raycastTarget = false;
                deco.Add((im, k % 2 == 0 ? -1 : 1, k * 0.137f));
            }
            var edge = UI.Img(root, Art.RoundRect("roadedge", 64, 64, 8, Color.white, Color.white, Color.clear, 0), new Color(1, 1, 1, .9f), "edge");
            edge.rectTransform.Fill(.13f, -.05f, .87f, 1.05f);
            edge.raycastTarget = false;
            road = UI.Img(root, Art.Pixel(), Art.Hex(DistrictGround[e.district]), "road").rectTransform;
            road.Fill(.145f, -.05f, .855f, 1.05f);
            road.GetComponent<Image>().raycastTarget = false;
            for (int k = 0; k < 16; k++)
            {
                var d = UI.Img(road, Art.Pixel(), new Color(1, 1, 1, .55f), "dash");
                d.raycastTarget = false;
                dashes.Add(d.rectTransform);
            }
            if (e.mode == Mode.Drag || e.mode == Mode.Sprint)
            {
                var fin = UI.Img(road, Party.CarGame.Checker(), Color.white, "finish");
                fin.raycastTarget = false;
                fin.type = Image.Type.Tiled;
                fin.rectTransform.anchorMin = new Vector2(0, 0); fin.rectTransform.anchorMax = new Vector2(1, 0);
                fin.rectTransform.sizeDelta = new Vector2(0, 50);
                fin.name = "finish";
            }
            if (e.mode == Mode.Park)
            {
                wall = UI.Img(road, Art.Tile("bricks_grey"), Color.white, "wall").rectTransform;
                wall.GetComponent<Image>().type = Image.Type.Tiled;
                wall.Fill(0, 1, 1, 1, 0, -90, 0, 0);
                var line = UI.Img(road, Art.Pixel(), UI.Sun, "target");
                line.rectTransform.Fill(0, 1, 1, 1, 0, -106, 0, 90);
            }

            for (int i = 0; i < race.rivals.Count; i++)
            {
                var r = UI.Img(road, Party.CarGame.CarSprite(Art.Hex(new[] { "#FF7A2F", "#7A8CFF", "#2EE6D6" }[i % 3])), Color.white, "rival");
                r.preserveAspect = true; r.raycastTarget = false;
                rivalImgs.Add(r);
            }
            if (e.mode == Mode.Chase)
            {
                policeA = UI.Img(road, PoliceSprite(), Color.white, "police"); policeA.preserveAspect = true; policeA.raycastTarget = false;
                policeB = UI.Img(road, PoliceSprite(), Color.white, "police"); policeB.preserveAspect = true; policeB.raycastTarget = false;
            }
            for (int k = 0; k < 10; k++)
            {
                var sl = UI.Img(road, Art.Pixel(), new Color(1, 1, 1, .5f), "speed");
                sl.raycastTarget = false;
                speedLines.Add(sl.rectTransform);
            }
            var pc = UI.Img(road, Party.CarGame.CarSprite(CarColor(g.car)), Color.white, "player");
            pc.preserveAspect = true; pc.raycastTarget = false;
            playerCar = pc.rectTransform;

            // üst bilgi
            var band = UI.Img(root, Art.Gradient("hudband", new Color(0.04f, 0.09f, 0.32f, 0.85f), new Color(0.04f, 0.09f, 0.32f, 0f)), Color.white, "band");
            band.type = Image.Type.Simple; band.raycastTarget = false;
            band.rectTransform.Fill(0, 1, 1, 1, 0, -300, 0, 0);
            var back = UI.Btn(root, Art.Ui("Blue", "button_square_depth_gradient"), null, 0, Color.white, ShowHub);
            back.GetComponent<RectTransform>().At(0, 1, 0, 1, 24, -24, 120, 120);
            var ar = UI.Img(back.transform, Art.Ui("Yellow", "arrow_basic_w"), Color.white);
            ar.rectTransform.Fill(0, 0, 1, 1, 30, 36, 30, 24);
            var nm = UI.Drop(UI.Txt(root, e.name + " · " + GarageSim.ModeNames[(int)e.mode], 44, Color.white), Art.Hex("#0B1D63"), 4);
            nm.rectTransform.Fill(0, 1, 1, 1, 160, -90, 160, 24);
            hudTop = UI.Txt(root, "", 40, UI.Sun);
            hudTop.rectTransform.Fill(0, 1, 1, 1, 160, -150, 160, 90);
            var pb = UI.Img(root, Art.RoundRect("barbg", 64, 32, 16, Art.Hex("#06123F"), Art.Hex("#06123F"), Color.clear, 0), Color.white, "prog");
            pb.rectTransform.Fill(0, 1, 1, 1, 180, -196, 180, 166);
            var pfh = UI.Node(pb.transform, "fh").Fill(0, 0, 1, 1, 4, 4, 4, 4);
            progressFill = UI.Img(pfh, Art.RoundRect("barfill", 64, 32, 12, Art.Hex("#FFE27A"), Art.Hex("#F0A800"), Color.clear, 0), Color.white, "f").rectTransform;
            hudTag = UI.Stroke(UI.Txt(root, "", 72, Color.white), new Color(0, 0, 0, .5f), 4);
            hudTag.rectTransform.Fill(0, .55f, 1, .66f);
            countText = UI.Stroke(UI.Txt(root, "", 220, Color.white), new Color(0, 0, 0, .5f), 6);
            countText.rectTransform.Fill(0, .4f, 1, .62f);
            var ruleCard = UI.Img(root, Art.RoundRect("rulecard", 128, 96, 40, Art.Hex("#14246E"), Art.Hex("#0B1A55"), Color.white, 5), new Color(1, 1, 1, .95f), "rule");
            ruleCard.rectTransform.Fill(0, .26f, 1, .4f, 60, 0, 60, 0);
            var rule = UI.Txt(ruleCard.transform, GarageSim.ModeRules[(int)e.mode], 38, Color.white, TextAnchor.MiddleCenter, false);
            rule.rectTransform.Fill(0, 0, 1, 1, 34, 14, 34, 14);
            ruleCard.gameObject.AddComponent<Overlay>().life = 3.6f;

            // eylem düğmesi: nitro / vites / fren
            if (e.mode != Mode.Coins)
            {
                string label = e.mode == Mode.Drag ? "VİTES" : e.mode == Mode.Park ? "FREN" : "NİTRO";
                var act = UI.Btn(root, Art.Ui(e.mode == Mode.Park ? "Red" : e.mode == Mode.Drag ? "Yellow" : "Blue", "button_round_depth_gradient"), label, 44, e.mode == Mode.Drag ? UI.Ink : Color.white, race.Action);
                bool center = e.mode == Mode.Drag || e.mode == Mode.Park;
                act.GetComponent<RectTransform>().At(center ? .5f : 1, 0, center ? .5f : 1, 0, center ? 0 : -40, 60, 230, 230);
                actionLabel = act.GetComponentInChildren<Text>();
            }
            if (e.mode == Mode.Drag)
            {
                gauge = UI.Img(root, Art.RoundRect("gauge", 64, 128, 24, Art.Hex("#0C0F22"), Art.Hex("#0C0F22"), Color.white, 5), Color.white, "gauge").rectTransform;
                gauge.Fill(.88f, .3f, .97f, .75f);
                var green = UI.Img(gauge, Art.Pixel(), new Color(.2f, .85f, .45f, .6f), "green").rectTransform;
                green.Fill(0, .7f, 1, .92f, 8, 0, 8, 0);
                var red = UI.Img(gauge, Art.Pixel(), new Color(1f, .3f, .3f, .55f), "red").rectTransform;
                red.Fill(0, .92f, 1, 1, 8, 0, 8, 8);
                gaugeNeedle = UI.Img(gauge, Art.Pixel(), Color.white, "needle").rectTransform;
            }
        }

        static Sprite police;
        static Sprite PoliceSprite()
        {
            if (police != null) return police;
            var baseSpr = Party.CarGame.CarSprite(Art.Hex("#1E2A55"));
            var src = baseSpr.texture;
            var t = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            var px = src.GetPixels32();
            int W = src.width, H = src.height;
            // tavana kırmızı-mavi tepe lambası ve beyaz kapılar
            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                int i = y * W + x;
                if (px[i].a == 0) continue;
                if (y > 48 && y < 56 && x > 18 && x < W - 18) px[i] = x < W / 2 ? new Color32(255, 60, 60, 255) : new Color32(60, 140, 255, 255);
                else if (y > 30 && y < 82 && (x < 16 || x > W - 17) && px[i].r < 120) px[i] = new Color32(240, 244, 255, 255);
            }
            t.SetPixels32(px);
            t.Apply(false, true);
            return police = Sprite.Create(t, new Rect(0, 0, W, H), new Vector2(.5f, .5f), 100);
        }

        void OnSound(string s)
        {
            switch (s)
            {
                case "tick": Sfx.Play("select", .6f, .9f); break;
                case "go": Sfx.Play("jump-high", .7f); break;
                case "shift": Sfx.Play("select", .6f, 1.4f); break;
                case "bad": Sfx.Play("hurt", .5f, 1.3f); break;
                case "crash": Sfx.Play("bump", .8f, .8f); Haptics.Buzz(); App.I.Shake(.4f); break;
                case "pickup": Sfx.Play("gem", .7f); break;
                case "coin": Sfx.Play("coin", .4f, 1.3f); break;
                case "nitro": Sfx.Play("throw", .8f, .6f); break;
                case "brake": Sfx.Play("throw", .5f, .7f); break;
                case "win": Sfx.Play("magic"); break;
                case "lose": Sfx.Play("hurt"); break;
            }
        }

        void Update()
        {
            if (race == null) return;
            race.Step(Mathf.Min(Time.deltaTime, .05f));
            RenderRace();
            if (race.state == RState.Done && !resultShown) { resultShown = true; Invoke(nameof(ShowResult), .8f); }
        }

        const float View = 60f;   // ekranda görünen yol boyu (metre)

        void RenderRace()
        {
            var rr = road.rect;
            float laneW = rr.width / RaceSim.Lanes;
            float carW = laneW * .78f, carH = carW * 1.75f;
            float playerY = rr.height * .2f;
            float Y(float dz) => playerY + dz / View * rr.height;
            float LX(float lane) => laneW * (lane + .5f) - rr.width / 2;

            // şerit çizgileri akar
            float off = (race.z % 8f) / 8f;
            for (int k = 0; k < dashes.Count; k++)
            {
                var d = dashes[k];
                int ln = k % 2, row = k / 2;
                d.anchorMin = d.anchorMax = new Vector2(0, 0);
                d.sizeDelta = new Vector2(10, rr.height / 18f);
                d.anchoredPosition = new Vector2(laneW * (ln + 1), ((row - off) / 8f) * rr.height * 1.1f);
                d.gameObject.SetActive(race.mode != Mode.Park && race.mode != Mode.Drag || ln == 0);
            }

            if (race.mode == Mode.Park)
            {
                float travel = rr.height * .95f - 106 - carH;
                playerCar.anchorMin = playerCar.anchorMax = new Vector2(.5f, 0);
                playerCar.sizeDelta = new Vector2(carW * 1.3f, carH * 1.3f);
                playerCar.anchoredPosition = new Vector2(race.crashed ? Mathf.Sin(race.t * 60) * 6 * race.flash : 0, rr.height * .05f + carH * .65f + race.parkPos * travel);
            }
            else if (race.mode == Mode.Drag)
            {
                playerCar.anchorMin = playerCar.anchorMax = new Vector2(.5f, 0);
                playerCar.sizeDelta = new Vector2(carW, carH);
                playerCar.anchoredPosition = new Vector2(-laneW * .5f, playerY);
                var r = race.rivals[0];
                var ri = rivalImgs[0].rectTransform;
                ri.anchorMin = ri.anchorMax = new Vector2(.5f, 0);
                ri.sizeDelta = new Vector2(carW, carH);
                ri.anchoredPosition = new Vector2(laneW * .5f, Y(r.z - race.z));
                gaugeNeedle.Fill(0, Mathf.Clamp01(race.rpm) - .015f, 1, Mathf.Clamp01(race.rpm) + .015f);
                actionLabel.text = race.gear < 5 ? "VİTES " + race.gear : "TAM GAZ";
            }
            else
            {
                playerCar.anchorMin = playerCar.anchorMax = new Vector2(.5f, 0);
                playerCar.sizeDelta = new Vector2(carW, carH);
                playerCar.anchoredPosition = new Vector2(LX(race.laneX), playerY);
                playerCar.localRotation = Quaternion.Euler(0, 0, (race.laneX - race.lane) * 18f);
                int used = 0;
                foreach (var th in race.things)
                {
                    float dz = th.z - race.z;
                    if (dz < -12 || dz > View) continue;
                    if (used >= pool.Count) { var im = UI.Img(road, null, Color.white, "thing"); im.preserveAspect = true; im.raycastTarget = false; pool.Add(im); }
                    var p = pool[used++];
                    p.enabled = true;
                    p.sprite = th.kind == 0 ? Party.CarGame.CarSprite(Art.Hex(TrafficColor(th.lane + (int)th.z))) : th.kind == 1 ? Art.Tile("gem_blue") : th.kind == 2 ? Art.Tile("coin_gold") : Art.Tile("block_strong_danger");
                    var rt = p.rectTransform;
                    rt.anchorMin = rt.anchorMax = new Vector2(.5f, 0);
                    rt.sizeDelta = th.kind == 0 ? new Vector2(carW, carH) : Vector2.one * laneW * (th.kind == 3 ? .6f : .45f);
                    rt.anchoredPosition = new Vector2(LX(th.lane), Y(dz));
                    p.color = th.hit && th.kind == 0 ? new Color(1, .7f, .7f, .7f) : Color.white;
                }
                for (int k = used; k < pool.Count; k++) pool[k].enabled = false;
                for (int i = 0; i < race.rivals.Count; i++)
                {
                    var r = race.rivals[i];
                    var ri = rivalImgs[i].rectTransform;
                    ri.anchorMin = ri.anchorMax = new Vector2(.5f, 0);
                    ri.sizeDelta = new Vector2(carW, carH);
                    ri.anchoredPosition = new Vector2(LX(r.lane), Y(r.z - race.z));
                }
                if (race.mode == Mode.Chase)
                {
                    float gapY = Y(-Mathf.Min(race.policeGap, 40) * .35f - 6);
                    foreach (var (pimg, ln) in new[] { (policeA, 0), (policeB, 2) })
                    {
                        var rt = pimg.rectTransform;
                        rt.anchorMin = rt.anchorMax = new Vector2(.5f, 0);
                        rt.sizeDelta = new Vector2(carW, carH);
                        rt.anchoredPosition = new Vector2(LX(Mathf.Lerp(ln, race.laneX, .5f)), gapY);
                        pimg.color = Color.Lerp(Color.white, new Color(1, .7f, .7f), Mathf.PingPong(race.t * 4, 1));
                    }
                }
                if (actionLabel != null) actionLabel.text = "NİTRO ×" + Mathf.FloorToInt(race.nitroLeft);
            }
            playerCar.SetAsLastSibling();

            // kenar süsleri yol hızında aşağı akar; park ve drag'de daha yavaş
            var full = root.rect;
            float sideW = full.width * .145f;
            float flow = race.mode == Mode.Park ? race.parkPos * 4f : race.z / 70f;
            foreach (var (img, side, ph) in deco)
            {
                float u = Mathf.Repeat(ph * 8f - flow, 1.1f) - .05f;
                var rt = img.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(side < 0 ? 0 : 1, 0);
                float sz = sideW * (0.75f + (ph * 7 % 1) * 0.35f);
                rt.sizeDelta = new Vector2(sz, sz);
                rt.anchoredPosition = new Vector2(side * -sideW * .5f + side * (ph * 31 % 1 - .5f) * sideW * .3f, (1 - u) * full.height);
            }
            for (int k = 0; k < speedLines.Count; k++)
            {
                var sl = speedLines[k];
                bool on = race.Boosting && race.state == RState.Run;
                sl.gameObject.SetActive(on);
                if (!on) continue;
                float u = Mathf.Repeat(k * .31f - race.t * 3.5f, 1f);
                sl.anchorMin = sl.anchorMax = new Vector2(0, 0);
                sl.sizeDelta = new Vector2(6, rr.height * .12f);
                sl.anchoredPosition = new Vector2(rr.width * ((k * .37f) % 1f), u * rr.height);
            }

            var fin = road.Find("finish") as RectTransform;
            if (fin != null)
            {
                float dz = (race.mode == Mode.Drag || race.mode == Mode.Sprint ? race.length : 0) - race.z;
                fin.anchoredPosition = new Vector2(0, Y(dz) + carH / 2);
                fin.gameObject.SetActive(dz < View);
            }

            hudTop.text = race.mode switch
            {
                Mode.Sprint => race.state == RState.Run ? PlaceNow() + ". sıra · " + Mathf.RoundToInt(race.v * 3.6f) + " km/s" : "",
                Mode.Chase => "Süre " + Mathf.CeilToInt(race.TimeLeft) + " sn · polis " + Mathf.Max(0, Mathf.RoundToInt(race.policeGap)) + " m geride",
                Mode.Coins => "Süre " + Mathf.CeilToInt(race.TimeLeft) + " sn · " + race.coins + " altın",
                Mode.Drag => Mathf.RoundToInt(race.v * 3.6f) + " km/s",
                _ => "Duvara " + Mathf.RoundToInt((1 - race.parkPos) * 100) + " cm",
            };
            progressFill.Fill(0, 0, Mathf.Clamp01(race.Progress), 1);
            hudTag.text = race.tagT > 0 ? race.tag : "";
            countText.text = race.state == RState.Count ? Mathf.CeilToInt(race.count).ToString() : "";
            playerCar.GetComponent<Image>().color = Color.Lerp(race.Boosting ? new Color(.8f, .95f, 1f) : Color.white, new Color(1, .5f, .5f), race.flash);
        }

        int PlaceNow()
        {
            int p = 1;
            foreach (var r in race.rivals) if (r.z > race.z) p++;
            return p;
        }

        static string TrafficColor(int k) => new[] { "#B8C0D0", "#E8D07A", "#9AD08E", "#D09ACB", "#8EC9E0" }[Mathf.Abs(k) % 5];

        void ShowResult()
        {
            int got = g.Finish(current.id, race.stars);
            if (race.stars > 0) Quests.Report(QuestSim.Kind.WinRace);
            if (race.stars > 0 && GarageSim.IsBoss(current.id)) Quests.Report(QuestSim.Kind.BeatBoss);
            Persist();
            resultRoot = UI.Node(App.I.Canvas.transform, "RaceResult").Fill(0, 0, 1, 1);
            var dim = UI.Img(resultRoot, null, new Color(0.02f, 0.06f, 0.2f, 0.75f), "dim");
            dim.rectTransform.Fill(0, 0, 1, 1); dim.raycastTarget = true;
            var panel = UI.Panel(resultRoot, "panel", Art.Hex("#4A8BFF"), Art.Hex("#234DD3"), Art.Hex("#0B1D63"), 22);
            ((RectTransform)panel.transform.parent).At(.5f, .5f, .5f, .5f, 0, 0, 900, 860);
            panel.transform.parent.gameObject.AddComponent<Pop>();
            // kaybedince yıldız gösterme (boş yıldızlar "0 yıldız aldın" gibi okunuyor)
            for (int i = 0; i < (race.stars > 0 ? 3 : 0); i++)
            {
                var s = UI.Img(panel.transform, Art.Ui("Yellow", i < race.stars ? "star" : "star_outline_depth"), Color.white, "star");
                float size = i == 1 ? 220 : 170;
                s.rectTransform.At(.5f, 1, .5f, .5f, (i - 1) * 200, i == 1 ? 20 : -20, size, size);
                s.gameObject.AddComponent<Pop>().delay = .2f + i * .15f;
            }
            bool win = race.stars > 0;
            var t = UI.Stroke(UI.Drop(UI.Txt(panel.transform, win ? "Harika!" : "Olmadı!", 100, win ? UI.Sun : UI.Red), Art.Hex("#0B1D63"), 10), Art.Hex("#0B1D63"), 4);
            t.rectTransform.Fill(0, 1, 1, 1, 30, -320, 30, 180);
            string hint = win ? "" : "\n" + LoseHint();
            var m = UI.Txt(panel.transform, race.result + (got > 0 ? "\n+" + got + " altın" : "") + hint, 40, Color.white, TextAnchor.UpperCenter, false);
            m.rectTransform.Fill(0, 1, 1, 1, 50, -650, 50, 330);
            m.resizeTextForBestFit = true; m.resizeTextMinSize = 28; m.resizeTextMaxSize = 40;
            var row = UI.Node(panel.transform, "b").Fill(0, 0, 1, 0, 60, 70, 60, -170);
            var hl = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 30; hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = hl.childForceExpandHeight = true;
            UI.Btn(row, Art.Ui("Grey", "button_rectangle_depth_gradient"), "Garaj", 48, UI.Ink, () => { Destroy(resultRoot.gameObject); garageTab = true; ShowHub(); });
            UI.Btn(row, Art.Ui("Blue", "button_rectangle_depth_gradient"), "Tekrar", 48, Color.white, () => { Destroy(resultRoot.gameObject); StartRace(current); });
            int next = current.id + 1;
            bool hasNext = win && next < GarageSim.Events.Length && g.EventOpen(next);
            UI.Btn(row, Art.Ui(hasNext ? "Yellow" : "Green", "button_rectangle_depth_gradient"), hasNext ? "Sonraki" : "Yarışlar", 48, UI.Ink, () =>
            {
                Destroy(resultRoot.gameObject);
                if (hasNext) StartRace(GarageSim.Events[next]); else { garageTab = false; ShowHub(); }
            });
            if (win) Confetti.Burst(App.I.Canvas.transform);
        }

        /// Kaybedince somut bir sonraki adım: alınabilecek en ucuz geliştirme ya da yarışa göre ipucu.
        string ModeHint() => current.mode switch
        {
            Mode.Drag => "İpucu: vitesi ibre yeşildeyken at.",
            Mode.Park => "İpucu: araba hızlanır, beklediğinden erken fren yap.",
            Mode.Chase => "İpucu: trafiğe çarpma, nitroyu polis yaklaşınca kullan.",
            Mode.Coins => "İpucu: altınların olduğu şeritte kal, kırmızı kutulardan kaç.",
            _ => "İpucu: mavi nitroları topla ve düzlükte kullan.",
        };

        string LoseHint()
        {
            int best = -1, bestCost = int.MaxValue;
            for (int p = 0; p < 3; p++) { int c = g.PartCost(p); if (c > 0 && c <= g.coins && c < bestCost) { best = p; bestCost = c; } }
            if (best >= 0) return "Garaj: " + GarageSim.PartNames[best] + " +1 = " + bestCost + " altın";
            return ModeHint();
        }

        void OnDestroy() { if (resultRoot) Destroy(resultRoot.gameObject); }
    }
}
