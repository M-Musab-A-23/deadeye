"""Attachment meshes. Origin = mount point (rail top / muzzle face / under-rail).
Empties: Origin/Front/Top/Right, Eye (optical axis centre at the rear lens), Muzzle (new muzzle end for muzzle devices)."""
import bpy, math, os, sys
sys.path.insert(0, os.path.dirname(__file__))
from lib import *

def rings(z, ys, r):
    out = []
    for y in ys:
        out.append(box("ringbase", (0.024, 0.016, z - r), (0, y, (z - r) / 2), "Gunmetal", 0.002))
        out.append(tube("ring", r + 0.004, r, 0.016, (0, y, z), "Gunmetal"))
    return out

def scope(length, r, obj_r, z, eye_r=None, turrets=True, mat="Gunmetal"):
    eye_r = eye_r or obj_r * 0.85
    p = []
    p.append(cyl("tube", r, length * 0.55, (0, 0.0, z), material=mat, seg=28))
    p.append(cyl("bell", r, length * 0.22, (0, length * 0.385, z), material=mat, seg=28, r2=obj_r))
    p.append(cyl("objective", obj_r, length * 0.08, (0, length * 0.535, z), material=mat, seg=28))
    p.append(cyl("ocular", eye_r, length * 0.15, (0, -length * 0.35, z), material=mat, seg=28, r2=r))
    p.append(cyl("eyecup", eye_r * 1.02, length * 0.06, (0, -length * 0.45, z), material="Rubber", seg=28))
    p.append(cyl("lensF", obj_r * 0.9, 0.003, (0, length * 0.575, z), material="Lens", seg=28))
    p.append(cyl("lensR", eye_r * 0.85, 0.003, (0, -length * 0.48, z), material="Lens", seg=28))
    if turrets:
        p.append(cyl("tElev", r * 0.9, 0.03, (0, 0.0, z + r + 0.012), axis="Z", rot=(0, 0, 0), material=mat, seg=20))
        p.append(cyl("tWind", r * 0.9, 0.03, (r + 0.012, 0.0, z), axis="X", material=mat, seg=20))
    p += rings(z, (-length * 0.12, length * 0.15), r)
    return p, -length * 0.48

def make(name):
    reset()
    root = bpy.data.objects.new(name, None); bpy.context.scene.collection.objects.link(root)
    parts, eye, muzzle = [], None, None
    if name == "Opt_RedDot":
        z = 0.032
        parts += [box("base", (0.03, 0.05, 0.016), (0, 0, 0.008), "Gunmetal", 0.002), cyl("body", 0.018, 0.075, (0, 0, z), material="Gunmetal", seg=28),
                  tube("hood", 0.02, 0.017, 0.02, (0, 0.045, z), "Gunmetal"), cyl("lens", 0.016, 0.003, (0, 0.03, z), material="Lens"),
                  cyl("knob", 0.008, 0.015, (0.022, -0.005, z), axis="X", material="Gunmetal")]
        eye = (0, -0.038, z)
    elif name == "Opt_Holo":
        z = 0.032
        h = box("house", (0.05, 0.1, 0.05), (0, 0, 0.026), "Gunmetal", 0.004)
        boolean(h, box("win", (0.036, 0.2, 0.03), (0, 0, z)))
        parts += [h, box("glass", (0.036, 0.003, 0.03), (0, 0.03, z), "Glass"), box("base", (0.03, 0.08, 0.008), (0, 0, 0.004), "Gunmetal", 0.002)]
        eye = (0, -0.05, z)
    elif name == "Opt_ACOG":
        z = 0.035
        parts += [box("base", (0.03, 0.08, 0.014), (0, 0, 0.007), "Gunmetal", 0.002),
                  cyl("body", 0.021, 0.12, (0, 0, z), material="Gunmetal", seg=8, bevel=0.003),
                  cyl("obj", 0.025, 0.04, (0, 0.075, z), material="Gunmetal", seg=28), cyl("eyep", 0.019, 0.03, (0, -0.07, z), material="Gunmetal", seg=28),
                  cyl("lensF", 0.022, 0.003, (0, 0.096, z), material="Lens"), cyl("fiber", 0.004, 0.09, (0, 0.0, z + 0.024), material="Emit_Red", seg=8)]
        eye = (0, -0.086, z)
    elif name == "Opt_LPVO":
        p, e = scope(0.27, 0.015, 0.02, 0.038); parts += p; eye = (0, e, 0.038)
    elif name == "Opt_Scope39":
        p, e = scope(0.31, 0.0127, 0.025, 0.04); parts += p; eye = (0, e, 0.04)
    elif name == "Opt_Scope525":
        p, e = scope(0.39, 0.017, 0.03, 0.042); parts += p; eye = (0, e, 0.042)
    elif name == "Opt_ScopeLR":
        p, e = scope(0.45, 0.017, 0.035, 0.046); parts += p; eye = (0, e, 0.046)
        parts.append(cyl("sunshade", 0.035, 0.08, (0, 0.27, 0.046), material="Gunmetal", seg=28))
    elif name == "Opt_PSO1":
        p, e = scope(0.3, 0.013, 0.017, 0.05, eye_r=0.02, turrets=True); parts += p; eye = (0, e, 0.05)
        parts.append(box("sidemount", (0.012, 0.1, 0.04), (-0.02, 0, 0.02), "Gunmetal", 0.003))
    elif name == "Opt_PU":
        p, e = scope(0.17, 0.011, 0.012, 0.03, turrets=False); parts += p; eye = (0, e, 0.03)
    elif name == "Opt_Thermal":
        z = 0.04
        parts += [box("house", (0.06, 0.18, 0.06), (0, 0, z), "Paint_Olive", 0.008), cyl("germ", 0.032, 0.05, (0, 0.11, z), material="Gunmetal", seg=28),
                  cyl("lensG", 0.029, 0.003, (0, 0.136, z), material="Lens"), cyl("eyecup", 0.02, 0.05, (0, -0.11, z), material="Rubber", seg=24),
                  box("base", (0.03, 0.08, 0.012), (0, 0, 0.006), "Gunmetal", 0.002)]
        eye = (0, -0.135, z)
    # --- muzzle devices (origin at barrel face, +Y outward)
    elif name == "Muz_Flash":
        f = cyl("fh", 0.011, 0.055, (0, 0.0275, 0), material="Blued", seg=20)
        for k in range(4):
            a = k * math.pi / 2 + math.pi / 4
            boolean(f, box("s", (0.006, 0.035, 0.03), (math.cos(a) * 0.011, 0.035, math.sin(a) * 0.011), rot=(0, math.degrees(a), 0)))
        parts.append(f); muzzle = (0, 0.055, 0)
    elif name == "Muz_Comp":
        f = cyl("comp", 0.013, 0.06, (0, 0.03, 0), material="Blued", seg=20)
        for k in range(3): boolean(f, cyl("p", 0.003, 0.03, (0, 0.015 + k * 0.014, 0.012), axis="Z", rot=(0, 0, 0), seg=8))
        parts.append(f); muzzle = (0, 0.06, 0)
    elif name == "Muz_Brake":
        f = cyl("brake", 0.0155, 0.07, (0, 0.035, 0), material="Blued", seg=8, bevel=0.002)
        for k in range(3): boolean(f, box("p", (0.05, 0.009, 0.014), (0, 0.016 + k * 0.017, 0)))
        parts.append(f); muzzle = (0, 0.07, 0)
    elif name in ("Muz_Supp", "Muz_SuppP"):
        r, l = (0.021, 0.18) if name == "Muz_Supp" else (0.017, 0.16)
        parts += [cyl("can", r, l, (0, l / 2, 0), material="Gunmetal", seg=32, bevel=0.003), cyl("mount", r * 0.7, 0.02, (0, 0.01, 0), material="Blued", seg=20)]
        for k in range(int(l / 0.03)):
            parts.append(tube("groove", r + 0.0005, r - 0.001, 0.002, (0, 0.03 + k * 0.03, 0), "Blued", seg=32))
        muzzle = (0, l, 0)
    elif name == "Muz_Choke":
        parts.append(tube("choke", 0.0135, 0.009, 0.016, (0, 0.006, 0), "Steel")); muzzle = (0, 0.014, 0)
    # --- underbarrel (origin at rail bottom, -Z hangs down)
    elif name == "Und_VGrip":
        parts += [box("clamp", (0.026, 0.04, 0.012), (0, 0, -0.006), "Polymer", 0.002), cyl("grip", 0.016, 0.1, (0, 0, -0.06), axis="Z", rot=(0, 0, 0), material="Polymer", seg=20, r2=0.014, bevel=0.003)]
    elif name == "Und_AGrip":
        parts.append(prism("ag", [(0.04, 0), (-0.04, 0), (-0.03, -0.035), (0.02, -0.045)], 0.026, "Polymer", 0.004))
    elif name == "Und_Bipod":
        parts.append(box("bp", (0.04, 0.035, 0.03), (0, 0, -0.015), "Gunmetal", 0.003))
        for sx in (-1, 1):
            leg = cyl("leg", 0.006, 0.24, (sx * 0.06, 0.04, -0.12), material="Gunmetal", seg=10, rot=(25, sx * 30, 0))
            parts += [leg, sphere("foot", 0.01, (sx * 0.12, 0.09, -0.225), "Rubber")]
    elif name == "Und_Laser":
        parts += [box("lam", (0.032, 0.07, 0.03), (0, 0, -0.018), "Paint_Olive", 0.004), cyl("aperture", 0.006, 0.004, (0.006, 0.036, -0.02), material="Emit_Red", seg=12)]
    elif name == "Mag_Drum":
        parts.append(cyl("drum", 0.075, 0.07, (0, 0, -0.09), axis="X", material="Polymer", seg=36, bevel=0.004))
        parts.append(box("neck", (0.024, 0.05, 0.05), (0, 0, -0.02), "Polymer", 0.002))
    b = join("Body", parts); b.parent = root
    orient_empties(root, 0.1)
    if eye: empty("Eye", eye, root)
    if muzzle: empty("Muzzle", muzzle, root)
    return root

NAMES = ["Opt_RedDot", "Opt_Holo", "Opt_ACOG", "Opt_LPVO", "Opt_Scope39", "Opt_Scope525", "Opt_ScopeLR", "Opt_PSO1", "Opt_PU", "Opt_Thermal",
         "Muz_Flash", "Muz_Comp", "Muz_Brake", "Muz_Supp", "Muz_SuppP", "Muz_Choke", "Und_VGrip", "Und_AGrip", "Und_Bipod", "Und_Laser", "Mag_Drum"]

if __name__ == "__main__":
    out = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else "/tmp/att"
    os.makedirs(out, exist_ok=True)
    for n in NAMES:
        try:
            make(n); export_fbx(os.path.join(out, n + ".fbx")); print("OK", n)
        except Exception as e:
            import traceback; traceback.print_exc(); print("FAIL", n, e)
