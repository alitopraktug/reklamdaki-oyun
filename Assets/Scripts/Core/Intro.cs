using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RO
{
    /// Ekran geçişi: kısa bir kararma, ortada sahne değişir, sonra açılır. Toplam ~0.4 sn.
    public class Fader : MonoBehaviour
    {
        Image img;
        float t = -1;
        Action mid;
        const float In = 0.15f, Out = 0.25f;

        public static Fader Create(Transform canvas)
        {
            var rt = UI.Node(canvas, "Fader").Fill(0, 0, 1, 1, -40, -40, -40, -40);
            var f = rt.gameObject.AddComponent<Fader>();
            f.img = rt.gameObject.AddComponent<Image>();
            f.img.color = new Color(0.07f, 0.12f, 0.38f, 0);
            f.img.raycastTarget = false;
            return f;
        }

        public bool Busy => t >= 0;

        public void Run(Action atMiddle)
        {
            if (Busy) { mid += atMiddle; return; }
            mid = atMiddle;
            t = 0;
            img.raycastTarget = true;
            transform.SetAsLastSibling();
        }

        void Update()
        {
            if (t < 0) return;
            t += Time.unscaledDeltaTime;
            float a;
            if (t < In) a = t / In;
            else
            {
                if (mid != null) { var m = mid; mid = null; m(); transform.SetAsLastSibling(); }
                a = 1 - (t - In) / Out;
            }
            img.color = new Color(img.color.r, img.color.g, img.color.b, Mathf.Clamp01(a));
            if (t >= In + Out) { t = -1; img.raycastTarget = false; }
        }
    }

    /// Kendiliğinden kapanan, dokununca geçilen kaplama (logo ekranı ve bölüm kartı için ortak).
    public class Overlay : MonoBehaviour, IPointerDownHandler
    {
        public float life = 1.4f;
        float t;
        bool closing;
        CanvasGroup group;

        void Awake() { group = gameObject.AddComponent<CanvasGroup>(); }

        public void OnPointerDown(PointerEventData e) => Close();

        public void Close() { if (!closing) { closing = true; t = 0; } }

        void Update()
        {
            t += Time.unscaledDeltaTime;
            if (!closing && t >= life) Close();
            if (closing)
            {
                group.alpha = 1 - t / 0.25f;
                transform.localScale = Vector3.one * (1 + t * 0.4f);
                if (t >= 0.25f) Destroy(gameObject);
            }
        }
    }

    public static class Intro
    {
        /// Uygulama açılış ekranı: logo esneyerek gelir, altınlar saçılır; 1.1 sn sonra ya da dokununca kapanır.
        public static void Splash(Transform canvas)
        {
            var root = UI.Node(canvas, "Splash").Fill(0, 0, 1, 1, -40, -40, -40, -40);
            var bg = UI.Img(root, Art.Gradient("splash", Art.Hex("#4A8BFF"), Art.Hex("#16247A")), Color.white, "bg");
            bg.type = Image.Type.Simple;
            bg.rectTransform.Fill(0, 0, 1, 1);
            bg.raycastTarget = true;

            var rays = UI.Img(root, Art.Dot(), new Color(1, 1, 1, 0.12f), "glow");
            rays.rectTransform.At(.5f, .55f, .5f, .5f, 0, 0, 1400, 1400);

            var logo = UI.Node(root, "logo").At(.5f, .55f, .5f, .5f, 0, 0, 1000, 520);
            logo.gameObject.AddComponent<Pop>().dur = 0.45f;
            var l1 = UI.Stroke(UI.Drop(UI.Txt(logo, "REKLAMDAKİ", 150, Color.white), Art.Hex("#0B1D63"), 14), Art.Hex("#0B1D63"), 6);
            l1.rectTransform.Fill(0, .5f, 1, 1);
            var l2 = UI.Stroke(UI.Drop(UI.Txt(logo, "OYUN", 220, UI.Sun), Art.Hex("#7A4A00"), 14), Art.Hex("#7A4A00"), 6);
            l2.rectTransform.Fill(0, 0, 1, .55f);

            var rnd = new System.Random();
            for (int i = 0; i < 14; i++)
            {
                var c = UI.Img(root, Art.Tile(i % 3 == 0 ? "star" : "coin_gold"), Color.white, "coin");
                float a = i / 14f * Mathf.PI * 2, r = 420 + (float)rnd.NextDouble() * 160;
                c.rectTransform.At(.5f, .55f, .5f, .5f, Mathf.Cos(a) * r, Mathf.Sin(a) * r * 0.8f, 110, 110);
                var p = c.gameObject.AddComponent<Pop>();
                p.delay = 0.15f + i * 0.03f;
                var f = c.gameObject.AddComponent<Floaty>();
                f.amp = 16; f.spin = 20; f.phase = i;
            }
            var tag = UI.Txt(root, "Reklamda gördüğün oyunlar. Gerçekten.", 44, UI.Soft, TextAnchor.MiddleCenter, false);
            tag.rectTransform.At(.5f, .3f, .5f, .5f, 0, 0, 1000, 80);
            root.gameObject.AddComponent<Overlay>().life = 1.1f;
            Sfx.Play("magic", 0.5f, 1.2f);
        }

        /// Bölüm kartı: oyun adı, büyük bölüm numarası, hedef ve bu bölümde daha önce kazanılan yıldızlar.
        /// Bölüm kartı. boss verilirse kart kırmızı olur ve "BOSS BÖLÜMÜ" ile bossun adını gösterir.
        public static GameObject Level(Transform canvas, string game, int level, string goal, int bestStars, string boss = null)
        {
            var root = UI.Node(canvas, "LevelIntro").Fill(0, 0, 1, 1);
            var dim = UI.Img(root, null, new Color(0.02f, 0.06f, 0.2f, 0.55f), "dim");
            dim.rectTransform.Fill(0, 0, 1, 1);
            dim.raycastTarget = true;

            var host = UI.Node(root, "card").At(.5f, .55f, .5f, .5f, 0, 0, 860, 640);
            host.gameObject.AddComponent<Pop>().dur = 0.35f;
            var panel = boss != null
                ? UI.Panel(host, "panel", Art.Hex("#FF6A55"), Art.Hex("#B8202E"), Art.Hex("#4A0812"), 20)
                : UI.Panel(host, "panel", Art.Hex("#4A8BFF"), Art.Hex("#234DD3"), Art.Hex("#0B1D63"), 20);
            ((RectTransform)panel.transform.parent).Fill(0, 0, 1, 1);

            var ribbon = UI.Img(panel.transform, Art.Ui("Yellow", "button_rectangle_depth_gradient"), Color.white, "ribbon");
            ribbon.rectTransform.At(.5f, 1, .5f, .5f, 0, 0, 620, 120);
            var gt = UI.Txt(ribbon.transform, game.ToUpperInvariant(), 52, UI.Ink);
            gt.rectTransform.Fill(0, 0, 1, 1, 10, 18, 10, 4);

            var lv = UI.Stroke(UI.Drop(UI.Txt(panel.transform, boss != null ? "BOSS BÖLÜMÜ" : "BÖLÜM " + (level + 1), boss != null ? 100 : 140, boss != null ? UI.Sun : Color.white), Art.Hex("#0B1D63"), 12), Art.Hex("#0B1D63"), 5);
            lv.rectTransform.Fill(0, 1, 1, 1, 20, -300, 20, 90);
            var g = UI.Txt(panel.transform, boss != null ? boss + " seni bekliyor! Yenersen 3 kat altın." : goal, 44, UI.Soft, TextAnchor.UpperCenter, false);
            g.rectTransform.Fill(0, 0, 1, 1, 60, 150, 60, 330);

            for (int i = 0; i < 3; i++)
            {
                var s = UI.Img(panel.transform, Art.Ui("Yellow", i < bestStars ? "star" : "star_outline_depth"), i < bestStars ? Color.white : new Color(1, 1, 1, .5f), "star");
                s.rectTransform.At(.5f, 0, .5f, .5f, (i - 1) * 120, 90, i == 1 ? 110 : 90, i == 1 ? 110 : 90);
                s.gameObject.AddComponent<Pop>().delay = 0.2f + i * 0.08f;
            }
            root.gameObject.AddComponent<Overlay>().life = boss != null ? 2.2f : 1.5f;
            if (boss != null) { App.I.Shake(0.5f); Sfx.Play("hurt", 0.6f, 0.6f); }
            Sfx.Play("jump", 0.4f, 1.3f);
            return root.gameObject;
        }
    }
}
