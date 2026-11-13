"""
設定画（handoff の <key>_model_sheet.png）から、モデルに投影するための4面の絵を作る。

  python -I Tools/prepare_projection.py [key ...] [--debug]

- 前・左・右・後 の4面を切り出す（Tools/compare_design.py と同じ切り出し）
- 顔（目・口・ほっぺ）を消す。顔は表情アトラスで貼るので、絵に描かれた顔は残さない
- キャラの外側を、近くのキャラの色で塗り広げる（モデルと絵の輪郭が少しずれても白が写らないように）
出力: art_reference/projection/<key>_<view>.png（RGB）と <key>_<view>_mask.png（キャラの範囲）
--debug: shots/models/proj_debug_<key>.png に、顔を消す範囲を重ねた確認画像を出す
"""

import os
import sys

import numpy as np
from PIL import Image, ImageDraw

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import compare_design as cd  # noqa: E402

OUT = os.path.join(cd.ROOT, "art_reference", "projection")
VIEWS = ("front", "left", "right", "back")

# 顔を消す範囲（切り出した絵の幅・高さに対する割合）: (中心x, 中心y, 半径x, 半径y)
# 左・右の面は横顔（左の面は顔が絵の左にある）
FACE = {
    "default": {"front": (0.5, 0.63, 0.37, 0.24), "left": (0.2, 0.63, 0.24, 0.23)},
    "hasumaru": {"front": (0.5, 0.66, 0.3, 0.2), "left": (0.22, 0.66, 0.24, 0.2)},
    "donguri": {"front": (0.5, 0.66, 0.32, 0.18), "left": (0.2, 0.66, 0.22, 0.18)},
    "kurogashi": {"front": (0.5, 0.77, 0.3, 0.13), "left": (0.2, 0.79, 0.22, 0.13)},
    "matsuouji_hashou": {"front": (0.5, 0.5, 0.25, 0.11), "left": (0.22, 0.5, 0.17, 0.11)},
}

# 顔の地（肌）ごと絵から貼るキャラ。暗い葉っぱの中で顔だけ明るく光っていて、目を地から切り離すと絵に似なくなる
SOFT_FACE = {"kurogashi", "matsuouji_hashou"}


def face_box(key, view, w, h):
    table = FACE.get(key, {})
    d = FACE["default"]
    if view == "back":
        return None
    side = "front" if view == "front" else "left"
    cx, cy, rx, ry = table.get(side, d[side])
    if view == "right":
        cx = 1.0 - cx
    return cx * w, cy * h, rx * w, ry * h


def diffuse_fill(rgb, hole, iterations=400):
    """穴（hole=True）の色を、まわりの色をにじませて埋める（簡単なインペイント）。"""
    img = rgb.astype(np.float32).copy()
    known = ~hole
    img[hole] = 0
    for _ in range(iterations):
        acc = np.zeros_like(img)
        cnt = np.zeros(hole.shape, np.float32)
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            acc += np.roll(img * known[..., None], (dy, dx), axis=(0, 1))
            cnt += np.roll(known.astype(np.float32), (dy, dx), axis=(0, 1))
        m = hole & (cnt > 0)
        img[m] = acc[m] / cnt[m][:, None]
        known = known | m
    # にじませた所をならす
    for _ in range(30):
        blur = (np.roll(img, 1, 0) + np.roll(img, -1, 0) + np.roll(img, 1, 1) + np.roll(img, -1, 1)) * 0.25
        img[hole] = blur[hole]
    return img


def extend_outside(rgb, mask, iterations=60):
    """キャラの外側を近くの色で塗り広げる。"""
    img = rgb.astype(np.float32).copy()
    known = mask.copy()
    for _ in range(iterations):
        acc = np.zeros_like(img)
        cnt = np.zeros(mask.shape, np.float32)
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            acc += np.roll(img * known[..., None], (dy, dx), axis=(0, 1))
            cnt += np.roll(known.astype(np.float32), (dy, dx), axis=(0, 1))
        m = ~known & (cnt > 0)
        if not m.any():
            break
        img[m] = acc[m] / cnt[m][:, None]
        known = known | m
    return img


def fill_holes(mask):
    """キャラの中の穴（目のハイライトなど白い所）を埋める。外側から塗りつぶして、届かない所をキャラにする。"""
    pad = np.pad(mask, 1).astype(np.uint8) * 255
    # fromarray のままだと塗りつぶしが配列に反映されないので、複製してから塗る
    im = Image.fromarray(pad).copy()
    ImageDraw.floodfill(im, (0, 0), 128)
    outside = np.asarray(im) == 128
    return ~outside[1:-1, 1:-1]


def box_blur(a, r):
    """半径 r の箱型のぼかし（2回かけてなめらかに）。"""
    for _ in range(2):
        c = np.cumsum(np.pad(a, ((r + 1, r), (0, 0)), mode="edge"), axis=0)
        a = (c[2 * r + 1:] - c[:-2 * r - 1]) / (2 * r + 1)
        c = np.cumsum(np.pad(a, ((0, 0), (r + 1, r)), mode="edge"), axis=1)
        a = (c[:, 2 * r + 1:] - c[:, :-2 * r - 1]) / (2 * r + 1)
    return a


def prepare(key, debug):
    views = cd.sheet_views(key)
    if len(views) < 4:
        print(f"[{key}] 面が {len(views)} つしか見つからない")
        return
    os.makedirs(OUT, exist_ok=True)
    debug_tiles = []
    for name, (img, mask) in zip(VIEWS, views):
        rgb = np.asarray(img.convert("RGB")).astype(np.float32)
        h, w = mask.shape
        mask = fill_holes(mask)
        # 輪郭のすき間（白い背景が混ざった画素）を除くため、マスクを少し縮める
        inner = mask.copy()
        for _ in range(2):
            inner = inner & np.roll(inner, 1, 0) & np.roll(inner, -1, 0) & np.roll(inner, 1, 1) & np.roll(inner, -1, 1)
        box = face_box(key, name, w, h)
        hole = np.zeros_like(mask)
        if box is not None:
            cx, cy, rx, ry = box
            yy, xx = np.mgrid[0:h, 0:w]
            hole = (((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2 <= 1.0) & inner
        filled = diffuse_fill(rgb, hole | ~inner)
        if name == "front":
            # 顔だけの層: 目（暗い所）と、口・ほっぺ（ピンク〜赤。橙の葉は青みが少ないので除ける）だけを拾う。
            # 目の中の白いハイライトは、目の穴埋めで含める。ふつうの顔（表情アトラスの 00）に使う
            # 顔の部品は「顔を消して塗り埋めた絵」との差が大きい所として拾う（暗い葉っぱ・ピンクの葉っぱでも体を拾わない）
            # 明るくなる所（顔まわりのほんのり明るい地）は体の色として残し、暗くなる所（目）と赤くなる所（口・ほっぺ）だけを拾う
            lum, lum_f = rgb.mean(axis=2), filled.mean(axis=2)
            red = (rgb[..., 0] - rgb[..., 1]) - (filled[..., 0] - filled[..., 1])
            darker = np.clip((lum_f - lum - 28.0) / 24.0, 0, 1)
            redder = np.clip((red - 28.0) / 24.0, 0, 1) * (lum < lum_f + 25.0)
            feature = np.maximum(darker, redder) * hole
            # 細いすじ（葉脈）は消す: 2画素縮めてから広げ直す（細い線は消え、目や口は残る）
            core = feature > 0.5
            for _ in range(2):
                core = core & np.roll(core, 1, 0) & np.roll(core, -1, 0) & np.roll(core, 1, 1) & np.roll(core, -1, 1)
            for _ in range(4):
                core = core | np.roll(core, 1, 0) | np.roll(core, -1, 0) | np.roll(core, 1, 1) | np.roll(core, -1, 1)
            feature = feature * core
            if key in SOFT_FACE:
                d = np.sqrt(((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2)
                feature = np.maximum(feature, np.clip((1.0 - d) / 0.3, 0, 1) * inner)
            solid = fill_holes(feature > 0.5)
            alpha = box_blur(np.maximum(feature, solid.astype(np.float32) * hole), 1)
            layer = np.zeros((h + 80, w + 80, 4), np.float32)
            layer[40:-40, 40:-40, :3] = rgb
            layer[40:-40, 40:-40, 3] = alpha * 255
            Image.fromarray(np.clip(layer, 0, 255).astype(np.uint8), "RGBA").save(os.path.join(OUT, f"{key}_front_face.png"))
        filled = extend_outside(filled, inner)
        # 外側にも数十画素の余白を足す（輪郭がはみ出しても色がある）
        pad = 40
        big = np.zeros((h + pad * 2, w + pad * 2, 3), np.float32)
        big[pad:-pad, pad:-pad] = filled
        bigmask = np.zeros((h + pad * 2, w + pad * 2), bool)
        bigmask[pad:-pad, pad:-pad] = inner
        big = extend_outside(big, np.pad(np.ones((h, w), bool), pad), iterations=pad + 4)
        Image.fromarray(np.clip(big, 0, 255).astype(np.uint8)).save(os.path.join(OUT, f"{key}_{name}.png"))
        Image.fromarray(bigmask.astype(np.uint8) * 255).save(os.path.join(OUT, f"{key}_{name}_mask.png"))
        # 葉脈: まわりより明るい細い線（輝度のハイパス）。葉脈炉で光らせる所
        lum = big.mean(axis=2)
        blur = box_blur(lum, 7)
        vein = np.clip((lum - blur - 4.0) / 16.0, 0, 1)
        vein[~bigmask] = 0
        Image.fromarray((vein * 255).astype(np.uint8)).save(os.path.join(OUT, f"{key}_{name}_vein.png"))
        if debug:
            tile = img.convert("RGB").copy()
            if box is not None:
                d = ImageDraw.Draw(tile)
                cx, cy, rx, ry = box
                d.ellipse((cx - rx, cy - ry, cx + rx, cy + ry), outline=(0, 160, 255), width=4)
            res = Image.fromarray(np.clip(filled, 0, 255).astype(np.uint8))
            pair = Image.new("RGB", (w, h * 2), "white")
            pair.paste(tile, (0, 0))
            pair.paste(res, (0, h))
            pair.thumbnail((240, 480))
            debug_tiles.append(pair)
    if debug:
        out = Image.new("RGB", (240 * 4, 480), "white")
        for i, t in enumerate(debug_tiles):
            out.paste(t, (i * 240, 0))
        out.save(os.path.join(cd.SHOTS, f"proj_debug_{key}.png"))
    print(f"[{key}] ok")


if __name__ == "__main__":
    keys = [a for a in sys.argv[1:] if not a.startswith("--")]
    for k in keys:
        prepare(k, "--debug" in sys.argv)
