"""
実況（カワウソのカワ太）と解説（カメのゲンさん）の表情アイコンを、設定資料から切り出す。

- 元絵: art_reference/ながレース実況解説キャラクター設定資料.png の右上・右中の「表情（3種）」
- 表情のまわりの薄い背景を、外側からの塗りつぶしで抜く（効果線は残す。考え中の吹き出しは線が細く抜けきらないため消す）
- 正方形の透過 PNG にする

使い方: python -I tools/make_commentator_faces.py
出力: Assets/NagaRace/Art/Textures/UI/ui_announcer_{0,1,2}.png（0 通常 / 1 興奮 / 2 笑い）
      Assets/NagaRace/Art/Textures/UI/ui_analyst_{0,1,2}.png（0 通常 / 1 考え中 / 2 びっくり）
"""
import os
from collections import deque

import numpy as np
from PIL import Image
from scipy import ndimage

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.join(HERE, "..")
SOURCE = os.path.join(PROJECT, "art_reference", "ながレース実況解説キャラクター設定資料.png")
OUT = os.path.join(PROJECT, "Assets", "NagaRace", "Art", "Textures", "UI")
SIZE = 160

# 元絵の中の表情の範囲（左, 上, 右, 下）。文字（「① 通常」など）は含めない
FACES = {
    "ui_announcer_0": (1148, 112, 1312, 222),
    "ui_announcer_1": (1148, 210, 1312, 312),
    "ui_announcer_2": (1148, 302, 1312, 405),
    # カメの 2 と 3 はすき間なく接しているので、境目（y=712/713）で分ける
    "ui_analyst_0": (1148, 535, 1312, 627),
    "ui_analyst_1": (1163, 627, 1312, 712),
    "ui_analyst_2": (1148, 713, 1312, 800),
}
# 顔だけを残す表情（考え中の吹き出しのかけらを残さない）
FACE_ONLY = {"ui_analyst_1"}


def cut(image, box, face_only=False):
    rgb = np.asarray(image.crop(box).convert("RGB")).astype(np.int32)
    h, w, _ = rgb.shape
    bright = rgb.min(axis=2)
    chroma = rgb.max(axis=2) - rgb.min(axis=2)
    # 背景: 明るく彩度の低いパネルの地色（ピンク寄り・緑寄りの白）
    bg_like = (bright > 228) & (chroma < 36)
    background = np.zeros((h, w), bool)
    queue = deque()
    for x in range(w):
        for y in (0, h - 1):
            if bg_like[y, x]:
                background[y, x] = True
                queue.append((y, x))
    for y in range(h):
        for x in (0, w - 1):
            if bg_like[y, x] and not background[y, x]:
                background[y, x] = True
                queue.append((y, x))
    while queue:
        y, x = queue.popleft()
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            ny, nx = y + dy, x + dx
            if 0 <= ny < h and 0 <= nx < w and not background[ny, nx] and bg_like[ny, nx]:
                background[ny, nx] = True
                queue.append((ny, nx))

    # 上下の表情・見出しのはみ出し（範囲の縁に触れるかたまり）と、ごく小さなかたまり（ごみ）を消す
    # （いちばん大きなかたまり＝この表情の顔は、縁に触れていても残す）
    labels, count = ndimage.label(~background, structure=np.ones((3, 3)))
    sizes = ndimage.sum(~background, labels, range(1, count + 1))
    largest = int(np.argmax(sizes)) + 1
    for index in range(1, count + 1):
        if index == largest:
            continue
        part = labels == index
        ys, xs = np.nonzero(part)
        touches = ys.min() == 0 or ys.max() == h - 1 or xs.min() == 0 or xs.max() == w - 1
        if face_only or touches or part.sum() < 80:
            background[part] = True

    # 縁の1px は、背景色との近さで半透明にしてなめらかにする
    alpha = np.where(background, 0, 255).astype(np.float32)
    bg_color = np.median(rgb[background], axis=0) if background.any() else np.array([255, 255, 255])
    edge = ~background & (
        np.roll(background, 1, 0) | np.roll(background, -1, 0) | np.roll(background, 1, 1) | np.roll(background, -1, 1))
    distance = np.abs(rgb - bg_color).sum(axis=2)
    alpha[edge] = np.clip(distance[edge] / 90.0, 0.35, 1.0) * 255

    rgba = np.dstack([rgb, alpha]).astype(np.uint8)
    face = Image.fromarray(rgba, "RGBA")
    bbox = face.getbbox()
    face = face.crop(bbox)
    side = max(face.size) + 6
    square = Image.new("RGBA", (side, side), (0, 0, 0, 0))
    square.paste(face, ((side - face.width) // 2, (side - face.height) // 2))
    return square.resize((SIZE, SIZE), Image.LANCZOS)


def main():
    image = Image.open(SOURCE)
    for name, box in FACES.items():
        path = os.path.join(OUT, name + ".png")
        cut(image, box, name in FACE_ONLY).save(path)
        print("wrote", path)


if __name__ == "__main__":
    main()
