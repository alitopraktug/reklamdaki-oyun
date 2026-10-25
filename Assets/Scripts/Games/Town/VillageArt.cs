using System.Collections.Generic;
using UnityEngine;

namespace RO.Town
{
    /// Kasabam binalarını koddan çizer (Kenney tarzı: kalın koyu kenar, düz renk, üstte hafif ışık).
    /// Her şekil önce kenar renginde biraz büyük, sonra kendi renginde çizilir; böylece her parçanın çerçevesi olur.
    public static class VillageArt
    {
        const int S = 256;
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
        static readonly Color Ink = Art.Hex("#2A2340");

        class Canvas
        {
            public readonly Color32[] px = new Color32[S * S];

            void Put(int x, int y, Color c)
            {
                if (x < 0 || y < 0 || x >= S || y >= S) return;
                px[y * S + x] = c;
            }

            // y aşağıdan yukarı; kalın kenar için önce "o" kadar büyük kenar rengiyle çizilir
            public void Rect(float x0, float y0, float x1, float y1, Color c, float o = 5, float light = 0.18f)
            {
                if (o > 0) Rect(x0 - o, y0 - o, x1 + o, y1 + o, Ink, 0, 0);
                for (int y = (int)y0; y < (int)y1; y++)
                for (int x = (int)x0; x < (int)x1; x++)
                {
                    float k = Mathf.InverseLerp(y0, y1, y);
                    Put(x, y, Color.Lerp(c, Color.white, light * k * k));
                }
            }

            public void Circle(float cx, float cy, float r, Color c, float o = 5)
            {
                if (o > 0) Circle(cx, cy, r + o, Ink, 0);
                for (int y = (int)(cy - r); y <= (int)(cy + r); y++)
                for (int x = (int)(cx - r); x <= (int)(cx + r); x++)
                    if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r) Put(x, y, c);
            }

            /// Çatı: tabanı (x0..x1, y0), tepesi (tx, ty) olan üçgen.
            public void Tri(float x0, float x1, float y0, float tx, float ty, Color c, float o = 6)
            {
                if (o > 0) Tri(x0 - o * 1.6f, x1 + o * 1.6f, y0 - o, tx, ty + o * 1.4f, Ink, 0);
                for (int y = (int)y0; y <= (int)ty; y++)
                {
                    float k = (y - y0) / Mathf.Max(1, ty - y0);
                    float l = Mathf.Lerp(x0, tx, k), r = Mathf.Lerp(x1, tx, k);
                    for (int x = (int)l; x <= (int)r; x++) Put(x, y, Color.Lerp(c, Color.white, 0.15f * k));
                }
            }

            public Sprite Done()
            {
                var t = new Texture2D(S, S, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                t.SetPixels32(px);
                t.Apply(false, true);
                return Sprite.Create(t, new Rect(0, 0, S, S), new Vector2(.5f, 0), 100);
            }
        }

        static Color H(string h) => Art.Hex(h);
        static readonly Color Win = Art.Hex("#FFE68A"), Door = Art.Hex("#8A5A33"), Roof = Art.Hex("#C8453B"), Stone = Art.Hex("#B9BCC8");

        static void Windows(Canvas c, float x0, float x1, float y, int n, float size = 22)
        {
            if (n <= 0) return;
            float step = (x1 - x0) / n;
            for (int i = 0; i < n; i++)
            {
                float cx = x0 + step * (i + .5f);
                c.Rect(cx - size / 2, y, cx + size / 2, y + size, Win, 4, 0.05f);
                c.Rect(cx - 1.5f, y, cx + 1.5f, y + size, Ink, 0, 0);
            }
        }

        static void Flag(Canvas c, float x, float y, Color col)
        {
            c.Rect(x - 2, y, x + 2, y + 44, Ink, 0, 0);
            for (int k = 0; k < 20; k++) c.Rect(x + 2, y + 24 + k * .5f, x + 2 + (20 - k) * 1.4f, y + 25 + k * .5f, col, 0, 0);
        }

        static void Star(Canvas c, float cx, float cy)
        {
            c.Circle(cx, cy, 16, H("#FFD23A"), 4);
            c.Circle(cx - 4, cy + 4, 5, H("#FFF3B0"), 0);
        }

        /// Bina çizimi. level 0: boş arsa (inşaat tabelası).
        public static Sprite Building(int id, int level)
        {
            string key = id + "_" + level;
            if (cache.TryGetValue(key, out var s)) return s;
            var c = new Canvas();
            var b = VillageSim.Buildings[id];
            var col = H(b.color);
            // zemin gölgesi
            for (int y = 0; y < 14; y++)
            for (int x = 20; x < S - 20; x++)
            {
                float dx = (x - S / 2f) / (S / 2f - 20), dy = (y - 7) / 7f;
                if (dx * dx + dy * dy <= 1) c.px[y * S + x] = new Color(0, 0, 0, .22f);
            }

            if (level <= 0)
            {
                c.Rect(56, 10, 200, 40, H("#9C6B43"), 5);               // toprak yığını
                c.Rect(122, 40, 134, 120, H("#7A4F2E"), 4);              // direk
                c.Rect(84, 100, 172, 160, H("#F4D36B"), 5);              // tabela
                c.Rect(124, 112, 132, 150, Ink, 0, 0);                   // artı işareti
                c.Rect(110, 127, 146, 135, Ink, 0, 0);
                return cache[key] = c.Done();
            }

            float w = 120 + level * 10, x0 = S / 2f - w / 2, x1 = S / 2f + w / 2;
            switch (id)
            {
                case 0: // Fırın: sıcak turuncu duvar, baca, büyük vitrin
                    c.Rect(x1 - 46, 120, x1 - 22, 200, H("#8E8E9E"), 5);
                    c.Rect(x0, 14, x1, 120, col);
                    c.Tri(x0 - 6, x1 + 6, 120, S / 2f, 182, Roof);
                    c.Rect(S / 2f - 20, 14, S / 2f + 20, 72, Door, 5);
                    Windows(c, x0 + 6, S / 2f - 26, 62, Mathf.Min(level, 2), 24);
                    Windows(c, S / 2f + 26, x1 - 6, 62, Mathf.Min((level + 1) / 2, 2), 24);
                    c.Circle(x1 - 34, 214, 10, new Color(1, 1, 1, .8f), 0);
                    break;
                case 1: // Sakin Evi: mavi ev, kat sayısı seviyeyle artar
                {
                    float top = 70 + level * 22;
                    c.Rect(x0, 14, x1, top, col);
                    c.Tri(x0 - 8, x1 + 8, top, S / 2f, top + 66, Roof);
                    c.Rect(S / 2f - 16, 14, S / 2f + 16, 62, Door, 5);
                    for (int f = 0; f < level; f++) Windows(c, x0 + 8, x1 - 8, 72 + f * 22, 3, 16);
                    break;
                }
                case 2: // Çiftlik: kırmızı ahır, beyaz çapraz kapı, yanında saman
                    c.Rect(x0, 14, x1, 130, col);
                    c.Tri(x0 - 8, x1 + 8, 130, S / 2f, 196, H("#8C2F2A"));
                    c.Rect(S / 2f - 30, 14, S / 2f + 30, 90, H("#F3EDE0"), 5);
                    for (int k = 0; k < 60; k++) { c.Rect(S / 2f - 30 + k, 14 + k * 1.27f, S / 2f - 26 + k, 18 + k * 1.27f, col, 0, 0); c.Rect(S / 2f + 26 - k, 14 + k * 1.27f, S / 2f + 30 - k, 18 + k * 1.27f, col, 0, 0); }
                    c.Circle(S / 2f, 150, 12, Win, 4);
                    if (level >= 2) c.Rect(x1 + 8, 14, x1 + 40, 50, H("#E8C35A"), 4);
                    break;
                case 3: // Saat Kulesi: ince uzun kule, saat, sivri çatı
                {
                    float top = 120 + level * 16;
                    c.Rect(S / 2f - 34, 14, S / 2f + 34, top, col);
                    c.Tri(S / 2f - 44, S / 2f + 44, top, S / 2f, top + 60, H("#4A3A80"));
                    c.Circle(S / 2f, top - 34, 22, H("#FFFDF3"), 5);
                    c.Rect(S / 2f - 2, top - 34, S / 2f + 2, top - 18, Ink, 0, 0);
                    c.Rect(S / 2f - 2, top - 36, S / 2f + 12, top - 32, Ink, 0, 0);
                    c.Rect(S / 2f - 14, 14, S / 2f + 14, 58, Door, 5);
                    break;
                }
                case 4: // Değirmen: taş gövde (kanatlar ayrı çizilir ve döner)
                    c.Rect(S / 2f - 46, 14, S / 2f + 46, 150, H("#E9D7B0"));
                    c.Tri(S / 2f - 54, S / 2f + 54, 150, S / 2f, 198, Roof);
                    c.Rect(S / 2f - 16, 14, S / 2f + 16, 60, Door, 5);
                    Windows(c, S / 2f - 30, S / 2f + 30, 96, Mathf.Clamp(level - 1, 1, 2), 18);
                    break;
                case 5: // Pazar: çizgili tente, tezgah, meyveler
                    c.Rect(x0, 14, x1, 74, H("#B77A4A"));
                    for (int k = 0; k < 6 + level; k++)
                    {
                        float sx = x0 - 8 + k * (w + 16) / (6 + level);
                        c.Rect(sx, 110, sx + (w + 16) / (6 + level), 150, k % 2 == 0 ? col : H("#FFFFFF"), k == 0 ? 5 : 0, 0.1f);
                    }
                    c.Rect(x0 - 2, 74, x0 + 6, 110, Ink, 0, 0);
                    c.Rect(x1 - 6, 74, x1 + 2, 110, Ink, 0, 0);
                    for (int k = 0; k < level + 2; k++) c.Circle(x0 + 20 + k * (w - 40) / (level + 1), 84, 9, k % 3 == 0 ? H("#E8473C") : k % 3 == 1 ? H("#F2C230") : H("#5BC14A"), 3);
                    break;
                case 6: // Maden: kaya tepesi, karanlık ağız, ray ve altın dolu vagon
                    c.Circle(S / 2f, 30, 96 + level * 4, col);
                    c.Circle(S / 2f - 40, 70, 26, H("#8A94A3"), 0);
                    c.Rect(S / 2f - 30, 14, S / 2f + 30, 80, H("#1F1A2B"), 6);
                    c.Rect(S / 2f - 40, 74, S / 2f + 40, 86, Door, 4);
                    c.Rect(S / 2f + 44, 14, S / 2f + 96, 44, H("#8A5A33"), 4);
                    for (int k = 0; k < level + 1; k++) c.Circle(S / 2f + 52 + k * 9, 48, 8, H("#FFD23A"), 3);
                    break;
                case 7: // Altın Çeşme: havuz, sütun, altın su
                    c.Rect(x0 - 10, 14, x1 + 10, 56, Stone);
                    c.Rect(x0, 46, x1, 56, H("#5BB8F0"), 0, 0.3f);
                    c.Rect(S / 2f - 14, 56, S / 2f + 14, 120 + level * 8, Stone);
                    c.Circle(S / 2f, 130 + level * 8, 30, col);
                    c.Circle(S / 2f - 8, 138 + level * 8, 8, H("#FFF3B0"), 0);
                    for (int k = -1; k <= 1; k += 2) c.Rect(S / 2f + k * 30 - 3, 60, S / 2f + k * 30 + 3, 118 + level * 6, H("#7CD0FF"), 0, 0);
                    break;
            }
            if (level >= 3) Flag(c, id == 3 ? S / 2f : x0 + 10, id == 3 ? 120 + level * 16 + 58 : 170, H("#4FC36A"));
            if (level >= VillageSim.MaxLevel) Star(c, S - 34, S - 34);
            return cache[key] = c.Done();
        }

        /// Değirmen kanatları (ayrı sprite, UI'da döndürülür).
        public static Sprite MillBlades()
        {
            if (cache.TryGetValue("blades", out var s)) return s;
            var c = new Canvas();
            for (int k = 0; k < 4; k++)
            {
                float a = k * Mathf.PI / 2;
                for (float r = 10; r < 120; r += 1)
                {
                    float cx = S / 2f + Mathf.Cos(a) * r, cy = S / 2f + Mathf.Sin(a) * r;
                    float hw = r < 30 ? 4 : 14;
                    for (float q = -hw - 4; q <= hw + 4; q += 1)
                    {
                        float px = cx - Mathf.Sin(a) * q, py = cy + Mathf.Cos(a) * q;
                        int ix = (int)px, iy = (int)py;
                        if (ix < 0 || iy < 0 || ix >= S || iy >= S) continue;
                        bool edge = Mathf.Abs(q) > hw || r > 116;
                        c.px[iy * S + ix] = edge ? (Color32)Ink : (Color32)((int)(r / 14) % 2 == 0 ? H("#F3EDE0") : H("#D9C9A8"));
                    }
                }
            }
            c.Circle(S / 2f, S / 2f, 14, H("#8A5A33"), 4);
            var t = new Texture2D(S, S, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            t.SetPixels32(c.px);
            t.Apply(false, true);
            return cache["blades"] = Sprite.Create(t, new Rect(0, 0, S, S), new Vector2(.5f, .5f), 100);
        }
    }
}
