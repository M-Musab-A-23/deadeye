"""Procedural gun generator. Builds every Deadeye weapon from its real dimensions.
Blender axes: +Y = muzzle direction, +Z = up, +X = right. Origin = trigger, on the bore axis.
Exported objects: Body, Barrel (origin at chamber), Mag, Bolt (moving part), Cylinder (revolvers)
Empties: Origin/Front/Top/Right (orientation), Muzzle, BarrelStart, SightRear, SightFront, OpticMount, UnderMount, MagWell, Eject"""
import bpy, math, json, os, sys
sys.path.insert(0, os.path.dirname(__file__))
from lib import *

def furn_mat(g):
    return {"polymer": "Polymer", "wood": "Wood", "metal": "Gunmetal"}[g["furn"]]

INTEGRAL_WOOD = {"garand", "m14", "1022", "mini14", "mosin", "kar98k", "enfield", "model70", "marlin336", "coachgun"}

def build(g):
    reset()
    root = bpy.data.objects.new("Gun_" + g["id"], None)
    bpy.context.scene.collection.objects.link(root)
    kind = g["kind"]; L = g["length"]; B = g["barrel"] * 0.0254
    cat = g["cat"]; F = furn_mat(g)
    handgun = kind in ("pistol", "revolver")
    bullpup = kind in ("bullpup", "p90") or g["id"] == "m95"
    pull = 0.05 if handgun else (0.30 if kind in ("smg",) else 0.34)
    if g["stock"] == "none" and not handgun and not bullpup: pull = 0.12
    muzzle = L - pull
    chamber = muzzle - B
    big = cat in ("AntiMateriel",)
    heavy = cat in ("BattleRifle", "LMG", "Sniper", "DMR")
    rh = {"pistol": 0.034, "revolver": 0.034}.get(kind, 0.1 if big else (0.078 if heavy else 0.066))
    rw = 0.06 if big else (0.026 if handgun else 0.032)
    top = 0.018 if handgun else 0.026            # receiver top above bore
    rear = -pull + 0.03 if bullpup else (-0.055 if handgun else -0.12)
    if kind == "smg": rear = -0.1
    front = chamber + (0.02 if not bullpup else 0.12)
    body, parts = [], {}

    # ---------------------------------------------------------------- receiver / frame / slide
    if kind == "pistol":
        slide = box("slide", (rw, L, 0.031), (0, rear + L / 2, 0.003), "Gunmetal", 0.003)
        for i in range(7):  # serrations
            box("ser", (rw + 0.002, 0.002, 0.024), (0, rear + 0.008 + i * 0.005, 0.003), "Gunmetal")
        ser = [o for o in bpy.data.objects if o.name.startswith("ser")]
        parts["Bolt"] = join("Bolt", [slide] + ser)
        body.append(box("frame", (rw * 0.92, L * 0.82, 0.022), (0, rear + L * 0.41, -0.022), F, 0.003))
        if g["rail"]: body.append(box("prail", (0.02, 0.04, 0.008), (0, chamber + 0.05, -0.036), F, 0.001))
    elif kind == "revolver":
        body.append(box("frame", (0.03, chamber + 0.06, 0.045), (0, (chamber - 0.06) / 2 + 0.01, -0.008), "Gunmetal", 0.004))
        body.append(box("rib", (0.012, B, 0.012), (0, chamber + B / 2, 0.013), "Gunmetal", 0.002))
        body.append(box("ejrod", (0.012, B * 0.6, 0.014), (0, chamber + B * 0.3, -0.014), "Gunmetal", 0.003))
        body.append(prism("rgrip", [(-0.005, -0.02), (-0.045, -0.02), (-0.075, -0.12), (-0.035, -0.125), (-0.01, -0.04)], 0.032, "Wood", 0.006))
        body.append(box("rguard", (0.008, 0.05, 0.004), (0, 0.005, -0.045), "Gunmetal", 0.001))
        body.append(box("rtrig", (0.006, 0.006, 0.02), (0, 0.0, -0.035), "Gunmetal", 0.001, rot=(15, 0, 0)))
        body.append(box("hammer", (0.008, 0.02, 0.022), (0, rear + 0.012, 0.022), "Gunmetal", 0.002, rot=(-25, 0, 0)))
        c = cyl("cyl", 0.02, 0.042, (0, chamber - 0.022, -0.002), material="Blued", seg=6, bevel=0.004)
        for k in range(6):
            a = k / 6 * math.tau
            h = cyl("ch", 0.0045, 0.05, (math.cos(a) * 0.012, chamber - 0.022, -0.002 + math.sin(a) * 0.012), material="Blued", seg=10)
            boolean(c, h)
        parts["Cylinder"] = join("Cylinder", [c])
        set_origin(parts["Cylinder"], (0, chamber - 0.022, -0.002))
    else:
        rlen = front - rear
        mat_r = "Polymer" if g["id"] in ("glock18",) else ("Polymer" if g["furn"] == "polymer" and kind in ("bullpup", "p90") else "Gunmetal")
        if g["id"] in ("famas", "aug", "p90"): mat_r = "Polymer" if g["id"] != "aug" else "Tan"
        upper = box("upper", (rw, rlen, rh * 0.5), (0, (front + rear) / 2, top - rh * 0.25), mat_r, 0.004)
        lower = box("lower", (rw * 0.94, rlen * 0.75, rh * 0.5), (0, rear + rlen * 0.42, top - rh * 0.72), mat_r, 0.004)
        body += [upper, lower]
        if g["sights"] == "ak" or g["magtype"] == "curved_ak":  # AK dust cover (rounded)
            body.append(cyl("cover", rw * 0.5, rlen * 0.7, (0, rear + rlen * 0.4, top - 0.004), material=mat_r, seg=16))
        # ejection port detail
        body.append(box("port", (0.003, 0.05, 0.016), (rw / 2, chamber - 0.03, 0.004), "Blued"))
        if g["rail"]:
            rail_len = rlen * (0.9 if not bullpup else 0.5)
            ry = rear + rail_len / 2 + (0.0 if not bullpup else rlen * 0.45)
            body.append(box("rail", (0.021, rail_len, 0.008), (0, ry, top + 0.004), "Gunmetal", 0.001))
            n = int(rail_len / 0.01)
            for i in range(n):
                body.append(box("rib", (0.023, 0.005, 0.004), (0, ry - rail_len / 2 + 0.005 + i * 0.01, top + 0.009), "Gunmetal"))
        # pistol grip + trigger guard
        if not (g["id"] in INTEGRAL_WOOD or kind in ("lever",)) or g["id"] in ("rem870",):
            gm = F if g["furn"] != "metal" else "Polymer"
            if g["id"] == "rem870": gm = "Wood"
            gz = top - rh + 0.004
            body.append(prism("grip", [(-0.012, gz), (-0.062, gz), (-0.1, gz - 0.11), (-0.06, gz - 0.115), (-0.035, gz - 0.02)], 0.03, gm, 0.006))
        body.append(box("guard", (0.012, 0.06, 0.004), (0, 0.0, top - rh - 0.022), "Gunmetal", 0.001))
        body.append(box("trig", (0.006, 0.006, 0.02), (0, 0.0, top - rh - 0.008), "Gunmetal", 0.001, rot=(15, 0, 0)))

    # ---------------------------------------------------------------- barrel
    br = 0.0065 if handgun else (0.016 if big else (0.011 if cat in ("Sniper", "DMR") else 0.0095))
    if kind == "shotgun_double":
        b1 = cyl("b1", 0.0115, B, (-0.012, chamber + B / 2, 0.0), material="Blued", seg=20)
        b2 = cyl("b2", 0.0115, B, (0.012, chamber + B / 2, 0.0), material="Blued", seg=20)
        parts["Barrel"] = join("Barrel", [b1, b2])
    else:
        bb = cyl("barrel", br, B, (0, chamber + B / 2, 0.0), material="Blued", seg=20)
        bore = cyl("bore", br * 0.45, 0.04, (0, muzzle - 0.01, 0.0), material="Blued", seg=12)
        boolean(bb, bore)
        if kind == "revolver" or kind == "pistol":
            pass
        parts["Barrel"] = join("Barrel", [bb])
    set_origin(parts["Barrel"], (0, chamber, 0))
    # integral muzzle devices
    if g["id"] in ("ak74m", "rpk"):
        body.append(cyl("brake", 0.012, 0.08, (0, muzzle - 0.03, 0), material="Blued", seg=16))
        muzzle += 0.05
    if g["id"] in ("m82", "m95", "tac50"):
        d = cyl("amb", 0.03, 0.13, (0, muzzle + 0.05, 0), material="Gunmetal", seg=6, bevel=0.004)
        for k in range(2):
            boolean(d, box("slot", (0.08, 0.025, 0.04), (0, muzzle + 0.02 + k * 0.05, 0)))
        body.append(d); muzzle += 0.115
    if g["id"] == "svd":
        body.append(cyl("svdfh", 0.012, 0.08, (0, muzzle - 0.03, 0), material="Blued", seg=10))
        muzzle += 0.05

    # ---------------------------------------------------------------- handguard / furniture
    gl = min(B * 0.75, 0.42) if not big else B * 0.45
    if g["guard"] in ("wood", "poly"): gl = min(B * 0.5, 0.26)
    gy0 = front
    if bullpup: gy0 = max(chamber + 0.12, 0.05)
    gq = g["guard"]
    if g["id"] in INTEGRAL_WOOD or kind == "lever":
        # one-piece stock: wrist + forend under barrel
        fe = min(B * 0.8, 0.6) if kind != "shotgun_double" else 0.25
        fend = front + fe
        yb = -pull
        prof = [(yb, 0.004), (-0.13, -0.004), (-0.06, -0.012), (front - 0.02, -0.006), (fend - 0.01, -0.004), (fend, -0.012),
                (fend - 0.01, -0.032), (front, -0.045), (0.05, -0.05), (0.0, -0.052), (-0.025, -0.095), (-0.065, -0.098),
                (-0.1, -0.062), (yb, -0.135)]
        body.append(prism("stock1", prof, 0.04, "Wood", 0.006))
        body.append(box("butt", (0.042, 0.012, 0.14), (0, yb - 0.004, -0.066), "Rubber", 0.004))
        if kind == "lever":
            body.append(box("lever", (0.01, 0.1, 0.012), (0, -0.02, -0.075), "Gunmetal", 0.003))
            body.append(cyl("loop", 0.02, 0.01, (0, -0.07, -0.08), axis="X", material="Gunmetal"))
    elif gq == "rail":
        gq_obj = box("guard", (0.045, gl, 0.048), (0, gy0 + gl / 2, -0.006), "Gunmetal", 0.004)
        for i in range(int(gl / 0.03)):  # M-LOK slots
            boolean(gq_obj, box("slot", (0.06, 0.016, 0.008), (0, gy0 + 0.02 + i * 0.03, -0.012)))
        body.append(gq_obj)
        body.append(box("grail", (0.021, gl, 0.008), (0, gy0 + gl / 2, 0.022), "Gunmetal", 0.001))
        for i in range(int(gl / 0.01)):
            body.append(box("rib", (0.023, 0.005, 0.004), (0, gy0 + 0.005 + i * 0.01, 0.027), "Gunmetal"))
    elif gq in ("wood", "poly", "vent"):
        m = "Wood" if gq == "wood" else ("Gunmetal" if gq == "vent" else "Polymer")
        hg = cyl("guard", 0.024, gl, (0, gy0 + gl / 2, -0.008), material=m, seg=16, r2=0.021)
        hg.scale = (1, 1, 1.15)
        if gq == "vent":
            for i in range(int(gl / 0.04)):
                boolean(hg, cyl("vh", 0.006, 0.1, (0, gy0 + 0.02 + i * 0.04, 0), axis="X", seg=8))
        body.append(hg)
    elif gq == "tube":
        body.append(cyl("guard", 0.028, gl, (0, gy0 + gl / 2, 0), material="Gunmetal", seg=8, bevel=0.003))
    elif gq == "ai":
        body.append(box("guard", (0.05, gl, 0.055), (0, gy0 + gl / 2, -0.01), "Paint_Olive", 0.006))
    elif gq == "am":
        body.append(box("guard", (0.07, gl, 0.085), (0, gy0 + gl / 2, -0.008), "Gunmetal", 0.006))
        body.append(box("carry", (0.016, 0.16, 0.01), (0, chamber + 0.05, 0.075), "Gunmetal", 0.003))
    elif gq == "pump":
        fe = box("pumpb", (0.044, 0.18, 0.042), (0, chamber + 0.2, -0.026), F if F != "Gunmetal" else "Polymer", 0.008)
        for i in range(8):
            boolean(fe, box("gr", (0.06, 0.006, 0.006), (0, chamber + 0.13 + i * 0.018, -0.006)))
        parts["Bolt"] = join("Bolt", [fe])

    # magazine tubes (shotguns, lever) — part of body
    if g["magtype"] == "tube":
        tl = B * 0.78
        body.append(cyl("magtube", 0.011, tl, (0, chamber + tl / 2, -0.026), material="Blued", seg=16))
        body.append(cyl("cap", 0.013, 0.02, (0, chamber + tl, -0.026), material="Blued", seg=16))

    # ---------------------------------------------------------------- stocks
    st = g["stock"]
    if g["id"] in INTEGRAL_WOOD or kind == "lever":
        pass
    elif st == "tube":
        body.append(cyl("buffer", 0.015, 0.2, (0, rear - 0.1, -0.005), material="Gunmetal", seg=16))
        body.append(box("stockbody", (0.04, 0.16, 0.085), (0, -pull + 0.08, -0.03), F if F != "Gunmetal" else "Polymer", 0.008, taper=(1, 0.75)))
        body.append(box("pad", (0.042, 0.012, 0.11), (0, -pull, -0.04), "Rubber", 0.004))
    elif st in ("fixed_poly", "fixed_wood", "thumbhole"):
        m = "Wood" if st == "fixed_wood" or (st == "thumbhole" and g["furn"] == "wood") else "Polymer"
        yb = -pull; yr = rear + 0.005
        drop = -0.03 if g["sights"] == "ak" else -0.008
        prof = [(yr, top - 0.004), (yb, top + drop), (yb, top + drop - 0.13), (yr - 0.06, top - rh - 0.01), (yr, top - rh + 0.01)]
        s_ = prism("stock", prof, 0.04, m, 0.007)
        if st == "thumbhole":
            boolean(s_, box("th", (0.1, 0.07, 0.035), (0, yr - 0.07, top - rh * 0.8)))
        body.append(s_)
        body.append(box("pad", (0.042, 0.012, 0.13), (0, yb - 0.004, top + drop - 0.065), "Rubber", 0.004))
    elif st in ("fold_skeleton", "wire"):
        th = 0.012 if st == "fold_skeleton" else 0.006
        sl = pull + rear
        body.append(box("sk1", (th, sl, th), (0, (rear - pull) / 2, -0.005), "Polymer" if st == "fold_skeleton" else "Gunmetal", 0.002))
        body.append(box("sk2", (th, sl, th), (0, (rear - pull) / 2, -0.07), "Polymer" if st == "fold_skeleton" else "Gunmetal", 0.002, rot=(6, 0, 0)))
        body.append(box("pad", (0.04, 0.02, 0.1), (0, -pull, -0.04), "Rubber", 0.004))
    elif st == "precision":
        sl = pull + rear
        body.append(prism("stockp", [(rear, top - 0.004), (-pull, top - 0.01), (-pull, top - 0.15), (-pull + 0.09, top - 0.15), (-pull + 0.13, top - 0.07), (rear, top - rh)], 0.045, "Paint_Olive" if g["guard"] == "ai" else "Polymer", 0.006))
        if False: body.append(box("stock", (0.045, sl, 0.05), (0, (rear - pull) / 2, -0.035), "Paint_Olive" if g["guard"] == "ai" else "Polymer", 0.006))
        body.append(box("cheek", (0.035, 0.15, 0.03), (0, -pull + 0.13, 0.004), "Polymer", 0.006))
        body.append(box("pad", (0.045, 0.02, 0.13), (0, -pull, -0.05), "Rubber", 0.004))
        body.append(box("monopod", (0.012, 0.012, 0.06), (0, -pull + 0.06, -0.085), "Gunmetal", 0.002))
    elif st == "am":
        sl = pull + rear
        body.append(box("stock", (0.05, sl, 0.05), (0, (rear - pull) / 2, -0.03), "Gunmetal", 0.006))
        body.append(box("pad", (0.06, 0.04, 0.15), (0, -pull, -0.05), "Rubber", 0.01))
    elif bullpup:
        body.append(box("pad", (0.045, 0.015, 0.12), (0, -pull, top - rh * 0.6), "Rubber", 0.004))

    # ---------------------------------------------------------------- magazines
    mt = g["magtype"]
    mw_y = chamber - 0.055 if not bullpup else -pull + 0.14
    mw_z = top - rh
    mag = None
    if mt in ("grip", "grip_ext"):
        ext = 0.045 if mt == "grip_ext" else 0.0
        if kind == "pistol":
            gp = box("pgrip", (rw, 0.045, 0.1), (0, rear + 0.028, -0.07), F if F != "Gunmetal" else "Polymer", 0.006, rot=(-15, 0, 0))
            body.append(gp)
            mag = box("mag", (rw * 0.85, 0.034, 0.1 + ext), (0, rear + 0.022 - 0.0, -0.08 - ext / 2), "Polymer", 0.002, rot=(-15, 0, 0))
            mw_y, mw_z = rear + 0.04, -0.03
        else:  # MP7/UZI magazine through grip
            mag = box("mag", (0.022, 0.03, 0.16 + ext), (0, -0.04, mw_z - 0.09 - ext / 2), "Polymer", 0.002, rot=(-12, 0, 0))
            mw_y = -0.04
    elif mt in ("straight", "box_sg", "box_large", "rotary"):
        dims = {"straight": (0.024, 0.06 if g["cal"] not in ("308", "762x54", "3006", "303", "338", "408") else 0.085, 0.13 if cat != "Sniper" else 0.08),
                "box_sg": (0.04, 0.09, 0.12), "box_large": (0.05, 0.13, 0.11), "rotary": (0.03, 0.04, 0.04)}[mt]
        mag = box("mag", dims, (0, mw_y, mw_z - dims[2] / 2 + 0.01), "Polymer" if mt != "box_large" else "Gunmetal", 0.003, rot=(8 if mt == "straight" else 0, 0, 0))
    elif mt in ("curved_ar", "curved_ak"):
        n, segl, bend = (4, 0.045, 5) if mt == "curved_ar" else (5, 0.045, 7)
        segs = []
        y, z, a = mw_y, mw_z + 0.01, 0.0
        for i in range(n):
            a += bend
            o = box("ms", (0.024, 0.065 if mt == "curved_ak" else 0.06, segl + 0.002), (0, y, z - segl / 2), "Polymer" if g["furn"] != "wood" or mt == "curved_ar" else "Brass" if False else "Polymer", 0.002, rot=(a, 0, 0))
            segs.append(o)
            y += math.sin(math.radians(a)) * segl; z -= math.cos(math.radians(a)) * segl
        mag = join("mag", segs)
    elif mt == "drum":
        mag = cyl("mag", 0.1, 0.07, (0, mw_y + 0.02, mw_z - 0.09), axis="X", material="Gunmetal", seg=32, bevel=0.004)
    elif mt == "top":
        mag = box("mag", (0.055, 0.32, 0.03), (0, -0.05, top + 0.022), "Glass", 0.004)
        mw_y, mw_z = -0.05, top + 0.01
    elif mt == "belt":
        mag = box("mag", (0.08, 0.12, 0.1), (-0.05, chamber - 0.08, mw_z - 0.04), "Paint_Olive", 0.004)
        body.append(box("feedcover", (rw * 1.05, 0.16, 0.02), (0, chamber - 0.07, top + 0.01), "Gunmetal", 0.004))
        body.append(box("carryh", (0.012, 0.1, 0.012), (0, chamber + 0.12, 0.05), "Polymer", 0.003))
    elif mt == "internal":
        body.append(box("floor", (0.03, 0.08, 0.012), (0, chamber - 0.06, mw_z - 0.005), "Gunmetal", 0.002))
    if mag is not None:
        parts["Mag"] = join("Mag", [mag])
        set_origin(parts["Mag"], (0, mw_y, mw_z))

    # ---------------------------------------------------------------- moving parts for long guns
    if "Bolt" not in parts and not handgun:
        if g["action"] == "Bolt":
            hb = cyl("bolt", 0.009, 0.13, (0, chamber - 0.08, 0.004), material="Steel", seg=16)
            arm = cyl("arm", 0.0045, 0.06, (0.03, chamber - 0.11, 0.004), axis="X", material="Steel", seg=10)
            knob = sphere("knob", 0.011, (0.062, chamber - 0.11, -0.004), "Polymer")
            parts["Bolt"] = join("Bolt", [hb, arm, knob])
            set_origin(parts["Bolt"], (0, chamber - 0.08, 0.004))
        elif g["sights"] == "ak" or g["magtype"] == "curved_ak":
            parts["Bolt"] = join("Bolt", [box("ch", (0.03, 0.012, 0.01), (rw / 2 + 0.012, chamber - 0.02, 0.0), "Steel", 0.002)])
            set_origin(parts["Bolt"], (rw / 2, chamber - 0.02, 0.0))
        elif kind == "shotgun_double":
            pass
        else:
            parts["Bolt"] = join("Bolt", [box("ch", (0.035, 0.018, 0.008), (0, rear + 0.01, top + 0.002), "Gunmetal", 0.002)])
            set_origin(parts["Bolt"], (0, rear + 0.01, top + 0.002))

    # ---------------------------------------------------------------- sights (line of sight height = sh)
    sg = g["sights"]
    sh = {"ar": 0.065, "drum_iron": 0.05, "famas": 0.085, "ak": 0.035, "peep": 0.035, "bead": 0.035, "ghost": 0.04, "pistol": 0.018}.get(sg, 0.0)
    sr_y = rear + 0.03 if sg not in ("ak",) else chamber + 0.03
    sf_y = min(muzzle - 0.03, gy0 + gl) if sg in ("ar",) else muzzle - 0.04
    if handgun: sr_y, sf_y = rear + 0.006, muzzle - 0.008
    if sg == "ar":
        body.append(box("rs_base", (0.024, 0.04, sh - top - 0.01), (0, sr_y, (sh + top) / 2 - 0.005), "Gunmetal", 0.002))
        body.append(tube("rs_ap", 0.007, 0.0025, 0.006, (0, sr_y, sh), "Gunmetal"))
        body.append(box("fs_base", (0.02, 0.02, sh - 0.005), (0, sf_y, sh / 2 - 0.003), "Gunmetal", 0.002, taper=(1, 0.6)))
        body.append(box("fs_post", (0.003, 0.003, 0.012), (0, sf_y, sh - 0.002), "Gunmetal"))
    elif sg in ("ak", "peep", "ghost", "bead", "drum_iron"):
        if sg != "bead":
            body.append(box("rs", (0.02, 0.02, sh - 0.01), (0, sr_y, sh / 2 + 0.002), "Gunmetal", 0.002))
            if sg in ("peep", "ghost"): body.append(tube("rsp", 0.008 if sg == "ghost" else 0.006, 0.0045 if sg == "ghost" else 0.0018, 0.004, (0, sr_y, sh), "Gunmetal"))
            if sg == "drum_iron": body.append(cyl("drum", 0.012, 0.016, (0, sr_y, sh - 0.004), axis="X", material="Gunmetal", seg=16))
        body.append(box("fs", (0.003, 0.003, sh - 0.004), (0, sf_y, sh / 2), "Gunmetal"))
        if sg in ("ak", "drum_iron"): body.append(tube("hood", 0.012, 0.01, 0.015, (0, sf_y, sh - 0.002), "Gunmetal"))
        if sg == "bead": body.append(sphere("bead", 0.0025, (0, muzzle - 0.01, sh), "Brass"))
    elif sg == "pistol":
        body.append(box("rs", (0.022, 0.008, 0.006), (0, sr_y, sh - 0.003), "Gunmetal", 0.001))
        body.append(box("fs", (0.004, 0.006, 0.008), (0, sf_y, sh - 0.004), "Gunmetal", 0.001))
    elif sg == "famas":
        body.append(box("handle", (0.018, 0.34, 0.012), (0, -0.05, sh - 0.012), "Polymer", 0.003))
        body.append(box("hl1", (0.012, 0.02, sh - top), (0, -0.2, (sh + top) / 2 - 0.006), "Polymer", 0.002))
        body.append(box("hl2", (0.012, 0.02, sh - top), (0, 0.1, (sh + top) / 2 - 0.006), "Polymer", 0.002))
        sr_y, sf_y = -0.18, 0.1
    elif sg == "none":
        sh = 0.0

    # integrated optics (P90 reflex, AUG scope) as part of body
    if g["id"] == "aug":
        body.append(cyl("augscope", 0.02, 0.16, (0, -0.02, 0.06), material="Tan", seg=20))
        body.append(box("augh", (0.02, 0.2, 0.035), (0, -0.02, 0.035), "Tan", 0.004))
        body.append(cyl("augl", 0.017, 0.005, (0, 0.06, 0.06), material="Lens", seg=20))
    if g["id"] == "p90":
        body.append(box("p90opt", (0.03, 0.06, 0.03), (0, -0.02, top + 0.05), "Polymer", 0.004))

    # built-in bipod (folded)
    if g["bipod"]:
        by = min(muzzle - 0.08, gy0 + gl)
        body.append(box("bpm", (0.03, 0.03, 0.02), (0, by, -0.03), "Gunmetal", 0.003))
        for sx in (-0.012, 0.012):
            body.append(cyl("leg", 0.005, 0.2, (sx, by - 0.1, -0.045), material="Gunmetal", seg=8))

    # ---------------------------------------------------------------- assemble
    b = join("Body", body)
    b.parent = root
    for k, o in parts.items():
        if o: o.parent = root
    orient_empties(root)
    empty("Muzzle", (0, muzzle, 0), root)
    empty("BarrelStart", (0, chamber, 0), root)
    if sh > 0:
        empty("SightRear", (0, sr_y, sh), root)
        empty("SightFront", (0, sf_y, sh), root)
    opt_y = rear + (front - rear) * (0.45 if not bullpup else 0.85)
    if bullpup: opt_y = max(-0.1, chamber + 0.02)
    rail_top = top + 0.008 if g["rail"] else top + 0.004
    if g["id"] in ("svd", "mosin"): rail_top = top + 0.02
    empty("OpticMount", (0, opt_y, rail_top), root)
    empty("UnderMount", (0, gy0 + gl * 0.55, -0.034 if not handgun else -0.036), root)
    if handgun: bpy.data.objects["UnderMount"].location = (0, chamber + 0.05, -0.04)
    empty("MagWell", (0, mw_y, mw_z), root)
    empty("Eject", (rw / 2 + 0.01, chamber - 0.03, 0.005), root)
    return root

def preview(path, root):
    import mathutils
    scn = bpy.context.scene
    scn.render.engine = "CYCLES"; scn.cycles.samples = 24; scn.cycles.device = "CPU"
    scn.render.resolution_x, scn.render.resolution_y = 900, 420
    world = bpy.data.worlds.new("w"); world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.6, 0.62, 0.65, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = 1.0
    scn.world = world
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); scn.collection.objects.link(cam)
    pts = [o.matrix_world @ v.co for o in scn.objects if o.type == "MESH" for v in o.data.vertices]
    ys = [p.y for p in pts]; zs = [p.z for p in pts]
    mid = (max(ys) + min(ys)) / 2; span = max(max(ys) - min(ys), (max(zs) - min(zs)) * 2.1)
    zm = (max(zs) + min(zs)) / 2
    cam.location = (2.0, mid, zm); cam.rotation_euler = (math.radians(90), 0, math.radians(90))
    cam.data.type = "ORTHO"; cam.data.ortho_scale = span * 1.08
    scn.camera = cam
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN")); sun.data.energy = 3; scn.collection.objects.link(sun)
    sun.rotation_euler = (math.radians(40), math.radians(20), math.radians(60))
    scn.render.filepath = path
    bpy.ops.render.render(write_still=True)

if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    data = json.load(open(os.path.join(os.path.dirname(__file__), "guns.json")))
    out = argv[0] if argv else "/tmp/guns"
    only = set(argv[1].split(",")) if len(argv) > 1 and argv[1] != "all" else None
    prev = len(argv) > 2 and argv[2] == "preview"
    os.makedirs(out, exist_ok=True)
    for g in data:
        if only and g["id"] not in only: continue
        try:
            root = build(g)
            export_fbx(os.path.join(out, g["id"] + ".fbx"))
            if prev: preview(os.path.join(out, "prev_" + g["id"] + ".png"), root)
            print("OK", g["id"])
        except Exception as e:
            import traceback; traceback.print_exc(); print("FAIL", g["id"], e)
