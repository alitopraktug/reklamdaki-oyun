using UnityEngine;
using UnityEngine.UI;

namespace RO.Party
{
    /// Parti Odası: menüdeki parti kartından açılan, kaydırılan oyun listesi. Üstte 2/3/4 kişi seçimi,
    /// altında kategorilere ayrılmış bütün parti oyunları. Bir oyundan menüye dönülünce oda yeniden açılır.
    public class PartyHub : MonoBehaviour
    {
        public static bool ReopenAfterGame;
        static PartyHub open;
        GameDef def;
        RectTransform content;
        bool closing;

        public static void Show(Transform canvas, GameDef d)
        {
            if (open != null) return;
            var root = UI.Node(canvas, "PartyHub").Fill(0, 0, 1, 1);
            root.SetAsLastSibling();
            var hub = root.gameObject.AddComponent<PartyHub>();
            open = hub;
            hub.def = d;

            var bg = UI.Img(root, Art.Gradient("partyhub", Art.Hex("#3A1F8F"), Art.Hex("#120A3D")), Color.white, "bg");
            bg.type = Image.Type.Simple;
            bg.rectTransform.Fill(0, 0, 1, 1, -40, -40, -40, -40);
            bg.raycastTarget = true;

            var safe = UI.Node(root, "Safe").Fill(0, 0, 1, 1);
            safe.gameObject.AddComponent<SafeArea>();

            var back = UI.Btn(safe, Art.Ui("Blue", "button_square_depth_gradient"), null, 0, Color.white, hub.Close);
            back.GetComponent<RectTransform>().At(0, 1, 0, 1, 30, -24, 132, 132);
            var arrow = UI.Img(back.transform, Art.Ui("Yellow", "arrow_basic_w"), Color.white);
            arrow.rectTransform.Fill(0, 0, 1, 1, 34, 40, 34, 26);
            var title = UI.Stroke(UI.Drop(UI.Txt(safe, "PARTİ ODASI", 72, Color.white), Art.Hex("#1A0B4F"), 8), Art.Hex("#1A0B4F"), 4);
            title.rectTransform.Fill(0, 1, 1, 1, 180, -150, 180, 30);
            var sub = UI.Txt(safe, PartyCatalog.All.Length + " oyun · aynı telefonda 2-4 kişi", 34, Art.Hex("#E3D6FF"), TextAnchor.MiddleCenter, false);
            sub.rectTransform.Fill(0, 1, 1, 1, 60, -210, 60, 150);

            // oyuncu sayısı
            var seg = UI.Node(safe, "Players").Fill(0, 1, 1, 1, 48, -350, 48, 230);
            var hl = seg.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 16;
            hl.childControlWidth = hl.childControlHeight = true;
            hl.childForceExpandWidth = hl.childForceExpandHeight = true;
            hub.BuildSeg(seg);

            // oyun listesi
            var scroll = UI.Node(safe, "Scroll").Fill(0, 0, 1, 1, 0, 0, 0, 370);
            var sr = scroll.gameObject.AddComponent<ScrollRect>();
            sr.horizontal = false;
            sr.scrollSensitivity = 40;
            var vp = UI.Node(scroll, "Viewport").Fill(0, 0, 1, 1);
            vp.gameObject.AddComponent<RectMask2D>();
            vp.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0);
            hub.content = UI.Node(vp, "Content");
            hub.content.anchorMin = new Vector2(0, 1);
            hub.content.anchorMax = new Vector2(1, 1);
            hub.content.pivot = new Vector2(.5f, 1);
            hub.content.anchoredPosition = Vector2.zero;
            hub.content.sizeDelta = Vector2.zero;
            var vl = hub.content.gameObject.AddComponent<VerticalLayoutGroup>();
            vl.padding = new RectOffset(48, 48, 10, 80);
            vl.spacing = 18;
            vl.childControlWidth = vl.childControlHeight = true;
            vl.childForceExpandWidth = true;
            vl.childForceExpandHeight = false;
            hub.content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            sr.viewport = vp;
            sr.content = hub.content;
            hub.BuildList();
            root.gameObject.AddComponent<Pop>().dur = .25f;
        }

        static int Players => Mathf.Clamp(PlayerPrefs.GetInt("partyN", 2), 2, 4);

        void BuildSeg(Transform seg)
        {
            UI.Clear(seg);
            for (int p = 2; p <= 4; p++)
            {
                int pp = p;
                UI.Btn(seg, Art.Ui(p == Players ? "Yellow" : "Grey", "button_rectangle_depth_gradient"), p + " kişi", 46, UI.Ink,
                    () => { PlayerPrefs.SetInt("partyN", pp); PlayerPrefs.Save(); BuildSeg(seg); });
            }
        }

        void BuildList()
        {
            foreach (var cat in PartyCatalog.Categories)
            {
                var head = UI.Drop(UI.Txt(content, UI.Upper(cat), 40, UI.Sun, TextAnchor.LowerLeft), Art.Hex("#1A0B4F"), 4);
                UI.Size(head, 70);
                foreach (var e in PartyCatalog.All)
                {
                    if (e.cat != cat) continue;
                    var entry = e;
                    bool car = cat == "Arabalar";
                    var b = UI.Btn(content, Art.RoundRect(car ? "hubcar" : "hubrow", 160, 120, 40, Art.Hex(car ? "#4A2FA0" : "#2B2A8F"), Art.Hex(car ? "#331F7A" : "#1D1C6E"), Art.Hex("#120A3D"), 5), null, 0, Color.white,
                        () => Play(entry), false);
                    UI.Size(b, 150);
                    var iconBg = UI.Img(b.transform, Art.RoundRect("hubicon", 96, 96, 30, Color.white, Art.Hex("#E6DEFF"), Art.Hex("#120A3D"), 4), Color.white, "iconbg");
                    iconBg.rectTransform.At(0, .5f, 0, .5f, 22, 0, 110, 110);
                    var ic = UI.Img(iconBg.transform, Art.Load(entry.icon), Color.white, "icon");
                    ic.rectTransform.Fill(0, 0, 1, 1, 14, 14, 14, 14);
                    var nm = UI.Txt(b.transform, entry.name, 46, Color.white, TextAnchor.UpperLeft);
                    nm.rectTransform.Fill(0, 0, 1, 1, 156, 70, 210, 20);
                    var ds = UI.Txt(b.transform, entry.desc, 30, Art.Hex("#D9CCFF"), TextAnchor.UpperLeft, false);
                    ds.rectTransform.Fill(0, 0, 1, 1, 156, 14, 210, 80);
                    var play = UI.Img(b.transform, Art.Ui("Yellow", "button_rectangle_depth_gradient"), Color.white, "play");
                    play.rectTransform.At(1, .5f, 1, .5f, -20, 4, 180, 92);
                    var pt = UI.Txt(play.transform, "Oyna", 42, UI.Ink);
                    pt.rectTransform.Fill(0, 0, 1, 1, 0, 14, 0, 0);
                }
            }
        }

        void Play(PartyCatalog.Entry e)
        {
            if (closing) return;   // kapanırken ikinci bir oyuna dokunulmasın
            ReopenAfterGame = true;
            Close();
            App.I.StartGame(def, e.index * 10 + Players);
        }

        public void Close()
        {
            if (closing) return;
            closing = true;
            if (open == this) open = null;
            gameObject.AddComponent<Overlay>().life = 0;
        }

        void OnDestroy() { if (open == this) open = null; }

        public static bool IsOpen => open != null;
        public static void CloseOpen() { if (open != null) open.Close(); }
    }
}
