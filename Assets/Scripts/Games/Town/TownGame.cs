using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RO.Town
{
    /// Kasabam ekranı: üstte altın ve birikim, ortada tepeli manzarada 8 arsa, altta seçili binanın kartı.
    /// Kurallar VillageSim'de; kayıt PlayerPrefs "village" (bulut kaydına da gider).
    public class TownGame : MonoBehaviour, IMiniGame
    {
        static readonly string[] Games = { "pin", "run", "shoot", "sort", "bee" };
        public const string Key = "village";

        VillageSim sim;
        RectTransform root, scene, sheet;
        Text coinText, infoText, collectText, chestText, mileText;
        RectTransform storeFill;
        Button collectBtn, chestBtn, mileBtn;
        readonly Image[] plots = new Image[VillageSim.Buildings.Length];
        readonly Image[] badges = new Image[VillageSim.Buildings.Length];
        readonly Text[] badgeText = new Text[VillageSim.Buildings.Length];
        RectTransform blades;
        readonly List<(RectTransform rt, float speed, float phase)> walkers = new List<(RectTransform, float, float)>();
        int selected;
        float t, refreshT;

        static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        public static VillageSim Load()
        {
            int stars = 0;
            foreach (var g in Games) stars += Save.TotalStars(g, SaveSnapshot.MaxLevels);
            return new VillageSim(Save.Coins, stars, PlayerPrefs.GetString(Key, ""), Now);
        }

        // (x, y) arsa merkezi manzara içinde; arka sıra küçük, ön sıra büyük
        static readonly Vector2[] Spots =
        {
            new Vector2(.14f, .52f), new Vector2(.38f, .55f), new Vector2(.62f, .55f), new Vector2(.86f, .52f),
            new Vector2(.14f, .16f), new Vector2(.38f, .12f), new Vector2(.62f, .12f), new Vector2(.86f, .16f),
        };

        public void Begin(int level)
        {
            sim = Load();
            App.I.SetBackground(Art.Hex("#7CC8FF"), Art.Hex("#DDF3FF"));
            root = UI.Node(App.I.Safe, "Village").Fill(0, 0, 1, 1);
            BuildTop();
            BuildScene();
            sheet = UI.Node(root, "Sheet").Fill(0, 0, 1, 0, 24, 24, 24, -560);
            if (PlayerPrefs.GetInt("townWelcome", 0) == 0)
            {
                // ilk ziyarette hiç altını olmayan oyuncu da hemen bir şey kurabilsin
                PlayerPrefs.SetInt("townWelcome", 1);
                sim.coins += 60;
                Toast.Show("Kasabana hoş geldin! İlk binan için 60 altın hediye.");
            }
            selected = 0;
            Persist();
            RefreshAll();
        }

        public void Stop()
        {
            if (root) Destroy(root.gameObject);
            Destroy(gameObject);
        }

        // ------------------------------------------------------------ üst kısım

        void BuildTop()
        {
            var top = UI.Node(root, "Top").Fill(0, 1, 1, 1, 24, -150, 24, 20);
            var back = UI.Btn(top, Art.Ui("Blue", "button_square_depth_gradient"), null, 0, Color.white, App.I.ShowMenu);
            back.GetComponent<RectTransform>().At(0, .5f, 0, .5f, 0, 0, 124, 124);
            var arrow = UI.Img(back.transform, Art.Ui("Yellow", "arrow_basic_w"), Color.white);
            arrow.rectTransform.Fill(0, 0, 1, 1, 32, 38, 32, 24);
            var title = UI.Stroke(UI.Drop(UI.Txt(top, "KASABAM", 72, Color.white), Art.Hex("#0B1D63"), 8), Art.Hex("#0B1D63"), 4);
            title.rectTransform.Fill(0, 0, 1, 1, 150, 0, 300, 0);
            var pill = UI.Img(top, Art.RoundRect("pill", 128, 96, 48, Art.Hex("#10267A"), Art.Hex("#0B1D63"), Art.Hex("#081650"), 4), Color.white, "coins");
            pill.rectTransform.At(1, .5f, 1, .5f, 0, 0, 280, 100);
            var coin = UI.Img(pill.transform, Art.Tile("hud_coin"), Color.white);
            coin.rectTransform.At(0, .5f, 0, .5f, 10, 0, 80, 80);
            coinText = UI.Txt(pill.transform, "", 50, Color.white, TextAnchor.MiddleRight);
            coinText.rectTransform.Fill(0, 0, 1, 1, 90, 4, 28, 0);

            // üretim kartı: seviye, saatlik altın, depo çubuğu ve Topla
            var info = UI.Panel(root, "info", Art.Hex("#3F82FF"), Art.Hex("#2552D8"), Art.Hex("#0B1D63"), 12);
            ((RectTransform)info.transform.parent).Fill(0, 1, 1, 1, 24, -390, 24, 175);
            infoText = UI.Txt(info.transform, "", 38, Color.white, TextAnchor.UpperLeft);
            infoText.rectTransform.Fill(0, 0, 1, 1, 30, 0, 330, 24);
            var barBg = UI.Img(info.transform, Art.RoundRect("barbg", 64, 32, 16, Art.Hex("#06123F"), Art.Hex("#06123F"), Color.clear, 0), Color.white, "bar");
            barBg.rectTransform.Fill(0, 0, 1, 0, 30, 30, 330, -70);
            var fh = UI.Node(barBg.transform, "fill").Fill(0, 0, 1, 1, 5, 5, 5, 5);
            storeFill = UI.Img(fh, Art.RoundRect("barfill", 64, 32, 12, Art.Hex("#FFE27A"), Art.Hex("#F0A800"), Color.clear, 0), Color.white, "f").rectTransform;
            collectBtn = UI.Btn(info.transform, Art.Ui("Green", "button_rectangle_depth_gradient"), "", 44, UI.Ink, Collect);
            collectBtn.GetComponent<RectTransform>().At(1, .5f, 1, .5f, -24, 4, 290, 140);
            collectText = collectBtn.GetComponentInChildren<Text>();

            var row = UI.Node(root, "Rewards").Fill(0, 1, 1, 1, 24, -500, 24, 406);
            var hl = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 20; hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = hl.childForceExpandHeight = true;
            chestBtn = UI.Btn(row, Art.Ui("Yellow", "button_rectangle_depth_gradient"), "", 38, UI.Ink, OpenChest);
            chestText = chestBtn.GetComponentInChildren<Text>();
            mileBtn = UI.Btn(row, Art.Ui("Blue", "button_rectangle_depth_gradient"), "", 38, Color.white, ClaimMilestone);
            mileText = mileBtn.GetComponentInChildren<Text>();
            var skin = UI.Btn(row, Art.Ui("Green", "button_rectangle_depth_gradient"), "Kostüm", 38, UI.Ink, ShowSkins);
            var le = skin.gameObject.AddComponent<LayoutElement>(); le.flexibleWidth = 0; le.preferredWidth = 220;
        }

        // ------------------------------------------------------------ manzara ve arsalar

        void BuildScene()
        {
            var frame = UI.Img(root, Art.RoundRect("sceneframe", 128, 128, 40, Color.white, Color.white, Art.Hex("#0B1D63"), 6), Color.white, "frame");
            frame.rectTransform.Fill(0, 0, 1, 1, 24, 600, 24, 520);
            var mask = UI.Node(frame.transform, "mask").Fill(0, 0, 1, 1, 6, 6, 6, 6);
            mask.gameObject.AddComponent<RectMask2D>();
            var sky = UI.Img(mask, Art.Gradient("villagesky", Art.Hex("#8ED0FF"), Art.Hex("#DDF3FF")), Color.white, "sky");
            sky.type = Image.Type.Simple;
            sky.rectTransform.Fill(0, 0, 1, 1);
            // bulutlar: üst üste binen beyaz daireler, yavaşça süzülür
            for (int c = 0; c < 3; c++)
            {
                var cloud = UI.Node(mask, "cloud").At(.18f + c * .32f, .88f - (c % 2) * .07f, .5f, .5f, 0, 0, 260, 110);
                float[][] puffs = { new[] { -70f, -10, 90 }, new[] { 0f, 15, 120 }, new[] { 75f, -8, 95 }, new[] { 20f, -25, 110 } };
                foreach (var pf in puffs)
                {
                    var d = UI.Img(cloud, Art.Dot(), new Color(1, 1, 1, .92f), "puff");
                    d.raycastTarget = false;
                    d.rectTransform.At(.5f, .5f, .5f, .5f, pf[0], pf[1], pf[2], pf[2]);
                }
                var fl = cloud.gameObject.AddComponent<Floaty>();
                fl.amp = 8; fl.speed = .3f + c * .1f; fl.phase = c * 2;
            }
            var hills = UI.Img(mask, Art.Bg("background_color_hills"), Color.white, "hills");
            hills.type = Image.Type.Simple;
            hills.preserveAspect = false;
            hills.rectTransform.Fill(0, .25f, 1, 1);
            var grass = UI.Img(mask, Art.Gradient("villagegrass", Art.Hex("#7ED36A"), Art.Hex("#4FB04A")), Color.white, "grass");
            grass.type = Image.Type.Simple;
            grass.rectTransform.Fill(0, 0, 1, .42f);
            var path = UI.Img(mask, Art.Gradient("villagepath", Art.Hex("#E9D2A0"), Art.Hex("#D9BC82")), Color.white, "path");
            path.type = Image.Type.Simple;
            path.rectTransform.Fill(0, .42f, 1, .47f);
            scene = mask;

            for (int i = 0; i < plots.Length; i++)
            {
                int id = i;
                var p = Spots[i];
                bool back = i < 4;
                float size = back ? 300 : 340;
                var btn = UI.Btn(mask, VillageArt.Building(i, 0), null, 0, Color.white, () => Select(id), false);
                var rt = btn.GetComponent<RectTransform>();
                rt.anchorMin = rt.anchorMax = p;
                rt.pivot = new Vector2(.5f, 0);
                rt.sizeDelta = new Vector2(size, size);
                rt.anchoredPosition = Vector2.zero;
                plots[i] = btn.GetComponent<Image>();
                plots[i].preserveAspect = true;
                if (i == 4)
                {
                    blades = UI.Img(btn.transform, VillageArt.MillBlades(), Color.white, "blades").rectTransform;
                    blades.anchorMin = blades.anchorMax = new Vector2(.5f, .74f);
                    blades.sizeDelta = Vector2.one * size * 0.85f;
                    blades.GetComponent<Image>().raycastTarget = false;
                }
                badges[i] = UI.Img(btn.transform, Art.RoundRect("lvlbadge", 64, 48, 24, Art.Hex("#10267A"), Art.Hex("#0B1D63"), Color.white, 3), Color.white, "badge");
                badges[i].rectTransform.At(.5f, 0, .5f, .5f, 0, -6, 130, 46);
                badgeText[i] = UI.Txt(badges[i].transform, "", 28, Color.white);
                badgeText[i].rectTransform.Fill(0, 0, 1, 1, 0, 2, 0, 0);
            }
            // sakinler: kasabada dolaşan karakterler (her sakin evi seviyesi bir sakin)
            string[] chars = { "character_green_front", "character_pink_front", "character_purple_front", "character_yellow_front", "character_beige_front" };
            for (int r = 0; r < 5; r++)
            {
                var c = UI.Img(mask, Art.Char(chars[r]), Color.white, "walker");
                c.preserveAspect = true;
                c.raycastTarget = false;
                var crt = c.rectTransform;
                crt.anchorMin = crt.anchorMax = new Vector2(.5f, .43f);
                crt.pivot = new Vector2(.5f, 0);
                crt.sizeDelta = new Vector2(70, 70);
                walkers.Add((crt, 0.05f + r * 0.012f, r * 1.7f));
            }
        }

        // ------------------------------------------------------------ eylemler

        void Select(int id)
        {
            selected = id;
            Sfx.Play("select", 0.5f, 1.2f);
            plots[id].GetComponent<RectTransform>().localScale = Vector3.one * 1.08f;
            RefreshSheet();
        }

        void Collect()
        {
            int got = sim.Collect(Now);
            if (got > 0) Quests.Report(QuestSim.Kind.Collect);
            if (got <= 0) { Toast.Show(sim.PerHour <= 0 ? "Önce altın üreten bir bina kur." : "Altınlar birikiyor, biraz sonra gel."); return; }
            Sfx.Play("coin");
            Toast.Show("+" + got + " altın toplandı!");
            Confetti.Burst(App.I.Canvas.transform, 50);
            Persist();
            RefreshAll();
        }

        void OpenChest()
        {
            int got = sim.OpenChest(Monetize.Today);
            if (got <= 0) { Toast.Show("Hediye sandığı yarın yeniden dolacak."); return; }
            Persist();
            RewardShow.Play("Kasabanın hediye sandığı", got, false, RefreshAll);
            RefreshAll();
        }

        void ClaimMilestone()
        {
            int lvl = sim.NextMilestone;
            int got = sim.ClaimMilestone();
            if (got <= 0) { Toast.Show(lvl > 0 ? "Kasaba seviyesi " + lvl + " olunca ödül açılır." : "Bütün ödülleri aldın!"); return; }
            Persist();
            RewardShow.Play("Kasaba seviyesi " + lvl + " ödülü", got, true, RefreshAll);
            RefreshAll();
        }

        void Upgrade()
        {
            bool first = !sim.Built(selected);
            if (!sim.Upgrade(selected, Now)) { Toast.Show(sim.WhyNot(selected)); Sfx.Play("bump", 0.5f); return; }
            Sfx.Play(first ? "magic" : "jump-high", 0.8f);
            Toast.Show(VillageSim.Buildings[selected].name + (first ? " kuruldu!" : " seviye " + sim.levels[selected] + "!"));
            var rt = plots[selected].GetComponent<RectTransform>();
            rt.localScale = Vector3.one * 1.25f;
            Confetti.Burst(App.I.Canvas.transform, 40);
            Persist();
            RefreshAll();
        }

        /// Kahraman kostümleri: kasaba seviyesiyle açılır; seçilen kostümü Pim Çek, Arı Kalkanı ve Silahşör'ün kahramanı giyer.
        void ShowSkins()
        {
            var m = Modal.Build(App.I.Canvas.transform, "Skins", "KOSTÜMLER", 1200);
            m.Text("Kasaban büyüdükçe kahramanın için yeni kostümler açılır.", 36, 110, Color.white);
            var grid = UI.Node(m.rows, "grid");
            UI.Size(grid, 2 * 300 + 20);
            var gl = grid.gameObject.AddComponent<GridLayoutGroup>();
            gl.cellSize = new Vector2(250, 300); gl.spacing = new Vector2(20, 20); gl.childAlignment = TextAnchor.UpperCenter;
            gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount; gl.constraintCount = 3;
            for (int i = 0; i < VillageSim.Skins.Length; i++)
            {
                int ii = i;
                bool open = sim.SkinOpen(i), sel = TownPerks.Skin == VillageSim.Skins[i];
                var b = UI.Btn(grid, Art.RoundRect(sel ? "skinsel" : "skincell", 128, 128, 36, Art.Hex(sel ? "#5560C8" : "#2B3FA8"), Art.Hex(sel ? "#3A43A8" : "#1B2A7A"), sel ? UI.Sun : Art.Hex("#0B1D63"), sel ? 7 : 5), null, 0, Color.white, () =>
                {
                    if (!sim.SkinOpen(ii)) { Toast.Show("Kasaba seviyesi " + VillageSim.SkinLevels[ii] + " olunca açılır."); return; }
                    TownPerks.Skin = VillageSim.Skins[ii];
                    Sfx.Play("magic");
                    m.Close();
                    Toast.Show(VillageSim.SkinNames[ii] + " kostüm giyildi!");
                }, false);
                var im = UI.Img(b.transform, Art.Char("character_" + VillageSim.Skins[i] + "_front"), open ? Color.white : new Color(0, 0, 0, .7f), "c");
                im.rectTransform.Fill(0, 0, 1, 1, 40, 70, 40, 40);
                var t = UI.Txt(b.transform, open ? VillageSim.SkinNames[i] : "Seviye " + VillageSim.SkinLevels[i], 30, open ? Color.white : new Color(1, 1, 1, .6f), TextAnchor.LowerCenter);
                t.rectTransform.Fill(0, 0, 1, 1, 0, 16, 0, 0);
            }
            m.Fit();
        }

        void Persist()
        {
            Save.Coins = sim.coins;
            PlayerPrefs.SetString(Key, sim.Serialize());
            PlayerPrefs.Save();
        }

        // ------------------------------------------------------------ görünüm

        void RefreshAll()
        {
            for (int i = 0; i < plots.Length; i++)
            {
                plots[i].sprite = VillageArt.Building(i, sim.levels[i]);
                plots[i].color = sim.Unlocked(i) || sim.Built(i) ? Color.white : new Color(1, 1, 1, .5f);
                badgeText[i].text = sim.Built(i) ? VillageSim.Buildings[i].name + " " + sim.levels[i] : sim.Unlocked(i) ? VillageSim.Buildings[i].name : VillageSim.Buildings[i].stars + " yıldızla";
                badges[i].rectTransform.sizeDelta = new Vector2(Mathf.Max(130, badgeText[i].preferredWidth + 30), 46);
            }
            if (blades) blades.gameObject.SetActive(sim.Built(4));
            for (int r = 0; r < walkers.Count; r++) walkers[r].rt.gameObject.SetActive(r < sim.Residents);
            RefreshTop();
            RefreshSheet();
        }

        void RefreshTop()
        {
            long now = Now;
            coinText.text = sim.coins.ToString();
            infoText.text = "Kasaba seviyesi " + sim.TownLevel + "\nSaatte " + Mathf.RoundToInt(sim.PerHour) + " altın · depo " + sim.StorageHours.ToString("0") + " saat";
            storeFill.Fill(0, 0, sim.Fill(now), 1);
            int p = sim.Pending(now);
            collectText.text = p > 0 ? "Topla +" + p : "Topla";
            collectBtn.GetComponent<Image>().sprite = Art.Ui(p > 0 ? "Green" : "Grey", "button_rectangle_depth_gradient");
            bool chest = sim.ChestReady(Monetize.Today);
            chestText.text = chest ? "Sandık +" + sim.ChestReward : "Sandık yarın";
            chestBtn.GetComponent<Image>().sprite = Art.Ui(chest ? "Yellow" : "Grey", "button_rectangle_depth_gradient");
            int m = sim.NextMilestone;
            mileText.text = m < 0 ? "Hepsi alındı" : sim.MilestoneReady ? "Sv " + m + " ödülü!" : "Sv " + m + " (" + sim.TownLevel + "/" + m + ")";
            mileBtn.GetComponent<Image>().sprite = Art.Ui(sim.MilestoneReady ? "Green" : "Blue", "button_rectangle_depth_gradient");
            var bc = collectBtn.GetComponent<Breathe>();
            if (p > 0 && bc == null) collectBtn.gameObject.AddComponent<Breathe>();
            else if (p <= 0 && bc != null) Destroy(bc);
        }

        void RefreshSheet()
        {
            UI.Clear(sheet);
            var b = VillageSim.Buildings[selected];
            int lv = sim.levels[selected];
            var card = UI.Panel(sheet, "card", Art.Hex("#FFFFFF"), Art.Hex("#E9EEFA"), Art.Hex("#0B1D63"), 14);
            ((RectTransform)card.transform.parent).Fill(0, 0, 1, 1);
            var icon = UI.Img(card.transform, VillageArt.Building(selected, Mathf.Max(1, lv)), Color.white, "icon");
            icon.preserveAspect = true;
            icon.rectTransform.At(0, 1, 0, 1, 20, -20, 230, 230);
            var name = UI.Txt(card.transform, b.name, 60, UI.Ink, TextAnchor.UpperLeft);
            name.rectTransform.Fill(0, 1, 1, 1, 270, -100, 30, 30);
            var lvl = UI.Txt(card.transform, lv == 0 ? "Kurulmadı" : "Seviye " + lv + " / " + VillageSim.MaxLevel, 36, Art.Hex("#2552D8"), TextAnchor.UpperLeft);
            lvl.rectTransform.Fill(0, 1, 1, 1, 270, -150, 30, 104);
            string perk = VillageSim.Perk(selected, Mathf.Max(1, lv));
            var desc = UI.Txt(card.transform, b.desc + (perk.Length > 0 ? "\nOyun gücü: " + (lv == 0 ? "kurunca " : "") + perk : "") + "\n" + NextLine(selected), 32, Art.Hex("#4A4F66"), TextAnchor.UpperLeft, false);
            desc.rectTransform.Fill(0, 1, 1, 1, 270, -290, 30, 156);

            string why = sim.WhyNot(selected);
            int cost = sim.Cost(selected);
            string label = cost < 0 ? "En yüksek seviye" : (lv == 0 ? "Kur · " : "Geliştir · ") + cost + " altın";
            var go = UI.Btn(card.transform, Art.Ui(why == null ? "Yellow" : "Grey", "button_rectangle_depth_gradient"), label, 46, UI.Ink, Upgrade);
            go.GetComponent<RectTransform>().Fill(0, 0, 1, 0, 30, 30, 30, -170);
            if (why == null) go.gameObject.AddComponent<Breathe>();
            if (why != null && cost >= 0)
            {
                var w = UI.Txt(card.transform, why, 32, UI.Red, TextAnchor.MiddleCenter);
                w.rectTransform.Fill(0, 0, 1, 0, 30, 180, 30, -230);
            }
        }

        string NextLine(int id)
        {
            var b = VillageSim.Buildings[id];
            if (sim.levels[id] >= VillageSim.MaxLevel) return "Tamamen geliştirildi!";
            switch (b.effect)
            {
                case Effect.Coins: return "Sonraki seviye: saatte +" + Mathf.RoundToInt(b.rate * sim.Multiplier) + " altın";
                case Effect.Residents: return "Sonraki seviye: +1 sakin, üretim +%5";
                case Effect.Market: return "Sonraki seviye: bütün üretim +%10";
                default: return "Sonraki seviye: depo +" + VillageSim.StoragePerLevel.ToString("0") + " saat";
            }
        }

        void Update()
        {
            if (sim == null) return;
            t += Time.deltaTime;
            refreshT -= Time.deltaTime;
            if (refreshT <= 0) { refreshT = 1f; RefreshTop(); }
            if (blades) blades.localRotation = Quaternion.Euler(0, 0, -t * 60f);
            for (int i = 0; i < plots.Length; i++)
            {
                var rt = plots[i].rectTransform;
                rt.localScale = Vector3.Lerp(rt.localScale, Vector3.one * (i == selected ? 1.06f : 1f), Time.deltaTime * 8f);
            }
            // sakinler yol boyunca gidip gelir
            float w = scene.rect.width;
            for (int r = 0; r < walkers.Count; r++)
            {
                var (rt, speed, ph) = walkers[r];
                if (!rt.gameObject.activeSelf) continue;
                float u = Mathf.PingPong(t * speed + ph * 0.2f, 1f);
                float dir = Mathf.Cos((t * speed + ph * 0.2f) * Mathf.PI) >= 0 ? 1 : -1;
                rt.anchoredPosition = new Vector2((u - .5f) * w * 0.9f, Mathf.Abs(Mathf.Sin(t * 8 + ph)) * 6);
                rt.localScale = new Vector3(dir, 1, 1);
            }
        }
    }
}
