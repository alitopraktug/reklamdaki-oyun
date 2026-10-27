using System;
using UnityEngine;
using UnityEngine.UI;

namespace RO
{
    /// Ayarlar penceresi: müzik, ses efektleri, titreşim, rehberi yeniden gösterme ve emeği geçenler.
    public class SettingsPanel : MonoBehaviour
    {
        public static SettingsPanel Open;
        bool closing;

        public static SettingsPanel Show(Transform canvas)
        {
            if (Open != null) return Open;
            var root = UI.Node(canvas, "Settings").Fill(0, 0, 1, 1);
            var sp = root.gameObject.AddComponent<SettingsPanel>();
            Open = sp;

            var dim = UI.Btn(root, null, null, 0, Color.white, sp.Close, false);
            dim.GetComponent<Image>().color = new Color(0.02f, 0.06f, 0.2f, 0.75f);
            dim.GetComponent<RectTransform>().Fill(0, 0, 1, 1);
            Destroy(dim.GetComponent<Juice>());

            var panel = UI.Panel(root, "panel", Art.Hex("#4A8BFF"), Art.Hex("#234DD3"), Art.Hex("#0B1D63"), 22);
            var host = (RectTransform)panel.transform.parent;
            host.At(.5f, .5f, .5f, .5f, 0, 0, 920, 1480);
            host.gameObject.AddComponent<Pop>();

            var ribbon = UI.Img(panel.transform, Art.Ui("Yellow", "button_rectangle_depth_gradient"), Color.white, "ribbon");
            ribbon.rectTransform.At(.5f, 1, .5f, .5f, 0, 0, 560, 130);
            var title = UI.Txt(ribbon.transform, "AYARLAR", 60, UI.Ink);
            title.rectTransform.Fill(0, 0, 1, 1, 10, 18, 10, 4);

            var close = UI.Btn(panel.transform, Art.Ui("Red", "button_square_depth_gradient"), "X", 60, Color.white, sp.Close);
            close.GetComponent<RectTransform>().At(1, 1, .5f, .5f, -20, -20, 120, 120);

            var list = UI.Node(panel.transform, "Rows").Fill(0, 0, 1, 1, 60, 60, 60, 120);
            var vl = list.gameObject.AddComponent<VerticalLayoutGroup>();
            vl.spacing = 26;
            vl.childControlWidth = vl.childControlHeight = true;
            vl.childForceExpandWidth = true;
            vl.childForceExpandHeight = false;

            AddToggle(list, "Müzik", () => Settings.Music, v => Settings.Music = v);
            AddToggle(list, "Ses efektleri", () => Settings.Sound, v => Settings.Sound = v);
            AddToggle(list, "Titreşim", () => Settings.Vibration, v => { Settings.Vibration = v; if (v) Haptics.Buzz(); });

            var guide = UI.Btn(list, Art.Ui("Blue", "button_rectangle_depth_gradient"), "Nasıl oynanır?", 50, Color.white, () =>
            {
                sp.Close();
                Guide.Show(canvas);
            });
            UI.Size(guide, 140);

            var support = UI.Btn(list, Art.Ui("Yellow", "button_rectangle_depth_gradient"), Monetize.I.sim.supporter ? "Destekçisin, teşekkürler!" : "Reklamsız + Destek", 50, UI.Ink, () =>
            {
                sp.Close();
                SupportPanel.Show(canvas);
            });
            UI.Size(support, 140);

            var ads = UI.Btn(list, Art.Ui("Blue", "button_rectangle_depth_gradient"), "Reklam tercihleri", 50, Color.white, () =>
            {
                sp.Close();
                ConsentPanel.Show(canvas, null);
            });
            UI.Size(ads, 140);
            // mağazalar uygulama içinden de gizlilik politikasına ulaşılmasını ister
            if (ConsentPanel.PrivacyUrl.Length > 0)
            {
                var priv = UI.Btn(list, Art.Ui("Grey", "button_rectangle_depth_gradient"), "Gizlilik politikası", 46, UI.Ink, () => Application.OpenURL(ConsentPanel.PrivacyUrl));
                UI.Size(priv, 120);
            }

            bool cloudOn = CloudSync.I != null && CloudSync.I.store.Available;
            var save = UI.Txt(list, cloudOn ? "İlerlemen " + CloudSync.I.store.Name + " ile cihazların arasında eşitlenir." : "İlerlemen bu cihazda saklanır.", 34, UI.Soft, TextAnchor.MiddleCenter, false);
            UI.Size(save, 110);

            var credits = UI.Txt(list, "Grafikler: Kenney.nl (CC0)\nYazı tipi: Nunito (SIL OFL)\nMüzik ve oyun: Reklamdaki Oyun\nSürüm " + Application.version, 30, new Color(1, 1, 1, .6f), TextAnchor.MiddleCenter, false);
            UI.Size(credits, 200);
            return sp;
        }

        static void AddToggle(Transform list, string label, Func<bool> get, Action<bool> set)
        {
            var row = UI.Img(list, Art.RoundRect("setrow", 160, 120, 40, Art.Hex("#16307F"), Art.Hex("#0F2468"), Art.Hex("#0B1D63"), 5), Color.white, "row");
            UI.Size(row, 150);
            var t = UI.Txt(row.transform, label, 50, Color.white, TextAnchor.MiddleLeft);
            t.rectTransform.Fill(0, 0, 1, 1, 40, 0, 300, 0);

            // gerçek anahtar: yuvarlak ray, kayan beyaz topuz; açıkken yeşil
            Button btn = null;
            Image track = null;
            RectTransform knob = null;
            Text state = null;
            void Paint()
            {
                bool on = get();
                track.color = on ? Art.Hex("#33D17A") : Art.Hex("#5A6278");
                knob.anchoredPosition = new Vector2(on ? 52 : -52, 0);
                state.text = on ? "AÇIK" : "KAPALI";
                state.color = on ? Art.Hex("#B9F5CF") : new Color(1, 1, 1, .5f);
            }
            btn = UI.Btn(row.transform, Art.RoundRect("switch", 128, 64, 32, Color.white, Color.white, Art.Hex("#0B1D63"), 4), null, 0, Color.white, () => { set(!get()); Paint(); }, false);
            btn.GetComponent<RectTransform>().At(1, .5f, 1, .5f, -30, 0, 200, 96);
            track = btn.GetComponent<Image>();
            var kn = UI.Img(btn.transform, Art.Dot(), Color.white, "knob");
            knob = kn.rectTransform;
            knob.At(.5f, .5f, .5f, .5f, 0, 0, 80, 80);
            state = UI.Txt(row.transform, "", 30, Color.white, TextAnchor.MiddleRight);
            state.rectTransform.Fill(0, 0, 1, 1, 0, 0, 250, 0);
            Paint();
        }

        public void Close()
        {
            if (closing) return;
            closing = true;
            if (Open == this) Open = null;
            gameObject.AddComponent<Overlay>().life = 0;
        }

        void OnDestroy()
        {
            if (Open == this) Open = null;
        }
    }
}
