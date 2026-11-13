"""
表情アトラスの 01〜15 を、設定画の顔（00）の目・口・ほっぺを使って作り直す。

00（ふつう）は Tools/blender/make_characters_hull.py が設定画の顔をそのまま切り抜いて入れている。
ほかの表情も同じ目（つやのある黒目とハイライト）・同じ口・同じほっぺを使うことで、表情を変えても絵柄がそろうようにする。
- 目を開けている表情（キリッ・しょんぼり・半目など）: 設定画の目を貼ってから、まぶたの線より上を消す
- 目を閉じる・><・うずまき・ハートなど: 設定画の目の位置と大きさ・色に合わせて描く
- 口: ふつう・大きく開けるは設定画の口を貼る（拡大）。ほかは口の位置と色に合わせて描く
- 汗・キラキラなどの飾りは Tools/make_face_atlas.py の描き方を使う
- 顔の地ごと貼っているキャラ（prepare_projection.SOFT_FACE）は、顔を消した絵の地を下に敷く

  python -I Tools/make_face_expressions.py [key ...]

入力: Assets/NagaRace/Art/Textures/Faces/face_<key>.png の 00、art_reference/projection/<key>_front_face.png / <key>_front.png
出力: face_<key>.png の 01〜15 を上書き、shots/models/expr_<key>.png（確認用）
"""

import math
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import make_face_atlas as fa  # noqa: E402
import prepare_projection as pp  # noqa: E402

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
FACES = os.path.join(ROOT, "Assets", "NagaRace", "Art", "Textures", "Faces")
PROJ = os.path.join(ROOT, "art_reference", "projection")
SHOTS = os.path.normpath(os.path.join(ROOT, "..", "shots", "models"))
CELL = fa.CELL
SS = fa.SS


def load(path):
    return np.asarray(Image.open(path).convert("RGBA")).astype(np.float32)


def skin_cell(key, cell0):
    """顔を消した正面の絵を、00 と同じ位置・大きさでマスに写す（00 の顔の部品の外枠と、設定画の顔の層の外枠を合わせる）。"""
    layer = load(os.path.join(PROJ, f"{key}_front_face.png"))
    front = np.asarray(Image.open(os.path.join(PROJ, f"{key}_front.png")).convert("RGB")).astype(np.float32)

    def bbox(a):
        ys, xs = np.where(a > 128)
        return xs.min(), ys.min(), xs.max() + 1, ys.max() + 1

    map_path = os.path.join(PROJ, f"{key}_face_map.json")
    if os.path.exists(map_path):
        # Blender が 00 を作ったときと同じ対応で写す（make_characters_hull.build_face_atlas と同じ式）
        import json
        m = json.load(open(map_path, encoding="utf-8"))
        jj, ii = np.meshgrid(np.arange(CELL), np.arange(CELL))
        x = (jj + 0.5) / CELL * m["size"] - m["size"] / 2
        z = m["face_z"] + m["size"] / 2 - (ii + 0.5) / CELL * m["size"]
        col = np.clip(m["fmid"] + x / m["px"], 0, front.shape[1] - 1).astype(int)
        row = np.clip(m["fb"] - z / m["px"], 0, front.shape[0] - 1).astype(int)
        return front[row, col]
    lx0, ly0, lx1, ly1 = bbox(layer[..., 3])
    cx0, cy0, cx1, cy1 = bbox(cell0[..., 3])
    # 縦横で同じ倍率のはず。マスの端で切れている向きがあれば、切れていない向きの倍率を使う
    sx = (cx1 - cx0) / (lx1 - lx0)
    sy = (cy1 - cy0) / (ly1 - ly0)
    clipped_x = cx0 <= 1 or cx1 >= CELL - 1
    scale = sy if clipped_x else sx
    ox = (cx0 + cx1) / 2 - (lx0 + lx1) / 2 * scale if not clipped_x else cx0 - lx0 * scale
    oy = (cy0 + cy1) / 2 - (ly0 + ly1) / 2 * scale
    # マスの画素 → 絵の画素
    jj, ii = np.meshgrid(np.arange(CELL), np.arange(CELL))
    col = np.clip(((jj + 0.5) - ox) / scale, 0, front.shape[1] - 1).astype(int)
    row = np.clip(((ii + 0.5) - oy) / scale, 0, front.shape[0] - 1).astype(int)
    return front[row, col]


class Parts:
    """00 から拾った顔の部品（位置と切り抜き）。"""

    def __init__(self, key, cell0, skin):
        self.key = key
        alpha = cell0[..., 3] / 255.0
        diff = np.sqrt(((cell0[..., :3] - skin) ** 2).sum(axis=2))
        soft = key in pp.SOFT_FACE
        feat = (alpha > 0.5) & ((diff > 75) if soft else True)
        feat = ndimage.binary_closing(feat, iterations=2)
        feat = ndimage.binary_fill_holes(feat)
        lab, n = ndimage.label(ndimage.binary_dilation(feat, iterations=3))
        comps = []
        for i in range(1, n + 1):
            m = (lab == i) & feat
            area = m.sum()
            if area < 60:
                continue
            ys, xs = np.where(m)
            rgb = cell0[..., :3][m]
            comps.append(dict(mask=m, area=area, cx=xs.mean(), cy=ys.mean(),
                              box=(xs.min(), ys.min(), xs.max() + 1, ys.max() + 1),
                              lum=rgb.mean(), red=(rgb[:, 0] - rgb[:, 1]).mean()))
        mid = CELL / 2
        # 目: 左右に1つずつ、暗い（悪葉っぱは光る）大きめの部品で、いちばん上にあるもの
        side = [c for c in comps if abs(c["cx"] - mid) > CELL * 0.08]
        left = sorted([c for c in side if c["cx"] < mid], key=lambda c: (c["lum"] > 150, -c["area"]))
        right = sorted([c for c in side if c["cx"] > mid], key=lambda c: (c["lum"] > 150, -c["area"]))
        if not left or not right:
            raise RuntimeError(f"{key}: 目が見つからない（部品 {len(comps)}）")
        self.eyes = [left[0], right[0]]
        eye_y = (self.eyes[0]["cy"] + self.eyes[1]["cy"]) / 2
        rest = [c for c in comps if all(c is not e for e in self.eyes)]
        # 口: 真ん中付近で目より下
        center = [c for c in rest if abs(c["cx"] - mid) < CELL * 0.1 and c["cy"] > eye_y]
        self.mouth = max(center, key=lambda c: c["area"]) if center else None
        # ほっぺ: 目より下の外側にある、赤みのある部品
        self.cheeks = [c for c in rest if c is not self.mouth and c["cy"] > eye_y - 4 and abs(c["cx"] - mid) > CELL * 0.15 and c["red"] > 25]
        # 目・口・ほっぺ以外（サクライの花など）は飾りとして、どの表情にもそのまま残す
        used = list(self.eyes) + ([self.mouth] if self.mouth is not None else []) + list(self.cheeks)
        self.decor = [c for c in comps if all(c is not u for u in used)]
        self.eye_y = eye_y
        self.eye_dx = (self.eyes[1]["cx"] - self.eyes[0]["cx"]) / 2
        bw = [(e["box"][2] - e["box"][0]) / 2 for e in self.eyes]
        bh = [(e["box"][3] - e["box"][1]) / 2 for e in self.eyes]
        self.eye_rx, self.eye_ry = float(np.mean(bw)), float(np.mean(bh))
        # 目の色: 暗い所の平均（光る目は縁の色）
        dark = []
        for e in self.eyes:
            px = cell0[..., :3][e["mask"]]
            lum = px.mean(axis=1)
            dark.append(px[lum <= np.percentile(lum, 30)].mean(axis=0))
        self.eye_color = tuple(int(v) for v in np.mean(dark, axis=0))
        if self.mouth is not None:
            self.mouth_x, self.mouth_y = self.mouth["cx"], self.mouth["cy"]
            self.mouth_w = (self.mouth["box"][2] - self.mouth["box"][0]) / 2
            self.mouth_h = (self.mouth["box"][3] - self.mouth["box"][1]) / 2
        else:
            self.mouth_x, self.mouth_y = mid, eye_y + self.eye_ry * 1.9
            self.mouth_w, self.mouth_h = self.eye_rx * 0.9, self.eye_ry * 0.6
        if self.cheeks:
            px = np.concatenate([cell0[..., :3][c["mask"]] for c in self.cheeks])
            self.blush = tuple(int(v) for v in px.mean(axis=0))
            self.cheek_y = float(np.mean([c["cy"] for c in self.cheeks]))
            self.cheek_dx = float(np.mean([abs(c["cx"] - mid) for c in self.cheeks]))
        else:
            self.blush = None
            self.cheek_y = self.mouth_y - self.mouth_h * 0.3
            self.cheek_dx = self.eye_dx * 1.55
        self.cell0 = cell0

    def sprite(self, comp, pad=4):
        """部品の切り抜き（RGBA、部品の形の外は透明）。"""
        x0, y0, x1, y1 = comp["box"]
        x0, y0, x1, y1 = max(0, x0 - pad), max(0, y0 - pad), min(CELL, x1 + pad), min(CELL, y1 + pad)
        m = ndimage.binary_dilation(comp["mask"], iterations=pad)[y0:y1, x0:x1]
        m = ndimage.gaussian_filter(m.astype(np.float32), 0.8)
        img = self.cell0[y0:y1, x0:x1].copy()
        img[..., 3] = np.minimum(img[..., 3], m * 255)
        return Image.fromarray(np.clip(img, 0, 255).astype(np.uint8), "RGBA")


def paste_scaled(layer, sprite, cx, cy, kx=1.0, ky=1.0):
    """layer（SS 倍の大きさ）の (cx, cy)（マスの座標）を中心に、sprite を kx, ky 倍して重ねる。"""
    w = max(1, int(sprite.width * kx * SS))
    h = max(1, int(sprite.height * ky * SS))
    sp = sprite.resize((w, h), Image.LANCZOS)
    tmp = Image.new("RGBA", layer.size, (0, 0, 0, 0))
    tmp.paste(sp, (int(cx * SS - w / 2), int(cy * SS - h / 2)))
    layer.alpha_composite(tmp)


def install(parts):
    """make_face_atlas の描き方を、このキャラの部品の位置と絵に合わせて差し替える。"""
    mid = CELL / 2
    fa.EYE_Y = parts.eye_y
    fa.EYE_DX = parts.eye_dx
    fa.MOUTH_Y = parts.mouth_y - parts.mouth_h * 0.6
    fa.CHEEK_DX = parts.cheek_dx
    fa.CHEEK_Y = parts.cheek_y
    eye_sprites = [parts.sprite(e) for e in parts.eyes]
    eye_centers = [(e["cx"], e["cy"]) for e in parts.eyes]
    mouth_sprite = parts.sprite(parts.mouth) if parts.mouth is not None else None
    cheek_sprites = [(parts.sprite(c, 8), c["cx"], c["cy"]) for c in parts.cheeks]
    orig_mouth = fa.draw_mouth
    orig_cheeks = fa.draw_cheeks

    def draw_iris_eye(layer, st, cx, cy, rx, ry, highlight=1.0):
        i = 0 if cx < mid else 1
        k = 1.08 if highlight > 1.2 else 1.0
        paste_scaled(layer, eye_sprites[i], eye_centers[i][0], eye_centers[i][1], k, k)

    def draw_mouth(base, st, kind):
        if kind == "open_smile":
            kind = st.get("mouth_default", kind)
        if mouth_sprite is not None and kind in ("open_smile", "big_open"):
            k = 1.0 if kind == "open_smile" else 1.25
            layer = fa.new_layer()
            paste_scaled(layer, mouth_sprite, parts.mouth_x, parts.mouth_y + (k - 1) * parts.mouth_h * 0.6, k, k)
            base.alpha_composite(layer)
            return
        if mouth_sprite is not None and kind == "smirk" and st.get("fangs"):
            layer = fa.new_layer()
            paste_scaled(layer, mouth_sprite, parts.mouth_x, parts.mouth_y, 0.8, 0.7)
            base.alpha_composite(layer)
            return
        orig_mouth(base, st, kind)

    def draw_cheeks(base, st, strong):
        if cheek_sprites:
            layer = fa.new_layer()
            for sp, cx, cy in cheek_sprites:
                k = 1.12 if strong else 1.0
                paste_scaled(layer, sp, cx, cy, k, k)
            base.alpha_composite(layer)
            if strong:
                orig_cheeks_lines(base, st)
            return
        # 00 にほっぺがないキャラは、照れているときだけ描く
        if strong:
            orig_cheeks(base, st, strong)

    def orig_cheeks_lines(base, st):
        d = ImageDraw.Draw(base)
        color = st.get("blush") or (240, 110, 150)
        for side in (-1, 1):
            cx = mid + side * fa.CHEEK_DX
            for i in (-1, 0, 1):
                fa.thick_line(d, [(cx + i * 15 + 6, fa.CHEEK_Y - 9), (cx + i * 15 - 6, fa.CHEEK_Y + 9)], fa.rgba(fa.darker(color, 0.8), 200), 4)

    fa.draw_iris_eye = draw_iris_eye
    fa.draw_mouth = draw_mouth
    fa.draw_cheeks = draw_cheeks
    return orig_mouth, orig_cheeks


def restore(saved, orig_iris):
    fa.draw_mouth, fa.draw_cheeks = saved
    fa.draw_iris_eye = orig_iris


def make(key):
    path = os.path.join(FACES, f"face_{key}.png")
    atlas = load(path)
    cell0 = atlas[:CELL, :CELL].copy()
    skin = skin_cell(key, cell0)
    parts = Parts(key, cell0, skin)
    st = dict(fa.STYLES[key])
    st["eye"] = parts.eye_color
    st["eye_size"] = (parts.eye_rx, parts.eye_ry)
    if parts.blush is not None:
        st["blush"] = parts.blush
    # 線の太さなどは 512 のマスに合わせて描かれているので、目の大きさに合わせた位置で描くだけにする
    orig_iris = fa.draw_iris_eye
    saved = install(parts)
    try:
        soft = key in pp.SOFT_FACE
        base_rgba = None
        if soft:
            base_rgba = np.concatenate([skin, cell0[..., 3:4]], axis=2)
        out = Image.fromarray(np.clip(atlas, 0, 255).astype(np.uint8), "RGBA")
        for i, (_, _, spec) in enumerate(fa.EXPRESSIONS):
            if i == 0:
                continue
            cell = fa.render(st, spec)
            if parts.decor:
                deco = Image.new("RGBA", (CELL, CELL), (0, 0, 0, 0))
                for c in parts.decor:
                    x0, y0 = max(0, c["box"][0] - 4), max(0, c["box"][1] - 4)
                    deco.alpha_composite(parts.sprite(c), (x0, y0))
                deco.alpha_composite(cell)
                cell = deco
            if base_rgba is not None:
                bg = Image.fromarray(np.clip(base_rgba, 0, 255).astype(np.uint8), "RGBA")
                bg.alpha_composite(cell)
                cell = bg
            x, y = (i % 4) * CELL, (i // 4) * CELL
            out.paste(Image.new("RGBA", (CELL, CELL), (0, 0, 0, 0)), (x, y))
            out.paste(cell, (x, y))
        out.save(path)
    finally:
        restore(saved, orig_iris)
    # 確認用: 顔を消した地の上に並べる
    sheet = Image.new("RGB", (4 * 256, 4 * 256), (255, 255, 255))
    bg = Image.fromarray(np.clip(skin, 0, 255).astype(np.uint8), "RGB").resize((256, 256))
    for i in range(16):
        x, y = (i % 4) * CELL, (i // 4) * CELL
        c = out.crop((x, y, x + CELL, y + CELL)).resize((256, 256), Image.LANCZOS)
        t = bg.copy().convert("RGBA")
        t.alpha_composite(c)
        sheet.paste(t.convert("RGB"), ((i % 4) * 256, (i // 4) * 256))
    os.makedirs(SHOTS, exist_ok=True)
    sheet.save(os.path.join(SHOTS, f"expr_{key}.png"))
    print(f"[{key}] eyes={len(parts.eyes)} mouth={'あり' if parts.mouth is not None else 'なし'} cheeks={len(parts.cheeks)} "
          f"eye=({parts.eye_rx:.0f},{parts.eye_ry:.0f}) dx={parts.eye_dx:.0f}")


if __name__ == "__main__":
    keys = [a for a in sys.argv[1:] if not a.startswith("--")] or list(fa.STYLES.keys())
    for k in keys:
        make(k)
