"""Editable storefront assemblies, in metres. +Y looks out of the shop."""
from math import pi, tau, sin, cos, atan2
from random import Random

import bpy
from mathutils import Matrix, Vector

import build_office as office
from build_office import group, mesh, bevel, card, lathe, tube, link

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
wall, red, ochre, ink, kraft, tape, pane, trim, teal = map(slot, (
    "Limestone wash", "Vermilion ink", "Gold leaf", "Midnight ink", "Corrugated card", "Gummed tape",
    "Plate glass", "Satin aluminum", "Petrol lacquer"))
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
    arm = block("Walnut lamp upright",(low+elbow)/2,(.064,.050,(elbow-low).length),slot("Teak lamp column"),.008,grain=(2,0))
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
    lathe("Pear bulb",center,[(max(r,.001),h) for r,h in office.smooth_rows([(.001,-.020),(.018,-.018),(.036,-.009),(.050,.008),(.055,.032),(.049,.056),
          (.026,.082),(.025,.103)],5)],slot("Tungsten bulb glass"),axis=axis)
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
    blade.rotation_euler.x=.5
    repeat = blade.modifiers.new("Slat pitch","ARRAY")
    repeat.count, repeat.use_relative_offset, repeat.use_constant_offset = 9, False, True
    repeat.constant_offset_displace = (0,-.047*sin(.5),-.047*cos(.5))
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
    left, right, high, low = -1.74, -.20, 1.94, 1.50
    card("Gold leaf lettering",[(left,4.712,high),(right,4.712,high),(right,4.712,low),(left,4.712,low)],
         slot("Window lettering"),cuts=1)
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
    rod("Enamel sign hook",(1.04,4.54,1.955),(1.04,4.47,1.955),.009,brass)
    for x in (.905,1.175):
        rod("Sign cord",(1.04,4.48,1.955),(x,4.48,1.770),.002,ink,8)
        rod("Sign eyelet",(x,4.48,1.770),(x,4.453,1.770),.008,brass)
    block("Enamel sign rim",(1.04,4.48,1.69),(.352,.014,.190),teal,.006)
    block("Enamel sign field",(1.04,4.471,1.69),(.348,.006,.160),cream)
    sign("OPEN",1.04,4.465,1.69,.156,ink,width=.655,weight=.029)
    for obj in list(office.collection.objects):
        if obj != hinge:
            obj.parent = hinge
            obj.matrix_parent_inverse = Matrix.Translation(-hinge.location)

def cover(name, corners, index, lift=0):
    """One album cover from the printed sheet of sixteen."""
    u, v = index%4/4, index//4/4
    return card(name, corners, slot("Album covers"), (u+.003,v+.003,u+.247,v+.247), lift, cuts=1)


def upright_cover(x, y, z, size, index, lean=0):
    """A jacket standing on edge and facing the desk."""
    half, back = size/2, size*sin(lean)
    top = z+size*cos(lean)
    return cover("Album cover",[(x-half,y+back,top),(x+half,y+back,top),(x+half,y,z),(x-half,y,z)],index)


def carton(x, y, z, label, opened=False, flaps=False):
    """A corrugated shipping carton. Label counts along the printed sheet: 45s, singles, returns, LPs, outbound, sleeves."""
    block("Carton bottom",(x,y,z+.006),(.45,.42,.012),kraft)
    for s in (-1,1):
        block("Corrugated side",(x+s*.221,y,z+.181),(.008,.42,.338),kraft,.001)
        block("Folded end",(x,y+s*.206,z+.181),(.434,.008,.338),kraft,.001)
        block("Taped corner",(x+s*.2235,y-.2085,z+.181),(.006,.006,.334),tape,.001)
    if opened:
        first = rng.randrange(16)
        for i in range(22):
            h = .32 + rng.uniform(0,.021)
            yy = y-.144+i*.0148
            block("Promo jacket",(x+rng.uniform(-.004,.004),yy,z+.14+h/2),(.314,.009,h),rng.choice(stocks),.001,
                  rng.uniform(-.012,.012))
        upright_cover(x,y-.1500,z+.146,.316,first)
        block("Packing riser",(x,y,z+.076),(.39,.39,.128),kraft)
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
    if label is not None:
        u, v = label%2/2, label//2/3
        tilt = rng.uniform(-.03,.03)
        def p(dx,dz):
            return Vector((x+dx*cos(tilt)-dz*sin(tilt),y-.2115,z+.150+dx*sin(tilt)+dz*cos(tilt)))
        card("Routing label",[p(-.120,.070),p(.120,.070),p(.120,-.070),p(-.120,-.070)],slot("Carton labels"),
             (u+.004,v+.005,u+.496,v+.328),cuts=1)
    for dx in (-.197,.197):
        for h in (.045,.301):
            block("Case staple",(x+dx,y-.211,z+h),(.021,.002,.003),steel,0)


def pile(name, x, y, z, count, top=None, angle=0, size=.314, edge=.0052):
    """A stack of jackets, none quite square to the next."""
    group(name)
    for i in range(count):
        turn = angle+rng.uniform(-.06,.06)
        dx,dy = rng.uniform(-.008,.008),rng.uniform(-.008,.008)
        if i == count-1:
            turn, dx, dy = angle, 0, 0
        stock = rng.choice(stocks)
        block("Record jacket",(x+dx,y+dy,z+edge*(i+.5)),(size,size,edge*.82),stock,.0008,turn)
        if i % 3 == 1:
            block("Disc edge",(x+dx+.004,y+dy-.005,z+edge*(i+.5)+edge*.42),(size*.97,size*.97,.0009),black,0,turn)
    height = z+edge*count
    spin = Matrix.Rotation(angle,3,'Z')
    corners = [Vector((x,y,height+.0004))+spin@Vector((a*size/2,b*size/2,0)) for a,b in ((-1,1),(1,1),(1,-1),(-1,-1))]
    if top is not None:
        cover("Top album cover",corners,top)
    return corners


def console():
    group("Audition cabinet")
    block("Cabinet shell",(-2.15,3.28,.43),(.598,1.93,.86),wood,.005,grain=(2,1))
    block("Veneer top",(-2.145,3.28,.881),(.655,1.98,.042),walnut,.006,grain=(1,0))
    for i in range(3):
        y = 2.65+i*.64
        block("Sliding veneer door",(-1.842,y,.475),(.023,.63,.75),wood,.003,grain=(2,1))
        block("Recessed finger plate",(-1.827,y-.219,.68),(.009,.037,.133),bronze)
        block("Finger recess",(-1.821,y-.219,.68),(.004,.021,.111),ink)
    pile("Listening copies",-2.05,2.93,.902,30,3,.05)
    pile("Second listening copies",-2.12,2.52,.902,17,9,-.12)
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


def bill(p, w, tilt, index, along):
    """A show card tacked to a wall, one lower corner lifting."""
    h, out = w*1.48, along.cross(Z)
    spin = Matrix.Rotation(-tilt if along == X else tilt,3,out)
    def at(a,b,lift=.001):
        return p+spin@(along*a+Z*b)+out*lift
    u, v = index%3/3, index//3/2
    sheet = card(f"Concert bill {index+1}",[at(-w/2,h/2),at(w/2,h/2),at(w/2,-h/2),at(-w/2,-h/2)],slot("Handbills"),
                 (u+.002,v+.002,u+.331,v+.498),cuts=8)
    for vertex in sheet.data.vertices:
        d = vertex.co-p
        a, b = d.dot(along)/w, d.z/h
        vertex.co += out*(.020*max(0,(a-b)-.55)**2*8)
    for face in sheet.data.polygons:
        face.use_smooth = True
    for s in (-1,1):
        rod("Bill tack",at(s*w*.43,h*.46,0),at(s*w*.43,h*.46,.005),.005,bronze,10)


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
    for i,(x,y,z,w,tilt) in enumerate(((1.77,4.446,1.85,.30,-.03),(2.205,4.281,2.01,.34,.025),
                                       (1.749,4.446,1.345,.262,.02),(2.048,4.278,1.532,.215,-.04),
                                       (2.304,4.28,1.309,.225,.035),(1.84,4.446,.948,.17,-.02))):
        bill(Vector((x,y,z)),w,tilt,i,X)
    group("Trade wall")
    block("Cork board backing",(-2.446,3.267,1.834),(.051,1.47,.864),wood,.008)
    block("Cork tile",(-2.417,3.267,1.834),(.012,1.417,.812),slot("Pressed cork"))
    for i,(y,z,w,tilt) in enumerate(((2.70,2.03,.20,.04),(2.95,2.00,.215,-.03),(3.22,2.045,.19,.02),
                                     (2.74,1.66,.21,-.04),(3.02,1.65,.19,.05),(3.27,1.68,.205,-.02))):
        bill(Vector((-2.409,y,z)),w,tilt,(i*5+1)%6,Y)
    card("Pinned trade page",[(-2.408,3.60,2.17),(-2.408,3.92,2.18),(-2.408,3.925,1.70),(-2.408,3.605,1.69)],
         slot("Record trade front page"),cuts=1)
    rod("Map pin",(-2.41,3.76,2.155),(-2.39,3.76,2.155),.008,red)
    # The first notice the label ever had, framed.
    for x,w,h,paint in ((-2.452,.40,.56,wood),(-2.434,.35,.51,paper)):
        block("Framed notice",(x,4.30,1.80),(.036,w,h),paint,.004)
    card("Framed notice print",[(-2.4155,4.155,1.99),(-2.4155,4.445,1.99),(-2.4155,4.445,1.61),(-2.4155,4.155,1.61)],
         slot("Aged newsprint and framed record"),cuts=1)
    y,z = 3.883,1.81
    for x,w,h,paint in ((2.452,.713,.867,wood),(2.416,.67,.825,bronze),(2.408,.653,.805,ink)):
        block("Presentation frame",(x,y,z),(.056 if paint==wood else .012,w,h),paint,.004)
    p = Vector((2.4,y,z+.076))
    face = [p-X*.0095+Vector((0,.242*cos(i*tau/80),.242*sin(i*tau/80))) for i in range(80)]
    rod("Gilt presentation disc",p,p-X*.009,.242,ochre,80)
    mesh("Gold-plated face",face,[tuple(reversed(range(80)))],slot("Gold-plated disc"),
         [(.5-.5*cos(i*tau/80),.5+.5*sin(i*tau/80)) for i in range(80)])
    rod("Record label",p-X*.0096,p-X*.0115,.091,paper,48)
    rod("Spindle bore",p-X*.0115,p-X*.014,.008,ink)
    block("Dedication",(2.395,y,z-.271),(.013,.362,.098),brass)
    sign("PRESENTATION COPY",2.385,y,z-.271,.032,ink,angle=-pi/2)
    for i in range(12):
        yy = 3.024+i*.011
        jacket = block("Filed LP",(2.002,yy,1.079),(.31,.01,.316),rng.choice(stocks),.001)
        jacket.rotation_euler.x=.16
    upright_cover(1.995,2.975,.924,.314,7,.16)
    upright_cover(1.90,2.945,.924,.314,12,.20)
    block("Bookend",(2.002,3.21,1.02),(.217,.008,.20),olive)
    block("Bookend sole",(2.002,3.15,.923),(.217,.117,.006),olive)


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

    block("Telephone service card",p(0,0,-.0005),(.142,.096,.001),paper,0,base.rotation_euler.z)
    # Bridge from the raised pad to the desktop with the underside of the leather cover.
    office.collection = bpy.data.collections["Leather checkbook and cheques"]
    for name in ("Grained leather flap","Leather checkbook support"):
        obj = office.collection.objects[name]
        for vertex in obj.data.vertices:
            if vertex.co.z < .86:
                vertex.co.z = .845 if name.endswith("support") else .821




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
