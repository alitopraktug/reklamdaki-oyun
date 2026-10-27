using System.Collections.Generic;
using UnityEngine;

namespace RO.Shoot
{
    /// Silahşör'ün 3D görünümü. Kurallar ShootSim'de; burada kahraman, silah, mermiler, hedefler ve kamera var.
    public class ShootGame : MonoBehaviour, IMiniGame, IRevivable
    {
        public bool AutoPlay;

        ShootSim sim;
        Transform root, hills, hero, bossRoot;
        BossView boss;
        int shownBoss = -1;
        Hud hud;
        RectTransform tip;
        SpriteRenderer heroSr, gunSr, bossSr, weaponPill, bossPill;
        TextMesh weaponLabel, bossLabel;
        float tx, t, sx, spx, camX, recoil, hurtT, gunPop;
        bool dragging;
        Sprite climbA, climbB;

        class EntView { public GameObject go; public SpriteRenderer body, panel, pill; public TextMesh label, value; public Transform icon; public float punch; public int lastVal = int.MinValue, lastHp = -1; }
        readonly Dictionary<Ent, EntView> views = new Dictionary<Ent, EntView>();
        readonly Dictionary<Bullet, (SpriteRenderer head, SpriteRenderer tail)> bulletViews = new Dictionary<Bullet, (SpriteRenderer, SpriteRenderer)>();
        readonly Stack<(SpriteRenderer, SpriteRenderer)> bulletPool = new Stack<(SpriteRenderer, SpriteRenderer)>();
        readonly List<(TextMesh tm, float life)> floats = new List<(TextMesh, float)>();

        static readonly Color[] BulletCol = { Art.Hex("#FFE36E"), Art.Hex("#FFF2A8"), Art.Hex("#FFA040"), Art.Hex("#7CF2FF") };

        // ------------------------------------------------------------ yaşam döngüsü

        public void Begin(int level)
        {
            sim = ShootLevels.Create(level);
            sim.hearts += Town.TownPerks.Now.ExtraHearts;   // Çiftlik 3. seviye: +1 can
            sim.gunMul = GunMul(GunLevel);                     // altınla alınan kalıcı silah gücü
            sim.SlamWarned += OnSlamWarn;
            sim.Slammed += OnSlam;
            sim.EntHit += OnHit;
            sim.EntDestroyed += OnDestroyed;
            sim.PlayerHurt += OnHurt;
            sim.GateTaken += OnGate;
            sim.WeaponTaken += OnWeapon;
            sim.Fired += OnFired;
            sim.BossHit += OnBossHit;
            sim.Won += () => App.I.Win("shoot", sim.level, ShootLevels.Count, boss.Name + " devrildi!", sim.coins + " altın topladın, " + sim.hearts + " canla bitirdin.", 45, sim.hearts);
            sim.Lost += msg => { ClearWarn(); App.I.Lose(msg); };

            App.I.UsePerspective(60f, Theme.Get(level).sky);
            hud = App.I.ShowHud("Silahşör · Bölüm " + (level + 1), "Sürükle; silahın kendiliğinden ateş eder.");
            tip = App.I.ShowTip(hud, "Dokun ve sürükle");
            if (GunLevel < GunMax)
            {
                upg = UI.Btn(hud.root, Art.Ui(Save.Coins >= GunCost ? "Green" : "Grey", "button_rectangle_depth_gradient"), "Silah gücü " + (GunLevel + 1) + " (+%10 hasar) · " + GunCost, 38, UI.Ink, BuyGun);
                upg.GetComponent<RectTransform>().At(.5f, 0, .5f, 0, 0, 320, 700, 130);
                var gc = UI.Img(upg.transform, Art.Tile("coin_gold"), Color.white, "coin");
                gc.preserveAspect = true; gc.rectTransform.At(1, .5f, 1, .5f, -44, 6, 52, 52);
                upg.transform.GetChild(0).GetComponent<RectTransform>().Fill(0, 0, 1, 1, 16, 18, 80, 4);
            }

            root = new GameObject("ShootWorld").transform;
            root.SetParent(App.I.World, false);
            climbA = Art.Char(Town.TownPerks.Hero("climb_a"));
            climbB = Art.Char(Town.TownPerks.Hero("climb_b"));
            Build();
            UpdateHud();
            Render(0);
            UpdateCamera(true);
        }

        public bool CanRevive => sim != null && sim.CanRevive;
        public void Revive() { ClearWarn(); sim.Revive(); }

        public void Stop()
        {
            if (root) Destroy(root.gameObject);
            Destroy(gameObject);
        }

        // ------------------------------------------------------------ sahne

        void Build()
        {
            hills = RoadKit.BuildEnvironment(root, sim.end, sim.level * 17 + 3, Theme.Get(sim.level));

            // pist işaretleri: kapılar, sandıklar, variller, düşmanlar
            var gateRows = new Dictionary<float, Transform>();
            foreach (var e in sim.ents)
            {
                var v = new EntView();
                if (e.kind == Kind.Gate)
                {
                    if (!gateRows.TryGetValue(e.z, out var row))
                    {
                        row = new GameObject("gates").transform;
                        row.SetParent(root, false);
                        row.position = new Vector3(0, 0, e.z);
                        for (int k = -1; k <= 1; k++) Run.RunGame.GatePost(row, k * RoadKit.RoadHalf);
                        gateRows[e.z] = row;
                    }
                    v.go = new GameObject("gate");
                    v.go.transform.SetParent(row, false);
                    v.go.transform.localPosition = new Vector3(e.x, 0, 0);
                    v.panel = RoadKit.Sr(v.go.transform, "panel", Run.RunGame.GatePanel(e.val >= 0));
                    v.panel.drawMode = SpriteDrawMode.Sliced;
                    v.panel.size = new Vector2(RoadKit.RoadHalf - 0.25f, 1.7f);
                    v.panel.color = new Color(1, 1, 1, 0.85f);
                    v.panel.transform.localPosition = new Vector3(0, 1.35f, 0);
                    v.label = RoadKit.ShadowText(v.go.transform, e.StatName, 0.42f, Color.white, new Vector3(0, 1.85f, -0.06f), 2);
                    v.value = RoadKit.ShadowText(v.go.transform, e.ValText, 0.95f, Color.white, new Vector3(0, 1.15f, -0.06f), 2);
                }
                else
                {
                    v.go = new GameObject(e.kind.ToString());
                    v.go.transform.SetParent(root, false);
                    v.go.transform.position = new Vector3(e.x, 0, e.z);
                    var shadow = RoadKit.Sr(v.go.transform, "shadow", Art.Dot(), -30);
                    shadow.color = new Color(0, 0, 0, 0.3f);
                    shadow.transform.localRotation = Quaternion.Euler(90, 0, 0);
                    float sz;
                    if (e.kind == Kind.Crate)
                    {
                        v.body = RoadKit.Sr(v.go.transform, "box", Art.Tile("block_yellow"));
                        sz = 1.5f;
                        var icon = RoadKit.Sr(v.go.transform, "gun", Art.Gun(e.weapon), 1);
                        icon.transform.localScale = Vector3.one * 1.5f;
                        v.icon = icon.transform;
                    }
                    else if (e.kind == Kind.Barrel)
                    {
                        v.body = RoadKit.Sr(v.go.transform, "barrel", Art.Tile(e.hp >= 50 ? "block_strong_empty" : "block_strong_danger"));
                        sz = e.hp >= 50 ? 1.7f : 1.35f;
                        if (e.hp >= 50) v.body.color = Art.Hex("#C9D1E6");
                    }
                    else
                    {
                        string spr = e.hp >= 30 ? "slime_fire_walk_a" : e.hp >= 10 ? "slime_spike_walk_a" : "slime_normal_walk_a";
                        v.body = RoadKit.Sr(v.go.transform, "enemy", Art.Enemy(spr));
                        sz = Mathf.Lerp(1.3f, 2.4f, Mathf.Clamp01(e.hp / 45f));
                    }
                    v.body.transform.localScale = Vector3.one * sz;
                    v.body.transform.localPosition = new Vector3(0, sz * 0.48f, 0);
                    shadow.transform.localScale = new Vector3(sz * 1.3f, sz * 0.6f, 1);
                    if (v.icon) v.icon.localPosition = new Vector3(0, sz + 0.5f, -0.1f);
                    v.pill = RoadKit.Pill(v.go.transform, new Vector3(0, sz + (v.icon ? 1.4f : 0.45f), -0.3f), e.kind == Kind.Crate ? Art.Hex("#1E5BD8") : Art.Hex("#B8322B"), 0.62f, out v.label);
                }
                views[e] = v;
            }

            // boss
            bossRoot = new GameObject("boss").transform;
            bossRoot.SetParent(root, false);
            var bsh = RoadKit.Sr(bossRoot, "shadow", Art.Dot(), -30);
            bsh.color = new Color(0, 0, 0, 0.35f);
            bsh.transform.localRotation = Quaternion.Euler(90, 0, 0);
            bsh.transform.localScale = new Vector3(8f, 3f, 1);
            boss = new BossView(bossRoot, sim.level, 7f, 3.1f);
            bossSr = boss.body;
            // ad ve can: boss'un ayaklarının önünde, yolda (üst çubuğa ve gövdeye binmez)
            bossPill = RoadKit.Pill(bossRoot, new Vector3(0, 0.75f, -2.4f), Art.Hex("#7A2BD8"), 0.7f, out bossLabel);


            // kahraman
            hero = new GameObject("hero").transform;
            hero.SetParent(root, false);
            var hsh = RoadKit.Sr(hero, "shadow", Art.Dot(), -30);
            hsh.color = new Color(0, 0, 0, 0.35f);
            hsh.transform.localRotation = Quaternion.Euler(90, 0, 0);
            hsh.transform.localScale = new Vector3(1.6f, 0.8f, 1);
            heroSr = RoadKit.Sr(hero, "body", climbA);
            heroSr.transform.localScale = Vector3.one * 0.9f;
            heroSr.transform.localPosition = new Vector3(0, 0.9f, 0);
            gunSr = RoadKit.Sr(hero, "gun", Art.Gun(0), 1);
            gunSr.transform.localPosition = new Vector3(0.45f, 1.05f, -0.1f);
            gunSr.transform.localRotation = Quaternion.Euler(0, 0, 62);
            gunSr.transform.localScale = Vector3.one * 1.25f;
            weaponPill = RoadKit.Pill(hero, new Vector3(-0.2f, 2.25f, -0.2f), Art.Hex("#E89B00"), 0.42f, out weaponLabel);
            weaponLabel.text = sim.W.name;
            RoadKit.FitPill(weaponPill, weaponLabel);
        }

        // ------------------------------------------------------------ olaylar

        void OnFired(Bullet b)
        {
            var pair = bulletPool.Count > 0 ? bulletPool.Pop() : (MakeDot(0.3f), MakeDot(0.2f));
            pair.Item1.gameObject.SetActive(true);
            pair.Item2.gameObject.SetActive(true);
            var c = BulletCol[sim.weapon];
            pair.Item1.color = c;
            pair.Item2.color = new Color(c.r, c.g, c.b, 0.45f);
            bulletViews[b] = pair;
            recoil = 1f;
            if (Random.value < 0.6f) App.I.Fx.Spawn(Muzzle(), Vector2.zero, Art.Hex("#FFF2A8"), 0.55f, 0.06f, 0);
            Sfx.Play("throw", 0.12f, Random.Range(1.6f, 2f));
        }

        SpriteRenderer MakeDot(float s)
        {
            var sr = RoadKit.Sr(root, "bullet", Art.Dot(), 25);
            sr.transform.localScale = Vector3.one * s;
            return sr;
        }

        Vector3 Muzzle() => gunSr.transform.TransformPoint(new Vector3(1.0f, 0.05f, 0));

        void OnHit(Ent e)
        {
            if (!views.TryGetValue(e, out var v)) return;
            v.punch = 1;
            var p = new Vector3(e.x, 1.2f, e.z - 0.3f);
            App.I.Fx.Burst(p, e.kind == Kind.Gate ? Art.Hex("#BFE7FF") : Art.Hex("#FFE36E"), 3, 3f, 0.18f, -10f, 0.3f);
            if (e.kind != Kind.Gate && Random.value < 0.35f) Sfx.Play("bump", 0.15f, Random.Range(1.4f, 1.8f));
        }

        void OnDestroyed(Ent e)
        {
            if (!views.TryGetValue(e, out var v)) return;
            v.go.SetActive(false);
            var p = new Vector3(e.x, 0.9f, e.z);
            var col = e.kind == Kind.Enemy ? Art.Hex("#6BDB5B") : e.kind == Kind.Crate ? Art.Hex("#FFC83A") : Art.Hex("#FF7A3D");
            App.I.Fx.Burst(p, col, 22, 7f, 0.35f, -14f, 0.8f);
            App.I.Fx.Burst(p, Art.Hex("#FFE36E"), 6 + e.coins * 2, 5f, 0.25f, -10f, 0.9f);
            FloatText("+" + e.coins, Art.Hex("#FFE36E"), p + Vector3.up * 1.5f, 0.9f);
            Sfx.Play("coin", 0.4f, Random.Range(1f, 1.3f));
            if (e.kind != Kind.Enemy) App.I.Shake(0.2f);
            UpdateHud();
        }

        // ------------------------------------------------------------ kalıcı silah gücü ve boss yumruğu

        public const int GunMax = 5;
        public static int GunLevel { get => PlayerPrefs.GetInt("shootGun", 0); set { PlayerPrefs.SetInt("shootGun", value); PlayerPrefs.Save(); } }
        public static int GunCost => 150 * (GunLevel + 1);
        public static float GunMul(int lv) => 1f + 0.1f * lv;
        UnityEngine.UI.Button upg;
        UnityEngine.UI.Image warn;

        void BuyGun()
        {
            if (sim.state != ShootState.Ready || GunLevel >= GunMax) return;
            int cost = GunCost;
            if (Save.Coins < cost) { Toast.Show(cost + " altın gerekiyor."); return; }
            Save.Coins -= cost;
            GunLevel++;
            sim.gunMul = GunMul(GunLevel);
            Sfx.Play("coin");
            Toast.Show("Silah gücü " + GunLevel + "! Hasar +%" + (GunLevel * 10) + ".");
            Destroy(upg.gameObject);
            UpdateHud();
        }

        void OnSlamWarn(int side)
        {
            if (warn) Destroy(warn.gameObject);
            warn = UI.Img(hud.root, null, new Color(1, 0.15f, 0.1f, 0.35f), "slamWarn");
            warn.rectTransform.Fill(side < 0 ? 0 : .5f, 0, side < 0 ? .5f : 1, .75f);
            var t = UI.Stroke(UI.Txt(warn.transform, "KAÇ!", 120, Color.white), Art.Hex("#7A0A0A"), 6);
            t.rectTransform.Fill(0, 0, 1, 1);
            Sfx.Play("hurt", 0.35f, 1.6f);
        }

        void ClearWarn() { if (warn) Destroy(warn.gameObject); }

        void OnSlam(int side, bool hit)
        {
            if (warn) Destroy(warn.gameObject);
            App.I.Shake(hit ? 1f : 0.4f);
            if (!hit) { FloatText("KAÇTIN!", UI.Sun, hero.position + Vector3.up * 3f, 1f); Sfx.Play("bump", 0.6f, 0.7f); return; }
            hurtT = 0.5f;
            App.I.Fx.Burst(hero.position + Vector3.up, Art.Hex("#FF4A4A"), 26, 7f, 0.4f, -14f, 0.8f);
            FloatText("−1 CAN", Art.Hex("#FF8A80"), hero.position + Vector3.up * 3f, 1f);
            Sfx.Play("hurt", 0.8f);
            UpdateHud();
        }

        void OnHurt(Ent e)
        {
            if (views.TryGetValue(e, out var v)) v.go.SetActive(false);
            hurtT = 0.5f;
            App.I.Shake(0.9f);
            App.I.Fx.Burst(hero.position + Vector3.up, Art.Hex("#FF4A4A"), 26, 7f, 0.4f, -14f, 0.8f);
            FloatText("−1 CAN", Art.Hex("#FF8A80"), hero.position + Vector3.up * 3f, 1f);
            Sfx.Play("hurt", 0.8f);
            UpdateHud();
        }

        void OnGate(Ent g)
        {
            if (views.TryGetValue(g, out var v)) v.go.transform.parent.gameObject.SetActive(false);
            bool good = g.val >= 0;
            FloatText(g.StatName + " " + g.ValText, good ? Art.Hex("#7CFFB2") : Art.Hex("#FF8A80"), hero.position + Vector3.up * 3.2f, 0.7f);
            App.I.Fx.Burst(hero.position + Vector3.up * 1.2f, good ? Art.Hex("#7CC8FF") : Art.Hex("#FF8A80"), 20, 6f, 0.35f, -12f, 0.7f);
            Sfx.Play(good ? "gem" : "bump", 0.7f);
        }

        void OnWeapon(int w)
        {
            gunSr.sprite = Art.Gun(w);
            gunPop = 1;
            weaponLabel.text = Weapon.All[w].name;
            RoadKit.FitPill(weaponPill, weaponLabel);
            FloatText(Weapon.All[w].name + "!", Art.Hex("#FFC83A"), hero.position + Vector3.up * 3.6f, 1.2f);
            App.I.Fx.Burst(hero.position + Vector3.up * 1.4f, Art.Hex("#FFC83A"), 30, 7f, 0.35f, -10f, 0.9f);
            Sfx.Play("magic", 0.7f);
        }

        void OnBossHit()
        {
            boss.Hit();
            App.I.Fx.Burst(bossRoot.position + new Vector3(Random.Range(-1.5f, 1.5f), 2.5f + Random.Range(0, 2f), -1.5f), Art.Hex("#E2C2FF"), 2, 4f, 0.25f, -10f, 0.35f);
            UpdateHud();
        }

        void FloatText(string s, Color c, Vector3 pos, float h)
        {
            var tm = RoadKit.Text(root, s, h, c, 30);
            tm.transform.position = pos;
            floats.Add((tm, 1f));
        }

        void UpdateHud()
        {
            if (sim.state == ShootState.Boss) hud.SetCounter("Can " + sim.hearts + "  ·  boss vuruluyor", 1 - sim.bossHp / (float)sim.bossMax);
            else hud.SetCounter("Can " + sim.hearts + "  ·  " + sim.coins, Mathf.Clamp01(sim.dist / (sim.bossZ - ShootSim.StopGap)));
        }

        // ------------------------------------------------------------ döngü

        void Update()
        {
            if (sim == null) return;
            if (upg && sim.state != ShootState.Ready) Destroy(upg.gameObject);
            if (warn) warn.color = new Color(1, 0.15f, 0.1f, 0.2f + 0.25f * Mathf.Abs(Mathf.Sin(t * 14f)));
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            t += dt;
            HandleInput();
            if (AutoPlay) { sim.Begin(); tx = sim.AutoSteer(); }
            if (sim.state != ShootState.Ready && tip) tip.gameObject.SetActive(false);
            sim.px = Mathf.Clamp(sim.px + (tx - sim.px) * Mathf.Min(1, dt * 12f), -ShootSim.MaxX, ShootSim.MaxX);
            var prev = sim.state;
            sim.Step(dt);
            if (prev != sim.state || sim.state == ShootState.Run) UpdateHud();
            Render(dt);
            UpdateCamera(false);
        }

        void HandleInput()
        {
            if (sim.state == ShootState.End) { dragging = false; return; }
            if (Input.GetMouseButtonDown(0) && !App.I.PointerOverUI())
            {
                dragging = true;
                sx = Input.mousePosition.x;
                spx = tx;
                sim.Begin();
            }
            if (Input.GetMouseButtonUp(0)) dragging = false;
            if (dragging) tx = Mathf.Clamp(spx + (Input.mousePosition.x - sx) / (Scr.W * 0.42f) * ShootSim.MaxX * 1.15f, -ShootSim.MaxX, ShootSim.MaxX);
            if (Input.GetKeyDown(KeyCode.LeftArrow)) { sim.Begin(); tx = Mathf.Clamp(tx - 1f, -ShootSim.MaxX, ShootSim.MaxX); }
            if (Input.GetKeyDown(KeyCode.RightArrow)) { sim.Begin(); tx = Mathf.Clamp(tx + 1f, -ShootSim.MaxX, ShootSim.MaxX); }
        }

        void Render(float dt)
        {
            bool running = sim.state == ShootState.Run;
            hero.position = new Vector3(sim.px, 0, sim.dist);
            float ph = t * 11f;
            heroSr.sprite = running && Mathf.Sin(ph) > 0 ? climbB : climbA;
            heroSr.transform.localPosition = new Vector3(0, 0.9f + (running ? Mathf.Abs(Mathf.Sin(ph)) * 0.12f : 0), 0);
            hurtT = Mathf.Max(0, hurtT - dt);
            heroSr.color = hurtT > 0 && Mathf.Sin(t * 40) > 0 ? Art.Hex("#FF8080") : Color.white;
            recoil = Mathf.Max(0, recoil - dt * 14f);
            gunPop = Mathf.Max(0, gunPop - dt * 3f);
            gunSr.transform.localPosition = new Vector3(0.45f, 1.05f - recoil * 0.08f, -0.1f);
            gunSr.transform.localScale = Vector3.one * (1.25f + gunPop * 0.6f);

            // mermiler
            var gone = new List<Bullet>();
            foreach (var kv in bulletViews)
            {
                if (!sim.bullets.Contains(kv.Key)) { gone.Add(kv.Key); continue; }
                var b = kv.Key;
                kv.Value.head.transform.position = new Vector3(b.x, 1.25f, b.z);
                kv.Value.tail.transform.position = new Vector3(b.x - b.vx * 0.02f, 1.25f, b.z - 0.6f);
            }
            foreach (var b in gone)
            {
                var pair = bulletViews[b];
                pair.head.gameObject.SetActive(false);
                pair.tail.gameObject.SetActive(false);
                bulletPool.Push(pair);
                bulletViews.Remove(b);
            }

            // hedefler
            foreach (var kv in views)
            {
                var e = kv.Key; var v = kv.Value;
                if (e.dead || !v.go.activeInHierarchy) continue;
                v.punch = Mathf.Max(0, v.punch - dt * 6f);
                if (e.kind == Kind.Gate)
                {
                    if (v.lastVal != e.val)
                    {
                        v.lastVal = e.val;
                        v.value.text = e.ValText;
                        v.value.transform.parent.GetChild(v.value.transform.GetSiblingIndex() - 1).GetComponent<TextMesh>().text = e.ValText;
                        v.panel.sprite = Run.RunGame.GatePanel(e.val >= 0);
                    }
                    v.panel.transform.localScale = Vector3.one * (1 + v.punch * 0.06f);
                    continue;
                }
                if (e.kind == Kind.Enemy)
                {
                    v.go.transform.position = new Vector3(e.x, 0, e.z);
                    string baseName = e.maxHp >= 30 ? "slime_fire_walk_" : e.maxHp >= 10 ? "slime_spike_walk_" : "slime_normal_walk_";
                    v.body.sprite = Art.Enemy(baseName + (Mathf.Sin(t * 8 + e.x) > 0 ? "a" : "b"));
                }
                if (e.kind == Kind.Crate && v.icon) v.icon.localRotation = Quaternion.Euler(0, 0, 62 + Mathf.Sin(t * 3) * 12);
                v.body.color = v.punch > 0.6f ? Art.Hex("#FFB3B3") : (e.kind == Kind.Barrel && e.maxHp >= 50 ? Art.Hex("#C9D1E6") : Color.white);
                float s = 1 + v.punch * 0.12f;
                v.go.transform.localScale = new Vector3(s, 1 / s, 1);
                if (v.lastHp != e.hp) { v.lastHp = e.hp; v.label.text = Mathf.Max(0, e.hp).ToString(); RoadKit.FitPill(v.pill, v.label); }
            }

            // boss
            bossRoot.position = new Vector3(0, 0, sim.bossZ);
            if (shownBoss != sim.bossHp) { shownBoss = sim.bossHp; bossLabel.text = boss.Name + "  " + sim.bossHp; RoadKit.FitPill(bossPill, bossLabel); }
            boss.SetHp(sim.bossHp / (float)Mathf.Max(1, sim.bossMax));
            boss.Tick(t, Time.deltaTime, sim.state == ShootState.Boss);
            if (sim.bossHp <= 0 && bossRoot.gameObject.activeSelf)
            {
                App.I.Fx.Burst(bossRoot.position + Vector3.up * 3f, Art.Hex("#D2A8FF"), 60, 10f, 0.6f, -12f, 1.2f);
                App.I.Fx.Burst(bossRoot.position + Vector3.up * 3f, Art.Hex("#FFC83A"), 80, 10f, 0.5f, -10f, 1.5f);
                App.I.Fx.Burst(bossRoot.position + Vector3.up * 3f, Color.white, 30, 14f, 0.4f, -8f, 0.6f);
                Sfx.Play("coin", 1f, 0.8f);
                App.I.Shake(1f);
                bossRoot.gameObject.SetActive(false);
            }

            for (int i = floats.Count - 1; i >= 0; i--)
            {
                var f = floats[i];
                f.life -= dt * 1.3f;
                // kameraya doğru değil, ileri ve biraz yukarı süzülür; böylece büyüyüp ekranı kaplamaz
                f.tm.transform.position += (Vector3.up * 0.6f + Vector3.forward * (ShootSim.Speed + 2.5f)) * dt;
                f.tm.transform.localScale = Vector3.one * Mathf.Lerp(0.75f, 1f, f.life);
                var c = f.tm.color; c.a = Mathf.Clamp01(f.life * 1.4f); f.tm.color = c;
                if (f.life <= 0) { Destroy(f.tm.gameObject); floats.RemoveAt(i); }
                else floats[i] = f;
            }
            RoadKit.PlaceHills(hills, sim.dist);
        }

        void UpdateCamera(bool snap)
        {
            float target = sim.px * 0.4f;
            camX = snap ? target : Mathf.Lerp(camX, target, Time.deltaTime * 5f);
            RoadKit.Follow(camX, sim.dist, sim.state == ShootState.Boss ? 9.5f : 8.5f, 6.4f, 20f);
        }
    }
}
