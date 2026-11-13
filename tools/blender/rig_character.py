"""
キャラクターのリグ（骨）とアニメーションを付ける（make_characters_hull.py から使う）。

骨（handoff の共通リグ）:
  Root            足元。全体の移動
  └ Body          体（顔と葉の下半分）。ゆれ・つぶれ・跳ね
     ├ LeafTip    葉の上半分。遅れてついてくる
     └ FaceAnchor 顔の位置の目印（変形しない）
  └ Foot_L / Foot_R  小さな足

アニメーション（30fps、ループするものは最初と最後が同じ）:
  Idle   2.0秒 ループ  息をするようにふくらむ・葉先がゆれる
  Walk   0.8秒 ループ  クリボーのような歩き。体を左右にゆらし、足を交互に踏み出す
  Happy  1.0秒       ぐっと縮んでからぴょんと跳ね、着地でつぶれる
  Hurt   0.8秒       つぶれて、ぶるぶる震えてから戻る

前提: キャラは +Y が正面（書き出しの直前に 180° 回したあと）、Z が上、原点は足元の中心。
"""

import math

import bpy
from mathutils import Euler, Matrix, Vector

FPS = 30


def smoothstep(e0, e1, x):
    t = max(0.0, min(1.0, (x - e0) / (e1 - e0)))
    return t * t * (3 - 2 * t)


def build_armature(height, feet, face_center):
    """feet = [(x, y, z, 半径), ...]（左右）。face_center = (y, z)。"""
    arm_data = bpy.data.armatures.new("Armature")
    arm = bpy.data.objects.new("Armature", arm_data)
    bpy.context.scene.collection.objects.link(arm)
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm_data.edit_bones

    def bone(name, head, tail, parent=None, deform=True):
        b = eb.new(name)
        b.head = Vector(head)
        b.tail = Vector(tail)
        b.roll = 0.0
        b.use_deform = deform
        if parent is not None:
            b.parent = eb[parent]
        return b

    bone("Root", (0, 0, 0), (0, 0, height * 0.08), deform=False)
    bone("Body", (0, 0, height * 0.1), (0, 0, height * 0.55), "Root")
    bone("LeafTip", (0, 0, height * 0.55), (0, 0, height * 1.0), "Body")
    bone("FaceAnchor", (0, face_center[0], face_center[1]), (0, face_center[0] + 0.1, face_center[1]), "Body", deform=False)
    for name, (x, y, z, r) in zip(("Foot_L", "Foot_R"), feet):
        bone(name, (x, y, z + r), (x, y, max(0.0, z - r)), "Root")
    bpy.ops.object.mode_set(mode="OBJECT")
    return arm


def weights_for(co, height, feet):
    """頂点の骨の重み {骨の名前: 重み}。足の近くは足、上ほど葉先。"""
    w = {}
    for name, (x, y, z, r) in zip(("Foot_L", "Foot_R"), feet):
        d = (co - Vector((x, y, z))).length
        k = 1.0 - smoothstep(r * 0.9, r * 1.6, d)
        if k > 0:
            w[name] = k
    rest = 1.0 - sum(w.values())
    if rest > 0:
        leaf = smoothstep(height * 0.45, height * 0.8, co.z)
        w["LeafTip"] = rest * leaf
        w["Body"] = rest * (1.0 - leaf)
    total = sum(w.values())
    return {k: v / total for k, v in w.items() if v > 1e-4}


def skin(obj, arm, height, feet):
    for name in ("Body", "LeafTip", "Foot_L", "Foot_R"):
        if name not in obj.vertex_groups:
            obj.vertex_groups.new(name=name)
    for v in obj.data.vertices:
        for name, k in weights_for(v.co, height, feet).items():
            obj.vertex_groups[name].add([v.index], k, "REPLACE")
    mod = obj.modifiers.new("Armature", "ARMATURE")
    mod.object = arm
    obj.parent = arm


# ------------------------------------------------------------
# アニメーション
# ------------------------------------------------------------

def pose(arm, name, frame, loc=(0, 0, 0), rot=(0, 0, 0), scale=(1, 1, 1)):
    """
    骨を、元の位置（頭）を中心に、世界の軸で動かしてキーを打つ。
    loc = 世界での移動、rot = 世界の X/Y/Z 軸まわりの回転（度）、scale = 世界の X/Y/Z 方向の伸び縮み。
    （骨ごとに向きが違うので、ローカル軸で考えなくてよいようにする）
    """
    pb = arm.pose.bones[name]
    bone = pb.bone
    rest = arm.matrix_world @ bone.matrix_local
    head = rest.to_translation()
    r = Euler([math.radians(a) for a in rot], "XYZ").to_matrix().to_4x4()
    s = Matrix.Diagonal((scale[0], scale[1], scale[2], 1.0))
    world = Matrix.Translation(head + Vector(loc)) @ r @ s @ Matrix.Translation(-head) @ rest
    # 親の今のポーズからの相対に直す
    if pb.parent is not None:
        parent_world = arm.matrix_world @ pb.parent.matrix
        parent_rest = arm.matrix_world @ pb.parent.bone.matrix_local
        local = (parent_rest.inverted() @ rest).inverted() @ parent_world.inverted() @ world
    else:
        local = rest.inverted() @ world
    l, q, sc = local.decompose()
    pb.rotation_mode = "QUATERNION"
    pb.location = l
    pb.rotation_quaternion = q
    pb.scale = sc
    for path in ("location", "rotation_quaternion", "scale"):
        pb.keyframe_insert(path, frame=frame)


def new_action(arm, name):
    act = bpy.data.actions.new(name)
    if arm.animation_data is None:
        arm.animation_data_create()
    arm.animation_data.action = act
    for pb in arm.pose.bones:
        pb.location = (0, 0, 0)
        pb.rotation_quaternion = (1, 0, 0, 0)
        pb.scale = (1, 1, 1)
    return act


def keys(arm, frames, fn):
    """各フレームで fn(t) → {骨: (loc, rot, scale)} を作ってキーを打つ（親から順に）。"""
    order = ["Root", "Body", "LeafTip", "FaceAnchor", "Foot_L", "Foot_R"]
    for f in frames:
        bpy.context.scene.frame_set(f)
        poses = fn(f)
        for name in order:
            loc, rot, sc = poses.get(name, ((0, 0, 0), (0, 0, 0), (1, 1, 1)))
            pose(arm, name, f, loc, rot, sc)
            bpy.context.view_layer.update()


def anim_idle(arm, height):
    n = 60
    new_action(arm, "Idle")

    def fn(f):
        t = f / n * math.pi * 2
        breathe = math.sin(t)
        return {
            "Body": ((0, 0, 0), (0, 0, 0), (1 + 0.02 * breathe, 1 + 0.02 * breathe, 1 - 0.025 * breathe)),
            "LeafTip": ((0, 0, 0), (3.5 * math.sin(t - 0.6), 3.0 * math.sin(t * 0.5 + 0.3) * 0, 0), (1, 1, 1)),
        }
    keys(arm, range(0, n + 1, 3), fn)


def anim_walk(arm, height):
    n = 24
    new_action(arm, "Walk")
    lift = height * 0.07
    stride = height * 0.07

    def fn(f):
        t = f / n * math.pi * 2
        side = math.sin(t)                       # 左右のゆれ（-1〜1）
        bob = abs(math.sin(t))                   # 1歩ごとに上がる
        l_up = max(0.0, math.sin(t)) * lift      # 左足は前半に上がる
        r_up = max(0.0, -math.sin(t)) * lift
        return {
            # 体: 上がった足の反対側へ傾き、1歩ごとに少し弾む
            "Body": ((0, 0, bob * height * 0.03), (0, side * 9.0, side * 4.0), (1 - 0.03 * bob, 1 - 0.03 * bob, 1 + 0.04 * bob)),
            # 葉先: 少し遅れてついてくる
            "LeafTip": ((0, 0, 0), (4.0 * math.cos(t * 2), math.sin(t - 0.9) * 7.0, 0), (1, 1, 1)),
            "Foot_L": ((0, math.cos(t) * stride, l_up), (-math.cos(t) * 20, 0, 0), (1, 1, 1)),
            "Foot_R": ((0, -math.cos(t) * stride, r_up), (math.cos(t) * 20, 0, 0), (1, 1, 1)),
        }
    keys(arm, range(0, n + 1, 2), fn)


def anim_happy(arm, height):
    n = 30
    new_action(arm, "Happy")

    def fn(f):
        t = f / n
        # 0〜0.25: ぐっと縮む / 0.25〜0.7: 跳ねる / 0.7〜0.85: 着地でつぶれる / 〜1: 戻る
        squash = smoothstep(0.0, 0.25, t) * (1 - smoothstep(0.25, 0.35, t)) + \
            smoothstep(0.66, 0.74, t) * (1 - smoothstep(0.8, 1.0, t))
        jump = math.sin(math.pi * max(0.0, min(1.0, (t - 0.28) / 0.42)))
        stretch = jump * (1 - smoothstep(0.5, 0.7, t)) * 0.6
        sz = 1 - 0.16 * squash + 0.1 * stretch
        sxy = 1 + 0.1 * squash - 0.05 * stretch
        foot = jump * height * 0.32
        return {
            "Root": ((0, 0, foot), (0, 0, 0), (1, 1, 1)),
            "Body": ((0, 0, 0), (0, 0, 0), (sxy, sxy, sz)),
            "LeafTip": ((0, 0, 0), (-10 * stretch + 8 * squash, 0, 0), (1, 1, 1)),
            "Foot_L": ((0, 0, 0), (0, -25 * jump, 0), (1, 1, 1)),
            "Foot_R": ((0, 0, 0), (0, 25 * jump, 0), (1, 1, 1)),
        }
    keys(arm, range(0, n + 1, 1), fn)


def anim_hurt(arm, height):
    n = 24
    new_action(arm, "Hurt")

    def fn(f):
        t = f / n
        hit = smoothstep(0.0, 0.12, t) * (1 - smoothstep(0.35, 0.9, t))
        shake = math.sin(t * math.pi * 10) * (1 - smoothstep(0.1, 0.8, t))
        return {
            "Body": ((0, 0, 0), (0, shake * 9.0, shake * 5.0), (1 + 0.12 * hit, 1 + 0.12 * hit, 1 - 0.2 * hit)),
            "LeafTip": ((0, 0, 0), (12 * hit, -shake * 8.0, 0), (1, 1, 1)),
        }
    keys(arm, range(0, n + 1, 1), fn)


# ------------------------------------------------------------
# 育成（ならし）の動き。前は +Y（X 軸まわりの回転は + で後ろへ反る、- で前へかがむ）
# ------------------------------------------------------------

def anim_bask(arm, height):
    """日なたぼっこ・朝露浴: ゆったり左右にゆれて、少し上を向いてうっとり（ループ）。"""
    n = 48
    new_action(arm, "Bask")

    def fn(f):
        t = f / n * math.pi * 2
        sway = math.sin(t)
        breathe = math.sin(t * 2)
        return {
            "Body": ((0, 0, 0), (6.0, sway * 7.0, sway * 3.0), (1 + 0.03 * breathe, 1 + 0.03 * breathe, 1 - 0.03 * breathe)),
            "LeafTip": ((0, 0, 0), (4.0 * math.sin(t * 2 - 0.8), math.sin(t - 0.7) * 9.0, 0), (1, 1, 1)),
            "Foot_L": ((0, 0, max(0.0, math.sin(t * 2)) * height * 0.03), (0, 0, 0), (1, 1, 1)),
            "Foot_R": ((0, 0, max(0.0, -math.sin(t * 2)) * height * 0.03), (0, 0, 0), (1, 1, 1)),
        }
    keys(arm, range(0, n + 1, 2), fn)


def anim_brace(arm, height):
    """風ならし・激流ならし: 前にかがんで足をふんばり、葉先が風や水にあおられる（ループ）。"""
    n = 16
    new_action(arm, "Brace")

    def fn(f):
        t = f / n * math.pi * 2
        jitter = math.sin(t * 3) * 0.5 + math.sin(t) * 0.5
        return {
            "Body": ((0, 0, -height * 0.02), (-11.0 + 3.0 * jitter, 4.0 * math.sin(t), 0), (1.05, 1.05, 0.93)),
            "LeafTip": ((0, 0, 0), (14.0 + 9.0 * math.sin(t * 2), 10.0 * math.sin(t * 3), 0), (1, 1, 1)),
            "Foot_L": ((-height * 0.025, height * 0.02, 0), (0, 0, 0), (1.1, 1.1, 0.9)),
            "Foot_R": ((height * 0.025, height * 0.02, 0), (0, 0, 0), (1.1, 1.1, 0.9)),
        }
    keys(arm, range(0, n + 1, 1), fn)


def anim_paddle(arm, height):
    """小川流し・渦・石間抜け: 短い足をばたばたさせて水をかく（ループ）。"""
    n = 12
    new_action(arm, "Paddle")
    stride = height * 0.1

    def fn(f):
        t = f / n * math.pi * 2
        bob = abs(math.sin(t))
        return {
            "Body": ((0, 0, bob * height * 0.02), (-7.0, math.sin(t) * 5.0, 0), (1, 1, 1 + 0.02 * bob)),
            "LeafTip": ((0, 0, 0), (6.0 + 3.0 * math.sin(t * 2), math.sin(t - 0.8) * 5.0, 0), (1, 1, 1)),
            "Foot_L": ((0, math.cos(t) * stride, max(0.0, math.sin(t)) * height * 0.04), (-math.cos(t) * 35, 0, 0), (1, 1, 1)),
            "Foot_R": ((0, -math.cos(t) * stride, max(0.0, -math.sin(t)) * height * 0.04), (math.cos(t) * 35, 0, 0), (1, 1, 1)),
        }
    keys(arm, range(0, n + 1, 1), fn)


def anim_tackle(arm, height):
    """ぶつかり稽古: 後ろへためて、前へ体当たりし、はね返って戻る（1回）。"""
    n = 30
    new_action(arm, "Tackle")

    def fn(f):
        t = f / n
        wind = smoothstep(0.0, 0.35, t) * (1 - smoothstep(0.35, 0.45, t))
        lunge = smoothstep(0.35, 0.45, t) * (1 - smoothstep(0.5, 0.95, t))
        hit = smoothstep(0.44, 0.48, t) * (1 - smoothstep(0.48, 0.65, t))
        return {
            "Root": ((0, height * (0.28 * lunge - 0.08 * wind), 0), (0, 0, 0), (1, 1, 1)),
            "Body": ((0, 0, 0), (14.0 * wind - 20.0 * lunge, 0, 0), (1 + 0.08 * wind + 0.1 * hit, 1 + 0.08 * wind - 0.12 * hit, 1 - 0.12 * wind + 0.06 * lunge)),
            "LeafTip": ((0, 0, 0), (-10.0 * wind + 16.0 * lunge, 0, 0), (1, 1, 1)),
            "Foot_L": ((0, -height * 0.04 * wind, 0), (25 * wind, 0, 0), (1, 1, 1)),
            "Foot_R": ((0, -height * 0.04 * wind, 0), (25 * wind, 0, 0), (1, 1, 1)),
        }
    keys(arm, range(0, n + 1, 1), fn)


def anim_charge(arm, height):
    """葉脈炉同調: ぐっと縮んで力をため、ぐーんと伸びて葉先を立てる（ループ）。"""
    n = 36
    new_action(arm, "Charge")

    def fn(f):
        t = f / n
        crouch = smoothstep(0.0, 0.4, t) * (1 - smoothstep(0.45, 0.55, t))
        rise = smoothstep(0.45, 0.6, t) * (1 - smoothstep(0.75, 1.0, t))
        shiver = math.sin(t * math.pi * 24) * crouch
        return {
            "Body": ((0, 0, height * 0.03 * rise), (shiver * 2.0, shiver * 3.0, 0), (1 + 0.08 * crouch - 0.05 * rise, 1 + 0.08 * crouch - 0.05 * rise, 1 - 0.13 * crouch + 0.12 * rise)),
            "LeafTip": ((0, 0, 0), (8.0 * crouch - 12.0 * rise, 0, 0), (1, 1, 1 + 0.08 * rise)),
        }
    keys(arm, range(0, n + 1, 1), fn)


def anim_sleep(arm, height):
    """休養: こてんと傾いて、ゆっくり大きく息をする（ループ）。"""
    n = 72
    new_action(arm, "Sleep")

    def fn(f):
        t = f / n * math.pi * 2
        breathe = math.sin(t)
        return {
            "Body": ((0, 0, -height * 0.015), (-4.0, 12.0, 0), (1 + 0.04 * breathe, 1 + 0.04 * breathe, 0.95 - 0.04 * breathe)),
            "LeafTip": ((0, 0, 0), (-8.0 + 3.0 * breathe, 6.0, 0), (1, 1, 1)),
        }
    keys(arm, range(0, n + 1, 3), fn)


def anim_tired(arm, height):
    """へとへと: がくっと前にしなだれ、葉先もしおれる（1回。最後はしおれたまま）。"""
    n = 36
    new_action(arm, "Tired")

    def fn(f):
        t = f / n
        sag = smoothstep(0.0, 0.35, t)
        sway = math.sin(t * math.pi * 3) * (1 - t) * 0.6
        return {
            "Body": ((0, 0, -height * 0.03 * sag), (-12.0 * sag, sway * 6.0, 0), (1 + 0.05 * sag, 1 + 0.05 * sag, 1 - 0.1 * sag)),
            "LeafTip": ((0, 0, 0), (-18.0 * sag, sway * 5.0, 0), (1, 1, 1)),
        }
    keys(arm, range(0, n + 1, 1), fn)


def animate(arm, height):
    scene = bpy.context.scene
    scene.render.fps = FPS
    acts = []
    for fn in (anim_idle, anim_walk, anim_happy, anim_hurt,
               anim_bask, anim_brace, anim_paddle, anim_tackle, anim_charge, anim_sleep, anim_tired):
        fn(arm, height)
        acts.append(arm.animation_data.action)
    # すべての動きを書き出せるよう、使っていない動きも消えないようにする
    for a in acts:
        a.use_fake_user = True
    arm.animation_data.action = acts[0]
    bpy.context.scene.frame_set(0)
    return acts


def rig(body, face, height, feet, face_center):
    """body・face に骨とアニメーションを付ける。戻り値: 骨のオブジェクト。"""
    arm = build_armature(height, feet, face_center)
    skin(body, arm, height, feet)
    skin(face, arm, height, feet)
    animate(arm, height)
    return arm


def export_fbx(path, objects, arm):
    """骨・アニメーションつきの FBX（向きの回転はしない。キャラは +Y 正面で作っておく）。"""
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects + [arm]:
        o.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(
        filepath=path,
        use_selection=True,
        object_types={"MESH", "ARMATURE"},
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        bake_space_transform=False,
        use_mesh_modifiers=False,
        mesh_smooth_type="FACE",
        colors_type="SRGB",
        use_triangles=True,
        add_leaf_bones=False,
        primary_bone_axis="Y",
        secondary_bone_axis="X",
        use_armature_deform_only=False,
        bake_anim=True,
        bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=True,
        bake_anim_force_startend_keying=True,
        bake_anim_step=1.0,
        bake_anim_simplify_factor=0.0,
        path_mode="STRIP",
    )
