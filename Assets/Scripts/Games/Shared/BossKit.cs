using UnityEngine;

namespace RO
{
    /// Koşu oyunlarının (Ordu Koşusu, Silahşör) bossu. Her dünyanın kendi boss ailesi var, bölüme göre sırayla gelir;
    /// her dünyanın 10. bölümü "dev" boss: daha iri, kırmızı öfke ışığı ve altın taç. Boss yürür, nefes alır,
    /// vurulunca beyaz parlar ve sarsılır.
    public class BossView
    {
        public struct Kind { public string name, rest, a, b; public Color tint; }

        static Kind K(string name, string rest, string a, string b, string tint = "#FFFFFF") =>
            new Kind { name = name, rest = rest, a = a, b = b, tint = Art.Hex(tint) };

        static readonly Kind[][] Worlds =
        {
            new[] { K("Balçık Kral", "slime_normal_rest", "slime_normal_walk_a", "slime_normal_walk_b"),
                    K("Koca Kurbağa", "frog_idle", "frog_idle", "frog_jump"),
                    K("Zırhlı Salyangoz", "snail_rest", "snail_walk_a", "snail_walk_b") },
            new[] { K("Kum Solucanı", "worm_ring_rest", "worm_ring_move_a", "worm_ring_move_b"),
                    K("Taş Balçık", "slime_block_rest", "slime_block_walk_a", "slime_block_walk_b"),
                    K("Ateş Balçığı", "slime_fire_rest", "slime_fire_walk_a", "slime_fire_walk_b") },
            new[] { K("Dikenli Dev", "slime_spike_rest", "slime_spike_walk_a", "slime_spike_walk_b", "#E6C8FF"),
                    K("Uğur Böceği Ana", "ladybug_rest", "ladybug_walk_a", "ladybug_walk_b"),
                    K("Mantar Midyesi", "barnacle_attack_rest", "barnacle_attack_a", "barnacle_attack_b", "#F3D9FF") },
        };

        public static Kind For(int level)
        {
            var w = Worlds[Mathf.Clamp(level / 10, 0, Worlds.Length - 1)];
            return w[(level % 10) % w.Length];
        }

        /// Her dünyanın 10. bölümü boss bölümüdür (bütün oyunlarda); koşu oyunlarında dev boss çıkar.
        public static bool IsGiant(int level) => level % 10 == 9;
        public const int RewardMul = 3;

        public readonly Transform root;
        public readonly SpriteRenderer body, aura;
        readonly Kind kind;
        readonly float baseScale;
        readonly Color auraCol;
        float flash, shake;
        public string Name => (IsGiant(level) ? "DEV " : "") + kind.name;
        readonly int level;

        /// parent altında, yerden y yükseklikte bir boss kurar. scale: normal boyut (devlerde 1.3 katı).
        public BossView(Transform parent, int level, float scale, float y)
        {
            this.level = level;
            kind = For(level);
            bool giant = IsGiant(level);
            baseScale = scale * (giant ? 1.3f : 1f);
            root = parent;

            auraCol = giant ? new Color(1f, .3f, .2f, .45f) : new Color(1f, .92f, .55f, .3f);
            aura = RoadKit.Sr(parent, "aura", Art.Dot(), -2);
            aura.color = auraCol;
            aura.transform.localPosition = new Vector3(0, y + 0.3f * baseScale / 6.5f, 0.2f);

            body = RoadKit.Sr(parent, "body", Art.Enemy(kind.rest));
            body.color = kind.tint;
            body.transform.localScale = Vector3.one * baseScale;
            body.transform.localPosition = new Vector3(0, y, 0);

            if (giant)
            {
                var crown = RoadKit.Sr(parent, "giantcrown", Art.Tile("star"), 2);
                crown.color = Art.Hex("#FFD23A");
                crown.transform.localScale = Vector3.one * 2.6f;
                crown.transform.localPosition = new Vector3(0, y + baseScale * 0.42f, -0.1f);
            }
        }

        public void Hit() { flash = 1; shake = Mathf.Max(shake, 0.15f); }

        SpriteRenderer barBg, barFill;
        float hp = 1, shownHp = 1, roar = -1;
        bool wasFighting;

        /// Can çubuğu: boss'un ayaklarının önünde, yere yakın (kameraya ve HUD'a çarpmaz).
        public void SetHp(float v) => hp = Mathf.Clamp01(v);

        void BuildBar()
        {
            var px = Art.Pixel();
            float w = baseScale * 0.9f, s = px.bounds.size.x;
            barBg = RoadKit.Sr(root, "hpbg", px, 3);
            barBg.color = new Color(0.08f, 0.02f, 0.06f, 0.9f);
            barBg.transform.localScale = new Vector3(w / s, 0.32f / s, 1);
            barBg.transform.localPosition = new Vector3(0, 0.35f, -1.6f);
            barFill = RoadKit.Sr(root, "hpfill", px, 4);
            barFill.color = Art.Hex("#FF4A3E");
        }

        /// Her kare çağrılır. fighting: dövüşte daha hızlı yürür ve daha çok nefes alır.
        public void Tick(float t, float dt, bool fighting)
        {
            if (barBg == null) BuildBar();
            // dövüş başlarken gürler: büyüyüp küçülür, ekran sarsılır
            if (fighting && !wasFighting) { roar = 0; App.I.Shake(0.9f); Sfx.Play("hurt", 0.9f, 0.5f); }
            wasFighting = fighting;
            shownHp = Mathf.MoveTowards(shownHp, hp, dt * 0.8f);
            float w = baseScale * 0.9f, s = barBg.sprite.bounds.size.x;
            barFill.transform.localScale = new Vector3(w * shownHp / s, 0.22f / s, 1);
            barFill.transform.localPosition = new Vector3(-w * (1 - shownHp) / 2, 0.35f, -1.65f);
            barBg.enabled = barFill.enabled = fighting || hp < 1;
            float speed = fighting ? 9f : 4f;
            body.sprite = Art.Enemy(Mathf.Sin(t * speed) > 0 ? kind.a : kind.b);
            float sq = Mathf.Sin(t * (fighting ? 14f : 3f)) * (fighting ? 0.05f : 0.03f);
            float punch = 0;
            if (roar >= 0) { roar += dt; punch = Mathf.Sin(Mathf.Clamp01(roar / 0.6f) * Mathf.PI) * 0.25f; if (roar > 0.6f) roar = -1; }
            body.transform.localScale = new Vector3(baseScale * (1 + sq + punch), baseScale * (1 - sq + punch), 1);
            flash = Mathf.Max(0, flash - dt * 6f);
            shake = Mathf.Max(0, shake - dt * 2f);
            body.color = Color.Lerp(kind.tint, Color.white * 2f, flash);
            var p = body.transform.localPosition;
            body.transform.localPosition = new Vector3(Mathf.Sin(t * 70f) * shake, p.y, p.z);
            // ışık boss'un yaklaşık 1.4 katı çapında; Dot sprite'ının kendi boyuna göre ölçeklenir
            float pulse = 1 + Mathf.Sin(t * (IsGiant(level) ? 6f : 2.5f)) * 0.08f;
            float d = aura.sprite.bounds.size.x;
            aura.transform.localScale = Vector3.one * (body.sprite.bounds.size.x * baseScale * 1.4f / d) * pulse;
            aura.color = new Color(auraCol.r, auraCol.g, auraCol.b, auraCol.a * (0.7f + flash * 0.6f));
        }
    }
}
