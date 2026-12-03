"""DENEK karakteri: model + iskelet + animasyonlar → IZ_Denek.fbx
Blender yönü: karakter -Y'ye bakar. 'IZ_Ileri' boş nesnesi önüne konur (Unity tarafı yönü buna göre düzeltir)."""
import sys, math
sys.path.insert(0, "/home/claude/izart")
import bpy, bmesh
from mathutils import Vector, Quaternion, Matrix
from izlib import *

OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else "/home/claude/izart/out"
reset()

# ───────────────────────── İSKELET ─────────────────────────
BONES = {
    # isim: (baş, kuyruk, ebeveyn)
    "Root":       ((0, 0, 0), (0, 0, 0.25), None),
    "Hips":       ((0, 0, 0.94), (0, 0, 1.06), "Root"),
    "Spine":      ((0, 0, 1.06), (0, 0, 1.24), "Hips"),
    "Chest":      ((0, 0, 1.24), (0, 0, 1.46), "Spine"),
    "Neck":       ((0, 0, 1.46), (0, 0, 1.56), "Chest"),
    "Head":       ((0, 0, 1.56), (0, 0, 1.82), "Neck"),
}
for s, x in (("L", 1), ("R", -1)):
    BONES.update({
        f"Shoulder.{s}": ((0.06 * x, 0, 1.42), (0.19 * x, 0, 1.43), "Chest"),
        f"UpperArm.{s}": ((0.20 * x, 0, 1.42), (0.29 * x, 0.01, 1.15), f"Shoulder.{s}"),
        f"Forearm.{s}":  ((0.29 * x, 0.01, 1.15), (0.35 * x, -0.02, 0.91), f"UpperArm.{s}"),
        f"Hand.{s}":     ((0.35 * x, -0.02, 0.91), (0.37 * x, -0.03, 0.79), f"Forearm.{s}"),
        f"Thigh.{s}":    ((0.10 * x, 0, 0.93), (0.11 * x, -0.01, 0.51), "Hips"),
        f"Shin.{s}":     ((0.11 * x, -0.01, 0.51), (0.12 * x, 0.01, 0.10), f"Thigh.{s}"),
        f"Foot.{s}":     ((0.12 * x, 0.01, 0.10), (0.12 * x, -0.12, 0.03), f"Shin.{s}"),
        f"Toe.{s}":      ((0.12 * x, -0.12, 0.03), (0.12 * x, -0.20, 0.03), f"Foot.{s}"),
    })

arm_data = bpy.data.armatures.new("DenekIskelet")
arm = bpy.data.objects.new("DenekIskelet", arm_data)
bpy.context.scene.collection.objects.link(arm)
bpy.context.view_layer.objects.active = arm
arm.select_set(True)
bpy.ops.object.mode_set(mode='EDIT')
for name, (h, t, p) in BONES.items():
    b = arm_data.edit_bones.new(name)
    b.head, b.tail = Vector(h), Vector(t)
    b.roll = 0
for name, (h, t, p) in BONES.items():
    if p:
        b = arm_data.edit_bones[name]
        b.parent = arm_data.edit_bones[p]
        b.use_connect = False
bpy.ops.object.mode_set(mode='OBJECT')
arm.select_set(False)

# ───────────────────────── GÖVDE PARÇALARI ─────────────────────────
parts = []  # (nesne, kemik)


def P(ob, bone):
    parts.append((ob, bone))
    return ob


def limb(name, a, b, r1, r2, material, bone, verts=10):
    """a→b arası konik silindir."""
    a, b = Vector(a), Vector(b)
    d = b - a
    ob = cyl(name, r1, d.length, material=material, verts=verts, r2=r2)
    ob.location = (a + b) / 2
    ob.rotation_mode = 'QUATERNION'
    ob.rotation_quaternion = Vector((0, 0, -1)).rotation_difference(d.normalized())
    return P(ob, bone)


# kalça + kemer
P(box("Pelvis", (0.34, 0.22, 0.20), (0, 0, 0.96), "IZ_Kumas", bevel=0.05, segs=2), "Hips")
P(box("Kemer", (0.37, 0.25, 0.06), (0, 0, 1.03), "IZ_MetalKoyu", bevel=0.02), "Hips")
P(box("Toka", (0.09, 0.03, 0.05), (0, -0.13, 1.03), "IZ_Takim", bevel=0.01), "Hips")
for x in (-1, 1):
    P(box("Cep", (0.08, 0.07, 0.09), (0.17 * x, -0.06, 0.98), "IZ_MetalOrta", bevel=0.015), "Hips")

# karın
P(cyl("Karin", 0.15, 0.20, (0, 0, 1.15), "IZ_Kumas", verts=12, r2=0.17), "Spine")
for z in (1.10, 1.17):
    P(box("KarinSerit", (0.24, 0.05, 0.025), (0, -0.135, z), "IZ_MetalOrta", bevel=0.008), "Spine")

# göğüs zırhı
chest = box("Gogus", (0.40, 0.25, 0.25), (0, 0, 1.34), "IZ_Panel", bevel=0.06, segs=2)
P(chest, "Chest")
P(box("GogusAlt", (0.34, 0.22, 0.08), (0, 0, 1.235), "IZ_MetalKoyu", bevel=0.02), "Chest")
P(box("NumaraPlakasi", (0.17, 0.025, 0.10), (0, -0.128, 1.35), "IZ_Takim", bevel=0.012), "Chest")
P(box("NumaraCizgi", (0.13, 0.03, 0.012), (0, -0.13, 1.315), "IZ_MetalKoyu"), "Chest")
P(torus("Yaka", 0.10, 0.03, (0, 0, 1.47), "IZ_MetalKoyu", seg=16, seg2=6), "Chest")
# sırt ünitesi
P(box("SirtUnitesi", (0.30, 0.13, 0.32), (0, 0.17, 1.33), "IZ_MetalOrta", bevel=0.03, segs=2), "Chest")
for x in (-1, 1):
    P(cyl("Tup", 0.055, 0.30, (0.085 * x, 0.25, 1.33), "IZ_MetalAcik", verts=12, bevel=0.01), "Chest")
    P(cyl("TupKapak", 0.035, 0.03, (0.085 * x, 0.25, 1.495), "IZ_MetalKoyu", verts=10), "Chest")
P(box("SirtIsik", (0.03, 0.02, 0.22), (0, 0.24, 1.33), "IZ_Vizor"), "Chest")

# boyun + kask
P(cyl("Boyun", 0.06, 0.12, (0, 0, 1.52), "IZ_Kaucuk", verts=10), "Neck")
P(sphere("Kask", 0.155, (0, 0.005, 1.68), "IZ_Panel", seg=20, rings=12, scale=(1, 1.08, 1.05)), "Head")
P(box("KaskSirt", (0.18, 0.06, 0.12), (0, 0.15, 1.65), "IZ_MetalOrta", bevel=0.02), "Head")
P(box("KaskTepe", (0.05, 0.22, 0.03), (0, 0.0, 1.835), "IZ_Takim", bevel=0.01), "Head")
# vizör: kaskın önüne oturan kavisli bant
bm = bmesh.new()
bmesh.ops.create_uvsphere(bm, u_segments=32, v_segments=28, radius=0.163)
keep = []
for v in bm.verts:
    ang = math.degrees(math.atan2(v.co.x, -v.co.y))
    if not (-68 < ang < 68 and -0.05 < v.co.z < 0.07 and v.co.y < 0):
        keep.append(v)
bmesh.ops.delete(bm, geom=keep, context='VERTS')
bmesh.ops.scale(bm, vec=(1.0, 1.08, 1.05), verts=bm.verts)
bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=0.012)
viz = bpy.data.meshes.new("Vizor"); bm.to_mesh(viz); bm.free()
vo = bpy.data.objects.new("Vizor", viz); bpy.context.scene.collection.objects.link(vo)
vo.location = (0, 0.002, 1.68); viz.materials.append(mat("IZ_Vizor"))
P(vo, "Head")
P(box("Maske", (0.13, 0.08, 0.07), (0, -0.135, 1.585), "IZ_MetalOrta", bevel=0.025, segs=2, rot=(-15, 0, 0)), "Head")
for x in (-1, 1):
    P(cyl("Filtre", 0.025, 0.03, (0.045 * x, -0.17, 1.575), "IZ_MetalKoyu", verts=10, rot=(80, 0, 0)), "Head")
for x in (-1, 1):
    P(cyl("Kulak", 0.05, 0.05, (0.15 * x, 0.03, 1.66), "IZ_MetalKoyu", verts=12, rot=(0, 90, 0), r2=0.04), "Head")
    P(box("KulakIsik", (0.012, 0.05, 0.012), (0.178 * x, 0.03, 1.66), "IZ_Takim"), "Head")
P(cyl("Anten", 0.006, 0.12, (-0.12, 0.08, 1.80), "IZ_MetalAcik", verts=6, rot=(-15, 0, 0)), "Head")
P(sphere("AntenUc", 0.014, (-0.12, 0.095, 1.86), "IZ_IsikKirmizi", seg=8, rings=6), "Head")

for s, x in (("L", 1), ("R", -1)):
    # omuz
    P(sphere("OmuzEklem", 0.075, (0.20 * x, 0, 1.42), "IZ_Kaucuk", seg=12, rings=8), f"UpperArm.{s}")
    P(sphere("Omuzluk", 0.105, (0.215 * x, 0, 1.455), "IZ_Takim", seg=14, rings=8, scale=(1, 1, 0.75)), f"Shoulder.{s}")
    # kol
    limb("UstKol", (0.20 * x, 0, 1.40), (0.29 * x, 0.01, 1.17), 0.066, 0.058, "IZ_Kumas", f"UpperArm.{s}")
    P(sphere("Dirsek", 0.052, (0.29 * x, 0.01, 1.15), "IZ_Kaucuk", seg=10, rings=7), f"Forearm.{s}")
    limb("OnKol", (0.29 * x, 0.01, 1.13), (0.35 * x, -0.02, 0.93), 0.052, 0.045, "IZ_Panel", f"Forearm.{s}")
    limb("Bilek", (0.31 * x, 0.0, 1.07), (0.345 * x, -0.018, 0.95), 0.058, 0.055, "IZ_MetalOrta", f"Forearm.{s}")
    P(box("BilekIsik", (0.012, 0.05, 0.07), (0.37 * x, -0.012, 1.0), "IZ_Vizor", rot=(0, -12 * x, 0)), f"Forearm.{s}")
    # el
    P(box("El", (0.07, 0.09, 0.11), (0.36 * x, -0.025, 0.85), "IZ_Kaucuk", bevel=0.025, segs=2, rot=(0, -6 * x, 0)), f"Hand.{s}")
    P(box("Basparmak", (0.03, 0.04, 0.06), (0.33 * x, -0.07, 0.87), "IZ_Kaucuk", bevel=0.01, rot=(0, 0, 0)), f"Hand.{s}")
    # bacak
    P(sphere("KalcaEklem", 0.09, (0.10 * x, 0, 0.92), "IZ_Kumas", seg=12, rings=8), f"Thigh.{s}")
    limb("Uyluk", (0.10 * x, 0, 0.93), (0.11 * x, -0.01, 0.53), 0.097, 0.078, "IZ_Kumas", f"Thigh.{s}", verts=12)
    P(box("UylukPlaka", (0.10, 0.04, 0.20), (0.105 * x, -0.075, 0.74), "IZ_Panel", bevel=0.015, rot=(-2, 0, 0)), f"Thigh.{s}")
    P(sphere("Diz", 0.07, (0.11 * x, -0.035, 0.51), "IZ_Takim", seg=12, rings=8, scale=(1, 0.8, 1)), f"Shin.{s}")
    limb("Baldir", (0.11 * x, -0.01, 0.50), (0.12 * x, 0.01, 0.14), 0.074, 0.062, "IZ_Kumas", f"Shin.{s}", verts=12)
    P(box("Tekmelik", (0.10, 0.05, 0.28), (0.115 * x, -0.055, 0.32), "IZ_Panel", bevel=0.02, rot=(-3, 0, 0)), f"Shin.{s}")
    # bot
    P(box("Bot", (0.13, 0.24, 0.12), (0.12 * x, -0.04, 0.06), "IZ_MetalKoyu", bevel=0.03, segs=2), f"Foot.{s}")
    P(box("BotTaban", (0.14, 0.26, 0.03), (0.12 * x, -0.045, 0.015), "IZ_Kaucuk", bevel=0.01), f"Foot.{s}")
    P(box("BotUc", (0.12, 0.07, 0.07), (0.12 * x, -0.16, 0.045), "IZ_MetalOrta", bevel=0.02), f"Toe.{s}")
    P(cyl("BotBilek", 0.07, 0.07, (0.12 * x, 0.0, 0.13), "IZ_MetalKoyu", verts=12), f"Foot.{s}")

# ───────────────────────── BİRLEŞTİR + DERİ ─────────────────────────
for ob, bone in parts:
    if ob.rotation_mode == 'QUATERNION':
        pass
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    ob.select_set(False)
    vg = ob.vertex_groups.new(name=bone)
    vg.add([v.index for v in ob.data.vertices], 1.0, 'REPLACE')

body = join("Denek", [p[0] for p in parts])
clean_materials(body)
shade(body, 40)
body.parent = arm
mod = body.modifiers.new("Iskelet", 'ARMATURE')
mod.object = arm

ileri = empty("IZ_Ileri", (0, -1.0, 1.0))
ileri.parent = arm

# ───────────────────────── ANİMASYON ─────────────────────────
scn = bpy.context.scene
scn.render.fps = 30
pb = arm.pose.bones
for b in pb:
    b.rotation_mode = 'QUATERNION'

RX = Vector((1, 0, 0)); RY = Vector((0, 1, 0)); RZ = Vector((0, 0, 1))


def rot(bone, axis_world, deg):
    """Kemiği dinlenme halindeki dünya ekseni etrafında döndürür (derece)."""
    b = pb[bone]
    local = b.bone.matrix_local.to_3x3().inverted() @ Vector(axis_world)
    return Quaternion(local.normalized(), math.radians(deg))


def key_pose(frame, pose, root_z=0.0, root_y=0.0):
    for b in pb:
        b.rotation_quaternion = Quaternion()
        b.location = Vector()
    for bone, quats in pose.items():
        q = Quaternion()
        for qq in quats:
            q = q @ qq
        pb[bone].rotation_quaternion = q
    pb["Hips"].location = pb["Hips"].bone.matrix_local.to_3x3().inverted() @ Vector((0, root_y, root_z))
    for b in pb:
        b.keyframe_insert("rotation_quaternion", frame=frame)
        b.keyframe_insert("location", frame=frame)


def make_action(name, length, fn, step=1, loop=True):
    act = bpy.data.actions.new(name)
    act.use_fake_user = True
    arm.animation_data_create()
    arm.animation_data.action = act
    frames = list(range(0, length + 1, step))
    if frames[-1] != length:
        frames.append(length)
    for f in frames:
        t = (f % length) / length if loop else f / length
        pose, z, y = fn(t)
        key_pose(f, pose, z, y)
    act.frame_range = (0, length)
    return act


def S(t, ph=0.0):
    return math.sin(2 * math.pi * (t + ph))


def gait(t, stride, lift, bounce, lean, arm_sw, knee, speed_tag):
    # sol bacak ileri giderken sağ kol ileri
    L = S(t); R = S(t, 0.5)
    pose = {
        "Hips": [rot("Hips", RZ, 6 * S(t) * (1 if speed_tag else 0.7)), rot("Hips", RX, -lean * 0.3)],
        "Spine": [rot("Spine", RX, -lean * 0.5), rot("Spine", RZ, -5 * S(t))],
        "Chest": [rot("Chest", RX, -lean * 0.4), rot("Chest", RZ, -6 * S(t))],
        "Neck": [rot("Neck", RX, lean * 0.6)],
        "Head": [rot("Head", RZ, 3 * S(t)), rot("Head", RX, lean * 0.3)],
    }
    for s, ph, sign in (("L", 0.0, 1), ("R", 0.5, -1)):
        sw = S(t, ph)                     # +1 = bacak ileri
        up = max(0.0, -S(t, ph + 0.25))    # öne gelirken bacak bükülür
        pose[f"Thigh.{s}"] = [rot(f"Thigh.{s}", RX, stride * sw)]
        pose[f"Shin.{s}"] = [rot(f"Shin.{s}", RX, knee * 0.25 + knee * up)]
        pose[f"Foot.{s}"] = [rot(f"Foot.{s}", RX, 10 * S(t, ph + 0.1) + 5)]
        arm_s = S(t, ph + 0.5)            # karşı kol
        pose[f"UpperArm.{s}"] = [rot(f"UpperArm.{s}", RX, arm_sw * arm_s), rot(f"UpperArm.{s}", RY, -8 * sign)]
        pose[f"Forearm.{s}"] = [rot(f"Forearm.{s}", RX, -(arm_sw * 0.9 + arm_sw * 0.4 * max(0, -arm_s)))]
        pose[f"Hand.{s}"] = [rot(f"Hand.{s}", RX, 8)]
    z = -bounce * 0.5 + bounce * abs(S(t * 2, 0.25)) * 0 + bounce * 0.5 * S(t * 2, 0.25)
    return pose, z, 0.0


def idle(t):
    br = S(t)
    pose = {
        "Spine": [rot("Spine", RX, 1.5 * br)],
        "Chest": [rot("Chest", RX, 2.0 * br)],
        "Neck": [rot("Neck", RX, -1.0 * br)],
        "Head": [rot("Head", RZ, 6 * S(t, 0.2)), rot("Head", RX, 2 * S(t * 2))],
    }
    for s, sign in (("L", 1), ("R", -1)):
        pose[f"UpperArm.{s}"] = [rot(f"UpperArm.{s}", RY, (-6 - 1.5 * br) * sign), rot(f"UpperArm.{s}", RX, 3)]
        pose[f"Forearm.{s}"] = [rot(f"Forearm.{s}", RX, -(14 + 2 * br))]
        pose[f"Hand.{s}"] = [rot(f"Hand.{s}", RX, 6)]
        pose[f"Thigh.{s}"] = [rot(f"Thigh.{s}", RX, 3), rot(f"Thigh.{s}", RY, 2 * sign)]
        pose[f"Shin.{s}"] = [rot(f"Shin.{s}", RX, 6)]
        pose[f"Foot.{s}"] = [rot(f"Foot.{s}", RX, 3)]
    return pose, -0.012 - 0.006 * (br + 1) * 0.5, 0.0


def walk(t):
    return gait(t, stride=26, lift=0, bounce=0.035, lean=6, arm_sw=24, knee=34, speed_tag=False)


def run(t):
    pose, z, y = gait(t, stride=42, lift=0, bounce=0.06, lean=16, arm_sw=40, knee=70, speed_tag=True)
    for s in ("L", "R"):
        pose[f"Forearm.{s}"] = [rot(f"Forearm.{s}", RX, -(75 + 15 * S(t, 0.5 if s == "L" else 0)))]
    return pose, z - 0.03, y


def ease(x):
    x = max(0.0, min(1.0, x))
    return x * x * (3 - 2 * x)


def hit(t):
    # geri sarsıl, sonra toparlan
    k = ease(t / 0.25) if t < 0.25 else 1.0 - ease((t - 0.25) / 0.75)
    pose = {
        "Hips": [rot("Hips", RX, 6 * k)],
        "Spine": [rot("Spine", RX, 14 * k), rot("Spine", RZ, 6 * k)],
        "Chest": [rot("Chest", RX, 12 * k)],
        "Head": [rot("Head", RX, 18 * k), rot("Head", RZ, -10 * k)],
    }
    for s, sign in (("L", 1), ("R", -1)):
        pose[f"UpperArm.{s}"] = [rot(f"UpperArm.{s}", RY, -(10 + 45 * k) * sign), rot(f"UpperArm.{s}", RX, 35 * k)]
        pose[f"Forearm.{s}"] = [rot(f"Forearm.{s}", RX, -(15 + 60 * k))]
        pose[f"Thigh.{s}"] = [rot(f"Thigh.{s}", RX, 18 * k if s == "L" else -8 * k)]
        pose[f"Shin.{s}"] = [rot(f"Shin.{s}", RX, 30 * k)]
    return pose, -0.10 * k, 0.06 * k


def win(t):
    k = ease(t / 0.3)
    bob = S(t * 2) * 0.5 + 0.5 if t > 0.3 else 0
    pose = {
        "Spine": [rot("Spine", RX, 8 * k)],
        "Chest": [rot("Chest", RX, 6 * k)],
        "Head": [rot("Head", RX, 14 * k)],
    }
    for s, sign in (("L", 1), ("R", -1)):
        pose[f"UpperArm.{s}"] = [rot(f"UpperArm.{s}", RY, -(150 + 10 * bob) * sign * k)]
        pose[f"Forearm.{s}"] = [rot(f"Forearm.{s}", RY, -20 * sign * k)]
        pose[f"Thigh.{s}"] = [rot(f"Thigh.{s}", RY, 4 * sign * k)]
    return pose, 0.04 * k * bob, 0.0


def caught(t):
    # dizlerin üstüne çök
    k = ease(t / 0.6)
    pose = {
        "Hips": [rot("Hips", RX, -10 * k)],
        "Spine": [rot("Spine", RX, -18 * k)],
        "Chest": [rot("Chest", RX, -16 * k)],
        "Neck": [rot("Neck", RX, -18 * k)],
        "Head": [rot("Head", RX, -15 * k)],
    }
    for s, sign in (("L", 1), ("R", -1)):
        pose[f"Thigh.{s}"] = [rot(f"Thigh.{s}", RX, -8 * k), rot(f"Thigh.{s}", RY, 5 * sign * k)]
        pose[f"Shin.{s}"] = [rot(f"Shin.{s}", RX, 100 * k)]
        pose[f"Foot.{s}"] = [rot(f"Foot.{s}", RX, 40 * k)]
        pose[f"UpperArm.{s}"] = [rot(f"UpperArm.{s}", RX, 20 * k), rot(f"UpperArm.{s}", RY, -8 * sign)]
        pose[f"Forearm.{s}"] = [rot(f"Forearm.{s}", RX, -25 * k)]
    return pose, -0.44 * k, 0.12 * k


acts = [
    make_action("Idle", 72, idle, step=3),
    make_action("Walk", 24, walk, step=1),
    make_action("Run", 18, run, step=1),
    make_action("Hit", 24, hit, step=1, loop=False),
    make_action("Win", 48, win, step=2, loop=False),
    make_action("Caught", 40, caught, step=2, loop=False),
]
for a in acts:
    for fc in a.fcurves if hasattr(a, "fcurves") else []:
        for kp in fc.keyframe_points:
            kp.interpolation = 'BEZIER'

arm.animation_data.action = bpy.data.actions["Idle"]
bpy.context.view_layer.update()

import os
os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.save_as_mainfile(filepath=f"{OUT}/IZ_Denek.blend")
export_fbx(f"{OUT}/IZ_Denek.fbx", anim=True)
print("TRIS", sum(len(p.vertices) - 2 for p in body.data.polygons), "MATS", [m.name for m in body.data.materials])
