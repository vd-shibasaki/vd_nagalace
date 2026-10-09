"""
キャラクター設定画像（前・左・右・後の4面が横に並んだもの）から、
Tripo などの画像→3Dモデル生成サービスに渡すための単体画像を切り出す。

使い方: python -I Tools/make_tripo_views.py
出力: art_reference/tripo/<id>/front.png, left.png, back.png, right.png, sheet_3view.png
"""
import os

from PIL import Image

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "art_reference")
OUT = os.path.join(ROOT, "tripo")
SIZE = 1024
MARGIN = 0.08

# (出力名, 元画像, キャラクターが写っている縦の範囲 [上, 下)。ラベル（前・左…）より上)
SHEETS = [
    ("akane", "ChatGPT 画像 2026年10月7日 18_27_04-1.png", (370, 800)),
    ("ichousuke", "ChatGPT 画像 2026年10月7日 18_27_06-2.png", (395, 770)),
    ("hasumaru", "ChatGPT 画像 2026年10月7日 18_27_07-3.png", (480, 860)),
    ("sakurai", "ChatGPT 画像 2026年10月7日 18_27_09-4.png", (380, 790)),
    ("donguri", "ChatGPT 画像 2026年10月7日 18_27_10-5.png", (420, 785)),
    ("warumomiji", "ChatGPT 画像 2026年10月7日 18_27_12-6.png", (410, 800)),
    ("kurogashi", "ChatGPT 画像 2026年10月7日 18_27_13-7.png", (400, 800)),
    ("matsuouji_hashou", "ChatGPT 画像 2026年10月7日 18_27_16-8.png", (125, 590)),
]

VIEW_NAMES = ["front", "left", "right", "back"]


def is_subject(pixel):
    r, g, b = pixel[:3]
    # 白い背景と、薄い影（灰色）はキャラクターに含めない
    return 255 * 3 - (r + g + b) > 120 or (max(r, g, b) - min(r, g, b)) > 28


def find_columns(img, top, bottom):
    w, _ = img.size
    px = img.load()
    filled = []
    counts = []
    for x in range(w):
        count = 0
        for y in range(top, bottom, 2):
            if is_subject(px[x, y]):
                count += 1
        counts.append(count)
        filled.append(count > 2)

    # つながった列のかたまり（キャラクター1体分）を探す。小さな隙間はつなぐ
    spans = []
    start = None
    gap = 0
    for x, f in enumerate(filled):
        if f:
            if start is None:
                start = x
            gap = 0
        elif start is not None:
            gap += 1
            if gap > 18:
                spans.append((start, x - gap))
                start = None
                gap = 0
    if start is not None:
        spans.append((start, w - 1))
    spans = [s for s in spans if s[1] - s[0] > 60]

    # 隣り合う2面が触れていて1つにつながった場合は、一番幅の広いかたまりを
    # 中央付近の「キャラクターの写りが一番少ない列」で2つに分ける
    while len(spans) < 4 and spans:
        widest = max(range(len(spans)), key=lambda i: spans[i][1] - spans[i][0])
        s0, s1 = spans[widest]
        lo = s0 + (s1 - s0) // 4
        hi = s1 - (s1 - s0) // 4
        cut = min(range(lo, hi), key=lambda x: counts[x])
        spans[widest:widest + 1] = [(s0, cut - 1), (cut + 1, s1)]
    return spans


def bbox_in(img, x0, x1, top, bottom):
    px = img.load()
    ys = []
    xs = []
    for y in range(top, bottom):
        for x in range(x0, x1 + 1, 2):
            if is_subject(px[x, y]):
                ys.append(y)
                xs.append(x)
    return min(xs), min(ys), max(xs), max(ys)


def to_square(crop, scale, ground):
    """同じキャラの全面で縮尺を揃え、足元（下端）の高さも揃えて正方形に置く。"""
    w, h = crop.size
    resized = crop.resize((max(1, int(w * scale)), max(1, int(h * scale))), Image.LANCZOS)
    canvas = Image.new("RGB", (SIZE, SIZE), (255, 255, 255))
    canvas.paste(resized, ((SIZE - resized.width) // 2, ground - resized.height))
    return canvas


def main():
    os.makedirs(OUT, exist_ok=True)
    for name, file, (top, bottom) in SHEETS:
        img = Image.open(os.path.join(ROOT, file)).convert("RGB")
        spans = find_columns(img, top, bottom)
        if len(spans) != 4:
            print(f"{name}: 4面が見つからない（{len(spans)}）{spans}")
            continue

        folder = os.path.join(OUT, name)
        os.makedirs(folder, exist_ok=True)
        crops = {}
        for view, (x0, x1) in zip(VIEW_NAMES, spans):
            l, t, r, b = bbox_in(img, x0, x1, top, bottom)
            pad = 6
            crops[view] = img.crop((max(0, l - pad), max(0, t - pad), min(img.width, r + pad), min(img.height, b + pad)))

        # 一番大きい面が枠に収まる縮尺を、全面に共通で使う
        largest = max(max(c.size) for c in crops.values())
        scale = SIZE * (1 - MARGIN * 2) / largest
        tallest = max(c.size[1] for c in crops.values()) * scale
        ground = int((SIZE + tallest) / 2)
        views = {}
        for view, crop in crops.items():
            square = to_square(crop, scale, ground)
            square.save(os.path.join(folder, f"{view}.png"))
            views[view] = square

        # 3面（正面・側面・背面）を並べた1枚
        sheet = Image.new("RGB", (SIZE * 3, SIZE), (255, 255, 255))
        for i, view in enumerate(["front", "left", "back"]):
            sheet.paste(views[view], (SIZE * i, 0))
        sheet.save(os.path.join(folder, "sheet_3view.png"))
        print(f"{name}: OK {spans}")


if __name__ == "__main__":
    main()
