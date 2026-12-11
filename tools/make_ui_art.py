"""
UI 素材（パネル・ボタン・HUD の部品・アイコン・ロゴ）を描いて透過 PNG にする。
参考: art_reference/design/nagarace_design_handoff_v1/04_UI_RACE/race_ui_design.png
  - 白い太縁＋濃い紺の縁取りのボタン、つやのあるグラデーション
  - 暗い半透明のガラス板（細い明るい縁）
  - 葉脈炉は金属の輪＋赤い丸＋炎の葉の印

使い方: python -I Tools/make_ui_art.py
出力: Assets/NagaRace/Art/Textures/UI/ui_<name>.png（＋一覧 ../shots/ui/ui_sheet.png）
9スライスの縁（Border）は BORDERS に書き、Unity の UiArtImporter が読み込み時に設定する。
染めて使う素材（*_fill, rounded, card など）は白〜灰で描く。
"""
import json
import math
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.normpath(os.path.join(HERE, ".."))
OUT = os.path.join(PROJECT, "Assets", "NagaRace", "Art", "Textures", "UI")
SHEET_DIR = os.path.normpath(os.path.join(PROJECT, "..", "shots", "ui"))
FONT_BOLD = os.path.join(PROJECT, "Assets", "NagaRace", "Art", "Fonts", "MPLUSRounded1c-Bold.ttf")

NAVY = (22, 44, 92)
NAVY_DARK = (14, 28, 62)
WHITE = (255, 255, 255)
SS = 4  # 描画の拡大率（あとで縮めてなめらかにする）

BORDERS = {}  # name -> (left, bottom, right, top) px


# ------------------------------------------------------------
# 基本の道具
# ------------------------------------------------------------

def canvas(w, h):
    return Image.new("RGBA", (w * SS, h * SS), (0, 0, 0, 0))


def finish(img, name, border=None):
    w, h = img.size[0] // SS, img.size[1] // SS
    out = img.resize((w, h), Image.LANCZOS)
    os.makedirs(OUT, exist_ok=True)
    out.save(os.path.join(OUT, f"ui_{name}.png"))
    if border is not None:
        BORDERS[name] = border
    return out


def mask_rrect(w, h, r, inset=0.0):
    """角丸の範囲（0〜255 の L 画像、SS 倍の大きさ）。"""
    m = Image.new("L", (w * SS, h * SS), 0)
    d = ImageDraw.Draw(m)
    i = inset * SS
    d.rounded_rectangle([i, i, w * SS - 1 - i, h * SS - 1 - i], radius=max(0, (r - inset) * SS), fill=255)
    return m


def mask_circle(size, inset=0.0, cx=None, cy=None, r=None):
    m = Image.new("L", (size * SS, size * SS), 0)
    d = ImageDraw.Draw(m)
    if r is None:
        i = inset * SS
        d.ellipse([i, i, size * SS - 1 - i, size * SS - 1 - i], fill=255)
    else:
        d.ellipse([(cx - r) * SS, (cy - r) * SS, (cx + r) * SS, (cy + r) * SS], fill=255)
    return m


def solid(size, color):
    return Image.new("RGBA", size, tuple(color) + (255,) if len(color) == 3 else tuple(color))


def vgrad(size, top, bottom, stops=None):
    """上から下へのグラデーション（RGBA 画像）。stops = [(t, color)] で途中の色も指定できる。"""
    w, h = size
    if stops is None:
        stops = [(0.0, top), (1.0, bottom)]
    ts = [t for t, _ in stops]
    cols = [list(c) + ([255] if len(c) == 3 else []) for _, c in stops]
    y = np.linspace(0.0, 1.0, h)
    arr = np.zeros((h, w, 4), dtype=np.float32)
    for ch in range(4):
        arr[:, :, ch] = np.interp(y, ts, [c[ch] for c in cols])[:, None]
    return Image.fromarray(arr.clip(0, 255).astype(np.uint8), "RGBA")


def rgrad(size, center, radius, inner, outer, power=1.0):
    w, h = size
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    d = np.sqrt((xx - center[0]) ** 2 + (yy - center[1]) ** 2) / radius
    k = np.clip(d, 0, 1) ** power
    a = np.array(list(inner) + ([255] if len(inner) == 3 else []), dtype=np.float32)
    b = np.array(list(outer) + ([255] if len(outer) == 3 else []), dtype=np.float32)
    arr = a * (1 - k[..., None]) + b * k[..., None]
    return Image.fromarray(arr.clip(0, 255).astype(np.uint8), "RGBA")


def paste_masked(dst, src, mask, opacity=1.0):
    """src を mask（L）の形で dst に重ねる。"""
    if opacity < 1.0:
        mask = mask.point(lambda v: int(v * opacity))
    src = src.copy()
    sa = np.array(src.split()[3], dtype=np.float32) / 255.0
    ma = np.array(mask, dtype=np.float32) / 255.0
    src.putalpha(Image.fromarray((sa * ma * 255).astype(np.uint8)))
    dst.alpha_composite(src)


def fill_mask(dst, mask, color, opacity=1.0):
    paste_masked(dst, solid(dst.size, color), mask, opacity)


def blur(mask, px):
    return mask.filter(ImageFilter.GaussianBlur(px * SS))


def shift(mask, dx, dy):
    out = Image.new("L", mask.size, 0)
    out.paste(mask, (int(dx * SS), int(dy * SS)))
    return out


def subtract(a, b):
    return Image.fromarray(np.clip(np.array(a, np.int16) - np.array(b, np.int16), 0, 255).astype(np.uint8))


def multiply(a, b):
    return Image.fromarray((np.array(a, np.float32) * np.array(b, np.float32) / 255.0).astype(np.uint8))


def grow(mask, px):
    """形を px だけ太らせる（ぼかして閾値）。"""
    if px <= 0:
        return mask
    b = mask.filter(ImageFilter.GaussianBlur(px * SS * 0.5))
    return b.point(lambda v: 255 if v > 18 else int(v * 255 / 18))


def poly_mask(size, points, scale=1.0):
    m = Image.new("L", (size[0] * SS, size[1] * SS), 0)
    ImageDraw.Draw(m).polygon([(x * SS * scale, y * SS * scale) for x, y in points], fill=255)
    return m


def font(size):
    return ImageFont.truetype(FONT_BOLD, int(size * SS))


def text_mask(size, text, fsize, pos, anchor="mm", spacing=0):
    m = Image.new("L", (size[0] * SS, size[1] * SS), 0)
    d = ImageDraw.Draw(m)
    if spacing == 0:
        d.text((pos[0] * SS, pos[1] * SS), text, font=font(fsize), fill=255, anchor=anchor)
    else:
        f = font(fsize)
        widths = [d.textlength(ch, font=f) for ch in text]
        total = sum(widths) + spacing * SS * (len(text) - 1)
        x = pos[0] * SS - total / 2
        for ch, w in zip(text, widths):
            d.text((x + w / 2, pos[1] * SS), ch, font=f, fill=255, anchor="mm")
            x += w + spacing * SS
    return m


# ------------------------------------------------------------
# 9スライスの板・ボタン
# ------------------------------------------------------------

def make_rounded():
    """汎用の角丸（染めて使う）。上がわずかに明るく、下のふちが少し沈む。"""
    w = h = 96
    img = canvas(w, h)
    m = mask_rrect(w, h, 30, 1)
    g = vgrad(img.size, None, None, [(0, (255, 255, 255)), (0.75, (246, 246, 246)), (1, (226, 226, 226))])
    paste_masked(img, g, m)
    finish(img, "rounded", (32, 32, 32, 32))

    w = h = 48
    img = canvas(w, h)
    m = mask_rrect(w, h, 14, 0.5)
    g = vgrad(img.size, None, None, [(0, (255, 255, 255)), (0.7, (246, 246, 246)), (1, (230, 230, 230))])
    paste_masked(img, g, m)
    finish(img, "rounded_small", (16, 16, 16, 16))


def make_card():
    """カード（白い紙。細い内側の縁と、下へのやわらかい陰。染めて使える）。"""
    w = h = 128
    img = canvas(w, h)
    m = mask_rrect(w, h, 34, 2)
    g = vgrad(img.size, None, None, [(0, (255, 255, 255)), (0.8, (250, 250, 250)), (1, (236, 236, 236))])
    paste_masked(img, g, m)
    rim = subtract(m, mask_rrect(w, h, 32, 5))
    fill_mask(img, rim, (214, 214, 214), 0.9)
    hi = subtract(mask_rrect(w, h, 31, 5), mask_rrect(w, h, 30, 7))
    fill_mask(img, multiply(hi, vgrad_l(img.size, 1.0, 0.0)), WHITE, 1.0)
    finish(img, "card", (40, 40, 40, 40))


def vgrad_l(size, top, bottom):
    h = size[1]
    col = np.linspace(top, bottom, h)[:, None] * 255
    return Image.fromarray(np.broadcast_to(col, (h, size[0])).astype(np.uint8), "L")


def make_glass():
    """HUD のガラス板（暗い紺の半透明。上に光、細い明るい縁）。そのままの色で使う。"""
    w = h = 96
    img = canvas(w, h)
    m = mask_rrect(w, h, 26, 1)
    g = vgrad(img.size, None, None, [(0, (34, 58, 92, 205)), (0.45, (16, 34, 60, 196)), (1, (8, 22, 42, 210))])
    paste_masked(img, g, m)
    rim = subtract(m, mask_rrect(w, h, 25, 3))
    fill_mask(img, multiply(rim, vgrad_l(img.size, 1.0, 0.35)), (190, 225, 255), 0.55)
    finish(img, "glass", (30, 30, 30, 30))

    # 重ねて使う光（染めた板の上に置く。中は透明）
    img = canvas(w, h)
    rim = subtract(mask_rrect(w, h, 26, 1), mask_rrect(w, h, 25, 3))
    fill_mask(img, multiply(rim, vgrad_l(img.size, 1.0, 0.25)), WHITE, 0.4)
    top = multiply(mask_rrect(w, h, 23, 4), vgrad_l(img.size, 0.0, 0.0))
    gl = Image.new("L", img.size, 0)
    ImageDraw.Draw(gl).rounded_rectangle([5 * SS, 4 * SS, (w - 5) * SS, 30 * SS], radius=20 * SS, fill=255)
    gl = multiply(gl, vgrad_l(img.size, 0.5, 0.0))
    fill_mask(img, gl, WHITE, 0.16)
    finish(img, "glass_rim", (30, 30, 30, 30))


def make_buttons():
    """
    ボタン = 塗り（染める・下）＋ 縁（白い太縁と紺の縁取り・上に重ねる）。
    どちらも同じ大きさ・同じ Border で 9スライスし、同じ四角に重ねる。
    """
    w = h = 128
    r = 40
    # 塗り: 白→灰（染めると上が明るく下が濃いつやになる）。縁の内側まで
    img = canvas(w, h)
    m = mask_rrect(w, h, r - 6, 8)
    g = vgrad(img.size, None, None, [(0, (255, 255, 255)), (0.44, (248, 248, 248)), (0.56, (230, 230, 230)), (1, (200, 200, 200))])
    paste_masked(img, g, m)
    finish(img, "button_fill", (44, 44, 44, 44))

    # 縁: 外に紺の縁取り、内に白の太縁、上半分につやの帯
    img = canvas(w, h)
    outer = mask_rrect(w, h, r, 1)
    white = mask_rrect(w, h, r - 4, 4.5)
    inner = mask_rrect(w, h, r - 9, 9.5)
    fill_mask(img, subtract(outer, white), NAVY)
    fill_mask(img, subtract(white, inner), WHITE)
    # 白縁の内側の細い陰（塗りとの境目を締める）
    fill_mask(img, subtract(inner, mask_rrect(w, h, r - 10.5, 11)), (0, 0, 0), 0.18)
    # つや（上 40%）
    gl = Image.new("L", img.size, 0)
    ImageDraw.Draw(gl).rounded_rectangle([13 * SS, 12 * SS, (w - 13) * SS, 50 * SS], radius=28 * SS, fill=255)
    gl = multiply(blur(gl, 1.5), vgrad_l(img.size, 1.0, 0.0))
    fill_mask(img, gl, WHITE, 0.26)
    finish(img, "button_frame", (44, 44, 44, 44))

    # 白ボタン用の縁（紺の縁取りをやや細く、白縁を広めに）
    img = canvas(w, h)
    fill_mask(img, subtract(outer, white), NAVY, 0.75)
    fill_mask(img, subtract(white, inner), (255, 255, 255))
    finish(img, "button_frame_light", (44, 44, 44, 44))


def make_pill():
    """丸いピル（時計・速さ・区間名）。紺のガラスに明るい縁。"""
    w, h = 128, 64
    img = canvas(w, h)
    m = mask_rrect(w, h, 32, 1)
    g = vgrad(img.size, None, None, [(0, (40, 66, 104, 220)), (0.5, (18, 38, 66, 210)), (1, (10, 24, 46, 220))])
    paste_masked(img, g, m)
    rim = subtract(m, mask_rrect(w, h, 31, 3))
    fill_mask(img, multiply(rim, vgrad_l(img.size, 1.0, 0.4)), (200, 230, 255), 0.6)
    finish(img, "pill", (32, 30, 32, 30))


def make_tab():
    """見出しの札（緑の角丸に白い縁。染めて使う）。"""
    w, h = 96, 56
    img = canvas(w, h)
    outer = mask_rrect(w, h, 22, 1)
    inner = mask_rrect(w, h, 20, 3.5)
    g = vgrad(img.size, None, None, [(0, (255, 255, 255)), (0.5, (238, 238, 238)), (1, (200, 200, 200))])
    paste_masked(img, g, inner)
    fill_mask(img, subtract(outer, inner), (250, 250, 250))
    finish(img, "tab", (26, 24, 26, 24))


def make_bubble():
    """吹き出し（白に紺の縁取り）と、しっぽ。"""
    w = h = 96
    img = canvas(w, h)
    outer = mask_rrect(w, h, 36, 1)
    inner = mask_rrect(w, h, 33, 4)
    fill_mask(img, outer, NAVY)
    g = vgrad(img.size, None, None, [(0, (255, 255, 255)), (1, (236, 244, 252))])
    paste_masked(img, g, inner)
    finish(img, "bubble", (38, 38, 38, 38))

    w = h = 48
    img = canvas(w, h)
    fill_mask(img, grow(poly_mask((w, h), [(6, -6), (42, -6), (12, 42)]), 3), NAVY)
    fill_mask(img, poly_mask((w, h), [(10, -8), (37, -8), (14, 34)]), WHITE)
    finish(img, "bubble_tail")


# ------------------------------------------------------------
# HUD の部品
# ------------------------------------------------------------

def make_rank_slot():
    """順位表のキャラの丸（白い縁＋紺の縁取り。中は透明。上にアイコンを置く）。"""
    s = 96
    img = canvas(s, s)
    fill_mask(img, subtract(mask_circle(s, 1), mask_circle(s, 5)), NAVY)
    fill_mask(img, subtract(mask_circle(s, 5), mask_circle(s, 11)), WHITE)
    finish(img, "rank_slot")
    # 丸の地（染めて使う）
    img = canvas(s, s)
    g = rgrad(img.size, (s * SS * 0.42, s * SS * 0.35), s * SS * 0.62, (255, 255, 255), (205, 215, 225))
    paste_masked(img, g, mask_circle(s, 6))
    finish(img, "rank_slot_back")


def make_medals():
    """金・銀・銅の丸（リザルト・順位表の上位3）。"""
    specs = {
        "gold": [(255, 246, 170), (255, 205, 60), (214, 140, 10), (150, 88, 0)],
        "silver": [(255, 255, 255), (214, 224, 236), (150, 164, 184), (92, 104, 124)],
        "bronze": [(255, 222, 186), (232, 150, 88), (176, 92, 40), (110, 54, 20)],
        "plain": [(250, 252, 255), (210, 222, 236), (150, 168, 190), (70, 86, 110)],
    }
    s = 96
    for name, (hi, mid, lo, edge) in specs.items():
        img = canvas(s, s)
        fill_mask(img, mask_circle(s, 1), edge)
        g = rgrad(img.size, (s * SS * 0.36, s * SS * 0.3), s * SS * 0.78, hi, lo, 0.9)
        paste_masked(img, g, mask_circle(s, 5))
        # 内側の輪
        fill_mask(img, subtract(mask_circle(s, 12), mask_circle(s, 15)), lo, 0.55)
        g2 = rgrad(img.size, (s * SS * 0.4, s * SS * 0.35), s * SS * 0.6, hi, mid, 1.0)
        paste_masked(img, g2, mask_circle(s, 15))
        # つや
        gl = Image.new("L", img.size, 0)
        ImageDraw.Draw(gl).ellipse([22 * SS, 14 * SS, 62 * SS, 40 * SS], fill=255)
        fill_mask(img, blur(gl, 3), WHITE, 0.45)
        finish(img, f"medal_{name}")


def leaf_points(cx, cy, length, width, angle_deg, n=60, tip=1.0):
    """葉っぱの輪郭（先がとがった紡錘形）。angle は葉先の向き（度、0 = 上）。"""
    pts = []
    a = math.radians(angle_deg)
    ca, sa = math.cos(a), math.sin(a)
    for i in range(n + 1):
        t = i / n
        y = -length / 2 + length * t
        w = width / 2 * math.sin(math.pi * t) ** 0.9 * (1 - 0.25 * t)
        pts.append((w, y))
    for i in range(n, -1, -1):
        t = i / n
        y = -length / 2 + length * t
        w = width / 2 * math.sin(math.pi * t) ** 0.9 * (1 - 0.25 * t)
        pts.append((-w, y))
    out = []
    for x, y in pts:
        # y は葉先が -（上）
        out.append((cx + x * ca + y * sa * -1 * -1, cy + (-x * sa + y * ca)))
    return [(cx + (x * ca - (-y) * sa), cy - (x * sa + (-y) * ca)) for x, y in pts]


def flame_leaf_mask(size, cx, cy, h):
    """炎の形の葉（葉脈炉の印）。下が丸く、上に3枚の葉先が炎のように立つ。cy は丸の中心、h は全体の高さ。"""
    m = mask_circle(size[0], cx=cx, cy=cy, r=h * 0.3)
    for (ox, oy, ln, wd, ang) in ((0, -0.32, 0.9, 0.46, 0), (-0.27, -0.14, 0.66, 0.34, -44), (0.27, -0.14, 0.66, 0.34, 44)):
        pts = leaf_points(cx + ox * h, cy + oy * h, ln * h, wd * h, ang)
        m = Image.fromarray(np.maximum(np.array(m), np.array(poly_mask(size, pts))))
    return blur(m, 1.2).point(lambda v: 255 if v > 120 else int(v * 2.1))


def make_furnace():
    """葉脈炉ボタン: 金属の輪（ボルト付き）・塗りの丸（染める）・炎の葉の印・下の札。"""
    s = 256
    c = s / 2
    # 輪
    img = canvas(s, s)
    outer = mask_circle(s, 2)
    fill_mask(img, outer, (40, 22, 18))
    g = rgrad(img.size, (c * SS * 0.8, c * SS * 0.6), c * SS * 1.2, (186, 128, 92), (70, 40, 30), 1.0)
    paste_masked(img, g, mask_circle(s, 6))
    # 金の細い輪（内と外）
    fill_mask(img, subtract(mask_circle(s, 6), mask_circle(s, 10)), (255, 214, 110))
    fill_mask(img, subtract(mask_circle(s, 30), mask_circle(s, 34)), (255, 200, 90))
    # ボルト（8つ）
    for i in range(8):
        a = i / 8 * math.pi * 2 + math.pi / 8
        bx, by = c + math.cos(a) * (c - 20), c + math.sin(a) * (c - 20)
        bm = mask_circle(s, cx=bx, cy=by, r=7)
        fill_mask(img, bm, (60, 34, 24))
        bg = rgrad(img.size, ((bx - 2) * SS, (by - 3) * SS), 7 * SS, (255, 236, 170), (170, 110, 40))
        paste_masked(img, bg, mask_circle(s, cx=bx, cy=by, r=5.5))
    # 輪の上のつや
    gl = subtract(mask_circle(s, 7), mask_circle(s, 30))
    gl = multiply(gl, vgrad_l(img.size, 0.9, 0.0))
    fill_mask(img, gl, WHITE, 0.25)
    # 中を抜く
    hole = mask_circle(s, 34)
    a = np.array(img.split()[3], np.int16) - np.array(hole, np.int16)
    img.putalpha(Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)))
    finish(img, "furnace_ring")

    # 塗り（白〜灰の玉。染めて状態の色にする）
    img = canvas(s, s)
    g = rgrad(img.size, (c * SS * 0.78, c * SS * 0.62), c * SS * 1.25, (255, 255, 255), (150, 150, 150), 1.1)
    paste_masked(img, g, mask_circle(s, 32))
    # 下の照り返し
    rb = Image.new("L", img.size, 0)
    ImageDraw.Draw(rb).ellipse([70 * SS, 168 * SS, 186 * SS, 214 * SS], fill=255)
    fill_mask(img, multiply(blur(rb, 8), mask_circle(s, 34)), WHITE, 0.35)
    finish(img, "furnace_core")

    # 上のつや（白、そのまま重ねる）
    img = canvas(s, s)
    gl = Image.new("L", img.size, 0)
    ImageDraw.Draw(gl).ellipse([62 * SS, 44 * SS, 194 * SS, 120 * SS], fill=255)
    gl = multiply(blur(gl, 4), vgrad_l(img.size, 1.0, 0.0))
    fill_mask(img, gl, WHITE, 0.55)
    finish(img, "furnace_gloss")

    # 炎の葉の印（色つき: 外は白縁、中は黄→橙、葉脈）
    s2 = 160
    img = canvas(s2, s2)
    fm = flame_leaf_mask((s2, s2), s2 / 2, s2 * 0.66, s2 * 0.62)
    fill_mask(img, grow(fm, 5), (120, 24, 10), 0.6)
    fill_mask(img, grow(fm, 3.5), WHITE)
    g = vgrad(img.size, None, None, [(0, (255, 120, 40)), (0.45, (255, 190, 60)), (1, (255, 246, 170))])
    paste_masked(img, g, fm)
    # 内側の小さな炎
    inner = flame_leaf_mask((s2, s2), s2 / 2, s2 * 0.72, s2 * 0.3)
    g2 = vgrad(img.size, None, None, [(0, (255, 210, 90)), (1, (255, 255, 230))])
    paste_masked(img, g2, inner, 0.9)
    # 葉脈（中央の筋と左右の枝）
    vein = Image.new("L", img.size, 0)
    d = ImageDraw.Draw(vein)
    lw = int(3.2 * SS)
    d.line([(80 * SS, 136 * SS), (80 * SS, 40 * SS)], fill=255, width=lw)
    for y, dx in ((112, 24), (92, 20), (72, 14), (56, 8)):
        d.line([(80 * SS, (y + 12) * SS), ((80 - dx) * SS, y * SS)], fill=255, width=lw)
        d.line([(80 * SS, (y + 12) * SS), ((80 + dx) * SS, y * SS)], fill=255, width=lw)
    fill_mask(img, multiply(vein, fm), (214, 70, 20), 0.75)
    finish(img, "furnace_emblem")

    # 札（「葉脈炉」の文字の下地。赤いリボン、金の縁）
    w, h = 192, 64
    img = canvas(w, h)
    outer = mask_rrect(w, h, 20, 1)
    fill_mask(img, outer, (90, 20, 12))
    fill_mask(img, mask_rrect(w, h, 18, 3), (255, 210, 110))
    g = vgrad(img.size, None, None, [(0, (232, 60, 40)), (0.5, (196, 30, 24)), (1, (130, 14, 12))])
    paste_masked(img, g, mask_rrect(w, h, 16, 5.5))
    gl = Image.new("L", img.size, 0)
    ImageDraw.Draw(gl).rounded_rectangle([8 * SS, 7 * SS, (w - 8) * SS, 28 * SS], radius=12 * SS, fill=255)
    fill_mask(img, multiply(gl, vgrad_l(img.size, 1.0, 0.0)), WHITE, 0.3)
    finish(img, "furnace_plate", (24, 24, 24, 24))


def make_clock():
    """時計（白い文字盤・紺の縁と針）。"""
    s = 96
    c = s / 2
    img = canvas(s, s)
    fill_mask(img, mask_circle(s, 4), WHITE)
    fill_mask(img, subtract(mask_circle(s, 12), mask_circle(s, 18)), WHITE)
    hands = Image.new("L", img.size, 0)
    d = ImageDraw.Draw(hands)
    d.line([(c * SS, c * SS), (c * SS, 28 * SS)], fill=255, width=int(7 * SS))
    d.line([(c * SS, c * SS), (66 * SS, 58 * SS)], fill=255, width=int(7 * SS))
    d.ellipse([(c - 6) * SS, (c - 6) * SS, (c + 6) * SS, (c + 6) * SS], fill=255)
    # 白い丸に、縁と針の形で穴をあける（文字の色で染めて使える）
    a = np.array(img.split()[3], np.int16)
    ring = np.array(subtract(mask_circle(s, 12), mask_circle(s, 18)), np.int16)
    inner = np.array(mask_circle(s, 18), np.int16)
    out = np.clip(np.array(mask_circle(s, 4), np.int16) - inner + np.array(multiply(hands, mask_circle(s, 18)), np.int16), 0, 255)
    img.putalpha(Image.fromarray(out.astype(np.uint8)))
    finish(img, "clock")


def make_minimap_frame():
    """ミニマップの枠（ガラス＋白い二重の縁）。"""
    w = h = 128
    img = canvas(w, h)
    m = mask_rrect(w, h, 28, 1)
    g = vgrad(img.size, None, None, [(0, (30, 60, 80, 120)), (1, (10, 30, 44, 140))])
    paste_masked(img, g, m)
    fill_mask(img, subtract(m, mask_rrect(w, h, 27, 4)), NAVY, 0.9)
    fill_mask(img, subtract(mask_rrect(w, h, 27, 4), mask_rrect(w, h, 25, 7)), WHITE, 0.95)
    fill_mask(img, subtract(mask_rrect(w, h, 25, 7), mask_rrect(w, h, 24, 8.5)), NAVY, 0.4)
    finish(img, "minimap_frame", (34, 34, 34, 34))


def make_laurel():
    """月桂樹（リザルトの着順を囲む。白〜灰で描いて金銀銅に染める）。"""
    s = 320
    img = canvas(s, s)
    c = s / 2
    shape = Image.new("L", img.size, 0)
    shade = Image.new("L", img.size, 0)
    for side in (-1, 1):
        # 茎
        stem = Image.new("L", img.size, 0)
        d = ImageDraw.Draw(stem)
        pts = []
        for i in range(41):
            t = i / 40
            a = math.radians(200 - t * 150) if side < 0 else math.radians(-20 + t * 150)
            a = math.radians(110 + t * 140) if side < 0 else math.radians(70 - t * 140)
            r = c - 40
            pts.append((c + math.cos(a) * r, c + math.sin(a) * r * 0.98 + 6))
        d.line([(x * SS, y * SS) for x, y in pts], fill=255, width=int(6 * SS), joint="curve")
        shape = Image.fromarray(np.maximum(np.array(shape), np.array(stem)))
        # 葉（茎に沿って外向きと内向き）
        for i in range(1, 10):
            t = i / 10
            a_deg = 110 + t * 140 if side < 0 else 70 - t * 140
            a = math.radians(a_deg)
            r = c - 40
            px, py = c + math.cos(a) * r, c + math.sin(a) * r * 0.98 + 6
            tangent = a_deg + (90 if side < 0 else -90)
            size = 42 - t * 10
            for k, off in ((1, 28), (-1, -28)):
                ang = tangent + off * side
                # 葉先の向き: 接線から外側／内側へ
                lx = px + math.cos(math.radians(a_deg)) * k * size * 0.35
                ly = py + math.sin(math.radians(a_deg)) * k * size * 0.35
                pts = leaf_points(lx, ly, size, size * 0.42, -(ang + 90) + 180)
                lm = poly_mask((s, s), pts)
                shape = Image.fromarray(np.maximum(np.array(shape), np.array(lm)))
                # 葉の半分を少し暗く（立体感）
                half = poly_mask((s, s), pts[: len(pts) // 2] + [(lx, ly)])
                shade = Image.fromarray(np.maximum(np.array(shade), np.array(multiply(half, lm))))
    # 下のリボンの結び目
    knot = mask_circle(s, cx=c, cy=s - 34, r=12)
    shape = Image.fromarray(np.maximum(np.array(shape), np.array(knot)))
    fill_mask(img, grow(shape, 3), (120, 120, 120))
    g = vgrad(img.size, None, None, [(0, (255, 255, 255)), (1, (220, 220, 220))])
    paste_masked(img, g, shape)
    fill_mask(img, shade, (175, 175, 175), 0.6)
    finish(img, "laurel")


def make_logo():
    """タイトルロゴ「ながレース」（青い文字に白の太縁、紺の縁取り、葉っぱの濁点、水しぶき）。"""
    w, h = 1100, 380
    img = canvas(w, h)
    text = "なかレース"
    fs = 214
    tm = text_mask((w, h), text, fs, (w / 2 + 6, h / 2 - 14), spacing=-14)
    # 外側: 紺の太い縁取り → 白 → 紺の細線 → 文字
    shadow = shift(grow(tm, 26), 0, 10)
    fill_mask(img, blur(shadow, 4), (10, 30, 70), 0.45)
    fill_mask(img, grow(tm, 26), NAVY_DARK)
    fill_mask(img, grow(tm, 20), WHITE)
    fill_mask(img, grow(tm, 7), (20, 66, 160))
    g = vgrad(img.size, None, None, [(0, (120, 214, 255)), (0.42, (40, 140, 240)), (0.62, (26, 100, 214)), (1, (18, 70, 170))])
    paste_masked(img, g, tm)
    # 文字の上半分のつや
    top = multiply(tm, vgrad_l(img.size, 0.0, 0.0))
    hi = Image.new("L", img.size, 0)
    ImageDraw.Draw(hi).rectangle([0, 0, w * SS, (h / 2 - 40) * SS], fill=255)
    hi = multiply(multiply(subtract(tm, shift(tm, 0, 9)), hi), hi)
    fill_mask(img, multiply(blur(hi, 1), tm), WHITE, 0.7)
    gl = multiply(tm, Image.fromarray((np.clip((np.linspace(1, -0.4, img.size[1]))[:, None], 0, 1) * 255).repeat(img.size[0], 1).astype(np.uint8)))
    fill_mask(img, gl, (230, 248, 255), 0.35)

    # 「が」の濁点の代わりの葉っぱ（2枚）
    f = font(fs)
    dd = ImageDraw.Draw(Image.new("L", (10, 10)))
    widths = [dd.textlength(ch, font=f) / SS for ch in text]
    total = sum(widths) + (-14) * (len(text) - 1)
    x0 = w / 2 + 6 - total / 2
    ka_right = x0 + widths[0] + (-14) + widths[1]
    lx, ly = ka_right - 18, h / 2 - 14 - fs * 0.36
    for (ox, oy, ln, ang, col) in ((-6, 8, 66, -30, (100, 196, 70)), (30, 2, 58, 30, (150, 220, 80))):
        pts = leaf_points(lx + ox, ly + oy, ln, ln * 0.55, ang)
        lm = poly_mask((w, h), pts)
        fill_mask(img, grow(lm, 9), NAVY_DARK)
        fill_mask(img, grow(lm, 5), WHITE)
        gg = vgrad(img.size, None, None, [(0, (190, 245, 120)), (1, col)])
        paste_masked(img, gg, lm)
        # 葉脈
        vein = Image.new("L", img.size, 0)
        a = math.radians(ang)
        cx, cy = lx + ox, ly + oy
        ImageDraw.Draw(vein).line([((cx - math.sin(a) * ln * 0.38) * SS, (cy + math.cos(a) * ln * 0.38) * SS),
                                   ((cx + math.sin(a) * ln * 0.36) * SS, (cy - math.cos(a) * ln * 0.36) * SS)], fill=255, width=int(3 * SS))
        fill_mask(img, multiply(vein, lm), (60, 140, 40), 0.8)

    # 水しぶき（左右に水滴）
    def drop(cx, cy, r, ang):
        pts = []
        for i in range(60):
            t = i / 60 * math.pi * 2
            rr = r * (1 + 0.9 * max(0, math.cos(t)) ** 6)
            pts.append((cx + math.cos(t + ang) * rr, cy + math.sin(t + ang) * rr))
        return poly_mask((w, h), pts)

    for (cx, cy, r, ang) in ((52, 150, 15, math.radians(200)), (92, 112, 10, math.radians(225)), (40, 205, 9, math.radians(170)),
                             (w - 52, 150, 15, math.radians(-20)), (w - 92, 110, 10, math.radians(-45)), (w - 40, 206, 9, math.radians(10)),
                             (122, 80, 7, math.radians(240)), (w - 122, 78, 7, math.radians(-60))):
        dm = drop(cx, cy, r, ang)
        fill_mask(img, grow(dm, 5), WHITE)
        gg = rgrad(img.size, ((cx - r * 0.3) * SS, (cy - r * 0.4) * SS), r * 1.6 * SS, (200, 240, 255), (40, 150, 230))
        paste_masked(img, gg, dm)
    finish(img, "logo")


# ------------------------------------------------------------
# アイコン（天気・危険度・格・コイシ・傷み）
# ------------------------------------------------------------

def outline_icon(img, shape, fill_img, outline=NAVY, width=4.0):
    fill_mask(img, grow(shape, width + 2), WHITE)
    fill_mask(img, grow(shape, width * 0.55 + 0.5), outline)
    paste_masked(img, fill_img, shape)


def cloud_mask(size, cx, cy, sc):
    m = Image.new("L", (size * SS, size * SS), 0)
    d = ImageDraw.Draw(m)
    for (x, y, r) in ((-0.32, 0.08, 0.26), (0.0, -0.1, 0.34), (0.34, 0.06, 0.26)):
        d.ellipse([(cx + (x - r) * sc) * SS, (cy + (y - r) * sc) * SS, (cx + (x + r) * sc) * SS, (cy + (y + r) * sc) * SS], fill=255)
    d.rounded_rectangle([(cx - 0.56 * sc) * SS, (cy + 0.0 * sc) * SS, (cx + 0.6 * sc) * SS, (cy + 0.32 * sc) * SS], radius=0.16 * sc * SS, fill=255)
    return m


def make_weather():
    s = 128
    c = s / 2
    # 晴れ
    img = canvas(s, s)
    rays = Image.new("L", img.size, 0)
    d = ImageDraw.Draw(rays)
    for i in range(8):
        a = i / 8 * math.pi * 2
        p1 = (c + math.cos(a) * 34, c + math.sin(a) * 34)
        p2 = (c + math.cos(a) * 52, c + math.sin(a) * 52)
        d.line([(p1[0] * SS, p1[1] * SS), (p2[0] * SS, p2[1] * SS)], fill=255, width=int(9 * SS))
    sun = mask_circle(s, cx=c, cy=c, r=28)
    shape = Image.fromarray(np.maximum(np.array(rays), np.array(sun)))
    outline_icon(img, shape, rgrad(img.size, (c * SS * 0.85, c * SS * 0.8), c * SS, (255, 246, 150), (255, 160, 30)))
    finish(img, "weather_sunny")
    # くもり
    img = canvas(s, s)
    cm = cloud_mask(s, c, c + 4, 90)
    outline_icon(img, cm, vgrad(img.size, None, None, [(0, (255, 255, 255)), (1, (186, 202, 222))]))
    finish(img, "weather_cloudy")
    # 雨 / 大雨
    for name, n, heavy in (("rain", 3, False), ("heavy_rain", 5, True)):
        img = canvas(s, s)
        cm = cloud_mask(s, c, c - 12, 84)
        drops = Image.new("L", img.size, 0)
        d = ImageDraw.Draw(drops)
        for i in range(n):
            x = c - 30 + i * (60 / max(1, n - 1))
            y0 = c + 26 + (i % 2) * 6
            d.line([((x + 5) * SS, y0 * SS), ((x - 3) * SS, (y0 + (24 if heavy else 18)) * SS)], fill=255, width=int((7 if heavy else 8) * SS))
        shape = Image.fromarray(np.maximum(np.array(cm), np.array(drops)))
        fill_mask(img, grow(shape, 6), WHITE)
        fill_mask(img, grow(shape, 2.7), NAVY)
        paste_masked(img, vgrad(img.size, None, None, [(0, (236, 242, 252)), (1, (150, 170, 200))] if not heavy else [(0, (190, 200, 220)), (1, (100, 116, 146))]), cm)
        paste_masked(img, vgrad(img.size, None, None, [(0, (140, 210, 255)), (1, (40, 130, 230))]), drops)
        finish(img, f"weather_{name}")
    # 風
    img = canvas(s, s)
    wind = Image.new("L", img.size, 0)
    d = ImageDraw.Draw(wind)
    for (y, x0, x1, r) in ((44, 20, 86, 14), (66, 14, 100, 16), (88, 26, 74, 11)):
        d.line([(x0 * SS, y * SS), (x1 * SS, y * SS)], fill=255, width=int(8 * SS))
        d.arc([(x1 - r) * SS, (y - 2 * r) * SS, (x1 + r) * SS, y * SS], start=90, end=360, fill=255, width=int(8 * SS))
    # 葉っぱが1枚舞う
    leaf = poly_mask((s, s), leaf_points(102, 92, 30, 16, 60))
    fill_mask(img, grow(wind, 5), WHITE)
    fill_mask(img, grow(wind, 2.5), NAVY)
    fill_mask(img, wind, (120, 206, 236))
    outline_icon(img, leaf, vgrad(img.size, None, None, [(0, (180, 240, 110)), (1, (70, 170, 70))]), width=3)
    finish(img, "weather_wind")
    # 台風（2026-11-27）: 暗い雲にうずまき、横なぐりの雨
    img = canvas(s, s)
    cm = cloud_mask(s, c, c - 12, 88)
    spiral = Image.new("L", img.size, 0)
    d = ImageDraw.Draw(spiral)
    pts = []
    for k in range(60):
        a = k / 60 * math.pi * 3.2
        r = 4 + k * 0.42
        pts.append(((c + math.cos(a) * r) * SS, (c - 14 + math.sin(a) * r * 0.75) * SS))
    d.line(pts, fill=255, width=int(6 * SS))
    rain = Image.new("L", img.size, 0)
    d = ImageDraw.Draw(rain)
    for i in range(5):
        x = c - 34 + i * 17
        y0 = c + 24 + (i % 2) * 6
        d.line([((x + 12) * SS, y0 * SS), ((x - 6) * SS, (y0 + 22) * SS)], fill=255, width=int(7 * SS))
    shape = Image.fromarray(np.maximum(np.array(cm), np.array(rain)))
    fill_mask(img, grow(shape, 6), WHITE)
    fill_mask(img, grow(shape, 2.7), NAVY)
    paste_masked(img, vgrad(img.size, None, None, [(0, (150, 140, 190)), (1, (70, 62, 110))]), cm)
    fill_mask(img, multiply(spiral, cm), (255, 255, 255), 0.85)
    paste_masked(img, vgrad(img.size, None, None, [(0, (140, 210, 255)), (1, (40, 130, 230))]), rain)
    finish(img, "weather_typhoon")


def make_risk():
    """危険度 4段階（盾の形に記号）。安全=緑 / 注意=黄 / 危険=橙 / 極危険=赤。"""
    s = 128
    c = s / 2
    specs = {
        "safe": ((140, 230, 120), (40, 160, 70)),
        "caution": ((255, 240, 130), (236, 176, 20)),
        "danger": ((255, 196, 120), (232, 110, 30)),
        "extreme": ((255, 140, 130), (200, 30, 40)),
    }
    shield = [(c, 10), (c + 46, 24), (c + 44, 66), (c + 26, 98), (c, 116), (c - 26, 98), (c - 44, 66), (c - 46, 24)]
    for name, (hi, lo) in specs.items():
        img = canvas(s, s)
        sm = poly_mask((s, s), shield)
        sm = blur(sm, 1.5).point(lambda v: 255 if v > 128 else v * 2)
        outline_icon(img, sm, vgrad(img.size, None, None, [(0, hi), (1, lo)]), width=4)
        sym = Image.new("L", img.size, 0)
        d = ImageDraw.Draw(sym)
        if name == "safe":
            d.line([((c - 22) * SS, (c + 2) * SS), ((c - 6) * SS, (c + 18) * SS), ((c + 24) * SS, (c - 16) * SS)], fill=255, width=int(11 * SS), joint="curve")
        else:
            count = {"caution": 1, "danger": 2, "extreme": 3}[name]
            gap = 22
            for i in range(count):
                x = c + (i - (count - 1) / 2) * gap
                d.rounded_rectangle([(x - 5) * SS, (c - 28) * SS, (x + 5) * SS, (c + 8) * SS], radius=5 * SS, fill=255)
                d.ellipse([(x - 6) * SS, (c + 14) * SS, (x + 6) * SS, (c + 26) * SS], fill=255)
        fill_mask(img, grow(sym, 2), (60, 40, 20) if name in ("caution",) else NAVY_DARK, 0.5)
        fill_mask(img, sym, WHITE)
        gl = multiply(sm, Image.fromarray((np.clip(np.linspace(1.2, -0.6, img.size[1]), 0, 1)[:, None] * 255).repeat(img.size[0], 1).astype(np.uint8)))
        gl = multiply(gl, poly_mask((s, s), [(0, 0), (c, 0), (c, s), (0, s)]))
        fill_mask(img, gl, WHITE, 0.25)
        finish(img, f"risk_{name}")


def make_grades():
    """格のバッジ（新葉戦 / 地方 / 重賞 / G1 / MOST HIGHER RIVER）。リボン付きの丸。文字は Unity で入れる。"""
    s = 128
    c = s / 2
    specs = {
        "debut": ((190, 245, 150), (70, 170, 80), 0),
        "local": ((170, 220, 255), (50, 120, 210), 1),
        "graded": ((255, 200, 240), (190, 60, 170), 2),
        "g1": ((255, 240, 150), (220, 140, 10), 3),
        "mhr": ((230, 210, 255), (100, 50, 190), 4),
    }
    for name, (hi, lo, stars) in specs.items():
        img = canvas(s, s)
        # リボン
        rib = poly_mask((s, s), [(c - 30, 70), (c - 8, 74), (c - 18, 120), (c - 30, 108), (c - 44, 114)])
        rib2 = poly_mask((s, s), [(c + 30, 70), (c + 8, 74), (c + 18, 120), (c + 30, 108), (c + 44, 114)])
        rb = Image.fromarray(np.maximum(np.array(rib), np.array(rib2)))
        fill_mask(img, grow(rb, 3), NAVY)
        paste_masked(img, vgrad(img.size, None, None, [(0, lo), (1, tuple(int(v * 0.7) for v in lo))]), rb)
        # 丸（花形のふち）
        pts = []
        for i in range(240):
            a = i / 240 * math.pi * 2
            r = 44 + 3.5 * math.cos(a * 12)
            pts.append((c + math.cos(a) * r, 54 + math.sin(a) * r))
        bm = poly_mask((s, s), pts)
        fill_mask(img, grow(bm, 5), WHITE)
        fill_mask(img, grow(bm, 2.5), NAVY)
        paste_masked(img, rgrad(img.size, ((c - 10) * SS, 40 * SS), 54 * SS, hi, lo), bm)
        fill_mask(img, subtract(mask_circle(s, cx=c, cy=54, r=34), mask_circle(s, cx=c, cy=54, r=31)), WHITE, 0.7)
        # 星
        for i in range(stars):
            sx = c + (i - (stars - 1) / 2) * 13
            st = star_mask((s, s), sx, 84, 6.5)
            fill_mask(img, grow(st, 1.5), NAVY, 0.6)
            fill_mask(img, st, (255, 250, 200))
        if name == "mhr":
            # 山の印
            mt = poly_mask((s, s), [(c - 24, 66), (c - 6, 34), (c + 2, 46), (c + 10, 30), (c + 26, 66)])
            fill_mask(img, mt, WHITE, 0.92)
        finish(img, f"grade_{name}")


def star_mask(size, cx, cy, r):
    pts = []
    for i in range(10):
        a = -math.pi / 2 + i * math.pi / 5
        rr = r if i % 2 == 0 else r * 0.46
        pts.append((cx + math.cos(a) * rr, cy + math.sin(a) * rr))
    return poly_mask(size, pts)


def make_koishi():
    """コイシ（川原のきれいな丸い石。つや）。"""
    s = 128
    img = canvas(s, s)
    m = Image.new("L", img.size, 0)
    ImageDraw.Draw(m).ellipse([12 * SS, 30 * SS, 116 * SS, 102 * SS], fill=255)
    m = m.rotate(-14, resample=Image.BICUBIC)
    fill_mask(img, grow(m, 5), WHITE)
    fill_mask(img, grow(m, 2.5), (40, 60, 80))
    paste_masked(img, rgrad(img.size, (48 * SS, 46 * SS), 80 * SS, (220, 240, 246), (90, 140, 160)), m)
    # 縞
    band = Image.new("L", img.size, 0)
    ImageDraw.Draw(band).arc([4 * SS, 40 * SS, 124 * SS, 140 * SS], start=200, end=330, fill=255, width=int(6 * SS))
    fill_mask(img, multiply(band.rotate(-14, resample=Image.BICUBIC), m), WHITE, 0.55)
    gl = Image.new("L", img.size, 0)
    ImageDraw.Draw(gl).ellipse([32 * SS, 40 * SS, 64 * SS, 58 * SS], fill=255)
    fill_mask(img, blur(gl, 2), WHITE, 0.75)
    finish(img, "koishi")


def make_wound():
    """傷みの5段階（葉っぱのシルエット。0 = 元気 … 4 = 限界）。白〜灰で描いて染める。"""
    s = 128
    c = s / 2
    for stage in range(5):
        img = canvas(s, s)
        pts = leaf_points(c, c + 2, 100, 62, 0)
        lm = poly_mask((s, s), pts)
        # 欠け（段階が進むほど）
        bites = [(c + 34, c - 16, 16), (c - 34, c + 14, 17), (c + 26, c + 32, 14), (c - 22, c - 34, 13)]
        for i in range(max(0, stage - 1)):
            x, y, r = bites[i]
            lm = subtract(lm, mask_circle(s, cx=x, cy=y, r=r))
        fill_mask(img, grow(lm, 5), WHITE)
        fill_mask(img, grow(lm, 2.5), (60, 70, 70))
        tone = [(255, 255, 255), (238, 238, 238), (220, 220, 220), (200, 200, 200), (180, 180, 180)][stage]
        paste_masked(img, vgrad(img.size, None, None, [(0, WHITE), (1, tone)]), lm)
        vein = Image.new("L", img.size, 0)
        d = ImageDraw.Draw(vein)
        d.line([(c * SS, (c + 46) * SS), (c * SS, (c - 40) * SS)], fill=255, width=int(3 * SS))
        for y in (-18, 0, 18):
            d.line([(c * SS, (c + y + 10) * SS), ((c - 18) * SS, (c + y - 4) * SS)], fill=255, width=int(2.5 * SS))
            d.line([(c * SS, (c + y + 10) * SS), ((c + 18) * SS, (c + y - 4) * SS)], fill=255, width=int(2.5 * SS))
        fill_mask(img, multiply(vein, lm), (150, 150, 150), 0.7)
        # ひび（段階 2 以上）
        if stage >= 2:
            crack = Image.new("L", img.size, 0)
            d = ImageDraw.Draw(crack)
            lines = [[(c + 4, c - 30), (c + 12, c - 16), (c + 6, c - 4), (c + 16, c + 8)],
                     [(c - 8, c + 4), (c - 16, c + 18), (c - 10, c + 30)],
                     [(c + 2, c + 20), (c + 12, c + 34)]]
            for ln in lines[:stage - 1]:
                d.line([(x * SS, y * SS) for x, y in ln], fill=255, width=int(3.5 * SS), joint="curve")
            fill_mask(img, multiply(crack, lm), (70, 60, 60), 0.85)
        finish(img, f"wound_{stage}")


def make_nav():
    """下のナビのアイコン（白で描いて染める）。ホーム・育成・大会・葉っぱ・親木園。"""
    s = 128
    c = s / 2
    # 家
    img = canvas(s, s)
    m = poly_mask((s, s), [(c, 14), (c + 50, 58), (c + 40, 58), (c + 40, 108), (c - 40, 108), (c - 40, 58), (c - 50, 58)])
    door = Image.new("L", img.size, 0)
    ImageDraw.Draw(door).rounded_rectangle([(c - 12) * SS, 74 * SS, (c + 12) * SS, 108 * SS], radius=8 * SS, fill=255)
    fill_mask(img, subtract(m, door), WHITE)
    finish(img, "nav_home")
    # 育成（双葉）
    img = canvas(s, s)
    m = Image.new("L", img.size, 0)
    d = ImageDraw.Draw(m)
    d.line([(c * SS, 110 * SS), (c * SS, 62 * SS)], fill=255, width=int(9 * SS))
    d.rounded_rectangle([(c - 36) * SS, 104 * SS, (c + 36) * SS, 114 * SS], radius=5 * SS, fill=255)
    m = Image.fromarray(np.maximum(np.array(m), np.array(poly_mask((s, s), leaf_points(c - 22, 50, 50, 28, -60)))))
    m = Image.fromarray(np.maximum(np.array(m), np.array(poly_mask((s, s), leaf_points(c + 22, 44, 56, 30, 60)))))
    fill_mask(img, m, WHITE)
    finish(img, "nav_training")
    # 大会（トロフィー）
    img = canvas(s, s)
    m = Image.new("L", img.size, 0)
    d = ImageDraw.Draw(m)
    d.pieslice([(c - 34) * SS, -10 * SS, (c + 34) * SS, 76 * SS], 0, 180, fill=255)
    d.rectangle([(c - 34) * SS, 14 * SS, (c + 34) * SS, 34 * SS], fill=255)
    d.arc([(c - 54) * SS, 18 * SS, (c - 22) * SS, 54 * SS], 90, 270, fill=255, width=int(8 * SS))
    d.arc([(c + 22) * SS, 18 * SS, (c + 54) * SS, 54 * SS], 270, 90, fill=255, width=int(8 * SS))
    d.rectangle([(c - 7) * SS, 74 * SS, (c + 7) * SS, 96 * SS], fill=255)
    d.rounded_rectangle([(c - 30) * SS, 94 * SS, (c + 30) * SS, 112 * SS], radius=6 * SS, fill=255)
    fill_mask(img, m, WHITE)
    finish(img, "nav_tournament")
    # 葉っぱ
    img = canvas(s, s)
    m = poly_mask((s, s), leaf_points(c, c, 104, 66, 30))
    vein = Image.new("L", img.size, 0)
    a = math.radians(30)
    ImageDraw.Draw(vein).line([((c - math.sin(a) * 40) * SS, (c + math.cos(a) * 40) * SS), ((c + math.sin(a) * 30) * SS, (c - math.cos(a) * 30) * SS)], fill=255, width=int(6 * SS))
    fill_mask(img, subtract(m, vein), WHITE)
    finish(img, "nav_leaf")
    # 親木園（木）
    img = canvas(s, s)
    m = Image.new("L", img.size, 0)
    d = ImageDraw.Draw(m)
    for (x, y, r) in ((c, 44, 32), (c - 28, 60, 22), (c + 28, 60, 22), (c, 66, 24)):
        d.ellipse([(x - r) * SS, (y - r) * SS, (x + r) * SS, (y + r) * SS], fill=255)
    d.rounded_rectangle([(c - 8) * SS, 70 * SS, (c + 8) * SS, 114 * SS], radius=4 * SS, fill=255)
    fill_mask(img, m, WHITE)
    finish(img, "nav_tree")


# ------------------------------------------------------------
# 一覧
# ------------------------------------------------------------

def contact_sheet():
    files = sorted(f for f in os.listdir(OUT) if f.endswith(".png"))
    cell = 200
    cols = 8
    rows = (len(files) + cols - 1) // cols
    sheet = Image.new("RGBA", (cols * cell, rows * (cell + 24)), (120, 160, 120, 255))
    # 市松で透過が分かるように
    d = ImageDraw.Draw(sheet)
    for y in range(0, sheet.size[1], 20):
        for x in range(0, sheet.size[0], 20):
            if (x // 20 + y // 20) % 2 == 0:
                d.rectangle([x, y, x + 19, y + 19], fill=(140, 176, 140, 255))
    lf = ImageFont.truetype(FONT_BOLD, 14)
    for i, f in enumerate(files):
        im = Image.open(os.path.join(OUT, f)).convert("RGBA")
        im.thumbnail((cell - 16, cell - 16))
        x, y = (i % cols) * cell, (i // cols) * (cell + 24)
        sheet.alpha_composite(im, (x + (cell - im.size[0]) // 2, y + (cell - im.size[1]) // 2))
        d.text((x + 6, y + cell + 2), f[3:-4], font=lf, fill=(20, 30, 40, 255))
    os.makedirs(SHEET_DIR, exist_ok=True)
    sheet.save(os.path.join(SHEET_DIR, "ui_sheet.png"))


def main():
    make_rounded()
    make_card()
    make_glass()
    make_buttons()
    make_pill()
    make_tab()
    make_bubble()
    make_rank_slot()
    make_medals()
    make_furnace()
    make_clock()
    make_minimap_frame()
    make_laurel()
    make_logo()
    make_weather()
    make_risk()
    make_grades()
    make_koishi()
    make_wound()
    make_nav()
    # make_ui_wafu.py が書いた縁（和風の素材）を消さないように、既存の分に上書きで足す
    path = os.path.join(OUT, "ui_borders.json")
    borders = {}
    if os.path.exists(path):
        with open(path, encoding="utf-8") as fp:
            borders = json.load(fp)
    borders.update(BORDERS)
    with open(path, "w", encoding="utf-8") as fp:
        json.dump(borders, fp, ensure_ascii=False, indent=1, sort_keys=True)
    contact_sheet()
    print("ok", len(os.listdir(OUT)))


if __name__ == "__main__":
    main()
