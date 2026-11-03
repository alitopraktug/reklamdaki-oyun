using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RO
{
    public interface IMiniGame
    {
        void Begin(int level);
        void Stop();
    }

    /// Reklamla "kaldığın yerden devam" destekleyen oyunlar (Ordu Koşusu, Silahşör, Arı Kalkanı).
    public interface IRevivable
    {
        bool CanRevive { get; }
        void Revive();
    }

    /// Sonuç ekranındaki isteğe bağlı ödül düğmesi.
    public class RewardOffer
    {
        public Reward kind;
        public string label;
        public int coins;
        public Action<int> granted;
        public int goldCost;
        public Func<bool> goldRevive;   // altınla devam (yalnızca kaybedince)
    }

    public class GameDef
    {
        public string id, title, desc, icon;
        public int levels;
        public bool ready;
        public Func<IMiniGame> create;
    }

    /// Oyun üst bilgisi: başlık, ipucu ve altın sayacı.
    public class Hud
    {
        public RectTransform root, counterBox;
        public Text counter;
        public RectTransform barFill;

        public void SetCounter(string text, float frac)
        {
            counter.text = text;
            barFill.anchorMax = new Vector2(Mathf.Clamp01(frac), 1);
        }
    }

    /// Uygulamanın tek giriş noktası: kamera, arayüz, menü, sonuç ekranı ve oyunlar arası geçiş.
    public class App : MonoBehaviour
    {
        public static App I;
        public Camera Cam;
        public Canvas Canvas;
        public RectTransform Safe;
        public Transform World;
        public Fx Fx;
        public readonly List<GameDef> Games = new List<GameDef>();

        RectTransform menu, menuContent, hudRoot, resultRoot;
        Fader fader;
        GameObject levelIntro;
        public bool IntroShowing => levelIntro != null;
        CanvasScaler scaler;
        public bool Landscape { get; private set; }
        public static event Action<bool> LandscapeChanged;   // ekran görüntüsü aracı kendi çerçevesini çevirir

        /// Yalnızca yatay oynanan oyunlar için (Çağlar Boyu Savaş). Çıkınca dikeye döner.
        public void SetLandscape(bool on)
        {
            if (Landscape == on) return;
            Landscape = on;
            scaler.referenceResolution = on ? new Vector2(1920, 1080) : new Vector2(1080, 1920);
            LandscapeChanged?.Invoke(on);
#if UNITY_ANDROID || UNITY_IOS
            Screen.orientation = on ? ScreenOrientation.LandscapeLeft : ScreenOrientation.Portrait;
#elif !UNITY_EDITOR
            Screen.SetResolution(on ? 1170 : 540, on ? 540 : 1170, false);
#endif
        }
        string lastHint = "";
        IMiniGame current;
        GameDef curDef;
        int curLevel;
        float shake;
        SpriteRenderer bg;

        void Awake()
        {
            I = this;
            Application.targetFrameRate = 60;
            Input.multiTouchEnabled = true;
            UI.Init();
            Sfx.Init(gameObject);
            Music.Init(gameObject);
            // bulut kaydı: menü kurulmadan önce çekilir ki ilerleme doğru görünsün
            var cloud = gameObject.AddComponent<CloudSync>();
            cloud.Pulled += () => { if (menu != null && menu.gameObject.activeSelf) RefreshMenu(); };
            // para kazanma: bulut çekildikten sonra kurulur ki destekçi durumu doğru okunsun
            Monetize.Init(gameObject).Changed += () => { if (menu != null && menu.gameObject.activeSelf) RefreshMenu(); };
            cloud.Pulled += Monetize.I.Reload;

            Cam = Camera.main;
            if (Cam == null)
            {
                var go = new GameObject("Main Camera") { tag = "MainCamera" };
                Cam = go.AddComponent<Camera>();
                go.AddComponent<AudioListener>();
            }
            Cam.orthographic = true;
            Cam.orthographicSize = 10;
            Cam.transform.position = new Vector3(0, 0, -10);
            Cam.clearFlags = CameraClearFlags.SolidColor;
            Cam.backgroundColor = Art.Hex("#1A2C86");

            World = new GameObject("World").transform;
            Fx = new GameObject("Fx").AddComponent<Fx>();
            bg = new GameObject("Background").AddComponent<SpriteRenderer>();
            bg.sortingOrder = -1000;
            SetBackground(Art.Hex("#4483F7"), Art.Hex("#1A2C86"));

            BuildCanvas();
            RegisterGames();
            BuildMenu();
            ShowMenuNow();
            // ilk açılışta rehber, logo ekranının altında hazır bekler
            // ilk açılış: rehberin "Başla!" düğmesi menüye değil doğrudan Pim Çek 1'e götürür
            if (!Settings.GuideSeen) Guide.Show(Canvas.transform, () =>
            {
                if (Save.Progress("pin") == 0) StartGame(Games.Find(g => g.id == "pin"), 0);
            });
            Intro.Splash(Canvas.transform);
        }

        void RegisterGames()
        {
            Games.Add(new GameDef { id = "pin", title = "Pim Çek", desc = "Pimleri doğru sırayla çek. Altın kahramana, lav uzağa.", icon = "Characters/character_beige_front", levels = Pin.PinLevels.All.Length, ready = true, create = () => new GameObject("PinGame").AddComponent<Pin.PinGame>() });
            Games.Add(new GameDef { id = "run", title = "Ordu Koşusu", desc = "Kapılardan geç, ordunu büyüt, sondaki devi yen.", icon = "Characters/character_yellow_climb_a", levels = Run.RunLevels.Count, ready = true, create = () => new GameObject("RunGame").AddComponent<Run.RunGame>() });
            Games.Add(new GameDef { id = "shoot", title = "Silahşör", desc = "Koş, ateş et, kapılarla güçlen. Sandıkları kır, yeni silah kap.", icon = "gun", levels = Shoot.ShootLevels.Count, ready = true, create = () => new GameObject("ShootGame").AddComponent<Shoot.ShootGame>() });
            Games.Add(new GameDef { id = "sort", title = "Renkli Su", desc = "Suları dök, her tüpte tek renk kalsın.", icon = "Tiles/gem_blue", levels = Sort.SortSim.Count, ready = true, create = () => new GameObject("SortGame").AddComponent<Sort.SortGame>() });
            Games.Add(new GameDef { id = "bee", title = "Arı Kalkanı", desc = "Bir çizgi çiz, kahramanı arılardan koru.", icon = "Enemies/bee_a", levels = Bee.BeeLevels.Count, ready = true, create = () => new GameObject("BeeGame").AddComponent<Bee.BeeGame>() });
            Games.Add(new GameDef { id = "war", title = "Çağlar Boyu Savaş", desc = "Kısa ya da uzun savaş seç. Asker gönder, kule kur, çağ atla.", icon = "Characters/character_purple_front", levels = War.AgeWarSim.Levels, ready = true, create = () => new GameObject("AgeWarGame").AddComponent<War.AgeWarGame>() });
            Games.Add(new GameDef { id = "town", title = "Kasabam", desc = "Kazandığın altınla bina kur ve geliştir. Binalar sen yokken de altın biriktirir.", icon = "Tiles/bricks_brown", levels = 0, ready = true, create = () => new GameObject("TownGame").AddComponent<Town.TownGame>() });
            Games.Add(new GameDef { id = "party", title = "Parti Modu", desc = "Aynı telefonda 2–4 kişi: refleks oyunları ve arabalı yarışlar.", icon = "Tiles/hud_player_pink", levels = 0, ready = true, create = () => new GameObject("PartyGame").AddComponent<Party.PartyGame>() });
        }

        public void SetBackground(Color top, Color bottom)
        {
            bg.sprite = Art.Gradient(ColorUtility.ToHtmlStringRGB(top) + ColorUtility.ToHtmlStringRGB(bottom), top, bottom);
        }

        void LateUpdate()
        {
            float h = Cam.orthographicSize * 2, w = h * Cam.aspect;
            if (bg.sprite != null)
            {
                var sz = bg.sprite.bounds.size;
                bg.transform.localScale = new Vector3(w / sz.x * 1.1f, h / sz.y * 1.1f, 1);
            }
            shake = Mathf.Max(0, shake - Time.deltaTime * 2.5f);
            Vector2 o = shake > 0 ? UnityEngine.Random.insideUnitCircle * shake * 0.35f : Vector2.zero;
            if (CustomCamera)
            {
                Cam.transform.rotation = CamRot;
                Cam.transform.position = CamPos + Cam.transform.right * o.x + Cam.transform.up * o.y;
            }
            else
            {
                Cam.transform.rotation = Quaternion.identity;
                Cam.transform.position = new Vector3(o.x, o.y, -10);
            }
            if (Input.GetKeyDown(KeyCode.Escape)) Back();
#if UNITY_EDITOR
            // mağaza görselleri için: Game penceresini 1320x2868 yap, F12'ye bas → StoreArt/raw/
            if (Input.GetKeyDown(KeyCode.F12))
            {
                Directory.CreateDirectory("StoreArt/raw");
                string file = "StoreArt/raw/shot_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png";
                ScreenCapture.CaptureScreenshot(file);
                Debug.Log("Ekran görüntüsü: " + file);
            }
#endif
        }

        public void Shake(float amount) => shake = Mathf.Max(shake, amount);

        /// Reklam ya da paylaşım menüsü açılırken uygulama arka plana geçer; bu durumda duraklatma penceresi açılmasın.
        public static bool ExternalUi;
        GameObject pauseRoot;

        /// Telefon arka plana alınınca (arama, bildirim, ana ekran) oyun duraklar; dönünce "Devam" beklenir.
        void OnApplicationPause(bool paused)
        {
            if (!paused) { ExternalUi = false; return; }
            if (ExternalUi || current == null || resultRoot != null || pendingResult != null || pauseRoot != null) return;
            if (curDef != null && curDef.id == "party") return;   // parti oyunlarında herkes ekranda: duraklatma kendi menüsünde
            ShowPause();
        }

        void ShowPause()
        {
            Time.timeScale = 0;
            var m = Modal.Build(Canvas.transform, "Pause", "DURAKLATILDI", 700, false);
            pauseRoot = m.gameObject;
            m.Text("Oyun seni bekliyor.", 42, 120);
            m.Button("Green", "Devam", 48, UI.Ink, () => { Time.timeScale = 1; m.Close(); });
            m.Button("Grey", "Menüye dön", 42, UI.Ink, () => { Time.timeScale = 1; m.Close(); ShowMenu(); });
            m.Fit();
        }

        /// Android geri tuşu: önce en üstteki pencere kapanır; oyundaysa çıkış sorulur; menüdeyse oyundan çıkış sorulur.
        void Back()
        {
            // geçiş ya da gecikmeli sonuç sürerken geri tuşu bir şey yapmasın (yarım kalan ekran olmasın)
            if (fader != null && fader.Busy) return;
            if (pendingResult != null) return;
            if (pauseRoot != null) { Time.timeScale = 1; pauseRoot.GetComponent<Modal>().Close(); return; }
            var reward = FindAnyObjectByType<RewardShow>();
            if (reward != null) { reward.OnPointerDown(null); return; }
            if (FindAnyObjectByType<FakeAdScreen>() != null) return;
            var modals = FindObjectsByType<Modal>(FindObjectsSortMode.None);
            if (modals.Length > 0)
            {
                // en üstte görünen pencere kapansın
                Modal top = modals[0];
                foreach (var md in modals) if (md.transform.GetSiblingIndex() > top.transform.GetSiblingIndex()) top = md;
                top.Close();
                return;
            }
            if (SettingsPanel.Open != null) { SettingsPanel.Open.Close(); return; }
            var guide = FindAnyObjectByType<Guide>();
            if (guide != null) { guide.Close(); return; }
            if (current == null && Party.PartyHub.IsOpen) { Party.PartyHub.CloseOpen(); return; }
            if (resultRoot != null) { ShowMenu(); return; }
            if (current != null)
            {
                var m = Modal.Build(Canvas.transform, "Quit", "ÇIKIŞ", 700);
                m.Text("Menüye dönmek istiyor musun? Bu bölümdeki ilerlemen kaybolur.", 40, 160);
                m.Button("Red", "Evet, menüye dön", 44, Color.white, () => { m.Close(); ShowMenu(); });
                m.Button("Green", "Hayır, oynamaya devam", 44, UI.Ink, m.Close);
                m.Fit();
                return;
            }
            var q = Modal.Build(Canvas.transform, "Exit", "ÇIKIŞ", 700);
            q.Text("Oyundan çıkmak istiyor musun?", 42, 120);
            q.Button("Red", "Çık", 44, Color.white, Application.Quit);
            q.Button("Green", "Kal", 44, UI.Ink, q.Close);
            q.Fit();
        }

        // 3D oyunlar (Ordu Koşusu) kamerayı kendisi yönetir; çıkışta 2D'ye döner.
        [NonSerialized] public bool CustomCamera;
        [NonSerialized] public Vector3 CamPos;
        [NonSerialized] public Quaternion CamRot = Quaternion.identity;

        public void UsePerspective(float fov, Color sky)
        {
            CustomCamera = true;
            Cam.orthographic = false;
            Cam.fieldOfView = fov;
            Cam.nearClipPlane = 0.1f;
            Cam.farClipPlane = 400f;
            Cam.backgroundColor = sky;
            Cam.transparencySortMode = TransparencySortMode.Perspective;
            bg.enabled = false;
        }

        void ResetCamera()
        {
            CustomCamera = false;
            Cam.orthographic = true;
            Cam.orthographicSize = 10;
            Cam.nearClipPlane = 0.3f;
            Cam.farClipPlane = 1000f;
            Cam.backgroundColor = Art.Hex("#1A2C86");
            Cam.transparencySortMode = TransparencySortMode.Default;
            bg.enabled = true;
        }

        public bool PointerOverUI()
        {
            var es = EventSystem.current;
            if (es == null) return false;
            if (Input.touchCount > 0) return es.IsPointerOverGameObject(Input.GetTouch(0).fingerId);
            return es.IsPointerOverGameObject();
        }

        // ------------------------------------------------------------ canvas

        void BuildCanvas()
        {
            var go = new GameObject("Canvas", typeof(RectTransform));
            Canvas = go.AddComponent<Canvas>();
            Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            Canvas.sortingOrder = 10;
            var cs = scaler = go.AddComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1080, 1920);
            cs.matchWidthOrHeight = 0f;
            go.AddComponent<GraphicRaycaster>();
            Safe = UI.Node(go.transform, "Safe").Fill(0, 0, 1, 1);
            Safe.gameObject.AddComponent<SafeArea>();
            fader = Fader.Create(go.transform);
            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<StandaloneInputModule>();
            }
        }

        // ------------------------------------------------------------ menu

        void BuildMenu()
        {
            menu = UI.Node(Safe, "Menu").Fill(0, 0, 1, 1);

            // süs: arkada süzülen altınlar ve yıldızlar
            var deco = UI.Node(menu, "Deco").Fill(0, 0, 1, 1);
            var rnd = new System.Random(7);
            string[] decoSprites = { "Tiles/coin_gold", "Tiles/star", "Tiles/gem_yellow", "Tiles/coin_gold", "Tiles/gem_blue", "Tiles/star", "Tiles/coin_gold" };
            for (int i = 0; i < decoSprites.Length; i++)
            {
                var im = UI.Img(deco, Art.Load(decoSprites[i]), new Color(1, 1, 1, 0.16f), "deco");
                float s = 120 + (float)rnd.NextDouble() * 110;
                im.rectTransform.At((float)rnd.NextDouble(), 0.08f + (float)i / decoSprites.Length * 0.9f, .5f, .5f, 0, 0, s, s);
                var f = im.gameObject.AddComponent<Floaty>();
                f.amp = 18; f.speed = 0.6f + (float)rnd.NextDouble() * 0.6f; f.spin = 14; f.phase = i;
            }

            var scroll = UI.Node(menu, "Scroll").Fill(0, 0, 1, 1);
            var sr = scroll.gameObject.AddComponent<ScrollRect>();
            sr.horizontal = false;
            sr.scrollSensitivity = 40;
            var vp = UI.Node(scroll, "Viewport").Fill(0, 0, 1, 1);
            vp.gameObject.AddComponent<RectMask2D>();
            vp.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0);
            menuContent = UI.Node(vp, "Content");
            menuContent.anchorMin = new Vector2(0, 1);
            menuContent.anchorMax = new Vector2(1, 1);
            menuContent.pivot = new Vector2(0.5f, 1);
            menuContent.anchoredPosition = Vector2.zero;
            menuContent.sizeDelta = Vector2.zero;
            var vl = menuContent.gameObject.AddComponent<VerticalLayoutGroup>();
            vl.padding = new RectOffset(48, 48, 36, 90);
            vl.spacing = 34;
            vl.childControlWidth = vl.childControlHeight = true;
            vl.childForceExpandWidth = true;
            vl.childForceExpandHeight = false;
            menuContent.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            sr.viewport = vp;
            sr.content = menuContent;
        }

        void RefreshMenu()
        {
            UI.Clear(menuContent);

            // üst satır: ayarlar ve altın
            var top = UI.Node(menuContent, "Top");
            UI.Size(top, 110);
            var gearBtn = UI.Btn(top, Art.Ui("Blue", "button_square_depth_gradient"), null, 0, Color.white, () => SettingsPanel.Show(Canvas.transform));
            gearBtn.GetComponent<RectTransform>().At(0, .5f, 0, .5f, 0, 0, 110, 110);
            var gear = UI.Img(gearBtn.transform, Art.Gear(), Color.white, "gear");
            gear.rectTransform.Fill(0, 0, 1, 1, 20, 26, 20, 14);
            var pill = UI.Img(top, Art.RoundRect("pill", 128, 96, 48, Art.Hex("#10267A"), Art.Hex("#0B1D63"), Art.Hex("#081650"), 4), Color.white, "coins");
            pill.rectTransform.At(1, .5f, 1, .5f, 0, 0, 260, 92);
            var coin = UI.Img(pill.transform, Art.Tile("hud_coin"), Color.white);
            coin.rectTransform.At(0, .5f, 0, .5f, 10, 0, 76, 76);
            var ct = UI.Txt(pill.transform, Save.Coins.ToString(), 48, Color.white, TextAnchor.MiddleRight);
            ct.rectTransform.Fill(0, 0, 1, 1, 90, 4, 28, 0);

            // destek ekranı: destekçiyse sarı kalp
            bool supporter = Monetize.I.sim.supporter;
            var heartBtn = UI.Btn(top, Art.Ui(supporter ? "Yellow" : "Blue", "button_square_depth_gradient"), null, 0, Color.white, () => SupportPanel.Show(Canvas.transform));
            heartBtn.GetComponent<RectTransform>().At(0, .5f, 0, .5f, 130, 0, 110, 110);
            var heart = UI.Img(heartBtn.transform, Art.Tile("heart"), Color.white, "heart");
            heart.rectTransform.Fill(0, 0, 1, 1, 18, 24, 18, 12);

            // tek dokunuşla ses: müziği ve efektleri birlikte kapatır/açar (ayrıntısı Ayarlar'da)
            bool soundOn = RO.Settings.Music || RO.Settings.Sound;
            var mute = UI.Btn(top, Art.Ui(soundOn ? "Blue" : "Grey", "button_square_depth_gradient"), null, 0, Color.white, () =>
            {
                bool on = !(RO.Settings.Music || RO.Settings.Sound);
                RO.Settings.Music = on;
                RO.Settings.Sound = on;
                RefreshMenu();
            });
            mute.GetComponent<RectTransform>().At(0, .5f, 0, .5f, 260, 0, 110, 110);
            var spk = UI.Img(mute.transform, Art.Speaker(soundOn), Color.white, "speaker");
            spk.rectTransform.Fill(0, 0, 1, 1, 20, 26, 20, 14);

            // günlük bonus altın: reklamla ya da destekçiye reklamsız
            if (Monetize.I.CanOffer(Reward.Bonus))
            {
                var bonus = UI.Btn(top, Art.Ui("Green", "button_rectangle_depth_gradient"), "+" + SupportSim.BonusCoins, 44, UI.Ink,
                    () => Monetize.I.Offer(Reward.Bonus, 0, c => { Sfx.Play("coin"); Toast.Show("+" + c + " altın!"); RefreshMenu(); }));
                bonus.GetComponent<RectTransform>().At(1, .5f, 1, .5f, -280, 0, 210, 100);
                bonus.transform.GetChild(0).GetComponent<RectTransform>().Fill(0, 0, 1, 1, 60, 16, 10, 4);
                var play = UI.Img(bonus.transform, Art.Ui("Extra", supporter ? "icon_arrow_up_dark" : "icon_play_dark"), Color.white);
                play.rectTransform.At(0, .5f, 0, .5f, 18, 6, 44, 44);
            }

            // logo
            var logo = UI.Node(menuContent, "Logo");
            UI.Size(logo, 230);
            var l1 = UI.Stroke(UI.Drop(UI.Txt(logo, "REKLAMDAKİ", 96, Color.white, TextAnchor.UpperLeft), Art.Hex("#0B1D63"), 10), Art.Hex("#0B1D63"), 4);
            l1.rectTransform.Fill(0, 0.5f, 1, 1);
            var l2 = UI.Stroke(UI.Drop(UI.Txt(logo, "OYUN", 128, UI.Sun, TextAnchor.LowerLeft), Art.Hex("#7A4A00"), 10), Art.Hex("#7A4A00"), 4);
            l2.rectTransform.Fill(0, -0.04f, 1, 0.56f);
            var star = UI.Img(logo, Art.Tile("star"), Color.white);
            star.rectTransform.At(1, 0, 1, 0, -20, 10, 150, 150);
            var fl = star.gameObject.AddComponent<Floaty>(); fl.spin = 12;

            var sub = UI.Drop(UI.Txt(menuContent, "Reklamda gördüğün o oyunlar. Bu sefer gerçekten öyle.", 34, new Color(1, 1, 1, .88f), TextAnchor.UpperLeft, false), new Color(0, 0, 0, .25f), 3);
            UI.Size(sub, 60);

            // kademeli açılım: yeni oyuncu her şeyi birden görmesin. 3 bölümde günlük ödül ve diğer oyunlar,
            // 5'te görevler ve kasaba, 8'de parti, Tabu ve boss koleksiyonu
            int played = MenuUnlock.Played(Games);
            ContinueCard();
            if (played >= MenuUnlock.Daily) DailyStrip();
            if (played >= MenuUnlock.Quests) QuestCard();

            // arkadaşlarla oynanan kısım öne: oyunu en çok yayan bu
            if (played >= MenuUnlock.Party)
            {
                SectionLabel("ARKADAŞLARLA");
                GameCard(Games.Find(g => g.id == "party"));
                TabuCard(Games.Find(g => g.id == "party"));
            }
            SectionLabel("TEK KİŞİLİK");
            foreach (var d in Games)
                if (d.id != "party" && d.id != "town" && (played >= MenuUnlock.Games || d.id == "pin" || Save.Progress(d.id) > 0)) GameCard(d);
            if (played >= MenuUnlock.Party) BossShelf();
            if (played >= MenuUnlock.Quests)
            {
                SectionLabel("KASABAM");
                TownCard(Games.Find(g => g.id == "town"));
            }
            string nextUnlock = MenuUnlock.NextText(played);
            if (nextUnlock != null)
            {
                var lockT = UI.Txt(menuContent, nextUnlock, 36, UI.Sun, TextAnchor.MiddleCenter, false);
                UI.Size(lockT, 120);
            }

            bool cloudOn = CloudSync.I != null && CloudSync.I.store.Available;
            var foot = UI.Txt(menuContent, cloudOn ? "İlerlemen bu cihazda ve " + CloudSync.I.store.Name + " üzerinde saklanır." : "İlerlemen bu cihazda saklanır.", 30, new Color(1, 1, 1, .55f), TextAnchor.MiddleCenter, false);
            UI.Size(foot, 60);
        }

        /// "Devam et": en son oynanan oyunun sıradaki bölümüne tek dokunuş (ilk açılışta Pim Çek).
        void ContinueCard()
        {
            var d = Games.Find(g => g.id == PlayerPrefs.GetString("lastGame", "pin") && g.levels > 0) ?? Games.Find(g => g.id == "pin");
            int done = Save.Progress(d.id), next = done >= d.levels ? 0 : done;
            bool boss = BossView.IsGiant(next);
            var b = UI.Btn(menuContent, Art.Ui(boss ? "Red" : "Yellow", "button_rectangle_depth_gradient"), null, 0, Color.white, () => StartGame(d, next));
            UI.Size(b, 170);
            // aynı anda tek nabız: hazır günlük ödül varsa o atar, yoksa devam kartı
            var dailyNow = new DailySim(PlayerPrefs.GetInt("dailyDay", 0), PlayerPrefs.GetInt("dailyLast", -1));
            if (!dailyNow.Ready(Monetize.Today) || MenuUnlock.Played(Games) < MenuUnlock.Daily) b.gameObject.AddComponent<Breathe>();
            var icon = UI.Img(b.transform, d.icon == "gun" ? Art.Gun(1) : Art.Load(d.icon), Color.white, "icon");
            icon.rectTransform.At(0, .5f, 0, .5f, 30, 8, 120, 120);
            var k = UI.Txt(b.transform, done >= d.levels ? "TEKRAR OYNA" : boss ? "BOSS SENİ BEKLİYOR" : "DEVAM ET", 30, boss ? Color.white : Art.Hex("#7A4A00"), TextAnchor.UpperLeft);
            k.rectTransform.Fill(0, 0, 1, 1, 170, 90, 110, 22);
            var t = UI.Txt(b.transform, d.title + " · Bölüm " + (next + 1), 52, boss ? Color.white : UI.Ink, TextAnchor.LowerLeft);
            t.rectTransform.Fill(0, 0, 1, 1, 170, 26, 110, 70);
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 32; t.resizeTextMaxSize = 52;
            var play = UI.Img(b.transform, Art.Ui("Extra", boss ? "icon_play_light" : "icon_play_dark"), Color.white, "play");
            play.rectTransform.At(1, .5f, 1, .5f, -36, 8, 70, 70);
        }

        /// 7 günlük giriş şeridi: geçmiş günler soluk, bugünkü kutu nefes alır; seri koptuysa reklamla kurtarılabilir.
        void DailyStrip()
        {
            int today = Monetize.Today;
            var daily = new DailySim(PlayerPrefs.GetInt("dailyDay", 0), PlayerPrefs.GetInt("dailyLast", -1));
            daily.ClampClock(today);
            void Persist() { PlayerPrefs.SetInt("dailyDay", daily.day); PlayerPrefs.SetInt("dailyLast", daily.lastClaim); PlayerPrefs.Save(); }
            bool ready = daily.Ready(today);
            int slot = ready ? daily.Slot(today) : (daily.day + DailySim.Rewards.Length - 1) % DailySim.Rewards.Length;

            var card = UI.Panel(menuContent, "daily", Art.Hex("#2B3FA8"), Art.Hex("#1B2A7A"), Art.Hex("#0B1D63"));
            UI.Size(card.transform.parent, 300);
            string head = ready ? "GÜNLÜK ÖDÜL · " + (slot + 1) + ". gün"
                : daily.day == 0 ? "Haftayı tamamladın! Yarın yeni seri: +" + DailySim.Rewards[0] + " altın"
                : "Yarın " + (daily.day + 1) + ". gün: +" + DailySim.Rewards[daily.day] + " altın";
            bool rescue = ready && daily.Broken(today) && daily.day > 0 && Monetize.I.CanOffer(Reward.Streak);
            bool warned = false;
            var h = UI.Txt(card.transform, head, 36, UI.Sun, TextAnchor.UpperLeft);
            h.rectTransform.Fill(0, 1, 1, 1, 30, -70, 30, 20);
            var row = UI.Node(card.transform, "days").Fill(0, 0, 1, 1, 24, 24, 24, 84);
            var hl = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 10; hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = hl.childForceExpandHeight = true;
            for (int i = 0; i < DailySim.Rewards.Length; i++)
            {
                bool past = i < slot || (!ready && i == slot), now = ready && i == slot, big = i == DailySim.Rewards.Length - 1;
                var box = UI.Btn(row, Art.RoundRect(now ? "daynow" : past ? "daypast" : "dayfut", 96, 128, 30,
                    Art.Hex(now ? "#FFE27A" : past ? "#3B4A8E" : big ? "#B84DFF" : "#3F5BD0"), Art.Hex(now ? "#F0A800" : past ? "#2E3A70" : big ? "#7A2BD6" : "#2B43A8"), Art.Hex("#0B1D63"), 4),
                    null, 0, Color.white, () =>
                    {
                        if (!now) return;
                        if (rescue && !warned)
                        {
                            warned = true;
                            Toast.Show("Serin koptu! Yeşil düğmeyle kurtarabilirsin. Yine de almak için tekrar dokun.");
                            return;
                        }
                        int got = Town.TownPerks.Apply(Town.TownPerks.Now.ChestBonus, daily.Claim(today));
                        Persist();
                        Save.Coins += got;
                        bool last = slot == DailySim.Rewards.Length - 1;
                        RewardShow.Play(last ? "7. GÜN BÜYÜK ÖDÜL!" : (slot + 1) + ". gün ödülü", got, last, RefreshMenu);
                    }, false);
                if (now) box.gameObject.AddComponent<Breathe>();
                var coin = UI.Img(box.transform, Art.Tile(big ? "gem_yellow" : "hud_coin"), past ? new Color(1, 1, 1, .35f) : Color.white, "c");
                coin.rectTransform.At(.5f, 1, .5f, 1, 0, -14, 64, 64);
                var a = UI.Txt(box.transform, past ? "Alındı" : "+" + DailySim.Rewards[i], past ? 22 : 30, now ? UI.Ink : Color.white, TextAnchor.LowerCenter);
                a.rectTransform.Fill(0, 0, 1, 1, 0, 14, 0, 0);
            }
            // seri koptuysa: reklamla (destekçiye reklamsız) kurtar
            if (rescue)
            {
                var save = UI.Btn(card.transform, Art.Ui("Green", "button_rectangle_depth_gradient"), (Monetize.I.sim.NeedsAd ? "Reklamla " : "") + (Monetize.I.sim.NeedsAd ? "seriyi kurtar (" : "Seriyi kurtar (") + (daily.day + 1) + ". gün)", 28, UI.Ink,
                    () => Monetize.I.Offer(Reward.Streak, 0, _ => { if (daily.Save(today)) { Persist(); Toast.Show("Serin kurtarıldı!"); } RefreshMenu(); }));
                save.GetComponent<RectTransform>().At(1, 1, 1, 1, -20, -14, 420, 64);
                Fit(save);
            }
        }

        /// Günlük 3 görev: ilerleme çubukları, biten görevde "Al" düğmesi, üçü bitince bonus.
        void QuestCard()
        {
            var q = Quests.Load();
            Quests.Save(q);
            var card = UI.Panel(menuContent, "quests", Art.Hex("#2E9A6A"), Art.Hex("#1D7550"), Art.Hex("#0B3A24"));
            UI.Size(card.transform.parent, 120 + 3 * 104 + (q.AllDone ? 90 : 0));
            var h = UI.Txt(card.transform, "GÜNLÜK GÖREVLER", 36, UI.Sun, TextAnchor.UpperLeft);
            h.rectTransform.Fill(0, 1, 1, 1, 30, -70, 260, 20);
            var bonus = UI.Txt(card.transform, "Üçü de: +" + QuestSim.AllBonus, 30, Color.white, TextAnchor.UpperRight);
            bonus.rectTransform.Fill(0, 1, 1, 1, 30, -70, 30, 24);
            for (int i = 0; i < 3; i++)
            {
                int ii = i;
                var quest = q.quests[i];
                var row = UI.Img(card.transform, Art.RoundRect("questrow", 160, 96, 36, new Color(0, 0, 0, .22f), new Color(0, 0, 0, .22f), Color.clear, 0), Color.white, "row");
                row.rectTransform.Fill(0, 1, 1, 1, 24, -(90 + (i + 1) * 104), 24, 90 + i * 104 + 8);
                var tx = UI.Txt(row.transform, quest.text, 32, Color.white, TextAnchor.UpperLeft);
                tx.rectTransform.Fill(0, 0, 1, 1, 24, 40, 230, 10);
                var bg = UI.Img(row.transform, Art.RoundRect("barbg", 64, 32, 16, Art.Hex("#06123F"), Art.Hex("#06123F"), Color.clear, 0), Color.white, "bar");
                bg.rectTransform.Fill(0, 0, 1, 0, 24, 14, 230, -36);
                var fh = UI.Node(bg.transform, "fh").Fill(0, 0, 1, 1, 4, 4, 4, 4);
                var fill = UI.Img(fh, Art.RoundRect("barfill", 64, 32, 12, Art.Hex("#FFE27A"), Art.Hex("#F0A800"), Color.clear, 0), Color.white, "f");
                fill.rectTransform.Fill(0, 0, Mathf.Clamp01(q.progress[i] / (float)quest.goal), 1);
                if (q.Claimed(i))
                {
                    var ok = UI.Txt(row.transform, "Alındı", 32, new Color(1, 1, 1, .6f), TextAnchor.MiddleRight);
                    ok.rectTransform.Fill(0, 0, 1, 1, 0, 0, 30, 0);
                }
                else if (q.CanClaim(i))
                {
                    var b = UI.Btn(row.transform, Art.Ui("Yellow", "button_rectangle_depth_gradient"), "Al +" + QuestSim.Reward, 32, UI.Ink, () =>
                    {
                        var qq = Quests.Load();
                        int got = qq.Claim(ii);
                        if (got <= 0) return;
                        Quests.Save(qq);
                        Save.Coins += got;
                        RewardShow.Play("Görev tamam!", got, false, RefreshMenu);
                    });
                    b.GetComponent<RectTransform>().At(1, .5f, 1, .5f, -14, 2, 200, 76);
                    b.gameObject.AddComponent<Breathe>();
                }
                else
                {
                    var pr = UI.Txt(row.transform, q.progress[i] + "/" + quest.goal, 34, UI.Sun, TextAnchor.MiddleRight);
                    pr.rectTransform.Fill(0, 0, 1, 1, 0, 0, 40, 0);
                }
            }
            if (q.AllDone)
            {
                bool can = q.CanClaimBonus;
                var b = UI.Btn(card.transform, Art.Ui(can ? "Yellow" : "Grey", "button_rectangle_depth_gradient"), can ? "Üçünü de bitirdin! +" + QuestSim.AllBonus : "Yarın yeni görevler", 36, UI.Ink, () =>
                {
                    var qq = Quests.Load();
                    int got = qq.ClaimBonus();
                    Quests.Save(qq);
                    if (got <= 0) return;
                    Save.Coins += got;
                    RewardShow.Play("Günün bütün görevleri!", got, true, RefreshMenu);
                });
                b.GetComponent<RectTransform>().Fill(0, 0, 1, 0, 24, 20, 24, -96);
                Fit(b);
                if (can) b.gameObject.AddComponent<Breathe>();
            }
        }

        static readonly string[] SoloGames = { "pin", "run", "shoot", "sort", "bee" };

        /// Boss koleksiyonu: 5 oyun × 3 dünya. Yenilen boss renkli, yenilmeyen gölge.
        /// Bir dünyanın beş bossu da yenilince o dünya için bir kerelik 300 altın.
        void BossShelf()
        {
            int owned = 0;
            foreach (var g in SoloGames) foreach (int lv in new[] { 9, 19, 29 }) if (Save.Stars(g, lv) > 0) owned++;
            SectionLabel("BOSS KOLEKSİYONU · " + owned + "/15");
            var card = UI.Panel(menuContent, "bosses", Art.Hex("#5A1E4A"), Art.Hex("#3A0F2E"), Art.Hex("#1F0A1F"));
            UI.Size(card.transform.parent, 3 * 170 + 60);
            for (int w = 0; w < 3; w++)
            {
                int lv = 9 + w * 10;
                var kind = BossView.For(lv);
                int beaten = 0;
                foreach (var g in SoloGames) if (Save.Stars(g, lv) > 0) beaten++;
                var row = UI.Node(card.transform, "world" + w).Fill(0, 1, 1, 1, 24, -(30 + (w + 1) * 170), 24, 30 + w * 170 + 10);
                var name = UI.Txt(row, Theme.Get(lv).name + "\n" + kind.name, 28, beaten > 0 ? UI.Sun : new Color(1, 1, 1, .45f), TextAnchor.MiddleLeft);
                name.rectTransform.Fill(0, 0, 0, 1, 6, 0, -230, 0);
                for (int gi = 0; gi < SoloGames.Length; gi++)
                {
                    bool got = Save.Stars(SoloGames[gi], lv) > 0;
                    var slot = UI.Img(row, Art.RoundRect("bossslot", 96, 96, 30, new Color(0, 0, 0, .3f), new Color(0, 0, 0, .3f), got ? UI.Sun : new Color(1, 1, 1, .15f), 4), Color.white, "slot");
                    slot.rectTransform.At(0, .5f, 0, .5f, 240 + gi * 150, 0, 136, 136);
                    var im = UI.Img(slot.transform, Art.Enemy(kind.rest), got ? kind.tint : new Color(0, 0, 0, .75f), "boss");
                    im.rectTransform.Fill(0, 0, 1, 1, 14, 14, 14, 14);
                    var gt = UI.Txt(slot.transform, Games.Find(x => x.id == SoloGames[gi]).title.Split(' ')[0], 20, got ? Color.white : new Color(1, 1, 1, .35f), TextAnchor.LowerCenter);
                    gt.rectTransform.Fill(0, 0, 1, 1, 0, -26, 0, 0);
                }
                string key = "bossset_" + w;
                if (beaten == SoloGames.Length && PlayerPrefs.GetInt(key, 0) == 0)
                {
                    int ww = w;
                    var b = UI.Btn(row, Art.Ui("Yellow", "button_rectangle_depth_gradient"), "+300", 32, UI.Ink, () =>
                    {
                        if (PlayerPrefs.GetInt("bossset_" + ww, 0) != 0) return;
                        PlayerPrefs.SetInt("bossset_" + ww, 1);
                        Save.Coins += 300;
                        RewardShow.Play(Theme.Get(ww * 10).name + " bossları toplandı!", 300, true, RefreshMenu);
                    });
                    b.GetComponent<RectTransform>().At(0, .5f, 0, .5f, 6, -50, 200, 64);
                    b.gameObject.AddComponent<Breathe>();
                }
            }
        }

        /// Düğme yazısı uzunsa kutuya sığacak kadar küçülsün.
        static void Fit(Button b)
        {
            var t = b.GetComponentInChildren<Text>();
            if (t == null) return;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 20;
            t.resizeTextMaxSize = t.fontSize;
            t.verticalOverflow = VerticalWrapMode.Truncate;
        }

        void SectionLabel(string s)
        {
            var t = UI.Drop(UI.Txt(menuContent, s, 50, Color.white, TextAnchor.LowerLeft), Art.Hex("#0B1D63"), 6);
            UI.Size(t, 80);
        }

        void GameCard(GameDef d)
        {
            bool party = d.id == "party";
            float h = party ? 400 : d.ready ? 380 : 250;
            var (top, bottom, border) = CardColors(d.id);
            var card = d.ready
                ? UI.Panel(menuContent, "card_" + d.id, top, bottom, border)
                : UI.Panel(menuContent, "card_" + d.id, Art.Hex("#E9EEFA"), Art.Hex("#C9D2E8"), Art.Hex("#55607F"));
            UI.Size(card.transform.parent, h);

            var iconBg = UI.Img(card.transform, Art.RoundRect("iconbg", 128, 128, 40, Art.Hex("#FFFFFF"), Art.Hex("#DCE6FF"), Art.Hex("#0B1D63"), 5), Color.white, "iconbg");
            iconBg.rectTransform.At(0, 1, 0, 1, 34, -34, 176, 176);
            var icon = UI.Img(iconBg.transform, d.icon == "gun" ? Art.Gun(1) : Art.Load(d.icon), d.ready ? Color.white : new Color(1, 1, 1, .6f));
            if (d.icon == "gun") icon.rectTransform.localRotation = Quaternion.Euler(0, 0, 20);
            icon.rectTransform.Fill(0, 0, 1, 1, 14, 14, 14, 14);

            var title = UI.Drop(UI.Txt(card.transform, d.title, 64, d.ready ? Color.white : Art.Hex("#4A4F66"), TextAnchor.UpperLeft), new Color(0, 0, 0, d.ready ? .25f : 0), 4);
            title.rectTransform.Fill(0, 1, 1, 1, 236, -112, 30, 28);
            // uzun adlar ("Çağlar Boyu Savaş") ikinci satıra taşıp açıklamanın üstüne binmesin: tek satıra sığacak kadar küçülür
            title.horizontalOverflow = HorizontalWrapMode.Wrap;
            title.verticalOverflow = VerticalWrapMode.Truncate;
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 36;
            title.resizeTextMaxSize = 64;
            var desc = UI.Txt(card.transform, d.desc, 34, d.ready ? UI.Soft : Art.Hex("#5C6178"), TextAnchor.UpperLeft, false);
            desc.rectTransform.Fill(0, 1, 1, 1, 236, -214, 34, 114);

            if (party) { PartyControls(card.transform, d); return; }

            if (!d.ready)
            {
                var tag = UI.Img(card.transform, Art.Ui("Yellow", "button_rectangle_depth_flat"), Color.white, "tag");
                tag.rectTransform.At(1, 0, 1, 0, -30, 30, 240, 74);
                var tt = UI.Txt(tag.transform, "YAKINDA", 32, UI.Ink);
                tt.rectTransform.Fill(0, 0, 1, 1, 0, 10, 0, 0);
                desc.rectTransform.Fill(0, 1, 1, 1, 236, -214, 290, 114);
                return;
            }

            int done = Save.Progress(d.id);
            int next = Mathf.Min(done, d.levels - 1);

            // ana eylem: kaldığın yerden devam
            title.rectTransform.Fill(0, 1, 1, 1, 236, -112, 330, 28);
            desc.rectTransform.Fill(0, 1, 1, 1, 236, -214, 300, 114);
            var play = UI.Btn(card.transform, Art.Ui("Yellow", "button_rectangle_depth_gradient"), done >= d.levels ? "Tekrar" : "Bölüm " + (next + 1), 42, UI.Ink, () => StartGame(d, next));
            play.GetComponent<RectTransform>().At(1, 1, 1, 1, -30, -40, 270, 116);
            play.transform.GetChild(0).GetComponent<RectTransform>().Fill(0, 0, 1, 1, 10, 18, 64, 4);
            var arrow = UI.Img(play.transform, Art.Ui("Extra", "icon_play_dark"), Color.white);
            arrow.rectTransform.At(1, .5f, 1, .5f, -18, 6, 46, 46);
            play.gameObject.AddComponent<Breathe>();

            // alt şerit: dünya, ilerleme çubuğu, yıldız ve bölüm seçimi
            var strip = UI.Img(card.transform, Art.RoundRect("cardstrip", 128, 64, 30, new Color(0, 0, 0, .22f), new Color(0, 0, 0, .22f), Color.clear, 0), Color.white, "strip");
            strip.rectTransform.Fill(0, 0, 1, 0, 30, 30, 30, -120);
            var world = UI.Txt(strip.transform, Theme.Get(next).name + " · " + Mathf.Min(done, d.levels) + "/" + d.levels, 32, Color.white, TextAnchor.UpperLeft);
            world.rectTransform.Fill(0, 0, 1, 1, 30, 0, 330, 14);
            var barBg = UI.Img(strip.transform, Art.RoundRect("barbg", 64, 32, 16, Art.Hex("#06123F"), Art.Hex("#06123F"), Color.clear, 0), Color.white, "bar");
            barBg.rectTransform.Fill(0, 0, 1, 0, 30, 18, 400, -40);
            var fillHost = UI.Node(barBg.transform, "fillhost").Fill(0, 0, 1, 1, 4, 4, 4, 4);
            var fill = UI.Img(fillHost, Art.RoundRect("barfill", 64, 32, 12, Art.Hex("#FFE27A"), Art.Hex("#F0A800"), Color.clear, 0), Color.white, "fill");
            fill.rectTransform.Fill(0, 0, Mathf.Clamp01(done / (float)d.levels), 1);
            int stars = Save.TotalStars(d.id, d.levels);
            // yıldız sandığı: her 15 yıldızda 100 altın; hazırsa düğme, değilse ilerleme
            int opened = PlayerPrefs.GetInt("chest_" + d.id, 0);
            if (StarChest.Ready(stars, opened))
            {
                var chest = UI.Btn(strip.transform, Art.Ui("Yellow", "button_rectangle_depth_gradient"), "Sandık +" + StarChest.RewardFor(opened), 30, UI.Ink, () =>
                {
                    int cur = PlayerPrefs.GetInt("chest_" + d.id, 0);
                    if (!StarChest.Ready(stars, cur)) return;   // çift dokunuşta iki kez verilmesin
                    int prize = Town.TownPerks.Apply(Town.TownPerks.Now.ChestBonus, StarChest.RewardFor(cur));
                    PlayerPrefs.SetInt("chest_" + d.id, cur + 1);
                    PlayerPrefs.Save();
                    Save.Coins += prize;
                    RewardShow.Play(d.title + " yıldız sandığı", prize, false, RefreshMenu);
                });
                chest.GetComponent<RectTransform>().At(1, .5f, 1, .5f, -224, 2, 200, 76);
                chest.gameObject.AddComponent<Breathe>();
            }
            else
            {
                var starIcon = UI.Img(strip.transform, Art.Ui("Yellow", "star"), Color.white, "staricon");
                starIcon.rectTransform.At(1, .5f, 1, .5f, -360, 0, 46, 46);
                int toNext = StarChest.Every - (stars - opened * StarChest.Every);
                var st = UI.Txt(strip.transform, stars + "/" + d.levels * 3 + "\nsandığa " + toNext + " yıldız", 24, UI.Sun, TextAnchor.MiddleLeft);
                st.rectTransform.At(1, .5f, 0, .5f, -332, 0, 120, 70);
            }
            var lv = UI.Btn(strip.transform, Art.Ui("Blue", "button_rectangle_depth_gradient"), "Bölümler", 32, Color.white, () => LevelSelect.Show(Canvas.transform, d));
            lv.GetComponent<RectTransform>().At(1, .5f, 1, .5f, -10, 2, 200, 76);
        }

        static (Color, Color, Color) CardColors(string id)
        {
            switch (id)
            {
                case "pin": return (Art.Hex("#FF9A4A"), Art.Hex("#E8612E"), Art.Hex("#6B2210"));
                case "run": return (Art.Hex("#45C4FF"), Art.Hex("#1F8FE0"), Art.Hex("#0B3A73"));
                case "shoot": return (Art.Hex("#9B7BFF"), Art.Hex("#6A47E0"), Art.Hex("#2A1673"));
                case "sort": return (Art.Hex("#3ED6C1"), Art.Hex("#1AA593"), Art.Hex("#0A4A42"));
                case "bee": return (Art.Hex("#FFB52E"), Art.Hex("#E88A12"), Art.Hex("#6B3A05"));
                case "war": return (Art.Hex("#E8554A"), Art.Hex("#B8322B"), Art.Hex("#4A0F0C"));
                default: return (Art.Hex("#3F82FF"), Art.Hex("#2552D8"), Art.Hex("#0B1D63"));
            }
        }

        /// Kasaba kartı: altın, yıldız ve bekleyen görev sayısıyla tek bir büyük "Kasabaya git" butonu.
        void TownCard(GameDef d)
        {
            var card = UI.Panel(menuContent, "card_town", Art.Hex("#4CC46A"), Art.Hex("#2E9A4C"), Art.Hex("#0E4A22"));
            UI.Size(card.transform.parent, 330);
            var iconBg = UI.Img(card.transform, Art.RoundRect("iconbg", 128, 128, 40, Art.Hex("#FFFFFF"), Art.Hex("#DCE6FF"), Art.Hex("#0E4A22"), 5), Color.white, "iconbg");
            iconBg.rectTransform.At(0, 1, 0, 1, 34, -34, 176, 176);
            var icon = UI.Img(iconBg.transform, Art.Load(d.icon), Color.white);
            icon.rectTransform.Fill(0, 0, 1, 1, 20, 20, 20, 20);
            var title = UI.Drop(UI.Txt(card.transform, d.title, 64, Color.white, TextAnchor.UpperLeft), new Color(0, 0, 0, .25f), 4);
            title.rectTransform.Fill(0, 1, 1, 1, 236, -110, 30, 38);
            var desc = UI.Txt(card.transform, d.desc, 34, Art.Hex("#E6FFE9"), TextAnchor.UpperLeft, false);
            desc.rectTransform.Fill(0, 1, 1, 1, 236, -214, 34, 114);

            int stars = 0;
            foreach (var g in new[] { "pin", "run", "shoot", "sort", "bee" }) stars += Save.TotalStars(g, SaveSnapshot.MaxLevels);
            var t = Town.TownGame.Load();
            long now = System.DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            int pending = t.Pending(now);
            string bonus = (t.CoinBonus > 0 ? "altın +%" + Mathf.RoundToInt(t.CoinBonus * 100) + " " : "") + (t.BossBonus > 0 ? "boss +%" + Mathf.RoundToInt(t.BossBonus * 100) + " " : "") + (t.ExtraHints > 0 ? "+" + t.ExtraHints + " ipucu " : "") + (t.ExtraHearts > 0 ? "+1 can" : "");
            var info = UI.Txt(card.transform, "Seviye " + t.TownLevel + " · saatte " + Mathf.RoundToInt(t.PerHour) + " altın" + (pending > 0 ? " · " + pending + " bekliyor" : "") + "\n" + (bonus.Length > 0 ? "Oyun bonusları: " + bonus : "Bina kur, oyunlarda güç kazan!"), 30, Color.white, TextAnchor.MiddleLeft, false);
            info.rectTransform.Fill(0, 0, 1, 0, 40, 34, 330, -90);
            var go = UI.Btn(card.transform, Art.Ui("Yellow", "button_rectangle_depth_gradient"), "Kasabaya git", 40, UI.Ink, () => StartGame(d, 0));
            go.GetComponent<RectTransform>().At(1, 0, 1, 0, -30, 30, 290, 100);
            go.gameObject.AddComponent<Breathe>();
            int alerts = t.Alerts(now, Monetize.Today);
            if (alerts > 0)
            {
                var badge = UI.Img(go.transform, Art.RoundRect("badge", 64, 64, 32, UI.Red, Art.Hex("#C8302A"), Color.white, 4), Color.white, "badge");
                badge.rectTransform.At(1, 1, .5f, .5f, -6, -6, 60, 60);
                var bt = UI.Txt(badge.transform, alerts.ToString(), 32, Color.white);
                bt.rectTransform.Fill(0, 0, 1, 1, 0, 2, 0, 0);
            }
        }

        /// Tabu (beta) kartı: mor-pembe, eğik BETA etiketiyle; takım için 4, 6 ya da 8 kişi seçilir.
        void TabuCard(GameDef party)
        {
            var card = UI.Panel(menuContent, "card_tabu", Art.Hex("#B84DFF"), Art.Hex("#7A2BD6"), Art.Hex("#2E0B5E"));
            UI.Size(card.transform.parent, 420);
            var iconBg = UI.Img(card.transform, Art.RoundRect("iconbg", 128, 128, 40, Art.Hex("#FFFFFF"), Art.Hex("#F0E2FF"), Art.Hex("#2E0B5E"), 5), Color.white, "iconbg");
            iconBg.rectTransform.At(0, 1, 0, 1, 34, -34, 176, 176);
            var q = UI.Stroke(UI.Txt(iconBg.transform, "?!", 110, Art.Hex("#7A2BD6")), Color.white, 3);
            q.rectTransform.Fill(0, 0, 1, 1, 0, 10, 0, 0);
            var title = UI.Drop(UI.Txt(card.transform, "Tabu", 70, Color.white, TextAnchor.UpperLeft), new Color(0, 0, 0, .25f), 4);
            title.rectTransform.Fill(0, 1, 1, 1, 236, -116, 30, 34);
            Party.Beta.Badge(card.transform).At(1, 1, 1, 1, -30, -30, 170, 76);
            var desc = UI.Txt(card.transform, "Kırmızı ve Mavi takım: yasaklı 5 kelimeyi söylemeden anlat. " + Party.TabuWords.Cards.Length + " kart.", 34, Art.Hex("#F3E6FF"), TextAnchor.UpperLeft, false);
            desc.rectTransform.Fill(0, 1, 1, 1, 236, -230, 34, 116);

            int players = Mathf.Clamp(PlayerPrefs.GetInt("tabuN", 4), 4, 8);
            var row = UI.Node(card.transform, "row").Fill(0, 0, 1, 0, 34, 34, 30, -150);
            var hl = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 16;
            hl.childControlWidth = hl.childControlHeight = true;
            hl.childForceExpandWidth = hl.childForceExpandHeight = true;
            foreach (int p in new[] { 4, 6, 8 })
            {
                int pp = p;
                UI.Btn(row, Art.Ui(p == players ? "Yellow" : "Grey", "button_rectangle_depth_gradient"), p + " kişi", 42, UI.Ink,
                    () => { PlayerPrefs.SetInt("tabuN", pp); PlayerPrefs.Save(); RefreshMenu(); });
            }
            var go = UI.Btn(row, Art.Ui("Green", "button_rectangle_depth_gradient"), "Oyna", 46, UI.Ink,
                () => StartGame(party, Party.TabuGame.Index * 10 + Mathf.Clamp(PlayerPrefs.GetInt("tabuN", 4), 4, 8)));
            go.gameObject.AddComponent<Breathe>();
        }

        /// Parti kartı: oyun sayısı ve Parti Odası'na giriş. Oyunlar ve oyuncu sayısı odanın içinde seçilir.
        void PartyControls(Transform card, GameDef d)
        {
            var info = UI.Txt(card, Party.PartyCatalog.All.Length + " oyun · refleks, cesaret, zekâ, arabalar", 32, Color.white, TextAnchor.MiddleLeft, false);
            info.rectTransform.Fill(0, 0, 1, 0, 40, 40, 380, -110);
            var go = UI.Btn(card, Art.Ui("Yellow", "button_rectangle_depth_gradient"), "Parti Odası", 42, UI.Ink, () => Party.PartyHub.Show(Canvas.transform, d));
            go.GetComponent<RectTransform>().At(1, 0, 1, 0, -30, 30, 330, 110);
            go.gameObject.AddComponent<Breathe>();
        }

        public void ShowMenu() => fader.Run(ShowMenuNow);

        void ShowMenuNow()
        {
            StopCurrent();
            Application.targetFrameRate = 30;   // menü durgun: pil ve ısınma için 30 kare yeter
            SetBackground(Art.Hex("#4483F7"), Art.Hex("#1A2C86"));
            RefreshMenu();
            menu.gameObject.SetActive(true);
            // parti oyunundan dönünce Parti Odası açık gelsin
            if (Party.PartyHub.ReopenAfterGame)
            {
                Party.PartyHub.ReopenAfterGame = false;
                Party.PartyHub.Show(Canvas.transform, Games.Find(g => g.id == "party"));
            }
        }

        // ------------------------------------------------------------ oyun akışı

        /// Kısa bir geçişle oyunu başlatır; bölümlü oyunlarda başta bölüm kartı gösterilir (tekrar denemede gösterilmez).
        public void StartGame(GameDef d, int level) => fader.Run(() => StartNow(d, level, true));

        public void Restart() { goldRevives = 0; fader.Run(() => StartNow(curDef, curLevel, false)); }

        /// Altınla devam: aynı bölümde her seferinde iki katına çıkar (100, 200, 400); reklamla devamın yerini almaz.
        int goldRevives;
        public int GoldReviveCost => 100 << Mathf.Min(goldRevives, 2);
        public const int MaxGoldRevives = 3;

        void StartNow(GameDef d, int level, bool intro)
        {
            Time.timeScale = 1;
            if (d != curDef || level != curLevel) goldRevives = 0;
            Party.PartyHub.CloseOpen();   // aynı geçişe menü ve oyun binerse oda oyunun üstünde kalmasın
            StopCurrent();
            menu.gameObject.SetActive(false);
            curDef = d;
            curLevel = level;
            Application.targetFrameRate = 60;
            if (d.levels > 0) { PlayerPrefs.SetString("lastGame", d.id); PlayerPrefs.Save(); }
            Monetize.I.LevelStarted();
            current = d.create();
            current.Begin(level);
            if (intro && d.levels > 0)
                levelIntro = Intro.Level(Canvas.transform, d.title, level, lastHint, Save.Stars(d.id, level), BossView.IsGiant(level) ? BossView.For(level).name : null);
        }

        Coroutine pendingResult;

        void StopCurrent()
        {
            // oyundan çıkılınca gecikmeli sonuç ekranı artık açılmasın
            if (pendingResult != null) { StopCoroutine(pendingResult); pendingResult = null; }
            Time.timeScale = 1;
            if (current != null) current.Stop();
            current = null;
            if (hudRoot) Destroy(hudRoot.gameObject);
            if (resultRoot) Destroy(resultRoot.gameObject);
            if (levelIntro) Destroy(levelIntro);
            hudRoot = resultRoot = null;
            Fx.Clear();
            shake = 0;
            ResetCamera();
        }

        public Hud ShowHud(string title, string hint)
        {
            lastHint = hint;
            if (hudRoot) Destroy(hudRoot.gameObject);
            hudRoot = UI.Node(Safe, "Hud").Fill(0, 0, 1, 1);
            var hud = new Hud { root = hudRoot };

            // üstte koyu degrade şerit: yazılar oyun sahnesinin üstünde de okunur kalsın
            var band = UI.Img(hudRoot, Art.Gradient("hudband", new Color(0.04f, 0.09f, 0.32f, 0.85f), new Color(0.04f, 0.09f, 0.32f, 0f)), Color.white, "band");
            band.type = Image.Type.Simple;
            band.preserveAspect = false;
            band.rectTransform.Fill(0, 1, 1, 1, 0, -330, 0, -60);

            var back = UI.Btn(hudRoot, Art.Ui("Blue", "button_square_depth_gradient"), null, 0, Color.white, ShowMenu);
            back.GetComponent<RectTransform>().At(0, 1, 0, 1, 30, -24, 132, 132);
            var arrow = UI.Img(back.transform, Art.Ui("Yellow", "arrow_basic_w"), Color.white);
            arrow.rectTransform.Fill(0, 0, 1, 1, 34, 40, 34, 26);

            var again = UI.Btn(hudRoot, Art.Ui("Blue", "button_square_depth_gradient"), null, 0, Color.white, Restart);
            again.GetComponent<RectTransform>().At(1, 1, 1, 1, -30, -24, 132, 132);
            var rep = UI.Img(again.transform, Art.Ui("Extra", "icon_repeat_light"), Color.white);
            rep.rectTransform.Fill(0, 0, 1, 1, 30, 38, 30, 22);

            var t = UI.Drop(UI.Txt(hudRoot, title, 54, Color.white), Art.Hex("#0B1D63"), 5);
            t.rectTransform.Fill(0, 1, 1, 1, 180, -98, 180, 26);
            var h = UI.Txt(hudRoot, hint, 32, UI.Soft, TextAnchor.UpperCenter, false);
            h.rectTransform.Fill(0, 1, 1, 1, 180, -176, 180, 100);

            var box = UI.Img(hudRoot, Art.RoundRect("hudpill", 128, 96, 48, Art.Hex("#10267A"), Art.Hex("#0B1D63"), Art.Hex("#081650"), 4), Color.white, "counter");
            box.rectTransform.At(.5f, 1, .5f, 1, 0, -190, 780, 100);
            var ic = UI.Img(box.transform, Art.Tile("hud_coin"), Color.white);
            ic.rectTransform.At(0, .5f, 0, .5f, 10, 0, 82, 82);
            hud.counter = UI.Txt(box.transform, "0 / 0", 42, UI.Sun, TextAnchor.MiddleLeft);
            hud.counter.horizontalOverflow = HorizontalWrapMode.Overflow;
            hud.counter.rectTransform.Fill(0, 0, 0.64f, 1, 100, 0, 0, 0);
            var barBg = UI.Img(box.transform, Art.RoundRect("barbg", 64, 32, 16, Art.Hex("#06123F"), Art.Hex("#06123F"), Color.clear, 0), Color.white, "bar");
            barBg.rectTransform.Fill(0.66f, .5f, 1, .5f, 0, -16, 30, -16);
            var fillHost = UI.Node(barBg.transform, "fillhost").Fill(0, 0, 1, 1, 4, 4, 4, 4);
            var fill = UI.Img(fillHost, Art.RoundRect("barfill", 64, 32, 12, Art.Hex("#FFE27A"), Art.Hex("#F0A800"), Color.clear, 0), Color.white, "fill");
            hud.barFill = fill.rectTransform.Fill(0, 0, 0, 1);
            hud.counterBox = box.rectTransform;
            return hud;
        }

        /// Ekranın ortasında, hafifçe nefes alan bir yönerge rozeti (ilk dokunuşta oyun gizler).
        public RectTransform ShowTip(Hud hud, string text)
        {
            var host = UI.Img(hud.root, Art.RoundRect("tip", 128, 96, 48, Art.Hex("#14246E"), Art.Hex("#0B1A55"), Color.white, 5), new Color(1, 1, 1, .92f), "tip");
            var rt = host.rectTransform.At(.5f, .5f, .5f, .5f, 0, 0, 640, 130);
            var tt = UI.Txt(rt, text, 54, Color.white);
            tt.rectTransform.Fill(0, 0, 1, 1);
            rt.gameObject.AddComponent<Breathe>();
            return rt;
        }

        /// HUD'un altında kalan, oyunun çizilebileceği dünya alanı.
        public Rect GameArea(float bottomUi = 0)
        {
            Canvas.ForceUpdateCanvases();
            float topPx = Scr.Safe.yMax;
            if (hudRoot != null)
            {
                var box = (hudRoot.Find("BossBadge") ?? hudRoot.Find("counter")) as RectTransform;
                if (box != null)
                {
                    var c = new Vector3[4];
                    box.GetWorldCorners(c);
                    topPx = RectTransformUtility.WorldToScreenPoint(Canvas.worldCamera, c[0]).y - Scr.H * 0.012f;
                }
            }
            float bottomPx = Scr.Safe.yMin + Scr.H * 0.015f + bottomUi * Canvas.scaleFactor;
            var a = Cam.ScreenToWorldPoint(new Vector3(0, bottomPx, 0));
            var b = Cam.ScreenToWorldPoint(new Vector3(Scr.W, topPx, 0));
            return Rect.MinMaxRect(a.x, a.y, b.x, b.y);
        }

        public void Win(string id, int level, int total, string title, string text, int reward, int stars = 3)
        {
            if (pendingResult != null || resultRoot != null) return;   // aynı bölüm iki kez ödül vermesin
            stars = Mathf.Clamp(stars, 1, 3);
            int before = Save.Stars(id, level);
            bool first = Save.Complete(id, level, stars);
            // ilk kazanış ilerledikçe artar (30. bölüm ≈ 1.9 kat); tekrarda yeni kazanılan her yıldız yarım ödül
            int scaled = Mathf.RoundToInt(reward * (1 + 0.03f * level));
            int r = first ? scaled + (stars - 1) * 5 : 5 + 2 * stars + Mathf.Max(0, stars - before) * scaled / 2;
            // boss bölümü (her dünyanın 10. bölümü): üç kat altın
            bool bossLevel = BossView.IsGiant(level);
            // kasabanın güçleri: Fırın bölüm altınını, Maden boss ödülünü artırır
            var perks = Town.TownPerks.Now;
            r = Town.TownPerks.Apply(perks.CoinBonus, r);
            // boss ×3 yalnızca ilk kazanışta: aynı bossu tekrar oynayıp altın kasmak olmasın
            if (bossLevel && first) { r = Town.TownPerks.Apply(perks.BossBonus, r * BossView.RewardMul); text += "\nBoss ödülü ×" + BossView.RewardMul + "!"; }
            if (perks.CoinBonus > 0 || (bossLevel && perks.BossBonus > 0)) text += "\nKasaba bonusu dahil";
            if (BossBadge.Current != null) BossBadge.Current.Defeat();
            Quests.Report(QuestSim.Kind.WinGame, 1, id);
            Quests.Report(QuestSim.Kind.EarnStars, stars);
            if (bossLevel) Quests.Report(QuestSim.Kind.BeatBoss);
            Save.Coins += r;
            if (pendingResult != null) StopCoroutine(pendingResult);
            pendingResult = StartCoroutine(Later(0.55f, () =>
            {
                pendingResult = null;
                Sfx.Play("magic");
                bool next = level + 1 < total;
                if (!next) { title = "Hepsi bitti!"; text = "Bu oyunun " + total + " bölümünü de bitirdin. " + text; }
                var offer = new RewardOffer
                {
                    kind = Reward.DoubleCoins,
                    coins = r,
                    label = (Monetize.I.sim.NeedsAd ? "Reklam izle: +" : "Hediye: +") + r + " altın",
                };
                // ikiye katlama yalnızca ilk kazanışta: tekrar oynamada sonsuz reklam döngüsü olmasın
                if (!first) offer = null;
                // büyük anlar paylaşılabilir: boss zaferi ve uzun savaş zaferi
                bool longWarWin = id == "war" && PlayerPrefs.GetInt("warLong", 0) == 1;
                Action share = null;
                if (bossLevel || longWarWin)
                {
                    string game = curDef != null ? curDef.title : id, head = title, det = "Bölüm " + (level + 1) + " · " + stars + " yıldız";
                    var accent = CardColors(id).Item1;
                    share = () => ShareCard.Share(game, head, det, accent);
                }
                bossResult = bossLevel && first;
                ShowResult(true, title, text + "\n+" + r + " altın", next ? "Sonraki" : "Menü", () => { if (next) StartGame(curDef, level + 1); else ShowMenu(); }, stars, offer, share);
                bossResult = false;
            }));
        }

        public void Lose(string msg)
        {
            // aynı anda kazanç ve kayıp gelirse ilk gelen kazanır (ses ve titreşim de bir kez)
            if (pendingResult != null || resultRoot != null) return;
            Sfx.Play("hurt");
            Haptics.Buzz();
            Shake(0.8f);
            pendingResult = StartCoroutine(Later(0.7f, () =>
            {
                pendingResult = null;
                RewardOffer offer = null;
                if (current is IRevivable rv && rv.CanRevive)
                    offer = new RewardOffer
                    {
                        kind = Reward.Continue,
                        label = Monetize.I.sim.NeedsAd ? "Reklam izle, devam et" : "Kaldığın yerden devam",
                        granted = _ =>
                        {
                            if (resultRoot) { Destroy(resultRoot.gameObject); resultRoot = null; }
                            if (current is IRevivable r2 && r2.CanRevive) { r2.Revive(); Sfx.Play("magic", 0.6f, 1.2f); }
                        },
                    };
                if (offer != null && goldRevives < MaxGoldRevives)
                {
                    int cost = GoldReviveCost;
                    offer.goldCost = cost;
                    offer.goldRevive = () =>
                    {
                        if (Save.Coins < cost) { Toast.Show(cost + " altın gerekiyor."); return false; }
                        Save.Coins -= cost;
                        goldRevives++;
                        Sfx.Play("coin");
                        if (resultRoot) { Destroy(resultRoot.gameObject); resultRoot = null; }
                        if (current is IRevivable r3 && r3.CanRevive) { r3.Revive(); Sfx.Play("magic", 0.6f, 1.2f); }
                        return true;
                    };
                }
                ShowResult(false, "Olmadı!", msg, "Tekrar dene", Restart, 3, offer);
            }));
        }

        IEnumerator Later(float s, Action a)
        {
            yield return new WaitForSeconds(s);
            a();
        }

        bool bossResult;

        void ShowResult(bool win, string title, string msg, string goLabel, Action onGo, int stars = 3, RewardOffer offer = null, Action share = null)
        {
            if (offer != null && !Monetize.I.CanOffer(offer.kind)) offer = null;
            float extra = offer != null ? 160 : 0;
            if (resultRoot) Destroy(resultRoot.gameObject);
            resultRoot = UI.Node(Canvas.transform, "Result").Fill(0, 0, 1, 1);
            var dim = UI.Img(resultRoot, null, new Color(0.02f, 0.06f, 0.2f, 0.7f), "dim");
            dim.rectTransform.Fill(0, 0, 1, 1, -3000, -3000, -3000, -3000);
            dim.raycastTarget = true;

            // yatay ekranda panel sığsın
            float needH = (win ? 900 : 760) + extra + 80, haveH = ((RectTransform)Canvas.transform).rect.height;
            if (needH > haveH) resultRoot.localScale = Vector3.one * haveH / needH;

            // boss zaferi: altın kenarlı mor panel ve "BOSS ×3" damgası
            bool bossWin = win && bossResult;
            var panel = bossWin
                ? UI.Panel(resultRoot, "panel", Art.Hex("#8A4DFF"), Art.Hex("#5A22C8"), Art.Hex("#F0A800"), 22)
                : UI.Panel(resultRoot, "panel", Art.Hex("#4A8BFF"), Art.Hex("#234DD3"), Art.Hex("#0B1D63"), 22);
            var host = (RectTransform)panel.transform.parent;
            host.At(.5f, .5f, .5f, .5f, 0, -20, 900, (win ? 900 : 760) + extra);
            host.gameObject.AddComponent<Pop>();
            if (bossWin)
            {
                var stamp = UI.Img(host, Art.Ui("Red", "button_rectangle_depth_gradient"), Color.white, "bossStamp");
                stamp.rectTransform.At(1, 1, .5f, .5f, -70, -40, 260, 96);
                stamp.rectTransform.localRotation = Quaternion.Euler(0, 0, -12);
                var st = UI.Stroke(UI.Txt(stamp.transform, "BOSS ×" + BossView.RewardMul, 44, Color.white), Art.Hex("#4A0812"), 4);
                st.rectTransform.Fill(0, 0, 1, 1, 6, 14, 6, 4);
                stamp.gameObject.AddComponent<Pop>().delay = 0.6f;
            }
            var ribbon = UI.Img(panel.transform, Art.RoundRect("ribbon", 128, 64, 30, Art.Hex("#1B3FB8"), Art.Hex("#16359E"), Color.clear, 0), Color.white, "inner");
            ribbon.rectTransform.Fill(0, 0, 1, 1, 40, 230 + extra, 40, win ? 220 : 120);

            if (win)
            {
                for (int i = 0; i < 3; i++)
                {
                    var s = UI.Img(panel.transform, Art.Ui("Yellow", i < stars ? "star" : "star_outline_depth"), Color.white, "star");
                    float size = i == 1 ? 230 : 180;
                    s.rectTransform.At(.5f, 1, .5f, .5f, (i - 1) * 210, i == 1 ? 20 : -20, size, size);
                    s.gameObject.AddComponent<Pop>().delay = 0.25f + i * 0.15f;
                }
                // konfeti kartın arkasında kalsın, başlığı kapatmasın
                Confetti.Burst(Canvas.transform);
                resultRoot.SetAsLastSibling();
            }

            var t = UI.Stroke(UI.Drop(UI.Txt(panel.transform, title, 104, win ? UI.Sun : UI.Red), Art.Hex("#0B1D63"), 10), Art.Hex("#0B1D63"), 4);
            t.rectTransform.Fill(0, 1, 1, 1, 30, win ? -330 : -230, 30, win ? 180 : 70);
            // "DEV Balçık Kral yenildi!" gibi uzun başlıklar tek satıra sığsın
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 40; t.resizeTextMaxSize = 104;
            t.verticalOverflow = VerticalWrapMode.Truncate;   // best fit yalnızca taşma kesilince küçültür
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            var m = UI.Txt(panel.transform, msg, 44, Color.white, TextAnchor.UpperCenter, false);
            m.rectTransform.Fill(0, 1, 1, 1, 70, win ? -560 : -460, 70, win ? 350 : 250);
            // kazanılan altın sayarak artar
            CountUp counter = null;
            var cm = System.Text.RegularExpressions.Regex.Match(msg, @"\+(\d+) altın(?!.*\+\d+ altın)", System.Text.RegularExpressions.RegexOptions.Singleline);
            if (win && cm.Success) counter = CountUp.Run(m, msg, int.Parse(cm.Groups[1].Value));

            var row = UI.Node(panel.transform, "Buttons").Fill(0, 0, 1, 0, 60, 70, 60, -170);
            var hl = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 30;
            hl.childControlWidth = hl.childControlHeight = true;
            hl.childForceExpandWidth = hl.childForceExpandHeight = true;
            if (goLabel != "Menü")
                UI.Btn(row, Art.Ui("Grey", "button_rectangle_depth_gradient"), "Menü", 48, UI.Ink, ShowMenu);
            // kazanınca da tekrar oynayabilmek: daha çok yıldız için
            if (win && stars < 3)
                UI.Btn(row, Art.Ui("Blue", "button_rectangle_depth_gradient"), "Tekrar", 48, Color.white, Restart);
            if (share != null)
                UI.Btn(row, Art.Ui("Blue", "button_rectangle_depth_gradient"), "Paylaş", 48, Color.white, share);
            UI.Btn(row, Art.Ui(win ? "Yellow" : offer != null ? "Blue" : "Green", "button_rectangle_depth_gradient"), goLabel, 48, win || offer == null ? UI.Ink : Color.white, () => { if (resultRoot) Destroy(resultRoot.gameObject); resultRoot = null; onGo(); });

            // isteğe bağlı ödül: reklam izle (destekçiye reklamsız) → altını ikiye katla ya da kaldığın yerden devam
            if (offer != null)
            {
                var owner = current;
                Button ad = null;
                ad = UI.Btn(panel.transform, Art.Ui("Green", "button_rectangle_depth_gradient"), offer.label, 44, UI.Ink, () =>
                    Monetize.I.Offer(offer.kind, offer.coins, coins =>
                    {
                        // reklam sürerken oyuncu başka ekrana geçtiyse altın kayıtlı kalır ama ekrana dokunulmaz
                        if (current != owner || !m) return;
                        if (ad) Destroy(ad.gameObject);
                        if (coins > 0)
                        {
                            Sfx.Play("magic");
                            if (counter != null) counter.To(offer.coins + coins);
                            else m.text = msg.Replace("+" + offer.coins + " altın", "+" + (offer.coins + coins) + " altın");
                            Confetti.Burst(Canvas.transform, 80);
                        }
                        offer.granted?.Invoke(coins);
                    }));
                // altınla devam yanında: reklam istemeyen ya da reklamı biten oyuncu için
                bool gold = offer.goldRevive != null;
                ad.GetComponent<RectTransform>().Fill(0, 0, gold ? .62f : 1, 0, 60, 200, gold ? 12 : 60, -340);
                if (gold)
                {
                    var g = UI.Btn(panel.transform, Art.Ui(Save.Coins >= offer.goldCost ? "Yellow" : "Grey", "button_rectangle_depth_gradient"), offer.goldCost + " altın", 40, UI.Ink, () => offer.goldRevive());
                    g.GetComponent<RectTransform>().Fill(.62f, 0, 1, 0, 12, 200, 60, -340);
                    g.transform.GetChild(0).GetComponent<RectTransform>().Fill(0, 0, 1, 1, 70, 18, 12, 4);
                    var ci = UI.Img(g.transform, Art.Tile("coin_gold"), Color.white);
                    ci.preserveAspect = true; ci.rectTransform.At(0, .5f, 0, .5f, 22, 6, 44, 44);
                }
                ad.transform.GetChild(0).GetComponent<RectTransform>().Fill(0, 0, 1, 1, 90, 18, 20, 4);
                var icon = UI.Img(ad.transform, Art.Ui("Extra", Monetize.I.sim.NeedsAd ? "icon_play_dark" : "icon_arrow_up_dark"), Color.white);
                icon.rectTransform.At(0, .5f, 0, .5f, 30, 6, 50, 50);
                ad.gameObject.AddComponent<Breathe>();
            }
        }
    }
}
