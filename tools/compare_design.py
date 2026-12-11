"""
設定画（handoff の <key>_model_sheet.png）と、Blender の確認用レンダリング（正射影・透過）を並べて比べる。

  python -I Tools/compare_design.py <key> [...]

出力: shots/models/compare_<key>.png
  上段: 設定画の 前 / 左 / 後
  中段: モデルの 前 / 左 / 後（同じ高さにそろえる）
  下段: 輪郭の重ね合わせ（赤 = 設定画だけ、青 = モデルだけ、紫 = 両方）と一致率（IoU）
"""

import os
import sys

import numpy as np
from PIL import Image, ImageDraw

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
SHEETS = os.path.join(ROOT, "art_reference", "design", "nagarace_design_handoff_v1", "02_CHARACTER_MODEL")
SHOTS = os.path.normpath(os.path.join(ROOT, "..", "shots", "models"))
CELL = 300
# 設定画の中で、キャラの4面が写っている縦の範囲（割合）。既定は (0.33, 0.9)
BANDS = {"matsuouji_hashou": (0.1, 0.55)}


def character_mask(rgb):
    a = rgb.astype(int)
    sat = a.max(axis=2) - a.min(axis=2)
    return (sat > 38) | (a.min(axis=2) < 150)


def sheet_views(key):
    """設定画から 前・左・右・後 の4面を切り出す（キャラの色の付いた画素の範囲）。"""
    im = Image.open(os.path.join(SHEETS, f"{key}_model_sheet.png")).convert("RGB")
    a = np.asarray(im)
    mask = character_mask(a)
    h = a.shape[0]
    # 題字・色見本・ラベルを避けるため、縦は中ほどの帯だけを見る
    band = mask.copy()
    top, bottom = BANDS.get(key, (0.33, 0.9))
    band[: int(h * top)] = False
    band[int(h * bottom):] = False
    cols = band.sum(axis=0)
    runs, start = [], None
    for x, c in enumerate(cols):
        if c > 3 and start is None:
            start = x
        if c <= 3 and start is not None:
            if x - start > 40:
                runs.append((start, x))
            start = None
    views = []
    for x0, x1 in runs[:4]:
        sub = band[:, x0:x1]
        occupied = sub.sum(axis=1) > 2
        ys = np.where(occupied)[0]
        y0 = ys.min()
        # 下のラベル（前・左…）を含めないよう、キャラの下の最初のすき間で切る
        y1, gap = y0, 0
        for y in range(y0, len(occupied)):
            if occupied[y]:
                y1, gap = y + 1, 0
            else:
                gap += 1
                if gap > 6:
                    break
        views.append((im.crop((x0, y0, x1, y1)), mask[y0:y1, x0:x1]))
    return views


def model_view(key, name):
    path = os.path.join(SHOTS, f"{key}_ortho_{name}.png")
    im = Image.open(path).convert("RGBA")
    a = np.asarray(im)
    m = a[:, :, 3] > 128
    ys, xs = np.where(m)
    box = (xs.min(), ys.min(), xs.max() + 1, ys.max() + 1)
    crop = im.crop(box)
    bg = Image.new("RGB", crop.size, (255, 255, 255))
    bg.paste(crop, mask=crop.split()[3])
    return bg, m[box[1]:box[3], box[0]:box[2]]


def fit(img, mask, height=CELL - 20):
    """高さをそろえて CELL×CELL の真ん中・下ぞろえに置く。"""
    s = height / img.height
    w = max(1, int(img.width * s))
    img = img.resize((w, height), Image.LANCZOS)
    m = Image.fromarray(mask.astype(np.uint8) * 255).resize((w, height), Image.NEAREST)
    canvas = Image.new("RGB", (CELL, CELL), (255, 255, 255))
    mc = Image.new("L", (CELL, CELL), 0)
    ox, oy = (CELL - w) // 2, CELL - 10 - height
    canvas.paste(img, (ox, oy))
    mc.paste(m, (ox, oy))
    return canvas, np.asarray(mc) > 128


def compare(key):
    views = sheet_views(key)
    if len(views) < 4:
        print(f"[{key}] 設定画の面が {len(views)} つしか見つからない")
        return
    names = [("front", 0), ("left", 1), ("back", 3)]
    out = Image.new("RGB", (CELL * 3, CELL * 3), (255, 255, 255))
    draw = ImageDraw.Draw(out)
    scores = []
    for i, (name, vi) in enumerate(names):
        d_img, d_mask = fit(*views[vi])
        m_img, m_mask = fit(*model_view(key, name))
        out.paste(d_img, (i * CELL, 0))
        out.paste(m_img, (i * CELL, CELL))
        over = np.zeros((CELL, CELL, 3), np.uint8) + 255
        over[d_mask & ~m_mask] = (235, 80, 80)
        over[~d_mask & m_mask] = (80, 120, 235)
        over[d_mask & m_mask] = (170, 120, 200)
        out.paste(Image.fromarray(over), (i * CELL, CELL * 2))
        iou = (d_mask & m_mask).sum() / max(1, (d_mask | m_mask).sum())
        scores.append(iou)
        dh, dw = views[vi][1].shape
        mh, mw = model_view(key, name)[1].shape
        print(f"  {name}: 設定画 幅/高さ {dw / dh:.2f}  モデル {mw / mh:.2f}")
        draw.text((i * CELL + 6, CELL * 2 + 6), f"{name} IoU {iou:.2f}", fill=(0, 0, 0))
    path = os.path.join(SHOTS, f"compare_{key}.png")
    out.save(path)
    print(f"[{key}] IoU front {scores[0]:.2f} left {scores[1]:.2f} back {scores[2]:.2f} -> {path}")


if __name__ == "__main__":
    # --dir <フォルダ>: モデルの絵を読み、比べた絵を書くフォルダ（既定は shots/models。作り直し版は shots/models/v2）
    argv = sys.argv[1:]
    if "--dir" in argv:
        i = argv.index("--dir")
        SHOTS = os.path.abspath(argv[i + 1])
        del argv[i:i + 2]
    for k in argv:
        compare(k)
