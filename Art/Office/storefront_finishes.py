"""Procedural finishes for the storefront, made once the grey study was settled.

build_storefront calls make() before it imports storefront_models, so the models find
each finish by name. Names the upstairs office already owns are left alone.
"""
import math

import bpy
import numpy as np

import build_office as office
from build_office import TextureField, color, finish, material, palette


def flat(name, tone, roughness=.5, metal=0):
    return material(name, tone, roughness, metal)


def mapped(name, tone, maps, metal=0):
    return material(name, tone, maps=maps, metal=metal)


def printed(name, rgb, roughness):
    """Colour only: these surfaces sit too far off for relief to show, and the model stays small."""
    mat = material(name, "bca481", roughness)
    nodes = mat.node_tree.nodes
    texture = nodes.new("ShaderNodeTexImage")
    texture.image = office.packed_image(f"{name} \u2022 Color", rgb.astype(np.float32))
    mat.node_tree.links.new(texture.outputs["Color"], nodes["Principled BSDF"].inputs["Base Color"])
    return mat


def plaster(name, dark, light, seed):
    f = TextureField(512, 512, seed)
    cloud, mottle, grit = f.noise(5, 5), f.noise(23, 23), f.noise(170, 170)
    tone = .55 + .55*(cloud-.5) + .25*(mottle-.5) + .10*(grit-.5)
    height = .55*grit + .45*f.noise(64, 64)
    return mapped(name, light, finish(name, palette(dark, light, tone), .86 + .10*grit, height, .55))


def kraft(name):
    f = TextureField(512, 512, 811)
    fibre, cloud = f.noise(46, 260), f.noise(6, 8)
    scuffs = f.marks(70, (.006, .045), (.001, .003))
    tone = .47 + .50*(cloud-.5) + .32*(fibre-.5) + .34*scuffs
    # Shoulders darken where cartons have been carried and stacked.
    edge = np.minimum.reduce((f.u, f.v, 1-f.u, 1-f.v))
    tone -= .22*np.exp(-(edge/.035)**2)
    return mapped(name, "a9794e", finish(name, palette("78522f", "c29765", tone), .88 + .06*fibre, .4*fibre, .22))


def brickwork(name, dark, light, joint, seed):
    """One 2.44 m tile of running bond: twelve stretchers by thirty courses."""
    f = TextureField(512, 512, seed)
    courses, stretchers = 30, 12
    row = np.floor(f.v*courses).astype(int)
    along = f.u*stretchers + .5*(row % 2)
    col = np.floor(along).astype(int) % stretchers
    fire = f.random.random((courses, stretchers), dtype=np.float32)[row, col]
    fx, fy = along % 1, (f.v*courses) % 1
    gap = np.maximum(np.clip(1-np.minimum(fx, 1-fx)/.035, 0, 1), np.clip(1-np.minimum(fy, 1-fy)/.085, 0, 1))
    pits = f.noise(230, 230)
    soot = f.noise(5, 4)
    body = palette(dark, light, .10 + .80*fire + .30*(pits-.5))
    rgb = body*(1-gap[..., None]) + np.array(color(joint))*gap[..., None]
    rgb *= (.82 + .34*soot)[..., None]
    height = (1-gap) + .22*pits
    return mapped(name, light, finish(name, rgb.astype(np.float32), .90 - .05*fire, height, 1.6))


def aggregate(name, dark, light, seed, grain=150):
    f = TextureField(256, 256, seed)
    stone, patch = f.noise(grain, grain), f.noise(6, 6)
    stains = f.marks(26, (.02, .11), (.012, .05))
    tone = .52 + .55*(stone-.5) + .40*(patch-.5) - .28*stains
    return mapped(name, light, finish(name, palette(dark, light, tone), .88 + .08*stone, stone, .7))


def glazed(name, deep, sky, seed, streak):
    """Opaque window of a far building: a sky gradient and two slanting reflections."""
    f = TextureField(256, 256, seed)
    slant = f.u + .55*f.v
    bands = np.exp(-((slant-.42)/.10)**2) + .6*np.exp(-((slant-1.02)/.05)**2)
    tone = .10 + .62*f.v**1.4 + streak*bands + .16*(f.noise(7, 9)-.5)
    return printed(name, palette(deep, sky, tone), .12)


# ---- Letterpress show bills ------------------------------------------------

def glyphs(body):
    """Triangles of Blender's built-in face, centred on the origin, for drawing into a texture."""
    data = bpy.data.curves.new("Poster type", 'FONT')
    data.body, data.size, data.offset = body, 1, .022
    data.align_x = data.align_y = 'CENTER'
    obj = bpy.data.objects.new("Poster type", data)
    scene = bpy.context.scene
    scene.collection.objects.link(obj)
    graph = bpy.context.evaluated_depsgraph_get()
    made = bpy.data.meshes.new_from_object(obj.evaluated_get(graph), depsgraph=graph)
    made.calc_loop_triangles()
    points = np.array([v.co[:2] for v in made.vertices], dtype=np.float32)
    tris = points[np.array([t.vertices for t in made.loop_triangles])]
    bpy.data.meshes.remove(made)
    bpy.data.objects.remove(obj)
    bpy.data.curves.remove(data)
    lo, hi = tris.reshape(-1, 2).min(0), tris.reshape(-1, 2).max(0)
    return tris - (lo+hi)/2, hi-lo


def stamp(mask, body, cx, cy, height, width):
    """Set one line in a mask, in fractions of the sheet. Long lines are condensed to fit."""
    rows, cols = mask.shape
    tris, size = glyphs(body)
    sy = height*rows/size[1]
    sx = min(sy*.82, width*cols/size[0])
    tris = tris*np.array([sx, sy]) + np.array([cx*cols, cy*rows])
    for a, b, c in tris:
        x0, y0 = np.maximum(np.floor(np.minimum.reduce((a, b, c))).astype(int), 0)
        x1, y1 = np.minimum(np.ceil(np.maximum.reduce((a, b, c))).astype(int)+1, (cols, rows))
        if x1 <= x0 or y1 <= y0:
            continue
        x, y = np.meshgrid(np.arange(x0, x1)+.5, np.arange(y0, y1)+.5)
        sides = [(q[0]-p[0])*(y-p[1]) - (q[1]-p[1])*(x-p[0]) for p, q in ((a, b), (b, c), (c, a))]
        inside = np.logical_or(np.all([s >= -.01 for s in sides], 0), np.all([s <= .01 for s in sides], 0))
        mask[y0:y1, x0:x1] |= inside


def publicity_photo(f, figures, box):
    """A halftone group shot: heads, shoulders and suits against a studio sweep."""
    x0, y0, x1, y1 = box
    u, v = (f.u-x0)/(x1-x0), (f.v-y0)/(y1-y0)
    inside = (u >= 0) & (u <= 1) & (v >= 0) & (v <= 1)
    shade = .36 + .28*(1-v) - .20*np.exp(-(((u-.5)/.5)**2 + ((v-.7)/.4)**2))
    for i in range(figures):
        cx = (i+.5)/figures + f.random.uniform(-.025, .025)
        r = min(.55/figures, .17)
        top = .68 + f.random.uniform(-.06, .07)
        rx, ry = r*.62, r*.80
        chin = top-ry
        suit = (v < chin-.015) & (np.abs(u-cx) < r*np.clip((chin-.015-v)*9+.45, .45, 1.25))
        shade = np.where(suit, .78 + .14*(i % 2), shade)
        collar = (v < chin-.015) & (v > chin-.20) & (np.abs(u-cx) < (v-chin+.20)*.34)
        shade = np.where(collar, .06, shade)
        tie = (v < chin-.04) & (v > chin-.19) & (np.abs(u-cx) < r*.07)
        shade = np.where(tie, .9, shade)
        neck = (np.abs(u-cx) < rx*.45) & (v >= chin-.03) & (v < top)
        shade = np.where(neck, .34, shade)
        hair = ((u-cx)/(rx*1.16))**2 + ((v-top-ry*.20)/(ry*.98))**2 < 1
        shade = np.where(hair, .93, shade)
        face = (((u-cx)/rx)**2 + ((v-top+ry*.10)/(ry*.90))**2 < 1) & (v < top+ry*.48 + (u-cx)*.20)
        shade = np.where(face, .16 + .26*np.clip((u-cx)/rx, 0, 1), shade)
        for dx in (-.38, .38):
            eye = ((u-cx-dx*rx)/(rx*.17))**2 + ((v-top-ry*.02)/(ry*.09))**2 < 1
            shade = np.where(eye, .92, shade)
        mouth = ((u-cx)/(rx*.36))**2 + ((v-top+ry*.50)/(ry*.07))**2 < 1
        shade = np.where(mouth, .80, shade)
    px, py = f.u*f.width, f.v*f.height
    screen = .5 + .25*(np.cos(math.tau*(px+py)/6) + np.cos(math.tau*(px-py)/6))
    return inside, inside & (shade > screen)


def show_bill(index, stock, ink_tone, act, support, when, figures):
    f = TextureField(384, 568, 4100+index)
    pulp, fold = f.noise(120, 180), f.noise(5, 7)
    paper = np.array(color(stock))*(.90 + .14*fold + .10*(pulp-.5))[..., None]
    type_mask = np.zeros(f.u.shape, dtype=bool)
    stamp(type_mask, support, .5, .910, .050, .84)
    stamp(type_mask, act, .5, .835, .105, .92)
    stamp(type_mask, when, .5, .165, .070, .88)
    stamp(type_mask, "ADMISSION $1.25  *  NATIONAL GUARD ARMORY", .5, .080, .028, .90)
    frame, photo = publicity_photo(f, figures, (.09, .245, .91, .755))
    rules = ((np.abs(f.v-.775) < .006) | (np.abs(f.v-.222) < .004) | (np.abs(f.v-.125) < .002)) & (np.abs(f.u-.5) < .43)
    ink = type_mask | photo | rules
    # Hand-set wood type prints unevenly.
    cover = np.clip(.95 - 1.1*np.maximum(0, .45-f.noise(70, 105)), 0, 1)
    rgb = np.where(ink[..., None], paper*(1-cover[..., None]) + np.array(color(ink_tone))*cover[..., None], paper)
    printed(f"Letterpress {index}", rgb, .84)


def bills():
    for index, args in enumerate((
            ("d9a39a", "1c1a1c", "THE CARAVELLES", "TEEN DANCE PARTY", "SAT. NIGHT  9 P.M.", 4),
            ("e3c35e", "201a16", "RUBY LANE", "ONE NIGHT ONLY", "FRIDAY  MAY 13", 1),
            ("e5dcc4", "7c2418", "THE FIVE CRESTS", "BIG HOLIDAY REVUE", "SUN.  8 P.M.", 5),
            ("dcd8cc", "17202a", "JIMMY VALE", "AND HIS ORCHESTRA", "EVERY THURSDAY", 1),
            ("c9ad7c", "231b14", "THE NIGHT OWLS", "RHYTHM & BLUES", "SAT.  JUNE 4", 3),
            ("9fb4bb", "16212b", "THE DELMARS", "RECORD HOP", "FRI.  7:30", 3)), start=1):
        show_bill(index, *args)


def make():
    plaster("Limestone wash", "bcae8e", "ddd0b2", 301)
    flat("Lime mortar", "c3b9a2", .95)
    flat("Vermilion ink", "a43c25", .55)
    flat("Gold leaf", "e3ac3e", .30, .62)
    flat("Midnight ink", "141b1f", .48)
    kraft("Corrugated card")
    flat("Gummed tape", "8a6440", .34)
    pane = flat("Plate glass", "b8d0d2", .05)
    pane.node_tree.nodes["Principled BSDF"].inputs["Alpha"].default_value = .055
    pane.surface_render_method = 'BLENDED'
    mapped("Satin aluminum", "a9a9a0", office.hardware_finish(
        "Satin extruded aluminium", "86867f", "bdbdb2", .36, 4471, brush=True), metal=.62)
    brickwork("Tenement", "6d3a2a", "a8674a", "b3a894", 1913)
    brickwork("Buff brick", "8d744f", "c3a878", "c9bfa8", 1927)
    aggregate("Asphalt", "35363a", "6b6965", 71)
    aggregate("Sidewalk", "8e897d", "c2bcad", 72, grain=120)
    glazed("Reflected sky", "26343d", "9db3bf", 61, .34)
    glazed("Shop reflection", "151c1f", "66797c", 62, .42)
    flat("Petrol lacquer", "3f6870", .22, .35)
    flat("Porcelain lacquer", "d6d1bd", .22, .25)
    flat("Sage lacquer", "a3ab94", .22, .30)
    flat("Oxblood lacquer", "722c25", .28, .18)
    bills()
    # Passers-by
    for name, tone, rough in (
            ("Charcoal suiting", "3c3d40", .92), ("Brown tweed", "6e5a45", .95), ("Camel coating", "a68358", .93),
            ("Navy serge", "28344a", .90), ("Stone gabardine", "a39a86", .90), ("Rose wool", "94545a", .94),
            ("Shirt cotton", "d9d4c6", .80), ("Shoe leather", "241a14", .40), ("Complexion fair", "c99a7c", .65),
            ("Complexion olive", "a97550", .65), ("Complexion deep", "65432f", .65), ("Hair brown", "3a261a", .55),
            ("Hair black", "17130f", .50), ("Hair auburn", "6b351d", .55)):
        flat(name, tone, rough)
