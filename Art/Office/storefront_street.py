"""The avenue outside the Tier 1 window, in metres. +Y looks out of the shop and the glass stands at y = 4.7.

Everything here is seen through the window from eight to twenty-five metres, so shapes, light and colour carry it.
Groups are named "Street ..." because the game lights them separately from the room."""
from math import pi, tau, sin, cos, atan2, hypot
from random import Random

import bpy
import numpy as np
from mathutils import Matrix, Vector

import build_office as office
from build_office import bevel, card, color, group, lathe, link, loft, mesh, smooth_rows, superellipse, tube
from storefront_models import X, Y, Z, block, rod, slot

NEAR_CURB, FAR_CURB, FRONT = 8.7, 22.2, 25.6
rng = Random(1962)


poured = {}


def slab(name, loc, dims, paint, radius=0, angle=0, grain=None, scale=(1, 1)):
    """A plain box. The frontages hold thousands, so they pour into one mesh per finish instead of standing alone."""
    verts, faces, uvs = poured.setdefault(paint.name, ([], [], []))
    corners = [(i*dims[0]/2, j*dims[1]/2, k*dims[2]/2) for k in (-1, 1) for i, j in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    first, c, k = len(verts), cos(angle), sin(angle)
    verts += [(x*c-y*k+loc[0], x*k+y*c+loc[1], z+loc[2]) for x, y, z in corners]
    for face, normal in (((3, 2, 1, 0), 2), ((4, 5, 6, 7), 2), ((0, 1, 5, 4), 1), ((1, 2, 6, 5), 0), ((2, 3, 7, 6), 1), ((3, 0, 4, 7), 0)):
        faces.append(tuple(first+i for i in face))
        u, v = grain or (0, 2)
        other = 3-u-v
        axes = (other if u == normal else u, other if v == normal else v)
        for i in face:
            uvs.append(tuple(.5+((corners[i][d]+loc[d])/scale[j] if grain else corners[i][d]/dims[d]) for j, d in enumerate(axes)))


def pour():
    for finish, (verts, faces, uvs) in poured.items():
        obj = mesh(f"{office.collection.name} {finish}", verts, faces, slot(finish))
        obj.data.uv_layers.new().data.foreach_set("uv", [n for uv in uvs for n in uv])
    poured.clear()


def road_height(y):
    """The road is crowned, and drops a curb's height below the walks."""
    if not NEAR_CURB < y < FAR_CURB:
        return 0
    return -.13 + .10*min(y-NEAR_CURB, FAR_CURB-y)/((FAR_CURB-NEAR_CURB)/2)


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


# ---- Cars ------------------------------------------------------------------

# Along the body from tail (-1) to nose (+1): hood or deck height, fender height, half width, underside.
BODY = ((-1.00, .60, .66, .80, .44), (-.988, .78, .82, .885, .36), (-.94, .885, .915, .930, .30), (-.72, .925, .962, .955, .25),
        (-.40, .950, .972, .970, .24), (0, .955, .965, .975, .24), (.28, .952, .955, .975, .24), (.46, .930, .948, .970, .24),
        (.75, .888, .930, .955, .25), (.93, .842, .902, .930, .28), (.985, .755, .825, .885, .34), (1.00, .60, .68, .80, .42))
# Up one side from the sill to the fender: share of the half width, share of the height.
SIDE = ((.80, 0), (.92, .05), (.968, .20), (.985, .36), (1.0, .60), (.998, .84), (.982, .95), (.93, 1.0))


def car(x, y, yaw, paint, roof, wagon=False, length=5.3):
    half = length/2
    made = []
    spots = np.array([row[0] for row in BODY])*half

    def at(u):
        return [float(np.interp(u, spots, [row[k] for row in BODY])) for k in (1, 2, 3, 4)]

    def side(u, z):
        """Half width of the finished body at a place along it and a height."""
        _, fender, width, sill = at(u)
        return width*float(np.interp((z-sill)/(fender-sill), [q for _, q in SIDE], [p for p, _ in SIDE]))

    rings = []
    for u, top, fender, width, sill in smooth_rows(BODY, 4):
        if wagon and u < -.3:
            top, fender = max(top, .90) if u > -.985 else top, fender
        outline = [(p*width, sill+(fender-sill)*q) for p, q in SIDE] + [(.80*width, (fender+top)/2), (.62*width, top), (.32*width, top+.012)]
        ring = [(0, sill)] + outline + [(0, top+.016)] + [(-a, b) for a, b in reversed(outline)]
        rings.append([Vector((u*half, a, b)) for a, b in ring])
    body = loft("Car body", rings, paint)
    made.append(body)
    black, chrome, rubber = slot("Black rubber"), slot("Bright chrome"), slot("Black rubber")
    wheels = (1.60, -1.42)
    body.data.materials.append(slot("Wheel arch"))
    for u in wheels:
        for s in (-1, 1):
            cutter = rod("Arch cutter", (u, s*.60, .345), (u, s*1.2, .345), .395, slot("Wheel arch"), 40)
            cutter["cutter"] = True
            cutter.hide_render = True
            cut = body.modifiers.new("Wheel arch", "BOOLEAN")
            cut.object, cut.solver = cutter, "EXACT"
            cut.material_mode = "TRANSFER"
            made.append(cutter)
            hub = Vector((u, s*.80, .345))
            made.append(lathe("Tire", hub, [(.20, -.10), (.315, -.095), (.340, -.07), (.345, 0), (.340, .07), (.318, .098), (.255, .108), (.20, .10)], rubber, 36, axis=Y*s))
            made.append(lathe("Whitewall", hub, [(.292, .1055), (.262, .1095), (.232, .1075)], slot("Whitewall"), 36, axis=Y*s))
            made.append(lathe("Wheel", hub, [(.232, .104), (.215, .085), (.172, .080), (.165, .098), (.140, .118), (.070, .132), (.001, .134)], chrome, 32, axis=Y*s))
            made.append(lathe("Hub paint", hub, [(.214, .088), (.176, .083)], paint, 32, axis=Y*s))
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
    count = 4*(corner+1) + 2*(sides-1) + 2*(ends-1)
    for face in list(glass.data.polygons)[2:]:
        i = (face.index-2) % count
        mid = (face.center.x, face.center.y)
        in_corner = [i-k for k in (0, corner+sides, 2*corner+sides+ends, 3*corner+2*sides+ends)]
        front_post = in_corner[0] in (3, 4) or in_corner[3] in (0, 1)
        rear_post = in_corner[1] in ((0, 1) if wagon else (0, 1, 2)) or in_corner[2] in ((3, 4) if wagon else (2, 3, 4))
        rear_quarter = not wagon and face.center.x < -.98 and abs(face.center.y) > .5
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
            made.append(tube("Door line", [(u-.02*(z-.3), s*(side(u, z)+.0005), z) for z in np.linspace(.30, .93, 9)], .0045, slot("Wheel arch")))
        for u in (-.20, -1.08):
            made.append(limb("Door handle", [(u-.075, s*(side(u, .835)+.006), .835, .008), (u, s*(side(u, .835)+.026), .837, .012), (u+.075, s*(side(u, .835)+.006), .835, .008)], chrome, 8, 3))
        for k, off in enumerate((.60, .775)):
            hub = Vector((half-.012, s*off, .665))
            made.append(lathe("Headlamp bezel", hub, [(.092, -.03), (.094, .012), (.078, .020), (.074, .006)], chrome, 24, axis=X))
            made.append(lathe("Headlamp", hub, [(.075, .006), (.050, .020), (.001, .026)], slot("Headlamp glass"), 24, axis=X))
            hub = Vector((-half+.010, s*(off-.03), .655))
            made.append(lathe("Tail lamp bezel", hub, [(.080, -.03), (.082, .012), (.066, .018)], chrome, 24, axis=-X))
            made.append(lathe("Tail lamp", hub, [(.067, .008), (.045, .026), (.001, .032)], slot("Tail lamp red"), 24, axis=-X))
        made.append(limb("Door mirror", [(.70, s*.90, .955, .010), (.70, s*.955, 1.00, .012), (.695, s*.975, 1.03, .045), (.670, s*.975, 1.03, .040)], chrome, 10, 3))
    made.append(block("Grille mouth", (half-.004, 0, .655), (.030, .98, .150), slot("Wheel arch"), .010))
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
        made.append(block("License plate", (end*(half+(.165 if end > 0 else .030)), 0, z if end > 0 else .640), (.012, .305, .155), slot("Plate yellow"), .004))
        made.append(block("Plate number", (end*(half+(.173 if end > 0 else .038)), 0, z if end > 0 else .640), (.004, .230, .060), slot("Midnight ink"), .001))
    made.append(tube("Aerial", [(.98, -.70, .94), (.90, -.71, 1.75)], .0035, chrome))
    crease = body.modifiers.new("Crease", "EDGE_SPLIT")
    crease.split_angle = .7
    for obj in made:
        if obj.type == "CURVE":
            obj.data.bevel_resolution = 1
    move = Matrix.Translation((x, y, road_height(y)-.012)) @ Matrix.Rotation(yaw, 4, "Z")
    bpy.context.view_layer.update()
    for obj in made:
        obj.matrix_world = move @ obj.matrix_world


# ---- People ----------------------------------------------------------------

def person(x, y, heading, coat, legs, skin, hair, woman=False, hat=None, stride=.26, height=1.0, bag=None, phase=1):
    """A passer-by in mid-step, modelled facing +X."""
    made = []
    keep = made.append
    shoe, shirt = slot("Shoe leather"), slot("Shirt cotton")
    lean = .025
    for s in (-1, 1):
        ahead = s*phase
        hip = Vector((0, s*.085, .90))
        foot = Vector((ahead*stride+.02, s*.080, .085 if ahead > 0 else .115))
        knee = hip.lerp(foot, .50) + Vector((.055 if ahead < 0 else .035, 0, .01))
        if woman:
            keep(limb("Stocking", [(*knee.lerp(hip, .25), .062), (*knee, .052), (*(knee.lerp(foot, .35)+Vector((-.012, 0, 0))), .053), (*knee.lerp(foot, .8), .031), (*foot, .029)], slot("Nylon stocking"), 12))
        else:
            keep(limb("Trouser leg", [(*hip, .098), (*hip.lerp(knee, .5), .088), (*knee, .073), (*knee.lerp(foot, .55), .070), (*(foot+Vector((0, 0, .015))), .069), (*(foot+Vector((0, 0, -.018))), .070)], legs, 14, 4, 1.08, 2.3))
        pitch = -.10 if ahead > 0 else .42
        sole = []
        for d, r, h in ((-.075, .030, .032), (-.055, .038, .044), (.02, .040, .046), (.09, .046, .034), (.15, .040, .026), (.185, .020, .018)):
            spot = Vector((d, 0, h*.5-.045))
            sole.append([foot + Vector((0, 0, -.01)) + Matrix.Rotation(pitch, 3, "Y") @ (spot + Vector((0, p, q))) for p, q in superellipse(r, h, 2.6, 14)])
        keep(loft("Shoe", sole, shoe))
        reach = -ahead*stride*.95
        joint = Vector((lean, s*(.160 if woman else .196), 1.405 if not woman else 1.360))
        elbow = joint + Vector((reach*.40-.03, s*.045, -.285))
        wrist = elbow + Vector((reach*.55+.055, -s*.012, -.235))
        big = .88 if woman else 1
        keep(limb("Sleeve", [(*(joint+Vector((0, -s*.055, .026))), .036*big), (*joint, .062*big), (*joint.lerp(elbow, .5), .058*big), (*elbow, .051*big), (*elbow.lerp(wrist, .6), .045*big), (*wrist, .040*big)], coat, 14, 4, 1.05))
        keep(limb("Hand", [(*wrist, .026*big), (*(wrist+Vector((.010, 0, -.045))), .040*big), (*(wrist+Vector((.022, 0, -.090))), .034*big), (*(wrist+Vector((.030, 0, -.130))), .012*big)], skin, 10, 3, .60))
        if bag and s == (1 if phase > 0 else -1):
            grip = wrist + Vector((.02, s*.01, -.09))
            if bag == "case":
                keep(block("Briefcase", grip+Vector((0, 0, -.175)), (.40, .085, .28), slot("Worn chestnut leather"), .018))
                keep(tube("Case handle", [grip+Vector((-.06, 0, -.035)), grip+Vector((-.05, 0, .004)), grip+Vector((.05, 0, .004)), grip+Vector((.06, 0, -.035))], .009, shoe))
            elif bag == "purse":
                keep(block("Handbag", grip+Vector((0, 0, -.190)), (.235, .085, .165), shoe, .022))
                keep(tube("Bag strap", [grip+Vector((-.085, 0, -.11)), grip+Vector((-.05, 0, 0)), grip+Vector((.05, 0, 0)), grip+Vector((.085, 0, -.11))], .007, shoe))
            else:
                keep(block("Grocery sack", grip+Vector((.02, 0, -.21)), (.27, .17, .36), slot("Corrugated card"), .012))
    # Rows: height, forward offset, half depth, half width.
    if woman:
        rows = [(.50, .020, .232, .232), (.62, .014, .212, .222), (.80, .006, .170, .197), (.93, 0, .135, .178), (1.03, .003, .108, .138),
                (1.10, .008, .106, .134), (1.22, .022, .128, .156), (1.32, .020, .118, .168), (1.395, .008, .088, .166), (1.435, .004, .060, .105), (1.455, .006, .048, .060)]
        split = 4
    else:
        rows = [(.80, 0, .142, .192), (.90, 0, .140, .186), (1.02, .004, .124, .172), (1.14, .012, .130, .186), (1.28, .020, .136, .208),
                (1.37, .014, .118, .216), (1.425, .006, .092, .196), (1.462, .002, .066, .118), (1.485, .004, .054, .066)]
        split = 0
    rings = [[Vector((f+lean*(z-.8)+p, q, z)) for p, q in superellipse(d, w, 2.35, 28)] for z, f, d, w in [tuple(r) for r in smooth_rows(rows, 3)]]
    if split:
        cut = split*3
        keep(loft("Skirt", rings[:cut+1], legs))
        keep(loft("Jacket", rings[cut-1:], coat))
        belt = [v*1.0 for v in rings[cut]]
        keep(tube("Belt", belt+[belt[0]], .011, shoe))
    else:
        keep(loft("Jacket", rings, coat))
    chest = .155+lean*.5
    keep(loft("Shirt front", [[Vector((chest-.006+a*.2-(z-1.2)*.12, b, z)) for a, b in superellipse(.02, w, 2, 10)] for z, w in ((1.16, .003), (1.28, .030), (1.40, .050), (1.468, .045))], shirt))
    if not woman:
        keep(loft("Tie", [[Vector((chest+.004+a*.2-(z-1.2)*.12, b, z)) for a, b in superellipse(.02, w, 3, 8)] for z, w in ((1.17, .010), (1.30, .017), (1.42, .010), (1.462, .014))], slot(rng.choice(("Rose wool", "Navy serge", "Oxblood lacquer")))))
        for s in (-1, 1):
            keep(mesh("Lapel", [Vector((chest+.010-(z-1.2)*.12, s*q, z)) for z, q in ((1.16, .002), (1.30, .030), (1.45, .050), (1.40, .098), (1.345, .085), (1.33, .096))], [tuple(range(6))[::s]], coat))
    head = Vector((lean*1.2+.014, 0, 1.485 if not woman else 1.455))
    keep(limb("Neck", [(head.x-.022, 0, head.z-.05, .056), (head.x-.012, 0, head.z+.02, .050), (head.x-.004, 0, head.z+.075, .052)], skin, 14))
    skull = [(.012, .040, .022, .020), (.030, .060, .038, .020), (.065, .082, .056, .012), (.105, .094, .068, .004), (.150, .099, .074, -.002), (.195, .097, .074, -.006), (.232, .080, .062, -.008), (.256, .046, .036, -.008), (.264, .006, .005, -.008)]
    keep(loft("Head", [[head + Vector((f+p, q, z)) for p, q in superellipse(d, w, 2.1, 22)] for z, d, w, f in [tuple(r) for r in smooth_rows(skull, 3)]], skin))
    keep(limb("Nose", [(head.x+.088, 0, head.z+.140, .008), (head.x+.108, 0, head.z+.108, .014), (head.x+.094, 0, head.z+.094, .012)], skin, 8, 3))
    for s in (-1, 1):
        keep(limb("Ear", [(head.x-.008, s*.072, head.z+.145, .010), (head.x-.012, s*.080, head.z+.125, .017), (head.x-.006, s*.073, head.z+.095, .009)], skin, 8, 2))
        keep(block("Brow", head+Vector((.092, s*.032, .150)), (.012, .034, .007), hair, .002))
        keep(block("Eye", head+Vector((.090, s*.032, .132)), (.010, .022, .009), slot("Midnight ink"), .002))
    if woman:
        cap = [(.045, .070, .078, -.045), (.085, .100, .100, -.034), (.150, .118, .110, -.026), (.215, .116, .106, -.022), (.265, .095, .086, -.022), (.298, .055, .050, -.022), (.306, .008, .008, -.022)]
        keep(loft("Set hair", [[head + Vector((f+p-(.03 if p > 0 and z < .17 else 0)*p/.1, q, z)) for p, q in superellipse(d, w, 2.1, 24)] for z, d, w, f in [tuple(r) for r in smooth_rows(cap, 3)]], hair))
    else:
        cap = [(.060, .046, .060, -.052), (.110, .066, .077, -.040), (.165, .090, .081, -.018), (.215, .098, .080, -.010), (.252, .080, .066, -.010), (.274, .044, .038, -.010), (.281, .006, .006, -.010)]
        keep(loft("Cropped hair", [[head + Vector((f+p, q, z)) for p, q in superellipse(d, w, 2.1, 22)] for z, d, w, f in [tuple(r) for r in smooth_rows(cap, 3)]], hair))
        keep(loft("Collar", [[head + Vector((-.008+p, q, z)) for p, q in superellipse(r, r, 2, 18)] for z, r in ((-.030, .066), (.006, .060))], shirt))
    if hat:
        felt = slot(hat)
        brim = []
        for r, z in ((.092, .186), (.150, .180), (.163, .186), (.160, .191), (.120, .189), (.094, .196)):
            brim.append([head + Vector((-.004+a*1.10, b*.92, z - .016*(a/.16) + .018*(abs(b)/.15)**2)) for a, b in superellipse(r, r, 2, 28)])
        keep(loft("Hat brim", brim, felt))
        keep(loft("Hat crown", [[head + Vector((-.004+a*1.10, b*(.92 if z < .26 else .80), z - (.014 if abs(b) < .03 and z > .28 else 0))) for a, b in superellipse(r, r, 2.2, 28)] for z, r in ((.188, .098), (.225, .095), (.265, .088), (.295, .076), (.304, .050), (.296, .006))], felt))
        ring = [head + Vector((-.004+a*1.10, b*.92, .203)) for a, b in superellipse(.100, .100, 2.2, 24)]
        keep(tube("Hat band", ring+[ring[0]], .010, shoe))
    move = Matrix.Translation((x, y, road_height(y)+.004)) @ Matrix.Rotation(heading, 4, "Z") @ Matrix.Scale(height, 4)
    bpy.context.view_layer.update()
    for obj in made:
        obj.matrix_world = move @ obj.matrix_world


# ---- Frontages -------------------------------------------------------------

def wall(x0, x1, z0, z1, brick, y=FRONT, depth=.9):
    if x1-x0 > .01 and z1-z0 > .01:
        slab("Brick wall", ((x0+x1)/2, y+depth/2, (z0+z1)/2), (x1-x0, depth, z1-z0), brick, 0, grain=(0, 2), scale=(2.44, 2.44))


def frontage(x0, width, sign, scene, brick, trim, panel, awning=None, columns=3, escape=False, lintel="flat"):
    x1, mid = x0+width, x0+width/2
    stone, dark, chrome = slot("Weathered limestone"), slot("Wheel arch"), slot("Satin aluminum")
    # Upstairs: brick piers and spandrels around real openings, so the reveals catch the light.
    bays = [x0+width*(i+.5)/columns for i in range(columns)]
    floor, tall, wide = 0, 1.80, .98
    rows = (4.72, 7.95)
    edges = [3.95] + [v for z in rows for v in (z, z+tall)] + [11.0]
    for a, b in zip(edges[::2], edges[1::2]):
        wall(x0, x1, a, b, brick)
    for z in rows:
        stops = [x0] + [v for c in bays for v in (c-wide/2, c+wide/2)] + [x1]
        for a, b in zip(stops[::2], stops[1::2]):
            wall(a, b, z, z+tall, brick)
        for c in bays:
            k = rng.randrange(8)
            card("Sash window", [(c-wide/2, FRONT+.16, z+tall), (c+wide/2, FRONT+.16, z+tall), (c+wide/2, FRONT+.16, z), (c-wide/2, FRONT+.16, z)],
                 slot("Sash window print"), (k/8, 0, (k+1)/8, 1), cuts=1)
            for dx in (-wide/2+.03, wide/2-.03):
                slab("Sash stile", (c+dx, FRONT+.12, z+tall/2), (.06, .07, tall), trim, .006)
            for dz, h in ((.035, .07), (tall/2, .055), (tall-.03, .06)):
                slab("Sash rail", (c, FRONT+.12-(.03 if dz == tall/2 else 0), z+dz), (wide, .07, h), trim, .006)
            slab("Muntin", (c, FRONT+.135, z+tall/2), (.022, .03, tall), trim, 0)
            slab("Stone sill", (c, FRONT-.04, z-.06), (wide+.24, .30, .12), stone, .015)
            slab("Stone lintel", (c, FRONT-.012, z+tall+.13), (wide+.30, .10, .26), stone, .010)
            if lintel == "key":
                slab("Keystone", (c, FRONT-.035, z+tall+.16), (.20, .14, .36), stone, .015)
            if rng.random() < .30:
                slab("Window air conditioner", (c, FRONT-.12, z+.24), (.62, .56, .40), slot("Porcelain lacquer"), .02)
                for j in range(6):
                    slab("Condenser louver", (c, FRONT-.404, z+.12+j*.045), (.52, .012, .018), dark, 0)
    # The shopfront.
    pier = .34
    for x in (x0+pier/2, x1-pier/2):
        slab("Shopfront pier", (x, FRONT-.03, 1.55), (pier, .34, 3.10), stone, .02)
        slab("Pier foot", (x, FRONT-.05, .18), (pier+.06, .42, .36), stone, .02)
    slab("Signboard", (mid, FRONT-.10, 3.46), (width-.10, .22, .74), panel, .012)
    card("Painted sign", [(x0+.12, FRONT-.216, 3.76), (x1-.12, FRONT-.216, 3.76), (x1-.12, FRONT-.216, 3.16), (x0+.12, FRONT-.216, 3.16)],
         slot("Shop signs"), (.012, (sign+.05)/8, .988, (sign+.95)/8), cuts=1)
    for z, d, h in ((3.90, .56, .10), (3.99, .70, .09), (4.07, .46, .08)):
        slab("Shop cornice", (mid, FRONT-d/2+.12, z), (width-.02, d, h), stone, .02)
    for i in range(int(width/.42)):
        slab("Cornice block", (x0+.26+i*.42, FRONT-.20, 3.83), (.11, .20, .10), stone, .01)
    left, right = x0+pier, x1-pier
    door = 1.05
    centre = mid + (0 if scene % 2 == 0 else (width/2-pier-door/2-.05)*(1 if scene % 4 == 1 else -1))
    display = [(a, b) for a, b in ((left, centre-door/2), (centre+door/2, right)) if b-a > .3]
    slab("Shop floor", (mid, FRONT+.8, .05), (width-.7, 1.7, .10), slot("Sidewalk"), 0)
    slab("Shop ceiling", (mid, FRONT+.8, 2.98), (width-.7, 1.6, .12), slot("Porcelain lacquer"), 0)
    u = scene % 4/4, scene//4/2
    whole = right-left
    # One lit interior runs behind all the glass, so it shifts against the frames as a real room would.
    card("Shop interior", [(left-.05, FRONT+.85, 2.95), (right+.05, FRONT+.85, 2.95), (right+.05, FRONT+.85, .10), (left-.05, FRONT+.85, .10)],
         slot("Lit shop window"), (u[0]+.002, u[1]+.004, u[0]+.248, u[1]+.496), cuts=1)
    for x in (left-.02, right+.02):
        slab("Interior return", (x, FRONT+.45, 1.5), (.04, .9, 2.9), slot("Porcelain lacquer"), 0)
    for a, b in display:
        c, w = (a+b)/2, b-a
        slab("Bulkhead", (c, FRONT-.02, .31), (w, .20, .52), panel, .012)
        for k in range(max(1, round(w/.75))):
            n = max(1, round(w/.75))
            slab("Bulkhead panel", (a+w*(k+.5)/n, FRONT-.125, .32), (w/n-.12, .02, .34), panel, .006)
        slab("Display sill", (c, FRONT-.05, .60), (w, .30, .06), trim, .010)
        for k in range(rng.randint(3, 5)):    # goods set in the window itself
            gx, h = a+w*(k+.5)/5+.1, rng.uniform(.16, .46)
            slab("Window goods", (gx, FRONT+.26, .63+h/2), (rng.uniform(.14, .30), .16, h), slot(rng.choice(("Rose wool", "Camel coating", "Petrol lacquer", "Porcelain lacquer", "Vermilion ink", "Navy serge"))), .012)
        slab("Plate glass reflection", (c, FRONT+.03, 1.66), (w, .006, 2.06), slot("Street reflection"), 0)
        n = max(1, round(w/1.7))
        for k in range(n+1):
            slab("Shop mullion", (a+w*k/n, FRONT+.0, 1.66), (.055, .09, 2.10), trim, .008)
        for z in (2.38, 2.71):
            slab("Transom bar", (c, FRONT, z), (w, .10, .055), trim, .008)
        for k in range(round(w/.38)+1):
            slab("Transom light bar", (a+w*k/round(w/.38), FRONT+.01, 2.545), (.022, .05, .30), trim, 0)
    # The entrance sits back from the glass.
    for s in (-1, 1):
        slab("Door jamb", (centre+s*(door/2), FRONT+.30, 1.45), (.07, .66, 2.75), trim, .008)
        slab("Door stile", (centre+s*(door/2-.10), FRONT+.62, 1.16), (.11, .05, 2.12), panel, .008)
    for z, h in ((.24, .32), (1.06, .10), (2.16, .13)):
        slab("Door rail", (centre, FRONT+.62, z), (door-.1, .05, h), panel, .008)
    slab("Door light", (centre, FRONT+.63, 1.6), (door-.28, .006, 1.1), slot("Street reflection"), 0)
    rod("Door pull", (centre+door*.28, FRONT+.55, .95), (centre+door*.28, FRONT+.55, 1.25), .018, slot("Warm polished brass"), 10)
    slab("Doorstep", (centre, FRONT+.18, .07), (door+.05, .75, .05), stone, .01)
    if awning:
        canvas(left-.12, right+.12, awning)
    if escape:
        fire_escape(mid-width*.24, mid+width*.30, rows)
    slab("Rain pipe", (x1-.06, FRONT-.08, 7.3), (.11, .11, 6.4), slot("Office green steel"), .03)


def canvas(x0, x1, tone):
    """A dropped awning: striped duck on a pipe frame, sagging a little between the ribs, with a scalloped skirt."""
    n = round((x1-x0)/.30)
    high, low, out = 2.98, 2.36, 1.28
    for i in range(n):
        a, b = x0+(x1-x0)*i/n, x0+(x1-x0)*(i+1)/n
        cloth = slot("Awning canvas") if i % 2 else tone
        rows = []
        for t in (0, .25, .5, .75, 1):
            sag = -.045*sin(pi*t)
            rows.append([Vector((x, FRONT-.22-out*t, high+(low-high)*t+sag)) for x in (a, b)])
        verts = [v for row in rows for v in row]
        obj = mesh("Awning stripe", verts, [(2*k, 2*k+1, 2*k+3, 2*k+2) for k in range(4)], cloth)
        obj.modifiers.new("Canvas", "SOLIDIFY").thickness = .012
        y, c, r = FRONT-.22-out, (a+b)/2, (b-a)/2
        skirt = [(a, y, low), (b, y, low), (b, y, low-.15)] + [(c+r*cos(t*pi/6), y, low-.15-r*.55*sin(t*pi/6)) for t in range(1, 6)] + [(a, y, low-.15)]
        obj = mesh("Awning skirt", skirt, [tuple(range(len(skirt)))], cloth)
        obj.modifiers.new("Canvas", "SOLIDIFY").thickness = .010
    for x in (x0+.03, x1-.03):
        rod("Awning arm", (x, FRONT-.22, 2.30), (x, FRONT-.22-out, low-.01), .014, slot("Office green steel"), 8)


def fire_escape(x0, x1, rows):
    iron = slot("Black ironwork")
    for z in [r-.34 for r in rows]:
        for k in range(9):
            slab("Platform slat", ((x0+x1)/2, FRONT-.12-k*.115, z), (x1-x0, .05, .025), iron, 0)
        for y in (FRONT-.06, FRONT-1.10):
            slab("Platform beam", ((x0+x1)/2, y, z-.05), (x1-x0, .05, .09), iron, 0)
        for h in (.50, .95):
            tube("Escape rail", [(x0, FRONT-.05, z+h), (x0, FRONT-1.10, z+h), (x1, FRONT-1.10, z+h), (x1, FRONT-.05, z+h)], .017, iron).data.bevel_resolution = 0
        for i in range(round((x1-x0)/.15)+1):
            slab("Baluster", (x0+i*.15, FRONT-1.10, z+.48), (.016, .016, .95), iron, 0)
        for s in (x0, x1):
            tube("Bracket", [(s, FRONT-.03, z-.85), (s, FRONT-1.05, z-.05)], .018, iron).data.bevel_resolution = 0
    a, b = rows[0]-.34, rows[1]-.34
    for y in (FRONT-.42, FRONT-.92):
        tube("Stair stringer", [(x0+.35, y, a), (x1-.55, y, b)], .030, iron).data.bevel_resolution = 0
        tube("Stair rail", [(x0+.35, y, a+.85), (x1-.55, y, b+.85)], .014, iron).data.bevel_resolution = 0
    for i in range(16):
        t = (i+.5)/16
        slab("Stair tread", (x0+.35+(x1-x0-.9)*t, FRONT-.67, a+(b-a)*t), (.20, .50, .025), iron, 0)


# ---- The street itself -----------------------------------------------------

def meter(x, y, face):
    steel, trim, ink = slot("Office green steel"), slot("Satin aluminum"), slot("Midnight ink")
    rod("Meter post", (x, y, 0), (x, y, 1.08), .030, steel, 20)
    lathe("Meter foot", (x, y, 0), [(.075, 0), (.077, .014), (.048, .030), (.036, .06), (.031, .12)], steel, 24)
    rows = [(1.06, .036, .036), (1.09, .060, .050), (1.14, .066, .056), (1.23, .068, .058), (1.28, .078, .060), (1.33, .076, .058), (1.375, .056, .044), (1.395, .020, .016)]
    loft("Meter housing", [[Vector((x+a, y+b, z)) for a, b in superellipse(w, d, 2.8, 24)] for z, w, d in rows], trim)
    for s in (-1, 1):
        n = Vector((0, s, 0))
        c = Vector((x, y, 1.315))
        dial = [c + n*.058 + Vector((.058*cos(t*pi/12), 0, .050*sin(t*pi/12)-.012)) for t in range(13)]
        mesh("Meter window", dial, [tuple(range(13))[::-s]], slot("Shirt cotton"))
        slab("Meter flag", c+n*.0595+Vector((.018, 0, .004)), (.045, .002, .022), slot("Vermilion ink"), 0)
        slab("Coin plate", Vector((x, y+s*.057, 1.20)), (.074, .010, .090), slot("Bright chrome"), .006)
        slab("Coin slot", Vector((x-.012, y+s*.0635, 1.215)), (.005, .003, .030), ink, 0)
        lathe("Meter key", Vector((x+.012, y+s*.060, 1.175)), [(.016, 0), (.016, .014), (.001, .015)], slot("Bright chrome"), 16, axis=n)


def furniture():
    group("Street furniture")
    iron, brass = slot("Office green steel"), slot("Warm polished brass")
    meter(.66, NEAR_CURB-.45, -1)
    for x in (-11.8, -5.6, 3.2, 7.6):
        meter(x, FAR_CURB+.45, -1)
    for x in (-9.6, 5.3):     # street lamps on fluted posts
        lathe("Lamp post foot", (x, FAR_CURB+.5, 0), [(.20, 0), (.21, .10), (.16, .16), (.17, .62), (.12, .72), (.085, .85)], iron, 20)
        lathe("Lamp post", (x, FAR_CURB+.5, .8), [(.080, 0), (.062, 3.2), (.050, 6.6)], iron, 16)
        tube("Lamp arm", [(x, FAR_CURB+.5, 7.2), (x, FAR_CURB+.2, 7.7), (x, FAR_CURB-.5, 7.95), (x, FAR_CURB-1.4, 7.9)], .034, iron)
        lathe("Lamp head", (x, FAR_CURB-1.5, 7.72), [(.001, 0), (.15, .02), (.20, .09), (.12, .20), (.05, .25)], slot("Porcelain lacquer"), 20)
    x, y = -3.1, FAR_CURB+.65   # mailbox
    loft("Mailbox", [[Vector((x+a, y+b, z)) for a, b in superellipse(w, .26, 6, 28)] for z, w in ((.28, .26), (1.05, .26), (1.20, .245), (1.31, .18), (1.36, .08))], slot("Postal blue"))
    for dx in (-.21, .21):
        for dy in (-.21, .21):
            slab("Mailbox leg", (x+dx, y+dy, .14), (.05, .05, .30), slot("Postal blue"), .006)
    slab("Mail door", (x, y-.262, 1.06), (.36, .02, .20), slot("Vermilion ink"), .008)
    slab("Mail plate", (x, y-.266, .74), (.26, .008, .15), slot("Shirt cotton"), .003)
    x, y = 1.75, FAR_CURB+.55   # hydrant
    lathe("Hydrant", (x, y, 0), [(.15, 0), (.15, .04), (.105, .06), (.10, .48), (.125, .50), (.125, .54), (.105, .56), (.095, .66), (.05, .73), (.035, .74), (.035, .79), (.001, .79)], slot("Vermilion ink"), 24)
    for axis, r, l in ((X, .055, .17), (-X, .055, .17), (-Y, .070, .18)):
        lathe("Hydrant nozzle", Vector((x, y, .44)), [(r, .05), (r, l-.03), (r+.014, l-.028), (r+.014, l), (.001, l+.004)], brass if axis != -Y else slot("Vermilion ink"), 18, axis=axis)
    x, y = -7.4, FAR_CURB+.6    # wire basket
    for z in (.02, .30, .60, .85):
        ring = [(x+(.20+.06*z/.85)*cos(t*tau/20), y+(.20+.06*z/.85)*sin(t*tau/20), z+.02) for t in range(21)]
        tube("Basket hoop", ring, .010, iron).data.bevel_resolution = 0
    for t in range(20):
        a = t*tau/20
        tube("Basket wire", [(x+.20*cos(a), y+.20*sin(a), .02), (x+.26*cos(a), y+.26*sin(a), .87)], .006, iron).data.bevel_resolution = 0
    slab("Basket papers", (x, y, .60), (.30, .28, .34), slot("Shirt cotton"), .05, .4)


def pavement():
    group("Street paving")
    asphalt, walk, curb = slot("Asphalt"), slot("Sidewalk"), slot("Weathered limestone")
    mid = (NEAR_CURB+FAR_CURB)/2
    road = mesh("Road", [(-26, NEAR_CURB, -.13), (24, NEAR_CURB, -.13), (24, mid, -.03), (-26, mid, -.03), (24, FAR_CURB, -.13), (-26, FAR_CURB, -.13)],
                [(0, 1, 2, 3), (3, 2, 4, 5)], asphalt)
    layer = road.data.uv_layers.new()
    for loop in road.data.loops:
        co = road.data.vertices[loop.vertex_index].co
        layer.data[loop.index].uv = (co.x/7.0, (co.y-NEAR_CURB)/(FAR_CURB-NEAR_CURB))
    for a, b in ((4.86, NEAR_CURB-.16), (FAR_CURB+.16, FRONT+.1)):
        n = 2 if b-a < 4.2 else 3
        for k in range(n):
            for i in range(27):
                x = -19.2+i*1.5
                slab("Sidewalk slab", (x, a+(b-a)*(k+.5)/n, -.045), (1.488, (b-a)/n-.012, .09), walk, .006, grain=(0, 1), scale=(1.5+.07*((i*7+k*3) % 5), 1.5))
    for y in (NEAR_CURB-.08, FAR_CURB+.08):
        for i in range(17):
            slab("Curbstone", (-19+i*2.4, y, -.075), (2.39, .16, .16), curb, .018)
    paint = slot("Traffic paint")
    for y in (mid-.11, mid+.11):
        slab("Centre line", (-1, y, -.028), (48, .10, .004), slot("Traffic yellow"), 0)
    for x in range(-19, 14, 6):
        for y in (NEAR_CURB+1.2, FAR_CURB-1.2):
            slab("Stall mark", (x+.4, y, -.108), (.10, 2.2, .010), paint, 0)
    lathe("Manhole", (-2.6, 12.4, -.075), [(.001, .006), (.27, .006), (.29, .010), (.35, .010), (.36, .002)], slot("Black ironwork"), 32)


def avenue():
    pavement()
    pour()
    group("Street frontages")
    m = slot
    x = -19.6
    for args in (
            (5.6, 6, 6, m("Buff brick"), m("Porcelain lacquer"), m("Oxblood lacquer"), m("Oxblood lacquer"), 3),
            (6.0, 0, 0, m("Tenement"), m("Porcelain lacquer"), m("Petrol lacquer"), m("Petrol lacquer"), 3, True),
            (5.4, 2, 2, m("Buff brick"), m("Shirt cotton"), m("Rose wool"), None, 3, False, "key"),
            (6.2, 1, 1, m("Umber brick"), m("Sage lacquer"), m("Office green steel"), m("Office green steel"), 4, True),
            (5.2, 5, 5, m("Tenement"), m("Porcelain lacquer"), m("Navy serge"), m("Navy serge"), 3, False, "key"),
            (6.0, 3, 3, m("Buff brick"), m("Shirt cotton"), m("Vermilion ink"), m("Vermilion ink"), 3, True)):
        frontage(x, *args)
        x += args[0]
    pour()
    furniture()
    pour()
    group("Street cars")
    # Traffic keeps right, so the far lane runs to the left and our own curb to the right.
    car(-8.3, 20.95, pi, m("Porcelain lacquer"), m("Porcelain lacquer"))
    car(.35, 20.95, pi, m("Sage lacquer"), m("Porcelain lacquer"), wagon=True)
    car(6.7, 20.9, pi, m("Oxblood lacquer"), m("Oxblood lacquer"))
    car(-13.6, 17.4, pi, m("Midnight lacquer"), m("Porcelain lacquer"))
    car(4.55, 10.05, 0, m("Petrol lacquer"), m("Porcelain lacquer"))
    group("Street passers-by")
    for args, extra in (
            ((-2.75, 13.0, 0, "Stone gabardine", "Charcoal suiting", "Complexion olive", "Hair black"), dict(stride=.30, bag="case")),
            ((-6.9, 23.6, 0, "Camel coating", "Brown tweed", "Complexion fair", "Hair brown"), dict(hat="Brown tweed")),
            ((-5.95, 24.3, pi, "Stone gabardine", "Stone gabardine", "Complexion fair", "Hair auburn"), dict(woman=True, stride=.20, height=.95, bag="purse")),
            ((-2.2, 23.5, pi/2+.35, "Camel coating", "Camel coating", "Complexion olive", "Hair brown"), dict(woman=True, stride=.18, height=.96, bag="purse")),
            ((-1.35, 24.1, pi, "Charcoal suiting", "Charcoal suiting", "Complexion deep", "Hair black"), dict(hat="Charcoal suiting", stride=.28)),
            ((-.45, 23.7, 0, "Rose wool", "Shirt cotton", "Complexion fair", "Hair auburn"), dict(woman=True, stride=.19, height=.94, bag="sack")),
            ((5.0, 23.9, pi, "Navy serge", "Navy serge", "Complexion deep", "Hair black"), dict(hat="Navy serge", bag="case")),
            ((1.94, 7.75, pi, "Stone gabardine", "Brown tweed", "Complexion fair", "Hair brown"), dict(woman=True, stride=.21, height=.97, bag="purse")),
            ((2.62, 8.05, pi, "Brown tweed", "Navy serge", "Complexion deep", "Hair black"), dict(stride=.27, height=1.02, phase=-1))):
        px, py, heading, coat, legs, skin, hair = args
        person(px, py, heading, m(coat), m(legs), m(skin), m(hair), **extra)
