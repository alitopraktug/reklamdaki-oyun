using System;
using UnityEngine;
using UnityEngine.UI;

namespace RO
{
    /// Ayarlar penceresiyle aynı görünümde açılır pencere: karartma, mavi panel, sarı başlık şeridi, kapatma düğmesi.
    /// İçerik "Rows" dikey listesine eklenir.
    public class Modal : MonoBehaviour
    {
        public RectTransform rows;
        public Action closed;
        bool closing;

        public static Modal Build(Transform canvas, string name, string title, float h, bool dimCloses = true)
        {
            var root = UI.Node(canvas, name).Fill(0, 0, 1, 1);
            root.SetAsLastSibling();
            var m = root.gameObject.AddComponent<Modal>();

            var dim = UI.Btn(root, null, null, 0, Color.white, () => { if (dimCloses) m.Close(); }, false);
            dim.GetComponent<Image>().color = new Color(0.02f, 0.06f, 0.2f, 0.75f);
            dim.GetComponent<RectTransform>().Fill(0, 0, 1, 1);
            Destroy(dim.GetComponent<Juice>());

            var panel = UI.Panel(root, "panel", Art.Hex("#4A8BFF"), Art.Hex("#234DD3"), Art.Hex("#0B1D63"), 22);
            var host = (RectTransform)panel.transform.parent;
            host.At(.5f, .5f, .5f, .5f, 0, 0, 940, h);
            host.gameObject.AddComponent<Pop>();

            var ribbon = UI.Img(panel.transform, Art.Ui("Yellow", "button_rectangle_depth_gradient"), Color.white, "ribbon");
            ribbon.rectTransform.At(.5f, 1, .5f, .5f, 0, 0, 620, 130);
            var t = UI.Txt(ribbon.transform, title, 56, UI.Ink);
            t.rectTransform.Fill(0, 0, 1, 1, 10, 18, 10, 4);

            var close = UI.Btn(panel.transform, Art.Ui("Red", "button_square_depth_gradient"), "X", 60, Color.white, m.Close);
            close.GetComponent<RectTransform>().At(1, 1, .5f, .5f, -20, -20, 120, 120);

            m.rows = UI.Node(panel.transform, "Rows").Fill(0, 0, 1, 1, 56, 56, 56, 110);
            var vl = m.rows.gameObject.AddComponent<VerticalLayoutGroup>();
            vl.spacing = 24;
            vl.childControlWidth = vl.childControlHeight = true;
            vl.childForceExpandWidth = true;
            vl.childForceExpandHeight = false;
            return m;
        }

        public Text Text(string s, int size, float h, Color? c = null)
        {
            var t = UI.Txt(rows, s, size, c ?? Color.white, TextAnchor.MiddleCenter, false);
            UI.Size(t, h);
            return t;
        }

        public Button Button(string color, string label, int size, Color textCol, Action onClick, float h = 140)
        {
            var b = UI.Btn(rows, Art.Ui(color, "button_rectangle_depth_gradient"), label, size, textCol, onClick);
            UI.Size(b, h);
            return b;
        }

        /// Pencereyi içeriğin boyuna göre kısaltır (en çok ekranın %88'i).
        public void Fit()
        {
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(rows);
            float pref = LayoutUtility.GetPreferredHeight(rows) + 56 + 110 + 20;
            var host = (RectTransform)rows.parent.parent;
            var canvasH = ((RectTransform)transform.parent).rect.height;
            host.sizeDelta = new Vector2(host.sizeDelta.x, Mathf.Min(pref, canvasH * 0.88f));
        }

        public void Close()
        {
            if (closing) return;
            closing = true;
            gameObject.AddComponent<Overlay>().life = 0;
            var c = closed;
            closed = null;
            c?.Invoke();
        }
    }

    /// Ekranın altında beliren kısa bilgi yazısı.
    public class Toast : MonoBehaviour
    {
        static Toast current;
        float t;
        CanvasGroup g;

        public static void Show(string text)
        {
            if (string.IsNullOrEmpty(text) || App.I == null) return;
            if (current != null) Destroy(current.gameObject);
            var img = UI.Img(App.I.Canvas.transform, Art.RoundRect("toast", 128, 96, 48, Art.Hex("#14246E"), Art.Hex("#0B1A55"), Color.white, 4), new Color(1, 1, 1, .95f), "Toast");
            img.raycastTarget = false;
            img.rectTransform.At(.5f, 0, .5f, 0, 0, 260, 940, 150);
            img.transform.SetAsLastSibling();
            var tx = UI.Txt(img.transform, text, 38, Color.white, TextAnchor.MiddleCenter, false);
            tx.rectTransform.Fill(0, 0, 1, 1, 30, 6, 30, 6);
            tx.raycastTarget = false;
            current = img.gameObject.AddComponent<Toast>();
            current.g = img.gameObject.AddComponent<CanvasGroup>();
            current.g.blocksRaycasts = false;
        }

        void Update()
        {
            t += Time.unscaledDeltaTime;
            g.alpha = t < 0.2f ? t / 0.2f : t > 2.6f ? Mathf.Max(0, 1 - (t - 2.6f) / 0.4f) : 1;
            if (t > 3f) Destroy(gameObject);
        }
    }
}
