"""
キャラクターの表情（顔）テクスチャを作る。

体（3Dモデル）は顔なしで作り、顔はこのテクスチャを体の表面に重ねて表情ごとに切り替える。
元の設定画（art_reference/tripo/<id>/front.png）の顔に合わせ、
- かわいい葉っぱ: 黒目＋白いハイライト、D字の口、ほっぺ
- 悪葉っぱ: つり目・光る瞳・キバ など
をキャラごとの設定（STYLES）で描き分ける。

使い方: python -I Tools/make_face_atlas.py
出力:
  art_reference/faces/<id>_atlas.png    4×4 マス（1マス 512px、透過）。並びは EXPRESSIONS の順
  art_reference/faces/<id>_preview.png  確認用（キャラの地の色の上に重ね、表情名を付けたもの）
"""
import math
import os

from PIL import Image, ImageDraw, ImageFilter, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.join(HERE, "..")
OUT = os.path.join(PROJECT, "art_reference", "faces")
FONT = os.path.join(PROJECT, "Assets", "NagaRace", "Art", "Fonts", "MPLUSRounded1c-Bold.ttf")

CELL = 512  # 出力の1マス
SS = 2  # なめらかにするため、2倍で描いてから縮める
GRID = 4

# ---------------------------------------------------------------------------
# 表情（並び順 = アトラスのマス番号。Unity 側の enum もこの順に合わせる）
#   eyes : open / sparkle / closed_happy / closed_line / squeeze / swirl / surprised / heart / teary
#   lid  : None（キャラの既定）/ none / angry / sad / half / calm
#   mouth: open_smile / big_open / small_smile / flat / wavy / o / frown / grit / omega / smirk / tiny
#   brows: None（キャラの既定）/ none / angry / sad / up
#   extras: sweat / sparkles / zz / tears / anger / gloom / blush_strong
# ---------------------------------------------------------------------------
EXPRESSIONS = [
    ("normal", "ふつう", dict(eyes="open", mouth="open_smile")),
    ("blink", "まばたき", dict(eyes="closed_line", mouth="open_smile")),
    ("excited", "わくわく", dict(eyes="sparkle", mouth="big_open", extras=["sparkles"])),
    ("determined", "キリッ（炉の始動）", dict(eyes="open", lid="angry", mouth="smirk", brows="angry")),
    ("desperate", "必死（OVER FLOW）", dict(eyes="open", lid="angry", mouth="grit", brows="angry", extras=["sweat", "sweat2"])),
    ("surprised", "びっくり（岩・渦）", dict(eyes="surprised", lid="none", mouth="o", brows="up")),
    ("hurt", "いたた（ダメージ）", dict(eyes="squeeze", mouth="wavy", extras=["sweat"])),
    ("battered", "ボロボロ（重い傷み）", dict(eyes="swirl", mouth="wavy", extras=["gloom"])),
    ("joy", "にっこり（1着・ゴール）", dict(eyes="closed_happy", mouth="big_open", extras=["sparkles", "blush_strong"])),
    ("sad", "しょんぼり（負け）", dict(eyes="open", lid="sad", mouth="frown", brows="sad")),
    ("cry", "くやし泣き", dict(eyes="teary", lid="sad", mouth="wavy", brows="sad", extras=["tears"])),
    ("tired", "ぐったり（疲れ）", dict(eyes="open", lid="half", mouth="flat", extras=["sweat"])),
    ("sleepy", "ねむい（ホーム）", dict(eyes="closed_line", mouth="o_small", extras=["zz"])),
    ("smug", "どや", dict(eyes="open", lid="half", mouth="smirk", brows="up", extras=["blush_strong"])),
    ("angry", "むっ（くやしい）", dict(eyes="open", lid="angry", mouth="frown", brows="angry", extras=["anger"])),
    ("love", "うっとり（なでる）", dict(eyes="heart", lid="none", mouth="small_smile", extras=["blush_strong"])),
]

# ---------------------------------------------------------------------------
# キャラごとの顔の描き方（元の設定画から色を拾ったもの）
# ---------------------------------------------------------------------------
CUTE_EYE = (48, 28, 20)
STYLES = {
    "akane": dict(name="アカネ", skin=(250, 214, 172), blush=(242, 112, 108), eye=CUTE_EYE),
    "ichousuke": dict(name="イチョウ助", skin=(252, 222, 110), blush=(240, 130, 100), eye=CUTE_EYE),
    "hasumaru": dict(name="ハスまる", skin=(216, 236, 192), blush=(150, 226, 182), eye=CUTE_EYE),
    "sakurai": dict(name="サクライ", skin=(250, 204, 214), blush=(246, 122, 142), eye=CUTE_EYE),
    "donguri": dict(name="ドングリ", skin=(242, 208, 152), blush=(242, 140, 120), eye=CUTE_EYE),
    # 悪葉っぱ: 黒い縁のつり目に赤く光る瞳、太い眉、キバ
    "warumomiji": dict(
        name="ワルモミジ", skin=(222, 104, 104), blush=(250, 120, 130), eye=(28, 14, 14),
        iris=(205, 24, 20), glow=(255, 96, 50), lid="angry", brows="angry_thick", fangs=True,
        eye_size=(46, 44)),
    # 悪葉っぱ: 半目のつり目に紫に光る瞳、口はほぼ出さない
    "kurogashi": dict(
        name="クロガシ", skin=(118, 76, 140), blush=None, eye=(32, 10, 42),
        iris=(206, 96, 236), glow=(255, 160, 255), lid="angry_half", mouth_default="tiny",
        eye_size=(52, 46)),
    # ボス: 紫の瞳にまつげ、落ち着いた半目、口は小さな ω
    "matsuouji_hashou": dict(
        name="まつおうじ葉しょう", skin=(180, 112, 180), blush=(236, 112, 176), eye=(42, 14, 46),
        iris=(150, 50, 140), glow=(230, 120, 220), lid="calm", lashes=True, mouth_default="omega",
        eye_size=(42, 50)),
}

EYE_Y = 222
EYE_DX = 104
MOUTH_Y = 330
CHEEK_DX = 168
CHEEK_Y = 318
WHITE = (255, 255, 255, 255)
TRANSPARENT = (0, 0, 0, 0)


def s(v):
    return int(round(v * SS))


def box(cx, cy, rx, ry):
    return [s(cx - rx), s(cy - ry), s(cx + rx), s(cy + ry)]


def rgba(c, a=255):
    return (c[0], c[1], c[2], a)


def darker(c, k):
    return tuple(int(v * k) for v in c[:3])


def new_layer():
    return Image.new("RGBA", (s(CELL), s(CELL)), TRANSPARENT)


def thick_line(draw, pts, color, width):
    pts = [(s(x), s(y)) for x, y in pts]
    draw.line(pts, fill=color, width=s(width), joint="curve")
    r = s(width) / 2
    for x, y in (pts[0], pts[-1]):
        draw.ellipse([x - r, y - r, x + r, y + r], fill=color)


# ---------------------------------------------------------------------------
# 目
# ---------------------------------------------------------------------------
def lid_line(lid, cx, cy, rx, ry, side):
    """まぶたの線（この線より上を消す）。side: -1 = 左目, +1 = 右目。内側（顔の中心側）は -side。"""
    inner_x = cx - side * rx * 1.3
    outer_x = cx + side * rx * 1.3
    if lid == "angry":
        return (inner_x, cy - ry * 0.05), (outer_x, cy - ry * 0.8)
    if lid == "angry_half":
        return (inner_x, cy + ry * 0.05), (outer_x, cy - ry * 0.45)
    if lid == "sad":
        return (inner_x, cy - ry * 0.85), (outer_x, cy - ry * 0.25)
    if lid == "half":
        return (inner_x, cy - ry * 0.05), (outer_x, cy - ry * 0.05)
    if lid == "calm":
        return (inner_x, cy - ry * 0.55), (outer_x, cy - ry * 0.7)
    return None


def cut_above(layer, line):
    (x0, y0), (x1, y1) = line
    # 線を左右に延ばしてから、その上側を透明にする
    if x1 < x0:
        (x0, y0), (x1, y1) = (x1, y1), (x0, y0)
    k = (y1 - y0) / (x1 - x0)
    left_y = y0 - k * (x0 + 50)
    right_y = y1 + k * (CELL + 50 - x1)
    poly = [(-50, left_y), (CELL + 50, right_y), (CELL + 50, -50), (-50, -50)]
    ImageDraw.Draw(layer).polygon([(s(x), s(y)) for x, y in poly], fill=TRANSPARENT)


def draw_iris_eye(layer, st, cx, cy, rx, ry, highlight=1.0):
    d = ImageDraw.Draw(layer)
    if "iris" in st:
        # 悪葉っぱ: 黒い縁 → 光る瞳 → 細い瞳孔
        d.ellipse(box(cx, cy, rx, ry), fill=rgba(st["eye"]))
        d.ellipse(box(cx, cy + ry * 0.08, rx * 0.72, ry * 0.74), fill=rgba(st["iris"]))
        d.ellipse(box(cx, cy + ry * 0.22, rx * 0.5, ry * 0.42), fill=rgba(st["glow"]))
        d.ellipse(box(cx, cy + ry * 0.12, rx * 0.16, ry * 0.42), fill=rgba(st["eye"]))
        d.ellipse(box(cx + rx * 0.3, cy - ry * 0.32, rx * 0.17 * highlight, rx * 0.17 * highlight), fill=WHITE)
    else:
        # かわいい葉っぱ: こげ茶の黒目に、下側を少し明るく、右上に白いハイライト
        d.ellipse(box(cx, cy, rx, ry), fill=rgba(st["eye"]))
        # 半透明の色は重ねて塗る（直接描くと下の黒目ごと透けてしまうため）
        shade = new_layer()
        ImageDraw.Draw(shade).ellipse(box(cx, cy + ry * 0.5, rx * 0.5, ry * 0.28), fill=(130, 78, 56, 120))
        mask = Image.new("L", layer.size, 0)
        ImageDraw.Draw(mask).ellipse(box(cx, cy, rx, ry), fill=255)
        shade.putalpha(Image.composite(shade.getchannel("A"), mask, mask))
        layer.alpha_composite(shade)
        d = ImageDraw.Draw(layer)
        d.ellipse(box(cx + rx * 0.28, cy - ry * 0.38, rx * 0.3 * highlight, rx * 0.3 * highlight), fill=WHITE)
        d.ellipse(box(cx - rx * 0.35, cy + ry * 0.32, rx * 0.12 * highlight, rx * 0.12 * highlight), fill=(255, 255, 255, 200))


def draw_eye(base, st, cx, cy, side, kind, lid):
    rx, ry = st.get("eye_size", (40, 54))
    color = rgba(st["eye"])
    layer = new_layer()
    d = ImageDraw.Draw(layer)

    if kind in ("open", "sparkle", "teary"):
        draw_iris_eye(layer, st, cx, cy, rx, ry, 1.35 if kind == "sparkle" else 1.0)
        if kind == "sparkle":
            star(d, cx - rx * 0.2, cy + ry * 0.25, rx * 0.22, WHITE)
        if kind == "teary":
            # 目の下側に涙がたまっている
            tear = new_layer()
            ImageDraw.Draw(tear).ellipse(box(cx, cy + ry * 0.62, rx * 0.95, ry * 0.3), fill=(150, 210, 255, 210))
            layer.alpha_composite(tear)
            d = ImageDraw.Draw(layer)
            d.ellipse(box(cx - rx * 0.3, cy + ry * 0.55, rx * 0.16, ry * 0.08), fill=(255, 255, 255, 220))
        line = lid_line(lid, cx, cy, rx, ry, side)
        if line:
            cut_above(layer, line)
            # まぶたの線を少し太く描いて、目つきをはっきりさせる
            (x0, y0), (x1, y1) = line
            t = 0.62
            mx0, my0 = x0 + (x1 - x0) * (0.5 - t / 2), y0 + (y1 - y0) * (0.5 - t / 2)
            mx1, my1 = x0 + (x1 - x0) * (0.5 + t / 2), y0 + (y1 - y0) * (0.5 + t / 2)
            thick_line(ImageDraw.Draw(layer), [(mx0, my0), (mx1, my1)], color, 7)
        if st.get("lashes") and lid != "none":
            # まつげ（外側に2本）
            ox = cx + side * rx * 0.75
            oy = cy - ry * 0.55
            thick_line(ImageDraw.Draw(layer), [(ox, oy), (ox + side * 18, oy - 12)], color, 5)
            thick_line(ImageDraw.Draw(layer), [(ox - side * 8, oy - 10), (ox + side * 6, oy - 26)], color, 5)
    elif kind == "closed_happy":
        # ∩ の形（にっこり閉じた目）
        d.arc(box(cx, cy + ry * 0.25, rx * 0.95, ry * 0.62), 195, 345, fill=color, width=s(12))
    elif kind == "closed_line":
        # ∪ の形（まばたき・ねむい）
        d.arc(box(cx, cy - ry * 0.05, rx * 0.95, ry * 0.32), 15, 165, fill=color, width=s(11))
    elif kind == "squeeze":
        # > <
        tip = cx - side * rx * 0.55
        back = cx + side * rx * 0.65
        thick_line(d, [(back, cy - ry * 0.5), (tip, cy), (back, cy + ry * 0.5)], color, 12)
    elif kind == "swirl":
        pts = []
        for i in range(70):
            a = i / 70 * math.pi * 5.2
            r = 4 + i / 70 * rx * 0.95
            pts.append((cx + math.cos(a) * r * side, cy + math.sin(a) * r * ry / rx))
        thick_line(d, pts, color, 7)
    elif kind == "surprised":
        # 白目の中に小さな黒目
        d.ellipse(box(cx, cy, rx * 0.95, ry * 0.95), fill=color)
        d.ellipse(box(cx, cy, rx * 0.95 - 7, ry * 0.95 - 7), fill=WHITE)
        pupil = st.get("iris", st["eye"])
        d.ellipse(box(cx, cy + 4, rx * 0.36, ry * 0.36), fill=rgba(pupil))
        d.ellipse(box(cx + rx * 0.12, cy - ry * 0.06, rx * 0.1, rx * 0.1), fill=WHITE)
    elif kind == "heart":
        heart(d, cx, cy, rx * 1.05, (238, 70, 110, 255))
        d.ellipse(box(cx - rx * 0.4, cy - ry * 0.25, rx * 0.16, rx * 0.16), fill=WHITE)

    base.alpha_composite(layer)


def draw_brows(base, st, kind):
    if kind in (None, "none"):
        return
    d = ImageDraw.Draw(base)
    thick = kind == "angry_thick"
    color = rgba(st["eye"]) if "iris" in st or thick else rgba(darker(st["skin"], 0.5))
    width = 15 if thick else 9
    rx, ry = st.get("eye_size", (40, 54))
    y = EYE_Y - ry - 18
    for side in (-1, 1):
        cx = 256 + side * EYE_DX
        inner = cx - side * rx * 0.9
        outer = cx + side * rx * 0.9
        if kind in ("angry", "angry_thick"):
            pts = [(outer, y - 16), (inner, y + 14)]
        elif kind == "sad":
            pts = [(outer, y + 12), (inner, y - 12)]
        else:  # up（眉を上げる）
            pts = [(outer, y - 4), ((inner + outer) / 2, y - 14), (inner, y - 6)]
        thick_line(d, pts, color, width)


# ---------------------------------------------------------------------------
# 口
# ---------------------------------------------------------------------------
def mouth_colors(st):
    if "iris" in st:
        return (110, 20, 24, 255), (220, 80, 90, 255), rgba(st["eye"])
    return (150, 42, 42, 255), (244, 118, 116, 255), rgba(darker(st["eye"], 1.0))


def draw_mouth(base, st, kind):
    inside, tongue, line = mouth_colors(st)
    d = ImageDraw.Draw(base)
    mx, my = 256, MOUTH_Y

    def open_mouth(w, h):
        layer = new_layer()
        ld = ImageDraw.Draw(layer)
        # 上が平らで下が丸い D 字（設定画の口）
        ld.pieslice(box(mx, my - h * 0.15, w, h), 0, 180, fill=inside)
        ld.ellipse(box(mx, my + h * 0.72, w * 0.62, h * 0.5), fill=tongue)
        # 口の形の外にはみ出した舌を消す
        mask = Image.new("L", layer.size, 0)
        ImageDraw.Draw(mask).pieslice(box(mx, my - h * 0.15, w, h), 0, 180, fill=255)
        layer.putalpha(Image.composite(layer.getchannel("A"), mask, mask))
        if st.get("fangs"):
            ld = ImageDraw.Draw(layer)
            top = my - h * 0.15
            for fx in (mx - w * 0.5, mx + w * 0.5):
                ld.polygon([(s(fx - 9), s(top)), (s(fx + 9), s(top)), (s(fx), s(top + 20))], fill=WHITE)
        base.alpha_composite(layer)

    if kind == "open_smile":
        kind = st.get("mouth_default", kind)
    if kind == "open_smile":
        open_mouth(44, 50)
    elif kind == "big_open":
        open_mouth(56, 62)
    elif kind == "small_smile":
        d.arc(box(mx, my - 18, 26, 24), 20, 160, fill=line, width=s(8))
    elif kind == "flat":
        thick_line(d, [(mx - 24, my + 4), (mx + 24, my + 4)], line, 8)
    elif kind == "wavy":
        pts = [(mx - 36 + i * 3, my + 6 + math.sin(i * 3 / 72 * math.pi * 4) * 8) for i in range(25)]
        thick_line(d, pts, line, 8)
    elif kind == "o":
        d.ellipse(box(mx, my + 8, 20, 26), fill=inside)
    elif kind == "o_small":
        d.ellipse(box(mx, my + 6, 11, 13), fill=inside)
    elif kind == "frown":
        d.arc(box(mx, my + 28, 30, 22), 200, 340, fill=line, width=s(8))
    elif kind == "grit":
        d.rounded_rectangle(box(mx, my + 6, 42, 20), radius=s(12), fill=WHITE, outline=line, width=s(6))
        thick_line(d, [(mx - 36, my + 6), (mx + 36, my + 6)], line, 4)
        for x in (mx - 14, mx + 14):
            thick_line(d, [(x, my - 10), (x, my + 22)], line, 4)
    elif kind == "omega":
        d.arc(box(mx - 11, my, 11, 10), 0, 180, fill=line, width=s(5))
        d.arc(box(mx + 11, my, 11, 10), 0, 180, fill=line, width=s(5))
    elif kind == "smirk":
        if st.get("fangs"):
            open_mouth(30, 30)
        else:
            pts = [(mx - 26, my + 2), (mx - 6, my + 10), (mx + 14, my + 6), (mx + 28, my - 6)]
            thick_line(d, pts, line, 8)
    elif kind == "tiny":
        d.arc(box(mx, my + 14, 12, 8), 200, 340, fill=line, width=s(5))


# ---------------------------------------------------------------------------
# ほっぺ・汗・キラキラなど
# ---------------------------------------------------------------------------
def draw_cheeks(base, st, strong):
    if st.get("blush") is None and not strong:
        return
    color = st.get("blush") or (240, 110, 150)
    layer = new_layer()
    d = ImageDraw.Draw(layer)
    a = 215 if strong else 170
    for side in (-1, 1):
        d.ellipse(box(256 + side * CHEEK_DX, CHEEK_Y, 46 if strong else 42, 28 if strong else 25), fill=rgba(color, a))
    layer = layer.filter(ImageFilter.GaussianBlur(s(6)))
    base.alpha_composite(layer)
    if strong:
        # 照れ線
        d = ImageDraw.Draw(base)
        for side in (-1, 1):
            cx = 256 + side * CHEEK_DX
            for i in (-1, 0, 1):
                thick_line(d, [(cx + i * 15 + 6, CHEEK_Y - 9), (cx + i * 15 - 6, CHEEK_Y + 9)], rgba(darker(color, 0.8), 200), 4)


def star(d, cx, cy, r, color):
    pts = []
    for i in range(8):
        a = -math.pi / 2 + i * math.pi / 4
        rr = r if i % 2 == 0 else r * 0.32
        pts.append((s(cx + math.cos(a) * rr), s(cy + math.sin(a) * rr)))
    d.polygon(pts, fill=color)


def heart(d, cx, cy, r, color):
    pts = []
    for i in range(80):
        t = i / 80 * math.pi * 2
        x = 16 * math.sin(t) ** 3
        y = -(13 * math.cos(t) - 5 * math.cos(2 * t) - 2 * math.cos(3 * t) - math.cos(4 * t))
        pts.append((s(cx + x / 17 * r), s(cy + y / 17 * r)))
    d.polygon(pts, fill=color)


def drop(d, cx, cy, r, color):
    d.ellipse(box(cx, cy, r, r), fill=color)
    d.polygon([(s(cx - r * 0.92), s(cy - r * 0.35)), (s(cx), s(cy - r * 2.3)), (s(cx + r * 0.92), s(cy - r * 0.35))], fill=color)


def draw_extras(base, st, extras):
    d = ImageDraw.Draw(base)
    sweat = (120, 196, 250, 240)
    if "sweat" in extras:
        drop(d, 412, 142, 16, sweat)
        d.ellipse(box(406, 140, 4, 6), fill=WHITE)
    if "sweat2" in extras:
        drop(d, 96, 160, 12, sweat)
    if "sparkles" in extras:
        star(d, 70, 120, 26, (255, 214, 60, 255))
        star(d, 446, 104, 20, (255, 214, 60, 255))
        star(d, 462, 176, 11, (255, 240, 150, 255))
    if "zz" in extras:
        font = ImageFont.truetype(FONT, s(54))
        d.text((s(388), s(70)), "Z", font=font, fill=(120, 140, 220, 255))
        font = ImageFont.truetype(FONT, s(36))
        d.text((s(440), s(40)), "z", font=font, fill=(120, 140, 220, 220))
    if "tears" in extras:
        for side in (-1, 1):
            x = 256 + side * EYE_DX + side * 10
            d.rounded_rectangle(box(x, 318, 10, 46), radius=s(10), fill=(140, 205, 255, 225))
    if "anger" in extras:
        # 怒りマーク（4つの角が中心を向いたもの）
        c = (232, 52, 52, 255)
        cx, cy = 420, 112
        for dx, dy in ((-1, -1), (1, -1), (-1, 1), (1, 1)):
            facing = math.degrees(math.atan2(-dy, -dx))
            d.arc(box(cx + dx * 20, cy + dy * 20, 15, 15), facing - 50, facing + 50, fill=c, width=s(7))
    if "gloom" in extras:
        # 目の上のどんより線
        for i, x in enumerate(range(176, 352, 24)):
            thick_line(d, [(x, 108), (x, 136 + (i % 2) * 14)], (110, 120, 200, 170), 5)


def render(st, spec):
    img = new_layer()
    draw_cheeks(img, st, "blush_strong" in spec.get("extras", []))
    lid = spec.get("lid")
    if lid is None:
        lid = st.get("lid", "none")
    for side in (-1, 1):
        draw_eye(img, st, 256 + side * EYE_DX, EYE_Y, side, spec["eyes"], lid)
    brows = spec.get("brows")
    if brows is None:
        brows = st.get("brows", "none")
    elif brows == "angry" and st.get("brows") == "angry_thick":
        brows = "angry_thick"
    draw_brows(img, st, brows)
    draw_mouth(img, st, spec["mouth"])
    draw_extras(img, st, spec.get("extras", []))
    return img.resize((CELL, CELL), Image.LANCZOS)


def preview(st, cells):
    t = 256
    label_h = 40
    sheet = Image.new("RGB", (t * GRID, (t + label_h) * GRID + 70), (246, 243, 236))
    d = ImageDraw.Draw(sheet)
    title = ImageFont.truetype(FONT, 34)
    font = ImageFont.truetype(FONT, 20)
    d.text((20, 16), f"{st['name']} の表情", font=title, fill=(60, 50, 40))
    for i, (cell, (_, label, _)) in enumerate(zip(cells, EXPRESSIONS)):
        x = (i % GRID) * t
        y = 70 + (i // GRID) * (t + label_h)
        bg = Image.new("RGBA", (t, t), (0, 0, 0, 0))
        ImageDraw.Draw(bg).ellipse([10, 10, t - 10, t - 10], fill=rgba(st["skin"]))
        bg.alpha_composite(cell.resize((t, t), Image.LANCZOS))
        sheet.paste(bg, (x, y), bg)
        d.text((x + t / 2, y + t + 4), f"{i:02d} {label}", font=font, fill=(70, 60, 50), anchor="ma")
    return sheet


def main():
    os.makedirs(OUT, exist_ok=True)
    for cid, st in STYLES.items():
        cells = [render(st, spec) for _, _, spec in EXPRESSIONS]
        atlas = Image.new("RGBA", (CELL * GRID, CELL * GRID), TRANSPARENT)
        for i, cell in enumerate(cells):
            atlas.alpha_composite(cell, ((i % GRID) * CELL, (i // GRID) * CELL))
        atlas.save(os.path.join(OUT, f"{cid}_atlas.png"))
        preview(st, cells).save(os.path.join(OUT, f"{cid}_preview.png"))
        print(cid, "OK")


if __name__ == "__main__":
    main()
