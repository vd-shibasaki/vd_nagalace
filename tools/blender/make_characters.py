"""
ながレースのキャラクター（葉っぱ本体）と葉の舟を Blender で作り、Unity 向けの FBX に書き出す。

  blender -b --factory-startup --python Tools/blender/make_characters.py -- [key ...] [--preview] [--no-export]

- key を省くと全キャラ＋舟
- 出力: Assets/NagaRace/Art/Models/Characters/chr_<key>.fbx（Body と Face の2メッシュ）
        Assets/NagaRace/Art/Models/Characters/chr_boat.fbx
- --preview: art_reference/../shots/models/<key>_*.png に正面・横・背面・斜めのレンダリングを出す（表情アトラス v2 を貼る）

形の作り方:
  葉っぱ = 中心から放射状に伸びる輪郭（ローブ）を、ふくらみのある板にして、ふちを後ろへ反らせる（椀のような形）
  体   = 葉の中心の下、正面寄りのふくらみ（顔が乗る）
  足   = 小さな丸 2つ
  これらをボクセルで作り直して1つのなめらかな形にし、頂点カラーで塗り、ポリゴンを減らす。
  顔は体の正面に沿った曲面（UV 0〜1）を別メッシュで作り、Unity で表情アトラスの1マスを貼る。

頂点カラー: RGB = 色（sRGB）。UV0 = マスク（u = 葉らしさ 0〜1 / v = 葉脈 0〜1）。
"""

import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import naga_common as nc  # noqa: E402
from naga_common import Vector, Matrix  # noqa: E402

OUT_DIR = os.path.join(nc.PROJECT, "Assets", "NagaRace", "Art", "Models", "Characters")
PREVIEW_DIR = os.path.normpath(os.path.join(nc.PROJECT, "..", "shots", "models"))
ATLAS_DIR = os.path.join(nc.PROJECT, "art_reference", "design", "nagarace_design_handoff_v1", "03_FACE_ATLAS")

VOXEL = 0.011
TARGET_TRIS = 9000


# ============================================================
# 葉の輪郭
# ============================================================

class Outline:
    """
    葉の輪郭 = 中心の丸（core）と、中心から外へ伸びる葉形のローブの和。
    lobes: [(角度 deg, 長さ, 最大の半幅)]。ローブは根元が細く、中ほどがふくらみ、先がとがる。
    中心から見た輪郭までの距離 radius(angle) を、あらかじめ角度ごとに求めておく。
    """

    def __init__(self, lobes, core, teeth=0.0, teeth_count=0, tip_sharp=0.75, belly=0.38, samples=720, notch=None, ovate=False):
        self.notch = notch
        # ovate: 肩が丸く、先だけ短くとがる（モミジの設定画の葉の形）
        self.ovate = ovate
        self.lobes = lobes
        self.core = core
        self.teeth = teeth
        self.teeth_count = teeth_count
        self.tip_sharp = tip_sharp
        self.belly = belly
        self.samples = samples
        self.table = [self._march(i / samples * math.pi * 2) for i in range(samples)]

    def lobe_half_width(self, s, length, width):
        u = s / length
        if u <= 0.0 or u >= 1.0:
            return 0.0
        b = self.belly
        # u = belly で最大。先（u=1）へ向かってとがる
        if u < b:
            w = math.sin(u / b * math.pi / 2) ** 0.6
        elif self.ovate:
            v = (u - b) / (1.0 - b)
            w = math.sqrt(max(0.0, 1.0 - v * v))
            if v > 0.7:
                # 先の 3 割は内側へ反った線でとがらせる
                k = (v - 0.7) / 0.3
                w = min(w, 0.71 * (1.0 - k) ** self.tip_sharp)
        else:
            w = ((1.0 - u) / (1.0 - b)) ** self.tip_sharp
        # ふちのギザギザ（先の方ほど）
        if self.teeth > 0 and self.teeth_count > 0 and u > 0.3:
            w *= 1.0 + self.teeth * (max(0.0, math.sin((u - 0.3) / 0.7 * math.pi * self.teeth_count)) ** 2)
        return width * w

    def inside(self, x, z):
        if x * x + z * z <= self.core * self.core:
            return True
        for deg, length, width in self.lobes:
            a = math.radians(deg)
            s = x * math.cos(a) + z * math.sin(a)
            w = -x * math.sin(a) + z * math.cos(a)
            if 0.0 < s < length and abs(w) <= self.lobe_half_width(s, length, width):
                if self.notch is not None:
                    # 先の V 字の切れ込み（depth = 長さに対する深さ、half = 切れ込みの口の半幅）
                    depth, half = self.notch
                    u0 = 1.0 - depth
                    if s / length > u0 and abs(w) < half * (s / length - u0) / depth:
                        continue
                return True
        return False

    def _march(self, angle):
        c, s = math.cos(angle), math.sin(angle)
        r, step, last = 0.0, 0.004, 0.0
        far = max([self.core] + [l[1] for l in self.lobes]) + 0.05
        while r < far:
            if self.inside(c * r, s * r):
                last = r
            r += step
        return max(last, 0.05)

    def __call__(self, angle):
        f = (angle % (math.pi * 2)) / (math.pi * 2) * self.samples
        i = int(f) % self.samples
        j = (i + 1) % self.samples
        k = f - int(f)
        return self.table[i] * (1 - k) + self.table[j] * k


class SheetOutline:
    """
    葉の輪郭を設定画の正面の絵（art_reference/projection/<key>_front_mask.png）から読み取る。
    絵の足元を z = 0、絵の高さを height（m）として、葉の中心から外へ向かう線が最初に絵の外へ出る所までの距離を輪郭にする。
    下の方（足のあたり）は z_clip より下へ伸ばさない（足は別の部品）。
    """

    def __init__(self, key, center, height, z_clip=0.12, samples=720, scale=1.0, gap=0.14):
        import bpy
        import numpy as np
        path = os.path.join(PROJ_DIR, f"{key}_front_mask.png")
        img = bpy.data.images.load(path, check_existing=False)
        img.colorspace_settings.name = "Non-Color"
        w, h = img.size
        a = np.array(img.pixels[:], np.float32).reshape(h, w, img.channels)[::-1, :, 0] > 0.5
        bpy.data.images.remove(img)
        rows = np.where(a.any(axis=1))[0]
        cols = np.where(a.any(axis=0))[0]
        top, bottom = rows.min(), rows.max()
        mid = (cols.min() + cols.max()) * 0.5
        px = height / (bottom - top)  # 1画素の大きさ（m）
        cx, cz = center[0], center[2]
        self.table = []
        for i in range(samples):
            ang = i / samples * math.pi * 2
            c, sn = math.cos(ang), math.sin(ang)
            # 切れ込みの向こうの葉も拾う: 外に出ても gap（m）以内にまた絵の中に入れば続ける
            r, last, out_since = 0.0, 0.0, None
            while r < height * 1.5:
                x = cx + c * r
                z = cz + sn * r
                col = int(round(mid + x / px))
                row = int(round(bottom - z / px))
                if 0 <= row < h and 0 <= col < w and a[row, col]:
                    last, out_since = r, None
                else:
                    if out_since is None:
                        out_since = r
                    if r - out_since > gap:
                        break
                r += px * 0.5
            if sn < -0.05:
                last = min(last, (cz - z_clip) / -sn)
            self.table.append(max(0.05, last * scale))
        self.samples = samples

    def __call__(self, angle):
        f = (angle % (math.pi * 2)) / (math.pi * 2) * self.samples
        i = int(f) % self.samples
        j = (i + 1) % self.samples
        k = f - int(f)
        return self.table[i] * (1 - k) + self.table[j] * k


def leaf_slab(name, radius_fn, center, thick_center=0.12, thick_edge=0.018, cup=0.35, lean=12.0,
              front_bias=0.55, rings=26, segments=320, bulge=None):
    """
    radius_fn(angle) の輪郭の、ふくらんだ葉の板。XZ 平面（正面 = -Y）に広がり、
    ふちは後ろ（+Y）へ反る（cup）。lean で上側を後ろへ倒す（度）。
    """
    cx, cy, cz = center
    front, back = [], []
    for ring in range(1, rings + 1):
        t = ring / rings
        fr, bk = [], []
        for s in range(segments):
            a = s / segments * math.pi * 2
            r = radius_fn(a) * t
            x = math.cos(a) * r
            z = math.sin(a) * r
            h = nc.lerp(thick_center, thick_edge, t ** 1.1)
            bend = cup * r * r
            bf, bb = bulge_at(bulge, x, z)
            fr.append(Vector((x, bend - h * front_bias * 2 - bf, z)))
            bk.append(Vector((x, bend + h * (1 - front_bias) * 2 + bb, z)))
        front.append(fr)
        back.append(bk)
    bf0, bb0 = bulge_at(bulge, 0.0, 0.0)
    verts = [Vector((0, -thick_center * front_bias * 2 - bf0, 0)), Vector((0, thick_center * (1 - front_bias) * 2 + bb0, 0))]
    faces = []

    def idx(side, ring, s):
        return 2 + ((side * rings + ring) * segments) + (s % segments)

    for side, rows in enumerate((front, back)):
        for row in rows:
            verts.extend(row)
    for side in (0, 1):
        c = side
        for s in range(segments):
            a, b = idx(side, 0, s), idx(side, 0, s + 1)
            faces.append((c, b, a) if side == 0 else (c, a, b))
        for ring in range(rings - 1):
            for s in range(segments):
                a, b = idx(side, ring, s), idx(side, ring, s + 1)
                c2, d = idx(side, ring + 1, s + 1), idx(side, ring + 1, s)
                faces.append((a, b, c2, d) if side == 0 else (a, d, c2, b))
    for s in range(segments):
        a, b = idx(0, rings - 1, s), idx(0, rings - 1, s + 1)
        c2, d = idx(1, rings - 1, s + 1), idx(1, rings - 1, s)
        faces.append((a, d, c2, b))
    rot = Matrix.Rotation(math.radians(lean), 3, "X")
    verts = [rot @ v + Vector((cx, cy, cz)) for v in verts]
    obj = nc.mesh_object(name, verts, faces)
    return obj


def bulge_at(bulge, x, z):
    """体のふくらみ（葉の中心の下、顔のあたりが前後にふくらむ）。bulge = (前, 後ろ, 横の広がり, 縦の広がり, 中心の高さ)。"""
    if bulge is None:
        return 0.0, 0.0
    front, back, sx, sz, z0 = bulge
    d = (x / sx) ** 2 + ((z - z0) / sz) ** 2
    k = math.exp(-d * 1.6) if d < 6 else 0.0
    # 丸みのある台形（ガウスより肩が張る）
    k = min(1.0, k * 1.25)
    return front * k, back * k


class LeafFrame:
    """葉の座標（色を塗るときに、頂点が葉のどこにあるかを求める）。"""

    def __init__(self, radius_fn, center, lean, cup, rot=None):
        self.radius_fn = radius_fn
        self.center = Vector(center)
        self.inv = Matrix.Rotation(math.radians(-lean), 3, "X")
        if rot is not None:
            self.inv = self.inv @ rot.transposed()
        self.cup = cup

    def local(self, co):
        p = self.inv @ (co - self.center)
        a = math.atan2(p.z, p.x)
        r = math.hypot(p.x, p.z)
        rmax = max(1e-4, self.radius_fn(a))
        return p, a, r, r / rmax


def vein_strength(angle, r, t, lobes, width=0.016, side_veins=True, origin=0.0):
    """
    各ローブの先へ向かう主脈と、そこから斜めに出る側脈の強さ（0〜1）。
    origin: 主脈が集まる点の高さ（葉の中心からの z。負なら下。設定画のモミジは付け根＝下の中心から広がる）。
    """
    x, z = math.cos(angle) * r, math.sin(angle) * r
    best = 0.0
    for deg, length, half_width in lobes:
        a = math.radians(deg)
        tip_x, tip_z = math.cos(a) * length, math.sin(a) * length
        dx, dz = tip_x, tip_z - origin
        seg = math.hypot(dx, dz)
        ux, uz = dx / seg, dz / seg
        px, pz = x, z - origin
        s = (px * ux + pz * uz) / seg * length
        w = abs(-px * uz + pz * ux)
        if s <= 0.0 or s > length * 1.02 or w > half_width:
            continue
        u = s / length
        wid = width * (1.0 - 0.65 * u)
        best = max(best, 1.0 - nc.smoothstep(wid * 0.45, wid, w))
        if side_veins and u > 0.12 and u < 0.85:
            spacing = length * 0.17
            ph = (s - w * 1.3) / spacing
            frac = abs(ph - round(ph))
            sw = 0.035 + 0.02 * (1 - u)
            sv = (1.0 - nc.smoothstep(sw * 0.5, sw, frac)) * (1.0 - nc.smoothstep(half_width * 0.55, half_width * 0.85, w))
            best = max(best, sv * 0.55 * nc.smoothstep(0.0, wid * 1.5, w))
    return best


# ============================================================
# 部品と塗り分け
# ============================================================
#
# キャラは部品（葉・体・足・帽子・花・冠…）の組み合わせ。部品ごとに「色の関数」と「マスクの関数」を持つ。
# ボクセルで1つにつないだあと、各頂点がどの部品にいちばん近いかで色を決め、境目は距離でぼかす
# （葉と体の境目がぬいぐるみのようになめらかに移る）。

class Part:
    def __init__(self, obj, color, mask=None, blend=0.03, fuse=True):
        self.obj = obj
        self.color = color
        self.mask = mask or (lambda co, n: (0.0, 0.0))
        self.blend = blend
        # False なら、ボクセルでつながず別のまま残す（冠・花などの小物。くっきりした形を保つ）
        self.fuse = fuse
        bm = nc.bmesh.new()
        bm.from_mesh(obj.data)
        bm.transform(obj.matrix_world)
        self.bvh = nc.BVHTree.FromBMesh(bm)
        bm.free()

    def distance(self, co):
        hit = self.bvh.find_nearest(co)
        return hit[3] if hit[0] is not None else 1e9


def paint_parts(obj, parts):
    """頂点ごとに、近い部品の色を距離の重みで混ぜる。マスクも同様。"""
    color, mask = sampler(parts)
    nc.paint(obj, color)
    nc.write_mask_uv(obj, mask)


def sampler(parts):
    """場所と法線から (色, マスク) を返す関数の組。近い部品の色を距離の重みで混ぜる。"""
    cache = {}

    def weights(co):
        key = (round(co.x, 5), round(co.y, 5), round(co.z, 5))
        if key in cache:
            return cache[key]
        ds = [p.distance(co) for p in parts]
        dmin = min(ds)
        ws = [math.exp(-(d - dmin) / max(1e-4, p.blend)) if d - dmin < p.blend * 8 else 0.0 for d, p in zip(ds, parts)]
        total = sum(ws)
        ws = [w / total for w in ws]
        cache[key] = ws
        return ws

    def color(co, n):
        c = [0.0, 0.0, 0.0]
        for w, p in zip(weights(co), parts):
            if w <= 1e-4:
                continue
            pc = p.color(co, n)
            for k in range(3):
                c[k] += pc[k] * w
        return tuple(c)

    def mask(co, n):
        m = [0.0, 0.0]
        for w, p in zip(weights(co), parts):
            if w <= 1e-4:
                continue
            pm = p.mask(co, n)
            m[0] += pm[0] * w
            m[1] += pm[1] * w
        return (m[0], m[1])

    return color, mask


# ------------------------------------------------------------
# テクスチャの焼き込み
# ------------------------------------------------------------

TEX_SIZE = 1024
BAKED = None
PROJ_DIR = os.path.join(nc.PROJECT, "art_reference", "projection")
PROJ_PAD = 40  # Tools/prepare_projection.py の余白


class Projection:
    """
    設定画の4面（顔を消したもの）を、モデルの表面に投影して色を決める。
    面ごとに、高さの行ごとにモデルの左右の幅を絵のキャラの左右の幅に合わせる（輪郭が少しずれても絵がぴったり乗る）。
    面の重みは法線の向き（正面を向いた所は正面の絵、横を向いた所は横の絵）。
    """

    def __init__(self, key, obj):
        import bpy
        import numpy as np
        self.np = np
        self.views = {}
        co = np.array([v.co[:] for v in obj.data.vertices])
        self.zmin, self.zmax = co[:, 2].min(), co[:, 2].max()
        bins = 160
        zi = np.clip(((co[:, 2] - self.zmin) / (self.zmax - self.zmin) * (bins - 1)).astype(int), 0, bins - 1)

        def extents(axis):
            lo = np.full(bins, np.nan)
            hi = np.full(bins, np.nan)
            for b in range(bins):
                sel = co[zi == b, axis]
                if len(sel):
                    lo[b], hi[b] = sel.min(), sel.max()
            idx = np.arange(bins)
            ok = ~np.isnan(lo)
            lo = np.interp(idx, idx[ok], lo[ok])
            hi = np.interp(idx, idx[ok], hi[ok])
            k = np.ones(5) / 5
            return np.convolve(np.pad(lo, 2, mode="edge"), k, "valid"), np.convolve(np.pad(hi, 2, mode="edge"), k, "valid")

        model_x = extents(0)
        model_y = extents(1)
        # 面ごと: (横に使う軸, 絵の左に来るのが小さい側か)
        layout = {"front": (model_x, True), "back": (model_x, False), "left": (model_y, True), "right": (model_y, False)}
        for name, (ext, left_is_min) in layout.items():
            path = os.path.join(PROJ_DIR, f"{key}_{name}.png")
            if not os.path.exists(path):
                return
            rgb = self._load(path)[:, :, :3]
            vein = self._load(os.path.join(PROJ_DIR, f"{key}_{name}_vein.png"))[:, :, 0]
            mask = self._load(os.path.join(PROJ_DIR, f"{key}_{name}_mask.png"))[:, :, 0] > 0.5
            rows = np.where(mask.any(axis=1))[0]
            top, bottom = rows.min(), rows.max()
            il = np.array([np.argmax(r) if r.any() else np.nan for r in mask], float)
            ir = np.array([len(r) - 1 - np.argmax(r[::-1]) if r.any() else np.nan for r in mask], float)
            idx = np.arange(len(il))
            ok = ~np.isnan(il)
            il = np.interp(idx, idx[ok], il[ok])
            ir = np.interp(idx, idx[ok], ir[ok])
            self.views[name] = (rgb, vein, top, bottom, il, ir, ext, left_is_min)
        self.bins = bins

    def _load(self, path):
        import bpy
        np = self.np
        img = bpy.data.images.load(path, check_existing=False)
        img.colorspace_settings.name = "Non-Color"
        w, h = img.size
        a = np.array(img.pixels[:], np.float32).reshape(h, w, img.channels)
        bpy.data.images.remove(img)
        if a.shape[2] < 4:
            a = np.concatenate([a, np.ones((h, w, 4 - a.shape[2]), np.float32)], axis=2)
        return a[::-1]  # 上の行を 0 に

    @property
    def ok(self):
        return len(self.views) == 4

    def _sample(self, name, co):
        np = self.np
        rgb, vein, top, bottom, il, ir, ext, left_is_min = self.views[name]
        tz = (self.zmax - co.z) / (self.zmax - self.zmin)
        row = top + tz * (bottom - top)
        # 全体の大きさで合わせる（行ごとに合わせると、輪郭の細かな違いで横すじが出る）
        lo, hi = ext[0].min(), ext[1].max()
        val = co.x if name in ("front", "back") else co.y
        u = (val - lo) / max(1e-4, hi - lo)
        if not left_is_min:
            u = 1 - u
        col = il.min() + u * (ir.max() - il.min())
        h, w = rgb.shape[:2]
        x = float(np.clip(col, 0, w - 1.001))
        y = float(np.clip(row, 0, h - 1.001))
        x0, y0 = int(x), int(y)
        fx, fy = x - x0, y - y0
        c = (rgb[y0, x0] * (1 - fx) * (1 - fy) + rgb[y0, x0 + 1] * fx * (1 - fy)
             + rgb[y0 + 1, x0] * (1 - fx) * fy + rgb[y0 + 1, x0 + 1] * fx * fy)
        v = vein[y0, x0]
        return c, v

    def __call__(self, co, n):
        ws = {"front": max(0.0, -n.y), "back": max(0.0, n.y), "left": max(0.0, n.x), "right": max(0.0, -n.x)}
        ws = {k: w ** 4 for k, w in ws.items()}
        total = sum(ws.values())
        if total < 1e-6:
            ws, total = {"front": 1.0}, 1.0
        c = [0.0, 0.0, 0.0]
        vein = 0.0
        for name, w in ws.items():
            if w <= 1e-4:
                continue
            pc, pv = self._sample(name, co)
            for k in range(3):
                c[k] += pc[k] * w / total
            vein += pv * w / total
        return tuple(c), vein


PROJECTION = None


def body_material():
    """確認用レンダリングの体のマテリアル（焼いたテクスチャがあればそれを使う）。"""
    import bpy
    if BAKED is None:
        return nc.vertex_color_material(roughness=0.38, sss=0.05)
    mat = bpy.data.materials.get("Baked") or bpy.data.materials.new("Baked")
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes["Principled BSDF"]
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = BAKED
    # A は葉脈のマスク（透明ではない）。色に掛けないようにする
    BAKED.alpha_mode = "CHANNEL_PACKED"
    uv = nt.nodes.new("ShaderNodeUVMap")
    uv.uv_map = "UV"
    nt.links.new(uv.outputs["UV"], tex.inputs["Vector"])
    nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.38
    if "Coat Weight" in bsdf.inputs:
        bsdf.inputs["Coat Weight"].default_value = 0.15
    return mat


def bake_texture(obj, parts, path, size=TEX_SIZE, fns=None, keep_uv=False):
    """
    keep_uv=True なら UV 展開せず、今の1番目の UV をそのまま使う（全キャラ共通の型で UV をそろえるとき）。
    体のメッシュを UV 展開し、画素ごとに色の関数を直接計算してテクスチャに焼く（頂点カラーより細かい葉脈・粒が出る）。
    RGB = 色（sRGB）、A = 葉脈（葉脈炉で光らせる）。頂点カラーは白にし、UV0 = テクスチャ、UV1 = マスク（葉らしさ・葉脈）にする。
    """
    import bpy
    import numpy as np
    mesh = obj.data
    # 1. マスク（頂点）を先に UV に残す（UV 展開で消えないよう、名前を付けて2番目に置く）
    color_fn, mask_fn = fns if fns is not None else sampler(parts)
    masks = [mask_fn(v.co.copy(), v.normal.copy()) for v in mesh.vertices]
    fixed_uv = [d.uv.copy() for d in mesh.uv_layers[0].data] if keep_uv else None
    while mesh.uv_layers:
        mesh.uv_layers.remove(mesh.uv_layers[0])
    uv_layer = mesh.uv_layers.new(name="UV")
    mask_layer = mesh.uv_layers.new(name="Mask")
    for loop in mesh.loops:
        mask_layer.data[loop.index].uv = masks[loop.vertex_index]
    mesh.uv_layers.active = uv_layer
    # 2. UV 展開
    if fixed_uv is not None:
        for d, uv in zip(uv_layer.data, fixed_uv):
            d.uv = uv
    else:
        bpy.ops.object.select_all(action="DESELECT")
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.uv.smart_project(angle_limit=math.radians(62), island_margin=0.006, area_weight=0.0, scale_to_bounds=True)
        bpy.ops.object.mode_set(mode="OBJECT")
    uv_layer = mesh.uv_layers["UV"]

    # 3. 画素ごとに 3D の位置と法線を求めて色を計算する
    rgba = np.zeros((size, size, 4), np.float32)
    filled = np.zeros((size, size), bool)
    verts = np.array([v.co[:] for v in mesh.vertices])
    normals = np.array([v.normal[:] for v in mesh.vertices])
    count = 0
    for poly in mesh.polygons:
        li = list(poly.loop_indices)
        for k in range(1, len(li) - 1):
            tri = (li[0], li[k], li[k + 1])
            uvs = np.array([uv_layer.data[i].uv[:] for i in tri]) * size - 0.5
            vi = [mesh.loops[i].vertex_index for i in tri]
            x0, y0 = np.floor(uvs.min(axis=0)).astype(int)
            x1, y1 = np.ceil(uvs.max(axis=0)).astype(int)
            x0, y0 = max(x0, 0), max(y0, 0)
            x1, y1 = min(x1, size - 1), min(y1, size - 1)
            if x1 < x0 or y1 < y0:
                continue
            xs, ys = np.meshgrid(np.arange(x0, x1 + 1), np.arange(y0, y1 + 1))
            p = np.stack([xs.ravel(), ys.ravel()], axis=1).astype(np.float64)
            a, b, c = uvs
            v0, v1 = b - a, c - a
            den = v0[0] * v1[1] - v1[0] * v0[1]
            if abs(den) < 1e-12:
                continue
            d = p - a
            w1 = (d[:, 0] * v1[1] - v1[0] * d[:, 1]) / den
            w2 = (v0[0] * d[:, 1] - d[:, 0] * v0[1]) / den
            w0 = 1 - w1 - w2
            eps = -0.6 / max(1.0, min(abs(den), 1e9) ** 0.5)  # ふちの画素も少し含める
            inside = (w0 >= eps) & (w1 >= eps) & (w2 >= eps)
            if not inside.any():
                continue
            ws = np.stack([w0, w1, w2], axis=1)[inside]
            px = p[inside].astype(int)
            pos = ws @ verts[vi]
            nor = ws @ normals[vi]
            for (x, y), q, n in zip(px, pos, nor):
                if filled[y, x]:
                    continue
                co = Vector(q)
                nv = Vector(n).normalized()
                if PROJECTION is not None:
                    col, vein = PROJECTION(co, nv)
                    vein *= mask_fn(co, nv)[0]
                else:
                    col = color_fn(co, nv)
                    vein = mask_fn(co, nv)[1]
                rgba[y, x] = (col[0], col[1], col[2], vein)
                filled[y, x] = True
                count += 1
    # 4. 島のまわりを数画素ぶん広げる（ミップマップで継ぎ目が出ないように）
    for _ in range(6):
        grow = np.zeros_like(filled)
        acc = np.zeros_like(rgba)
        n = np.zeros(filled.shape, np.float32)
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            sf = np.roll(filled, (dy, dx), axis=(0, 1))
            sr = np.roll(rgba, (dy, dx), axis=(0, 1))
            m = sf & ~filled
            acc[m] += sr[m]
            n[m] += 1
            grow |= m
        acc[grow] /= n[grow][:, None]
        rgba[grow] = acc[grow]
        filled |= grow
    img = bpy.data.images.new(os.path.basename(path), size, size, alpha=True)
    img.pixels.foreach_set(rgba.ravel())
    img.filepath_raw = path
    img.file_format = "PNG"
    os.makedirs(os.path.dirname(path), exist_ok=True)
    img.save()
    # 頂点カラーは白（色はテクスチャ。模様は Unity で頂点カラーに掛け算で入れる）
    nc.paint(obj, lambda co, n: (1.0, 1.0, 1.0))
    print(f"  baked {count} texels -> {os.path.basename(path)}")
    return img


# ------------------------------------------------------------
# 部品を作る関数
# ------------------------------------------------------------

def leaf_part(name, p):
    """
    葉の部品。p の主なキー:
      lobes, core, center, cup, lean, thick, bulge, belly, tip_sharp, teeth, teeth_count, notch
      palette: center / mid / tip / back_center / back_tip / vein / vein_back / rim / body / body_edge
      body_soft, vein_width, vein_alpha, rim_alpha, radial_lines, sparkle, grad (中心→先の色の移り方)
    """
    rfn = Outline(p["lobes"], p["core"], p.get("teeth", 0.0), p.get("teeth_count", 0), p.get("tip_sharp", 0.75),
                  p.get("belly", 0.4), notch=p.get("notch"), ovate=p.get("ovate", False))
    if p.get("sheet") and os.path.exists(os.path.join(PROJ_DIR, f"{p['sheet']}_front_mask.png")) and "--no-sheet" not in nc.args():
        # 輪郭を設定画から読む（sheet = キャラの key、sheet_height = 絵の高さ m）
        rfn = SheetOutline(p["sheet"], p["center"], p.get("sheet_height", 1.1), p.get("sheet_clip", 0.12))
    obj = leaf_slab(name, rfn, p["center"], p.get("thick", 0.12), p.get("thick_edge", 0.02), p.get("cup", 0.4),
                    p.get("lean", 15.0), bulge=p.get("bulge"), front_bias=p.get("front_bias", 0.55))
    rot = None
    if p.get("rot"):
        # 葉の中心を軸に、さらに回す（スカートのように並べる葉など）。rot = (X, Y, Z) 度
        from mathutils import Euler
        rot = Euler([math.radians(a) for a in p["rot"]], "XYZ").to_matrix()
        c = Vector(p["center"])
        for v in obj.data.vertices:
            v.co = c + rot @ (v.co - c)
        obj.data.update()
    frame = LeafFrame(rfn, p["center"], p.get("lean", 15.0), p.get("cup", 0.4), rot)
    pal = p["palette"]
    lobes = p["lobes"]
    grad = p.get("grad", (0.08, 0.55, 0.35, 0.95))

    def body_k(n, lp, t):
        front = nc.smoothstep(0.35, -0.45, n.y)
        b = p.get("bulge")
        if b is None or "body" not in pal:
            return (1.0 - nc.smoothstep(0.1, 0.4, t)) * front * p.get("center_body", 0.0)
        _, _, sx, sz, z0 = b
        d = math.sqrt((lp.x / sx) ** 2 + ((lp.z - z0) / sz) ** 2)
        soft = p.get("body_soft", (0.55, 1.25))
        k = 1.0 - nc.smoothstep(soft[0], soft[1], d)
        under = nc.smoothstep(0.1, -0.25, lp.z - z0) * (1.0 - nc.smoothstep(0.7, 1.4, d))
        return max(k * front, under * 0.85)

    def color(co, n):
        lp, a, r, t = frame.local(co)
        front = nc.smoothstep(0.25, -0.35, n.y if not p.get("face_up") else -n.z)
        leaf_front = nc.lerp_color(pal["mid"], pal["tip"], nc.smoothstep(grad[2], grad[3], t))
        leaf_front = nc.lerp_color(pal["center"], leaf_front, nc.smoothstep(grad[0], grad[1], t))
        leaf_back = nc.lerp_color(pal["back_center"], pal["back_tip"], nc.smoothstep(0.1, 0.9, t))
        c = nc.lerp_color(leaf_back, leaf_front, front)
        v = vein_strength(a, r, t, lobes, p.get("vein_width", 0.016), p.get("side_veins", True), p.get("vein_origin", 0.0))
        if p.get("radial_lines"):
            count, strength = p["radial_lines"]
            ln = abs(math.sin(a * count * 0.5))
            v = max(v * 0.5, nc.smoothstep(0.93, 1.0, ln) * strength * nc.smoothstep(0.2, 0.45, t))
        vein_c = nc.lerp_color(pal["vein_back"], pal["vein"], front)
        c = nc.lerp_color(c, vein_c, v * p.get("vein_alpha", 0.6) * nc.smoothstep(0.04, 0.2, t))
        # 葉の付け根（下の中心）ほど淡いクリーム色（設定画の背面の明るさ）
        if p.get("base"):
            base_c, base_z, base_r = p["base"]
            d = math.hypot(co.x * 0.8, co.z - base_z)
            c = nc.lerp_color(c, base_c, (1.0 - nc.smoothstep(0.0, base_r, d)) * 0.85)
        # 細かな網目の葉脈（テクスチャで焼くと見える）
        if p.get("fine_veins", 0.0) > 0:
            q = (co.x * 1.0, co.y, co.z * 1.0)
            ridge = 1.0 - abs(nc.noise3(q, 26.0) * 2.0 - 1.0)
            ridge2 = 1.0 - abs(nc.noise3((q[0] + 3.1, q[1], q[2] + 1.7), 55.0) * 2.0 - 1.0)
            fine = max(nc.smoothstep(0.9, 0.97, ridge), nc.smoothstep(0.92, 0.98, ridge2) * 0.6)
            c = nc.lerp_color(c, vein_c, fine * p["fine_veins"] * nc.smoothstep(0.15, 0.4, t))
        g = nc.noise3(co, 38.0)
        c = nc.mul_color(c, 0.97 + 0.06 * g)
        if p.get("speckle"):
            # 正面の細かな金色の粒（設定画の表面のきらめき）
            sc, amount = p["speckle"]
            sp = nc.noise3(co, 420.0)
            c = nc.lerp_color(c, sc, nc.smoothstep(0.8, 0.86, sp) * amount * front * nc.smoothstep(0.2, 0.5, t))
        if p.get("sparkle"):
            sc, amount = p["sparkle"]
            sp = nc.noise3(co, 160.0)
            c = nc.lerp_color(c, sc, nc.smoothstep(0.86 - amount * 0.1, 0.9 - amount * 0.1, sp) * nc.smoothstep(0.3, 0.6, t) * 0.8)
        rim = nc.smoothstep(p.get("rim_from", 0.86), 1.0, t)
        c = nc.lerp_color(c, pal.get("rim", pal["tip"]), rim * p.get("rim_alpha", 0.35))
        bk = body_k(n, lp, t)
        if bk > 0 and "body" in pal:
            c = nc.lerp_color(c, nc.lerp_color(pal["body_edge"], pal["body"], bk), bk)
        return c

    def mask(co, n):
        lp, a, r, t = frame.local(co)
        bk = body_k(n, lp, t) if "body" in pal else 0.0
        v = vein_strength(a, r, t, lobes, p.get("vein_width", 0.016) * 1.4, True, p.get("vein_origin", 0.0)) * nc.smoothstep(0.04, 0.2, t)
        return (1.0 - bk, v * (1.0 - bk))

    return Part(obj, color, mask, blend=p.get("blend", 0.03))


def ellipsoid_part(name, center, radii, color_fn, mask=(0.0, 0.0), blend=0.03, rotation=None, fuse=True):
    obj = nc.ellipsoid(name, center, radii, segments=40, rings=20, rotation=rotation)
    return Part(obj, color_fn, lambda co, n: mask, blend=blend, fuse=fuse)


def shaded(top, bottom, z0, z1, front=None, back=None):
    """上下のグラデーション（＋正面・背面で色を変える）の色の関数。"""
    def fn(co, n):
        c = nc.lerp_color(bottom, top, nc.smoothstep(z0, z1, co.z))
        if front is not None:
            c = nc.lerp_color(c, front, nc.smoothstep(0.1, -0.7, n.y) * 0.8)
        if back is not None:
            c = nc.lerp_color(c, back, nc.smoothstep(-0.1, 0.7, n.y) * 0.6)
        return c
    return fn


def feet(pos, radii, color, dark):
    return [ellipsoid_part("Foot", (pos[0] * x, pos[1], pos[2]), radii,
                           shaded(color, dark, pos[2] - radii[2], pos[2] + radii[2]), blend=0.012) for x in (-1, 1)]


# ------------------------------------------------------------
# キャラクターごとの定義
# ------------------------------------------------------------

def chr_akane():
    leaf = leaf_part("Leaf", {
        "center": (0.0, 0.0, 0.42), "core": 0.36,
        # 上・斜め上・横・斜め下の7枚。下の2枚は足のあたりまで横へ張り出す
        "lobes": [(90, 0.7, 0.17), (52, 0.68, 0.17), (128, 0.68, 0.17), (15, 0.7, 0.165), (165, 0.7, 0.165),
                  (-18, 0.64, 0.15), (198, 0.64, 0.15)],
        "belly": 0.62, "tip_sharp": 1.4, "teeth": 0.1, "teeth_count": 2, "ovate": True,
        "cup": 0.3, "lean": -4.0, "thick": 0.25, "front_bias": 0.62,
        "bulge": (0.1, 0.12, 0.46, 0.3, -0.14),
        "palette": {
            "center": nc.hex_color("FFD7A2"), "mid": nc.hex_color("FF8A4A"), "tip": nc.hex_color("EF3D35"),
            "back_center": nc.hex_color("FFD09A"), "back_tip": nc.hex_color("EC3C33"),
            "vein": nc.hex_color("FFB46A"), "vein_back": nc.hex_color("D8402E"),
            "body": nc.hex_color("FFDDB0"), "body_edge": nc.hex_color("FFC690"), "rim": nc.hex_color("E2302C"),
        },
        "base": (nc.hex_color("FFE2B2"), 0.1, 0.55), "fine_veins": 0.35, "speckle": (nc.hex_color("FFD27A"), 0.55),
        "vein_origin": -0.3,
        "grad": (0.1, 0.6, 0.5, 1.0), "vein_alpha": 0.7, "sheet": "akane", "sheet_height": 1.1,
    })
    body = ellipsoid_part("BodyCore", (0.0, -0.04, 0.25), (0.46, 0.27, 0.24), leaf.color, (0.0, 0.0), blend=0.06)
    return {"parts": [leaf, body] + feet((0.27, -0.24, 0.085), (0.115, 0.125, 0.095), nc.hex_color("F25C2E"), nc.hex_color("D8401F")),
            "face": ((0.0, 0.25), 0.72)}


def chr_ichousuke():
    pal = {
        "center": nc.hex_color("FFF0A8"), "mid": nc.hex_color("FFDD55"), "tip": nc.hex_color("F7C531"),
        "back_center": nc.hex_color("FFE47A"), "back_tip": nc.hex_color("F3BE2E"),
        "vein": nc.hex_color("EDBE36"), "vein_back": nc.hex_color("E6B530"),
        "body": nc.hex_color("FFF2B4"), "body_edge": nc.hex_color("FFE07A"), "rim": nc.hex_color("F0B828"),
    }
    leaf = leaf_part("Leaf", {
        "center": (0.0, 0.02, 0.36), "core": 0.4,
        # 扇: 5本の太い指（先は丸く平ら）。真ん中に切れ込み
        "lobes": [(14, 0.66, 0.2), (46, 0.74, 0.22), (80, 0.8, 0.2), (100, 0.8, 0.2), (134, 0.74, 0.22), (166, 0.66, 0.2)],
        "belly": 0.75, "tip_sharp": 0.22,
        "cup": 0.45, "lean": 14.0, "thick": 0.15,
        "bulge": (0.22, 0.16, 0.46, 0.3, -0.06),
        "palette": pal, "radial_lines": (34, 0.55), "vein_alpha": 0.35, "side_veins": False, "rim_alpha": 0.25,
        "base": (nc.hex_color("FFF4C0"), 0.05, 0.45), "speckle": (nc.hex_color("FFF8D8"), 0.3), "vein_origin": -0.3,
        "sheet": "ichousuke", "sheet_height": 1.22,
        "grad": (0.1, 0.5, 0.4, 1.0),
    })
    body = ellipsoid_part("BodyCore", (0.0, -0.06, 0.25), (0.44, 0.3, 0.24), leaf.color, (0.0, 0.0), blend=0.06)
    return {"parts": [leaf, body] + feet((0.24, -0.22, 0.08), (0.11, 0.12, 0.09), nc.hex_color("F4CD3E"), nc.hex_color("D9A92A")),
            "face": ((0.0, 0.25), 0.72)}


def chr_hasumaru():
    green, shade, light = nc.hex_color("6FCF67"), nc.hex_color("3FA34D"), nc.hex_color("9EDB86")
    # 後ろの大きなハスの葉（丸く、ふちが波打つ）。上が前へかぶさる
    big = leaf_part("Lotus", {
        "center": (0.0, 0.26, 0.56), "core": 0.56,
        "lobes": [(a, 0.72, 0.36) for a in (90, 40, 140, -8, 188, -52, 232)],
        "belly": 0.6, "tip_sharp": 0.35,
        "cup": -0.6, "lean": 24.0, "thick": 0.08,
        "palette": {
            "center": nc.hex_color("8FD878"), "mid": green, "tip": nc.hex_color("58B957"),
            "back_center": nc.hex_color("A6E08A"), "back_tip": shade,
            "vein": nc.hex_color("A8E28E"), "vein_back": nc.hex_color("B9EBA0"), "rim": nc.hex_color("4AAE4F"),
        },
        "vein_width": 0.02, "side_veins": False, "vein_alpha": 0.5, "rim_alpha": 0.2, "blend": 0.03, "fine_veins": 0.2,
        "sheet": "hasumaru", "sheet_height": 1.27, "sheet_clip": 0.2,
    })
    body_c = shaded(nc.hex_color("C9F0CF"), nc.hex_color("9FD9A2"), 0.0, 0.6, front=nc.hex_color("D2F4D6"))
    body = ellipsoid_part("Body", (0.0, -0.06, 0.34), (0.46, 0.4, 0.35), body_c, (0.0, 0.0), blend=0.04)
    # 頭の上の小さな若葉の冠（明るい黄緑、波打つ）
    crown = leaf_part("Crown", {
        "center": (0.0, -0.08, 0.66), "core": 0.16,
        "lobes": [(a, 0.38, 0.17) for a in (90, 58, 122, 26, 154, -6, 186)],
        "belly": 0.55, "tip_sharp": 0.5,
        "cup": 1.2, "lean": 58.0, "thick": 0.05, "face_up": True,
        "palette": {
            "center": nc.hex_color("D4F2A8"), "mid": light, "tip": nc.hex_color("8ACD6A"),
            "back_center": nc.hex_color("C2EA98"), "back_tip": nc.hex_color("86C766"),
            "vein": nc.hex_color("CFEFAA"), "vein_back": nc.hex_color("CFEFAA"),
        },
        "vein_alpha": 0.3, "blend": 0.02,
    })
    return {"parts": [big, body, crown] + feet((0.25, -0.22, 0.08), (0.12, 0.13, 0.095), nc.hex_color("C3EBC4"), nc.hex_color("9AD39D")),
            "face": ((0.0, 0.27), 0.74)}


def chr_sakurai():
    pal = {
        "center": nc.hex_color("FFE6EE"), "mid": nc.hex_color("FFA9C4"), "tip": nc.hex_color("FF86AC"),
        "back_center": nc.hex_color("FFD2DF"), "back_tip": nc.hex_color("FF8DB0"),
        "vein": nc.hex_color("FFC4D6"), "vein_back": nc.hex_color("FFC9D9"),
        "body": nc.hex_color("FFE3EB"), "body_edge": nc.hex_color("FFC2D4"), "rim": nc.hex_color("FF7FA6"),
    }
    leaf = leaf_part("Leaf", {
        "center": (0.0, 0.0, 0.42), "core": 0.36,
        # 花びら5枚。下の2枚は横へ大きく張り出す
        "lobes": [(90, 0.66, 0.23), (32, 0.7, 0.23), (148, 0.7, 0.23), (-20, 0.66, 0.21), (200, 0.66, 0.21)],
        "belly": 0.55, "tip_sharp": 0.7, "notch": (0.18, 0.1), "ovate": True,
        "cup": 0.3, "lean": -4.0, "thick": 0.25, "front_bias": 0.62,
        "bulge": (0.1, 0.12, 0.46, 0.3, -0.14),
        "palette": pal, "vein_width": 0.012, "vein_alpha": 0.35, "rim_alpha": 0.25,
        "base": (nc.hex_color("FFF0F4"), 0.1, 0.5), "fine_veins": 0.15, "speckle": (nc.hex_color("FFFFFF"), 0.35),
        "vein_origin": -0.3, "sheet": "sakurai", "sheet_height": 1.15,
    })
    body = ellipsoid_part("BodyCore", (0.0, -0.04, 0.25), (0.46, 0.27, 0.24), leaf.color, (0.0, 0.0), blend=0.06)
    # 頭の花（白〜淡いピンクの5枚、花芯は黄色）。右上（正面から見て）に付ける
    flower = leaf_part("Flower", {
        "center": (0.34, -0.24, 0.72), "core": 0.04,
        "lobes": [(90 + k * 72, 0.2, 0.105) for k in range(5)],
        "belly": 0.6, "tip_sharp": 0.4, "notch": (0.2, 0.03),
        "cup": -1.5, "lean": 22.0, "thick": 0.035, "thick_edge": 0.015,
        "palette": {
            "center": nc.hex_color("FFE9B0"), "mid": nc.hex_color("FFF6F8"), "tip": nc.hex_color("FFDCE6"),
            "back_center": nc.hex_color("FFEFF3"), "back_tip": nc.hex_color("FFD6E2"),
            "vein": nc.hex_color("FFE0E8"), "vein_back": nc.hex_color("FFE0E8"),
        },
        "grad": (0.15, 0.3, 0.5, 1.0), "vein_alpha": 0.2, "side_veins": False, "blend": 0.01,
    })
    flower.fuse = False
    center = ellipsoid_part("FlowerCenter", (0.34, -0.28, 0.715), (0.05, 0.03, 0.05),
                            lambda co, n: nc.hex_color("FFD23C"), blend=0.008, fuse=False)
    return {"parts": [leaf, body, flower, center] + feet((0.24, -0.23, 0.085), (0.115, 0.125, 0.095), nc.hex_color("FF9EBB"), nc.hex_color("F07A9C")),
            "face": ((0.0, 0.24), 0.72)}


def chr_donguri():
    cap_light, cap_dark = nc.hex_color("C98F55"), nc.hex_color("8E5A2E")
    body_c = shaded(nc.hex_color("FFE2B8"), nc.hex_color("F2C48C"), 0.0, 0.5, front=nc.hex_color("FFE6C0"))
    body = ellipsoid_part("Body", (0.0, 0.0, 0.36), (0.47, 0.44, 0.37), body_c, (0.0, 0.0), blend=0.015)

    def cap_color(co, n):
        # うろこ: 段ごとにずらした丸い模様。下のふちほど明るい
        el = math.atan2(co.z - 0.42, math.hypot(co.x, co.y))
        az = math.atan2(co.y, co.x)
        row = el / 0.16
        ri = math.floor(row)
        cell = az / (0.42 / max(0.35, math.cos(el))) + (0.5 if ri % 2 else 0.0)
        fx, fy = cell - math.floor(cell) - 0.5, row - ri - 0.5
        d = math.sqrt(fx * fx * 1.2 + fy * fy)
        edge = nc.smoothstep(0.32, 0.5, d)
        c = nc.lerp_color(cap_light, cap_dark, 0.25 + 0.55 * edge)
        c = nc.mul_color(c, 0.94 + 0.12 * nc.noise3(co, 30.0))
        return c

    # 帽子: 上は丸く、下はほぼ平ら（つばのように体へかぶさる）
    cap_obj = nc.ellipsoid("Cap", (0.0, 0.02, 0.5), (0.53, 0.51, 0.36), segments=48, rings=24)
    for v in cap_obj.data.vertices:
        if v.co.z < 0.5:
            v.co.z = 0.5 + (v.co.z - 0.5) * 0.28
    cap = Part(cap_obj, cap_color, lambda co, n: (1.0, 0.0), blend=0.01)
    # うろこのふくらみ（小さな平たい丸を段に並べる）
    scales = []
    for ring, (el_deg, count) in enumerate([(4, 22), (22, 20), (40, 16), (58, 11), (74, 6)]):
        el = math.radians(el_deg)
        for k in range(count):
            az = (k + (0.5 if ring % 2 else 0.0)) / count * math.pi * 2
            dirv = Vector((math.cos(az) * math.cos(el), math.sin(az) * math.cos(el), math.sin(el)))
            pos = Vector((0.0, 0.02, 0.5)) + Vector((dirv.x * 0.52, dirv.y * 0.5, dirv.z * 0.36)) * 0.98
            rot = dirv.to_track_quat("Z", "Y").to_matrix()
            scales.append(nc.ellipsoid("Scale", pos, (0.085, 0.07, 0.03), segments=12, rings=6, rotation=rot))
    scale_obj = nc.join(scales, "Scales")
    scale_part = Part(scale_obj, cap_color, lambda co, n: (1.0, 0.0), blend=0.01)
    stem_obj = nc.join([nc.cylinder("Stem", (0.0, 0.02, 0.82), (0.05, 0.05, 1.0), 0.06, 0.05, segments=16),
                        nc.ellipsoid("StemTip", (0.05, 0.05, 1.0), (0.055, 0.055, 0.035), segments=16, rings=8)], "StemAll")
    stem = Part(stem_obj, shaded(nc.hex_color("B07A45"), nc.hex_color("7E5028"), 0.85, 1.02), lambda co, n: (1.0, 0.0), blend=0.01)

    # 帽子の下の体（帽子より下だけ）を残すため、体と帽子の色の境目は高さでも決める
    def body_or_cap(co, n):
        rim = 0.42 + 0.03 * math.cos(math.atan2(co.y, co.x) * 2)
        return cap_color(co, n) if co.z > rim + 0.02 else body_c(co, n)

    body.color = body_or_cap
    return {"parts": [body, cap, scale_part, stem] + feet((0.25, -0.24, 0.08), (0.11, 0.12, 0.09), nc.hex_color("B57646"), nc.hex_color("8C5530")),
            "face": ((0.0, 0.23), 0.7)}


def evil_leaf(center, lobes, palette, **kw):
    p = {
        "center": center, "core": 0.34, "lobes": lobes,
        "belly": 0.6, "tip_sharp": 1.5, "teeth": 0.08, "teeth_count": 2, "ovate": True,
        "cup": 0.3, "lean": -4.0, "thick": 0.25, "front_bias": 0.62,
        "bulge": (0.1, 0.12, 0.44, 0.28, -0.16),
        "palette": palette, "vein_width": 0.014, "vein_alpha": 0.85, "rim_alpha": 0.5,
        "body_soft": (0.4, 1.15), "vein_origin": -0.3, "fine_veins": 0.25,
    }
    p.update(kw)
    return leaf_part("Leaf", p)


def chr_warumomiji():
    pal = {
        "center": nc.hex_color("FF9C86"), "mid": nc.hex_color("D3263A"), "tip": nc.hex_color("861127"),
        "back_center": nc.hex_color("9E1A2E"), "back_tip": nc.hex_color("6B0E20"),
        "vein": nc.hex_color("FF4A55"), "vein_back": nc.hex_color("E62A3C"),
        "body": nc.hex_color("FFB8A0"), "body_edge": nc.hex_color("F06A62"), "rim": nc.hex_color("6E0A1C"),
    }
    leaf = evil_leaf((0.0, 0.0, 0.44),
                     [(90, 0.7, 0.16), (62, 0.68, 0.16), (118, 0.68, 0.16), (34, 0.7, 0.16), (146, 0.7, 0.16),
                      (6, 0.68, 0.15), (174, 0.68, 0.15), (-22, 0.62, 0.14), (202, 0.62, 0.14)],
                     pal, grad=(0.06, 0.45, 0.4, 1.0), sheet="warumomiji", sheet_height=1.22)
    body = ellipsoid_part("BodyCore", (0.0, -0.04, 0.23), (0.44, 0.27, 0.22), leaf.color, (0.0, 0.0), blend=0.06)
    return {"parts": [leaf, body] + feet((0.25, -0.22, 0.08), (0.11, 0.12, 0.09), nc.hex_color("9E2234"), nc.hex_color("6E1222")),
            "face": ((0.0, 0.24), 0.7)}


def chr_kurogashi():
    pal = {
        "center": nc.hex_color("C9A2E6"), "mid": nc.hex_color("4E2C66"), "tip": nc.hex_color("2C1838"),
        "back_center": nc.hex_color("3E2452"), "back_tip": nc.hex_color("26142F"),
        "vein": nc.hex_color("B66AE8"), "vein_back": nc.hex_color("9A4FD0"),
        "body": nc.hex_color("D8B6F0"), "body_edge": nc.hex_color("9A70C0"), "rim": nc.hex_color("D24CF0"),
    }
    # とがった葉が何枚も重なった形（ふちはマゼンタに光る）
    leaf = evil_leaf((0.0, 0.0, 0.42),
                     [(90, 0.78, 0.14), (62, 0.75, 0.14), (118, 0.75, 0.14), (34, 0.74, 0.135), (146, 0.74, 0.135),
                      (6, 0.7, 0.13), (174, 0.7, 0.13), (-22, 0.62, 0.12), (202, 0.62, 0.12)],
                     pal, tip_sharp=2.4, belly=0.5, core=0.3, teeth=0.0, rim_from=0.84, rim_alpha=0.8,
                     grad=(0.1, 0.5, 0.45, 1.0), bulge=(0.1, 0.12, 0.44, 0.26, -0.19), body_soft=(0.6, 1.3),
                     sheet="kurogashi", sheet_height=1.24)
    body = ellipsoid_part("BodyCore", (0.0, -0.04, 0.2), (0.44, 0.27, 0.2), leaf.color, (0.0, 0.0), blend=0.06)
    return {"parts": [leaf, body] + feet((0.24, -0.22, 0.075), (0.11, 0.115, 0.085), nc.hex_color("4A2C5C"), nc.hex_color("2E1A3A")),
            "face": ((0.0, 0.21), 0.68)}


def chr_matsuouji_hashou():
    pal = {
        "center": nc.hex_color("E8A6EA"), "mid": nc.hex_color("5A2A62"), "tip": nc.hex_color("32163A"),
        "back_center": nc.hex_color("4A2252"), "back_tip": nc.hex_color("2A1230"),
        "vein": nc.hex_color("D05AD8"), "vein_back": nc.hex_color("B848C8"),
        "body": nc.hex_color("F0BCEE"), "body_edge": nc.hex_color("B878C4"), "rim": nc.hex_color("E04CC8"),
    }
    leaf = evil_leaf((0.0, 0.0, 0.62),
                     [(90, 0.72, 0.15), (62, 0.7, 0.15), (118, 0.7, 0.15), (34, 0.7, 0.15), (146, 0.7, 0.15),
                      (6, 0.64, 0.14), (174, 0.64, 0.14), (-22, 0.54, 0.13), (202, 0.54, 0.13)],
                     pal, rim_alpha=0.6, body_soft=(0.6, 1.3), tip_sharp=1.7, bulge=(0.2, 0.15, 0.4, 0.28, -0.18))
    body = ellipsoid_part("BodyCore", (0.0, -0.05, 0.42), (0.38, 0.25, 0.2), leaf.color, (0.0, 0.0), blend=0.06)
    # 葉のマント: 体のまわりに葉を1枚ずつ、外へ下向きに並べる（ふちはピンク、葉脈は金）
    gold = nc.hex_color("F5C04A")
    cape_pal = {
        "center": nc.hex_color("4A2054"), "mid": nc.hex_color("5A2A64"), "tip": nc.hex_color("E25ACB"),
        "back_center": nc.hex_color("3A1842"), "back_tip": nc.hex_color("C74AB4"),
        "vein": gold, "vein_back": nc.hex_color("D9A23E"), "rim": nc.hex_color("FF7AD8"),
    }
    cape = []
    for k, az in enumerate((-90, -50, -130, -10, -170, 30, 210, 90)):
        a = math.radians(az)
        length = 0.52 if abs(az + 90) < 60 else 0.6
        cx, cy = math.cos(a) * 0.28, math.sin(a) * 0.24
        cape.append(leaf_part("Cape", {
            # 1枚の葉を、根元を体に付けて外へ向ける（葉の中心＝根元）
            "center": (cx, cy, 0.36), "core": 0.05,
            "lobes": [(-90, length, 0.21)],
            "belly": 0.5, "tip_sharp": 1.4, "ovate": True,
            "cup": -0.3, "lean": 0.0, "thick": 0.05, "thick_edge": 0.015,
            # 下向きの葉を、外へ 50° 開いてから体のまわりの向きへ回す
            "rot": (0.0, 0.0, 0.0) if False else None,
            "palette": cape_pal, "vein_alpha": 0.8, "vein_width": 0.012, "rim_alpha": 0.7, "rim_from": 0.8,
            "grad": (0.2, 0.5, 0.75, 1.0), "blend": 0.02, "side_veins": False,
        }))
        # 回転: まず X で外へ開き（葉は -Y が外になる向きで作られている）、Z で体のまわりの向きへ
        from mathutils import Euler
        part = cape[-1]
        rot = Matrix.Rotation(a + math.pi / 2, 3, "Z") @ Matrix.Rotation(math.radians(-42), 3, "X")
        c = Vector((cx, cy, 0.36))
        for v in part.obj.data.vertices:
            v.co = c + rot @ (v.co - c)
        part.obj.data.update()
        bm = nc.bmesh.new()
        bm.from_mesh(part.obj.data)
        part.bvh = nc.BVHTree.FromBMesh(bm)
        bm.free()
    for part, az in zip(cape, (-90, -50, -130, -10, -170, 30, 210, 90)):
        a = math.radians(az)
        rot = Matrix.Rotation(a + math.pi / 2, 3, "Z") @ Matrix.Rotation(math.radians(-42), 3, "X")
        frame_c = Vector((math.cos(a) * 0.28, math.sin(a) * 0.24, 0.36))
        old_color, old_mask = part.color, part.mask

        def make(old_color, old_mask, rot, frame_c):
            inv = rot.transposed()

            def color(co, n):
                return old_color(frame_c + inv @ (co - frame_c), inv @ n)

            def mask(co, n):
                return old_mask(frame_c + inv @ (co - frame_c), inv @ n)
            return color, mask
        part.color, part.mask = make(old_color, old_mask, rot, frame_c)
    # 王冠（金・赤い宝石）と胸の飾り
    crown_parts = []
    cc = Vector((0.3, 0.1, 1.14))
    tilt = Matrix.Rotation(math.radians(-22), 3, "Y") @ Matrix.Rotation(math.radians(-12), 3, "X")
    crown_parts.append(nc.cylinder("CrownBand", cc + tilt @ Vector((0, 0, -0.05)), cc + tilt @ Vector((0, 0, 0.05)), 0.15, 0.17, segments=24))
    for k in range(5):
        a = k / 5 * math.pi * 2
        base = cc + tilt @ Vector((math.cos(a) * 0.16, math.sin(a) * 0.16, 0.04))
        tip = cc + tilt @ Vector((math.cos(a) * 0.19, math.sin(a) * 0.19, 0.17))
        crown_parts.append(nc.cylinder("CrownSpike", base, tip, 0.05, 0.015, segments=10))
        crown_parts.append(nc.ellipsoid("CrownBall", tip, (0.03, 0.03, 0.03), segments=10, rings=6))
    crown_obj = nc.join(crown_parts, "CrownAll")
    gem_c = Vector((0.3, -0.29, 1.13))
    gem_pos = cc + tilt @ Vector((0, -0.17, 0.0))
    crown = Part(crown_obj, shaded(nc.hex_color("FFD866"), nc.hex_color("D99A2A"), 1.05, 1.3), lambda co, n: (0.0, 0.0), blend=0.006, fuse=False)
    gem = ellipsoid_part("Gem", gem_pos, (0.04, 0.025, 0.05), lambda co, n: nc.hex_color("E8264A"), blend=0.004, fuse=False)
    brooch = ellipsoid_part("Brooch", (0.0, -0.33, 0.26), (0.09, 0.04, 0.09), shaded(nc.hex_color("FFD866"), nc.hex_color("D99A2A"), 0.18, 0.34),
                            blend=0.006, rotation=Matrix.Rotation(math.radians(45), 3, "Y"), fuse=False)
    brooch_gem = ellipsoid_part("BroochGem", (0.0, -0.37, 0.26), (0.045, 0.02, 0.045), lambda co, n: nc.hex_color("E8264A"), blend=0.004,
                                rotation=Matrix.Rotation(math.radians(45), 3, "Y"), fuse=False)
    return {"parts": [leaf, body] + cape + [crown, gem, brooch, brooch_gem] + feet((0.2, -0.16, 0.06), (0.1, 0.1, 0.07), nc.hex_color("5A2A62"), nc.hex_color("3A1842")),
            "face": ((0.0, 0.44), 0.68)}


SPECS = {
    "akane": chr_akane,
    "ichousuke": chr_ichousuke,
    "hasumaru": chr_hasumaru,
    "sakurai": chr_sakurai,
    "donguri": chr_donguri,
    "warumomiji": chr_warumomiji,
    "kurogashi": chr_kurogashi,
    "matsuouji_hashou": chr_matsuouji_hashou,
}


# ============================================================
# 組み立て
# ============================================================

def build_character(key, preview):
    nc.reset()
    spec = SPECS[key]()
    parts = spec["parts"]
    fused = [p for p in parts if p.fuse]
    loose = [p for p in parts if not p.fuse]
    # 部品の形は塗り分けに使うので、つなぐ前に複製しておく
    body = nc.join([dup(p.obj) for p in fused], "Body")
    nc.remesh(body, VOXEL, smooth_iterations=4, smooth_factor=0.5)
    nc.decimate(body, TARGET_TRIS)
    if loose:
        extras = nc.join([dup(p.obj) for p in loose], "Extras")
        nc.remesh(extras, VOXEL * 0.45, smooth_iterations=2, smooth_factor=0.5)
        nc.decimate(extras, 2500)
        body = nc.join([body, extras], "Body")
    nc.shade_smooth(body)
    global BAKED
    image = None
    if "--no-bake" in nc.args():
        paint_parts(body, parts)
    else:
        global PROJECTION
        PROJECTION = None
        if "--no-projection" not in nc.args():
            proj = Projection(key, body)
            PROJECTION = proj if proj.ok else None
            print(f"  projection: {'設定画を投影' if PROJECTION else 'なし（手続きの色）'}")
        image = bake_texture(body, parts, os.path.join(OUT_DIR, f"tex_{key}.png"))
    BAKED = image
    for p in parts:
        nc.bpy.data.objects.remove(p.obj, do_unlink=True)
    center, size = spec["face"]
    face = nc.face_patch(body, center, size, size, steps=16, offset=0.006)
    print(f"[{key}] tris={nc.triangle_count(body)} face_tris={nc.triangle_count(face)}")

    if "--no-export" not in nc.args():
        nc.export_fbx(os.path.join(OUT_DIR, f"chr_{key}.fbx"), [body, face])
    if preview:
        render_preview(key, body, face)
    elif "--icons" in nc.args():
        render_icon(key, body, face)
    if "--ortho" in nc.args():
        render_ortho(key, body, face)


ICON_DIR = os.path.join(nc.PROJECT, "Assets", "NagaRace", "Art", "Textures", "Icons")


def render_icon(key, body, face):
    """UI 用の全身アイコン（256×256・透過）。正面やや上から、ふつうの顔で。"""
    import bpy
    body.data.materials.clear()
    body.data.materials.append(body_material())
    atlas = os.path.join(ATLAS_DIR, f"{key}_atlas_v2.png")
    face.data.materials.clear()
    face.data.materials.append(nc.face_material(atlas, cell=0))
    cam = nc.setup_preview_scene((512, 512), ground=False)
    scene = bpy.context.scene
    scene.render.film_transparent = True
    cam.data.type = "ORTHO"
    bb = [body.matrix_world @ Vector(c) for c in body.bound_box]
    width = max(p.x for p in bb) - min(p.x for p in bb)
    height = max(p.z for p in bb) - min(p.z for p in bb)
    cam.data.ortho_scale = max(width, height) * 1.06
    look = Vector((0, 0, (max(p.z for p in bb) + min(p.z for p in bb)) * 0.5))
    az, el = math.radians(-12), math.radians(8)
    cam.location = look + Vector((math.sin(az) * math.cos(el), -math.cos(az) * math.cos(el), math.sin(el))) * 8
    cam.rotation_euler = (look - cam.location).to_track_quat("-Z", "Y").to_euler()
    path = os.path.join(PREVIEW_DIR, f"icon_{key}_512.png")
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    img = bpy.data.images.load(path)
    img.scale(256, 256)
    os.makedirs(ICON_DIR, exist_ok=True)
    img.filepath_raw = os.path.join(ICON_DIR, f"icon_{key}.png")
    img.file_format = "PNG"
    img.save()


def render_ortho(key, body, face):
    """設定画と比べるための正射影（真正面・真横・真後ろ。透過）。Tools/compare_design.py で並べる。"""
    import bpy
    if not body.data.materials:
        body.data.materials.append(body_material())
        face.data.materials.append(nc.face_material(atlas_path(key), cell=0))
    for o in list(bpy.data.objects):
        if o.name == "Ground":
            o.hide_render = True
    cam = bpy.context.scene.camera or nc.setup_preview_scene((720, 720), ground=False)
    scene = bpy.context.scene
    scene.render.resolution_x = scene.render.resolution_y = 720
    scene.render.film_transparent = True
    cam.data.type = "ORTHO"
    bb = [body.matrix_world @ Vector(c) for c in body.bound_box]
    cam.data.ortho_scale = max(max(p.x for p in bb) - min(p.x for p in bb), max(p.z for p in bb) - min(p.z for p in bb),
                               max(p.y for p in bb) - min(p.y for p in bb)) * 1.15
    look = Vector((0, 0, (max(p.z for p in bb) + min(p.z for p in bb)) * 0.5))
    # 設定画の「左」は顔が画面の左を向く面（カメラは +X 側）
    for name, az in (("front", 0), ("left", 90), ("back", 180)):
        a = math.radians(az)
        cam.location = look + Vector((math.sin(a), -math.cos(a), 0)) * 8
        cam.rotation_euler = (look - cam.location).to_track_quat("-Z", "Y").to_euler()
        scene.render.filepath = os.path.join(PREVIEW_DIR, f"{key}_ortho_{name}.png")
        bpy.ops.render.render(write_still=True)


def dup(obj):
    copy = obj.copy()
    copy.data = obj.data.copy()
    nc.link(copy)
    return copy


ATLAS_OVERRIDE = None


def atlas_path(key):
    """確認用レンダリングに貼る表情アトラス（作ったものがあればそれ）。"""
    if ATLAS_OVERRIDE:
        return ATLAS_OVERRIDE
    return os.path.join(ATLAS_DIR, f"{key}_atlas_v2.png")


def render_preview(key, body, face):
    body.data.materials.clear()
    body.data.materials.append(body_material())
    atlas = atlas_path(key)
    if os.path.exists(atlas):
        face.data.materials.append(nc.face_material(atlas, cell=0))
    else:
        face.hide_render = True
    cam = nc.setup_preview_scene((720, 720))
    os.makedirs(PREVIEW_DIR, exist_ok=True)
    nc.render_views(cam, body, os.path.join(PREVIEW_DIR, key),
                    [("front", 0, 6), ("left", -90, 6), ("back", 180, 6), ("q34", -35, 18), ("race", 180, 28)], distance=6.0)

# ============================================================
# 葉の舟（全キャラ共通。-Y = 進行方向。長さ 2.2・幅 1.3）
# ============================================================

BOAT_LENGTH = 2.2
BOAT_WIDTH = 1.3


def boat_half_width(u):
    """u = 0（へさき）〜 1（とも）での半幅。両端がとがった葉の形。"""
    return max(0.04, BOAT_WIDTH * 0.5 * (math.sin(math.pi * nc.clamp01(u)) ** 0.8))


def build_boat(preview):
    nc.reset()
    nu, nv = 90, 36
    thick = 0.07
    verts, faces = [], []

    def surface(u, v):
        # v = -1（左のふち）〜 1（右のふち）
        y = (u - 0.5) * BOAT_LENGTH * -1.0  # u=0 がへさき（-Y）
        w = boat_half_width(u)
        x = v * w
        # 椀の形: 中央が低く、ふちと両端が上がる
        end = abs(u - 0.5) * 2
        z = 0.06 + 0.25 * abs(v) ** 2.0 + 0.24 * end ** 3.2
        # ふちは内側へ少し巻き込む
        x *= 1.0 - 0.06 * abs(v) ** 6
        return Vector((x, y, z))

    for side in (0, 1):
        for i in range(nu + 1):
            u = 0.004 + 0.992 * i / nu
            for j in range(nv + 1):
                v = -1 + 2 * j / nv
                p = surface(u, v)
                if side == 1:
                    p = p + Vector((0, 0, -thick))
                verts.append(p)
    row = nv + 1
    off = (nu + 1) * row
    for i in range(nu):
        for j in range(nv):
            a = i * row + j
            faces.append((a, a + 1, a + row + 1, a + row))
            b = off + a
            faces.append((b, b + row, b + row + 1, b + 1))
    # ふちを閉じる
    for i in range(nu):
        for j in (0, nv):
            a, b = i * row + j, (i + 1) * row + j
            faces.append((a, b, off + b, off + a) if j == 0 else (a, off + a, off + b, b))
    for j in range(nv):
        for i in (0, nu):
            a, b = i * row + j, i * row + j + 1
            faces.append((a, off + a, off + b, b) if i == 0 else (a, b, off + b, off + a))
    hull = nc.mesh_object("Hull", verts, faces)
    # ふちの丸い巻き（太い縁）
    rims = []
    for sgn in (-1, 1):
        pts = [surface(0.004 + 0.992 * k / 40, sgn * 1.0) + Vector((0, 0, -0.01)) for k in range(41)]
        for k in range(40):
            rims.append(nc.cylinder("Rim", pts[k], pts[k + 1], 0.042, 0.042, segments=10))
            rims.append(nc.ellipsoid("RimJoint", pts[k], (0.042, 0.042, 0.042), segments=10, rings=6))
    # とも（後ろ）の葉柄
    stem_pts = [Vector((0, BOAT_LENGTH * 0.5 - 0.02, 0.28)), Vector((0, BOAT_LENGTH * 0.5 + 0.12, 0.36)),
                Vector((0.04, BOAT_LENGTH * 0.5 + 0.2, 0.5)), Vector((0.1, BOAT_LENGTH * 0.5 + 0.16, 0.6))]
    stems = [nc.cylinder("Stem", stem_pts[k], stem_pts[k + 1], 0.045 - k * 0.008, 0.04 - k * 0.008, segments=12) for k in range(3)]
    boat = nc.join([hull] + rims + stems, "Boat")
    nc.remesh(boat, 0.01, smooth_iterations=3, smooth_factor=0.5)
    nc.decimate(boat, 3000)
    nc.shade_smooth(boat)

    light, mid, dark = nc.hex_color("7CC85A"), nc.hex_color("4FA843"), nc.hex_color("347F35")
    vein = nc.hex_color("B8E88C")
    stem_c = nc.hex_color("7A9A3A")

    def color(co, n):
        if co.y > BOAT_LENGTH * 0.5 - 0.03 and co.z > 0.22 and abs(co.x) < 0.14:
            return stem_c
        u = nc.clamp01(0.5 - co.y / BOAT_LENGTH)
        w = max(1e-3, boat_half_width(u))
        v = abs(co.x) / w
        inside = n.z > 0.2
        c = nc.lerp_color(light, mid, nc.smoothstep(0.1, 0.8, v))
        c = nc.lerp_color(c, dark, nc.smoothstep(0.8, 1.0, v) * 0.8)
        if not inside:
            c = nc.lerp_color(mid, dark, nc.smoothstep(0.0, 0.9, v) * 0.6 + 0.2)
        # 主脈と側脈
        mv = 1.0 - nc.smoothstep(0.012, 0.03, abs(co.x))
        ph = (co.y * 1.0 + abs(co.x) * 1.4) / 0.26
        sv = (1.0 - nc.smoothstep(0.04, 0.1, abs(ph - round(ph)))) * nc.smoothstep(0.05, 0.12, abs(co.x)) * (1 - nc.smoothstep(0.6, 0.9, v))
        c = nc.lerp_color(c, vein, max(mv, sv * 0.5) * (0.8 if inside else 0.45))
        # ふちのつや
        c = nc.lerp_color(c, nc.hex_color("A6DE78"), nc.smoothstep(0.93, 1.0, v) * 0.5)
        g = nc.noise3(co, 30.0)
        return nc.mul_color(c, 0.96 + 0.08 * g)

    nc.paint(boat, color)
    nc.write_mask_uv(boat, lambda co, n: (1.0, 0.0))
    print(f"[boat] tris={nc.triangle_count(boat)}")
    if "--no-export" not in nc.args():
        nc.export_fbx(os.path.join(OUT_DIR, "chr_boat.fbx"), [boat])
    if preview:
        boat.data.materials.append(nc.vertex_color_material(roughness=0.5))
        cam = nc.setup_preview_scene((720, 720))
        os.makedirs(PREVIEW_DIR, exist_ok=True)
        nc.render_views(cam, boat, os.path.join(PREVIEW_DIR, "boat"),
                        [("front", 0, 8), ("left", -90, 8), ("back", 180, 30), ("q34", -40, 35)], distance=9.0)


def main():
    a = nc.args()
    keys = [k for k in a if not k.startswith("--")] or list(SPECS.keys()) + ["boat"]
    preview = "--preview" in a
    for key in keys:
        if key == "boat":
            build_boat(preview)
        else:
            build_character(key, preview)


if __name__ == "__main__":
    main()
