using System.Collections.Generic;
using UnityEngine;

namespace RO.Pin
{
    /// Pim Çek'in görünümü ve girdisi. Simülasyonu PinSim yürütür; burada yalnızca çizim ve dokunma var.
    public class PinGame : MonoBehaviour, IMiniGame
    {
        const int FS = 4; // sıvı dokusunda hücre başına piksel

        PinSim sim;
        BossBadge boss;
        int level;
        Transform root;
        float cs, acc, t;
        Vector2 org; // (0,0) hücresinin sol üst köşesi, dünya koordinatı
        Hud hud;

        Texture2D ftex;
        Color32[] fpx;
        readonly List<SpriteRenderer> coins = new List<SpriteRenderer>(), rocks = new List<SpriteRenderer>();
        readonly Dictionary<int, PinView> pinViews = new Dictionary<int, PinView>();
        SpriteRenderer heroSr, monSr, bubbleSr, tailSr, pulse;
        TextMesh bubbleTxt;
        MeshRenderer bubbleMr;
        string bubbleCur;
        float monFade, heroScale;
        Sprite coinSpr, rockSpr;

        class PinView { public Transform root; public SpriteRenderer bar, ring; public float out_; public bool removing; }

        // ------------------------------------------------------------ yaşam döngüsü

        public void Begin(int lvl)
        {
            level = lvl;
            var L = PinLevels.All[lvl];
            sim = new PinSim(L.map, L.need, 7919 * (level + 1));   // PinVerify ile aynı tohum: doğrulanan akış oyunda da aynı
            sim.Collected += OnCollected;
            sim.Spark += OnSpark;
            sim.MonsterDied += () => { Sfx.Play("bump"); App.I.Shake(0.35f); };
            sim.Won += () => App.I.Win("pin", level, PinLevels.All.Length, "Kurtardın!", "Altının %" + (100 * sim.collected / Mathf.Max(1, sim.goldTotal)) + "'ini kurtardın.", 50, sim.Stars);
            sim.Lost += msg => StartCoroutine(LoseMoment(msg));

            App.I.SetBackground(Art.Hex("#3A2A5C"), Art.Hex("#120A1F"));
            hud = App.I.ShowHud("Pim Çek · Bölüm " + (lvl + 1), L.hint);
            if (BossView.IsGiant(lvl)) boss = BossBadge.Show(hud, lvl);
            hud.SetCounter("0 / " + sim.need, 0);

            root = new GameObject("PinBoard").transform;
            root.SetParent(App.I.World, false);
            coinSpr = Art.Tile("coin_gold");
            rockSpr = Art.Rock();
            Layout();
            Scenery.Backdrop(root, Theme.Get(lvl), new Color(0.05f, 0.09f, 0.3f, 0.35f));
            Build();
        }

        /// Kaybetme anı: 1,2 sn ağır çekim, sarsıntı ve kırmızı parıltı; sonra sonuç ekranı.
        System.Collections.IEnumerator LoseMoment(string msg)
        {
            Time.timeScale = 0.35f;
            App.I.Shake(0.4f);
            Haptics.Buzz();
            for (int i = 0; i < 3; i++) App.I.Fx.Burst(root.position, Art.Hex("#FF5A4E"), 14, cs * 30, cs * 1.2f, -cs * 40, 0.8f);
            yield return new WaitForSecondsRealtime(1.2f);
            Time.timeScale = 1f;
            App.I.Lose(msg);
        }

        public void Stop()
        {
            Time.timeScale = 1f;
            if (root) Destroy(root.gameObject);
            Destroy(gameObject);
        }

        void Layout()
        {
            var area = App.I.GameArea();
            // Sağdaki pim halkaları tahtanın dışına taştığı için yanlarda birkaç hücre pay bırakılır.
            cs = Mathf.Min(area.width / (sim.W + 5f), area.height * 0.97f / sim.H);
            org = new Vector2(area.center.x - sim.W * cs / 2f, area.center.y + sim.H * cs / 2f);
        }

        Vector3 CellPos(float x, float y) => new Vector3(org.x + x * cs, org.y - y * cs, 0);

        SpriteRenderer Sr(string name, Sprite s, int order, Transform parent = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent ? parent : root, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s;
            sr.sortingOrder = order;
            return sr;
        }

        // ------------------------------------------------------------ sahne kurulumu

        void Build()
        {
            float bw = sim.W * cs, bh = sim.H * cs;
            var center = CellPos(sim.W / 2f, sim.H / 2f);

            // çerçeve gölgesi ve iç duvar
            var frame = Sr("frame", Art.RoundRect("board", 128, 128, 40, Art.Hex("#0B1A55"), Art.Hex("#0B1A55"), Art.Hex("#081343"), 0, 100), -60);
            frame.drawMode = SpriteDrawMode.Sliced;
            frame.size = new Vector2(bw + cs * 2.2f, bh + cs * 2.2f);
            frame.transform.position = center + new Vector3(0, -cs * 0.6f, 0);
            frame.color = new Color(1, 1, 1, 0.55f);

            var inner = Sr("inner", Art.Bg("background_solid_dirt"), -50);
            inner.drawMode = SpriteDrawMode.Tiled;
            inner.size = new Vector2(bw, bh) / (cs * 6f);
            inner.transform.localScale = Vector3.one * cs * 6f;
            inner.transform.position = center;
            inner.color = Art.Hex("#4B4688");

            // duvarlar: harita karakteri başına bir Kenney karosu, komşulara göre seçilir
            for (int r = 0; r < sim.Rows; r++)
            for (int c = 0; c < sim.Cols; c++)
            {
                if (sim.Map[r][c] != '#') continue;
                var sr = Sr("wall", Art.Tile(WallTile(c, r)), 10);
                sr.transform.position = CellPos(c * 2 + 1, r * 2 + 1);
                sr.transform.localScale = Vector3.one * (2 * cs * 1.01f);
            }

            // sıvı dokusu
            int FW = sim.W * FS, FH = sim.H * FS;
            ftex = new Texture2D(FW, FH, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            fpx = new Color32[FW * FH];
            var fl = Sr("fluid", Sprite.Create(ftex, new Rect(0, 0, FW, FH), new Vector2(0, 1), FS / cs), 0);
            fl.transform.position = CellPos(0, 0);

            // pimler
            foreach (var kv in sim.pins) pinViews[kv.Key] = MakePin(kv.Value);
            // ilk bölüm öğretici: doğru pimin halkasının üstünde zıplayan ok
            if (level == 0 && pinViews.TryGetValue(1, out var first))
            {
                guide = Sr("guide", Art.Ui("Yellow", "arrow_basic_s"), 40, root);
                guide.transform.localScale = Vector3.one * cs * 3.2f;
                guideAt = first.ring.transform.position + new Vector3(0, cs * 3.6f, 0);
            }

            // canavar
            if (sim.mon.valid)
            {
                monSr = Sr("monster", Art.Enemy("slime_spike_rest"), 40);
                monSr.transform.localScale = Vector3.one * cs * 6.2f;
            }

            // kahraman ve konuşma balonu
            heroSr = Sr("hero", Art.Char(Town.TownPerks.Hero("front")), 45);
            heroScale = cs * 5.6f;
            heroSr.transform.localScale = Vector3.one * heroScale;

            bubbleSr = Sr("bubble", Art.RoundRect("bubble", 96, 96, 40, Color.white, Art.Hex("#EEF2FF"), Art.Hex("#1F2340"), 6, 100), 50);
            bubbleSr.drawMode = SpriteDrawMode.Sliced;
            tailSr = Sr("tail", Art.Tail(), 51, bubbleSr.transform.parent);
            var tgo = new GameObject("bubbleText");
            tgo.transform.SetParent(root, false);
            bubbleTxt = tgo.AddComponent<TextMesh>();
            bubbleTxt.font = UI.Display;
            bubbleTxt.fontSize = 96;
            bubbleTxt.characterSize = cs * 1.65f / (96 * 0.1f);
            bubbleTxt.anchor = TextAnchor.MiddleCenter;
            bubbleTxt.alignment = TextAlignment.Center;
            bubbleTxt.color = Art.Hex("#1F2340");
            bubbleMr = tgo.GetComponent<MeshRenderer>();
            bubbleMr.sharedMaterial = UI.Display.material;
            bubbleMr.sortingOrder = 52;

            if (level == 0)
            {
                pulse = Sr("pulse", Art.RingOutline(), 35);
                pulse.color = UI.Sun;
            }

            Render();
        }

        string WallTile(int c, int r)
        {
            bool W(int x, int y) => x < 0 || y < 0 || x >= sim.Cols || y >= sim.Rows || sim.Map[y][x] == '#';
            bool top = !W(c, r - 1), bot = !W(c, r + 1), left = !W(c - 1, r), right = !W(c + 1, r);
            string n = Theme.Get(level).terrain;
            if (top && left && right) return n;
            if (top && left) return n + "_top_left";
            if (top && right) return n + "_top_right";
            if (top) return n + "_top";
            if (bot && left) return n + "_bottom_left";
            if (bot && right) return n + "_bottom_right";
            if (bot) return n + "_bottom";
            if (left) return n + "_left";
            if (right) return n + "_right";
            return n + "_center";
        }

        PinView MakePin(Box b)
        {
            var v = new PinView { root = new GameObject("pin").transform };
            v.root.SetParent(root, false);
            float x0 = b.x0 - 0.35f, x1 = b.x1 + 1f, y0 = b.y0 + 0.22f, y1 = b.y1 + 1 - 0.22f;
            v.root.position = CellPos((x0 + x1) / 2f, (y0 + y1) / 2f);
            v.bar = Sr("bar", Art.PinBar(), 30, v.root);
            // Gövde yüksekliği 1 birim olacak şekilde ölçeklenir; böylece yuvarlak uçlar ezilmez.
            float hw = (y1 - y0) * cs;
            v.bar.drawMode = SpriteDrawMode.Sliced;
            v.bar.transform.localScale = Vector3.one * hw;
            v.bar.size = new Vector2((x1 - x0) * cs / hw, 1f);
            v.ring = Sr("ring", Art.PinRing(), 31, v.root);
            v.ring.transform.localPosition = new Vector3((x1 - x0) / 2f * cs + cs * 1.6f, 0, 0);
            v.ring.transform.localScale = Vector3.one * cs * 4.2f;
            return v;
        }

        // ------------------------------------------------------------ olaylar

        void OnCollected()
        {
            hud.SetCounter(Mathf.Min(sim.collected, sim.need) + " / " + sim.need, sim.collected / (float)sim.need);
            if (sim.tick % 3 == 0) Sfx.Play("coin", 0.3f, Random.Range(0.95f, 1.3f));
        }

        void OnSpark(int x, int y, int kind)
        {
            var p = CellPos(x + .5f, y + .5f);
            if (kind == 0) App.I.Fx.Spawn(p, new Vector2(Random.Range(-1f, 1f), Random.Range(1f, 3f)) * cs * 5, Art.Hex("#FFB347"), cs * 1.2f, 0.6f, -cs * 30);
            else if (kind == 1) App.I.Fx.Spawn(p, new Vector2(Random.Range(-.5f, .5f), Random.Range(2f, 4f)) * cs * 4, new Color(1, 1, 1, .8f), cs * 2.2f, 0.9f, cs * 6);
            else App.I.Fx.Spawn(p + new Vector3(0, cs * 4, 0), new Vector2(Random.Range(-1f, 1f), Random.Range(3f, 5f)) * cs * 4, Art.Hex("#FFE36E"), cs * 1.4f, 0.7f, -cs * 40);
        }

        public void DebugPull(int id) { if (sim.pins.ContainsKey(id)) Pull(id); }

        SpriteRenderer guide;
        Vector3 guideAt;

        void Pull(int id)
        {
            // ilk bölüm kaybedilmesin: önce parlayan pim
            if (level == 0 && id != 1 && sim.pins.ContainsKey(1)) { Toast.Show("Önce okun gösterdiği pimi çek!"); return; }
            if (guide && id == 1) Destroy(guide.gameObject);
            sim.RemovePin(id);
            if (pinViews.TryGetValue(id, out var v)) v.removing = true;
            Sfx.Play("disappear", 0.8f, Random.Range(0.95f, 1.1f));
        }

        // ------------------------------------------------------------ döngü

        void Update()
        {
            if (sim == null) return;
            t += Time.deltaTime;
            if (guide) guide.transform.position = guideAt + new Vector3(0, Mathf.Abs(Mathf.Sin(t * 5f)) * cs * 1.2f, 0);
            if (!sim.done && Input.GetMouseButtonDown(0) && !App.I.PointerOverUI())
            {
                var w = App.I.Cam.ScreenToWorldPoint(Input.mousePosition);
                int id = sim.FindPin((w.x - org.x) / cs, (org.y - w.y) / cs);
                if (id > 0) Pull(id);
            }
            acc += Mathf.Min(Time.deltaTime, 0.1f);
            int n = 0;
            // simülasyon 90 Hz: sıvılar ve altın gerçek zamandan %50 hızlı akar, bekleme kısalır
            while (acc >= 1f / 90f && n < 4) { acc -= 1f / 90f; n++; sim.Tick(); }
            if (n == 4) acc = 0;   // yavaş cihazda birikip ağır çekime dönmesin
            if (boss) boss.SetHp(1 - sim.collected / (float)Mathf.Max(1, sim.need));
            Render();
        }

        void Render()
        {
            DrawFluid();
            DrawGrains();
            DrawPins();
            DrawMonster();
            DrawHero();
            if (pulse)
            {
                bool show = sim.pulled == 0 && sim.pins.TryGetValue(1, out var b);
                pulse.enabled = show;
                if (show)
                {
                    sim.pins.TryGetValue(1, out b);
                    float p = (t * 1.1f) % 1f;
                    pulse.transform.position = CellPos(b.x1 + 1 + 1.6f, (b.y0 + b.y1 + 1) / 2f);
                    pulse.transform.localScale = Vector3.one * cs * (4.5f + p * 6f);
                    pulse.color = new Color(UI.Sun.r, UI.Sun.g, UI.Sun.b, 1 - p);
                }
            }
        }

        void DrawFluid()
        {
            int W = sim.W, H = sim.H, FW = W * FS, FH = H * FS;
            var g = sim.g;
            int tk = sim.tick;
            for (int py = 0; py < FH; py++)
            {
                float v = (py + .5f) / FS - .5f;
                int j0 = Mathf.FloorToInt(v);
                float fv = v - j0;
                float va = v - 0.6f;
                int ja = Mathf.FloorToInt(va);
                float fva = va - ja;
                int row = (FH - 1 - py) * FW;
                for (int px = 0; px < FW; px++)
                {
                    float u = (px + .5f) / FS - .5f;
                    int i0 = Mathf.FloorToInt(u);
                    float fu = u - i0;
                    byte a = At(i0, j0), b = At(i0 + 1, j0), c = At(i0, j0 + 1), d = At(i0 + 1, j0 + 1);
                    if (!Fl(a) && !Fl(b) && !Fl(c) && !Fl(d)) { fpx[row + px] = default; continue; }
                    float w00 = (1 - fu) * (1 - fv), w10 = fu * (1 - fv), w01 = (1 - fu) * fv, w11 = fu * fv;
                    float ww = (a == PinSim.WATER ? w00 : 0) + (b == PinSim.WATER ? w10 : 0) + (c == PinSim.WATER ? w01 : 0) + (d == PinSim.WATER ? w11 : 0);
                    float wl = (a == PinSim.LAVA ? w00 : 0) + (b == PinSim.LAVA ? w10 : 0) + (c == PinSim.LAVA ? w01 : 0) + (d == PinSim.LAVA ? w11 : 0);
                    byte typ = ww >= wl ? PinSim.WATER : PinSim.LAVA;
                    float wv = ww >= wl ? ww : wl;
                    float al = Mathf.Clamp01((wv - 0.42f) * 9f);
                    if (al <= 0) { fpx[row + px] = default; continue; }
                    byte a2 = At(i0, ja), b2 = At(i0 + 1, ja), c2 = At(i0, ja + 1), d2 = At(i0 + 1, ja + 1);
                    float wa = (a2 == typ ? (1 - fu) * (1 - fva) : 0) + (b2 == typ ? fu * (1 - fva) : 0) + (c2 == typ ? (1 - fu) * fva : 0) + (d2 == typ ? fu * fva : 0);
                    bool top = wa < 0.45f;
                    float r, gg, bb;
                    if (typ == PinSim.WATER)
                    {
                        if (top) { r = 205; gg = 238; bb = 255; }
                        else { float wave = Mathf.Sin(px * 0.27f + tk * 0.12f + py * 0.15f) * 8f; r = 40 + wave * .5f; gg = 136 + wave; bb = 248; }
                    }
                    else
                    {
                        if (top) { r = 255; gg = 236; bb = 150; }
                        else { float f = (Mathf.Sin(tk * 0.07f + px * 0.17f + py * 0.08f) + Mathf.Sin(tk * 0.045f - px * 0.11f + py * 0.15f) + 2) / 4; r = 255; gg = 64 + f * 120; bb = 18 + f * 30; }
                    }
                    fpx[row + px] = new Color32((byte)r, (byte)gg, (byte)bb, (byte)(al * 255));
                }
            }
            ftex.SetPixels32(fpx);
            ftex.Apply(false);
        }

        byte At(int i, int j) => (i < 0 || j < 0 || i >= sim.W || j >= sim.H) ? (byte)0 : sim.g[j * sim.W + i];
        static bool Fl(byte t) => t == PinSim.WATER || t == PinSim.LAVA;

        void DrawGrains()
        {
            int ci = 0, ri = 0;
            var g = sim.g;
            for (int i = 0; i < g.Length; i++)
            {
                byte t0 = g[i];
                if (t0 != PinSim.GOLD && t0 != PinSim.STONE) continue;
                float n = sim.noise[i];
                var pos = CellPos(i % sim.W + .5f + (n - .5f) * .3f, i / sim.W + .5f);
                if (t0 == PinSim.GOLD)
                {
                    if (ci >= coins.Count) { var s = Sr("coin", coinSpr, 20); s.transform.localScale = Vector3.one * cs * 3f; coins.Add(s); }
                    var c = coins[ci++];
                    c.enabled = true;
                    c.transform.position = pos;
                    c.sortingOrder = 20 + (int)(n * 4);
                }
                else
                {
                    if (ri >= rocks.Count) { var s = Sr("rock", rockSpr, 19); s.transform.localScale = Vector3.one * cs * 1.75f; rocks.Add(s); }
                    var r = rocks[ri++];
                    r.enabled = true;
                    r.transform.position = pos;
                    r.transform.localRotation = Quaternion.Euler(0, 0, n * 360);
                }
            }
            for (int k = ci; k < coins.Count; k++) coins[k].enabled = false;
            for (int k = ri; k < rocks.Count; k++) rocks[k].enabled = false;
        }

        void DrawPins()
        {
            var gone = new List<int>();
            foreach (var kv in pinViews)
            {
                var v = kv.Value;
                if (!v.removing) continue;
                v.out_ += Time.deltaTime;
                v.root.position += new Vector3(500f * v.out_ * cs * Time.deltaTime, 0, 0);
                float a = Mathf.Clamp01(1 - v.out_ / 0.4f);
                v.bar.color = v.ring.color = new Color(1, 1, 1, a);
                if (v.out_ > 0.4f) { Destroy(v.root.gameObject); gone.Add(kv.Key); }
            }
            foreach (var k in gone) pinViews.Remove(k);
        }

        void DrawMonster()
        {
            if (!monSr) return;
            var m = sim.mon;
            var pos = CellPos((m.x0 + m.x1 + 1) / 2f, (m.y0 + m.y1 + 1) / 2f);
            if (sim.monsterDead)
            {
                monSr.sprite = Art.Enemy("slime_spike_flat");
                monFade = Mathf.Min(1, monFade + Time.deltaTime * 0.7f);
                monSr.color = new Color(0.6f, 0.6f, 0.65f, 1 - monFade);
                monSr.transform.position = pos + new Vector3(0, -monFade * cs * 3, 0);
                if (monFade >= 1) monSr.enabled = false;
            }
            else
            {
                float wob = Mathf.Sin(t * 7f);
                monSr.transform.position = pos + new Vector3(0, cs * 0.6f, 0);
                monSr.transform.localScale = new Vector3(cs * 6.2f * (1 + wob * 0.04f), cs * 6.2f * (1 - wob * 0.04f), 1);
            }
        }

        void DrawHero()
        {
            var h = sim.hero;
            Mood mood = sim.mood == Mood.Idle && sim.danger ? Mood.Scared : sim.mood;
            string spr = mood == Mood.Happy ? Town.TownPerks.Hero("jump") : mood == Mood.Dead ? Town.TownPerks.Hero("hit") : mood == Mood.Scared ? Town.TownPerks.Hero("duck") : Town.TownPerks.Hero("front");
            heroSr.sprite = Art.Char(spr);
            float bob = mood == Mood.Happy ? Mathf.Abs(Mathf.Sin(t * 9.6f)) * cs * 2f : Mathf.Sin(t * 2.5f) * cs * 0.12f;
            float shakeX = mood == Mood.Scared ? Mathf.Sin(t * 80f) * cs * 0.18f : 0;
            float fx = org.x + (h.x0 + h.x1 + 1) / 2f * cs + shakeX;
            float fy = org.y - (h.y1 + 1) * cs;
            float half = heroSr.sprite.bounds.extents.y * heroScale;
            heroSr.transform.position = new Vector3(fx, fy + half * 0.98f + bob, 0);
            heroSr.color = mood == Mood.Dead ? Art.Hex("#FFB0A0") : Color.white;

            string txt = mood == Mood.Happy ? "Zenginim!" : mood == Mood.Scared ? "Aaa!" : mood == Mood.Dead ? "Ah!" : sim.collected > 0 ? "Devam!" : "Yardım edin!";
            if (txt != bubbleCur) { bubbleTxt.text = txt; bubbleCur = txt; }
            var bpos = new Vector3(fx, fy + half * 1.75f + bob + cs * 2.4f, 0);
            bubbleTxt.transform.position = bpos;
            var sz = bubbleMr.bounds.size;
            float bs = cs * 3.2f / 0.96f; // balon sprite'ı doğal hâlinde 0.96 birim yüksekliğinde
            bubbleSr.transform.localScale = Vector3.one * bs;
            bubbleSr.size = new Vector2((sz.x + cs * 2.4f) / bs, 0.96f);
            bubbleSr.transform.position = bpos + new Vector3(0, -cs * 0.05f, 0);
            tailSr.transform.position = bpos + new Vector3(-cs * 0.6f, -cs * 1.45f, 0);
            tailSr.transform.localScale = Vector3.one * cs * 1.5f;
        }
    }
}
