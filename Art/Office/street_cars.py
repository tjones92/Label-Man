"""The cars on the avenue: American bodies of the late fifties, in metres, facing +X with their tires on the ground.

A finish here is only a name and a base tone. UI/Office/street_car.gdshader supplies the metal flake, the street mirrored
in the paint, and the dust, rust and chips, so a car can change colour each time it drives by."""
from math import pi, sin, cos

import bpy
import numpy as np
from mathutils import Vector

import build_office as office
from build_office import bevel, group, lathe, loft, mesh, smooth_rows, superellipse, tube

X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))
FINISHES = {"Car paint": "3f6870", "Car roof": "d6d1bd", "Car chrome": "c9cbca", "Car glass": "2b373d", "Car shadow": "15151a", "Car tire": "1a1a1b",
            "Car whitewall": "d9d5c8", "Car headlamp": "e8e6da", "Car tail lamp": "8e1f1a", "Car plate": "c9a23c", "Car sign": "f0e6c4"}


def slot(name):
    if name not in bpy.data.materials:
        office.material(name, FINISHES[name])
    return bpy.data.materials[name]


def block(name, loc, dims, paint, radius=.002):
    corners = [(i*dims[0]/2, j*dims[1]/2, k*dims[2]/2) for k in (-1, 1) for i, j in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    obj = mesh(name, corners, [(3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], paint)
    obj.location = loc
    return bevel(obj, min(radius, min(dims)*.45), 2)


def limb(name, points, mat, sides=14, steps=4, squash=1, power=2):
    """A smooth organic tube through (x, y, z, radius) rows. Squash narrows it front to back."""
    rows = smooth_rows(points, steps)
    rings = []
    for i, row in enumerate(rows):
        ahead = Vector(rows[min(i+1, len(rows)-1)][:3]) - Vector(rows[max(i-1, 0)][:3])
        across = Vector((0, 1, 0)) if abs(ahead.normalized().y) < .9 else Vector((1, 0, 0))
        front = across.cross(ahead).normalized()
        across = ahead.cross(front).normalized()
        rings.append([Vector(row[:3]) + front*u*squash + across*v for u, v in superellipse(max(row[3], .001), max(row[3], .001), power, sides)])
    return loft(name, rings, mat)


def rail(name, path, height, depth, mat):
    """A pressed bumper or moulding: a rounded bar carried along a level path."""
    path = [Vector(p) for p in path]
    rings = []
    for i, p in enumerate(path):
        ahead = (path[min(i+1, len(path)-1)] - path[max(i-1, 0)]).normalized()
        out = ahead.cross(Z)
        rings.append([p + out*u + Z*v for u, v in superellipse(depth, height, 3.2, 16)])
    return loft(name, rings, mat)


# Along the body from tail (-1) to nose (+1): hood or deck height, fender height, half width, underside.
BODY = ((-1.00, .60, .66, .80, .44), (-.988, .78, .82, .885, .36), (-.94, .885, .915, .930, .30), (-.72, .925, .962, .955, .25),
        (-.40, .950, .972, .970, .24), (0, .955, .965, .975, .24), (.28, .952, .955, .975, .24), (.46, .930, .948, .970, .24),
        (.75, .888, .930, .955, .25), (.93, .842, .902, .930, .28), (.985, .755, .825, .885, .34), (1.00, .60, .68, .80, .42))
# Up one side from the sill to the fender: share of the half width, share of the height.
SIDE = ((.80, 0), (.92, .05), (.968, .20), (.985, .36), (1.0, .60), (.998, .84), (.982, .95), (.93, 1.0))


# The same body with tail fins: the fender line climbs from the back window to the lamps.
FINS = tuple((u, top-.05*max(0, -u-.3), fender+.17*max(0, (-u-.25)/.75)**1.4*(.55 if u < -.99 else 1), width, sill) for u, top, fender, width, sill in BODY)


def wheel():
    group("Wheel")
    rubber, chrome = slot("Car tire"), slot("Car chrome")
    lathe("Tire", (0, 0, 0), [(.20, -.10), (.315, -.095), (.340, -.07), (.345, 0), (.340, .07), (.318, .098), (.255, .108), (.20, .10)], rubber, 40, axis=Y)
    lathe("Whitewall", (0, 0, 0), [(.292, .1055), (.262, .1095), (.232, .1075)], slot("Car whitewall"), 40, axis=Y)
    lathe("Rim", (0, 0, 0), [(.232, .104), (.215, .085), (.172, .080), (.165, .098), (.140, .118), (.070, .132), (.001, .134)], chrome, 32, axis=Y)
    for k in range(10):      # slots in the hubcap, so its turning can be seen
        a = k*pi/5
        block("Hubcap slot", (.196*cos(a), .092, .196*sin(a)), (.022, .016, .022), slot("Car shadow"), .003)


def car(name, body_rows=BODY, wagon=False, cab=False, length=5.3):
    group(name)
    paint, roof = slot("Car paint"), slot("Car roof")
    half = length/2
    made = []
    spots = np.array([row[0] for row in body_rows])*half

    def at(u):
        return [float(np.interp(u, spots, [row[k] for row in body_rows])) for k in (1, 2, 3, 4)]

    def side(u, z):
        """Half width of the finished body at a place along it and a height."""
        _, fender, width, sill = at(u)
        return width*float(np.interp((z-sill)/(fender-sill), [q for _, q in SIDE], [p for p, _ in SIDE]))

    rings = []
    for u, top, fender, width, sill in smooth_rows(body_rows, 4):
        if wagon and u < -.3:
            top, fender = max(top, .90) if u > -.985 else top, fender
        outline = [(p*width, sill+(fender-sill)*q) for p, q in SIDE] + [(.80*width, (fender+top)/2), (.62*width, top), (.32*width, top+.012)]
        ring = [(0, sill)] + outline + [(0, top+.016)] + [(-a, b) for a, b in reversed(outline)]
        rings.append([Vector((u*half, a, b)) for a, b in ring])
    body = loft("Car body", rings, paint)
    made.append(body)
    chrome = slot("Car chrome")
    wheels = (1.60, -1.42)
    body.data.materials.append(slot("Car shadow"))
    for u in wheels:
        for s in (-1, 1):
            cutter = loft("Arch cutter", [[Vector((u+.395*cos(k*pi/20), s*reach, .345-s*.395*sin(k*pi/20))) for k in range(40)] for reach in (.60, 1.2)], slot("Car shadow"))
            cutter["cutter"] = True
            cutter.hide_render = True
            cut = body.modifiers.new("Wheel arch", "BOOLEAN")
            cut.object, cut.solver = cutter, "EXACT"
            cut.material_mode = "TRANSFER"
            made.append(cutter)
            lip = [(u+.398*cos(a), s*(side(u+.398*cos(a), max(.345+.398*sin(a), .26))+.004), .345+.398*sin(a)) for a in [pi*(-.06+1.12*k/24) for k in range(25)]]
            made.append(tube("Arch moulding", lip, .009, chrome))
    # The greenhouse: one skin of glass whose pillar panels are painted.
    belt = (.97, -2.42 if wagon else -1.46, .845)
    crown = (.30, -2.22 if wagon else -1.02, .685)
    sides, corner, ends = 14, 5, 6

    def plan(front, back, width, radius, z):
        pts = []
        for cx, cy, start in ((front-radius, width-radius, 0), (back+radius, width-radius, 90), (back+radius, -width+radius, 180), (front-radius, -width+radius, 270)):
            pts.append([(cx+radius*cos((start+90*k/corner)*pi/180), cy+radius*sin((start+90*k/corner)*pi/180)) for k in range(corner+1)])
        out = []
        for q in range(4):
            out += pts[q]
            a, b = pts[q][-1], pts[(q+1) % 4][0]
            n = sides if q % 2 == 0 else ends
            out += [(a[0]+(b[0]-a[0])*k/n, a[1]+(b[1]-a[1])*k/n) for k in range(1, n)]
        return [Vector((a, b, z)) for a, b in out]

    def level(t, z, grow=0):
        front, back, width = (a+(b-a)*t for a, b in zip(belt, crown))
        bow = .022*sin(pi*t)
        return plan(front+bow+grow, back-bow-grow, width+bow*.6+grow, .17, z)

    glass = loft("Car glass", [level(t, .925+.455*t) for t in (0, .25, .5, .75, 1)], slot("Car glass"))
    glass.data.materials.append(roof)
    foot = level(0, .925)
    count = 4*(corner+1) + 2*(sides-1) + 2*(ends-1)
    for face in list(glass.data.polygons)[2:]:
        i = (face.index-2) % count
        mid = (face.center.x, face.center.y)
        in_corner = [i-k for k in (0, corner+sides, 2*corner+sides+ends, 3*corner+2*sides+ends)]
        front_post = in_corner[0] in (3, 4) or in_corner[3] in (0, 1)
        rear_post = in_corner[1] in ((0, 1) if wagon else (0, 1, 2)) or in_corner[2] in ((3, 4) if wagon else (2, 3, 4))
        post = foot[i]
        rear_quarter = not wagon and post.x < -1.02 and abs(post.y) > .5
        face.material_index = 1 if front_post or rear_post or rear_quarter else 0
    made.append(glass)
    for u_low, u_high in ((-.36, -.33),) + (((-1.30, -1.24),) if wagon else ()):
        for s in (-1, 1):
            made.append(limb("Door post", [(u_low, s*.850, .92, .024), ((u_low+u_high)/2, s*.788, 1.15, .023), (u_high, s*.690, 1.385, .022)], roof, 8, 2, .9))
    made.append(loft("Roof", [level(1, 1.372, .022), level(1, 1.395, .030), level(1.02, 1.415, .012), level(1.10, 1.432, -.02), level(1.10, 1.442, -.20), level(1.10, 1.447, -.42)], roof))
    ring = level(1, 1.378, .032)
    made.append(tube("Drip rail", ring+[ring[0]], .007, chrome))
    ring = level(0, .952, .006)
    made.append(tube("Belt moulding", ring+[ring[0]], .009, chrome))
    for s in (-1, 1):
        for z, r in ((.70, .012), (.655, .006)):
            made.append(tube("Side moulding", [(u, s*(side(u, z)+.004), z) for u in np.linspace(-half*.955, half*.955, 40)], r, chrome))
        made.append(tube("Sill moulding", [(u, s*(side(u, .285)+.004), .285) for u in np.linspace(-.95, 1.12, 16)], .011, chrome))
        for u in (.80, -.35, -1.22 if not wagon else -1.30):
            made.append(tube("Door line", [(u-.02*(z-.3), s*(side(u, z)+.0005), z) for z in np.linspace(.30, .93, 9)], .0045, slot("Car shadow")))
        for u in (-.20, -1.08):
            made.append(limb("Door handle", [(u-.075, s*(side(u, .835)+.006), .835, .008), (u, s*(side(u, .835)+.026), .837, .012), (u+.075, s*(side(u, .835)+.006), .835, .008)], chrome, 8, 3))
        for k, off in enumerate((.60, .775)):
            hub = Vector((half-.012, s*off, .665))
            made.append(lathe("Headlamp bezel", hub, [(.092, -.03), (.094, .012), (.078, .020), (.074, .006)], chrome, 24, axis=X))
            made.append(lathe("Headlamp", hub, [(.075, .006), (.050, .020), (.001, .026)], slot("Car headlamp"), 24, axis=X))
            hub = Vector((-half+.010, s*(off-.03), .655))
            made.append(lathe("Tail lamp bezel", hub, [(.080, -.03), (.082, .012), (.066, .018)], chrome, 24, axis=-X))
            made.append(lathe("Tail lamp", hub, [(.067, .008), (.045, .026), (.001, .032)], slot("Car tail lamp"), 24, axis=-X))
        made.append(limb("Door mirror", [(.70, s*.90, .955, .010), (.70, s*.955, 1.00, .012), (.695, s*.975, 1.03, .045), (.670, s*.975, 1.03, .040)], chrome, 10, 3))
    made.append(block("Grille mouth", (half-.004, 0, .655), (.030, .98, .150), slot("Car shadow"), .010))
    for k in range(4):
        made.append(block("Grille bar", (half+.014, 0, .600+k*.036), (.014, .97, .011), chrome, .004))
    for k in range(11):
        made.append(block("Grille upright", (half+.010, -.45+k*.09, .655), (.010, .008, .140), chrome, .002))
    made.append(rail("Grille surround", [(half+.004, -.51, .738), (half+.012, 0, .740), (half+.004, .51, .738)], .012, .014, chrome))
    for end, z in ((1, .455), (-1, .475)):
        path = [(end*(half-.34), -.975, z), (end*(half-.10), -.965, z), (end*(half+.05), -.86, z), (end*(half+.105), -.55, z), (end*(half+.125), 0, z)]
        path = [Vector(p) for p in smooth_rows(path, 4)]
        path += [Vector((p.x, -p.y, p.z)) for p in reversed(path[:-1])]
        if end < 0:
            path.reverse()
        made.append(rail("Bumper", path, .070, .032, chrome))
        for s in (-1, 1):
            made.append(block("Bumper guard", (end*(half+.135), s*.36, z+.01), (.055, .060, .190), chrome, .02))
        made.append(block("License plate", (end*(half+(.165 if end > 0 else .030)), 0, z if end > 0 else .640), (.012, .305, .155), slot("Car plate"), .004))
        made.append(block("Plate number", (end*(half+(.173 if end > 0 else .038)), 0, z if end > 0 else .640), (.004, .230, .060), slot("Car shadow"), .001))
    made.append(tube("Aerial", [(.98, -.70, .94), (.90, -.71, 1.75)], .0035, chrome))
    crease = body.modifiers.new("Crease", "EDGE_SPLIT")
    crease.split_angle = .7
    for obj in made:
        if obj.type == "CURVE":
            obj.data.bevel_resolution = 1
    if cab:
        made.append(block("Roof light", (.05, 0, 1.505), (.13, .42, .11), slot("Car sign"), .02))
        made.append(block("Roof light foot", (.05, 0, 1.448), (.16, .46, .025), chrome, .006))
        for s in (-1, 1):       # a checkered band along the doors
            for k in range(26):
                for row in range(2):
                    u, z = -1.0+k*.075, .775+row*.036
                    if (k+row) % 2 == 0:
                        quad = [Vector((u+du, s*(side(u+du, z+dz)+.0035), z+dz)) for du, dz in ((0, 0), (.075, 0), (.075, .036), (0, .036))]
                        made.append(mesh("Checker", quad, [(3, 2, 1, 0) if s > 0 else (0, 1, 2, 3)], slot("Car shadow")))


def export(scene):
    """Join each car into one mesh per finish, standing at the origin."""
    bpy.context.view_layer.update()
    depsgraph = bpy.context.evaluated_depsgraph_get()
    for name in ("Sedan", "Finned sedan", "Wagon", "Cab", "Wheel"):
        coll = bpy.data.collections[name]
        parts = [o for o in coll.objects if not o.get("cutter")]
        copies = [(bpy.data.objects.new(o.name, bpy.data.meshes.new_from_object(o.evaluated_get(depsgraph), preserve_all_data_layers=True, depsgraph=depsgraph)), o.matrix_world.copy()) for o in parts]
        bpy.data.batch_remove(list(coll.objects))
        bpy.ops.object.select_all(action="DESELECT")
        for obj, place in copies:
            coll.objects.link(obj)
            obj.data.transform(place)
            for layer in list(obj.data.uv_layers):
                obj.data.uv_layers.remove(layer)
            obj.select_set(True)
        whole = bpy.context.view_layer.objects.active = copies[0][0]
        bpy.ops.object.join()
        whole.name = whole.data.name = name


def build(scene):
    office.scene = scene
    car("Sedan")
    car("Finned sedan", FINS)
    car("Wagon", wagon=True)
    car("Cab", cab=True)
    wheel()
    export(scene)
