"""Playable operators. Segmented, rig-free bodies so Unity can pose them procedurally (walk, crouch, prone, IK arms).
+Y forward, +Z up, origin between the feet. Each limb part's origin sits at its joint; at rest limbs hang straight down.
Parts: Hips, Torso, Head, UpperArmL/R, ForearmL/R (incl. glove), ThighL/R, ShinL/R (incl. boot).
Empties: Origin/Front/Top/Right, Eye, ShoulderL/R, ElbowL/R, HandL/R, HipL/R, KneeL/R, AnkleL/R."""
import bpy, bmesh, math, os, sys
sys.path.insert(0, os.path.dirname(__file__))
from lib import *

# name: uniform camo, vest, helmet, extra
OPERATORS = {
    "Hawk":  dict(uniform="Camo_Desert", vest="Vest_Tan", helmet="Helmet_Tan", pack="Vest_Tan", goggles=True),
    "Viper": dict(uniform="Camo_Wood", vest="Vest_Olive", helmet="Helmet_Olive", pack="Vest_Olive", goggles=False),
    "Ghost": dict(uniform="Camo_Urban", vest="Vest_Black", helmet="Helmet_Black", pack="Vest_Black", goggles=True),
    "Frost": dict(uniform="Camo_Snow", vest="Vest_White", helmet="Helmet_White", pack="Vest_White", goggles=True),
}

S = dict(hipZ=0.97, neckZ=1.47, headZ=1.63, shX=0.205, shZ=1.43, upper=0.29, fore=0.25, hand=0.09, hipX=0.095, thigh=0.45, shin=0.44)

def uv(ob):
    bpy.ops.object.select_all(action="DESELECT"); ob.select_set(True); bpy.context.view_layer.objects.active = ob
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.02)
    bpy.ops.object.mode_set(mode="OBJECT")

def limb(name, pts, radii, mat_, pivot):
    o = skin_body(name, pts, [(i, i + 1) for i in range(len(pts) - 1)], radii, mat_, 2)
    set_origin(o, pivot)
    return o

def build(name, spec):
    reset()
    root = bpy.data.objects.new("Op_" + name, None); bpy.context.scene.collection.objects.link(root)
    u, v, h = spec["uniform"], spec["vest"], spec["helmet"]
    z0 = S["hipZ"]
    # --- hips (belt + pelvis)
    hips = [skin_body("pelvis", [(0, 0, z0 - 0.06), (0, 0, z0 + 0.1)], [(0, 1)], [(0.17, 0.11), (0.165, 0.1)], u, 2),
            box("belt", (0.36, 0.24, 0.06), (0, 0, z0 + 0.06), "Polymer", 0.02),
            box("holster", (0.06, 0.1, 0.18), (0.2, -0.02, z0 - 0.02), "Polymer", 0.015),
            box("dumppouch", (0.12, 0.08, 0.12), (-0.16, -0.12, z0), v, 0.02)]
    H = join("Hips", hips); set_origin(H, (0, 0, z0)); uv(H)
    # --- torso: body + plate carrier + pouches + pack
    t = [skin_body("chest", [(0, 0, z0 + 0.08), (0, 0.01, z0 + 0.28), (0, 0.0, S["shZ"] - 0.04), (0, 0, S["neckZ"])], [(0, 1), (1, 2), (2, 3)],
                   [(0.16, 0.1), (0.16, 0.105), (0.205, 0.115), (0.065, 0.065)], u, 2),
         box("plateF", (0.34, 0.07, 0.36), (0, 0.11, z0 + 0.3), v, 0.03),
         box("plateB", (0.34, 0.06, 0.38), (0, -0.12, z0 + 0.3), v, 0.03),
         box("cummer", (0.42, 0.24, 0.12), (0, 0, z0 + 0.18), v, 0.035)]
    for i, x in enumerate((-0.11, 0, 0.11)):  # magazine pouches
        t.append(box("mp", (0.085, 0.06, 0.13), (x, 0.17, z0 + 0.22), v, 0.012))
    t += [box("radio", (0.07, 0.05, 0.15), (-0.18, 0.03, z0 + 0.33), "Polymer", 0.01),
          cyl("antenna", 0.004, 0.25, (-0.19, 0.03, z0 + 0.5), axis="Z", rot=(0, 0, 0), material="Polymer", seg=6),
          box("pack", (0.3, 0.14, 0.34), (0, -0.21, z0 + 0.32), spec["pack"], 0.04),
          box("collar", (0.2, 0.16, 0.05), (0, 0, S["neckZ"] - 0.02), v, 0.02),
          box("flag", (0.08, 0.005, 0.05), (0.2, 0.0, S["shZ"] - 0.12), "Paint_Red", 0.002)]
    T = join("Torso", t); set_origin(T, (0, 0, z0 + 0.1)); uv(T)
    # --- head: balaclava head, helmet with rails, headset, NVG mount, goggles
    hz = S["headZ"]
    hd = [sphere("skull", 0.1, (0, 0.005, hz), u if False else "Balaclava", scale=(0.92, 1.0, 1.12), seg=20),
          sphere("helmet", 0.125, (0, -0.005, hz + 0.035), h, scale=(1.0, 1.08, 0.82), seg=24),
          box("rim", (0.25, 0.27, 0.03), (0, -0.01, hz - 0.005), h, 0.012),
          box("railL", (0.015, 0.14, 0.025), (-0.118, 0, hz + 0.03), "Polymer", 0.004),
          box("railR", (0.015, 0.14, 0.025), (0.118, 0, hz + 0.03), "Polymer", 0.004),
          box("cupL", (0.04, 0.08, 0.09), (-0.105, -0.005, hz - 0.03), "Polymer", 0.015),
          box("cupR", (0.04, 0.08, 0.09), (0.105, -0.005, hz - 0.03), "Polymer", 0.015),
          box("nvg", (0.06, 0.03, 0.04), (0, 0.12, hz + 0.07), "Polymer", 0.01)]
    if spec["goggles"]:
        hd += [box("goggle", (0.18, 0.04, 0.05), (0, 0.1, hz + 0.01), "Lens", 0.015), box("strap", (0.215, 0.18, 0.025), (0, 0.0, hz + 0.01), "Polymer", 0.006)]
    else:
        hd += [box("shades", (0.15, 0.025, 0.035), (0, 0.098, hz + 0.015), "Lens", 0.01)]
    Hd = join("Head", hd); set_origin(Hd, (0, 0, S["neckZ"] + 0.03)); uv(Hd)
    # --- arms (hanging down)
    for side, sx in (("L", -1), ("R", 1)):
        x = sx * S["shX"]; sz = S["shZ"]; ez = sz - S["upper"]; wz = ez - S["fore"]
        ua = [skin_body("ua", [(x, 0, sz), (x, 0, ez)], [(0, 1)], [0.058, 0.046], u, 2),
              sphere("shoulderpad", 0.06, (x + sx * 0.01, 0, sz - 0.02), u, scale=(1.0, 1.0, 0.9), seg=12)]
        UA = join("UpperArm" + side, ua); set_origin(UA, (x, 0, sz)); uv(UA)
        fa = [skin_body("fa", [(x, 0, ez), (x, 0, wz)], [(0, 1)], [0.044, 0.035], u, 2),
              box("elbowpad", (0.07, 0.06, 0.07), (x, -0.025, ez), "Polymer", 0.02),
              box("glove", (0.055, 0.085, 0.1), (x, 0.01, wz - 0.045), "Glove", 0.02),
              box("thumb", (0.02, 0.03, 0.045), (x - sx * 0.02, 0.045, wz - 0.03), "Glove", 0.008)]
        FA = join("Forearm" + side, fa); set_origin(FA, (x, 0, ez)); uv(FA)
        for o in (UA, FA): o.parent = root
        empty("Shoulder" + side, (x, 0, sz), root); empty("Elbow" + side, (x, 0, ez), root); empty("Hand" + side, (x, 0.01, wz - S["hand"] * 0.6), root)
    # --- legs
    for side, sx in (("L", -1), ("R", 1)):
        x = sx * S["hipX"]; kz = z0 - S["thigh"]; az = kz - S["shin"]
        th = [skin_body("th", [(x, 0, z0 - 0.02), (x, 0.0, kz)], [(0, 1)], [0.085, 0.06], u, 2),
              box("thighpouch", (0.05, 0.1, 0.12), (x + sx * 0.08, 0.0, z0 - 0.18), v, 0.015)]
        TH = join("Thigh" + side, th); set_origin(TH, (x, 0, z0 - 0.02)); uv(TH)
        sh = [skin_body("sh", [(x, 0, kz), (x, 0, az + 0.04)], [(0, 1)], [0.058, 0.045], u, 2),
              box("kneepad", (0.1, 0.06, 0.1), (x, 0.055, kz - 0.02), "Polymer", 0.025),
              box("boot", (0.1, 0.27, 0.18), (x, 0.05, 0.09), "Boot", 0.03),
              box("sole", (0.11, 0.28, 0.025), (x, 0.05, 0.012), "Rubber", 0.008)]
        SH = join("Shin" + side, sh); set_origin(SH, (x, 0, kz)); uv(SH)
        for o in (TH, SH): o.parent = root
        empty("Hip" + side, (x, 0, z0 - 0.02), root); empty("Knee" + side, (x, 0, kz), root); empty("Ankle" + side, (x, 0, 0.08), root)
    for o in (H, T, Hd): o.parent = root
    orient_empties(root, 0.3)
    empty("Eye", (0, 0.09, hz + 0.01), root)
    return root

def preview(path):
    scn = bpy.context.scene
    scn.render.engine = "CYCLES"; scn.cycles.samples = 24
    scn.render.resolution_x, scn.render.resolution_y = 1400, 700
    w = bpy.data.worlds.new("w"); w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (0.5, 0.52, 0.55, 1); scn.world = w
    cam = bpy.data.objects.new("c", bpy.data.cameras.new("c")); scn.collection.objects.link(cam); scn.camera = cam
    cam.data.type = "ORTHO"; cam.data.ortho_scale = 4.0; cam.location = (0, 6, 0.95); cam.rotation_euler = (math.radians(90), 0, math.radians(180))
    sun = bpy.data.objects.new("s", bpy.data.lights.new("s", "SUN")); scn.collection.objects.link(sun); sun.data.energy = 3.5; sun.rotation_euler = (0.7, 0.2, 2.6)
    scn.render.filepath = path; bpy.ops.render.render(write_still=True)

if __name__ == "__main__":
    out = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else "/tmp/ops"
    prev = "preview" in sys.argv
    os.makedirs(out, exist_ok=True)
    for n, spec in OPERATORS.items():
        build(n, spec)
        export_fbx(os.path.join(out, "Op_" + n + ".fbx"))
        print("OK", n)
    if prev:
        reset()
        for i, n in enumerate(OPERATORS):
            bpy.ops.import_scene.fbx(filepath=os.path.join(out, "Op_" + n + ".fbx"))
            for o in bpy.context.selected_objects:
                if o.parent is None: o.location.x += (i - 1.5) * 0.95
        for m in bpy.data.materials:
            c = {"camo_desert": (0.6, 0.5, 0.35), "camo_wood": (0.3, 0.33, 0.2), "camo_urban": (0.25, 0.26, 0.28), "camo_snow": (0.85, 0.86, 0.88),
                 "vest_tan": (0.5, 0.42, 0.3), "vest_olive": (0.22, 0.25, 0.15), "vest_black": (0.05, 0.05, 0.05), "vest_white": (0.8, 0.8, 0.82),
                 "helmet_tan": (0.55, 0.47, 0.34), "helmet_olive": (0.24, 0.27, 0.17), "helmet_black": (0.06, 0.06, 0.06), "helmet_white": (0.9, 0.9, 0.9),
                 "balaclava": (0.08, 0.08, 0.08), "glove": (0.12, 0.11, 0.1), "boot": (0.2, 0.15, 0.1), "lens": (0.05, 0.1, 0.12)}
            for k, col in c.items():
                if m.name.lower().startswith(k):
                    m.use_nodes = True; m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (*col, 1)
        preview(os.path.join(out, "prev.png"))
