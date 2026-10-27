using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RO.Sort
{
    /// Renkli Su'nun görünümü: maskeli cam tüpler, eğilerek dökme, baloncuk ve sıçrama, tıpa ve kutlama.
    /// Kurallar SortSim'de.
    public class SortGame : MonoBehaviour, IMiniGame
    {
        public static readonly Color[] Colors =
        {
            // birbirine en uzak 12 renk: yakın tonlar (mavi/turkuaz, yeşil/açık yeşil, kırmızı/pembe) ayrıştırıldı
            Art.Hex("#E8323C"), Art.Hex("#2F6BFF"), Art.Hex("#FFD23F"), Art.Hex("#27C24C"), Art.Hex("#9B4DFF"),
            Art.Hex("#FF8A1E"), Art.Hex("#1ED6E6"), Art.Hex("#FF5FC8"), Art.Hex("#8A5A3C"), Art.Hex("#C6F03A"),
            Art.Hex("#2A2D3A"), Art.Hex("#F2F4F8"),
        };
        const float Lh = 0.72f, TubeH = 3.6f; // tüp yerel biriminde bir katmanın yüksekliği ve tüp boyu

        int level, sel = -1, hintsLeft = 3;
        SortSim sim;
        BossBadge boss;
        Transform root;
        Hud hud;
        float tw, t;
        Button undoBtn, tubeBtn, hintBtn;
        Text hintCount;
        readonly List<TubeView> views = new List<TubeView>();
        readonly List<Vector3> homes = new List<Vector3>();
        SpriteRenderer stream;
        Pour pour;
        (int s, int d) hint = (-1, -1);

        class TubeView
        {
            public Transform root;
            public SpriteMask mask;
            public SpriteRenderer glass, lip, cork, glow;
            public readonly List<SpriteRenderer> segs = new List<SpriteRenderer>();
            public SpriteRenderer surface;
            public readonly List<(SpriteRenderer sr, float y, float x, float v)> bubbles = new List<(SpriteRenderer, float, float, float)>();
            public float lift, wobble, corkT = -1;
            public int order;
        }

        class Pour { public int s, d, color, n; public float p; public bool splashed; }

        // ------------------------------------------------------------ yaşam döngüsü

        public void Begin(int lvl)
        {
            level = lvl;
            sim = SortSim.Create(lvl);
            hintsLeft = 3 + Town.TownPerks.Now.ExtraHints;   // Değirmen: bedava ipucu
            // gizli katmanlar (11. bölümden): üstteki renk grubunun altı "?" görünür, üstü boşalınca açılır
            hidden.Clear();
            foreach (var tb in sim.tubes) hidden.Add(lvl >= HiddenFrom ? TopRunStart(tb) : 0);
            App.I.SetBackground(Art.Hex("#5B4BD6"), Art.Hex("#1B1F6E"));
            hud = App.I.ShowHud("Renkli Su · Bölüm " + (lvl + 1), lvl >= HiddenFrom ? "Mor katmanlar gizli: üstünü boşaltınca rengi açılır." : "Bir tüpe dokun, sonra dökeceğin tüpe dokun.");
            if (BossView.IsGiant(lvl)) boss = BossBadge.Show(hud, lvl);
            BuildButtons();
            root = new GameObject("SortWorld").transform;
            root.SetParent(App.I.World, false);
            Scenery.Backdrop(root, Theme.Get(lvl), new Color(0.12f, 0.08f, 0.38f, 0.45f));
            BuildDecor();
            stream = RoadKit.Sr(root, "stream", Art.Pixel(), 950);
            stream.enabled = false;
            Rebuild();
            UpdateHud();
        }

        public void Stop()
        {
            if (root) Destroy(root.gameObject);
            Destroy(gameObject);
        }

        void BuildButtons()
        {
            var bar = UI.Node(hud.root, "SortButtons").Fill(0, 0, 1, 0, 40, 36, 40, -180);
            var hl = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 24;
            hl.childControlWidth = hl.childControlHeight = true;
            hl.childForceExpandWidth = hl.childForceExpandHeight = true;
            undoBtn = UI.Btn(bar, Art.Ui("Blue", "button_rectangle_depth_gradient"), "Geri al", 46, Color.white, Undo);
            hintBtn = UI.Btn(bar, Art.Ui("Green", "button_rectangle_depth_gradient"), "İpucu", 46, UI.Ink, ShowHint);
            var badge = UI.Img(hintBtn.transform, Art.RoundRect("badge", 64, 64, 32, UI.Red, Art.Hex("#C8302A"), Color.white, 4), Color.white, "badge");
            badge.rectTransform.At(1, 1, .5f, .5f, -14, -10, 64, 64);
            hintCount = UI.Txt(badge.transform, hintsLeft.ToString(), 36, Color.white);
            hintCount.rectTransform.Fill(0, 0, 1, 1, 0, 2, 0, 0);
            tubeBtn = UI.Btn(bar, Art.Ui("Yellow", "button_rectangle_depth_gradient"), "+1 Tüp", 46, UI.Ink, AddTube);
        }

        void BuildDecor()
        {
            // arkada yavaşça süzülen yumuşak ışık lekeleri
            var rnd = new System.Random(level * 7 + 1);
            var cam = App.I.Cam;
            float h = cam.orthographicSize * 2, w = h * cam.aspect;
            for (int i = 0; i < 9; i++)
            {
                var d = RoadKit.Sr(root, "bokeh", Art.Dot(), -100);
                float s = 2f + (float)rnd.NextDouble() * 4f;
                d.transform.localScale = Vector3.one * s;
                d.transform.position = new Vector3(((float)rnd.NextDouble() - .5f) * w, ((float)rnd.NextDouble() - .5f) * h, 0);
                d.color = new Color(1, 1, 1, 0.04f + (float)rnd.NextDouble() * 0.05f);
            }
        }

        // ------------------------------------------------------------ tüpler

        void Rebuild()
        {
            foreach (var v in views) Destroy(v.root.gameObject);
            views.Clear();
            homes.Clear();

            var area = App.I.GameArea(220);
            int n = sim.tubes.Count, rows = n > 10 ? 3 : n > 6 ? 2 : 1, per = Mathf.CeilToInt(n / (float)rows);
            tw = Mathf.Min(area.width / (per * 1.75f + 0.3f), area.height / (rows * (TubeH + 1.6f) + 0.4f));
            float rowH = (TubeH + 1.6f) * tw;
            float top = area.center.y + rows * rowH / 2f - 0.9f * tw;
            for (int i = 0; i < n; i++)
            {
                int r = i / per, c = i % per, inRow = Mathf.Min(per, n - r * per);
                float gap = (area.width - inRow * tw) / (inRow + 1);
                homes.Add(new Vector3(area.xMin + gap + c * (tw + gap) + tw / 2f, top - r * rowH, 0));
                views.Add(MakeTube(i));
            }
            Layout(true);
        }

        TubeView MakeTube(int i)
        {
            var v = new TubeView { root = new GameObject("tube" + i).transform, order = (i + 1) * 10 };
            v.root.SetParent(root, false);
            v.root.localScale = Vector3.one * tw;
            v.glow = RoadKit.Sr(v.root, "glow", Art.Dot(), v.order - 1);
            v.glow.transform.localPosition = new Vector3(0, -TubeH / 2, 0);
            v.glow.transform.localScale = new Vector3(2.2f, 5.2f, 1);
            v.glow.color = new Color(1, 1, 1, 0);
            v.mask = new GameObject("mask").AddComponent<SpriteMask>();
            v.mask.transform.SetParent(v.root, false);
            v.mask.sprite = Art.TubeMask();
            v.mask.isCustomRangeActive = true;
            v.glass = RoadKit.Sr(v.root, "glass", Art.TubeGlass(), v.order + 6);
            v.lip = RoadKit.Sr(v.root, "lip", Art.RoundRect("lip", 96, 32, 16, Color.white, Art.Hex("#D6DEF5"), Art.Hex("#8C97BD"), 3, 100), v.order + 7);
            v.lip.transform.localScale = new Vector3(1.3f, 0.6f, 1) / 0.96f;
            v.lip.transform.localPosition = new Vector3(0, -0.04f, 0);
            v.surface = RoadKit.Sr(v.root, "surface", Art.Pixel(), v.order + 3);
            v.surface.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
            v.cork = RoadKit.Sr(v.root, "cork", Art.RoundRect("cork", 96, 64, 18, Art.Hex("#E3A86A"), Art.Hex("#A8682F"), Art.Hex("#5A3412"), 4, 100), v.order + 8);
            v.cork.transform.localScale = new Vector3(1.0f, 0.55f, 1) / 0.64f * 0.64f;
            v.cork.enabled = false;
            SetOrder(v, v.order);
            return v;
        }

        void SetOrder(TubeView v, int o)
        {
            v.mask.backSortingOrder = o;
            v.mask.frontSortingOrder = o + 5;
            foreach (var s in v.segs) s.sortingOrder = o + 2;
            v.surface.sortingOrder = o + 3;
            foreach (var b in v.bubbles) b.sr.sortingOrder = o + 4;
            v.glass.sortingOrder = o + 6;
            v.lip.sortingOrder = o + 7;
            v.cork.sortingOrder = o + 8;
            v.glow.sortingOrder = o - 1;
        }

        SpriteRenderer Seg(TubeView v, int k)
        {
            while (v.segs.Count <= k)
            {
                var s = RoadKit.Sr(v.root, "seg", Art.LiquidSeg(), v.order + 2);
                s.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
                v.segs.Add(s);
            }
            return v.segs[k];
        }

        /// Tüpün içini çizer. add/remove: dökme sırasında kesirli miktarlar.
        public const int HiddenFrom = 10;
        readonly List<int> hidden = new List<int>();
        static readonly Color HiddenCol = Art.Hex("#6B5FA8"), HiddenCol2 = Art.Hex("#5A4F94");

        static int TopRunStart(List<int> tb)
        {
            int k = tb.Count - 1;
            while (k > 0 && tb[k - 1] == tb[k]) k--;
            return Mathf.Max(0, k);
        }

        /// Her karede: üstü açılan gizli katmanlar görünür olur (bir kez açılan bir daha gizlenmez).
        void RevealHidden()
        {
            while (hidden.Count < sim.tubes.Count) hidden.Add(0);
            for (int i = 0; i < sim.tubes.Count; i++)
            {
                var tb = sim.tubes[i];
                int h = Mathf.Min(hidden[i], tb.Count == 0 ? 0 : TopRunStart(tb));
                if (h < hidden[i] && pour == null) { hidden[i] = h; Sfx.Play("select", 0.4f, 1.8f); }
            }
        }

        void DrawLiquid(TubeView v, List<int> tube, float remove, int addColor, float add, bool fromMouth, int hid = 0)
        {
            var parts = new List<(int c, float h)>();
            for (int ci = 0; ci < tube.Count; ci++)
            {
                int c = ci < hid ? -2 - ci : tube[ci];   // gizli birimler birleşmesin: her biri ayrı katman
                if (parts.Count > 0 && parts[parts.Count - 1].c == c) parts[parts.Count - 1] = (c, parts[parts.Count - 1].h + 1);
                else parts.Add((c, 1));
            }
            while (remove > 1e-4f && parts.Count > 0)
            {
                var last = parts[parts.Count - 1];
                float m = Mathf.Min(remove, last.h);
                remove -= m;
                if (last.h - m <= 1e-4f) parts.RemoveAt(parts.Count - 1);
                else parts[parts.Count - 1] = (last.c, last.h - m);
            }
            if (add > 1e-4f)
            {
                if (parts.Count > 0 && parts[parts.Count - 1].c == addColor) parts[parts.Count - 1] = (addColor, parts[parts.Count - 1].h + add);
                else parts.Add((addColor, add));
            }

            float total = 0;
            foreach (var p in parts) total += p.h;
            float y = fromMouth ? 0 : -TubeH; // yerel: 0 ağız, -3.6 dip
            for (int k = 0; k < parts.Count; k++)
            {
                var p = fromMouth ? parts[parts.Count - 1 - k] : parts[k];
                float hh = p.h * Lh;
                var s = Seg(v, k);
                s.enabled = true;
                s.color = p.c < 0 ? ((-p.c) % 2 == 0 ? HiddenCol : HiddenCol2) : Colors[p.c];
                float cy = fromMouth ? y - hh / 2 : y + hh / 2;
                s.transform.localPosition = new Vector3(0, cy, 0);
                s.transform.localScale = new Vector3(1.3f, hh + 0.01f, 1);
                y = fromMouth ? y - hh : y + hh;
            }
            for (int k = parts.Count; k < v.segs.Count; k++) v.segs[k].enabled = false;

            v.surface.enabled = parts.Count > 0 && !fromMouth;
            if (v.surface.enabled)
            {
                var top = parts[parts.Count - 1].c < 0 ? HiddenCol : Colors[parts[parts.Count - 1].c];
                v.surface.color = Color.Lerp(top, Color.white, 0.55f);
                float wave = Mathf.Sin(t * 6 + v.order) * 0.012f * (1 + v.wobble * 6);
                v.surface.transform.localPosition = new Vector3(0, -TubeH + total * Lh - 0.025f + wave, 0);
                v.surface.transform.localScale = new Vector3(1.3f, 0.06f, 1);
                v.surface.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * 9) * v.wobble * 12f);
            }
        }

        // ------------------------------------------------------------ girdi ve kurallar

        int HitTube(Vector3 w)
        {
            for (int i = 0; i < views.Count; i++)
            {
                var h = homes[i];
                if (Mathf.Abs(w.x - h.x) < tw * 0.85f && w.y < h.y + tw * 1.2f && w.y > h.y - TubeH * tw - tw * 0.3f) return i;
            }
            return -1;
        }

        void Update()
        {
            if (sim == null) return;
            t += Time.deltaTime;
            if (pour == null && !sim.Solved && Input.GetMouseButtonDown(0) && !App.I.PointerOverUI())
                Tap(HitTube(App.I.Cam.ScreenToWorldPoint(Input.mousePosition)));
            StepPour();
            Layout(false);
        }

        void Tap(int i)
        {
            if (i < 0) { sel = -1; return; }
            hint = (-1, -1);
            if (sel < 0)
            {
                if (sim.tubes[i].Count > 0 && !sim.IsComplete(i)) { sel = i; Sfx.Play("select", 0.5f, 1.2f); }
                else views[i].wobble = 1;
                return;
            }
            if (sel == i) { sel = -1; return; }
            int n = sim.PourAmount(sel, i);
            if (n > 0)
            {
                pour = new Pour { s = sel, d = i, color = sim.tubes[sel][sim.tubes[sel].Count - 1], n = n };
                SetOrder(views[sel], 900);
                sel = -1;
                Sfx.Play("jump", 0.5f, 1.3f);
            }
            else if (sim.tubes[i].Count > 0 && !sim.IsComplete(i)) { sel = i; views[i].wobble = 0.6f; Sfx.Play("select", 0.5f, 1.2f); }
            else { views[sel].wobble = 1; sel = -1; Sfx.Play("bump", 0.5f, 0.8f); }
        }

        void StepPour()
        {
            if (pour == null) return;
            pour.p += Time.deltaTime / 0.6f;
            if (pour.p >= 0.3f && !pour.splashed)
            {
                pour.splashed = true;
                Sfx.Play("gem", 0.45f, 0.8f + Random.value * 0.2f);
            }
            if (pour.p >= 1f)
            {
                var P = pour;
                pour = null;
                stream.enabled = false;
                sim.Pour(P.s, P.d);
                SetOrder(views[P.s], views[P.s].order);
                views[P.d].wobble = 1;
                Burble(views[P.d], 6);
                if (sim.IsComplete(P.d)) Complete(P.d);
                UpdateHud();
                if (sim.Solved) Win();
            }
        }

        void Complete(int i)
        {
            var v = views[i];
            v.corkT = 0;
            v.cork.enabled = true;
            var pos = homes[i];
            App.I.Fx.Burst(pos + new Vector3(0, tw * 0.3f, 0), Colors[sim.tubes[i][0]], 26, tw * 5f, tw * 0.25f, -tw * 14f, 0.9f);
            App.I.Fx.Burst(pos + new Vector3(0, tw * 0.3f, 0), Color.white, 10, tw * 4f, tw * 0.18f, -tw * 10f, 0.7f);
            Sfx.Play("magic", 0.6f, 1.2f);
        }

        void Win()
        {
            int colors = SortSim.LevelColors[level];
            // İpucu çözücüsü bölümleri renk başına ~3-4 hamlede bitiriyor; 3 yıldız bundan iyi oynamayı ister.
            int stars = sim.moves <= colors * 3 ? 3 : sim.moves <= colors * 4 + 2 ? 2 : 1;
            App.I.Win("sort", level, SortSim.Count, "Harika!", sim.moves + " hamlede çözdün.", 30, stars);
        }

        void Undo()
        {
            if (pour != null || sim.Solved) return;
            if (sim.Undo()) { sel = -1; hint = (-1, -1); foreach (var v in views) { v.cork.enabled = false; v.corkT = -1; } MarkComplete(); UpdateHud(); }
        }

        void AddTube()
        {
            if (pour != null || sim.Solved) return;
            if (sim.AddTube()) { sel = -1; hint = (-1, -1); Rebuild(); MarkComplete(); UpdateHud(); Sfx.Play("magic", 0.5f, 1.4f); }
        }

        public const int HintCost = 60;

        void ShowHint()
        {
            if (pour != null || sim.Solved) return;
            var h = sim.Hint();
            if (h.s < 0) { hud.SetCounter("Çıkış yok · Geri al", 0); return; }
            // bedava ipuçları bitince altınla: her biri HintCost altın
            if (hintsLeft <= 0)
            {
                if (Save.Coins < HintCost) { Toast.Show("İpucu için " + HintCost + " altın gerekiyor."); return; }
                Save.Coins -= HintCost;
                Sfx.Play("coin");
                Toast.Show("-" + HintCost + " altın · ipucu");
            }
            else hintsLeft--;
            hint = h;
            sel = -1;
            UpdateHud();
        }

        void MarkComplete()
        {
            for (int i = 0; i < views.Count; i++)
                if (sim.IsComplete(i)) { views[i].cork.enabled = true; views[i].corkT = 1; }
        }

        void UpdateHud()
        {
            int done = 0;
            for (int i = 0; i < sim.tubes.Count; i++) if (sim.IsComplete(i)) done++;
            hud.SetCounter("Hamle " + sim.moves, done / (float)SortSim.LevelColors[level]);
            if (boss) boss.SetHp(1 - done / (float)SortSim.LevelColors[level]);
            undoBtn.interactable = sim.CanUndo;
            undoBtn.GetComponent<Image>().color = sim.CanUndo ? Color.white : new Color(1, 1, 1, .45f);
            tubeBtn.interactable = !sim.extraUsed;
            tubeBtn.GetComponent<Image>().color = sim.extraUsed ? new Color(1, 1, 1, .45f) : Color.white;
            bool canHint = hintsLeft > 0 || Save.Coins >= HintCost;
            hintBtn.interactable = canHint;
            hintBtn.GetComponent<Image>().color = canHint ? Color.white : new Color(1, 1, 1, .45f);
            hintCount.text = hintsLeft > 0 ? hintsLeft.ToString() : HintCost.ToString();
        }

        void Burble(TubeView v, int n)
        {
            for (int k = 0; k < n; k++)
            {
                var b = RoadKit.Sr(v.root, "bubble", Art.RingOutline(), v.order + 4);
                b.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
                b.color = new Color(1, 1, 1, 0.7f);
                v.bubbles.Add((b, -TubeH + 0.2f + Random.value * 0.5f, Random.Range(-0.3f, 0.3f), 0.8f + Random.value * 1.2f));
            }
        }

        // ------------------------------------------------------------ çizim

        void Layout(bool snap)
        {
            float dt = Time.deltaTime;
            RevealHidden();
            for (int i = 0; i < views.Count; i++)
            {
                var v = views[i];
                var tube = sim.tubes[i];
                float targetLift = sel == i ? 0.75f : 0;
                v.lift = snap ? targetLift : Mathf.Lerp(v.lift, targetLift, dt * 14f);
                v.wobble = Mathf.Max(0, v.wobble - dt * 2.2f);

                Vector3 pos = homes[i] + new Vector3(0, v.lift * tw, 0);
                float ang = Mathf.Sin(t * 22f) * v.wobble * 6f;
                bool fromMouth = false;
                float remove = 0, add = 0;

                if (pour != null && pour.d == i) add = Mathf.Clamp01((pour.p - 0.3f) / 0.45f) * pour.n;
                if (pour != null && pour.s == i)
                {
                    var dp = homes[pour.d];
                    float side = Mathf.Sign(homes[i].x - dp.x);
                    if (side == 0) side = 1;
                    var mouth = new Vector3(dp.x + side * tw * 0.45f, dp.y + TubeH * tw * 0.16f, 0);
                    float q = pour.p < 0.25f ? pour.p / 0.25f : pour.p < 0.78f ? 1 : 1 - (pour.p - 0.78f) / 0.22f;
                    q = q < 0.5f ? 2 * q * q : 1 - Mathf.Pow(-2 * q + 2, 2) / 2;
                    pos = Vector3.Lerp(homes[i], mouth, q);
                    ang = side * 118f * q;
                    fromMouth = q > 0.55f;
                    remove = Mathf.Clamp01((pour.p - 0.3f) / 0.45f) * pour.n;

                    bool flowing = pour.p > 0.28f && pour.p < 0.76f;
                    stream.enabled = flowing;
                    if (flowing)
                    {
                        float surf = dp.y - TubeH * tw + (sim.tubes[pour.d].Count + add) * Lh * tw;
                        var a = pos;
                        var b = new Vector3(dp.x + side * tw * 0.12f, surf, 0);
                        stream.color = Colors[pour.color];
                        stream.transform.position = (a + b) / 2;
                        float len = Vector3.Distance(a, b);
                        stream.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg);
                        stream.transform.localScale = new Vector3(len, tw * (0.16f + Mathf.Sin(t * 40) * 0.015f), 1);
                        if (Random.value < 0.5f) App.I.Fx.Spawn(b, new Vector2(Random.Range(-1f, 1f), Random.Range(1f, 2.5f)) * tw * 2, Colors[pour.color], tw * 0.16f, 0.35f, -tw * 20);
                    }
                }

                v.root.position = pos;
                v.root.rotation = Quaternion.Euler(0, 0, ang);
                DrawLiquid(v, tube, remove, pour != null ? pour.color : 0, add, fromMouth, i < hidden.Count ? hidden[i] : 0);

                // tıpa: tamamlanınca yukarıdan iner
                if (v.corkT >= 0)
                {
                    v.corkT = Mathf.Min(1, v.corkT + dt * 3f);
                    float e = 1 - Mathf.Pow(1 - v.corkT, 3);
                    v.cork.transform.localPosition = new Vector3(0, Mathf.Lerp(1.6f, 0.05f, e), 0);
                }

                // ipucu ve seçim parıltısı
                bool hl = (hint.s == i || hint.d == i) || sel == i;
                float ga = hl ? 0.18f + Mathf.Sin(t * 6) * 0.08f : 0;
                v.glow.color = new Color(hint.s == i || hint.d == i ? 1f : 0.7f, 1f, hint.s == i || hint.d == i ? 0.5f : 1f, Mathf.Lerp(v.glow.color.a, ga, dt * 10));

                // baloncuklar
                for (int k = v.bubbles.Count - 1; k >= 0; k--)
                {
                    var (sr, y, x, sp) = v.bubbles[k];
                    y += sp * dt;
                    float lvl = -TubeH + tube.Count * Lh;
                    if (y > lvl) { Destroy(sr.gameObject); v.bubbles.RemoveAt(k); continue; }
                    sr.transform.localPosition = new Vector3(x + Mathf.Sin(t * 5 + k) * 0.05f, y, 0);
                    sr.transform.localScale = Vector3.one * 0.14f;
                    v.bubbles[k] = (sr, y, x, sp);
                }
            }
        }
    }
}
