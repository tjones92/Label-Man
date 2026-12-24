"""Build everything that moves on the avenue outside the Tier 1 window: ten pedestrians and the cars.

Usage, from the repo root: blender -b --factory-startup -P Art/Office/build_street_life.py [-- <output-directory>]
With no output directory it writes Art/Office/Street Life.blend and UI/Office/street_life.glb.
UI/Office/StreetLife.cs places the models, walks them and drives them."""
from pathlib import Path
import sys

import bpy

here = Path(__file__).resolve().parent
sys.path.insert(0, str(here))
import street_people

arguments = sys.argv[sys.argv.index("--")+1:] if "--" in sys.argv else []
only = [a[5:] for a in arguments if a.startswith("only=")]
chosen = [a for a in arguments if not a.startswith("only=")]

bpy.ops.wm.read_homefile(use_empty=True, use_factory_startup=True)
scene = bpy.context.scene
for name, roughness in (("Street skin", .62), ("Street hair", .58), ("Street cloth", .92), ("Street leather", .34)):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Roughness"].default_value = roughness
    colour = mat.node_tree.nodes.new("ShaderNodeVertexColor")
    colour.layer_name = "Color"
    decode = mat.node_tree.nodes.new("ShaderNodeGamma")     # the vertices carry sRGB
    decode.inputs["Gamma"].default_value = 2.2
    mat.node_tree.links.new(colour.outputs["Color"], decode.inputs["Color"])
    mat.node_tree.links.new(decode.outputs["Color"], bsdf.inputs["Base Color"])

people = bpy.data.collections.new("People")
scene.collection.children.link(people)
for figure in street_people.cast_list():
    if not only or figure.name in only:
        figure.build(people)
        print("BUILT", figure.name)
if not only or "cars" in only:
    import street_cars
    street_cars.build(scene)

out = Path(chosen[0]) if chosen else here
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(out/"Street Life.blend"))
bpy.ops.export_scene.gltf(filepath=str(out/"street_life.glb" if chosen else here.parents[1]/"UI/Office/street_life.glb"),
                          export_animations=False, export_skins=True, export_yup=True, export_apply=False, export_vertex_color="ACTIVE")
print("FINISHED")
