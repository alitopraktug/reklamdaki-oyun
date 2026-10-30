using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RO.Run
{
    /// Ordu Koşusu'nun 3D görünümü. Kurallar RunSim'de; burada kamera, sahne, ordu ve girdi var.
    public class RunGame : MonoBehaviour, IMiniGame, IRevivable
    {
        bool bossHint;
        const float RoadHalf = RoadKit.RoadHalf;

        public bool AutoPlay; // ekran görüntüsü testleri için

        RunSim sim;
        Transform root, hills;
        Hud hud;
        float tx, t, sx, spx, camX, camBack = 10f;
        bool dragging;
        RectTransform tip;
        Button boost;
        public const int BoostCost = 80;
        int BoostSoldiers => Mathf.Max(5, sim.start * 2);

        readonly List<SpriteRenderer> army = new List<SpriteRenderer>();
        Transform armyRoot, bossRoot;
        BossView boss;
        int shownBoss = -1, shownArmy = -1;
        TextMesh armyLabel, bossLabel;
        SpriteRenderer armyPill, bossPill, bossSr;
        readonly Dictionary<Item, GameObject> views = new Dictionary<Item, GameObject>();
        readonly List<(TextMesh tm, float life)> floats = new List<(TextMesh, float)>();
        Sprite climbA, climbB;

        // ------------------------------------------------------------ yaşam döngüsü

        public void Begin(int level)
        {
            sim = RunLevels.Create(level);
            sim.GatePassed += OnGate;
            sim.EnemyHit += OnEnemy;
            sim.BossTick += OnBossTick;
            sim.Won += () => App.I.Win("run", sim.level, RunLevels.Count, boss.Name + " yenildi!", sim.count + " askerle bitirdin.", 40, sim.Stars);
            sim.Lost += msg => App.I.Lose(msg);

            App.I.UsePerspective(60f, Theme.Get(level).sky);
            hud = App.I.ShowHud("Ordu Koşusu · Bölüm " + (level + 1), "Parmağını sağa sola sürükle.");
            UpdateHud();
            tip = App.I.ShowTip(hud, "Dokun ve sürükle");
            // başlangıç takviyesi: koşu başlamadan altınla +10 asker
            boost = UI.Btn(hud.root, Art.Ui(Save.Coins >= BoostCost ? "Green" : "Grey", "button_rectangle_depth_gradient"), "+" + BoostSoldiers + " asker · " + BoostCost + " altın", 42, UI.Ink, BuyBoost);
            boost.GetComponent<RectTransform>().At(.5f, 0, .5f, 0, 0, 320, 620, 130);
            var bc = UI.Img(boost.transform, Art.Tile("coin_gold"), Color.white, "coin");
            bc.preserveAspect = true; bc.rectTransform.At(0, .5f, 0, .5f, 40, 6, 56, 56);
            boost.transform.GetChild(0).GetComponent<RectTransform>().Fill(0, 0, 1, 1, 80, 18, 16, 4);

            root = new GameObject("RunWorld").transform;
            root.SetParent(App.I.World, false);
            climbA = Art.Char("character_yellow_climb_a");
            climbB = Art.Char("character_yellow_climb_b");
            Build();
            Render();
            UpdateCamera(true);
        }

        void BuyBoost()
        {
            if (sim.state != RunState.Ready) return;
            if (Save.Coins < BoostCost) { Toast.Show(BoostCost + " altın gerekiyor."); return; }
            Save.Coins -= BoostCost;
            int add = BoostSoldiers;
            sim.count += add;
            Sfx.Play("coin");
            Sfx.Play("magic", 0.6f, 1.2f);
            Toast.Show("+" + add + " asker!");
            Destroy(boost.gameObject);
            UpdateHud();
            Render();
        }

        public bool CanRevive => sim != null && sim.CanRevive;
        public void Revive() => sim.Revive();

        public void Stop()
        {
            if (root) Destroy(root.gameObject);
            Destroy(gameObject);
        }

        // ------------------------------------------------------------ sahne

        void Build()
        {
            hills = RoadKit.BuildEnvironment(root, sim.end, sim.level * 31 + 5, Theme.Get(sim.level));
            foreach (var it in sim.items) views[it] = it.isGate ? MakeGate(it) : MakeCrowd(it);

            bossRoot = new GameObject("boss").transform;
            bossRoot.SetParent(root, false);
            bossRoot.position = new Vector3(0, 0, sim.end + 1.5f);
            var shadow = RoadKit.Sr(bossRoot, "shadow", Art.Dot(), -30);
            shadow.color = new Color(0, 0, 0, 0.35f);
            shadow.transform.localRotation = Quaternion.Euler(90, 0, 0);
            shadow.transform.localScale = new Vector3(7f, 3f, 1);
            boss = new BossView(bossRoot, sim.level, 6.5f, 2.3f);
            bossSr = boss.body;
            // ad ve can: boss'un ayaklarının önünde, yolda (üst çubuğa ve gövdeye binmez)
            bossPill = RoadKit.Pill(bossRoot, new Vector3(0, 0.6f, -1.2f), Art.Hex("#B8322B"), 0.45f, out bossLabel);


            armyRoot = new GameObject("army").transform;
            armyRoot.SetParent(root, false);
            armyPill = RoadKit.Pill(armyRoot, new Vector3(0, 2.2f, 0), Art.Hex("#1E5BD8"), 0.8f, out armyLabel);
        }

        GameObject MakeGate(Item it)
        {
            var g = new GameObject("gate");
            g.transform.SetParent(root, false);
            g.transform.position = new Vector3(0, 0, it.z);
            for (int side = -1; side <= 1; side += 2)
            {
                var gate = side < 0 ? it.l : it.r;
                var p = RoadKit.Sr(g.transform, "panel", GatePanel(gate.Good));
                p.drawMode = SpriteDrawMode.Sliced;
                p.size = new Vector2(RoadHalf - 0.25f, 1.55f);
                p.color = new Color(1, 1, 1, 0.85f);
                p.transform.localPosition = new Vector3(side * RoadHalf / 2, 1.3f, 0);
                RoadKit.ShadowText(g.transform, gate.Label, 1.05f, Color.white, new Vector3(side * RoadHalf / 2, 1.32f, -0.06f), 2);
            }
            for (int k = -1; k <= 1; k++) GatePost(g.transform, k * RoadHalf);
            return g;
        }

        public static Sprite GatePanel(bool good) => good
            ? Art.RoundRect("gate_good", 128, 96, 28, Art.Hex("#8FD3FF"), Art.Hex("#1E6FE6"), Color.white, 6, 100)
            : Art.RoundRect("gate_bad", 128, 96, 28, Art.Hex("#FF9E9E"), Art.Hex("#D8263A"), Color.white, 6, 100);

        public static void GatePost(Transform parent, float x)
        {
            var post = RoadKit.Sr(parent, "post", Art.RoundRect("post", 32, 128, 14, Color.white, Art.Hex("#B9C2D8"), Art.Hex("#5C6684"), 3, 100), 1);
            post.drawMode = SpriteDrawMode.Sliced;
            post.size = new Vector2(0.2f, 2.3f);
            post.transform.localPosition = new Vector3(x, 1.15f, -0.02f);
            var cap = RoadKit.Sr(parent, "cap", Art.Tile("coin_gold"), 2);
            cap.transform.localScale = Vector3.one * 0.6f;
            cap.transform.localPosition = new Vector3(x, 2.35f, -0.03f);
        }

        GameObject MakeCrowd(Item it)
        {
            var g = new GameObject("enemies");
            g.transform.SetParent(root, false);
            g.transform.position = new Vector3(it.x * RoadHalf, 0, it.z);
            int shown = Mathf.Min(it.n, 60);
            float spread = it.w > 1 ? 2.2f : 1f;
            float sp = Mathf.Min(0.32f, (it.w > 1 ? 1.3f : 1.1f) / Mathf.Sqrt(Mathf.Max(1, shown)));
            var spr = Art.Char("character_purple_front");
            for (int i = 0; i < shown; i++)
            {
                float a = i * 2.39996f, r = Mathf.Sqrt(i) * sp;
                var u = RoadKit.Sr(g.transform, "e", spr);
                u.color = Art.Hex("#FF9A9A");
                u.transform.localScale = Vector3.one * 0.42f;
                u.transform.localPosition = new Vector3(Mathf.Cos(a) * r * spread, 0.42f, Mathf.Sin(a) * r * 0.7f);
            }
            var pill = RoadKit.Pill(g.transform, new Vector3(0, 1.9f, -0.5f), Art.Hex("#B8322B"), 0.7f, out var lbl);
            lbl.text = it.n.ToString();
            RoadKit.FitPill(pill, lbl);
            return g;
        }

        // ------------------------------------------------------------ olaylar

        void OnGate(Item it, Gate g, bool good)
        {
            if (views.TryGetValue(it, out var v)) v.SetActive(false);
            FloatText(g.Label, good ? Art.Hex("#7CFFB2") : Art.Hex("#FF8A80"));
            App.I.Fx.Burst(armyRoot.position + Vector3.up * 1.2f, good ? Art.Hex("#7CC8FF") : Art.Hex("#FF8A80"), 18, 6f, 0.35f, -14f, 0.7f);
            Sfx.Play(good ? "gem" : "bump", 0.7f, good ? 1.1f : 0.8f);
            UpdateHud();
        }

        void OnEnemy(Item it)
        {
            if (views.TryGetValue(it, out var v)) v.SetActive(false);
            FloatText("−" + it.n, Art.Hex("#FF8A80"));
            App.I.Fx.Burst(armyRoot.position + Vector3.up, Art.Hex("#EE4B3F"), 30, 7f, 0.4f, -14f, 0.8f);
            App.I.Fx.Burst(armyRoot.position + Vector3.up, Art.Hex("#FFD34D"), 12, 5f, 0.3f, -14f, 0.6f);
            App.I.Shake(0.6f);
            Sfx.Play("hurt", 0.6f, 1.2f);
            UpdateHud();
        }

        void OnBossTick()
        {
            boss.Hit();
            var mid = Vector3.Lerp(armyRoot.position, bossRoot.position, 0.5f) + Vector3.up * 1.2f;
            App.I.Fx.Burst(mid, Random.value < .5f ? Art.Hex("#EE4B3F") : Art.Hex("#3E8BFF"), 3, 5f, 0.3f, -12f, 0.5f);
            App.I.Shake(0.25f);
            if (Random.value < 0.3f) Sfx.Play("throw", 0.35f, Random.Range(0.9f, 1.3f));
            UpdateHud();
        }

        void FloatText(string s, Color c)
        {
            var tm = RoadKit.Text(root, s, 1.0f, c, 30);
            tm.transform.position = armyRoot.position + new Vector3(0, 3.2f, 0);
            floats.Add((tm, 1f));
        }

        void UpdateHud() => hud.SetCounter("Ordu " + sim.count, Mathf.Clamp01(sim.dist / sim.end));

        // ------------------------------------------------------------ döngü

        void Update()
        {
            if (sim == null) return;
            if (boost && sim.state != RunState.Ready) Destroy(boost.gameObject);
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            t += dt;
            HandleInput();
            if (AutoPlay) { sim.Begin(); tx = sim.AutoSteer(); }
            if (sim.state != RunState.Ready && tip) tip.gameObject.SetActive(false);
            sim.px += (tx - sim.px) * Mathf.Min(1, dt * 12f);
            sim.Step(dt);
            if (sim.state == RunState.Run) UpdateHud();
            Render();
            UpdateCamera(false);
        }

        void HandleInput()
        {
            if (sim.state == RunState.End) { dragging = false; return; }
            // dev savaşında her dokunuş ek vuruş
            if (sim.state == RunState.Boss && !bossHint) { bossHint = true; Toast.Show("Ekrana dokun, deve sen de vur!"); }
            if (sim.state == RunState.Boss && Input.GetMouseButtonDown(0) && !App.I.PointerOverUI() && sim.BossTap())
            {
                Sfx.Play("bump", .5f, 1.2f + Random.value * .3f);
                App.I.Shake(.1f);
            }
            if (Input.GetMouseButtonDown(0) && !App.I.PointerOverUI())
            {
                dragging = true;
                sx = Input.mousePosition.x;
                spx = tx;
                sim.Begin();
            }
            if (Input.GetMouseButtonUp(0)) dragging = false;
            if (dragging) tx = Mathf.Clamp(spx + (Input.mousePosition.x - sx) / (Scr.W * 0.42f) * 1.15f, -0.85f, 0.85f);
            if (Input.GetKeyDown(KeyCode.LeftArrow)) { sim.Begin(); tx = Mathf.Clamp(tx - 0.4f, -0.85f, 0.85f); }
            if (Input.GetKeyDown(KeyCode.RightArrow)) { sim.Begin(); tx = Mathf.Clamp(tx + 0.4f, -0.85f, 0.85f); }
        }

        public const float ShowAhead = 30f;
        readonly HashSet<Item> revealed = new HashSet<Item>();   // daha uzaktaki kapı ve kalabalıklar gizli: ekran kalabalık görünmesin

        void Render()
        {
            armyRoot.position = new Vector3(sim.px * RoadHalf, 0, sim.dist);
            // uzaktakiler bir kez yaklaşınca açılır; oyunun gizlediği (vurulan, geçilen) bir daha açılmaz
            foreach (var kv in views)
            {
                if (!kv.Value || revealed.Contains(kv.Key)) continue;
                bool near = kv.Key.z - sim.dist < ShowAhead;
                if (near) revealed.Add(kv.Key);
                kv.Value.SetActive(near);
            }
            int shown = Mathf.Min(sim.count, 120);
            float sp = Mathf.Min(0.3f, 2.2f / Mathf.Sqrt(Mathf.Max(1, shown)));
            bool running = sim.state == RunState.Run;
            while (army.Count < shown)
            {
                var u = RoadKit.Sr(armyRoot, "u", climbA);
                u.transform.localScale = Vector3.one * 0.42f;
                army.Add(u);
            }
            for (int i = 0; i < army.Count; i++)
            {
                var u = army[i];
                bool on = i < shown;
                if (u.enabled != on) u.enabled = on;
                if (!on) continue;
                float a = i * 2.39996f, r = Mathf.Sqrt(i) * sp;
                float ph = t * 10f + i * 1.7f;
                float bob = running ? Mathf.Abs(Mathf.Sin(ph)) * 0.12f : 0;
                u.sprite = running && Mathf.Sin(ph) > 0 ? climbB : climbA;
                u.transform.localPosition = new Vector3(Mathf.Cos(a) * r, 0.42f + bob, Mathf.Sin(a) * r * 0.7f);
            }
            float top = 1.6f + Mathf.Sqrt(shown) * sp * 0.25f;
            armyPill.transform.localPosition = new Vector3(0, top, -0.4f);
            armyLabel.transform.localPosition = new Vector3(0, top, -0.45f);
            // devle dövüşürken sayı üst çubukta; etiket boss'un önünü kapatmasın
            bool showPill = sim.state == RunState.Run || sim.state == RunState.Ready;
            if (armyPill.enabled != showPill) { armyPill.enabled = showPill; armyLabel.gameObject.SetActive(showPill); }
            if (shownArmy != sim.count) { shownArmy = sim.count; armyLabel.text = sim.count.ToString(); RoadKit.FitPill(armyPill, armyLabel); }

            if (shownBoss != sim.boss) { shownBoss = sim.boss; bossLabel.text = boss.Name + "  " + sim.boss; RoadKit.FitPill(bossPill, bossLabel); }
            boss.SetHp(sim.boss / (float)Mathf.Max(1, sim.bossMax));
            boss.Tick(t, Time.deltaTime, sim.state == RunState.Boss);
            if (sim.boss <= 0 && bossRoot.gameObject.activeSelf)
            {
                App.I.Fx.Burst(bossRoot.position + Vector3.up * 2.5f, Art.Hex("#FFC83A"), 70, 11f, 0.6f, -12f, 1.4f);
                App.I.Fx.Burst(bossRoot.position + Vector3.up * 3f, Color.white, 30, 14f, 0.4f, -8f, 0.6f);
                App.I.Shake(1f);
                Sfx.Play("coin", 1f, 0.8f);
                bossRoot.gameObject.SetActive(false);
            }

            for (int i = floats.Count - 1; i >= 0; i--)
            {
                var f = floats[i];
                f.life -= Time.deltaTime * 1.3f;
                // kameraya doğru değil, ileri ve biraz yukarı süzülür; böylece büyüyüp ekranı kaplamaz
                f.tm.transform.position += (Vector3.up * 0.6f + Vector3.forward * (RunSim.Speed + 2.5f)) * Time.deltaTime;
                f.tm.transform.localScale = Vector3.one * Mathf.Lerp(0.75f, 1f, f.life);
                var c = f.tm.color; c.a = Mathf.Clamp01(f.life * 1.4f); f.tm.color = c;
                if (f.life <= 0) { Destroy(f.tm.gameObject); floats.RemoveAt(i); }
                else floats[i] = f;
            }
            RoadKit.PlaceHills(hills, sim.dist);
        }

        void UpdateCamera(bool snap)
        {
            float target = sim.px * RoadHalf * 0.35f;
            camX = snap ? target : Mathf.Lerp(camX, target, Time.deltaTime * 4f);
            float back = sim.state == RunState.Boss || sim.state == RunState.End ? 13f : 10f;
            camBack = snap ? back : Mathf.Lerp(camBack, back, Time.deltaTime * 2f);
            RoadKit.Follow(camX, sim.dist, camBack);
        }
    }
}
