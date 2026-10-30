using System.Collections.Generic;
using UnityEngine;

namespace RO
{
    /// Kenney sprite'larını yükler ve paketlerde olmayan şekilleri (pim, balon, parçacık) kodla üretir.
    public static class Art
    {
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        public static Sprite Load(string path)
        {
            if (cache.TryGetValue(path, out var s)) return s;
            s = Resources.Load<Sprite>("Art/" + path);
            if (s == null) Debug.LogWarning("Sprite bulunamadı: " + path);
            cache[path] = s;
            return s;
        }

        public static Sprite Tile(string n) => Load("Tiles/" + n);
        public static Sprite Char(string n) => Load("Characters/" + n);
        public static Sprite Enemy(string n) => Load("Enemies/" + n);
        public static Sprite Bg(string n) => Load("Backgrounds/" + n);
        public static Sprite Ui(string color, string n) => Load("UI/" + color + "/" + n);

        // ---------- üretilen şekiller ----------

        static Sprite Cached(string key, System.Func<Sprite> make)
        {
            if (cache.TryGetValue(key, out var s)) return s;
            s = make();
            cache[key] = s;
            return s;
        }

        static Texture2D NewTex(int w, int h)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Bilinear;
            return t;
        }

        static readonly System.Collections.Generic.Dictionary<string, Color> hexCache = new System.Collections.Generic.Dictionary<string, Color>();
        public static Color Hex(string hex)
        {
            if (hexCache.TryGetValue(hex, out var c)) return c;
            ColorUtility.TryParseHtmlString(hex, out c);
            hexCache[hex] = c;
            return c;
        }

        /// Kenarlıklı, dikey degradeli yuvarlak dikdörtgen (9 dilimli).
        public static Sprite RoundRect(string key, int w, int h, int r, Color top, Color bottom, Color border, int bw, float ppu = 100)
        {
            return Cached("rr_" + key, () =>
            {
                var tex = NewTex(w, h);
                var px = new Color32[w * h];
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float cx = x + .5f, cy = y + .5f;
                    float dx = Mathf.Max(Mathf.Abs(cx - w / 2f) - (w / 2f - r), 0);
                    float dy = Mathf.Max(Mathf.Abs(cy - h / 2f) - (h / 2f - r), 0);
                    float d = Mathf.Sqrt(dx * dx + dy * dy) - r;
                    float a = Mathf.Clamp01(0.5f - d);
                    if (a <= 0) continue;
                    Color fill = Color.Lerp(bottom, top, cy / h);
                    float bt = bw > 0 ? Mathf.Clamp01(d + bw + 0.5f) : 0;
                    Color c = Color.Lerp(fill, border, bt);
                    c.a *= a;
                    px[y * w + x] = c;
                }
                tex.SetPixels32(px);
                tex.Apply();
                int b = r + bw;
                return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(.5f, .5f), ppu, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
            });
        }

        /// Metal pim gövdesi.
        public static Sprite PinBar() => Cached("pinbar", () =>
        {
            int w = 256, h = 64, r = 32, bw = 5;
            var tex = NewTex(w, h);
            var px = new Color32[w * h];
            Color border = Hex("#2C3452");
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float cx = x + .5f, cy = y + .5f;
                float dx = Mathf.Max(Mathf.Abs(cx - w / 2f) - (w / 2f - r), 0);
                float dy = Mathf.Max(Mathf.Abs(cy - h / 2f) - (h / 2f - r), 0);
                float d = Mathf.Sqrt(dx * dx + dy * dy) - r;
                float a = Mathf.Clamp01(0.5f - d);
                if (a <= 0) continue;
                float v = cy / h; // 0 alt, 1 üst
                Color fill = v > 0.62f ? Color.Lerp(Hex("#DDE3F0"), Color.white, (v - 0.62f) / 0.38f)
                                       : Color.Lerp(Hex("#7E88A3"), Hex("#DDE3F0"), v / 0.62f);
                if (v > 0.66f && v < 0.78f) fill = Color.Lerp(fill, Color.white, 0.6f);
                Color c = Color.Lerp(fill, border, Mathf.Clamp01(d + bw + 0.5f));
                c.a *= a;
                px[y * w + x] = c;
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(.5f, .5f), 64, 0, SpriteMeshType.FullRect, new Vector4(36, 0, 36, 0));
        });

        /// Pimin çekme halkası.
        public static Sprite PinRing() => Cached("pinring", () =>
        {
            int s = 128;
            var tex = NewTex(s, s);
            var px = new Color32[s * s];
            float R = s / 2f - 2, hole = R * 0.42f, bw = 6;
            Color border = Hex("#2C3452"), holeC = Hex("#16285E");
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float dx = x + .5f - s / 2f, dy = y + .5f - s / 2f, r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(R + .5f - r);
                if (a <= 0) continue;
                Color c;
                if (r > R - bw) c = border;
                else if (r < hole - bw * .5f) c = holeC;
                else if (r < hole + bw * .5f) c = border;
                else
                {
                    float hl = Mathf.Sqrt((dx + R * .35f) * (dx + R * .35f) + (dy - R * .35f) * (dy - R * .35f)) / (R * 1.4f);
                    c = Color.Lerp(Color.white, Hex("#8790AB"), Mathf.Clamp01(hl));
                }
                c.a *= a;
                px[y * s + x] = c;
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(.5f, .5f), 128, 0, SpriteMeshType.FullRect);
        });

        /// Yumuşak kenarlı daire (parçacıklar için).
        public static Sprite Dot() => Cached("dot", () =>
        {
            int s = 64;
            var tex = NewTex(s, s);
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float dx = x + .5f - s / 2f, dy = y + .5f - s / 2f, r = Mathf.Sqrt(dx * dx + dy * dy) / (s / 2f);
                float a = Mathf.Clamp01((1 - r) * 3f);
                px[y * s + x] = new Color(1, 1, 1, a);
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(.5f, .5f), 64);
        });

        /// Ayarlar düğmesi için beyaz dişli çark.
        public static Sprite Gear() => Cached("gear", () =>
        {
            int s = 128;
            var tex = NewTex(s, s);
            var px = new Color32[s * s];
            float R = s / 2f;
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float dx = x + .5f - R, dy = y + .5f - R, r = Mathf.Sqrt(dx * dx + dy * dy);
                float tooth = Mathf.Clamp(Mathf.Cos(Mathf.Atan2(dy, dx) * 8) * 2.5f, -1, 1) * .5f + .5f;
                float outer = R * (0.70f + 0.24f * tooth) - 2;
                float a = Mathf.Clamp01(outer - r + .5f) * Mathf.Clamp01(r - R * 0.28f + .5f);
                px[y * s + x] = new Color(1, 1, 1, a);
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(.5f, .5f), 128);
        });

        /// Hoparlör simgesi; kapalıyken üstünde çapraz çizgi.
        public static Sprite Speaker(bool on) => Cached("speaker" + on, () =>
        {
            int s = 128;
            var tex = NewTex(s, s);
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float a = 0;
                // gövde ve koni
                if (x >= 18 && x < 44 && y >= 46 && y < 82) a = 1;
                float cone = Mathf.Lerp(18, 46, (x - 44) / 30f);
                if (x >= 44 && x < 74 && Mathf.Abs(y - 64) <= cone) a = 1;
                if (on)
                {
                    // ses dalgaları
                    float dx = x - 70, dy = y - 64, r = Mathf.Sqrt(dx * dx + dy * dy);
                    bool right = dx > 0 && Mathf.Abs(dy) < dx * 1.3f;
                    if (right && (Mathf.Abs(r - 26) < 5 || Mathf.Abs(r - 44) < 5)) a = 1;
                }
                else
                {
                    float d1 = Mathf.Abs((x - 82) - (y - 44)) / 1.414f, d2 = Mathf.Abs((x - 82) + (y - 84)) / 1.414f;
                    bool inBox = x > 80 && x < 120 && y > 42 && y < 86;
                    if (inBox && (d1 < 5 || d2 < 5)) a = 1;
                }
                px[y * s + x] = new Color(1, 1, 1, a);
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(.5f, .5f), 128);
        });

        /// İçi boş halka (eğitim işareti için).
        public static Sprite RingOutline() => Cached("ringout", () =>
        {
            int s = 128;
            var tex = NewTex(s, s);
            var px = new Color32[s * s];
            float R = s / 2f - 2, bw = 9;
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float dx = x + .5f - s / 2f, dy = y + .5f - s / 2f, r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(R + .5f - r) * Mathf.Clamp01(r - (R - bw) + .5f);
                px[y * s + x] = new Color(1, 1, 1, a);
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(.5f, .5f), 128);
        });

        /// Gölgeli, düzensiz taş.
        public static Sprite Rock() => Cached("rock", () =>
        {
            int s = 64;
            var tex = NewTex(s, s);
            var px = new Color32[s * s];
            Color border = Hex("#3B3E50");
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float dx = x + .5f - s / 2f, dy = y + .5f - s / 2f, r = Mathf.Sqrt(dx * dx + dy * dy);
                float ang = Mathf.Atan2(dy, dx);
                float R = (s / 2f - 2) * (0.86f + 0.08f * Mathf.Sin(ang * 3 + 1) + 0.05f * Mathf.Sin(ang * 5 + 2));
                float a = Mathf.Clamp01(R + .5f - r);
                if (a <= 0) continue;
                float light = Mathf.Clamp01(0.55f + (-dx + dy) / (s * 1.1f));
                Color c = Color.Lerp(Hex("#5E6276"), Hex("#D3D6E2"), light);
                if (r > R - 4) c = border;
                c.a *= a;
                px[y * s + x] = c;
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(.5f, .5f), 64);
        });

        /// Konuşma balonunun aşağı bakan kuyruğu.
        public static Sprite Tail() => Cached("tail", () =>
        {
            int s = 64;
            var tex = NewTex(s, s);
            var px = new Color32[s * s];
            Color border = Hex("#1F2340");
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float u = (x + .5f) / s, v = (y + .5f) / s; // v=1 üst
                float half = v * 0.5f;                       // üstte geniş, altta sivri
                float d = Mathf.Abs(u - 0.5f) - half;
                float a = Mathf.Clamp01(-d * s + .5f);
                if (a <= 0) continue;
                Color c = (-d * s < 5 || v < 0.1f) ? border : Color.white;
                if (v > 0.9f) c = Color.white;
                c.a *= a;
                px[y * s + x] = c;
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(.5f, 1f), 64);
        });

        /// Yandan görünen silah (namlu sağa bakar). 0 tabanca, 1 tüfek, 2 pompalı, 3 makineli.
        public static Sprite Gun(int kind) => Cached("gun" + kind, () =>
        {
            int w = 160, h = 64;
            var tex = NewTex(w, h);
            var px = new Color32[w * h];
            var parts = new List<(RectInt r, Color c)>();
            Color metal = Hex("#2E3350"), steel = Hex("#4B5378"), wood = Hex("#9A5B2E"), gold = Hex("#FFC83A");
            switch (kind)
            {
                case 0:
                    parts.Add((new RectInt(52, 30, 62, 16), metal));
                    parts.Add((new RectInt(112, 34, 22, 9), steel));
                    parts.Add((new RectInt(56, 6, 16, 28), wood));
                    break;
                case 1:
                    parts.Add((new RectInt(4, 26, 34, 14), wood));
                    parts.Add((new RectInt(34, 26, 60, 18), metal));
                    parts.Add((new RectInt(92, 32, 64, 7), steel));
                    parts.Add((new RectInt(62, 8, 12, 20), metal));
                    parts.Add((new RectInt(50, 44, 26, 6), steel));
                    break;
                case 2:
                    parts.Add((new RectInt(4, 22, 40, 18), wood));
                    parts.Add((new RectInt(40, 26, 36, 18), metal));
                    parts.Add((new RectInt(74, 36, 82, 8), steel));
                    parts.Add((new RectInt(74, 26, 82, 8), steel));
                    parts.Add((new RectInt(88, 20, 30, 8), wood));
                    break;
                default:
                    parts.Add((new RectInt(10, 18, 62, 30), metal));
                    for (int k = 0; k < 3; k++) parts.Add((new RectInt(70, 22 + k * 8, 86, 6), steel));
                    parts.Add((new RectInt(140, 18, 10, 30), metal));
                    parts.Add((new RectInt(26, 48, 30, 8), gold));
                    parts.Add((new RectInt(30, 6, 14, 14), metal));
                    break;
            }
            Color border = Hex("#10142A");
            foreach (var (r, c) in parts)
                for (int y = r.yMin - 3; y < r.yMax + 3; y++)
                for (int x = r.xMin - 3; x < r.xMax + 3; x++)
                {
                    if (x < 0 || y < 0 || x >= w || y >= h) continue;
                    if (px[y * w + x].a == 0) px[y * w + x] = border;
                }
            foreach (var (r, c) in parts)
                for (int y = r.yMin; y < r.yMax; y++)
                for (int x = r.xMin; x < r.xMax; x++)
                {
                    if (x < 0 || y < 0 || x >= w || y >= h) continue;
                    float v = (y - r.yMin) / (float)Mathf.Max(1, r.height - 1);
                    var col = Color.Lerp(c * 0.8f, Color.Lerp(c, Color.white, 0.35f), v);
                    col.a = 1;
                    px[y * w + x] = col;
                }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.4f, 0.5f), 128);
        });

        // ---------- Renkli Su tüpü (genişlik 1 birim, yükseklik 3.6 birim, pivot ağız ortası) ----------

        const int TW = 128, TH = 461;

        static float TubeDist(float x, float y, float inset)
        {
            // tüpün iç şekline işaretli uzaklık (negatif içeride). Yuvarlak dip, açık ağız.
            float hw = TW / 2f - 6 - inset, cx = TW / 2f, cyBottom = hw + 6 + inset;
            float dx = Mathf.Abs(x - cx) - hw;
            if (y < cyBottom)
            {
                float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cyBottom) * (y - cyBottom)) - hw;
                return d;
            }
            return dx;
        }

        public static Sprite TubeGlass() => Cached("tubeglass", () =>
        {
            var tex = NewTex(TW, TH);
            var px = new Color32[TW * TH];
            for (int y = 0; y < TH; y++)
            for (int x = 0; x < TW; x++)
            {
                float d = TubeDist(x + .5f, y + .5f, 0);
                if (d > 0.5f) continue;
                Color c;
                if (d > -9) c = new Color(1, 1, 1, Mathf.Clamp01(0.5f - d) * 0.95f);       // cam kenarı
                else c = new Color(1, 1, 1, 0.07f);                                          // içi
                float hx = (x - 30f) / 10f;
                if (hx > 0 && hx < 1 && y > TH * 0.18f && y < TH * 0.86f) c = new Color(1, 1, 1, Mathf.Max(c.a, 0.32f * Mathf.Sin(hx * Mathf.PI)));
                px[y * TW + x] = c;
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, TW, TH), new Vector2(.5f, 1f), TW, 0, SpriteMeshType.FullRect);
        });

        public static Sprite TubeMask() => Cached("tubemask", () =>
        {
            var tex = NewTex(TW, TH);
            var px = new Color32[TW * TH];
            for (int y = 0; y < TH; y++)
            for (int x = 0; x < TW; x++)
                if (TubeDist(x + .5f, y + .5f, 7) < 0) px[y * TW + x] = Color.white;
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, TW, TH), new Vector2(.5f, 1f), TW, 0, SpriteMeshType.FullRect);
        });

        /// Sıvı katmanı: soldan sağa açıktan koyuya; renk ile çarpılarak boyanır. 1×1 birim.
        public static Sprite LiquidSeg() => Cached("liquid", () =>
        {
            int s = 64;
            var tex = NewTex(s, s);
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float u = x / (s - 1f);
                float v = u < 0.3f ? Mathf.Lerp(1.25f, 1f, u / 0.3f) : Mathf.Lerp(1f, 0.72f, (u - 0.3f) / 0.7f);
                float k = Mathf.Clamp01(v / 1.25f);
                px[y * s + x] = new Color(k, k, k, 1);
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(.5f, .5f), s, 0, SpriteMeshType.FullRect);
        });

        public static Sprite Pixel() => Cached("pixel", () =>
        {
            var tex = NewTex(4, 4);
            var px = new Color32[16];
            for (int i = 0; i < 16; i++) px[i] = Color.white;
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(.5f, .5f), 4, 0, SpriteMeshType.FullRect);
        });

        /// Bal peteği kovanı: üst üste dizilmiş, kenarlıklı sarı halkalar ve koyu giriş deliği.
        public static Sprite Hive() => Cached("hive", () =>
        {
            int w = 128, h = 140;
            var tex = NewTex(w, h);
            var px = new Color32[w * h];
            // (yarı genişlik, merkez y) — üstten alta
            var rows = new (float hw, float cy)[] { (30, 118), (46, 96), (54, 72), (48, 48), (32, 26) };
            Color border = Hex("#7A4A00");
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Color c = new Color(0, 0, 0, 0);
                foreach (var (hw, cy) in rows)
                {
                    float dx = (x + .5f - w / 2f) / hw, dy = (y + .5f - cy) / 15f;
                    float d = dx * dx + dy * dy;
                    if (d > 1.06f) continue;
                    float shade = Mathf.Clamp01(0.55f + (-(x - w / 2f) / (hw * 2.2f)) + (y - cy) / 40f);
                    Color fill = Color.Lerp(Hex("#D88A0F"), Hex("#FFD55C"), shade);
                    c = d > 0.8f ? border : fill;
                }
                float hx = (x + .5f - w / 2f) / 12f, hy = (y + .5f - 60) / 10f;
                if (hx * hx + hy * hy < 1) c = Hex("#3A2408");
                px[y * w + x] = c;
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(.5f, .5f), 128);
        });

        /// Dikey degrade (arka planlar için).
        public static Sprite Gradient(string key, Color top, Color bottom) => Cached("grad_" + key, () =>
        {
            int h = 256;
            var tex = NewTex(4, h);
            var px = new Color32[4 * h];
            for (int y = 0; y < h; y++)
            {
                Color c = Color.Lerp(bottom, top, y / (h - 1f));
                for (int x = 0; x < 4; x++) px[y * 4 + x] = c;
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, 4, h), new Vector2(.5f, .5f), 4);
        });
    }
}
