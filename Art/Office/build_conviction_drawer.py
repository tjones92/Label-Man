"""Fit the conviction drawer to the office and export its art assets.

Run Blender in the background with --python pointing to this script. An optional
directory after -- receives a still of the open drawer for review.
"""

import math
from pathlib import Path
from random import Random
import sys

import bpy
import numpy as np
from mathutils import Vector

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import build_office as office


# In the office's coordinates, the seated player faces +Y and the drawer opens toward -Y.
CLOSED = Vector((-.105, .280, .595))
TRAVEL = .542
DEPTH = .594
OPEN = CLOSED + Vector((0, -TRAVEL, 0))
OPEN_FOCUS = OPEN + Vector((0, .258, .038))
OPEN_EYE = OPEN_FOCUS + Vector((0, -.294, .842))
OPEN_FRAME = 43
CARD_WIDTH, CARD_HEIGHT = .228, .304
CARD_Y, LINER_Z = .224, .023


def empty(name, parent=None, position=(0, 0, 0)):
    obj = office.link(bpy.data.objects.new(name, None), name)
    obj.empty_display_size = .022
    obj.parent = parent
    obj.location = position
    return obj


def use_material(name):
    return bpy.data.materials[name]


def fit_apron():
    """Replace the solid apron with the same outside profile and an 87 cm opening."""
    apron = bpy.data.objects['Desk apron']
    material = apron.data.materials[0]
    x0, y0, z0 = apron.location - apron.dimensions / 2
    x1, y1, z1 = apron.location + apron.dimensions / 2
    left, right = CLOSED.x - .439, CLOSED.x + .439
    head, pocket_end = CLOSED.z + .113, CLOSED.y + DEPTH + .012
    bpy.data.objects.remove(apron, do_unlink=True)

    office.group('Conviction drawer desk fitting')
    fitting = empty('ConvictionDrawerDeskFitting')
    for name, a, b in (
        ('Apron upper rail', (x0, y0, head), (x1, y1, z1)),
        ('Apron left return', (x0, y0, z0), (left, y1, head)),
        ('Apron right return', (right, y0, z0), (x1, y1, head)),
        ('Apron behind drawer', (left, pocket_end, z0), (right, y1, head)),
    ):
        a, b = Vector(a), Vector(b)
        office.box(name, (a + b) / 2, b - a, material, .006, grain=(0, 2)).parent = fitting

    oak = use_material('Dark stained end grain')
    for sign in (-1, 1):
        x = CLOSED.x + sign * .426
        office.box('Fixed hardwood runner', (x, y0 + .298, z0 + .005), (.025, .580, .017), oak,
                   .003, grain=(1, 2)).parent = fitting
    empty('DrawerOpenPosition', fitting, OPEN)
    empty('DrawerCameraTarget', fitting, OPEN_FOCUS)
    empty('DrawerCameraEye', fitting, OPEN_EYE)
    return fitting


def rounded_outline(width, height, radius, divisions=7):
    points = []
    for corner, (sx, sy) in enumerate(((1, 1), (-1, 1), (-1, -1), (1, -1))):
        for i in range(divisions + 1):
            a = (corner + i / divisions) * math.pi / 2
            points.append((sx * (width / 2 - radius) + radius * math.cos(a),
                           sy * (height / 2 - radius) + radius * math.sin(a)))
    return points


def flat_stock(name, outline, width, height, location, thickness, face, edge, parent, angle=0):
    points = [(x, y, 0) for x, y in outline]
    uv = [(x / width + .5, y / height + .5) for x, y in outline]
    obj = office.mesh(name, points, [tuple(range(len(points)))], face, uv)
    obj.parent, obj.location, obj.rotation_euler.z = parent, location, angle
    obj.data.materials.append(edge)
    solid = obj.modifiers.new('Stock thickness', 'SOLIDIFY')
    solid.thickness = thickness
    solid.material_offset_rim = 1
    return obj


def paper(name, base, seed, width=768, height=384):
    field = office.TextureField(width, height, seed)
    cloud = field.noise(7, 11)
    stains = np.clip((field.noise(23, 19) - .56) * 2.2, 0, 1)
    hue = office.palette(base[0], base[1], .37 + .38 * cloud - .22 * stains)
    return office.material(name, base[1], maps=office.paper_finish(name, field, hue))


def felt_liner():
    field = office.TextureField(1024, 768, 196011)
    edge = np.minimum.reduce((field.u, field.v, 1 - field.u, 1 - field.v))
    dye = field.noise(12, 10)
    fiber = field.noise(233, 213)
    rubbed = field.marks(175, (.005, .032), (.0009, .004), .25)
    tone = .40 + .31 * dye + .15 * (fiber - .5) + .30 * rubbed - .29 * np.exp(-edge / .022)
    maps = office.finish('Aged tobacco baize', office.palette('281912', '6d482d', tone),
                         .86 + .08 * fiber, .16 * fiber - .21 * rubbed, .54)
    return office.material('Aged tobacco baize', '68442e', maps=maps)


def text(name, body, max_width, height, location, mat, parent, font, angle=0, spacing=1):
    data = bpy.data.curves.new(name, 'FONT')
    data.body, data.font, data.align_x, data.align_y = body, font, 'CENTER', 'CENTER'
    data.space_character, data.space_line = spacing, 1.04
    obj = office.link(bpy.data.objects.new(name, data), name, mat)
    obj.parent, obj.location, obj.rotation_euler.z = parent, location, angle
    bpy.context.view_layer.update()
    scale = min(max_width / obj.dimensions.x, height / obj.dimensions.y)
    obj.scale = (scale,) * 3
    bpy.context.view_layer.update()
    return obj


def drawer_body():
    office.group('Conviction drawer')
    drawer = empty('ConvictionDrawer', position=CLOSED)
    walnut = use_material('Oiled desk and credenza').copy()
    walnut.name = 'Worn oiled walnut drawer face'
    walnut.node_tree.nodes['Principled BSDF'].inputs['Specular IOR Level'].default_value = .26
    veneer = use_material('Walnut panel 2')
    brass = use_material('Warm polished brass')
    dark_brass = use_material('Oxidized brass')
    rim = office.material('Rubbed walnut drawer edges', '754526', maps=office.walnut_finish(
        'Rubbed walnut drawer edges', 768, 512, 19604, '321a0e', '86502c', figured=True))
    rim.node_tree.nodes['Principled BSDF'].inputs['Specular IOR Level'].default_value = .26

    def board(name, loc, size, material, radius, grain, grain_scale=(.86, .28)):
        obj = office.box(name, loc, size, material, radius, grain=grain, grain_scale=grain_scale)
        obj.parent = drawer
        return obj

    board('Walnut drawer face', (0, 0, .054), (.864, .028, .104), walnut, .006, (0, 2))
    board('Front lining rail', (0, .024, .048), (.824, .025, .082), rim, .003, (0, 2))
    board('Tray bottom', (0, .303, .013), (.819, .550, .014), veneer, .003, (0, 1))
    board('Dovetailed back board', (0, .578, .044), (.824, .018, .071), rim, .003, (0, 2))
    for sign in (-1, 1):
        board('Drawer side', (sign * .407, .303, .046), (.019, .564, .071), rim, .003, (1, 2))
        board('Sliding runner', (sign * .420, .315, .023), (.011, .525, .012), dark_brass, .002, (1, 2))
        for y in (.046, .566):
            for z in (.035, .057):
                board('Exposed end-grain dovetail', (sign * .415, y, z), (.002, .014, .011),
                      veneer, .0008, (2, 1))

    flat_stock('Fitted baize lining', rounded_outline(.790, .530, .005), .790, .530,
               (0, .302, LINER_Z), .0025, felt_liner(), veneer, drawer)
    board('Stamped brass escutcheon', (0, -.017, .059), (.169, .008, .044), dark_brass, .004, (0, 2))
    for sign in (-1, 1):
        x = sign * .069
        office.cyl('Slotted brass mounting pin', (x, -.025, .059), (x, -.019, .059), .006,
                   brass, sides=16).parent = drawer
        board('Mounting pin slot', (x, -.0255, .059), (.006, .001, .0012), dark_brass, .0003, (0, 2))
    points = [(-.057, -.021, .064), (-.057, -.034, .063), (-.055, -.044, .055),
              (-.051, -.053, .039), (-.044, -.057, .034), (0, -.058, .033),
              (.044, -.057, .034), (.051, -.053, .039), (.055, -.044, .055),
              (.057, -.034, .063), (.057, -.021, .064)]
    office.tube('Curved brass bail pull', points, .007, brass).parent = drawer
    empty('DrawerPull', drawer, (0, -.050, .052))
    bay = empty('CardBay', drawer, (0, CARD_Y, LINER_Z + .001))
    bay['width_m'], bay['height_m'] = .540, .336
    empty('LeftCardSlot', drawer, (-.123, CARD_Y, LINER_Z + .001))
    empty('RightCardSlot', drawer, (.123, CARD_Y, LINER_Z + .001))
    empty('RenouncedCards', drawer, (-.328, .122, LINER_Z + .003))
    drawer['travel_m'] = TRAVEL
    drawer['card_width_m'], drawer['card_height_m'] = CARD_WIDTH, CARD_HEIGHT
    return drawer


def drawer_header(drawer, manila, ink, red, script_font, condensed):
    rng = Random(196018)
    width, height = .672, .084
    # Triangulated torn and slightly curled strip, with UVs through the ragged edge.
    verts, uv, faces = [], [], []
    columns, rows = 48, 6
    for j in range(rows + 1):
        for i in range(columns + 1):
            u, v = i / columns, j / rows
            x, y = (u - .5) * width, (v - .5) * height
            z = .00045 * math.sin(u * 21 + v * 4)
            if j in (0, rows):
                y += rng.uniform(-.0022, .0022) + .0014 * math.sin(u * 22 + j)
                z += rng.uniform(.0001, .0015)
            if i in (0, columns):
                x += rng.uniform(-.004, .004)
                z += .0016
            verts.append((x, y, z))
            uv.append((u, v))
    for j in range(rows):
        for i in range(columns):
            a = j * (columns + 1) + i
            faces.append((a, a + 1, a + columns + 2, a + columns + 1))
    header = office.mesh('Torn manila header', verts, faces, manila, uv)
    header.parent, header.location = drawer, (0, .506, LINER_Z + .004)
    solid = header.modifiers.new('Paper thickness', 'SOLIDIFY')
    solid.thickness = .00055
    title_z = .00165
    text('Header title', 'Convictions', .330, .048, (-.093, -.001, title_z), ink, header, script_font)
    text('Header subtitle', 'YOUR BELIEFS ABOUT\nTHE MUSIC BUSINESS', .188, .031,
         (.199, 0, title_z), ink, header, condensed, spacing=1.14)
    flat_stock('Header divider', [(-.00065, -.020), (.00065, -.020), (.00065, .020), (-.00065, .020)],
               .0013, .040, (.087, 0, title_z), .0001, ink, ink, header)
    starburst(header, (-.286, 0, title_z), .026, red)


def starburst(parent, location, radius, mat):
    x, y, z = location
    for i, length in enumerate((1, .64, .88, .72, 1, .69, .86, .62)):
        a = i * math.pi / 4 + .17
        dx, dy = math.cos(a), math.sin(a)
        spread = radius * .055
        points = [(x - dy * spread, y + dx * spread, z),
                  (x + dy * spread, y - dx * spread, z),
                  (x + dx * radius * length, y + dy * radius * length, z)]
        office.mesh('Printed starburst ray', points, [(0, 1, 2)], mat).parent = parent


def paperclip(parent, name, location, angle, wire, size=1):
    def arc(cx, cy, r, start, end):
        return [(cx + r * math.cos(a), cy + r * math.sin(a))
                for a in np.linspace(math.radians(start), math.radians(end), 12)]

    points = [(-.0043, -.005)]
    points += arc(0, .010, .0043, 180, 0)
    points += arc(-.0005, -.009, .0048, 0, -180)
    points += arc(-.0006, .006, .0047, 180, 0)
    points.append((.0041, -.003))
    clip = office.tube(name, [(x * size, y * size, 0) for x, y in points], .00072 * size, wire)
    clip.parent, clip.location, clip.rotation_euler.z = parent, location, angle


def prop_details(drawer, kraft, manila, ink, red, condensed):
    nickel = use_material('Polished aged nickel')
    edge = use_material('Dark stained end grain')
    oxblood = paper('Oxide red matchbook stock', ('52251d', 'a64937'), 71, 512, 384)
    striker = office.material('Match striking grit', '492821', .90)
    cream = office.material('Cream matchbook ink', 'e8cc8e', .78)
    pick = office.material('Cream celluloid', 'c59a63', maps=office.bakelite_finish())

    # Blank memo slips have their own mount for later player label art.
    for i, (dx, dy, angle) in enumerate(((.003, -.004, .10), (-.003, .003, -.035), (0, 0, .16))):
        flat_stock('Unruled memo slip', rounded_outline(.090, .111, .0025), .090, .111,
                   (-.327 + dx, .280 + dy, LINER_Z + .0009 + i * .00080), .0006,
                   manila if i == 2 else kraft, kraft, drawer, angle)
    imprint = empty('PlayerLabelMark', drawer, (-.331, .298, LINER_Z + .005))
    imprint.rotation_euler.z = .16
    imprint['max_width_m'], imprint['max_height_m'] = .070, .025
    paperclip(drawer, 'Memo paperclip', (-.350, .324, LINER_Z + .0044), .24, nickel, 1.12)

    # A short edit pencil lies above the slips. Its graphite and cedar are separate surfaces.
    pencil = empty('Editing pencil', drawer, (-.332, .419, LINER_Z + .0044))
    pencil.rotation_euler.z = -.17
    cedar = office.material('Pencil cedar', 'a77c52', .73)
    office.cyl('Oxblood lacquered pencil barrel', (-.046, 0, 0), (.027, 0, 0), .0038,
               red, sides=6).parent = pencil
    office.cyl('Sharpened cedar', (.027, 0, 0), (.039, 0, 0), .0038,
               cedar, r2=.0011, sides=6).parent = pencil
    office.cyl('Graphite point', (.039, 0, 0), (.042, 0, 0), .0011,
               ink, r2=.0001, sides=8).parent = pencil

    matchbook = empty('Studio matchbook', drawer, (.328, .286, LINER_Z))
    matchbook.rotation_euler.z = -.18
    office.box('Folded matchbook cover', (0, 0, .0048), (.070, .090, .007), oxblood, .0023,
               grain=(0, 1), grain_scale=(.070, .090)).parent = matchbook
    office.box('Raw paper booklet edge', (0, -.016, .0039), (.067, .055, .005), kraft, .001,
               grain=(0, 1), grain_scale=(.070, .090)).parent = matchbook
    office.box('Match striking strip', (0, -.031, .009), (.066, .012, .001), striker, .0006).parent = matchbook
    starburst(matchbook, (0, .024, .0093), .010, cream)
    text('Matchbook lettering', 'STUDIO\nMATCHES', .048, .022, (0, -.003, .0093), cream,
         matchbook, condensed, spacing=1.24)

    paperclip(drawer, 'Nickel paperclip', (.313, .199, LINER_Z + .001), -.83, nickel, 1.32)
    paperclip(drawer, 'Brass paperclip', (.352, .177, LINER_Z + .001), -.48,
              use_material('Oxidized brass'), 1.15)
    pick_outline = []
    for i in range(60):
        phi = i * math.tau / 60
        pick_outline.append((.019 * math.cos(phi) * (.83 + .29 * math.sin(phi)), .023 * math.sin(phi)))
    guitar_pick = flat_stock('Celluloid guitar pick', pick_outline, .039, .046,
                             (.335, .113, LINER_Z + .0015), .0012, pick, edge, drawer, .30)
    office.bevel(guitar_pick, .00042, 3)


def preview_cards(drawer, manila, ink, red, condensed, body_font):
    office.group('Preview only - conviction cards')
    card_art = office.material('Preview card from supplied art', 'ebe1c8', .79)
    image = bpy.data.images.load(str(HERE.parent / 'Conviction Cards' / 'gtrbands.png'))
    image.pack()
    nodes = card_art.node_tree.nodes
    image_node = nodes.new('ShaderNodeTexImage')
    image_node.image = image
    card_art.node_tree.links.new(image_node.outputs['Color'], nodes['Principled BSDF'].inputs['Base Color'])
    outline = rounded_outline(CARD_WIDTH, CARD_HEIGHT, .011)
    sample = flat_stock('Guitar Bands - supplied full-art mockup', outline, CARD_WIDTH, CARD_HEIGHT,
                        (-.123, CARD_Y, LINER_Z + .0038), .0019, card_art, manila, drawer, .018)
    office.bevel(sample, .0008)
    text('Preview card gain heading', 'GAIN', .042, .0083, (-.072, -.054, .00035), ink, sample, condensed)
    text('Preview card gain', 'Clearer traditional\nand teen pop deal reads', .176, .022,
         (-.019, -.074, .00035), ink, sample, body_font)
    text('Preview card cost heading', 'COST', .042, .0083, (-.072, -.098, .00035), red, sample, condensed)
    text('Preview card cost', 'Poorer guitar-band reads', .176, .0109,
         (-.024, -.112, .00035), ink, sample, body_font)

    # A faint removable slot guide, like a printed reference in the physical mockup.
    guide = empty('Empty slot mockup', drawer, (.123, CARD_Y, LINER_Z + .0006))
    guide_ink = office.material('Soft printed slot outline', 'ae8960', .86)
    office.tube('Empty slot keyline', [(*point, 0) for point in outline + outline[:1]],
                .00085, guide_ink).parent = guide
    text('Empty slot mockup caption', 'EMPTY SLOT', .100, .015, (0, .004, .0004), guide_ink,
         guide, condensed, spacing=1.26)
    text('Empty slot mockup note', 'EARNED THROUGH PLAY', .112, .009, (0, -.016, .0004),
         guide_ink, guide, condensed, spacing=1.10)


def shot(scene, drawer):
    office.group('Preview only - pullout shot')
    eye = scene.camera
    data = eye.data.copy()
    camera = office.link(bpy.data.objects.new('Conviction drawer shot camera', data), 'Conviction drawer shot camera')
    final_orientation = (OPEN_FOCUS - OPEN_EYE).to_track_quat('-Z', 'Y')
    camera.rotation_mode = 'QUATERNION'
    camera.data.clip_start = .025
    scene.render.resolution_x, scene.render.resolution_y = 1440, 1010

    closed_focus = CLOSED + Vector((0, -.021, .052))
    ready_eye = Vector((-.03, -.456, 1.211))
    ready_orientation = (closed_focus - ready_eye).to_track_quat('-Z', 'Y')
    for frame, loc, facing, lens in (
        (1, eye.location, eye.rotation_euler.to_quaternion(), eye.data.lens),
        (14, ready_eye, ready_orientation, 28),
        (OPEN_FRAME, OPEN_EYE, final_orientation, 30.4),
        (72, OPEN_EYE, final_orientation, 30.4),
    ):
        camera.location, camera.rotation_quaternion, data.lens = loc, facing, lens
        camera.keyframe_insert(data_path='location', frame=frame)
        camera.keyframe_insert(data_path='rotation_quaternion', frame=frame)
        data.keyframe_insert(data_path='lens', frame=frame)

    for frame, travel in ((1, 0), (14, 0), (OPEN_FRAME, TRAVEL), (72, TRAVEL)):
        drawer.location.y = CLOSED.y - travel
        drawer.keyframe_insert(data_path='location', index=1, frame=frame)

    # Roll the existing chair clear of the open drawer before its brass pull passes the arm pads.
    chair = empty('Chair preview clearance')
    for part in bpy.data.collections['Desk swivel chair'].objects:
        part.parent = chair
    for frame, offset in ((1, 0), (5, 0), (21, -.453), (72, -.453)):
        chair.location.y = offset
        chair.keyframe_insert(data_path='location', index=1, frame=frame)

    for name, location, power, color, size in (
        ('Drawer soft window key', (-.66, -.48, 1.53), 23, (1, .85, .69), .52),
        ('Drawer warm reflected fill', (.53, -.05, 1.19), 7, (1, .88, .76), .69),
    ):
        office.area(name, location, OPEN_FOCUS, power, color, size)
        light = bpy.data.lights[name]
        light.energy = 0
        light.keyframe_insert(data_path='energy', frame=1)
        light.keyframe_insert(data_path='energy', frame=14)
        light.energy = power
        light.keyframe_insert(data_path='energy', frame=OPEN_FRAME)

    # The original desktop set is retained in the source office. Keep its ashtray off this shot.
    for collection in bpy.data.collections:
        if collection.name == 'Molded glass ashtray' or collection.name.startswith('OfficeAshtrayWaste'):
            collection.hide_render = True
            collection.hide_viewport = True

    scene.camera = camera
    scene.frame_start, scene.frame_end = 1, 72
    scene.render.fps = 24
    scene.timeline_markers.new('Seated office view', frame=1)
    scene.timeline_markers.new('Start drawer travel', frame=14)
    scene.timeline_markers.new('Open drawer close-up', frame=OPEN_FRAME)


def export_model(scene, roots):
    scene.frame_set(1)
    bpy.ops.object.select_all(action='DESELECT')
    bpy.context.view_layer.update()
    converted_text = []
    for root in roots:
        root.select_set(True)
        for obj in root.children_recursive:
            if obj.users_collection[0].name.startswith('Preview only'):
                continue
            if obj.type == 'FONT':
                data = bpy.data.meshes.new_from_object(obj.evaluated_get(bpy.context.evaluated_depsgraph_get()))
                export = bpy.data.objects.new(obj.name + ' mesh', data)
                obj.users_collection[0].objects.link(export)
                export.parent, export.matrix_basis = obj.parent, obj.matrix_basis
                converted_text.append(export)
                export.select_set(True)
            else:
                obj.select_set(True)
    bpy.ops.export_scene.gltf(filepath=str(HERE.parent.parent / 'UI' / 'Office' / 'conviction_drawer.glb'),
                             use_selection=True, export_apply=True, export_animations=False,
                             export_extras=True, export_yup=True)
    for obj in converted_text:
        bpy.data.objects.remove(obj, do_unlink=True)


def build(preview):
    bpy.ops.wm.open_mainfile(filepath=str(HERE / 'Label Man Office.blend'))
    scene = bpy.context.scene
    office.scene = scene
    bpy.context.preferences.filepaths.save_version = 0
    fonts = HERE.parent.parent / 'UI' / 'Fonts'
    script_font = bpy.data.fonts.load(str(fonts / 'Yellowtail-Regular.ttf'))
    condensed = bpy.data.fonts.load(str(fonts / 'CourierPrime-Bold.ttf'))
    body_font = bpy.data.fonts.load(str(fonts / 'Gelasio.ttf'))
    script_font.pack()
    condensed.pack()
    body_font.pack()
    manila = paper('Aged ivory index paper', ('a68b62', 'e7ce9d'), 19607, 1024, 384)
    kraft = paper('Kraft paper and cut edges', ('745533', 'b9945f'), 31)
    ink = office.material('Letterpress black-brown', '33251e', .86)
    red = office.material('Oxblood letterpress ink', '842f22', .79)
    fitting = fit_apron()
    drawer = drawer_body()
    drawer_header(drawer, manila, ink, red, script_font, condensed)
    prop_details(drawer, kraft, manila, ink, red, condensed)
    preview_cards(drawer, manila, ink, red, condensed, body_font)
    shot(scene, drawer)
    export_model(scene, (fitting, drawer))

    scene.frame_set(OPEN_FRAME)
    scene.render.engine = 'CYCLES'
    scene.cycles.samples, scene.cycles.use_denoising = 24, True
    scene.view_settings.look = 'AgX - Medium High Contrast'
    bpy.ops.object.select_all(action='DESELECT')
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type == 'VIEW_3D':
                area.spaces.active.region_3d.view_perspective = 'CAMERA'
                area.spaces.active.region_3d.view_camera_zoom = 0
                area.spaces.active.overlay.show_overlays = False
    bpy.ops.wm.save_as_mainfile(filepath=str(HERE / 'Conviction Drawer.blend'), compress=True)
    if preview:
        preview.mkdir(parents=True, exist_ok=True)
        scene.render.filepath = str(preview / 'Conviction Drawer.png')
        bpy.ops.render.render(write_still=True)


if __name__ == '__main__':
    args = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    build(Path(args[0]).resolve() if args else None)
