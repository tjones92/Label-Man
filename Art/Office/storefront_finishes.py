"""Procedural finishes for the storefront, made once the grey study was settled.

build_storefront calls make() before it imports storefront_models, so the models find
each finish by name. Names the upstairs office already owns are left alone.
"""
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
    return mapped(name, light, finish(name, palette(dark, light, tone), .86 + .10*grit, height, .16))


def kraft(name):
    f = TextureField(512, 512, 811)
    fibre, cloud = f.noise(46, 260), f.noise(6, 8)
    scuffs = f.marks(70, (.006, .045), (.001, .003))
    tone = .55 + .26*(cloud-.5) + .30*(fibre-.5) + .34*scuffs
    # Shoulders darken where cartons have been carried and stacked.
    edge = np.minimum.reduce((f.u, f.v, 1-f.u, 1-f.v))
    tone -= .10*np.exp(-(edge/.035)**2)
    return mapped(name, "a9794e", finish(name, palette("8a6540", "c79f70", tone), .88 + .06*fibre, .4*fibre, .22))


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


def picture(name, file, roughness=.62, glow=0, clear=False):
    """A flat print from make_shop_prints.py. Glow lights it from behind; clear keeps the image's own transparency."""
    mat = material(name, "bca481", roughness)
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    bsdf = nodes["Principled BSDF"]
    texture = nodes.new("ShaderNodeTexImage")
    texture.image = bpy.data.images.load(str(office.here / "prints" / file), check_existing=True)
    texture.image.pack()
    links.new(texture.outputs["Color"], bsdf.inputs["Base Color"])
    if glow:
        links.new(texture.outputs["Color"], bsdf.inputs["Emission Color"])
        bsdf.inputs["Emission Strength"].default_value = glow
    if clear:
        links.new(texture.outputs["Alpha"], bsdf.inputs["Alpha"])
        mat.surface_render_method = 'BLENDED'
    return mat


def street_reflection():
    """Plate glass seen in daylight: pale sky at the top, our own side of the street lower down, and clear between."""
    w = h = 256
    f = TextureField(w, h, 61)
    roofs = .46 + .16*(np.floor(f.noise(9, 1)*5)/5)
    sky = np.clip((f.v-roofs)/.05, 0, 1)
    slant = f.u + .5*f.v
    glare = np.exp(-((slant-.45)/.09)**2) + .6*np.exp(-((slant-1.05)/.05)**2)
    alpha = .10 + .24*sky + .16*glare
    rgba = np.empty((h, w, 4), dtype=np.float32)
    tone = sky[..., None]*np.array([.80, .87, .93]) + (1-sky[..., None])*np.array([.30, .32, .33])
    rgba[..., :3], rgba[..., 3] = tone, np.clip(alpha, 0, .5)
    img = bpy.data.images.new("Street reflection", w, h, alpha=True)
    img.pixels.foreach_set(rgba.ravel())
    img.pack()
    mat = material("Street reflection", "b8d0d2", .08)
    texture = mat.node_tree.nodes.new("ShaderNodeTexImage")
    texture.image = img
    bsdf = mat.node_tree.nodes["Principled BSDF"]
    mat.node_tree.links.new(texture.outputs["Color"], bsdf.inputs["Base Color"])
    mat.node_tree.links.new(texture.outputs["Alpha"], bsdf.inputs["Alpha"])
    mat.surface_render_method = 'BLENDED'


def gilt():
    """A gold-plated master: fine grooves, with the light drawn out into bright wedges as on any disc."""
    f = TextureField(768, 768, 1959)
    x, y = f.u-.5, f.v-.5
    r, a = np.hypot(x, y)*2, np.arctan2(y, x)
    sheen = np.abs(np.cos(a-.9))**14 + .55*np.abs(np.cos(a+.35))**26
    groove = .5+.5*np.sin(r*330+.4*np.sin(r*41))
    bands = sum(np.exp(-((r-at)/.006)**2) for at in (.46, .58, .69, .80, .90))
    tone = .34 + .40*sheen + .10*(groove-.5) + .22*bands + .08*(f.noise(6, 6)-.5)
    rgb = palette("6b4413", "f0c869", tone)
    mapped("Gold-plated disc", "d9a63e", finish(name="Gold-plated disc", rgb=rgb, roughness=.34-.10*sheen+.1*bands, height=.12*groove, relief_scale=.5), metal=.45)


def asphalt():
    """One bay of road, curb to curb: wheel tracks, an oil line down each parking lane, tar seams and patches."""
    f = TextureField(1024, 1024, 71)
    stone, cloud = f.noise(420, 420), f.noise(5, 9)
    tone = .50 + .26*(stone-.5) + .30*(cloud-.5)
    for centre, width, depth in ((.09, .035, -.22), (.91, .035, -.22), (.27, .030, .14), (.39, .030, .14), (.61, .030, .14), (.73, .030, .14)):
        tone += depth*np.exp(-((f.v-centre)/width)**2)*(.6+.4*f.noise(12, 3))
    seams = np.zeros_like(f.u)
    for k, (at, along) in enumerate(((.18, True), (.62, True), (.333, False), (.80, False))):
        wander = .010*(f.noise(9, 9)-.5)
        d = (f.u if along else f.v) - at - wander
        seams = np.maximum(seams, np.exp(-(d/.0016)**2))
    patch = ((np.abs(f.u-.42) < .09) & (np.abs(f.v-.30) < .045)) | ((np.abs(f.u-.80) < .06) & (np.abs(f.v-.68) < .06))
    tone = np.where(patch, tone-.24, tone) - .5*seams
    return mapped("Asphalt", "6b6965", finish("Patched asphalt", palette("232428", "5d5c59", tone), .90+.06*stone, stone, .5))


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
        "Satin extruded aluminium", "9b9b95", "aeaea6", .40, 4471, brush=True), metal=.62)
    brickwork("Tenement", "6d3a2a", "a8674a", "b3a894", 1913)
    brickwork("Buff brick", "8d744f", "c3a878", "c9bfa8", 1927)
    brickwork("Umber brick", "54382c", "8a6650", "a39a88", 1931)
    asphalt()
    aggregate("Sidewalk", "65615a", "938e83", 72, grain=120)
    aggregate("Weathered limestone", "857c6a", "beb5a0", 73, grain=90)
    street_reflection()
    flat("Petrol lacquer", "3f6870", .22, .35)
    flat("Porcelain lacquer", "d6d1bd", .22, .25)
    flat("Sage lacquer", "a3ab94", .22, .30)
    flat("Oxblood lacquer", "722c25", .28, .18)
    flat("Midnight lacquer", "1d2430", .20, .35)
    flat("Bright chrome", "c9cbca", .16, .85)
    flat("Wheel arch", "15151a", .85)
    flat("Whitewall", "d9d5c8", .70)
    flat("Car glass", "2b373d", .06, .10)
    flat("Headlamp glass", "e8e6da", .12)
    flat("Tail lamp red", "8e1f1a", .18)
    flat("Plate yellow", "c9a23c", .45)
    flat("Black ironwork", "24262a", .60, .3)
    flat("Postal blue", "2c4a78", .35)
    flat("Traffic paint", "c9c5b6", .80)
    flat("Traffic yellow", "c99a34", .80)
    flat("Awning canvas", "e2d9c2", .92)
    flat("Nylon stocking", "a87d62", .50)
    picture("Shop signs", "shop_signs.png", .45)
    picture("Lit shop window", "shop_windows.png", .60, glow=.55)
    picture("Sash window print", "sash_windows.png", .18)
    picture("Handbills", "handbills.png", .84)
    picture("Album covers", "album_covers.png", .34)
    picture("Carton labels", "carton_labels.png", .78)
    picture("Window lettering", "window_lettering.png", .38, clear=True)
    mapped("Teak lamp column", "8a5630", office.walnut_finish("Oiled teak", 512, 256, 77, "4a2a17", "96603a"))
    gilt()
    # Passers-by
    for name, tone, rough in (
            ("Charcoal suiting", "3c3d40", .92), ("Brown tweed", "6e5a45", .95), ("Camel coating", "a68358", .93),
            ("Navy serge", "28344a", .90), ("Stone gabardine", "a39a86", .90), ("Rose wool", "94545a", .94),
            ("Shirt cotton", "d9d4c6", .80), ("Shoe leather", "241a14", .40), ("Complexion fair", "c99a7c", .65),
            ("Complexion olive", "a97550", .65), ("Complexion deep", "65432f", .65), ("Hair brown", "3a261a", .55),
            ("Hair black", "17130f", .50), ("Hair auburn", "6b351d", .55)):
        flat(name, tone, rough)
