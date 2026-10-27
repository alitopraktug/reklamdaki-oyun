using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RO.War
{
    /// Çağlar Boyu Savaş ekranı: yandan görünen şerit, iki üs, yürüyüp çarpışan birlikler.
    /// Altta altın, dört asker düğmesi, çağ atlama, özel saldırı ve iki kule yuvası; üstte iki üssün canı. Kurallar AgeWarSim'de.
    public class AgeWarGame : MonoBehaviour, IMiniGame
    {
        // oyuncunun birlikleri her çağda başka renk Kenney karakteri; düşman o çağın canavarları
        static readonly string[] PlayerColor = { "beige", "green", "purple", "yellow" };
        // [çağ][tür] = (kare a, kare b)
        static readonly (string a, string b)[][] EnemySprites =
        {
            new[] { ("slime_normal_walk_a", "slime_normal_walk_b"), ("fly_a", "fly_b"), ("snail_walk_a", "snail_walk_b"), ("worm_normal_move_a", "worm_normal_move_b") },
            new[] { ("slime_spike_walk_a", "slime_spike_walk_b"), ("bee_a", "bee_b"), ("frog_idle", "frog_jump"), ("barnacle_attack_a", "barnacle_attack_b") },
            new[] { ("mouse_walk_a", "mouse_walk_b"), ("ladybug_walk_a", "ladybug_walk_b"), ("slime_block_walk_a", "slime_block_walk_b"), ("block_idle", "block_fall") },
            new[] { ("saw_a", "saw_b"), ("fish_purple_up", "fish_purple_down"), ("slime_fire_walk_a", "slime_fire_walk_b"), ("worm_ring_move_a", "worm_ring_move_b") },
        };
        static readonly string[] UnitColor = { "Blue", "Green", "Red", "Yellow" };
        static readonly float[] UnitScale = { 1f, .85f, 1.7f, 2.2f };
        // kulenin tepesindeki silah, çağa göre
        static readonly string[] TowerTop = { "rock", "bomb", "bomb_active", "gem_blue" };
        static readonly string[] BaseTile = { "terrain_stone_block_center", "bricks_brown", "bricks_grey", "block_blue" };
        static readonly string[] EnemyBaseTile = { "terrain_dirt_block_center", "terrain_sand_block_center", "terrain_purple_block_center", "block_red" };

        AgeWarSim sim;
        int level;
        Transform root, playerBase, enemyBase;
        float baseTop;
        Hud hud;
        float k, groundY, t, x0;
        readonly Dictionary<Unit, (SpriteRenderer body, SpriteRenderer bar, SpriteRenderer barBg)> views = new Dictionary<Unit, (SpriteRenderer, SpriteRenderer, SpriteRenderer)>();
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
        float hintCd = 8;
        const float PanelH = 580;

        public void Begin(int lvl)
        {
            level = lvl;
            sim = new AgeWarSim(lvl, Random.Range(1, int.MaxValue));
            sim.Died += OnDied;
            sim.Hit += OnHit;
            sim.Evolved += side => { if (side == 0) { Sfx.Play("magic", .9f, .9f); App.I.Shake(.4f); Toast.Show(AgeWarSim.Ages[sim.age] + "'na geçtin!"); } else Toast.Show("Düşman " + AgeWarSim.Ages[sim.enemyAge] + "'na geçti!"); };
            sim.Special += OnSpecial;
            sim.TowerShot += OnTowerShot;
            sim.TowerChanged += (side, slot) => BuildBase(side == 0 ? playerBase : enemyBase, side == 0 ? sim.age : sim.enemyAge, side == 1);
            sim.Ended += win =>
            {
                if (win) App.I.Win("war", level, AgeWarSim.Levels, sim.boss ? "Boss üssü yıkıldı!" : "Zafer!", sim.kills + " düşman yendin, " + AgeWarSim.Ages[sim.age] + "'na ulaştın.", 60, sim.Stars);
                else App.I.Lose("Üssün yıkıldı. Tecrübe topla, çağ atla ve nişancılarla destekle.");
            };

            App.I.SetBackground(Art.Hex("#8ED0FF"), Art.Hex("#DDF3FF"));
            hud = App.I.ShowHud("Çağlar Boyu Savaş · " + (lvl + 1) + (sim.boss ? " · BOSS" : ""), "Asker gönder, tecrübe topla, çağ atla.");
            root = new GameObject("WarWorld").transform;
            root.SetParent(App.I.World, false);
            BuildWorld();
            BuildPanel();
            Refresh(true);
        }

        public void Stop()
        {
            if (root) Destroy(root.gameObject);
            if (panel) Destroy(panel.gameObject);
            Destroy(gameObject);
        }

        // ------------------------------------------------------------ dünya

        void BuildWorld()
        {
            var area = App.I.GameArea(PanelH + 20);
            k = area.width / AgeWarSim.Length;
            x0 = area.xMin;
            groundY = area.yMin + area.height * 0.32f;
            Scenery.Backdrop(root, Theme.Get(0), new Color(0.05f, 0.09f, 0.3f, 0.15f));
            // zemin şeridi
            var g = RoadKit.Sr(root, "ground", Art.Tile("terrain_grass_block_top"), 2);
            g.drawMode = SpriteDrawMode.Tiled;
            float tile = 1.2f;
            g.size = new Vector2(area.width / tile + 2, 1);
            g.transform.localScale = Vector3.one * tile;
            g.transform.position = new Vector3(area.center.x, groundY - tile / 2, 0);
            var dirt = RoadKit.Sr(root, "dirt", Art.Tile("terrain_grass_block_center"), 1);
            dirt.drawMode = SpriteDrawMode.Tiled;
            dirt.size = new Vector2(area.width / tile + 2, 8);
            dirt.transform.localScale = Vector3.one * tile;
            dirt.transform.position = new Vector3(area.center.x, groundY - tile - 4 * tile, 0);
            playerBase = new GameObject("playerBase").transform; playerBase.SetParent(root, false);
            enemyBase = new GameObject("enemyBase").transform; enemyBase.SetParent(root, false);
        }

        float X(float x) => x0 + x * k;

        void BuildBase(Transform b, int age, bool enemy)
        {
            for (int i = b.childCount - 1; i >= 0; i--) Destroy(b.GetChild(i).gameObject);
            float w = AgeWarSim.BaseRange * k * 1.1f, block = w / 2f;
            string tile = enemy ? EnemyBaseTile[age] : BaseTile[age];
            float cx = X(enemy ? AgeWarSim.Length - AgeWarSim.BaseRange * .45f : AgeWarSim.BaseRange * .45f);
            int rows = 3 + age;
            for (int r = 0; r < rows; r++)
            for (int c = 0; c < 2; c++)
            {
                var s = RoadKit.Sr(b, "block", Art.Tile(tile), 10);
                s.transform.localScale = Vector3.one * block / s.sprite.bounds.size.x;
                s.transform.position = new Vector3(cx + (c - .5f) * block, groundY + (r + .5f) * block, 0);
            }
            var flag = RoadKit.Sr(b, "flag", Art.Tile(enemy ? "flag_red_a" : "flag_blue_a"), 11);
            flag.transform.localScale = Vector3.one * block / flag.sprite.bounds.size.x;
            flag.transform.position = new Vector3(cx, groundY + (rows + .5f) * block, 0);
            baseTop = groundY + rows * block;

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
                    var tb = RoadKit.Sr(b, "towerblock", Art.Tile(tile), 12);
                    tb.transform.localScale = Vector3.one * small / tb.sprite.bounds.size.x;
                    tb.transform.position = new Vector3(tx, baseTop + (r + .5f) * small, 0);
                }
                var top = RoadKit.Sr(b, "towertop", Art.Tile(TowerTop[tw.age]), 13);
                top.transform.localScale = Vector3.one * small * 1.2f / top.sprite.bounds.size.x;
                top.transform.position = new Vector3(tx, baseTop + 2.6f * small, 0);
            }
        }

        // ------------------------------------------------------------ alt panel

        void BuildPanel()
        {
            panel = UI.Node(App.I.Safe, "WarPanel").Fill(0, 0, 1, 0, 0, 0, 0, -PanelH);
            var bg = UI.Img(panel, Art.RoundRect("warpanel", 128, 96, 40, Art.Hex("#24306E"), Art.Hex("#141B47"), Art.Hex("#0B1D63"), 6), Color.white, "bg");
            bg.rectTransform.Fill(0, 0, 1, 1, 16, 16, 16, 0);
            bg.raycastTarget = true;

            // üs canları
            var hpRow = UI.Node(panel, "hp").Fill(0, 1, 1, 1, 40, -90, 40, 20);
            myHp = Bar(hpRow, 0, .46f, Art.Hex("#3EA6FF"));
            enemyHp = Bar(hpRow, .54f, 1, Art.Hex("#FF5A4E"));
            ageText = UI.Txt(hpRow, "", 26, Color.white, TextAnchor.LowerLeft);
            ageText.rectTransform.Fill(0, 0, .5f, 1, 0, 38, 0, -30);
            enemyAgeText = UI.Txt(hpRow, "", 26, Color.white, TextAnchor.LowerRight);
            enemyAgeText.rectTransform.Fill(.5f, 0, 1, 1, 0, 38, 0, -30);

            goldText = UI.Stroke(UI.Txt(panel, "", 44, UI.Sun, TextAnchor.MiddleLeft), new Color(0, 0, 0, .4f), 3);
            goldText.rectTransform.Fill(0, 1, 1, 1, 50, -150, 50, 96);

            var row = UI.Node(panel, "units").Fill(0, 0, 1, 1, 40, 250, 40, 160);
            var hl = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 14; hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = hl.childForceExpandHeight = true;
            for (int i = 0; i < AgeWarSim.Kinds; i++)
            {
                int ii = i;
                var b = UI.Btn(row, Art.Ui(UnitColor[i], "button_rectangle_depth_gradient"), null, 0, Color.white, () => { if (sim.Buy(ii)) Sfx.Play("select", .6f, 1.1f + ii * .1f); else Sfx.Play("bump", .4f); });
                unitBtns[i] = b;
                unitIcons[i] = UI.Img(b.transform, null, Color.white, "icon");
                unitIcons[i].rectTransform.Fill(0, 0, 1, 1, 30, 70, 30, 20);
                unitTexts[i] = UI.Txt(b.transform, "", 28, i == 3 ? UI.Ink : Color.white, TextAnchor.LowerCenter);
                unitTexts[i].rectTransform.Fill(0, 0, 1, 1, 6, 20, 6, 0);
                unitTexts[i].resizeTextForBestFit = true; unitTexts[i].resizeTextMinSize = 18; unitTexts[i].resizeTextMaxSize = 28;
                unitTexts[i].verticalOverflow = VerticalWrapMode.Truncate;   // best fit yalnızca taşma kesilince küçültür
            }

            // kule yuvaları: boşsa kur, eski çağdansa yenile, bu çağınsa iki dokunuşla sat
            var row3 = UI.Node(panel, "towers").Fill(0, 0, 1, 0, 40, 150, 40, -236);
            var hl3 = row3.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl3.spacing = 18; hl3.childControlWidth = hl3.childControlHeight = true; hl3.childForceExpandWidth = hl3.childForceExpandHeight = true;
            for (int i = 0; i < AgeWarSim.TowerSlots; i++)
            {
                int ii = i;
                towerBtns[i] = UI.Btn(row3, Art.Ui("Grey", "button_rectangle_depth_gradient"), null, 0, UI.Ink, () => TowerTap(ii));
                towerTexts[i] = UI.Txt(towerBtns[i].transform, "", 28, UI.Ink);
                towerTexts[i].rectTransform.Fill(0, 0, 1, 1, 10, 16, 10, 4);
                towerTexts[i].resizeTextForBestFit = true; towerTexts[i].resizeTextMinSize = 18; towerTexts[i].resizeTextMaxSize = 28;
                towerTexts[i].verticalOverflow = VerticalWrapMode.Truncate;   // best fit yalnızca taşma kesilince küçültür
            }

            var row2 = UI.Node(panel, "actions").Fill(0, 0, 1, 0, 40, 30, 40, -136);
            var hl2 = row2.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl2.spacing = 18; hl2.childControlWidth = hl2.childControlHeight = true; hl2.childForceExpandWidth = hl2.childForceExpandHeight = true;
            evoBtn = UI.Btn(row2, Art.Ui("Yellow", "button_rectangle_depth_gradient"), null, 0, UI.Ink, () => { if (!sim.Evolve()) Toast.Show("Çağ atlamak için daha çok tecrübe topla."); else BuildBase(playerBase, sim.age, false); });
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
            App.I.Fx.Burst(v.body.transform.position, u.side == 0 ? Art.Hex("#3EA6FF") : Art.Hex("#FF5A4E"), 10, 4f, .2f, -10f, .5f);
            if (u.side == 1) { Sfx.Play("coin", .25f, 1.3f); }
            Destroy(v.body.gameObject); Destroy(v.bar.gameObject); Destroy(v.barBg.gameObject);
            views.Remove(u);
        }

        void OnHit(Unit from, Unit to)
        {
            if (from != null && from.def.range > 6 && views.TryGetValue(from, out var fv))
            {
                Vector3 dst = to != null && views.TryGetValue(to, out var tv) ? tv.body.transform.position : new Vector3(X(from.side == 0 ? AgeWarSim.Length - 3 : 3), groundY + 1, 0);
                App.I.Fx.Burst(Vector3.Lerp(fv.body.transform.position, dst, .5f), Color.white, 2, 2f, .12f, 0, .2f);
            }
            if (to == null) App.I.Shake(.08f);
        }

        void OnTowerShot(Tower tw, Unit target)
        {
            if (!views.TryGetValue(target, out var v)) return;
            var c = new[] { Art.Hex("#B0B8C8"), Art.Hex("#FFE27A"), Art.Hex("#FF8A3D"), Art.Hex("#7CF7FF") }[tw.age];
            App.I.Fx.Burst(v.body.transform.position, c, 6, 3f, .16f, -6f, .35f);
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
            for (int i = 0; i < sellArmed.Length; i++) sellArmed[i] = Mathf.Max(0, sellArmed[i] - dt);
            CounterHint(dt);
            Refresh(false);
            float unitH = 1.25f;
            foreach (var u in sim.units)
            {
                if (!views.TryGetValue(u, out var v))
                {
                    var body = RoadKit.Sr(root, "u", null, 20);
                    var barBg = RoadKit.Sr(root, "hpbg", Art.Pixel(), 21);
                    barBg.color = new Color(0, 0, 0, .55f);
                    var bar = RoadKit.Sr(root, "hp", Art.Pixel(), 22);
                    bar.color = u.side == 0 ? Art.Hex("#5FD3FF") : Art.Hex("#FF6A5E");
                    v = (body, bar, barBg);
                    views[u] = v;
                }
                bool walk = Mathf.Sin(t * 10 + u.x) > 0;
                var es = EnemySprites[u.age][u.kind];
                Sprite spr = u.side == 0
                    ? Art.Char("character_" + PlayerColor[u.age] + (walk ? "_walk_a" : "_walk_b"))
                    : Art.Enemy(walk ? es.a : es.b);
                v.body.sprite = spr;
                float scale = UnitScale[u.kind] * unitH / Mathf.Max(.01f, spr.bounds.size.y);
                v.body.transform.localScale = new Vector3(u.side == 0 ? scale : -scale, scale, 1);
                float h = spr.bounds.size.y * scale;
                v.body.transform.position = new Vector3(X(u.x), groundY + h / 2 + (u.hit > 0 ? .08f : 0), -u.x * 0.001f);
                v.body.color = u.hit > 0 ? new Color(1, .6f, .6f) : Color.white;
                float bw = .9f, frac = Mathf.Clamp01(u.hp / (float)u.maxHp), ps = Art.Pixel().bounds.size.x;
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
            int ef = sim.Population(1) >= 3 ? sim.Focus(1) : -1;
            if (ef < 0 || ef == hintedFocus || hintCd > 0) return;
            hintedFocus = ef;
            hintCd = 12;
            Toast.Show("Düşman çok " + AgeWarSim.Groups[ef] + " yolluyor: " + AgeWarSim.Groups[AgeWarSim.CounterOf(ef)] + " gönder!");
        }

        void Refresh(bool snap)
        {
            if (shownAge != sim.age) { shownAge = sim.age; BuildBase(playerBase, sim.age, false); }
            if (shownEnemyAge != sim.enemyAge) { shownEnemyAge = sim.enemyAge; BuildBase(enemyBase, sim.enemyAge, true); }
            myHp.Fill(0, 0, Mathf.Clamp01(sim.baseHp / AgeWarSim.BaseHp), 1);
            enemyHp.Fill(1 - Mathf.Clamp01(sim.enemyBaseHp / sim.enemyBaseMax), 0, 1, 1);
            ageText.text = "Sen: " + AgeWarSim.Ages[sim.age];
            enemyAgeText.text = "Düşman: " + AgeWarSim.Ages[sim.enemyAge];
            goldText.text = Mathf.FloorToInt(sim.gold) + " altın  ·  asker " + sim.Population(0) + "/" + AgeWarSim.MaxPop;
            for (int i = 0; i < AgeWarSim.Kinds; i++)
            {
                var d = AgeWarSim.Units[sim.age][i];
                unitTexts[i].text = d.name + " · " + d.cost;
                unitIcons[i].sprite = Art.Char("character_" + PlayerColor[sim.age] + (i == 1 ? "_jump" : i == 2 ? "_idle" : i == 3 ? "_climb_a" : "_front"));
                unitIcons[i].preserveAspect = true;
                unitBtns[i].GetComponent<Image>().color = sim.CanBuy(i) ? Color.white : new Color(.6f, .6f, .6f, 1);
            }
            for (int i = 0; i < AgeWarSim.TowerSlots; i++)
            {
                var tw = sim.towers[0][i];
                bool current = tw != null && tw.age >= sim.age;
                string label = current
                    ? (sellArmed[i] > 0 ? "Sat? +" + AgeWarSim.Refund(tw) : tw.def.name + " · sat")
                    : (tw == null ? "Kule kur: " : "Yenile: ") + AgeWarSim.Towers[sim.age].name + " · " + sim.TowerCostFor(i);
                towerTexts[i].text = label;
                towerBtns[i].GetComponent<Image>().sprite = Art.Ui(current ? (sellArmed[i] > 0 ? "Red" : "Green") : "Grey", "button_rectangle_depth_gradient");
                towerBtns[i].GetComponent<Image>().color = current || sim.CanBuildTower(i) ? Color.white : new Color(.75f, .75f, .75f, 1);
            }

            evoFill.Fill(0, 0, sim.EvolveProgress, 1);
            evoFill.offsetMin = new Vector2(8, 14); evoFill.offsetMax = new Vector2(-8, -8);
            evoText.text = sim.age >= AgeWarSim.Ages.Length - 1 ? "Son çağ!" : sim.CanEvolve ? "ÇAĞ ATLA!" : "Tecrübe " + Mathf.RoundToInt(sim.EvolveProgress * 100) + "%";
            var br = evoBtn.GetComponent<Breathe>();
            if (sim.CanEvolve && br == null) evoBtn.gameObject.AddComponent<Breathe>(); else if (!sim.CanEvolve && br != null) Destroy(br);
            float sp = 1 - sim.specialCd / AgeWarSim.SpecialCooldown;
            specialFill.Fill(0, 0, sp, 1);
            specialFill.offsetMin = new Vector2(8, 14); specialFill.offsetMax = new Vector2(-8, -8);
            specialText.text = sim.SpecialReady ? AgeWarSim.Specials[sim.age] : Mathf.CeilToInt(sim.specialCd) + " sn";
        }
    }
}
