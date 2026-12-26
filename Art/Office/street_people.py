"""Pedestrians for the avenue: anatomy, faces, hair and early-1960s clothes, sculpted as distance fields.

Each figure is built facing +X with its arms at its sides, 1.75 m tall, then scaled. The game poses the skeleton as it
walks (UI/Office/StreetLife.cs), so this file only has to supply a body, its bones and how the cloth follows them.
Colour is painted on the vertices: nobody is ever seen from closer than the shop door."""
from math import pi, tau
from random import Random

import bpy
import numpy as np
import openvdb
from mathutils import Vector

BONES = {   # name: (parent, head, tail); the left side is +Y
    "pelvis": (None, (0, 0, .95), (0, 0, 1.04)),
    "spine": ("pelvis", (0, 0, 1.04), (0, 0, 1.22)),
    "chest": ("spine", (0, 0, 1.22), (0, 0, 1.47)),
    "neck": ("chest", (-.012, 0, 1.47), (0, 0, 1.57)),
    "head": ("neck", (0, 0, 1.57), (0, 0, 1.75)),
}
for side, s in (("L", 1), ("R", -1)):
    BONES |= {
        f"upperarm.{side}": ("chest", (0, .166*s, 1.425), (-.012, .204*s, 1.145)),
        f"forearm.{side}": (f"upperarm.{side}", (-.012, .204*s, 1.145), (.022, .222*s, .895)),
        f"hand.{side}": (f"forearm.{side}", (.022, .222*s, .895), (.040, .220*s, .72)),
        f"thigh.{side}": ("pelvis", (0, .088*s, .92), (.004, .088*s, .49)),
        f"shin.{side}": (f"thigh.{side}", (.004, .088*s, .49), (0, .088*s, .085)),
        f"foot.{side}": (f"shin.{side}", (0, .088*s, .085), (.115, .092*s, .025)),
        f"toe.{side}": (f"foot.{side}", (.115, .092*s, .025), (.19, .092*s, .02)),
    }


# Modelled with the arms held a little out, so sleeves and coat stay separate cloth. The game lowers them.
SPREAD, SHOULDER = .40, (.140, 1.425)


def spread(p, angle=SPREAD):
    """Swing points on the left or right arm out from the shoulder, or back in with a negative angle."""
    side = np.where(p[1] >= 0, 1, -1)
    y, z = np.abs(p[1])-SHOULDER[0], p[2]-SHOULDER[1]
    c, s = np.cos(angle), np.sin(angle)
    return p[0], side*(SHOULDER[0]+y*c-z*s), SHOULDER[1]+y*s+z*c


for name, (parent, *ends) in BONES.items():
    if "arm" in name or "hand" in name:
        BONES[name] = (parent, *(tuple(float(v) for v in spread(e)) for e in ends))


def tone(text):
    rgb = np.array([int(text[i:i+2], 16)/255 for i in (0, 2, 4)])
    return np.where(rgb <= .04045, rgb/12.92, ((rgb+.055)/1.055)**2.4)


# ---- Distance fields ---------------------------------------------------------

def ellipsoid(p, c, r):
    q = [(a-b)/s for a, b, s in zip(p, c, r)]
    k0 = np.sqrt(q[0]**2+q[1]**2+q[2]**2)
    k1 = np.sqrt((q[0]/r[0])**2+(q[1]/r[1])**2+(q[2]/r[2])**2)
    return k0*(k0-1)/(k1+1e-6)


def cone(p, a, b, ra, rb, flat=1):
    """A tapered limb with round ends. Flat narrows it front to back."""
    a, b = np.array(a, float), np.array(b, float)
    d = b-a
    q = [x-y for x, y in zip(p, a)]
    h = np.clip((q[0]*d[0]+q[1]*d[1]+q[2]*d[2])/d.dot(d), 0, 1)
    return np.sqrt(((q[0]-h*d[0])/flat)**2+(q[1]-h*d[1])**2+(q[2]-h*d[2])**2)-(ra+(rb-ra)*h)


def chain(p, points, k=.02, flat=1):
    out = None
    for (ax, ay, az, ra), (bx, by, bz, rb) in zip(points, points[1:]):
        d = cone(p, (ax, ay, az), (bx, by, bz), ra, rb, flat)
        out = d if out is None else smin(out, d, k)
    return out


def rbox(p, c, half, r):
    q = [np.abs(a-b)-(h-r) for a, b, h in zip(p, c, half)]
    outside = np.sqrt(sum(np.maximum(a, 0)**2 for a in q))
    return outside+np.minimum(np.maximum(q[0], np.maximum(q[1], q[2])), 0)-r


def smin(a, b, k):
    h = np.clip(.5+.5*(b-a)/k, 0, 1)
    return b+(a-b)*h-k*h*(1-h)


def smax(a, b, k):
    return -smin(-a, -b, k)


def curve(z, rows):
    """Smooth interpolation of (z, value) rows."""
    zs, vs = np.array([r[0] for r in rows], float), np.array([r[1] for r in rows], float)
    m = np.gradient(vs, zs)
    i = np.clip(np.searchsorted(zs, z)-1, 0, len(zs)-2)
    h = zs[i+1]-zs[i]
    t = np.clip((z-zs[i])/h, 0, 1)
    return ((2*t**3-3*t**2+1)*vs[i]+(t**3-2*t**2+t)*h*m[i]+(3*t**2-2*t**3)*vs[i+1]+(t**3-t**2)*h*m[i+1])


def stack(p, rows, power=2.3):
    """A torso, coat or skirt from sections of (height, front, back, half width)."""
    x, y, z = p
    front, back, wide = (curve(z, [(r[0], r[k]) for r in rows]) for k in (1, 2, 3))
    middle, deep = (front-back)/2, (front+back)/2
    e = ((np.abs(x-middle)/deep)**power+(np.abs(y)/wide)**power)**(1/power)
    d = (e-1)*np.minimum(deep, wide)
    return np.maximum(d, np.maximum(rows[0][0]-z, z-rows[-1][0]))


def ramp(a, b, x):
    t = np.clip((x-a)/(b-a), 0, 1)
    return t*t*(3-2*t)


def bump(x, width):
    return np.exp(-(x/width)**2)


class Wander:
    """Smooth random variation, cheap enough to evaluate anywhere."""
    def __init__(self, seed, waves=7):
        r = np.random.default_rng(seed)
        self.k = r.normal(0, 1, (waves, 3))
        self.phase = r.uniform(0, tau, waves)

    def __call__(self, p, frequency):
        return sum(np.sin(frequency*(k[0]*p[0]+k[1]*p[1]+k[2]*p[2])+f) for k, f in zip(self.k, self.phase))/len(self.k)**.5


# ---- The figure --------------------------------------------------------------

class Figure:
    def __init__(self, name, seed, height, skin, hair, top, bottom, **look):
        self.name, self.height, self.rng = name, height, Random(seed)
        self.wander = Wander(seed)
        self.skin, self.hair, self.top, self.bottom = tone(skin), tone(hair), tone(top), tone(bottom)
        self.look = dict(woman=False, wear="suit", stout=0, age=0, shirt="e4e0d4", tie="6e2b2b", shoes="2a1d16", cut="short", hat=None,
                         hat_tone="4a4238", bag=None, bag_tone="5a3620", trim=None, stocking="b08664", lips=None, scarf="b23a34",
                         face=(0, 0, 0)) | look
        self.pieces = []

    def __getattr__(self, key):
        look = self.__dict__.get("look", {})
        if key in look:
            return look[key]
        raise AttributeError(key)

    def cast(self, field, low, high, voxel, material, paint, weigh, triangles, arm=False):
        """Mesh one distance field, paint it and bind it to the bones."""
        low, high = np.array(low), np.array(high)
        count = np.ceil((high-low)/voxel).astype(int)+1
        axes = [(low[k]+voxel*np.arange(count[k])).astype(np.float32) for k in range(3)]
        p = (axes[0][:, None, None], axes[1][None, :, None], axes[2][None, None, :])
        values = np.broadcast_to(field(p), tuple(count)).astype(np.float32)
        grid = openvdb.FloatGrid(1.0)
        grid.copyFromArray(np.ascontiguousarray(values))
        points, quads = grid.convertToQuads(0.0)
        points = points*voxel+low
        data = bpy.data.meshes.new(f"{self.name} {material}")
        data.from_pydata(points.tolist(), [], quads.tolist())
        obj = bpy.data.objects.new(data.name, data)
        bpy.context.scene.collection.objects.link(obj)
        triangles = int(triangles*.55)
        if len(quads)*2 > triangles:
            thin = obj.modifiers.new("Thin", "DECIMATE")
            thin.ratio = triangles/(len(quads)*2)
            thin.use_collapse_triangulate = True
            depsgraph = bpy.context.evaluated_depsgraph_get()
            thinned = bpy.data.meshes.new_from_object(obj.evaluated_get(depsgraph))
            obj.modifiers.clear()
            obj.data = thinned
            bpy.data.meshes.remove(data)
            data = thinned
        if data.attributes.get("normal_test"):
            data.attributes.remove(data.attributes["normal_test"])
        data.polygons.foreach_set("use_smooth", [True]*len(data.polygons))
        co = np.empty(len(data.vertices)*3)
        data.vertices.foreach_get("co", co)
        co = co.reshape(-1, 3)
        q = (co[:, 0], co[:, 1], co[:, 2])
        rgb = np.clip(paint(q), 0, 1)
        shade = data.color_attributes.new("Color", "FLOAT_COLOR", "POINT")
        rgb = np.where(rgb <= .0031308, rgb*12.92, 1.055*rgb**(1/2.4)-.055)     # stored as sRGB: eight bits hold dark cloth better so
        shade.data.foreach_set("color", np.column_stack((rgb, np.ones(len(rgb)))).ravel())
        data.color_attributes.active_color = shade
        data.materials.append(bpy.data.materials[material])
        total = None
        weights = weigh(q)
        total = sum(weights.values())
        for bone, w in weights.items():
            groups = obj.vertex_groups.new(name=bone)
            w = np.broadcast_to(w/total, (len(co),))
            for i in np.nonzero(w > .004)[0]:
                groups.add([int(i)], float(w[i]), "REPLACE")
        if arm:     # made hanging straight, then swung out to where the sleeves are
            data.vertices.foreach_set("co", np.column_stack(spread(q)).ravel())
            data.update()
        self.pieces.append(obj)
        return obj

    # -- How cloth and flesh follow the bones

    def torso_weights(self, p):
        z = p[2]
        a, b, c = ramp(.96, 1.10, z), ramp(1.14, 1.30, z), ramp(1.45, 1.53, z)
        return {"pelvis": 1-a, "spine": a*(1-b), "chest": b*(1-c), "neck": c}

    def arm_weights(self, p, s):
        side = "L" if s > 0 else "R"
        z = p[2]
        elbow, wrist = ramp(1.195, 1.095, z), ramp(.915, .875, z)
        return {f"upperarm.{side}": 1-elbow, f"forearm.{side}": elbow*(1-wrist), f"hand.{side}": wrist}

    def leg_weights(self, p, s):
        side = "L" if s > 0 else "R"
        z = p[2]
        knee, ankle = ramp(.545, .435, z), ramp(.115, .070, z)
        toe = ramp(.095, .125, p[0])*ankle
        return {f"thigh.{side}": 1-knee, f"shin.{side}": knee*(1-ankle), f"foot.{side}": ankle-toe, f"toe.{side}": toe}

    def hang(self, p, base, top, bottom, follow):
        """Cloth that hangs past the hips swings partly with each thigh."""
        t = ramp(top, bottom, p[2])*follow
        left = ramp(-.085, .085, p[1])
        out = {k: v*(1-t) for k, v in base.items()}
        out["thigh.L"] = out.get("thigh.L", 0)+t*left
        out["thigh.R"] = out.get("thigh.R", 0)+t*(1-left)
        return out

    # -- Head

    def head_field(self, p, detail=True):
        x, y, z = p[0], p[1], p[2]-1.525
        ay = np.abs(y)
        q = (x, y, z)
        m = (x, ay, z)
        woman = self.woman
        slim, long, nose = self.face
        w = 1+slim
        soft = .93 if woman else 1
        d = ellipsoid(q, (-.012, 0, .146), (.097, .0755, .082))
        d = smin(d, ellipsoid(q, (.028, 0, .080+long), (.062, .057*w*soft, .078)), .022)
        jaw = cone(m, (.070-.004*woman, 0, .018-long), (.004, .047*w*soft, .046), .0180*soft, .0135)
        d = smin(d, jaw, .030)
        d = smin(d, ellipsoid(q, (.066, 0, .050), (.028, .032, .032)), .016)
        d = smin(d, ellipsoid(m, (.056, .046*w, .093), (.020, .017, .014)), .018)
        d = smin(d, cone(q, (.030, 0, .012), (-.035, 0, .02), .024, .03), .03)
        neck = cone(q, (-.022, 0, .06), (-.026, 0, -.10), .0545*(.84 if woman else 1), .058*(.86 if woman else 1))
        d = smin(d, neck, .016)
        if not woman:
            d = smin(d, cone(m, (.080, .010, .130), (.076, .040, .131), .010, .008), .010)
        if not detail:
            return d
        d = smax(d, -ellipsoid(m, (.099, .0325, .1155), (.020, .019, .0115)), .012)
        bridge = cone(q, (.0855, 0, .124), (.1085+nose, 0, .083), .0062, .0088 if woman else .0102)
        d = smin(d, bridge, .008)
        d = smin(d, ellipsoid(m, (.0950+nose*.6, .0100, .0780), (.012, .0070, .0065)), .010)
        d = smin(d, ellipsoid(m, (.0785, .0325, .1145), (.0125, .0135, .0120)), .0025)
        full = 1.15 if woman else 1
        d = smin(d, ellipsoid(q, (.0905, 0, .0535), (.0085, .0235, .0052*full)), .004)
        d = smin(d, ellipsoid(q, (.0895, 0, .0435), (.0090, .0200, .0062*full)), .004)
        d = d+.0035*bump(z-.0486, .0022)*bump(y, .021)*(x > .07)
        ear = smax(ellipsoid(m, (-.010, .0790, .1020), (.0185, .0085, .0310)), -ellipsoid(m, (-.006, .0890, .1040), (.0110, .0060, .0190)), .004)
        d = smin(d, ear, .006)
        if self.age:
            d = d+.0022*self.age*bump(ay-.036-.25*(.075-z), .005)*bump(z-.064, .02)*(x > .05)
        return d

    def head(self):
        skin = self.skin
        blush = np.array([1.12, .84, .80])

        def paint(p):
            x, y, z = p[0], p[1], p[2]-1.525
            ay = np.abs(y)
            c = np.repeat(skin[None], len(x), 0)*(1+.05*self.wander(p, 60))[:, None]
            c *= 1+(blush-1)*(.7*bump(ay-.042, .018)*bump(z-.083, .02)*(x > .03) + .5*bump(ay, .013)*bump(z-.082, .012)*(x > .09))[:, None]
            socket = bump(ay-.0325, .022)*bump(z-.117, .012)*(x > .055)
            c *= (1-.34*socket)[:, None]
            c *= (1-.30*bump(z+.006, .022)*(x > -.02))[:, None]                # under the jaw
            if not self.woman:
                beard = ramp(.075, .055, z)*ramp(.000, .03, x)*(z > -.01)
                c *= 1-beard[:, None]*np.array([.20, .16, .12])
            front = x > .072
            white = front & (((ay-.0325)/.0115)**2+((z-.1140)/.0052)**2 < 1)
            c[white] = (.36, .33, .30)
            iris = white & (((ay-.0325)/.0064)**2+((z-.1142)/.0066)**2 < 1)
            c[iris] = (.035, .025, .018)
            lash = front & (((ay-.0330)/.0145)**2+((z-.1200)/.0024)**2 < 1)
            c[lash] = c[lash]*.16
            arch = .1335+.004*bump(ay-.036, .014)+(.003 if self.woman else 0)
            brow = (x > .060) & (np.abs(z-arch) < (.0024 if self.woman else .0040)) & (ay > .014) & (ay < .050)
            c[brow] = c[brow]*.25+self.hair*.75
            lips = (x > .078) & ((y/.0225)**2+((z-.0485)/.0112)**2 < 1)
            lip = tone(self.lips) if self.lips else skin*np.array([.80, .56, .54])
            c[lips] = lip
            c[lips & (np.abs(z-.0486) < .0014)] *= .35
            return c

        def weigh(p):
            b = ramp(1.500, 1.560, p[2]+.25*np.maximum(p[0], 0))
            a = ramp(1.425, 1.475, p[2])
            return {"chest": 1-a, "neck": a*(1-b), "head": b}

        self.cast(self.head_field, (-.13, -.105, 1.42), (.135, .105, 1.765), .0030, "Street skin", paint, weigh, 8000)

    def coiffure(self):
        style = self.cut
        if style == "bald":
            return
        strand = self.wander

        def field(p):
            x, y, z = p[0], p[1], p[2]-1.525
            ay = np.abs(y)
            q, m = (x, y, z), (x, ay, z)
            skull = ellipsoid(q, (-.012, 0, .146), (.097, .0755, .082))
            if style in ("short", "crop", "wave", "slick"):
                thick = {"short": .0105, "crop": .0070, "wave": .0125, "slick": .0060}[style]
                d = skull-thick*(.55+.45*ramp(.10, .19, z))
                if style in ("short", "wave"):
                    lift = .010 if style == "short" else .020
                    d = smin(d, ellipsoid(q, (.040, -.012, .200+lift*.4), (.052, .056, .024+lift*.5)), .02)
                    d = d+.006*bump(y-.034, .0035)*ramp(.0, .03, x+.05)*(z > .17)     # the parting
                line = np.interp(x, (-.10, -.055, -.026, -.004, .014, .034, .055, .078, .10), (.036, .040, .074, .108, .096, .126, .152, .166, .172))
                d = smax(d, line-z, .006)
                comb = .0024*np.sin(ay*640+9*strand((x*.4, y, z), 40)+60*x) if style != "crop" else .0014*strand(q, 420)
                return d+comb*ramp(.05, .12, z)
            if style == "scarf":
                d = skull-.016
                d = smin(d, ellipsoid(q, (-.035, 0, .150), (.100, .092, .090)), .02)
                d = smin(d, cone(m, (-.010, .080, .11), (.040, .030, -.004), .016, .014), .03)
                d = smin(d, ellipsoid(q, (.060, 0, -.012), (.018, .030, .014)), .012)
                d = smax(d, -ellipsoid(q, (.098, 0, .085), (.070, .0585, .083)), .008)
                return d+.0024*np.sin(150*(z*.7+x)+2*strand(q, 30))
            # Set hair: built up over the crown, and turned under or flicked out at the ends.
            if style == "bouffant":
                d = ellipsoid(q, (-.026, 0, .172), (.112, .098, .090))
                d = smin(d, ellipsoid(m, (-.020, .074, .092), (.052, .030, .056)), .03)
                d = smin(d, ellipsoid(q, (-.078, 0, .095), (.048, .072, .060)), .03)
                d = smin(d, cone(m, (-.066, .040, .040), (.012, .088, .046), .021, .017), .016)
            elif style == "flip":
                d = ellipsoid(q, (-.024, 0, .164), (.106, .092, .086))
                d = smin(d, ellipsoid(m, (-.022, .072, .070), (.052, .027, .078)), .025)
                d = smin(d, ellipsoid(q, (-.082, 0, .060), (.040, .070, .080)), .03)
                d = smin(d, cone(m, (-.082, .030, .002), (.004, .100, .010), .018, .013), .014)
            else:   # short curls close to the head
                d = skull-.017
                d = smin(d, ellipsoid(m, (-.022, .066, .092), (.052, .028, .048)), .02)
                d = smin(d, ellipsoid(q, (-.072, 0, .085), (.042, .066, .055)), .02)
                d = d+.0050*np.sin(95*x+3*strand(q, 25))*np.sin(95*z+2*strand((z, x, y), 30))*np.sin(80*y)
            d = smin(d, ellipsoid(q, (.052, -.018, .184), (.044, .058, .024)), .018)          # swept fringe
            d = smax(d, -ellipsoid(q, (.101, .003, .082), (.076, .0575, .0835)), .010)
            wave = .0022*np.sin(230*(z+.45*x)*.5+260*ay*.6+3*strand(q, 22))+.0012*np.sin(700*(ay+.5*z)+6*strand(q, 30))
            return d+wave

        def paint(p):
            x, y, z = p[0], p[1], p[2]-1.525
            base = tone(self.scarf) if style == "scarf" else self.hair
            c = np.repeat(base[None], len(x), 0)
            if style == "scarf":
                dots = (np.sin(260*y+130*z)*np.sin(260*z-130*x) > .82)
                c[dots] = (.75, .70, .60)
                return c*(1+.10*np.sin(150*(z*.7+x)))[:, None]
            streak = .16*np.sin(np.abs(y)*640+9*strand((x*.4, y, z), 40)+60*x)+.14*strand(p, 90)
            crown = .55*bump(z-.205+.4*np.abs(x), .022)
            return c*(1+streak+crown)[:, None]*(.62+.38*ramp(.02, .15, z))[:, None]

        self.cast(field, (-.16, -.135, 1.49), (.125, .135, 1.815), .0034, "Street cloth" if style == "scarf" else "Street hair", paint,
                  lambda p: {"head": np.ones(len(p[0]))}, 4200)

    def headgear(self):
        kind = self.hat
        if not kind:
            return
        felt = tone(self.hat_tone)

        def field(p):
            x, y, z = p[0]+.008, p[1], p[2]-1.525
            q = (x, y, z-.10*x)
            z = z-.10*x
            if kind == "fedora":
                r = np.sqrt((x/1.17)**2+y**2)
                a = np.arctan2(y, x)
                level = .170-.012*np.cos(a)*ramp(.09, .15, r)+.017*np.abs(np.sin(a))**2*ramp(.10, .15, r)
                brim = smax(np.abs(z-level)-.0036, r-.142, .003)
                crown = stack(q, [(.165, .106, .108, .092), (.200, .104, .107, .090), (.240, .095, .101, .083), (.268, .078, .088, .070), (.279, .060, .070, .052)], 2.1)
                crown = crown+.016*bump(y, .016)*ramp(.235, .28, z)+.010*bump(np.abs(y)-.052, .014)*ramp(.05, .085, x)*ramp(.215, .25, z)
                band = smax(crown-.0028, np.abs(z-.187)-.014, .002)
                return np.minimum(smin(brim, crown, .006), band)
            if kind == "cap":
                crown = ellipsoid(q, (.004, 0, .190), (.122, .103, .042))
                crown = smin(crown, ellipsoid(q, (-.012, 0, .175), (.102, .083, .040)), .012)
                peak = smax(ellipsoid(q, (.085, 0, .168), (.056, .070, .010)), .05-x, .004)
                return smin(crown, peak, .006)
            # A pillbox set back on the hair.
            z2 = z+.42*x+.0
            r = np.sqrt((x+.030)**2+y**2)
            return smax(smax(r-.076, z2-.262, .008), .205-z2, .004)

        def paint(p):
            c = np.repeat(felt[None], len(p[0]), 0)*(1+.10*self.wander(p, 45))[:, None]
            if kind == "fedora":
                z = p[2]-1.525-.10*(p[0]+.008)
                r = np.sqrt(((p[0]+.008)/1.17)**2+p[1]**2)
                c[(np.abs(z-.187) < .0145) & (r < .1025)] *= .32
                c *= (1-.45*((z < .168) & (r < .135)))[:, None]
            if kind == "cap":
                c *= (1+.12*np.sign(np.sin(420*p[1]))*np.sign(np.sin(420*p[0])))[:, None]
            return c

        self.cast(field, (-.185, -.16, 1.64), (.185, .16, 1.835), .0036, "Street cloth", paint, lambda p: {"head": np.ones(len(p[0]))}, 3000)

    # -- Hands, legs, shoes

    def hands(self):
        big = .86 if self.woman else 1
        glove = self.look.get("gloves")
        for s in (1, -1):
            wrist, tip = np.array((.022, .222*s, .895)), np.array((.040, .220*s, .72))
            down = (tip-wrist)/np.linalg.norm(tip-wrist)
            inward, ahead = np.array([0, -s, 0]), np.array([1, 0, 0])
            holding = self.bag and s == self.bag_side

            def field(p, wrist=wrist, down=down, inward=inward, holding=holding):
                at = lambda a, b, c: tuple(wrist+big*(down*a+ahead*b+inward*c))
                d = cone(p, at(-.05, -.002, 0), at(.012, 0, 0), .029*big, .025*big)
                palm = smin(cone(p, at(.028, -.014, .002), at(.082, -.020, .004), .016*big, .0125*big),
                            cone(p, at(.028, .014, .002), at(.086, .020, .004), .017*big, .0125*big), .016)
                d = smin(d, palm, .018)
                for k in range(4):
                    b = -.0285+.0190*k
                    long = (.80, .96, 1.0, .93)[k]
                    bend = 1.0 if holding else (.55, .45, .38, .30)[k]
                    f1 = at(.090+.004*(k in (1, 2)), b, .004)
                    f2 = at(.090+.040*long*(1-.45*bend), b, .008+.030*bend)
                    f3 = at(.090+.040*long*(1-.45*bend)+.036*long*(1-1.3*bend), b, .008+.030*bend+.028*bend)
                    d = smin(d, chain(p, [(*f1, .0092*big), (*f2, .0086*big), (*f3, .0070*big)], .004), .005)
                d = smin(d, chain(p, [(*at(.022, .022, .006), .0135*big), (*at(.058, .042, .014), .0105*big), (*at(.086, .046, .022), .0085*big)], .006), .010)
                return d

            def paint(p, wrist=wrist):
                c = np.repeat((tone(glove) if glove else self.skin*np.array([1.04, .92, .90]))[None], len(p[0]), 0)
                return c*(1+.07*self.wander(p, 80)-.12*ramp(.80, .75, p[2]))[:, None]

            low, high = np.minimum(wrist, tip)-(.05, .05, .03), np.maximum(wrist, tip)+(.075, .05, .06)
            side = "L" if s > 0 else "R"
            self.cast(field, low, high, .0036, "Street skin", paint, lambda p, side=side: {f"forearm.{side}": ramp(.890, .925, p[2]), f"hand.{side}": ramp(.925, .890, p[2])}, 1500, True)

    def bare_legs(self):
        nylon = self.skin*.45+tone(self.stocking)*.55
        for s in (1, -1):
            y = .088*s

            def field(p, y=y, s=s):
                d = chain(p, [(-.002, y, .70, .074), (.004, y, .54, .049), (.008, y, .485, .0440), (-.004, y, .43, .0425), (-.012, y+.003*s, .345, .0435),
                              (-.008, y, .24, .0335), (0, y, .135, .0255), (0, y, .095, .0280)], .06)
                d = smin(d, chain(p, [(0, y, .100, .0300), (.045, y+.002*s, .070, .0265), (.095, y+.003*s, .036, .0220)], .02), .02)
                return smin(d, ellipsoid(p, (-.030, y, .075), (.022, .022, .026)), .02)

            def paint(p, y=y):
                c = np.repeat(nylon[None], len(p[0]), 0)
                rim = np.clip(np.abs(p[1]-y)/.05, 0, 1)
                return c*(1.06-.30*rim**2+.10*bump(p[2]-.49, .03)*(p[0] > .03))[:, None]

            self.cast(field, (-.10, y-.10, .02), (.15, y+.10, .72), .0062, "Street skin", paint, lambda p, s=s: self.leg_weights(p, s), 2200)

    def footwear(self):
        leather = tone(self.shoes)
        for s in (1, -1):
            y = .090*s

            def field(p, y=y, s=s):
                x, yy, z = p
                if self.woman:
                    d = ellipsoid(p, (.120, y+.002*s, .022), (.068, .0345, .0225))
                    d = smin(d, cone(p, (.085, y, .030), (-.030, y, .070), .026, .029), .02)
                    d = smax(d, -cone(p, (.090, y, .072), (-.020, y, .122), .026, .034), .006)
                    d = np.minimum(d, cone(p, (-.040, y, .058), (-.046, y, .006), .0165, .0075))
                    return smax(d, .003-z, .002)
                d = ellipsoid(p, (.105, y+.004*s, .026), (.098, .0445, .034))
                d = smin(d, ellipsoid(p, (.010, y, .050), (.070, .0365, .046)), .03)
                sole = smax(smin(ellipsoid(p, (.105, y+.004*s, .012), (.106, .049, .05)), ellipsoid(p, (-.015, y, .012), (.062, .038, .05)), .03), np.abs(z-.010)-.0075, .002)
                return smax(smin(d, sole, .004), .002-z, .001)

            def paint(p):
                c = np.repeat(leather[None], len(p[0]), 0)*(1+.10*self.wander(p, 50))[:, None]
                c *= (1+.9*bump(p[0]-.155, .02)*ramp(.02, .045, p[2]))[:, None]
                c[p[2] < .016] *= .35
                return c

            self.cast(field, (-.09, y-.065, -.004), (.225, y+.065, .115), .0042, "Street leather", paint, lambda p, s=s: {
                f"shin.{'L' if s > 0 else 'R'}": ramp(.095, .125, p[2])+1e-4, **{k: v for k, v in self.leg_weights((p[0], p[1], np.minimum(p[2], .06)), s).items() if "foot" in k or "toe" in k}}, 1500)

    def trousers(self):
        wide = 1+self.stout*.6

        def field(p):
            x, y, z = p
            m = (x, np.abs(y), z)
            ay = m[1]
            legs = chain(m, [(-.004, .083*wide, .88, .100*wide), (.002, .088, .68, .082*wide), (.004, .090, .49, .0690), (-.004, .090, .28, .0640), (-.002, .090, .095, .0625)], .03, 1.06)
            legs = legs-.0050*bump(ay-.090, .010)*ramp(.0, .03, x)*ramp(.86, .70, z)              # pressed crease
            legs = legs-.0045*ramp(.108, .102, z)                                                 # turn-ups
            seat = stack(p, [(.80, .118, .125, .150), (.88, .122, .138, .176*wide), (.95, .118+.05*self.stout, .125, .172*wide), (1.06, .115+.10*self.stout, .110, .162*wide)])
            d = smin(legs, seat, .035)
            d = smax(d, .058+.10*x-z, .003)
            d = smax(d, z-{"suit": .90, "overcoat": .76, "windbreaker": 1.0}[self.wear], .01)      # the rest is hidden, and would show through
            knee = .0018*np.sin(95*(z+.35*x)+2.4*self.wander(p, 9))*bump(z-.47, .07)*ramp(.03, -.03, x)
            break_ = .0024*np.sin(120*(z-.3*x)+2*self.wander(p, 12))*bump(z-.16, .065)
            crotch = .0045*np.sin(85*(z-1.1*ay)+self.wander(p, 10))*bump(z-.82, .06)*bump(ay-.05, .07)
            return d+knee+break_+crotch+.0022*self.wander(p, 16)

        def paint(p):
            c = np.repeat(self.bottom[None], len(p[0]), 0)*(1+.05*self.wander(p, 70)+.06*self.wander(p, 14))[:, None]
            c *= (1+.18*bump(np.abs(p[1])-.090, .007)*(p[0] > .03))[:, None]
            return c*(1-.35*bump(np.abs(p[1]), .03)*ramp(.86, .70, p[2])*ramp(.3, .6, p[2]))[:, None]

        def weigh(p):
            z, left = p[2], ramp(-.022, .022, p[1])
            up = ramp(.86, .99, z-.25*np.maximum(-p[0], 0))
            out = {"pelvis": up}
            for s, share in ((1, left), (-1, 1-left)):
                for k, v in self.leg_weights((np.zeros_like(p[0])-.1, p[1], np.maximum(z, .118)), s).items():
                    out[k] = v*share*(1-up)
            return out

        self.cast(field, (-.20, -.27, .045), (.22, .27, 1.07), .0068, "Street cloth", paint, weigh, 5200)

    # -- Clothes above the waist

    def sleeves(self, p, loose=0, end=.905):
        slim = .86 if self.woman else 1
        x, y, z = p = spread(p, -SPREAD)
        m = (x, np.abs(y), z)
        inset = .016 if self.woman else .006
        d = chain(m, [(-.002, .140-inset*1.2, 1.428, .048*slim+loose), (-.002, .163-inset, 1.396, .0570*slim+loose), (-.008, .186-inset*.8, 1.27, .0525*slim+loose),
                      (-.014, .204-inset*.4, 1.145, .0475*slim+loose), (.004, .215, 1.02, .0435*slim+loose), (.021, .222, .895, .0375*slim+loose)], .03)
        d = smax(d, end-z, .003)
        crook = .0022*np.sin(120*(z+.8*x)+2*self.wander(p, 12))*bump(z-1.150, .060)*ramp(-.05, .03, x)
        pull = .0018*np.sin(75*(z-.7*m[1])+2*self.wander(p, 10))*bump(z-1.33, .07)
        return d+crook+pull+.0014*self.wander(p, 25)

    def torso(self, p, rows, loose=0):
        rows = [(z, f+loose+self.stout*.11*bump(z-1.05, .16), b+loose, w+loose+self.stout*.06*bump(z-1.05, .2)) for z, f, b, w in rows]
        return stack(p, rows)

    MAN = [(.955, .112, .118, .172), (1.04, .112, .108, .162), (1.14, .118, .110, .166), (1.24, .126, .118, .172), (1.33, .122, .124, .174),
           (1.40, .098, .118, .156), (1.445, .074, .104, .128), (1.485, .056, .086, .074)]
    WOMAN = [(.93, .108, .124, .172), (1.00, .100, .110, .153), (1.075, .088, .088, .128), (1.15, .096, .090, .134), (1.23, .124, .098, .152), (1.275, .134, .102, .156),
             (1.33, .116, .102, .148), (1.39, .084, .096, .128), (1.435, .062, .084, .092), (1.47, .046, .068, .058)]

    def limb_split(self, p, torso_d):
        """How much of a jacket vertex belongs to its sleeve."""
        return ramp(-.012, .030, torso_d-self.sleeves(p))*ramp(1.485, 1.40, p[2]+.35*np.maximum(.17-np.abs(p[1]), 0))

    def dress_weights(self, rows, loose, swing=None):
        def weigh(p):
            body = self.torso(p, rows, loose)
            arm = self.limb_split(p, body)*ramp(.10, .16, np.abs(p[1]))
            base = self.torso_weights(p)
            if swing:
                base = self.hang(p, base, *swing)
            out = {k: v*(1-arm) for k, v in base.items()}
            left = p[1] > 0
            for s in (1, -1):
                for k, v in self.arm_weights(spread(p, -SPREAD), s).items():
                    out[k] = v*arm*(left if s > 0 else ~left)
            return out
        return weigh

    def jacket(self, hem=.80, coat=False):
        """A two-button suit coat, or an overcoat when it is long."""
        loose = .014 if coat else .008
        skirt = [(hem, .150, .162, .212), (.72, .146, .160, .208), (.88, .138, .152, .198)] if coat else [(hem, .128, .140, .192), (.88, .126, .136, .188)]
        rows = skirt+(self.MAN if not coat else [(.98, .128, .136, .184), (1.08, .122, .120, .172)]+self.MAN[2:])
        spread = lambda z: np.interp(z, (1.16, 1.24, 1.36, 1.47), (.0, .017, .044, .060))

        def layers(p):
            x, y, z = p
            ay = np.abs(y)
            front = ramp(.02, .06, x)
            v = spread(z)
            opening = front*ramp(1.165, 1.185, z)*ramp(v+.002, v-.003, ay)
            reach = np.interp(z, (1.165, 1.27, 1.375, 1.385, 1.41, 1.47), (.004, .052, .064, .034, .050, .036))
            lapel = front*ramp(1.165, 1.185, z)*ramp(v-.003, v+.002, ay)*ramp(v+reach+.003, v+reach-.002, ay)
            return front, opening, lapel

        def field(p):
            x, y, z = p
            ay = np.abs(y)
            body = self.torso(p, rows, loose)
            yoke = cone((x, ay, z), (-.014, .055, 1.462), (-.004, .138, 1.420), .046+loose, .052+loose, 1.0)
            body = smin(body, yoke, .03)
            d = smin(body, self.sleeves(p, loose*.7), .018)
            front, opening, lapel = layers(p)
            d = d+.030*opening-.0052*lapel
            d = d+.0030*front*bump(y-.004, .0035)*ramp(1.17, 1.15, z)                            # the closing edge
            flap = front*ramp(.003, 0, np.abs(z-(.94 if not coat else .92))-.022)*ramp(.003, 0, np.abs(ay-.108)-.056)
            d = d-.0045*flap
            breast = front*ramp(.002, 0, np.abs(z-1.285-.06*(y-.09))-.010)*ramp(.002, 0, np.abs(y-.095)-.042)*(y > 0)
            d = d-.0040*breast
            for bz in (1.135, 1.035) if not coat else (1.14, 1.02, .90):
                d = d-.005*front*ramp(.0125, .0095, np.hypot(y-.012, z-bz))
            drag = .0028*np.sin(70*(z+.9*ay)+2*self.wander(p, 8))*bump(z-1.10, .09)*front
            back = .0028*np.sin(60*(z-.5*ay)+2*self.wander(p, 8))*bump(z-1.12, .14)*ramp(-.02, -.06, x)
            vent = .010*ramp(-.05, -.09, x)*bump(y, .005)*ramp(hem+.22, hem+.19, z)
            swing = .008*np.sin(9*np.arctan2(y, x)+self.wander(p, 5))*ramp(1.0, hem, z) if coat else 0
            return d+drag+back+vent+swing+.0026*self.wander(p, 14)

        def paint(p):
            x, y, z = p
            ay = np.abs(y)
            c = np.repeat(self.top[None], len(x), 0)*(1+.05*self.wander(p, 90)+.07*self.wander(p, 12))[:, None]
            front, opening, lapel = layers(p)
            edge = front*(bump(ay-spread(z), .0045)*ramp(1.17, 1.20, z)+bump(y-.004, .0045)*ramp(1.17, 1.15, z))
            c *= (1-.45*np.clip(edge, 0, 1))[:, None]
            c *= (1+.14*lapel)[:, None]
            reach = np.interp(z, (1.165, 1.27, 1.375, 1.385, 1.41, 1.47), (.004, .052, .064, .034, .050, .036))
            c *= (1-.40*front*bump(ay-spread(z)-reach-.003, .005)*ramp(1.17, 1.20, z))[:, None]
            c *= (1-.40*front*bump(np.abs(z-(.94 if not coat else .92))-.022, .004)*ramp(.004, 0, np.abs(ay-.108)-.056))[:, None]
            c *= (1-.38*bump(z-1.15, .05)*bump(ay-.168, .016)*(z < 1.36))[:, None]                # shade under the arm
            for bz in (1.135, 1.035) if not coat else (1.14, 1.02, .90):
                c[(x > .10) & (np.hypot(y-.012, z-bz) < .0115)] = self.top*.35
            return c

        swing = (.99, hem, .62) if coat else (.95, .78, .30)
        self.cast(field, (-.24, -.50, hem-.01), (.26, .50, 1.51), .0062, "Street cloth", paint, self.dress_weights(rows, loose, swing), 9500 if not coat else 11000)
        self.shirt_front(rows)
        self.collar(1.0)

    def shirt_front(self, rows):
        """The shirt and tie in the opening of a coat."""
        shirt, silk = tone(self.shirt), tone(self.tie)
        width = lambda z: np.interp(z, (1.10, 1.18, 1.43, 1.442, 1.462, 1.480), (.034, .031, .0145, .0115, .0185, .0150))

        def field(p):
            x, y, z = p
            d = self.torso(p, rows, -.001)
            strip = ramp(.003, -.003, np.abs(y)-width(z))
            knot = .006*bump(z-1.466, .013)
            d = d-strip*(.0055+knot+.002*np.cos(np.clip(y/width(z), -1, 1)*pi/2))-.0010*self.wander(p, 30)+.020*ramp(1.20, 1.15, z)
            return smax(smax(smax(d, np.abs(y)-.078, .003), 1.145-z, .003), .02-x, .003)

        def paint(p):
            x, y, z = p
            c = np.repeat(shirt[None], len(x), 0)*(1-.16*bump(np.abs(y)-width(z)-.004, .006))[:, None]
            strip = np.abs(y) < width(z)
            stripe = np.sin(300*(z+.8*y)) > .60
            c[strip] = np.where(stripe[strip][:, None], silk*1.7+.03, silk)
            return c

        self.cast(field, (0, -.085, 1.09), (.17, .085, 1.50), .0034, "Street cloth", paint, self.torso_weights, 3600)

    def collar(self, size):
        """Shirt collar and cuffs."""
        shirt = tone(self.shirt)

        def field(p):
            x, y, z = p
            ay = np.abs(y)
            r = np.sqrt(((x+.020)/1.03)**2+(y/.96)**2)
            lean = z+.18*x
            ring = smax(np.abs(r-.0665*size-.10*(1.500-lean))-.0045, np.abs(lean-1.493)-.021, .003)
            point = smax(cone((x, ay, z), (.045, .022, 1.488), (.066, .036, 1.448), .012, .006, .8), -x+.02, .003)
            return smin(ring, point, .004)

        self.cast(field, (-.11, -.10, 1.43), (.10, .10, 1.545), .0036, "Street cloth", lambda p: np.repeat(shirt[None], len(p[0]), 0)*(1-.25*(p[2] < 1.47))[:, None],
                  lambda p: {"chest": 1-ramp(1.46, 1.50, p[2])*.6, "neck": ramp(1.46, 1.50, p[2])*.6}, 1200)

        def cuffs(p):
            m = (p[0], np.abs(p[1]), p[2])
            return smax(cone(m, (.018, .221, .93), (.023, .222, .885), .034, .032), np.abs(p[2]-.895)-.011, .003)
        self.cast(cuffs, (-.03, -.29, .87), (.075, .29, .92), .0042, "Street cloth", lambda p: np.repeat(shirt[None], len(p[0]), 0),
                  lambda p: {"forearm.L": (p[1] > 0)*1., "forearm.R": (p[1] <= 0)*1.}, 500, True)

    def windbreaker(self):
        """A working man's zipped jacket, gathered at the waist."""
        rows = [(.955, .118, .124, .176), (.985, .122, .128, .180), (1.03, .140, .138, .194)]+self.MAN[2:]
        loose = .012

        def field(p):
            x, y, z = p
            ay = np.abs(y)
            body = self.torso(p, rows, loose)
            body = smin(body, cone((x, ay, z), (-.014, .055, 1.462), (-.004, .138, 1.415), .046+loose, .054+loose), .03)
            d = smin(body, self.sleeves(p, .008), .02)
            rib = .0022*np.sin(ay*420+x*420)*ramp(.995, .985, z)
            blouse = .0060*np.sin(11*np.arctan2(y, x)*2+3*self.wander(p, 7))*bump(z-1.045, .05)
            zip_ = -.0035*bump(y, .006)*ramp(.03, .07, x)
            neck = -.010*ramp(1.455, 1.475, z)
            return d+rib+blouse+zip_+neck+.0036*self.wander(p, 15)

        def paint(p):
            x, y, z = p
            c = np.repeat(self.top[None], len(x), 0)*(1+.05*self.wander(p, 80)+.09*self.wander(p, 12))[:, None]
            c[(x > .05) & (np.abs(y) < .0055)] = (.30, .29, .26)
            c *= (1-.30*ramp(.998, .985, z))[:, None]
            c *= (1-.38*bump(z-1.15, .05)*bump(np.abs(y)-.174, .016)*(z < 1.36))[:, None]
            slant = (x > .04) & (np.abs(z-1.10-.9*(np.abs(y)-.11)) < .006) & (np.abs(np.abs(y)-.11) < .035)
            c[slant] *= .4
            return c

        self.cast(field, (-.24, -.50, .925), (.26, .50, 1.51), .0062, "Street cloth", paint, self.dress_weights(rows, loose), 8500)
        self.collar(1.0)

    def womans(self):
        """A sweater, blouse, dress or coat over a skirt that swings from the hips."""
        kind = self.wear
        long_coat = kind == "coat"
        hem = {"sweater": .505, "suit": .515, "dress": .490, "coat": .475}[kind]
        full = {"sweater": .035, "suit": .012, "dress": .105, "coat": .070}[kind]
        waist = .004 if not long_coat else .020
        skirt = [(hem, .120+full, .126+full, .160+full), (.66, .122+full*.75, .132+full*.8, .170+full*.7), (.82, .120+full*.45, .138+full*.4, .177+full*.35), (.93, .110+full*.2, .128+full*.12, .172+full*.1),
                 (1.01, .099+waist, .108+waist, .150+waist), (1.075, .089+waist, .089+waist, .129+waist)]
        folds = {"sweater": 0, "suit": 0, "dress": 13, "coat": 8}[kind]

        def lower(p):
            x, y, z = p
            d = stack(p, skirt, 2.15)
            a = np.arctan2(y, x)
            t = ramp(1.02, hem, z)
            if folds:
                d = d+(.013 if kind == "dress" else .007)*t*np.sin(folds*a+1.4*self.wander((x*0, y, z*.35), 6))
            d = d+.0040*np.sin(42*(z+.55*np.abs(y))+2*self.wander(p, 7))*bump(z-.84, .10)
            return d+.0030*self.wander(p, 11)

        def paint_lower(p):
            c = np.repeat((self.top if kind in ("dress", "coat") else self.bottom)[None], len(p[0]), 0)*(1+.05*self.wander(p, 80)+.05*self.wander(p, 12))[:, None]
            if folds:
                a = np.arctan2(p[1], p[0])
                c *= (1-.22*ramp(1.0, hem, p[2])*(.5+.5*np.sin(folds*a+1.4*self.wander((p[0]*0, p[1], p[2]*.35), 6))))[:, None]
            c *= (1-.30*bump(p[2]-hem, .012))[:, None]
            if self.trim and kind == "dress":
                dots = np.sin(150*p[1]+75*p[2])*np.sin(130*p[2])*np.where(np.abs(p[0]) > .06, 1, 0)+np.sin(150*p[0]+75*p[2])*np.sin(130*p[2])*np.where(np.abs(p[0]) > .06, 0, 1) > .62
                c[dots] = tone(self.trim)
            if long_coat:
                c *= (1-.45*bump(p[1]-.006, .005)*(p[0] > .04))[:, None]
            return c

        self.cast(lower, (-.27, -.31, hem-.01), (.27, .31, 1.085), .0066, "Street cloth", paint_lower,
                  lambda p: self.hang(p, {"pelvis": np.ones(len(p[0]))*(1-ramp(1.01, 1.09, p[2])*.8), "spine": ramp(1.01, 1.09, p[2])*.8}, .94, hem, .80), 5600)

        loose = {"sweater": .007, "suit": .012, "dress": .004, "coat": .020}[kind]
        low = {"sweater": 1.025, "suit": .945, "dress": 1.055, "coat": 1.03}[kind]
        rows = [r for r in self.WOMAN if r[0] >= low-.02]
        end = {"sweater": .925, "suit": .955, "dress": 1.215, "coat": .925}[kind]

        def upper(p):
            x, y, z = p
            ay = np.abs(y)
            body = self.torso(p, rows, loose)
            bust = ellipsoid((x, ay, z), (.066, .062, 1.262), (.066+loose, .066, .070))
            body = smin(body, bust, .035)
            body = smin(body, cone((x, ay, z), (-.012, .050, 1.440), (-.002, .122, 1.406), .038+loose, .042+loose), .028)
            body = smax(body, low-z, .003)
            d = smin(body, self.sleeves(p, loose*.75, end), .018)
            neck = cone((x, y, z), (.004, 0, 1.462), (.050, 0, 1.52), .049, .072)
            d = smax(d, -neck, .006)
            tuck = .0042*np.sin(80*(z+.9*ay)+2*self.wander(p, 9))*bump(z-1.10, .07)
            if kind == "sweater":
                d = d-.004*ramp(low+.040, low+.034, z)+.0012*np.sin(300*ay+300*x)*ramp(low+.040, low+.034, z)
            if kind in ("suit", "coat"):
                d = d+.004*bump(y-.004, .004)*(x > .04)*(z < 1.37)
                roll = cone((x, ay, z), (.062, .030, 1.400), (-.055, .062, 1.462), .017, .021)
                d = smin(d, roll, .006)
                for bz in (1.30, 1.20, 1.10, 1.00):
                    if bz > low+.02:
                        d = d-.006*(x > .04)*ramp(.0145, .0110, np.hypot(y-.014, z-bz))
            return d+tuck+.0024*self.wander(p, 15)

        def paint_upper(p):
            x, y, z = p
            ay = np.abs(y)
            c = np.repeat(self.top[None], len(x), 0)*(1+.05*self.wander(p, 80)+.05*self.wander(p, 12))[:, None]
            c *= (1-.36*bump(z-1.16, .05)*bump(ay-.146, .014)*(z < 1.34))[:, None]
            c *= (1-.16*bump(z-1.185, .02)*(x > .05))[:, None]
            if kind in ("suit", "coat"):
                c *= (1-.45*bump(y-.004, .0045)*(x > .04)*(z < 1.37))[:, None]
                for bz in (1.30, 1.20, 1.10, 1.00):
                    c[(x > .08) & (np.hypot(y-.014, z-bz) < .0135)] = tone(self.trim or "2b2420")
            elif kind == "dress":
                c *= (1-.35*bump(y, .004)*(x > .04))[:, None]
                if self.trim:
                    dots = np.sin(150*y+75*z)*np.sin(130*z)*(np.abs(x) > .05) > .62
                    c[dots] = tone(self.trim)
            else:
                c *= (1+.06*np.sin(520*z))[:, None]
                if self.trim:                                                                    # a string of beads
                    beads = (x > .02) & (np.abs(np.hypot(y/1.0, (z-1.470)/1.25)-.062) < .0062)
                    c[beads] = tone(self.trim)
            return c

        self.cast(upper, (-.20, -.48, min(low, end)-.01), (.22, .48, 1.50), .0058, "Street cloth", paint_upper, self.dress_weights(rows, loose), 7600)
        if kind == "dress":
            def arms(p):
                m = (p[0], np.abs(p[1]), p[2])
                return chain(m, [(-.006, .178, 1.29, .040), (-.014, .200, 1.150, .0355), (.000, .211, 1.06, .0345), (.021, .222, .90, .0235)], .02)
            def weigh(p):
                out = {}
                for s in (1, -1):
                    for k, v in self.arm_weights(p, s).items():
                        out[k] = v*(p[1]*s > 0)
                return out
            self.cast(arms, (-.07, -.29, .86), (.06, .29, 1.34), .0052, "Street skin", lambda p: np.repeat(self.skin[None], len(p[0]), 0)*(1+.05*self.wander(p, 50))[:, None], weigh, 2000, True)
        if kind != "coat":
            def belt(p):
                d = stack(p, [(z, f+waist+.006, b+waist+.006, w+waist+.006) for z, f, b, w in ((1.035, .095, .097, .143), (1.055, .091, .092, .134), (1.075, .089, .089, .129), (1.095, .090, .089, .129))], 2.15)
                return smax(d, np.abs(p[2]-1.062)-.015, .003)
            if kind == "dress":
                self.cast(belt, (-.13, -.17, 1.04), (.14, .17, 1.085), .005, "Street leather", lambda p: np.repeat(tone(self.shoes)[None], len(p[0]), 0),
                          lambda p: {"pelvis": np.full(len(p[0]), .35), "spine": np.full(len(p[0]), .65)}, 700)

    def baggage(self):
        kind = self.bag
        if not kind:
            return
        s, paint_ = self.bag_side, tone(self.bag_tone)
        side = "L" if s > 0 else "R"
        hold = np.array((.044, .222*s, .791))

        def field(p):
            q = tuple(a-b for a, b in zip(p, hold))
            x, y, z = q
            if kind == "case":
                d = rbox(q, (0, 0, -.185), (.205, .046, .140), .016)
                d = np.minimum(d, np.maximum(np.abs(np.abs(x)-.205)-.004, rbox(q, (0, 0, -.185), (.215, .050, .144), .016)))
                return np.minimum(d, chain((np.abs(x), y, z), [(0, 0, 0, .0085), (.040, 0, -.004, .0085), (.055, 0, -.045, .0075)], .006))
            if kind == "purse":
                body = rbox(q, (0, 0, -.205), (.112, .042, .080), .024)
                clasp = ellipsoid(q, (0, 0, -.118), (.014, .012, .010))
                return np.minimum(np.minimum(body, clasp), chain((np.abs(x), y, z), [(0, 0, 0, .0062), (.040, 0, -.018, .0062), (.075, 0, -.125, .0062)], .02))
            bag = rbox(q, (.01, 0, -.225), (.125+.010*self.wander(q, 14), .078, .175), .012)                       # a paper sack, its neck gathered in the fist
            return smin(bag, chain(q, [(0, 0, .0, .020), (0, 0, -.06, .045)], .02), .05)+.004*self.wander(q, 40)

        def colour(p):
            c = np.repeat(paint_[None], len(p[0]), 0)*(1+.09*self.wander(p, 35))[:, None]
            z = p[2]-hold[2]
            if kind == "case":
                c *= (1-.55*bump(z+.105, .004))[:, None]
                c[(np.abs(np.abs(p[0]-hold[0])-.115) < .013) & (np.abs(z+.100) < .015)] = (.55, .44, .20)
            if kind == "purse":
                c[np.sqrt((p[0]-hold[0])**2+(z+.118)**2) < .015] = (.60, .48, .22)
            return c

        self.cast(field, hold+(-.24, -.10, -.43), hold+(.24, .10, .03), .0052, "Street leather" if kind != "sack" else "Street cloth", colour,
                  lambda p: {f"hand.{side}": np.ones(len(p[0]))}, 2200, True)

    def spectacles(self):
        def field(p):
            x, y, z = p[0], np.abs(p[1]), p[2]-1.525
            r = np.sqrt((y-.0325)**2+((z-.114)*1.15)**2)
            rim = np.sqrt((r-.0195)**2+(x-.0985+.10*y)**2)-.0026
            bridge = cone((x, y, z), (.099, 0, .120), (.098, .014, .118), .0022, .0022)
            arm = cone((x, y, z), (.093, .052, .118), (-.004, .080, .116), .0024, .0024)
            return np.minimum(np.minimum(rim, bridge), arm)
        self.cast(field, (-.02, -.09, 1.61), (.11, .09, 1.67), .0022, "Street leather", lambda p: np.repeat(tone("1d1613")[None], len(p[0]), 0),
                  lambda p: {"head": np.ones(len(p[0]))}, 1100)

    def build(self, collection):
        self.look.setdefault("bag_side", 1)
        self.head()
        self.coiffure()
        self.headgear()
        self.hands()
        self.footwear()
        if self.woman:
            self.bare_legs()
            self.womans()
        else:
            self.trousers()
            {"suit": self.jacket, "overcoat": lambda: self.jacket(.50, True), "windbreaker": self.windbreaker}[self.wear]()
        if self.look.get("glasses"):
            self.spectacles()
        self.baggage()
        bpy.ops.object.select_all(action="DESELECT")
        for obj in self.pieces:
            obj.select_set(True)
        body = self.pieces[0]
        bpy.context.view_layer.objects.active = body
        bpy.ops.object.join()
        body.name = body.data.name = self.name+" body"
        frame = bpy.data.armatures.new(self.name)
        rig = bpy.data.objects.new(self.name, frame)
        for holder in list(body.users_collection):
            holder.objects.unlink(body)
        collection.objects.link(rig)
        collection.objects.link(body)
        bpy.context.view_layer.objects.active = rig
        bpy.ops.object.mode_set(mode="EDIT")
        for name, (parent, head, tail) in BONES.items():
            bone = frame.edit_bones.new(name)
            bone.head, bone.tail = head, tail
            if parent:
                bone.parent = frame.edit_bones[parent]
        bpy.ops.object.mode_set(mode="OBJECT")
        body.parent = rig
        body.modifiers.new("Skeleton", "ARMATURE").object = rig
        size = self.height/1.75
        rig.scale = (size, size, size)
        return rig


def cast_list():
    """The people who use this street, from a clerk with a briefcase to a woman home with the groceries."""
    fair, warm, olive, brown, deep = "c9977c", "bd8462", "a56f4c", "7a4a30", "4f2e1e"
    return [
        Figure("Walker 1", 11, 1.60, fair, "4a2a18", "d8ccb4", "8d6f4e", woman=True, wear="sweater", cut="bouffant", bag="purse", bag_side=-1, bag_tone="4a2a1c",
               trim="e9e2d2", lips="a83a35", shoes="4a2a1c"),
        Figure("Walker 2", 12, 1.78, deep, "0d0a09", "6e563c", "39445a", wear="suit", cut="crop", tie="273049", shirt="d9dbe0", face=(.03, 0, 0)),
        Figure("Walker 3", 13, 1.76, warm, "2a1a11", "5b5d60", "55575a", wear="suit", hat="fedora", hat_tone="4b4a49", bag="case", bag_tone="6a3a20", cut="short", tie="74302c"),
        Figure("Walker 4", 14, 1.63, fair, "7a4a24", "7d3330", "7d3330", woman=True, wear="coat", cut="flip", hat="pillbox", hat_tone="7d3330", bag="purse", bag_side=1,
               bag_tone="1e1916", shoes="1e1916", gloves="e2dccd", lips="a82f30", trim="231a16"),
        Figure("Walker 5", 15, 1.74, fair, "8b857c", "8a7350", "4a4640", wear="overcoat", hat="fedora", hat_tone="6a5a44", stout=.42, age=1, tie="33433a", glasses=True, face=(.05, 0, .002)),
        Figure("Walker 6", 16, 1.66, brown, "120d0b", "4a6a72", "4a6a72", woman=True, wear="dress", cut="curls", trim="d9d3c2", bag="purse", bag_side=-1, bag_tone="d5c9b0",
               shoes="d5c9b0", stocking="7a4a30", lips="8c2f30"),
        Figure("Walker 7", 17, 1.79, olive, "17100c", "3c4a40", "8a7a5c", wear="windbreaker", cut="wave", shoes="5a3a22", shirt="c9c6bb"),
        Figure("Walker 8", 18, 1.58, warm, "2a1c14", "bfa67a", "bfa67a", woman=True, wear="coat", cut="scarf", scarf="4b6f86", bag="sack", bag_side=1, bag_tone="a98458", shoes="3a271c", lips="99453d", trim="5a4128"),
        Figure("Walker 9", 19, 1.75, brown, "14100e", "232f45", "232f45", wear="suit", hat="fedora", hat_tone="2c3444", stout=.12, tie="8a7030", face=(.04, 0, .003)),
        Figure("Walker 10", 20, 1.64, olive, "1c120d", "6b7458", "6b7458", woman=True, wear="suit", cut="bouffant", shoes="2a1d16", bag="purse", bag_side=1, bag_tone="2a1d16", lips="9a3a34", trim="d8c9a0"),
    ]
