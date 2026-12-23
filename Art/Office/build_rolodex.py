"""From repo root: blender -b --factory-startup -P Art/Office/build_rolodex.py"""
import math
from pathlib import Path
from random import Random
import sys

import bpy
from mathutils import Vector

here = Path(__file__).resolve().parent
sys.path.insert(0, str(here))
import build_office as office
from build_office import group, material, box, tube, lathe, cyl, lettering, panel

bpy.ops.wm.read_homefile(use_empty=True, use_factory_startup=True)
scene = office.scene = bpy.context.scene
group("Rotary card index")
random = Random(1958)
steel = material("Satin nickel", "b7b2a1", .24, .76)
black = material("Polished phenolic", "211f19", .24)
rubber = material("Rubber shoes", "181714", .73)
paper = [material("Index stock", tint, .82) for tint in ("f1e4c8","e4d1ac","d3c19e","f5e8cc")]
dividers = [material("Pressboard", tint, .55) for tint in ("a44b36","447177","b18a42","6e7951")]
ink = material("Blue black ink", "273338", .82)
rule = material("Printed rules", "8c9994", .91)
h = .139

# A continuous bent tube, with a flat run at the front and rubber sleeves on the feet.
half = [(.085,-.107,.009),(.099,-.103,.009),(.106,-.090,.009),
        (.106,.071,.009),(.106,.081,.013),(.106,.085,.021),(.106,.082,.031),
        (.106,.008,h-.010),(.106,0,h)]
tube("Bent wire cradle", [(-x,y,z) for x,y,z in reversed(half)]+half, .006, steel)
cyl("Spindle",(-.135,0,h),(.135,0,h),.009,steel)
cyl("Carrier",(-.092,0,h),(.092,0,h),.026,black)
for sign in (-1,1):
    for y in (-.066,.058):
        cyl("Sleeve",(.106*sign,y-.017,.009),(.106*sign,y+.017,.009),.009,rubber)
    axis = (sign,0,0)
    lathe("Retaining rail",(.045*sign,0,h),[(.024,-.003),(.039,-.003),(.040,.003),(.024,.003)],steel,48,axis=axis)
    lathe("Bearing",(.098*sign,0,h),[(.001,0),(.018,0),(.018,.014),(.014,.018),(.001,.018)],steel,48,axis=axis)
    lathe("Bakelite thumb wheel",(.113*sign,0,h),
          [(.001,0),(.030,0),(.034,.003),(.034,.023),(.030,.026),(.001,.026)],black,64,axis=axis)
    for i in range(32):
        a = i*math.tau/32
        y,z = .034*math.cos(a),h+.034*math.sin(a)
        tube("Knurl",[(sign*.117,y,z),(sign*.135,y,z)],.0013,black)
    cyl("Cap",(.139*sign,0,h),(.142*sign,0,h),.011,steel)

# A reading gap in the fan exposes the front of one ruled card and the backs of the next stack.
for i in range(120):
    angle = math.radians(-166 + i*2.47 + (42 if i >= 75 else 0) + random.uniform(-.22,.22))
    d = Vector((0,-math.sin(angle),math.cos(angle)))
    n = Vector((0,-math.cos(angle),-math.sin(angle)))
    def point(x,r,offset=0):
        return Vector((x,0,h))+d*r+n*offset
    def sheet(name,left,right,top,bottom,mat,gap=0,depth=.00062):
        panel(name,[point(left,top,gap),point(right,top,gap),point(right,bottom,gap),point(left,bottom,gap)],
              depth,mat)
    top = .104+random.uniform(-.0015,.0015)
    divider = i%5 == 4
    stock = dividers[(i//5)%4] if divider else random.choice(paper)
    sheet("Index card",-.086,.086,top,.026,stock)
    if divider:
        k = i//5
        x = -.062+.041*(k%4)
        sheet("Alphabet tab",x-.018,x+.018,top+.014,top-.001,stock,depth=.0012)
        letter = "ABCDEFGHIJKLMNOPQRSTUVW"[k] if k < 23 else "X–Z"
        lettering("Alphabet",letter,point(x,top+.006,.0004),.013,paper[0],
                  (math.pi/2+angle,0,0))
    if i == 74:
        sheet("Address blank",-.082,.082,top-.003,.034,paper[0],.0005)
        for j in range(5):
            r = top-.020-j*.011
            sheet("Blue rule",-.078,.078,r,r-.0009,rule,.0008)
        for label,x,r in (("NAME",-.061,.094),("TEL.",.046,.094),("ADDRESS",-.058,.076)):
            lettering("Field",label,point(x,r,.0011),.0075,ink,(math.pi/2+angle,0,0))

# Batch by material for the two static office views.
bpy.context.view_layer.update()
bpy.ops.object.select_all(action="DESELECT")
for obj in office.collection.objects:
    obj.select_set(True)
bpy.context.view_layer.objects.active = office.collection.objects[0]
bpy.ops.object.convert(target="MESH")
bpy.ops.object.join()
bpy.context.object.name = "Wire frame and card drum"
bpy.ops.export_scene.gltf(filepath=str(here.parents[1]/"UI/Office/rotary_file.glb"),use_selection=True,export_yup=True)
