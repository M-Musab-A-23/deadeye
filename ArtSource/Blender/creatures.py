"""Animals and training mannequins built with the Skin modifier. +Y forward, Z up, origin on the ground.
Legs/arms/wings are separate objects with origins at their joints so Unity can swing them procedurally.
Empties: Origin/Front/Top/Right, Vital (heart-lung), Head."""
import bpy, math, os, sys
sys.path.insert(0, os.path.dirname(__file__))
from lib import *

def chain(name, pts, radii, material, subdiv=2):
    return skin_body(name, pts, [(i, i + 1) for i in range(len(pts) - 1)], radii, material, subdiv)

def leg(name, hip, knee, hoof, r, material, pivot=None):
    o = chain(name, [hip, knee, hoof], [r, r * 0.65, r * 0.45], material)
    set_origin(o, pivot or hip)
    return o

def quadruped(name, spec):
    reset()
    root = bpy.data.objects.new(name, None); bpy.context.scene.collection.objects.link(root)
    m = spec["mat"]
    body = chain("Body", spec["spine"], spec["spine_r"], m)
    parts = [body]
    head = chain("headp", [spec["spine"][-1]] + spec["head"], [spec["spine_r"][-1]] + spec["head_r"], m)
    parts.append(head)
    if "tail" in spec: parts.append(chain("tail", [spec["spine"][0]] + spec["tail"], [spec["spine_r"][0] * 0.4] + spec["tail_r"], m))
    if spec.get("antlers"):
        hx, hy, hz = spec["head"][1]
        for sx in (-1, 1):
            a = chain("ant", [(sx * 0.04, hy - 0.02, hz + 0.05), (sx * 0.15, hy - 0.05, hz + 0.25), (sx * 0.2, hy + 0.05, hz + 0.42)], [0.015, 0.012, 0.006], "Horn", 1)
            b = chain("ant2", [(sx * 0.15, hy - 0.05, hz + 0.25), (sx * 0.1, hy + 0.08, hz + 0.33)], [0.012, 0.005], "Horn", 1)
            parts += [a, b]
    if spec.get("ears"):
        hx, hy, hz = spec["head"][0]
        for sx in (-1, 1):
            parts.append(chain("ear", [(sx * spec["ears"][0], hy, hz + 0.03), (sx * spec["ears"][0] * 1.4, hy - 0.02, hz + spec["ears"][1])], [0.025, 0.01], m, 1))
    b = join("Body", parts); b.parent = root
    hipy, shy, lh, lr = spec["legs"]
    for nm, x, y in (("LegFL", -1, shy), ("LegFR", 1, shy), ("LegBL", -1, hipy), ("LegBR", 1, hipy)):
        xx = x * spec["leg_x"]
        back = y == hipy
        knee = (xx, y + (-0.06 if back else 0.03), lh * 0.5)
        o = leg(nm, (xx, y, lh), knee, (xx, y + (0.02 if back else 0.0), 0.0), lr, m)
        o.parent = root
    orient_empties(root, 0.3)
    empty("Vital", spec["vital"], root); empty("Head", spec["head"][1], root)
    return root

SPECS = {
 "Deer": dict(mat="Fur_Deer", spine=[(0, -0.5, 0.98), (0, -0.1, 1.0), (0, 0.35, 1.02), (0, 0.55, 1.3)], spine_r=[0.2, 0.22, 0.2, 0.1],
              head=[(0, 0.62, 1.48), (0, 0.72, 1.52), (0, 0.88, 1.44)], head_r=[0.08, 0.075, 0.035], tail=[(0, -0.62, 1.02), (0, -0.7, 0.95)], tail_r=[0.05, 0.03],
              legs=(-0.42, 0.3, 0.95, 0.075), leg_x=0.11, vital=(0, 0.25, 0.92), antlers=True, ears=(0.07, 0.12)),
 "Boar": dict(mat="Fur_Boar", spine=[(0, -0.45, 0.6), (0, -0.05, 0.66), (0, 0.32, 0.7)], spine_r=[0.24, 0.3, 0.3],
              head=[(0, 0.52, 0.58), (0, 0.66, 0.5), (0, 0.85, 0.42)], head_r=[0.18, 0.14, 0.07], tail=[(0, -0.6, 0.62), (0, -0.66, 0.52)], tail_r=[0.03, 0.015],
              legs=(-0.33, 0.28, 0.55, 0.1), leg_x=0.13, vital=(0, 0.25, 0.55), ears=(0.07, 0.1)),
 "Wolf": dict(mat="Fur_Wolf", spine=[(0, -0.42, 0.7), (0, -0.05, 0.72), (0, 0.3, 0.76), (0, 0.45, 0.88)], spine_r=[0.13, 0.15, 0.17, 0.1],
              head=[(0, 0.55, 0.95), (0, 0.65, 0.95), (0, 0.82, 0.9)], head_r=[0.1, 0.085, 0.04], tail=[(0, -0.52, 0.7), (0, -0.75, 0.5), (0, -0.85, 0.38)], tail_r=[0.06, 0.05, 0.03],
              legs=(-0.35, 0.26, 0.68, 0.06), leg_x=0.08, vital=(0, 0.22, 0.66), ears=(0.05, 0.11)),
 "Rabbit": dict(mat="Fur_Rabbit", spine=[(0, -0.12, 0.16), (0, 0.0, 0.18), (0, 0.1, 0.2)], spine_r=[0.09, 0.09, 0.07],
               head=[(0, 0.15, 0.26), (0, 0.2, 0.27), (0, 0.25, 0.25)], head_r=[0.05, 0.045, 0.02], tail=[(0, -0.2, 0.18), (0, -0.21, 0.19)], tail_r=[0.03, 0.02],
               legs=(-0.08, 0.08, 0.13, 0.025), leg_x=0.05, vital=(0, 0.06, 0.16), ears=(0.02, 0.14)),
}

def bird():
    reset()
    root = bpy.data.objects.new("Bird", None); bpy.context.scene.collection.objects.link(root)
    b = chain("b", [(0, -0.18, 0), (0, -0.02, 0.01), (0, 0.1, 0.02), (0, 0.16, 0.02)], [0.02, 0.06, 0.05, 0.035], "Feather")
    beak = cyl("beak", 0.012, 0.05, (0, 0.2, 0.015), material="Horn", seg=8, r2=0.001)
    tail = box("tail", (0.08, 0.1, 0.006), (0, -0.22, 0.0), "Feather", 0.002, taper=(0.4, 1))
    body = join("Body", [b, beak, tail]); body.parent = root
    for nm, sx in (("WingL", -1), ("WingR", 1)):
        w = prism(nm, [(0.06, 0), (-0.06, 0), (-0.1, 0.0)], 0.01, "Feather")
        w2 = box(nm + "x", (0.42, 0.13, 0.008), (sx * 0.22, 0.0, 0.01), "Feather", 0.003, taper=(1, 1))
        o = join(nm, [w2]); set_origin(o, (sx * 0.03, 0, 0.01)); o.parent = root
    orient_empties(root, 0.1); empty("Vital", (0, 0, 0), root); empty("Head", (0, 0.15, 0.02), root)
    return root

def human(name, shirt, vest):
    reset()
    root = bpy.data.objects.new(name, None); bpy.context.scene.collection.objects.link(root)
    torso = chain("torso", [(0, 0, 0.92), (0, 0.01, 1.15), (0, 0.0, 1.38), (0, 0, 1.5)], [(0.17, 0.11), (0.16, 0.1), (0.2, 0.11), (0.06, 0.06)], shirt)
    head = sphere("head", 0.105, (0, 0.01, 1.64), "Mannequin", scale=(0.9, 1.0, 1.15), seg=20)
    parts = [torso, head]
    if vest:
        parts.append(box("vest", (0.4, 0.25, 0.38), (0, 0.0, 1.22), "Vest_Red", 0.04))
        parts.append(box("tag", (0.16, 0.01, 0.06), (0, 0.13, 1.3), "Cloth_White", 0.003))
    b = join("Body", parts); b.parent = root
    for nm, sx in (("ArmL", -1), ("ArmR", 1)):
        o = chain(nm, [(sx * 0.21, 0, 1.43), (sx * 0.25, 0.02, 1.15), (sx * 0.26, 0.06, 0.9)], [0.05, 0.042, 0.035], shirt)
        set_origin(o, (sx * 0.21, 0, 1.43)); o.parent = root
    for nm, sx in (("LegL", -1), ("LegR", 1)):
        o = chain(nm, [(sx * 0.1, 0, 0.94), (sx * 0.1, 0.02, 0.5), (sx * 0.1, 0.0, 0.07), (sx * 0.1, 0.13, 0.04)], [0.075, 0.055, 0.045, 0.04], "Cloth_Grey" if shirt != "Cloth_Grey" else "Cloth_Khaki")
        set_origin(o, (sx * 0.1, 0, 0.94)); o.parent = root
    orient_empties(root, 0.3)
    empty("Vital", (0, 0.05, 1.28), root); empty("Head", (0, 0, 1.64), root)
    return root

if __name__ == "__main__":
    out = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else "/tmp/cre"
    os.makedirs(out, exist_ok=True)
    for n, s in SPECS.items():
        quadruped(n, s); export_fbx(os.path.join(out, n + ".fbx")); print("OK", n)
    bird(); export_fbx(os.path.join(out, "Bird.fbx")); print("OK Bird")
    human("Wanted", "Cloth_Khaki", True); export_fbx(os.path.join(out, "Wanted.fbx")); print("OK Wanted")
    for i, c in enumerate(["Cloth_Blue", "Cloth_Grey", "Cloth_White"]):
        human(f"Civilian{i}", c, False); export_fbx(os.path.join(out, f"Civilian{i}.fbx")); print("OK Civ", i)
