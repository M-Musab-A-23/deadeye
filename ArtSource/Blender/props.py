"""Vehicles, helicopter, drone, vegetation, rocks, village buildings and range props."""
import bpy, math, os, sys, random
sys.path.insert(0, os.path.dirname(__file__))
from lib import *

def start(name):
    reset()
    r = bpy.data.objects.new(name, None); bpy.context.scene.collection.objects.link(r)
    return r

def finish(root, parts, name="Body", scale=1.0, extra=None):
    b = join(name, parts); b.parent = root
    orient_empties(root, scale)
    return b

def displace(ob, strength, size=0.5, seed=1):
    tex = bpy.data.textures.new("n%d" % seed, "VORONOI" if seed % 2 else "CLOUDS")
    tex.noise_scale = size
    m = ob.modifiers.new("d", "DISPLACE"); m.texture = tex; m.strength = strength
    apply_all(ob)

# ------------------------------------------------------------------ vehicles
def wheel(name, x, y, r=0.36, w=0.24):
    t = cyl(name, r, w, (x, y, r), axis="X", material="Tire", seg=24, bevel=0.03)
    rim = cyl(name + "rim", r * 0.6, w + 0.01, (x, y, r), axis="X", material="Steel", seg=16)
    o = join(name, [t, rim]); set_origin(o, (x, y, r)); return o

def pickup():
    root = start("Pickup")
    p = [box("chassis", (1.85, 5.3, 0.3), (0, 0, 0.55), "Gunmetal", 0.03),
         box("hood", (1.85, 1.5, 0.45), (0, 1.75, 0.9), "Paint_White", 0.08, taper=(1, 0.85)),
         box("cab", (1.85, 1.6, 0.9), (0, 0.4, 1.15), "Paint_White", 0.1, taper=(0.95, 0.9)),
         box("wind", (1.7, 0.05, 0.6), (0, 1.15, 1.35), "Glass", 0.02, rot=(-30, 0, 0)),
         box("bedfloor", (1.8, 2.0, 0.08), (0, -1.6, 0.8), "Gunmetal", 0.01),
         box("bedL", (0.08, 2.0, 0.55), (-0.9, -1.6, 1.05), "Paint_White", 0.02), box("bedR", (0.08, 2.0, 0.55), (0.9, -1.6, 1.05), "Paint_White", 0.02),
         box("gate", (1.8, 0.08, 0.55), (0, -2.6, 1.05), "Paint_White", 0.02), box("bumper", (1.9, 0.15, 0.2), (0, 2.6, 0.55), "Chrome", 0.04),
         box("rollbar", (1.8, 0.08, 0.08), (0, -0.7, 1.75), "Gunmetal", 0.02),
         box("lightL", (0.3, 0.05, 0.12), (-0.65, 2.5, 0.9), "Emit"), box("lightR", (0.3, 0.05, 0.12), (0.65, 2.5, 0.9), "Emit")]
    finish(root, p, scale=1)
    for n, x, y in (("WheelFL", -0.85, 1.6), ("WheelFR", 0.85, 1.6), ("WheelBL", -0.85, -1.6), ("WheelBR", 0.85, -1.6)):
        wheel(n, x, y).parent = root
    empty("Seat", (0.3, -1.4, 0.85), root)
    return root

def sedan():
    root = start("Sedan")
    p = [box("lower", (1.8, 4.6, 0.6), (0, 0, 0.6), "Paint_Red", 0.12), box("cabin", (1.65, 2.4, 0.55), (0, -0.2, 1.15), "Paint_Red", 0.15, taper=(0.95, 0.9)),
         box("glass", (1.67, 2.2, 0.4), (0, -0.2, 1.17), "Glass", 0.1), box("bump", (1.85, 0.2, 0.25), (0, 2.3, 0.5), "Chrome", 0.05),
         box("panel", (0.02, 1.0, 0.6), (0.92, -0.3, 0.9), "Target_White", 0.01), box("panelc", (0.03, 0.3, 0.3), (0.93, -0.3, 0.9), "Target_Black", 0.01)]
    finish(root, p)
    for n, x, y in (("WheelFL", -0.82, 1.4), ("WheelFR", 0.82, 1.4), ("WheelBL", -0.82, -1.4), ("WheelBR", 0.82, -1.4)):
        wheel(n, x, y, 0.33, 0.22).parent = root
    empty("Panel", (0.93, -0.3, 0.9), root)
    return root

def helicopter():
    root = start("Helicopter")
    fus = skin_body("fus", [(0, -1.6, 1.4), (0, 0.0, 1.5), (0, 1.6, 1.4), (0, 2.6, 1.15)], [(0, 1), (1, 2), (2, 3)][:0] or [(0, 1), (1, 2), (2, 3)], [(1.0, 1.0), (1.2, 1.1), (1.1, 1.0), (0.5, 0.5)], "Paint_Olive", 2)
    door = box("door", (3, 1.5, 1.1), (0, 0.2, 1.4))
    boolean(fus, door)
    boom = cyl("boom", 0.28, 5.2, (0, -4.0, 1.75), material="Paint_Olive", seg=16, r2=0.14)
    fin = box("fin", (0.08, 0.9, 1.4), (0, -6.4, 2.35), "Paint_Olive", 0.04, rot=(-20, 0, 0))
    stab = box("stab", (1.6, 0.4, 0.06), (0, -5.6, 1.85), "Paint_Olive", 0.02)
    mast = cyl("mast", 0.15, 0.5, (0, 0.0, 2.75), axis="Z", rot=(0, 0, 0), material="Gunmetal")
    eng = box("eng", (1.0, 2.2, 0.6), (0, -0.4, 2.35), "Paint_Olive", 0.15)
    glass = sphere("canopy", 1.0, (0, 1.6, 1.55), "Glass", scale=(0.95, 1.0, 0.8))
    skids = []
    for sx in (-1, 1):
        skids.append(cyl("skid", 0.05, 4.0, (sx * 1.1, 0.3, 0.05), material="Gunmetal", seg=8))
        for y in (-0.6, 1.2):
            skids.append(cyl("strut", 0.04, 0.9, (sx * 0.95, y, 0.45), axis="Z", rot=(0, sx * 20, 0), material="Gunmetal", seg=8))
    floor = box("floor", (2.0, 3.0, 0.08), (0, 0.2, 0.55), "Gunmetal", 0.02)
    seat = box("bench", (1.6, 0.5, 0.45), (0, -0.9, 0.8), "Cloth_Khaki", 0.05)
    finish(root, [fus, boom, fin, stab, mast, eng, glass, floor, seat] + skids)
    blades = [box("blade", (0.3, 7.2, 0.04), (0, 0, 3.05), "Paint_Black", 0.01), box("blade2", (7.2, 0.3, 0.04), (0, 0, 3.05), "Paint_Black", 0.01),
              cyl("hub", 0.25, 0.25, (0, 0, 3.05), axis="Z", rot=(0, 0, 0), material="Gunmetal")]
    r = join("Rotor", blades); set_origin(r, (0, 0, 3.05)); r.parent = root
    t = join("TailRotor", [box("tb", (0.04, 0.15, 1.3), (0.15, -6.6, 2.6), "Paint_Black", 0.01)]); set_origin(t, (0.15, -6.6, 2.6)); t.parent = root
    empty("Seat", (1.0, 0.1, 0.62), root)   # right door gunner position (feet)
    return root

def drone():
    root = start("Drone")
    p = [box("core", (0.18, 0.22, 0.07), (0, 0, 0), "Paint_White", 0.02), box("batt", (0.08, 0.14, 0.04), (0, 0, 0.055), "Gunmetal", 0.01),
         sphere("cam", 0.035, (0, 0.12, -0.04), "Lens"), box("led", (0.02, 0.01, 0.01), (0, -0.115, 0), "Emit_Red")]
    for sx in (-1, 1):
        for sy in (-1, 1):
            p.append(box("arm", (0.03, 0.26, 0.02), (sx * 0.1, sy * 0.1, 0), "Paint_White", 0.005, rot=(0, 0, -sx * sy * 45)))
            p.append(cyl("motor", 0.025, 0.04, (sx * 0.19, sy * 0.19, 0.02), axis="Z", rot=(0, 0, 0), material="Gunmetal"))
    finish(root, p, scale=0.1)
    for i, (sx, sy) in enumerate(((-1, -1), (-1, 1), (1, -1), (1, 1))):
        r = join(f"Prop{i}", [box("pr", (0.22, 0.02, 0.004), (sx * 0.19, sy * 0.19, 0.045), "Polymer")]); set_origin(r, (sx * 0.19, sy * 0.19, 0.045)); r.parent = root
    return root

# ------------------------------------------------------------------ vegetation & rocks
def tree_broad(name="TreeBroad", h=9.0, seed=1):
    random.seed(seed)
    root = start(name)
    trunk = cyl("trunk", 0.32, h * 0.55, (0, 0, h * 0.275), axis="Z", rot=(0, 0, 0), material="Bark", seg=10, r2=0.18)
    p = [trunk]
    leaves = []
    for i in range(7):
        a = random.uniform(0, math.tau); r = random.uniform(0.8, 2.4)
        br = cyl("br", 0.09, r * 1.2, (math.cos(a) * r * 0.45, math.sin(a) * r * 0.45, h * 0.5 + random.uniform(0, 1.5)), material="Bark", seg=6,
                 rot=(math.degrees(math.sin(a)) * 0.9, -math.degrees(math.cos(a)) * 0.9, 0))
        p.append(br)
    for i in range(9):
        a = random.uniform(0, math.tau); r = random.uniform(0.5, 2.6)
        s = sphere("lf", random.uniform(1.4, 2.1), (math.cos(a) * r, math.sin(a) * r, h * 0.62 + random.uniform(0, h * 0.3)), "Leaf", seg=10)
        displace(s, 0.45, 0.4, i + seed)
        leaves.append(s)
    finish(root, p + leaves)
    return root

def tree_palm(name="TreePalm", h=8.0, seed=2):
    random.seed(seed)
    root = start(name)
    pts, x = [], 0.0
    for i in range(7):
        x += 0.12 * i * 0.25
        pts.append((x, 0, i * h / 6))
    trunk = skin_body("trunk", pts, [(i, i + 1) for i in range(6)], [0.24 - i * 0.015 for i in range(7)], "Bark", 1)
    fr = []
    tx, ty, tz = pts[-1]
    for i in range(9):
        a = i / 9 * math.tau
        f = box("frond", (0.7, 3.4, 0.03), (tx + math.cos(a) * 1.6, ty + math.sin(a) * 1.6, tz - 0.4), "Leaf_Palm", 0.01, rot=(25, 0, math.degrees(a) - 90), taper=(0.2, 1))
        fr.append(f)
    finish(root, [trunk] + fr)
    return root

def tree_pine(name="TreePine", h=12.0, seed=3):
    random.seed(seed)
    root = start(name)
    p = [cyl("trunk", 0.25, h, (0, 0, h / 2), axis="Z", rot=(0, 0, 0), material="Bark", seg=8, r2=0.05)]
    for i in range(6):
        z = h * 0.25 + i * h * 0.13
        r = (1 - i / 6) * 2.6 + 0.4
        c = cyl("cone", r, h * 0.22, (0, 0, z), axis="Z", rot=(0, 0, 0), material="Pine", seg=12, r2=0.05)
        displace(c, 0.25, 0.3, i + seed)
        p.append(c)
    finish(root, p)
    return root

def tree_jungle(name="TreeJungle", h=18.0, seed=4):
    random.seed(seed)
    root = start(name)
    p = [cyl("trunk", 0.6, h * 0.7, (0, 0, h * 0.35), axis="Z", rot=(0, 0, 0), material="Bark", seg=12, r2=0.35)]
    for i in range(5):  # buttress roots
        a = i / 5 * math.tau
        p.append(box("root", (0.18, 1.8, 1.6), (math.cos(a) * 0.9, math.sin(a) * 0.9, 0.7), "Bark", 0.05, rot=(0, 0, math.degrees(a) + 90), taper=(0.4, 0.2)))
    for i in range(12):
        a = random.uniform(0, math.tau); r = random.uniform(1.0, 4.5)
        s = sphere("lf", random.uniform(1.8, 3.0), (math.cos(a) * r, math.sin(a) * r, h * 0.72 + random.uniform(-1, 3)), "Leaf_Dark", seg=10, scale=(1, 1, 0.6))
        displace(s, 0.6, 0.5, i + seed); p.append(s)
    finish(root, p)
    return root

def bush(name="Bush", seed=5):
    random.seed(seed)
    root = start(name)
    p = []
    for i in range(5):
        s = sphere("b", random.uniform(0.5, 0.9), (random.uniform(-0.7, 0.7), random.uniform(-0.7, 0.7), 0.5), "Leaf", seg=10)
        displace(s, 0.25, 0.3, i + seed); p.append(s)
    finish(root, p)
    return root

def fern(name="Fern", seed=6):
    random.seed(seed)
    root = start(name)
    p = [box("f", (0.25, 1.2, 0.02), (math.cos(a) * 0.5, math.sin(a) * 0.5, 0.35), "Leaf_Palm", 0.005, rot=(30, 0, math.degrees(a) - 90), taper=(0.1, 1)) for a in [i / 8 * math.tau for i in range(8)]]
    finish(root, p)
    return root

def rock(name="Rock", seed=7, s=(2.0, 1.6, 1.2), mat_="Rock"):
    root = start(name)
    r = sphere("r", 1.0, (0, 0, s[2] * 0.35), mat_, scale=s, seg=24)
    apply_all(r)
    displace(r, 0.5, 0.6, seed); displace(r, 0.12, 0.15, seed + 1)
    finish(root, [r])
    return root

# ------------------------------------------------------------------ village & structures
def mud_house(name="MudHouse", w=6.0, d=5.0, h=3.2, seed=8):
    root = start(name)
    shell = box("shell", (w, d, h), (0, 0, h / 2), "Mud", 0.08)
    inner = box("in", (w - 0.5, d - 0.5, h), (0, 0, h / 2 + 0.25))
    boolean(shell, inner)
    boolean(shell, box("door", (1.0, 1.0, 2.1), (0.6, d / 2, 1.05)))
    boolean(shell, box("win", (0.9, 1.0, 0.9), (-1.6, d / 2, 1.7)))
    boolean(shell, box("win2", (1.0, 0.9, 0.9), (w / 2, -0.5, 1.7)))
    roof = box("roof", (w + 0.4, d + 0.4, 0.25), (0, 0, h + 0.1), "Mud", 0.05)
    par = box("parapet", (w + 0.4, d + 0.4, 0.4), (0, 0, h + 0.4), "Plaster", 0.04)
    boolean(par, box("pin", (w, d, 1), (0, 0, h + 0.6)))
    beams = [cyl("beam", 0.08, 0.6, (x, d / 2 + 0.25, h - 0.15), material="Wood", seg=6) for x in (-2, -0.7, 0.7, 2)]
    finish(root, [shell, roof, par] + beams)
    empty("Door", (0.6, d / 2 + 0.2, 0.0), root); empty("Window", (-1.6, d / 2 + 0.1, 1.2), root); empty("Roof", (0, 0, h + 0.25), root)
    return root

def hut(name="Hut"):
    root = start(name)
    wall = cyl("wall", 2.0, 2.4, (0, 0, 1.2), axis="Z", rot=(0, 0, 0), material="Mud", seg=24)
    boolean(wall, cyl("hin", 1.8, 2.6, (0, 0, 1.4), axis="Z", rot=(0, 0, 0), seg=24))
    boolean(wall, box("door", (0.9, 1.0, 1.9), (0, 1.9, 0.95)))
    roof = cyl("roof", 2.6, 1.8, (0, 0, 3.2), axis="Z", rot=(0, 0, 0), material="Thatch", seg=24, r2=0.05)
    displace(roof, 0.08, 0.1, 3)
    finish(root, [wall, roof])
    empty("Door", (0, 2.1, 0), root)
    return root

def well():
    root = start("Well")
    w = cyl("w", 0.9, 0.9, (0, 0, 0.45), axis="Z", rot=(0, 0, 0), material="Rock", seg=20)
    boolean(w, cyl("wi", 0.7, 1.2, (0, 0, 0.6), axis="Z", rot=(0, 0, 0), seg=20))
    posts = [box("p", (0.12, 0.12, 2.0), (x, 0, 1.0), "Wood", 0.02) for x in (-0.85, 0.85)] + [cyl("bar", 0.06, 1.9, (0, 0, 1.9), axis="X", material="Wood")]
    finish(root, [w] + posts)
    return root

def haystack():
    root = start("Haystack")
    s = sphere("h", 1.4, (0, 0, 0.9), "Hay", scale=(1, 1, 1.0), seg=16); displace(s, 0.2, 0.2, 9)
    finish(root, [s])
    return root

def fence(name="Fence", length=6.0):
    root = start(name)
    p = [box("post", (0.1, 0.1, 1.2), (x, 0, 0.6), "Wood", 0.02) for x in [i * 2 - length / 2 for i in range(int(length / 2) + 1)]]
    p += [box("rail", (length, 0.06, 0.12), (0, 0, z), "Wood", 0.01) for z in (0.45, 0.95)]
    finish(root, p)
    return root

def cart():
    root = start("Cart")
    p = [box("bed", (1.4, 2.4, 0.12), (0, 0, 0.75), "Wood", 0.02), box("s1", (0.06, 2.4, 0.4), (-0.7, 0, 0.95), "Wood"), box("s2", (0.06, 2.4, 0.4), (0.7, 0, 0.95), "Wood"),
         cyl("wl", 0.55, 0.08, (-0.78, -0.2, 0.55), axis="X", material="Wood", seg=16), cyl("wr", 0.55, 0.08, (0.78, -0.2, 0.55), axis="X", material="Wood", seg=16),
         box("shaft", (0.08, 2.0, 0.08), (0, 2.0, 0.6), "Wood")]
    finish(root, p)
    return root

# ------------------------------------------------------------------ range props
def bench():
    root = start("Bench")
    p = [box("top", (1.0, 1.5, 0.06), (0, 0.2, 0.82), "Wood", 0.01), box("seat", (0.4, 0.4, 0.05), (0.0, -0.75, 0.5), "Wood", 0.01)]
    p += [box("leg", (0.08, 0.08, 0.82), (x, y, 0.41), "Wood") for x in (-0.45, 0.45) for y in (-0.45, 0.85)]
    p += [box("bag", (0.25, 0.35, 0.12), (0, 0.6, 0.91), "Cloth_Khaki", 0.05), box("rbag", (0.18, 0.2, 0.1), (0, -0.35, 0.9), "Cloth_Khaki", 0.04)]
    finish(root, p)
    return root

def sandbags(name="Sandbags", n=5, rows=3):
    root = start(name)
    p = []
    for r in range(rows):
        for i in range(n):
            p.append(box("sb", (0.62, 0.38, 0.17), ((i - n / 2) * 0.6 + (0.3 if r % 2 else 0), 0, 0.085 + r * 0.17), "Cloth_Khaki", 0.07))
    finish(root, p)
    return root

def gong_stand():
    root = start("GongStand")
    p = [box("l", (0.08, 0.08, 1.6), (-0.6, 0, 0.8), "Steel", 0.01), box("r", (0.08, 0.08, 1.6), (0.6, 0, 0.8), "Steel", 0.01),
         box("t", (1.3, 0.08, 0.08), (0, 0, 1.6), "Steel", 0.01), box("fl", (0.5, 0.5, 0.04), (-0.6, 0, 0.02), "Steel"), box("fr", (0.5, 0.5, 0.04), (0.6, 0, 0.02), "Steel")]
    p += [cyl("chain", 0.006, 0.4, (x, 0, 1.4), axis="Z", rot=(0, 0, 0), material="Steel", seg=6) for x in (-0.15, 0.15)]
    finish(root, p)
    empty("Hang", (0, 0, 1.2), root)
    return root

def flag():
    root = start("WindFlag")
    finish(root, [cyl("pole", 0.025, 3.0, (0, 0, 1.5), axis="Z", rot=(0, 0, 0), material="Steel", seg=8)])
    f = box("cloth", (0.01, 0.9, 0.5), (0, -0.45, 2.7), "Emit_Red", 0.0, taper=(1, 0.5))
    o = join("Flag", [f]); set_origin(o, (0, 0, 2.7)); o.parent = root
    return root

def tower():
    root = start("Tower")
    p = []
    for sx in (-1, 1):
        for sy in (-1, 1):
            p.append(cyl("leg", 0.1, 6.2, (sx * 1.3, sy * 1.3, 3.1), axis="Z", rot=(0, 0, 0), material="Wood", seg=8))
    p += [box("deck", (3.2, 3.2, 0.15), (0, 0, 6.1), "Wood", 0.02)]
    p += [box("rail", (3.2, 0.08, 1.0), (0, y, 6.7), "Wood", 0.01) for y in (-1.6, 1.6)] + [box("rail", (0.08, 3.2, 1.0), (x, 0, 6.7), "Wood", 0.01) for x in (-1.6,)]
    p += [box("roof", (3.6, 3.6, 0.12), (0, 0, 8.4), "Thatch", 0.02)] + [box("rp", (0.1, 0.1, 2.2), (sx * 1.5, sy * 1.5, 7.3), "Wood") for sx in (-1, 1) for sy in (-1, 1)]
    finish(root, p)
    empty("Seat", (0, 0, 6.18), root)
    return root

def clay_thrower():
    root = start("Trap")
    p = [box("base", (0.6, 0.8, 0.4), (0, 0, 0.2), "Paint_Olive", 0.03), box("arm", (0.08, 0.8, 0.06), (0, 0.3, 0.5), "Gunmetal", 0.01, rot=(15, 0, 0)),
         cyl("stack", 0.12, 0.4, (0.25, -0.2, 0.6), axis="Z", rot=(0, 0, 0), material="Gunmetal")]
    finish(root, p)
    return root

def clay():
    root = start("Clay")
    c = cyl("c", 0.055, 0.025, (0, 0, 0), axis="Z", rot=(0, 0, 0), material="Paint_Red", seg=20, r2=0.04)
    finish(root, [c], scale=0.05)
    return root

def sign(name="DistSign"):
    root = start(name)
    finish(root, [box("post", (0.08, 0.08, 1.4), (0, 0, 0.7), "Wood"), box("board", (0.8, 0.05, 0.45), (0, 0, 1.4), "Paint_White", 0.01)])
    return root

ALL = {
 "Pickup": pickup, "Sedan": sedan, "Helicopter": helicopter, "Drone": drone,
 "TreeBroad": lambda: tree_broad("TreeBroad", 9, 1), "TreeBroad2": lambda: tree_broad("TreeBroad2", 7, 11), "TreePalm": lambda: tree_palm("TreePalm", 8, 2),
 "TreePalm2": lambda: tree_palm("TreePalm2", 6, 12), "TreePine": lambda: tree_pine("TreePine", 12, 3), "TreePine2": lambda: tree_pine("TreePine2", 9, 13),
 "TreeJungle": lambda: tree_jungle("TreeJungle", 18, 4), "TreeJungle2": lambda: tree_jungle("TreeJungle2", 14, 14), "Bush": lambda: bush("Bush", 5),
 "Bush2": lambda: bush("Bush2", 15), "Fern": fern,
 "Rock": lambda: rock("Rock", 7, (2.0, 1.6, 1.2)), "Rock2": lambda: rock("Rock2", 17, (1.0, 0.8, 0.6)), "Boulder": lambda: rock("Boulder", 27, (5, 4, 3.2)),
 "SnowRock": lambda: rock("SnowRock", 37, (2.5, 2, 1.4)),
 "MudHouse": lambda: mud_house("MudHouse", 6, 5, 3.2), "MudHouse2": lambda: mud_house("MudHouse2", 8, 6, 3.6), "Hut": hut, "Well": well, "Haystack": haystack,
 "Fence": fence, "Cart": cart, "Bench": bench, "Sandbags": sandbags, "GongStand": gong_stand, "WindFlag": flag, "Tower": tower, "Trap": clay_thrower,
 "Clay": clay, "DistSign": sign,
}

if __name__ == "__main__":
    out = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else "/tmp/props"
    only = sys.argv[sys.argv.index("--") + 2].split(",") if len(sys.argv) > sys.argv.index("--") + 2 else None
    os.makedirs(out, exist_ok=True)
    for n, fn in ALL.items():
        if only and n not in only: continue
        try:
            fn(); export_fbx(os.path.join(out, n + ".fbx")); print("OK", n)
        except Exception as e:
            import traceback; traceback.print_exc(); print("FAIL", n, e)
