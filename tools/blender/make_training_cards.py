"""
育成（ならし）画面のカードに載せるサムネイル（train_<id>.png）を Blender で描く。

アカネ（chr_akane.fbx）と葉の舟（chr_boat.fbx）、背景の小物（env_*.fbx）を小さな箱庭に並べ、
ならしごとの場面（朝露・日向・風・小川・激流・渦・石の間・ぶつかり稽古・葉脈炉・休養）を Eevee で撮る。
撮った絵は 2 倍の大きさで描いてから縮め、光のにじみ（ブルーム）・周辺減光・角丸の透明を足して保存する。

出力: Assets/NagaRace/Art/Textures/UI/Training/train_<id>.png（384×256）
Unity 側は UiArtImporter が Sprite として読み込み、UiArtSetup が UiArt.asset の「ならしの絵」に登録する。

使い方:
  blender -b --factory-startup --python Tools/blender/make_training_cards.py -- [id ...]
  （id を省くと全部。例: -- dew_bath rapid）
"""

import math
import os
import random
import sys
import tempfile

import bmesh
import bpy
import numpy as np
from mathutils import Euler, Vector

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
import naga_common as nc  # noqa: E402

ART = os.path.join(nc.PROJECT, "Assets", "NagaRace", "Art")
CHAR_DIR = os.path.join(ART, "Models", "Characters")
ENV_DIR = os.path.join(ART, "Models", "Environment")
FACE_DIR = os.path.join(ART, "Textures", "Faces")
OUT_DIR = os.path.join(ART, "Textures", "UI", "Training")

WIDTH, HEIGHT = 384, 256
SUPER = 2  # 2 倍で描いて縮める（輪郭をなめらかにする）
CORNER = 18  # 角丸の半径（出力 px）

# 表情アトラス（4×4）のマス: 1 にっこり / 2 きらきら / 3 きりっ / 4 歯を食いしばる / 5 びっくり
# 6 >< / 7 ぐるぐる / 8 大よろこび / 9 真剣 / 12 すやすや
FACE_SMILE, FACE_SPARKLE, FACE_DETERMINED, FACE_STRAIN, FACE_SURPRISED = 1, 2, 3, 4, 5
FACE_SQUINT, FACE_DIZZY, FACE_JOY, FACE_FOCUS, FACE_SLEEP = 6, 7, 8, 9, 12


# ------------------------------------------------------------
# 材質
# ------------------------------------------------------------

def principled(name, color, roughness=0.5, emission=None, strength=0.0, alpha=1.0, transmission=0.0, ior=1.45, sss=0.0):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Base Color"].default_value = (*srgb_to_linear(color), 1)
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["IOR"].default_value = ior
    if transmission > 0:
        bsdf.inputs["Transmission Weight"].default_value = transmission
    if sss > 0:
        bsdf.inputs["Subsurface Weight"].default_value = sss
    if emission is not None:
        bsdf.inputs["Emission Color"].default_value = (*srgb_to_linear(emission), 1)
        bsdf.inputs["Emission Strength"].default_value = strength
    if alpha < 1.0:
        bsdf.inputs["Alpha"].default_value = alpha
        mat.surface_render_method = "BLENDED"
    return mat


def emissive(name, color, strength, alpha=1.0):
    """光るだけの材質（光の筋・火の粉など）。alpha < 1 で透ける。"""
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    em = nt.nodes.new("ShaderNodeEmission")
    em.inputs["Color"].default_value = (*srgb_to_linear(color), 1)
    em.inputs["Strength"].default_value = strength
    if alpha < 1.0:
        tr = nt.nodes.new("ShaderNodeBsdfTransparent")
        mix = nt.nodes.new("ShaderNodeMixShader")
        mix.inputs["Fac"].default_value = alpha
        nt.links.new(tr.outputs[0], mix.inputs[1])
        nt.links.new(em.outputs[0], mix.inputs[2])
        nt.links.new(mix.outputs[0], out.inputs["Surface"])
        mat.surface_render_method = "BLENDED"
    else:
        nt.links.new(em.outputs[0], out.inputs["Surface"])
    return mat


def radial_glow(name, color, strength, power=2.0):
    """円盤の中心ほど明るく、縁で透明になる光（太陽のかさ・炉の光）。円盤は Generated 座標 0〜1。"""
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    tc = nt.nodes.new("ShaderNodeTexCoord")
    grad = nt.nodes.new("ShaderNodeTexGradient")
    grad.gradient_type = "SPHERICAL"
    mapping = nt.nodes.new("ShaderNodeMapping")
    mapping.inputs["Location"].default_value = (-0.5, -0.5, 0)
    mapping.inputs["Scale"].default_value = (1, 1, 1)
    # Generated（0〜1）→ 中心が 0 になるように -0.5 ずらし、半径 0.5 で 0 になるよう 2 倍
    scale = nt.nodes.new("ShaderNodeVectorMath")
    scale.operation = "SCALE"
    scale.inputs["Scale"].default_value = 2.0
    nt.links.new(tc.outputs["Generated"], mapping.inputs["Vector"])
    nt.links.new(mapping.outputs["Vector"], scale.inputs[0])
    nt.links.new(scale.outputs["Vector"], grad.inputs["Vector"])
    pw = nt.nodes.new("ShaderNodeMath")
    pw.operation = "POWER"
    pw.inputs[1].default_value = power
    nt.links.new(grad.outputs["Fac"], pw.inputs[0])
    em = nt.nodes.new("ShaderNodeEmission")
    em.inputs["Color"].default_value = (*srgb_to_linear(color), 1)
    em.inputs["Strength"].default_value = strength
    tr = nt.nodes.new("ShaderNodeBsdfTransparent")
    mix = nt.nodes.new("ShaderNodeMixShader")
    nt.links.new(pw.outputs[0], mix.inputs["Fac"])
    nt.links.new(tr.outputs[0], mix.inputs[1])
    nt.links.new(em.outputs[0], mix.inputs[2])
    nt.links.new(mix.outputs[0], out.inputs["Surface"])
    mat.surface_render_method = "BLENDED"
    return mat


def texture_mat(name, path, roughness=0.45, sss=0.12):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes["Principled BSDF"]
    tex = nt.nodes.new("ShaderNodeTexImage")
    # 透明度の欄は Unity 側のマスク（葉と体の塗り分け）なので、色だけを使う
    tex.image = bpy.data.images.load(path, check_existing=False)
    tex.image.alpha_mode = "NONE"
    tex.image.colorspace_settings.name = "sRGB"
    uv = nt.nodes.new("ShaderNodeUVMap")
    uv.uv_map = "UV"
    nt.links.new(uv.outputs["UV"], tex.inputs["Vector"])
    nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Subsurface Weight"].default_value = sss
    bsdf.inputs["Coat Weight"].default_value = 0.1
    return mat


def dew_material():
    """露の玉: 透けて光る水玉（Eevee の屈折は重いので、半透明＋強いつやで見せる）。"""
    mat = principled("Dew", "#e4fcff", roughness=0.02, alpha=0.7, emission="#f0ffff", strength=0.6)
    bsdf = mat.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Coat Weight"].default_value = 1.0
    bsdf.inputs["Specular IOR Level"].default_value = 1.0
    return mat


def vertex_color_mat(name="EnvVC", roughness=0.6, sss=0.0):
    return nc.vertex_color_material(name, roughness=roughness, sss=sss)


def water_material(name, shallow, deep, foam="#ffffff", bump=0.25, ripple_scale=6.0, stretch=1.0, roughness=0.05):
    """川の水: ノイズで浅瀬と深みの色をまだらにし、頂点の Foam 属性（白）で泡を混ぜる。"""
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes["Principled BSDF"]
    tc = nt.nodes.new("ShaderNodeTexCoord")
    mapping = nt.nodes.new("ShaderNodeMapping")
    mapping.inputs["Scale"].default_value = (1.0, 1.0 / stretch, 1.0)
    nt.links.new(tc.outputs["Object"], mapping.inputs["Vector"])
    noise = nt.nodes.new("ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = 0.35
    noise.inputs["Detail"].default_value = 3.0
    nt.links.new(mapping.outputs["Vector"], noise.inputs["Vector"])
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position = 0.35
    ramp.color_ramp.elements[0].color = (*srgb_to_linear(deep), 1)
    ramp.color_ramp.elements[1].position = 0.65
    ramp.color_ramp.elements[1].color = (*srgb_to_linear(shallow), 1)
    nt.links.new(noise.outputs["Fac"], ramp.inputs["Fac"])
    foam_attr = nt.nodes.new("ShaderNodeVertexColor")
    foam_attr.layer_name = "Foam"
    mix = nt.nodes.new("ShaderNodeMix")
    mix.data_type = "RGBA"
    nt.links.new(foam_attr.outputs["Color"], mix.inputs["Factor"])
    nt.links.new(ramp.outputs["Color"], mix.inputs["A"])
    mix.inputs["B"].default_value = (*srgb_to_linear(foam), 1)
    nt.links.new(mix.outputs["Result"], bsdf.inputs["Base Color"])
    # 泡のところはつや消し
    rough = nt.nodes.new("ShaderNodeMapRange")
    rough.inputs["To Min"].default_value = roughness
    rough.inputs["To Max"].default_value = 0.7
    sep = nt.nodes.new("ShaderNodeSeparateColor")
    nt.links.new(foam_attr.outputs["Color"], sep.inputs["Color"])
    nt.links.new(sep.outputs[0], rough.inputs["Value"])
    nt.links.new(rough.outputs["Result"], bsdf.inputs["Roughness"])
    # さざなみ
    ripple = nt.nodes.new("ShaderNodeTexNoise")
    ripple.inputs["Scale"].default_value = ripple_scale
    ripple.inputs["Detail"].default_value = 2.0
    nt.links.new(mapping.outputs["Vector"], ripple.inputs["Vector"])
    b = nt.nodes.new("ShaderNodeBump")
    b.inputs["Strength"].default_value = bump
    nt.links.new(ripple.outputs["Fac"], b.inputs["Height"])
    nt.links.new(b.outputs["Normal"], bsdf.inputs["Normal"])
    bsdf.inputs["IOR"].default_value = 1.33
    bsdf.inputs["Specular IOR Level"].default_value = 0.6
    return mat


def srgb_to_linear(c):
    if isinstance(c, str):
        c = nc.hex_color(c)
    return tuple((x / 12.92) if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c[:3])


# ------------------------------------------------------------
# 場面の部品
# ------------------------------------------------------------

def setup_scene(zenith, horizon, sun_color="#fff2dc", sun_energy=3.5, sun_rot=(50, 0, 150), world_strength=1.0, ground_glow=None):
    nc.reset()
    scene = bpy.context.scene
    for engine in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT"):
        try:
            scene.render.engine = engine
            break
        except TypeError:
            continue
    scene.render.resolution_x = WIDTH * SUPER
    scene.render.resolution_y = HEIGHT * SUPER
    scene.render.film_transparent = False
    scene.view_settings.view_transform = "Standard"
    scene.view_settings.look = "None"
    scene.view_settings.exposure = -0.35
    eevee = scene.eevee
    eevee.taa_render_samples = 48
    if hasattr(eevee, "use_raytracing"):
        eevee.use_raytracing = True
    if hasattr(eevee, "use_shadows"):
        eevee.use_shadows = True

    # 空: 視線の上下で地平線の色 → 天頂の色
    world = bpy.data.worlds.new("Sky")
    world.use_nodes = True
    nt = world.node_tree
    bg = nt.nodes["Background"]
    tc = nt.nodes.new("ShaderNodeTexCoord")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(tc.outputs["Generated"], sep.inputs[0])
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position = 0.0
    ramp.color_ramp.elements[0].color = (*srgb_to_linear(ground_glow or horizon), 1)
    ramp.color_ramp.elements[1].position = 0.55
    ramp.color_ramp.elements[1].color = (*srgb_to_linear(zenith), 1)
    mid = ramp.color_ramp.elements.new(0.06)
    mid.color = (*srgb_to_linear(horizon), 1)
    mr = nt.nodes.new("ShaderNodeMapRange")
    mr.inputs["From Min"].default_value = -0.2
    mr.inputs["From Max"].default_value = 1.0
    nt.links.new(sep.outputs["Z"], mr.inputs["Value"])
    nt.links.new(mr.outputs["Result"], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], bg.inputs["Color"])
    bg.inputs["Strength"].default_value = world_strength
    scene.world = world

    sun = bpy.data.lights.new("Sun", "SUN")
    sun.energy = sun_energy
    sun.color = srgb_to_linear(sun_color)
    sun.angle = math.radians(8)
    sun_obj = nc.link(bpy.data.objects.new("Sun", sun))
    sun_obj.rotation_euler = Euler([math.radians(a) for a in sun_rot])
    return scene


def point_light(loc, color, energy, radius=0.2):
    light = bpy.data.lights.new("Point", "POINT")
    light.energy = energy
    light.color = srgb_to_linear(color)
    light.shadow_soft_size = radius
    obj = nc.link(bpy.data.objects.new("Point", light))
    obj.location = loc
    return obj


def camera(loc, target, lens=40.0, fstop=2.0, focus=None):
    scene = bpy.context.scene
    cam = bpy.data.cameras.new("Cam")
    cam.lens = lens
    cam.sensor_width = 36
    obj = nc.link(bpy.data.objects.new("Cam", cam))
    obj.location = loc
    obj.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    focus_point = Vector(focus if focus is not None else target)
    cam.dof.use_dof = fstop > 0
    cam.dof.focus_distance = (focus_point - Vector(loc)).length
    cam.dof.aperture_fstop = max(fstop, 0.1)
    scene.camera = obj
    return obj


_templates = {}


def import_fbx(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    return [o for o in bpy.data.objects if o not in before]


def wrap(name, objs, loc=(0, 0, 0), rot=(0, 0, 0), scale=1.0):
    """読み込んだ部品を空のオブジェクトにぶら下げ、まとめて動かせるようにする。"""
    root = nc.link(bpy.data.objects.new(name, None))
    for o in objs:
        if o.parent is None:
            o.parent = root
    root.location = loc
    root.rotation_euler = Euler([math.radians(a) for a in rot])
    root.scale = (scale, scale, scale)
    return root


def prop(name, loc=(0, 0, 0), rot_z=0.0, scale=1.0, tilt=(0, 0), tint=None):
    """env_<name>.fbx（頂点カラー）を置く。2 回目からは形を共有して複製する。"""
    if name not in _templates:
        objs = import_fbx(os.path.join(ENV_DIR, f"env_{name}.fbx"))
        mesh = next(o for o in objs if o.type == "MESH")
        mesh.data.materials.clear()
        mesh.data.materials.append(vertex_color_mat())
        for o in objs:
            bpy.context.scene.collection.objects.unlink(o)
        _templates[name] = mesh
    obj = _templates[name].copy()
    nc.link(obj)
    if tint is not None:
        obj.data = obj.data.copy()
        obj.data.materials.clear()
        obj.data.materials.append(principled(f"{name}_tint", tint, roughness=0.7))
    return wrap(f"{name}_root", [obj], loc, (tilt[0], tilt[1], rot_z), scale)


def character(chr_id, face_cell, with_boat=True, loc=(0, 0, 0), rot=(0, 0, 0), scale=1.0):
    """キャラ（と舟）。舟に乗せる位置はレース（RacerView）と同じ: 高さ 0.16・後ろへ 0.1・0.82 倍。"""
    objs = import_fbx(os.path.join(CHAR_DIR, f"chr_{chr_id}.fbx"))
    face = next((o for o in objs if o.type == "MESH" and o.name.startswith("Face")), None)
    if face is not None:
        face.data.materials.clear()
        face.data.materials.append(nc.face_material(os.path.join(FACE_DIR, f"face_{chr_id}.png"), cell=face_cell, name=f"Face_{chr_id}"))
    body = next((o for o in objs if o.type == "MESH" and o.name.startswith("Body")), None)
    if body is not None:
        # FBX から戻した材質は透明度と法線にも同じ絵がつながって消えてしまうので、色だけの材質に作り直す
        body.data.materials.clear()
        body.data.materials.append(texture_mat(f"Body_{chr_id}", os.path.join(CHAR_DIR, f"tex_{chr_id}.png")))
    arm = next(o for o in objs if o.type == "ARMATURE")
    parts = []
    if with_boat:
        boat_objs = import_fbx(os.path.join(CHAR_DIR, "chr_boat.fbx"))
        boat = next(o for o in boat_objs if o.type == "MESH")
        boat.data.materials.clear()
        boat.data.materials.append(vertex_color_mat("BoatVC", roughness=0.45, sss=0.05))
        boat_root = wrap("boat_root", boat_objs, (0, 0, -0.04))
        arm_root = wrap("arm_root", [arm], (0, -0.1, 0.16), (0, 0, 0), 0.82)
        parts = [boat_root, arm_root]
    else:
        parts = [wrap("arm_root", [arm])]
    return wrap(f"rider_{chr_id}", parts, loc, rot, scale)


def water_plane(name, size, segments, material, height_fn=None, foam_fn=None, z=0.0):
    bm = bmesh.new()
    bmesh.ops.create_grid(bm, x_segments=segments, y_segments=segments, size=size * 0.5)
    obj = nc.from_bmesh(name, bm)
    obj.location.z = z
    if height_fn is not None:
        for v in obj.data.vertices:
            v.co.z = height_fn(v.co.x, v.co.y)
        obj.data.update()
    nc.paint(obj, lambda co, n: (foam_fn(co.x, co.y, co.z),) * 3 if foam_fn else (0, 0, 0), name="Foam")
    nc.shade_smooth(obj)
    obj.data.materials.append(material)
    return obj


def ground_plane(name, color, z=-0.4, size=80):
    g = nc.box(name, (0, 0, z), (size, size, 0.02))
    g.data.materials.append(principled(name + "Mat", color, roughness=0.9))
    return g


def disc(name, loc, radius, material, facing=None):
    """カメラの方を向いた円盤（光のかさなど）。"""
    bm = bmesh.new()
    bmesh.ops.create_circle(bm, cap_ends=True, radius=radius, segments=48)
    obj = nc.from_bmesh(name, bm)
    # Generated 座標が 0〜1 に収まるよう、形は原点中心のまま置く
    obj.location = loc
    if facing is not None:
        obj.rotation_euler = (Vector(facing) - Vector(loc)).to_track_quat("Z", "Y").to_euler()
    obj.data.materials.append(material)
    return obj


def sphere(name, loc, radius, material, squash=(1, 1, 1), segments=16):
    obj = nc.ellipsoid(name, loc, (radius * squash[0], radius * squash[1], radius * squash[2]), segments=segments, rings=max(6, segments // 2))
    nc.shade_smooth(obj)
    obj.data.materials.append(material)
    return obj


def scatter_copies(template, count, rng, fn):
    """template を count 個複製し、fn(i) -> (loc, rot, scale) で置く。"""
    out = []
    for i in range(count):
        o = template.copy()
        nc.link(o)
        loc, rot, sc = fn(i)
        o.location = loc
        o.rotation_euler = rot
        o.scale = sc
        out.append(o)
    bpy.data.objects.remove(template) if template.users_collection else None
    return out


def petals(count, rng, box_min, box_max, color="#ffc2d4", size=0.06):
    """舞い散る花びら。"""
    template = nc.ellipsoid("Petal", (0, 0, 0), (size, size * 0.7, size * 0.12), segments=10, rings=6)
    template.data.materials.append(principled("PetalMat", color, roughness=0.5, sss=0.3))

    def place(i):
        loc = tuple(rng.uniform(box_min[k], box_max[k]) for k in range(3))
        rot = Euler((rng.uniform(0, 6.28), rng.uniform(0, 6.28), rng.uniform(0, 6.28)))
        s = rng.uniform(0.7, 1.3)
        return loc, rot, (s, s, s)

    return scatter_copies(template, count, rng, place)


def tube(name, points, radius, material, taper=True):
    """点列をなめらかにつないだ細い管（風の筋・光の筋）。"""
    curve = bpy.data.curves.new(name, "CURVE")
    curve.dimensions = "3D"
    curve.bevel_depth = radius
    curve.bevel_resolution = 3
    curve.resolution_u = 12
    spline = curve.splines.new("BEZIER")
    spline.bezier_points.add(len(points) - 1)
    for i, p in enumerate(points):
        bp = spline.bezier_points[i]
        bp.co = p
        bp.handle_left_type = bp.handle_right_type = "AUTO"
        if taper:
            t = i / (len(points) - 1)
            bp.radius = math.sin(math.pi * t) ** 0.7 + 0.02
    obj = nc.link(bpy.data.objects.new(name, curve))
    curve.materials.append(material)
    return obj


def splash(rng, center, count, spread, height, material, size=(0.03, 0.08)):
    """しぶき（小さな水玉）。"""
    template = nc.ellipsoid("Drop", (0, 0, 0), (1, 1, 1), segments=10, rings=6)
    nc.shade_smooth(template)
    template.data.materials.append(material)

    def place(i):
        a = rng.uniform(0, 6.28)
        r = rng.uniform(0.2, 1.0) * spread
        z = center[2] + rng.uniform(0.05, 1.0) * height * (1.0 - 0.5 * r / spread)
        s = rng.uniform(*size)
        return (center[0] + math.cos(a) * r, center[1] + math.sin(a) * r * 0.6, z), Euler((0, 0, 0)), (s, s, s * 1.2)

    return scatter_copies(template, count, rng, place)


def foam_blobs(rng, count, area_fn, material, size=(0.12, 0.35)):
    """白く盛り上がる泡のかたまり。"""
    template = nc.ellipsoid("Foam", (0, 0, 0), (1, 1, 0.45), segments=14, rings=8)
    nc.shade_smooth(template)
    template.data.materials.append(material)

    def place(i):
        x, y, z = area_fn(rng)
        s = rng.uniform(*size)
        return (x, y, z), Euler((0, 0, rng.uniform(0, 6.28))), (s * rng.uniform(1, 1.6), s, s)

    return scatter_copies(template, count, rng, place)


def treeline(rng, y, x_range, z=0.0, kinds=("tree_cherry_0", "tree_cherry_1", "tree_round_0", "tree_cherry_2"), step=2.6, scale=(1.0, 1.4)):
    x = x_range[0]
    i = 0
    while x < x_range[1]:
        kind = kinds[i % len(kinds)]
        prop(kind, (x, y + rng.uniform(-1.0, 1.0), z), rng.uniform(0, 360), rng.uniform(*scale))
        x += step * rng.uniform(0.8, 1.2)
        i += 1


def bank(y, z=0.05, color="#7cc46a", depth=30.0, width=80.0):
    """岸の草地。"""
    g = nc.box("Bank", (0, y + (depth * 0.5 if y > 0 else -depth * 0.5), z - 0.2), (width, depth, 0.4))
    g.data.materials.append(principled("BankMat", color, roughness=0.95))
    # 水際がまっすぐな線に見えないよう、茂み・花・石を並べる
    rng = random.Random(int(y * 10) + 7)
    x = -width * 0.25
    i = 0
    while x < width * 0.25:
        kind = ("bush_0", "flowers_0", "rock_flat_0", "bush_1", "flowers_2", "reeds_0")[i % 6]
        prop(kind, (x, y + rng.uniform(-0.2, 0.6), z), rng.uniform(0, 360), rng.uniform(0.7, 1.1))
        x += rng.uniform(0.9, 1.6)
        i += 1
    return g


# ------------------------------------------------------------
# ならしごとの場面
# ------------------------------------------------------------

def card_dew_bath(rng):
    """朝露浴: 朝の光、睡蓮の葉にのった露の玉、アカネにも露。"""
    setup_scene("#b8e6f2", "#f4f7e4", sun_color="#fff6e0", sun_energy=3.0, sun_rot=(40, 0, 200), world_strength=1.2)
    water_plane("Water", 40, 60, water_material("WaterMat", "#7fe0d4", "#2fa9b5", bump=0.12))
    bank(7.0, color="#8fd17a")
    treeline(rng, 9.5, (-14, 14), kinds=("bush_0", "tree_round_0", "bush_1", "tree_cherry_0"), step=2.2)
    character("akane", FACE_SMILE, loc=(0, 0, 0), rot=(0, 0, 200))
    for i, (x, y, s) in enumerate([(-1.3, 0.9, 0.45), (1.4, 0.6, 0.4), (-1.1, -1.0, 0.35), (1.2, -1.1, 0.45), (-2.2, 2.4, 0.5), (2.3, 2.6, 0.45)]):
        prop(f"lilypad_{i % 3}", (x, y, 0.02), rng.uniform(0, 360), s)
    glass = dew_material()
    # 葉っぱの上の露（大小）
    drops = [(-1.0, -1.05, 0.08, 0.11), (-1.25, -0.85, 0.08, 0.07), (1.1, -1.15, 0.08, 0.12), (1.35, -0.95, 0.08, 0.07),
             (1.35, 0.55, 0.08, 0.09), (-1.25, 0.9, 0.08, 0.1), (0.3, -0.2, 0.85, 0.06), (-0.3, -0.15, 0.8, 0.05), (0.45, -0.85, 0.36, 0.06)]
    for i, (x, y, z, r) in enumerate(drops):
        sphere(f"Dew{i}", (x, y, z + r * 0.6), r, glass, squash=(1, 1, 0.8))
    # 空中のきらめき
    sparkle = emissive("Sparkle", "#ffffff", 8.0)
    for i in range(14):
        sphere(f"Spark{i}", (rng.uniform(-2.5, 2.5), rng.uniform(-1, 3), rng.uniform(0.5, 2.0)), rng.uniform(0.012, 0.025), sparkle, segments=8)
    # 朝もや
    disc("Mist", (0, 6.5, 1.2), 7.0, radial_glow("MistMat", "#fffbe8", 1.2, power=1.5), facing=(0, 0, 1.2))
    camera((1.6, -3.6, 1.9), (0, 0, 0.45), lens=46, fstop=1.2)


def card_sun(rng):
    """日向ならし: 夕日のような暖かい光をたっぷり浴びる。"""
    setup_scene("#ffd27a", "#ffefc2", sun_color="#ffd08a", sun_energy=5.0, sun_rot=(70, 0, 180), world_strength=1.1, ground_glow="#ffe6a8")
    water_plane("Water", 40, 60, water_material("WaterMat", "#ffd486", "#4cb8b8", bump=0.18))
    bank(9.0, color="#b8cf62")
    treeline(rng, 11.5, (-16, 16), kinds=("tree_cherry_0", "tree_round_autumn", "tree_cherry_1"), step=2.8)
    character("akane", FACE_JOY, loc=(0, 0, 0), rot=(0, 0, 165))
    # 太陽と光のかさ
    sun_pos = Vector((0.6, 14, 3.4))
    disc("SunDisc", sun_pos, 1.4, emissive("SunMat", "#fff7d6", 12.0), facing=(0, 0, 1))
    disc("SunHalo", sun_pos + Vector((0, -0.5, 0)), 7.5, radial_glow("HaloMat", "#ffd27a", 3.0, power=2.2), facing=(0, 0, 1))
    # 光の筋（太陽からアカネへ）
    ray = emissive("Ray", "#fff0b8", 2.5, alpha=0.18)
    for i in range(6):
        a = -0.6 + i * 0.24
        tube(f"Ray{i}", [sun_pos, sun_pos.lerp(Vector((math.sin(a) * 3, 0.5, 0.4)), 0.5), Vector((math.sin(a) * 4, -1.5, 0.2))], 0.25, ray)
    sparkle = emissive("Sparkle", "#fff3c0", 10.0)
    for i in range(18):
        sphere(f"Glint{i}", (rng.uniform(-3, 3), rng.uniform(0.5, 6), 0.03), rng.uniform(0.02, 0.05), sparkle, squash=(2, 0.6, 0.3), segments=8)
    point_light((0.5, -1.8, 1.6), "#ffd590", 150, 0.8)
    camera((-0.8, -3.4, 1.4), (0, 0.3, 0.7), lens=44, fstop=1.6)


def card_wind(rng):
    """風ならし: 吹き抜ける風の筋と花びら、少し傾いて踏んばる。"""
    setup_scene("#6cc6f0", "#e0f4fb", sun_energy=3.6, sun_rot=(50, 0, 120), world_strength=1.2)
    water_plane("Water", 40, 60, water_material("WaterMat", "#76d9d6", "#2a9fbe", bump=0.35, ripple_scale=9, stretch=0.4))
    bank(8.0, color="#86cc6c")
    treeline(rng, 10.5, (-16, 16), kinds=("tree_cherry_1", "tree_cherry_0", "tree_round_1"), step=2.4)
    for x in (-3.5, -2.6, 3.0):
        prop("reeds_0", (x, 3.5, 0.0), rng.uniform(0, 360), 1.0, tilt=(0, -18))
    character("akane", FACE_SQUINT, loc=(0, 0, 0), rot=(0, 14, 210))
    wind = emissive("Wind", "#ffffff", 3.0, alpha=0.7)
    lanes = [(0.9, 1.45), (1.4, 1.05), (0.6, 1.9), (-0.9, 0.25), (1.8, 0.6), (-0.6, 0.45), (2.2, 1.6)]
    for i, (y, z) in enumerate(lanes):
        x0 = rng.uniform(-4.8, -3.6)
        curl = rng.uniform(0.15, 0.3)
        pts = [Vector((x0 + t * 1.25, y, z + math.sin(t * 1.3 + i) * 0.15)) for t in range(6)]
        if i % 2 == 0:
            # 先がくるっと巻く
            end = pts[-1]
            pts += [end + Vector((curl, 0, curl)), end + Vector((0, 0, curl * 2)), end + Vector((-curl, 0, curl))]
        tube(f"Wind{i}", pts, rng.uniform(0.006, 0.011), wind)
    petals(70, rng, (-3.0, -1.6, 0.2), (3.0, 2.5, 2.0), size=0.07)
    camera((0.4, -3.8, 1.6), (0, 0, 0.6), lens=44, fstop=1.4)


def card_stream(rng):
    """小川流し: 岸と小石にはさまれた細い流れを下る。"""
    setup_scene("#8fd6f2", "#f2f7e6", sun_energy=3.8, sun_rot=(45, 0, 160), world_strength=1.1)

    def foam(x, y, z):
        streak = nc.noise3((x * 0.6, y * 4.0, 0), 1.0)
        edge = nc.smoothstep(1.5, 2.1, abs(x))
        return nc.clamp01(nc.smoothstep(0.62, 0.8, streak) * 0.6 + edge * 0.7)

    water_plane("Water", 40, 120, water_material("WaterMat", "#62e0d2", "#1fa3b6", bump=0.3, ripple_scale=7, stretch=3.0), foam_fn=foam)
    for side in (-1, 1):
        b = nc.box("Bank", (side * 12.3, 0, -0.05), (20, 60, 0.5))
        b.data.materials.append(principled("BankMat", "#7fc768", roughness=0.95))
        for i in range(10):
            prop(f"rock_flat_{i % 2}", (side * rng.uniform(2.0, 2.6), rng.uniform(-6, 12), 0.0), rng.uniform(0, 360), rng.uniform(0.35, 0.6))
        for i in range(4):
            prop(f"flowers_{i % 4}", (side * rng.uniform(3, 4.5), rng.uniform(-2, 10), 0.2), rng.uniform(0, 360), 1.0)
        prop("tree_cherry_0" if side < 0 else "tree_cherry_2", (side * 4.5, 6, 0.2), rng.uniform(0, 360), 1.4)
        prop("bush_0", (side * 3.6, 1.0, 0.2), rng.uniform(0, 360), 0.9)
    treeline(rng, 16, (-14, 14), z=0.2, step=2.4)
    character("akane", FACE_SPARKLE, loc=(0.2, 0, 0), rot=(0, 0, 160))
    sphere_mat = principled("Pebble", "#c8c2b4", roughness=0.8)
    for i in range(6):
        sphere(f"Pebble{i}", (rng.uniform(-1.6, 1.6), rng.uniform(2, 6), 0.0), rng.uniform(0.08, 0.14), sphere_mat, squash=(1.3, 1, 0.5))
    petals(14, rng, (-2.5, -2, 0.05), (2.5, 6, 0.06))
    camera((1.0, -3.6, 1.7), (0.1, 0.8, 0.45), lens=40, fstop=1.8)


def card_rapid(rng):
    """激流ならし: 白く砕ける激流をつっこむ。"""
    setup_scene("#7cc8ee", "#e8f6fb", sun_energy=4.0, sun_rot=(55, 0, 140), world_strength=1.15)

    def height(x, y):
        return 0.22 * math.sin(y * 1.6 + x * 0.5) + 0.12 * (nc.noise3((x * 0.8, y * 0.8, 0)) - 0.5) * 2

    def foam(x, y, z):
        n = nc.noise3((x * 1.2, y * 1.2, 3.0))
        return nc.clamp01(nc.smoothstep(0.05, 0.25, z) * 0.8 + nc.smoothstep(0.5, 0.75, n) * 0.6)

    water_plane("Water", 40, 160, water_material("WaterMat", "#7fe6e6", "#1688b0", bump=0.5, ripple_scale=10, stretch=2.0), height_fn=height, foam_fn=foam)
    for i, (x, y, s) in enumerate([(-2.4, 1.2, 0.7), (2.5, 2.2, 0.8), (-3.0, 4.5, 1.1), (1.9, -1.4, 0.5), (3.4, 5.0, 1.2)]):
        prop(f"rock_bare_{i % 3}", (x, y, -0.2), rng.uniform(0, 360), s)
    for side in (-1, 1):
        prop("cliff_0", (side * 7.5, 8, -0.5), 90 if side < 0 else -90, 1.0)
    prop("tree_pine_0", (-6, 10, 2.5), 0, 1.2)
    prop("tree_cherry_1", (6, 9, 2.0), 0, 1.2)
    character("akane", FACE_STRAIN, loc=(0, 0, 0.12), rot=(-14, 12, 165))
    foam_mat = principled("FoamMat", "#ffffff", roughness=0.6, sss=0.2)
    foam_blobs(rng, 70, lambda r: (r.uniform(-4, 4), r.uniform(-2, 7), r.uniform(0.0, 0.2)), foam_mat)
    foam_blobs(rng, 16, lambda r: (r.uniform(-1.0, 1.0), r.uniform(0.6, 1.6), 0.05), foam_mat, size=(0.15, 0.3))
    spray = principled("Spray", "#ffffff", roughness=0.3, alpha=0.85)
    splash(rng, (0, 1.1, 0.3), 60, 1.4, 1.6, spray)
    splash(rng, (-2.2, 1.2, 0.3), 25, 0.8, 1.0, spray)
    camera((-0.6, -3.4, 1.5), (0, 0.5, 0.55), lens=38, fstop=1.8)


def card_whirlpool(rng):
    """渦ならし: 渦のふちをぐるぐる回る。"""
    setup_scene("#6fc0e8", "#e4f3f7", sun_energy=3.6, sun_rot=(50, 0, 150), world_strength=1.1)
    cx, cy = 0.0, 0.0

    def height(x, y):
        r = math.hypot(x - cx, y - cy)
        return -1.2 * math.exp(-(r * r) / 1.4) + 0.02

    def foam(x, y, z):
        r = math.hypot(x - cx, y - cy)
        a = math.atan2(y - cy, x - cx)
        stripe = 0.5 + 0.5 * math.sin(a * 3 + r * 4.5)
        f = nc.smoothstep(0.72, 0.95, stripe) * nc.smoothstep(4.5, 1.0, r) * 0.9
        return nc.clamp01(f + nc.smoothstep(0.6, 0.2, r) * 0.0)

    water_plane("Water", 30, 200, water_material("WaterMat", "#6fe0dc", "#0f6f99", bump=0.2, ripple_scale=8), height_fn=height, foam_fn=foam)
    bank(8.0, color="#7fc768")
    treeline(rng, 10, (-14, 14), step=2.4)
    for i, (x, y) in enumerate([(-3.4, 2.0), (3.2, 1.5)]):
        prop(f"rock_{i}", (x, y, -0.2), rng.uniform(0, 360), 0.7)
    # 渦のふち（半径 1.5 付近）を回る
    r0, a0 = 1.45, math.radians(-60)
    px, py = math.cos(a0) * r0, math.sin(a0) * r0
    character("akane", FACE_DIZZY, loc=(px, py, height(px, py) + 0.08), rot=(14, -10, 200))
    spray = principled("Spray", "#ffffff", roughness=0.3, alpha=0.85)
    splash(rng, (px - 0.6, py + 0.3, 0.1), 20, 0.7, 0.6, spray)
    swirl = emissive("SwirlLine", "#ffffff", 1.5, alpha=0.6)
    for k in range(3):
        pts = []
        for i in range(24):
            t = i / 23
            a = a0 + 0.8 + k * 2.1 + t * 3.4
            r = 2.8 - t * 1.9
            pts.append(Vector((math.cos(a) * r, math.sin(a) * r, height(math.cos(a) * r, math.sin(a) * r) + 0.04)))
        tube(f"Swirl{k}", pts, 0.025, swirl)
    camera((0.6, -4.2, 3.2), (0, 0.1, -0.1), lens=40, fstop=2.2, focus=(px, py, 0.4))


def card_rocks(rng):
    """石間抜け: 岩と岩の細いすき間をすり抜ける。"""
    setup_scene("#86cfee", "#eef6ea", sun_energy=3.8, sun_rot=(50, 0, 210), world_strength=1.1)

    def foam(x, y, z):
        n = nc.noise3((x * 1.5, y * 1.5, 7.0))
        return nc.clamp01(nc.smoothstep(0.6, 0.8, n) * 0.5)

    water_plane("Water", 40, 120, water_material("WaterMat", "#6ae0d6", "#2299b4", bump=0.3, ripple_scale=8, stretch=2.0), foam_fn=foam)
    bank(9.0, color="#80c66a")
    treeline(rng, 11, (-15, 15), step=2.6)
    rocks = [(-1.25, 0.3, 0.85, 0), (1.35, 0.6, 0.9, 1), (-2.0, 2.4, 1.0, 2), (2.1, 2.8, 1.1, 0), (-0.5, 4.2, 1.2, 1), (1.0, 4.6, 1.0, 2), (-2.7, -1.2, 0.7, 1), (2.6, -1.0, 0.6, 2)]
    for x, y, s, k in rocks:
        prop(f"rock_{k}", (x, y, -0.3), rng.uniform(0, 360), s)
    foam_mat = principled("FoamMat", "#ffffff", roughness=0.6, sss=0.2)
    for x, y, s, k in rocks:
        foam_blobs(rng, 5, lambda r, x=x, y=y, s=s: (x + r.uniform(-0.7, 0.7) * s, y - 0.7 * s + r.uniform(-0.2, 0.2), 0.0), foam_mat, size=(0.08, 0.18))
    character("akane", FACE_FOCUS, loc=(0.05, -0.2, 0), rot=(0, 6, 175))
    camera((0.3, -3.6, 1.9), (0, 0.6, 0.4), lens=42, fstop=1.8)


def card_sparring(rng):
    """ぶつかり稽古: 仲間の葉っぱと舟ごとぶつかり合う。"""
    setup_scene("#8dd3f0", "#f6f2e2", sun_energy=3.8, sun_rot=(50, 0, 160), world_strength=1.1)
    water_plane("Water", 40, 60, water_material("WaterMat", "#70e0d4", "#279fb7", bump=0.3, ripple_scale=8))
    bank(7.5, color="#86cb6c")
    treeline(rng, 10, (-15, 15), step=2.4)
    prop("pier", (4.2, 4.0, 0.0), 90, 1.0)
    character("akane", FACE_STRAIN, loc=(-0.95, 0, 0.05), rot=(0, 8, -125))
    character("donguri", FACE_SQUINT, loc=(0.95, 0.15, 0.05), rot=(0, -8, 125))
    # ぶつかったところの星
    star = emissive("Impact", "#fff2a0", 6.0)
    bm = bmesh.new()
    pts = []
    for i in range(16):
        a = i / 16 * math.tau
        r = 0.42 if i % 2 == 0 else 0.18
        pts.append(bm.verts.new((math.cos(a) * r, 0, math.sin(a) * r)))
    bm.faces.new(pts)
    s = nc.from_bmesh("Star", bm)
    s.location = (0, 0.25, 0.95)
    s.data.materials.append(star)
    disc("ImpactGlow", (0, 0.3, 0.95), 1.0, radial_glow("ImpactGlowMat", "#ffe680", 4.0, power=2.5), facing=(0, -5, 1))
    lines = emissive("Burst", "#ffffff", 4.0, alpha=0.9)
    for i in range(8):
        a = i / 8 * math.tau + 0.2
        p0 = Vector((math.cos(a) * 0.55, 0.3, 0.95 + math.sin(a) * 0.55))
        p1 = Vector((math.cos(a) * 0.95, 0.3, 0.95 + math.sin(a) * 0.95))
        tube(f"Burst{i}", [p0, p0.lerp(p1, 0.5), p1], 0.02, lines)
    spray = principled("Spray", "#ffffff", roughness=0.3, alpha=0.85)
    splash(rng, (0, 0.1, 0.05), 40, 1.0, 0.8, spray)
    camera((0, -3.9, 1.5), (0, 0.1, 0.6), lens=40, fstop=1.8)


def card_furnace_sync(rng):
    """葉脈炉同調: 夕暮れの水面で葉脈炉の光を灯し、体じゅうの葉脈と気持ちを合わせる。"""
    setup_scene("#27466e", "#e0805a", sun_color="#ffb070", sun_energy=1.4, sun_rot=(80, 0, 0), world_strength=0.8, ground_glow="#f4a868")
    water_plane("Water", 40, 60, water_material("WaterMat", "#4a7f9c", "#163652", bump=0.2, ripple_scale=8))
    bank(9, color="#3a6450")
    treeline(rng, 11, (-15, 15), kinds=("tree_cherry_0", "tree_pine_0", "tree_cherry_1"), step=2.6)
    character("akane", FACE_DETERMINED, loc=(0, 0, 0), rot=(0, 0, 170))
    # 背中から立ちのぼる炉の光
    disc("Aura", (0, 0.5, 0.75), 1.9, radial_glow("AuraMat", "#ff9a3a", 4.0, power=2.0), facing=(0, -5, 0.9))
    # 舟のへさきに浮かぶ葉脈炉の核
    core_pos = Vector((0.62, -0.85, 0.5))
    sphere("Core", core_pos, 0.1, emissive("CoreMat", "#ffc050", 30.0), segments=24)
    sphere("Shell", core_pos, 0.15, principled("ShellMat", "#ffe0b0", roughness=0.05, alpha=0.35, emission="#ff9a3a", strength=1.5), segments=24)
    disc("CoreGlow", core_pos + Vector((0, -0.05, 0)), 0.7, radial_glow("CoreGlowMat", "#ff9030", 6.0, power=2.4), facing=(0, -5, 1.0))
    point_light((0.3, -1.4, 0.9), "#ff9a3c", 160, 0.3)
    # 体のまわりをめぐる葉脈の光の輪
    ring = emissive("Vein", "#ffd890", 5.0)
    for k, (r, z, tilt) in enumerate([(0.95, 0.35, 8), (0.75, 0.85, -10)]):
        pts = []
        for i in range(41):
            a = i / 40 * math.tau
            v = Vector((math.cos(a) * r, math.sin(a) * r * 0.75, 0))
            v.rotate(Euler((math.radians(tilt), 0, 0)))
            pts.append(Vector((0, -0.05, z)) + v)
        tube(f"Vein{k}", pts, 0.008, ring, taper=False)
    ember = emissive("Ember", "#ffc060", 8.0)
    for i in range(26):
        a = rng.uniform(0, math.tau)
        r = rng.uniform(0.6, 1.8)
        sphere(f"Ember{i}", (math.cos(a) * r, rng.uniform(-0.6, 1.0), 0.3 + rng.uniform(0, 1.5)), rng.uniform(0.01, 0.022), ember, segments=8)
    camera((0.3, -3.5, 1.25), (0.05, 0.0, 0.6), lens=44, fstop=1.6)


def card_rest(rng):
    """休養: 桜の木かげで、舟の上ですやすや。"""
    setup_scene("#ffd3b0", "#fff1dc", sun_color="#ffd9a8", sun_energy=3.0, sun_rot=(65, 0, 220), world_strength=1.25)
    water_plane("Water", 40, 60, water_material("WaterMat", "#8fe2d8", "#3aaab8", bump=0.08, ripple_scale=5))
    bank(4.5, color="#94d47c")
    prop("tree_cherry_2", (1.6, 5.0, 0.0), 30, 1.9)
    prop("tree_cherry_0", (-4.0, 6.5, 0.0), 80, 1.6)
    treeline(rng, 11, (-15, 15), step=2.6)
    prop("lantern", (-1.8, 5.0, 0.05), 20, 0.9)
    for i, (x, y, s) in enumerate([(-1.4, 0.9, 0.4), (1.5, 0.5, 0.45), (1.3, -1.2, 0.35), (-1.8, -0.8, 0.4), (-2.4, 2.2, 0.5)]):
        prop(f"lilypad_{i % 3}", (x, y, 0.02), rng.uniform(0, 360), s)
    prop("lotus_0", (-1.4, 0.9, 0.04), 0, 0.6)
    character("akane", FACE_SLEEP, loc=(0, 0, 0), rot=(4, 6, 205))
    petals(45, rng, (-3, -1.5, 0.05), (3, 3.0, 2.3))
    camera((1.2, -3.7, 1.7), (0, 0, 0.5), lens=46, fstop=1.3)


CARDS = {
    "dew_bath": card_dew_bath,
    "sun": card_sun,
    "wind": card_wind,
    "stream": card_stream,
    "rapid": card_rapid,
    "whirlpool": card_whirlpool,
    "rocks": card_rocks,
    "sparring": card_sparring,
    "furnace_sync": card_furnace_sync,
    "rest": card_rest,
}


# ------------------------------------------------------------
# 仕上げ（ブルーム・周辺減光・縮小・角丸）
# ------------------------------------------------------------

def _blur(img, radius, passes=3):
    """箱ぼかしを数回（ガウスぼかしの近似）。img: (h, w, c)。"""
    out = img
    for _ in range(passes):
        for axis in (0, 1):
            pad = [(0, 0)] * out.ndim
            pad[axis] = (radius, radius)
            p = np.pad(out, pad, mode="edge")
            c = np.cumsum(p, axis=axis)
            zero_shape = list(c.shape)
            zero_shape[axis] = 1
            c = np.concatenate([np.zeros(zero_shape), c], axis=axis)
            n = out.shape[axis]
            hi = np.take(c, np.arange(2 * radius + 1, 2 * radius + 1 + n), axis=axis)
            lo = np.take(c, np.arange(0, n), axis=axis)
            out = (hi - lo) / (2 * radius + 1)
    return out


def finish(raw_path, out_path, bloom=0.55, threshold=0.78):
    img = bpy.data.images.load(raw_path)
    w, h = img.size
    px = np.array(img.pixels[:], dtype=np.float64).reshape(h, w, 4)[:, :, :3]
    bpy.data.images.remove(img)

    # 明るいところをにじませる
    bright = np.clip(px - threshold, 0, None) / (1 - threshold)
    small = bright[::4, ::4]
    glow = _blur(small, 6)
    glow = np.repeat(np.repeat(glow, 4, axis=0), 4, axis=1)[:h, :w]
    glow = _blur(glow, 2, passes=1)
    px = px + glow * bloom
    # 少しだけ彩度を上げる（絵本のような鮮やかさ）
    lum = px.mean(axis=2, keepdims=True)
    px = lum + (px - lum) * 1.12
    # 周辺減光（ほんのり）
    yy, xx = np.mgrid[0:h, 0:w]
    d = np.sqrt(((xx - w / 2) / (w / 2)) ** 2 + ((yy - h / 2) / (h / 2)) ** 2)
    px *= (1.0 - 0.16 * np.clip(d - 0.55, 0, None) ** 1.5)[:, :, None]
    px = np.clip(px, 0, 1)

    # 縮小（2×2 の平均）
    px = px.reshape(h // SUPER, SUPER, w // SUPER, SUPER, 3).mean(axis=(1, 3))
    oh, ow = px.shape[:2]

    # 角丸の透明（縁は 1px でなめらかに）
    yy, xx = np.mgrid[0:oh, 0:ow] + 0.5
    cx = np.clip(xx, CORNER, ow - CORNER)
    cy = np.clip(yy, CORNER, oh - CORNER)
    dist = np.sqrt((xx - cx) ** 2 + (yy - cy) ** 2)
    alpha = np.clip(CORNER - dist + 0.5, 0, 1)

    rgba = np.dstack([px, alpha]).astype(np.float32)
    out = bpy.data.images.new("Card", ow, oh, alpha=True)
    out.pixels[:] = rgba.ravel()
    out.filepath_raw = out_path
    out.file_format = "PNG"
    out.save()
    bpy.data.images.remove(out)


def render_card(card_id):
    _templates.clear()
    rng = random.Random(sum(map(ord, card_id)))
    CARDS[card_id](rng)
    scene = bpy.context.scene
    tmp = os.path.join(tempfile.gettempdir(), "nagarace_training_cards")
    os.makedirs(tmp, exist_ok=True)
    raw = os.path.join(tmp, f"{card_id}.png")
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGB"
    scene.render.filepath = raw
    bpy.ops.render.render(write_still=True)
    out = os.path.join(OUT_DIR, f"train_{card_id}.png")
    finish(raw, out)
    print(f"[NagaRace] ならしの絵: {out}")


def main():
    ids = nc.args() or list(CARDS.keys())
    os.makedirs(OUT_DIR, exist_ok=True)
    for card_id in ids:
        render_card(card_id)


main()
