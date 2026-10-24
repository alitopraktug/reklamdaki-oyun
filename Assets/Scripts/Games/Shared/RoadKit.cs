using UnityEngine;

namespace RO
{
    /// Koşu oyunlarının (Ordu Koşusu, Silahşör) ortak 3D yol sahnesi ve küçük yapı taşları.
    /// Dünya: x yol genişliği, z ileri, y yukarı.
    public static class RoadKit
    {
        public const float RoadHalf = 3f;

        public static SpriteRenderer Sr(Transform parent, string name, Sprite s, int order = 0)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s;
            sr.sortingOrder = order;
            return sr;
        }

        public static TextMesh Text(Transform parent, string s, float height, Color c, int order)
        {
            var go = new GameObject("text");
            go.transform.SetParent(parent, false);
            var tm = go.AddComponent<TextMesh>();
            tm.font = UI.Display;
            tm.fontSize = 96;
            tm.characterSize = height / 9.6f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = c;
            tm.text = s;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = UI.Display.material;
            mr.sortingOrder = order;
            return tm;
        }

        /// Yazının arkasına koyu bir gölge kopyası ekler (TextMesh'te dış çizgi yok).
        public static TextMesh ShadowText(Transform parent, string s, float height, Color c, Vector3 pos, int order)
        {
            var sh = Text(parent, s, height, new Color(0.04f, 0.08f, 0.25f, 0.6f), order);
            sh.transform.localPosition = pos + new Vector3(height * 0.05f, -height * 0.05f, 0.02f);
            var tm = Text(parent, s, height, c, order + 1);
            tm.transform.localPosition = pos;
            return tm;
        }

        /// Sayı rozeti (yuvarlak hap). Boyu h birim.
        public static SpriteRenderer Pill(Transform parent, Vector3 pos, Color col, float h, out TextMesh label)
        {
            var p = Sr(parent, "pill", Art.RoundRect("pill3d", 128, 96, 48, Color.white, Art.Hex("#E6E9F5"), Color.white, 0, 100), 20);
            p.drawMode = SpriteDrawMode.Sliced;
            p.color = col;
            p.transform.localPosition = pos;
            p.transform.localScale = Vector3.one * h;
            p.size = new Vector2(2f, 0.96f);
            label = Text(parent, "0", h * 0.62f, Color.white, 21);
            label.transform.localPosition = pos + new Vector3(0, 0, -0.05f);
            return p;
        }

        public static void FitPill(SpriteRenderer pill, TextMesh label)
            => pill.size = new Vector2(Mathf.Max(2f, 1.2f + label.text.Length * 0.55f), 0.96f);

        /// Çimen, yol, kenar süsleri ve uzaktaki tepeler. Tepelerin transform'unu döndürür (kamerayla ilerler).
        public static Transform BuildEnvironment(Transform root, float length, int seed)
        {
            float len = length + 140;
            var ground = Sr(root, "ground", Art.Bg("background_solid_grass"), -40);
            ground.drawMode = SpriteDrawMode.Tiled;
            ground.transform.rotation = Quaternion.Euler(90, 0, 0);
            ground.transform.localScale = Vector3.one * 3f;
            ground.size = new Vector2(120, len) / 3f;
            ground.transform.position = new Vector3(0, -0.02f, len / 2 - 20);
            ground.color = Art.Hex("#B8F0A8");

            var road = Sr(root, "road", RoadTile(), -39);
            road.drawMode = SpriteDrawMode.Tiled;
            road.transform.rotation = Quaternion.Euler(90, 0, 0);
            road.size = new Vector2(RoadHalf * 2 + 0.6f, len);
            road.transform.position = new Vector3(0, 0, len / 2 - 20);

            var hills = Sr(root, "hills", Art.Bg("background_color_hills"), -45);
            hills.transform.localScale = Vector3.one * (360f / hills.sprite.bounds.size.x);

            var rnd = new System.Random(seed);
            string[] deco = { "bush", "bush", "grass", "mushroom_red", "mushroom_brown", "fence", "bush", "grass_purple" };
            for (float z = -6; z < len - 20; z += 2.0f)
            for (int side = -1; side <= 1; side += 2)
            {
                if (rnd.NextDouble() < 0.2) continue;
                var name = deco[rnd.Next(deco.Length)];
                var d = Sr(root, "deco", Art.Tile(name), 0);
                float s = name == "fence" ? 1.6f : 1.3f + (float)rnd.NextDouble() * 1.3f;
                d.transform.localScale = Vector3.one * s;
                d.transform.position = new Vector3(side * (RoadHalf + 1.1f + (float)rnd.NextDouble() * 6f), s * 0.42f, z + (float)rnd.NextDouble() * 1.5f);
            }
            return hills.transform;
        }

        public static void PlaceHills(Transform hills, float z) => hills.position = new Vector3(0, 26f, z + 200f);

        static Sprite road;

        static Sprite RoadTile()
        {
            if (road != null) return road;
            const int W = 211, H = 128; // 6.6 × 4 birim, birim başına 32 piksel
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Repeat };
            var px = new Color32[W * H];
            Color32 asphaltA = Art.Hex("#5F6886"), asphaltB = Art.Hex("#58617E"), white = Art.Hex("#F4F6FF"), red = Art.Hex("#E8453C");
            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                Color32 c = ((x / 6 + y / 6) % 7 == 0) ? asphaltB : asphaltA;
                if (x < 10 || x >= W - 10) c = (y / 32) % 2 == 0 ? red : white;
                else if (x < 14 || x >= W - 14) c = white;
                else if (Mathf.Abs(x - W / 2) <= 2 && y < 64) c = new Color32(255, 255, 255, 200);
                px[y * W + x] = c;
            }
            tex.SetPixels32(px);
            tex.Apply();
            road = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(.5f, .5f), 32, 0, SpriteMeshType.FullRect);
            return road;
        }

        /// Takip kamerası: oyuncunun arkasında, yukarıda; ufuk HUD'un altında görünür.
        public static void Follow(float x, float z, float back, float height = 7f, float pitch = 21f)
        {
            App.I.CamPos = new Vector3(x, height, z - back);
            App.I.CamRot = Quaternion.Euler(pitch, 0, 0);
        }
    }
}
