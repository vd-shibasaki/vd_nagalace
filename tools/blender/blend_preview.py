"""
2つの種族の形と色を混ぜた見た目を、試しに描く（docs/19 段階3。掛け合わせで両親の形を混ぜる）。

  blender -b --factory-startup --python tools/blender/blend_preview.py -- <keyA> <keyB> [--steps 0,0.25,0.5,0.75,1] [--acc auto|a|b|both|none]

make_characters_fit.py が書き出した art_work/characters_fit/chr_<key>.blend（共通の型。頂点の数・並び・UV が同じ）を読み、
  形 = 頂点の位置を (1 - t) : t で混ぜる
  色 = テクスチャの画素を同じ割合で混ぜる
  顔 = 位置と大きさを混ぜ、表情の絵は割合の多いほうの親のものを使う
  飾り（花・冠）= 混ぜずに、どちらか一方の親のものを、混ぜた体の同じ頂点（全キャラ同じ番号）に乗せ直す
                 （--acc auto = 割合の多いほうの親、a / b = いつもその親、both = 両方、none = なし）
で描く。出力は ../shots/models/blend/<keyA>_<keyB>_<t×100>_<向き>.png（Unity には何も書かない）。
"""

import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import naga_common as nc  # noqa: E402
import make_characters as mc  # noqa: E402
import make_characters_hull as mh  # noqa: E402
import make_characters_fit as mf  # noqa: E402
import accessories as ac  # noqa: E402

PREVIEW_DIR = os.path.normpath(os.path.join(nc.PROJECT, "..", "shots", "models", "blend"))


def load_body(key):
    """chr_<key>.blend の体のメッシュ（頂点の位置の配列と、メッシュそのもの）。"""
    import bpy
    import numpy as np
    path = os.path.join(mf.OUT_DIR, f"chr_{key}.blend")
    with bpy.data.libraries.load(path) as (src, dst):
        dst.meshes = ["Body"]
    mesh = dst.meshes[0]
    mesh.name = f"Body_{key}"
    co = np.array([v.co[:] for v in mesh.vertices])
    return mesh, co


def load_accs(key):
    """chr_<key>.blend の飾り（Acc_*）を場面に読み込む。"""
    import bpy
    path = os.path.join(mf.OUT_DIR, f"chr_{key}.blend")
    with bpy.data.libraries.load(path) as (src, dst):
        dst.objects = [n for n in src.objects if n.startswith("Acc_")]
    for o in dst.objects:
        bpy.context.scene.collection.objects.link(o)
    return list(dst.objects)


def normals(mesh):
    import numpy as np
    mesh.update()
    return np.array([v.normal[:] for v in mesh.vertices])


def load_texture(key):
    import numpy as np
    return mh.load_rgba(os.path.join(mf.OUT_DIR, f"tex_{key}.png"))


def face_place(key):
    """顔の曲面の位置（高さ）と大きさ。make_characters_fit と同じ決め方。"""
    table = mh.load_face_table()
    cx, cy, rx, ry = table.get(key, {}).get("front", table["default"]["front"])
    return (1.0 - cy) * mh.HEIGHT[key], mh.FACE_SIZE.get(key, 0.7)


def main():
    import bpy
    import numpy as np
    args = nc.args()
    keys = [a for i, a in enumerate(args) if not a.startswith("--") and not (i > 0 and args[i - 1] in ("--steps", "--acc"))]
    if len(keys) != 2:
        raise SystemExit("使い方: -- <keyA> <keyB> [--steps 0,0.5,1]")
    ka, kb = keys
    steps = [0.0, 0.25, 0.5, 0.75, 1.0]
    if "--steps" in args:
        steps = [float(x) for x in args[args.index("--steps") + 1].split(",")]
    acc_mode = args[args.index("--acc") + 1] if "--acc" in args else "auto"

    nc.reset()
    mesh_a, co_a = load_body(ka)
    mesh_b, co_b = load_body(kb)
    nor = {ka: normals(mesh_a), kb: normals(mesh_b)}
    own = {ka: co_a, kb: co_b}
    if co_a.shape != co_b.shape:
        raise SystemExit(f"頂点の数がちがう: {ka}={len(co_a)} {kb}={len(co_b)}（共通の型で作り直す）")
    tex_a, tex_b = load_texture(ka), load_texture(kb)
    fa, fb = face_place(ka), face_place(kb)
    mc.PREVIEW_DIR = PREVIEW_DIR
    os.makedirs(PREVIEW_DIR, exist_ok=True)

    for t in steps:
        nc.reset()                      # 場面ごと消えるので、親 A のメッシュ（面のつながり・UV）を読み直して使う
        mesh, _ = load_body(ka)
        mesh.name = "Body"
        co = co_a * (1 - t) + co_b * t
        mesh.vertices.foreach_set("co", co.ravel())
        mesh.update()
        body = bpy.data.objects.new("Body", mesh)
        bpy.context.scene.collection.objects.link(body)
        nc.shade_smooth(body)

        rgba = tex_a * (1 - t) + tex_b * t
        size = rgba.shape[0]
        img = bpy.data.images.new(f"tex_mix_{int(t * 100)}", size, size, alpha=True)
        # load_rgba は上の行が 0。Blender の画像は下の行が 0
        img.pixels.foreach_set(rgba[::-1].astype(np.float32).ravel())
        mc.BAKED = img

        face_z = fa[0] * (1 - t) + fb[0] * t
        fsize = fa[1] * (1 - t) + fb[1] * t
        face = nc.face_patch(body, (0.0, face_z), fsize, fsize, steps=16, offset=0.006)
        main_key = ka if t < 0.5 else kb
        mc.ATLAS_OVERRIDE = os.path.join(mh.FACE_OUT, f"face_{main_key}.png")   # 読むだけ

        # 飾りは混ぜずに、受け継いだ親のものを混ぜた体へ乗せ直す（大きさは体の高さの比で合わせる）
        owners = {"auto": [main_key], "a": [ka], "b": [kb], "both": [ka, kb], "none": []}[acc_mode]
        nor_new = normals(mesh)
        for owner in owners:
            for acc in load_accs(owner):
                aco = np.array([v.co[:] for v in acc.data.vertices])
                scale = co[:, 2].max() / own[owner][:, 2].max()
                new = ac.retarget(aco, acc["anchor"], acc["anchor_nb"], own[owner], nor[owner], co, nor_new, scale)
                acc.data.vertices.foreach_set("co", new.ravel())
                acc.data.update()
        name = f"{ka}_{kb}_{int(round(t * 100)):03d}"
        mc.render_preview(name, body, face)
        print(f"[{name}] t={t:.2f}")


if __name__ == "__main__":
    main()
