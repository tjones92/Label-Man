"""Blender-only clay study. Render evaluated copies without modifying source meshes."""
from math import pi
import bpy
from mathutils import Matrix, Vector
import build_office as office


def colour(scene, path):
    """The finished room through the game camera, with the Blender preview lights."""
    scene.render.engine = 'CYCLES'
    scene.cycles.samples = 24
    scene.cycles.use_denoising = True
    scene.render.resolution_percentage = 100
    scene.render.resolution_x, scene.render.resolution_y = 1600, 918
    scene.render.filepath = str(path)
    bpy.ops.render.render(write_still=True)


def render(scene, turn, directory):
    directory.mkdir(parents=True, exist_ok=True)
    clay = office.material("Study clay", "bcbcbc", .66)
    scene.view_layers[0].material_override = clay
    scene.render.engine = 'CYCLES'
    scene.cycles.samples = 3
    scene.cycles.max_bounces = 3
    scene.cycles.use_denoising = True
    scene.render.resolution_percentage = 100
    for obj in scene.objects:
        if obj.type == 'LIGHT':
            obj.data.color = (1,1,1)
        if obj.type == 'MESH' and obj.active_material and obj.active_material.name == 'Plate glass':
            obj.hide_render = True
    scene.world.node_tree.nodes["Background"].inputs[0].default_value = (.4,.4,.4,1)
    scene.render.resolution_x, scene.render.resolution_y = 1200,688
    scene.render.filepath = str(directory/"layout.png")
    bpy.ops.render.render(write_still=True)

    # Column order is front, back, left, right, underside. Same scale across each row.
    rows = [
        ("Articulated desk lamp",),
        ("Portable tape recorder",),
        ("Office door leaf",),
        ("Window consignment 5",),
        ("Curbside parking meter",),
        ("Ivory two-door",),
        ("Honey Bakelite rotary telephone","OfficePhoneReceiver"),
        ("Olive fiberglass guest chair",),
    ]
    views = [Matrix.Rotation(a,4,"Z") for a in (0,pi,-pi/2,pi/2)] + [Matrix.Rotation(-pi/2,4,"X")]
    graph = bpy.context.evaluated_depsgraph_get()
    originals = list(scene.objects)
    office.group("Ortho studies")
    for row, names in enumerate(rows):
        parts = []
        for name in names:
            for obj in bpy.data.collections[name].objects:
                if obj.type not in {'MESH','FONT','CURVE'} or obj.hide_render:
                    continue
                data = bpy.data.meshes.new_from_object(obj.evaluated_get(graph), depsgraph=graph)
                data.transform((Matrix.Identity(4) if row==6 else turn.inverted()) @ obj.matrix_world)
                parts.append(data)
        points = [v.co for part in parts for v in part.vertices]
        lo,hi = [Vector(list(map(fn,zip(*points)))) for fn in (min,max)]
        print(names, "dimensions", hi-lo, flush=True)
        frame = Matrix.Scale(.87/max(hi-lo),4) @ Matrix.Translation(-(lo+hi)/2)
        for i, view in enumerate(views):
            for part in parts:
                copy = bpy.data.objects.new("Study",part)
                office.collection.objects.link(copy)
                copy.matrix_world = Matrix.Translation((i-2,0,(len(rows)-1)/2-row)) @ view @ frame
    for obj in originals:
        if obj != scene.camera:
            obj.hide_render=True
    scene.camera.location=(0,-12,0)
    scene.camera.rotation_euler=(pi/2,0,0)
    scene.camera.data.type='ORTHO'
    scene.camera.data.ortho_scale=len(rows)
    scene.camera.data.sensor_fit='AUTO'
    office.area("Softbox",(-4,-5,6),(0,0,0),970,(1,1,1),5)
    office.area("Edge",(4,2,4),(0,0,0),875,(1,1,1),4)
    scene.world.node_tree.nodes["Background"].inputs[0].default_value=(.14,.14,.14,1)
    scene.render.resolution_x,scene.render.resolution_y=1050,210*len(rows)
    scene.render.filepath=str(directory/"five-views.png")
    bpy.ops.render.render(write_still=True)
