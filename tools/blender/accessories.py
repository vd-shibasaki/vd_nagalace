"""
体とは別に作る飾り（サクライの花・マツオウジ葉将の冠）。docs/19 §3.5。

飾りは体の形と混ぜると半分すけて見えるので、体とは別の小さな部品にし、混ぜるときは
どちらか一方の親の飾りをそのまま乗せる。

  1. 設定画（投影用の絵）の中で、飾りの描かれた所を色で見つける（find_region）
  2. その所をまわりの色で埋めた絵を作り、体の色はそれで焼く（inpaint。元の絵は変えない）
  3. 飾りの形は make_characters.py の手続きモデルと同じ作り方で作り、絵で見つけた位置・大きさに置く
  4. 置き場所は「体の型の頂点の番号」で持つ（全キャラ同じ並びなので、混ぜた体にも同じ所へ乗せられる）

前半（色で探す・埋める）は numpy だけで動く（Blender の外でも試せる）。
"""

import math
from collections import deque

import numpy as np

# 飾りの決まり。view = 探す絵の向き、kind = 作り方
SPECS = {
    "sakurai": [{"name": "Flower", "kind": "flower"}],
    "matsuouji_hashou": [{"name": "Crown", "kind": "crown"}],
}
VIEWS = ("front", "left", "back", "right")


# ------------------------------------------------------------
# 絵の中で飾りを探して消す
# ------------------------------------------------------------

def components(mask):
    """つながった所ごとの番号（0 = なし）と、それぞれの画素数。"""
    h, w = mask.shape
    labels = np.zeros((h, w), np.int32)
    sizes = [0]
    for y0, x0 in zip(*np.nonzero(mask)):
        if labels[y0, x0]:
            continue
        lab = len(sizes)
        labels[y0, x0] = lab
        q = deque([(y0, x0)])
        n = 0
        while q:
            y, x = q.popleft()
            n += 1
            for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                yy, xx = y + dy, x + dx
                if 0 <= yy < h and 0 <= xx < w and mask[yy, xx] and not labels[yy, xx]:
                    labels[yy, xx] = lab
                    q.append((yy, xx))
        sizes.append(n)
    return labels, sizes


def dilate(mask, r):
    out = mask.copy()
    for _ in range(r):
        m = out.copy()
        m[1:] |= out[:-1]
        m[:-1] |= out[1:]
        m[:, 1:] |= out[:, :-1]
        m[:, :-1] |= out[:, 1:]
        out = m
    return out


def fill_holes(mask):
    """まわりから届かない穴を埋める（冠の中の宝石など）。"""
    outside = ~mask
    labels, _ = components(outside)
    edge = set(labels[0]) | set(labels[-1]) | set(labels[:, 0]) | set(labels[:, -1])
    edge.discard(0)
    return mask | (outside & ~np.isin(labels, list(edge)))


def find_region(kind, rgb, sil):
    """
    飾りの描かれた所（bool [h, w]）。見つからなければ None。
    rgb: [h, w, 3]（0〜1、上の行が 0）、sil: キャラの切り抜き（bool）
    """
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    rows = np.where(sil.any(axis=1))[0]
    top, bottom = rows.min(), rows.max()
    yy = np.arange(rgb.shape[0])[:, None]
    if kind == "flower":
        # 花芯（濃い黄）を手がかりに、そこからつながる白い花びらを広げる
        core = sil & (r > 0.9) & (g > 0.62) & (b < 0.45) & (r - b > 0.5)
        labels, sizes = components(core)
        if len(sizes) < 2 or max(sizes[1:]) < 12:
            return None
        seed = labels == int(np.argmax(sizes[1:])) + 1
        cy, cx = np.argwhere(seed).mean(axis=0)
        reach = (bottom - top) * 0.13
        xx = np.arange(rgb.shape[1])[None, :]
        near = (xx - cx) ** 2 + (yy - cy) ** 2 < reach ** 2
        # 白〜クリーム色の花びら（桜色の葉は 青 > 緑、花びらは 緑 >= 青）
        white = (g > 0.78) & (g - b > -0.015)
        cand = sil & near & (white | dilate(seed, 2))
        labels, _ = components(dilate(cand, 1))
        keep = np.isin(labels, np.unique(labels[seed & (labels > 0)]))
        region = fill_holes(dilate(keep, 3))
        return dilate(region, 7)
    if kind == "crown":
        # 金色（上の半分だけ。マントの金の模様と分ける）のいちばん大きなかたまり
        upper = sil & (yy < top + (bottom - top) * 0.5)
        gold = upper & (r > 0.7) & (g > 0.42) & (b < 0.42) & (r - b > 0.4)
        shine = upper & (r > 0.85) & (g > 0.72) & (r - b > 0.2)       # 金の明るい光
        labels, sizes = components(dilate(gold, 4))
        if len(sizes) < 2 or max(sizes[1:]) < 150:
            return None
        keep = labels == int(np.argmax(sizes[1:])) + 1
        keep = fill_holes(keep | (shine & dilate(keep, 6)))
        return dilate(keep, 5)
    raise ValueError(kind)


def inpaint(img, region, sil, smooth=40):
    """
    region の画素を、外側から順にまわりの平均で埋め、そのあと中だけなめらかにする（[h, w, c]）。
    埋める色はキャラの切り抜き sil の中からだけ取る（外の背景の色を混ぜない）。
    """
    out = img.copy()
    region = region & sil
    known = sil & ~region
    todo = region.copy()
    while todo.any():
        acc = np.zeros_like(out)
        cnt = np.zeros(out.shape[:2], np.float32)
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1), (-1, 1), (-1, -1)):
            k = np.roll(known, (dy, dx), axis=(0, 1))
            v = np.roll(out, (dy, dx), axis=(0, 1))
            acc[k] += v[k]
            cnt += k
        ring = todo & (cnt > 0)
        if not ring.any():
            break
        out[ring] = acc[ring] / cnt[ring][:, None]
        known |= ring
        todo &= ~ring
    for _ in range(smooth):
        avg = (np.roll(out, 1, 0) + np.roll(out, -1, 0) + np.roll(out, 1, 1) + np.roll(out, -1, 1)) * 0.25
        out[region] = avg[region]
    return out


# ------------------------------------------------------------
# 飾りを消した投影用の絵（Blender の中で使う）
# ------------------------------------------------------------

def clean_projection(key, src_dir, out_dir):
    """
    key の投影用の絵を out_dir に写し、飾りの描かれた所を消す（色と葉脈の絵）。元の絵は変えない。
    戻り値: {kind: {向き: 飾りの所（bool [h, w]）}}（見つかった向きだけ）
    """
    import os
    import shutil
    import make_characters_hull as mh
    os.makedirs(out_dir, exist_ok=True)
    for f in os.listdir(src_dir):
        if f.startswith(key + "_"):
            shutil.copy2(os.path.join(src_dir, f), os.path.join(out_dir, f))
    found = {}
    for kind in {a["kind"] for a in SPECS.get(key, [])}:
        for view in VIEWS:
            rgba = mh.load_rgba(os.path.join(out_dir, f"{key}_{view}.png"))
            sil = mh.load_rgba(os.path.join(out_dir, f"{key}_{view}_mask.png"))[..., 0] > 0.5
            region = find_region(kind, rgba[..., :3], sil)
            if region is None:
                continue
            found.setdefault(kind, {})[view] = region
            rgba[..., :3] = inpaint(rgba[..., :3], region, sil)
            mh.save_rgba(os.path.join(out_dir, f"{key}_{view}.png"), rgba)
            vein_path = os.path.join(out_dir, f"{key}_{view}_vein.png")
            if os.path.exists(vein_path):
                vein = mh.load_rgba(vein_path)
                vein[region, :3] = 0.0                  # 飾りの所に葉脈は描かない
                mh.save_rgba(vein_path, vein)
    return found


def locate(key, H, regions, proj_dir):
    """
    飾りの中心（m。体の座標）と正面から見た幅を、正面と左の絵から求める（make_characters_hull.carve と同じ合わせ方）。
    """
    import os
    import make_characters_hull as mh

    def frame(view):
        mask = mh.load_mask(os.path.join(proj_dir, f"{key}_{view}_mask.png"))
        rows = np.where(mask.any(axis=1))[0]
        cols = np.where(mask.any(axis=0))[0]
        top, bottom = rows.min(), rows.max()
        return bottom, H / (bottom - top), (cols.min() + cols.max()) * 0.5

    fb, fpx, fmid = frame("front")
    ys, xs = np.nonzero(regions["front"])
    x = ((xs.min() + xs.max()) * 0.5 - fmid) * fpx
    z = (fb - (ys.min() + ys.max()) * 0.5) * fpx
    width = (xs.max() - xs.min()) * fpx
    y = 0.0
    if "left" in regions:
        sb, spx, smid = frame("left")
        _, sxs = np.nonzero(regions["left"])
        y = ((sxs.min() + sxs.max()) * 0.5 - smid) * spx
    return (float(x), float(y), float(z)), float(width)


# ------------------------------------------------------------
# 飾りの形（make_characters.py の手続きモデルと同じ作り方）
# 戻り値: (部品, 外向きを +Z にそろえる回転, 正面から見た幅, 付け根から沈める量)
# ------------------------------------------------------------

def make_flower(name):
    """サクライの花（5枚の花びら・黄色の花芯）。正面（-Y）を向いた直径 約 0.4 の花。"""
    import make_characters as mc
    import naga_common as nc
    from mathutils import Matrix
    flower = mc.leaf_part(name + "_petals", {
        "center": (0.0, 0.0, 0.0), "core": 0.04,
        "lobes": [(90 + k * 72, 0.2, 0.105) for k in range(5)],
        "belly": 0.6, "tip_sharp": 0.4, "notch": (0.2, 0.03),
        "cup": -1.5, "lean": 0.0, "thick": 0.035, "thick_edge": 0.015,
        "palette": {
            "center": nc.hex_color("FFE9B0"), "mid": nc.hex_color("FFEDF2"), "tip": nc.hex_color("FFC4D5"),
            "back_center": nc.hex_color("FFE6EE"), "back_tip": nc.hex_color("FFC0D2"),
            "vein": nc.hex_color("FFE0E8"), "vein_back": nc.hex_color("FFE0E8"),
        },
        "grad": (0.15, 0.3, 0.5, 1.0), "vein_alpha": 0.2, "side_veins": False, "blend": 0.01,
    })
    center = mc.ellipsoid_part(name + "_center", (0.0, -0.04, 0.0), (0.05, 0.03, 0.05),
                               lambda co, n: nc.hex_color("FFD23C"), blend=0.008)
    # 正面（-Y）を +Z（体から外）へ向ける
    return [flower, center], Matrix.Rotation(math.radians(-90), 4, "X"), 0.4, -0.03


def make_crown(name):
    """マツオウジ葉将の王冠（金の輪・5本の角と玉・赤い宝石）。+Z が上、宝石は -Y（正面）。幅 約 0.44。"""
    import make_characters as mc
    import naga_common as nc
    from mathutils import Vector, Matrix
    pieces = [nc.cylinder(name + "_band", (0, 0, -0.05), (0, 0, 0.05), 0.15, 0.17, segments=24)]
    for k in range(5):
        a = (k / 5 - 0.25) * math.pi * 2         # 1本は正面（-Y）の宝石の上
        base = Vector((math.cos(a) * 0.16, math.sin(a) * 0.16, 0.04))
        tip = Vector((math.cos(a) * 0.19, math.sin(a) * 0.19, 0.17))
        pieces.append(nc.cylinder(name + "_spike", base, tip, 0.05, 0.015, segments=10))
        pieces.append(nc.ellipsoid(name + "_ball", tip, (0.03, 0.03, 0.03), segments=10, rings=6))
    gold = mc.Part(nc.join(pieces, name + "_gold"),
                   mc.shaded(nc.hex_color("F5BC3C"), nc.hex_color("B8741E"), -0.09, 0.16), blend=0.006)
    gem = mc.ellipsoid_part(name + "_gem", (0.0, -0.17, 0.0), (0.04, 0.025, 0.05),
                            lambda co, n: nc.hex_color("E8264A"), blend=0.004)
    return [gold, gem], Matrix.Identity(4), 0.44, 0.05


MAKERS = {"flower": make_flower, "crown": make_crown}
TARGET_TRIS = {"flower": 1200, "crown": 900}
TEX = 256


def build(key, spec, body, center, width, out_dir, main_count):
    """
    飾りを作って body の表面に置き、テクスチャを焼く。戻り値: 飾りのオブジェクト（名前 Acc_<name>）。
    center = 絵で見つけた中心（m）、width = 正面から見た幅（m）、main_count = 主の殻の頂点の数（付け根はこの中から選ぶ）
    """
    import os
    import bpy
    import make_characters as mc
    import naga_common as nc
    from mathutils import Vector, Matrix
    from mathutils.bvhtree import BVHTree

    parts, turn, size0, sink = MAKERS[spec["kind"]](spec["name"])
    objs = []
    for p in parts:
        o = p.obj.copy()
        o.data = p.obj.data.copy()
        nc.link(o)
        objs.append(o)
        p.obj.hide_render = True
    acc = nc.join(objs, "Acc_" + spec["name"])
    nc.decimate(acc, TARGET_TRIS[spec["kind"]])
    # 色は形を動かす前に焼く（部品の色の関数は原点のまわりの座標で作ってある）
    keep, mc.PROJECTION = mc.PROJECTION, None
    img = mc.bake_texture(acc, parts, os.path.join(out_dir, f"tex_{key}_{spec['name'].lower()}.png"), size=TEX)
    mc.PROJECTION = keep
    for p in parts:
        bpy.data.objects.remove(p.obj, do_unlink=True)

    # 置き場所: 絵の中心にいちばん近い体の表面。向き: その面の法線（冠は上へ、花は正面へ寄せる）
    bvh = BVHTree.FromObject(body, bpy.context.evaluated_depsgraph_get())
    q, n, _, _ = bvh.find_nearest(Vector(center))
    if spec["kind"] == "crown":
        up = (n + Vector((0, 0, 0.5))).normalized()             # 設定画のように、面の傾きに沿って少し傾ける
    else:
        up = (n + Vector((0, -0.5, 0.15))).normalized()          # 花はおもに正面へ向ける（面から浮きすぎない程度に）
    fwd = Vector((0, -1, 0))
    fwd = (fwd - up * fwd.dot(up)).normalized()                  # 正面（-Y）にいちばん近い、up に直交する向き
    side = (-fwd).cross(up)
    rot = Matrix((side, -fwd, up)).transposed().to_4x4()          # 列 = 飾りの +X, +Y, +Z
    s = width / size0
    place = Matrix.Translation(q + up * (sink * s)) @ rot @ Matrix.Diagonal((s, s, s, 1.0)) @ turn
    acc.data.transform(place)
    acc.data.update()
    nc.shade_smooth(acc)

    # 付け根の頂点（主の殻の中で付け根にいちばん近いもの）と、向きを決めるとなりの頂点
    co = np.array([v.co[:] for v in body.data.vertices[:main_count]])
    anchor = int(np.argmin(((co - np.array(q[:])) ** 2).sum(axis=1)))
    nb = next(e.vertices[1] if e.vertices[0] == anchor else e.vertices[0]
              for e in body.data.edges if anchor in e.vertices[:])
    acc["anchor"] = anchor
    acc["anchor_nb"] = int(nb)
    acc["kind"] = spec["kind"]
    acc.data.materials.clear()
    acc.data.materials.append(material(acc.name, img))
    return acc


def material(name, img):
    """確認用レンダリングの飾りのマテリアル（焼いたテクスチャ）。"""
    import bpy
    mat = bpy.data.materials.new("Mat_" + name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes["Principled BSDF"]
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = img
    img.alpha_mode = "CHANNEL_PACKED"
    uv = nt.nodes.new("ShaderNodeUVMap")
    uv.uv_map = "UV"
    nt.links.new(uv.outputs["UV"], tex.inputs["Vector"])
    nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.3
    return mat


# ------------------------------------------------------------
# 混ぜた体に乗せ直す
# ------------------------------------------------------------

def anchor_frame(co, nor, i, j):
    """頂点 i の位置と、(となりの頂点 j への向き, その直交, 法線) を列にした回転。"""
    o = co[i]
    n = nor[i] / max(np.linalg.norm(nor[i]), 1e-9)
    t = co[j] - o
    t = t - n * t.dot(n)
    t = t / max(np.linalg.norm(t), 1e-9)
    return o, np.stack([t, np.cross(n, t), n], axis=1)


def retarget(acc_co, anchor, nb, co_old, nor_old, co_new, nor_new, scale=1.0):
    """飾りの頂点 [k, 3] を、元の体の付け根の向きから、新しい体の付け根の向きへ写す。"""
    o0, r0 = anchor_frame(co_old, nor_old, anchor, nb)
    o1, r1 = anchor_frame(co_new, nor_new, anchor, nb)
    local = (acc_co - o0) @ r0                  # 元の付け根から見た位置
    return o1 + (local * scale) @ r1.T
