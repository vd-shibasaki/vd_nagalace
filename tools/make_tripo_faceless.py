"""
Tripo などの画像→3D生成に渡す、顔なしの4面図を作る。

  python -I Tools/prepare_projection.py <key> ...   （先に実行）
  python -I Tools/make_tripo_faceless.py [key ...]

入力: art_reference/projection/<key>_<view>.png と _mask.png
出力: art_reference/tripo_faceless/<key>/front.png / left.png / right.png / back.png（1024×1024・白背景・同じ縮尺・足元をそろえる）
"""

import os
import sys

import numpy as np
from PIL import Image

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
SRC = os.path.join(ROOT, "art_reference", "projection")
DST = os.path.join(ROOT, "art_reference", "tripo_faceless")
KEYS = ["akane", "ichousuke", "hasumaru", "sakurai", "donguri", "warumomiji", "kurogashi", "matsuouji_hashou"]
VIEWS = ["front", "left", "right", "back"]


def make(key):
    os.makedirs(os.path.join(DST, key), exist_ok=True)
    crops = []
    for v in VIEWS:
        rgb = np.asarray(Image.open(os.path.join(SRC, f"{key}_{v}.png")).convert("RGB"))
        mask = np.asarray(Image.open(os.path.join(SRC, f"{key}_{v}_mask.png"))) > 128
        out = np.full_like(rgb, 255)
        out[mask] = rgb[mask]
        ys, xs = np.where(mask)
        crops.append((v, Image.fromarray(out).crop((xs.min(), ys.min(), xs.max() + 1, ys.max() + 1))))
    scale = 820 / max(c.height for _, c in crops)
    for v, c in crops:
        c = c.resize((max(1, int(c.width * scale)), max(1, int(c.height * scale))), Image.LANCZOS)
        canvas = Image.new("RGB", (1024, 1024), "white")
        canvas.paste(c, ((1024 - c.width) // 2, 1024 - 100 - c.height))
        canvas.save(os.path.join(DST, key, f"{v}.png"))
    print(f"[{key}] ok")


if __name__ == "__main__":
    for k in sys.argv[1:] or KEYS:
        make(k)
