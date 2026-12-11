"""
実況カワウソ（カワ太）・解説カメ（ゲンさん）と、川辺の実況席を Blender で作り、Unity 向けの FBX に書き出す。

  blender -b --factory-startup --python tools/blender/make_commentators.py -- [--preview] [--no-export]

元の絵: art_reference/ながレース実況解説キャラクター設定資料.png（前・左・右・後と配色）
出力: Assets/NagaRace/Art/Models/Environment/env_commentator_otter.fbx
      Assets/NagaRace/Art/Models/Environment/env_commentator_turtle.fbx
      Assets/NagaRace/Art/Models/Environment/env_commentary_booth.fbx
      （背景モジュールと同じ一覧 EnvironmentArt.asset に、key "commentator_otter" などで入る）
--preview: ../shots/commentators/*.png に正面・斜め・実況席のレンダリングを出す

約束（naga_common と同じ）: Z が上、-Y が正面、原点は足元の中心、1 = 1 m、頂点カラー（sRGB）。
- キャラはゲーム内で 1 = 1 m のまま置く（カワウソ 約 1.0 m・カメ 約 0.9 m。資料のサイズ比 1.0 : 0.9）
- 実況席は机の正面が -Y。キャラは机の後ろの台（高さ BOOTH_STEP）に立つ。置き場所は Unity 側（CommentatorBooth）が持つ
形の作り方: 体の部品（楕円体）を1つにつないで（ボクセル）ぬいぐるみのような丸い形にし、
いちばん近い部品の色で塗る。目・鼻・口・メガネ・ヘッドセットなどの小物は、つながずに表面へ貼る（くっきり見せるため）。
"""

import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import naga_common as nc  # noqa: E402
from naga_common import Vector, Matrix  # noqa: E402
import bmesh  # noqa: E402
import bpy  # noqa: E402
from mathutils.bvhtree import BVHTree  # noqa: E402

OUT_DIR = os.path.join(nc.PROJECT, "Assets", "NagaRace", "Art", "Models", "Environment")
PREVIEW_DIR = os.path.normpath(os.path.join(nc.PROJECT, "..", "shots", "commentators"))

H = nc.hex_color

# ---- 色（設定資料のカラーパレットから） ----
FUR = H("9A6440")
FUR_DARK = H("74462A")
CREAM = H("F7E7C9")
PINK = H("F3A3A8")
INK = H("2B211C")
WHITE = H("FFFFFF")
MOUTH = H("D9474A")
TONGUE = H("F28C8C")
LEAF = H("7DB83A")
LEAF_LIGHT = H("B4D86A")
LEAF_DARK = H("4F8A2A")
STRAP = H("C98A3A")
BADGE_BLUE = H("4FA3E0")
GRAY = H("4A4A50")

SKIN = H("A3C24F")
SKIN_LIGHT = H("C0DB7A")
BELLY = H("E8E2A6")
SHELL = H("4C9A3E")
SHELL_LIGHT = H("8CC152")
SHELL_RIM = H("D6D27A")
GLASSES = H("A8742E")
EARSET = H("D9B98A")
BOOK = H("8A5A33")
BOOK_DARK = H("6A4226")

WOOD = H("B5793F")
WOOD_DARK = H("7A4E2C")
WOOD_LIGHT = H("D49A5C")
PANEL = H("FBF4E4")
GOLD = H("F2C94C")

VOXEL = 0.012
BOOTH_STEP = 0.22   # キャラが立つ台の高さ
DESK_HEIGHT = 0.36  # 机の高さ（台の床から）。キャラは胸から上が見える


# ============================================================
# 部品
# ============================================================

class Part:
    """ぬいぐるみの体の部品（楕円体）。color は (r,g,b) か fn(p) -> (r,g,b)。"""

    def __init__(self, center, radii, color, rotation=None):
        self.center = Vector(center)
        self.radii = Vector(radii)
        self.color = color
        self.rotation = rotation
        self.inverse = rotation.inverted() if rotation is not None else None

    def distance(self, p):
        """楕円体の表面からの、だいたいの距離（中なら負）。"""
        d = p - self.center
        if self.inverse is not None:
            d = self.inverse @ d
        q = Vector((d.x / self.radii.x, d.y / self.radii.y, d.z / self.radii.z))
        return (q.length - 1.0) * min(self.radii)

    def color_at(self, p):
        return self.color(p) if callable(self.color) else self.color


def plush(name, parts, voxel=VOXEL, smooth=4, tris=7000):
    """部品をつないだ丸い体。いちばん近い部品の色で塗る。"""
    objs = [nc.ellipsoid(f"{name}_{i}", p.center, p.radii, 40, 20, p.rotation) for i, p in enumerate(parts)]
    body = nc.join(objs, name)
    nc.remesh(body, voxel, smooth, 0.5)
    nc.decimate(body, tris)
    nc.shade_smooth(body)

    def color(co, _n):
        best = min(parts, key=lambda part: part.distance(co))
        return best.color_at(co)

    nc.paint(body, color)
    return body


def solid(name, center, radii, color, rotation=None, segments=24, rings=12):
    o = nc.ellipsoid(name, center, radii, segments, rings, rotation)
    nc.shade_smooth(o)
    nc.paint(o, lambda c, n: color)
    return o


def rod(name, p0, p1, radius, color, segments=10):
    o = nc.cylinder(name, p0, p1, radius, radius, segments)
    nc.shade_smooth(o)
    nc.paint(o, lambda c, n: color)
    return o


def block(name, center, size, color, rotation=None):
    o = nc.box(name, center, size, rotation)
    nc.paint(o, lambda c, n: color)
    return o


def tube(name, points, radius, color, segments=10):
    """折れ線に沿った、つなぎ目のない管（両端は玉で丸める）。"""
    pts = [Vector(p) for p in points]
    bm = bmesh.new()
    rings = []
    for i, p in enumerate(pts):
        if i == 0:
            t = pts[1] - pts[0]
        elif i == len(pts) - 1:
            t = pts[-1] - pts[-2]
        else:
            t = (pts[i + 1] - pts[i - 1])
        rot = t.normalized().to_track_quat("Z", "Y").to_matrix()
        row = []
        for k in range(segments):
            a = k / segments * math.pi * 2
            row.append(bm.verts.new(p + rot @ Vector((math.cos(a) * radius, math.sin(a) * radius, 0))))
        rings.append(row)
    for i in range(len(rings) - 1):
        for k in range(segments):
            a, b = rings[i][k], rings[i][(k + 1) % segments]
            c, d = rings[i + 1][(k + 1) % segments], rings[i + 1][k]
            bm.faces.new((a, b, c, d))
    o = nc.from_bmesh(name, bm)
    nc.shade_smooth(o)
    nc.paint(o, lambda c, n: color)
    caps = [solid(f"{name}_cap{i}", pts[i], (radius, radius, radius), color, segments=10, rings=6) for i in (0, -1)]
    return nc.join([o] + caps, name)


def decal(name, target, outline, color, offset=0.004, rings=4):
    """
    target の正面の表面に沿った、平らな形（口など）。outline は正面から見た輪郭 [(x, z)]（反時計回り）。
    中心から輪郭へ扇形に分け、各点を表面へ当てて少し浮かせる。
    """
    cx = sum(p[0] for p in outline) / len(outline)
    cz = sum(p[1] for p in outline) / len(outline)
    verts, faces = [], []

    def put(x, z):
        hit, normal = front_surface(target, x, z)
        verts.append(hit + normal * offset)
        return len(verts) - 1

    center = put(cx, cz)
    grid = []
    for r in range(1, rings + 1):
        t = r / rings
        grid.append([put(cx + (x - cx) * t, cz + (z - cz) * t) for x, z in outline])
    n = len(outline)
    for i in range(n):
        j = (i + 1) % n
        faces.append((center, grid[0][j], grid[0][i]))
        for r in range(rings - 1):
            faces.append((grid[r][i], grid[r][j], grid[r + 1][j], grid[r + 1][i]))
    o = nc.mesh_object(name, verts, faces)
    # 正面（-Y）を向くようにそろえる
    o.data.update()
    if sum(p.normal.y for p in o.data.polygons) > 0:
        for p in o.data.polygons:
            p.flip()
    nc.shade_smooth(o)
    nc.paint(o, lambda c, nn: color)
    return o


def open_mouth(target, x, z, width, depth, prefix, tongue=True):
    """にっこり開いた口（上がゆるい弧・下が丸い D の形）と、下に舌。"""
    outline = []
    for k in range(9):
        t = k / 8
        outline.append((x + (t - 0.5) * width, z + math.sin(t * math.pi) * width * 0.08))
    for k in range(1, 16):
        a = math.pi * k / 16
        outline.append((x + math.cos(a) * width / 2, z - math.sin(a) * depth))
    outline.reverse()
    objs = [decal(f"{prefix}Mouth", target, outline, MOUTH, 0.004)]
    if tongue:
        tz = z - depth * 0.62
        tongue_outline = [(x + math.cos(a) * width * 0.27, tz + math.sin(a) * depth * 0.32)
                          for a in (i / 16 * math.pi * 2 for i in range(16))]
        objs.append(decal(f"{prefix}Tongue", target, tongue_outline, TONGUE, 0.007))
    return objs


def ring(name, center, major, minor, color, normal=(0, -1, 0), segments=28, sides=8):
    """輪（メガネのふち）。normal は輪の面の向き。"""
    bm = bmesh.new()
    verts = []
    for i in range(segments):
        a = i / segments * math.pi * 2
        row = []
        for j in range(sides):
            b = j / sides * math.pi * 2
            r = major + minor * math.cos(b)
            row.append(bm.verts.new((r * math.cos(a), r * math.sin(a), minor * math.sin(b))))
        verts.append(row)
    for i in range(segments):
        for j in range(sides):
            a, b = verts[i][j], verts[(i + 1) % segments][j]
            c, d = verts[(i + 1) % segments][(j + 1) % sides], verts[i][(j + 1) % sides]
            bm.faces.new((a, b, c, d))
    rot = Vector(normal).normalized().to_track_quat("Z", "Y").to_matrix().to_4x4()
    bmesh.ops.transform(bm, matrix=Matrix.Translation(Vector(center)) @ rot, verts=bm.verts)
    o = nc.from_bmesh(name, bm)
    nc.shade_smooth(o)
    nc.paint(o, lambda c, n: color)
    return o


def front_surface(target, x, z, direction=None):
    """target の正面（-Y 側）の表面の点と法線。direction を渡すとその向きから当てる。"""
    depsgraph = bpy.context.evaluated_depsgraph_get()
    bvh = BVHTree.FromObject(target, depsgraph)
    d = Vector(direction).normalized() if direction is not None else Vector((0, 1, 0))
    origin = Vector((x, 0, z)) - d * 5.0
    hit, normal, _, _ = bvh.ray_cast(origin, d)
    if hit is None:
        return Vector((x, -0.2, z)), Vector((0, -1, 0))
    return hit, normal


def on_surface(target, x, z, radii, color, sink=0.35, name="Dot", direction=None):
    """表面に半分ほど埋めた楕円体（目・鼻・ほっぺのふくらみなど）。radii.y が厚み。"""
    hit, normal = front_surface(target, x, z, direction)
    rot = normal.to_track_quat("-Y", "Z").to_matrix()
    center = hit + normal * radii[1] * (1.0 - sink * 2)
    return solid(name, center, radii, color, rot)


def eye(target, x, z, radii, prefix, highlight=0.32, ink=INK):
    """黒目と、左上の白い光（2つ）。"""
    objs = [on_surface(target, x, z, radii, ink, 0.3, f"{prefix}_eye")]
    hit, normal = front_surface(target, x, z)
    lift = normal * (radii[1] * 0.95)
    hx = x - radii[0] * 0.3 if x < 0 else x - radii[0] * 0.3
    big = Vector((hx, hit.y, z + radii[2] * 0.35))
    hit2, n2 = front_surface(target, big.x, big.z)
    objs.append(solid(f"{prefix}_hl", hit2 + n2 * radii[1] * 1.2 + lift * 0.2,
                      (radii[0] * highlight, radii[1] * 0.4, radii[0] * highlight), WHITE))
    small = Vector((x + radii[0] * 0.3, 0, z - radii[2] * 0.35))
    hit3, n3 = front_surface(target, small.x, small.z)
    objs.append(solid(f"{prefix}_hl2", hit3 + n3 * radii[1] * 1.2,
                      (radii[0] * highlight * 0.45, radii[1] * 0.3, radii[0] * highlight * 0.45), WHITE))
    return objs


def blush(p, center_x, center_z, radius, base):
    """ほっぺの赤み（正面寄りの点だけ）。"""
    d = math.hypot(abs(p.x) - center_x, p.z - center_z)
    if p.y > -0.05:
        return base
    return nc.lerp_color(base, PINK, nc.smoothstep(radius, radius * 0.45, d) * 0.85)


def leaf_pad(name, center, radii, rotation):
    """葉のイヤーパッド（葉っぱ形の楕円体に、明るい葉脈）。"""
    def color(c, n):
        local = rotation.inverted() @ (c - Vector(center))
        vein = abs(local.x) < radii[0] * 0.12 or abs(abs(local.x) - abs(local.z) * 0.6 - radii[0] * 0.15) < radii[0] * 0.06
        return LEAF_LIGHT if vein and local.y < 0 else LEAF
    o = nc.ellipsoid(name, center, radii, 24, 12, rotation)
    nc.shade_smooth(o)
    nc.paint(o, color)
    return o


def badge(name, center, normal):
    """ながレースのバッジ（白い札に青い波）。"""
    rot = Vector(normal).normalized().to_track_quat("-Y", "Z").to_matrix()
    plate = block(f"{name}_plate", center, (0.12, 0.018, 0.095), PANEL, rot)
    waves = []
    for k, dz in enumerate((0.012, -0.014)):
        p = Vector(center) + rot @ Vector((0, -0.012, dz))
        waves.append(block(f"{name}_wave{k}", p, (0.07, 0.008, 0.012), BADGE_BLUE, rot))
    return [plate] + waves


def leaf(name, center, width, height, thick, rotation, color=LEAF, vein=None, segments=28, sharp=0.55):
    """
    葉っぱの形（先がとがった平たい楕円体）。ローカルの XZ が葉の面（Z が先）、Y が厚み。
    vein があれば、表（-Y 側）に真ん中の葉脈と、斜めの葉脈を描く。
    """
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=segments, v_segments=segments // 2, radius=1.0)
    for v in bm.verts:
        x, y, z = v.co
        # 上（先）ほど細く、下はまるく
        taper = (1.0 - max(0.0, z)) ** sharp if z > 0 else 1.0 - 0.15 * z * z
        v.co = Vector((x * taper * width / 2, y * thick / 2, z * height / 2))
    bmesh.ops.transform(bm, matrix=Matrix.Translation(Vector(center)) @ rotation.to_4x4(), verts=bm.verts)
    o = nc.from_bmesh(name, bm)
    nc.shade_smooth(o)
    inverse = rotation.inverted()

    def paint(c, n):
        if vein is None:
            return color
        local = inverse @ (c - Vector(center))
        if local.y > 0:
            return color
        u, w = local.x / (width / 2), local.z / (height / 2)
        mid = abs(u) < 0.07 and w < 0.85
        side = abs(((w + 0.9) - abs(u) * 0.9) % 0.42 - 0.21) < 0.035 and abs(u) < 0.75 and w > -0.75
        return vein if (mid or side) else color
    nc.paint(o, paint)
    return o


def face_mask(p, cx, cz, rx, rz, front=-0.08):
    """正面（y < front）の、だ円の中なら 1（ふちはなめらか）。"""
    if p.y > front:
        return 0.0
    d = math.hypot((p.x - cx) / rx, (p.z - cz) / rz)
    return nc.smoothstep(1.0, 0.85, d)


def blush_at(p, cx, cz, r, base, amount=0.75):
    d = math.hypot(abs(p.x) - cx, p.z - cz)
    if p.y > -0.05:
        return base
    return nc.lerp_color(base, PINK, nc.smoothstep(r, r * 0.35, d) * amount)


def whisker(target, points, name):
    """表面に沿った細いひげ（正面から見た点 [(x, z)]）。"""
    pts = []
    for x, z in points:
        hit, normal = front_surface(target, x, z)
        pts.append(hit + normal * 0.004)
    return tube(name, pts, 0.003, H("A87A55"), 6)


# ============================================================
# 実況カワウソ（カワ太）: 2頭身。大きく横に広い頭、顔の下半分がクリーム色、小さな鼻、離れた目
# ============================================================

OTTER_HEAD = Vector((0, 0.04, 0.68))
OTTER_PAD_Z = 0.65  # イヤーパッドの高さ（頭の横・目より少し下）


def otter_head_color(p):
    # 顔の下半分（目の上ふちから下）がクリーム色。資料では目もクリーム色の中にある
    m = face_mask(p, 0, 0.6, 0.6, 0.17, front=-0.02)
    c = nc.lerp_color(FUR, CREAM, m)
    return blush_at(p, 0.25, 0.6, 0.075, c)


def round_pad(name, center, radius, thick, side):
    """丸い葉のイヤーパッド（横 ±X を向いた円盤）。外側の面に黄色い葉脈（真ん中の線と斜めの線）。"""
    o = nc.ellipsoid(name, center, (thick / 2, radius, radius * 1.08), 28, 14)
    nc.shade_smooth(o)
    c0 = Vector(center)

    def paint(c, n):
        local = c - c0
        if local.x * side < thick * 0.15:
            return LEAF_DARK
        u, w = local.y / radius, local.z / radius
        mid = abs(u) < 0.07 and w < 0.85
        vein = abs(((w + 0.8) - abs(u) * 0.8) % 0.42 - 0.21) < 0.04 and abs(u) < 0.72 and -0.7 < w < 0.75
        return GOLD if (mid or vein) else LEAF
    nc.paint(o, paint)
    return o


def otter_body_color(p):
    # おなかは大きなクリーム色のだ円
    m = face_mask(p, 0, 0.2, 0.15, 0.17, front=-0.06)
    return nc.lerp_color(FUR, CREAM, m)


def make_otter():
    parts = [
        # 頭: 横に広く上が平たい大福形（資料の正面で 幅:高さ ≒ 1.4:1）。後頭部も大きい
        Part(OTTER_HEAD, (0.38, 0.31, 0.24), otter_head_color),
        Part((0, 0.12, 0.7), (0.33, 0.24, 0.22), otter_head_color),
        # ほっぺのふくらみ（顔はほっぺの高さがいちばん広い）
        Part((-0.19, -0.08, 0.59), (0.2, 0.18, 0.14), otter_head_color),
        Part((0.19, -0.08, 0.59), (0.2, 0.18, 0.14), otter_head_color),
        # 口先（横から見ると前に出る）
        Part((0, -0.25, 0.61), (0.15, 0.12, 0.1), otter_head_color),
        # 耳（頭の上の角、ヘッドセットの帯の外）
        Part((-0.3, 0.05, 0.86), (0.07, 0.05, 0.065), FUR_DARK),
        Part((0.3, 0.05, 0.86), (0.07, 0.05, 0.065), FUR_DARK),
        # 体（短い）とおなか
        Part((0, 0.0, 0.22), (0.22, 0.19, 0.21), otter_body_color),
        # 腕: 向かって左は葉マイクを胸の前で持つ、右は横に下ろす
        Part((-0.14, -0.15, 0.31), (0.062, 0.062, 0.1), FUR,
             Matrix.Rotation(math.radians(40), 3, "Y") @ Matrix.Rotation(math.radians(-30), 3, "X")),
        Part((0.21, -0.04, 0.27), (0.058, 0.058, 0.1), FUR, Matrix.Rotation(math.radians(-28), 3, "Y")),
        # 足
        Part((-0.1, -0.07, 0.03), (0.07, 0.09, 0.035), FUR_DARK),
        Part((0.1, -0.07, 0.03), (0.07, 0.09, 0.035), FUR_DARK),
        # 大きなしっぽ（体の後ろから、向かって左へ反り上がる）
        Part((-0.22, 0.2, 0.14), (0.12, 0.23, 0.045), FUR_DARK,
             Matrix.Rotation(math.radians(-50), 3, "Z") @ Matrix.Rotation(math.radians(-40), 3, "X")),
    ]
    body = plush("OtterBody", parts, tris=9000)

    details = []
    eye_z = 0.68
    for s in (-1, 1):
        details += eye(body, 0.165 * s, eye_z, (0.05, 0.032, 0.058), f"E{s}", highlight=0.38)
    # 小さな鼻と、大きく開いた口
    details.append(on_surface(body, 0, 0.652, (0.032, 0.02, 0.022), H("4A2E1E"), 0.3, "Nose"))
    details += open_mouth(body, 0, 0.626, 0.16, 0.105, "O")
    # ひげ（ほっぺに3本ずつ）
    for s in (-1, 1):
        for k, dz in enumerate((0.02, -0.01, -0.04)):
            details.append(whisker(body, [(0.29 * s, 0.6 + dz), (0.33 * s, 0.603 + dz * 1.3), (0.37 * s, 0.606 + dz * 1.6)], f"Wh{s}{k}"))
    # 耳の中（少し明るい茶）
    for s in (-1, 1):
        details.append(solid(f"EarIn{s}", (0.3 * s, 0.004, 0.86), (0.036, 0.01, 0.034), H("B07850")))

    # ヘッドセット: 頭の上の帯（明るい茶）と、丸い葉のイヤーパッド（黄色い葉脈）
    band = []
    for i in range(25):
        a = math.radians(4 + i * 7.17)
        band.append((math.cos(a) * 0.4, 0.04, OTTER_PAD_Z + math.sin(a) * 0.33))
    details.append(tube("Band", band, 0.024, H("8F5E36")))
    for s in (-1, 1):
        details.append(round_pad(f"Pad{s}", (0.41 * s, 0.02, OTTER_PAD_Z), 0.115, 0.07, s))
    # マイクのアーム（向かって右のパッドから口の横へ）
    details.append(tube("Boom", [(0.44, -0.06, 0.58), (0.42, -0.22, 0.54), (0.32, -0.31, 0.54), (0.24, -0.33, 0.55)], 0.011, GRAY))
    details.append(solid("BoomMic", (0.22, -0.335, 0.552), (0.032, 0.03, 0.028), INK))

    # 葉マイク（向かって左の手で、胸の前に）
    details.append(rod("MicStick", (-0.12, -0.24, 0.3), (-0.11, -0.27, 0.4), 0.014, H("8F5E36")))
    details.append(leaf("MicLeaf", (-0.11, -0.28, 0.47), 0.13, 0.15, 0.04, Matrix.Rotation(math.radians(12), 3, "Y"), LEAF, GOLD, sharp=0.35))

    # 首ひも（両肩から）とバッジ（おなかの右寄り）
    hit, normal = front_surface(body, 0.03, 0.24)
    details.append(tube("Strap", [(-0.15, -0.1, 0.42), (-0.08, -0.17, 0.36), (0.0, hit.y - 0.008, 0.29), (0.03, hit.y - 0.008, 0.27)], 0.01, STRAP))
    details.append(tube("Strap2", [(0.15, -0.08, 0.42), (0.1, -0.16, 0.34), (0.05, hit.y - 0.008, 0.28)], 0.01, STRAP))
    details += badge("Badge", hit + normal * 0.012, normal)
    return nc.join([body] + details, "commentator_otter")


# ============================================================
# 解説カメ（ゲンさん）: 大きな丸い頭（下半分は明るい黄緑）、小さめの目に細い丸メガネ、甲羅は前からもふちが見える
# ============================================================

TURTLE_HEAD = Vector((0, 0.02, 0.64))
FACE_LIGHT = H("D3DC8C")
SHELL_DARK = H("3A8A36")
SHELL_LINE = H("D8D46A")


def turtle_head_color(p):
    m = face_mask(p, 0, 0.55, 0.3, 0.12)
    c = nc.lerp_color(SKIN, FACE_LIGHT, m)
    # 頭のてっぺんは少しこく
    c = nc.lerp_color(c, H("8DBA45"), nc.smoothstep(0.78, 0.9, p.z) * 0.45)
    return blush_at(p, 0.24, 0.585, 0.08, c)


def turtle_belly_color(p):
    if p.y > -0.05:
        return SKIN
    # おなかの板（横の筋）
    stripe = abs(((p.z - 0.05) % 0.085) - 0.0425) < 0.009
    m = face_mask(p, 0, 0.22, 0.16, 0.2, front=-0.05)
    return nc.lerp_color(SKIN, H("D2C27E") if stripe else H("EFE3A8"), m)


def shell_color(p):
    """甲羅: こい緑に、横に波打つ黄色い線が3本。下のふちと、前（体の脇）に見えるふちは黄色。"""
    d = p - Vector((0, 0.1, 0.25))
    if d.y < -0.12 or p.z < 0.085:
        return SHELL_RIM
    # 上ほど少し明るい
    c = nc.lerp_color(SHELL_DARK, SHELL, nc.smoothstep(0.1, 0.45, p.z) * 0.6)
    if d.y < 0.0:
        return c
    line = 0.0
    for z0 in (0.18, 0.3, 0.42):
        wave = p.z - z0 - 0.03 * math.sin(p.x * 11.0)
        line = max(line, 1.0 - nc.smoothstep(0.011, 0.02, abs(wave)))
    return nc.lerp_color(c, SHELL_LINE, line)


def make_turtle():
    parts = [
        # 頭: 体よりずっと広いドーム（資料の正面で 幅:高さ ≒ 1.4:1、下半分がいちばん広い）
        Part(TURTLE_HEAD, (0.37, 0.31, 0.25), turtle_head_color),
        Part((0, -0.02, 0.57), (0.36, 0.28, 0.14), turtle_head_color),
        Part((0, -0.02, 0.22), (0.18, 0.15, 0.2), turtle_belly_color),
        # 甲羅は大きく後ろへ張り出す（横から見ると体の倍の厚み）
        Part((0, 0.1, 0.24), (0.29, 0.24, 0.25), shell_color),
        # 甲羅の下のふち（黄色く少し張り出す）
        Part((0, 0.15, 0.1), (0.3, 0.22, 0.055), lambda p: SHELL_RIM if p.y > 0.0 else SKIN),
        Part((-0.17, -0.12, 0.27), (0.06, 0.06, 0.09), SKIN, Matrix.Rotation(math.radians(35), 3, "Y")),
        Part((0.17, -0.12, 0.27), (0.06, 0.06, 0.09), SKIN, Matrix.Rotation(math.radians(-25), 3, "Y")),
        Part((-0.09, -0.06, 0.035), (0.07, 0.09, 0.04), SKIN),
        Part((0.09, -0.06, 0.035), (0.07, 0.09, 0.04), SKIN),
        Part((0, 0.27, 0.08), (0.045, 0.06, 0.04), SKIN),
    ]
    body = plush("TurtleBody", parts, tris=9000)

    details = []
    eye_z = 0.645
    for s in (-1, 1):
        details += eye(body, 0.14 * s, eye_z, (0.05, 0.032, 0.066), f"E{s}", highlight=0.36, ink=H("2E2A14"))
        # まゆ（目のすぐ上の、うすい短い線）
        details.append(on_surface(body, 0.14 * s, eye_z + 0.1, (0.024, 0.01, 0.006), H("9DB84A"), 0.3, f"Brow{s}"))
    # 口（小さくにっこり）
    details += open_mouth(body, 0, 0.555, 0.12, 0.075, "T")

    # 丸メガネ（目をぐるりと囲む）
    for s in (-1, 1):
        hit, normal = front_surface(body, 0.14 * s, eye_z - 0.005)
        details.append(ring(f"Glass{s}", hit + normal * 0.03, 0.074, 0.0065, GLASSES, normal, segments=32, sides=6))
    hit, normal = front_surface(body, 0, eye_z)
    details.append(rod("Bridge", (-0.066, hit.y - 0.025, eye_z), (0.066, hit.y - 0.025, eye_z), 0.006, GLASSES))
    for s in (-1, 1):
        details.append(tube(f"Temple{s}", [(0.215 * s, -0.21, eye_z), (0.31 * s, -0.12, eye_z + 0.01), (0.35 * s, -0.01, eye_z)], 0.005, GLASSES))

    # イヤーセット（向かって右の頭の横）とマイク
    rot = Matrix.Rotation(math.radians(90), 3, "Z")
    details.append(solid("EarsetPad", (0.37, -0.03, 0.6), (0.065, 0.034, 0.065), EARSET, rot))
    details.append(solid("EarsetDot", (0.397, -0.03, 0.6), (0.03, 0.012, 0.03), H("B8956A"), rot))
    details.append(tube("Boom", [(0.38, -0.07, 0.57), (0.34, -0.2, 0.51), (0.22, -0.3, 0.5)], 0.009, GRAY))
    details.append(solid("BoomMic", (0.2, -0.305, 0.5), (0.026, 0.026, 0.024), INK))

    # ノート（向かって左の手で、少し開いて持つ）
    rot = Matrix.Rotation(math.radians(18), 3, "Z") @ Matrix.Rotation(math.radians(-8), 3, "X")
    c = Vector((-0.15, -0.21, 0.26))
    details.append(block("BookBack", c + rot @ Vector((0, 0.02, 0)), (0.17, 0.02, 0.21), BOOK_DARK, rot))
    details.append(block("BookPages", c + rot @ Vector((0.005, 0.0, 0.005)), (0.16, 0.035, 0.2), PANEL, rot))
    details.append(block("Book", c + rot @ Vector((0, -0.022, 0)), (0.17, 0.012, 0.21), BOOK, rot))
    details.append(leaf("BookLeaf", c + rot @ Vector((0.01, -0.03, 0.0)), 0.07, 0.1, 0.006,
                        rot @ Matrix.Rotation(math.radians(-25), 3, "Y"), LEAF, LEAF_LIGHT))
    for k in range(4):
        details.append(ring(f"BookRing{k}", c + rot @ Vector((-0.085, -0.005, -0.07 + k * 0.047)), 0.014, 0.003, GOLD,
                            rot @ Vector((0, 0, 1)), 12, 4))
    details.append(solid("Hand", (-0.11, -0.25, 0.25), (0.045, 0.04, 0.05), SKIN))

    # 首ひも（両肩から）とバッジ（胸の右）
    hit, normal = front_surface(body, 0.1, 0.26)
    details.append(tube("Strap", [(0.16, -0.06, 0.42), (0.13, -0.14, 0.34), (0.1, hit.y - 0.008, 0.3)], 0.008, H("6A4226")))
    details.append(tube("Strap2", [(-0.16, -0.06, 0.42), (-0.05, -0.17, 0.36), (0.08, hit.y - 0.008, 0.3)], 0.008, H("6A4226")))
    details += badge("Badge", hit + normal * 0.01, normal)
    return nc.join([body] + details, "commentator_turtle")


# ============================================================
# 実況席
# ============================================================

def make_booth():
    objs = []
    width, depth = 2.6, 1.5
    # 台（キャラが立つ）
    objs.append(block("Floor", (0, 0.15, BOOTH_STEP / 2), (width + 0.3, depth, BOOTH_STEP), WOOD_DARK))
    objs.append(block("FloorTop", (0, 0.15, BOOTH_STEP - 0.01), (width + 0.26, depth - 0.04, 0.02), WOOD))
    # 机
    z0 = BOOTH_STEP
    objs.append(block("Desk", (0, -0.38, z0 + DESK_HEIGHT / 2), (width, 0.5, DESK_HEIGHT), WOOD))
    objs.append(block("DeskTop", (0, -0.38, z0 + DESK_HEIGHT + 0.02), (width + 0.08, 0.58, 0.04), WOOD_LIGHT))
    # 正面の幕（クリーム地に、葉と青い波）
    front_y = -0.38 - 0.25 - 0.012
    objs.append(block("Panel", (0, front_y, z0 + DESK_HEIGHT * 0.5), (width - 0.16, 0.02, DESK_HEIGHT - 0.14), PANEL))
    objs.append(block("PanelTrim", (0, front_y - 0.004, z0 + DESK_HEIGHT - 0.1), (width - 0.16, 0.02, 0.05), LEAF))
    objs.append(leaf_pad("Emblem", (0, front_y - 0.02, z0 + DESK_HEIGHT * 0.45), (0.22, 0.02, 0.1),
                         Matrix.Rotation(math.radians(20), 3, "Y")))
    for s in (-1, 1):
        for k in range(3):
            x = s * (0.55 + k * 0.22)
            z = z0 + DESK_HEIGHT * 0.42 + math.sin(k * 1.8) * 0.03
            objs.append(block(f"Wave{s}{k}", (x, front_y - 0.012, z), (0.18, 0.012, 0.035), BADGE_BLUE,
                              Matrix.Rotation(math.radians(12 * (1 if k % 2 else -1)), 3, "Y")))
    # 机の上の小さなモニターとメモ
    objs.append(block("Monitor", (0, -0.3, z0 + DESK_HEIGHT + 0.14), (0.34, 0.04, 0.22), GRAY, Matrix.Rotation(math.radians(12), 3, "X")))
    objs.append(block("Screen", (0, -0.323, z0 + DESK_HEIGHT + 0.145), (0.3, 0.01, 0.18), BADGE_BLUE, Matrix.Rotation(math.radians(12), 3, "X")))
    objs.append(block("Memo", (0.75, -0.42, z0 + DESK_HEIGHT + 0.045), (0.24, 0.17, 0.01), PANEL, Matrix.Rotation(math.radians(8), 3, "Z")))

    # 屋根: 4本の柱と、大きな葉っぱの屋根
    roof_z = 2.35
    for sx in (-1, 1):
        for sy in (-1, 1):
            x, y = sx * (width / 2 + 0.05), 0.15 + sy * (depth / 2 - 0.08)
            objs.append(rod(f"Post{sx}{sy}", (x, y, BOOTH_STEP), (x, y, roof_z - 0.02), 0.045, WOOD_DARK))

    def roof_color(c, n):
        vein = abs(c.y - 0.15) < 0.04 or abs(abs(c.x) * 0.55 - (c.y - 0.15) - 0.1) % 0.55 < 0.035
        edge = nc.smoothstep(1.3, 1.65, abs(c.x)) * 0.5
        return nc.lerp_color(LEAF_LIGHT if vein and n.z > 0 else LEAF, LEAF_DARK, edge)
    roof = nc.ellipsoid("Roof", (0, 0.1, roof_z), (1.75, 1.05, 0.12), 48, 16)
    # 葉の先を少しとがらせ、ふちを下へ反らせる
    for v in roof.data.vertices:
        r = math.hypot(v.co.x / 1.75, (v.co.y - 0.1) / 1.05)
        v.co.z -= r * r * 0.22
        if v.co.x > 0:
            v.co.x *= 1.0 + 0.18 * max(0.0, 1 - abs(v.co.y - 0.1) / 0.6)
    nc.shade_smooth(roof)
    nc.paint(roof, roof_color)
    objs.append(roof)
    objs.append(rod("RoofStem", (-1.7, 0.1, roof_z - 0.08), (-2.0, 0.1, roof_z - 0.18), 0.035, LEAF_DARK))
    # 屋根の下の札（金のふちの名札）
    objs.append(block("Sign", (0, -0.6, roof_z - 0.3), (1.0, 0.04, 0.26), PANEL))
    objs.append(block("SignRim", (0, -0.585, roof_z - 0.3), (1.08, 0.03, 0.32), GOLD))
    for k in range(4):
        objs.append(block(f"SignWave{k}", (-0.3 + k * 0.2, -0.625, roof_z - 0.3 + (0.02 if k % 2 else -0.02)), (0.14, 0.01, 0.04), BADGE_BLUE))
    return nc.join(objs, "commentary_booth")


# ============================================================

# Unity 側（CommentatorBooth）と同じ、実況席の中でのキャラの位置（Blender 座標）。
# 正面（-Y）から見て、向かって左にカワウソ・右にカメ（資料の並び）
# キャラは机の後ろの低い踏み台に立つ（カメは背が低いので少し高く）
OTTER_AT = (-0.6, -0.02, BOOTH_STEP + 0.18)
TURTLE_AT = (0.6, -0.02, BOOTH_STEP + 0.23)


def render_previews(objs):
    os.makedirs(PREVIEW_DIR, exist_ok=True)
    mat = nc.vertex_color_material(roughness=0.8)
    for o in objs.values():
        o.data.materials.clear()
        o.data.materials.append(mat)
    cam = nc.setup_preview_scene((1000, 800))
    scene = bpy.context.scene
    otter, turtle, booth = objs["otter"], objs["turtle"], objs["booth"]
    # 1) キャラ単体（正面・斜め・横・後ろ）
    for o in (booth, turtle):
        o.hide_render = True
    nc.render_views(cam, otter, os.path.join(PREVIEW_DIR, "otter"), [("front", 0, 8), ("q", 35, 12), ("side", 90, 5), ("back", 180, 8)], 3.6, look_z=0.5)
    otter.hide_render, turtle.hide_render = True, False
    nc.render_views(cam, turtle, os.path.join(PREVIEW_DIR, "turtle"), [("front", 0, 8), ("q", 35, 12), ("side", 90, 5), ("back", 180, 8)], 3.4, look_z=0.45)
    # 2) 実況席に並べる
    otter.hide_render = booth.hide_render = False
    otter.location = OTTER_AT
    turtle.location = TURTLE_AT
    scene.render.resolution_x, scene.render.resolution_y = 1400, 900
    nc.render_views(cam, booth, os.path.join(PREVIEW_DIR, "booth"), [("front", 0, 10), ("q", -30, 18)], 9.0, look_z=1.1)
    otter.location = turtle.location = (0, 0, 0)


def main():
    a = nc.args()
    preview = "--preview" in a
    export = "--no-export" not in a
    nc.reset()
    built = {}
    for key, fn in (("otter", make_otter), ("turtle", make_turtle), ("booth", make_booth)):
        before = set(bpy.data.objects)
        obj = fn()
        for o in set(bpy.data.objects) - before:
            if o != obj:
                bpy.data.objects.remove(o)
        name = {"otter": "commentator_otter", "turtle": "commentator_turtle", "booth": "commentary_booth"}[key]
        obj.name = obj.data.name = f"env_{name}"
        print(f"[commentators] {name} tris={nc.triangle_count(obj)}")
        if export:
            nc.export_fbx(os.path.join(OUT_DIR, f"env_{name}.fbx"), [obj])
        built[key] = obj
    if preview:
        render_previews(built)


if __name__ == "__main__":
    main()
