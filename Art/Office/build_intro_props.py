"""Model what only the opening shows: the revolver and the hand that takes it, the drawer's inside, the lawyer's letter, the
hall side of the office door, and what New Year's Eve left behind in the room.

Usage, from the repo root: blender -b --factory-startup -P Art/Office/build_intro_props.py [-- <output-directory>]
With no output directory it writes Art/Office/Intro Props.blend and UI/Office/intro_props.glb.
UI/Office/OfficeIntro.cs places every "Intro..." node; the rest stands where it is modelled, in the office's own coordinates.
Printed matter comes from make_intro_prints.py. Kept apart from office.glb so the desk never carries it.
"""
import math
from pathlib import Path
from random import Random
import sys

import bpy
import numpy as np
import openvdb
from mathutils import Matrix, Vector

here = Path(__file__).resolve().parent
sys.path.insert(0, str(here))
import build_office as office
from build_office import (box, card, cyl, ellipsoid, enamel_finish, finish, group, hardware_finish, lathe, link, loft, material, mesh,
                          palette, superellipse, tube, TextureField, walnut_finish)
from make_intro_prints import AREAS, SIZE, TALL
from street_people import Wander, chain, cone, smax, smin

rng = Random(1231)
WALL = office.WALL
DRAWER = Vector((.88, .268, .6515))         # OfficeIntro.DrawerFront
HINGE = Vector((-2.278, WALL-.04, 0))       # OfficeDoorHinge in office.glb
DOOR_WIDTH = 1.084


def area(name, inset=0):
    x, y, w, h = AREAS[name]
    return (x+inset)/SIZE, (y+inset)/TALL, (x+w-inset)/SIZE, (y+h-inset)/TALL


def node(name, position=(0, 0, 0)):
    """One movable piece: its parts are modelled about its own origin and joined under this name."""
    group(name)
    anchors[name] = Vector(position)


def simple(name, rgb, roughness=.5, metal=0, alpha=1):
    mat = material(name, rgb, roughness, metal)
    if alpha < 1:
        mat.node_tree.nodes["Principled BSDF"].inputs["Alpha"].default_value = alpha
        mat.surface_render_method = "BLENDED"
    return mat


def cut(name, outline, width, mat, x=0, radius=.0009):
    """A plate cut to a side-on outline of (y, z) in millimetres."""
    n = len(outline)
    verts = [(x+s*width/2, y/1000, z/1000) for s in (-1, 1) for y, z in outline]
    faces = [tuple(range(n)), tuple(reversed(range(n, 2*n)))]
    faces += [(i, i+n, (i+1) % n+n, (i+1) % n) for i in range(n)]
    obj = mesh(name, verts, faces, mat)
    obj.data.validate()
    bpy.context.view_layer.objects.active = obj
    import bmesh
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4], ngon_method="EAR_CLIP")
    bm.to_mesh(obj.data)
    bm.free()
    office.box_uv(obj, .06)
    office.bevel(obj, radius, 2)
    obj.modifiers["Soft edges"].limit_method = "ANGLE"
    return obj


# ---- The revolver ------------------------------------------------------------
# A worn .38 with a four-inch barrel. Muzzle +Y, up +Z, in metres; Godot sees the muzzle along -Z.
BORE, AXIS = .0185, .0065


def checkered_walnut():
    field = TextureField(512, 512, 38)
    a, b = field.u*46+field.v*30, field.u*46-field.v*30
    points = np.minimum(np.abs(a % 1-.5), np.abs(b % 1-.5))*2
    grain = field.noise(9, 70)
    rubbed = field.noise(5, 6)
    tone = .30+.34*grain+.22*np.clip(points*2.4, 0, 1)*rubbed-.26*(points < .16)
    return finish("Checkered walnut grips", palette("22120a", "704325", tone), .50-.12*rubbed, .50*np.clip(points*2.2, 0, 1), .6)


def revolver():
    steel = material("Worn gun bluing", "30343d", metal=.55,
                     maps=hardware_finish("Worn gun bluing", "23262e", "6b6f77", .30, 38, brush=True))
    bright = simple("Case-hardened steel", "77736c", .34, .6)
    wood = material("Checkered walnut grips", "4a2b19", maps=checkered_walnut())
    dark = simple("Bore shadow", "050505", .9)
    lead = simple("Cast lead", "6c6b6a", .55, .3)

    node("IntroRevolver")
    cut("Frame", ((38, 26.4), (38, 31), (-3, 31.4), (-7, 30), (-9, 24), (-13, 21), (-21, 17), (-28, 10), (-31, 3), (-30, -3), (-22, -10),
                  (-14, -20), (-6, -19.4), (38, -18.6), (38, -12.8), (-2.4, -12.8), (-2.4, 26.4)), .0136, steel)
    cut("Frame front", ((37.5, -18.6), (37.5, 31), (47, 30), (50, 27), (50, 6), (47, -6), (43, -18)), .0136, steel)
    lathe("Recoil shield", (0, -.0082, AXIS), [(.0001, 0), (.0135, 0), (.0168, .0025), (.0170, .0056), (.0001, .0056)], steel, 40, axis=(0, 1, 0))
    lathe("Barrel", (0, 0, BORE), [(.0098, .046), (.0098, .051), (.0089, .054), (.0082, .100), (.0079, .146), (.0070, .1482), (.0052, .1484),
                                   (.0046, .1470), (.0046, .130)], steel, 40, axis=(0, 1, 0))
    lathe("Bore", (0, 0, BORE), [(.0046, .1465), (.0001, .1300)], dark, 24, axis=(0, 1, 0))
    cut("Barrel rib", ((46, 25.5), (46, 29.6), (132, 27.4), (132, 25)), .0044, steel, radius=.0004)
    cut("Front sight", ((117, 26), (121, 30.6), (127, 33.6), (133, 33), (134.5, 26)), .0028, steel, radius=.0004)
    for x in (-.0036, .0036):
        cut("Rear sight", ((-6, 30), (-6, 33.4), (1, 33), (4, 30)), .0030, steel, x, .0004)
    cyl("Ejector rod", (0, .048, AXIS), (0, .101, AXIS), .0026, bright, sides=20)
    office.ribbed_knob("Ejector knob", (0, .093, AXIS), (0, .102, AXIS), .0036, bright, 14)
    cut("Barrel lug", ((102, 2.4), (102, 14), (114, 13), (110, 4)), .0050, steel, radius=.0008)
    guard = tube("Trigger guard", [(0, y/1000, z/1000) for y, z in office.smooth_rows(
        ((41, -17), (40, -28), (34, -38), (24, -42.4), (13, -40), (6, -32), (0, -22), (-5, -17)), 6)], .0021, steel)
    guard.scale.x = 1.9
    trigger = tube("Trigger", [(0, y/1000, z/1000) for y, z in office.smooth_rows(((13, -14), (15, -22), (17, -29), (22, -35)), 6)], .0021, bright)
    trigger.scale.x = 1.6
    rings = []
    for y, z, deep, thick in office.smooth_rows(((-15, 3, 21, 15), (-18, -7, 25, 21), (-22.5, -20, 27.5, 27), (-28, -38, 28, 29.5),
                                                (-34, -56, 31, 31), (-40, -72, 35, 31.5), (-42.5, -79, 35, 29), (-43, -81, 31, 24)), 4):
        # The butt is raked back, so every section leans with it.
        rings.append([Vector((a/1000, (y+b*.945)/1000, (z+b*.327)/1000)) for a, b in superellipse(thick/2, deep/2, 2.7, 40)])
    loft("Walnut grips", rings, wood, .075)
    cut("Backstrap", ((-29, 4), (-33.5, -6), (-38, -22), (-44, -40), (-51.5, -58), (-59.5, -76), (-61, -84), (-29, -80), (-26, -76), (-48, -76),
                      (-41, -58), (-34, -40), (-28, -20), (-20, -4)), .0088, steel, radius=.0006)
    for x in (-1, 1):
        cyl("Grip medallion", (x*.0125, -.0262, -.0330), (x*.0150, -.0262, -.0330), .0045, office.brass, sides=24)
        cyl("Side plate screw", (x*.0062, .030, -.0156), (x*.0074, .030, -.0156), .0022, bright, sides=16)
    box("Cylinder latch", (-.0088, -.013, .0120), (.0040, .011, .0070), steel, .0015)

    node("IntroCylinder", (0, 0, AXIS))
    sides, rows, faces = 120, [], []
    for y, radius, flute in ((-.0024, .0165, 0), (-.0015, .0180, 0), (.0006, .0184, 0), (.0125, .0184, 0), (.0150, .0184, .3), (.0180, .0184, .8),
                             (.0230, .0184, 1), (.0355, .0184, 1), (.0369, .0176, 1), (.0372, .0100, 0), (.0372, .0001, 0)):
        rows.append([Vector((r*math.cos(t), y, r*math.sin(t))) for i in range(sides) for t in (i*math.tau/sides,)
                     for r in (radius-flute*.0036*math.exp(-(((t+math.pi/2) % (math.tau/6)-math.pi/6)/.21)**4),)])
    loft("Fluted cylinder", [list(reversed(r)) for r in rows], steel, .06)
    for i in range(6):
        t = math.pi/2+i*math.tau/6
        at = Vector((.0121*math.cos(t), .0374, .0121*math.sin(t)))
        cyl("Chamber", at, at+Vector((0, .0002, 0)), .0050, dark, sides=20)
        ellipsoid("Bullet", at, (.0043, .0012, .0043), lead)
        out = Vector((math.cos(t+.5), 0, math.sin(t+.5)))
        cyl("Stop notch", out*.0170+Vector((0, .005, 0)), out*.01848+Vector((0, .005, 0)), .0017, dark, sides=12)

    node("IntroHammer", (0, -.0095, .0060))
    cut("Hammer", tuple((y+9.5, z-6) for y, z in ((-3.5, 8), (-3.5, 25), (-5, 30), (-9, 32.6), (-14, 34.4), (-20, 37.6), (-23.6, 37.8), (-22, 34.6),
                                                  (-17, 31), (-13.5, 27), (-12.5, 18), (-12.5, 8))), .0062, bright, radius=.0007)
    for i in range(5):
        box("Spur serration", (0, (-19-i*.8+9.5)/1000, (37.5-6-i*.04)/1000), (.0060, .0003, .0008), dark, 0)


# ---- The hand ----------------------------------------------------------------

GRIP = Vector((0, -.35, -1)).normalized()     # down the butt
FINGERS = {     # height on the butt, thickness, reach
    "middle": (-.0345, 1.00, 1.00), "ring": (-.0525, .97, 1.00), "little": (-.0692, .86, .90)}


def finger_points(z, fat, reach):
    y = -.017+.35*(z+.002)
    return [(.0285, y-.021, z+.001, .0112*fat), (.0275, y+.021*reach, z, .0099*fat), (.0010, y+.0290*reach, z-.0005, .0090*fat),
            (-.0205, y+.0130*reach, z-.0010, .0076*fat)]


INDEX = [(.0285, -.0330, -.0135, .0114), (.0262, .0050, -.0150, .0099), (.0185, .0300, -.0125, .0087), (.0135, .0500, -.0095, .0073)]
THUMB = [(-.0030, -.0720, -.0170, .0165), (-.0185, -.0420, -.0070, .0128), (-.0215, -.0150, -.0010, .0104), (-.0190, .0085, .0020, .0086)]


def hand_field(p):
    d = cone(p, (.009, -.150, -.052), (.010, -.100, -.034), .0290, .0262, .82)
    palm = chain(p, [(.0115, -.098, -.031, .0240), (.0215, -.055, -.018, .0170), (.0270, -.032, -.014, .0128)], .012)
    for z, _, _ in FINGERS.values():
        y = -.017+.35*(z+.002)
        palm = smin(palm, chain(p, [(.0115, -.098, -.036, .0230), (.0225, y-.040, z*.86, .0150), (.0275, y-.021, z, .0122)], .012), .010)
    d = smin(d, palm, .016)
    d = smin(d, chain(p, THUMB[:2], .01), .016)
    d = smin(d, cone(p, (.0060, -.0600, -.0060), (-.0060, -.0500, -.0060), .0138, .0122), .014)      # the web of the thumb
    d = smin(d, cone(p, (.0020, -.0900, -.0560), (.0120, -.0600, -.0640), .0150, .0140), .016)       # the heel of the palm
    fingers = chain(p, INDEX, .004)
    for z, fat, reach in FINGERS.values():
        fingers = smin(fingers, chain(p, finger_points(z, fat, reach), .004), .0022)
    d = smin(d, fingers, .0065)
    d = smin(d, chain(p, THUMB[1:], .004), .006)
    # Knuckles stand out, joints crease, tendons run back from them.
    x = p[0]
    for points in [INDEX]+[finger_points(*f) for f in FINGERS.values()]:
        a, b = points[0], points[1]
        d = d-.0016*np.exp(-(((x-a[0]-.007)**2+(p[1]-a[1])**2+(p[2]-a[2])**2)/.0062**2))
        for shift in (-.0021, .0021):
            d = d+.00050*np.exp(-((p[1]-b[1]-shift)/.0013)**2)*np.exp(-((x-b[0]-.008)**2+(p[2]-b[2])**2)/.0075**2)
        run = np.clip((a[1]-p[1])/.05, 0, 1)
        d = d-.0009*np.exp(-((p[2]-(a[2]*(1-run)-.034*run))/.0026)**2)*np.exp(-((x-.034)/.012)**2)*4*run*(1-run)
    return d+.00022*skin_wander(p, 260)+.0004*skin_wander(p, 75)


skin_wander = Wander(60)
# The nail of a finger: centre on the back of the last joint, the way it faces, and the way it points.
NAILS = (((.0195, .0475, -.0085), (.90, .22, .36), (-.22, .96, .14)), ((-.0245, .0080, .0070), (-.62, -.05, .78), (.10, .99, .10)))


def nail_mask(p, scale=1):
    total = 0
    for centre, face, along in NAILS:
        face, along = Vector(face).normalized(), Vector(along).normalized()
        across = face.cross(along)
        q = [a-b for a, b in zip(p, centre)]
        u, v, w = (sum(a*b for a, b in zip(q, axis)) for axis in (along, across, face))
        e = ((np.abs(u)/(.0062*scale))**3+(np.abs(v)/(.0046*scale))**3)
        total = total+np.exp(-e**2)*(np.abs(w) < .006)
    return np.clip(total, 0, 1)


def turn(points, pivot, axis, angle):
    m = np.array(Matrix.Rotation(angle, 3, Vector(axis)))
    return (points-pivot) @ m.T+pivot


def bend(co, chains, soft=.0026):
    """Pose fingers about their joints. chains: [(points, [(axis, degrees) for each joint after the palm])]"""
    q = (co[:, 0], co[:, 1], co[:, 2])
    distance, bones = [hand_core(q)], [None]
    for points, joints in chains:
        for i in range(len(joints)):
            distance.append(cone(q, points[i][:3], points[i+1][:3], points[i][3], points[i+1][3]))
            bones.append((points, joints, i))
    distance = np.array(distance)
    weight = np.exp(-(distance-distance.min(0))/soft)
    weight /= weight.sum(0)
    posed = co*weight[0][:, None]
    for w, (points, joints, last) in zip(weight[1:], bones[1:]):
        moved = co.copy()
        for i in range(last, -1, -1):      # the outer joints first, about their resting places
            axis, degrees = joints[i]
            moved = turn(moved, np.array(points[i][:3]), axis, math.radians(degrees))
        posed += moved*w[:, None]
    return posed


def hand_core(p):
    d = cone(p, (.009, -.150, -.052), (.010, -.100, -.034), .029, .0262, .82)
    d = np.minimum(d, cone(p, (.0115, -.098, -.031), (.0265, -.040, -.018), .024, .014))
    d = np.minimum(d, cone(p, (.0115, -.098, -.040), (.0245, -.070, -.062), .023, .014))
    return np.minimum(d, cone(p, THUMB[0][:3], THUMB[1][:3], .0165, .0100))


def hand():
    node("IntroHand")
    low, high, voxel = np.array((-.050, -.150, -.105)), np.array((.060, .068, .034)), .00125
    count = np.ceil((high-low)/voxel).astype(int)+1
    axes = [(low[k]+voxel*np.arange(count[k])).astype(np.float32) for k in range(3)]
    p = (axes[0][:, None, None], axes[1][None, :, None], axes[2][None, None, :])
    values = np.maximum(hand_field(p)-.00035*nail_mask(p), -(p[1]+.146)).astype(np.float32)
    grid = openvdb.FloatGrid(1.0)
    grid.copyFromArray(values.copy(order="C"))
    points, quads = grid.convertToQuads(0.0)
    data = bpy.data.meshes.new("Hand")
    data.from_pydata((points*voxel+low).tolist(), [], quads.tolist())
    obj = link(bpy.data.objects.new("Hand", data), "Hand")
    thin = obj.modifiers.new("Thin", "DECIMATE")
    thin.ratio = min(1, 11000/(len(quads)*2))
    thin.use_collapse_triangulate = True
    thinned = bpy.data.meshes.new_from_object(obj.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    obj.modifiers.clear()
    obj.data = thinned
    for name in [a.name for a in thinned.attributes if a.name not in ("position", ".corner_vert", ".corner_edge", ".edge_verts", "sharp_face")]:
        thinned.attributes.remove(thinned.attributes[name])
    thinned.polygons.foreach_set("use_smooth", [True]*len(thinned.polygons))
    co = np.empty(len(thinned.vertices)*3)
    thinned.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)
    q = (co[:, 0], co[:, 1], co[:, 2])
    # Blood in the knuckles and tips, a little more shadow between the fingers, pale nails.
    red = np.zeros(len(co))
    for points in [INDEX, THUMB]+[finger_points(*f) for f in FINGERS.values()]:
        for i, wide in ((0, .012), (1, .009), (3, .012)):
            red += np.exp(-((co-np.array(points[i][:3]))**2).sum(1)/wide**2)
    red = np.clip(red, 0, 1)[:, None]
    crease = np.clip((hand_field(tuple(c+n*.0035 for c, n in zip(q, normals(thinned))))-.0010)/.0025, 0, 1)[:, None]
    rgb = np.array((.50, .295, .190))*(1-red*np.array((.03, .24, .27)))*(1+.075*skin_wander(q, 90)[:, None])
    rgb = rgb*(.60+.40*crease)
    nails = nail_mask(q, .93)[:, None]
    rgb = rgb*(1-nails)+np.array((.62, .40, .31))*nails
    rgb = np.clip(rgb, 0, 1)
    shade = thinned.color_attributes.new("Color", "FLOAT_COLOR", "POINT")
    shade.data.foreach_set("color", np.column_stack((np.where(rgb <= .0031308, rgb*12.92, 1.055*rgb**(1/2.4)-.055), np.ones(len(rgb)))).ravel())
    thinned.color_attributes.active_color = shade
    skin = bpy.data.materials.new("Hand skin")
    skin.use_nodes = True
    bsdf = skin.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Roughness"].default_value = .56
    colour, decode = skin.node_tree.nodes.new("ShaderNodeVertexColor"), skin.node_tree.nodes.new("ShaderNodeGamma")
    colour.layer_name, decode.inputs["Gamma"].default_value = "Color", 2.2
    skin.node_tree.links.new(colour.outputs["Color"], decode.inputs["Color"])
    skin.node_tree.links.new(decode.outputs["Color"], bsdf.inputs["Base Color"])
    thinned.materials.append(skin)
    obj.shape_key_add(name="Grip", from_mix=False)
    around = -GRIP      # unrolling the fingers turns them clockwise about the butt, seen from above
    opened = [(finger_points(*f), [(around, -34-4*i), (around, -40), (around, -26)]) for i, f in enumerate(FINGERS.values())]
    opened += [(INDEX, [(around, -12), (around, -6), (around, 0)]), (THUMB[1:], [(around, 34), (around, 10)])]
    # The thumb goes up the outside of the frame and folds over the spur.
    reach = Vector((-.0030, .0130, .0500)).normalized()
    lay = (Vector(THUMB[3][:3])-Vector(THUMB[1][:3])).normalized()
    swing = lay.rotation_difference(reach)
    still = [(points, [(around, 0)]*3) for points in [INDEX]+[finger_points(*f) for f in FINGERS.values()]]      # so they keep their own skin
    for name, chains in (("Open", opened), ("Thumb", still+[(THUMB[1:], [(swing.axis, math.degrees(swing.angle)), (swing.inverted() @ Vector((0, 1, 0)), 26)])])):
        key = obj.shape_key_add(name=name, from_mix=False)
        key.data.foreach_set("co", bend(co, chains, .0036 if name == "Thumb" else .0026).ravel())


def normals(data):
    n = np.empty(len(data.vertices)*3)
    data.vertices.foreach_get("normal", n)
    return n.reshape(-1, 3).T


def sleeve():
    """A dress shirt that has been slept in. The cuff's edge is at the origin and the forearm runs up +Z."""
    node("IntroSleeve")
    field = TextureField(512, 512, 60)
    weave = .5+.25*np.sin(field.u*math.tau*128)+.25*np.sin(field.v*math.tau*128)
    cotton = material("Slept-in cotton shirting", "cfc8b8", maps=finish("Slept-in cotton shirting", palette("b3ac9b", "ded8c9",
                      .62+.10*(field.noise(7, 9)-.5)+.10*weave), .88+.05*field.noise(20, 20), .10*weave, .35))
    wander, sides = Wander(3), 72

    def ring(z, wide, tall, folds=0, shift=0.):
        out = []
        for i in range(sides):
            t = i*math.tau/sides
            c, s = math.cos(t), math.sin(t)
            crumple = folds*(.0013*math.sin(z*118+3.1*math.sin(t+.6)+1.9*math.sin(2*t)+9*z)+.0034*float(wander((c*.05, s*.05, z*.9), 52)))
            out.append(Vector(((wide+crumple)*c+shift, (tall+crumple)*s, z)))
        return out
    cuff = [ring(z, w, w*.90) for z, w in ((.050, .0325), (.006, .0330), (.0012, .0338), (0, .0350), (.0012, .0362), (.006, .0367), (.030, .0372),
                                            (.058, .0374), (.0605, .0366), (.0610, .0352))]
    loft("Barrel cuff", cuff, cotton, .10)
    body = [ring(.0600, .0350, .0318), ring(.0625, .0372, .0338, .2)]
    for i in range(64):
        z = .066+i*.0100
        body.append(ring(z, .0385+.0135*(1-math.exp(-i/5)), .0350+.0125*(1-math.exp(-i/5)), min(1, .3+i/6)))
    loft("Sleeve", body, cotton, .10)
    for z in (.0055, .0545):
        tube("Cuff stitching", [v+Vector((v.x, v.y, 0)).normalized()*.0003 for v in ring(z, .0370, .0333)+[ring(z, .0370, .0333)[0]]], .00035, office.thread)
    # The cuff laps over on the outside, with one button.
    lap = [Vector((.0377*math.cos(t), .0340*math.sin(t), z)) for z in (.001, .0605) for t in np.linspace(1.15, 1.25, 4)]
    mesh("Cuff lap", lap, [(i, i+1, i+5, i+4) for i in range(3)], cotton)
    t = .98
    out = Vector((math.cos(t), math.sin(t)*.9, 0)).normalized()
    at = Vector((.0372*math.cos(t), .0335*math.sin(t), .030))
    lathe("Shell button", at, [(.0001, .0004), (.0042, .0004), (.0056, .0010), (.0056, .0022), (.0046, .0026), (.0040, .0019), (.0001, .0019)],
          office.ivory, 28, axis=out)


# ---- The drawer --------------------------------------------------------------

def drawer():
    node("IntroDrawerBox")
    oak = material("Drawer oak", "70532f", maps=walnut_finish("Quartered drawer oak", 512, 512, 77, "3a2816", "77592f"))
    pins = simple("Oak end grain", "4a3420", .8)
    field = TextureField(512, 512, 19)
    vein = np.clip(1-np.abs(np.sin(math.tau*(3*field.u+1.3*field.noise(6, 6)+.6*field.noise(17, 17))))*3.2, 0, 1)
    lining = material("Marbled drawer paper", "4a5a4c", maps=finish("Marbled drawer paper", palette("2d3a31", "7d7c5e",
                      .30+.24*field.noise(9, 9)+.55*vein), .82+.05*vein, .04*vein, .2))
    wide, deep, tall, middle = .388, .405, .126, -.008
    for x in (-1, 1):
        box("Drawer side", (x*(wide/2-.006), .012+deep/2, middle), (.012, deep, tall), oak, .0015, grain=(1, 2), grain_scale=(.42, .20))
        for i in range(4):      # half-blind dovetails, where the side meets the front
            z = middle-tall/2+.017+i*.0307
            tail = [(x*(wide/2+.0003), y, z+dz) for y, dz in ((.0125, .0105), (.0125, -.0105), (.030, -.0068), (.030, .0068))]
            mesh("Dovetail", tail, [(0, 1, 2, 3) if x > 0 else (3, 2, 1, 0)], pins)
    box("Drawer back", (0, .012+deep-.006, middle), (wide-.02, .012, tall-.008), oak, .0015, grain=(0, 2), grain_scale=(.42, .20))
    box("Drawer lip", (0, .017, middle), (wide-.02, .010, tall-.004), oak, .001, grain=(0, 2), grain_scale=(.42, .20))
    box("Drawer bottom", (0, .012+deep/2, -.0665), (wide-.018, deep-.01, .008), oak, 0)
    sheet = -.0620
    mesh("Lining paper", [(-.181, .023, sheet), (.181, .023, sheet), (.181, .404, sheet+.002), (-.181, .404, sheet)], [(0, 1, 2, 3)], lining,
         [(0, 0), (1.2, 0), (1.2, 1.3), (0, 1.3)])

    # A handkerchief the gun has lain on, long enough to take the oil.
    linen = simple("Oily handkerchief", "8f8670", .92)
    wander, n = Wander(5), 26
    spread = Matrix.Rotation(.35, 3, "Z")
    verts = []
    for j in range(n):
        for i in range(n):
            u, v = i/(n-1)-.5, j/(n-1)-.5
            edge = max(abs(u), abs(v))*2
            lift = .0012+.0036*max(0, float(wander((u, v, 0), 13)))+.0045*max(0, edge-.78)*(1+float(wander((v, u, 1), 9)))
            verts.append(spread @ Vector((u*.185+.006*float(wander((u, v, 2), 6)), v*.20, 0))+Vector((.025, .150, sheet+max(.0008, lift))))
    cloth = mesh("Handkerchief", verts, [(j*n+i, j*n+i+1, j*n+n+i+1, j*n+n+i) for j in range(n-1) for i in range(n-1)], linen)
    cloth.data.polygons.foreach_set("use_smooth", [True]*len(cloth.data.polygons))

    def lay(name, piece, at, size, angle, thick=.0008):
        w, h = size
        m = Matrix.Rotation(angle, 3, "Z")
        corners = [Vector(at)+m @ Vector((x*w/2, y*h/2, 0)) for x, y in ((-1, 1), (1, 1), (1, -1), (-1, -1))]
        base = office.panel(name, corners, thick, office.paper_edge, office.paper_edge)
        card(name+" face", corners, prints, area(piece, 3), lift=.0002, cuts=4)
        return base
    for i, (x, y, a) in enumerate(((-.108, .295, .10), (-.101, .287, -.06), (-.112, .283, .18))):
        lay("Index card", "index_card" if i == 2 else "back", (x, y, sheet+.0014+i*.0011), (.127, .076), a)
    tin = Vector((-.118, .085, sheet+.0065))
    box("Aspirin tin", tin, (.052, .036, .011), simple("Yellow tin", "b8923c", .35, .3), .004, angle=.32)
    lay("Aspirin lid", "aspirin", tin+Vector((0, 0, .0062)), (.045, .030), .32)
    for i in range(2):
        lathe("Aspirin", (-.071+i*.014, .066-i*.010, sheet+.0008), [(.0001, 0), (.0050, 0), (.0056, .0008), (.0056, .0030), (.0045, .0040), (.0001, .0043)],
              simple("Chalk white", "e4dfd2", .85) if i == 0 else bpy.data.materials["Chalk white"], 24)
    lay("Matchbook", "matchbook", (.142, .068, sheet+.0052), (.038, .048), -.5, .0045)
    yellow, ferrule = simple("Yellow pencil paint", "c08d2c", .38), office.nickel
    for (x, y, a, long) in ((.146, .270, 1.42, .150), (.118, .322, .25, .092)):
        along = Vector((math.cos(a), math.sin(a), 0))
        at = Vector((x, y, sheet+.0042))
        tip, end = at-along*long/2, at+along*long/2
        cyl("Pencil", tip, end, .0036, yellow, sides=6)
        cyl("Pencil point", tip, tip-along*.014, .0035, office.paper_edge, r2=.0006, sides=12)
        cyl("Pencil lead", tip-along*.0115, tip-along*.0150, .0008, office.rubber, r2=.0002, sides=8)
        cyl("Pencil ferrule", end, end+along*.011, .0040, ferrule, sides=16)
        cyl("Eraser", end+along*.011, end+along*.017, .0036, simple("Pink rubber", "a5605a", .8) if long > .1 else bpy.data.materials["Pink rubber"], sides=16)
    ring_at = Vector((.128, .165, sheet+.0022))
    tube("Key ring", [ring_at+Vector((.013*math.cos(t), .013*math.sin(t), 0)) for t in np.linspace(0, math.tau, 40)], .0009, office.nickel)
    for a, metal in ((-.4, office.brass), (.25, office.nickel), (.9, office.tarnished_brass)):
        m = Matrix.Rotation(a, 3, "Z")
        head = ring_at+m @ Vector((.024, 0, .0004))
        cyl("Key bow", head, head+Vector((0, 0, .0020)), .0100, metal, sides=24)
        box("Key blade", head+m @ Vector((.025, 0, .0010)), (.034, .0062, .0018), metal, .0004, angle=a)
        for i in range(3):
            box("Key bit", head+m @ Vector((.022+i*.006, -.0040, .0010)), (.0034, .0040+.001*(i % 2), .0016), metal, 0, angle=a)


# ---- The letter --------------------------------------------------------------

def letter():
    node("IntroLetter")
    wide, tall, across, down = .216, .279, 8, 30
    verts, uv = [], []
    x0, y0, x1, y1 = area("letter", 2)
    for j in range(down+1):
        v = j/down
        # Three panels, still remembering the folds.
        height = .0105*max(0, 1-3*v)**1.5+.0020*math.sin(min(1, max(0, 3*v-1))*math.pi)+.0080*max(0, 3*v-2)**1.5
        for i in range(across+1):
            u = i/across
            verts.append(((u-.5)*wide, (.5-v)*tall, height+.0014*(2*u-1)**2*(v < .2)+.0006))
            uv.append((x0+(x1-x0)*u, 1-(y0+(y1-y0)*v)))
    row = across+1
    sheet = mesh("Lawyer's letter", verts, [(j*row+row+i, j*row+row+i+1, j*row+i+1, j*row+i) for j in range(down) for i in range(across)], prints, uv)
    sheet.data.polygons.foreach_set("use_smooth", [True]*len(sheet.data.polygons))
    m = Matrix.Rotation(-.24, 3, "Z")
    w, h, at = .165, .092, Vector((-.090, .075, -.0012))
    corners = [at+m @ Vector((x*w/2, y*h/2, 0)) for x, y in ((-1, 1), (1, 1), (1, -1), (-1, -1))]
    office.panel("Envelope", corners, .0012, office.paper_edge, office.paper_edge)
    card("Envelope face", corners, prints, area("envelope", 2), lift=.0003, cuts=6)


# ---- The hall side of the door -----------------------------------------------

def hall_door():
    """Dressing for the leaf's far face, modelled about the hinge so that it swings with it."""
    node("IntroDoorDress", HINGE)
    face = .0275        # the leaf is 55 mm thick about the hinge line
    stile = office.walnuts[1]
    left, right = .125, DOOR_WIDTH-.125
    for bottom, top in ((.24, .83), (1.05, 2.06)):
        middle, tall, wide = (bottom+top)/2, top-bottom, right-left
        box("Hall panel recess", ((left+right)/2, face+.0010, middle), (wide, .003, tall), office.dark_wood, 0)
        box("Hall raised panel", ((left+right)/2, face+.006, middle), (wide-.055, .014, tall-.055), stile, .0065, grain=(2, 0))
        for x in (left, right):
            box("Hall moulding", (x, face+.005, middle), (.022, .015, tall+.022), office.frame_wood, .006, grain=(2, 0))
        for z in (bottom, top):
            box("Hall moulding", ((left+right)/2, face+.005, z), (wide-.022, .015, .022), office.frame_wood, .006, grain=(0, 2))
    centre = DOOR_WIDTH/2
    brass, tarnish = office.brass, office.tarnished_brass
    box("Kick plate", (centre, face+.0015, .115), (DOOR_WIDTH-.10, .003, .17), tarnish, .001)
    box("Letter plate", (centre, face+.003, .945), (.270, .006, .078), brass, .003)
    box("Letter flap", (centre, face+.0065, .940), (.205, .004, .040), brass, .002)
    cyl("Flap hinge", (centre-.10, face+.0075, .962), (centre+.10, face+.0075, .962), .0032, brass, sides=14)
    for x in (-.122, .122):
        cyl("Letter plate screw", (centre+x, face+.0055, .945), (centre+x, face+.0078, .945), .0042, tarnish, sides=14)
    # Numbers and the agent's card face down the hall, so they read from +Y.
    data = bpy.data.curves.new("Office number", "FONT")
    data.body, data.font = "204", bpy.data.fonts.load(str(here.parents[1]/"UI/Fonts/Bevan-Regular.ttf"))
    data.align_x, data.align_y, data.size, data.extrude, data.bevel_depth, data.resolution_u = "CENTER", "CENTER", .088, .0022, .0007, 4
    number = link(bpy.data.objects.new("Office number", data), "Office number", brass)
    number.location, number.rotation_euler = (centre, face+.0165, 1.640), (math.pi/2, 0, math.pi)
    w, h, z, y = .150, .090, 1.475, face+.0150
    corners = [Vector((centre+x*w/2, y, z+s*h/2)) for x, s in ((1, 1), (-1, 1), (-1, -1), (1, -1))]
    corners = [c+Vector((0, .0004, 0)) for c in corners]
    card("Agent's card", corners, prints, area("door_card", 2), lift=.0006, cuts=3)
    for x in (-1, 1):
        cyl("Drawing pin", (centre+x*.066, y, z+.036), (centre+x*.066, y+.0030, z+.036), .0045, brass, sides=18)
    # A brass mortice set to match the knob the office already has on this side.
    knob = office.at_y(607, 251, WALL-.115)
    kx, kz = knob.x-HINGE.x, knob.z
    box("Hall lock plate", (kx, face+.0015, kz-.039), (.095, .0035, .21), tarnish, .001)
    cyl("Hall keyhole", (kx, face+.003, kz-.081), (kx, face+.0042, kz-.081), .009, office.rubber, sides=20)
    box("Hall key slot", (kx, face+.0036, kz-.094), (.008, .0012, .023), office.rubber, 0)


# ---- The morning after -------------------------------------------------------

def bottle(at, lying=0):
    glass_mat, spirit = bpy.data.materials["Amber bottle glass"], bpy.data.materials["Bourbon"]
    lathe("Bourbon bottle", at, [(.0001, .004), (.030, .002), (.036, .004), (.038, .012), (.038, .175), (.035, .195), (.022, .218), (.0150, .234),
                                 (.0135, .245), (.0135, .272), (.0158, .274), (.0158, .284), (.0125, .286), (.0110, .280)], glass_mat, 48)
    lathe("Bourbon", at, [(.0001, .006), (.0345, .006), (.0365, .012), (.0365, .052), (.0001, .052)], spirit, 40)
    # The label wraps a little under half the bottle, facing the room.
    x0, y0, x1, y1 = area("whiskey", 2)
    verts, uv, cuts = [], [], 14
    for z, v in ((.062, 1), (.150, 0)):
        for i in range(cuts+1):
            t = math.radians(lying)+(i/cuts-.5)*2.3
            verts.append(Vector(at)+Vector((.0385*math.cos(t), .0385*math.sin(t), z)))
            uv.append((x0+(x1-x0)*i/cuts, 1-(y0+(y1-y0)*v)))
    mesh("Bourbon label", verts, [(i, i+1, i+cuts+2, i+cuts+1) for i in range(cuts)], prints, uv).data.polygons.foreach_set("use_smooth", [True]*cuts)


def tumbler(at, fill=.018):
    lathe("Tumbler", at, [(.0001, .001), (.028, .001), (.031, .004), (.036, .085), (.0372, .088), (.0355, .088), (.0300, .012), (.0001, .010)],
          bpy.data.materials["Drinking glass"], 40)
    if fill:
        lathe("Last inch", at, [(.0001, .011), (.0298, .012), (.0298+.0043*fill/.05, .012+fill), (.0001, .012+fill)], bpy.data.materials["Bourbon"], 32)


def streamer(points, mat, wide=.019, curl=.012, turns=9):
    """Crepe ribbon: a path it falls along, and the curl it kept from the roll."""
    path = office.smooth_rows(points, 26)
    verts, n = [], len(path)
    for i, p in enumerate(path):
        t = i/(n-1)
        angle = t*turns*math.tau
        ease = min(1, 5*t, 5*(1-t)+.2)
        spot = Vector(p)+Vector((math.cos(angle)*curl*ease, math.sin(angle)*curl*ease*.7, abs(math.sin(angle*.5))*curl*.5*ease))
        across = Vector((math.cos(angle*.5+.4), .3*math.sin(angle), .55*math.sin(angle*.5))).normalized()*wide/2
        verts += [spot-across, spot+across]
    ribbon = mesh("Crepe streamer", verts, [(2*i, 2*i+1, 2*i+3, 2*i+2) for i in range(n-1)], mat)
    ribbon.data.polygons.foreach_set("use_smooth", [True]*(n-1))


def morning_after():
    group("New Year's leftovers")
    simple("Amber bottle glass", "6a3a12", .08, alpha=.55)
    simple("Drinking glass", "c9d0cc", .06, alpha=.26)
    simple("Bourbon", "7a3c0e", .12, alpha=.88)
    crepe = [simple(f"Crepe paper {i+1}", c, .9) for i, c in enumerate(("a8322a", "c79a34", "2f6a72"))]
    for mat in crepe:
        mat.use_backface_culling = False
    wall = -.77+.034
    sill = 1.428
    bottle(Vector((-1.62, wall+.085, sill)), 60)
    tumbler(Vector((-1.505, wall+.100, sill)))
    tumbler(Vector((-1.415, wall+.070, sill)), 0)
    streamer(((-1.36, wall+.09, sill+.012), (-1.24, wall+.11, sill+.012), (-1.14, wall+.17, sill+.010), (-1.09, wall+.195, sill-.05),
              (-1.075, wall+.19, sill-.24), (-1.085, wall+.19, sill-.43)), crepe[0], turns=11)
    streamer(((-1.24, wall+.10, .705), (-1.05, wall+.07, .705), (-.93, wall+.12, .700), (-.90, wall+.155, .58), (-.905, wall+.16, .40)), crepe[1], turns=9)
    streamer(((-2.02, .10, .345), (-2.10, .155, .355), (-2.150, .185, .26), (-2.165, .195, .10), (-2.22, .20, .022), (-2.40, .16, .014)), crepe[2], turns=8)

    # A paper hat on the filing cabinet.
    tip = Vector((-.10, .06, 1)).normalized()
    x0, y0, x1, y1 = area("party_hat", 2)
    base, sides, tall, wide = Vector((-3.23, -.37, 1.378)), 48, .190, .066
    turned = tip.to_track_quat("Z", "Y")
    verts, uv = [], []
    for j in range(7):
        s = j/6
        for i in range(sides+1):
            t = i*math.tau/sides
            r = wide*(1-s)+.001
            verts.append(base+turned @ Vector((r*math.cos(t), r*math.sin(t), tall*s)))
            uv.append((x0+(x1-x0)*i/sides, 1-(y1+(y0-y1)*s)))
    row = sides+1
    mesh("Party hat", verts, [(j*row+i, j*row+i+1, j*row+row+i+1, j*row+row+i) for j in range(6) for i in range(sides)], prints, uv
         ).data.polygons.foreach_set("use_smooth", [True]*(6*sides))
    for i in range(26):
        a, b = rng.uniform(0, math.tau), rng.uniform(-.5, 1.3)
        out = Vector((math.cos(a)*math.cos(b), math.sin(a)*math.cos(b), math.sin(b)))*.020
        top = base+tip*(tall-.002)
        mesh("Hat tassel", [top, top+out+Vector((.0015, 0, 0)), top+out-Vector((.0015, 0, 0))], [(0, 1, 2), (2, 1, 0)], crepe[i % 2])

    # Two cartons he has not unpacked, in the corner past the drawer.
    board = material("Corrugated carton", "9c7848", maps=enamel_finish("Corrugated carton", "86663b", "ab8a59", 12, .88, .25))
    tape = simple("Gummed paper tape", "b89662", .55)
    low, high = Vector((1.155, -.44, .142)), Vector((1.170, -.45, .412))
    box("Carton", low, (.360, .310, .280), board, .004, angle=.05)
    box("Carton tape", low+Vector((0, 0, .1405)), (.362, .050, .0012), tape, 0, angle=.05)
    turn = Matrix.Rotation(-.10, 3, "Z")
    for name, at, size in (("Carton wall", (0, .1475, 0), (.330, .005, .250)), ("Carton wall", (0, -.1475, 0), (.330, .005, .250)),
                           ("Carton wall", (.1625, 0, 0), (.005, .300, .250)), ("Carton wall", (-.1625, 0, 0), (.005, .300, .250)),
                           ("Carton floor", (0, 0, -.1225), (.325, .295, .005))):
        box(name, high+turn @ Vector(at), size, board, .0015, angle=-.10)
    for side, lean in ((1, -.95), (-1, .60)):       # flaps standing open
        flap = box("Carton flap", (0, 0, 0), (.330, .004, .130), board, .0012)
        flap.matrix_world = (Matrix.Translation(high+turn @ Vector((0, side*.150, .125))) @ turn.to_4x4() @ Matrix.Rotation(lean, 4, "X")
                             @ Matrix.Translation((0, 0, .065)))
    sleeves = [simple(f"Record sleeve {i+1}", c, .7) for i, c in enumerate(("a98d62", "6e3a2e", "47585c", "c0a878", "3a352c"))]
    for i in range(22):
        lean = turn @ Matrix.Rotation(-.10+rng.uniform(-.03, .03), 3, "X")
        at = high+turn @ Vector((rng.uniform(-.006, .006), -.120+i*.0112, .010+rng.uniform(-.004, .010)))
        sleeve_box = box("Record sleeve", (0, 0, 0), (.262, .0042, .262), rng.choice(sleeves), .0004)
        sleeve_box.matrix_world = Matrix.Translation(at) @ lean.to_4x4()
    # The crayon label is on the side that faces the drawer.
    corners = [high+turn @ Vector((-.1660, y*.145, z*.100)) for y, z in ((1, 1), (-1, 1), (-1, -1), (1, -1))]
    card("Crayon label", corners, prints, area("carton", 6), lift=.0004, cuts=3)

    # The printer's calendar still says December, and somebody took their pictures with them.
    right = 1.38-.032
    at, w, h = Vector((right-.004, 1.62, 1.66)), .300, .429
    for i in range(4):
        d = Vector((-.0012*i, 0, 0))
        corners = [at+d+Vector((0, s*w/2, t*h/2)) for s, t in ((1, 1), (-1, 1), (-1, -1), (1, -1))]
        corners[2] += Vector((-.004*i, 0, .002*i))
        if i < 3:
            office.panel("Calendar pad", corners, .0008, office.paper_edge, office.paper_edge)
        else:
            card("December 1959", corners, prints, area("wall_calendar", 2), lift=.0004)
    box("Calendar binding", at+Vector((-.004, 0, h/2)), (.008, w+.004, .014), office.nickel, .002)
    tube("Calendar cord", [at+Vector((-.004, -.07, h/2+.006)), at+Vector((-.004, 0, h/2+.052)), at+Vector((-.004, .07, h/2+.006))], .0011, office.cord_mat)
    fresh = simple("Panelling the sun never reached", "160a05", .5, alpha=.34)
    for (x, y, z), size, flat in (((-2.42, wall+.0012, 1.62), (.42, .0012, .34), 1), ((-2.86, wall+.0012, 1.70), (.24, .0012, .30), 1),
                                  ((right-.0012, .74, 1.60), (.0012, .50, .38), 0)):
        box("Where a picture hung", (x, y, z), size, fresh, 0)
        out = Vector((0, 1, 0)) if flat else Vector((-1, 0, 0))
        nail = Vector((x, y, z+size[2]/2-.035))
        cyl("Picture nail", nail, nail+out*.018+Vector((0, 0, .004)), .0014, office.nickel, sides=10)
        cyl("Nail head", nail+out*.017+Vector((0, 0, .004)), nail+out*.019+Vector((0, 0, .0044)), .0034, office.nickel, sides=14)

    # An outlet, and the telephone company's cable tacked along the skirting.
    for at, out in ((Vector((-2.05, wall+.003, .31)), Vector((0, 1, 0))),):
        across = Vector((0, 0, 1)).cross(out)
        size = (.006, .074, .118) if out.x else (.074, .006, .118)
        box("Outlet plate", at, size, office.ivory, .003)
        for z in (-.024, .024):
            cyl("Outlet", at+out*.002+Vector((0, 0, z)), at+out*.0045+Vector((0, 0, z)), .0155, office.ivory, sides=24)
            for s in (-.0062, .0062):
                slot = at+out*.0048+across*s+Vector((0, 0, z+.002))
                box("Outlet slot", slot, (.0008, .0022, .0085) if out.x else (.0022, .0008, .0085), office.rubber, 0)
        cyl("Outlet screw", at+out*.003, at+out*.0045, .003, office.nickel, sides=12)
    cable = [(right-.050, 2.40, .116), (right-.049, 1.6, .114), (right-.050, .9, .1165), (right-.049, .5, .114), (right-.040, .42, .13)]
    tube("Telephone cable", [tuple(v) for v in office.smooth_rows(cable, 8)], .0026, office.cord_mat)
    box("Junction box", (right-.012, .42, .165), (.024, .052, .070), office.bakelite, .006)
    cyl("Junction screw", (right-.024, .42, .165), (right-.0265, .42, .165), .005, office.nickel, sides=14)


def calendar_cards():
    """The desk calendar's cards, lettered for the day. UIManager letters them on the canvas once the desk is in use."""
    group("Desk calendar lettering")
    a, b = office.at_z(1107, 550, office.DESK+.004), office.at_z(1547, 614, office.DESK+.004)
    normal = (b-a).cross(office.at_y(1559, 448, b.y+.106)-b).normalized()
    for piece, corners in (("month", ((1143, 428), (1253, 440), (1237, 533), (1126, 517))), ("day", ((1268, 440), (1380, 451), (1365, 552), (1250, 536))),
                           ("year", ((1398, 455), (1529, 467), (1514, 569), (1380, 552)))):
        quad = [office.at_plane(*p, a+normal*.0102, normal) for p in corners]
        middle = sum(quad, Vector())/4
        card("Lettered card", [middle+(v-middle)*.94 for v in quad], prints, area(piece, 8), lift=.0003, cuts=4)


# ------------------------------------------------------------------------------

def finishes():
    """The few office finishes these props share, at the sizes they are seen."""
    g = office
    walls = walnut_finish("Quarter-sawn walnut", 768, 512, 813, "25170e", "60402a")
    g.walnuts = [material(f"Walnut panel {i+1}", "4c3020", maps=walls) for i in range(3)]
    g.frame_wood = material("Waxed walnut molding", "56331f", maps=walls)
    g.dark_wood = material("Dark stained end grain", "36251d", .58)
    g.nickel = material("Polished aged nickel", "9a907d", .28, .74)
    g.brass = material("Warm polished brass", "b58a44", metal=.70, maps=hardware_finish("Burnished brass", "705133", "ca9d54", .29, 85, brush=True, oxidized=True))
    g.tarnished_brass = material("Oxidized brass", "77634b", metal=.54, maps=hardware_finish("Dark brass patina", "493924", "9e8053", .44, 517, oxidized=True))
    g.ivory = material("Nicotine-aged ivory", "d2bc8f", .41)
    g.rubber = material("Black rubber", "26251e", .66)
    g.paper_edge = material("Aged paper edge", "a88d69", .85)
    g.cord_mat = material("Golden brown handset cable", "775734", .42)
    g.bakelite = material("Brown Bakelite", "4a3322", .35)
    g.thread = material("Shirt thread", "b9b2a2", .8)


def frame_of_reference():
    """The menu painting's camera, as build_office.build sets it, for the props registered to the picture."""
    g = office
    pitch = math.atan((g.HEIGHT/2-221)/g.FOCAL)
    yaw = -math.atan((1135-g.WIDTH/2)*math.cos(pitch)/g.FOCAL)
    g.camera_pos = Vector((0, 0, 1.245))
    g.forward = Vector((math.sin(yaw)*math.cos(pitch), math.cos(yaw)*math.cos(pitch), -math.sin(pitch)))
    g.right = Vector((math.cos(yaw), -math.sin(yaw), 0))
    g.up = g.right.cross(g.forward)


def export(blend, model):
    bpy.context.preferences.filepaths.save_version = 0
    bpy.context.view_layer.update()
    depsgraph = bpy.context.evaluated_depsgraph_get()
    batches = []
    for coll in list(bpy.context.scene.collection.children):
        made = []
        for obj in [o for o in coll.objects if o.type in {"MESH", "CURVE", "FONT"}]:
            if obj.data.shape_keys if obj.type == "MESH" else False:
                made.append(obj)
                continue
            data = bpy.data.meshes.new_from_object(obj.evaluated_get(depsgraph), preserve_all_data_layers=True, depsgraph=depsgraph)
            made.append(bpy.data.objects.new(obj.name, data))
            made[-1].matrix_world = obj.matrix_world.copy()
        batches.append((coll, made))
    bpy.ops.wm.save_as_mainfile(filepath=str(blend))
    for coll, made in batches:
        for obj in [o for o in coll.objects if o not in made]:
            bpy.data.objects.remove(obj)
        for obj in made:
            if obj.name not in coll.objects:
                coll.objects.link(obj)
    bpy.context.view_layer.update()
    for coll, made in batches:
        bpy.ops.object.select_all(action="DESELECT")
        for obj in made:
            obj.select_set(True)
        bpy.context.view_layer.objects.active = made[0]
        if len(made) > 1:
            bpy.ops.object.join()
        whole = bpy.context.view_layer.objects.active
        # The join keeps its first part's origin; put it back on the piece's own.
        whole.data.transform(whole.matrix_world)
        whole.matrix_world = Matrix.Translation(anchors.get(coll.name, (0, 0, 0)))
        whole.name = coll.name
        print("PIECE", whole.name, len(whole.data.polygons), "faces")
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.export_scene.gltf(filepath=str(model), use_selection=True, export_yup=True, export_cameras=False, export_lights=False,
                              export_animations=False, export_morph=True, export_vertex_color="ACTIVE", export_image_format="AUTO",
                              export_unused_images=False)


if __name__ == "__main__":
    arguments = sys.argv[sys.argv.index("--")+1:] if "--" in sys.argv else []
    out = Path(arguments[0]) if arguments else None
    bpy.ops.wm.read_homefile(use_empty=True, use_factory_startup=True)
    office.scene = bpy.context.scene
    anchors = {}
    frame_of_reference()
    finishes()
    prints = office.artwork("Opening prints", "intro_prints.png")
    revolver()
    hand()
    sleeve()
    drawer()
    letter()
    hall_door()
    morning_after()
    calendar_cards()
    export((out or here)/"Intro Props.blend", out/"intro_props.glb" if out else here.parents[1]/"UI/Office/intro_props.glb")
    print("FINISHED")
