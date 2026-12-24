"""Build the upstairs office in Blender. The camera and prop positions are registered to the original menu painting,
because the UI letters the calendar, records and hotspots in the same frame.

Usage, from the repo root: blender -b --factory-startup -P Art/Office/build_office.py [-- <output-directory>]
With no output directory it writes Art/Office/Label Man Office.blend and UI/Office/office.glb.
The .blend keeps the individually editable props. The .glb batches meshes for Godot. Printed matter comes from make_prints.py.
"""

import math
from pathlib import Path
from random import Random
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Euler, Matrix, Quaternion, Vector


WIDTH, HEIGHT = 1656, 950
DESK = 0.82
CREDENZA = 0.92
WALL = 2.79
FOCAL = 1145
rng = Random(61463)
# New props draw from their own stream so the registered desk props keep their placement.
prop_rng = Random(1960)
detail_rng = Random(1961)
here = Path(__file__).resolve().parent


def linear(c):
    return c / 12.92 if c < 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def color(hex_rgb):
    return tuple(linear(int(hex_rgb[i:i + 2], 16) / 255) for i in (0, 2, 4))


def material(name, hex_rgb, roughness=.45, metal=0, maps=None):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*color(hex_rgb), 1)
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metal
    mat.diffuse_color = (*color(hex_rgb), 1)
    if maps:
        albedo, microsurface, relief = maps
        nodes, links = mat.node_tree.nodes, mat.node_tree.links
        base_texture = nodes.new("ShaderNodeTexImage")
        base_texture.image = albedo
        base_texture.location = (-580, 320)
        links.new(base_texture.outputs["Color"], bsdf.inputs["Base Color"])
        rough_texture = nodes.new("ShaderNodeTexImage")
        rough_texture.image = microsurface
        rough_texture.location = (-580, 30)
        channels = nodes.new("ShaderNodeSeparateColor")
        channels.location = (-280, 20)
        links.new(rough_texture.outputs["Color"], channels.inputs["Color"])
        links.new(channels.outputs["Green"], bsdf.inputs["Roughness"])
        normal_texture = nodes.new("ShaderNodeTexImage")
        normal_texture.image = relief
        normal_texture.location = (-580, -250)
        normal = nodes.new("ShaderNodeNormalMap")
        normal.location = (-280, -250)
        links.new(normal_texture.outputs["Color"], normal.inputs["Color"])
        links.new(normal.outputs["Normal"], bsdf.inputs["Normal"])
    return mat


def packed_image(name, rgb, data=False):
    height, width, _ = rgb.shape
    # Pack an sRGB PNG for Blender and glTF.
    encoded = rgb if data else np.where(rgb <= .0031308, rgb * 12.92, 1.055 * np.maximum(rgb, 0) ** (1 / 2.4) - .055)
    rgba = np.ones((height, width, 4), dtype=np.float32)
    rgba[..., :3] = np.clip(encoded, 0, 1)
    img = bpy.data.images.new(name, width, height, alpha=False)
    if data:
        img.colorspace_settings.name = "Non-Color"
    img.pixels.foreach_set(rgba.ravel())
    img.pack()
    return img


class TextureField:
    """Sample repeatable noise and small marks in the same UV space as the finish."""

    def __init__(self, width, height, seed):
        self.width, self.height = width, height
        self.random = np.random.default_rng(seed)
        self.u, self.v = np.meshgrid(np.arange(width, dtype=np.float32) / width,
                                     np.arange(height, dtype=np.float32) / height)

    def noise(self, nx, ny, u=None, v=None):
        grid = self.random.random((ny, nx), dtype=np.float32)
        u, v = (self.u if u is None else u) * nx, (self.v if v is None else v) * ny
        u, v = np.mod(u, nx), np.mod(v, ny)
        i, j = u.astype(int), v.astype(int)
        s, t = u - i, v - j
        s, t = s * s * (3 - 2 * s), t * t * (3 - 2 * t)
        return ((grid[j, i] * (1 - s) + grid[j, (i + 1) % nx] * s) * (1 - t)
                + (grid[(j + 1) % ny, i] * (1 - s) + grid[(j + 1) % ny, (i + 1) % nx] * s) * t).astype(np.float32)

    def marks(self, count, length, width, direction=None):
        marks = np.zeros_like(self.u)
        for _ in range(count):
            cx, cy = self.random.uniform((0, 0), (self.width, self.height))
            a = self.random.uniform(*length) * self.width
            b = self.random.uniform(*width) * self.height
            angle = self.random.uniform(0, math.tau) if direction is None else self.random.normal(direction, .18)
            dx, dy = math.cos(angle), math.sin(angle)
            reach_x, reach_y = abs(dx)*a + abs(dy)*b, abs(dy)*a + abs(dx)*b
            xs = np.arange(math.floor(cx-reach_x), math.ceil(cx+reach_x)+1)
            ys = np.arange(math.floor(cy-reach_y), math.ceil(cy+reach_y)+1)
            x, y = np.meshgrid(xs-cx, ys-cy)
            r2 = ((dx*x+dy*y)/a)**2 + ((-dy*x+dx*y)/b)**2
            pixels = np.clip(1-r2, 0, 1)**2 * self.random.uniform(.25, 1)
            cells = np.ix_(ys % self.height, xs % self.width)
            marks[cells] = np.maximum(marks[cells], pixels)
        return marks

    def pebble(self, nx, ny):
        x, y = self.u * nx, self.v * ny
        i, j = x.astype(int), y.astype(int)
        offsets = self.random.uniform(.20, .80, (ny, nx, 2)).astype(np.float32)
        nearest = np.full_like(self.u, np.inf)
        second = nearest.copy()
        for dy in (-1, 0, 1):
            for dx in (-1, 0, 1):
                sites = offsets[(j+dy) % ny, (i+dx) % nx]
                d2 = (x - (i+dx+sites[..., 0]))**2 + (y - (j+dy+sites[..., 1]))**2
                second = np.minimum(second, np.maximum(nearest, d2))
                nearest = np.minimum(nearest, d2)
        return np.clip((np.sqrt(second) - np.sqrt(nearest)) * 3.3, 0, 1)


def palette(dark, light, tone):
    return np.array(color(dark)) + np.clip(tone, 0, 1)[..., None] * (np.array(color(light)) - np.array(color(dark)))


def finish(name, rgb, roughness, height, relief_scale):
    # Tangent-space normals from the same recesses, grain and scratches as the color and roughness.
    dx = (np.roll(height, 1, axis=1) - np.roll(height, -1, axis=1)) * relief_scale
    dy = (np.roll(height, 1, axis=0) - np.roll(height, -1, axis=0)) * relief_scale
    length = np.sqrt(1 + dx*dx + dy*dy)
    normal = .5 + .5 * np.stack((dx/length, dy/length, 1/length), axis=-1)
    return (packed_image(f"{name} • Color", rgb),
            packed_image(f"{name} • Roughness", np.repeat(roughness[..., None], 3, axis=2), data=True),
            packed_image(f"{name} • Normal", normal, data=True))


def walnut_finish(name, width, height, seed, dark, light, figured=False):
    field = TextureField(width, height, seed)
    u, v = field.u, field.v
    warp = v + .065*(field.noise(4, 8) - .5) + .016*(field.noise(8, 17) - .5)
    heart = np.zeros_like(v)
    if figured:
        # Growth lines crowd and bend around small knots in the flat-sawn veneer.
        for x, y, sx, sy in ((.35, .39, .17, .059), (.72, .68, .15, .048), (.19, .81, .12, .040)):
            du, dv = (u-x+.5) % 1 - .5, (v-y+.5) % 1 - .5
            falloff = np.exp(-((du/sx)**2+(dv/sy)**2))
            warp += .037*np.tanh(dv/(sy*.38))*falloff
            heart = np.maximum(heart, np.exp(-((du/(sx*.19))**2+(dv/(sy*.20))**2)))
    warm = field.noise(5, 14, v=warp)
    bands = .5 + .5*np.cos(math.tau*(34*warp + .25*field.noise(7, 43)))
    fibers = field.noise(21, 240, v=warp)
    pores = np.clip((.32-field.noise(125, 370, v=warp))*3.4, 0, 1)**2 * (.25+.75*bands)
    scratches = field.marks(150 if figured else 38, (.002, .020), (.0007, .0022), .10)
    rubbed = field.noise(14, 24)
    tone = .21+.41*warm+.19*fibers-.14*bands**8-.24*pores-.39*heart+.22*scratches
    rough = (.45 if figured else .57) + .115*(rubbed-.5)+.14*pores+.20*scratches
    height = .26*fibers-.40*pores-.16*bands**8-.21*scratches-.22*heart
    # Open grain and fine splits in the lacquer should survive the office camera's mip level.
    pores_long = np.maximum(0, .44-field.noise(36, 155, v=warp))**2
    weather = field.noise(9, 38, v=warp) - .5
    tone = .46 + (tone-.46)*1.18 + .16*weather - .52*pores_long
    if figured:
        scuffs = field.marks(90, (.007, .054), (.0006, .0015))
        tone += .22*scuffs
        rough += .24*scuffs
        height -= .33*scuffs
    rough = np.clip(rough+.14*weather+.70*pores_long, .21, .88)
    height -= .95*pores_long
    return finish(name, palette(dark, light, tone), rough, height, .40 if figured else .31)


def leather_finish(name, dark, light, seed, worn=False):
    field = TextureField(1024 if worn else 512, 1024 if worn else 512, seed)
    pebble = field.pebble(112 if worn else 92, 155 if worn else 86)
    wrinkles = field.pebble(27, 41)
    fiber = field.noise(290, 292)
    dye = field.noise(12, 16)
    wear = np.zeros_like(pebble)
    scars = np.zeros_like(pebble)
    fold = np.zeros_like(pebble)
    if worn:
        u, v = field.u, field.v
        edge = np.minimum.reduce((u, v, 1-u, 1-v))
        worn_patches = field.noise(15, 13)
        wear = (.23 + .77*worn_patches)*np.exp(-(edge/.045)**2)
        fold = np.exp(-((u-.89-.015*np.sin(v*math.tau*2))/.014)**2) * (.25+.75*worn_patches)
        scars = field.marks(180, (.0025, .030), (.0008, .003), -.5)
    tone = .27+.28*dye+.14*pebble-.14*(1-wrinkles)**6+.37*wear+.20*scars+.12*fold
    rough = (.68+.065*(dye-.5)+.10*(1-pebble)+.14*scars-.09*wear
             if worn else .43+.14*(dye-.5)+.16*(1-pebble))
    relief = .54*pebble+.12*wrinkles+.10*fiber-.22*scars-.26*fold
    return finish(name, palette(dark, light, tone), rough, relief, .44 if worn else .29)


def hardware_finish(name, dark, light, base_roughness, seed, brush=False, oxidized=False):
    field = TextureField(512, 512, seed)
    cloud = field.noise(10, 12)
    micro = field.noise(13, 278) if brush else field.noise(134, 153)
    scars = field.marks(95, (.006, .065), (.0012, .003), .06 if brush else None)
    pitting = np.clip((.32-field.noise(80, 88))*3.3, 0, 1)**2
    tone = .54+.19*(cloud-.5)+.18*(micro-.5)+.36*scars
    roughness = base_roughness + .12*(cloud-.5)+.12*(micro-.5)+.22*scars
    if oxidized:
        # Patina gathers in soft clouds broken up by finer staining, never in separate spots.
        oxide = .42*field.noise(5, 6) + .31*field.noise(17, 21) + .27*field.noise(58, 53)
        oxide = np.clip((oxide-.40)*2.0, 0, 1)
        tone -= .24*oxide+.10*pitting
        roughness += .16*oxide
    return finish(name, palette(dark, light, tone), roughness, .15*micro-.14*pitting-.22*scars, .37)


def bakelite_finish():
    """One solid moulded colour. Handling shows in the polish, not in the pigment."""
    field = TextureField(512, 512, 296)
    polish = field.noise(7, 9)
    scuffs = field.marks(120, (.003, .030), (.0010, .0026))
    tone = .52 + .10*(field.noise(4, 5)-.5) + .05*(field.noise(180, 180)-.5) + .10*scuffs
    return finish("Molded honey Bakelite", palette("8d7452", "b0946c", tone),
                  .25+.10*(polish-.5)+.20*scuffs, -.10*scuffs, .22)


def enamel_finish(name, dark, light, seed, roughness=.40, crinkle=.5):
    """Baked office-machine enamel: an even colour with a fine crinkle and wear only where hands go."""
    field = TextureField(512, 512, seed)
    grain = field.pebble(120, 120)
    scuffs = field.marks(60, (.004, .022), (.0010, .0022))
    tone = .52 + .14*(field.noise(5, 6)-.5) + .10*(grain-.5) + .22*scuffs
    return finish(name, palette(dark, light, tone), roughness + .08*(1-grain) + .16*scuffs,
                  crinkle*(.30*grain) - .12*scuffs, .40)


def cork_tip_finish():
    """Printed cork tipping paper: a tan ground with small darker flecks."""
    field = TextureField(256, 256, 32)
    flecks = field.marks(420, (.006, .022), (.004, .012))
    tone = .74 - .62*flecks + .10*(field.noise(60, 60)-.5)
    return finish("Flecked cork paper", palette("6d4a28", "b48c5c", tone), .72 + .1*flecks, -.05*flecks, .2)


def paper_finish(name, field, rgb, ruled=False):
    u, v = field.u, field.v
    edge = np.minimum.reduce((u, v, 1-u, 1-v))
    pulp = field.noise(190, 242)
    fibers = field.marks(1050, (.001, .0045), (.0005, .0017))
    foxing = field.marks(380, (.0009, .0045), (.0009, .0042)) * (.3+.7*np.exp(-edge/.08))
    age = .065*np.exp(-edge/.032) + .048*field.noise(12, 16) + .16*foxing
    rgb = rgb * (1 + .05*(pulp-.5) - .12*fibers - age)[..., None]
    if ruled:
        row = np.exp(-((v*27 - np.rint(v*27))/.035)**2) * (v > .025) * (v < .975) * (u > .01) * (u < .99)
        for column in (.775, .865, .920, .963):
            row = np.maximum(row, np.exp(-((u-column)/.0013)**2) * (v > .005) * (v < .976))
        margin = np.maximum.reduce([np.exp(-((u-column)/.0014)**2) for column in (.12, .698, .704)])
        margin *= (v > .005) * (v < .975)
        for ink, mask in (("5e7785", row), ("a05a48", margin)):
            amount = (mask*(.85+.13*pulp))[..., None]
            rgb = rgb*(1-amount) + np.array(color(ink))*amount
        # An old cup impression, dry on one side, with a few drops beyond the rim.
        x, y = (u-.829)*1.5, v-.754
        dist = np.hypot(x, y) + .005*(field.noise(63, 54)-.5)
        tide = np.exp(-((dist-.097)/.004)**2) * (.5+.5*np.sin(37*x+12*y))
        for cx, cy, radius in ((.093,.068,.008), (.117,.041,.004), (-.068,-.087,.005)):
            tide += np.exp(-((x-cx)**2+(y-cy)**2)/radius**2)
        rgb *= 1-(tide*(.27+.44*pulp))[..., None]*np.array([.46,.73,.91])
    return finish(name, rgb, .77+.13*pulp, .22*pulp-.13*fibers, .23)


def cut_paper_finish():
    field = TextureField(512, 256, 472)
    layers = .5+.5*np.cos(math.tau*(31*field.v + .28*field.noise(19, 54)))
    fiber = field.noise(168, 88)
    tone = .54+.16*fiber-.31*layers**4
    return finish("Compressed page edges", palette("73583d", "c3a681", tone),
                  .77+.13*fiber, .16*fiber-.25*layers**4, .35)


def tile_floor_finish():
    """Nine-inch vinyl-asbestos tiles laid in a checker, each with its own marbling direction and wax wear."""
    tiles = 4
    field = TextureField(1024, 1024, 1958)
    u, v = field.u * tiles, field.v * tiles
    i, j = u.astype(int), v.astype(int)
    fu, fv = u - i, v - j
    checker = (i + j) % 2
    per_tile = field.random.random((tiles, tiles)).astype(np.float32)[j % tiles, i % tiles]
    # Alternate tiles turn their marbling a quarter, as tile setters laid them.
    across = np.where(checker == 1, fu, fv)
    along = np.where(checker == 1, fv, fu)
    marble = (.5 + .5*np.sin(math.tau*(5.5*across + 2.6*field.noise(5, 5) + 1.1*field.noise(13, 13) + .5*along + per_tile*3))) ** 12
    chips = np.clip((field.noise(240, 240) - .63) * 4.2, 0, 1)
    edge = np.minimum.reduce((fu, fv, 1-fu, 1-fv))
    seam = np.exp(-(edge/.0075)**2)
    traffic = field.noise(3, 3)
    scuffs = field.marks(260, (.002, .018), (.0006, .0018), .35)
    tone = .42 + .16*(per_tile-.5) + .16*(field.noise(11, 11)-.5) + .26*marble - .18*chips + .10*traffic
    dark = palette("272a22", "4d5043", tone)
    light = palette("4d4334", "86755a", tone)
    rgb = np.where(checker[..., None] == 1, light, dark)
    rgb *= (1 - .55*seam - .22*scuffs)[..., None]
    rough = .30 + .22*(1-traffic) + .10*(field.noise(31, 31)-.5) + .25*scuffs + .35*seam
    return finish("Waxed marbled floor tile", rgb, rough, .06*marble - .55*seam - .14*scuffs, .32)


def rug_finish():
    """A worn wool rug: a madder field with an all-over lattice, a navy and gold border, and a walked-flat path."""
    field = TextureField(768, 1024, 2214)
    u, v = field.u, field.v
    edge = np.minimum.reduce((u*1.33, v, (1-u)*1.33, 1-v))
    pile = field.noise(300, 400)
    lattice = np.abs(np.sin(math.tau*(7*u + 5*v))) * np.abs(np.sin(math.tau*(7*u - 5*v)))
    motif = np.clip(1 - lattice*3.2, 0, 1)
    border = (edge < .085) & (edge > .022)
    guard = np.exp(-((edge-.095)/.006)**2) + np.exp(-((edge-.016)/.004)**2)
    worn = np.exp(-(((u-.5)/.30)**2 + ((v-.45)/.36)**2)) * (.55 + .45*field.noise(9, 12))
    tone = .38 + .30*pile + .14*field.noise(17, 22) - .12*worn
    rgb = palette("3d1511", "8e3626", tone)
    rgb = rgb*(1-.55*motif[..., None]) + palette("6f5a37", "b38e4f", tone)*(.55*motif[..., None])
    rgb = np.where(border[..., None], palette("141a2a", "34415e", tone), rgb)
    border_motif = border & (np.abs(np.sin(math.tau*np.where(u*1.33 < v, u, v)*48)) * np.abs(np.sin(math.tau*edge*28)) > .72)
    rgb = np.where(border_motif[..., None], palette("5a4930", "8f7445", tone), rgb)
    rgb = rgb*(1-.6*np.clip(guard, 0, 1)[..., None]) + palette("6f5a37", "c3a265", tone)*(.6*np.clip(guard, 0, 1)[..., None])
    rgb = rgb*(1 + .30*worn[..., None]) * (1 - .18*worn[..., None]) + .06*worn[..., None]
    return finish("Worn madder wool rug", rgb, .90 + .08*(pile-.5) - .10*worn, .35*pile - .10*worn, .45)


def ceiling_tile_finish():
    """Twelve-inch fissured acoustic tiles, yellowed by years of cigarettes."""
    tiles = 4
    field = TextureField(1024, 1024, 1131)
    u, v = field.u * tiles, field.v * tiles
    fu, fv = u - u.astype(int), v - v.astype(int)
    edge = np.minimum.reduce((fu, fv, 1-fu, 1-fv))
    bevel_edge = np.clip(1 - edge/.025, 0, 1) ** 2
    fissures = field.marks(2600, (.0015, .009), (.0006, .0016))
    pits = np.clip((.30 - field.noise(180, 180)) * 3.5, 0, 1) ** 2
    nicotine = field.noise(4, 4)
    tone = .62 + .10*(field.noise(40, 40)-.5) - .45*fissures - .30*pits - .35*bevel_edge - .16*nicotine
    rgb = palette("6c6150", "e8dfc8", tone)
    return finish("Fissured acoustic ceiling tile", rgb, .93 + 0*tone, -.55*fissures - .30*pits - .45*bevel_edge, .40)


def painted_steel_finish(name, dark, light, seed):
    """Baked enamel over steel: orange peel, handling smudges and edge chips down to grey metal."""
    field = TextureField(512, 512, seed)
    peel = field.noise(150, 150)
    smudge = field.noise(9, 7)
    chips = np.clip((field.marks(70, (.002, .010), (.0015, .006)) - .35) * 2.4, 0, 1)
    tone = .55 + .16*(smudge-.5) + .07*(peel-.5)
    rgb = palette(dark, light, tone)*(1-chips[..., None]) + np.array(color("3d3f3d"))*chips[..., None]
    return finish(name, rgb, .38 + .14*(smudge-.5) + .06*peel + .20*chips, .10*peel - .25*chips, .30)


def fiberglass_finish():
    """Molded fiberglass shell: a glossy olive gel coat with the glass strands showing through."""
    field = TextureField(768, 768, 4044)
    strands = field.marks(2200, (.006, .030), (.0005, .0011))
    cloud = field.noise(8, 8)
    tone = .42 + .22*(cloud-.5) + .30*strands + .06*(field.noise(90, 90)-.5)
    return finish("Olive fiberglass gel coat", palette("2a301d", "667049", tone),
                  .26 + .08*(cloud-.5) + .10*strands, .12*strands, .22)


def artwork(name, file):
    """A printed surface set by make_prints.py. Its pulp also drives the roughness and relief."""
    img = bpy.data.images.load(str(here / "prints" / file), check_existing=True)
    img.name = name
    img.pack()
    field = TextureField(512, 512, sum(map(ord, name)))
    _, rough, normal = paper_finish(name, field, np.array(color("dfc69a")))
    return material(name, "bca481", maps=(img, rough, normal))


def group(name):
    global collection
    collection = bpy.data.collections.new(name)
    scene.collection.children.link(collection)


def link(obj, name, mat=None):
    if collection not in obj.users_collection:
        for old in list(obj.users_collection):
            old.objects.unlink(obj)
        collection.objects.link(obj)
    obj.name = name
    if mat:
        obj.data.materials.append(mat)
    return obj


def mesh(name, vertices, faces, mat, uv=None):
    data = bpy.data.meshes.new(name)
    data.from_pydata(vertices, [], faces)
    data.update()
    obj = bpy.data.objects.new(name, data)
    link(obj, name, mat)
    if uv:
        layer = data.uv_layers.new()
        for loop in data.loops:
            layer.data[loop.index].uv = uv[loop.vertex_index]
    return obj


def primitive(name, mat, create, location=(0, 0, 0)):
    """Add a bmesh primitive without the scene update that every bpy.ops call pays for."""
    data = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bm.loops.layers.uv.new("UVMap")
    create(bm)
    bm.to_mesh(data)
    bm.free()
    obj = link(bpy.data.objects.new(name, data), name, mat)
    obj.location = location
    return obj


def bevel(obj, radius, segments=3):
    if radius:
        modifier = obj.modifiers.new("Soft edges", "BEVEL")
        modifier.width = radius
        modifier.segments = segments
        modifier = obj.modifiers.new("Corner normals", "WEIGHTED_NORMAL")
        modifier.keep_sharp = True
    return obj


def box(name, loc, dimensions, mat, radius=.005, angle=0, grain=None, smooth=False, grain_scale=(1.35, .56)):
    obj = primitive(name, mat, lambda bm: bmesh.ops.create_cube(bm, size=1, calc_uvs=True), loc)
    for vertex in obj.data.vertices:
        for axis in range(3):
            vertex.co[axis] *= dimensions[axis]
    obj.rotation_euler.z = angle
    if smooth:
        for polygon in obj.data.polygons:
            polygon.use_smooth = True
    u_axis, v_axis = grain or (0, 2)
    other_axis = 3-u_axis-v_axis
    for polygon in obj.data.polygons:
        u_face = other_axis if abs(polygon.normal[u_axis]) > .5 else u_axis
        v_face = other_axis if abs(polygon.normal[v_axis]) > .5 else v_axis
        if grain:
            u_scale, v_scale = grain_scale
            u_offset, v_offset = .51 + loc[u_axis]*.68, .51 + loc[v_axis]*.83
        else:
            u_scale, v_scale = dimensions[u_face], dimensions[v_face]
            u_offset = v_offset = .5
        for i in polygon.loop_indices:
            co = obj.data.vertices[obj.data.loops[i].vertex_index].co
            obj.data.uv_layers.active.data[i].uv = (co[u_face]/u_scale+u_offset, co[v_face]/v_scale+v_offset)
    return bevel(obj, radius)


def ellipsoid(name, loc, radii, mat):
    obj = primitive(name, mat, lambda bm: bmesh.ops.create_uvsphere(
        bm, u_segments=24, v_segments=12, radius=1, calc_uvs=True), loc)
    obj.scale = radii
    for poly in obj.data.polygons:
        poly.use_smooth = True
    return obj


def cyl(name, a, b, radius, mat, r2=None, sides=32):
    a, b = Vector(a), Vector(b)
    delta = b - a
    obj = primitive(name, mat, lambda bm: bmesh.ops.create_cone(
        bm, cap_ends=True, segments=sides, radius1=radius, radius2=radius if r2 is None else r2,
        depth=delta.length, calc_uvs=True), (a + b) / 2)
    # to_track_quat snaps to an axis when a vector is very short, which used to tilt every thin disc.
    obj.rotation_euler = delta.normalized().to_track_quat("Z", "Y").to_euler()
    for poly in obj.data.polygons:
        poly.use_smooth = len(poly.vertices) == 4
    return bevel(obj, min(.002, radius * .2), 2)


def tube(name, points, radius, mat):
    curve = bpy.data.curves.new(name, "CURVE")
    curve.dimensions = "3D"
    curve.bevel_depth = radius
    curve.bevel_resolution = 3
    spline = curve.splines.new("POLY")
    spline.points.add(len(points) - 1)
    for point, co in zip(spline.points, points):
        point.co = (*co, 1)
    return link(bpy.data.objects.new(name, curve), name, mat)


def ring_uv(obj, sides, rows, caps=0):
    layer = obj.data.uv_layers.new()
    for poly in obj.data.polygons:
        if poly.index < caps:
            for i in poly.loop_indices:
                angle = math.tau*(obj.data.loops[i].vertex_index % sides)/sides
                layer.data[i].uv = (.5+.48*math.cos(angle), .5+.48*math.sin(angle))
            continue
        row, segment = divmod(poly.index - caps, sides)
        u0, u1 = segment/sides, (segment+1)/sides
        uv = ((u0, rows[row]), (u1, rows[row]), (u1, rows[row+1]), (u0, rows[row+1]))
        for i, coord in zip(poly.loop_indices, uv):
            layer.data[i].uv = coord


def lathe(name, position, profile, mat, sides=96, y_scale=1, axis=(0, 0, 1), notch=0):
    rotation = Vector(axis).to_track_quat("Z", "Y")
    points = []
    for radius, height in profile:
        for i in range(sides):
            a = i * math.tau / sides
            cut = sum(math.exp(-((math.atan2(math.sin(a - key), math.cos(a - key))) / .095) ** 2)
                      for key in (.24, 2.38, 4.65))
            dip = notch * cut * max(0, 1 - abs(height - .059) / .027)
            points.append(Vector(position) + rotation @ Vector((radius * math.cos(a), radius * math.sin(a) * y_scale, height - dip)))
    faces = [(j*sides + i, j*sides + (i+1) % sides, (j+1)*sides + (i+1) % sides, (j+1)*sides + i)
             for j in range(len(profile) - 1) for i in range(sides)]
    obj = mesh(name, points, faces, mat)
    length = np.r_[0, np.cumsum([math.dist(a, b) for a, b in zip(profile, profile[1:])])]
    ring_uv(obj, sides, length/length[-1])
    for poly in obj.data.polygons:
        poly.use_smooth = True
    return obj


def superellipse(a, b, power, count):
    """An outline between an ellipse (2) and a rectangle (large powers), starting at +X."""
    points = []
    for i in range(count):
        t = i*math.tau/count
        c, k = math.cos(t), math.sin(t)
        points.append((a*math.copysign(abs(c)**(2/power), c), b*math.copysign(abs(k)**(2/power), k)))
    return points


def loft(name, rings, mat, uv_scale=.30):
    """Skin a stack of equal-length outlines and close both ends."""
    count = len(rings[0])
    faces = [tuple(reversed(range(count))), tuple(range(len(rings)*count-count, len(rings)*count))]
    faces += [(j*count+i, j*count+(i+1) % count, (j+1)*count+(i+1) % count, (j+1)*count+i)
              for j in range(len(rings)-1) for i in range(count)]
    obj = mesh(name, [v for ring in rings for v in ring], faces, mat)
    for poly in obj.data.polygons:
        poly.use_smooth = True
    return box_uv(obj, uv_scale)


def box_uv(obj, scale):
    layer = obj.data.uv_layers.active or obj.data.uv_layers.new()
    for poly in obj.data.polygons:
        axis = max(range(3), key=lambda k: abs(poly.normal[k]))
        u, v = ((1, 2), (0, 2), (0, 1))[axis]
        for i in poly.loop_indices:
            co = obj.data.vertices[obj.data.loops[i].vertex_index].co
            layer.data[i].uv = (co[u]/scale, co[v]/scale)
    return obj


def smooth_rows(rows, steps):
    """Catmull-Rom through control rows of any width."""
    result = []
    for i in range(len(rows)-1):
        a, b, c, d = (np.array(rows[min(max(k, 0), len(rows)-1)], dtype=float) for k in (i-1, i, i+1, i+2))
        for s in range(steps):
            t = s/steps
            result.append(.5*(2*b + (c-a)*t + (2*a-5*b+4*c-d)*t*t + (3*b-a-3*c+d)*t**3))
    return result + [np.array(rows[-1], dtype=float)]


def smoothstep(low, high, x):
    t = min(1, max(0, (x-low)/(high-low)))
    return t*t*(3-2*t)


def coil(name, a, b, radius, turns, wire, mat, steps=10, ends=0):
    """A spring or a coiled cord between two points."""
    a, b = Vector(a), Vector(b)
    axis = b-a
    turn = axis.to_track_quat("Z", "Y")
    points = []
    for i in range(turns*steps+1):
        t = i/(turns*steps)
        points.append(a + axis*t + turn @ Vector((radius*math.cos(math.tau*turns*t), radius*math.sin(math.tau*turns*t), 0)))
    obj = tube(name, points, wire, mat)
    obj.data.bevel_resolution = 1
    return obj


def ribbed_knob(name, a, b, radius, mat, lobes=26):
    """A moulded platen knob with grip ribs."""
    a, b = Vector(a), Vector(b)
    turn = (b-a).to_track_quat("Z", "Y")
    rings = []
    for t, scale, depth in ((0, .80, 0), (.06, .97, .03), (.16, 1, .055), (.84, 1, .055), (.94, .96, .03), (1, .82, 0), (1.0, .55, 0)):
        ring = []
        for i in range(lobes*4):
            r = radius*scale*(1 - depth*(i % 4 in (0, 1)))
            angle = i*math.tau/(lobes*4)
            ring.append(a + (b-a)*t + turn @ Vector((r*math.cos(angle), r*math.sin(angle), 0)))
        rings.append(ring)
    return loft(name, rings, mat)


def card(name, corners, mat, area=(0, 0, 1, 1), lift=0, cuts=10):
    """A flat print: corners run top-left, top-right, bottom-right, bottom-left; area is its part of the image.

    The grid keeps lettering straight on quads that are not parallelograms."""
    quad = [Vector(v) for v in corners]
    out = (quad[3]-quad[0]).cross(quad[1]-quad[0]).normalized()*lift
    u0, v0, u1, v1 = area
    verts, uv = [], []
    for j in range(cuts+1):
        for i in range(cuts+1):
            u, v = i/cuts, j/cuts
            verts.append(interpolate_quad(quad, u, v) + out)
            uv.append((u0+(u1-u0)*u, 1-(v0+(v1-v0)*v)))
    row = cuts+1
    faces = [(j*row+row+i, j*row+row+i+1, j*row+i+1, j*row+i) for j in range(cuts) for i in range(cuts)]
    return mesh(name, verts, faces, mat, uv)


def ray(u, v):
    return forward + right * ((u - WIDTH / 2) / FOCAL) + up * ((HEIGHT / 2 - v) / FOCAL)


def at_z(u, v, z):
    r = ray(u, v)
    return camera_pos + r * ((z - camera_pos.z) / r.z)


def at_y(u, v, y):
    r = ray(u, v)
    return camera_pos + r * (y / r.y)


def at_plane(u, v, point, normal):
    r = ray(u, v)
    return camera_pos + r * (normal.dot(point - camera_pos) / normal.dot(r))


def projected_quad(corners, z):
    return [at_z(*point, z) for point in corners]


def panel(name, quad, thickness, top, edge=None, radius=0, rounded=0):
    a, b, c, d = map(Vector, quad)
    normal = (d - a).cross(b - a).normalized()
    uv = [(0, 0), (1, 0), (1, 1), (0, 1)]
    if rounded:
        uv = []
        for x, y, start in ((rounded, rounded, 180), (1-rounded, rounded, 270),
                            (1-rounded, 1-rounded, 0), (rounded, 1-rounded, 90)):
            for step in range(6):
                angle = math.radians(start + step*18)
                uv.append((x + rounded*math.cos(angle), y + rounded*math.sin(angle)))
    outline = [interpolate_quad((a, b, c, d), u, v) for u, v in uv]
    count = len(outline)
    verts = outline + [v - normal * thickness for v in outline]
    faces = [tuple(reversed(range(count))), tuple(range(count, 2*count))]
    for i in range(count):
        j = (i+1) % count
        faces.append((i, j, j+count, i+count))
    obj = mesh(name, verts, faces, top, [(u, 1-v) for u, v in uv] * 2)
    if edge:
        obj.data.materials.append(edge)
        obj.data.polygons[1].material_index = 1
        perimeter = 0
        for i, face in enumerate(list(obj.data.polygons)[2:]):
            face.material_index = 1
            next_perimeter = perimeter + (outline[(i+1) % count]-outline[i]).length/.28
            for loop, coord in zip(face.loop_indices, ((perimeter, 1), (next_perimeter, 1),
                                                      (next_perimeter, 0), (perimeter, 0))):
                obj.data.uv_layers.active.data[loop].uv = coord
            perimeter = next_perimeter
    return bevel(obj, radius)


def interpolate_quad(quad, u, v):
    a, b, c, d = quad
    return a.lerp(b, u).lerp(d.lerp(c, u), v)


def area(name, loc, target, power, tint, size):
    data = bpy.data.lights.new(name, "AREA")
    data.energy, data.color, data.shape, data.size = power, tint, "DISK", size
    obj = link(bpy.data.objects.new(name, data), name)
    obj.location = loc
    obj.rotation_euler = (Vector(target) - obj.location).to_track_quat("-Z", "Y").to_euler()


def room():
    door_left = at_y(282, 210, WALL - .035).x
    door_right = at_y(647, 215, WALL - .035).x
    door_width = door_right - door_left
    group("Walnut paneling and door casing")
    for i in range(-16, 7):
        left, right = i * .235 - .116, i * .235 + .116
        inside_left, inside_right = max(left, door_left), min(right, door_right)
        spans = [(left, right, 0, 2.5)]
        if inside_left < inside_right:
            spans = [(left, inside_left, 0, 2.5), (inside_right, right, 0, 2.5),
                     (inside_left, inside_right, 2.2, 2.5)]
        for a, b, bottom, top in spans:
            if b-a > .001:
                box("Walnut wall panel", ((a+b)/2, WALL+.014, (bottom+top)/2-.05 if bottom == 0 else (bottom+top)/2),
                    (b-a, .063, top-bottom), walnuts[i % len(walnuts)], .002, grain=(2, 0))
    # Close the joints between the boards: daylight showed through them.
    for a, b, bottom, top in ((-3.9, door_left, 0, 2.6), (door_right, 1.6, 0, 2.6), (door_left, door_right, 2.21, 2.6)):
        box("Wall backing", ((a+b)/2, WALL+.052, (bottom+top)/2), (b-a, .012, top-bottom), dark_wood, 0)
    for side, x in ((-1, door_left), (1, door_right)):
        box("Door casing", (x + side*.036, WALL - .030, 1.12), (.070, .026, 2.24), frame_wood, .006, grain=(2, 0))
        box("Casing back band", (x + side*.074, WALL - .034, 1.13), (.014, .036, 2.26), frame_wood, .005, grain=(2, 0))
        box("Door stop shadow line", (x + side*.001, WALL - .020, 1.10), (.006, .030, 2.20), dark_wood, 0)
        box("Door jamb", (x, WALL+.013, 1.10), (.026, .15, 2.20), frame_wood, .003, grain=(2, 0))
    box("Head casing", ((door_left+door_right)/2, WALL - .030, 2.266), (door_width+.148, .026, .070), frame_wood, .006, grain=(0, 2))
    box("Door header", ((door_left+door_right)/2, WALL-.045, 2.216), (door_width+.030, .16, .036),
        frame_wood, .004, grain=(0, 2))
    box("Scuffed door threshold", ((door_left+door_right)/2, WALL, .004), (door_width, .15, .012), tarnished_brass, .002)
    switch = at_y(720, 116, WALL - .029)
    box("Light switch faceplate", switch, (.077, .012, .137), tarnished_brass, .005)
    box("Toggle", switch + Vector((0, -.012, -.004)), (.012, .017, .032), ivory, .003).rotation_euler.x = -.30
    for dz in (-.052, .052):
        cyl("Switch faceplate screw", switch + Vector((0, -.005, dz)), switch + Vector((0, -.009, dz)), .005, nickel, sides=12)
    box("Marbled tile floor", (-.5, 1.65, -.035), (6, 5, .06), floor_tile, .002, grain=(0, 1), grain_scale=(.9144, .9144))
    box("Wool rug", (-.45, .80, .004), (3.05, 2.30, .008), rug, .003)

    group("Office door leaf")
    hinge = link(bpy.data.objects.new("OfficeDoorHinge", None), "OfficeDoorHinge")
    hinge.location = (door_left, WALL-.04, 0)
    box("Office door", ((door_left + door_right) / 2, WALL - .04, 1.1),
        (door_width, .055, 2.2), walnuts[1], .004, grain=(2, 0))
    knob = at_y(607, 251, WALL - .115)
    # Lock furniture and raised stiles travel with the door on the opening shot.
    face = WALL-.068
    # Two raised panels between flat stiles, with a mitred moulding stuck round each.
    for bottom, top in ((.24, .83), (1.05, 2.06)):
        left, right = door_left+.125, door_right-.125
        middle, tall, wide = (bottom+top)/2, top-bottom, right-left
        box("Panel recess", ((left+right)/2, face+.0085, middle), (wide, .006, tall), dark_wood, 0)
        box("Raised door panel", ((left+right)/2, face+.002, middle), (wide-.055, .016, tall-.055), walnuts[1], .0075, grain=(2, 0))
        for x in (left, right):
            box("Panel moulding", (x, face+.001, middle), (.020, .016, tall+.020), frame_wood, .0065, grain=(2, 0))
        for z in (bottom, top):
            box("Panel moulding", ((left+right)/2, face+.001, z), (wide-.020, .016, .020), frame_wood, .0065, grain=(0, 2))
    box("Mortise lock plate", (knob.x, face-.008, knob.z-.039), (.095,.012,.21), tarnished_brass,.005)
    for dz in (.046,-.125):
        cyl("Lock screw", (knob.x,face-.014,knob.z+dz), (knob.x,face-.018,knob.z+dz), .005, nickel)
    cyl("Keyhole", (knob.x,face-.014,knob.z-.081), (knob.x,face-.018,knob.z-.081), .009, rubber)
    box("Key slot", (knob.x,face-.016,knob.z-.094), (.008,.004,.023), rubber,.001)
    cyl("Knob escutcheon", knob + Vector((0, .047, 0)), knob, .043, nickel)
    cyl("Knob stem", knob, knob + Vector((0, -.027, 0)), .019, brass)
    ellipsoid("Round door knob", knob + Vector((0, -.043, 0)), (.035, .023, .035), nickel)
    cyl("Hall knob escutcheon", (knob.x, WALL-.012, knob.z), (knob.x, WALL+.002, knob.z), .043, nickel)
    cyl("Hall knob stem", (knob.x, WALL+.002, knob.z), (knob.x, WALL+.041, knob.z), .017, brass)
    ellipsoid("Hall knob", (knob.x, WALL+.053, knob.z), (.035, .026, .035), nickel)
    for z in (.30, 1.12, 1.88):
        cyl("Door hinge pin", (door_left+.01, WALL-.076, z-.032), (door_left+.01, WALL-.076, z+.032), .009, tarnished_brass)
    for obj in list(collection.objects):
        if obj != hinge:
            obj.parent = hinge
            obj.matrix_parent_inverse = Matrix.Translation(-hinge.location)

    intro_set(door_left, door_right)

    group("Desk and credenza")
    desk_back = at_z(828, 484, DESK).y
    box("Polished walnut desk top", (-.5, (desk_back + .24) / 2, DESK - .037),
        (3.35, desk_back - .24, .074), desk_wood, .012, grain=(0, 1), grain_scale=(3.35, 1.54))
    box("Desk apron", (-.5, (desk_back + .28) / 2, DESK - .145),
        (3.25, desk_back - .28, .16), walnuts[2], .012, grain=(0, 2))
    # Two drawer pedestals on recessed plinths. The visitor's side stays open: the guest chair tucks in between.
    pedestal_width, front = .44, .29
    depth = desk_back - .025 - front
    height = DESK - .074 - .045
    for left_edge in (-2.10, 1.10 - pedestal_width):
        cx = left_edge + pedestal_width/2
        box("Pedestal plinth", (cx, front + depth/2 + .02, .0225), (pedestal_width-.05, depth-.05, .045), dark_wood, .004)
        box("Desk pedestal", (cx, front + depth/2, .045 + height/2), (pedestal_width, depth, height), walnuts[2], .008,
            grain=(2, 0))
        top = .045 + height - .012
        for drawer_height in (.165, .190, height - .405):
            z = top - drawer_height/2
            box("Drawer front", (cx, front - .010, z), (pedestal_width - .036, .022, drawer_height - .014),
                walnuts[(int(z*100)) % 3], .006, grain=(0, 2))
            pull_z = z + (drawer_height/2 - .045 if drawer_height > .3 else 0)
            for dx in (-.055, .055):
                cyl("Pull post", (cx+dx, front-.021, pull_z), (cx+dx, front-.044, pull_z), .0055, brass, sides=12)
            cyl("Brass drawer pull", (cx-.075, front-.046, pull_z), (cx+.075, front-.046, pull_z), .0075, brass, sides=16)
            if drawer_height > .3:
                box("Card holder", (cx, front-.023, z+drawer_height/2-.085), (.090, .004, .040), tarnished_brass, .002)
                box("Index card", (cx, front-.0255, z+drawer_height/2-.085), (.074, .002, .027), paper, .0005)
            top -= drawer_height
    front = at_z(990, 406, CREDENZA).y
    left = at_y(663, 375, front).x
    w = 2.30
    box("Credenza top", (left + w / 2, (front + WALL) / 2, CREDENZA - .022),
        (w, WALL - front, .044), desk_wood, .008, grain=(0, 1))
    box("Credenza case", (left + w / 2, (front + WALL) / 2 + .025, .434),
        (w - .045, WALL - front - .075, .88), walnuts[2], .007, grain=(0, 2))
    for i in range(4):
        center = left + .290 + i * .57
        box("Inset cabinet door", (center, front + .031, .48), (.540, .023, .78), walnuts[i % 3], .005, grain=(2, 0))
        cyl("Credenza pull", (center - .23, front + .008, .62), (center - .23, front + .008, .78), .008, tarnished_brass)

    group("Olive fiberglass guest chair")
    # The painting's shell chair, seen from behind across the desk: one molded seat and back on a steel rod base.
    shell_chair(at_z(423, 457, .80).x - .037, 1.80, -.075)

    group("Desk swivel chair")
    # A 1960 executive tilt-swivel: channel-tufted leather back, chrome arms, five-star base on casters.
    x, y, _ = camera_pos
    cy = y - .03

    def plump(obj, level=1):
        obj.modifiers.new("Plump", "SUBSURF").levels = level
        return obj

    plump(box("Leather seat cushion", (x, cy, .49), (.54, .50, .11), leather, .045, smooth=True))
    tilt = Euler((-.15, 0, 0)).to_matrix()
    back_center = Vector((x, cy-.255, .875))
    back = plump(box("Channel-tufted leather back", back_center, (.50, .085, .52), leather, .040, smooth=True))
    back.rotation_euler.x = -.15
    for dx in (-.125, 0, .125):
        tube("Tufting channel", [back_center + tilt @ Vector((dx, .044, dz)) for dz in (-.21, 0, .21)], .0045, edge_leather)
    tube("Back crown roll", [back_center + tilt @ Vector((dx, .030, .255)) for dx in (-.22, 0, .22)], .020, leather)
    for side in (-1, 1):
        ax = x + side*.300
        tube("Chrome arm", [(ax, cy+.17, .45), (ax, cy+.20, .58), (ax, cy+.13, .655), (ax, cy-.16, .655),
             (ax, cy-.21, .60), (x+side*.24, cy-.23, .52)], .0105, nickel)
        plump(box("Leather arm pad", (ax, cy-.015, .675), (.065, .31, .035), leather, .014, smooth=True))
    cyl("Tilt spring housing", (x, cy, .36), (x, cy, .43), .070, gunmetal)
    cyl("Back support bar", (x, cy-.06, .40), (x, cy-.25, .66), .020, gunmetal)
    cyl("Swivel column", (x, cy, .12), (x, cy, .37), .030, nickel)
    for i in range(5):
        a = i * math.tau/5 + math.pi/2
        foot = Vector((x + .30*math.cos(a), cy + .30*math.sin(a), .075))
        cyl("Base spoke", (x, cy, .13), foot, .022, gunmetal, r2=.015)
        cyl("Caster fork", foot, foot - Vector((0, 0, .03)), .010, nickel, sides=12)
        cyl("Caster wheel", foot + Vector((-.018, 0, -.045)), foot + Vector((.018, 0, -.045)), .027, rubber, sides=20)
    eye = link(bpy.data.objects.new("OfficeSeatEye", None), "OfficeSeatEye")
    eye.location = camera_pos


def shell_chair(x, y, angle):
    # Side profile: depth from the seat front toward the back, height, and half width.
    profile = [(-.212, .440, .170), (-.208, .458, .208), (-.180, .468, .228), (-.110, .462, .238),
               (-.020, .452, .240), (.070, .455, .236), (.135, .470, .224), (.172, .505, .207),
               (.193, .565, .199), (.207, .640, .207), (.219, .725, .222), (.231, .815, .234),
               (.242, .900, .238), (.251, .965, .232), (.257, 1.010, .214), (.260, 1.038, .180),
               (.261, 1.050, .120)]
    columns = 19
    rotation = Matrix.Rotation(angle, 3, "Z")
    verts, uv = [], []
    for row, (depth, height, half) in enumerate(profile):
        back = min(1, max(0, (height - .47) / .12))
        for col in range(columns):
            s = col/(columns-1)*2 - 1
            dish = s*s
            # The painting shows a broad shell; scale the classic proportions up to it.
            local = Vector((s*half*1.26, depth*1.08 - .060*back*dish, .44 + (height-.44)*1.04 + .040*(1-back)*dish))
            verts.append(Vector((x, y, 0)) + rotation @ local)
            uv.append((col/(columns-1), row/(len(profile)-1)))
    faces = [(r*columns + c, r*columns + c + 1, (r+1)*columns + c + 1, (r+1)*columns + c)
             for r in range(len(profile)-1) for c in range(columns-1)]
    shell = mesh("Molded fiberglass shell", verts, faces, fiberglass, uv)
    for poly in shell.data.polygons:
        poly.use_smooth = True
    solid = shell.modifiers.new("Shell thickness", "SOLIDIFY")
    solid.thickness, solid.offset = .0085, 0
    smooth = shell.modifiers.new("Molded curves", "SUBSURF")
    smooth.levels = smooth.render_levels = 1

    def p(dx, dy, z):
        return Vector((x, y, 0)) + rotation @ Vector((dx, dy, z))

    for side in (-1, 1):
        cyl("Shock mount", p(side*.13, -.09, .438), p(side*.13, -.09, .418), .022, rubber, sides=16)
        cyl("Shock mount", p(side*.13, .11, .446), p(side*.13, .11, .426), .022, rubber, sides=16)
        for dy, foot in ((-.09, -.25), (.11, .27)):
            tube("Steel rod leg", [p(side*.13, dy, .420), p(side*.17, (dy+foot)/2, .22), p(side*.215, foot, .025)], .0068, nickel)
            ellipsoid("Nylon glide", p(side*.215, foot, .012), (.014, .014, .010), rubber)
        tube("Side stretcher", [p(side*.165, -.165, .16), p(side*.165, .185, .16)], .0055, nickel)
    tube("Cross stretcher", [p(-.165, .01, .16), p(.165, .01, .16)], .0055, nickel)


def bookcase(x_wall, y0, y1):
    """A low walnut bookcase on the side wall: LPs filed upright, binders, and the week's trades."""
    depth, top = .34, .98
    cx = x_wall + depth/2
    box("Bookcase top", (cx, (y0+y1)/2, top-.012), (depth+.012, y1-y0+.012, .024), desk_wood, .004, grain=(1, 0))
    box("Bookcase back", (x_wall+.006, (y0+y1)/2, top/2), (.012, y1-y0, top), dark_wood, .002)
    for y in (y0+.011, (y0+y1)/2, y1-.011):
        box("Bookcase side", (cx, y, top/2), (depth, .022, top), walnuts[2], .004, grain=(2, 0))
    for z in (.035, .50):
        box("Bookcase shelf", (cx, (y0+y1)/2, z), (depth-.01, y1-y0-.02, .022), walnuts[0], .003, grain=(1, 0))
    box("Bookcase kick", (cx+depth/2-.03, (y0+y1)/2, .03), (.02, y1-y0, .06), dark_wood, .003)
    binder_colors = [material(f"Cloth binder {i + 1}", c, .74) for i, c in enumerate(("2e3a4f", "5a2a22", "3e4a33", "6a5634"))]
    for bay, (start, end) in enumerate(((y0+.022, (y0+y1)/2-.011), ((y0+y1)/2+.011, y1-.022))):
        for shelf_z in (.046, .511):
            y = start + .006
            while y < end - .03:
                if (bay + (shelf_z > .3)) % 2 == 0:
                    thick = prop_rng.uniform(.0035, .0075)
                    box("Filed LP", (cx+.01, y+thick/2, shelf_z+.157), (.315, thick, .314), prop_rng.choice(sleeve_stock), 0)
                    y += thick + .0006
                else:
                    thick = prop_rng.uniform(.045, .075)
                    binder = box("Ring binder", (cx+.025, y+thick/2, shelf_z+.152), (.285, thick, .304),
                                 prop_rng.choice(binder_colors), .004)
                    box("Binder label", (cx+.025+.143, y+thick/2, shelf_z+.19), (.003, thick*.55, .075), paper, 0)
                    y += thick + .004
    for i in range(9):
        box("Trade weekly", (cx+.01+prop_rng.uniform(-.01, .01), y1-.30+prop_rng.uniform(-.01, .01), top+.003+i*.004),
            (.30, .40, .0035), prop_rng.choice(paper_stock), 0, angle=prop_rng.uniform(-.05, .05))


def cork_finish():
    field = TextureField(768, 512, 1907)
    granules = field.pebble(150, 100)
    flecks = field.noise(220, 150)
    tone = .30 + .32*granules + .18*(flecks-.5) + .12*(field.noise(6, 4)-.5)
    return finish("Pressed cork", palette("4e3320", "a8774a", tone), .88 + .06*(flecks-.5), .30*granules, .55)


def cork_board(center):
    """A new label's cork board: who to call, where the jukeboxes are, and a band's handbill."""
    out = Vector((1, 0, 0))
    w, h = .90, .60
    box("Cork board frame", center, (.030, w+.05, h+.05), frame_wood, .004, grain=(1, 2))
    box("Cork face", center + out*.016, (.004, w, h), cork, .001)
    prints = artwork("Cork board papers", "wall_pieces.png")
    bill = (6/1024, 7/704, 506/1024, 697/704)
    slips = [((514+(i % 2)*254)/1024, (7+(i//2)*350)/704, (762+(i % 2)*254)/1024, (347+(i//2)*350)/704) for i in range(4)]
    for (dy, dz), (nw, nh), area in (((.06, .055), (.255, .352), bill), ((-.30, .13), (.128, .176), slips[0]), ((-.13, .17), (.120, .165), slips[1]),
                                     ((.31, .16), (.124, .170), slips[2]), ((-.27, -.13), (.128, .176), slips[3]),
                                     ((.31, -.11), (.118, .162), slips[1]), ((-.10, -.09), (.116, .158), slips[0])):
        tilt = prop_rng.uniform(-.07, .07)
        across, tall = Vector((0, math.cos(tilt), math.sin(tilt))), Vector((0, -math.sin(tilt), math.cos(tilt)))
        spot = center + out*prop_rng.uniform(.0185, .0200) + Vector((0, dy, dz))
        # The free corners lift off the board.
        curl = [out*prop_rng.uniform(.004, .014) for _ in range(2)]
        corners = [spot - across*nw/2 + tall*nh/2, spot + across*nw/2 + tall*nh/2,
                   spot + across*nw/2 - tall*nh/2 + curl[0], spot - across*nw/2 - tall*nh/2 + curl[1]]
        card("Pinned paper", corners, prints, area)
        pin = spot + tall*nh*.43
        cyl("Map pin shank", pin, pin+out*.008, .0011, nickel, sides=8)
        ellipsoid("Map pin", pin+out*.010, (.0062, .0062, .0062), prop_rng.choice(pin_colors))


def wall_clock(center):
    out = Vector((1, 0, 0))
    lathe("Chrome clock case", center, [(.0001, 0), (.150, 0), (.160, .012), (.158, .040), (.146, .046), (.140, .024),
          (.0001, .024)], nickel, sides=64, axis=(1, 0, 0))
    dial = lathe("Clock dial", center, [(.139, .026), (.001, .026)], artwork("Clock dial", "clock_dial.png"), sides=64, axis=(1, 0, 0))
    layer = dial.data.uv_layers.active
    for loop in dial.data.loops:
        co = dial.data.vertices[loop.vertex_index].co - center
        layer.data[loop.index].uv = (.5 + co.y/.288, .5 + co.z/.288)
    for length, width, a, name in ((.072, .008, math.radians(-62), "Hour hand"), (.108, .005, math.radians(118), "Minute hand")):
        hand = box(name, center + out*.031 + Vector((0, length/2*math.sin(a), length/2*math.cos(a))),
                   (.002, width, length), enamel, 0)
        hand.rotation_euler.x = -a
    cyl("Clock arbor", center + out*.029, center + out*.034, .007, brass, sides=16)


def filing_cabinet(cx, y_wall):
    """A four-drawer steel file in the corner behind the desk."""
    w, d, h = .38, .66, 1.33
    cy = y_wall + d/2
    box("File cabinet case", (cx, cy, h/2+.01), (w, d, h), file_steel, .010)
    for i in range(4):
        z = .045 + (i+.5)*(h-.07)/4
        front = cy + d/2 + .009
        box("File drawer front", (cx, front, z), (w-.025, .018, (h-.07)/4-.016), file_steel, .007)
        box("Label holder", (cx, front+.011, z+.085), (.085, .004, .038), nickel, .002)
        box("File label", (cx, front+.0125, z+.085), (.070, .002, .026), paper, 0)
        cyl("Thumb latch handle", (cx-.06, front+.024, z+.035), (cx+.06, front+.024, z+.035), .009, nickel, sides=16)
        for dx in (-.06, .06):
            cyl("Handle boss", (cx+dx, front+.009, z+.035), (cx+dx, front+.026, z+.035), .007, nickel, sides=12)
    for i in range(6):
        box("Manila folder", (cx+prop_rng.uniform(-.01, .01), cy+prop_rng.uniform(-.02, .02), h+.016+i*.005),
            (.24, .31, .004), manila, 0, angle=prop_rng.uniform(-.08, .08))


def coat_tree(base):
    """A bentwood coat tree by the door, the founder's hat on a hook."""
    x, y = base
    lathe("Turned coat tree pole", (x, y, 0), [(.0001, .02), (.020, .02), (.018, .30), (.016, 1.20), (.019, 1.66),
          (.026, 1.70), (.018, 1.76), (.0001, 1.79)], dark_wood, sides=24)
    for i in range(4):
        a = i * math.tau/4 + .4
        tube("Bentwood foot", [(x+.02*math.cos(a), y+.02*math.sin(a), .40), (x+.14*math.cos(a), y+.14*math.sin(a), .16),
             (x+.27*math.cos(a), y+.27*math.sin(a), .025)], .013, dark_wood)
    for i in range(6):
        a = i * math.tau/6
        z = 1.58 if i % 2 else 1.50
        tube("Bentwood hook", [(x+.015*math.cos(a), y+.015*math.sin(a), z), (x+.12*math.cos(a), y+.12*math.sin(a), z+.05),
             (x+.16*math.cos(a), y+.16*math.sin(a), z+.12)], .0085, dark_wood)
    hat = Vector((x+.15*math.cos(math.tau/6), y+.15*math.sin(math.tau/6), 1.66))
    axis = Vector((.35, .1, 1)).normalized()
    lathe("Felt fedora brim", hat, [(.075, -.002), (.150, .006), (.170, .018), (.168, .024), (.148, .014), (.075, .008)],
          felt, sides=40, axis=axis)
    lathe("Felt fedora crown", hat, [(.090, .005), (.094, .060), (.086, .110), (.060, .128), (.0001, .118)],
          felt, sides=40, axis=axis)
    lathe("Grosgrain hat band", hat, [(.0935, .010), (.0950, .012), (.0950, .043), (.0935, .045)], hat_band, sides=40, axis=axis)


def radiator(cx, y_wall):
    """A cast-iron column radiator under the window, painted with aluminium bronze."""
    sections = 14
    for i in range(sections):
        x = cx + (i - (sections-1)/2) * .062
        for dy in (.045, .105):
            box("Radiator column", (x, y_wall+dy, .40), (.040, .042, .56), radiator_paint, .016)
    for z in (.135, .665):
        cyl("Radiator header", (cx-.47, y_wall+.075, z), (cx+.47, y_wall+.075, z), .026, radiator_paint)
    cyl("Radiator valve", (cx+.49, y_wall+.075, .18), (cx+.56, y_wall+.075, .18), .022, brass)
    for foot in (-.40, .40):
        box("Radiator foot", (cx+foot, y_wall+.075, .07), (.05, .12, .14), radiator_paint, .01)


def intro_set(door_left, door_right):
    group("OfficeIntroSet")
    plaster = material("Tobacco-stained ceiling plaster", "635647", .89)
    hallway = material("Dim hallway paint", "393a34", .89)
    far_wall = -.77
    for x in (-3.54, 1.38):
        for i in range(15):
            y = far_wall + (i+.5)*.24
            box("Side-wall veneer", (x, y, 1.30), (.064, .237, 2.60), walnuts[i % len(walnuts)], .002, grain=(2, 1))
        box("Side-wall backing", (x+math.copysign(.045, x), 1.02, 1.30), (.012, 3.75, 2.60), dark_wood, 0)
        box("Side-wall baseboard", (x, 1.02, .053), (.086, 3.55, .105), dark_wood, .009)
    for i in range(21):
        x = -3.53 + (i+.5)*.235
        box("Opposite wall veneer", (x, far_wall, 1.30), (.232, .068, 2.60),
            walnuts[i % len(walnuts)], .002, grain=(2, 0))
    box("Opposite wall baseboard", (-1.06, far_wall+.033, .053), (4.93, .032, .105), dark_wood, .006)
    box("Acoustic tile ceiling", (-1.06, 1.02, 2.61), (5, 3.65, .07), ceiling_tile, .006, grain=(0, 1),
        grain_scale=(1.2192, 1.2192))
    for y in (far_wall+.045, 2.79-.045):
        box("Ceiling molding", (-1.06, y, 2.555), (4.93, .04, .05), dark_wood, .008)

    # A school-house globe on a brass fitter, lit for the walk in.
    fitter = Vector((-1.06, 1.02, 2.575))
    lathe("Brass ceiling fitter", fitter, [(.0001, 0), (.075, 0), (.078, -.010), (.060, -.040), (.052, -.046),
          (.0001, -.046)], brass, sides=48)
    lathe("Milk glass globe", fitter, [(.050, -.044), (.078, -.075), (.105, -.140), (.110, -.190), (.095, -.240),
          (.050, -.272), (.0001, -.278)], milk_glass, sides=64)

    # The window: glass full of daylight behind half-open aluminium blinds.
    window_x = -1.17
    box("Window casing", (window_x, far_wall+.049, 1.79), (1.24, .045, .80), frame_wood, .022, grain=(0, 2))
    box("Daylit window glass", (window_x, far_wall+.073, 1.79), (1.12, .004, .68), daylight_glass, .001)
    for dz in (-.002,):
        box("Meeting rail", (window_x, far_wall+.080, 1.79+dz), (1.12, .012, .035), frame_wood, .003)
    for dx in (-.56, .56):
        box("Window stop", (window_x+dx, far_wall+.088, 1.79), (.030, .022, .68), frame_wood, .003, grain=(2, 0))
    box("Blind head rail", (window_x, far_wall+.108, 2.140), (1.10, .040, .038), blind_paint, .006)
    for i in range(27):
        slat = box("Aluminium blind slat", (window_x, far_wall+.108, 1.475+i*.0245), (1.08, .026, .0022), blind_paint, 0)
        slat.rotation_euler.x = -.62
    box("Blind bottom rail", (window_x, far_wall+.108, 1.452), (1.08, .030, .014), blind_paint, .004)
    for dx in (-.38, .38):
        for dy in (-.014, .014):
            tube("Ladder tape", [(window_x+dx, far_wall+.108+dy, 2.125), (window_x+dx, far_wall+.108+dy, 1.452)], .0012, blind_tape)
    tube("Lift cord", [(window_x+.50, far_wall+.122, 2.125), (window_x+.50, far_wall+.122, 1.20)], .0013, blind_tape)
    ellipsoid("Cord tassel", (window_x+.50, far_wall+.122, 1.185), (.009, .009, .022), ivory)
    box("Window sill", (window_x, far_wall+.092, 1.40), (1.29, .19, .056), frame_wood, .009, grain=(0, 1))
    radiator(window_x, far_wall+.034)

    # The walk in passes the side wall and the corner behind the desk; furnish them.
    side = -3.54 + .032
    bookcase(side, .45, 2.05)
    cork_board(Vector((side+.015, 1.05, 1.50)))
    wall_clock(Vector((side, 1.78, 1.70)))
    filing_cabinet(-3.25, far_wall+.034)
    coat_tree((-3.12, 2.47))
    lathe("Steel waste basket", (-1.98, .02, 0), [(.0001, .004), (.115, .004), (.140, .33), (.146, .335), (.142, .34),
          (.134, .012), (.0001, .012)], file_steel, sides=48)
    for i in range(5):
        a = prop_rng.uniform(0, math.tau)
        ball = primitive("Crumpled demo sheet", prop_rng.choice(paper_stock), lambda bm: bmesh.ops.create_icosphere(
            bm, subdivisions=1, radius=.045, calc_uvs=True), (-1.98+.06*math.cos(a), .02+.06*math.sin(a), .28+i*.025))
        for vertex in ball.data.vertices:
            vertex.co *= prop_rng.uniform(.72, 1.18)

    hall_x = (door_left+door_right)/2
    width = door_right-door_left+.40
    for x in (hall_x-width/2, hall_x+width/2):
        box("Hallway wall", (x, 3.62, 1.23), (.075, 1.68, 2.46), hallway, .003)
        box("Hallway baseboard", (x, 3.61, .058), (.093, 1.64, .12), dark_wood, .006)
    box("Hallway end wall", (hall_x, 4.45, 1.22), (width, .08, 2.44), hallway, .003)
    box("Hallway floor", (hall_x, 3.70, -.068), (width, 1.58, .10), dark_wood, .003)
    box("Hallway ceiling", (hall_x, 3.60, 2.44), (width, 1.66, .065), plaster, .003)


def desk_lamp():
    group("Articulated desk lamp")
    # A counterpoised task lamp after the 1930s spring-arm originals: stepped iron base, twin-bar lower arm with
    # its springs in tension at the foot, single upper arm. The arm climbs behind the shade, clear of the rim.
    base = at_z(122, 470, DESK)
    shade = at_y(241, 49, 1.59)
    axis = Vector((-.045, .055, 1)).normalized()
    lathe("Stepped iron base", base, [(.0001, 0), (.132, 0), (.138, .004), (.138, .017), (.134, .021), (.105, .023),
          (.101, .027), (.101, .037), (.096, .041), (.040, .044), (.034, .050), (.034, .060), (.0001, .060)], enamel)
    lathe("Felt foot", base, [(.0001, -.001), (.131, -.001), (.131, .002)], rubber)
    foot = base + Vector((0, 0, .088))
    elbow = Vector((-1.80, 1.985, 1.665))
    neck = shade + axis*.285
    along = (elbow-foot).normalized()
    side = along.cross(Vector((0, 0, 1))).normalized()
    up_arm = (neck-elbow).normalized()

    def cheeks(name, at, spread, radius):
        cyl(name, at-side*spread, at+side*spread, .0055, nickel, sides=20)
        for s in (-1, 1):
            cyl("Pivot nut", at+side*s*spread, at+side*s*(spread+.007), radius, nickel, sides=6)
    cyl("Swivel post", base+Vector((0, 0, .055)), foot, .012, nickel)
    for s in (-1, 1):
        plate = foot + side*s*.017
        cyl("Pivot cheek", plate-side*.002, plate+side*.002, .027, enamel, sides=40)
        tube("Lower arm bar", [foot+side*s*.024, elbow+side*s*.024], .0062, enamel)
    cheeks("Shoulder pivot", foot, .032, .010)
    length = (elbow-foot).length
    for t in (.36, .68, .95):
        cyl("Arm spacer", foot+along*length*t-side*.024, foot+along*length*t+side*.024, .0042, nickel, sides=16)
    drop = side.cross(along).normalized()
    for s in (-1, 0, 1):
        low = foot + along*.035 + side*s*.0125 + drop*.012
        high = foot + along*length*.335 + side*s*.0125 + drop*.004
        coil("Counterpoise spring", low, high, .0058, 34, .0011, nickel, steps=8)
        cyl("Spring hook", high, foot+along*length*.36+side*s*.0125, .0011, nickel, sides=8)
    cheeks("Elbow pivot", elbow, .032, .012)
    cyl("Elbow block", elbow-side*.014, elbow+side*.014, .021, enamel, sides=40)
    tube("Upper arm", [elbow-up_arm*.05, neck-up_arm*.02], .0085, enamel)
    cyl("Upper arm collar", neck-up_arm*.075, neck-up_arm*.02, .0115, nickel)
    cheeks("Shade knuckle", neck, .020, .010)
    cyl("Knuckle block", neck-side*.012, neck+side*.012, .017, nickel, sides=32)
    lathe("Lampholder", shade, [(.0001, .286), (.012, .285), (.013, .272), (.027, .266), (.031, .258), (.031, .205),
          (.037, .200), (.040, .188)], enamel, sides=64, axis=axis)
    for h in (.214, .226, .238, .250):
        lathe("Lampholder vent", shade, [(.0312, h), (.0318, h+.0015), (.0312, h+.003)], nickel, sides=48, axis=axis)
    outer = [(.307, 0), (.305, .016), (.288, .052), (.255, .105), (.211, .155), (.160, .189), (.037, .195)]
    outer = [tuple(row) for row in smooth_rows(outer, 4)]
    lathe("Black enamel shade exterior", shade, outer, enamel, axis=axis)
    lathe("Warm enamel shade interior", shade, [(r - .004, z) for r, z in reversed(outer)], shade_lining, axis=axis)
    lathe("Rolled brass shade rim", shade, [(.300, -.002), (.306, -.004), (.309, .000), (.307, .005), (.302, .005)], brass, axis=axis)
    lathe("Brass screw shell", shade, [(.022, .190), (.022, .150), (.018, .146)], brass, sides=40, axis=axis)
    lathe("Frosted tungsten bulb", shade, smooth_rows([(.017, .150), (.018, .136), (.024, .118), (.037, .095), (.046, .070),
          (.049, .048), (.045, .026), (.034, .009), (.018, .001), (.0001, -.001)], 5), bulb_mat, sides=64, axis=axis)
    cord = [neck+Vector((.012, .012, -.012)), neck.lerp(elbow, .45)+Vector((0, .012, -.030)), elbow+Vector((.004, .034, -.012)),
            elbow.lerp(foot, .35)+drop*-.026, elbow.lerp(foot, .72)+drop*-.024, foot+Vector((.012, .045, -.010)),
            base+Vector((.02, .13, .006)), base+Vector((-.05, .20, .004)), base+Vector((-.10, .26, -.10))]
    tube("Braided flex", [Vector(p) for p in smooth_rows(cord, 10)], .0034, cord_mat)
    anchor = link(bpy.data.objects.new("Lamp light position", None), "Lamp light position")
    anchor.location = shade + Vector((0, -.025, -.038))


def frame():
    group("Framed trade clipping")
    quad = [at_y(*p, WALL - .057) for p in ((980, 36), (1333, 36), (1326, 238), (976, 228))]
    panel("Frame back", quad, .028, walnuts[0], dark_wood, .003)
    for i in range(4):
        a, b = quad[i], quad[(i + 1) % 4]
        frame_rail = box("Mitered walnut rail", (a+b)/2 + Vector((0, -.016, 0)),
                         (.017, .025, (b-a).length + .010), frame_wood, .003, grain=(2, 0))
        frame_rail.rotation_euler = (b-a).to_track_quat("Z", "Y").to_euler()
    print_coords = ((989, 47), (1321, 47), (1316, 225), (985, 217))
    art = artwork("Aged newsprint and framed record", "clipping.png")
    corners = [at_y(*p, WALL - .064) for p in print_coords]
    panel("Clipping backing", corners, .003, paper)
    card("Printed clipping and mat", corners, art, lift=.0006)
    for i in range(4):
        a, b = corners[i], corners[(i + 1) % 4]
        cyl("Gilt slip", a+Vector((0, -.004, 0)), b+Vector((0, -.004, 0)), .0028, brass, sides=8)


def records():
    group("Left record sleeves")
    # Register the top sleeve and disc against the UI's catalogue overlays.
    a, b, d = at_y(792, 289, 2.65), at_y(977, 296, 2.65), at_y(730, 309, 2.25)
    normal = (d - a).cross(b - a).normalized()
    lid = (a, b, at_plane(932, 318, a, normal), d)
    count = 34
    for i in range(count):
        # Each jacket keeps the pile's slope, so a shuffled one can never poke through the sleeve above it.
        height = (i + .5)/count
        shift = Vector((detail_rng.uniform(-.007, .007), detail_rng.uniform(-.007, .007), 0))
        shift.z = -(normal.x*shift.x + normal.y*shift.y)/normal.z*height
        jacket = [Vector((v.x, v.y, CREDENZA + .001 + (v.z-CREDENZA-.007)*height)) + shift for v in lid]
        stock = detail_rng.choice(sleeve_stock)
        panel("Record sleeve", jacket, .0023, stock, stock, .0006)
        if i % 3 == 0:
            # A disc riding a little out of its jacket shows as a thin black line in the edge of the pile.
            inner = [v.lerp(sum(jacket, Vector())/4, .06) + Vector((.012, -.016, -.0007)) for v in jacket]
            panel("Inner sleeve", inner, .0009, paper, paper)
    panel("Top sleeve", lid, .0024, sleeve_stock[2], sleeve_stock[2], .0006)
    center = at_plane(991 * WIDTH / 1920, 347 * HEIGHT / 1080, a, normal)
    for label, radius, z, mat in (("Vinyl disc", .129, .0012, vinyl), ("Paper centre label", .032, .0022, record_label),
                                  ("Spindle hole", .0028, .0026, vinyl)):
        cyl(label, center + normal*z, center + normal*(z+.0013), radius, mat, sides=64)
    for r in (.068, .090, .103, .119):
        lathe("Pressed vinyl grooves", center, [(r, .0026), (r+.0006, .0027)], groove, sides=64, axis=normal)

    group("Right record sleeves")
    origin = at_z(1601, 412, CREDENZA)
    for i in range(29):
        x = origin.x + rng.uniform(-.014, .014)
        y = origin.y + rng.uniform(-.020, .020)
        box("Record sleeve", (x, y, CREDENZA + .003 + i*.0067), (.34, .32, .0056),
            rng.choice(sleeve_stock), .0013, angle=rng.uniform(-.055, .055))


def lettering(name, text, pos, size, mat, rotation=(0, 0, 0)):
    data = bpy.data.curves.new(name, "FONT")
    data.body, data.size = text, size
    data.align_x = data.align_y = "CENTER"
    data.resolution_u = 3
    obj = link(bpy.data.objects.new(name, data), name, mat)
    obj.location, obj.rotation_euler = pos, rotation
    return obj


def typewriter():
    group("Olive mechanical typewriter")
    # A late-1950s Swiss-style portable: one swept shell rising from the space bar to the ribbon hood, an open
    # oval over the type basket, and the carriage riding exposed behind it.
    p = at_z(1132, 385, CREDENZA)
    x, y = p.x, p.y

    def at(dx, dy, dz):
        return Vector((x+dx, y+dy, CREDENZA+dz))

    def crown(dy):
        rise = .044 + .012*smoothstep(-.176, -.120, dy) + .134*smoothstep(-.128, .004, dy)
        return rise - .022*smoothstep(.050, .176, dy)

    rings = []
    outline = superellipse(1, 1, 6.5, 112)
    for scale, height in ((.965, 0), (.985, .02), (.992, .10), (1, .30), (1, .55), (.994, .74), (.984, .87), (.968, .95), (.945, .99),
                          (.91, 1), (.87, 1), (.82, 1), (.76, 1), (.70, 1), (.63, 1), (.56, 1), (.48, 1), (.40, 1), (.31, 1), (.22, 1), (.12, 1)):
        inset = (1-scale)*.176
        rings.append([at(cx*(.236-inset) if scale > .9 else cx*.236*scale,
                         cy*(.176-inset) if scale > .9 else cy*.176*scale, 0) for cx, cy in outline])
        for v in rings[-1]:
            v.z = CREDENZA + .012 + (crown(v.y-y)-.012)*height
    shell = loft("Swept enamel shell", rings, enamel_olive, .22)

    def cutter(name, verts, faces):
        tool = mesh(name, verts, faces, enamel)
        tool["cutter"] = True
        tool.hide_render, tool.display_type = True, "WIRE"
        cut = shell.modifiers.new(name, "BOOLEAN")
        cut.object, cut.operation, cut.solver = tool, "DIFFERENCE", "EXACT"
        return tool

    well = [at(sx*(.204 if back else .197), dy, dz) for back, dy, dz in ((0, -.161, .030), (1, -.006, .083)) for sx in (-1, 1)]
    well += [at(sx*(.212 if back else .205), dy, dz) for back, dy, dz in ((0, -.169, .260), (1, .022, .260)) for sx in (-1, 1)]
    box_faces = [(0, 2, 3, 1), (4, 5, 7, 6), (0, 1, 5, 4), (2, 6, 7, 3), (0, 4, 6, 2), (1, 3, 7, 5)]
    bevel(cutter("Keyboard well cutter", well, box_faces), .011, 4)
    oval = superellipse(.092, .037, 2.4, 56)
    count = len(oval)
    cutter("Type basket cutter", [at(cx, .062+cy, dz) for dz in (.168, .26) for cx, cy in oval],
           [tuple(reversed(range(count))), tuple(range(count, 2*count))] +
           [(i, (i+1) % count, (i+1) % count+count, i+count) for i in range(count)])
    lathe("Ribbon opening bezel", at(0, .062, 0), [(.0905, .1865), (.0925, .1910), (.0955, .1900), (.0965, .1850)], enamel_olive,
          sides=96, y_scale=.41)
    # Dark machinery under both openings.
    for name, verts in (("Keyboard shadow plate", [at(-.200, -.156, .0335), at(.200, -.156, .0335), at(.206, -.010, .0835), at(-.206, -.010, .0835)]),
                        ("Basket shadow plate", [at(-.093, .024, .170), at(.093, .024, .170), at(.093, .100, .170), at(-.093, .100, .170)])):
        mesh(name, verts, [(0, 1, 2, 3)], rubber, [(0, 0), (1, 0), (1, 1), (0, 1)])
    box("Machine chassis", at(0, 0, .010), (.440, .322, .012), rubber, .004)
    for dx in (-.195, .195):
        for dy in (-.14, .14):
            cyl("Anti-slip foot", at(dx, dy, 0), at(dx, dy, .012), .017, rubber)

    keys_mat = material("Deep spruce keytops", "24392d", .30)
    legend = material("Inlaid key legends", "efe2c3", .55)
    ribbon = material("Red ribbon selector", "9a2118", .31)
    tilt = Matrix.Rotation(.34, 3, "X")

    def key(name, center, half, depth, power=3.4):
        """A dished keytop on a slim lever."""
        rings = []
        count = 28 if half < .02 else 44
        for scale, height in ((.90, -.0055), (1, -.004), (.985, .001), (.93, .0042), (.84, .0050), (.55, .0041), (.20, .0036)):
            inset = (1-scale)*depth
            shape = superellipse(half-inset if scale > .6 else half*scale, depth*scale, power, count)
            rings.append([center + tilt @ Vector((cx, cy, height)) for cx, cy in shape])
        loft(name, rings, keys_mat)

    for row, keys in enumerate(("1234567890-=", "QWERTYUIOP", "ASDFGHJKL;", "ZXCVBNM,.")):
        for col, char in enumerate(keys):
            dx = (col - (len(keys)-1)/2)*.0305 + (.006 if row == 2 else 0)
            spot = at(dx, -.030 - row*.0305, .1215 - row*.0158)
            lever = cyl("Typewriter key lever", spot+Vector((0, .010, -.032)), spot+Vector((0, .001, -.004)), .0022, nickel, sides=8)
            lever.modifiers.clear()
            key(f"Key {char}", spot, .0120, .0115)
            lettering("Key legend", char, spot + tilt @ Vector((0, 0, .0047)), .0125, legend, (.34, 0, 0)).data.resolution_u = 2
    for sign in (-1, 1):
        spot = at(sign*.170, -.1215, .0741)
        key("Shift key", spot, .0215, .0115, 5)
        lettering("Shift legend", "SHIFT", spot + tilt @ Vector((0, 0, .0047)), .0085, legend, (.34, 0, 0)).data.resolution_u = 2
    key("Tab key", at(-.186, -.0605, .1057), .0100, .0115)
    key("Back spacer", at(.186, -.0605, .1057), .0100, .0115)
    key("Space bar", at(0, -.1500, .0610), .1130, .0085, 7)

    # Badge and selector sit on the raked face of the hood.
    def on_hood(dx, dz, out=0):
        return at(dx, -.006 + (dz-.083)*.158 - out, dz + out*.158)

    rake = (math.pi/2-.157, 0, 0)
    plate = box("Maker plate", on_hood(-.128, .160, .001), (.092, .003, .017), nickel, .001)
    plate.rotation_euler.x = -.157
    face = box("Maker plate field", on_hood(-.128, .160, .0022), (.088, .003, .013), enamel, .0006)
    face.rotation_euler.x = -.157
    lettering("Raised insignia", "REGENT", on_hood(-.128, .160, .0042), .0145, legend, rake)
    slot = box("Ribbon selector slot", on_hood(.150, .160, .0005), (.034, .003, .008), enamel, .001)
    slot.rotation_euler.x = -.157
    for i, mat in enumerate((ivory, ribbon, keys_mat)):
        cyl("Ribbon selector", on_hood(.140+i*.010, .160, .001), on_hood(.140+i*.010, .160, .006), .0032, mat, sides=16)

    for i in range(-20, 21):
        a = i*.058
        bar = tube("Type basket", [at(r*math.sin(a), .099-r*math.cos(a), h) for r, h in ((.018, .1885), (.045, .1840), (.074, .1755))],
                   .0011, nickel)
        bar.data.bevel_resolution = 1
    for sign in (-1, 1):
        cyl("Ribbon spool", at(sign*.071, .060, .172), at(sign*.071, .060, .181), .019, gunmetal)
        cyl("Spool pin", at(sign*.071, .060, .181), at(sign*.071, .060, .187), .0035, nickel, sides=16)
    tube("Ribbon", [at(-.060, .078, .183), at(-.022, .098, .200), at(.022, .098, .200), at(.060, .078, .183)], .0018, rubber)

    # Carriage: rail, end frames, platen, paper table, bail and scale.
    box("Carriage rail", at(0, .136, .180), (.452, .040, .018), gunmetal, .003)
    for sign in (-1, 1):
        ends = [at(sign*.224, .138+cy, .208+cz) for cy, cz in superellipse(.036, .032, 3, 36)]
        loft("Carriage end frame", [[v+Vector((sign*d, 0, 0)) for v in ends] for d in (-.006, .006)], enamel_olive)
        cyl("Platen shaft", at(sign*.228, .146, .218), at(sign*.240, .146, .218), .007, nickel, sides=20)
        ribbed_knob("Platen knob", at(sign*.238, .146, .218), at(sign*.266, .146, .218), .0205, keys_mat)
        cyl("Knob cap", at(sign*.2655, .146, .218), at(sign*.2675, .146, .218), .010, nickel, sides=32)
        tube("Bail arm", [at(sign*.206, .150, .240), at(sign*.206, .118, .247), at(sign*.200, .112, .240)], .0024, nickel)
    cyl("Rubber platen", at(-.218, .146, .218), at(.218, .146, .218), .0195, rubber, sides=48)
    table = [at(-.176, .166, .212), at(.176, .166, .212), at(.158, .196, .276), at(-.158, .196, .276)]
    panel("Paper table", [table[3], table[2], table[1], table[0]], .004, enamel_olive, enamel_olive, .0015)
    cyl("Paper bail", at(-.204, .112, .240), at(.204, .112, .240), .0026, nickel, sides=16)
    for dx in (-.070, .070):
        cyl("Bail roller", at(dx-.010, .112, .240), at(dx+.010, .112, .240), .0068, rubber, sides=24)
    box("Carriage scale", at(0, .116, .2045), (.418, .003, .015), nickel, .0008).rotation_euler.x = -.35
    for i in range(-30, 31):
        box("Graduation", at(.0066*i, .1135, .2055), (.0008, .0006, .009 if i % 5 == 0 else .0045), rubber, 0).rotation_euler.x = -.35
    for dx in (-.118, .131):
        box("Sliding margin stop", at(dx, .110, .2115), (.010, .010, .011), nickel, .002)
    lever = smooth_rows([(-.230, .122, .232), (-.256, .112, .241), (-.284, .086, .247), (-.302, .050, .246), (-.311, .022, .242)], 8)
    rings = []
    for i, row in enumerate(lever):
        t = i/(len(lever)-1)
        ahead = np.array(lever[min(i+1, len(lever)-1)]) - np.array(lever[max(i-1, 0)])
        across = Vector((ahead[1], -ahead[0], 0)).normalized()
        wide = .0042 + .0052*smoothstep(.45, .95, t) - .004*smoothstep(.95, 1, t)
        rings.append([at(*row) + across*cx + Vector((0, 0, cz)) for cx, cz in superellipse(wide, .0022, 2.4, 16)])
    loft("Carriage return lever", rings, nickel)
    # The sheet comes up between platen and bail, leans on the paper table and curls at the top.
    curve = smooth_rows([(.1265, .222), (.1300, .236), (.1480, .262), (.1690, .293), (.1840, .321)], 5)
    verts, uv = [], []
    for i, (dy, dz) in enumerate(curve):
        for sx in (0, 1):
            verts.append(at((sx-.5)*.296, dy, dz))
            uv.append((sx, i/(len(curve)-1)))
    sheet = mesh("Sheet in the platen", verts, [(2*i, 2*i+1, 2*i+3, 2*i+2) for i in range(len(curve)-1)],
                 artwork("Session report", "typed_sheet.png"), uv)
    for poly in sheet.data.polygons:
        poly.use_smooth = True
    back = sheet.modifiers.new("Paper thickness", "SOLIDIFY")
    back.thickness, back.offset = .0004, -1


def phone():
    global collection
    group("Honey Bakelite rotary telephone")
    # The Bell System desk set of the 1950s: a wedge housing with a dial set into its raked face, moulded horns
    # either side of the cradle, and the heavy handset across the top.
    x, y, _ = at_z(1394, 383, CREDENZA)
    rotation = Quaternion((0, 0, 1), -.10)

    def p(dx, dy, dz):
        return Vector((x, y, CREDENZA)) + rotation @ Vector((dx*.92, dy, dz))

    def rake(dy):
        # The dial face climbs at a constant angle, then eases into the shelf under the handset.
        climb, shelf = .040 + .386*(dy+.119), .1035 - .20*max(0, dy-.078)
        k = max(.024 - abs(climb-shelf), 0)/.024
        return min(climb, shelf) - k*k*.006

    box("Inset steel telephone base", p(0, 0, .005), (.262, .224, .010), rubber, .005, angle=-.10)
    for dx in (-.105, .105):
        for dy in (-.088, .087):
            cyl("Phone foot", p(dx, dy, -.0004), p(dx, dy, .002), .012, rubber, sides=20)
    rings = []
    for inset, height in ((.004, 0), (.001, .02), (0, .08), (.0015, .30), (.004, .55), (.0075, .76), (.012, .89), (.018, .965),
                          (.026, .995), (.036, 1), (.050, 1), (.066, 1), (.084, 1), (.104, 1)):
        ring = []
        for cx, cy in superellipse(.148-inset, .117-inset, 5.2, 96):
            dy = cy-.002
            ring.append(p(cx*(1-.24*(dy+.119)*smoothstep(.0, .55, height)), dy, .009 + height*(rake(dy)-.009)))
        rings.append(ring)
    loft("Moulded housing", rings, bakelite)

    normal = rotation @ Vector((0, -.36, .933)).normalized()
    center = p(0, -.031, .0735)
    u = rotation @ Vector((1, 0, 0))
    v = normal.cross(u)
    dial_angle = (math.atan2(.36, .933), 0, -.10)
    lathe("Dial rim", center, [(.094, -.004), (.0925, .0015), (.0895, .0035), (.0865, .0030), (.0855, -.001)], bakelite, axis=normal)
    lathe("Dial plate", center, [(.0860, .0008), (.0840, .0022), (.001, .0022)], ivory, axis=normal)
    # The finger wheel is one pierced sheet, dished at the edge.
    data = bpy.data.curves.new("Finger wheel", "CURVE")
    data.dimensions, data.fill_mode = "2D", "BOTH"
    data.extrude, data.bevel_depth, data.bevel_resolution = .0009, .0007, 2
    angles = [math.radians(i*30 + 53) for i in range(10)]
    for cx, cy, r, n in [(0, 0, .0620, 96)] + [(.0480*math.cos(a), .0480*math.sin(a), .0112, 28) for a in angles]:
        spline = data.splines.new("POLY")
        spline.points.add(n-1)
        spline.use_cyclic_u = True
        for i, point in enumerate(spline.points):
            t = i*math.tau/n
            point.co = (cx + r*math.cos(t), cy + r*math.sin(t), 0, 1)
    wheel = link(bpy.data.objects.new("Finger wheel", data), "Finger wheel", gunmetal)
    wheel.matrix_world = Matrix.LocRotScale(center + normal*.0062, Euler(dial_angle), None)
    letters = ("", "ABC", "DEF", "GHI", "JKL", "MNO", "PRS", "TUV", "WXY", "OPERATOR")
    for digit, text, a in zip("1234567890", letters, angles):
        spoke = u*math.cos(a) + v*math.sin(a)
        cyl("Dial dot", center+spoke*.048+normal*.0021, center+spoke*.048+normal*.0026, .0026, rubber, sides=16)
        lettering("Dial numeral", digit, center + spoke*.0738 - v*(.0036 if text else 0) + normal*.0026,
                  .0112, rubber, dial_angle).data.resolution_u = 2
        if text:
            lettering("Exchange letters", text, center + spoke*.0738 + v*.0046 + normal*.0026, .0054 if len(text) < 5 else .0032,
                      rubber, dial_angle).data.resolution_u = 1
    lathe("Number card bezel", center, [(.036, .0095), (.0365, .0125), (.0340, .0145), (.0315, .0140), (.0305, .0125)], nickel, axis=normal)
    lathe("Number card window", center, [(.0320, .0128), (.001, .0128)], paper, sides=64, axis=normal)
    lettering("Exchange", "KLONDIKE", center+v*.009+normal*.0132, .0078, enamel, dial_angle)
    lettering("Number", "5-0146", center-v*.006+normal*.0132, .0125, rubber, dial_angle)
    stop = [center+u*dx+v*dy+normal*dz for dx, dy, dz in
            ((.0760, -.0345, .002), (.0750, -.0340, .011), (.0690, -.0310, .0155), (.0560, -.0250, .0150), (.0440, -.0190, .0115))]
    tube("Finger stop", [Vector(q) for q in smooth_rows(stop, 6)], .0024, nickel)

    # Horns grow out of the shelf in front of and behind the handle, with the hook plungers between them.
    for side in (-1, 1):
        dx = side*.083
        rows = ((.0265, .058, .064, .096), (.0235, .053, .064, .103), (.0205, .048, .064, .112), (.0190, .0455, .064, .121), (.0165, .042, .064, .1235))
        loft("Cradle saddle", [[p(dx+cx, dy+cy, h) for cx, cy in superellipse(rx, ry, 3.6, 40)] for rx, ry, dy, h in rows], bakelite)
        for dy, lean in ((.0265, -.004), (.1015, .004)):
            rows = ((.0190, .0085, 0, .110), (.0185, .0082, .1, .128), (.0175, .0075, .5, .146), (.0160, .0066, .85, .157),
                    (.0128, .0050, 1, .1625), (.0070, .0025, 1, .1645))
            loft("Cradle horn", [[p(dx+cx, dy+lean*t+cy, h) for cx, cy in superellipse(rx, ry, 3, 32)] for rx, ry, t, h in rows], bakelite)
        cyl("Switch hook", p(dx, .062, .120), p(dx, .062, .142), .0065, ivory, sides=24)

    handset = smooth_rows(((-.171, .019, .124, .012, .010), (-.166, .021, .126, .029, .022), (-.152, .028, .132, .040, .031),
                           (-.127, .041, .146, .037, .028), (-.099, .055, .160, .027, .021), (-.055, .070, .171, .0195, .0150),
                           (0, .074, .174, .0185, .0145), (.055, .070, .171, .0195, .0150), (.099, .055, .160, .027, .021),
                           (.127, .041, .146, .037, .028), (.152, .028, .132, .040, .031), (.166, .021, .126, .029, .022),
                           (.171, .019, .124, .012, .010)), 5)
    body = collection
    group("OfficePhoneReceiver")
    loft("Curved Bakelite receiver", [[p(dx, dy+cy, dz+cz) for cy, cz in superellipse(ry, rz, 2.3, 36)]
                                      for dx, dy, dz, ry, rz in handset], bakelite)
    for side in (-1, 1):
        end = p(side*.152, .024, .125)
        axis = rotation @ Vector((-side*.30, -.18, -.93)).normalized()
        lathe("Threaded receiver cup", end, smooth_rows([(.018, -.030), (.031, -.024), (.0385, -.010), (.0405, .006)], 3), bakelite, 64, axis=axis)
        lathe("Receiver cap", end, [(.0400, .006), (.0425, .0075), (.0432, .011), (.0428, .021), (.0400, .0255), (.0350, .0268),
                                    (.0320, .0250), (.001, .0225)], bakelite, 72, axis=axis)
        out = axis.orthogonal().normalized()
        over = axis.cross(out)
        for count, r in ((6, .009), (12, .018)):
            for i in range(count):
                hole = end + r*(out*math.cos(i*math.tau/count) + over*math.sin(i*math.tau/count))
                cyl("Transmitter perforation", hole+axis*.0225, hole+axis*.0258, .0017, rubber, sides=8).modifiers.clear()
    collection = body
    # Closely wound retractile cord, sagging to the credenza.
    path = [Vector(q) for q in smooth_rows([p(*q) for q in ((-.150, .016, .112), (-.180, .000, .088), (-.216, -.030, .044),
            (-.232, -.066, .013), (-.214, -.104, .011), (-.176, -.112, .011), (-.150, -.090, .016), (-.139, -.062, .022))], 12)]
    lengths = np.r_[0, np.cumsum([(b-a).length for a, b in zip(path, path[1:])])]
    turns, steps, cord = 58, 9, []
    for i in range(turns*steps+1):
        s = lengths[-1]*i/(turns*steps)
        k = min(int(np.searchsorted(lengths, s, side="right"))-1, len(path)-2)
        along = path[k+1]-path[k]
        spot = path[k] + along*((s-lengths[k])/along.length)
        side_axis = along.cross(Vector((0, 0, 1))).normalized()
        over = side_axis.cross(along).normalized()
        a = math.tau*i/steps
        ease = .0078*min(1, min(i, turns*steps-i)/(2.0*steps))
        cord.append(spot + (side_axis*math.cos(a) + over*math.sin(a))*ease)
    tube("Coiled handset cable", cord, .0021, cord_mat).data.bevel_resolution = 1
    cyl("Cord strain relief", p(-.142, -.064, .022), p(-.128, -.058, .024), .0065, rubber, sides=20)
    line = smooth_rows([p(*q) for q in ((.06, .113, .018), (.08, .150, .005), (.05, .190, .0035), (.09, .225, .0035))], 8)
    tube("Line cord", [Vector(q) for q in line], .0026, cord_mat)


def paperwork():
    group("Trade papers")
    # Leave the entire front edge clear of the checkbook, including the shuffled lower sheets.
    top = projected_quad(((116, 441), (428, 434), (294, 511), (-20, 512)), DESK + .052)
    for i in range(15):
        offset = Vector((rng.uniform(-.018, .018), rng.uniform(-.022, .014), -.049 + i*.0032))
        panel("Loose folded trade sheet", [v + offset for v in top], .0029, rng.choice(paper_stock), paper_edge, .001)
    panel("Trade masthead", top, .0012, paper)
    card("Record trade front page", top, artwork("Record trade front page", "trade_paper.png"), lift=.0006)

    group("Ruled A&R desk pad")
    pad = projected_quad(((605, 547), (1121, 582), (1107, 1070), (85, 901)), DESK + .025)
    panel("Pad backing", [v - Vector((0, 0, .006)) for v in pad], .021, dark_wood, radius=.004)
    field = TextureField(1536, 1024, 164)
    ledger = material("Printed ruled ledger stock", "bca681",
                      maps=paper_finish("Ruled ledger paper", field, np.array(color("bca681")), ruled=True))
    stack = panel("Stack of ruled paper", pad, .022, ledger, paper_edge, .002)
    # Project the print across the plane so the rules stay straight through triangulation.
    a, b, c, _ = pad
    across, down = b-a, c-b
    area_scale = across.cross(down).z
    layer = stack.data.uv_layers.active
    for i in stack.data.polygons[0].loop_indices:
        offset = stack.data.vertices[stack.data.loops[i].vertex_index].co - a
        layer.data[i].uv = (offset.cross(down).z/area_scale, 1-across.cross(offset).z/area_scale)

    group("Leather checkbook and cheques")
    left = projected_quad(((369, 529), (601, 564), (290, 773), (14, 713)), DESK + .048)
    right_quad = projected_quad(((603, 561), (843, 605), (714, 814), (278, 773)), DESK + .048)
    for name, cover in (("Grained leather flap", left), ("Leather checkbook support", right_quad)):
        panel(name, cover, .017, leather, edge_leather, .006, rounded=.019)
        stitch_height = Vector((0, 0, .0012))
        for a, b in [((.04, .037), (.96, .037)), ((.96, .037), (.96, .963)),
                     ((.96, .963), (.04, .963)), ((.04, .963), (.04, .037))]:
            v1, v2 = interpolate_quad(cover, *a), interpolate_quad(cover, *b)
            count = int((v1-v2).length / .010)
            for i in range(count):
                tube("Saddle stitch", [v1.lerp(v2, t) + stitch_height for t in (i/count, (i+.58)/count)], .00068, thread)
    for i in range(4):
        panel("Tucked payment slip", projected_quad(((450, 587), (591, 569), (391, 701), (295, 723)),
              DESK+.050+i*.002), .002, rng.choice(paper_stock), paper_edge, .001)
    card("Receipt printing", projected_quad(((450, 587), (591, 569), (391, 701), (295, 723)), DESK+.056),
         artwork("Receipt printing", "slip.png"), lift=.0007)
    check = projected_quad(((610, 571), (803, 565), (642, 758), (369, 748)), DESK + .0856)
    for i in range(14):
        offset = Vector((rng.uniform(-.003, .003), rng.uniform(-.004, .004), -.034 + i*.0024))
        panel("Cheque in the register", [v + offset for v in check], .0021, paper_stock[i % 3], paper_edge)
    panel("Printed cheque face", check, .0014,
          paper, paper_edge, .001)
    card("Cheque printing", check, artwork("Cheque printing", "cheque.png"), lift=.0007)


def desk_details():
    # Keep the tier-zero props in their own batch, outside the animated phone and ashtray.
    group("Upstairs office sundries")
    glaze = material("Speckled coffee stoneware", "ded3b4",
                     maps=hardware_finish("Ivory glaze", "cdbf9f", "e6dabd", .22, 1948))
    stripe = material("Diner green", "1d473b", .24)
    coffee = material("Black coffee", "251108", .16)
    cup = at_z(530, 518, DESK+.001)
    lathe("Heavy restaurant china", cup, [(.001,0),(.033,0),(.036,.003),(.038,.011),
          (.044,.078),(.045,.087),(.044,.090),(.041,.091),(.039,.089),(.038,.077),
          (.032,.014),(.001,.012)], glaze)
    for h, r, w in ((.071,.04365,.004),(.078,.0443,.0016),(.011,.0384,.002)):
        lathe("Green underglaze stripe", cup, [(r,h),(r+.0004,h+w)], stripe)
    lathe("Coffee and meniscus", cup, [(.038,.071),(.036,.069),(.001,.069)], coffee)
    tube("Porcelain ear", [cup + Vector((-.036-.031*math.sin(t), -.006*math.sin(t), .046+.027*math.cos(t)))
                            for t in np.linspace(0, math.pi, 32)], .0065, glaze)

    # A capped pen on the pad, parallel to its right edge, with a sprung pocket clip.
    pen = material("Polished burgundy celluloid", "461518", .19)
    origin = at_z(950, 742, DESK+.035)
    axis = Vector((.18, 1, 0)).normalized()
    lathe("Fountain pen", origin, [(.0001,-.085),(.005,-.082),(.007,-.065),(.007,.012),
          (.008,.013),(.008,.074),(.007,.079),(.004,.083),(.0001,.084)], pen, 40, axis=axis)
    for z, w in ((.014,.004),(.020,.001),(.074,.002)):
        lathe("Pen cap band", origin, [(.0083,z),(.0083,z+w)], brass, 40, axis=axis)
    tube("Gold pocket clip", [origin + axis*t + Vector((0,0,z))
         for t,z in ((.076,.006),(.073,.010),(.036,.010),(.033,.008))], .0015, brass)
    # Folded wire clips left on the blotter.
    for u, v, angle in ((883,601,.32),(911,614,-.17)):
        base = at_z(u,v,DESK+.027)
        turn = Matrix.Rotation(angle,3,'Z')
        wire = [(-.005,-.009)]
        for r,cy,start in ((.005,.012,math.pi),(.004,-.012,0),(.003,.009,math.pi)):
            wire += [(.005-r+r*math.cos(t) if start == 0 else -.005+r+r*math.cos(t),
                      cy+r*math.sin(t)) for t in np.linspace(start,start-math.pi,15)]
        wire.append((.001,-.007))
        tube("Bent paper clip", [base + turn @ Vector((x,y,0)) for x,y in wire], .00065, nickel)


def calendar():
    group("Three-ring flip calendar")
    a = at_z(1107, 550, DESK + .004)
    b = at_z(1547, 614, DESK + .004)
    c = at_y(1559, 448, b.y + .106)
    normal = (b - a).cross(c - b).normalized()

    def on_front(u, v, offset=0):
        return at_plane(u, v, a + normal*offset, normal)

    steel = material("Crinkle-finish calendar steel", "3c4038", metal=.10,
                     maps=enamel_finish("Crinkle grey enamel", "2b2f29", "565b4f", 612, .50, 1))
    face = [on_front(*p) for p in ((1133, 412), (1559, 448), (1547, 614), (1107, 550))]
    panel("Pressed steel face", face, .008, steel, steel, .003, rounded=.035)
    top = Vector((0, .010, .003))
    rear = [face[0]+top, face[1]+top, b + Vector((0, .19, 0)), a + Vector((0, .19, 0))]
    panel("Folded steel stand", rear, .006, steel, steel, .002)
    cyl("Rolled top edge", face[0].lerp(face[1], .02)+Vector((0, .005, 0)), face[0].lerp(face[1], .98)+Vector((0, .005, 0)), .0065, steel)
    # A bright bead runs round the face just inside its edge.
    bead = [interpolate_quad(face, *q)+normal*.001 for q in ((.018, .03), (.982, .03), (.982, .97), (.018, .97), (.018, .03))]
    tube("Nickel bead", bead, .0011, nickel)
    for corner in (face[2], face[3]):
        cyl("Rubber foot", corner+Vector((0, .012, -.004)), corner+Vector((0, .012, .003)), .008, rubber, sides=20)
    across = (b-a).normalized()
    for corners, pin in (
            (((1143, 428), (1253, 440), (1237, 533), (1126, 517)), (1200, 444)),
            (((1268, 440), (1380, 451), (1365, 552), (1250, 536)), (1322, 456)),
            (((1398, 455), (1529, 467), (1514, 569), (1380, 552)), (1459, 467))):
        for i in range(9):
            leaf = [on_front(*p, .0010+i*.0010) + across*detail_rng.uniform(-.0011, .0011) for p in corners]
            if i == 8:
                leaf = [on_front(*p, .0100) for p in corners]
            panel("Calendar index card", leaf, .0008, paper, paper_edge if i % 2 else paper, 0, rounded=.06)
        spot = on_front(*pin, .0104)
        for s in (-1, 1):
            hole = spot + across*s*.0065
            cyl("Punched hole", hole, hole+normal*.0004, .0036, rubber, sides=20)
            ring = [hole + Vector((0, .019 + .023*math.cos(math.radians(t)), .021 + .031*math.sin(math.radians(t))))
                    for t in range(-127, 233, 8)]
            tube("Bent nickel binding ring", ring, .0019, nickel)


def ashtray():
    global collection
    group("Molded glass ashtray")
    center = at_z(1429, 787, DESK)
    profile = [(0.001, .001), (.135, .001), (.152, .008), (.161, .022), (.163, .044), (.162, .056),
               (.157, .063), (.150, .064), (.144, .058), (.141, .042), (.134, .025), (.126, .017), (.001, .017)]
    bowl = lathe("Heavy smoked glass bowl", center, [(r*1.105, h) for r, h in profile], glass, 288, 1.04, notch=.014)
    # Pressed flutes disappear into the rolled lip and leave the inner bowl smooth.
    for j, depth in ((2,.002), (3,.0038), (4,.0038), (5,.001)):
        for i in range(288):
            vert = bowl.data.vertices[j*288+i]
            a = math.tau*i/288
            vert.co -= Vector((math.cos(a),math.sin(a),0)) * (depth*(.5+.5*math.cos(48*a)))
    for radius, h in ((.155, .018), (.161, .033), (.149, .061)):
        radius *= 1.105
        lathe("Pressed rim highlight", center, [(radius-.001, h-.002), (radius+.001, h), (radius-.0008, h+.0018)], glass, 112, 1.04, notch=.014)
    # Seven piles of two cigarettes (the final pile has one), which Godot reveals in order. The ash is what a
    # cigarette leaves: a bed of powder, soft flakes, and the odd length that dropped whole.
    for pile in range(7):
        group(f"OfficeAshtrayWaste{pile + 1}")
        a, r = rng.uniform(0, math.tau), .030 + .060*rng.random()
        heart = center + Vector((r*math.cos(a), r*math.sin(a), .0172))
        radius = rng.uniform(.013, .021)
        rings = []
        lobes = [(rng.randint(2, 7), rng.uniform(0, math.tau), rng.uniform(.05, .16)) for _ in range(5)]
        for scale, height in ((1, .0001), (.80, .0005), (.55, .0010), (.28, .0013), (.08, .0014)):
            rings.append([heart + Vector((math.cos(t)*radius*scale*edge, math.sin(t)*radius*scale*edge, height*(.8+.4*edge)))
                          for t in np.linspace(0, math.tau, 48, endpoint=False)
                          for edge in [1 + sum(depth*math.sin(k*t+phase) for k, phase, depth in lobes)]])
        loft("Powdered ash", rings, ash_colors[0], .05)
        for i in range(64):
            t, d = rng.uniform(0, math.tau), radius*rng.random()**.6*2.2
            size = rng.uniform(.0006, .0024)
            flake = primitive("Ash flake", rng.choice(ash_colors), lambda bm: bmesh.ops.create_icosphere(
                bm, subdivisions=1, radius=size, calc_uvs=True),
                heart + Vector((d*math.cos(t), d*math.sin(t), .0008+size*.3)))
            for vertex in flake.data.vertices:
                vertex.co *= rng.uniform(.65, 1.3)
            flake.scale = (1, rng.uniform(.5, 1), rng.uniform(.22, .45))
            flake.rotation_euler = (rng.uniform(-.3, .3), rng.uniform(-.3, .3), t)
            for poly in flake.data.polygons:
                poly.use_smooth = True
        a = rng.uniform(0, math.tau)
        crumb = heart + Vector((.022*math.cos(a), .022*math.sin(a), .0052))
        heading = Vector((math.cos(a+1), math.sin(a+1), 0))
        rows = [(t, .0046*(1+rng.uniform(-.13, .10))) for t in np.linspace(-.5, .5, 9)]
        loft("Fallen ash", [[crumb + heading*t*rng.uniform(.0145, .015) + (heading.cross(Vector((0, 0, 1)))*cx + Vector((0, 0, cy))*.8)
                             for cx, cy in superellipse(rad, rad, 2, 14)] for t, rad in rows], ash_colors[2], .03)
    for i in range(13):
        collection = bpy.data.collections[f"OfficeAshtrayWaste{i // 2 + 1}"]
        ang = rng.uniform(0, math.tau)
        a = center + Vector((rng.uniform(-.079, .079), rng.uniform(-.077, .077), rng.uniform(.026, .034)))
        b = a + Vector((math.cos(ang)*.053, math.sin(ang)*.053, rng.uniform(-.004, .014)))
        if i == 0:
            # Camera-space origin used by DeskAtmosphere's animated smoke.
            b = at_z(1664 * WIDTH / 1920, 764 * HEIGHT / 1080, DESK + .052)
            a = b + Vector((.031, -.048, -.020))
        cigarette(a, b, crushed=i > 0)

    bpy.context.view_layer.update()
    resize = Matrix.Translation(center) @ Matrix.Scale(.75, 4) @ Matrix.Translation(-center)
    for name in ["Molded glass ashtray", *(f"OfficeAshtrayWaste{i}" for i in range(1, 8))]:
        for obj in bpy.data.collections[name].objects:
            obj.matrix_world = resize @ obj.matrix_world


def cigarette(a, b, crushed):
    """A smoked butt from the cork end (a) to the ember (b). A stubbed one buckles and creases near the tip."""
    along = b-a
    side = along.cross(Vector((0, 0, 1))).normalized()
    over = side.cross(along).normalized()
    split = rng.uniform(.42, .60)
    bend, crease = rng.uniform(-.0055, .0055), rng.randint(0, 3)

    def ring(t, radius, flat=0):
        droop = bend*max(0, t-split)**1.3*3 if crushed else 0
        spot = a + along*t + side*droop
        points = []
        for i in range(18):
            angle = i*math.tau/18
            r = radius*(1 + flat*.30*math.sin(3*angle+crease+t*19))
            points.append(spot + side*math.cos(angle)*r*(1+.25*flat) + over*math.sin(angle)*r*(1-.45*flat))
        return points

    loft("Cork filter", [ring(.0, .0058), ring(.012, .0065), ring(split*.5, .0066), ring(split, .0066)], filter_mat, .03)
    paper_rows = []
    for t in np.linspace(split, .93, 9):
        press = smoothstep(split+.08, .92, t) if crushed else 0
        paper_rows.append(ring(t, .0064-.0006*press, press*(.45+.55*abs(math.sin(t*47)))))
    loft("Cigarette paper", paper_rows, ivory, .03)
    rough = .9 if crushed else .15
    loft("Charred end", [ring(.915, .0063, rough), ring(.955, .0060, rough), ring(.985, .0050, rough), ring(1.0, .0028, rough)],
         ash_colors[1], .03)


def lighting():
    group("Blender preview lights")
    lamp = bpy.data.objects["Lamp light position"].location
    area("Warm desk lamp", lamp, (-.67, 1.30, DESK), 49, (1, .69, .34), .32)
    area("Soft window light", (-2.42, .45, 2.45), (.1, 2.1, .99), 82, (1, .88, .72), 1.70)
    area("Office bounce", (1.80, .21, 1.92), (-.3, 2, .88), 47, (.76, .83, 1), 2.45)
    world = bpy.data.worlds.new("Warm office ambient")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (.25, .18, .12, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = .19
    scene.world = world


def contact_shadows():
    """Bake the soft darkening where props meet the desk, credenza, pad and wall onto thin overlay sheets.

    Godot's Compatibility renderer has no ambient occlusion of its own, and without it the props appear to float."""
    group("Contact shadows")
    office_doc = set(bpy.data.objects)
    # The rolodex is a separate scene in Godot; borrow it so that it grounds as well.
    bpy.ops.import_scene.gltf(filepath=str(here.parents[1] / "UI/Office/rotary_file.glb"))
    borrowed = [o for o in bpy.data.objects if o not in office_doc]
    for obj in borrowed:
        if obj.parent is None:
            obj.matrix_world = Matrix.LocRotScale((.8, 2.26, CREDENZA), None, (.83,)*3) @ obj.matrix_world
    # Occlusion needs only shapes: bake against one plain merged mesh, so no finish has to be loaded.
    moving = {"Right record sleeves", "Desk swivel chair", *(f"OfficeAshtrayWaste{i}" for i in range(1, 8))}
    depsgraph = bpy.context.evaluated_depsgraph_get()
    points, triangles, first = [], [], 0
    for obj in [o for c in scene.collection.children if c.name not in moving for o in c.objects] + borrowed:
        if obj.type not in {"MESH", "CURVE"} or obj.get("cutter"):
            continue
        evaluated = obj.evaluated_get(depsgraph)
        data = evaluated.to_mesh()
        data.calc_loop_triangles()
        co = np.empty(len(data.vertices)*3, dtype=np.float32)
        data.vertices.foreach_get("co", co)
        tri = np.empty(len(data.loop_triangles)*3, dtype=np.int32)
        data.loop_triangles.foreach_get("vertices", tri)
        world = np.array(obj.matrix_world)
        points.append(co.reshape(-1, 3) @ world[:3, :3].T + world[:3, 3])
        triangles.append(tri.reshape(-1, 3) + first)
        first += len(data.vertices)
        evaluated.to_mesh_clear()
    occluder = bpy.data.meshes.new("Occluder")
    occluder.from_pydata(np.concatenate(points), [], np.concatenate(triangles))
    bpy.data.batch_remove(borrowed)
    studio = bpy.data.scenes.new("Contact shadow bake")
    studio.collection.objects.link(bpy.data.objects.new("Occluder", occluder))
    top = bpy.data.objects["Credenza top"]
    credenza = [top.location + Vector((sx*top.dimensions.x/2, sy*top.dimensions.y/2, 0)) for sx, sy in ((-1, 1), (1, 1), (1, -1), (-1, -1))]
    desk = bpy.data.objects["Polished walnut desk top"]
    surface = [desk.location + Vector((sx*desk.dimensions.x/2, sy*desk.dimensions.y/2, 0)) for sx, sy in ((-1, 1), (1, 1), (1, -1), (-1, -1))]
    pad = projected_quad(((605, 547), (1121, 582), (1107, 1070), (85, 901)), DESK + .0254)
    wall = [Vector((wx, WALL-.0195, wz)) for wx, wz in ((credenza[0].x, 2.0), (1.30, 2.0), (1.30, CREDENZA), (credenza[0].x, CREDENZA))]
    sheets = ((surface, DESK+.0006, 1024, 480, .95), (credenza, CREDENZA+.0006, 1024, 336, .95), (pad, None, 640, 400, .80), (wall, None, 768, 360, .85))
    studio.render.engine = "CYCLES"
    studio.cycles.samples = 24
    studio.world = bpy.data.worlds.new("Contact shadow bake")
    studio.world.light_settings.distance = .16
    studio.render.bake.margin = 4
    made = []
    for i, (corners, height, width, tall, strength) in enumerate(sheets):
        quad = [Vector((v.x, v.y, height)) if height else v for v in corners]
        sheet = card(f"Contact shadow {i + 1}", quad, None, cuts=1)
        img = bpy.data.images.new(f"Contact shadow {i + 1}", width, tall, alpha=True)
        img.colorspace_settings.name = "Non-Color"
        mat = bpy.data.materials.new(f"Contact shadow {i + 1}")
        mat.use_nodes = True
        node = mat.node_tree.nodes.new("ShaderNodeTexImage")
        node.image = img
        mat.node_tree.nodes.active = node
        sheet.data.materials.clear()
        sheet.data.materials.append(mat)
        made.append((sheet, img, mat, node, strength))
        studio.collection.objects.link(sheet)
    layer = studio.view_layers[0]
    for sheet, *_ in made:
        sheet.select_set(True, view_layer=layer)
        layer.objects.active = sheet
    with bpy.context.temp_override(scene=studio, view_layer=layer, active_object=made[-1][0], object=made[-1][0],
                                   selected_objects=[sheet for sheet, *_ in made]):
        bpy.ops.object.bake(type="AO")
    bpy.data.scenes.remove(studio)
    bpy.data.meshes.remove(occluder)
    for sheet, img, mat, node, strength in made:
        width, tall = img.size
        pixels = np.empty(width*tall*4, dtype=np.float32)
        img.pixels.foreach_get(pixels)
        light = pixels.reshape(tall, width, 4)[..., 0]
        for _ in range(2):  # settle the last of the sampling noise
            padded = np.pad(light, 1, mode="edge")
            light = sum(padded[dy:dy+tall, dx:dx+width] for dy in range(3) for dx in range(3))/9
        # Never quite black, and fading out before the sheet's own border.
        shade = np.clip((.97-light)*strength, 0, .80)
        shade = shade*shade*(3-2*shade)
        gy, gx = np.mgrid[0:tall, 0:width]
        shade *= np.clip(np.minimum.reduce((gx, gy, width-1-gx, tall-1-gy))/5, 0, 1)
        rgba = np.empty((tall, width, 4), dtype=np.float32)
        rgba[..., :3], rgba[..., 3] = np.array([.075, .045, .030]), shade
        final = bpy.data.images.new(img.name + " tint", width, tall, alpha=True)
        final.alpha_mode = "CHANNEL_PACKED"
        final.pixels.foreach_set(rgba.ravel())
        final.pack()
        node.image = final
        bpy.data.images.remove(img)
        bsdf = mat.node_tree.nodes.get("Principled BSDF")
        bsdf.inputs["Roughness"].default_value = 1
        bsdf.inputs["Specular IOR Level"].default_value = 0
        mat.node_tree.links.new(node.outputs["Color"], bsdf.inputs["Base Color"])
        mat.node_tree.links.new(node.outputs["Alpha"], bsdf.inputs["Alpha"])
        mat.surface_render_method = "BLENDED"


def export_scene(out, blend_name="Label Man Office.blend", model_name="office.glb"):
    bpy.context.preferences.filepaths.save_version = 0
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 36
    scene.cycles.use_denoising = True
    scene.render.resolution_x, scene.render.resolution_y = WIDTH, HEIGHT
    scene.render.resolution_percentage = 100
    scene.view_settings.view_transform = "AgX"
    scene.view_settings.look = "AgX - Medium High Contrast"
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type == "VIEW_3D":
                area.spaces.active.region_3d.view_perspective = "CAMERA"
    bpy.ops.wm.save_as_mainfile(filepath=str(out / blend_name))

    # Keep the glass material transmissive in Cycles, with a translucent approximation in Godot GL.
    shader = glass.node_tree.nodes.get("Principled BSDF")
    shader.inputs["Transmission Weight"].default_value = 0
    shader.inputs["Alpha"].default_value = .45
    glass.surface_render_method = "BLENDED"
    # Batch static parts of each prop, retaining UVs, material slots and evaluated normals.
    bpy.context.view_layer.update()
    depsgraph = bpy.context.evaluated_depsgraph_get()
    bpy.ops.object.select_all(action="DESELECT")
    # Convert everything, then drop the originals before joining: every join would evaluate all their modifiers again.
    batches, spent = [], []
    for coll in list(scene.collection.children):
        tools = [o for o in coll.objects if o.get("cutter")]
        objects = [o for o in coll.objects if o.type in {"MESH", "CURVE", "FONT"} and o not in tools]
        exports = []
        for obj in objects:
            if obj.name == "Desk apron":  # Godot uses the fitted apron from the drawer asset.
                continue
            evaluated = obj.evaluated_get(depsgraph)
            data = bpy.data.meshes.new_from_object(evaluated, preserve_all_data_layers=True, depsgraph=depsgraph)
            exports.append((bpy.data.objects.new(obj.name, data), obj.matrix_world.copy()))
        batches.append((coll, exports))
        spent += objects + tools
    bpy.data.batch_remove(spent)
    for coll, converted in batches:
        exports = []
        for export, world in converted:
            coll.objects.link(export)
            export.matrix_world = world
            exports.append(export)
        for obj in exports:
            obj.select_set(True)
        if exports:
            bpy.context.view_layer.objects.active = exports[0]
            if len(exports) > 1:
                bpy.ops.object.join()
            exports[0].name = coll.name
            exports[0].select_set(False)
            hinge = coll.objects.get("OfficeDoorHinge")
            if hinge:
                world = exports[0].matrix_world.copy()
                exports[0].parent = hinge
                exports[0].matrix_world = world
    for obj in scene.objects:
        if obj.type in {"MESH", "CAMERA", "EMPTY"}:
            obj.select_set(True)
    bpy.ops.export_scene.gltf(filepath=str(out / model_name), use_selection=True, export_cameras=True,
                             export_lights=False, export_yup=True, export_unused_images=False)


def build(blend_dir, model):
    global scene, camera_pos, forward, right, up
    global walnuts, desk_wood, frame_wood, dark_wood, gunmetal, nickel, brass, tarnished_brass, enamel, enamel_olive
    global rubber, shade_lining, bulb_mat, bakelite, cord_mat, paper, paper_edge, paper_stock
    global leather, edge_leather, thread, vinyl, groove, record_label, ivory, glass, ash_colors, filter_mat
    global floor_tile, rug, ceiling_tile, fiberglass, cork, pin_colors, file_steel, manila, felt, hat_band
    global radiator_paint, milk_glass, daylight_glass, blind_paint, blind_tape, sleeve_stock
    bpy.ops.wm.read_homefile(use_empty=True, use_factory_startup=True)
    rng.seed(61463)
    prop_rng.seed(1960)
    detail_rng.seed(1961)
    scene = bpy.context.scene
    wall_maps = walnut_finish("Quarter-sawn walnut", 1536, 768, 813, "25170e", "60402a")
    desk_maps = walnut_finish("Oiled figured walnut", 1536, 1024, 629, "2f190d", "7d5234", figured=True)
    walnuts = [material(f"Walnut panel {i + 1}", "4c3020", maps=wall_maps) for i in range(3)]
    desk_wood = material("Oiled desk and credenza", "5c3920", maps=desk_maps)
    frame_wood = material("Waxed walnut molding", "56331f", maps=wall_maps)
    dark_wood = material("Dark stained end grain", "36251d", .58)
    leather = material("Worn chestnut leather", "5c321e",
                       maps=leather_finish("Chestnut leather with rubbed edges", "2d150c", "774225", 996, worn=True))
    leather.node_tree.nodes.get("Principled BSDF").inputs["Specular IOR Level"].default_value = .10
    edge_leather = material("Dark dyed leather edge", "3d2218", .43)
    thread = material("Waxed linen stitching", "b8925e", .64)
    gunmetal = material("Brushed dark steel", "555755", metal=.55,
                        maps=hardware_finish("Pitted brushed steel", "313431", "74746a", .43, 72, brush=True, oxidized=True))
    nickel = material("Polished aged nickel", "9a907d", metal=.74,
                      maps=hardware_finish("Brushed nickel", "605c52", "aca897", .255, 58, brush=True))
    brass = material("Warm polished brass", "b58a44", metal=.70,
                     maps=hardware_finish("Burnished brass", "705133", "ca9d54", .29, 85, brush=True, oxidized=True))
    tarnished_brass = material("Oxidized brass", "77634b", metal=.54,
                               maps=hardware_finish("Dark brass patina", "493924", "9e8053", .44, 517, oxidized=True))
    enamel = material("Black-green enamel", "282923", metal=.24,
                      maps=enamel_finish("Black enamel with handling scratches", "1d201c", "33342e", 218, .30, .12))
    shade_lining = material("Ivory shade enamel", "f2dcad", .38)
    lining_bsdf = shade_lining.node_tree.nodes.get("Principled BSDF")
    lining_bsdf.inputs["Emission Color"].default_value = (*color("f2cb7f"), 1)
    lining_bsdf.inputs["Emission Strength"].default_value = .19
    bulb_mat = material("Tungsten bulb glass", "fff0c5", .20)
    lamp_bsdf = bulb_mat.node_tree.nodes.get("Principled BSDF")
    lamp_bsdf.inputs["Emission Color"].default_value = (*color("ffe4a0"), 1)
    lamp_bsdf.inputs["Emission Strength"].default_value = 5.5
    fiberglass = material("Olive fiberglass shell", "556040", maps=fiberglass_finish())
    rubber = material("Black rubber", "26251e", .66)
    enamel_olive = material("Cast olive typewriter enamel", "797952", metal=.18,
                            maps=enamel_finish("Cast olive enamel", "646847", "8b8f69", 324, .38, .6))
    bakelite = material("Honey Bakelite", "b48a54", maps=bakelite_finish())
    cord_mat = material("Golden brown handset cable", "775734", .42)
    paper = material("Cream writing stock", "c3ae89",
                     maps=paper_finish("Cream rag paper", TextureField(512, 512, 819), np.array(color("c3ae89"))))
    paper_edge = material("Aged paper edge", "9c8061", maps=cut_paper_finish())
    paper_stock = [material(f"Paper stock {i + 1}", c, .77) for i, c in enumerate(("b3a27f", "c1a982", "a4916f", "c4b392"))]
    record_label = material("Faded paper record label", "bd9b64", .73)
    vinyl = material("Black shellac", "24221e", .28)
    groove = material("Shellac groove edge", "3c3932", .33)
    ivory = material("Nicotine-aged ivory", "d2bc8f", .41)
    glass = material("Smoked molded glass", "827261",
                     maps=hardware_finish("Scuffed molded glass", "716252", "95826e", .128, 432))
    glass_bsdf = glass.node_tree.nodes.get("Principled BSDF")
    glass_bsdf.inputs["Transmission Weight"].default_value = 1
    glass_bsdf.inputs["IOR"].default_value = 1.50
    ash_colors = [material(f"Ash and charcoal {i + 1}", c, .90) for i, c in enumerate(("5f5a54", "2b2622", "8a847b", "4a4540"))]
    filter_mat = material("Cork cigarette filter", "9a7446",
                          maps=cork_tip_finish())

    floor_tile = material("Marbled vinyl floor tile", "6a6048", maps=tile_floor_finish())
    rug = material("Madder wool rug", "6a2a1f", maps=rug_finish())
    ceiling_tile = material("Acoustic ceiling tile", "d3c8ae", maps=ceiling_tile_finish())
    file_steel = material("Office green steel", "6b7262", metal=.20,
                          maps=painted_steel_finish("Office green enamel", "4f5649", "8a917c", 1955))
    radiator_paint = material("Aluminium-bronze radiator paint", "8d8470", metal=.55,
                              maps=hardware_finish("Radiator bronze paint", "5d5646", "a59a80", .52, 1922, oxidized=True))
    blind_paint = material("Cream enamelled aluminium", "d8cdb0", .36, metal=.25)
    blind_tape = material("Cotton ladder tape", "c9bc9c", .85)
    cork = material("Pressed cork", "8a6240", maps=cork_finish())
    pin_colors = [material(f"Map pin {i + 1}", c, .25) for i, c in enumerate(("a52a22", "e0c34a", "2d5a8c"))]
    manila = material("Manila folder stock", "c8a96a", .80)
    felt = material("Charcoal fur felt", "3f3d39", .92)
    hat_band = material("Black grosgrain", "1a1817", .70)
    milk_glass = material("Milk glass", "f1e8d6", .30)
    milk_bsdf = milk_glass.node_tree.nodes.get("Principled BSDF")
    milk_bsdf.inputs["Emission Color"].default_value = (*color("ffe3b0"), 1)
    milk_bsdf.inputs["Emission Strength"].default_value = 2.4
    daylight_glass = material("Daylit window glass", "e9dcc0", .10)
    day_bsdf = daylight_glass.node_tree.nodes.get("Principled BSDF")
    day_bsdf.inputs["Emission Color"].default_value = (*color("f4e6c8"), 1)
    day_bsdf.inputs["Emission Strength"].default_value = 1.8
    sleeve_stock = [material(f"Sleeve stock {i + 1}", c, .66) for i, c in enumerate(
        ("ad9370", "786348", "c1a580", "433e2a", "967359", "866631", "5b4543", "c3ac86"))]

    group("Menu camera")
    pitch = math.atan((HEIGHT / 2 - 221) / FOCAL)
    yaw = -math.atan((1135 - WIDTH / 2) * math.cos(pitch) / FOCAL)
    camera_pos = Vector((0, 0, 1.245))
    forward = Vector((math.sin(yaw)*math.cos(pitch), math.cos(yaw)*math.cos(pitch), -math.sin(pitch)))
    right = Vector((math.cos(yaw), -math.sin(yaw), 0))
    up = right.cross(forward)
    lens = bpy.data.cameras.new("Office composition")
    lens.lens = FOCAL * 36 / WIDTH
    lens.sensor_fit = "HORIZONTAL"
    lens.clip_start, lens.clip_end = .035, 16
    camera = link(bpy.data.objects.new("Menu camera", lens), "Menu camera")
    camera.location = camera_pos
    camera.rotation_euler = forward.to_track_quat("-Z", "Y").to_euler()
    scene.camera = camera

    room()
    desk_lamp()
    frame()
    records()
    typewriter()
    phone()
    paperwork()
    calendar()
    ashtray()
    desk_details()
    lighting()
    contact_shadows()
    export_scene(blend_dir, model_name=str(model))


if __name__ == "__main__":
    chosen = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    destination = Path(chosen[0]) if chosen else here
    build(destination, destination / "office.glb" if chosen else here.parents[1] / "UI/Office/office.glb")
