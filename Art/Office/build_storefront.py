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
from build_office import group, box, cyl, material, area, link

bpy.ops.wm.open_mainfile(filepath=str(here / "Label Man Office.blend"))
scene = office.scene = bpy.context.scene
scene.camera.rotation_euler.x = pi/2 - .135
turn = Matrix.Rotation(scene.camera.rotation_euler.z, 4, 'Z')
rng = Random(713)
for name in ("Walnut paneling and door casing", "Office door leaf", "OfficeIntroSet", "Framed trade clipping"):
    collection = bpy.data.collections[name]
    for obj in list(collection.objects):
        bpy.data.objects.remove(obj, do_unlink=True)
    bpy.data.collections.remove(collection)
old = set(scene.collection.children)
mat = bpy.data.materials
office.glass = mat["Smoked molded glass"]
wood = mat["Walnut panel 1"]
steel = mat["Brushed dark steel"]
gold = mat["Warm polished brass"]
cream = mat["Cream enamelled aluminium"]
black = mat["Black shellac"]
paper = mat["Cream writing stock"]
olive = mat["Office green steel"]
wall = material("Limestone wash", "c4b294", .87)
red = material("Vermilion ink", "a43c25")
ochre = material("Gold leaf", "e9b658", .38, .24)
ink = material("Midnight ink", "172328")
kraft = material("Corrugated card", "a9794e", .92)
tape = material("Gummed tape", "92633b")
pane = material("Plate glass", "a4c9cb", .12)
pane.node_tree.nodes["Principled BSDF"].inputs["Alpha"].default_value = .065
pane.surface_render_method = 'BLENDED'


def title(body, x, y, z, size, paint, reverse=False, angle=0):
    data = bpy.data.curves.new(body, 'FONT')
    data.align_x = data.align_y = 'CENTER'
    data.body, data.size = body, size
    data.offset = size * .012
    obj = link(bpy.data.objects.new(body, data), body, paint)
    obj.location = (x, y, z)
    obj.rotation_euler = (pi/2, 0, angle)
    obj.scale.x = -.79 if reverse else .79
    return obj


def disc(x, y, z, radius, paint):
    cyl("Pressed disc", (x,y,z), (x,y-.004,z), radius, paint, sides=48)


group("Storefront shell")
box("Linoleum", (0,.25,-.035), (5.1,8.8,.065), mat["Marbled vinyl floor tile"], grain=(0,1), grain_scale=(.9144,.9144))
box("Acoustic tiles", (0,.25,2.69), (5.1,8.8,.08), mat["Acoustic ceiling tile"], grain=(0,1))
for side in (-1,1):
    box("Plaster", (2.53*side,.25,1.325), (.1,8.8,2.65), wall)
    box("Skirting", (2.46*side,.25,.075), (.04,8.8,.15), wood, grain=(1,2))
box("Rear wall", (0,-4.1,1.325), (5,.1,2.65), wall)
for x,w in ((-2.22,.56),(.82,3.36)):
    box("Stockroom partition", (x,-1.38,1.325), (w,.1,2.65), wall)
box("Stockroom header", (-1.4,-1.38,2.4), (1.08,.1,.5), wall)
for x in (-1.94,-.86):
    box("Jamb", (x,-1.38,1.08), (.065,.14,2.16), wood)
box("Showcase knee wall", (-.97,4.55,.175), (3.06,.2,.35), wall)
box("Window ledge", (-.97,4.53,.36), (3.06,.29,.04), wood, grain=(0,1))
box("Poster wall", (2.03,4.55,1.325), (.94,.2,2.65), wall)
for x in (-2.44,.52,1.56):
    box("Anodized jamb", (x,4.54,1.32), (.085,.16,2.64), steel)
box("Picture window", (-.96,4.55,1.5), (2.9,.008,2.24), pane, 0)
box("Transom", (1.04,4.55,2.4), (.96,.008,.46), pane, 0)
box("Lintel", (1.04,4.54,2.15), (1,.16,.08), steel)
for i in range(13):
    box("Venetian slat", (-.96,4.38,2.59-i*.052), (2.91,.082,.005), cream,.002).rotation_euler.x=.35
for x in (-2.24,-1.43,-.46,.32):
    box("Cotton webbing", (x,4.335,2.28), (.031,.006,.72), mat["Cotton ladder tape"],0)
for i,body in enumerate(("RECORD PRODUCTIONS","ARTIST MANAGEMENT","INDEPENDENT MUSIC RELEASES")):
    z = 1.68-i*.145
    title(body,-.97,4.52,z,.158,ochre,True)
    title(body,-.963,4.53,z-.009,.158,ink,True).data.offset=.004

group("Office door leaf")
hinge = link(bpy.data.objects.new("OfficeDoorHinge",None),"OfficeDoorHinge")
hinge.location=(1.51,4.54,0)
for x in (.61,1.47):
    box("Stile",(x,4.54,1.055),(.08,.07,2.11),steel)
for z,h in ((.08,.16),(2.065,.09),(.97,.04)):
    box("Rail",(1.04,4.54,z),(.78,.07,h),steel)
box("Door glass",(1.04,4.54,1.09),(.78,.008,1.86),pane,0)
for x in (.65,1.43):
    cyl("Handle support",(x,4.54,.97),(x,4.414,.97),.016,gold)
    cyl("Sign twine",(1.04,4.48,1.83),(.52+x*.5,4.48,1.61),.003,ink)
cyl("Push bar",(.63,4.414,.97),(1.45,4.414,.97),.017,gold)
box("Sign border",(1.04,4.48,1.50),(.44,.02,.23),ink)
box("Sign enamel",(1.04,4.466,1.50),(.418,.01,.208),paper)
title("OPEN",1.04,4.456,1.5,.156,ink)
for obj in list(office.collection.objects):
    if obj != hinge:
        obj.parent = hinge
        obj.matrix_parent_inverse = Matrix.Translation(-hinge.location)

group("Local handbills")
for i, band in enumerate(("THE JETS","RUTH RAY","THE FIVE","JIM KING","MIDNITE","THE ACES")):
    x,z = 1.835+i%2*.385, 1.92-(i//2)*.473+rng.uniform(-.039,.039)
    stock = (paper,ochre,red)[i%3]
    box("Flyer",(x,4.44,z),(.33,.004,.427),stock,0)
    title(band,x,4.43,z+.139,.076,ink)
    disc(x,4.43,z,.095,ink)
    disc(x,4.42,z,.034,stock)
    title("FRI   *   8 PM",x,4.43,z-.143,.045,ink)
    box("Printer rule",(x,4.43,z-.18),(.28,.003,.009),ink,0)


def carton(x,y,z,label,opened=False):
    box("Shipping case",(x,y,z+.18),(.45,.42,.36),kraft)
    box("Seal",(x,y,z+.18),(.07,.423,.363),tape,.001)
    box("Consignment",(x,y-.214,z+.16),(.29,.004,.125),paper,.001)
    title(label,x,y-.218,z+.16,.052,ink)
    if opened:
        for j in range(13):
            box("Promo sleeve",(x,y+.15-j*.026,z+.415+rng.uniform(-.02,.02)),
                (.316,.016,.195),rng.choice([red,ink,paper,ochre,olive]),.002)
        disc(x,y-.18,z+.414,.046,ochre)
    else:
        box("Lid",(x,y,z+.332),(.466,.436,.064),kraft)
        box("Hand slot",(x,y-.212,z+.264),(.116,.004,.029),ink,.002)


group("Window stock")
for i,x in enumerate((-2.12,-1.64,-1.16,-.38,.11)):
    carton(x,4.08,0,"SINGLES")
    if i != 2:
        carton(x,4.08,.365,"PROMOS" if i<2 else "45 RPM",True)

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

group("Across the avenue")
road = material("Asphalt","696663")
paving = material("Sidewalk","bdb7a7")
brick = material("Tenement","b48365")
blue = material("Reflected sky","637683")
box("Road",(0,11,-.245),(27,14,.18),road)
for y in (5.94,15):
    box("Pavement",(0,y,-.088),(26,2.64,.17),paving)
    for x in range(-10,11):
        box("Expansion joint",(x,y,-.003),(.012,2.64,.004),road,0)
for i,shop in enumerate(("LUNCHEONETTE","MARTIN  &  SONS","CLEANERS","REXALL","BAKERY")):
    x = (i-2)*5
    box("Brick frontage",(x,17,5),(5,1.6,10),brick if i%2 else wall)
    box("Display",(x,16.15,1.6),(4.68,.14,2.7),ink)
    for dx in (-2,-.85,.85,2):
        box("Window divider",(x+dx,16,1.6),(.08,.2,2.7),cream)
    box("Cornice",(x,16,3.78),(5,.58,.18),paving)
    box("Canvas",(x,15.66,3.19),(4.96,1.12,.07),olive if i%2 else red).rotation_euler.x=.31
    box("Valance",(x,15.14,2.85),(4.96,.06,.41),olive if i%2 else red)
    title(shop,x,15.09,2.85,.345,cream)
    for dx in (-1.48,0,1.48):
        for z in (5.21,8.1):
            box("Sash",(x+dx,16.14,z),(1.08,.16,1.93),cream)
            for dz in (-.441,.441):
                box("Lights",(x+dx,16.045,z+dz),(.92,.04,.815),blue)
            box("Sill",(x+dx,16,z-.98),(1.26,.41,.135),paving)
for x,y,paint in ((-4.7,12.67,cream),(3.91,12.67,olive),(6,8.5,red)):
    box("Sedan",(x,y,.494),(4.78,1.81,.78),paint,.21)
    box("Cabin",(x,y,1.026),(2.62,1.63,.704),blue,.25)
    box("Hardtop",(x,y,1.344),(2.29,1.53,.104),paint,.05)
    box("Pillar",(x,y-.805,1.08),(.086,.048,.48),paint)
    box("Chrome spear",(x,y-.913,.573),(4.51,.038,.039),cream)
    for dx in (-1.52,1.52):
        for r,m,dy in ((.354,black,.93),(.269,cream,.94),(.207,steel,.95),(.144,cream,.96)):
            cyl("Whitewall",(x+dx,y-.74,.201),(x+dx,y-dy,.201),r,m)
for x in (-2.7,1.47):
    cyl("Meter",(x,6.93,0),(x,6.93,1.15),.038,steel)
    disc(x,6.93,1.19,.119,steel)
    disc(x,6.92,1.19,.081,cream)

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
    ("Honey Bakelite rotary telephone", Matrix.Translation((.135,-1.01,-.104))),
    ("Left record sleeves", Matrix.Translation((-.415,-.938,-.101))),
):
    for obj in bpy.data.collections[name].objects:
        obj.matrix_world = transform @ obj.matrix_world
bpy.data.lights["North window"].energy = 260
bpy.data.lights["Ceiling bounce"].energy = 84
bpy.context.view_layer.update()
# Leave room between the paper piles and keep the full handset in frame.
for name, dx in (("Three-ring flip calendar",-.285),("Honey Bakelite rotary telephone",-.285),
                 ("Left record sleeves",.32)):
    for obj in bpy.data.collections[name].objects:
        obj.location.x += dx
for obj in bpy.data.collections["Storefront shell"].objects:
    if obj.type == 'FONT':
        obj.location += turn.to_3x3() @ Vector((.145,0,0))
bpy.context.view_layer.update()
office.export_scene(here, "Tier 1 Storefront.blend", str(here.parents[1]/"UI/Office/storefront.glb"))
