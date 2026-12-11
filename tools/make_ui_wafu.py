"""
和風の UI 素材と、能力などのアイコンを描いて透過 PNG にする（2026-11-26 UI の和風化）。

- 和紙（タイル）・青海波（タイル。川の波の和柄）・麻の葉（タイル。2026-11-27）・すけるカード（金の二重線。2026-11-27）・筆の帯（見出しの下地。染めて使う）・判子（朱）・和風のカード
- アイコン: 主能力6・適性4・葉脈炉5・その他（疲れ・大会・予定・語り手・伸び）。丸いバッジに白い記号

特定の作品の意匠は写さず、一般的な和の意匠（和紙・青海波・筆・朱の判子）で作る。
描画の道具は make_ui_art.py のものを使う。

使い方: python -I tools/make_ui_wafu.py
出力: Assets/NagaRace/Art/Textures/UI/ui_<name>.png / UI/Icons/icon_<id>.png（＋一覧 ../shots/ui/wafu_sheet.png）
9スライスの縁は ui_borders.json に追記する（UiArtImporter が読む）。
"""
import json
import math
import os
import random
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import make_ui_art as base  # noqa: E402
from make_ui_art import (SS, NAVY, WHITE, canvas, mask_circle, mask_rrect, poly_mask, fill_mask, paste_masked,  # noqa: E402
                         vgrad, rgrad, grow, blur, subtract, multiply, vgrad_l, leaf_points, star_mask)

OUT = base.OUT
ICON_OUT = os.path.join(OUT, "Icons")
SHEET_DIR = base.SHEET_DIR
BORDERS = {}


def finish(img, name, border=None):
    w, h = img.size[0] // SS, img.size[1] // SS
    out = img.resize((w, h), Image.LANCZOS)
    out.save(os.path.join(OUT, f"ui_{name}.png"))
    if border is not None:
        BORDERS[name] = border
    return out


# ------------------------------------------------------------
# 和の地と飾り
# ------------------------------------------------------------

def wrap_blur(arr, px):
    """タイルのつなぎ目が出ないように、端を回り込ませてぼかす。"""
    # FFT の畳み込みは周期境界なので、そのままタイルになる
    h, w = arr.shape
    fy = np.fft.fftfreq(h)[:, None]
    fx = np.fft.fftfreq(w)[None, :]
    g = np.exp(-2 * (math.pi ** 2) * (px ** 2) * (fx ** 2 + fy ** 2))
    return np.real(np.fft.ifft2(np.fft.fft2(arr) * g))


def make_washi():
    """和紙（512px のタイル）。生成りの地に、ゆるいむらと細い繊維。そのままの色で使う。"""
    size = 512
    rnd = np.random.default_rng(7)
    base_col = np.array([248, 243, 230], np.float32)
    # 大きなむら
    blot = wrap_blur(rnd.normal(0, 1, (size, size)), 28)
    blot = blot / (np.abs(blot).max() + 1e-6)
    fine = wrap_blur(rnd.normal(0, 1, (size, size)), 1.2)
    fine = fine / (np.abs(fine).max() + 1e-6)
    lum = 1.0 + blot * 0.022 + fine * 0.012
    # 繊維（明るい筋と、ごく薄い暗い筋。端で回り込む）
    fib = Image.new("L", (size * 3, size * 3), 0)
    dark = Image.new("L", (size * 3, size * 3), 0)
    d = ImageDraw.Draw(fib)
    dd = ImageDraw.Draw(dark)
    random.seed(11)
    for i in range(260):
        x, y = random.uniform(0, size), random.uniform(0, size)
        a = random.uniform(0, math.pi * 2)
        length = random.uniform(14, 60)
        pts = []
        for k in range(8):
            t = k / 7
            a2 = a + math.sin(t * 3 + i) * 0.5
            pts.append((x + math.cos(a2) * length * t, y + math.sin(a2) * length * t))
        target = dd if i % 5 == 0 else d
        for ox in (0, size, size * 2):
            for oy in (0, size, size * 2):
                target.line([(px + ox, py + oy) for px, py in pts], fill=255 if i % 5 else 160, width=1)
    fib = np.array(fib, np.float32)[size:size * 2, size:size * 2] / 255.0
    dark = np.array(dark, np.float32)[size:size * 2, size:size * 2] / 255.0
    lum = lum + fib * 0.035 - dark * 0.03
    rgb = np.clip(base_col[None, None, :] * lum[..., None], 0, 255).astype(np.uint8)
    img = Image.fromarray(rgb, "RGB").convert("RGBA")
    img.save(os.path.join(OUT, "ui_washi.png"))


def make_seigaiha():
    """青海波（タイル。白い線だけ。染めて薄く重ねる）。R=48 で 96×48 の周期を 2周期分（192×96）。"""
    r = 48
    tw, th = r * 2 * 2, r * 2  # 横2周期・縦2周期
    s = SS
    big_w, big_h = tw + r * 4, th + r * 4
    m = Image.new("L", (big_w * s, big_h * s), 0)
    d = ImageDraw.Draw(m)
    rings = [1.0, 0.78, 0.56, 0.34]
    line = 3.2
    # 上の段から描き、下の段の扇で上を隠す
    row = 0
    y = -r
    while y < big_h + r:
        off = (r if row % 2 else 0)
        x = -r * 2 + off
        while x < big_w + r * 2:
            cx, cy = x, y
            d.ellipse([(cx - r) * s, (cy - r) * s, (cx + r) * s, (cy + r) * s], fill=0)
            for k in rings:
                rr = r * k
                d.ellipse([(cx - rr) * s, (cy - rr) * s, (cx + rr) * s, (cy + rr) * s], outline=255, width=int(line * s))
            x += r * 2
        y += r / 2
        row += 1
    # 周期の切り出し（描き始めの乱れを避けて中央付近）
    ox, oy = r * 2, r * 2
    crop = m.crop((ox * s, oy * s, (ox + tw) * s, (oy + th) * s)).resize((tw, th), Image.LANCZOS)
    img = Image.new("RGBA", (tw, th), (255, 255, 255, 0))
    img.putalpha(crop)
    img.save(os.path.join(OUT, "ui_seigaiha.png"))


def make_brush_band():
    """
    筆の帯（見出しの下地）。白で描いて染める。9スライスで横に伸ばす。
    文字が乗る中央はべた塗り（読みやすさ優先）。かすれは左右の端（スライスの縁）と、上下のふちの細い欠けだけ。
    """
    w, h = 512, 96
    img = canvas(w, h)
    rnd = random.Random(5)
    m = Image.new("L", img.size, 0)
    d = ImageDraw.Draw(m)
    # 本体: 上下のふちが少し波打つ太い帯（高さの 9 割）
    top, bot = [], []
    for i in range(0, 161):
        t = i / 160
        x = 18 + t * (w - 40)
        wob_t = math.sin(t * 11.0) * 1.6 + math.sin(t * 29.0 + 1) * 0.9
        wob_b = math.sin(t * 13.0 + 2) * 1.6 + math.sin(t * 31.0) * 0.9
        # 入りは丸く太く、抜けは細くはらう
        taper = min(1.0, t / 0.05) * (1.0 - max(0.0, (t - 0.9) / 0.1) * 0.55)
        half = 42 * (0.6 + 0.4 * taper)
        top.append((x * SS, (h / 2 - half + wob_t) * SS))
        bot.append((x * SS, (h / 2 + half * 0.94 + wob_b) * SS))
    d.polygon(top + bot[::-1], fill=255)
    d.ellipse([10 * SS, (h / 2 - 40) * SS, 70 * SS, (h / 2 + 40) * SS], fill=255)
    m = m.filter(ImageFilter.GaussianBlur(0.7 * SS))
    # かすれ: 左右の端（x < 90, x > w - 100）だけに横筋を抜く
    streak = Image.new("L", img.size, 0)
    sd = ImageDraw.Draw(streak)
    for i in range(40):
        y = rnd.uniform(h / 2 - 40, h / 2 + 40)
        if rnd.random() < 0.5:
            x0, x1 = rnd.uniform(0, 30), rnd.uniform(40, 88)
        else:
            x0, x1 = rnd.uniform(w - 96, w - 60), rnd.uniform(w - 30, w)
        sd.line([(x0 * SS, y * SS), (x1 * SS, (y + rnd.uniform(-1.2, 1.2)) * SS)], fill=255, width=int(rnd.uniform(1.0, 2.4) * SS))
    # 上下のふちの細い欠け（中央も含めて、ふちから 6px 以内だけ）
    for i in range(36):
        edge_top = rnd.random() < 0.5
        y = (h / 2 - 40 + rnd.uniform(0, 5)) if edge_top else (h / 2 + 38 - rnd.uniform(0, 5))
        x0 = rnd.uniform(20, w - 60)
        sd.line([(x0 * SS, y * SS), ((x0 + rnd.uniform(20, 90)) * SS, y * SS)], fill=255, width=int(rnd.uniform(1.0, 2.0) * SS))
    m = subtract(m, streak)
    # 濃淡（墨だまりのむら。色だけで、透明にはしない）
    tone = vgrad(img.size, None, None, [(0, (232, 232, 232)), (0.35, (255, 255, 255)), (0.7, (248, 248, 248)), (1, (222, 222, 222))])
    paste_masked(img, tone, m)
    finish(img, "brush_band", (96, 0, 104, 0))


def make_hanko():
    """朱の判子（四角。ふちが少し欠け、かすれがある）。文字は Unity で入れる。そのままの色で使う。"""
    s = 128
    img = canvas(s, s)
    rnd = random.Random(3)
    m = mask_rrect(s, s, 16, 6)
    inner = subtract(mask_rrect(s, s, 12, 14), mask_rrect(s, s, 10, 18))
    # 欠け
    holes = Image.new("L", img.size, 0)
    hd = ImageDraw.Draw(holes)
    for i in range(70):
        x, y = rnd.uniform(0, s), rnd.uniform(0, s)
        near = min(x, y, s - x, s - y)
        r = rnd.uniform(0.6, 2.6) if near > 14 else rnd.uniform(1.0, 4.0)
        if near > 14 and rnd.random() < 0.6:
            continue
        hd.ellipse([(x - r) * SS, (y - r) * SS, (x + r) * SS, (y + r) * SS], fill=255)
    body = subtract(m, holes)
    col = rgrad(img.size, (40 * SS, 36 * SS), 130 * SS, (222, 74, 52), (178, 38, 30))
    paste_masked(img, col, body)
    # 内側の細い枠（白く抜く）
    fill_mask(img, multiply(inner, body), (255, 236, 220), 0.85)
    finish(img, "hanko")


def make_card_wafu():
    """和風のカード（和紙色の地に、内側の細い二重線）。そのままの色で使う。9スライス。"""
    w = h = 128
    img = canvas(w, h)
    m = mask_rrect(w, h, 22, 2)
    g = vgrad(img.size, None, None, [(0, (255, 252, 243)), (1, (248, 242, 226))])
    paste_masked(img, g, m)
    rim = subtract(m, mask_rrect(w, h, 20, 4))
    fill_mask(img, rim, (196, 170, 120), 0.9)
    line1 = subtract(mask_rrect(w, h, 15, 9), mask_rrect(w, h, 14, 10.5))
    fill_mask(img, line1, (205, 170, 110), 0.75)
    finish(img, "card_wafu", (34, 34, 34, 34))


def make_asanoha():
    """麻の葉（タイル。白い線だけ。染めて薄く重ねる。見出しの帯・背景の斜めの帯に使う）。
    正三角形の格子に、各三角形の頂点から重心への線を足す。縦の周期は整数にそろえるため、ごくわずかに縦へ伸ばす。"""
    side = 64
    hh = 111  # side * sqrt(3) = 110.85 を整数に
    tw, th = side * 2, hh * 2
    s = SS
    big_w, big_h = tw * 3, th * 3
    m = Image.new("L", (big_w * s, big_h * s), 0)
    d = ImageDraw.Draw(m)
    line = 2.2

    def seg(a, b, w):
        d.line([(a[0] * s, a[1] * s), (b[0] * s, b[1] * s)], fill=255, width=int(w * s))

    rows = int(big_h / (hh / 2)) + 2
    cols = int(big_w / side) + 2
    for j in range(-1, rows):
        y = j * hh / 2
        for i in range(-1, cols):
            x = i * side + (side / 2 if j % 2 else 0)
            for tri in (((x, y), (x + side, y), (x + side / 2, y + hh / 2)),
                        ((x + side / 2, y + hh / 2), (x + side, y), (x + side * 1.5, y + hh / 2))):
                cx = sum(p[0] for p in tri) / 3
                cy = sum(p[1] for p in tri) / 3
                for k in range(3):
                    seg(tri[k], tri[(k + 1) % 3], line)
                    seg(tri[k], (cx, cy), line * 0.7)
    crop = m.crop((tw * s, th * s, tw * 2 * s, th * 2 * s)).resize((tw, th), Image.LANCZOS)
    img = Image.new("RGBA", (tw, th), (255, 255, 255, 0))
    img.putalpha(crop)
    img.save(os.path.join(OUT, "ui_asanoha.png"))


def make_card_glass():
    """
    すけるカード（後ろの 3D がうっすら見える生成りの板に、金の二重線）。そのままの色で使う。9スライス。
    角は小さめの丸み（札・額縁のような、きりっとした形）。
    """
    w = h = 128
    img = canvas(w, h)
    m = mask_rrect(w, h, 12, 2)
    g = vgrad(img.size, None, None, [(0, (255, 253, 246)), (1, (247, 241, 226))])
    paste_masked(img, g, m, 0.86)
    # 外の金の線（上が明るい）
    rim = subtract(m, mask_rrect(w, h, 10, 4.2))
    gold = vgrad(img.size, None, None, [(0, (236, 206, 128)), (0.5, (205, 160, 70)), (1, (176, 128, 52))])
    paste_masked(img, gold, rim, 1.0)
    # 内の細い金の線
    inner = subtract(mask_rrect(w, h, 7, 8.5), mask_rrect(w, h, 6, 9.8))
    paste_masked(img, gold, inner, 0.8)
    finish(img, "card_glass", (30, 30, 30, 30))


# ------------------------------------------------------------
# アイコン（丸いバッジに白い記号）
# ------------------------------------------------------------

def badge(hi, lo):
    """丸いバッジの地（白い縁・紺の細い縁・上が明るい色）。記号は呼び出し側で白く重ねる。"""
    s = 128
    img = canvas(s, s)
    c = s / 2
    disc = mask_circle(s, cx=c, cy=c, r=52)
    fill_mask(img, grow(disc, 6), WHITE)
    fill_mask(img, grow(disc, 2.6), NAVY)
    paste_masked(img, rgrad(img.size, ((c - 14) * SS, (c - 20) * SS), 70 * SS, hi, lo), disc)
    # 上のつや
    gl = Image.new("L", img.size, 0)
    ImageDraw.Draw(gl).ellipse([(c - 38) * SS, (c - 48) * SS, (c + 38) * SS, (c - 6) * SS], fill=255)
    fill_mask(img, multiply(blur(gl, 2), vgrad_l(img.size, 0.9, 0.0)), WHITE, 0.28)
    return img, s, c


def glyph(img, m, shadow=True):
    if shadow:
        fill_mask(img, blur(grow(m, 1.5), 1.2), (10, 30, 50), 0.35)
    fill_mask(img, m, WHITE)


def new_mask(s):
    m = Image.new("L", (s * SS, s * SS), 0)
    return m, ImageDraw.Draw(m)


def P(x, y):
    return (x * SS, y * SS)


def wave_path(x0, x1, y, amp, n, steps=60):
    pts = []
    for i in range(steps + 1):
        t = i / steps
        pts.append(P(x0 + (x1 - x0) * t, y + math.sin(t * math.pi * 2 * n) * amp))
    return pts


def save_icon(img, name):
    os.makedirs(ICON_OUT, exist_ok=True)
    w, h = img.size[0] // SS, img.size[1] // SS
    img.resize((w, h), Image.LANCZOS).save(os.path.join(ICON_OUT, f"icon_{name}.png"))


def icon_flow_speed():
    img, s, c = badge((140, 210, 255), (30, 110, 210))
    m, d = new_mask(s)
    for y in (c - 14, c + 6):
        d.line(wave_path(c - 36, c + 18, y, 5, 1.5), fill=255, width=int(7 * SS), joint="curve")
    d.polygon([P(c + 18, c - 24), P(c + 40, c - 4), P(c + 18, c + 16)], fill=255)
    d.line(wave_path(c - 30, c + 10, c + 26, 4, 1.5), fill=255, width=int(6 * SS), joint="curve")
    glyph(img, m)
    save_icon(img, "stats_flowspeed")


def icon_acceleration():
    img, s, c = badge((255, 200, 120), (230, 100, 30))
    m, d = new_mask(s)
    for dx in (-14, 12):
        d.line([P(c + dx - 12, c - 24), P(c + dx + 10, c), P(c + dx - 12, c + 24)], fill=255, width=int(10 * SS), joint="curve")
    glyph(img, m)
    save_icon(img, "stats_acceleration")


def icon_buoyancy():
    img, s, c = badge((150, 236, 236), (30, 160, 170))
    m, d = new_mask(s)
    d.line(wave_path(c - 36, c + 36, c + 24, 4, 2), fill=255, width=int(6 * SS), joint="curve")
    # 浮かぶ葉の舟
    boat = poly_mask((s, s), [(c - 30, c + 4), (c + 30, c + 4), (c + 20, c + 14), (c - 20, c + 14)])
    m = Image.fromarray(np.maximum(np.array(m), np.array(boat)))
    d = ImageDraw.Draw(m)
    d.line([P(c, c - 2), P(c, c - 34)], fill=255, width=int(7 * SS))
    d.polygon([P(c - 13, c - 22), P(c, c - 38), P(c + 13, c - 22)], fill=255)
    glyph(img, m)
    save_icon(img, "stats_buoyancy")


def icon_stability():
    img, s, c = badge((170, 236, 150), (50, 160, 80))
    m, d = new_mask(s)
    d.polygon([P(c, c - 6), P(c + 16, c + 26), P(c - 16, c + 26)], fill=255)
    d.rounded_rectangle([P(c - 38, c - 16), P(c + 38, c - 8)], radius=4 * SS, fill=255)
    for x in (c - 30, c + 30):
        d.ellipse([P(x - 8, c - 34), P(x + 8, c - 18)], fill=255)
    d.rounded_rectangle([P(c - 26, c + 24), P(c + 26, c + 32)], radius=3 * SS, fill=255)
    glyph(img, m)
    save_icon(img, "stats_stability")


def icon_toughness():
    img, s, c = badge((236, 196, 150), (160, 100, 50))
    sh = [(c, c - 36), (c + 30, c - 26), (c + 28, c + 6), (c + 16, c + 26), (c, c + 38), (c - 16, c + 26), (c - 28, c + 6), (c - 30, c - 26)]
    m = poly_mask((s, s), sh)
    inner = poly_mask((s, s), [(x * 0.62 + c * 0.38, y * 0.62 + c * 0.38) for x, y in sh])
    m2 = subtract(m, subtract(inner, poly_mask((s, s), [(c - 3, c - 26), (c + 3, c - 26), (c + 3, c + 28), (c - 3, c + 28)])))
    glyph(img, m2)
    save_icon(img, "stats_toughness")


def icon_judgement():
    img, s, c = badge((216, 186, 255), (120, 70, 200))
    m, d = new_mask(s)
    eye = poly_mask((s, s), [(c - 38 + i * 76 / 40, c - math.sin(i / 40 * math.pi) * 22) for i in range(41)] +
                    [(c + 38 - i * 76 / 40, c + math.sin(i / 40 * math.pi) * 22) for i in range(41)])
    iris = mask_circle(s, cx=c, cy=c, r=14)
    pupil = mask_circle(s, cx=c, cy=c, r=6)
    ring = subtract(eye, grow(iris, 3))
    m = Image.fromarray(np.maximum(np.array(ring), np.array(subtract(iris, pupil))))
    glyph(img, m)
    save_icon(img, "stats_judgement")


def icon_rapid():
    img, s, c = badge((140, 190, 255), (30, 70, 170))
    m, d = new_mask(s)
    for i, y in enumerate((c - 18, c, c + 18)):
        pts = []
        for k in range(7):
            pts.append(P(c - 36 + k * 12, y + (-8 if k % 2 else 6)))
        d.line(pts, fill=255, width=int(6 * SS), joint="curve")
    glyph(img, m)
    save_icon(img, "affinity_rapid")


def icon_whirlpool():
    img, s, c = badge((150, 220, 250), (30, 120, 190))
    m, d = new_mask(s)
    pts = []
    for i in range(160):
        t = i / 159
        a = t * math.pi * 4.2
        r = 4 + t * 34
        pts.append(P(c + math.cos(a) * r, c + math.sin(a) * r))
    d.line(pts, fill=255, width=int(7 * SS), joint="curve")
    glyph(img, m)
    save_icon(img, "affinity_whirlpool")


def icon_narrow():
    img, s, c = badge((200, 210, 220), (90, 110, 130))
    m, d = new_mask(s)
    d.polygon([P(c - 40, c + 30), P(c - 30, c - 20), P(c - 14, c - 26), P(c - 10, c + 30)], fill=255)
    d.polygon([P(c + 40, c + 30), P(c + 32, c - 14), P(c + 14, c - 28), P(c + 10, c + 30)], fill=255)
    d.line([P(c, c + 26), P(c, c - 16)], fill=255, width=int(5 * SS))
    d.polygon([P(c - 8, c - 10), P(c, c - 24), P(c + 8, c - 10)], fill=255)
    glyph(img, m)
    save_icon(img, "affinity_narrow")


def icon_deep():
    img, s, c = badge((120, 150, 230), (30, 40, 130))
    m, d = new_mask(s)
    drop = [(c + math.sin(t) * 22 * (1 - math.cos(t)) * 0.9, c - 30 + (1 - math.cos(t)) * 30) for t in np.linspace(0, math.pi * 2, 80)]
    dm = poly_mask((s, s), drop)
    m = Image.fromarray(np.maximum(np.array(m), np.array(dm)))
    d = ImageDraw.Draw(m)
    d.line(wave_path(c - 18, c + 18, c + 8, 3, 1.5), fill=0, width=int(4 * SS), joint="curve")
    glyph(img, m)
    save_icon(img, "affinity_deep")


def flame_mask(s, cx, cy, h):
    pts = []
    for i in range(80):
        t = i / 79 * math.pi * 2
        x = math.sin(t) * (0.5 - 0.5 * math.cos(t)) * 0.75
        y = -math.cos(t) * 0.5
        y = y - (0.25 * (1 - abs(math.sin(t))) if math.cos(t) > 0 else 0)
        pts.append((cx + x * h, cy + y * h))
    return poly_mask((s, s), pts)


def icon_furnace_output():
    img, s, c = badge((255, 180, 120), (210, 60, 30))
    m = base.flame_leaf_mask((s, s), c, c + 16, 64)
    glyph(img, m)
    save_icon(img, "furnace_output")


def icon_furnace_startup():
    img, s, c = badge((255, 220, 120), (220, 120, 20))
    m = poly_mask((s, s), [(c + 6, c - 38), (c - 22, c + 6), (c - 2, c + 6), (c - 10, c + 38), (c + 22, c - 8), (c + 2, c - 8)])
    glyph(img, m)
    save_icon(img, "furnace_startup")


def icon_furnace_critical():
    img, s, c = badge((255, 170, 170), (200, 40, 60))
    m, d = new_mask(s)
    d.rounded_rectangle([P(c - 8, c - 38), P(c + 8, c + 14)], radius=8 * SS, fill=255)
    d.ellipse([P(c - 16, c + 6), P(c + 16, c + 38)], fill=255)
    for y in (c - 24, c - 12, c):
        d.line([P(c + 12, y), P(c + 22, y)], fill=255, width=int(4 * SS))
    hole = Image.new("L", m.size, 0)
    ImageDraw.Draw(hole).rounded_rectangle([P(c - 3, c - 30), P(c + 3, c + 12)], radius=3 * SS, fill=255)
    glyph(img, subtract(m, hole))
    save_icon(img, "furnace_criticalduration")


def icon_furnace_cooling():
    img, s, c = badge((170, 230, 255), (40, 140, 210))
    m, d = new_mask(s)
    for k in range(3):
        a = k * math.pi / 3
        dx, dy = math.cos(a) * 36, math.sin(a) * 36
        d.line([P(c - dx, c - dy), P(c + dx, c + dy)], fill=255, width=int(6 * SS))
        for sgn in (-1, 1):
            bx, by = c + sgn * dx * 0.6, c + sgn * dy * 0.6
            for b in (-1, 1):
                a2 = a + b * math.pi / 4
                d.line([P(bx, by), P(bx + sgn * math.cos(a2) * 12, by + sgn * math.sin(a2) * 12)], fill=255, width=int(5 * SS))
    glyph(img, m)
    save_icon(img, "furnace_cooling")


def icon_furnace_durability():
    img, s, c = badge((210, 200, 190), (120, 100, 90))
    pts = []
    for i in range(240):
        a = i / 240 * math.pi * 2
        r = 34 if (math.cos(a * 8) > 0.2) else 26
        pts.append((c + math.cos(a) * r, c + math.sin(a) * r))
    m = poly_mask((s, s), pts)
    m = blur(m, 0.6).point(lambda v: 255 if v > 128 else 0)
    glyph(img, subtract(m, mask_circle(s, cx=c, cy=c, r=12)))
    save_icon(img, "furnace_durability")


def icon_fatigue():
    img, s, c = badge((180, 220, 250), (70, 130, 200))
    drop = [(c + math.sin(t) * 24 * (1 - math.cos(t)) * 0.9, c - 34 + (1 - math.cos(t)) * 33) for t in np.linspace(0, math.pi * 2, 80)]
    m = poly_mask((s, s), drop)
    hl = Image.new("L", m.size, 0)
    ImageDraw.Draw(hl).ellipse([P(c - 14, c + 6), P(c - 4, c + 20)], fill=255)
    glyph(img, subtract(m, hl))
    save_icon(img, "fatigue")


def icon_race():
    img, s, c = badge((255, 210, 140), (220, 110, 40))
    m, d = new_mask(s)
    d.line([P(c - 22, c + 38), P(c - 22, c - 36)], fill=255, width=int(6 * SS))
    flag = poly_mask((s, s), [(c - 20, c - 36), (c + 32, c - 22), (c - 20, c - 6)])
    m = Image.fromarray(np.maximum(np.array(m), np.array(flag)))
    glyph(img, m)
    save_icon(img, "race")


def icon_calendar():
    img, s, c = badge((170, 230, 170), (50, 140, 80))
    m, d = new_mask(s)
    d.rounded_rectangle([P(c - 32, c - 26), P(c + 32, c + 34)], radius=8 * SS, fill=255)
    hole = Image.new("L", m.size, 0)
    hd = ImageDraw.Draw(hole)
    hd.rectangle([P(c - 26, c - 10), P(c + 26, c + 28)], fill=255)
    m = subtract(m, hole)
    d = ImageDraw.Draw(m)
    for i in range(3):
        for j in range(2):
            x, y = c - 18 + i * 18, c + 2 + j * 14
            d.rounded_rectangle([P(x - 5, y - 4), P(x + 5, y + 6)], radius=2 * SS, fill=255)
    for x in (c - 16, c + 16):
        d.rounded_rectangle([P(x - 4, c - 36), P(x + 4, c - 18)], radius=3 * SS, fill=255)
    glyph(img, m)
    save_icon(img, "calendar")


def icon_narrator():
    img, s, c = badge((255, 236, 170), (220, 160, 50))
    m, d = new_mask(s)
    d.rounded_rectangle([P(c - 34, c - 28), P(c + 34, c + 16)], radius=16 * SS, fill=255)
    d.polygon([P(c - 16, c + 10), P(c - 24, c + 34), P(c + 4, c + 12)], fill=255)
    dots = Image.new("L", m.size, 0)
    dd = ImageDraw.Draw(dots)
    for x in (c - 16, c, c + 16):
        dd.ellipse([P(x - 5, c - 11), P(x + 5, c - 1)], fill=255)
    glyph(img, subtract(m, dots))
    save_icon(img, "narrator")


def icon_growth():
    img, s, c = badge((255, 230, 140), (230, 140, 30))
    m = star_mask((s, s), c, c + 2, 36)
    glyph(img, m)
    save_icon(img, "growth")


def icon_heal():
    img, s, c = badge((170, 236, 190), (40, 160, 100))
    m, d = new_mask(s)
    d.rounded_rectangle([P(c - 9, c - 30), P(c + 9, c + 30)], radius=5 * SS, fill=255)
    d.rounded_rectangle([P(c - 30, c - 9), P(c + 30, c + 9)], radius=5 * SS, fill=255)
    glyph(img, m)
    save_icon(img, "heal")


# ------------------------------------------------------------

def sheet():
    files = [os.path.join(OUT, f"ui_{n}.png") for n in ("washi", "seigaiha", "brush_band", "hanko", "card_wafu", "asanoha", "card_glass")]
    files += [os.path.join(ICON_OUT, f) for f in sorted(os.listdir(ICON_OUT)) if f.endswith(".png")]
    cell = 180
    cols = 7
    rows = (len(files) + cols - 1) // cols
    img = Image.new("RGBA", (cols * cell, rows * (cell + 20)), (120, 150, 130, 255))
    d = ImageDraw.Draw(img)
    for i, f in enumerate(files):
        im = Image.open(f).convert("RGBA")
        if "seigaiha" in f or "brush_band" in f or "asanoha" in f or "card_glass" in f:
            bg = Image.new("RGBA", im.size, (40, 90, 140, 255))
            bg.alpha_composite(im)
            im = bg
        im.thumbnail((cell - 16, cell - 16))
        x, y = (i % cols) * cell, (i // cols) * (cell + 20)
        img.alpha_composite(im, (x + (cell - im.size[0]) // 2, y + (cell - im.size[1]) // 2))
        d.text((x + 6, y + cell), os.path.basename(f)[:-4], fill=(10, 20, 30, 255))
    os.makedirs(SHEET_DIR, exist_ok=True)
    img.save(os.path.join(SHEET_DIR, "wafu_sheet.png"))


def main():
    make_washi()
    make_seigaiha()
    make_brush_band()
    make_hanko()
    make_card_wafu()
    make_asanoha()
    make_card_glass()
    for f in (icon_flow_speed, icon_acceleration, icon_buoyancy, icon_stability, icon_toughness, icon_judgement,
              icon_rapid, icon_whirlpool, icon_narrow, icon_deep,
              icon_furnace_output, icon_furnace_startup, icon_furnace_critical, icon_furnace_cooling, icon_furnace_durability,
              icon_fatigue, icon_race, icon_calendar, icon_narrator, icon_growth, icon_heal):
        f()
    path = os.path.join(OUT, "ui_borders.json")
    borders = {}
    if os.path.exists(path):
        with open(path, encoding="utf-8") as fp:
            borders = json.load(fp)
    borders.update(BORDERS)
    with open(path, "w", encoding="utf-8") as fp:
        json.dump(borders, fp, ensure_ascii=False, indent=1, sort_keys=True)
    sheet()
    print("ok")


if __name__ == "__main__":
    main()
