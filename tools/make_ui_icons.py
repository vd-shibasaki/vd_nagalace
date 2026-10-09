"""
UI 用のキャラクターアイコン（順位表・ミニマップ・リザルトの顔アイコン）と、
ゲームで使う表情テクスチャを Assets に用意する。

- アイコン: art_reference/tripo/<id>/front.png から白い背景を抜いて、正方形 256px の透過 PNG にする
- 表情: art_reference/faces/<id>_atlas.png をそのままコピー（Unity 側で 1024 に縮めて読み込む）

使い方: python -I Tools/make_ui_icons.py
出力: Assets/NagaRace/Art/Textures/Icons/icon_<id>.png, Assets/NagaRace/Art/Textures/Faces/face_<id>.png
"""
import os
import shutil
from collections import deque

from PIL import Image, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.join(HERE, "..")
TRIPO = os.path.join(PROJECT, "art_reference", "tripo")
FACES = os.path.join(PROJECT, "art_reference", "faces")
ICON_OUT = os.path.join(PROJECT, "Assets", "NagaRace", "Art", "Textures", "Icons")
FACE_OUT = os.path.join(PROJECT, "Assets", "NagaRace", "Art", "Textures", "Faces")
IDS = ["akane", "ichousuke", "hasumaru", "sakurai", "donguri", "warumomiji", "kurogashi", "matsuouji_hashou"]
ICON = 256


def is_background(p):
    r, g, b = p[:3]
    # 白〜薄い灰色の影（彩度が低く明るい）を背景とみなす
    return min(r, g, b) > 200 and max(r, g, b) - min(r, g, b) < 24


def cut_out(img):
    """画像の縁からつながった背景色の部分だけを透明にする（キャラの中の白いハイライトは残す）。"""
    img = img.convert("RGBA")
    w, h = img.size
    px = img.load()
    seen = bytearray(w * h)
    queue = deque()
    for x in range(w):
        queue.append((x, 0))
        queue.append((x, h - 1))
    for y in range(h):
        queue.append((0, y))
        queue.append((w - 1, y))
    mask = Image.new("L", (w, h), 255)
    mp = mask.load()
    while queue:
        x, y = queue.popleft()
        i = y * w + x
        if seen[i]:
            continue
        seen[i] = 1
        if not is_background(px[x, y]):
            continue
        mp[x, y] = 0
        if x > 0:
            queue.append((x - 1, y))
        if x < w - 1:
            queue.append((x + 1, y))
        if y > 0:
            queue.append((x, y - 1))
        if y < h - 1:
            queue.append((x, y + 1))
    # 縁をなめらかに
    mask = mask.filter(ImageFilter.MinFilter(3)).filter(ImageFilter.GaussianBlur(1.2))
    img.putalpha(mask)
    return img


def main():
    os.makedirs(ICON_OUT, exist_ok=True)
    os.makedirs(FACE_OUT, exist_ok=True)
    for cid in IDS:
        src = Image.open(os.path.join(TRIPO, cid, "front.png"))
        icon = cut_out(src)
        bbox = icon.getchannel("A").point(lambda a: 255 if a > 20 else 0).getbbox()
        icon = icon.crop(bbox)
        side = max(icon.size)
        canvas = Image.new("RGBA", (side, side), (0, 0, 0, 0))
        canvas.alpha_composite(icon, ((side - icon.width) // 2, side - icon.height))
        canvas.resize((ICON, ICON), Image.LANCZOS).save(os.path.join(ICON_OUT, f"icon_{cid}.png"))
        shutil.copyfile(os.path.join(FACES, f"{cid}_atlas.png"), os.path.join(FACE_OUT, f"face_{cid}.png"))
        print(cid, "OK")


if __name__ == "__main__":
    main()
