"""
ながレースの背景モジュール（川辺の小物）を Blender で作り、Unity 向けの FBX に書き出す。

  blender -b --factory-startup --python Tools/blender/make_environment.py -- [name ...] [--preview] [--no-export]

- name を省くと全部。出力: Assets/NagaRace/Art/Models/Environment/env_<name>.fbx（1メッシュ・頂点カラー）
- --preview: D:/Develop/00.Claud/17.nagalace/shots/env/<group>.png に並べてレンダリング

原点・大きさの約束（Unity 側の EnvironmentArt と対応。docs/15 §4.3）:
- 基本は接地面の中心。ゲーム内の大きさ（m）で作る
- 岩・山・丘・茂みの塊は「中心が原点・半径 1」の単位の大きさ（呼び出し側の size をそのまま掛ける）
- 水車は軸の中心が原点（軸は X 方向）
- 長さ・幅が変わるもの（橋・柵・門）は基準の長さで作り、Unity で伸ばす（橋 21 m・柵 8.6 m・門 15 m）
- Blender の -Y が正面（Unity の +Z）。「川に沿う向き」のもの（柵・石垣・橋の長さ）は Blender の Y 方向に伸ばす
"""

import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import naga_common as nc  # noqa: E402
from naga_common import Vector, Matrix  # noqa: E402
import bpy  # noqa: E402

OUT_DIR = os.path.join(nc.PROJECT, "Assets", "NagaRace", "Art", "Models", "Environment")
PREVIEW_DIR = os.path.normpath(os.path.join(nc.PROJECT, "..", "shots", "env"))

H = nc.hex_color

# ---- 色（参考画像から） ----
STONE = H("9C9FA6")
STONE_LIGHT = H("CDD0D5")
STONE_DARK = H("6F737B")
MOSS = H("6A9640")
MOSS_LIGHT = H("8CB650")
WOOD = H("A9693A")
WOOD_DARK = H("6B4128")
WOOD_LIGHT = H("CB8D52")
RED = H("E0432F")
RED_DARK = H("B12F25")
BLACK = H("2E2826")
ROOF = H("3D5C9E")
ROOF_DARK = H("27407A")
WALL = H("F4ECDD")
PINK = H("F6B3CB")
PINK_LIGHT = H("FFDCE8")
PINK_DEEP = H("E98AB0")
GREEN = H("5C9E3C")
GREEN_LIGHT = H("A2CF55")
GREEN_DARK = H("3A6E2E")
PINE = H("2E6A45")
PINE_LIGHT = H("5A9A57")
GOLD = H("F2C14E")
GOLD_DARK = H("C98F2A")
TRUNK = H("7A5236")
CHERRY_TRUNK = H("5E3D2E")
WHITE = H("FBF8F2")
ROPE = H("D9C08A")
CLOTH_RED = H("DD3B2C")
LIGHT_WARM = H("FFE7A3")


# ============================================================
# 共通の部品
# ============================================================

def bevel(obj, width=0.04, segments=2, angle=35):
    mod = obj.modifiers.new("Bevel", "BEVEL")
    mod.width = width
    mod.segments = segments
    mod.limit_method = "ANGLE"
    mod.angle_limit = math.radians(angle)
    mod.harden_normals = False
    nc.apply_modifier(obj, mod)
    return obj


def solid(obj, color, vary=0.05, scale=2.5, top=None, top_k=0.0, bottom_dark=0.0):
    """単色（少しの色むら・上面を明るく・下を暗く）で塗る。"""
    zs = [v.co.z for v in obj.data.vertices] or [0]
    z0, z1 = min(zs), max(zs)

    def fn(co, n):
        c = nc.mul_color(color, 1.0 + vary * (nc.noise3(co, scale) - 0.5) * 2.0)
        if top is not None:
            c = nc.lerp_color(c, top, nc.clamp01(n.z) * top_k)
        if bottom_dark > 0 and z1 > z0:
            c = nc.mul_color(c, 1.0 - bottom_dark * (1.0 - nc.smoothstep(z0, z0 + (z1 - z0) * 0.35, co.z)))
        return c

    nc.paint(obj, fn)
    return obj


def organic(obj, voxel, smooth_iterations=3, tris=600):
    nc.remesh(obj, voxel, smooth_iterations=smooth_iterations, smooth_factor=0.6)
    nc.decimate(obj, tris)
    nc.shade_smooth(obj)
    return obj


def flat(obj):
    for p in obj.data.polygons:
        p.use_smooth = False
    return obj


def smooth(obj):
    nc.shade_smooth(obj)
    return obj


def lumpy(obj, amount, scale, seed=0.0):
    """表面を低い周波数のノイズで少しでこぼこにする（岩・雲のような塊）。"""
    for v in obj.data.vertices:
        p = v.co
        k = nc.noise3((p.x + seed, p.y - seed, p.z + seed * 0.7), scale) - 0.5
        k2 = nc.noise3((p.x * 2.1 - seed, p.y * 2.1, p.z * 2.1 + seed), scale) - 0.5
        v.co = p + v.normal * (k * amount + k2 * amount * 0.4)
    obj.data.update()
    return obj


def finish(obj, name):
    obj.name = name
    obj.data.name = name
    return obj


def rot_z(deg):
    return Matrix.Rotation(math.radians(deg), 3, "Z")


def rot_x(deg):
    return Matrix.Rotation(math.radians(deg), 3, "X")


def rot_y(deg):
    return Matrix.Rotation(math.radians(deg), 3, "Y")


def beam(name, p0, p1, w, h, color, bev=0.03, up=(0, 0, 1)):
    """p0→p1 の角材（幅 w・高さ h）。"""
    p0, p1 = Vector(p0), Vector(p1)
    d = p1 - p0
    length = d.length
    o = nc.box(name, (0, 0, 0), (w, length, h))
    # Y を d の向きへ
    y = d.normalized()
    upv = Vector(up)
    x = y.cross(upv)
    if x.length < 1e-4:
        x = Vector((1, 0, 0))
    x.normalize()
    z = x.cross(y).normalized()
    m = Matrix((x, y, z)).transposed().to_4x4()
    o.data.transform(m)
    o.data.transform(Matrix.Translation((p0 + p1) * 0.5))
    if bev > 0:
        bevel(o, min(bev, w * 0.3, h * 0.3))
    flat(o)
    solid(o, color, vary=0.06, scale=1.5)
    return o


def post(name, p0, height, r0, r1, color, segments=12, bev=0.03):
    o = nc.cylinder(name, p0, (p0[0], p0[1], p0[2] + height), r0, r1, segments=segments)
    if bev > 0:
        bevel(o, min(bev, r1 * 0.4), segments=2, angle=50)
    smooth(o)
    solid(o, color, vary=0.06, scale=1.5)
    return o


def sphere(name, center, radii, color, segments=16, rings=10, top=None, top_k=0.0):
    o = nc.ellipsoid(name, center, radii, segments=segments, rings=rings)
    smooth(o)
    solid(o, color, vary=0.04, top=top, top_k=top_k)
    return o


def leaf_emblem(x, z, cx, cz, size):
    """もみじの印（のぼり・看板の白い紋）。x, z は布の上の位置。1 なら印の中。"""
    dx, dz = (x - cx) / size, (z - cz) / size
    r = math.hypot(dx, dz)
    a = math.atan2(dz, dx)
    # 上・左右上・左右の5枚の葉先（とがらせる）。下は軸
    best = 0.32
    for deg, length in ((90, 1.0), (40, 0.9), (140, 0.9), (-5, 0.72), (185, 0.72)):
        d = abs((math.degrees(a) - deg + 180) % 360 - 180) / 26.0
        if d < 1.0:
            best = max(best, 0.32 + (length - 0.32) * (1.0 - d) ** 1.4)
    stem = abs(dx + dz * 0.15) < 0.05 and -0.85 < dz < -0.2
    return 1.0 if r < best or stem else 0.0


# ============================================================
# 岩（単位の大きさ: 中心が原点・半径およそ 1）
# ============================================================

def rock_shape(seed, flat_k=0.0, moss=True, tris=220):
    rnd = random.Random(seed)
    parts = []
    parts.append(nc.ellipsoid("r", (0, 0, 0), (1.0, 0.9, 0.85 - flat_k * 0.45), segments=32, rings=18))
    for i in range(2 + rnd.randint(0, 2)):
        a = rnd.uniform(0, math.pi * 2)
        c = (math.cos(a) * rnd.uniform(0.35, 0.6), math.sin(a) * rnd.uniform(0.3, 0.55), rnd.uniform(-0.2, 0.25 - flat_k * 0.3))
        s = rnd.uniform(0.45, 0.7)
        parts.append(nc.ellipsoid("r2", c, (s, s * rnd.uniform(0.8, 1.1), s * (0.8 - flat_k * 0.4)), segments=24, rings=12))
    o = nc.join(parts, "rock")
    nc.remesh(o, 0.06, smooth_iterations=2, smooth_factor=0.5)
    lumpy(o, 0.12, 1.6, seed * 3.7)
    # 平たい岩は上を平らに（飛び石）
    if flat_k > 0:
        for v in o.data.vertices:
            if v.co.z > 0.25:
                v.co.z = 0.25 + (v.co.z - 0.25) * 0.25
    # 角を少し立てる（ゆるい多面体の岩らしさ）
    nc.decimate(o, tris)
    for p in o.data.polygons:
        p.use_smooth = True
    # 大きさをおよそ ±1 にそろえる
    bb = [v.co for v in o.data.vertices]
    mx = max(max(abs(c.x) for c in bb), max(abs(c.y) for c in bb))
    mz = max(abs(c.z) for c in bb)
    for v in o.data.vertices:
        v.co.x /= mx
        v.co.y /= mx
        v.co.z /= max(mz, 0.4) / (1.0 - flat_k * 0.5)
    o.data.update()
    shade = rnd.uniform(0.94, 1.06)
    warm = rnd.uniform(-0.03, 0.03)

    def color(co, n):
        g = nc.noise3(co, 2.2)
        f = nc.noise3(co, 7.0)
        base = nc.lerp_color(STONE_DARK, STONE, nc.smoothstep(-0.9, 0.3, co.z))
        base = nc.lerp_color(base, STONE_LIGHT, nc.clamp01(n.z) * 0.45 + (g - 0.5) * 0.3)
        base = (base[0] * shade + warm, base[1] * shade, base[2] * shade - warm)
        base = nc.mul_color(base, 0.94 + f * 0.12)
        if moss:
            m = nc.smoothstep(0.35, 0.75, n.z + (g - 0.5) * 0.7) * nc.smoothstep(-0.2, 0.3, co.z)
            mc = nc.lerp_color(MOSS, MOSS_LIGHT, f)
            base = nc.lerp_color(base, mc, m)
        return base

    nc.paint(o, color)
    return o


# ============================================================
# 草木
# ============================================================

def crown_color(light, mid, dark, sparkle=None):
    def fn(co, n):
        g = nc.noise3(co, 1.4)
        f = nc.noise3(co, 4.5)
        k = nc.clamp01(n.z * 0.6 + 0.4 + (g - 0.5) * 0.5)
        c = nc.lerp_color(dark, mid, nc.smoothstep(0.1, 0.55, k))
        c = nc.lerp_color(c, light, nc.smoothstep(0.62, 1.0, k))
        c = nc.mul_color(c, 0.95 + f * 0.1)
        if sparkle is not None and f > 0.78 and n.z > -0.2:
            c = nc.lerp_color(c, sparkle, (f - 0.78) / 0.22)
        return c
    return fn


def trunk(name, base, top, r0, r1, branches=(), color=TRUNK):
    parts = [nc.cylinder(name, base, top, r0, r1, segments=10)]
    for b0, b1, br in branches:
        parts.append(nc.cylinder(name + "b", b0, b1, br, br * 0.6, segments=8))
    o = nc.join(parts, name)
    nc.remesh(o, max(0.03, r1 * 0.35), smooth_iterations=2)
    nc.decimate(o, 160)
    smooth(o)

    def fn(co, n):
        g = nc.noise3((co.x * 3, co.y * 3, co.z * 9), 1.0)
        return nc.mul_color(color, 0.85 + g * 0.3)

    nc.paint(o, fn)
    return o


def round_tree(seed, autumn=False):
    rnd = random.Random(seed)
    h = 3.4
    t = trunk("trunk", (0, 0, -0.1), (rnd.uniform(-0.1, 0.1), 0, h * 0.6), 0.22, 0.13,
              branches=[((0, 0, h * 0.45), (0.5, 0.2, h * 0.75), 0.07), ((0, 0, h * 0.5), (-0.45, -0.2, h * 0.8), 0.06)])
    blobs = []
    for i in range(5):
        a = i / 5 * math.pi * 2 + rnd.uniform(-0.3, 0.3)
        r = 0.0 if i == 0 else rnd.uniform(0.55, 0.8)
        c = (math.cos(a) * r, math.sin(a) * r, h * 0.8 + rnd.uniform(-0.15, 0.45) + (0.35 if i == 0 else 0))
        s = rnd.uniform(0.75, 0.95) * (1.15 if i == 0 else 1.0)
        blobs.append(nc.ellipsoid("c", c, (s, s, s * 0.85), segments=20, rings=12))
    # 表面に小さな葉のかたまり
    for i in range(26):
        a = rnd.uniform(0, math.pi * 2)
        el = rnd.uniform(-0.3, 1.2)
        d = Vector((math.cos(a) * math.cos(el), math.sin(a) * math.cos(el), math.sin(el) * 0.85))
        c = Vector((0, 0, h * 0.86)) + d * rnd.uniform(1.0, 1.25)
        s = rnd.uniform(0.28, 0.42)
        blobs.append(nc.ellipsoid("leafy", tuple(c), (s, s, s * 0.8), segments=10, rings=6))
    crown = nc.join(blobs, "crown")
    nc.remesh(crown, 0.08, smooth_iterations=1)
    lumpy(crown, 0.06, 3.0, seed)
    nc.decimate(crown, 460)
    smooth(crown)
    if autumn:
        nc.paint(crown, crown_color(H("FFD27A"), H("F09A3A"), H("C2622A")))
    else:
        nc.paint(crown, crown_color(GREEN_LIGHT, GREEN, GREEN_DARK))
    return nc.join([t, crown], "tree")


def pine_tier(z, radius, height, points, droop, twist):
    """針葉樹の1段（星形の裾が垂れる円錐）。"""
    verts = [Vector((0, 0, z + height))]
    ring = points * 2
    for i in range(ring):
        a = twist + i / ring * math.pi * 2
        tip = i % 2 == 0
        r = radius * (1.0 if tip else 0.72)
        zz = z - (droop if tip else 0.0)
        verts.append(Vector((math.cos(a) * r, math.sin(a) * r, zz)))
    # 裾の内側（裏面をふさぐ）
    verts.append(Vector((0, 0, z + height * 0.18)))
    faces = []
    for i in range(ring):
        a, b = 1 + i, 1 + (i + 1) % ring
        faces.append((0, a, b))
        faces.append((len(verts) - 1, b, a))
    return nc.mesh_object("tier", verts, faces)


def pine_tree(seed):
    rnd = random.Random(seed)
    h = 4.6
    t = trunk("trunk", (0, 0, -0.1), (0, 0, h * 0.4), 0.17, 0.12)
    tiers = []
    n = 5
    for i in range(n):
        z = h * (0.16 + i * 0.16)
        r = 1.3 - i * 0.22
        tiers.append(pine_tier(z, r, h * 0.3, 8 - (i // 2), 0.16 + 0.05 * (n - i), rnd.uniform(0, 1)))
    crown = nc.join(tiers, "crown")
    smooth(crown)
    lumpy(crown, 0.04, 3.0, seed)

    def fn(co, n):
        f = nc.noise3(co, 4.0)
        rr = math.hypot(co.x, co.y)
        k = nc.clamp01(n.z * 0.5 + 0.5)
        c = nc.lerp_color(H("1E4A32"), PINE, nc.smoothstep(0.25, 0.65, k))
        # 枝先と上の段は明るい
        c = nc.lerp_color(c, PINE_LIGHT, nc.smoothstep(0.5, 1.2, rr) * 0.55 + nc.smoothstep(0.8, 1.0, k) * 0.3)
        return nc.mul_color(c, 0.9 + f * 0.16)

    nc.paint(crown, fn)
    return nc.join([t, crown], "pine")


def cherry_tree(seed):
    rnd = random.Random(seed)
    h = 3.2
    lean = rnd.uniform(-0.25, 0.25)
    t = trunk("trunk", (0, 0, -0.1), (lean, 0, h * 0.55), 0.26, 0.14,
              branches=[((lean * 0.6, 0, h * 0.45), (0.9, 0.3, h * 0.78), 0.09),
                        ((lean * 0.6, 0, h * 0.5), (-0.85, -0.25, h * 0.8), 0.09),
                        ((lean, 0, h * 0.5), (lean * 1.4, 0.5, h * 0.9), 0.07)],
              color=CHERRY_TRUNK)
    blobs = []
    for i in range(16):
        a = rnd.uniform(0, math.pi * 2)
        r = rnd.uniform(0.2, 1.45) if i > 2 else rnd.uniform(0, 0.4)
        c = (lean + math.cos(a) * r, math.sin(a) * r * 0.9, h * 0.74 + rnd.uniform(-0.3, 0.55) - r * 0.18)
        s = rnd.uniform(0.42, 0.7)
        blobs.append(nc.ellipsoid("c", c, (s, s, s * 0.78), segments=16, rings=9))
    crown = nc.join(blobs, "crown")
    nc.remesh(crown, 0.09, smooth_iterations=1)
    lumpy(crown, 0.1, 2.6, seed)
    nc.decimate(crown, 560)
    smooth(crown)
    nc.paint(crown, crown_color(PINK_LIGHT, PINK, PINK_DEEP, sparkle=WHITE))
    return nc.join([t, crown], "cherry")


def bush(seed, flowers=False):
    rnd = random.Random(seed)
    blobs = []
    for i in range(4):
        a = i / 4 * math.pi * 2 + rnd.uniform(-0.4, 0.4)
        r = 0.0 if i == 0 else rnd.uniform(0.35, 0.55)
        s = rnd.uniform(0.45, 0.6) * (1.25 if i == 0 else 1.0)
        blobs.append(nc.ellipsoid("b", (math.cos(a) * r, math.sin(a) * r, s * 0.55), (s, s, s * 0.75), segments=18, rings=10))
    o = nc.join(blobs, "bush")
    nc.remesh(o, 0.06, smooth_iterations=2)
    lumpy(o, 0.07, 3.0, seed)
    nc.decimate(o, 200)
    smooth(o)
    base = crown_color(GREEN_LIGHT, GREEN, GREEN_DARK)
    pal = [PINK, WHITE, H("FFD45A")]

    def fn(co, n):
        c = base(co, n)
        if flowers:
            f = nc.noise3(co, 9.0)
            if f > 0.72 and n.z > 0.0:
                c = nc.lerp_color(c, pal[int(nc.noise3(co, 2.0) * 3) % 3], nc.smoothstep(0.72, 0.8, f))
        return c

    nc.paint(o, fn)
    return o


def blade(p, height, width, lean_dir, color_root, color_tip, bend=0.35):
    """細長い葉（3段の帯）。"""
    verts = []
    faces = []
    steps = 3
    lx, ly = lean_dir
    side = Vector((-ly, lx, 0)).normalized() * width
    for i in range(steps + 1):
        t = i / steps
        w = (1 - t) ** 0.8
        c = Vector(p) + Vector((lx * bend * height * t * t, ly * bend * height * t * t, height * t))
        verts.append(c - side * w)
        verts.append(c + side * w)
    for i in range(steps):
        a = i * 2
        faces.append((a, a + 1, a + 3, a + 2))
    o = nc.mesh_object("blade", verts, faces)
    sol = o.modifiers.new("Solid", "SOLIDIFY")
    sol.thickness = 0.015
    nc.apply_modifier(o, sol)
    smooth(o)
    z0 = p[2]

    def fn(co, n):
        return nc.lerp_color(color_root, color_tip, nc.clamp01((co.z - z0) / height))

    nc.paint(o, fn)
    return o


def reeds(seed):
    rnd = random.Random(seed)
    parts = []
    for i in range(7):
        a = rnd.uniform(0, math.pi * 2)
        r = rnd.uniform(0, 0.35)
        p = (math.cos(a) * r, math.sin(a) * r, 0)
        parts.append(blade(p, rnd.uniform(0.7, 1.3), 0.05, (math.cos(a), math.sin(a)), H("4C7E2F"),
                           nc.lerp_color(H("8DBB4A"), H("C9C86A"), rnd.random()), bend=0.3))
    return nc.join(parts, "reeds")


def cattails(seed):
    rnd = random.Random(seed)
    parts = []
    for i in range(7):
        a = rnd.uniform(0, math.pi * 2)
        r = rnd.uniform(0, 0.35)
        p = (math.cos(a) * r, math.sin(a) * r, 0)
        parts.append(blade(p, rnd.uniform(0.8, 1.2), 0.06, (math.cos(a), math.sin(a)), H("4A7A2C"), H("98C455"), bend=0.35))
    for i in range(4):
        a = rnd.uniform(0, math.pi * 2)
        r = rnd.uniform(0, 0.25)
        x, y = math.cos(a) * r, math.sin(a) * r
        h = rnd.uniform(1.25, 1.7)
        stem = nc.cylinder("stem", (x, y, 0), (x, y, h), 0.02, 0.015, segments=4, cap=False)
        smooth(stem)
        solid(stem, H("6E9A3A"))
        parts.append(stem)
        spike = nc.ellipsoid("spike", (x, y, h - 0.22), (0.06, 0.06, 0.2), segments=6, rings=5)
        smooth(spike)
        solid(spike, H("7A4A28"), top=H("9A6238"), top_k=0.4)
        parts.append(spike)
        tip = nc.cylinder("tip", (x, y, h - 0.02), (x, y, h + 0.12), 0.012, 0.004, segments=3, cap=False)
        solid(tip, H("8C6A3E"))
        parts.append(tip)
    return nc.join(parts, "cattails")


def lily_pad(seed):
    """単位の大きさ（半径 1）。原点は水面。"""
    rnd = random.Random(seed)
    seg, rings = 16, 2
    notch = rnd.uniform(0, math.pi * 2)
    verts = [Vector((0, 0, 0.03))]
    faces = []
    for ring in range(1, rings + 1):
        t = ring / rings
        for s in range(seg + 1):
            a = notch + 0.22 + s / seg * (math.pi * 2 - 0.44)
            wob = 1.0 + 0.05 * math.sin(a * 5 + seed)
            r = t * wob
            z = 0.03 + 0.05 * t ** 3  # ふちが少し反る
            verts.append(Vector((math.cos(a) * r, math.sin(a) * r, z)))
    for s in range(seg):
        faces.append((0, 1 + s, 2 + s))
    for ring in range(rings - 1):
        a0 = 1 + ring * (seg + 1)
        b0 = 1 + (ring + 1) * (seg + 1)
        for s in range(seg):
            faces.append((a0 + s, b0 + s, b0 + s + 1, a0 + s + 1))
    o = nc.mesh_object("pad", verts, faces)
    sol = o.modifiers.new("Solid", "SOLIDIFY")
    sol.thickness = 0.04
    nc.apply_modifier(o, sol)
    smooth(o)
    base = nc.lerp_color(H("4E9A3A"), H("6DB648"), rnd.random())

    def fn(co, n):
        r = math.hypot(co.x, co.y)
        a = math.atan2(co.y, co.x)
        vein = max(0.0, math.cos(a * 9)) ** 30 * nc.smoothstep(0.1, 0.3, r)
        c = nc.lerp_color(nc.mul_color(base, 1.12), nc.mul_color(base, 0.9), r)
        c = nc.lerp_color(c, H("A8D872"), vein * 0.6)
        if n.z < -0.3:
            c = nc.mul_color(base, 0.7)
        return c

    nc.paint(o, fn)
    return o


def lotus_flower():
    parts = []
    for ring, (count, length, tilt, z) in enumerate([(8, 0.34, 58, 0.04), (6, 0.3, 32, 0.08)]):
        for i in range(count):
            a = i / count * math.pi * 2 + ring * 0.4
            p = nc.ellipsoid("petal", (0, 0, 0), (0.1, 0.04, length * 0.5), segments=6, rings=4)
            p.data.transform(Matrix.Translation((0, 0, length * 0.45)))
            m = Matrix.Rotation(a, 4, "Z") @ Matrix.Rotation(math.radians(tilt), 4, "Y")
            p.data.transform(m)
            p.data.transform(Matrix.Translation((0, 0, z)))
            smooth(p)

            def fn(co, n, z=z, length=length):
                k = nc.clamp01((co.z - z) / (length * 0.95))
                return nc.lerp_color(H("FFF3F6"), H("F07AA3"), k ** 1.4)

            nc.paint(p, fn)
            parts.append(p)
    c = sphere("center", (0, 0, 0.12), (0.09, 0.09, 0.06), H("FFD24A"))
    parts.append(c)
    return nc.join(parts, "lotus")


# ============================================================
# 建物・工作物
# ============================================================

def torii():
    """柱の間 5.2 m・高さ 5.6 m。柱は X 方向に並ぶ（Unity では across）。"""
    w, h = 5.2, 5.6
    parts = []
    for s in (-1, 1):
        x = s * w / 2
        parts.append(post("pillar", (x, 0, 0), h + 0.1, 0.3, 0.26, RED, segments=16))
        parts.append(post("base", (x, 0, -0.2), 0.75, 0.42, 0.4, BLACK, segments=16))
        parts.append(beam("stone", (x, -0.55, -0.05), (x, 0.55, -0.05), 1.1, 0.3, STONE))
    parts.append(beam("nuki", (-w / 2 - 0.65, 0, h * 0.76), (w / 2 + 0.65, 0, h * 0.76), 0.26, 0.34, RED))
    parts.append(beam("shimaki", (-w / 2 - 1.2, 0, h + 0.1), (w / 2 + 1.2, 0, h + 0.1), 0.48, 0.4, RED))
    # 笠木（両端が反る黒い横木）
    steps = 12
    pts = []
    for i in range(steps + 1):
        t = i / steps
        x = (t - 0.5) * (w + 3.2)
        z = h + 0.55 + 0.42 * (abs(t - 0.5) * 2) ** 2.4
        pts.append(Vector((x, 0, z)))
    for i in range(steps):
        parts.append(beam("kasagi", pts[i] - Vector((0.02, 0, 0)), pts[i + 1] + Vector((0.02, 0, 0)), 0.62, 0.34, BLACK, bev=0.05))
    parts.append(beam("gaku", (0, -0.2, h * 0.82), (0, -0.2, h * 0.98), 0.62, 0.12, BLACK, up=(0, -1, 0)))
    plaque = beam("gaku2", (0, -0.27, h * 0.84), (0, -0.27, h * 0.96), 0.48, 0.04, GOLD, up=(0, -1, 0))
    parts.append(plaque)
    return nc.join(parts, "torii")


def lantern():
    parts = []
    parts.append(beam("base", (0, -0.42, 0.12), (0, 0.42, 0.12), 0.84, 0.26, STONE_DARK, bev=0.06))
    parts.append(beam("base2", (0, -0.32, 0.32), (0, 0.32, 0.32), 0.64, 0.16, STONE, bev=0.04))
    parts.append(post("pole", (0, 0, 0.38), 0.75, 0.15, 0.12, STONE, segments=8, bev=0.0))
    parts.append(beam("dai", (0, -0.36, 1.18), (0, 0.36, 1.18), 0.72, 0.14, STONE, bev=0.04))
    box = nc.box("light", (0, 0, 1.45), (0.5, 0.5, 0.42))
    bevel(box, 0.04)
    flat(box)

    def lfn(co, n):
        # 四方の窓が明るい
        side = abs(n.z) < 0.5
        if side and abs(co.z - 1.45) < 0.13 and (abs(co.x) < 0.14 or abs(co.y) < 0.14):
            return LIGHT_WARM
        return nc.mul_color(STONE, 0.95)

    nc.paint(box, lfn)
    parts.append(box)
    roof = nc.cylinder("roof", (0, 0, 1.66), (0, 0, 2.02), 0.66, 0.06, segments=4)
    roof.data.transform(Matrix.Rotation(math.radians(45), 4, "Z"))
    bevel(roof, 0.05)
    flat(roof)
    solid(roof, STONE_DARK, top=STONE_LIGHT, top_k=0.3)
    parts.append(roof)
    parts.append(sphere("hoju", (0, 0, 2.1), (0.11, 0.11, 0.14), STONE))
    return nc.join(parts, "lantern")


def banner(cloth=CLOTH_RED, emblem=WHITE):
    """のぼり（高さ 4.2 m）。竿は原点、布は +X 側。正面は -Y。"""
    h = 4.2
    parts = []
    parts.append(post("pole", (0, 0, 0), h, 0.07, 0.06, WOOD, segments=5, bev=0.0))
    parts.append(sphere("cap", (0, 0, h + 0.06), (0.11, 0.11, 0.13), GOLD, segments=6, rings=4))
    parts.append(beam("bar", (0, 0, h * 0.9), (0.95, 0, h * 0.9), 0.07, 0.07, WOOD_DARK, bev=0.0))
    # 布: 細かく分けて、紋を頂点カラーで描く
    x0, x1 = 0.06, 0.9
    z0, z1 = h * 0.26, h * 0.88
    nx, nz = 9, 18
    verts, faces = [], []
    for j in range(nz + 1):
        for i in range(nx + 1):
            x = x0 + (x1 - x0) * i / nx
            z = z0 + (z1 - z0) * j / nz
            y = 0.04 * math.sin(z * 2.2 + x * 1.5)  # 少しなびく
            verts.append(Vector((x, y, z)))
    for j in range(nz):
        for i in range(nx):
            a = j * (nx + 1) + i
            faces.append((a, a + 1, a + nx + 2, a + nx + 1))
    c = nc.mesh_object("cloth", verts, faces)
    sol = c.modifiers.new("Solid", "SOLIDIFY")
    sol.thickness = 0.03
    nc.apply_modifier(c, sol)
    smooth(c)
    cx, cz = (x0 + x1) / 2, z0 + (z1 - z0) * 0.48
    top_band = z1 - 0.28

    def cfn(co, n):
        if co.z > top_band:
            return WHITE
        if co.z < z0 + 0.12:
            return nc.mul_color(cloth, 0.8)
        e = leaf_emblem(co.x, co.z, cx, cz, 0.3)
        return nc.lerp_color(cloth, emblem, e)

    nc.paint(c, cfn)
    parts.append(c)
    return nc.join(parts, "banner")


def fence():
    """1区間 8.6 m（Blender の Y 方向 = 川に沿う向き）。原点は区間の始まり側でなく中央。"""
    length = 8.6
    parts = []
    n = 5
    for i in range(n):
        y = -length / 2 + length * i / (n - 1)
        parts.append(post("post", (0, y, -0.1), 1.25, 0.11, 0.1, WOOD_DARK, segments=7, bev=0.0))
        parts.append(sphere("cap", (0, y, 1.17), (0.12, 0.12, 0.07), WOOD, segments=8, rings=5))
        for z in (0.45, 0.88):
            rope = nc.cylinder("rope", (0, y, z - 0.07), (0, y, z + 0.07), 0.13, 0.13, segments=8)
            smooth(rope)
            solid(rope, ROPE)
            parts.append(rope)
    for z in (0.45, 0.88):
        r = nc.cylinder("rail", (0.0, -length / 2 - 0.15, z), (0.0, length / 2 + 0.15, z), 0.065, 0.065, segments=8)
        r.data.transform(Matrix.Translation((0.05, 0, 0)))
        smooth(r)
        solid(r, WOOD, vary=0.1, scale=1.0)
        parts.append(r)
    return nc.join(parts, "fence")


def arch_bridge():
    """太鼓橋。長さ 21 m（Y 方向）・中央の高さ 6.8 m・幅 3.2 m。原点は両たもとの中点（地面）。"""
    span, rise, width = 21.0, 6.8, 3.2
    parts = []
    steps = 18

    def arc(t):
        return Vector((0, (t - 0.5) * span, math.sin(t * math.pi) * rise))

    for i in range(steps):
        p0, p1 = arc(i / steps), arc((i + 1) / steps)
        parts.append(beam("deck", p0, p1 + (p1 - p0).normalized() * 0.05, width, 0.32, WOOD, bev=0.0))
        for s in (-1, 1):
            off = Vector((s * width / 2, 0, 0))
            parts.append(beam("rail", p0 + off + Vector((0, 0, 0.95)), p1 + off + Vector((0, 0, 0.95)), 0.16, 0.16, RED, bev=0.0))
            parts.append(beam("rail2", p0 + off + Vector((0, 0, 0.5)), p1 + off + Vector((0, 0, 0.5)), 0.1, 0.1, RED, bev=0.0))
            if i % 3 == 0:
                parts.append(post("baluster", tuple(p0 + off), 1.12, 0.1, 0.1, RED, segments=6, bev=0.0))
                parts.append(sphere("giboshi", tuple(p0 + off + Vector((0, 0, 1.2))), (0.14, 0.14, 0.17), GOLD, segments=8, rings=5, top=H("FFE58A"), top_k=0.5))
    for s in (-1, 1):
        off = Vector((s * width / 2, 0, 0))
        p = arc(1.0) + off
        parts.append(post("baluster", tuple(p), 1.12, 0.1, 0.1, RED, segments=6, bev=0.0))
        parts.append(sphere("giboshi", tuple(p + Vector((0, 0, 1.2))), (0.14, 0.14, 0.17), GOLD, segments=8, rings=5, top=H("FFE58A"), top_k=0.5))
    # 橋の下の梁と脚
    for t in (0.2, 0.8):
        top = arc(t)
        for s in (-1, 1):
            x = s * (width / 2 - 0.25)
            parts.append(post("leg", (x, top.y, -2.0), top.z + 1.9, 0.22, 0.2, WOOD_DARK, segments=8, bev=0.0))
        parts.append(beam("cross", (-width / 2, top.y, top.z - 0.35), (width / 2, top.y, top.z - 0.35), 0.24, 0.24, WOOD_DARK, bev=0.0))
    # たもとの石垣
    for e in (-1, 1):
        stones = []
        rnd = random.Random(7 + e)
        for i in range(10):
            x = rnd.uniform(-width / 2 - 0.6, width / 2 + 0.6)
            y = e * (span / 2 + rnd.uniform(-0.6, 0.6))
            z = rnd.uniform(-0.4, 0.4)
            s = rnd.uniform(0.45, 0.7)
            stones.append(nc.ellipsoid("st", (x, y, z), (s, s * 0.9, s * 0.75), segments=14, rings=8))
        st = nc.join(stones, "abut")
        nc.remesh(st, 0.1, smooth_iterations=1)
        lumpy(st, 0.08, 2.0, e)
        nc.decimate(st, 320)
        smooth(st)
        nc.paint(st, rock_paint(moss=True))
        parts.append(st)
    return nc.join(parts, "bridge")


def rock_paint(moss=True):
    def color(co, n):
        g = nc.noise3(co, 2.2)
        f = nc.noise3(co, 7.0)
        base = nc.lerp_color(STONE, STONE_LIGHT, nc.clamp01(n.z) * 0.4 + (g - 0.5) * 0.3)
        base = nc.mul_color(base, 0.9 + f * 0.16)
        if moss:
            m = nc.smoothstep(0.45, 0.8, n.z + (g - 0.5) * 0.6)
            base = nc.lerp_color(base, nc.lerp_color(MOSS, MOSS_LIGHT, f), m)
        return base
    return color


def gate(kind):
    """ゴール / スタートの門。幅 15 m（柱の中心の間。X 方向）・高さ 5.2 m。原点は真ん中の地面。"""
    w, h = 15.0, 5.2
    parts = []
    for s in (-1, 1):
        x = s * w / 2
        parts.append(post("post", (x, 0, -0.3), h + 0.5, 0.32, 0.28, WOOD, segments=10, bev=0.0))
        parts.append(sphere("cap", (x, 0, h + 0.3), (0.4, 0.4, 0.3), GOLD, segments=12, rings=7, top=H("FFE58A"), top_k=0.5))
        for z in (1.2, h - 1.4):
            band = nc.cylinder("band", (x, 0, z), (x, 0, z + 0.18), 0.35, 0.35, segments=10)
            smooth(band)
            solid(band, WOOD_DARK)
            parts.append(band)
        # 根元の石と花
        rnd = random.Random(int(s * 5) + 11)
        stones = [nc.ellipsoid("st", (x + rnd.uniform(-0.8, 0.8), rnd.uniform(-0.8, 0.8), rnd.uniform(-0.3, 0.1)),
                               (rnd.uniform(0.45, 0.7),) * 2 + (0.4,), segments=14, rings=8) for _ in range(6)]
        st = nc.join(stones, "st")
        nc.remesh(st, 0.1, smooth_iterations=1)
        nc.decimate(st, 240)
        smooth(st)
        nc.paint(st, rock_paint(moss=True))
        parts.append(st)
        for k in range(6):
            fx, fy = x + rnd.uniform(-0.9, 0.9), rnd.uniform(-0.9, 0.9)
            parts.append(sphere("flower", (fx, fy, 0.45), (0.13, 0.13, 0.1), [PINK, WHITE, H("FFD45A")][k % 3], segments=7, rings=4))
    # 横断幕（布）。ゴールは赤白の市松、スタートは青
    x0, x1 = -w / 2 + 0.35, w / 2 - 0.35
    z0, z1 = h - 1.75, h - 0.2
    # ゴールの市松は面ごとにくっきり塗る（細かく分けなくてよい）。スタートは紋のために少し細かく
    nx, nz = (32, 6) if kind == "goal" else (60, 10)
    verts, faces = [], []
    for j in range(nz + 1):
        for i in range(nx + 1):
            t = i / nx
            x = x0 + (x1 - x0) * t
            z = z0 + (z1 - z0) * j / nz - 0.25 * math.sin(t * math.pi)  # 少したるむ
            verts.append(Vector((x, -0.36, z)))
    for j in range(nz):
        for i in range(nx):
            a = j * (nx + 1) + i
            faces.append((a, a + nx + 1, a + nx + 2, a + 1))
    c = nc.mesh_object("cloth", verts, faces)
    sol = c.modifiers.new("Solid", "SOLIDIFY")
    sol.thickness = 0.06
    nc.apply_modifier(c, sol)
    smooth(c)
    cell = (x1 - x0) / 16

    def cfn(co, n):
        t = (co.x - x0) / (x1 - x0)
        zz = co.z + 0.25 * math.sin(t * math.pi)
        v = (zz - z0) / (z1 - z0)
        if v > (0.84 if kind == "goal" else 0.88) or v < (0.16 if kind == "goal" else 0.1):
            return GOLD if kind == "goal" else WHITE
        if kind == "goal":
            # 真ん中は白い帯（Unity 側で GOAL の文字を貼れる余白）
            if abs(t - 0.5) < 0.16:
                return WHITE
            i = int((co.x - x0) / cell)
            j = int((zz - z0) / ((z1 - z0) / 3.0))
            return CLOTH_RED if (i + j) % 2 == 0 else WHITE
        e = max(leaf_emblem(co.x, zz, x0 + (x1 - x0) * k / 4, (z0 + z1) / 2, 0.42) for k in (1, 2, 3))
        return nc.lerp_color(H("3E8ED0"), WHITE, e)

    if kind == "goal":
        mesh = c.data
        attr = mesh.color_attributes.new("Col", "BYTE_COLOR", "CORNER")
        for poly in mesh.polygons:
            col = cfn(poly.center, poly.normal)
            for li in poly.loop_indices:
                attr.data[li].color_srgb = (col[0], col[1], col[2], 1.0)
        mesh.color_attributes.active_color = attr
        for poly in mesh.polygons:
            poly.use_smooth = False
    else:
        nc.paint(c, cfn)
    parts.append(c)
    # 上の横木と、花の飾り
    parts.append(beam("top", (-w / 2 - 0.3, -0.05, h - 0.05), (w / 2 + 0.3, -0.05, h - 0.05), 0.3, 0.3, WOOD))
    rnd = random.Random(3)
    for k in range(36):
        t = k / 35
        x = -w / 2 + w * t
        parts.append(sphere("garland", (x, -0.36, h + 0.02 - 0.06 * math.sin(t * math.pi) + 0.05 * math.sin(k * 1.7)), (0.16, 0.11, 0.12),
                            [PINK, GREEN_LIGHT, PINK_LIGHT, GREEN, WHITE][k % 5], segments=6, rings=4))
    if kind == "goal":
        crown = []
        for i in range(5):
            a = (i - 2) * 0.42
            crown.append(nc.cylinder("spike", (math.sin(a) * 0.55, -0.38, h + 0.25), (math.sin(a) * 0.75, -0.38, h + 1.15 - abs(i - 2) * 0.18), 0.17, 0.05, segments=8))
        crown.append(nc.cylinder("ring", (-0.85, -0.38, h + 0.15), (0.85, -0.38, h + 0.15), 0.32, 0.32, segments=16))
        cr = nc.join(crown, "crown")
        nc.remesh(cr, 0.05, smooth_iterations=1)
        nc.decimate(cr, 500)
        smooth(cr)
        solid(cr, GOLD, top=H("FFE58A"), top_k=0.6)
        parts.append(cr)
        for i in (-2, 0, 2):
            parts.append(sphere("jewel", (i * 0.3, -0.7, h + 0.2), (0.11, 0.06, 0.11), CLOTH_RED))
    return nc.join(parts, "gate")


def grid_board(name, w, h, center, nx, nz, thick):
    """正面（-Y）を細かく分けた板（頂点カラーで紋を描くため）。"""
    cx, cy, cz = center
    verts, faces = [], []
    for j in range(nz + 1):
        for i in range(nx + 1):
            verts.append(Vector((cx - w / 2 + w * i / nx, cy - thick / 2, cz - h / 2 + h * j / nz)))
    for j in range(nz):
        for i in range(nx):
            a = j * (nx + 1) + i
            faces.append((a, a + 1, a + nx + 2, a + nx + 1))
    o = nc.mesh_object(name, verts, faces)
    sol = o.modifiers.new("Solid", "SOLIDIFY")
    sol.thickness = thick
    sol.offset = -1.0
    nc.apply_modifier(o, sol)
    bevel(o, 0.03)
    flat(o)
    return o


def signboard():
    """看板（幅 2.4 m・高さ 2.6 m）。正面 -Y。"""
    parts = []
    for s in (-1, 1):
        parts.append(post("post", (s * 1.2, 0, -0.2), 2.8, 0.12, 0.11, WOOD_DARK, segments=10))
        parts.append(sphere("cap", (s * 1.2, 0, 2.62), (0.14, 0.14, 0.12), GOLD))
    board = grid_board("board", 2.2, 1.4, (0, -0.12, 1.65), 22, 14, 0.12)

    def bfn(co, n):
        if n.y < -0.5:
            e = leaf_emblem(co.x, co.z, 0, 1.62, 0.45)
            g = nc.noise3((co.x * 0.5, 0, co.z * 6), 1.0)
            wood = nc.mul_color(WOOD, 0.9 + g * 0.2)
            return nc.lerp_color(wood, H("F7E3BE"), e)
        return WOOD_DARK

    nc.paint(board, bfn)
    parts.append(board)
    # 枠
    for z in (0.92, 2.38):
        parts.append(beam("frame", (-1.25, -0.2, z), (1.25, -0.2, z), 0.14, 0.14, WOOD_DARK))
    parts.append(beam("x1", (-1.1, -0.21, 0.98), (1.1, -0.21, 2.32), 0.08, 0.06, WOOD_DARK, up=(0, -1, 0)))
    return nc.join(parts, "sign")


def pier():
    """
    桟橋（長さ 6 m を -Y = 川の方へ。幅 2.4 m）。原点は岸側の端の地面。
    デッキの板が見えるよう、手すりは付けない。杭は板の高さで止め、先の両脇にだけ低い係留杭と小さなのぼり。
    """
    parts = []
    length, width = 6.0, 2.4
    deck = 0.42
    for i in range(16):
        y = -0.2 - i * (length / 16)
        rnd = random.Random(i)
        parts.append(beam("plank", (-width / 2, y, deck + rnd.uniform(-0.015, 0.015)), (width / 2, y, deck), 0.34, 0.08,
                          nc.mul_color(WOOD_LIGHT, rnd.uniform(0.88, 1.06)), up=(0, 0, 1)))
    for y in (-0.4, -length / 2, -length + 0.25):
        for s in (-1, 1):
            parts.append(post("pile", (s * (width / 2 - 0.12), y, -1.6), 1.6 + deck - 0.05, 0.13, 0.12, WOOD_DARK, segments=8))
    # 板の下の桁（横から見ても板の厚みとして見える）
    for s in (-1, 1):
        parts.append(beam("side", (s * (width / 2 - 0.05), -0.2, deck - 0.12), (s * (width / 2 - 0.05), -length, deck - 0.12), 0.1, 0.14, WOOD_DARK))
    # 先の係留杭（低い）
    for s in (-1, 1):
        parts.append(post("bollard", (s * (width / 2 - 0.15), -length + 0.3, deck), 0.35, 0.1, 0.09, WOOD_DARK, segments=8))
        parts.append(sphere("cap", (s * (width / 2 - 0.15), -length + 0.3, deck + 0.37), (0.11, 0.11, 0.06), WOOD))
    parts.append(banner_small((width / 2 - 0.15, -length + 0.3, deck + 0.4)))
    return nc.join(parts, "pier")


def banner_small(at):
    x, y, z = at
    parts = [post("p", (x, y, z), 1.3, 0.05, 0.04, WOOD)]
    box = nc.box("lamp", (x + 0.25, y, z + 1.0), (0.26, 0.26, 0.38))
    bevel(box, 0.04)
    flat(box)

    def fn(co, n):
        if abs(n.z) < 0.5 and abs(co.z - (z + 1.0)) < 0.12:
            return LIGHT_WARM
        return CLOTH_RED

    nc.paint(box, fn)
    parts.append(box)
    parts.append(beam("arm", (x, y, z + 1.25), (x + 0.3, y, z + 1.25), 0.04, 0.04, WOOD_DARK, bev=0.01))
    return nc.join(parts, "lamp")


def water_wheel():
    """水車（半径 2.3 m）。原点 = 軸の中心、軸は X 方向。"""
    r = 2.3
    width = r * 0.45
    parts = []
    spokes = 12
    for side in (-0.5, 0.5):
        x = side * width
        ring = nc.cylinder("ring", (x - 0.07, 0, 0), (x + 0.07, 0, 0), r, r, segments=36, cap=True)
        inner = nc.cylinder("inner", (x - 0.2, 0, 0), (x + 0.2, 0, 0), r - 0.22, r - 0.22, segments=36)
        bool_mod = ring.modifiers.new("cut", "BOOLEAN")
        bool_mod.object = inner
        bool_mod.operation = "DIFFERENCE"
        nc.apply_modifier(ring, bool_mod)
        bpy.data.objects.remove(inner)
        bevel(ring, 0.03)
        flat(ring)
        solid(ring, WOOD_DARK)
        parts.append(ring)
        for i in range(spokes):
            a = i / spokes * math.pi * 2
            d = Vector((0, math.cos(a), math.sin(a)))
            parts.append(beam("spoke", Vector((x, 0, 0)) + d * 0.2, Vector((x, 0, 0)) + d * (r - 0.1), 0.1, 0.12, WOOD, bev=0.02, up=(1, 0, 0)))
    for i in range(spokes):
        a = (i + 0.5) / spokes * math.pi * 2
        d = Vector((0, math.cos(a), math.sin(a)))
        t = Vector((0, -math.sin(a), math.cos(a)))
        c = d * (r - 0.05)
        paddle = beam("paddle", c - Vector((width * 0.55, 0, 0)), c + Vector((width * 0.55, 0, 0)), 0.08, 0.55, WOOD_LIGHT, bev=0.02, up=tuple(d))
        parts.append(paddle)
    axle = nc.cylinder("axle", (-width, 0, 0), (width, 0, 0), 0.24, 0.24, segments=12)
    solid(smooth(axle), WOOD_DARK)
    parts.append(axle)
    hub = nc.cylinder("hub", (-width * 0.6, 0, 0), (width * 0.6, 0, 0), 0.38, 0.38, segments=12)
    solid(smooth(hub), WOOD)
    parts.append(hub)
    # 軸受けの柱（岸側 = +X）
    parts.append(beam("support", (width * 0.8, 0, -r - 0.4), (width * 0.8, 0, 0.3), 0.3, 0.3, WOOD_DARK))
    parts.append(beam("support2", (width * 0.8, -0.8, -r - 0.4), (width * 0.8, 0, 0.0), 0.2, 0.2, WOOD_DARK))
    return nc.join(parts, "wheel")


def house(variant=0):
    """里の民家（幅 5 m・奥行 4 m）。原点は建物の中心の地面。正面 -Y（Unity の facing）。"""
    rnd = random.Random(variant)
    w, d = 5.0, 4.0
    hw = 2.5 if variant != 1 else 2.2
    parts = []
    # 石の土台
    stones = []
    for i in range(16):
        a = i / 16 * math.pi * 2
        x = math.cos(a) * (w / 2 + 0.1)
        y = math.sin(a) * (d / 2 + 0.1)
        x = max(-w / 2 - 0.2, min(w / 2 + 0.2, x * 1.3))
        y = max(-d / 2 - 0.2, min(d / 2 + 0.2, y * 1.3))
        s = rnd.uniform(0.38, 0.5)
        stones.append(nc.ellipsoid("st", (x, y, 0.15), (s, s, 0.32), segments=12, rings=8))
    stones.append(nc.box("core", (0, 0, 0.15), (w + 0.2, d + 0.2, 0.5)))
    st = nc.join(stones, "base")
    nc.remesh(st, 0.08, smooth_iterations=1)
    nc.decimate(st, 700)
    smooth(st)
    nc.paint(st, rock_paint(moss=True))
    parts.append(st)
    # 壁（白壁）と木の柱・腰板
    wall = nc.box("wall", (0, 0, 0.45 + hw / 2), (w, d, hw))
    bevel(wall, 0.03)
    flat(wall)

    def wfn(co, n):
        z = co.z - 0.45
        if z < hw * 0.32:
            g = nc.noise3((co.x * 4, co.y * 4, 0), 1.0)
            return nc.mul_color(WOOD, 0.85 + g * 0.2)
        # 障子の窓（正面と横）
        if n.y < -0.5 and abs(co.x) < w * 0.3 and hw * 0.45 < z < hw * 0.8:
            return LIGHT_WARM if (int((co.x + 10) / 0.35) % 3 != 0) else WOOD_DARK
        if abs(n.x) > 0.5 and abs(co.y) < d * 0.22 and hw * 0.45 < z < hw * 0.78:
            return LIGHT_WARM
        return nc.mul_color(WALL, 0.97 + nc.noise3(co, 3.0) * 0.05)

    nc.paint(wall, wfn)
    parts.append(wall)
    for sx in (-1, 0, 1):
        for sy in (-1, 1):
            parts.append(beam("pillar", (sx * w / 2, sy * d / 2, 0.4), (sx * w / 2, sy * d / 2, 0.45 + hw), 0.2, 0.2, WOOD_DARK, up=(0, 1, 0)))
    for sy in (-1, 1):
        parts.append(beam("beam", (-w / 2 - 0.1, sy * d / 2, 0.45 + hw - 0.1), (w / 2 + 0.1, sy * d / 2, 0.45 + hw - 0.1), 0.22, 0.22, WOOD_DARK))
    parts.append(beam("mid", (-w / 2 - 0.05, -d / 2 - 0.02, 0.45 + hw * 0.32), (w / 2 + 0.05, -d / 2 - 0.02, 0.45 + hw * 0.32), 0.12, 0.14, WOOD_DARK))
    # 入口
    door = nc.box("door", (w * 0.32, -d / 2 - 0.04, 0.45 + hw * 0.4), (0.9, 0.08, hw * 0.78))
    flat(door)
    solid(door, WOOD_DARK)
    parts.append(door)
    # 屋根（瓦。少し反った切妻。一枚の板に瓦の段を頂点カラーで描く）
    top = 0.45 + hw
    ridge = 1.7
    eave = 0.75
    roof_color = [ROOF, H("8E3B2B"), ROOF][variant % 3]
    for s in (-1, 1):
        parts.append(roof_side(s, w, d, top, ridge, eave, roof_color))
    for sx in (-1, 1):
        x = sx * w / 2
        verts = [Vector((x, -d / 2, top - 0.1)), Vector((x, d / 2, top - 0.1)), Vector((x, 0, top + ridge - 0.25))]
        g = nc.mesh_object("gable", verts, [(0, 1, 2)] if sx > 0 else [(0, 2, 1)])
        sol = g.modifiers.new("Solid", "SOLIDIFY")
        sol.thickness = 0.1
        nc.apply_modifier(g, sol)
        flat(g)
        solid(g, WALL)
        parts.append(g)
    parts.append(beam("ridge", (-w / 2 - eave - 0.15, 0, top + ridge - 0.02), (w / 2 + eave + 0.15, 0, top + ridge - 0.02), 0.42, 0.34, nc.mul_color(roof_color, 0.7), bev=0.08))
    for sx in (-1, 1):
        parts.append(sphere("oni", (sx * (w / 2 + eave + 0.15), 0, top + ridge + 0.1), (0.2, 0.26, 0.22), nc.mul_color(roof_color, 0.7)))
    # 軒先の提灯
    for sx in (-1, 1):
        lamp = sphere("chochin", (sx * w * 0.42, -d / 2 - 0.55, top - 0.55), (0.2, 0.2, 0.28), CLOTH_RED)
        parts.append(lamp)
    # のれん・のぼり（2つ目の家だけ横に）
    if variant != 1:
        b = banner()
        b.data.transform(Matrix.Translation((-w / 2 - 0.9, -d / 2 + 0.3, 0)))
        parts.append(b)
    if variant == 2:
        # 2階
        up = nc.box("up", (0, 0.3, top + 1.0), (w * 0.6, d * 0.5, 1.2))
        bevel(up, 0.03)
        flat(up)
        solid(up, WALL)
        parts.append(up)
    return nc.join(parts, "house")


def roof_side(side, w, d, top, ridge, eave, color):
    """切妻屋根の片側（棟から軒へ、下ほどゆるく反る）。side = -1 なら正面（-Y）側。"""
    nx, ny = 10, 8
    half = w / 2 + eave
    reach = d / 2 + eave
    verts, faces = [], []
    for j in range(ny + 1):
        t = j / ny
        y = side * reach * t
        z = top + ridge - 0.12 - ridge * (t ** 1.25) - 0.15 * t
        for i in range(nx + 1):
            x = -half + 2 * half * i / nx
            # 軒の両端が少し上がる
            lift = 0.12 * (abs(i / nx - 0.5) * 2) ** 3 * t
            verts.append(Vector((x, y, z + lift)))
    for j in range(ny):
        for i in range(nx):
            a = j * (nx + 1) + i
            faces.append((a, a + 1, a + nx + 2, a + nx + 1) if side < 0 else (a, a + nx + 1, a + nx + 2, a + 1))
    o = nc.mesh_object("roof", verts, faces)
    sol = o.modifiers.new("Solid", "SOLIDIFY")
    sol.thickness = 0.22
    sol.offset = -1.0
    nc.apply_modifier(o, sol)
    smooth(o)

    def fn(co, n):
        if n.z < 0.2:
            return nc.mul_color(color, 0.55)
        # 瓦の筋（棟から軒へ）
        stripe = 0.5 + 0.5 * math.cos(co.x * math.pi * 2 / 0.42)
        c = nc.mul_color(color, 0.86 + 0.18 * stripe)
        return nc.lerp_color(c, nc.mul_color(color, 1.25), nc.clamp01(n.z - 0.6) * 0.5)

    nc.paint(o, fn)
    return o


BANK_TOP_LOW = 0.95
BANK_TOP_TALL = 1.75


def bank_wall(seed, tall=False):
    """
    岸の石垣（川に沿って Y 方向に 4 m）。原点は区間の中央・水面の高さ。川側は -X。
    丸い石を1つずつ積み（継ぎ目が見えるよう、つなげない）、後ろは草の土手（上の高さ BANK_TOP_*）。
    土手の上（x = 1.3 前後）に柵・のぼり・灯籠を置ける。土手は x = 3.4 で地面の高さ（約 0.2）まで下がる。
    """
    rnd = random.Random(seed)
    stones = []
    length = 4.0
    top = BANK_TOP_TALL if tall else BANK_TOP_LOW
    # (高さ, 大きさ, 奥へのずれ)
    if tall:
        rows = [(-0.25, 0.76, 0.0), (0.42, 0.64, 0.16), (1.02, 0.56, 0.32), (1.52, 0.46, 0.5)]
    else:
        rows = [(-0.25, 0.74, 0.05), (0.42, 0.6, 0.22), (0.78, 0.5, 0.5)]
    for row, (z, size, inset) in enumerate(rows):
        n = int(length / (size * 1.4)) + 2
        for i in range(n):
            y = -length / 2 + (i + rnd.uniform(-0.18, 0.18) + (0.5 if row % 2 else 0.0)) * length / (n - 1)
            if abs(y) > length / 2 + size * 0.15:
                continue
            if row == len(rows) - 1 and rnd.random() < 0.15:
                continue  # 上の段はところどころ欠ける
            s_ = size * rnd.uniform(0.82, 1.12)
            st = nc.ellipsoid("st", (inset + rnd.uniform(-0.08, 0.08), y, z + rnd.uniform(-0.08, 0.1)),
                              (s_ * 0.8, s_ * rnd.uniform(0.85, 1.05), s_ * 0.66), segments=7, rings=4)
            lumpy(st, 0.06, 2.6, seed + i * 1.3 + row * 7.1)
            smooth(st)
            shade = rnd.uniform(0.86, 1.1)
            warm = rnd.uniform(-0.025, 0.025)

            def color(co, n, shade=shade, warm=warm):
                g = nc.noise3(co, 2.5)
                f = nc.noise3(co, 8.0)
                base = nc.lerp_color(STONE, STONE_LIGHT, nc.clamp01(n.z) * 0.45 + (g - 0.5) * 0.3)
                base = (base[0] * shade + warm, base[1] * shade, base[2] * shade - warm)
                base = nc.mul_color(base, 0.9 + f * 0.14)
                base = nc.mul_color(base, 0.7 + 0.3 * nc.smoothstep(-0.55, 0.05, co.z))
                m = nc.smoothstep(0.6, 0.9, n.z) * nc.smoothstep(0.48, 0.7, g + f * 0.3)
                return nc.lerp_color(base, nc.lerp_color(MOSS, MOSS_LIGHT, f), m)

            nc.paint(st, color)
            stones.append(st)
    # 草の土手（石の後ろから、外へなだらかに下がる）
    xs = [0.35, 0.8, 1.3, 1.8, 2.3, 2.8, 3.4]
    ny = 8
    verts, faces = [], []
    for j in range(ny + 1):
        y = -length / 2 - 0.1 + (length + 0.2) * j / ny
        for x in xs:
            k = nc.smoothstep(1.9, 3.4, x)
            z = top - 0.12 + (0.2 - (top - 0.12)) * k + (nc.noise3((x, y, 0), 1.3) - 0.5) * 0.12
            verts.append(Vector((x, y, z)))
    nx = len(xs)
    for j in range(ny):
        for i in range(nx - 1):
            a = j * nx + i
            faces.append((a, a + nx, a + nx + 1, a + 1))
    bank = nc.mesh_object("bank", verts, faces)
    smooth(bank)

    def bank_color(co, n):
        g = nc.noise3(co, 1.6)
        c = nc.lerp_color(H("5C9A3A"), H("7FB34A"), g)
        # 石のきわは土
        c = nc.lerp_color(H("8A7350"), c, nc.smoothstep(0.45, 0.8, co.x))
        return c

    nc.paint(bank, bank_color)
    stones.append(bank)
    return nc.join(stones, "wall")


BANK_TOP_HIGH = 2.6


def bank_wall_high(seed):
    """
    高い石垣（川に沿って Y 方向に 4 m・高さ BANK_TOP_HIGH）。原点は区間の中央・水面の高さ。川側は -X。
    参考画像のレース画面の「川を囲む石垣」。上の土手は外（x = 3.4）まで平ら（Unity の地形の段と同じ高さ）。
    上の縁には苔と、桃色の花の咲いた草が垂れる。
    """
    rnd = random.Random(seed)
    parts = []
    length = 4.0
    top = BANK_TOP_HIGH
    # (高さ, 大きさ, 奥へのずれ)。下ほど大きな石、上へ行くほど少し奥へ（反り）
    rows = [(-0.3, 0.86, 0.0), (0.42, 0.78, 0.1), (1.08, 0.7, 0.22), (1.7, 0.62, 0.36), (2.24, 0.52, 0.52)]
    for row, (z, size, inset) in enumerate(rows):
        n = int(length / (size * 1.45)) + 2
        for i in range(n):
            y = -length / 2 + (i + rnd.uniform(-0.15, 0.15) + (0.5 if row % 2 else 0.0)) * length / (n - 1)
            if abs(y) > length / 2 + size * 0.15:
                continue
            s_ = size * rnd.uniform(0.85, 1.1)
            st = nc.ellipsoid("st", (inset + rnd.uniform(-0.06, 0.06), y, z + rnd.uniform(-0.06, 0.08)),
                              (s_ * 0.7, s_ * rnd.uniform(0.86, 1.02), s_ * 0.6), segments=5, rings=3)
            lumpy(st, 0.07, 2.4, seed + i * 1.7 + row * 5.3)
            smooth(st)
            shade = rnd.uniform(0.84, 1.1)
            warm = rnd.uniform(-0.03, 0.03)

            def color(co, n, shade=shade, warm=warm):
                g = nc.noise3(co, 2.5)
                f = nc.noise3(co, 8.0)
                base = nc.lerp_color(STONE_LIGHT, H("E2E0DA"), nc.clamp01(n.z) * 0.5 + (g - 0.5) * 0.4)
                base = (base[0] * shade + warm, base[1] * shade, base[2] * shade - warm)
                base = nc.mul_color(base, 0.9 + f * 0.14)
                # 水ぎわは濡れて暗い
                base = nc.mul_color(base, 0.68 + 0.32 * nc.smoothstep(-0.5, 0.5, co.z))
                m = nc.smoothstep(0.55, 0.85, n.z) * nc.smoothstep(0.42, 0.68, g + f * 0.3)
                return nc.lerp_color(base, nc.lerp_color(MOSS, MOSS_LIGHT, f), m)

            nc.paint(st, color)
            parts.append(st)
    # 上の土手（平ら。石の後ろから x = 3.4 まで）
    xs = [0.3, 0.9, 1.6, 2.4, 3.4]
    ny = 6
    verts, faces = [], []
    for j in range(ny + 1):
        y = -length / 2 - 0.1 + (length + 0.2) * j / ny
        for x in xs:
            z = top - 0.1 + (nc.noise3((x, y, 0), 1.3) - 0.5) * 0.08
            verts.append(Vector((x, y, z)))
    nx = len(xs)
    for j in range(ny):
        for i in range(nx - 1):
            a = j * nx + i
            faces.append((a, a + nx, a + nx + 1, a + 1))
    bank = nc.mesh_object("bank", verts, faces)
    smooth(bank)

    def bank_color(co, n):
        g = nc.noise3(co, 1.6)
        return nc.lerp_color(H("5C9A3A"), H("7FB34A"), g)

    nc.paint(bank, bank_color)
    parts.append(bank)
    # 縁から垂れる草と花（石垣の上を緑で縁取る）
    for i in range(4):
        y = -length / 2 + (i + rnd.uniform(0.1, 0.9)) * length / 4
        s_ = rnd.uniform(0.35, 0.5)
        blob = nc.ellipsoid("ivy", (0.35 + rnd.uniform(-0.05, 0.1), y, top - 0.05), (s_ * 0.8, s_ * 1.3, s_ * 0.6), segments=6, rings=4)
        lumpy(blob, 0.08, 3.0, seed + i * 3.3)
        smooth(blob)
        pinkish = rnd.random() < 0.35

        def ivy(co, n, pinkish=pinkish):
            f = nc.noise3(co, 9.0)
            c = nc.lerp_color(GREEN_DARK, GREEN_LIGHT, nc.clamp01(n.z * 0.6 + 0.4) * 0.8 + (f - 0.5) * 0.3)
            if pinkish and f > 0.7:
                c = nc.lerp_color(PINK, PINK_LIGHT, f)
            return c

        nc.paint(blob, ivy)
        parts.append(blob)
    return nc.join(parts, "wall")


def bank_wall_high_lite(seed):
    """
    遠くに見せる軽い石垣（約 150 tris）。bank_wall_high と同じ寸法・同じ原点。石は1枚の面のでこぼこと色（目地を暗く）で描く。
    Unity では 40 m ごとの LODGroup で、カメラから遠いときだけ bank_wall_high と入れ替える。
    """
    rnd = random.Random(seed)
    length = 4.0
    top = BANK_TOP_HIGH
    rows = [(-0.3, 0.86, 0.0), (0.42, 0.78, 0.1), (1.08, 0.7, 0.22), (1.7, 0.62, 0.36), (2.24, 0.52, 0.52)]
    stones = []
    for row, (z, size, inset) in enumerate(rows):
        n = int(length / (size * 1.45)) + 2
        for i in range(n):
            y = -length / 2 + (i + rnd.uniform(-0.15, 0.15) + (0.5 if row % 2 else 0.0)) * length / (n - 1)
            stones.append((y, z, size * 0.5, rnd.uniform(0.86, 1.08)))
    ny, nz = 12, 7
    verts, faces = [], []
    for j in range(nz + 1):
        zz = -0.6 + (top + 0.6) * j / nz
        inset = nc.lerp(0.0, 0.52, nc.clamp01((zz + 0.3) / 2.6))
        for i in range(ny + 1):
            y = -length / 2 - 0.05 + (length + 0.1) * i / ny
            verts.append(Vector((inset - 0.5 - (nc.noise3((y, zz, seed), 2.2) - 0.5) * 0.25, y, zz)))
    for j in range(nz):
        for i in range(ny):
            a = j * (ny + 1) + i
            faces.append((a, a + 1, a + ny + 2, a + ny + 1))
    # 上の土手（平ら）
    base = len(verts)
    for j in range(2):
        y = -length / 2 - 0.1 + (length + 0.2) * j
        for x in (0.0, 3.4):
            verts.append(Vector((x, y, top - 0.1)))
    faces.append((base, base + 2, base + 3, base + 1))
    o = nc.mesh_object("wall_lite", verts, faces)
    smooth(o)

    def color(co, n):
        if co.z > top - 0.15 and co.x > -0.05:
            return nc.lerp_color(H("5C9A3A"), H("7FB34A"), nc.noise3(co, 1.6))
        best, shade = 9.0, 1.0
        for y, z, r, s in stones:
            dd = math.hypot((co.y - y) / r, (co.z - z) / (r * 0.85))
            if dd < best:
                best, shade = dd, s
        c = nc.lerp_color(STONE_LIGHT, H("E2E0DA"), nc.noise3(co, 2.5) * 0.5)
        c = nc.mul_color(c, shade * (0.68 + 0.32 * nc.smoothstep(-0.5, 0.5, co.z)))
        # 目地（石と石のあいだ）は暗く
        c = nc.mul_color(c, 1.0 - 0.35 * nc.smoothstep(0.75, 1.05, best))
        m = nc.smoothstep(0.62, 0.8, nc.noise3(co, 3.0)) * 0.6
        return nc.lerp_color(c, MOSS, m)

    nc.paint(o, color)
    return o


def mountain_range(seed):
    """
    遠景の連山（単位: 幅 2（X: -1〜1）・高さ 1・奥行 0.7）。原点は底の中心。参考画像の、地平に連なる青い雪山。
    とがった峰をいくつも重ね、上は雪、岩の筋は青、すそは青みがかった林。
    """
    rnd = random.Random(seed)
    peaks = []
    x = -0.95
    while x < 0.95:
        h = rnd.uniform(0.45, 1.0)
        peaks.append((x, rnd.uniform(-0.08, 0.08), h, rnd.uniform(0.36, 0.52) * (0.6 + h * 0.5)))
        x += rnd.uniform(0.25, 0.42)
    nx, ny = 90, 16
    verts, faces = [], []
    for j in range(ny + 1):
        y = -0.35 + 0.7 * j / ny
        for i in range(nx + 1):
            xx = -1.0 + 2.0 * i / nx
            z = 0.0
            for px, py, ph, pr in peaks:
                d = math.hypot((xx - px) / pr, (y - py) / (pr * 1.1))
                if d < 1.0:
                    # 稜線の割れ目（とがった峰に見えるよう、ノイズで刻む）
                    z = max(z, ph * (1.0 - d) ** 1.6)
            rough = nc.noise3((xx * 3.0, y * 3.0, seed), 2.0)
            z = z * (0.86 + rough * 0.28)
            edge = nc.smoothstep(0.35, 0.22, abs(y)) * nc.smoothstep(1.0, 0.85, abs(xx))
            z = z * edge - 0.03
            verts.append(Vector((xx, y, z)))
    for j in range(ny):
        for i in range(nx):
            a = j * (nx + 1) + i
            faces.append((a, a + 1, a + nx + 2, a + nx + 1))
    o = nc.mesh_object("range", verts, faces)
    lumpy(o, 0.012, 9.0, seed)
    nc.decimate(o, 1400)
    smooth(o)

    def color(co, n):
        g = nc.noise3(co, 7.0)
        f = nc.noise3(co, 19.0)
        steep = 1.0 - nc.clamp01(n.z)
        rock = nc.lerp_color(H("3F64A0"), H("6F94C8"), nc.clamp01(0.55 - steep * 0.6 + (g - 0.5) * 0.5))
        forest = nc.lerp_color(H("2F5E6A"), H("4B7F84"), g)
        c = nc.lerp_color(forest, rock, nc.smoothstep(0.08, 0.26, co.z + (g - 0.5) * 0.08))
        snow_k = nc.smoothstep(0.48, 0.58, co.z + (g - 0.5) * 0.14 + (f - 0.5) * 0.06)
        snow = nc.lerp_color(H("DCE8F6"), H("FFFFFF"), nc.clamp01(n.z * 0.7 + 0.3))
        # 急な所は雪が残らず、岩の筋になる
        snow_k *= 1.0 - nc.smoothstep(0.55, 0.85, steep + (f - 0.5) * 0.3)
        return nc.lerp_color(c, snow, snow_k)

    nc.paint(o, color)
    return o


def fence_short():
    """短い柵（4 m・柱3本）。石垣の土手の上に連続で置く。"""
    length = 4.0
    parts = []
    for i in range(3):
        y = -length / 2 + length * i / 2
        parts.append(post("post", (0, y, -0.1), 1.2, 0.1, 0.09, WOOD_DARK, segments=6, bev=0.0))
        parts.append(sphere("cap", (0, y, 1.12), (0.11, 0.11, 0.06), WOOD, segments=5, rings=3))
        rope = nc.cylinder("rope", (0, y, 0.8), (0, y, 0.92), 0.12, 0.12, segments=5, cap=False)
        solid(smooth(rope), ROPE)
        parts.append(rope)
    for z in (0.45, 0.86):
        r = nc.cylinder("rail", (0.04, -length / 2 - 0.1, z), (0.04, length / 2 + 0.1, z), 0.06, 0.06, segments=5, cap=False)
        solid(smooth(r), WOOD, vary=0.1, scale=1.0)
        parts.append(r)
    return nc.join(parts, "fence_short")


def lite_tree(seed, kind):
    """遠く・林に並べる軽い木（150〜250 tris）。kind = green / autumn / cherry / pine。高さはおよそ 3.4 m（針葉樹 4.4 m）。"""
    rnd = random.Random(seed)
    parts = []
    if kind == "pine":
        t = nc.cylinder("trunk", (0, 0, -0.1), (0, 0, 1.2), 0.16, 0.1, segments=5)
        solid(smooth(t), TRUNK)
        parts.append(t)
        for i in range(3):
            z = 0.8 + i * 1.0
            tier = pine_tier(z, 1.25 - i * 0.33, 1.5, 5, 0.25, rnd.uniform(0, 1))
            smooth(tier)

            def fn(co, n):
                rr = math.hypot(co.x, co.y)
                c = nc.lerp_color(H("1E4A32"), PINE, nc.smoothstep(-0.2, 0.6, n.z))
                return nc.lerp_color(c, PINE_LIGHT, nc.smoothstep(0.5, 1.2, rr) * 0.5)

            nc.paint(tier, fn)
            parts.append(tier)
        return nc.join(parts, "lite")
    t = nc.cylinder("trunk", (0, 0, -0.1), (0, 0, 2.2), 0.2, 0.12, segments=5)
    solid(smooth(t), CHERRY_TRUNK if kind == "cherry" else TRUNK)
    parts.append(t)
    blobs = []
    for i in range(4):
        a = i / 4 * math.pi * 2 + rnd.uniform(-0.4, 0.4)
        r = 0.0 if i == 0 else rnd.uniform(0.5, 0.75)
        sz = rnd.uniform(0.75, 0.95) * (1.2 if i == 0 else 1.0)
        wide = 1.25 if kind == "cherry" else 1.0
        blobs.append(nc.ellipsoid("c", (math.cos(a) * r * wide, math.sin(a) * r * wide, 2.75 + rnd.uniform(-0.15, 0.35)), (sz * wide, sz * wide, sz * 0.8), segments=12, rings=7))
    crown = nc.join(blobs, "crown")
    nc.remesh(crown, 0.16, smooth_iterations=1)
    lumpy(crown, 0.1, 1.6, seed)
    nc.decimate(crown, 70)
    smooth(crown)
    if kind == "cherry":
        nc.paint(crown, crown_color(PINK_LIGHT, PINK, PINK_DEEP))
    elif kind == "autumn":
        nc.paint(crown, crown_color(H("FFD27A"), H("F09A3A"), H("C2622A")))
    else:
        nc.paint(crown, crown_color(GREEN_LIGHT, GREEN, GREEN_DARK))
    parts.append(crown)
    return nc.join(parts, "lite")


def forest_clump(seed):
    """林のかたまり（直径およそ 12 m に 8〜10 本。針葉樹・丸い木・桜・紅葉が混ざる）。丘の斜面をおおう。原点は真ん中の地面。"""
    rnd = random.Random(seed)
    parts = []
    kinds = ["pine", "pine", "pine", "green", "green", "green", "cherry", "autumn", "pine", "green"]
    for i, kind in enumerate(kinds[: 8 + rnd.randint(0, 2)]):
        a = rnd.uniform(0, math.pi * 2)
        r = rnd.uniform(0, 4.3) if i else 0
        t = lite_tree(seed * 13 + i, kind)
        sc = rnd.uniform(0.85, 1.35)
        t.data.transform(Matrix.Translation((math.cos(a) * r, math.sin(a) * r, -0.2)) @ Matrix.Rotation(rnd.uniform(0, 6.3), 4, "Z") @ Matrix.Diagonal((sc, sc, sc * rnd.uniform(0.9, 1.2), 1)))
        parts.append(t)
    return nc.join(parts, "forest")


def strata_color(seed, moss_amount=1.0):
    """層になった岩肌の色。層ごとに明るさを変え、上を向いた面は明るく苔むし、下ほど濡れて暗い。"""
    def color(co, n):
        band = nc.noise3((0.0, 0.0, co.z * 1.7 + seed), 1.0)
        g = nc.noise3(co, 1.4)
        f = nc.noise3(co, 5.0)
        base = nc.lerp_color(H("858A93"), H("B9BCC2"), 0.35 + (band - 0.5) * 0.8 + (g - 0.5) * 0.3)
        base = nc.lerp_color(base, H("D8D8D4"), nc.clamp01(n.z) * 0.45)
        # 横を向いた面の下側（層の継ぎ目）は暗い
        base = nc.mul_color(base, 0.82 + 0.18 * nc.clamp01(n.z + 0.6) + (f - 0.5) * 0.1)
        base = nc.mul_color(base, 0.72 + 0.28 * nc.smoothstep(0.0, 1.8, co.z))
        m = nc.smoothstep(0.55, 0.85, n.z) * nc.smoothstep(0.3, 0.6, g + f * 0.3) * moss_amount
        return nc.lerp_color(base, nc.lerp_color(GREEN, GREEN_LIGHT, f), m)
    return color


def rock_block(name, x0, x1, y0, y1, z0, z1, rnd, bev=True, jitter=0.12):
    """角ばった岩のかたまり（少しゆがめた箱）。y0 が正面（-Y 側）。"""
    o = nc.box(name, ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), (x1 - x0, y1 - y0, z1 - z0))
    for v in o.data.vertices:
        v.co.x += rnd.uniform(-jitter, jitter)
        v.co.y += rnd.uniform(-jitter, jitter) * 0.8
        v.co.z += rnd.uniform(-jitter, jitter) * 0.5
    o.data.update()
    if bev:
        bevel(o, min(0.12, (z1 - z0) * 0.2), segments=1, angle=30)
    flat(o)
    return o


def cliff(seed, lite=False):
    """
    層になった角ばった岩壁（幅 6 m・高さ約 6 m・奥行 3 m）。原点は前面の下の中心。正面 -Y。
    参考画像の崖: 横に重なった岩の層が少しずつずれて段になり、上は苔と草。lite は面取り無し・かたまりを減らした遠景用。
    """
    # 2026-11: 箱を積んだだけだとレンガ塀に見えるので、層の段は残しつつ、ボクセルで一つの岩肌につないで丸め、
    # 低い周波数のでこぼこで有機的な形にする。lite は同じ形を少ない面で（遠景の LOD がずれないように乱数の順番は同じ）。
    rnd = random.Random(seed)
    parts = []
    z = -0.4
    layer = 0
    while z < 5.6:
        h = rnd.uniform(0.8, 1.3)
        # 上へ行くほど幅をせばめ、少し奥へ（丸みのある崖の形）
        k = nc.clamp01(z / 6.0)
        half = 3.1 - k * k * 1.2 + rnd.uniform(-0.2, 0.2)
        pieces = rnd.randint(2, 3)
        xs = sorted([-half] + [rnd.uniform(-half * 0.6, half * 0.6) for _ in range(pieces - 1)] + [half])
        for i in range(pieces):
            front = 0.15 * layer * 0.4 + rnd.uniform(-0.3, 0.3) + k * 0.6
            # 層のかたまりは少し重ねて、つなぎ目を岩の割れ目程度にする
            parts.append(rock_block("b", xs[i] - 0.05, xs[i + 1] + 0.05, front, 3.0, z - 0.05, z + h + 0.05, rnd, bev=False, jitter=0.18))
        z += h
        layer += 1
    rubble = []
    for i in range(3):
        x = rnd.uniform(-2.6, 2.6)
        s_ = rnd.uniform(0.4, 0.7)
        rubble.append((x, s_))
    o = nc.join(parts, "cliff")
    nc.remesh(o, 0.14, smooth_iterations=2, smooth_factor=0.5)
    lumpy(o, 0.3, 0.7, seed * 1.3)
    lumpy(o, 0.1, 2.4, seed * 2.1)
    # 面を大きく落として切り子の岩肌に。縁（角度の大きい所）は角を立て、面の中はなめらかに
    # lite は 240 面だと箱に戻って遠景の峡谷が段々の箱の列に見えたので、輪郭の残る 500 面に
    nc.decimate(o, 500 if lite else 900)
    nc.shade_smooth(o, angle_deg=38)
    nc.paint(o, strata_color(seed))
    if not lite:
        # ふもとの割れ落ちた丸い岩
        rocks = []
        for i, (x, s_) in enumerate(rubble):
            r = rock_shape(seed * 7 + i, flat_k=0.2, tris=120)
            r.scale = (s_, s_, s_ * 0.8)
            r.location = (x, -0.5, -0.4 + s_ * 0.85)
            rocks.append(r)
        o = nc.join([o] + rocks, "cliff")
    # 上の草（苔の帽子）。乱数の順番は変えずに（lite と形をそろえるため）、置く高さだけ岩の実際の頂上に合わせる
    # 2026-11: 層の高さ z に置くと岩より浮いた平たい皿になり、遠くから棚の段に見えたので、頂上に沈めて厚みを持たせる
    if not lite:
        top = []
        rock_verts = [v.co.copy() for v in o.data.vertices]
        for i in range(4):
            x = rnd.uniform(-1.6, 1.6)
            y = rnd.uniform(0.8, 2.2)
            sx = rnd.uniform(0.7, 1.1)
            near = [v.z for v in rock_verts if abs(v.x - x) < sx * 0.8 and abs(v.y - y) < 0.7]
            if not near:
                continue
            peak = max(near)
            # 1枚の皿ではなく、大小の房を重ねたこんもりした茂みにする
            tuft = random.Random(seed * 31 + i)
            for k in range(3):
                r = sx * (0.55 if k == 0 else tuft.uniform(0.3, 0.45))
                cx = x + (0.0 if k == 0 else tuft.uniform(-0.6, 0.6) * sx)
                cy = y + (0.0 if k == 0 else tuft.uniform(-0.35, 0.35))
                b_ = nc.ellipsoid("grass", (cx, cy, peak - 0.1 + (0.05 if k == 0 else 0.0)), (r * 1.2, r, r * 0.75), segments=14, rings=8)
                lumpy(b_, 0.12, 2.2, seed + i * 3 + k)
                smooth(b_)
                solid(b_, GREEN, vary=0.12, top=GREEN_LIGHT, top_k=0.55, bottom_dark=0.25)
                top.append(b_)
        o = nc.join([o] + top, "cliff")
    return o


def cliff_lite(seed):
    """遠くに見せる軽い崖（cliff と同じ寸法）。Unity の LODGroup で遠いときだけ使う。"""
    return cliff(seed, lite=True)


# 滝の段（Unity の RiversideDressing.AddCascade と同じ数値。高さ・前面の位置。Blender の y = −Unity の z）
FALLS_TIERS = [(2.6, 0.0), (5.2, 1.0), (8.0, 2.0)]
FALLS_NOTCH = 1.8


def cliff_falls(seed):
    """
    段になった滝の崖（幅 8 m・高さ 8 m・奥行 4 m）。原点は前面の下の真ん中（水面の高さ）。正面 -Y。
    真ん中の幅 3.6 m が3段の階段（段の前面は FALLS_TIERS）。両脇は層になった岩の柱、上は林。水は Unity で重ねる。
    """
    rnd = random.Random(seed)
    parts = []
    # 真ん中の段（水が流れ落ちる岩棚）
    z0 = -0.4
    for top, front in FALLS_TIERS:
        parts.append(rock_block("step", -FALLS_NOTCH - 0.1, FALLS_NOTCH + 0.1, front, 4.2, z0, top - 0.02, rnd, jitter=0.05))
        # 段の縁の丸い岩（水がその上を越える）
        for i in range(3):
            x = rnd.uniform(-1.4, 1.4)
            parts.append(rock_block("lip", x - 0.35, x + 0.35, front - 0.15, front + 0.5, top - 0.35, top + 0.08, rnd, jitter=0.08))
        z0 = top - 0.6
    parts.append(rock_block("back", -FALLS_NOTCH - 0.2, FALLS_NOTCH + 0.2, 3.0, 4.4, 7.4, 9.0, rnd))
    # 両脇の岩の柱（層を積む）。崖（cliff）と同じく、ボクセルで一つの岩肌につないで切り子の面にする。
    # 真ん中の段は水の段（Unity の AddCascade）と位置を合わせているので、形を変えない
    for side in (-1, 1):
        z = -0.4
        col = []
        while z < 8.6:
            h = rnd.uniform(0.8, 1.3)
            inner = FALLS_NOTCH + rnd.uniform(0.0, 0.15)
            outer = rnd.uniform(3.8, 4.4) - nc.clamp01(z / 9.0) ** 2 * 0.8
            front = rnd.uniform(-0.4, 0.2) + nc.clamp01(z / 9.0) * 0.8
            x0, x1 = (inner, outer) if side > 0 else (-outer, -inner)
            col.append(rock_block("col", x0 - 0.05, x1, front, 4.4, z - 0.05, z + h + 0.05, rnd, bev=False, jitter=0.18))
            z += h
        c = nc.join(col, "col")
        nc.remesh(c, 0.14, smooth_iterations=2, smooth_factor=0.5)
        lumpy(c, 0.28, 0.7, seed * 1.7 + side)
        lumpy(c, 0.1, 2.4, seed * 2.3 + side)
        nc.decimate(c, 900)
        nc.shade_smooth(c, angle_deg=38)
        parts.append(c)
    o = nc.join(parts, "falls")
    nc.paint(o, strata_color(seed))
    # 上の林
    trees = [o]
    for i in range(6):
        t = lite_tree(seed * 7 + i, ["pine", "green", "pine", "cherry", "pine", "cherry"][i])
        x = rnd.choice([-1, 1]) * rnd.uniform(2.2, 3.8)
        t.data.transform(Matrix.Translation((x, rnd.uniform(1.5, 3.5), 9.0)) @ Matrix.Diagonal((0.85, 0.85, 0.85, 1)))
        trees.append(t)
    return nc.join(trees, "falls")


def mountain(seed):
    """遠景の山（単位: 底の半径 1・高さ 1）。雪をかぶった峰と、すそ野の林。"""
    rnd = random.Random(seed)
    parts = [nc.cylinder("m", (0, 0, -0.05), (rnd.uniform(-0.1, 0.1), 0, 1.0), 1.0, 0.04, segments=24)]
    for i in range(3):
        a = rnd.uniform(0, math.pi * 2)
        x, y = math.cos(a) * rnd.uniform(0.35, 0.6), math.sin(a) * rnd.uniform(0.35, 0.6)
        h = rnd.uniform(0.45, 0.7)
        parts.append(nc.cylinder("sub", (x, y, -0.05), (x * 0.8, y * 0.8, h), rnd.uniform(0.45, 0.65), 0.04, segments=18))
    o = nc.join(parts, "mountain")
    nc.remesh(o, 0.03, smooth_iterations=2)
    lumpy(o, 0.05, 3.0, seed)
    nc.decimate(o, 500)
    smooth(o)
    snow_line = rnd.uniform(0.62, 0.72)

    def color(co, n):
        g = nc.noise3(co, 6.0)
        rock = nc.lerp_color(H("6D86A3"), H("90A8C2"), nc.clamp01(n.z * 0.5 + 0.5) + (g - 0.5) * 0.3)
        forest = nc.lerp_color(H("4E7E5E"), H("6E9C6A"), g)
        c = nc.lerp_color(forest, rock, nc.smoothstep(0.2, 0.42, co.z + (g - 0.5) * 0.1))
        snow = nc.smoothstep(snow_line - 0.04, snow_line + 0.04, co.z + (g - 0.5) * 0.12 + n.z * 0.05)
        return nc.lerp_color(c, H("F4F8FC"), snow)

    nc.paint(o, color)
    return o


def forest_hill(seed, bumps=110, tris=2400):
    """
    川沿いの林の丘（単位: 半径 1・高さ 1）。木のこずえのこぶで表面をおおい、こぶの上は明るく、すき間は暗く塗る
    （遠目に「林におおわれた丘」に見えるように）。ところどころ桜・紅葉のこずえ。
    """
    rnd = random.Random(seed)
    parts = [nc.ellipsoid("hill", (0, 0, 0), (1.0, 1.0, 1.0), segments=32, rings=16)]
    crowns = []
    for i in range(bumps):
        a = rnd.uniform(0, math.pi * 2)
        el = math.asin(rnd.uniform(0.05, 1.0))
        d = Vector((math.cos(a) * math.cos(el), math.sin(a) * math.cos(el), math.sin(el)))
        sz = rnd.uniform(0.09, 0.15) * (1.0 if bumps >= 100 else 1.35)
        c = d * 0.99
        parts.append(nc.ellipsoid("tree", tuple(c), (sz, sz, sz * 1.15), segments=8, rings=5))
        roll = rnd.random()
        crowns.append((c, sz, "cherry" if roll < 0.1 else "autumn" if roll < 0.18 else "pine" if roll < 0.55 else "green"))
    o = nc.join(parts, "hill")
    nc.remesh(o, 0.03 if bumps >= 100 else 0.045, smooth_iterations=1)
    nc.decimate(o, tris)
    smooth(o)
    tint = {"green": (H("4F8E3E"), H("86C057")), "pine": (H("2F6440"), H("5C9452")),
            "cherry": (H("D98AA8"), H("F8C4D6")), "autumn": (H("C9772F"), H("F2AE4E"))}

    def color(co, n):
        # 一番近いこずえの色。こずえの上ほど明るく、すき間（丘の地肌に近い所）は暗い
        best, kind = 9.0, "green"
        for c, sz, k in crowns:
            dd = (co - c).length / sz
            if dd < best:
                best, kind = dd, k
        lo, hi = tint[kind]
        lift = nc.clamp01((co.length - 0.99) / 0.09)
        cc = nc.lerp_color(lo, hi, lift * 0.8 + nc.clamp01(n.z) * 0.3)
        gap = nc.smoothstep(1.3, 0.9, best)
        return nc.lerp_color(H("2A4E2C"), cc, 0.35 + 0.65 * gap)

    nc.paint(o, color)
    return o


def flower_patch(seed):
    """草地の花のかたまり（直径およそ 1.6 m）。"""
    rnd = random.Random(seed)
    parts = []
    pal = [WHITE, H("FFD45A"), PINK, H("B9B6FF")]
    base = pal[seed % len(pal)]
    for i in range(6):
        x, y = rnd.uniform(-0.8, 0.8), rnd.uniform(-0.8, 0.8)
        h = rnd.uniform(0.12, 0.26)
        stem = nc.cylinder("stem", (x, y, 0), (x, y, h), 0.02, 0.015, segments=3, cap=False)
        solid(stem, H("5E9A3A"))
        parts.append(stem)
        parts.append(sphere("bloom", (x, y, h), (0.13, 0.13, 0.07), base if rnd.random() < 0.75 else WHITE, segments=6, rings=3))
    for i in range(2):
        x, y = rnd.uniform(-0.6, 0.6), rnd.uniform(-0.6, 0.6)
        parts.append(blade((x, y, 0), 0.3, 0.05, (rnd.uniform(-1, 1), rnd.uniform(-1, 1)), H("4E8A32"), H("8CC650")))
    return nc.join(parts, "flowers")


# ============================================================
# 一覧
# ============================================================

def builders():
    b = {}
    for i in range(3):
        b[f"rock_{i}"] = (lambda i=i: rock_shape(11 + i, moss=True), "rocks")
        b[f"rock_bare_{i}"] = (lambda i=i: rock_shape(31 + i, moss=False), "rocks")
    for i in range(2):
        b[f"rock_flat_{i}"] = (lambda i=i: rock_shape(51 + i, flat_k=1.0, moss=False, tris=160), "rocks")
    for i in range(2):
        b[f"tree_round_{i}"] = (lambda i=i: round_tree(100 + i), "trees")
    b["tree_round_autumn"] = (lambda: round_tree(105, autumn=True), "trees")
    for i in range(2):
        b[f"tree_pine_{i}"] = (lambda i=i: pine_tree(200 + i), "trees")
    for i in range(3):
        b[f"tree_cherry_{i}"] = (lambda i=i: cherry_tree(300 + i), "trees")
    b["bush_0"] = (lambda: bush(400), "plants")
    b["bush_1"] = (lambda: bush(401, flowers=True), "plants")
    b["reeds_0"] = (lambda: reeds(500), "plants")
    b["cattails_0"] = (lambda: cattails(510), "plants")
    for i in range(3):
        b[f"lilypad_{i}"] = (lambda i=i: lily_pad(600 + i), "plants")
    b["lotus_0"] = (lotus_flower, "plants")
    for i in range(4):
        b[f"flowers_{i}"] = (lambda i=i: flower_patch(i), "plants")
    b["torii"] = (torii, "structures")
    b["lantern"] = (lantern, "structures")
    cloths = [CLOTH_RED, WHITE, H("4E9A55"), H("F09A30")]
    emblems = [WHITE, CLOTH_RED, WHITE, WHITE]
    for i in range(4):
        b[f"banner_{i}"] = (lambda i=i: banner(cloths[i], emblems[i]), "structures")
    b["fence"] = (fence, "structures")
    b["sign"] = (signboard, "structures")
    b["pier"] = (pier, "structures")
    b["waterwheel"] = (water_wheel, "structures")
    for i in range(3):
        b[f"house_{i}"] = (lambda i=i: house(i), "houses")
    b["bridge"] = (arch_bridge, "bridge")
    b["gate_goal"] = (lambda: gate("goal"), "gates")
    b["gate_start"] = (lambda: gate("start"), "gates")
    for i in range(3):
        b[f"bank_wall_{i}"] = (lambda i=i: bank_wall(700 + i), "banks")
    for i in range(2):
        b[f"bank_wall_tall_{i}"] = (lambda i=i: bank_wall(720 + i, tall=True), "banks")
    for i in range(3):
        b[f"bank_wall_high_{i}"] = (lambda i=i: bank_wall_high(740 + i), "banks")
        b[f"bank_wall_high_lite_{i}"] = (lambda i=i: bank_wall_high_lite(740 + i), "banks")
    for i in range(3):
        b[f"mountain_range_{i}"] = (lambda i=i: mountain_range(960 + i), "far")
    b["fence_short"] = (fence_short, "structures")
    b["cliff_falls"] = (lambda: cliff_falls(850), "banks")
    for i, kind in enumerate(["green", "autumn", "cherry", "pine"]):
        b[f"tree_lite_{kind}"] = (lambda i=i, kind=kind: lite_tree(1000 + i, kind), "lite")
    for i in range(4):
        b[f"forest_{i}"] = (lambda i=i: forest_clump(1100 + i), "lite")
    for i in range(2):
        b[f"cliff_{i}"] = (lambda i=i: cliff(800 + i), "banks")
        b[f"cliff_lite_{i}"] = (lambda i=i: cliff_lite(800 + i), "banks")
    for i in range(3):
        b[f"mountain_{i}"] = (lambda i=i: mountain(900 + i), "far")
    for i in range(2):
        b[f"hill_{i}"] = (lambda i=i: forest_hill(950 + i), "far")
    for i in range(2):
        b[f"canopy_{i}"] = (lambda i=i: forest_hill(970 + i, bumps=45, tris=480), "far")
    return b


def render_group(group, objs):
    """グループの物を横に並べて、斜め上から1枚。"""
    scene = bpy.context.scene
    x = 0.0
    placed = []
    for name, o in objs:
        bb = [Vector(c) for c in o.bound_box]
        w = max(c.x for c in bb) - min(c.x for c in bb)
        o.location = (x - min(c.x for c in bb), 0, 0)
        x += w + 0.6
        placed.append(o)
    for o in bpy.context.scene.objects:
        if o.type == "MESH" and o.name != "Ground":
            o.hide_render = o not in placed
    total = x
    depth = max(max(Vector(c).y for c in o.bound_box) - min(Vector(c).y for c in o.bound_box) for o in placed)
    height = max(max(Vector(c).z for c in o.bound_box) for o in placed)
    cam = scene.camera
    look = Vector((total / 2, 0, height * 0.35))
    dist = max(6.0, total * 1.2, depth * 1.6)
    a, e = math.radians(-25), math.radians(22)
    cam.location = look + Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e))) * dist
    cam.rotation_euler = (look - cam.location).to_track_quat("-Z", "Y").to_euler()
    cam.data.lens = 50
    scene.render.filepath = os.path.join(PREVIEW_DIR, f"{group}.png")
    bpy.ops.render.render(write_still=True)


def main():
    a = nc.args()
    names = [n for n in a if not n.startswith("--")]
    preview = "--preview" in a
    export = "--no-export" not in a
    nc.reset()
    table = builders()
    if names:
        table = {k: v for k, v in table.items() if k in names or v[1] in names}
    built = {}
    for name, (fn, group) in table.items():
        before = set(bpy.data.objects)
        obj = fn()
        obj = finish(obj, f"env_{name}")
        # 途中で作った物が残っていたら消す
        for o in set(bpy.data.objects) - before:
            if o != obj:
                bpy.data.objects.remove(o)
        print(f"[env] {name} tris={nc.triangle_count(obj)}")
        if export:
            nc.export_fbx(os.path.join(OUT_DIR, f"env_{name}.fbx"), [obj])
        built.setdefault(group, []).append((name, obj))
    if preview:
        os.makedirs(PREVIEW_DIR, exist_ok=True)
        mat = nc.vertex_color_material(roughness=0.6)
        for group in built.values():
            for _, o in group:
                o.data.materials.clear()
                o.data.materials.append(mat)
        cam = nc.setup_preview_scene((1600, 800))
        bpy.context.scene.world.node_tree.nodes["Background"].inputs[1].default_value = 0.45
        bpy.data.lights["Sun"].energy = 2.2
        g = bpy.data.objects.get("Ground")
        if g:
            g.scale = (8, 4, 1)
        for group, objs in built.items():
            render_group(group, objs)


if __name__ == "__main__":
    main()
