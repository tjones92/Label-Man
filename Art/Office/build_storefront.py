"""From repo root: blender -b --factory-startup -P Art/Office/build_storefront.py"""
from pathlib import Path
import sys
from math import pi
import bpy
from mathutils import Matrix, Vector
from random import Random

here = Path(__file__).resolve().parent
sys.path.insert(0, str(here))
import build_office as office
from build_office import group, box, area

bpy.ops.wm.open_mainfile(filepath=str(here / "Label Man Office.blend"))
scene = office.scene = bpy.context.scene
scene.camera.rotation_euler.x = pi/2 - .135
turn = Matrix.Rotation(scene.camera.rotation_euler.z, 4, 'Z')
rng = Random(713)
for name in ("Walnut paneling and door casing", "Office door leaf", "OfficeIntroSet", "Framed trade clipping",
             "Upstairs office sundries", "Contact shadows"):
    collection = bpy.data.collections[name]
    for obj in list(collection.objects):
        if obj.name.startswith(("Fountain pen","Pen cap band","Gold pocket clip","Bent paper clip")):
            bpy.data.collections["Ruled A&R desk pad"].objects.link(obj)
            collection.objects.unlink(obj)
        else:
            bpy.data.objects.remove(obj, do_unlink=True)
    bpy.data.collections.remove(collection)
lamp = bpy.data.collections["Articulated desk lamp"]
for obj in list(lamp.objects):
    bpy.data.objects.remove(obj, do_unlink=True)
bpy.data.collections.remove(lamp)
old = set(scene.collection.children)
mat = bpy.data.materials
office.glass = mat["Smoked molded glass"]
import storefront_finishes
storefront_finishes.make()
import storefront_models as shop
from storefront_models import wood, wall, olive, steel, carton

group("Storefront shell")
box("Linoleum", (0,.25,-.035), (5.1,8.94,.065), mat["Marbled vinyl floor tile"], grain=(0,1), grain_scale=(.9144,.9144))
box("Acoustic tiles", (0,.25,2.69), (5.1,8.94,.08), mat["Acoustic ceiling tile"], grain=(0,1))
for side in (-1,1):
    box("Plaster", (2.53*side,.25,1.325), (.1,8.94,2.65), wall, grain=(1,2), grain_scale=(1.6,1.6))
    box("Skirting", (2.46*side,.25,.075), (.04,8.8,.15), wood, grain=(1,2))
box("Rear wall", (0,-4.1,1.325), (5,.1,2.65), wall, grain=(0,2), grain_scale=(1.6,1.6))
for x,w in ((-2.22,.56),(.82,3.36)):
    box("Stockroom partition", (x,-1.38,1.325), (w,.1,2.65), wall, grain=(0,2), grain_scale=(1.6,1.6))
box("Stockroom header", (-1.4,-1.38,2.4), (1.08,.1,.5), wall)
for x in (-1.94,-.86):
    box("Jamb", (x,-1.38,1.08), (.065,.14,2.16), wood)
box("Poster wall", (2.03,4.55,1.325), (.94,.2,2.65), wall, grain=(0,2), grain_scale=(1.6,1.6))
box("Left reveal", (-2.448,4.681,1.325), (.1,.14,2.65), wall)
shop.refit()
shop.glazing()
shop.lamp()
shop.console()
shop.walls()
for i,x in enumerate((-2.14,-1.654,-1.16,-.505,.131)):
    group("Window stock" if i==0 else f"Window consignment {i+1}")
    carton(x,4.095,0,"SINGLES")
    if i != 2:
        carton(x,4.095,.36,"PROMOS" if i<2 else "45 RPM",True,i==4)

group("Packing room")
for x in (-1.65,0,1.65):
    for dx in (-.78,.78):
        for y in (-3.99,-3.45):
            box("Upright",(x+dx,y,1.14),(.035,.035,2.28),olive)
    for j in range(5):
        z = .09+j*.485
        box("Shelf",(x,-3.72,z),(1.57,.54,.038),olive)
        if j<4:
            for k in range(rng.randint(1,3)):
                carton(x-.49+k*.49,-3.72,z+.02,("RETURNS","PROMOS","SINGLES")[j%3])
box("Dispatch bench",(1.46,-2.02,.865),(1.78,.73,.07),wood,grain=(0,1))
for x in (.66,2.25):
    for y in (-1.75,-2.29):
        box("Leg",(x,y,.415),(.071,.071,.83),steel)
carton(1.93,-2,.90,"OUTBOUND",True)

shop.avenue()
shop.passersby()

group("Shop lighting")
area("North window",(0,4.29,2.37),(0,.7,.58),410,(1,.92,.84),3.6)
area("Ceiling bounce",(-1,.5,2.52),(0,3,1),115,(1,.81,.6),2.1)
area("Packing light",(0,-2.6,2.59),(0,-2.6,0),180,(1,.91,.78),2)
area("Afternoon",(-4,8,9),(0,14,0),4700,(1,.91,.76),6)
scene.world.node_tree.nodes["Background"].inputs[1].default_value=1.1
bpy.context.view_layer.update()
for collection in scene.collection.children:
    if collection not in old:
        for obj in collection.objects:
            if not obj.parent:
                obj.matrix_world = turn @ obj.matrix_world
bpy.context.view_layer.update()
# Keep a clear aisle to the door, with the phone within reach of the owner.
scene.camera.data.clip_end = 36
scene.camera.location += turn.to_3x3() @ Vector((0,-.10,.018))
sideboard = (turn @ Matrix.Translation((2.065,2.93,0)) @ Matrix.Rotation(-pi/2,4,'Z')
             @ Matrix.Translation((-.286,-2.418,0)))
for obj in bpy.data.collections["Desk and credenza"].objects:
    if obj.name.startswith(("Credenza","Inset cabinet")):
        obj.matrix_world = sideboard @ obj.matrix_world
for name, transform in (
    ("Olive mechanical typewriter", sideboard @ Matrix.Translation((-.25,0,0))),
    ("Right record sleeves", sideboard @ Matrix.Translation((-.32,0,0))),
    ("Honey Bakelite rotary telephone", Matrix.Translation((.135,-1.01,-.096))),
    ("OfficePhoneReceiver", Matrix.Translation((.135,-1.01,-.096))),
    ("Left record sleeves", Matrix.Translation((-.415,-.938,-.101))),
):
    for obj in bpy.data.collections[name].objects:
        obj.matrix_world = transform @ obj.matrix_world
bpy.data.lights["North window"].energy = 260
bpy.data.lights["Ceiling bounce"].energy = 84
bpy.context.view_layer.update()
# Leave room between the paper piles and keep the full handset in frame.
for name, dx in (("Three-ring flip calendar",-.285),("Honey Bakelite rotary telephone",-.285),("OfficePhoneReceiver",-.285),
                 ("Left record sleeves",.32)):
    for obj in bpy.data.collections[name].objects:
        obj.location.x += dx
# Keep the lamp base and guest chair clear of the newspaper and desk.
for obj in bpy.data.collections["Olive fiberglass guest chair"].objects:
    obj.location += turn.to_3x3() @ Vector((.136,.618,-.002))
for obj in bpy.data.collections["Trade papers"].objects:
    obj.location += turn.to_3x3() @ Vector((.009,-.215,0))
bpy.context.view_layer.update()
# Placed after the camera settles, so it sits where the player will see it.
shop.notepad(scene, 1868, 930)
bpy.context.view_layer.update()
if "--grey" in sys.argv:
    import storefront_proof
    storefront_proof.render(scene, turn, here.parents[1]/"tmp/tier1")
elif "--proof" in sys.argv:
    import storefront_proof
    storefront_proof.colour(scene, here.parents[1]/"tmp/tier1/colour.png")
else:
    office.export_scene(here, "Tier 1 Storefront.blend", str(here.parents[1]/"UI/Office/storefront.glb"))
