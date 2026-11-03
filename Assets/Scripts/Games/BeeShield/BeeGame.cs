using System.Collections.Generic;
using UnityEngine;

namespace RO.Bee
{
    /// Arı Kalkanı'nın görünümü ve girdisi. Kurallar BeeSim'de.
    /// Mantıksal dünya 400×600 (y aşağı); Wp() ile dünya koordinatına çevrilir.
    public class BeeGame : MonoBehaviour, IMiniGame, IRevivable
    {
        BeeSim sim;
        BossBadge boss;
        Transform root;
        Hud hud;
        RectTransform tip;
        float k, t, lastHitSfx;
        Vector2 org;
        bool drawing;
        LineRenderer ink, inkHi, guide;
        readonly List<(LineRenderer, LineRenderer)> inks = new List<(LineRenderer, LineRenderer)>();
        RectTransform drawBar;

        /// İlk çizgiden sonra: Sil (baştan çiz) ve Başla (arıları sal). Mürekkep kaldıkça yeni çizgi eklenebilir.
        void ShowDrawButtons()
        {
            if (drawBar || sim.state != BeeState.Draw || !sim.HasLine) return;
            drawBar = UI.Node(hud.root, "drawBar");
            drawBar.At(.5f, 0, .5f, 0, 0, 170, 760, 130);
            var hl = drawBar.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            hl.spacing = 30; hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = hl.childForceExpandHeight = true;
            UI.Btn(drawBar, Art.Ui("Grey", "button_rectangle_depth_gradient"), "Sil", 48, UI.Ink, () => { sim.ClearInk(); Destroy(drawBar.gameObject); });
            UI.Btn(drawBar, Art.Ui("Green", "button_rectangle_depth_gradient"), "Başla", 48, UI.Ink, () => sim.StartDefense());
            if (tip) tip.gameObject.SetActive(false);
        }
        SpriteRenderer hero;
        readonly List<SpriteRenderer> bees = new List<SpriteRenderer>();
        readonly List<Transform> hives = new List<Transform>();
        Material lineMat;

        Vector3 Wp(Vector2 p) => new Vector3(org.x + p.x * k, org.y - p.y * k, 0);
        Vector2 Lp(Vector3 w) => new Vector2((w.x - org.x) / k, (org.y - w.y) / k);

        public void Begin(int level)
        {
            sim = new BeeSim(level, BeeLevels.All[level], Random.Range(1, int.MaxValue));
            sim.Won += () => { Sfx.Play("jump-high", 0.7f); App.I.Win("bee", sim.level, BeeLevels.Count, "Kurtardın!", "Arılar kalkanı geçemedi.", 40, sim.Stars); };
            sim.Lost += msg => App.I.Lose(msg);
            sim.LineBroken += () => { App.I.Shake(.7f); Sfx.Play("hurt", .9f, .7f); Toast.Show("Kalkan kırıldı!"); };
            sim.Started += () => { if (drawBar) Destroy(drawBar.gameObject); if (tip) tip.gameObject.SetActive(false); if (guide) guide.enabled = false; Sfx.Play("magic", 0.5f, 1.3f); };
            sim.LineHit += p =>
            {
                App.I.Fx.Burst(Wp(p), Art.Hex("#FFF2A8"), 3, k * 120, k * 6, -k * 300, 0.25f);
                if (t - lastHitSfx > 0.07f) { lastHitSfx = t; Sfx.Play("bump", 0.18f, Random.Range(1.5f, 2f)); }
            };

            App.I.SetBackground(Theme.Get(level).sky, Color.Lerp(Theme.Get(level).sky, Color.white, 0.2f));
            hud = App.I.ShowHud("Arı Kalkanı · Bölüm " + (level + 1), "Çizgiler çiz, kahramanı koru. Hazır olunca Başla.");
            if (BossView.IsGiant(level)) boss = BossBadge.Show(hud, level);
            tip = App.I.ShowTip(hud, "Kahramanı korumak için çiz!");
            root = new GameObject("BeeWorld").transform;
            root.SetParent(App.I.World, false);

            var area = App.I.GameArea();
            k = Mathf.Min(area.width / 400f, area.height / 600f);
            org = new Vector2(area.center.x - 200 * k, area.center.y + 300 * k);
            lineMat = new Material(Shader.Find("Sprites/Default"));
            Build();
            UpdateHud();
        }

        public bool CanRevive => sim != null && sim.CanRevive;
        public void Revive() => sim.Revive();

        public void Stop()
        {
            if (root) Destroy(root.gameObject);
            if (lineMat) Destroy(lineMat);
            Destroy(gameObject);
        }

        // ------------------------------------------------------------ sahne

        void Build()
        {
            var L = sim.L;
            var cam = App.I.Cam;
            float camW = cam.orthographicSize * 2 * cam.aspect;

            // uzaktaki tepeler ve ağaçlar (ekran genişliğinde)
            var th = Theme.Get(sim.level);
            var trees = RoadKit.Sr(root, "trees", Art.Bg(th.backdrop), -90);
            float tsx = camW * 1.05f / trees.sprite.bounds.size.x;
            trees.transform.localScale = Vector3.one * tsx;
            trees.transform.position = new Vector3(0, Wp(new Vector2(0, BeeSim.Ground)).y + trees.sprite.bounds.size.y * tsx * 0.42f, 0);
            // manzaranın kendi açık gökyüzü, dünyanın gökyüzü rengine yumuşakça karışsın
            var sky = th.sky;
            var veil = RoadKit.Sr(root, "skyveil", Art.Gradient("beeveil" + ColorUtility.ToHtmlStringRGB(sky), sky, new Color(sky.r, sky.g, sky.b, 0)), -89);
            float th2 = trees.sprite.bounds.size.y * tsx;
            var vs = veil.sprite.bounds.size;
            veil.transform.localScale = new Vector3(camW * 1.1f / vs.x, th2 * 0.62f / vs.y, 1);
            veil.transform.position = new Vector3(0, trees.transform.position.y + th2 * 0.5f - th2 * 0.31f, 0);

            // zemin: çimenli üst sıra + toprak, ekranın iki kenarına kadar
            float tile = 20 * k;
            int nx = Mathf.CeilToInt(camW / tile) + 2;
            float x0 = -nx * tile / 2;
            for (int i = 0; i < nx; i++)
            for (int j = 0; j < 6; j++)
            {
                var s = RoadKit.Sr(root, "ground", Art.Tile(th.terrain + (j == 0 ? "_top" : "_center")), 5);
                s.transform.localScale = Vector3.one * tile * 1.01f;
                s.transform.position = new Vector3(x0 + (i + .5f) * tile, Wp(new Vector2(0, BeeSim.Ground)).y - (j + .5f) * tile, 0);
            }

            // platformlar
            foreach (var r in L.plats)
            {
                int n = Mathf.Max(1, Mathf.RoundToInt(r.width / 20));
                float tw = r.width / n;
                for (int i = 0; i < n; i++)
                {
                    string hz = th.terrain.Replace("_block", "_horizontal");
                    string nm = hz + (n == 1 ? "_middle" : i == 0 ? "_left" : i == n - 1 ? "_right" : "_middle");
                    var s = RoadKit.Sr(root, "plat", Art.Tile(nm), 6);
                    s.transform.localScale = new Vector3(tw * k * 1.01f, r.height * k * 1.15f, 1);
                    s.transform.position = Wp(new Vector2(r.x + (i + .5f) * tw, r.y + r.height / 2));
                }
            }

            // kovanlar: tepeden sarkan dal + petek
            foreach (var hv in L.hives)
            {
                var branch = RoadKit.Sr(root, "branch", Art.Pixel(), 7);
                branch.color = Art.Hex("#6B4423");
                var top = Wp(new Vector2(hv.x, -30));
                var bottom = Wp(hv) + new Vector3(0, 20 * k, 0);
                branch.transform.position = (top + bottom) / 2;
                branch.transform.localScale = new Vector3(4 * k, Mathf.Abs(top.y - bottom.y), 1);
                var leaf = RoadKit.Sr(root, "leaf", Art.Tile("grass"), 8);
                leaf.transform.localScale = Vector3.one * 26 * k;
                leaf.transform.position = Wp(hv + new Vector2(10, -34));
                var h = RoadKit.Sr(root, "hive", Art.Hive(), 9);
                h.transform.localScale = Vector3.one * 62 * k;
                h.transform.position = Wp(hv);
                hives.Add(h.transform);
            }

            // kahraman
            hero = RoadKit.Sr(root, "hero", Art.Char(Town.TownPerks.Hero("front")), 20);
            hero.transform.localScale = Vector3.one * 44 * k;

            // çizgi: koyu gövde + açık parıltı
            ink = MakeLine("ink", Art.Hex("#22243A"), 10 * k, 30);
            inkHi = MakeLine("inkHi", Art.Hex("#6E74B8"), 3.5f * k, 31);

            // ilk bölümde noktalı rehber kubbe
            if (sim.level == 0)
            {
                guide = MakeLine("guide", new Color(1, 1, 1, 0.75f), 5 * k, 29);
                guide.textureMode = LineTextureMode.Tile;
                var pts = new List<Vector3>();
                for (int i = 0; i <= 30; i++)
                {
                    float a = Mathf.PI * i / 30f;
                    pts.Add(Wp(new Vector2(sim.L.hero.x + 70 * Mathf.Cos(a), sim.L.hero.y - 70 * Mathf.Sin(a))));
                }
                guide.positionCount = pts.Count;
                guide.SetPositions(pts.ToArray());
            }
        }

        LineRenderer MakeLine(string name, Color c, float width, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.material = lineMat;
            lr.startColor = lr.endColor = c;
            lr.startWidth = lr.endWidth = width;
            lr.numCapVertices = 6;
            lr.numCornerVertices = 4;
            lr.useWorldSpace = true;
            lr.sortingOrder = order;
            lr.positionCount = 0;
            return lr;
        }

        // ------------------------------------------------------------ döngü

        void Update()
        {
            if (sim == null) return;
            float dt = Mathf.Min(Time.deltaTime, 1 / 30f);
            t += dt;

            if (sim.state == BeeState.Draw)
            {
                if (Input.GetMouseButtonDown(0) && !App.I.PointerOverUI()) drawing = true;
                if (drawing && Input.GetMouseButton(0))
                {
                    int before = sim.pts.Count;
                    sim.AddPoint(Lp(App.I.Cam.ScreenToWorldPoint(Input.mousePosition)));
                    if (sim.pts.Count != before && sim.pts.Count % 3 == 0) Sfx.Play("select", 0.12f, 1.6f + sim.inkUsed / sim.L.ink);
                }
                if (drawing && Input.GetMouseButtonUp(0)) { drawing = false; sim.BreakStroke(); ShowDrawButtons(); }
            }

            sim.Step(dt);
            Render();
            UpdateHud();
        }

        void UpdateHud()
        {
            if (sim.state == BeeState.Draw) hud.SetCounter("Mürekkep", sim.InkLeft / sim.L.ink);
            else if (sim.shieldMax > 0) hud.SetCounter("Dayan " + Mathf.Max(0, Mathf.CeilToInt(sim.timer)) + " sn · Kalkan", sim.ShieldFrac);
            else hud.SetCounter("Dayan " + Mathf.Max(0, Mathf.CeilToInt(sim.timer)) + " sn", Mathf.Clamp01(1 - sim.timer / sim.L.time));
            if (boss && sim.state != BeeState.Draw) boss.SetHp(sim.timer / sim.L.time);
        }

        void Render()
        {
            // çizgiler: her çizgiye bir çift LineRenderer
            while (inks.Count < sim.strokes.Count)
            {
                var a = inks.Count == 0 ? ink : Instantiate(ink, ink.transform.parent);
                var b = inks.Count == 0 ? inkHi : Instantiate(inkHi, inkHi.transform.parent);
                a.positionCount = b.positionCount = 0;
                inks.Add((a, b));
            }
            for (int s = 0; s < inks.Count; s++)
            {
                var st = s < sim.strokes.Count ? sim.strokes[s] : null;
                int n = st == null ? 0 : st.Count;
                var (a, b) = inks[s];
                if (a.positionCount == n) continue;
                a.positionCount = b.positionCount = n;
                for (int i = 0; i < n; i++)
                {
                    var p = Wp(st[i]);
                    a.SetPosition(i, p);
                    b.SetPosition(i, p + new Vector3(-1.2f * k, 1.2f * k, 0));
                }
            }
            // savunmada kalkan aşındıkça çizgi kızarır, kırılınca kaybolur
            if (sim.state != BeeState.Draw && sim.shieldMax > 0)
            {
                var sc = sim.broken ? Color.clear : Color.Lerp(Art.Hex("#E8402A"), Art.Hex("#22243A"), Mathf.Clamp01(sim.ShieldFrac * 2f));
                foreach (var (ia, ib) in inks) { ia.startColor = ia.endColor = sc; ib.enabled = !sim.broken; }
            }
            // mürekkep azaldıkça çizilen çizgi kızarır: "az kaldı" uyarısı
            if (sim.state == BeeState.Draw && inks.Count > 0)
            {
                float left = sim.InkLeft / sim.L.ink;
                var col = Color.Lerp(Art.Hex("#C8302A"), Art.Hex("#22243A"), Mathf.Clamp01(left * 4f));
                var (cur, _) = inks[inks.Count - 1];
                cur.startColor = cur.endColor = col;
            }
            if (guide && guide.enabled) guide.startColor = guide.endColor = new Color(1, 1, 1, 0.35f + Mathf.Sin(t * 4) * 0.25f);

            // kahraman: çizerken bekler, savunmada çömelir, kazanınca zıplar, kaybedince sendeler
            string spr = Town.TownPerks.Hero("front");
            float bob = Mathf.Sin(t * 3f) * 0.6f;
            if (sim.state == BeeState.Defend) { spr = Town.TownPerks.Hero("duck"); bob = Mathf.Sin(t * 30f) * 0.5f; }
            else if (sim.state == BeeState.End)
            {
                bool won = sim.timer <= 0;
                spr = won ? Town.TownPerks.Hero("jump") : Town.TownPerks.Hero("hit");
                bob = won ? Mathf.Abs(Mathf.Sin(t * 9f)) * 14f : 0;
            }
            hero.sprite = Art.Char(spr);
            var foot = Wp(sim.L.hero);
            hero.transform.position = foot + new Vector3(0, hero.sprite.bounds.extents.y * 44 * k * 0.98f + bob * k, 0);

            // kovanlar hafifçe sallanır, savunmada daha çok
            float sway = sim.state == BeeState.Defend ? 6f : 2f;
            for (int i = 0; i < hives.Count; i++) hives[i].localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * 3 + i) * sway);

            // arılar
            while (bees.Count < sim.bees.Count)
            {
                var b = RoadKit.Sr(root, "bee", Art.Enemy("bee_a"), 40);
                b.transform.localScale = Vector3.one * 26 * k;
                bees.Add(b);
            }
            for (int i = 0; i < bees.Count; i++)
            {
                var sr = bees[i];
                // reklamla devamda arılar kovana kaçar: fazla görüntüler gizlenir
                sr.enabled = i < sim.bees.Count;
                if (!sr.enabled) continue;
                var b = sim.bees[i];
                sr.sprite = Art.Enemy(Mathf.Sin(t * 50 + b.ph) > 0 ? "bee_a" : "bee_b");
                sr.flipX = b.v.x > 0;
                sr.transform.position = Wp(b.p);
                sr.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Clamp(-b.v.y * 0.08f, -25, 25) * (b.v.x > 0 ? -1 : 1));
            }
        }
    }
}
