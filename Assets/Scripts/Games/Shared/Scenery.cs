using UnityEngine;

namespace RO
{
    /// Bulmaca oyunlarının (Pim Çek, Renkli Su) tam ekran arka planı: o dünyanın Kenney manzarası
    /// ekran yüksekliğine ölçeklenip yatayda döşenir; üstüne hafif bir renk perdesi gelir ki oyun öne çıksın.
    public static class Scenery
    {
        public static void Backdrop(Transform parent, Theme th, Color veil)
        {
            var cam = App.I.Cam;
            float h = cam.orthographicSize * 2, w = h * cam.aspect;
            var sr = RoadKit.Sr(parent, "backdrop", Art.Bg(th.backdrop), -200);
            var size = sr.sprite.bounds.size;
            float k = h / size.y;
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.size = new Vector2(w / k + size.x, size.y);
            sr.transform.localScale = Vector3.one * k;
            sr.transform.position = new Vector3(cam.transform.position.x, cam.transform.position.y, 5);

            var px = Art.Pixel();
            var v = RoadKit.Sr(parent, "veil", px, -190);
            v.color = veil;
            var ps = px.bounds.size;
            v.transform.localScale = new Vector3(w / ps.x * 1.1f, h / ps.y * 1.1f, 1);
            v.transform.position = new Vector3(cam.transform.position.x, cam.transform.position.y, 4);
        }
    }
}
