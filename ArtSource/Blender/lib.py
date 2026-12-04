"""Small modelling toolkit for the Deadeye Blender generators (Blender 4.5)."""
import bpy, bmesh, math
from mathutils import Vector, Matrix, Euler

MATS = {}
FINISH = {  # viewport/preview colours; Unity remaps by material name
 "Gunmetal": (0.11, 0.115, 0.12, 0.85, 0.45), "Blued": (0.08, 0.09, 0.11, 0.9, 0.3), "Steel": (0.55, 0.56, 0.58, 0.95, 0.35),
 "Polymer": (0.07, 0.07, 0.075, 0.0, 0.7), "Tan": (0.55, 0.47, 0.34, 0, 0.7), "Wood": (0.36, 0.18, 0.08, 0, 0.5),
 "Glass": (0.25, 0.4, 0.45, 0.0, 0.05), "Lens": (0.05, 0.12, 0.15, 0.2, 0.05), "Rubber": (0.04, 0.04, 0.04, 0, 0.85),
 "Brass": (0.78, 0.6, 0.25, 1, 0.3), "Emit_Red": (1, 0.1, 0.05, 0, 0.5), "Emit": (0.6, 0.9, 1.0, 0, 0.5),
}

def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    MATS.clear()

def mat(name, color=None):
    if name in MATS: return MATS[name]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    c = color or FINISH.get(name.split("_")[0] if name not in FINISH else name, (0.5, 0.5, 0.5, 0, 0.5))
    if len(c) == 3: c = (*c, 0, 0.5)
    bsdf.inputs["Base Color"].default_value = (c[0], c[1], c[2], 1)
    bsdf.inputs["Metallic"].default_value = c[3]
    bsdf.inputs["Roughness"].default_value = c[4]
    if name.startswith("Emit"):
        bsdf.inputs["Emission Color"].default_value = (c[0], c[1], c[2], 1)
        bsdf.inputs["Emission Strength"].default_value = 4
    MATS[name] = m
    return m

def _obj(name, bm, material, loc=(0, 0, 0)):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    ob.location = loc
    if material: ob.data.materials.append(mat(material) if isinstance(material, str) else material)
    return ob

def box(name, size, loc=(0, 0, 0), material="Gunmetal", bevel=0.0, rot=(0, 0, 0), taper=None):
    """size = (x width, y length, z height). taper = (sx, sz) scale of the +Y face."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co.x *= size[0]; v.co.y *= size[1]; v.co.z *= size[2]
        if taper and v.co.y > 0:
            v.co.x *= taper[0]; v.co.z *= taper[1]
    ob = _obj(name, bm, material, loc)
    ob.rotation_euler = Euler([math.radians(a) for a in rot])
    if bevel > 0: add_bevel(ob, bevel)
    return ob

def cyl(name, r, length, loc=(0, 0, 0), axis="Y", material="Gunmetal", seg=24, r2=None, bevel=0.0, rot=None):
    """Cylinder/cone along an axis, centred on loc."""
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=seg, radius1=r, radius2=r if r2 is None else r2, depth=length)
    ob = _obj(name, bm, material, loc)
    if rot is not None: ob.rotation_euler = Euler([math.radians(a) for a in rot])
    elif axis == "Y": ob.rotation_euler = (math.radians(-90), 0, 0)
    elif axis == "X": ob.rotation_euler = (0, math.radians(90), 0)
    if bevel > 0: add_bevel(ob, bevel)
    return ob

def tube(name, r_out, r_in, length, loc=(0, 0, 0), material="Gunmetal", seg=24):
    o = cyl(name, r_out, length, loc, material=material, seg=seg)
    i = cyl(name + "_in", r_in, length * 1.05, loc, material=material, seg=seg)
    boolean(o, i)
    return o

def sphere(name, r, loc=(0, 0, 0), material="Gunmetal", scale=(1, 1, 1), seg=16):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=max(6, seg // 2), radius=r)
    ob = _obj(name, bm, material, loc)
    ob.scale = scale
    return ob

def add_bevel(ob, w, seg=2):
    m = ob.modifiers.new("bevel", "BEVEL")
    m.width = w; m.segments = seg; m.limit_method = "ANGLE"; m.angle_limit = math.radians(40)
    m.harden_normals = False
    return m

def boolean(ob, cutter, op="DIFFERENCE"):
    m = ob.modifiers.new("bool", "BOOLEAN")
    m.object = cutter; m.operation = op; m.solver = "EXACT"
    apply_all(ob)
    bpy.data.objects.remove(cutter, do_unlink=True)

def apply_all(ob):
    bpy.context.view_layer.objects.active = ob
    for o in bpy.context.selected_objects: o.select_set(False)
    ob.select_set(True)
    for m in list(ob.modifiers):
        try: bpy.ops.object.modifier_apply(modifier=m.name)
        except Exception as e: ob.modifiers.remove(m)

def join(name, objs, parent=None):
    objs = [o for o in objs if o is not None]
    if not objs: return None
    for o in objs: apply_all(o)
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    if len(objs) > 1: bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active
    ob.name = name; ob.data.name = name
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    smooth(ob)
    if parent: ob.parent = parent
    return ob

def smooth(ob, angle=35):
    bpy.ops.object.select_all(action="DESELECT")
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    try:
        bpy.ops.object.shade_smooth_by_angle(angle=math.radians(angle))
    except Exception:
        for p in ob.data.polygons: p.use_smooth = True

def set_origin(ob, point):
    """Move object origin to world point without moving geometry."""
    p = Vector(point)
    ob.data.transform(Matrix.Translation(ob.location - p))
    ob.location = p

def empty(name, loc, parent=None, size=0.02):
    e = bpy.data.objects.new(name, None)
    e.empty_display_size = size
    e.location = loc
    bpy.context.scene.collection.objects.link(e)
    if parent: e.parent = parent
    return e

def orient_empties(root, scale=0.2):
    empty("Origin", (0, 0, 0), root)
    empty("Front", (0, scale, 0), root)
    empty("Top", (0, 0, scale), root)
    empty("Right", (scale, 0, 0), root)

def export_fbx(path, objs=None):
    bpy.ops.object.select_all(action="DESELECT")
    for o in (objs or bpy.context.scene.objects): o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_scale_options="FBX_SCALE_ALL",
                             object_types={"MESH", "EMPTY"}, mesh_smooth_type="FACE", add_leaf_bones=False,
                             use_mesh_modifiers=True, axis_forward="-Z", axis_up="Y", bake_space_transform=False,
                             path_mode="STRIP")

def skin_body(name, verts, edges, radii, material, subdiv=2, loc=(0, 0, 0)):
    """Organic shape from a vertex skeleton using the Skin modifier (animals, people)."""
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, edges, [])
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    ob.location = loc
    sk = ob.modifiers.new("skin", "SKIN")
    for i, r in enumerate(radii):
        ob.data.skin_vertices[0].data[i].radius = r if isinstance(r, (tuple, list)) else (r, r)
    ob.data.skin_vertices[0].data[0].use_root = True
    sd = ob.modifiers.new("sub", "SUBSURF"); sd.levels = subdiv; sd.render_levels = subdiv
    ob.data.materials.append(mat(material) if isinstance(material, str) else material)
    apply_all(ob)
    smooth(ob, 60)
    return ob


def prism(name, pts, width, material="Polymer", bevel=0.0, x=0.0):
    """Extrude a side profile [(y,z),...] (counter-clockwise or clockwise) along X by width."""
    bm = bmesh.new()
    a = [bm.verts.new((x - width / 2, y, z)) for y, z in pts]
    f = bm.faces.new(a)
    bmesh.ops.recalc_face_normals(bm, faces=[f])
    r = bmesh.ops.extrude_face_region(bm, geom=[f])
    vs = [e for e in r["geom"] if isinstance(e, bmesh.types.BMVert)]
    bmesh.ops.translate(bm, vec=(width, 0, 0), verts=vs)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    ob = _obj(name, bm, material)
    if bevel > 0: add_bevel(ob, bevel, 3)
    return ob
