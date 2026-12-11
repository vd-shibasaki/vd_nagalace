"""
今のキャラの形（make_characters_hull.py の削り出し）を、全キャラ共通の型に写し取って書き出す。

  blender -b --factory-startup --python tools/blender/make_characters_fit.py -- [key ...] [--preview] [--ortho] [--no-export]

ねらい（docs/19 §3）:
  形と色は今のモデルのまま変えず、頂点の数・並び・UV だけを全キャラで同じにする。
  そうすると、2つの種族の頂点の位置とテクスチャを同じ割合で混ぜるだけで、中間の形と色が作れる。

作り方:
  1. 今までどおり絵から形を削り出す（hull と同じ）
  2. 共通の型 = 主の殻（細かく分けた立方体を球にしたもの）＋葉の板（頂点数・並び・UV は全キャラ同じ）。
     主の殻を体の中心から外側に置き、中心に向かって光線を飛ばして、いちばん外の面に貼り付ける（同じ番号の頂点は、
     どのキャラでも中心から同じ向きにある）。葉の板は、葉が体を包むキャラ（ハスマル）だけ葉の形に当てはめ、
     ほかは体の中に畳んで隠す
  3. 葉先に頂点が足りなくならないよう、面に沿って頂点をならしてから面に戻す、を数回くり返す
  4. 色は今までどおり絵を投影して焼く（UV は型のものをそのまま使う）

出力は Unity の外（art_work/characters_fit/）。Unity にはまだ入れない。
"""

import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import naga_common as nc  # noqa: E402
import make_characters as mc  # noqa: E402
import make_characters_hull as mh  # noqa: E402
import accessories as ac  # noqa: E402
from naga_common import Vector  # noqa: E402

OUT_DIR = os.path.join(nc.PROJECT, "art_work", "characters_fit")
PREVIEW_DIR = os.path.normpath(os.path.join(nc.PROJECT, "..", "shots", "models", "fit"))
# 立方体の1辺の分割数。頂点 = 6N^2 + 2、三角形 = 12N^2（N=22 で 2,906 頂点・5,808 三角形）
CUBE_N = 22
RELAX_STEPS = 30
# 曲がりの強い所に頂点を集める強さ
CURV_WEIGHT = 14.0
# 細い出っぱりを留める: 型の面からこれ以上離れた所（m）を、この間隔で、この回数まで
PIN_ERR = 0.012
PIN_GAP = 0.035
PIN_ROUNDS = 4
# くぎ留めを使うキャラ（ほかは留めると、ふちの細かな所で面がしわになる）
PIN_KEYS = {"donguri"}
# 型の2つめの部品「葉の板」の分割数（頂点 = 6N^2 + 2。N=12 で 866 頂点・1,728 三角形）。
# 葉が体をフードのように包むキャラ（ハスマル）は、体と葉を1つの殻では写せない（内側のすき間に型が入れず、しわになる）。
# そこで型を「主の殻」＋「葉の板」の2部品にする。板を使うのは make_characters_hull.PARTS のキャラだけで、
# ほかのキャラは板を体の中心に小さく畳んで見えなくする（頂点の数・並びは全キャラ同じ）
PLATE_N = 12
# 葉の板を使わないキャラで、板を葉の裏から内側へ入れる深さ（m）
PLATE_TUCK = 0.02
# テクスチャの大きさ。主の殻は下半分・葉の板は上半分（表と裏の円）に入れるので、今の 1024 と同じ細かさになるよう 2048
TEX = 2048
# 型の中心（絵の高さに対する割合）。どのキャラでも同じ割合にして、頂点の向きをそろえる
CENTER_Z = 0.45


def make_template(name, n, plate=False):
    """
    細かく分けた立方体を球にした殻を作る（半径 1）。
    UV: 主の殻は立方体の6面を 3x2 のマスにして下半分（v 0〜0.5）に、
        葉の板は球の前半分（-Y）を左上の円、うしろ半分を右上の円に入れる（板の表と裏）。
    """
    import bpy
    import bmesh
    mesh = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=2.0)
    bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=n - 1, use_grid_fill=True)
    uv = bm.loops.layers.uv.new("UV")
    cells = {(0, 1): (0, 0), (0, -1): (1, 0), (1, 1): (2, 0), (1, -1): (0, 1), (2, 1): (1, 1), (2, -1): (2, 1)}
    for f in bm.faces:
        c = f.calc_center_median()
        if plate:
            front = c.y < 0
            cu = 0.25 if front else 0.75
            for loop in f.loops:
                co = loop.vert.co.normalized()
                loop[uv].uv = (cu + co.x * (1 if front else -1) * 0.24, 0.75 + co.z * 0.24)
            continue
        # 立方体の6面を 3x2 のマスに並べる（面の向き → マス、面の上の2軸 → マスの中の位置）
        ax = max(range(3), key=lambda i: abs(c[i]))
        sg = 1 if c[ax] > 0 else -1
        cu, cv = cells[(ax, sg)]
        a, b = [i for i in range(3) if i != ax]
        for loop in f.loops:
            co = loop.vert.co
            u = (co[a] * sg + 1) / 2
            w = (co[b] + 1) / 2
            loop[uv].uv = ((cu + 0.03 + u * 0.94) / 3, (cv + 0.03 + w * 0.94) / 4)
    for v in bm.verts:
        v.co = v.co.normalized()
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def fit_plate(plate, xs, zs, surf, allowed, fin, shrink=0.98):
    """
    葉の板（球）を、板 y = surf ± allowed（[x, z] ごと。fin の所だけ）に写す。
    球の点 (dx, dy, dz) → 正面から見た葉の中の位置 = 中心 + 輪郭までの長さ × shrink × (dx, dz)、
    前半分（dy < 0）は板の表、うしろ半分は裏。球の赤道が葉のふちになり、ふちは丸く閉じる。
    """
    import numpy as np
    dx_, dz_ = xs[1] - xs[0], zs[1] - zs[0]
    ii, kk = np.nonzero(fin)
    c = np.array([xs[ii].mean(), zs[kk].mean()])
    step = dx_ * 0.5

    def inside(x, z):
        i = int(round((x - xs[0]) / dx_))
        k = int(round((z - zs[0]) / dz_))
        return 0 <= i < len(xs) and 0 <= k < len(zs) and bool(fin[i, k])

    # 中心から向きごとの、輪郭までの長さ（360 方向。少しならす）
    na = 360
    radius = np.zeros(na)
    for j in range(na):
        t = 2 * math.pi * j / na
        d = np.array([math.cos(t), math.sin(t)])
        r = 0.0
        while inside(*(c + d * (r + step))):
            r += step
        radius[j] = r
    radius = np.convolve(np.concatenate([radius[-3:], radius, radius[:3]]), np.ones(7) / 7, "valid")

    def bilinear(arr, x, z):
        fx = min(max((x - xs[0]) / dx_, 0.0), len(xs) - 1.001)
        fz = min(max((z - zs[0]) / dz_, 0.0), len(zs) - 1.001)
        i, k = int(fx), int(fz)
        tx, tz = fx - i, fz - k
        return (arr[i, k] * (1 - tx) * (1 - tz) + arr[i + 1, k] * tx * (1 - tz)
                + arr[i, k + 1] * (1 - tx) * tz + arr[i + 1, k + 1] * tx * tz)

    for v in plate.data.vertices:
        d = v.co.normalized()
        r = min(1.0, math.hypot(d.x, d.z))
        t = math.atan2(d.z, d.x) % (2 * math.pi)
        rad = radius[int(t / (2 * math.pi) * na) % na] * shrink
        x = c[0] + rad * r * math.cos(t)
        z = c[1] + rad * r * math.sin(t)
        side = -1.0 if d.y < 0 else 1.0
        edge = max(0.0, 1.0 - r ** 6) ** 0.5            # ふちで表と裏が丸く閉じる
        v.co = Vector((x, float(bilinear(surf, x, z) + side * bilinear(allowed, x, z) * edge), z))
    plate.data.update()
    return plate


def tuck_plate(plate, inside, info):
    """葉の板を、削り出しの形のうしろの面より PLATE_TUCK 内側に、ごく薄く置く（外からは見えない）。"""
    import numpy as np
    xs, ys, zs = info["xs"], info["ys"], info["zs"]
    fin = inside.any(axis=1)                                         # [x, z] うしろから見た輪郭
    last = inside.shape[1] - 1 - np.argmax(inside[:, ::-1, :], axis=1)
    back = np.where(fin, ys[last], 0.0)                              # [x, z] うしろの面の y
    fit_plate(plate, xs, zs, back - PLATE_TUCK, np.full(back.shape, 0.002), fin, shrink=0.85)


def join_parts(main, plate, name="Body"):
    """主の殻 → 葉の板 の順で1つのメッシュにまとめる（頂点の並びは全キャラ同じ）。"""
    import bpy
    import bmesh
    bm = bmesh.new()
    bm.from_mesh(main.data)
    bm.from_mesh(plate.data)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    for o in (main, plate):
        bpy.data.objects.remove(o, do_unlink=True)
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def fit_template(tmpl, target, center, pin=False):
    """型の頂点を target のいちばん外の面に貼り付け、面に沿ってならす。"""
    import numpy as np
    from mathutils.bvhtree import BVHTree
    import bpy
    depsgraph = bpy.context.evaluated_depsgraph_get()
    bvh = BVHTree.FromObject(target, depsgraph)
    mesh = tmpl.data
    far = 5.0
    # 1. 中心から外へ向かう向きごとに、外から中心へ光線を飛ばして最初に当たる所（いちばん外の面）
    for v in mesh.vertices:
        d = v.co.normalized()
        hit, _, _, _ = bvh.ray_cast(center + d * far, -d)
        if hit is None:
            hit, _, _, _ = bvh.find_nearest(center + d * 0.3)
        v.co = hit
    # 2. ならす → 面に戻す。曲がりの強い所（葉先・切れ込み）ほど頂点が集まるよう、重み付きでならす
    curv = target_curvature(target)
    nbr = [[] for _ in mesh.vertices]
    for e in mesh.edges:
        i, j = e.vertices
        nbr[i].append(j)
        nbr[j].append(i)
    w = np.ones(len(mesh.vertices))
    pinned = set()
    relax(mesh, bvh, target, curv, nbr, w, pinned, RELAX_STEPS)
    # 3. 細い出っぱり（どんぐりの軸・小さな巻きなど）は、ならすと頂点が逃げて消えるので、
    #    型から遠く離れた所に近い頂点をくぎ留めして、まわりをならし直す
    for _ in range(PIN_ROUNDS if pin else 0):
        if not pin_far_points(mesh, target, pinned):
            break
        relax(mesh, bvh, target, curv, nbr, w, pinned, RELAX_STEPS // 2)
    mesh.update()
    return tmpl


def relax(mesh, bvh, target, curv, nbr, w, pinned, steps):
    import numpy as np
    tpoly = target.data.polygons
    for _ in range(steps):
        mesh.update()
        co = np.array([v.co[:] for v in mesh.vertices])
        nor = np.array([v.normal[:] for v in mesh.vertices])
        for i, v in enumerate(mesh.vertices):
            if i in pinned:
                continue
            ws = w[nbr[i]]
            avg = (co[nbr[i]] * ws[:, None]).sum(axis=0) / ws.sum()
            lap = avg - co[i]
            lap -= nor[i] * lap.dot(nor[i])         # 面に沿う向きだけ動かす
            p = Vector(co[i] + lap * 0.5)
            n = Vector(nor[i])
            q, qn, fi, _ = bvh.find_nearest(p)
            if q is None or qn.dot(n) < 0.2:
                # 薄い葉先で裏の面に飛ばないよう、法線の向きに光線で戻す
                q, _, fi, _ = bvh.ray_cast(p + n * 0.05, -n, 0.1)
                if q is None:
                    continue
            v.co = q
            w[i] = 1.0 + CURV_WEIGHT * float(np.mean([curv[k] for k in tpoly[fi].vertices]))


def pin_far_points(mesh, target, pinned):
    """型の面から PIN_ERR より離れた今の形の頂点を、遠い順に（間を PIN_GAP あけて）選び、いちばん近い型の頂点を留める。"""
    import bpy
    import numpy as np
    from mathutils.bvhtree import BVHTree
    from mathutils.kdtree import KDTree
    mesh.update()
    tmp = bpy.data.objects.new("_tmp", mesh)
    bpy.context.scene.collection.objects.link(tmp)
    bvh = BVHTree.FromObject(tmp, bpy.context.evaluated_depsgraph_get())
    bpy.data.objects.remove(tmp, do_unlink=True)
    pts = [(bvh.find_nearest(v.co)[3] or 0.0, v.co.copy()) for v in target.data.vertices]
    pts = sorted([p for p in pts if p[0] > PIN_ERR], key=lambda p: -p[0])
    kd = KDTree(len(mesh.vertices))
    for v in mesh.vertices:
        kd.insert(v.co, v.index)
    kd.balance()
    chosen = []
    for _, co in pts:
        if any((co - c).length < PIN_GAP for c in chosen):
            continue
        for _, idx, _ in kd.find_n(co, 8):
            if idx not in pinned:
                mesh.vertices[idx].co = co
                pinned.add(idx)
                chosen.append(co)
                break
    return len(chosen) > 0


def target_curvature(target):
    """今の形の頂点ごとの曲がりの強さ（となりの頂点との法線のずれ）。0〜1 くらい。"""
    import numpy as np
    mesh = target.data
    nor = np.array([v.normal[:] for v in mesh.vertices])
    acc = np.zeros(len(nor))
    cnt = np.zeros(len(nor))
    ev = np.array([e.vertices[:] for e in mesh.edges])
    d = 1.0 - (nor[ev[:, 0]] * nor[ev[:, 1]]).sum(axis=1)
    np.add.at(acc, ev[:, 0], d)
    np.add.at(acc, ev[:, 1], d)
    np.add.at(cnt, ev[:, 0], 1)
    np.add.at(cnt, ev[:, 1], 1)
    c = acc / np.maximum(cnt, 1)
    # 細かいでこぼこを拾わないよう、となりと平均して広げる
    for _ in range(4):
        acc[:] = 0
        np.add.at(acc, ev[:, 0], c[ev[:, 1]])
        np.add.at(acc, ev[:, 1], c[ev[:, 0]])
        c = 0.5 * c + 0.5 * acc / np.maximum(cnt, 1)
    return c / max(np.percentile(c, 99), 1e-9)


def source_mesh(inside, info):
    """削り出したボクセルから、型を貼る相手のメッシュを作る（今のモデルと同じつなぎ方・ならし方）。"""
    src = mh.voxels_to_mesh("Source", inside, info)
    nc.remesh(src, 0.014, smooth_iterations=40, smooth_factor=0.7)
    return src


def surface_error(tmpl, target):
    """今の形の頂点から型の面までの距離（m）。平均と最大。"""
    import bpy
    from mathutils.bvhtree import BVHTree
    bvh = BVHTree.FromObject(tmpl, bpy.context.evaluated_depsgraph_get())
    ds = [(bvh.find_nearest(v.co)[3] or 0.0) for v in target.data.vertices]
    return sum(ds) / len(ds), max(ds)


def build_character(key, args):
    # 飾り（サクライの花・マツオウジ葉将の冠）があるキャラは、絵から飾りを消した投影用の絵で体を作る
    src_dir = mc.PROJ_DIR
    regions = {}
    if key in ac.SPECS:
        mc.PROJ_DIR = os.path.join(OUT_DIR, "projection")
        regions = ac.clean_projection(key, src_dir, mc.PROJ_DIR)
    try:
        build_body(key, args, regions)
    finally:
        mc.PROJ_DIR = src_dir


def build_body(key, args, regions):
    import bpy
    nc.reset()
    inside, info = mh.carve(key)
    H = mh.HEIGHT[key]
    center = Vector((0.0, 0.0, H * CENTER_Z))
    plate = make_template("Plate", PLATE_N, plate=True)
    if "parts" in info:
        # 体と葉を別々に写す（ハスマル）。主の殻は体と足だけ（中心は体の中心）、葉は葉の板へ
        part = source_mesh(info["parts"]["body_feet"], info)
        bc = info["body"]
        main = fit_template(make_template("Main", CUBE_N), part, Vector((bc[0], bc[1], bc[2])), pin=key in PIN_KEYS)
        bpy.data.objects.remove(part, do_unlink=True)
        parts = info["parts"]
        fit_plate(plate, info["xs"], info["zs"], parts["leaf_surface"], parts["leaf_allowed"], parts["leaf_front_in"])
        src = source_mesh(inside, info)      # ずれは今と同じ1つにつないだ形に対して測る
    else:
        src = source_mesh(inside, info)
        main = fit_template(make_template("Main", CUBE_N), src, center, pin=key in PIN_KEYS)
        # 葉の板は使わないので、葉の裏のすぐ内側に薄く沿わせて隠す（混ぜると、フードが葉の裏から育つ）
        tuck_plate(plate, inside, info)
    body = join_parts(main, plate)
    err_mean, err_max = surface_error(body, src)
    bpy.data.objects.remove(src, do_unlink=True)
    nc.shade_smooth(body)

    face_table = mh.load_face_table()
    cx, cy, rx, ry = face_table.get(key, {}).get("front", face_table["default"]["front"])
    face_z = (1.0 - cy) * H
    size = mh.FACE_SIZE.get(key, 0.7)

    # hull と同じ（顔のまわりの正面と足は葉らしさ 0）
    def mask_fn(co, n):
        d = math.hypot(co.x / 1.1, co.z - face_z)
        front = nc.smoothstep(0.3, -0.4, n.y)
        body_k = (1.0 - nc.smoothstep(size * 0.42, size * 0.7, d)) * front
        feet = 1.0 - nc.smoothstep(0.1, 0.17, co.z)
        return (1.0 - max(body_k, feet), 0.0)

    mc.PROJECTION = mc.Projection(key, body)
    if not mc.PROJECTION.ok:
        raise RuntimeError(f"{key}: 投影用の絵がありません（tools/prepare_projection.py を先に実行）")
    if "body" in info:
        mc.PROJECTION = mh.BodyFirstProjection(mc.PROJECTION, info["body"])
    mc.BAKED = mc.bake_texture(body, None, os.path.join(OUT_DIR, f"tex_{key}.png"),
                               fns=(lambda co, n: (1.0, 1.0, 1.0), mask_fn), size=TEX, keep_uv=True)
    face = nc.face_patch(body, (0.0, face_z), size, size, steps=16, offset=0.006)
    # 顔の位置と大きさは今のモデルと同じなので、今の表情アトラスを読むだけで使う（Assets には書かない）
    mc.ATLAS_OVERRIDE = os.path.join(mh.FACE_OUT, f"face_{key}.png")
    print(f"[{key}] verts={len(body.data.vertices)} tris={nc.triangle_count(body)} "
          f"err mean={err_mean * 1000:.1f}mm max={err_max * 1000:.1f}mm")
    # 飾りは体とは別の部品にして、体の型の頂点（全キャラ同じ番号）に付ける（docs/19 §3.5）
    accs = []
    for spec in ac.SPECS.get(key, []):
        if spec["kind"] not in regions or "front" not in regions[spec["kind"]]:
            print(f"  {spec['name']}: 絵の中に見つからない")
            continue
        center, width = ac.locate(key, H, regions[spec["kind"]], mc.PROJ_DIR)
        acc = ac.build(key, spec, body, center, width, OUT_DIR, 6 * CUBE_N ** 2 + 2)
        accs.append(acc)
        print(f"  {acc.name}: verts={len(acc.data.vertices)} tris={nc.triangle_count(acc)} "
              f"width={width:.2f}m anchor={acc['anchor']}")
    if "--preview" in args:
        mc.render_preview(key, body, face)
    if "--ortho" in args:
        mc.render_ortho(key, body, face)
    if "--blend" in args:
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT_DIR, f"chr_{key}.blend"))
    if "--no-export" not in args:
        mh.export_rigged(key, body, face, info, extra=accs)


def main():
    # 出力先を Unity の外に向ける（hull / make_characters の書き出し先を差し替える）
    os.makedirs(OUT_DIR, exist_ok=True)
    mc.OUT_DIR = OUT_DIR
    mc.PREVIEW_DIR = PREVIEW_DIR
    os.makedirs(PREVIEW_DIR, exist_ok=True)
    args = nc.args()
    keys = [k for k in args if not k.startswith("--")] or list(mh.HEIGHT.keys())
    for key in keys:
        build_character(key, args)


if __name__ == "__main__":
    main()
