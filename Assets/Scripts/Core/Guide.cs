using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RO
{
    /// İlk açılış rehberi: dört sayfalık kısa tanıtım. "İleri" ile ya da kaydırarak geçilir,
    /// "Geç" ile kapanır. Ayarlar ekranından tekrar açılabilir.
    public class Guide : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public struct Art2 { public string sprite; public float x, y, size, rot; }

        public struct Page
        {
            public string title, text;
            public Art2[] art;
        }

        static Art2 A(string s, float x, float y, float size, float rot = 0) => new Art2 { sprite = s, x = x, y = y, size = size, rot = rot };

        public static readonly Page[] Pages =
        {
            new Page
            {
                title = "Reklamda gördün,\nşimdi oyna!",
                text = "Reklamlarda gösterilip de oyunda hiç çıkmayan o oyunlar burada. Hem de gerçekten.",
                art = new[] { A("Characters/character_beige_front", 0, -10, 300), A("Enemies/bee_a", -230, 150, 150, 12), A("Tiles/gem_blue", 230, 140, 130, -10), A("Tiles/lava", -220, -190, 120), A("Tiles/coin_gold", 220, -180, 130, 8) },
            },
            new Page
            {
                title = "Bölüm bitir,\nyıldız topla",
                text = "Her oyunda onlarca bölüm var. Ne kadar iyi oynarsan o kadar çok yıldız ve altın kazanırsın.",
                art = new[] { A("UI/Yellow/star", -210, 40, 190, -14), A("UI/Yellow/star", 0, 90, 250), A("UI/Yellow/star", 210, 40, 190, 14), A("Tiles/coin_gold", -120, -170, 120), A("Tiles/coin_gold", 120, -170, 120) },
            },
            new Page
            {
                title = "Kasabanı büyüt",
                text = "Altınla fırın, çiftlik, maden kur. Binalar altın biriktirir, oyunlarda güç ve yeni kostüm verir.",
                art = new[] { A("Tiles/bricks_brown", -130, -120, 170), A("Tiles/bricks_brown", 40, -120, 170), A("Tiles/door_closed", 40, 50, 170), A("Tiles/flag_green_a", 200, 0, 150), A("Characters/character_green_front", -150, 60, 200) },
            },
            new Page
            {
                title = "Arkadaşlarınla\nyarış",
                text = "Parti Modu'nda 2–4 kişi aynı telefonda yarışır. Telefonu masanın ortasına koy, başla!",
                art = new[] { A("Characters/character_beige_front", -210, 70, 190, -8), A("Characters/character_green_front", 210, 70, 190, 8), A("Characters/character_pink_front", -210, -150, 190, 8), A("Characters/character_purple_front", 210, -150, 190, -8), A("Tiles/star", 0, -40, 150) },
            },
        };

        int page;
        RectTransform content;
        Text nextLabel;
        Image[] dots;
        Action done;
        Vector2 dragFrom;
        bool closing;

        public static Guide Show(Transform canvas, Action onDone = null)
        {
            var root = UI.Node(canvas, "Guide").Fill(0, 0, 1, 1, -40, -40, -40, -40);
            var bg = root.gameObject.AddComponent<Image>();
            bg.sprite = Art.Gradient("guide", Art.Hex("#4A8BFF"), Art.Hex("#16247A"));
            bg.raycastTarget = true;
            var g = root.gameObject.AddComponent<Guide>();
            g.done = onDone;

            var safe = UI.Node(root, "Safe").Fill(0, 0, 1, 1, 40, 40, 40, 40);
            safe.gameObject.AddComponent<SafeArea>();

            var skip = UI.Btn(safe, Art.RoundRect("skip", 128, 80, 40, new Color(1, 1, 1, .18f), new Color(1, 1, 1, .12f), Color.clear, 0), "Geç", 40, Color.white, g.Close, false);
            skip.GetComponent<RectTransform>().At(1, 1, 1, 1, -40, -40, 200, 96);

            g.content = UI.Node(safe, "Page").Fill(0, 0, 1, 1);

            var dotRow = UI.Node(safe, "Dots").At(.5f, 0, .5f, .5f, 0, 300, 400, 40);
            g.dots = new Image[Pages.Length];
            for (int i = 0; i < Pages.Length; i++)
            {
                g.dots[i] = UI.Img(dotRow, Art.Dot(), Color.white, "dot");
                g.dots[i].rectTransform.At(.5f, .5f, .5f, .5f, (i - (Pages.Length - 1) / 2f) * 60, 0, 34, 34);
            }

            var next = UI.Btn(safe, Art.Ui("Yellow", "button_rectangle_depth_gradient"), "İleri", 60, UI.Ink, g.Next);
            next.GetComponent<RectTransform>().At(.5f, 0, .5f, 0, 0, 90, 640, 160);
            next.gameObject.AddComponent<Breathe>();
            g.nextLabel = next.GetComponentInChildren<Text>();

            g.ShowPage(0);
            return g;
        }

        void ShowPage(int p)
        {
            page = Mathf.Clamp(p, 0, Pages.Length - 1);
            UI.Clear(content);
            var pg = Pages[page];

            var card = UI.Node(content, "Art").At(.5f, .64f, .5f, .5f, 0, 0, 700, 600);
            var glow = UI.Img(card, Art.Dot(), new Color(1, 1, 1, .14f), "glow");
            glow.rectTransform.At(.5f, .5f, .5f, .5f, 0, 0, 900, 900);
            for (int i = 0; i < pg.art.Length; i++)
            {
                var a = pg.art[i];
                var im = UI.Img(card, Art.Load(a.sprite), Color.white, "art");
                im.rectTransform.At(.5f, .5f, .5f, .5f, a.x, a.y, a.size, a.size);
                im.rectTransform.localRotation = Quaternion.Euler(0, 0, a.rot);
                im.gameObject.AddComponent<Pop>().delay = 0.05f + i * 0.06f;
                var f = im.gameObject.AddComponent<Floaty>();
                f.amp = 10; f.speed = 1.4f; f.phase = i * 1.3f;
            }

            var t = UI.Stroke(UI.Drop(UI.Txt(content, pg.title, 92, Color.white), Art.Hex("#0B1D63"), 10), Art.Hex("#0B1D63"), 4);
            t.rectTransform.At(.5f, .34f, .5f, .5f, 0, 0, 980, 240);
            var body = UI.Txt(content, pg.text, 46, UI.Soft, TextAnchor.UpperCenter, false);
            body.rectTransform.At(.5f, .34f, .5f, 1, 0, -140, 900, 240);

            for (int i = 0; i < dots.Length; i++)
            {
                dots[i].color = i == page ? UI.Sun : new Color(1, 1, 1, .35f);
                dots[i].rectTransform.localScale = Vector3.one * (i == page ? 1.3f : 1f);
            }
            nextLabel.text = page == Pages.Length - 1 ? "Başla!" : "İleri";
            Sfx.Play("jump", 0.35f, 1.2f + page * 0.08f);
        }

        void Next()
        {
            if (closing) return;
            if (page >= Pages.Length - 1) Close();
            else ShowPage(page + 1);
        }

        public void Close()
        {
            if (closing) return;
            closing = true;
            Settings.GuideSeen = true;
            var a = done;
            done = null;
            var o = gameObject.AddComponent<Overlay>();
            o.life = 0;
            a?.Invoke();
        }

        public void OnBeginDrag(PointerEventData e) => dragFrom = e.position;
        public void OnDrag(PointerEventData e) { }

        public void OnEndDrag(PointerEventData e)
        {
            float dx = e.position.x - dragFrom.x;
            if (Mathf.Abs(dx) < Scr.W * 0.12f) return;
            if (dx < 0) Next();
            else if (page > 0) ShowPage(page - 1);
        }
    }
}
