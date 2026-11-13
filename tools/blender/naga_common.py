"""
ながレースの Blender 用スクリプトの共通部品（キャラクター・背景で共有）。

座標の約束（Blender 側）:
- Z が上、-Y が正面（Blender の正面図で見える側）。1 = 1 m
- 原点は足元（接地面）の中心
- 色は頂点カラー（sRGB の値で塗る）。Unity では NagaRace/VertexColorLit などで描く
書き出しは export_fbx() を使う（Unity で +Y 上・+Z 正面になる）。

使い方: blender -b --factory-startup --python Tools/blender/<script>.py -- [引数]
"""

import math
import os
import sys

import bmesh
import bpy
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree

PROJECT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))


def args():
    """'--' より後ろの引数。"""
    if "--" in sys.argv:
        return sys.argv[sys.argv.index("--") + 1:]
    return []


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)


# ------------------------------------------------------------
# 色
# ------------------------------------------------------------

def hex_color(h):
    h = h.lstrip("#")
    return tuple(int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4))


def lerp(a, b, t):
    return a + (b - a) * t


def lerp_color(a, b, t):
    t = max(0.0, min(1.0, t))
    return tuple(a[i] + (b[i] - a[i]) * t for i in range(3))


def mul_color(a, k):
    return tuple(max(0.0, min(1.0, a[i] * k)) for i in range(3))


def smoothstep(e0, e1, x):
    if e1 == e0:
        return 0.0 if x < e0 else 1.0
    t = max(0.0, min(1.0, (x - e0) / (e1 - e0)))
    return t * t * (3 - 2 * t)


def clamp01(x):
    return max(0.0, min(1.0, x))


def hash2(x, y):
    """0〜1 の決まった乱数（場所から）。"""
    v = math.sin(x * 127.1 + y * 311.7) * 43758.5453
    return v - math.floor(v)


def noise3(p, scale=1.0):
    """なめらかな値ノイズ（0〜1）。"""
    x, y, z = p[0] * scale, p[1] * scale, p[2] * scale
    ix, iy, iz = math.floor(x), math.floor(y), math.floor(z)
    fx, fy, fz = x - ix, y - iy, z - iz
    ux, uy, uz = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy), fz * fz * (3 - 2 * fz)

    def h(a, b, c):
        v = math.sin(a * 127.1 + b * 311.7 + c * 74.7) * 43758.5453
        return v - math.floor(v)

    def l(a, b, t):
        return a + (b - a) * t

    x00 = l(h(ix, iy, iz), h(ix + 1, iy, iz), ux)
    x10 = l(h(ix, iy + 1, iz), h(ix + 1, iy + 1, iz), ux)
    x01 = l(h(ix, iy, iz + 1), h(ix + 1, iy, iz + 1), ux)
    x11 = l(h(ix, iy + 1, iz + 1), h(ix + 1, iy + 1, iz + 1), ux)
    return l(l(x00, x10, uy), l(x01, x11, uy), uz)


# ------------------------------------------------------------
# メッシュ
# ------------------------------------------------------------

def link(obj):
    bpy.context.scene.collection.objects.link(obj)
    return obj


def mesh_object(name, verts, faces):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([tuple(v) for v in verts], [], faces)
    mesh.update()
    return link(bpy.data.objects.new(name, mesh))


def from_bmesh(name, bm):
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    return link(bpy.data.objects.new(name, mesh))


def ellipsoid(name, center, radii, segments=48, rings=24, rotation=None):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=segments, v_segments=rings, radius=1.0)
    m = Matrix.Diagonal((radii[0], radii[1], radii[2], 1.0))
    if rotation is not None:
        m = rotation.to_4x4() @ m
    bmesh.ops.transform(bm, matrix=Matrix.Translation(Vector(center)) @ m, verts=bm.verts)
    return from_bmesh(name, bm)


def cylinder(name, p0, p1, r0, r1=None, segments=24, cap=True):
    """p0 から p1 への円柱（先細り可）。"""
    r1 = r0 if r1 is None else r1
    p0, p1 = Vector(p0), Vector(p1)
    axis = p1 - p0
    length = axis.length
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=cap, cap_tris=False, segments=segments, radius1=r0, radius2=r1, depth=length)
    rot = axis.normalized().to_track_quat("Z", "Y").to_matrix().to_4x4()
    bmesh.ops.transform(bm, matrix=Matrix.Translation((p0 + p1) * 0.5) @ rot, verts=bm.verts)
    return from_bmesh(name, bm)


def box(name, center, size, rotation=None):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    m = Matrix.Diagonal((size[0], size[1], size[2], 1.0))
    if rotation is not None:
        m = rotation.to_4x4() @ m
    bmesh.ops.transform(bm, matrix=Matrix.Translation(Vector(center)) @ m, verts=bm.verts)
    return from_bmesh(name, bm)


def join(objs, name):
    objs = [o for o in objs if o is not None]
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    if len(objs) > 1:
        bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active
    obj.name = name
    obj.data.name = name
    return obj


def apply_modifier(obj, mod):
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.modifier_apply(modifier=mod.name)


def remesh(obj, voxel, smooth_iterations=0, smooth_factor=0.5):
    """ボクセルで作り直して部品を1つにつなぐ（ぬいぐるみのような丸いつなぎ目にする）。"""
    mod = obj.modifiers.new("Remesh", "REMESH")
    mod.mode = "VOXEL"
    mod.voxel_size = voxel
    mod.adaptivity = 0.0
    apply_modifier(obj, mod)
    if smooth_iterations > 0:
        mod = obj.modifiers.new("Smooth", "SMOOTH")
        mod.iterations = smooth_iterations
        mod.factor = smooth_factor
        apply_modifier(obj, mod)
    return obj


def decimate(obj, target_tris):
    tris = triangle_count(obj)
    if tris <= target_tris:
        return obj
    mod = obj.modifiers.new("Decimate", "DECIMATE")
    mod.decimate_type = "COLLAPSE"
    mod.ratio = target_tris / tris
    mod.use_collapse_triangulate = True
    apply_modifier(obj, mod)
    return obj


def triangle_count(obj):
    return sum(len(p.vertices) - 2 for p in obj.data.polygons)


def shade_smooth(obj, angle_deg=None):
    for p in obj.data.polygons:
        p.use_smooth = True
    if angle_deg is not None:
        bpy.ops.object.select_all(action="DESELECT")
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        try:
            bpy.ops.object.shade_auto_smooth(angle=math.radians(angle_deg))
        except Exception:
            pass


def displace(obj, fn):
    """頂点ごとに fn(co, normal) -> Vector のずれを足す。"""
    mesh = obj.data
    mesh.calc_normals_split() if hasattr(mesh, "calc_normals_split") else None
    for v in mesh.vertices:
        v.co = v.co + fn(v.co.copy(), v.normal.copy())
    mesh.update()


# ------------------------------------------------------------
# 頂点カラーとマスク
# ------------------------------------------------------------

def paint(obj, fn, name="Col"):
    """頂点ごとに fn(co, normal) -> (r, g, b) で塗る（sRGB）。"""
    mesh = obj.data
    attr = mesh.color_attributes.get(name) or mesh.color_attributes.new(name, "BYTE_COLOR", "POINT")
    for i, v in enumerate(mesh.vertices):
        c = fn(v.co.copy(), v.normal.copy())
        attr.data[i].color_srgb = (c[0], c[1], c[2], 1.0)
    mesh.color_attributes.active_color = attr
    mesh.color_attributes.render_color_index = list(mesh.color_attributes).index(attr)
    return attr


def paint_corners(obj, fn, name="Col"):
    """面の角ごとに fn(co, normal, face_index) -> (r, g, b)（部品の境目をくっきり分けたいとき）。"""
    mesh = obj.data
    if name in mesh.color_attributes:
        mesh.color_attributes.remove(mesh.color_attributes[name])
    attr = mesh.color_attributes.new(name, "BYTE_COLOR", "CORNER")
    for poly in mesh.polygons:
        for li in poly.loop_indices:
            v = mesh.vertices[mesh.loops[li].vertex_index]
            c = fn(v.co.copy(), v.normal.copy(), poly.index)
            attr.data[li].color_srgb = (c[0], c[1], c[2], 1.0)
    mesh.color_attributes.active_color = attr
    mesh.color_attributes.render_color_index = list(mesh.color_attributes).index(attr)
    return attr


def write_mask_uv(obj, fn, name="Mask"):
    """UV に頂点ごとのマスク fn(co, normal) -> (u, v) を書く（Unity で uv0 として読む）。"""
    mesh = obj.data
    while mesh.uv_layers:
        mesh.uv_layers.remove(mesh.uv_layers[0])
    layer = mesh.uv_layers.new(name=name)
    per_vertex = [fn(v.co.copy(), v.normal.copy()) for v in mesh.vertices]
    for loop in mesh.loops:
        layer.data[loop.index].uv = per_vertex[loop.vertex_index]
    return layer


# ------------------------------------------------------------
# 顔の曲面
# ------------------------------------------------------------

def face_patch(target, center, width, height, steps=14, offset=0.004, name="Face"):
    """
    target の正面（-Y 側）の表面に沿った曲面を作る。UV は 0〜1（左下が 0,0。正面から見て左が u=0）。
    center = 曲面の中心（x, z）。width / height は正面から見た大きさ。
    """
    depsgraph = bpy.context.evaluated_depsgraph_get()
    bvh = BVHTree.FromObject(target, depsgraph)
    verts, uvs, faces = [], [], []
    for j in range(steps + 1):
        v = j / steps
        for i in range(steps + 1):
            u = i / steps
            x = center[0] + (u - 0.5) * width
            z = center[1] + (v - 0.5) * height
            origin = Vector((x, -5.0, z))
            hit, normal, _, _ = bvh.ray_cast(origin, Vector((0, 1, 0)))
            if hit is None:
                hit = Vector((x, 0.0, z))
                normal = Vector((0, -1, 0))
            verts.append(hit + normal * offset)
            uvs.append((u, v))
    row = steps + 1
    for j in range(steps):
        for i in range(steps):
            a = j * row + i
            # 正面（-Y）から見て表になる向き
            faces.append((a, a + 1, a + row + 1, a + row))
    obj = mesh_object(name, verts, faces)
    layer = obj.data.uv_layers.new(name="UV")
    for poly in obj.data.polygons:
        for li in poly.loop_indices:
            layer.data[li].uv = uvs[obj.data.loops[li].vertex_index]
    shade_smooth(obj)
    return obj


# ------------------------------------------------------------
# 書き出し
# ------------------------------------------------------------

def export_fbx(path, objects):
    """Unity 向けの FBX（+Y 上・+Z 正面・1 = 1 m・頂点カラー sRGB）。"""
    os.makedirs(os.path.dirname(path), exist_ok=True)
    # この設定のままだと Blender の -Y が Unity の -Z になる（Unity で確認済み）。
    # 正面（-Y）を Unity の +Z にするため、書き出す間だけ形を Z 軸まわりに 180° 回す
    flip = Matrix.Rotation(math.pi, 4, "Z")
    for o in objects:
        if o.type == "MESH":
            o.data.transform(flip)
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.export_scene.fbx(
        filepath=path,
        use_selection=True,
        object_types={"MESH", "EMPTY"},
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        bake_space_transform=True,
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        colors_type="SRGB",
        use_triangles=True,
        add_leaf_bones=False,
        bake_anim=False,
        path_mode="STRIP",
    )
    for o in objects:
        if o.type == "MESH":
            o.data.transform(flip)


def save_blend(path):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=path, check_existing=False, compress=True)


# ------------------------------------------------------------
# 確認用のレンダリング
# ------------------------------------------------------------

def vertex_color_material(name="VC", roughness=0.45, sss=0.0):
    mat = bpy.data.materials.get(name)
    if mat:
        return mat
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes["Principled BSDF"]
    attr = nt.nodes.new("ShaderNodeVertexColor")
    attr.layer_name = "Col"
    nt.links.new(attr.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = roughness
    if "Coat Weight" in bsdf.inputs:
        bsdf.inputs["Coat Weight"].default_value = 0.15
    if sss > 0 and "Subsurface Weight" in bsdf.inputs:
        bsdf.inputs["Subsurface Weight"].default_value = sss
    return mat


def face_material(atlas_path, cell=0, grid=4, name="FacePreview"):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = bpy.data.images.load(atlas_path, check_existing=True)
    tex.extension = "CLIP"
    uv = nt.nodes.new("ShaderNodeTexCoord")
    mapping = nt.nodes.new("ShaderNodeMapping")
    col, row = cell % grid, cell // grid
    mapping.inputs["Scale"].default_value = (1 / grid, 1 / grid, 1)
    mapping.inputs["Location"].default_value = (col / grid, (grid - 1 - row) / grid, 0)
    nt.links.new(uv.outputs["UV"], mapping.inputs["Vector"])
    nt.links.new(mapping.outputs["Vector"], tex.inputs["Vector"])
    emit = nt.nodes.new("ShaderNodeBsdfPrincipled")
    emit.inputs["Roughness"].default_value = 0.4
    nt.links.new(tex.outputs["Color"], emit.inputs["Base Color"])
    transp = nt.nodes.new("ShaderNodeBsdfTransparent")
    mix = nt.nodes.new("ShaderNodeMixShader")
    nt.links.new(tex.outputs["Alpha"], mix.inputs["Fac"])
    nt.links.new(transp.outputs[0], mix.inputs[1])
    nt.links.new(emit.outputs[0], mix.inputs[2])
    nt.links.new(mix.outputs[0], out.inputs["Surface"])
    if hasattr(mat, "surface_render_method"):
        mat.surface_render_method = "BLENDED"
    return mat


def setup_preview_scene(size=(900, 900), ground=True):
    scene = bpy.context.scene
    try:
        scene.render.engine = "BLENDER_EEVEE_NEXT"
    except TypeError:
        scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x, scene.render.resolution_y = size
    scene.render.film_transparent = False
    scene.view_settings.view_transform = "Standard"
    world = bpy.data.worlds.new("World")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.95, 0.96, 0.98, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.9
    scene.world = world
    sun = bpy.data.lights.new("Sun", "SUN")
    sun.energy = 3.2
    sun.angle = math.radians(12)
    sun_obj = link(bpy.data.objects.new("Sun", sun))
    sun_obj.rotation_euler = (math.radians(50), math.radians(-20), math.radians(-35))
    if ground:
        g = box("Ground", (0, 0, -0.01), (20, 20, 0.02))
        mat = bpy.data.materials.new("GroundMat")
        mat.use_nodes = True
        mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.92, 0.93, 0.95, 1)
        g.data.materials.append(mat)
    cam = bpy.data.cameras.new("Cam")
    cam.lens = 85
    cam_obj = link(bpy.data.objects.new("Cam", cam))
    scene.camera = cam_obj
    return cam_obj


def render_views(cam_obj, target, path_prefix, views, distance=4.2, height=None, look_z=None):
    """views: [(名前, 方位角 deg, 仰角 deg)]。方位角 0 = 正面（-Y 側から見る）。"""
    scene = bpy.context.scene
    bb = [target.matrix_world @ Vector(c) for c in target.bound_box]
    zmax = max(p.z for p in bb)
    look = Vector((0, 0, look_z if look_z is not None else zmax * 0.5))
    paths = []
    for name, az, el in views:
        a, e = math.radians(az), math.radians(el)
        offset = Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e))) * distance
        cam_obj.location = look + offset
        direction = look - cam_obj.location
        cam_obj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
        scene.render.filepath = f"{path_prefix}_{name}.png"
        bpy.ops.render.render(write_still=True)
        paths.append(scene.render.filepath)
    return paths
