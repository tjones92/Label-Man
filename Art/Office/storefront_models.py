"""Editable storefront assemblies, in metres. +Y looks out of the shop."""
from math import pi, tau, sin, cos, atan2
from random import Random

import bpy
from mathutils import Matrix, Vector

import build_office as office
from build_office import group, mesh, bevel, lathe, tube, link

rng = Random(196001)
Z = Vector((0, 0, 1))
Y = Vector((0, 1, 0))
X = Vector((1, 0, 0))


def slot(name):
    return bpy.data.materials.get(name) or bpy.data.materials.new(name)


wood, walnut, steel, nickel, brass, bronze, enamel, cream, rubber, paper, olive, black = map(slot, (
    "Walnut panel 1", "Oiled desk and credenza", "Brushed dark steel", "Polished aged nickel",
    "Warm polished brass", "Oxidized brass", "Black-green enamel", "Cream enamelled aluminium",
    "Black rubber", "Cream writing stock", "Office green steel", "Black shellac"))
wall, red, ochre, ink, kraft, tape, pane, trim, brick, road, paving, blue, teal, bone, wine = map(slot, (
    "Limestone wash", "Vermilion ink", "Gold leaf", "Midnight ink", "Corrugated card", "Gummed tape",
    "Plate glass", "Satin aluminum", "Tenement", "Asphalt", "Sidewalk", "Reflected sky",
    "Petrol lacquer", "Porcelain lacquer", "Oxblood lacquer"))
stocks = [slot(f"Sleeve stock {i+1}") for i in range(8)]


def block(name, loc, dims, paint, radius=.002, angle=0, grain=None, scale=(1, 1)):
    # Mesh data API avoids a dependency graph evaluation per slat, brick or sleeve.
    corners = [Vector((i*dims[0]/2, j*dims[1]/2, k*dims[2]/2))
               for k in (-1, 1)
               for i, j in ((-1,-1), (1,-1), (1,1), (-1,1))]
    faces = [(3,2,1,0),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)]
    obj = mesh(name, corners, faces, paint)
    obj.location = loc
    obj.rotation_euler.z = angle
    layer = obj.data.uv_layers.new()
    for face in obj.data.polygons:
        normal = max(range(3), key=lambda i: abs(face.normal[i]))
        a, b = grain or (0, 2)
        other = 3-a-b
        axes = (other if a == normal else a, other if b == normal else b)
        for i in face.loop_indices:
            point = corners[obj.data.loops[i].vertex_index]
            layer.data[i].uv = tuple(.5 + ((point[d]+loc[d])/scale[j] if grain else point[d]/dims[d])
                                     for j, d in enumerate(axes))
    return bevel(obj, min(radius, min(dims)*.45), 2)


def rod(name, a, b, r, paint, sides=16, end=None):
    delta = Vector(b)-Vector(a)
    obj = lathe(name, a, [(r,0), (end or r,delta.length)], paint, sides, axis=delta)
    # Close both ends and retain the sharp transition to the turned side.
    import bmesh
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    for f in bmesh.ops.holes_fill(bm, edges=list(bm.edges))["faces"]:
        f.smooth = False
    bm.to_mesh(obj.data)
    bm.free()
    return obj


def sign(body, x, y, z, size, paint, reverse=False, angle=0, width=.69, weight=.017):
    data = bpy.data.curves.new(body, 'FONT')
    data.align_x = data.align_y = 'CENTER'
    data.body, data.size, data.offset = body, size, size*weight
    data.resolution_u = 4
    obj = link(bpy.data.objects.new(body, data), body, paint)
    obj.location = (x,y,z)
    obj.rotation_euler = (pi/2,0,angle)
    obj.scale.x = -width if reverse else width
    return obj


def lamp():
    group("Articulated desk lamp")
    base = Vector((-1.20, 1.89, .82))
    lathe("Turned walnut foot", base, [(.001,.003),(.151,.003),(.161,.007),(.161,.027),
          (.158,.032),(.15,.037),(.001,.037)], walnut, y_scale=.77)
    lathe("Foot ferrule", base, [(.159,.003),(.162,.006),(.162,.011)], bronze, y_scale=.77)
    for dx, dy in ((-.105,0),(.07,-.064),(.07,.064)):
        rod("Felt pad", base+Vector((dx,dy,0)),base+Vector((dx,dy,.004)),.021,rubber)
    switch = base+Vector((.099,-.041,.037))
    lathe("Push switch", switch, [(.019,0),(.019,.004),(.012,.005),(.012,.017),
          (.01,.019),(.001,.019)], brass,32)
    rod("Foot socket",base+Z*.035,base+Z*.055,.049,bronze,40)
    low = base+Z*.043
    elbow = Vector((-1.312,1.927,1.233))
    high = Vector((-1.181,1.924,1.56))
    arm = block("Walnut lamp upright",(low+elbow)/2,(.064,.054,(elbow-low).length),walnut,.006,grain=(2,0))
    arm.rotation_euler = (elbow-low).to_track_quat('Z','Y').to_euler()
    for p in (low.lerp(elbow,.03),low.lerp(elbow,.97)):
        block("Upright ferrule",p,(.067,.057,.024),bronze,.003).rotation_euler = arm.rotation_euler
    for p in (elbow,high):
        rod("Knuckle barrel",p-Y*.037,p+Y*.037,.025,bronze,32)
        for side in (-1,1):
            end = p+side*Y*.037
            rod("Knuckle cap",end,end+side*Y*.005,.023,brass,32)
            rod("Tension screw",end+side*Y*.005,end+side*Y*.008,.011,nickel)
            block("Screw slot",end+side*Y*.008,(.015,.001,.002),ink,0).rotation_euler.y=.55
    rod("Brass riser",elbow,high,.012,brass)
    rod("Adjusting sleeve",elbow,elbow.lerp(high,.49),.016,bronze)
    center = Vector((-.957,1.898,1.388))
    axis = Vector((-.255,.14,1)).normalized()
    neck = center+axis*.203
    rod("Shade yoke",high,neck,.015,brass)
    rod("Yoke collar",high.lerp(neck,.74),neck,.022,bronze)
    outer = [(.277,0),(.273,.015),(.254,.055),(.227,.087),(.186,.11),
             (.124,.127),(.093,.14),(.079,.157),(.072,.166)]
    lathe("Spun shade",center,outer,enamel,axis=axis)
    lathe("Ivory reflector",center,[(r-.003,h) for r,h in reversed(outer)],slot("Ivory shade enamel"),axis=axis)
    lathe("Wired brass hem",center,[(.271,.002),(.272,-.003),(.277,-.004),(.28,0),(.277,.005),(.273,.007)],brass,axis=axis)
    lathe("Socket skirt",center,[(.001,.147),(.072,.147),(.075,.157),(.071,.173),(.066,.181)],bronze,axis=axis)
    # Individual ribs leave real open cooling slots in the pressed brass bell.
    rotation = axis.to_track_quat('Z','Y')
    for i in range(16):
        verts = [center+rotation@Vector((r*cos(a),r*sin(a),h))
                 for r,h in ((.067,.178),(.057,.244))
                 for a in [(i+j*.20)*tau/16 for j in range(5)]]
        rib = mesh(f"Socket vent rib {i+1:02}",verts,[(j,j+1,j+6,j+5) for j in range(4)],brass)
        rib.modifiers.new("Pressed brass", 'SOLIDIFY').thickness=.002
        bevel(rib,.0007,2)
    lathe("Socket back cap",center,[(.057,.242),(.057,.253),(.053,.261),(.044,.265),
          (.014,.265),(.014,.28),(.001,.28)],brass,axis=axis)
    rod("Porcelain bulb socket",center+axis*.074,center+axis*.25,.038,slot("Ivory shade enamel"),32)
    lathe("Pear bulb",center,[(.001,-.019),(.031,-.012),(.05,.007),(.055,.032),(.049,.056),
          (.026,.082),(.025,.103)],slot("Tungsten bulb glass"),axis=axis)
    cord = tube("Braided mains lead",[base+Vector((-.147-.36*t,.02*sin(t*6),.006)) for t in
                [i/24 for i in range(25)]],.005,rubber)
    cord.data.bevel_resolution = 1
    link(bpy.data.objects.new("Lamp light position",None),"Lamp light position").location=center-axis*.045


def blinds(a, b):
    start, stop = Vector(a), Vector(b)
    delta = stop-start
    span = delta.length-.016
    angle = atan2(delta.y,delta.x)
    inward = Vector((sin(angle),-cos(angle),0))

    def p(t, d, z):
        return start.lerp(stop,t)+inward*d+Z*z

    block("Blind pelmet",p(.5,0,2.596),(span,.109,.093),trim,.008,angle)
    blade = block("Tilted Venetian blade",p(.5,0,2.518),(span,.068,.0035),cream,.001,angle)
    blade.rotation_euler.x=.28
    repeat = blade.modifiers.new("Slat pitch","ARRAY")
    repeat.count, repeat.use_relative_offset, repeat.use_constant_offset = 9, False, True
    repeat.constant_offset_displace = (0,-.047*sin(.28),-.047*cos(.28))
    for j in range(7):
        block("Nested slat",p(.5,0,2.102-j*.005),(span,.069,.0037),cream,.001,angle)
    block("Blind bottom rail",p(.5,0,2.058),(span,.071,.027),trim,.004,angle)
    for t in ((.07,.42,.60,.94) if span>1 else (.19,.81)):
        for d in (-.036,.036):
            block("Cotton ladder",p(t,d,2.302),(.032,.004,.51),slot("Cotton ladder tape"),.001,angle)
    for t,h in ((.93,1.46),(.952,1.53)):
        rod("Draw cord",p(t,.048,2.58),p(t,.048,h),.0017,cream,8)
        rod("Turned pull",p(t,.048,h),p(t,.048,h-.045),.006,bronze,12,.012)


def glazing():
    group("Shopfront glazing")
    for x in (-2.43,.122,.52,1.56):
        y = 4.73 if x < .3 else 4.54
        h = .38 if x < .3 else 0
        block("Extruded jamb",(x,y,(2.65+h)/2),(.075,.133,2.65-h),trim)
        block("Satin stop",(x,y-.068,(2.65+h)/2),(.051,.008,2.65-h),trim)
    for a,b in (((-2.402,4.73,0),(.098,4.73,0)),((.122,4.73,0),(.52,4.54,0))):
        a,b = Vector(a),Vector(b)
        span = (b-a).length
        middle = (a+b)/2
        angle = atan2(b.y-a.y,b.x-a.x)
        normal = Vector((sin(angle),-cos(angle),0))
        block("Showcase dado",middle+Z*.17,(span,.18,.34),wall,.003,angle,grain=(0,2),scale=(1.6,1.6))
        block("Bullnose sill",middle+Z*.36,(span,.25,.04),wood,.006,angle,grain=(0,1))
        block("Picture glass",middle+Z*1.51,(span,.006,2.26),pane,0,angle)
        for z in (.405,2.623):
            block("Glazing shoe",middle+Z*z,(span,.128,.05),trim,.003,angle)
            block("Rubber bead",middle+Z*z+normal*.034,(span,.014,.068),rubber,.002,angle)
        blinds(a+normal*.135,b+normal*.135)
    for i,body in enumerate(("RECORD PRODUCTIONS","ARTIST MANAGEMENT","INDEPENDENT MUSIC RELEASES")):
        z = 1.66-i*.146
        for y,paint,weight in ((4.715,ink,.085),(4.708,ochre,.022)):
            sign(body,-.862,y,z,.150,paint,True,width=.68,weight=weight)
    for x in (-1.625,-.099):
        rod("Gold leaf stop",(x,4.719,1.66),(x,4.717,1.66),.022,ink)
        rod("Gold leaf dot",(x,4.717,1.66),(x,4.713,1.66),.016,ochre)
    block("Transom",(1.04,4.54,2.4),(.96,.006,.46),pane,0)
    block("Lintel",(1.04,4.54,2.15),(.964,.133,.08),trim)
    block("Threshold",(1.04,4.54,.006),(.962,.187,.012),nickel)
    for i in range(5):
        block("Threshold flute",(1.04,4.47+i*.026,.012),(.955,.005,.002),steel)
    group("Office door leaf")
    hinge = link(bpy.data.objects.new("OfficeDoorHinge",None),"OfficeDoorHinge")
    hinge.location=(1.51,4.54,0)
    for x in (.61,1.47):
        block("Stile",(x,4.54,1.06),(.08,.07,2.09),trim)
        block("Door glass stop",(x+(.043 if x<1 else -.043),4.52,1.09),(.018,.028,1.86),trim)
    for z,h in ((.0875,.145),(2.0625,.085)):
        block("Rail",(1.04,4.54,z),(.78,.07,h),trim)
    block("Door glass",(1.04,4.54,1.09),(.78,.006,1.86),pane,0)
    for z in (.22,1.04,1.89):
        rod("Butt hinge knuckle",(1.514,4.501,z-.059),(1.514,4.501,z+.059),.012,bronze)
        for dz in (-.035,.035):
            rod("Hinge washer",(1.514,4.501,z+dz),(1.514,4.501,z+dz+.004),.013,nickel)
    for x in (.615,1.465):
        block("Push plate",(x,4.5,.97),(.076,.013,.226 if x<1 else .089),bronze,.005)
        rod("Bar post",(x,4.50,.97),(x,4.416,.97),.016,nickel)
        for dz in (-.028,.028):
            rod("Plate fastener",(x,4.496,.97+dz),(x,4.49,.97+dz),.005,brass)
    rod("Push bar",(.60,4.414,.97),(1.48,4.414,.97),.017,nickel,24)
    rod("Push grip",(.69,4.414,.97),(.88,4.414,.97),.029,brass,24)
    rod("Lock cylinder",(.61,4.511,1.186),(.61,4.466,1.186),.032,bronze,24)
    block("Thumbturn",(.61,4.457,1.186),(.051,.021,.013),brass,.004)
    block("Hydraulic closer",(1.284,4.468,2.058),(.26,.076,.066),bronze,.01)
    tube("Closer arm",[(1.36,4.45,2.075),(1.36,4.45,2.114),(1.12,4.31,2.114),(1.04,4.48,2.157)],.009,nickel)
    rod("Enamel sign hook",(1.04,4.54,1.818),(1.04,4.47,1.818),.009,brass)
    for x in (.882,1.198):
        rod("Sign cord",(1.04,4.48,1.818),(x,4.48,1.568),.002,ink,8)
        rod("Sign eyelet",(x,4.48,1.568),(x,4.453,1.568),.008,brass)
    block("Enamel sign rim",(1.04,4.48,1.47),(.414,.014,.224),teal,.006)
    block("Enamel sign field",(1.04,4.471,1.47),(.41,.006,.188),cream)
    sign("OPEN",1.04,4.465,1.47,.183,ink,width=.655,weight=.029)
    for obj in list(office.collection.objects):
        if obj != hinge:
            obj.parent = hinge
            obj.matrix_parent_inverse = Matrix.Translation(-hinge.location)

def carton(x, y, z, label, opened=False, flaps=False):
    block("Carton bottom",(x,y,z+.006),(.45,.42,.012),kraft)
    for s in (-1,1):
        block("Corrugated side",(x+s*.221,y,z+.181),(.008,.42,.338),kraft,.001)
        block("Folded end",(x,y+s*.206,z+.181),(.434,.008,.338),kraft,.001)
    if opened:
        for i in range(22):
            h = .32 + rng.uniform(0,.021)
            yy = y-.144+i*.0148
            block("Promo jacket",(x,yy,z+.14+h/2),(.314,.009,h),rng.choice(stocks),.001,
                  rng.uniform(-.012,.012))
        block("Packing riser",(x,y,z+.076),(.39,.39,.128),kraft)
        block("Jacket title strip",(x,y-.15,z+.417),(.26,.002,.05),paper,0)
        sign("HI - FI    /    MONO",x,y-.152,z+.417,.034,ink)
        if flaps:
            for s in (-1,1):
                block("Open end flap",(x,y+s*.246,z+.384),(.434,.105,.007),kraft,.001).rotation_euler.x=s*.70
                block("Folded side flap",(x+s*.272,y,z+.324),(.118,.41,.007),kraft,.001).rotation_euler.y=s*.48
    else:
        block("Telescoping lid",(x,y,z+.333),(.466,.436,.054),kraft,.004)
        block("Parcel tape",(x,y,z+.3605),(.069,.433,.001),tape,0)
        for s in (-1,1):
            block("Tape end",(x,y+s*.219,z+.333),(.069,.002,.055),tape,0)
            block("Handle recess",(x,y+s*.211,z+.262),(.091,.003,.028),ink,0)
            for dx in (-.045,.045):
                rod("Rounded handle end",(x+dx,y+s*.21,z+.262),(x+dx,y+s*.213,z+.262),.014,ink)
    block("Routing label",(x,y-.211,z+.165),(.244,.002,.143),paper,0)
    sign(label,x,y-.214,z+.178,.056,ink)
    sign("D.J.   •   SERVICE",x,y-.214,z+.124,.025,ink)
    for dx in (-.197,.197):
        for h in (.045,.301):
            block("Case staple",(x+dx,y-.211,z+h),(.021,.002,.003),steel,0)


def console():
    group("Audition cabinet")
    block("Cabinet shell",(-2.15,3.28,.43),(.598,1.93,.86),wood,.005,grain=(2,1))
    block("Veneer top",(-2.145,3.28,.881),(.655,1.98,.042),walnut,.006,grain=(1,0))
    for i in range(3):
        y = 2.65+i*.64
        block("Sliding veneer door",(-1.842,y,.475),(.023,.63,.75),wood,.003,grain=(2,1))
        block("Recessed finger plate",(-1.827,y-.219,.68),(.009,.037,.133),bronze)
        block("Finger recess",(-1.821,y-.219,.68),(.004,.021,.111),ink)
    for i in range(27):
        block("Listening copy",(-2.04,2.99,.905+i*.006),(.325,.322,.0055),rng.choice(stocks),
              .0008,rng.uniform(-.07,.07))
    group("Portable tape recorder")
    x,y,z = -2.068,3.57,.902
    for dx in (-.133,.133):
        for dy in (-.176,.176):
            rod("Case foot",(x+dx,y+dy,z),(x+dx,y+dy,z+.008),.017,rubber)
    block("Removable service panel",(x,y,z+.004),(.211,.33,.004),steel)
    for dy in (-.127,.127):
        rod("Panel fastener",(x,y+dy,z+.001),(x,y+dy,z+.004),.009,nickel)
    block("Cloth travel case",(x,y,z+.076),(.368,.48,.14),slot("Worn chestnut leather"),.026)
    block("Polished case binding",(x,y,z+.138),(.371,.482,.014),nickel,.006)
    block("Recorder faceplate",(x,y,z+.151),(.365,.475,.021),olive,.007)
    for s in (-1,1):
        axis = Vector((x-.043,y+s*.112,z+.162))
        rod("Reel flange",axis,axis+Z*.006,.102,trim,48)
        rod("Recording tape",axis+Z*.006,axis+Z*.022,.073+s*.018,ink,48)
        lathe("Reel rim",axis,[(.092,.021),(.101,.021),(.101,.026),(.092,.026),(.092,.021)],nickel,48)
        rod("Spool boss",axis+Z*.006,axis+Z*.029,.038,trim,32)
        rod("Reel spindle",axis+Z*.029,axis+Z*.04,.01,enamel)
        for j in range(3):
            a = j*tau/3+s*.3
            block("Spool spoke",axis+Vector((.063*cos(a),.063*sin(a),.024)),(.064,.025,.004),trim,.001,a)
        knob = Vector((x+.14,y+s*.17,z+.161))
        rod("Gain control",knob,knob+Z*.028,.028,enamel,24)
        rod("Brushed knob cap",knob+Z*.028,knob+Z*.03,.023,nickel,24)
        block("Handle clasp",(x+.189,y+s*.142,z+.073),(.014,.042,.065),nickel)
    tube("Suitcase handle",[(x+.19,y-.142,z+.073),(x+.22,y-.112,z+.073),
                            (x+.22,y+.112,z+.073),(x+.19,y+.142,z+.073)],.012,rubber)
    block("Tape head shield",(x+.079,y,z+.186),(.063,.193,.049),cream,.009)
    for i in range(6):
        block("Transport key",(x+.144,y-.096+i*.038,z+.175),(.061,.033,.028),cream if i else red,.005)
    for i in range(13):
        block("Loudspeaker slot",(x-.135+i*.019,y-.241,z+.071),(.008,.003,.067),ink,0)


def walls():
    group("Local handbills")
    block("Masonry pier",(2.201,4.378,1.325),(.54,.146,2.65),slot("Lime mortar"))
    for row in range(34):
        for col in range(4):
            a = 1.931+(.211*(col-.5*(row%2)))
            lo,hi = max(1.931,a),min(2.471,a+.202)
            if hi>lo:
                block("Painted brick",((lo+hi)/2,4.301+rng.uniform(-.002,.002),row*.078+.036),
                      (hi-lo,.029,.07),wall,.004)
    for i,(x,y,z,w,tilt) in enumerate(((1.77,4.446,1.85,.298,-.05),(2.205,4.281,2.01,.341,.045),
                                       (1.749,4.446,1.336,.262,.038),(2.048,4.278,1.532,.215,-.08),
                                       (2.304,4.28,1.309,.225,.064),(1.84,4.446,.948,.16,-.035))):
        sheet = block(f"Concert bill {i+1}",(x,y,z),(w,.002,w*1.48),slot(f"Letterpress {i+1}"),.0005)
        sheet.rotation_euler.y = tilt
        for s in (-1,1):
            p = Vector((x,y,z))+Matrix.Rotation(tilt,3,'Y') @ Vector((s*w*.39,0,w*.68))
            rod("Bill tack",p+Y*.01,p-Y*.005,.005,bronze,10)
    group("Trade wall")
    block("Cork board backing",(-2.446,3.267,1.834),(.051,1.47,.864),wood,.008)
    block("Cork tile",(-2.417,3.267,1.834),(.012,1.417,.812),slot("Pressed cork"))
    for i in range(6):
        y = 2.795+i%3*.459
        z = 2.02-i//3*.372+rng.uniform(-.038,.038)
        block("Pinned clipping",(-2.406,y,z),(.26,.003,.316),
              slot("Record trade front page") if i%2==0 else slot(f"Letterpress {i}"),
              .001,pi/2).rotation_euler.x = rng.uniform(-.09,.09)
        rod("Map pin",(-2.42,y,z+.13),(-2.39,y,z+.13),.008,red)
    y,z = 3.883,1.81
    for x,w,h,paint in ((2.452,.713,.867,wood),(2.416,.67,.825,bronze),(2.408,.653,.805,ink)):
        block("Presentation frame",(x,y,z),(.056 if paint==wood else .012,w,h),paint,.004)
    p = Vector((2.4,y,z+.076))
    rod("Gilt presentation disc",p,p-X*.009,.242,ochre,80)
    for i in range(15):
        r=.096+i*.0094
        lathe("Stamped track",p,[(r,.0091),(r+.0019,.0092)],bronze,72,axis=-X)
    rod("Record label",p-X*.009,p-X*.011,.091,paper,48)
    rod("Spindle bore",p-X*.011,p-X*.014,.008,ink)
    block("Dedication",(2.395,y,z-.271),(.013,.362,.098),brass)
    sign("PRESENTATION COPY",2.385,y,z-.271,.032,ink,angle=-pi/2)
    for i in range(12):
        yy = 3.024+i*.011
        jacket = block("Filed LP",(2.002,yy,1.079),(.31,.01,.316),rng.choice(stocks),.001)
        jacket.rotation_euler.x=.16
    block("Album art",(2.002,3.014,1.079),(.302,.002,.311),slot("Letterpress 4"),0).rotation_euler.x=.16
    block("Bookend",(2.002,2.971,1.02),(.217,.008,.20),olive)
    block("Bookend sole",(2.002,3.026,.923),(.217,.117,.006),olive)


def meter(x, y):
    group("Curbside parking meter")
    rod("Post",(x,y,0),(x,y,1.074),.029,steel)
    lathe("Cast foot",(x,y,0),[(.081,0),(.082,.016),(.052,.032),(.039,.066),(.035,.178),(.029,.19)],steel,24)
    lathe("Coin vault",(x,y,1.01),[(.033,0),(.047,.012),(.065,.071),(.066,.136),(.075,.158)],trim,24)
    for s in (-1,1):
        for d,r,m in ((.043,.108,steel),(.048,.093,nickel),(.051,.084,ink),(.052,.062,paper)):
            rod("Meter dial",(x,y,1.192),(x,y+s*d,1.192),r,m,32)
        for i in range(11):
            a = i*pi/10
            block("Minute mark",(x+.069*cos(a),y+s*.054,1.192+.069*sin(a)),
                  (.013,.002,.004),cream,0).rotation_euler.y=-a
        block("Expired flag",(x,y+s*.055,1.188),(.098,.004,.024),red)
        block("Coin slot",(x,y+s*.066,1.111),(.041,.014,.009),ink)
    rod("Winding knob",(x,y,1.066),(x,y-.087,1.066),.024,bronze)
    block("Meter key",(x,y-.087,1.066),(.072,.018,.014),nickel)


def sedan(name, x, y, paint, angle):
    group(name)
    # Eight-sided plan sections taper at the rockers, belt and window pillars.
    def shell(part, levels, finish, radius):
        points = []
        for z,left,right,w,clip in levels:
            points += [(u,v,z) for u,v in ((left+clip,-w),(right-clip,-w),(right,-w+clip),
                        (right,w-clip),(right-clip,w),(left+clip,w),(left,w-clip),(left,-w+clip))]
        faces = [tuple(reversed(range(8))),tuple(range(len(points)-8,len(points)))]
        faces += [(j+i,j+(i+1)%8,j+(i+1)%8+8,j+i+8) for j in range(0,len(points)-8,8) for i in range(8)]
        bevel(mesh(part,points,faces,finish),radius,3)
    shell("Pressed body",[(.26,-2.23,2.26,.79,.16),(.47,-2.324,2.35,.885,.106),
          (.774,-2.301,2.35,.902,.093),(.91,-2.183,2.316,.857,.112)],paint,.053)
    shell("Pillar surround",[(.89,-1.327,1.594,.811,.154),(1.394,-.862,1.095,.714,.155)],trim,.036)
    shell("Wraparound glazing",[(.936,-1.305,1.57,.816,.151),(1.362,-.921,1.15,.739,.154)],blue,.023)
    shell("Two tone roof",[(1.354,-.94,1.175,.755,.14),(1.406,-.91,1.13,.749,.16),
          (1.461,-.76,.946,.659,.178)],bone,.032)
    block("Undercarriage",(0,0,.255),(3.98,1.52,.123),rubber,.045)
    for s in (-1,1):
        for u in (-1.416,1.40):
            arch = [(u+.369*cos(j*pi/32),s*.899,.19+.369*sin(j*pi/32)) for j in range(2,31)]
            tube("Wheel opening lip",arch,.014,trim).data.bevel_resolution=1
            p=Vector((u,s*.784,.19))
            lathe("Tire",p,[(.001,-.085),(.287,-.085),(.335,-.049),(.345,.01),(.345,.096),
                  (.328,.138),(.258,.15),(.001,.15)],rubber,40,axis=s*Y)
            for d,r,m in ((.154,.259,cream),(.159,.224,steel),(.168,.203,paint),(.173,.156,nickel)):
                rod("Whitewall and rim",p+s*Y*.148,p+s*Y*d,r,m,40)
            lathe("Domed hubcap",p,[(.151,.173),(.146,.19),(.084,.216),(.001,.222)],trim,32,axis=s*Y)
        for u in (-.836,.119,.98):
            rod("Window pillar",(u,s*.814,.913),(u+.018,s*.73,1.373),.025,trim,8)
        for u in (-.156,.905):
            block("Door pull",(u,s*.909,.815),(.172,.048,.027),nickel,.009)
        for u in (-.986,.053,1.134):
            rod("Shut line",(u,s*.885,.493),(u,s*.901,.777),.006,steel,8)
        block("Chrome sweep",(0,s*.907,.694),(4.428,.018,.035),nickel,.007)
        block("Rocker molding",(0,s*.867,.346),(2.103,.038,.034),trim)
        block("Bumper",(s*2.306,0,.386),(.158,1.79,.134),nickel,.05)
        block("License plate",(s*2.396,0,.404),(.018,.329,.151),ink)
        for d,r,m in ((2.318,.132,nickel),(2.343,.104,cream)):
            rod("Sealed beam",(-2.215,s*.669,.688),(-d,s*.669,.688),r,m,20)
        block("Tail lamp",(2.348,s*.707,.719),(.064,.229,.115),red,.028)
    block("Grille recess",(-2.321,0,.649),(.05,1.028,.315),ink,.022)
    for i in range(6):
        block("Grille rib",(-2.349,0,.519+i*.05),(.015,1.01,.019),nickel)
    bpy.context.view_layer.update()
    move = Matrix.Translation((x,y,0)) @ Matrix.Rotation(angle,4,'Z')
    for obj in office.collection.objects:
        obj.matrix_world = move @ obj.matrix_world


def avenue():
    group("Across the avenue")
    block("Road",(0,11,-.245),(27,14,.18),road,0,grain=(0,1),scale=(3,3))
    for y in (5.96,14.96):
        for x in range(-11,12):
            block("Sidewalk slab",(x,y,-.09),(.993,2.64,.175),paving,.009)
            block("Granite curb",(x,y+(1.26 if y<10 else -1.26),-.09),(.997,.153,.184),trim,.006)
    for i,shop in enumerate(("LUNCHEONETTE","MARTIN  &  SONS","CLEANERS","PHARMACY","BAKERY")):
        x = (i-2)*5
        paint = (wine,olive,teal,red,olive)[i]
        block("Brick frontage",(x,17,5),(5,1.6,10),brick if i%2 else slot("Buff brick"),
              .003,grain=(0,2),scale=(2.44,2.44))
        block("Display recess",(x,16.15,1.54),(4.68,.14,2.72),ink)
        for j in range(4):
            u = x-1.68+1.12*j
            block("Store glass",(u,16.055,1.49),(1.06,.027,2.45),slot("Shop reflection"),0)
            if j != i%4:
                block("Display apron",(u,16.025,.259),(1.08,.104,.514),paint)
                block("Showcase sill",(u,15.967,.513),(1.13,.206,.05),cream)
                for k in range(4):
                    h = rng.uniform(.16,.465)
                    block("Shop display",(u-.394+k*.26,15.99,.545+h/2),(.226,.054,h),rng.choice(stocks))
            else:
                block("Shop door brass rail",(u,15.944,.985),(1.12,.043,.045),brass)
                block("Shop door kicker",(u,16.008,.128),(1.12,.066,.256),bronze)
            block("Transom rail",(u,15.992,2.11),(1.12,.132,.056),cream)
        for j in range(5):
            block("Display mullion",(x-2.24+j*1.12,16,1.43),(.058,.142,2.85),cream)
        for z,depth in ((3.66,.432),(3.786,.58),(6.744,.29)):
            block("Cornice",(x,16.15,z),(4.995,depth,.119),paving,.014)
        block("Painted fascia",(x,16.021,3.336),(4.786,.249,.552),paint)
        sign(shop,x,15.89,3.341,.398,cream,width=.891)
        for j in range(23):
            u = x-2.332+j*.212
            textile = cream if j%2==0 else paint
            block("Canvas stripe",(u,15.521,2.926),(.212,1.115,.033),textile,.003).rotation_euler.x=.313
            block("Valance",(u,14.994,2.668),(.212,.026,.184),textile)
            rod("Scallop",(u,14.981,2.576),(u,15.007,2.576),.106,textile,16)
        for dx in (-1.48,0,1.48):
            for z in (5.21,8.1):
                u=x+dx
                block("Sash recess",(u,16.14,z),(1.111,.16,1.942),steel)
                for dz in (-.441,.441):
                    block("Window pane",(u,16.045,z+dz),(.94,.04,.815),blue)
                    block("Meeting stile",(u,16.009,z+dz),(.031,.04,.815),cream)
                h = rng.uniform(.19,.839)
                block("Roller shade",(u,16.018,z+.854-h/2),(.923,.01,h),rng.choice(stocks))
                block("Sill",(u,16,z-.98),(1.26,.41,.135),paving)
                block("Lintel",(u,16.079,z+.993),(1.244,.271,.167),paving)
                if rng.random()<.3:
                    block("Window air conditioner",(u,15.91,z-.642),(.708,.39,.457),cream)
                    for j in range(6):
                        block("Condenser louver",(u,15.709,z-.781+j*.051),(.58,.016,.025),steel)
        if i%2:
            for z in (4.26,7.15):
                block("Escape platform",(x,15.563,z),(3.753,1.103,.085),steel)
                for j in range(24):
                    rod("Iron baluster",(x-1.84+j*.16,15.053,z),(x-1.84+j*.16,15.053,z+.921),.015,steel,8)
                rod("Escape rail",(x-1.88,15.053,z+.921),(x+1.88,15.053,z+.921),.029,steel,8)
                for u in (-1,1):
                    rod("Stair stringer",(x-1.24,15.58+.33*u,z),(x+1.24,15.58+.33*u,z+2.89),.057,steel,8)
                for j in range(15):
                    block("Stair tread",(x-1.24+j*.165,15.58,z+j*.193),(.17,.676,.039),steel)
    meter(.503,6.813)
    sedan("Ivory two-door",-5.246,12.572,bone,pi-.044)
    sedan("Seafoam sedan",1.82,12.41,slot("Sage lacquer"),.21)
    sedan("Blue hardtop",5.173,8.614,teal,-.23)


def refit():
    """Repair contact points on the inherited props in their original coordinates."""
    chair = bpy.data.collections["Olive fiberglass guest chair"]
    office.collection = chair
    legs = [o.data.splines[0].points for o in chair.objects if o.name.startswith("Steel rod leg")]
    for i, points in enumerate(legs):
        top = points[0].co.xyz
        rod("Rubber mounting boss",top-Z*.008,top+Z*.044,.019,rubber,20,.026)
        rod("Mount washer",top-Z*.009,top-Z*.003,.017,nickel)
        points[2].co.z = .018
    # Each rail meets the splayed legs at the actual interpolation point.
    joins = [leg[1].co.lerp(leg[2].co,.06/.202) for leg in legs]
    for i, rail in enumerate(o for o in chair.objects if o.name.startswith("Side stretcher")):
        ends = rail.data.splines[0].points
        ends[0].co, ends[1].co = joins[2*i], joins[2*i+1]
        chair.objects["Cross stretcher"].data.splines[0].points[i].co = ends[0].co.lerp(ends[1].co,.5)

    office.collection = bpy.data.collections["Honey Bakelite rotary telephone"]
    base = office.collection.objects["Inset steel telephone base"]
    def p(x,y,z):
        return base.location + base.rotation_euler.to_matrix() @ Vector((x,y,z-.005))

    cord = office.collection.objects["Coiled handset cable"]
    start = cord.data.splines[0].points[-1].co.xyz
    tube("Cord return",[start,p(-.142,-.135,.013),p(-.152,-.105,.014),p(-.15,-.071,.022),
                        p(-.133,-.064,.024)],.004,slot("Golden brown handset cable"))
    rod("Cord strain relief",p(-.145,-.064,.024),p(-.128,-.064,.024),.008,rubber)
    for x in (-.105,.105):
        for y in (-.088,.087):
            rod("Phone foot",p(x,y,-.004),p(x,y,.001),.016,rubber)
    block("Telephone service card",p(0,0,-.0005),(.142,.096,.001),paper,0,base.rotation_euler.z)
    office.collection = bpy.data.collections["OfficePhoneReceiver"]
    for s in (-1,1):
        end = p(s*.159*.92,.022,.123)
        normal = base.rotation_euler.to_matrix() @ Vector((-s*.36,-.18,-.916)).normalized()
        u = normal.orthogonal().normalized()
        v = normal.cross(u)
        for i in range(12):
            a = tau*i/12
            bore = end + .021*(u*cos(a)+v*sin(a))
            rod("Transmitter perforation",bore+normal*.023,bore+normal*.025,.0024,ink,8)

    # Bridge from the raised pad to the desktop with the underside of the leather cover.
    office.collection = bpy.data.collections["Leather checkbook and cheques"]
    for name in ("Grained leather flap","Leather checkbook support"):
        obj = office.collection.objects[name]
        for vertex in obj.data.vertices:
            if vertex.co.z < .86:
                vertex.co.z = .845 if name.endswith("support") else .821




def figure(name, x, y, floor, heading, coat, legs, skin, hair, skirt=False, hat=False, stride=.24, height=1.0):
    """A passer-by in mid-stride. Modelled facing +X, then turned to their heading."""
    group(name)
    shoe = slot("Shoe leather")
    hip, shoulder = .88, 1.43
    for side, phase in ((-1, 1), (1, -1)):
        foot = Vector((phase*stride, side*.085, .075))
        knee = Vector((phase*stride*.55+.02, side*.085, .48))
        top = Vector((0, side*.085, hip))
        if skirt:
            rod("Calf", foot, knee, .037, skin, 12, .052)
        else:
            rod("Trouser shin", foot, knee, .056, legs, 12, .068)
            rod("Trouser thigh", knee, top, .068, legs, 12, .085)
        block("Shoe", foot+Vector((.045, 0, -.045)), (.22 if not skirt else .18, .095, .065), shoe, .025)
        swing = -phase*stride*.62
        joint = Vector((swing*.35, side*.235, 1.12))
        hand = Vector((swing, side*.245, .84))
        rod("Sleeve", Vector((0, side*.19, shoulder-.04)), joint, .06, coat, 12, .048)
        rod("Forearm", joint, hand, .048, coat, 12, .036)
        lathe("Hand", hand, [(.001, -.085), (.030, -.06), (.034, -.02), (.028, .002), (.001, .004)], skin, 10, y_scale=.6)
    if skirt:
        lathe("Skirt", (0, 0, .46), [(.001, .0), (.205, .005), (.175, .2), (.125, .45), (.12, .5)], legs, 20, y_scale=.86)
        profile = [(.001, .94), (.128, .945), (.122, 1.05), (.158, 1.3), (.172, 1.4), (.09, 1.47), (.001, 1.48)]
    else:
        profile = [(.001, .80), (.172, .805), (.152, 1.0), (.158, 1.12), (.19, 1.36), (.175, 1.44), (.085, 1.48), (.001, 1.49)]
    lathe("Coat", (0, 0, 0), profile, coat, 24, y_scale=1.22)
    block("Shirt front", (.168 if not skirt else .14, 0, 1.36), (.02, .07, .14), slot("Shirt cotton"), .008)
    rod("Neck", (0, 0, 1.45), (.008, 0, 1.55), .048, skin, 12)
    lathe("Head", (.012, 0, 1.52), [(.001, 0), (.055, .018), (.088, .07), (.094, .13), (.08, .19), (.046, .225), (.001, .232)],
          skin, 20, y_scale=.88)
    if skirt:
        lathe("Set hair", (-.014, 0, 1.54), [(.06, 0), (.11, .04), (.118, .12), (.105, .19), (.062, .235), (.001, .248)],
              hair, 20, y_scale=.98)
    else:
        lathe("Cropped hair", (-.006, 0, 1.63), [(.096, 0), (.097, .04), (.082, .095), (.047, .13), (.001, .137)],
              hair, 20, y_scale=.92)
    if hat:
        lathe("Hat brim", (.012, 0, 1.70), [(.001, .0), (.152, .0), (.156, .012), (.104, .016), (.001, .016)], legs, 24, y_scale=.9)
        lathe("Hat crown", (.012, 0, 1.71), [(.103, .0), (.094, .075), (.072, .095), (.001, .082)], legs, 24, y_scale=.88)
        lathe("Hat band", (.012, 0, 1.718), [(.105, 0), (.102, .026)], shoe, 24, y_scale=.89)
    bpy.context.view_layer.update()
    move = Matrix.Translation((x, y, floor)) @ Matrix.Rotation(heading, 4, 'Z') @ Matrix.Scale(height, 4)
    for obj in office.collection.objects:
        obj.matrix_world = move @ obj.matrix_world


def passersby():
    """Mid-morning foot traffic, mostly on the far sidewalk, as in the concept."""
    mat = slot
    walk = -.003
    for i, (x, y, heading, coat, legs, skin, hair, skirt, hat, stride, height) in enumerate((
            (-4.75, 14.5, 0, "Stone gabardine", "Brown tweed", "Complexion fair", "Hair brown", False, True, .2, .98),
            (-3.45, 14.1, pi-.2, "Brown tweed", "Charcoal suiting", "Complexion deep", "Hair black", False, False, .27, 1.02),
            (-2.35, 15.1, -pi/2+.15, "Camel coating", "Camel coating", "Complexion fair", "Hair auburn", True, False, .15, .96),
            (-1.55, 14.3, pi, "Charcoal suiting", "Charcoal suiting", "Complexion olive", "Hair black", False, True, .24, 1.0),
            (-.55, 15.3, 0, "Stone gabardine", "Rose wool", "Complexion fair", "Hair brown", True, False, .17, .95),
            (2.55, 14.6, pi+.1, "Navy serge", "Navy serge", "Complexion deep", "Hair black", False, True, .22, 1.0),
            (1.93, 6.95, 0, "Stone gabardine", "Charcoal suiting", "Complexion olive", "Hair brown", True, False, .19, .96))):
        figure(f"Passer-by {i+1}", x, y, walk, heading, mat(coat), mat(legs), mat(skin), mat(hair),
               skirt, hat, stride, height)


def notepad(scene, u, v):
    """Spiral pad with the morning's scrawl, placed by its position on the 1920 x 1080 desk view."""
    group("Desk notepad")
    camera = scene.camera
    frame = camera.data.view_frame(scene=scene)
    top_right, bottom_right, bottom_left, top_left = frame
    local = top_left.lerp(top_right, u/1920).lerp(bottom_left.lerp(bottom_right, u/1920), v/1080)
    bpy.context.view_layer.update()
    eye = camera.matrix_world.translation
    ray = (camera.matrix_world @ local) - eye
    point = eye + ray*((.828-eye.z)/ray.z)
    turn = camera.matrix_world.to_euler().z - .16
    spin = Matrix.Rotation(turn, 3, 'Z')

    def p(a, b, h=0):
        return point + spin @ Vector((a, b, h))

    block("Card back", p(0, 0, -.004), (.166, .228, .006), kraft, .002, turn)
    block("Writing pad", p(0, 0, .002), (.160, .220, .008), paper, .002, turn)
    for j in range(13):
        b = .072-j*.0135
        block("Blue rule", p(0, b, .0062), (.146, .0006, .0002), slot("Navy serge"), 0, turn)
    block("Margin rule", p(-.048, -.008, .0063), (.0007, .18, .0002), red, 0, turn)
    for k in range(17):
        a = -.068+k*.0085
        tube("Spiral wire", [p(a, .103, .006), p(a, .112, .013), p(a, .117, .004), p(a, .112, -.005)], .0012, nickel)
    hand = Random(1960)
    for j in range(8):
        b = .075-j*.0135
        a = -.043
        stop = hand.uniform(.012, .062)
        while a < stop:
            word = hand.uniform(.009, .026)
            strokes = max(4, int(word/.0026))
            tube("Longhand", [p(a+word*i/strokes, b+hand.uniform(-.0006, .0052), .0068) for i in range(strokes+1)],
                 .00045, ink).data.bevel_resolution = 0
            a += word+.0055
