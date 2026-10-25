using UnityEngine;
using UnityEngine.UI;

namespace RO
{
    /// Bulmaca oyunlarının (Pim Çek, Renkli Su, Arı Kalkanı) boss bölümlerinde HUD'un altındaki boss:
    /// resim, ad, kırmızı can çubuğu. Oyuncu ilerledikçe canı azalır ve sarsılır; bölüm kazanılınca patlar.
    public class BossBadge : MonoBehaviour
    {
        public static BossBadge Current;
        RectTransform fill, body;
        Image bodyImg, aura;
        BossView.Kind kind;
        float hp = 1, shown = 1, shake, t, defeat = -1;

        public static BossBadge Show(Hud hud, int level)
        {
            var kind = BossView.For(level);
            var root = UI.Img(hud.root, Art.RoundRect("bossbadge", 128, 96, 40, Art.Hex("#3A0F2E"), Art.Hex("#1F0A1F"), Art.Hex("#FF5A4E"), 5), new Color(1, 1, 1, .95f), "BossBadge");
            root.rectTransform.At(.5f, 1, .5f, 1, 0, -300, 820, 150);
            var b = root.gameObject.AddComponent<BossBadge>();
            b.kind = kind;
            Current = b;

            b.aura = UI.Img(root.transform, Art.Dot(), new Color(1, .3f, .25f, .45f), "aura");
            b.aura.rectTransform.At(0, .5f, .5f, .5f, 90, 6, 190, 190);
            b.bodyImg = UI.Img(root.transform, Art.Enemy(kind.rest), kind.tint, "boss");
            b.body = b.bodyImg.rectTransform;
            b.body.At(0, .5f, .5f, .5f, 90, 10, 150, 150);
            var crown = UI.Img(b.body, Art.Tile("star"), Art.Hex("#FFD23A"), "crown");
            crown.rectTransform.At(.5f, 1, .5f, .5f, 0, 6, 70, 70);

            var tag = UI.Img(root.transform, Art.RoundRect("bosstag", 64, 40, 20, UI.Red, Art.Hex("#C8302A"), Color.white, 3), Color.white, "tag");
            tag.rectTransform.At(0, 1, 0, .5f, 190, -6, 120, 44);
            var tt = UI.Txt(tag.transform, "BOSS", 28, Color.white);
            tt.rectTransform.Fill(0, 0, 1, 1, 0, 2, 0, 0);
            var name = UI.Stroke(UI.Txt(root.transform, kind.name, 42, Color.white, TextAnchor.UpperLeft), new Color(0, 0, 0, .5f), 3);
            name.rectTransform.Fill(0, 0, 1, 1, 330, 70, 30, 14);
            var bg = UI.Img(root.transform, Art.RoundRect("bossbarbg", 64, 32, 16, Art.Hex("#120612"), Art.Hex("#120612"), Color.clear, 0), Color.white, "bar");
            bg.rectTransform.Fill(0, 0, 1, 0, 190, 26, 34, -66);
            var fh = UI.Node(bg.transform, "fh").Fill(0, 0, 1, 1, 5, 5, 5, 5);
            b.fill = UI.Img(fh, Art.RoundRect("bossbarfill", 64, 32, 12, Art.Hex("#FF7A6E"), Art.Hex("#D9302A"), Color.clear, 0), Color.white, "f").rectTransform;
            b.fill.Fill(0, 0, 1, 1);
            root.gameObject.AddComponent<Pop>().delay = 0.6f;
            return b;
        }

        /// 1 = tam can, 0 = yenildi. Can azaldıkça boss sarsılır.
        public void SetHp(float v)
        {
            v = Mathf.Clamp01(v);
            if (v < hp - 0.001f) shake = Mathf.Max(shake, 0.4f);
            hp = v;
        }

        public void Defeat()
        {
            if (defeat >= 0) return;
            hp = 0;
            defeat = 0;
            Sfx.Play("bump", 0.9f, 0.6f);
            App.I.Shake(0.8f);
            Confetti.Burst(App.I.Canvas.transform, 120);
        }

        void Update()
        {
            t += Time.deltaTime;
            shown = Mathf.MoveTowards(shown, hp, Time.deltaTime * 1.5f);
            fill.Fill(0, 0, shown, 1);
            shake = Mathf.Max(0, shake - Time.deltaTime * 1.5f);
            bodyImg.sprite = Art.Enemy(Mathf.Sin(t * 5f) > 0 ? kind.a : kind.b);
            float sq = Mathf.Sin(t * 4f) * 0.04f;
            body.localScale = new Vector3(1 + sq, 1 - sq, 1);
            body.anchoredPosition = new Vector2(90 + Mathf.Sin(t * 70f) * 10 * shake, 10);
            bodyImg.color = Color.Lerp(kind.tint, new Color(1, .55f, .55f), shake);
            aura.rectTransform.localScale = Vector3.one * (1 + Mathf.Sin(t * 5f) * 0.08f);
            if (defeat >= 0)
            {
                defeat += Time.deltaTime;
                body.localScale = Vector3.one * (1 + defeat * 2f);
                bodyImg.color = new Color(1, 1, 1, Mathf.Clamp01(1 - defeat * 2.5f));
                aura.color = new Color(1, .9f, .4f, Mathf.Clamp01(.8f - defeat * 2));
            }
        }

        void OnDestroy() { if (Current == this) Current = null; }
    }
}
