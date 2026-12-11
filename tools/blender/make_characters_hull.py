"""
設定画の4面図（Tripo 用に作った顔なしの絵）から、Blender でキャラの形を削り出して FBX にする。

  python -I Tools/prepare_projection.py <key> ...        （先に実行。art_reference/projection/ を作る）
  blender -b --factory-startup --python Tools/blender/make_characters_hull.py -- [key ...] [--preview] [--ortho] [--no-export]

形の作り方（シルエットからの立体化）:
  1. 正面の絵の輪郭（x-z）と、横の絵の輪郭（y-z）の両方に入る所だけを残す（ボクセル）
  2. ただし前後の厚みは、正面の輪郭のふちに近いほど薄くする（葉のふちが板のように厚くならないように。
     断面がだ円になる。横から見た厚みは絵のまま）
  3. ボクセルの面をつないでなめらかにし、約 9,000 tris に減らす
  4. 4面の絵を表面に投影して色をテクスチャに焼く（make_characters.Projection / bake_texture）
  5. 顔の位置に表情アトラスを貼る曲面を作る
出力は make_characters.py と同じ（Assets/NagaRace/Art/Models/Characters/chr_<key>.fbx と tex_<key>.png）。
"""

import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import naga_common as nc  # noqa: E402
import make_characters as mc  # noqa: E402
from naga_common import Vector  # noqa: E402

VOXEL = 0.0075
# 少なめのポリゴン（handoff の目安 3,000〜6,000 tris）
TARGET_TRIS = 5000
# 絵の高さ（m）。今までのモデルと同じ大きさにそろえる
HEIGHT = {
    "akane": 1.1, "ichousuke": 1.22, "hasumaru": 1.27, "sakurai": 1.15,
    "donguri": 1.04, "warumomiji": 1.22, "kurogashi": 1.24, "matsuouji_hashou": 1.49,
}
# 顔の曲面の大きさ（m）。表情アトラスの1マスがこの正方形に乗る
FACE_SIZE = {
    "akane": 0.72, "ichousuke": 0.74, "hasumaru": 0.74, "sakurai": 0.72,
    "donguri": 0.7, "warumomiji": 0.7, "kurogashi": 0.7, "matsuouji_hashou": 0.62,
}
# 足: (左右の位置 x, 半径 x, y, z)。前後の位置は横の絵の、足の高さでいちばん前の所に合わせる
FEET = {
    "akane": (0.27, 0.115, 0.125, 0.095), "ichousuke": (0.24, 0.11, 0.12, 0.09), "hasumaru": (0.25, 0.12, 0.13, 0.095),
    "sakurai": (0.24, 0.115, 0.125, 0.095), "donguri": (0.25, 0.11, 0.12, 0.09), "warumomiji": (0.25, 0.11, 0.12, 0.09),
    "kurogashi": (0.24, 0.11, 0.115, 0.085), "matsuouji_hashou": (0.2, 0.1, 0.1, 0.07),
}
# 断面のだ円の強さ（大きいほど左右の端が薄く、真ん中が丸くふくらむ）
ROUND = {"default": 0.75, "donguri": 0.5}
# 葉のふちを薄くする幅（m）。大きいほど丸くふくらむ
TAPER = {"default": 0.26, "donguri": 0.45, "hasumaru": 0.3}
# 横の絵の輪郭をぼかしてならす半径（画素）。重なった葉のふちの小さな段が、そのまま頭の段差として削り出されるのを防ぐ
SIDE_SMOOTH = {"hasumaru": 30}


def smooth_mask(mask, radius):
    """マスクをぼかしてから半分で切り直す（小さな段・切れ込みを丸める）。radius は画素。"""
    import numpy as np
    if radius <= 0:
        return mask
    x = np.arange(-radius * 2, radius * 2 + 1, dtype=np.float32)
    kernel = np.exp(-0.5 * (x / radius) ** 2)
    kernel /= kernel.sum()
    a = mask.astype(np.float32)
    a = np.apply_along_axis(lambda r: np.convolve(r, kernel, mode="same"), 0, a)
    a = np.apply_along_axis(lambda r: np.convolve(r, kernel, mode="same"), 1, a)
    return a > 0.5


def load_mask(path):
    import bpy
    import numpy as np
    img = bpy.data.images.load(path, check_existing=False)
    img.colorspace_settings.name = "Non-Color"
    w, h = img.size
    a = np.array(img.pixels[:], np.float32).reshape(h, w, img.channels)[::-1, :, 0] > 0.5
    bpy.data.images.remove(img)
    return a


def distance_inside(mask, limit):
    """マスクの中の各画素から、外までの距離（画素）。limit 画素で打ち切る（4近傍の削り取りを数える）。"""
    import numpy as np
    dist = np.zeros(mask.shape, np.float32)
    cur = mask.copy()
    for i in range(int(limit)):
        if not cur.any():
            break
        dist[cur] += 1
        cur = cur & np.roll(cur, 1, 0) & np.roll(cur, -1, 0) & np.roll(cur, 1, 1) & np.roll(cur, -1, 1)
    return dist


# 体と葉を分けて作るキャラ（正面の絵で、葉が体のうしろに大きく広がるもの）。
# 正面と横の輪郭を重ねるだけだと、うしろの葉が顔のまわりまで前に出て、フードをかぶったような塊になるため。
#   body: 丸い体（正面の絵の画素で 中心の列・行, 半幅, 半高 / 横の絵の画素で 中心の列, 半幅）
#   leaf: 体のうしろに立つ1枚の葉（厚み m, 左右のふちが前へ反る量 m）
PARTS = {
    "hasumaru": {
        "body": {"front": (259.5, 268.0, 140.0, 114.0), "side": (128.0, 84.0), "power": 2.3},
        "leaf": {"thick": 0.05, "cup": 0.24},
    },
}


def carve_parts(key, spec, front, side, H):
    """体（丸いかたまり）と、そのうしろに立つ1枚の葉を別々に削り出して合わせる。"""
    import numpy as np

    def frame(mask):
        rows = np.where(mask.any(axis=1))[0]
        cols = np.where(mask.any(axis=0))[0]
        top, bottom = rows.min(), rows.max()
        px = H / (bottom - top)
        mid = (cols.min() + cols.max()) * 0.5
        return top, bottom, px, mid, (cols.max() - cols.min()) * px

    ft, fb, fpx, fmid, width = frame(front)
    st, sb, spx, smid, depth = frame(side)
    xs = np.arange(-width / 2 - 0.03, width / 2 + 0.03, VOXEL)
    ys = np.arange(-depth / 2 - 0.03, depth / 2 + 0.03, VOXEL)
    zs = np.arange(0.0, H + 0.02, VOXEL)
    X, Y, Z = np.meshgrid(xs, ys, zs, indexing="ij")

    # --- 体: 正面・横の楕円を合わせた丸いかたまり（下は少し平ら）
    b = spec["body"]
    fcol, frow, fax, faz = b["front"]
    scol, say = b["side"]
    cx = (fcol - fmid) * fpx
    cz = (fb - frow) * fpx
    cy = (scol - smid) * spx
    ax, az, ay = fax * fpx, faz * fpx, say * spx
    p = b["power"]
    body = (np.abs((X - cx) / ax) ** p + np.abs((Y - cy) / ay) ** p + np.abs((Z - cz) / az) ** p) <= 1.0
    body &= Z >= 0.015

    # --- 葉: 正面の輪郭の形で、横の絵のいちばんうしろに沿って立つ。左右のふちほど前へ反る（体を包むように）
    leaf = spec["leaf"]
    fc = np.clip(np.round(fmid + X[:, 0, :] / fpx).astype(int), 0, front.shape[1] - 1)
    fr = np.clip(np.round(fb - Z[:, 0, :] / fpx).astype(int), 0, front.shape[0] - 1)
    front_in = front[fr, fc]  # [x, z]
    fdist = distance_inside(front, 0.06 / fpx + 2) * fpx
    rim = np.sqrt(np.clip(fdist[fr, fc] / 0.06, 0.0, 1.0))  # ふちほど薄く（丸いふち）
    half = np.zeros(len(zs))
    rear = np.full(len(zs), np.nan)
    for k in range(len(zs)):
        cols_in = np.where(front_in[:, k])[0]
        if len(cols_in):
            half[k] = max(abs(xs[cols_in[0]]), abs(xs[cols_in[-1]]))
        row = int(np.clip(round(sb - zs[k] / spx), 0, side.shape[0] - 1))
        cols = np.where(side[row])[0]
        if len(cols):
            rear[k] = (cols.max() - smid) * spx
    ok = ~np.isnan(rear)
    rear = np.interp(np.arange(len(zs)), np.where(ok)[0], rear[ok])
    t = leaf["thick"]
    u = X[:, 0, :] / np.maximum(half[None, :], 1e-3)
    surface = rear[None, :] - t * 0.5 - leaf["cup"] * u ** 2  # [x, z]
    allowed = t * 0.5 * np.maximum(rim, 0.35)
    leaf_in = front_in[:, None, :] & (np.abs(Y - surface[:, None, :]) <= allowed[:, None, :])

    inside = body | leaf_in
    # 足（小さな丸）。前後の位置は体の前のふちに合わせる
    fx, rx, ry, rz = FEET.get(key, FEET["akane"])
    fy = cy - ay * 0.62
    body_feet = body.copy()
    for sx in (-1, 1):
        d = ((X - sx * fx) / rx) ** 2 + ((Y - fy) / ry) ** 2 + ((Z - rz) / rz) ** 2
        inside |= d <= 1.0
        body_feet |= d <= 1.0
    info = {"xs": xs, "ys": ys, "zs": zs, "front": front, "fpx": fpx, "fb": fb, "fmid": fmid,
            "feet": [(sx * fx, fy, rz, max(rx, ry, rz)) for sx in (1, -1)],
            "body": (cx, cy, cz, ax, ay, az, p),
            # 部品ごとの形（make_characters_fit.py が体と葉を別々に型へ写すのに使う）。
            # 葉は y = surface ± allowed の板（[x, z] ごと。front_in の所だけ）
            "parts": {"body_feet": body_feet, "leaf_surface": surface, "leaf_allowed": allowed, "leaf_front_in": front_in}}
    return inside, info


class BodyFirstProjection:
    """
    体と葉を分けたキャラの色。葉は4面の絵をそのまま投影する。
    体は正面の絵だけを使い（横・うしろの絵は体の所に葉が描かれているので、体に葉のすじが乗る）、
    正面の絵でも暗い葉の色の所（体のふちのうしろに見えている葉）は体の色にする。
    """

    BODY = (0.80, 0.91, 0.74)

    def __init__(self, base, body):
        self.base = base
        self.body = body

    @property
    def ok(self):
        return self.base.ok

    def is_body(self, co):
        cx, cy, cz, ax, ay, az, p = self.body
        return (abs((co.x - cx) / ax) ** p + abs((co.y - cy) / ay) ** p + abs((co.z - cz) / az) ** p) <= 1.08 or (co.z < 0.2 and co.y < cy)

    def __call__(self, co, n):
        if not self.is_body(co):
            return self.base(co, n)
        c, vein = self.base._sample("front", co)
        lum = max(c[0], c[1], c[2])
        # 暗い（葉の）色ほど体の色へ寄せる
        k = nc.smoothstep(0.86, 0.72, lum)
        c = tuple(c[i] * (1 - k) + self.BODY[i] * k for i in range(3))
        return c, vein * (1 - k)


def carve(key):
    """ボクセルで形を削り出す。戻り値: (inside[x, y, z] の bool 配列, 原点の座標, ボクセルの大きさ, 補助情報)"""
    import numpy as np
    H = HEIGHT[key]
    if key in PARTS:
        # 葉のふちのぎざぎざ（絵の切り抜きの小さな欠け）をならす
        front = smooth_mask(load_mask(os.path.join(mc.PROJ_DIR, f"{key}_front_mask.png")), 8)
        side = smooth_mask(load_mask(os.path.join(mc.PROJ_DIR, f"{key}_left_mask.png")), SIDE_SMOOTH.get(key, 0))
        return carve_parts(key, PARTS[key], front, side, H)
    front = load_mask(os.path.join(mc.PROJ_DIR, f"{key}_front_mask.png"))
    side = smooth_mask(load_mask(os.path.join(mc.PROJ_DIR, f"{key}_left_mask.png")), SIDE_SMOOTH.get(key, 0))

    def frame(mask):
        rows = np.where(mask.any(axis=1))[0]
        cols = np.where(mask.any(axis=0))[0]
        top, bottom = rows.min(), rows.max()
        px = H / (bottom - top)
        mid = (cols.min() + cols.max()) * 0.5
        return top, bottom, px, mid, (cols.max() - cols.min()) * px

    ft, fb, fpx, fmid, width = frame(front)
    st, sb, spx, smid, depth = frame(side)
    taper = TAPER.get(key, TAPER["default"])
    fdist = distance_inside(front, taper / fpx + 2) * fpx

    xs = np.arange(-width / 2 - 0.03, width / 2 + 0.03, VOXEL)
    ys = np.arange(-depth / 2 - 0.03, depth / 2 + 0.03, VOXEL)
    zs = np.arange(0.0, H + 0.02, VOXEL)
    X, Z = np.meshgrid(xs, zs, indexing="ij")
    fc = np.clip(np.round(fmid + X / fpx).astype(int), 0, front.shape[1] - 1)
    fr = np.clip(np.round(fb - Z / fpx).astype(int), 0, front.shape[0] - 1)
    front_in = front[fr, fc]                     # [x, z]
    thin = np.sqrt(np.clip(fdist[fr, fc] / taper, 0.0, 1.0))  # ふちほど 0
    # 高さごとの左右の半幅（正面の絵）。断面を左右の端へ向かってだ円に薄くし、顔のまわりを丸いドームにする
    half = np.zeros(len(zs))
    for k in range(len(zs)):
        cols_in = np.where(front_in[:, k])[0]
        if len(cols_in):
            half[k] = max(abs(xs[cols_in[0]]), abs(xs[cols_in[-1]]))
    ell = np.sqrt(np.clip(1.0 - (X / np.maximum(half[None, :], 1e-3)) ** 2, 0.0, 1.0)) ** ROUND.get(key, ROUND["default"])
    thin = np.minimum(thin, np.maximum(ell, 0.12))

    Y, Z2 = np.meshgrid(ys, zs, indexing="ij")
    sc = np.clip(np.round(smid + Y / spx).astype(int), 0, side.shape[1] - 1)
    sr = np.clip(np.round(sb - Z2 / spx).astype(int), 0, side.shape[0] - 1)
    side_in = side[sr, sc]                       # [y, z]
    # 高さごとの、横から見た厚みの中心と半分の厚み
    yc = np.zeros(len(zs))
    hd = np.zeros(len(zs))
    for k in range(len(zs)):
        col = np.where(side_in[:, k])[0]
        if len(col):
            yc[k] = (ys[col[0]] + ys[col[-1]]) * 0.5
            hd[k] = (ys[col[-1]] - ys[col[0]]) * 0.5

    inside = front_in[:, None, :] & side_in[None, :, :]
    allowed = np.maximum(0.025, hd[None, None, :] * thin[:, None, :])
    inside &= np.abs(ys[None, :, None] - yc[None, None, :]) <= allowed
    # 足（小さな丸）を足す
    fx, rx, ry, rz = FEET.get(key, FEET["akane"])
    k = int(np.clip(round(rz / VOXEL), 0, len(zs) - 1))
    col = np.where(side_in[:, k])[0]
    fy = (ys[col[0]] + ry * 0.95) if len(col) else -0.2
    for sx in (-1, 1):
        d = ((xs[:, None, None] - sx * fx) / rx) ** 2 + ((ys[None, :, None] - fy) / ry) ** 2 + ((zs[None, None, :] - rz) / rz) ** 2
        inside |= d <= 1.0
    info = {"xs": xs, "ys": ys, "zs": zs, "front": front, "fpx": fpx, "fb": fb, "fmid": fmid,
            "feet": [(sx * fx, fy, rz, max(rx, ry, rz)) for sx in (1, -1)]}
    return inside, info


def voxels_to_mesh(name, inside, info):
    """外に面したボクセルの面だけで閉じたメッシュを作る。"""
    import numpy as np
    xs, ys, zs = info["xs"], info["ys"], info["zs"]
    v = VOXEL
    pad = np.pad(inside, 1)
    verts, faces = [], []
    idx = np.argwhere(inside)
    # 6方向: (ずれ, 面の4つの角)
    corners = {
        (1, 0, 0): [(1, 0, 0), (1, 1, 0), (1, 1, 1), (1, 0, 1)],
        (-1, 0, 0): [(0, 0, 0), (0, 0, 1), (0, 1, 1), (0, 1, 0)],
        (0, 1, 0): [(0, 1, 0), (0, 1, 1), (1, 1, 1), (1, 1, 0)],
        (0, -1, 0): [(0, 0, 0), (1, 0, 0), (1, 0, 1), (0, 0, 1)],
        (0, 0, 1): [(0, 0, 1), (1, 0, 1), (1, 1, 1), (0, 1, 1)],
        (0, 0, -1): [(0, 0, 0), (0, 1, 0), (1, 1, 0), (1, 0, 0)],
    }
    origin = np.array([xs[0], ys[0], zs[0]]) - v * 0.5
    all_verts, all_faces, count = [], [], 0
    for d, cs in corners.items():
        nb = pad[1 + idx[:, 0] + d[0], 1 + idx[:, 1] + d[1], 1 + idx[:, 2] + d[2]]
        sel = idx[~nb]
        p = origin + sel * v                                  # [n, 3]
        quad = p[:, None, :] + np.array(cs)[None, :, :] * v    # [n, 4, 3]
        all_verts.append(quad.reshape(-1, 3))
        all_faces.append(count + np.arange(len(sel) * 4).reshape(-1, 4))
        count += len(sel) * 4
    verts = np.concatenate(all_verts)
    faces = np.concatenate(all_faces)
    import bpy
    mesh = bpy.data.meshes.new(name)
    mesh.vertices.add(len(verts))
    mesh.vertices.foreach_set("co", verts.astype(np.float32).ravel())
    mesh.loops.add(len(faces) * 4)
    mesh.loops.foreach_set("vertex_index", faces.astype(np.int32).ravel())
    mesh.polygons.add(len(faces))
    mesh.polygons.foreach_set("loop_start", (np.arange(len(faces)) * 4).astype(np.int32))
    mesh.polygons.foreach_set("loop_total", np.full(len(faces), 4, np.int32))
    mesh.update()
    obj = nc.link(bpy.data.objects.new(name, mesh))
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.remove_doubles(threshold=v * 0.1)
    # 面の向きを外向きにそろえる（向きが混ざると、ボクセルでつなぐときに外側が中身として埋まる）
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    return obj


FACE_OUT = os.path.join(nc.PROJECT, "Assets", "NagaRace", "Art", "Textures", "Faces")
FACE_BASE = os.path.join(nc.PROJECT, "art_reference", "faces")


def load_rgba(path):
    import bpy
    import numpy as np
    img = bpy.data.images.load(path, check_existing=False)
    img.colorspace_settings.name = "Non-Color"
    w, h = img.size
    a = np.array(img.pixels[:], np.float32).reshape(h, w, img.channels)[::-1]
    bpy.data.images.remove(img)
    if a.shape[2] == 3:
        a = np.concatenate([a, np.ones((h, w, 1), np.float32)], axis=2)
    return a


def save_rgba(path, a):
    import bpy
    h, w = a.shape[:2]
    img = bpy.data.images.new(os.path.basename(path), w, h, alpha=True)
    img.colorspace_settings.name = "Non-Color"
    img.pixels.foreach_set(a[::-1].ravel())
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)


def build_face_atlas(key, info, face_z, size):
    """
    表情アトラス: 00（ふつう）に設定画の顔（目・口・ほっぺ）をそのまま切り抜いて入れ、ほかの表情は描いたもの（Tools/make_face_atlas.py）を使う。
    顔の曲面は正面からまっすぐ投影した四角なので、設定画の正面の絵の同じ範囲を切り抜けば位置も大きさもそのまま合う。
    """
    import numpy as np
    layer_path = os.path.join(mc.PROJ_DIR, f"{key}_front_face.png")
    base_path = os.path.join(FACE_BASE, f"{key}_atlas.png")
    if not os.path.exists(layer_path) or not os.path.exists(base_path):
        print(f"  face atlas: 素材がないので作らない（{key}）")
        return None
    layer = load_rgba(layer_path)
    atlas = load_rgba(base_path)
    cell = atlas.shape[0] // 4
    px, fb, fmid = info["fpx"], info["fb"], info["fmid"]
    # セルの画素 (i: 上から, j: 左から) → 世界の (x, z) → 絵の (row, col)
    jj, ii = np.meshgrid(np.arange(cell), np.arange(cell))
    x = (jj + 0.5) / cell * size - size / 2
    z = face_z + size / 2 - (ii + 0.5) / cell * size
    col = fmid + x / px
    row = fb - z / px
    h, w = layer.shape[:2]
    c0 = np.clip(np.floor(col).astype(int), 0, w - 2)
    r0 = np.clip(np.floor(row).astype(int), 0, h - 2)
    fc = np.clip(col - c0, 0, 1)[..., None]
    fr = np.clip(row - r0, 0, 1)[..., None]
    out = (layer[r0, c0] * (1 - fc) * (1 - fr) + layer[r0, c0 + 1] * fc * (1 - fr)
           + layer[r0 + 1, c0] * (1 - fc) * fr + layer[r0 + 1, c0 + 1] * fc * fr)
    atlas[0:cell, 0:cell] = out
    # 00 のマスと設定画（projection の絵）の対応を残す（Tools/make_face_expressions.py が顔の地を同じ位置に写すのに使う）
    import json
    with open(os.path.join(mc.PROJ_DIR, f"{key}_face_map.json"), "w", encoding="utf-8") as f:
        json.dump({"cell": int(cell), "size": float(size), "face_z": float(face_z), "px": float(px), "fb": float(fb), "fmid": float(fmid)}, f)
    path = os.path.join(FACE_OUT, f"face_{key}.png")
    save_rgba(path, atlas)
    print(f"  face atlas -> {os.path.basename(path)}")
    return path


def load_face_table():
    """Tools/prepare_projection.py の FACE（顔を消した範囲）を読む（Blender の Python には PIL がないので、import せずに値だけ読む）。"""
    import ast
    src = open(os.path.join(nc.PROJECT, "Tools", "prepare_projection.py"), encoding="utf-8").read()
    tree = ast.parse(src)
    for node in tree.body:
        if isinstance(node, ast.Assign) and getattr(node.targets[0], "id", "") == "FACE":
            return ast.literal_eval(node.value)
    raise RuntimeError("FACE が見つからない")


def build_character(key, args):
    nc.reset()
    inside, info = carve(key)
    body = voxels_to_mesh("Body", inside, info)
    # ボクセルの段差が残ると、法線の段で投影の色にすじが出るので、強めにならす
    nc.remesh(body, 0.014, smooth_iterations=40, smooth_factor=0.7)
    nc.decimate(body, TARGET_TRIS)
    nc.shade_smooth(body)

    H = HEIGHT[key]
    # 顔の位置: prepare_projection.FACE の正面の中心（絵の高さに対する割合）
    face_table = load_face_table()
    cx, cy, rx, ry = face_table.get(key, {}).get("front", face_table["default"]["front"])
    face_z = (1.0 - cy) * H
    size = FACE_SIZE.get(key, 0.7)

    # 葉らしさ: 顔のまわりの正面と足は 0（個体の色のずれを掛けない所）
    def mask_fn(co, n):
        d = math.hypot(co.x / 1.1, co.z - face_z)
        front = nc.smoothstep(0.3, -0.4, n.y)
        body_k = (1.0 - nc.smoothstep(size * 0.42, size * 0.7, d)) * front
        feet = 1.0 - nc.smoothstep(0.1, 0.17, co.z)
        return (1.0 - max(body_k, feet), 0.0)

    mc.PROJECTION = mc.Projection(key, body)
    if not mc.PROJECTION.ok:
        raise RuntimeError(f"{key}: 投影用の絵がありません（Tools/prepare_projection.py を先に実行）")
    if "body" in info:
        mc.PROJECTION = BodyFirstProjection(mc.PROJECTION, info["body"])
    mc.BAKED = mc.bake_texture(body, None, os.path.join(mc.OUT_DIR, f"tex_{key}.png"),
                               fns=(lambda co, n: (1.0, 1.0, 1.0), mask_fn))
    face = nc.face_patch(body, (0.0, face_z), size, size, steps=16, offset=0.006)
    mc.ATLAS_OVERRIDE = build_face_atlas(key, info, face_z, size)
    print(f"[{key}] tris={nc.triangle_count(body)} face_z={face_z:.2f}")
    if "--preview" in args:
        mc.render_preview(key, body, face)
    if "--ortho" in args:
        mc.render_ortho(key, body, face)
    if "--no-export" not in args:
        export_rigged(key, body, face, info)


def export_rigged(key, body, face, info, extra=()):
    """
    骨とアニメーションを付けて書き出す。Unity で +Z が正面になるよう、先に形を Z 軸まわりに 180° 回して
    +Y を正面にしてから骨を作る（骨とアニメーションは回さずに書き出せる）。
    extra = 体と一緒に動かす別の部品（飾りなど）。
    """
    import bpy
    import rig_character as rc
    from mathutils import Matrix
    flip = Matrix.Rotation(math.pi, 4, "Z")
    for o in (body, face, *extra):
        o.data.transform(flip)
        o.data.update()
    H = HEIGHT[key]
    feet = [(-x, -y, z, r) for (x, y, z, r) in info["feet"]]
    fv = [v.co for v in face.data.vertices]
    face_center = (sum(v.y for v in fv) / len(fv), sum(v.z for v in fv) / len(fv))
    arm = rc.rig(body, face, H, feet, face_center)
    for o in extra:
        rc.skin(o, arm, H, feet)
    path = os.path.join(mc.OUT_DIR, f"chr_{key}.fbx")
    rc.export_fbx(path, [body, face, *extra], arm)
    if "--anim-preview" in nc.args():
        render_walk(key, body, face, arm)
    print(f"  rigged -> {os.path.basename(path)}")


def render_walk(key, body, face, arm):
    """確認用: 歩き（Walk）を斜め前から数コマ描いて並べる。"""
    import bpy
    act = bpy.data.actions.get("Walk")
    arm.animation_data.action = act
    cam = bpy.context.scene.camera
    scene = bpy.context.scene
    scene.render.resolution_x = scene.render.resolution_y = 480
    scene.render.film_transparent = False
    cam.data.type = "PERSP"
    target = Vector((0, 0, HEIGHT[key] * 0.45))
    a = math.radians(35)
    cam.location = target + Vector((math.sin(a), math.cos(a), 0.35)) * 4.8   # +Y 正面を斜め前から
    cam.rotation_euler = (target - cam.location).to_track_quat("-Z", "Y").to_euler()
    for i, f in enumerate((0, 6, 12, 18)):
        scene.frame_set(f)
        scene.render.filepath = os.path.join(mc.PREVIEW_DIR, f"{key}_walk_{i}.png")
        bpy.ops.render.render(write_still=True)


def main():
    args = nc.args()
    keys = [k for k in args if not k.startswith("--")] or list(HEIGHT.keys())
    for key in keys:
        build_character(key, args)


if __name__ == "__main__":
    main()
