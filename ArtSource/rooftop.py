import bpy
import math
import random
from pathlib import Path

root = Path(__file__).resolve().parents[1]
bpy.ops.object.select_all(action="SELECT")
bpy.ops.object.delete(use_global=False)
rng = random.Random(23)
palette = {
    "Basalt": (.075, .083, .104), "Titanium": (.38, .41, .44),
    "Crimson": (.48, .018, .045), "Ice": (.66, .87, .94),
    "Glass": (.11, .2, .27), "Brass": (.53, .34, .16),
    "Window": (.98, .69, .37), "Pearl": (.78, .75, .68)
}
mats = {}
for name, rgb in palette.items():
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = (*rgb, 1)
    mats[name] = mat

def block(name, pos, size, mat, bevel=0):
    bpy.ops.mesh.primitive_cube_add(size=1, location=pos)
    obj = bpy.context.object
    obj.name = name
    obj.dimensions = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    obj.data.materials.append(mats[mat])
    if bevel:
        edge = obj.modifiers.new("Machined edge", "BEVEL")
        edge.width = bevel
        edge.segments = 3
        obj.modifiers.new("Face normals", "WEIGHTED_NORMAL")
        bpy.ops.object.convert(target="MESH")
    return obj

# A cantilevered competition deck with inlaid lane markers and ribbed galleries.
block("Floating plinth", (0, 5, -.48), (18, 25, .8), "Basalt", .16)
for i in range(-4, 5):
    block("Deck panel", (2*i, 5, -.06), (1.97, 25, .12), "Titanium", .035)
for side in (-1, 1):
    for x, width, mat in [(7.8,.075,"Ice"),(7.98,.18,"Crimson"),(4,.025,"Brass")]:
        block("Inlaid runner", (side*x, 5, .018), (width, 24.7, .025), mat)
    for y in range(-5,18,2):
        block("Gallery fin", (side*8.55, y, 1.05), (.4,.21,2.1), "Basalt", .045)
        block("Edge lamp", (side*8.32,y,1.43), (.045,.16,.74), "Ice")
    block("Gallery rail", (side*8.55,5.6,2.13), (.45,23,.12), "Brass", .04)
    block("Gate pier", (side*6.9,12,3.4), (.87,1.15,6.8), "Basalt", .13)
    block("Gate reveal", (side*6.4,12,3.5), (.09,.78,6.4), "Crimson")
block("Lintel", (0,12,6.75), (14.6,1.15,.48), "Basalt", .12)
block("Lintel light", (0,11.4,6.65), (13.3,.06,.045), "Ice")
for y in range(-4,16):
    block("Distance mark", (-7.3,y,.014), (.58 if y%5==0 else .23,.055,.022), "Pearl")

# Layered urban silhouettes with setbacks, vertical mullions and occupied floors.
for row in range(2):
    for index in range(19):
        x = (index-9)*4.8 + rng.uniform(-1,1)
        y = 33 + row*19 + rng.uniform(0,5)
        top = rng.uniform(4,17) + row*3
        width, depth = rng.uniform(2.7,4.3), rng.uniform(2.6,4.4)
        block("City tower", (x,y,(top-15)/2), (width,depth,top+15), "Glass")
        block("Penthouse", (x,y,top+.42), (.72*width,.76*depth,.84), "Basalt")
        for level in range(-3,int(top),2):
            block("Ribbon glazing", (x,y-depth/2-.02,level), (.88*width,.06,.12),
                  "Window" if rng.random()<.26 else "Titanium")

# Batch static geometry by finish for inexpensive rendering in Unity.
for mat in mats.values():
    bpy.ops.object.select_all(action="DESELECT")
    group = [obj for obj in bpy.context.scene.objects if obj.type=="MESH" and obj.data.materials[0]==mat]
    if group:
        for obj in group:
            obj.select_set(True)
        bpy.context.view_layer.objects.active = group[0]
        bpy.ops.object.join()
        group[0].name = mat.name
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
bpy.ops.wm.save_as_mainfile(filepath=str(root/"ArtSource"/"Meridian.blend"))
bpy.ops.export_scene.fbx(filepath=str(root/"Assets"/"Art"/"Meridian.fbx"), axis_forward="-Z", axis_up="Y", bake_anim=False)
