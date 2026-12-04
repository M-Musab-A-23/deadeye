"""Render the Meridian environment look-development plate from its Blender source."""
import bpy
import math
from mathutils import Vector
from pathlib import Path

root = Path(__file__).resolve().parents[1]
scene = bpy.context.scene
for mat in bpy.data.materials:
    tint = tuple(mat.diffuse_color)
    mat.use_nodes = True
    surface = mat.node_tree.nodes.get("Principled BSDF")
    if surface is None:
        continue
    surface.inputs["Base Color"].default_value = tint
    surface.inputs["Metallic"].default_value = .6 if mat.name in ("Titanium","Brass") else .28
    surface.inputs["Roughness"].default_value = .29 if mat.name=="Glass" else .39
    if mat.name in ("Ice", "Window"):
        surface.inputs["Emission Color"].default_value = tint
        surface.inputs["Emission Strength"].default_value = 2

world = scene.world
world.use_nodes = True
sky = world.node_tree.nodes.new("ShaderNodeTexSky")
sky.sky_type = "NISHITA"
sky.sun_elevation = math.radians(9)
sky.sun_rotation = math.radians(33)
sky.air_density = 1.3
world.node_tree.links.new(sky.outputs[0], world.node_tree.nodes["Background"].inputs[0])
world.node_tree.nodes["Background"].inputs[1].default_value = .23
bpy.ops.object.camera_add(location=(-5.8,-6.9,2.75))
cam = bpy.context.object
cam.rotation_euler = (Vector((1.4,12,3.25))-cam.location).to_track_quat("-Z","Y").to_euler()
cam.data.lens = 30
scene.camera = cam
scene.render.engine = "CYCLES"
scene.cycles.samples = 8
scene.cycles.use_denoising = True
scene.render.resolution_x = 1280
scene.render.resolution_y = 720
scene.render.resolution_percentage = 100
scene.render.filepath = str(root/"ArtSource"/"Meridian-preview.png")
bpy.ops.render.render(write_still=True)
