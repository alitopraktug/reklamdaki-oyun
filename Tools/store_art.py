"""Uygulama ikonu ve mağaza görsellerini üretir (Kenney CC0 + Nunito OFL).

Kullanım (proje kökünden):
    python Tools/store_art.py

Üretilenler:
    Assets/Icon/icon.png                 1024x1024, iOS ve varsayılan ikon (saydamlıksız)
    Assets/Icon/icon_android_bg.png      Android uyarlanabilir ikon arka planı (432x432)
    Assets/Icon/icon_android_fg.png      Android uyarlanabilir ikon ön planı (432x432)
    StoreArt/play_icon_512.png           Google Play mağaza ikonu
    StoreArt/play_feature_1024x500.png   Google Play öne çıkan görsel
    StoreArt/ios/*.png                   App Store ekran görüntüleri (1320x2868, 6.9")
    StoreArt/android/*.png               Google Play ekran görüntüleri (1080x1920)

Ekran görüntüleri için: Unity'de Game penceresini 1320x2868 yap, oyunu oynat,
istediğin anlarda F12'ye bas (StoreArt/raw/ içine kaydedilir). Sonra bu betiği çalıştır.
Başlıklar StoreArt/captions.txt dosyasından sırayla alınır (her satır bir görsel).
"""
import glob
import math
import os
import random

from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ART = os.path.join(ROOT, "Assets", "Resources", "Art")
FONT = os.path.join(ROOT, "Assets", "Resources", "Fonts", "Nunito-Black.ttf")

BLUE_TOP = (74, 139, 255)
BLUE_BOT = (22, 36, 122)
INK = (11, 29, 99)
SUN = (255, 200, 58)
SUN_DARK = (122, 74, 0)


def sprite(name, size, rot=0):
    im = Image.open(os.path.join(ART, name + ".png")).convert("RGBA")
    w, h = im.size
    s = size / max(w, h)
    im = im.resize((max(1, round(w * s)), max(1, round(h * s))), Image.LANCZOS)
    if rot:
        im = im.rotate(rot, Image.BICUBIC, expand=True)
    return im


def paste_center(base, im, cx, cy):
    base.alpha_composite(im, (round(cx - im.width / 2), round(cy - im.height / 2)))


def gradient(w, h, top, bot):
    im = Image.new("RGBA", (w, h))
    d = ImageDraw.Draw(im)
    for y in range(h):
        t = y / max(1, h - 1)
        d.line([(0, y), (w, y)], fill=tuple(round(top[i] + (bot[i] - top[i]) * t) for i in range(3)) + (255,))
    return im


def sunburst(w, h, cx, cy, rays=16, alpha=34):
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    r = math.hypot(w, h)
    for i in range(rays):
        a0 = (i * 2) * math.pi / (rays * 2)
        a1 = (i * 2 + 1) * math.pi / (rays * 2)
        a0 *= 2
        a1 *= 2
        d.polygon([(cx, cy), (cx + r * math.cos(a0), cy + r * math.sin(a0)), (cx + r * math.cos(a1), cy + r * math.sin(a1))], fill=(255, 255, 255, alpha))
    return im


def glow(w, h, cx, cy, radius, alpha=110):
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    d.ellipse([cx - radius, cy - radius, cx + radius, cy + radius], fill=(255, 255, 255, alpha))
    return im.filter(ImageFilter.GaussianBlur(radius * 0.45))


def shadow_of(im, blur=10, alpha=110, offset=(0, 14)):
    a = im.split()[3].point(lambda v: v * alpha // 255)
    sh = Image.new("RGBA", im.size, INK + (0,))
    sh.putalpha(a)
    pad = blur * 3
    big = Image.new("RGBA", (im.width + pad * 2, im.height + pad * 2), (0, 0, 0, 0))
    big.alpha_composite(sh, (pad, pad))
    return big.filter(ImageFilter.GaussianBlur(blur)), (offset[0] - pad, offset[1] - pad)


def with_shadow(base, im, cx, cy, blur=10, offset=(0, 14)):
    sh, (ox, oy) = shadow_of(im, blur, offset=offset)
    base.alpha_composite(sh, (round(cx - im.width / 2 + ox), round(cy - im.height / 2 + oy)))
    paste_center(base, im, cx, cy)


def pin(length, thick):
    """Pim Çek oyunundaki metal pim: halka + gövde."""
    ring = thick * 2.4
    w, h = int(length + ring + 8), int(ring + 8)
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    cy = h / 2
    d.rounded_rectangle([ring * 0.8, cy - thick / 2, w - 4, cy + thick / 2], radius=thick / 2, fill=(198, 208, 226, 255), outline=INK + (255,), width=max(3, int(thick * 0.14)))
    d.rounded_rectangle([ring * 0.8 + thick * 0.2, cy - thick / 2 + thick * 0.18, w - 4 - thick * 0.2, cy - thick * 0.05], radius=thick / 4, fill=(240, 244, 252, 255))
    d.ellipse([4, cy - ring / 2, 4 + ring, cy + ring / 2], fill=SUN + (255,), outline=INK + (255,), width=max(3, int(thick * 0.16)))
    hole = ring * 0.42
    d.ellipse([4 + ring / 2 - hole / 2, cy - hole / 2, 4 + ring / 2 + hole / 2, cy + hole / 2], fill=(0, 0, 0, 0), outline=INK + (255,), width=max(3, int(thick * 0.14)))
    return im


def lava_strip(w, tile):
    im = Image.new("RGBA", (w, tile * 2), (0, 0, 0, 0))
    top = sprite("Tiles/lava_top", tile)
    body = sprite("Tiles/lava", tile)
    for x in range(-tile // 2, w, tile):
        im.alpha_composite(top, (x, 0))
        im.alpha_composite(body, (x, tile))
    return im


def icon_layers(S):
    """İkonu iki katman olarak çizer: arka plan ve ön plan (Android uyarlanabilir ikon için ayrık)."""
    bg = gradient(S, S, BLUE_TOP, BLUE_BOT)
    bg.alpha_composite(sunburst(S, S, S / 2, S * 0.46, rays=14, alpha=26))
    bg.alpha_composite(glow(S, S, S / 2, S * 0.44, S * 0.34, 120))
    lava = lava_strip(S, int(S * 0.16))
    bg.alpha_composite(lava, (0, int(S * 0.80)))

    fg = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    hero = sprite("Characters/character_beige_front", S * 0.50)
    p = pin(S * 0.62, S * 0.075)
    with_shadow(fg, p, S * 0.50, S * 0.72, blur=int(S * 0.012), offset=(0, int(S * 0.012)))
    with_shadow(fg, hero, S * 0.52, S * 0.47, blur=int(S * 0.014), offset=(0, int(S * 0.018)))
    for name, x, y, size, rot in [("Tiles/coin_gold", 0.22, 0.27, 0.17, 12), ("Tiles/coin_gold", 0.80, 0.30, 0.15, -14), ("Tiles/gem_blue", 0.80, 0.55, 0.12, 10), ("Enemies/bee_a", 0.20, 0.53, 0.15, -10)]:
        with_shadow(fg, sprite(name, S * size, rot), S * x, S * y, blur=int(S * 0.008), offset=(0, int(S * 0.01)))
    return bg, fg


def make_icon():
    os.makedirs(os.path.join(ROOT, "Assets", "Icon"), exist_ok=True)
    bg, fg = icon_layers(1024)
    full = bg.copy()
    full.alpha_composite(fg)
    full.convert("RGB").save(os.path.join(ROOT, "Assets", "Icon", "icon.png"))

    # Android: ön plan güvenli bölgeye (orta %66) sığsın diye küçültülüp ortalanır
    abg, afg = icon_layers(432)
    small = afg.resize((int(432 * 0.72), int(432 * 0.72)), Image.LANCZOS)
    fg_safe = Image.new("RGBA", (432, 432), (0, 0, 0, 0))
    paste_center(fg_safe, small, 216, 216)
    abg.convert("RGB").save(os.path.join(ROOT, "Assets", "Icon", "icon_android_bg.png"))
    fg_safe.save(os.path.join(ROOT, "Assets", "Icon", "icon_android_fg.png"))

    os.makedirs(os.path.join(ROOT, "StoreArt"), exist_ok=True)
    full.convert("RGB").resize((512, 512), Image.LANCZOS).save(os.path.join(ROOT, "StoreArt", "play_icon_512.png"))
    return full


def outlined_text(d, xy, text, font, fill, stroke, sw, shadow=0, anchor="mm"):
    if shadow:
        d.text((xy[0], xy[1] + shadow), text, font=font, fill=stroke, anchor=anchor, stroke_width=sw, stroke_fill=stroke)
    d.text(xy, text, font=font, fill=fill, anchor=anchor, stroke_width=sw, stroke_fill=stroke)


def logo(d, cx, cy, scale):
    f1 = ImageFont.truetype(FONT, int(120 * scale))
    f2 = ImageFont.truetype(FONT, int(170 * scale))
    outlined_text(d, (cx, cy - 70 * scale), "REKLAMDAKİ", f1, (255, 255, 255), INK, int(7 * scale), int(12 * scale))
    outlined_text(d, (cx, cy + 75 * scale), "OYUN", f2, SUN, SUN_DARK, int(7 * scale), int(12 * scale))


def make_feature():
    W, H = 1024, 500
    im = gradient(W, H, BLUE_TOP, BLUE_BOT)
    im.alpha_composite(sunburst(W, H, W * 0.30, H * 0.5, rays=16, alpha=22))
    im.alpha_composite(glow(W, H, W * 0.31, H * 0.46, 230, 90))
    d = ImageDraw.Draw(im)
    logo(d, W * 0.31, H * 0.42, 0.56)
    f = ImageFont.truetype(FONT, 26)
    d.text((W * 0.30, H * 0.76), "Reklamda gördüğün oyunlar. Gerçekten.", font=f, fill=(211, 222, 255), anchor="mm")
    items = [("Characters/character_beige_front", 0.72, 0.45, 250, 0), ("Enemies/bee_a", 0.58, 0.22, 110, -12), ("Tiles/gem_blue", 0.92, 0.20, 100, 10),
             ("Tiles/coin_gold", 0.92, 0.72, 110, -8), ("Characters/character_green_front", 0.88, 0.48, 150, 8), ("Tiles/coin_gold", 0.62, 0.70, 90, 14)]
    for name, x, y, size, rot in items:
        with_shadow(im, sprite(name, size, rot), W * x, H * y, blur=8, offset=(0, 10))
    p = pin(300, 32)
    with_shadow(im, p, W * 0.79, H * 0.87, blur=6, offset=(0, 8))
    out = os.path.join(ROOT, "StoreArt", "play_feature_1024x500.png")
    im.convert("RGB").save(out)
    return out


def wrap(text, font, width, d):
    words, lines, cur = text.split(), [], ""
    for w in words:
        t = (cur + " " + w).strip()
        if d.textlength(t, font=font) <= width:
            cur = t
        else:
            lines.append(cur)
            cur = w
    if cur:
        lines.append(cur)
    return lines


def frame(shot, caption, W, H):
    """Ekran görüntüsünü üstte büyük başlıklı, yuvarlak köşeli bir telefon kartının içine yerleştirir."""
    im = gradient(W, H, BLUE_TOP, BLUE_BOT)
    im.alpha_composite(sunburst(W, H, W / 2, H * 0.1, rays=18, alpha=18))
    d = ImageDraw.Draw(im)
    head = int(H * 0.2)
    fsize = int(W * 0.085)
    font = ImageFont.truetype(FONT, fsize)
    lines = wrap(caption.upper() if caption else "", font, W * 0.86, d)
    y0 = head / 2 - (len(lines) - 1) * fsize * 0.55
    for i, l in enumerate(lines):
        outlined_text(d, (W / 2, y0 + i * fsize * 1.1), l, font, (255, 255, 255), INK, max(3, fsize // 16), max(4, fsize // 10))

    pad = int(W * 0.08)
    box_w = W - pad * 2
    box_h = H - head - pad
    s = min(box_w / shot.width, box_h / shot.height)
    sw, sh = int(shot.width * s), int(shot.height * s)
    shot = shot.convert("RGBA").resize((sw, sh), Image.LANCZOS)
    r = int(sw * 0.07)
    mask = Image.new("L", (sw, sh), 0)
    ImageDraw.Draw(mask).rounded_rectangle([0, 0, sw - 1, sh - 1], radius=r, fill=255)
    x, y = (W - sw) // 2, head + (box_h - sh) // 2 + int(pad * 0.3)
    bezel = int(W * 0.018)
    phone = Image.new("RGBA", (sw + bezel * 2, sh + bezel * 2), (0, 0, 0, 0))
    ImageDraw.Draw(phone).rounded_rectangle([0, 0, phone.width - 1, phone.height - 1], radius=r + bezel, fill=(14, 20, 48, 255))
    sh_im, (ox, oy) = shadow_of(phone, blur=int(W * 0.02), alpha=150, offset=(0, int(W * 0.02)))
    im.alpha_composite(sh_im, (x - bezel + ox, y - bezel + oy))
    im.alpha_composite(phone, (x - bezel, y - bezel))
    shot.putalpha(mask)
    im.alpha_composite(shot, (x, y))
    return im.convert("RGB")


def make_screens():
    raw = sorted(glob.glob(os.path.join(ROOT, "StoreArt", "raw", "*.png")))
    cap_file = os.path.join(ROOT, "StoreArt", "captions.txt")
    caps = [l.strip() for l in open(cap_file, encoding="utf-8") if l.strip() and not l.startswith("#")] if os.path.exists(cap_file) else []
    sample = False
    if not raw:
        # henüz ekran görüntüsü yok: düzeni göstermek için tek bir örnek kart üret
        sample = True
        ph = Image.new("RGB", (1320, 2868), (40, 60, 140))
        d = ImageDraw.Draw(ph)
        f = ImageFont.truetype(FONT, 90)
        d.multiline_text((660, 1434), "Buraya oyundan\nekran görüntüsü\n(F12)", font=f, fill=(200, 210, 255), anchor="mm", align="center")
        raw = [ph]
    outs = []
    for kind, (W, H) in {"ios": (1320, 2868), "android": (1080, 1920)}.items():
        os.makedirs(os.path.join(ROOT, "StoreArt", kind), exist_ok=True)
        for i, r in enumerate(raw):
            shot = r if isinstance(r, Image.Image) else Image.open(r)
            cap = caps[i] if i < len(caps) else ""
            name = "ornek.png" if sample else "%02d.png" % (i + 1)
            out = os.path.join(ROOT, "StoreArt", kind, name)
            frame(shot, cap, W, H).save(out)
            outs.append(out)
    return outs


if __name__ == "__main__":
    random.seed(1)
    make_icon()
    print("ikon:", os.path.join("Assets", "Icon", "icon.png"))
    print("öne çıkan görsel:", make_feature())
    for o in make_screens():
        print("ekran:", o)
