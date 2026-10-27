using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RO
{
    /// Bütün ödüllerin ortak gösterisi: karanlık perde, arkada dönen ışınlar, sallanan sandık.
    /// Dokununca sandık patlayarak açılır, altınlar sağ üstteki sayaca uçar, sayı tık tık artar.
    /// Altını çağıran verir (kayıt hemen yapılır); burası yalnızca görüntü ve ses. Kapanınca done çağrılır.
    public class RewardShow : MonoBehaviour, IPointerDownHandler
    {
        enum Step { Shake, Open, Fly, Done }

        RectTransform root, chest, rays, counterRt;
        Image chestImg;
        Text counter, hint;
        Step step;
        float t, stepT;
        int coins, shown;
        bool big;
        Action done;
        readonly List<(RectTransform rt, Vector2 from, Vector2 ctrl, float delay, bool arrived)> flying = new List<(RectTransform, Vector2, Vector2, float, bool)>();
        Vector2 target;

        public static RewardShow Play(string title, int coins, bool big = false, Action done = null)
        {
            var canvas = App.I.Canvas.transform;
            var root = UI.Node(canvas, "RewardShow").Fill(0, 0, 1, 1);
            root.SetAsLastSibling();
            var dim = UI.Img(root, null, new Color(0.04f, 0.07f, 0.25f, 0.92f), "dim");
            dim.rectTransform.Fill(0, 0, 1, 1);
            dim.raycastTarget = true;
            var r = root.gameObject.AddComponent<RewardShow>();
            r.root = root; r.coins = coins; r.big = big; r.done = done;

            r.rays = UI.Img(root, Rays(), big ? new Color(1, .85f, .3f, .55f) : new Color(1, .95f, .7f, .35f), "rays").rectTransform;
            r.rays.At(.5f, .52f, .5f, .5f, 0, 0, 1500, 1500);
            var glow = UI.Img(root, Art.Dot(), new Color(1, .85f, .4f, .35f), "glow");
            glow.rectTransform.At(.5f, .52f, .5f, .5f, 0, 0, 700, 700);

            var tt = UI.Stroke(UI.Drop(UI.Txt(root, title, 76, UI.Sun), Art.Hex("#0B1D63"), 10), Art.Hex("#0B1D63"), 4);
            tt.rectTransform.At(.5f, .78f, .5f, .5f, 0, 0, 1000, 200);
            tt.resizeTextForBestFit = true; tt.resizeTextMinSize = 40; tt.resizeTextMaxSize = 76;
            tt.gameObject.AddComponent<Pop>();

            r.chestImg = UI.Img(root, Chest(false), Color.white, "chest");
            r.chest = r.chestImg.rectTransform;
            r.chest.At(.5f, .5f, .5f, .5f, 0, 0, big ? 460 : 380, big ? 460 : 380);
            r.chest.gameObject.AddComponent<Pop>().dur = .35f;

            r.hint = UI.Stroke(UI.Txt(root, "Dokun, aç!", 54, Color.white), new Color(0, 0, 0, .5f), 3);
            r.hint.rectTransform.At(.5f, .3f, .5f, .5f, 0, 0, 800, 100);
            r.hint.gameObject.AddComponent<Breathe>();

            // sayaç: sağ üstte, menüdeki altın hapının yerinde
            var pill = UI.Img(root, Art.RoundRect("pill", 128, 96, 48, Art.Hex("#10267A"), Art.Hex("#0B1D63"), Art.Hex("#081650"), 4), Color.white, "counter");
            r.counterRt = pill.rectTransform;
            r.counterRt.At(1, 1, 1, 1, -24, -150, 300, 100);
            var coin = UI.Img(pill.transform, Art.Tile("hud_coin"), Color.white);
            coin.rectTransform.At(0, .5f, 0, .5f, 10, 0, 80, 80);
            r.counter = UI.Txt(pill.transform, "+0", 50, UI.Sun, TextAnchor.MiddleRight);
            r.counter.rectTransform.Fill(0, 0, 1, 1, 90, 4, 28, 0);
            r.counterRt.gameObject.SetActive(false);   // sandık açılınca belirir
            Sfx.Play("jump", .6f, .8f);
            return r;
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (step == Step.Shake && t > .3f) Open();
            else if (step == Step.Done) Close();
        }

        void Open()
        {
            step = Step.Open; stepT = 0;
            chestImg.sprite = Chest(true);
            hint.text = "";
            Sfx.Play("magic", 1f, big ? .8f : 1f);
            App.I.Shake(big ? .8f : .45f);
            Confetti.Burst(App.I.Canvas.transform, big ? 180 : 90);
            root.SetAsLastSibling();
            // altınlar: ödüle göre 8-28 tane, sandıktan sayaca kavisle uçar
            var rr = root.rect;
            target = new Vector2(rr.width / 2 - 24 - 150 + 40, rr.height / 2 - 150 - 50);
            int n = Mathf.Clamp(coins / 15, 8, big ? 28 : 18);
            for (int i = 0; i < n; i++)
            {
                var c = UI.Img(root, Art.Tile("coin_gold"), Color.white, "fly");
                var rt = c.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(.5f, .5f);
                rt.sizeDelta = Vector2.one * 90;
                var from = new Vector2(UnityEngine.Random.Range(-90f, 90f), rr.height * .02f + UnityEngine.Random.Range(-40f, 60f));
                var ctrl = from + new Vector2(UnityEngine.Random.Range(-420f, 420f), UnityEngine.Random.Range(250f, 650f));
                rt.anchoredPosition = from;
                flying.Add((rt, from, ctrl, .15f + i * .045f, false));
            }
            counterRt.gameObject.SetActive(true);
            counterRt.SetAsLastSibling();
        }

        void Close()
        {
            if (step == Step.Done && t < 0) return;
            var d = done; done = null;
            gameObject.AddComponent<Overlay>().life = 0;
            t = -1;
            d?.Invoke();
        }

        void Update()
        {
            t += Time.unscaledDeltaTime;
            stepT += Time.unscaledDeltaTime;
            rays.localRotation = Quaternion.Euler(0, 0, -t * (big ? 40 : 22));
            switch (step)
            {
                case Step.Shake:
                {
                    // sallanma giderek artar; 2.5 sn dokunulmazsa kendiliğinden açılır
                    float amp = Mathf.Lerp(3, 12, Mathf.PingPong(t, 1.2f) / 1.2f);
                    chest.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * 22) * amp);
                    if (t > 2.5f) Open();
                    break;
                }
                case Step.Open:
                case Step.Fly:
                {
                    chest.localRotation = Quaternion.identity;
                    float pop = Mathf.Clamp01(stepT / .25f);
                    chest.localScale = Vector3.one * (1 + Mathf.Sin(pop * Mathf.PI) * .25f);
                    bool all = true;
                    for (int i = 0; i < flying.Count; i++)
                    {
                        var f = flying[i];
                        float u = Mathf.Clamp01((stepT - f.delay) / .6f);
                        if (u < 1) all = false;
                        Vector2 a = Vector2.Lerp(f.from, f.ctrl, u), b = Vector2.Lerp(f.ctrl, target, u);
                        f.rt.anchoredPosition = Vector2.Lerp(a, b, u);
                        f.rt.localScale = Vector3.one * Mathf.Lerp(1.1f, .55f, u);
                        f.rt.localRotation = Quaternion.Euler(0, 0, u * 540);
                        if (u >= 1 && !f.arrived)
                        {
                            f.arrived = true;
                            f.rt.gameObject.SetActive(false);
                            Sfx.Play("coin", .35f, 1f + i * .03f);
                            counterRt.localScale = Vector3.one * 1.15f;
                        }
                        flying[i] = f;
                    }
                    counterRt.localScale = Vector3.Lerp(counterRt.localScale, Vector3.one, Time.unscaledDeltaTime * 10);
                    int arrived = 0; foreach (var f in flying) if (f.arrived) arrived++;
                    shown = flying.Count == 0 ? coins : Mathf.RoundToInt(coins * arrived / (float)flying.Count);
                    counter.text = "+" + shown;
                    if (all && stepT > .4f)
                    {
                        step = Step.Done; stepT = 0;
                        hint.text = "+" + coins + " altın!  Dokun";
                    }
                    break;
                }
                case Step.Done:
                    if (stepT > 1.6f) Close();
                    break;
            }
        }

        // ------------------------------------------------------------ çizimler

        static Sprite chestClosed, chestOpen, raySprite;

        static Sprite Rays()
        {
            if (raySprite != null) return raySprite;
            int s = 256;
            var t = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float dx = x - s / 2f, dy = y - s / 2f, r = Mathf.Sqrt(dx * dx + dy * dy) / (s / 2f);
                float ang = Mathf.Atan2(dy, dx);
                float ray = Mathf.Clamp01(Mathf.Cos(ang * 12) * 3 - 1.5f);
                float a = ray * Mathf.Clamp01(1 - r) * Mathf.Clamp01(r * 4);
                px[y * s + x] = new Color(1, 1, 1, a);
            }
            t.SetPixels32(px); t.Apply(false, true);
            return raySprite = Sprite.Create(t, new Rect(0, 0, s, s), new Vector2(.5f, .5f), 100);
        }

        /// Kalın kenarlı tahta sandık: altın bantlar, kilit; açıkken kapak kalkar ve içi altınla parlar.
        public static Sprite Chest(bool open)
        {
            if (open ? chestOpen != null : chestClosed != null) return open ? chestOpen : chestClosed;
            int s = 192;
            var t = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            var px = new Color32[s * s];
            Color ink = Art.Hex("#2A1A10"), wood = Art.Hex("#B56A2E"), woodD = Art.Hex("#8A4B1E"), gold = Art.Hex("#FFC83A"), goldD = Art.Hex("#E09A12"), glow = Art.Hex("#FFF1A8");
            void Box(int x0, int y0, int x1, int y1, Color c) { for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) if (x >= 0 && y >= 0 && x < s && y < s) px[y * s + x] = c; }
            // gövde
            Box(18, 14, 174, 104, ink); Box(24, 20, 168, 98, wood); Box(24, 20, 168, 34, woodD);
            Box(36, 20, 50, 98, gold); Box(142, 20, 156, 98, gold);
            if (!open)
            {
                Box(14, 98, 178, 152, ink); Box(20, 104, 172, 146, wood); Box(20, 132, 172, 146, Color.Lerp(wood, Color.white, .2f));
                Box(36, 104, 50, 146, gold); Box(142, 104, 156, 146, gold);
                Box(82, 80, 110, 120, ink); Box(87, 85, 105, 115, gold); Box(93, 92, 99, 104, ink);
            }
            else
            {
                Box(26, 92, 166, 112, glow);   // içi parlar
                for (int k = 0; k < 7; k++) { int cx = 40 + k * 18, cy = 104 + (k % 2) * 8; Box(cx - 8, cy - 6, cx + 8, cy + 8, gold); Box(cx - 5, cy - 3, cx + 5, cy + 5, goldD); }
                Box(14, 150, 178, 186, ink); Box(20, 156, 172, 180, wood);   // kalkmış kapak
                Box(36, 156, 50, 180, gold); Box(142, 156, 156, 180, gold);
            }
            t.SetPixels32(px); t.Apply(false, true);
            var spr = Sprite.Create(t, new Rect(0, 0, s, s), new Vector2(.5f, .5f), 100);
            if (open) chestOpen = spr; else chestClosed = spr;
            return spr;
        }
    }
}
