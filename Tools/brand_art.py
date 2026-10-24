"""Logo ve tanıtım görselleri: reklam oyunları + 2-4 kişilik parti vurgusu.

Kullanım (proje kökünden): python Tools/brand_art.py
    StoreArt/logo.png                    saydam logo (2000x1100)
    StoreArt/play_feature_1024x500.png   Google Play öne çıkan görsel (logolu)
    StoreArt/promo_kare_1080.png         Instagram gönderisi
    StoreArt/promo_hikaye_1080x1920.png  Instagram/TikTok hikâye
"""
import os
from PIL import Image, ImageDraw, ImageFont
import store_art as sa

ROOT = sa.ROOT
OUT = os.path.join(ROOT, "StoreArt")
RED, RED_DARK = (255, 90, 78), (150, 30, 30)
GREEN, GREEN_DARK = (62, 201, 106), (14, 74, 34)
WHITE = (255, 255, 255)


def font(n):
    return ImageFont.truetype(sa.FONT, int(n))


def tag(text, size, fill, dark, rot=0, pad=0.45):
    """Kalın kenarlı, gölgeli yuvarlak etiket (reklam bandı / rozet)."""
    size = int(size)
    f = font(size)
    tmp = ImageDraw.Draw(Image.new("RGBA", (1, 1)))
    l, t, r, b = tmp.textbbox((0, 0), text, font=f)
    w, h = int(r - l + size * pad * 2), int(size * 1.45)
    sw = max(4, size // 9)
    im = Image.new("RGBA", (w + sw * 2, h + sw * 2 + size // 6), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    d.rounded_rectangle([sw, sw + size // 6, w + sw, h + sw + size // 6], radius=h // 2, fill=dark)
    d.rounded_rectangle([sw, sw, w + sw, h + sw], radius=h // 2, fill=fill, outline=dark, width=sw)
    d.text((im.width / 2, sw + h / 2), text, font=f, fill=WHITE, anchor="mm", stroke_width=max(2, size // 18), stroke_fill=dark)
    return im.rotate(rot, Image.BICUBIC, expand=True) if rot else im


def logo(scale=1.0):
    S = scale
    W, H = int(2000 * S), int(1100 * S)
    im = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    sa.outlined_text(d, (W / 2, H * 0.40), "REKLAMDAKİ", font(250 * S), WHITE, sa.INK, int(14 * S), int(24 * S))
    sa.outlined_text(d, (W / 2, H * 0.70), "OYUN", font(380 * S), sa.SUN, sa.SUN_DARK, int(14 * S), int(26 * S))
    # sol üstte kırmızı "REKLAM" bandı, sağ altta yeşil "2-4 KİŞİ" rozeti
    ad = tag("REKLAM", 96 * S, RED, RED_DARK, rot=9)
    im.alpha_composite(ad, (int(W * 0.04), int(H * 0.02)))
    party = tag("2–4 KİŞİ", 100 * S, GREEN, GREEN_DARK, rot=-8)
    im.alpha_composite(party, (int(W * 0.66), int(H * 0.80)))
    hero = sa.sprite("Characters/character_beige_front", 260 * S, -10)
    sa.with_shadow(im, hero, W * 0.90, H * 0.55, blur=int(10 * S), offset=(0, int(12 * S)))
    bee = sa.sprite("Enemies/bee_a", 170 * S, 12)
    sa.with_shadow(im, bee, W * 0.08, H * 0.70, blur=int(8 * S), offset=(0, int(10 * S)))
    return im.crop(im.getbbox())


def bg(W, H, cx, cy):
    im = sa.gradient(W, H, sa.BLUE_TOP, sa.BLUE_BOT)
    im.alpha_composite(sa.sunburst(W, H, cx, cy, rays=16, alpha=22))
    im.alpha_composite(sa.glow(W, H, cx, cy, min(W, H) * 0.45, 100))
    return im


def fit(im, w):
    return im.resize((int(w), int(im.height * w / im.width)), Image.LANCZOS)


def game_row(base, names, cx, cy, size, gap):
    x0 = cx - (len(names) - 1) * gap / 2
    for i, n in enumerate(names):
        card = Image.new("RGBA", (int(size * 1.25), int(size * 1.25)), (0, 0, 0, 0))
        ImageDraw.Draw(card).rounded_rectangle([0, 0, card.width - 1, card.height - 1], radius=card.width // 4, fill=(255, 255, 255, 255), outline=sa.INK, width=max(4, int(size * 0.06)))
        sa.paste_center(card, sa.sprite(n, size * 0.85), card.width / 2, card.height / 2)
        sa.with_shadow(base, card, x0 + i * gap, cy, blur=int(size * 0.06), offset=(0, int(size * 0.08)))


GAMES = ["Tiles/lava", "Characters/character_yellow_climb_a", "Tiles/gem_blue", "Enemies/bee_a", "Tiles/bricks_brown"]
PLAYERS = ["Characters/character_beige_front", "Characters/character_green_front", "Characters/character_pink_front", "Characters/character_purple_front"]


def text(d, xy, s, size, fill=WHITE, stroke=sa.INK):
    sa.outlined_text(d, xy, s, font(size), fill, stroke, max(3, int(size / 14)), max(4, int(size / 9)))


def feature(L):
    W, H = 1024, 500
    im = bg(W, H, W * 0.32, H * 0.45)
    lg = fit(L, 600)
    im.alpha_composite(lg, (int(W * 0.32 - lg.width / 2), int(H * 0.06)))
    d = ImageDraw.Draw(im)
    text(d, (W * 0.32, H * 0.86), "5 REKLAM OYUNU · 150 BÖLÜM", 34)
    for i, p in enumerate(PLAYERS):
        sa.with_shadow(im, sa.sprite(p, 150, [-8, 6, -4, 8][i]), W * (0.70 + (i % 2) * 0.17), H * (0.30 + (i // 2) * 0.36), blur=7, offset=(0, 9))
    text(d, (W * 0.785, H * 0.49), "PARTİ!", 52, sa.SUN, sa.SUN_DARK)
    im.convert("RGB").save(os.path.join(OUT, "play_feature_1024x500.png"))


def square(L):
    W = H = 1080
    im = bg(W, H, W / 2, H * 0.3)
    lg = fit(L, 760)
    im.alpha_composite(lg, (int((W - lg.width) / 2), 40))
    d = ImageDraw.Draw(im)
    text(d, (W / 2, 545), "Reklamda gördüğün oyunlar", 60)
    text(d, (W / 2, 630), "GERÇEKTEN BURADA!", 76, sa.SUN, sa.SUN_DARK)
    game_row(im, GAMES, W / 2, 790, 120, 190)
    t = tag("ARKADAŞLARINLA 2–4 KİŞİ AYNI TELEFONDA", 38, (62, 201, 106), (14, 74, 34))
    sa.paste_center(im, t, W / 2, 975)
    im.convert("RGB").save(os.path.join(OUT, "promo_kare_1080.png"))


def story(L):
    W, H = 1080, 1920
    im = bg(W, H, W / 2, H * 0.2)
    lg = fit(L, 960)
    im.alpha_composite(lg, (int((W - lg.width) / 2), 140))
    d = ImageDraw.Draw(im)
    text(d, (W / 2, 760), "Hani reklamdaki o oyun", 66)
    text(d, (W / 2, 850), "hiç yoktu ya?", 66)
    text(d, (W / 2, 960), "ARTIK VAR.", 110, sa.SUN, sa.SUN_DARK)
    game_row(im, GAMES, W / 2, 1150, 130, 200)
    names = ["Pim Çek", "Ordu", "Renkli Su", "Arı", "Kasaba"]
    for i, n in enumerate(names):
        text(d, (W / 2 + (i - 2) * 200, 1265), n, 34)
    t = tag("PARTİ MODU", 70, (62, 201, 106), (14, 74, 34), rot=-4)
    sa.paste_center(im, t, W / 2, 1420)
    for i, p in enumerate(PLAYERS):
        sa.with_shadow(im, sa.sprite(p, 190, [-8, 6, -6, 8][i]), W / 2 + (i - 1.5) * 220, 1600, blur=8, offset=(0, 10))
    text(d, (W / 2, 1790), "2–4 kişi · tek telefon · reklamsız", 46)
    im.convert("RGB").save(os.path.join(OUT, "promo_hikaye_1080x1920.png"))


if __name__ == "__main__":
    L = logo()
    L.save(os.path.join(OUT, "logo.png"))
    feature(L)
    square(L)
    story(L)
    print("ok")
