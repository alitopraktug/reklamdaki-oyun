using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RO
{
    /// Arayüzü koddan kurmak için kısa yardımcılar (referans çözünürlük 1080×1920).
    public static class UI
    {
        static readonly System.Globalization.CultureInfo Tr = new System.Globalization.CultureInfo("tr-TR");
        /// Türkçe büyük harf: "Mavi" → "MAVİ" (ToUpperInvariant "MAVI" yapar).
        public static string Upper(string s) => s.ToUpper(Tr);

        public static Font Display, Body;
        public static readonly Color Ink = Art.Hex("#14204F");
        public static readonly Color Soft = Art.Hex("#D3DEFF");
        public static readonly Color Sun = Art.Hex("#FFC83A");
        public static readonly Color Red = Art.Hex("#FF5A4E");

        public static void Init()
        {
            Display = Resources.Load<Font>("Fonts/Nunito-Black");
            Body = Resources.Load<Font>("Fonts/Nunito-ExtraBold");
        }

        public static RectTransform Node(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        /// Ebeveyne göre uzanan çapa; kenar boşlukları sol, alt, sağ, üst.
        public static RectTransform Fill(this RectTransform rt, float minX, float minY, float maxX, float maxY, float l = 0, float b = 0, float r = 0, float t = 0)
        {
            rt.anchorMin = new Vector2(minX, minY);
            rt.anchorMax = new Vector2(maxX, maxY);
            rt.offsetMin = new Vector2(l, b);
            rt.offsetMax = new Vector2(-r, -t);
            return rt;
        }

        /// Tek noktaya çapalı, sabit boyutlu yerleşim.
        public static RectTransform At(this RectTransform rt, float ax, float ay, float px, float py, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(ax, ay);
            rt.pivot = new Vector2(px, py);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        public static Image Img(Transform parent, Sprite s, Color c, string name = "img")
        {
            var rt = Node(parent, name);
            var im = rt.gameObject.AddComponent<Image>();
            im.sprite = s;
            im.color = c;
            if (s != null && s.border != Vector4.zero) im.type = Image.Type.Sliced;
            // düz renk ve degrade (4 piksel genişlik) esnetilerek kullanılır; diğer resimler oranını korur
            else im.preserveAspect = s != null && s.texture.width > 4;
            im.raycastTarget = false;
            return im;
        }

        public static Text Txt(Transform parent, string text, int size, Color c, TextAnchor a = TextAnchor.MiddleCenter, bool display = true)
        {
            var rt = Node(parent, "txt");
            var t = rt.gameObject.AddComponent<Text>();
            t.font = display ? Display : Body;
            t.text = text;
            t.fontSize = size;
            t.color = c;
            t.alignment = a;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.lineSpacing = 0.95f;
            return t;
        }

        public static T Stroke<T>(T g, Color c, float d) where T : Graphic
        {
            var o = g.gameObject.AddComponent<Outline>();
            o.effectColor = c;
            o.effectDistance = new Vector2(d, -d);
            return g;
        }

        public static T Drop<T>(T g, Color c, float d) where T : Graphic
        {
            var o = g.gameObject.AddComponent<Shadow>();
            o.effectColor = c;
            o.effectDistance = new Vector2(0, -d);
            return g;
        }

        public static LayoutElement Size(Component c, float h, float w = -1)
        {
            var le = c.gameObject.GetComponent<LayoutElement>();
            if (le == null) le = c.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = h;
            le.minHeight = h;
            if (w >= 0) { le.preferredWidth = w; le.minWidth = w; }
            return le;
        }

        /// Kenney butonu: basınca küçülür, tıklama sesi çalar. Derinlikli sprite'larda yazı biraz yukarıda durur.
        public static Button Btn(Transform parent, Sprite s, string label, int size, Color textCol, Action onClick, bool depth = true)
        {
            var im = Img(parent, s, Color.white, "btn");
            im.raycastTarget = true;
            var b = im.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            im.gameObject.AddComponent<Juice>();
            if (label != null)
            {
                var t = Txt(im.transform, label, size, textCol);
                t.rectTransform.Fill(0, 0, 1, 1, 10, depth ? 18 : 6, 10, 4);
            }
            b.onClick.AddListener(() => { Sfx.Play("select", 0.6f); onClick?.Invoke(); });
            return b;
        }

        /// Gölgeli, degradeli kalın kenarlı panel. Döndürülen Image ana yüzeydir; gölge onun arkasında durur.
        public static Image Panel(Transform parent, string name, Color top, Color bottom, Color border, float depth = 16)
        {
            var host = Node(parent, name);
            var shadow = Img(host, RoundSprite("shadow_" + ColorUtility.ToHtmlStringRGB(border), border, border, border, 0), new Color(1, 1, 1, 1), "shadow");
            shadow.rectTransform.Fill(0, 0, 1, 1, 0, -depth, 0, depth);
            var face = Img(host, RoundSprite("face_" + ColorUtility.ToHtmlStringRGB(top) + ColorUtility.ToHtmlStringRGB(bottom), top, bottom, border, 7), Color.white, "face");
            face.rectTransform.Fill(0, 0, 1, 1);
            return face;
        }

        static Sprite RoundSprite(string key, Color top, Color bottom, Color border, int bw)
            => Art.RoundRect(key, 160, 160, 56, top, bottom, border, bw, 100);

        public static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(t.GetChild(i).gameObject);
        }
    }

    /// Basılınca hafifçe küçülen buton hissi.
    public class Juice : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        Vector3 target = Vector3.one;
        public void OnPointerDown(PointerEventData e) { var b = GetComponent<Button>(); if (b == null || b.interactable) target = Vector3.one * 0.93f; }
        public void OnPointerUp(PointerEventData e) => target = Vector3.one;
        public void OnPointerExit(PointerEventData e) => target = Vector3.one;
        void Update() => transform.localScale = Vector3.Lerp(transform.localScale, target, Time.unscaledDeltaTime * 20f);
    }

    /// Çentikli telefonlarda arayüzü güvenli alanın içinde tutar.
    /// Ekran boyutu ve güvenli alan. Normalde Screen'den okunur; arka plan görüntü testleri (QaShots)
    /// telefon boyutunu buradan verir.
    public static class Scr
    {
        public static Vector2Int? Override;
        public static Rect? SafeOverride;
        public static int W => Override?.x ?? Screen.width;
        public static int H => Override?.y ?? Screen.height;
        public static Rect Safe => SafeOverride ?? Screen.safeArea;
    }

    public class SafeArea : MonoBehaviour
    {
        Rect last;
        void Update()
        {
            var sa = Scr.Safe;
            if (sa == last || Scr.W == 0) return;
            last = sa;
            var rt = (RectTransform)transform;
            rt.anchorMin = new Vector2(sa.xMin / Scr.W, sa.yMin / Scr.H);
            rt.anchorMax = new Vector2(sa.xMax / Scr.W, sa.yMax / Scr.H);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }

    /// Menüdeki süs nesnelerini yavaşça süzdürür.
    public class Floaty : MonoBehaviour
    {
        public float amp = 14, speed = 1.2f, spin = 0, phase;
        Vector2 basePos;
        RectTransform rt;
        void Start() { rt = (RectTransform)transform; basePos = rt.anchoredPosition; }
        void Update()
        {
            float t = Time.unscaledTime * speed + phase;
            rt.anchoredPosition = basePos + new Vector2(0, Mathf.Sin(t) * amp);
            if (spin != 0) rt.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * 0.7f) * spin);
        }
    }

    /// Sıradaki bölüm butonunu dikkat çekmek için hafifçe büyütüp küçültür.
    public class Breathe : MonoBehaviour
    {
        void Update() => transform.localScale = Vector3.one * (1 + Mathf.Sin(Time.unscaledTime * 4f) * 0.06f);
    }

    /// Açılırken esneyerek büyüme.
    public class Pop : MonoBehaviour
    {
        public float delay, dur = 0.35f;
        float t;
        void Awake() => transform.localScale = Vector3.zero;
        void Update()
        {
            t += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01((t - delay) / dur);
            float s = p <= 0 ? 0 : 1 + 2.2f * Mathf.Pow(p - 1, 3) + 1.2f * Mathf.Pow(p - 1, 2);
            transform.localScale = Vector3.one * s;
            if (p >= 1) { transform.localScale = Vector3.one; enabled = false; }
        }
    }

    /// Ekranın üstünden yağan konfeti.
    public class Confetti : MonoBehaviour
    {
        class Bit { public RectTransform rt; public Vector2 v; public float spin, life; }
        readonly List<Bit> bits = new List<Bit>();
        static readonly string[] Cols = { "#FFC83A", "#FF5A4E", "#3EA6FF", "#33D17A", "#B57CFF", "#FFFFFF" };

        public static void Burst(Transform canvasRoot, int n = 130)
        {
            var host = UI.Node(canvasRoot, "Confetti").Fill(0, 0, 1, 1);
            var c = host.gameObject.AddComponent<Confetti>();
            var rnd = new System.Random();
            for (int i = 0; i < n; i++)
            {
                var im = UI.Img(host, null, Art.Hex(Cols[i % Cols.Length]), "bit");
                var rt = im.rectTransform;
                bool left = i % 2 == 0;
                rt.At(left ? 0 : 1, 0.45f, .5f, .5f, 0, 0, 18 + (float)rnd.NextDouble() * 14, 26 + (float)rnd.NextDouble() * 18);
                c.bits.Add(new Bit
                {
                    rt = rt,
                    v = new Vector2((left ? 1 : -1) * (500 + (float)rnd.NextDouble() * 900), 1400 + (float)rnd.NextDouble() * 1200),
                    spin = ((float)rnd.NextDouble() - .5f) * 900,
                    life = 0
                });
            }
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            bool any = false;
            foreach (var b in bits)
            {
                b.life += dt;
                b.v.y -= 2600 * dt;
                b.v.x *= 1 - dt * 0.9f;
                b.rt.anchoredPosition += b.v * dt;
                b.rt.localRotation = Quaternion.Euler(0, 0, b.life * b.spin);
                b.rt.localScale = new Vector3(1, Mathf.Cos(b.life * 9f), 1);
                if (b.rt.anchoredPosition.y > -2400) any = true;
            }
            if (!any || bits.Count == 0) Destroy(gameObject);
        }
    }
}
