"""İZ modelleri için ortak Blender yardımcıları (bpy 5.x, arka planda çalışır)."""
import bpy, bmesh, math
from mathutils import Vector, Matrix, Euler

# ───────── PALET ─────────
# isim: (renk RGB 0-1, metallic, roughness, emission gücü)
PALETTE = {
    "IZ_MetalKoyu":   ((0.055, 0.070, 0.082), 0.6, 0.45, 0.0),
    "IZ_MetalOrta":   ((0.16, 0.19, 0.21),    0.6, 0.40, 0.0),
    "IZ_MetalAcik":   ((0.55, 0.60, 0.62),    0.7, 0.30, 0.0),
    "IZ_Panel":       ((0.80, 0.83, 0.82),    0.1, 0.55, 0.0),
    "IZ_Kaucuk":      ((0.025, 0.028, 0.03),  0.0, 0.85, 0.0),
    "IZ_Kumas":       ((0.20, 0.23, 0.25),    0.0, 0.80, 0.0),
    "IZ_Takim":       ((0.24, 0.83, 0.75),    0.2, 0.45, 0.0),   # oyunda 07 turkuaz / 13 turuncu yapılır
    "IZ_Vizor":       ((0.24, 0.83, 0.75),    0.0, 0.10, 4.0),   # oyunda takım rengine boyanır
    "IZ_IsikTurkuaz": ((0.24, 0.83, 0.75),    0.0, 0.30, 3.0),
    "IZ_IsikTuruncu": ((1.00, 0.68, 0.32),    0.0, 0.30, 3.0),
    "IZ_IsikKirmizi": ((1.00, 0.30, 0.26),    0.0, 0.30, 3.0),
    "IZ_IsikBeyaz":   ((0.90, 0.95, 1.00),    0.0, 0.30, 3.0),
    "IZ_Ekran":       ((0.20, 0.75, 0.70),    0.0, 0.20, 2.0),
    "IZ_Uyari":       ((0.95, 0.70, 0.10),    0.1, 0.50, 0.0),
    "IZ_Cam":         ((0.45, 0.80, 0.80),    0.0, 0.05, 0.6),
    "IZ_Zemin":       ((0.10, 0.12, 0.13),    0.3, 0.60, 0.0),
    "IZ_Duvar":       ((0.62, 0.66, 0.66),    0.1, 0.60, 0.0),
}


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    s = bpy.context.scene
    s.unit_settings.system = 'METRIC'
    s.unit_settings.scale_length = 1.0


def mat(name):
    m = bpy.data.materials.get(name)
    if m: return m
    col, metal, rough, emit = PALETTE[name]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = (*col, 1)
    b.inputs["Metallic"].default_value = metal
    b.inputs["Roughness"].default_value = rough
    if emit > 0:
        b.inputs["Emission Color"].default_value = (*col, 1)
        b.inputs["Emission Strength"].default_value = emit
    m.diffuse_color = (*[min(1, c * (1.6 if emit else 1.0)) for c in col], 1)  # workbench önizleme
    return m


def _obj(name, bm, material, parent=None):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    if material:
        me.materials.append(mat(material))
    if parent:
        ob.parent = parent
    return ob


def box(name, size, loc=(0, 0, 0), material="IZ_MetalOrta", bevel=0.0, rot=(0, 0, 0), parent=None, segs=1):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=Vector(size), verts=bm.verts)
    if bevel > 0:
        bmesh.ops.bevel(bm, geom=bm.edges[:] + bm.verts[:], offset=bevel, segments=segs, affect='EDGES', profile=0.5)
    ob = _obj(name, bm, material, parent)
    ob.location = loc
    ob.rotation_euler = Euler([math.radians(a) for a in rot])
    return ob


def cyl(name, r, h, loc=(0, 0, 0), material="IZ_MetalOrta", verts=16, rot=(0, 0, 0), r2=None, bevel=0.0, parent=None, cap=True):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=cap, cap_tris=False, segments=verts, radius1=r, radius2=r if r2 is None else r2, depth=h)
    if bevel > 0:
        rim = [e for e in bm.edges if len(e.link_faces) == 2 and abs(e.link_faces[0].normal.z) > 0.5 or (len(e.link_faces) == 2 and abs(e.link_faces[1].normal.z) > 0.5)]
        bmesh.ops.bevel(bm, geom=rim, offset=bevel, segments=1, affect='EDGES')
    ob = _obj(name, bm, material, parent)
    ob.location = loc
    ob.rotation_euler = Euler([math.radians(a) for a in rot])
    return ob


def sphere(name, r, loc=(0, 0, 0), material="IZ_MetalOrta", seg=16, rings=10, scale=(1, 1, 1), parent=None):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=rings, radius=r)
    bmesh.ops.scale(bm, vec=Vector(scale), verts=bm.verts)
    ob = _obj(name, bm, material, parent)
    ob.location = loc
    return ob


def torus(name, R, r, loc=(0, 0, 0), material="IZ_MetalOrta", seg=24, seg2=6, rot=(0, 0, 0), parent=None):
    bm = bmesh.new()
    verts = []
    for i in range(seg):
        a = 2 * math.pi * i / seg
        ring = []
        for j in range(seg2):
            b = 2 * math.pi * j / seg2
            p = Vector(((R + r * math.cos(b)) * math.cos(a), (R + r * math.cos(b)) * math.sin(a), r * math.sin(b)))
            ring.append(bm.verts.new(p))
        verts.append(ring)
    for i in range(seg):
        for j in range(seg2):
            a, b = verts[i][j], verts[(i + 1) % seg][j]
            c, d = verts[(i + 1) % seg][(j + 1) % seg2], verts[i][(j + 1) % seg2]
            bm.faces.new((a, b, c, d))
    ob = _obj(name, bm, material, parent)
    ob.location = loc
    ob.rotation_euler = Euler([math.radians(a) for a in rot])
    return ob


def prism(name, pts2d, depth, loc=(0, 0, 0), material="IZ_MetalOrta", axis='Y', parent=None, bevel=0.0):
    """2B çokgeni (x,z) derinlik boyunca uzatır (varsayılan Y ekseni)."""
    bm = bmesh.new()
    a = [bm.verts.new((x, -depth / 2, z)) for x, z in pts2d]
    b = [bm.verts.new((x, depth / 2, z)) for x, z in pts2d]
    bm.faces.new(a[::-1]); bm.faces.new(b)
    n = len(pts2d)
    for i in range(n):
        bm.faces.new((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if bevel > 0:
        bmesh.ops.bevel(bm, geom=bm.edges[:], offset=bevel, segments=1, affect='EDGES')
    ob = _obj(name, bm, material, parent)
    if axis == 'X':
        ob.rotation_euler = (0, 0, math.radians(90))
    ob.location = loc
    return ob


def apply_all(obs=None):
    obs = obs or [o for o in bpy.context.scene.objects if o.type == 'MESH']
    for o in obs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    for o in obs:
        o.select_set(False)


def join(name, obs, keep_origin=None):
    """Nesneleri birleştirir; malzemeler korunur. keep_origin: (x,y,z) yeni orijin."""
    obs = [o for o in obs if o]
    for o in bpy.context.selected_objects:
        o.select_set(False)
    for o in obs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    if len(obs) > 1:
        bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active
    ob.name = name
    ob.data.name = name
    # aynı isimli malzeme yuvalarını sadeleştir
    bpy.ops.object.select_all(action='DESELECT')
    if keep_origin is not None:
        bpy.context.scene.cursor.location = keep_origin
        ob.select_set(True)
        bpy.context.view_layer.objects.active = ob
        bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
        ob.select_set(False)
    shade(ob)
    return ob


def shade(ob, angle=35):
    me = ob.data
    for p in me.polygons:
        p.use_smooth = True
    try:
        ob.select_set(True)
        bpy.context.view_layer.objects.active = ob
        bpy.ops.object.shade_auto_smooth(angle=math.radians(angle))
        ob.select_set(False)
    except Exception:
        for p in me.polygons:
            p.use_smooth = False


def clean_materials(ob):
    """Birleştirmeden sonra tekrar eden malzeme yuvalarını tek yuvaya indirir."""
    me = ob.data
    names = [m.name for m in me.materials]
    uniq = []
    remap = {}
    for i, n in enumerate(names):
        if n not in uniq:
            uniq.append(n)
        remap[i] = uniq.index(n)
    if len(uniq) == len(names):
        return
    idx = [remap[p.material_index] for p in me.polygons]
    while len(me.materials) > 0:
        me.materials.pop(index=len(me.materials) - 1)
    for n in uniq:
        me.materials.append(bpy.data.materials[n])
    for p, i in zip(me.polygons, idx):
        p.material_index = i


def empty(name, loc=(0, 0, 0), parent=None):
    e = bpy.data.objects.new(name, None)
    bpy.context.scene.collection.objects.link(e)
    e.location = loc
    if parent:
        e.parent = parent
    return e


def export_fbx(path, anim=False):
    for o in bpy.context.scene.objects:
        if o.type == 'MESH':
            clean_materials(o)
    kw = dict(filepath=path, use_selection=False, apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS',
              axis_forward='-Z', axis_up='Y', object_types={'MESH', 'EMPTY', 'ARMATURE'},
              use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False,
              bake_anim=anim, path_mode='AUTO')
    if anim:
        kw.update(bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True,
                  bake_anim_simplify_factor=0.0, armature_nodetype='NULL')
    bpy.ops.export_scene.fbx(**kw)


def preview(path, target=(0, 0, 0.6), dist=4.0, elev=18, azim=-35, lens=50, res=(900, 900), ortho=None):
    s = bpy.context.scene
    s.render.engine = 'BLENDER_WORKBENCH'
    s.display.shading.light = 'STUDIO'
    s.display.shading.color_type = 'MATERIAL'
    s.display.shading.show_cavity = True
    s.display.shading.cavity_type = 'BOTH'
    s.display.shading.show_shadows = True
    s.display.shading.show_object_outline = True
    s.display.shading.background_type = 'VIEWPORT'
    s.display.shading.background_color = (0.04, 0.06, 0.07)
    s.render.resolution_x, s.render.resolution_y = res
    s.render.film_transparent = False
    world = bpy.data.worlds.new("w") if not s.world else s.world
    s.world = world
    world.color = (0.04, 0.06, 0.07)
    cam_data = bpy.data.cameras.new("PrevCam")
    cam_data.lens = lens
    if ortho:
        cam_data.type = 'ORTHO'; cam_data.ortho_scale = ortho
    cam = bpy.data.objects.new("PrevCam", cam_data)
    s.collection.objects.link(cam)
    t = Vector(target)
    e, a = math.radians(elev), math.radians(azim)
    cam.location = t + Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e))) * dist
    d = t - cam.location
    cam.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
    s.camera = cam
    s.render.filepath = path
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam)
