"""Build the Tier 1 storefront: the upstairs desk, squared to the shopfront and facing the street door.

Usage, from the repo root: blender -b --factory-startup -P Art/Office/build_storefront.py [-- <output-directory>]
With no output directory it writes Art/Office/Tier 1 Storefront.blend and UI/Office/storefront.glb. It ends by printing
where the calendar, record stack and lamp fall in the menu's 1920 x 1080 frame, for UIManager.OfficeNavigation.cs.
The desk stands where it does upstairs because the game shares the desk drawer, chair and ashtray between the two rooms.
"""
from pathlib import Path
import sys
from math import pi
import bpy
import numpy as np
from mathutils import Matrix, Vector
from random import Random

here = Path(__file__).resolve().parent
sys.path.insert(0, str(here))
import build_office as office
from build_office import group, box, area

bpy.ops.wm.open_mainfile(filepath=str(here / "Label Man Office.blend"))
scene = office.scene = bpy.context.scene
yaw = scene.camera.rotation_euler.z
# Seated square to the desk, looking straight at the shopfront, with the street door a little to the right.
scene.camera.location = (0, -.10, 1.27)
scene.camera.rotation_euler = (pi/2 - .10, 0, 0)
scene.camera.data.clip_end = 60
rng = Random(713)
for name in ("Walnut paneling and door casing", "Office door leaf", "OfficeIntroSet", "Framed trade clipping",
             "Upstairs office sundries", "Contact shadows", "Left record sleeves", "Right record sleeves"):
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
mat = bpy.data.materials
office.glass = mat["Smoked molded glass"]
import storefront_finishes
storefront_finishes.make()
import storefront_models as shop
from storefront_models import wood, wall, olive, steel, carton
import storefront_street as street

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
box("Outside brick", (2.02,4.93,1.4), (.92,.50,2.8), mat["Tenement"] if "Tenement" in mat else wall, grain=(0,2), grain_scale=(2.44,2.44))
box("Poster wall", (2.03,4.55,1.325), (.94,.2,2.65), wall, grain=(0,2), grain_scale=(1.6,1.6))
box("Left reveal", (-2.448,4.681,1.325), (.1,.14,2.65), wall)
shop.refit()
shop.glazing()
shop.lamp()
shop.console()
shop.walls()
for i,x in enumerate((-1.60,-1.10,-.44,.045)):
    group("Window stock" if i==0 else f"Window consignment {i+1}")
    y = 4.10 if i < 3 else 4.05
    carton(x,y,0,(5,None,3,1)[i])
    if i != 1:
        carton(x+(.02,0,-.015,.01)[i],y,.36,(0,0,None,None)[i],True,i==3)
    else:
        carton(x,y-.02,.36,0,True)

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
                carton(x-.49+k*.49,-3.72,z+.02,(2,0,1)[j%3])
box("Dispatch bench",(1.46,-2.02,.865),(1.78,.73,.07),wood,grain=(0,1))
for x in (.66,2.25):
    for y in (-1.75,-2.29):
        box("Leg",(x,y,.415),(.071,.071,.83),steel)
carton(1.93,-2,.90,4,True)

street.avenue()

group("Shop lighting")
area("North window",(0,4.29,2.37),(0,.7,.58),410,(1,.92,.84),3.6)
area("Ceiling bounce",(-1,.5,2.52),(0,3,1),115,(1,.81,.6),2.1)
area("Packing light",(0,-2.6,2.59),(0,-2.6,0),180,(1,.91,.78),2)
area("Afternoon",(-4,8,9),(0,14,0),4700,(1,.91,.76),6)
scene.world.node_tree.nodes["Background"].inputs[1].default_value=1.1
bpy.context.view_layer.update()


def move(names, transform):
    for name in names:
        for obj in bpy.data.collections[name].objects:
            if not obj.parent:
                obj.matrix_world = transform @ obj.matrix_world


def about(x, y, angle, dx=0, dy=0, dz=0):
    return Matrix.Translation((x+dx,y+dy,dz)) @ Matrix.Rotation(angle,4,'Z') @ Matrix.Translation((-x,-y,0))


# The papers were laid out for a camera that looked a little to the left, so each first turns by the angle it gave up.
settle = Matrix.Translation(scene.camera.location) @ Matrix.Rotation(-yaw,4,'Z') @ Matrix.Translation((-.025,.097,-1.27))


def on_desk(u, v):
    """The desk top under a point of the menu's 1920 x 1080 frame."""
    x, y = (u/1920-.5)*office.WIDTH/office.FOCAL, (.5-v/1080)*office.HEIGHT/office.FOCAL
    ray = scene.camera.matrix_world.to_3x3() @ Vector((x,y,-1))
    eye = scene.camera.matrix_world.translation
    return eye + ray*((.82-eye.z)/ray.z)


def lay(names, u, v, size=1, angle=0):
    """Set a prop down with its middle at a point in view."""
    move(names, settle)
    bpy.context.view_layer.update()
    points = [o.matrix_world @ Vector(c) for n in names for o in bpy.data.collections[n].objects for c in o.bound_box]
    middle = Vector([(min(p[k] for p in points)+max(p[k] for p in points))/2 for k in (0,1)]+[.82])
    spot = on_desk(u, v)
    move(names, Matrix.Translation(spot) @ Matrix.Rotation(angle,4,'Z') @ Matrix.Scale(size,4) @ Matrix.Translation(-middle))
    bpy.context.view_layer.update()


def calendar_turn(u, v):
    """How far to turn the calendar so its three cards run nearly level across the view, falling a little to the right."""
    cards = [o for o in bpy.data.collections["Three-ring flip calendar"].objects if o.name.startswith("Calendar index card")]
    ends = [settle @ (sum((o.matrix_world @ v.co for v in o.data.vertices), Vector())/len(o.data.vertices)) for o in (cards[8], cards[26])]
    middle, spot, eye = (ends[0]+ends[1])/2, on_desk(u, v), scene.camera.matrix_world.inverted()
    def slope(angle):
        a, b = (eye @ (Matrix.Rotation(angle,3,'Z') @ (p-middle) + Vector((spot.x,spot.y,middle.z))) for p in ends)
        return -(b.y/-b.z - a.y/-a.z)/(b.x/-b.z - a.x/-a.z)
    return min((k/100 for k in range(-60,61)), key=lambda angle: abs(slope(angle)-.05))


bpy.context.view_layer.update()
lay(("Molded glass ashtray",*(f"OfficeAshtrayWaste{i}" for i in range(1,8))), 1580, 975, .92)
lay(("Trade papers",), 205, 905, .84, .10)
lay(("Ruled A&R desk pad",), 1055, 915, .88)
lay(("Leather checkbook and cheques",), 790, 868, .84, .04)
lay(("Three-ring flip calendar",), 1218, 792, 1, calendar_turn(1218, 792))
phone = settle @ about(.49,2.60,-.10,-.15,-1.01,-.10)
move(("Honey Bakelite rotary telephone","OfficePhoneReceiver"), phone)
move(("Olive fiberglass guest chair",), Matrix.Translation((-.66,2.62,0)) @ Matrix.Rotation(-.06,4,'Z') @ Matrix.Translation((1.338,-1.81,0)))
sideboard = Matrix.Translation((2.065,2.93,0)) @ Matrix.Rotation(-pi/2,4,'Z') @ Matrix.Translation((-.286,-2.418,0))
for obj in bpy.data.collections["Desk and credenza"].objects:
    if obj.name.startswith(("Credenza","Inset cabinet")):
        obj.matrix_world = sideboard @ obj.matrix_world
move(("Olive mechanical typewriter",), sideboard @ about(-.01,2.40,.30,-.42,-.03))
top = shop.pile("Left record sleeves",-.47,1.47,.8206,31,None,.10,.300,.0050)
shop.pile("Right record sleeves",1.98,2.72,.9206,24,6,-.08)
lamp = Matrix.Translation((-.89,1.31,.82)) @ Matrix.Scale(.80,4) @ Matrix.Translation((1.20,-1.89,-.82))
move(("Articulated desk lamp",), lamp)
# The shell gets daylight here instead of standing in the corner of a dark office.
gel = next(n.image for n in mat["Olive fiberglass shell"].node_tree.nodes if n.type == "TEX_IMAGE" and n.image.colorspace_settings.name == "sRGB")
pixels = np.empty(len(gel.pixels), np.float32)
gel.pixels.foreach_get(pixels)
pixels = pixels.reshape(-1,4)
pixels[:,:3] = np.clip(pixels[:,:3]*(1.42,1.36,1.28), 0, 1)
gel.pixels.foreach_set(pixels.ravel())
gel.update()
gel.pack()
bpy.data.lights["North window"].energy = 260
bpy.data.lights["Ceiling bounce"].energy = 84
bpy.context.view_layer.update()
# The top record of the desk stack is bare, for the player's own label.
office.collection = bpy.data.collections["Left record sleeves"]
centre = sum(top, Vector())/4
vinyl, groove = mat["Black shellac"], mat["Shellac groove edge"]
office.cyl("Vinyl disc", centre, centre+Vector((0,0,.0014)), .140, vinyl, sides=72)
for r in (.062,.078,.094,.108,.122,.134):
    office.lathe("Pressed vinyl grooves", centre, [(r,.0015),(r+.0006,.0016)], groove, sides=72)
office.cyl("Paper centre label", centre, centre+Vector((0,0,.0019)), .046, mat["Faded paper record label"], sides=48)
# Placed after the camera settles, so it sits where the player will see it.
shop.notepad(scene, 1868, 930)
bpy.context.view_layer.update()


def registration():
    """Where the props the UI letters fall in its 1920 x 1080 frame. The game stretches a 1656 x 950 view over the whole
    main menu, whose root in MainMenu.tscn runs 7 pixels wider and 2 taller than the frame."""
    from bpy_extras.object_utils import world_to_camera_view
    scene.render.resolution_x, scene.render.resolution_y = office.WIDTH, office.HEIGHT
    def at(p):
        v = world_to_camera_view(scene, scene.camera, Vector(p))
        return round(v.x*1927,1), round((1-v.y)*1082,1)
    print("REGISTER stack", [at(p) for p in top], "disc", at(centre), "label radius", at(centre+Vector((.046,0,0))), at(centre+Vector((0,.046,0))))
    cards = [o for o in bpy.data.collections["Three-ring flip calendar"].objects if o.name.startswith("Calendar index card")]
    for obj in (cards[8], cards[17], cards[26]):
        points = [at(obj.matrix_world @ v.co) for v in obj.data.vertices]
        xs, ys = zip(*points)
        print("REGISTER card", "centre", (sum(xs)/len(xs), sum(ys)/len(ys)), "box", (min(xs), min(ys), max(xs), max(ys)))
    for name in ("Trade papers","Leather checkbook and cheques","Ruled A&R desk pad","Molded glass ashtray","Three-ring flip calendar",
                 "Honey Bakelite rotary telephone","OfficePhoneReceiver","Olive mechanical typewriter","Left record sleeves","Office door leaf","Desk notepad","Articulated desk lamp","Audition cabinet"):
        points = [at(o.matrix_world @ Vector(c)) for o in bpy.data.collections[name].objects if o.type != 'EMPTY' for c in o.bound_box]
        xs, ys = zip(*points)
        print("REGISTER box", name, tuple(map(round, (min(xs), min(ys), max(xs), max(ys)))))
    for name, p, across, up in (("gold label", Vector((2.3885,3.883,1.886)), .091, .091), ("gold plaque", Vector((2.3885,3.883,1.539)), .181, .049)):
        c, r, t = at(p), at(p-Vector((0,across,0))), at(p+Vector((0,0,up)))
        print("REGISTER", name, "centre", c, "right", (round(r[0]-c[0],1), round(r[1]-c[1],1)), "up", (round(t[0]-c[0],1), round(t[1]-c[1],1)))
    light = bpy.data.objects["Lamp light position"].matrix_world.translation
    print("REGISTER lamp light, Godot axes", [round(v,4) for v in (light.x, light.z, -light.y)])


registration()
if "--grey" in sys.argv:
    import storefront_proof
    storefront_proof.render(scene, Matrix.Identity(4), here.parents[1]/"tmp/tier1")
elif "--proof" in sys.argv:
    import storefront_proof
    storefront_proof.colour(scene, here.parents[1]/"tmp/tier1/colour.png")
else:
    chosen = sys.argv[sys.argv.index("--")+1:] if "--" in sys.argv else []
    out = Path(chosen[0]) if chosen else here
    office.export_scene(out, "Tier 1 Storefront.blend",
                        str(out/"storefront.glb" if chosen else here.parents[1]/"UI/Office/storefront.glb"))
