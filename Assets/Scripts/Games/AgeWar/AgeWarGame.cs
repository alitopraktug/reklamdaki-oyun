using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RO.War
{
    /// Çağlar Boyu Savaş ekranı: yandan görünen şerit, iki üs, yürüyüp çarpışan birlikler.
    /// Altta altın, dört asker düğmesi, çağ atlama, özel saldırı ve iki kule yuvası; üstte iki üssün canı. Kurallar AgeWarSim'de.
    public class AgeWarGame : MonoBehaviour, IMiniGame
    {
        // oyuncunun birlikleri türe göre renk (yakın, nişancı, dev, efsane); çağ elindeki silahtan anlaşılır. Düşman o çağın canavarları
        static readonly string[] PlayerColor = { "beige", "green", "purple", "yellow" };
        static readonly string[] MeleeColor = { "#8A6A4A", "#C8D0DC", "#5A6270", "#7CF7FF" };
        // [çağ][tür] = (kare a, kare b)
        static readonly (string a, string b)[][] EnemySprites =
        {
            new[] { ("slime_normal_walk_a", "slime_normal_walk_b"), ("fly_a", "fly_b"), ("snail_walk_a", "snail_walk_b"), ("worm_normal_move_a", "worm_normal_move_b") },
            new[] { ("slime_spike_walk_a", "slime_spike_walk_b"), ("bee_a", "bee_b"), ("frog_idle", "frog_jump"), ("barnacle_attack_a", "barnacle_attack_b") },
            new[] { ("mouse_walk_a", "mouse_walk_b"), ("ladybug_walk_a", "ladybug_walk_b"), ("slime_block_walk_a", "slime_block_walk_b"), ("block_idle", "block_fall") },
            new[] { ("saw_a", "saw_b"), ("fish_purple_up", "fish_purple_down"), ("slime_fire_walk_a", "slime_fire_walk_b"), ("worm_ring_move_a", "worm_ring_move_b") },
        };
        static readonly string[] UnitColor = { "Blue", "Green", "Red", "Yellow" };
        static readonly float[] UnitScale = { 1f, .92f, 1.4f, 1.7f };   // AgeWarSim.Body ile uyumlu
        // kulenin tepesindeki silah, çağa göre
        static readonly string[] TowerTop = { "rock", "bomb", "bomb_active", "gem_blue" };
        static readonly string[] BaseTile = { "terrain_stone_block_center", "bricks_brown", "bricks_grey", "block_blue" };
        static readonly string[] EnemyBaseTile = { "terrain_dirt_block_center", "terrain_sand_block_center", "terrain_purple_block_center", "block_red" };

        // her çağın gökyüzü, zemini ve atmosfer perdesi
        static readonly string[] AgeSky = { "background_color_hills", "background_color_trees", "background_color_desert", "background_color_mushrooms" };
        static readonly string[] AgeGround = { "grass", "dirt", "sand", "purple" };
        static readonly string[] AgeVeil = { "#FFB0601A", "#2040A010", "#40302830", "#3A106040" };
        // mermi rengi ve boyu: taş, ok, kurşun, lazer
        static readonly string[] ShotColor = { "#8A7A6A", "#E8D7A0", "#30343C", "#7CF7FF" };

        /// Bir askerin ekrandaki hâli: gövde, gölge, can çubuğu ve küçük canlandırma sayaçları.
        class View
        {
            public SpriteRenderer body, shadow, bar, barBg, weapon;
            public float lunge, lastX, bob, knock;
        }

        /// Yalnızca görüntü olan uçan nesne: mermi ya da öldürünce yükselen altın.
        class Flyer
        {
            public SpriteRenderer sr;
            public Vector3 from, to;
            public Unit target;
            public float t, dur;
            public bool coin;
        }

        public const int ShortReward = 40, LongReward = 200;   // diğer oyunlar gibi ~40; uzun savaş ~5 kat sürer, 5 kat öder

        AgeWarSim sim;
        int level;
        bool longWar;
        Transform sky, ground;
        RectTransform chooser;
        readonly List<Flyer> flyers = new List<Flyer>();
        readonly float[] baseShake = new float[2];
        float smokeT;
        Transform root, playerBase, enemyBase;
        readonly float[] baseTop = new float[2];   // iki üssün dam yüksekliği (çağa göre değişir)
        Hud hud;
        float k, groundY, t, x0;
        readonly Dictionary<Unit, View> views = new Dictionary<Unit, View>();
        RectTransform panel, myHp, enemyHp, evoFill, specialFill;
        Text goldText, ageText, evoText, specialText, enemyAgeText;
        readonly Button[] unitBtns = new Button[AgeWarSim.Kinds];
        readonly Text[] unitTexts = new Text[AgeWarSim.Kinds];
        readonly Image[] unitIcons = new Image[AgeWarSim.Kinds];
        readonly Button[] towerBtns = new Button[AgeWarSim.TowerSlots];
        readonly Text[] towerTexts = new Text[AgeWarSim.TowerSlots];
        readonly float[] sellArmed = new float[AgeWarSim.TowerSlots];   // satış için ikinci dokunuşu bekleme süresi
        Button evoBtn, specialBtn;
        int shownAge = -1, shownEnemyAge = -1, hintedFocus = -1;
        float hintCd = 8, alarmCd;
        bool gunSaid;
        const float PanelH = 240;
        const float LungeTime = .28f, BaseCx = 3.9f;   // üssün tamamı ekranda
        RectTransform topBar;

        public void Begin(int lvl)
        {
            level = lvl;
            bool boss = lvl % 10 == 9;
            App.I.SetLandscape(true);
            App.I.SetBackground(Art.Hex("#8ED0FF"), Art.Hex("#DDF3FF"));
            hud = App.I.ShowHud("Çağlar Boyu Savaş · " + (lvl + 1), boss ? "BOSS SAVAŞI · üssü yık, çağ atla." : "Asker gönder, tecrübe topla, çağ atla.");
            if (hud.counterBox) hud.counterBox.gameObject.SetActive(false);   // bu oyunda sayaç alt panelde
            root = new GameObject("WarWorld").transform;
            root.SetParent(App.I.World, false);
            // ilk savaş öğretici: seçim sorulmaz, kısa savaş başlar. Sonrakilerde seçim, giriş kartı kapanınca gelir
            StartCoroutine(ChooserAfterIntro(boss));
        }

        System.Collections.IEnumerator ChooserAfterIntro(bool boss)
        {
            yield return null;   // giriş kartı Begin'den sonra açılır: bir kare bekle
            // telefonun yan dönmesi birkaç kare sürer; dünya yatay ölçüyle kurulsun
            for (float w = 0; w < 1.5f && Scr.W <= Scr.H; w += Time.unscaledDeltaTime) yield return null;
            yield return null;
            if (level == 0) { if (sim == null) StartWar(false); yield break; }
            while (App.I.IntroShowing) yield return null;
            if (sim == null) ShowChooser(boss);
        }

        /// Savaş başında: kısa savaş (birkaç dakika) ya da uzun savaş (4 çağın hepsi, 10-15 dakika). Son seçim hatırlanır.
        void ShowChooser(bool boss)
        {
            chooser = UI.Node(App.I.Safe, "WarMode").Fill(0, 0, 1, 1);
            var dim = UI.Img(chooser, null, new Color(0.02f, 0.06f, 0.2f, 0.6f), "dim");
            dim.rectTransform.Fill(0, 0, 1, 1);
            dim.raycastTarget = true;
            var title = UI.Stroke(UI.Drop(UI.Txt(chooser, "Nasıl savaşalım?", 76, Color.white), Art.Hex("#0B1D63"), 8), Art.Hex("#0B1D63"), 4);
            title.rectTransform.At(.5f, .5f, .5f, .5f, 0, 270, 1000, 120);
            bool lastLong = PlayerPrefs.GetInt("warLong", 0) == 1;
            ModeCard(false, -460, boss, !lastLong);
            ModeCard(true, 460, boss, lastLong);
        }

        void ModeCard(bool isLong, float x, bool boss, bool highlight)
        {
            int mul = boss ? BossView.RewardMul : 1;
            int baseReward = Mathf.RoundToInt((isLong ? LongReward : ShortReward) * (1 + 0.03f * level)) * mul;
            var b = UI.Btn(chooser, Art.RoundRect(isLong ? "warlong" : "warshort", 160, 120, 44, Art.Hex(isLong ? "#FF9D3D" : "#4A8BFF"), Art.Hex(isLong ? "#D9631A" : "#234DD3"), Art.Hex("#0B1D63"), 6), null, 0, Color.white, () => StartWar(isLong), false);
            b.GetComponent<RectTransform>().At(.5f, .5f, .5f, .5f, x, -60, 860, 400);
            if (highlight) b.gameObject.AddComponent<Breathe>();
            var name = UI.Stroke(UI.Txt(b.transform, isLong ? "UZUN SAVAŞ" : "KISA SAVAŞ", 70, Color.white, TextAnchor.UpperLeft), Art.Hex("#0B1D63"), 4);
            name.rectTransform.Fill(0, 0, 1, 1, 50, 40, 40, 40);
            var info = UI.Txt(b.transform, isLong
                ? "Taş Devri'nden Gelecek'e, 4 çağın hepsi.\nDayanıklı üsler · yaklaşık 10-15 dakika"
                : "Hızlı bir savaş, telefonda tek oturumluk.\nYaklaşık 2-4 dakika", 36, Color.white, TextAnchor.UpperLeft, false);
            info.rectTransform.Fill(0, 0, 1, 1, 50, 130, 40, 130);
            var pill = UI.Img(b.transform, Art.RoundRect("warreward", 128, 64, 30, Art.Hex("#14246E"), Art.Hex("#0B1A55"), Color.clear, 0), Color.white, "reward");
            pill.rectTransform.At(0, 0, 0, 0, 44, 40, 420, 90);
            var coin = UI.Img(pill.transform, Art.Tile("hud_coin"), Color.white);
            coin.rectTransform.At(0, .5f, 0, .5f, 10, 0, 76, 76);
            var rt = UI.Txt(pill.transform, "Ödül " + baseReward + "+", 44, UI.Sun, TextAnchor.MiddleLeft);
            rt.rectTransform.Fill(0, 0, 1, 1, 96, 0, 10, 0);
        }

        void StartWar(bool isLong)
        {
            if (sim != null) return;
            longWar = isLong;
            PlayerPrefs.SetInt("warLong", isLong ? 1 : 0);
            PlayerPrefs.Save();
            if (chooser) Destroy(chooser.gameObject);
            sim = new AgeWarSim(level, Random.Range(1, int.MaxValue), isLong);
            sim.Died += OnDied;
            sim.Hit += OnHit;
            sim.Evolved += side => { if (side == 0) { Sfx.Play("magic", .9f, .9f); App.I.Shake(.4f); Toast.Show(AgeWarSim.AgesTo[sim.age] + " geçtin!"); } else Toast.Show("Düşman " + AgeWarSim.AgesTo[sim.enemyAge] + " geçti!"); };
            sim.Special += OnSpecial;
            sim.TowerShot += OnTowerShot;
            sim.WaveStarted += () => { Toast.Show("Düşman dalgası geliyor!"); Sfx.Play("hurt", .5f, 1.4f); App.I.Shake(.3f); };
            sim.Overtime += () => { Toast.Show("Uzatma! İki üs de çöküyor, saldır!"); Sfx.Play("magic", .7f, .7f); };
            sim.TowerChanged += (side, slot) => BuildBase(side == 0 ? playerBase : enemyBase, side == 0 ? sim.age : sim.enemyAge, side == 1);
            sim.Ended += win =>
            {
                string took = Mathf.FloorToInt(sim.t / 60) + " dk " + Mathf.FloorToInt(sim.t % 60) + " sn";
                if (win) App.I.Win("war", level, AgeWarSim.Levels, sim.boss ? "Boss üssü yıkıldı!" : "Zafer!", (longWar ? "Uzun savaş, " : "") + took + ": " + sim.kills + " düşman yendin, " + AgeWarSim.AgesTo[sim.age] + " ulaştın.", longWar ? LongReward : ShortReward, sim.Stars);
                else App.I.Lose("Üssün yıkıldı. Tecrübe topla, çağ atla; düşmanın yolladığına karşı asker gönder.");
            };
            BuildWorld();
            BuildPanel();
            Refresh(true);
        }

        public void Stop()
        {
            if (chooser) Destroy(chooser.gameObject);
            if (root) Destroy(root.gameObject);
            if (panel) Destroy(panel.gameObject);
            if (topBar) Destroy(topBar.gameObject);
            App.I.SetLandscape(false);
            Destroy(gameObject);
        }

        // ------------------------------------------------------------ dünya

        void BuildWorld()
        {
            var area = App.I.GameArea(PanelH + 20);
            k = area.width / AgeWarSim.Length;
            x0 = area.xMin;
            groundY = area.yMin + 1.3f;
            groundArea = area;
            sky = new GameObject("sky").transform; sky.SetParent(root, false);
            ground = new GameObject("ground").transform; ground.SetParent(root, false);
            BuildScenery(0);
            playerBase = new GameObject("playerBase").transform; playerBase.SetParent(root, false);
            enemyBase = new GameObject("enemyBase").transform; enemyBase.SetParent(root, false);
        }

        Rect groundArea;

        /// Oyuncunun çağına göre arka plan, atmosfer perdesi ve zemin: çayır, orman, çöl, uzaylı diyar.
        void BuildScenery(int age)
        {
            for (int i = sky.childCount - 1; i >= 0; i--) Destroy(sky.GetChild(i).gameObject);
            for (int i = ground.childCount - 1; i >= 0; i--) Destroy(ground.GetChild(i).gameObject);
            var cam = App.I.Cam;
            float h = cam.orthographicSize * 2, w = h * cam.aspect;
            var bg = RoadKit.Sr(sky, "backdrop", Art.Bg(AgeSky[age]), -200);
            var size = bg.sprite.bounds.size;
            float s = h / size.y;
            bg.drawMode = SpriteDrawMode.Tiled;
            bg.size = new Vector2(w / s + size.x, size.y);
            bg.transform.localScale = Vector3.one * s;
            bg.transform.position = new Vector3(cam.transform.position.x, cam.transform.position.y, 5);
            var skyTop = Art.Hex(new[] { "#6FBDFF", "#5FB48A", "#F0B46A", "#4A2E8A" }[age]);
            var grad = RoadKit.Sr(sky, "skygrad", Art.Gradient("warsky" + age, skyTop, new Color(skyTop.r, skyTop.g, skyTop.b, 0)), -195);
            var gs = grad.sprite.bounds.size;
            grad.transform.localScale = new Vector3(w * 1.1f / gs.x, h * .62f / gs.y, 1);
            grad.transform.position = new Vector3(cam.transform.position.x, cam.transform.position.y + h * .19f, 4.5f);
            var px = Art.Pixel();
            var veil = RoadKit.Sr(sky, "veil", px, -190);
            veil.color = Art.Hex(AgeVeil[age]);
            veil.transform.localScale = new Vector3(w / px.bounds.size.x * 1.1f, h / px.bounds.size.y * 1.1f, 1);
            veil.transform.position = new Vector3(cam.transform.position.x, cam.transform.position.y, 4);

            float tile = 1.2f;
            var g = RoadKit.Sr(ground, "top", Art.Tile("terrain_" + AgeGround[age] + "_block_top"), 2);
            g.drawMode = SpriteDrawMode.Tiled;
            g.size = new Vector2(groundArea.width / tile + 2, 1);
            g.transform.localScale = Vector3.one * tile;
            g.transform.position = new Vector3(groundArea.center.x, groundY - tile / 2, 0);
            var dirt = RoadKit.Sr(ground, "dirt", Art.Tile("terrain_" + AgeGround[age] + "_block_center"), 1);
            dirt.drawMode = SpriteDrawMode.Tiled;
            dirt.size = new Vector2(groundArea.width / tile + 2, 8);
            dirt.transform.localScale = Vector3.one * tile;
            dirt.transform.position = new Vector3(groundArea.center.x, groundY - tile - 4 * tile, 0);
        }

        float X(float x) => x0 + x * k;

        void BuildBase(Transform b, int age, bool enemy)
        {
            for (int i = b.childCount - 1; i >= 0; i--) Destroy(b.GetChild(i).gameObject);
            float w = AgeWarSim.BaseRange * k * 1.25f, block = w / 2f;
            string tile = enemy ? EnemyBaseTile[age] : BaseTile[age];
            float cx = X(enemy ? AgeWarSim.Length - BaseCx : BaseCx);
            int rows = 2 + age;
            const int BaseOrder = 25;   // askerler üssün içinden çıkar
            for (int r = 0; r < rows; r++)
            for (int c = 0; c < 2; c++)
            {
                var s = RoadKit.Sr(b, "block", Art.Tile(tile), BaseOrder);
                s.transform.localScale = Vector3.one * block / s.sprite.bounds.size.x;
                s.transform.position = new Vector3(cx + (c - .5f) * block, groundY + (r + .5f) * block, 0);
            }
            // mazgal: damda küçük dişler
            for (int m = 0; m < 3; m++)
            {
                var cr = RoadKit.Sr(b, "crenel", Art.Tile(tile), BaseOrder);
                float cs = block * .42f;
                cr.transform.localScale = Vector3.one * cs / cr.sprite.bounds.size.x;
                cr.transform.position = new Vector3(cx + (m - 1) * block * .78f, groundY + rows * block + cs / 2, 0);
            }
            var flag = RoadKit.Sr(b, "flag", Art.Tile(enemy ? "flag_red_a" : "flag_blue_a"), BaseOrder + 1);
            flag.transform.localScale = Vector3.one * block / flag.sprite.bounds.size.x;
            flag.transform.position = new Vector3(cx, groundY + (rows + .9f) * block, 0);
            int bs = enemy ? 1 : 0;
            baseTop[bs] = groundY + rows * block;

            // kuleler üssün damında: yuva 0 öne, yuva 1 arkaya; her kule iki küçük blok ve tepesinde çağının silahı
            var towers = sim.towers[enemy ? 1 : 0];
            for (int i = 0; i < towers.Length; i++)
            {
                var tw = towers[i];
                if (tw == null) continue;
                float side = (i == 0 ? .5f : -.5f) * (enemy ? -1 : 1);
                float tx = cx + side * block, small = block * .55f;
                for (int r = 0; r < 2; r++)
                {
                    var tb = RoadKit.Sr(b, "towerblock", Art.Tile(tile), BaseOrder + 1);
                    tb.transform.localScale = Vector3.one * small / tb.sprite.bounds.size.x;
                    tb.transform.position = new Vector3(tx, baseTop[bs] + (r + .5f) * small, 0);
                }
                var top = RoadKit.Sr(b, "towertop", Art.Tile(TowerTop[tw.age]), BaseOrder + 2);
                top.transform.localScale = Vector3.one * small * 1.2f / top.sprite.bounds.size.x;
                top.transform.position = new Vector3(tx, baseTop[bs] + 2.6f * small, 0);
            }
        }

        // ------------------------------------------------------------ alt panel

        void BuildPanel()
        {
            panel = UI.Node(App.I.Safe, "WarPanel").Fill(0, 0, 1, 0, 0, 0, 0, -PanelH);
            var bg = UI.Img(panel, Art.RoundRect("warpanel", 128, 96, 40, Art.Hex("#24306E"), Art.Hex("#141B47"), Art.Hex("#0B1D63"), 6), Color.white, "bg");
            bg.rectTransform.Fill(0, 0, 1, 1, 16, 16, 16, 0);
            bg.raycastTarget = true;

            // üstte üs canları, ortada altın ve asker sayısı
            topBar = UI.Node(App.I.Safe, "WarTop").Fill(0, 1, 1, 1, 40, -210, 40, 170);
            myHp = Bar(topBar, 0, .28f, Art.Hex("#3EA6FF"));
            enemyHp = Bar(topBar, .72f, 1, Art.Hex("#FF5A4E"));
            ageText = UI.Stroke(UI.Txt(topBar, "", 28, Color.white, TextAnchor.UpperLeft), new Color(0, 0, 0, .5f), 2);
            ageText.rectTransform.Fill(0, 0, .28f, 0, 0, -38, 0, 2);
            enemyAgeText = UI.Stroke(UI.Txt(topBar, "", 28, Color.white, TextAnchor.UpperRight), new Color(0, 0, 0, .5f), 2);
            enemyAgeText.rectTransform.Fill(.72f, 0, 1, 0, 0, -38, 0, 2);
            goldText = UI.Stroke(UI.Txt(topBar, "", 40, UI.Sun, TextAnchor.MiddleCenter), new Color(0, 0, 0, .5f), 3);
            goldText.rectTransform.Fill(.28f, 0, .72f, 1, 0, -14, 0, -14);

            var row = UI.Node(panel, "units").Fill(0, 0, 1, 1, 34, 34, 34, 14);
            var hl = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 12; hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = hl.childForceExpandHeight = true;
            for (int i = 0; i < AgeWarSim.Kinds; i++)
            {
                int ii = i;
                var b = UI.Btn(row, Art.Ui(UnitColor[i], "button_rectangle_depth_gradient"), null, 0, Color.white, () =>
                {
                    string why = sim.BuyBlock(ii);
                    if (why == null && sim.Buy(ii)) Sfx.Play("select", .6f, 1.1f + ii * .1f);
                    else { Sfx.Play("bump", .4f); if (why != null) Toast.Show(why); }
                });
                unitBtns[i] = b;
                unitIcons[i] = UI.Img(b.transform, null, Color.white, "icon");
                unitIcons[i].rectTransform.Fill(0, .52f, 1, 1, 30, 0, 30, 14);
                unitTexts[i] = UI.Txt(b.transform, "", 28, i == 3 ? UI.Ink : Color.white, TextAnchor.LowerCenter);
                unitTexts[i].rectTransform.Fill(0, 0, 1, .54f, 6, 18, 6, 0);
                unitTexts[i].resizeTextForBestFit = true; unitTexts[i].resizeTextMinSize = 18; unitTexts[i].resizeTextMaxSize = 28;
                unitTexts[i].verticalOverflow = VerticalWrapMode.Truncate;   // best fit yalnızca taşma kesilince küçültür
            }

            // kule yuvaları: boşsa kur, eski çağdansa yenile, bu çağınsa iki dokunuşla sat
            var row3 = row;
            for (int i = 0; i < AgeWarSim.TowerSlots; i++)
            {
                int ii = i;
                towerBtns[i] = UI.Btn(row3, Art.Ui("Grey", "button_rectangle_depth_gradient"), null, 0, UI.Ink, () => TowerTap(ii));
                towerTexts[i] = UI.Txt(towerBtns[i].transform, "", 28, UI.Ink);
                towerTexts[i].rectTransform.Fill(0, 0, 1, 1, 10, 16, 10, 4);
                towerTexts[i].resizeTextForBestFit = true; towerTexts[i].resizeTextMinSize = 18; towerTexts[i].resizeTextMaxSize = 28;
                towerTexts[i].verticalOverflow = VerticalWrapMode.Truncate;   // best fit yalnızca taşma kesilince küçültür
            }

            var row2 = row;
            evoBtn = UI.Btn(row2, Art.Ui("Yellow", "button_rectangle_depth_gradient"), null, 0, UI.Ink, () => { if (!sim.Evolve()) Toast.Show(sim.XpReady ? "Çağ atlamak için " + sim.EvolveCost + " altın gerekli." : "Çağ atlamak için daha çok tecrübe topla."); else BuildBase(playerBase, sim.age, false); });
            evoFill = FillBar(evoBtn.transform, new Color(1, 1, 1, .35f));
            evoText = UI.Txt(evoBtn.transform, "", 30, UI.Ink);
            evoText.rectTransform.Fill(0, 0, 1, 1, 10, 16, 10, 4);
            specialBtn = UI.Btn(row2, Art.Ui("Blue", "button_rectangle_depth_gradient"), null, 0, Color.white, () => { if (!sim.UseSpecial()) Toast.Show("Özel saldırı dolmadı."); });
            specialFill = FillBar(specialBtn.transform, new Color(1, 1, 1, .3f));
            specialText = UI.Txt(specialBtn.transform, "", 30, Color.white);
            specialText.rectTransform.Fill(0, 0, 1, 1, 10, 16, 10, 4);
        }

        void TowerTap(int slot)
        {
            var tw = sim.towers[0][slot];
            if (tw != null && tw.age >= sim.age)
            {
                if (sellArmed[slot] > 0)
                {
                    int got = sim.SellTower(slot);
                    sellArmed[slot] = 0;
                    Sfx.Play("coin", .6f);
                    Toast.Show("Kule satıldı: +" + got + " altın");
                }
                else { sellArmed[slot] = 2.5f; Toast.Show("Satmak için bir daha dokun."); }
                return;
            }
            if (sim.BuildTower(slot)) { Sfx.Play("bump", .8f, .8f); App.I.Shake(.2f); }
            else { Sfx.Play("bump", .4f); Toast.Show("Kule için " + sim.TowerCostFor(slot) + " altın gerekli."); }
        }

        RectTransform Bar(Transform parent, float x0, float x1, Color c)
        {
            var bg = UI.Img(parent, Art.RoundRect("barbg", 64, 32, 16, Art.Hex("#06123F"), Art.Hex("#06123F"), Color.clear, 0), Color.white, "bar");
            bg.rectTransform.Fill(x0, 0, x1, 0, 0, 0, 0, -30);
            var fh = UI.Node(bg.transform, "fh").Fill(0, 0, 1, 1, 4, 4, 4, 4);
            var f = UI.Img(fh, Art.Pixel(), c, "f").rectTransform;
            f.Fill(0, 0, 1, 1);
            return f;
        }

        static RectTransform FillBar(Transform parent, Color c)
        {
            var f = UI.Img(parent, Art.Pixel(), c, "fill").rectTransform;
            f.Fill(0, 0, 0, 1, 8, 14, 8, 8);
            f.SetAsFirstSibling();
            return f;
        }

        // ------------------------------------------------------------ olaylar

        void OnDied(Unit u)
        {
            if (!views.TryGetValue(u, out var v)) return;
            var pos = v.body.transform.position;
            App.I.Fx.Burst(pos, u.side == 0 ? Art.Hex("#3EA6FF") : Art.Hex("#FF5A4E"), 10, 4f, .2f, -10f, .5f);
            App.I.Fx.Burst(new Vector3(pos.x, groundY + .1f, 0), new Color(.85f, .8f, .7f, .8f), 6, 1.5f, .3f, 1f, .5f);   // toz
            if (u.side == 1)
            {
                Sfx.Play("coin", .25f, 1.3f);
                // öldürme ödülü: küçük bir altın yükselip kaybolur
                var c = RoadKit.Sr(root, "coin", Art.Tile("coin_gold"), 40);
                c.transform.localScale = Vector3.one * .45f / c.sprite.bounds.size.x;
                flyers.Add(new Flyer { sr = c, from = pos, to = pos + Vector3.up * 1.6f, dur = .7f, coin = true });
            }
            if (v.weapon) Destroy(v.weapon.gameObject);
            Destroy(v.body.gameObject); Destroy(v.shadow.gameObject); Destroy(v.bar.gameObject); Destroy(v.barBg.gameObject);
            views.Remove(u);
        }

        void OnHit(Unit from, Unit to)
        {
            if (from != null && views.TryGetValue(from, out var fv))
            {
                fv.lunge = LungeTime;
                if (from.def.range > 6)
                {
                    Vector3 dst = to != null && views.TryGetValue(to, out var tv) ? tv.body.transform.position : new Vector3(X(from.side == 0 ? AgeWarSim.Length - 3 : 3), groundY + 1, 0);
                    Shoot(fv.body.transform.position + Vector3.up * .3f, dst, to, from.age);
                }
            }
            // yakın vuruş: temas noktasında kıvılcım, vurulan geri sekiyor
            if (from != null && from.def.range <= 6 && to != null && views.TryGetValue(to, out var mv) && views.TryGetValue(from, out var mf))
            {
                mv.knock = .16f;
                var hitAt = Vector3.Lerp(mf.body.transform.position, mv.body.transform.position, .5f);
                App.I.Fx.Burst(hitAt, new Color(1, .9f, .5f), 6, 5f, .16f, -8f, .25f);
                Sfx.Play("bump", .22f, 1f + Random.value * .4f);
            }
            if (from == null && to != null && views.TryGetValue(to, out var gv))
            {
                // üs topu: düşmanınki her zaman, oyuncununki uzun savaşta (ilk düşman atışında bir kez tanıtılır)
                bool enemyGun = to.side == 0;
                if (enemyGun && !gunSaid) { gunSaid = true; Toast.Show("Düşman üssünün topu yakına gelen askeri vurur!"); }
                float bx = enemyGun ? AgeWarSim.Length - AgeWarSim.BaseRange * .45f : AgeWarSim.BaseRange * .45f;
                Shoot(new Vector3(X(bx), baseTop[enemyGun ? 1 : 0] + .6f, 0), gv.body.transform.position, to, enemyGun ? sim.enemyAge : sim.age);
            }
            if (to == null && from != null)
            {
                baseShake[1 - from.side] = .25f;
                App.I.Shake(.08f);
                if (from.side == 1 && alarmCd <= 0)
                {
                    // üs saldırı altında: uyarı ve kalan can (en sık 6 sn'de bir)
                    alarmCd = 6;
                    Haptics.Buzz();
                    Toast.Show("Üssün saldırı altında! Can %" + Mathf.CeilToInt(100 * sim.baseHp / sim.baseMax));
                }
            }
        }

        void OnTowerShot(Tower tw, Unit target)
        {
            if (!views.TryGetValue(target, out var v)) return;
            float bx = X(tw.side == 0 ? AgeWarSim.BaseRange * .45f : AgeWarSim.Length - AgeWarSim.BaseRange * .45f);
            Shoot(new Vector3(bx, baseTop[tw.side] + 1.2f, 0), v.body.transform.position, target, tw.age);
        }

        /// Görsel mermi: çağına göre taş, ok, kurşun ya da lazer; hedefe uçar, varınca kıvılcım çıkarır.
        void Shoot(Vector3 from, Vector3 to, Unit target, int age)
        {
            var sr = RoadKit.Sr(root, "shot", age == 0 ? Art.Rock() : age == 2 ? Art.Dot() : Art.Pixel(), 30);
            sr.color = Art.Hex(ShotColor[age]);
            float sz = age == 0 ? .42f : age == 2 ? .3f : .15f;
            sr.transform.localScale = new Vector3((age == 1 || age == 3 ? 5f : 1f) * sz / sr.sprite.bounds.size.x, sz / sr.sprite.bounds.size.y, 1);
            flyers.Add(new Flyer { sr = sr, from = from, to = to, target = target, dur = age == 3 ? .08f : .2f });
        }

        void StepFlyers(float dt)
        {
            for (int i = flyers.Count - 1; i >= 0; i--)
            {
                var f = flyers[i];
                f.t += dt;
                float p = Mathf.Clamp01(f.t / f.dur);
                if (!f.coin && f.target != null && !f.target.dead && views.TryGetValue(f.target, out var tv)) f.to = tv.body.transform.position;
                if (f.coin)
                {
                    f.sr.transform.position = Vector3.Lerp(f.from, f.to, 1 - (1 - p) * (1 - p));
                    f.sr.color = new Color(1, 1, 1, 1 - p * p);
                }
                else
                {
                    var pos = Vector3.Lerp(f.from, f.to, p) + Vector3.up * Mathf.Sin(p * Mathf.PI) * .35f;   // hafif kavis
                    var dir = f.to - f.from;
                    f.sr.transform.position = pos;
                    f.sr.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
                }
                if (p < 1) continue;
                if (!f.coin) App.I.Fx.Burst(f.to, f.sr.color, 4, 2.5f, .12f, -6f, .25f);
                Destroy(f.sr.gameObject);
                flyers.RemoveAt(i);
            }
        }

        /// Üs canı yarının altına inince damından duman tüter; vurulunca üs titrer.
        void BaseEffects(float dt)
        {
            smokeT -= dt;
            for (int side = 0; side < 2; side++)
            {
                baseShake[side] = Mathf.Max(0, baseShake[side] - dt);
                var b = side == 0 ? playerBase : enemyBase;
                b.localPosition = baseShake[side] > 0 ? (Vector3)(Random.insideUnitCircle * .06f) : Vector3.zero;
                float frac = side == 0 ? sim.baseHp / sim.baseMax : sim.enemyBaseHp / sim.enemyBaseMax;
                if (smokeT <= 0 && frac < .5f)
                {
                    float bx = X(side == 0 ? AgeWarSim.BaseRange * .45f : AgeWarSim.Length - AgeWarSim.BaseRange * .45f);
                    var c = frac < .25f ? new Color(.25f, .22f, .2f, .7f) : new Color(.55f, .55f, .55f, .5f);
                    App.I.Fx.Spawn(new Vector3(bx + Random.Range(-.4f, .4f), baseTop[side] + .3f, 0), new Vector2(Random.Range(-.3f, .3f), 1.2f), c, .5f, 1.4f, .4f);
                    if (frac < .25f) App.I.Fx.Spawn(new Vector3(bx, baseTop[side] + .2f, 0), new Vector2(0, 1.5f), Art.Hex("#FF8A3D"), .3f, .5f, 0);
                }
            }
            if (smokeT <= 0) smokeT = .25f;
        }

        void OnSpecial(int age, float x)
        {
            Sfx.Play("hurt", .9f, .6f);
            App.I.Shake(.9f);
            var c = new[] { Art.Hex("#FF8A3D"), Art.Hex("#FFE27A"), Art.Hex("#B0B8C8"), Art.Hex("#7CF7FF") }[age];
            for (int i = 0; i < 5; i++)
                App.I.Fx.Burst(new Vector3(X(x + (i - 2) * 3.5f), groundY + .6f, 0), c, 24, 7f, .35f, -12f, .9f);
            Toast.Show(AgeWarSim.Specials[age] + "!");
        }

        // ------------------------------------------------------------ çizim

        void Update()
        {
            if (sim == null) return;
            float dt = Mathf.Min(Time.deltaTime, .05f);
            t += dt;
            sim.Step(dt);
            StepFlyers(dt);
            BaseEffects(dt);
            alarmCd -= dt;
            for (int i = 0; i < sellArmed.Length; i++) sellArmed[i] = Mathf.Max(0, sellArmed[i] - dt);
            CounterHint(dt);
            Refresh(false);
            float unitH = 2.45f;
            foreach (var u in sim.units)
            {
                if (!views.TryGetValue(u, out var v))
                {
                    v = new View
                    {
                        body = RoadKit.Sr(root, "u", null, 20),
                        shadow = RoadKit.Sr(root, "shadow", Art.Dot(), 15),
                        barBg = RoadKit.Sr(root, "hpbg", Art.Pixel(), 21),
                        bar = RoadKit.Sr(root, "hp", Art.Pixel(), 22),
                        lastX = u.x,
                    };
                    v.shadow.color = new Color(0, 0, 0, .3f);
                    v.barBg.color = new Color(0, 0, 0, .55f);
                    v.bar.color = u.side == 0 ? Art.Hex("#5FD3FF") : Art.Hex("#FF6A5E");
                    if (u.side == 0)
                    {
                        bool gun = u.def.range > 6;
                        v.weapon = RoadKit.Sr(root, "weapon", gun ? Art.Gun(Mathf.Min(u.age, 3)) : Art.Pixel(), 21);
                        if (!gun) v.weapon.color = Art.Hex(MeleeColor[u.age]);
                    }
                    views[u] = v;
                    App.I.Fx.Burst(new Vector3(X(u.x), groundY + .2f, 0), new Color(1, 1, 1, .7f), 6, 2f, .2f, -4f, .35f);   // doğuş pırıltısı
                }
                bool moving = Mathf.Abs(u.x - v.lastX) > .0001f;
                v.lastX = u.x;
                if (moving) v.bob += dt * (u.def.speed * 2.2f);
                v.lunge = Mathf.Max(0, v.lunge - dt);
                v.knock = Mathf.Max(0, v.knock - dt);
                bool walk = moving ? Mathf.Sin(v.bob * 6) > 0 : Mathf.Sin(t * 3 + u.x) > 0;
                var es = EnemySprites[u.age][u.kind];
                Sprite spr = u.side == 0
                    ? Art.Char("character_" + PlayerColor[u.kind] + (walk ? "_walk_a" : "_walk_b"))
                    : Art.Enemy(walk ? es.a : es.b);
                v.body.sprite = spr;
                float scale = UnitScale[u.kind] * unitH / Mathf.Max(.01f, spr.bounds.size.y);
                v.body.transform.localScale = new Vector3(u.side == 0 ? scale : -scale, scale, 1);
                float h = spr.bounds.size.y * scale;
                int dirX = u.side == 0 ? 1 : -1;
                float hop = moving ? Mathf.Abs(Mathf.Sin(v.bob * 6)) * .1f : 0;
                float swing = Mathf.Sin(v.lunge / LungeTime * Mathf.PI);
                float reachX = u.def.range > 6 ? -.18f : .55f;                  // yakın dövüşçü öne atılır, nişancı geri teper
                float lunge = (swing * reachX - Mathf.Sin(v.knock / .16f * Mathf.PI) * .22f) * dirX;
                v.body.transform.position = new Vector3(X(u.x) + lunge, groundY + h / 2 + hop, -u.x * 0.001f);
                v.body.transform.rotation = Quaternion.Euler(0, 0, (moving ? Mathf.Sin(v.bob * 6) * 4f * dirX : 0) - swing * 14f * dirX);
                if (v.weapon)
                {
                    bool gun = u.def.range > 6;
                    float size = h * (gun ? .55f : .62f);
                    var ws = v.weapon.sprite.bounds.size;
                    v.weapon.transform.localScale = gun ? Vector3.one * size / ws.x : new Vector3(size * .16f / ws.x, size / ws.y, 1);
                    // sopa/kılıç vururken geriden öne iner
                    float ang = gun ? 0 : -25f - swing * 95f;
                    v.weapon.transform.rotation = Quaternion.Euler(0, 0, ang);
                    var up = v.weapon.transform.up * (gun ? 0 : size / 2);
                    v.weapon.transform.position = v.body.transform.position + new Vector3(h * .22f, -h * .05f, -.01f) + up;
                }
                float sw = Mathf.Abs(spr.bounds.size.x * scale) * .9f;
                v.shadow.transform.localScale = new Vector3(sw / Art.Dot().bounds.size.x, sw * .25f / Art.Dot().bounds.size.y, 1);
                v.shadow.transform.position = new Vector3(X(u.x) + lunge, groundY + .03f, 0);
                v.body.color = u.hit > 0 ? new Color(1, .55f, .55f) : Color.white;
                // can çubuğu yalnızca yara alınca: kalabalıkta üst üste çubuk olmasın
                bool hurt = u.hp < u.maxHp;
                if (v.bar.enabled != hurt) { v.bar.enabled = hurt; v.barBg.enabled = hurt; }
                float bw = 1.3f, frac = Mathf.Clamp01(u.hp / (float)u.maxHp), ps = Art.Pixel().bounds.size.x;
                v.barBg.transform.localScale = new Vector3(bw / ps, .12f / ps, 1);
                v.barBg.transform.position = new Vector3(X(u.x), groundY + h + .2f, 0);
                v.bar.transform.localScale = new Vector3(bw * frac / ps, .08f / ps, 1);
                v.bar.transform.position = new Vector3(X(u.x) - bw * (1 - frac) / 2, groundY + h + .2f, -.01f);
            }
        }

        /// Düşman bir tür askere yüklenince oyuncuya neyle karşılık vereceğini söyler (en sık 12 sn'de bir).
        void CounterHint(float dt)
        {
            hintCd -= dt;
            int ef = sim.RecentFocus();   // son yollananlara bakar; ölmüş eski askerler yanıltmaz
            if (ef < 0 || ef == hintedFocus || hintCd > 0) return;
            hintedFocus = ef;
            hintCd = 25;
            Toast.Show("Düşman çok " + AgeWarSim.Groups[ef] + " yolluyor: " + AgeWarSim.Groups[AgeWarSim.CounterOf(ef)] + " gönder!");
        }

        void Refresh(bool snap)
        {
            if (shownAge != sim.age) { shownAge = sim.age; BuildBase(playerBase, sim.age, false); BuildScenery(sim.age); }
            if (shownEnemyAge != sim.enemyAge) { shownEnemyAge = sim.enemyAge; BuildBase(enemyBase, sim.enemyAge, true); }
            myHp.Fill(0, 0, Mathf.Clamp01(sim.baseHp / sim.baseMax), 1);
            myHp.GetComponent<Image>().color = baseShake[0] > 0 && Mathf.Sin(t * 30) > 0 ? Art.Hex("#FF5A4E") : Art.Hex("#3EA6FF");
            enemyHp.Fill(1 - Mathf.Clamp01(sim.enemyBaseHp / sim.enemyBaseMax), 0, 1, 1);
            ageText.text = "Sen: " + AgeWarSim.Ages[sim.age];
            enemyAgeText.text = "Düşman: " + AgeWarSim.Ages[sim.enemyAge];
            string extra = sim.InOvertime ? "  ·  UZATMA" : level >= AgeWarSim.WaveFromLevel && sim.NextWaveIn < 10 ? "  ·  dalga " + Mathf.CeilToInt(sim.NextWaveIn) + " sn" : "";
            goldText.text = Mathf.FloorToInt(sim.gold) + " altın  ·  asker " + sim.Army(0) + "/" + AgeWarSim.MaxPop + extra;
            for (int i = 0; i < AgeWarSim.Kinds; i++)
            {
                var d = AgeWarSim.Units[sim.age][i];
                unitTexts[i].text = d.name + "\n" + d.cost;
                unitIcons[i].sprite = Art.Char("character_" + PlayerColor[i] + "_front");
                unitIcons[i].preserveAspect = true;
                unitBtns[i].GetComponent<Image>().color = sim.CanBuy(i) ? Color.white : new Color(.6f, .6f, .6f, 1);
            }
            for (int i = 0; i < AgeWarSim.TowerSlots; i++)
            {
                var tw = sim.towers[0][i];
                bool current = tw != null && tw.age >= sim.age;
                string label = current
                    ? (sellArmed[i] > 0 ? "Sat? +" + AgeWarSim.Refund(tw) : tw.def.name + " · sat")
                    : (tw == null ? "Kule kur\n" : "Yenile\n") + AgeWarSim.Towers[sim.age].name + "\n" + sim.TowerCostFor(i);
                towerTexts[i].text = label;
                towerBtns[i].GetComponent<Image>().sprite = Art.Ui(current ? (sellArmed[i] > 0 ? "Red" : "Green") : "Grey", "button_rectangle_depth_gradient");
                towerBtns[i].GetComponent<Image>().color = current || sim.CanBuildTower(i) ? Color.white : new Color(.75f, .75f, .75f, 1);
            }

            evoFill.Fill(0, 0, sim.EvolveProgress, 1);
            evoFill.offsetMin = new Vector2(8, 14); evoFill.offsetMax = new Vector2(-8, -8);
            evoText.text = sim.age >= AgeWarSim.Ages.Length - 1 ? "Son çağ!" : sim.CanEvolve ? "ÇAĞ ATLA! · " + sim.EvolveCost : sim.XpReady ? "Çağ için " + sim.EvolveCost + " altın" : "%" + Mathf.RoundToInt(sim.EvolveProgress * 100) + " → " + AgeWarSim.Ages[sim.age + 1];
            var br = evoBtn.GetComponent<Breathe>();
            if (sim.CanEvolve && br == null) evoBtn.gameObject.AddComponent<Breathe>(); else if (!sim.CanEvolve && br != null) Destroy(br);
            float sp = 1 - sim.specialCd / AgeWarSim.SpecialCooldown;
            specialFill.Fill(0, 0, sp, 1);
            specialFill.offsetMin = new Vector2(8, 14); specialFill.offsetMax = new Vector2(-8, -8);
            specialText.text = sim.SpecialReady ? AgeWarSim.Specials[sim.age] : Mathf.CeilToInt(sim.specialCd) + " sn";
        }
    }
}
