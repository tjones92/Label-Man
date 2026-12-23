"""The avenue outside the Tier 1 window, in metres. +Y looks out of the shop and the glass stands at y = 4.7.

Everything here is seen through the window from eight to twenty-five metres, so shapes, light and colour carry it.
Groups are named "Street ..." because the game lights them separately from the room.
The cars and the passers-by move, so they are models of their own: see build_street_life.py."""
from math import pi, tau, sin, cos
from random import Random

from mathutils import Vector

import build_office as office
from build_office import card, group, lathe, loft, mesh, superellipse, tube
from storefront_models import X, Y, rod, slot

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
