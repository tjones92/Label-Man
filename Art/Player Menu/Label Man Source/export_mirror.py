"""Run with Blender in background via -P. Builds the skinned mirror asset in memory."""
import bpy as b
from pathlib import Path

root = Path(__file__).resolve().parent
b.ops.wm.open_mainfile(filepath=str(root / 'Label Man Mirror.blend'))
scene = b.context.scene
rig = next(obj for obj in scene.objects if obj.type == 'ARMATURE')
rig.data.pose_position = 'REST'
rig.name = 'Skeleton'
b.ops.object.select_all(action='DESELECT')
b.context.view_layer.update()

# Evaluate tailoring modifiers once, including the mask under the suit.
# Convert rigid bone attachments to skinning so everything shares one draw call.
meshes = [obj for obj in scene.objects if obj.type == 'MESH' and not obj.hide_render]
transforms = {obj: obj.matrix_world.copy() for obj in meshes}
for obj in meshes:
    obj.select_set(True)
    b.context.view_layer.objects.active = obj
    for mod in list(obj.modifiers):
        if mod.type == 'ARMATURE':
            obj.modifiers.remove(mod)
        else:
            b.ops.object.modifier_apply(modifier=mod.name)
    mask = obj.vertex_groups.get('Exposed skin')
    if mask:
        obj.vertex_groups.remove(mask)
    if not obj.vertex_groups:
        bone = obj.parent_bone if obj.parent_type == 'BONE' else 'Head'
        obj.vertex_groups.new(name=bone).add(list(range(len(obj.data.vertices))), 1, 'REPLACE')
    obj.parent = None
    obj.matrix_world = transforms[obj]
    count = len(obj.data.vertices)
    if count > 1000:
        ratio = .12 if 'locks' in obj.name else .32 if 'Head' in obj.name else .19
        mod = obj.modifiers.new('Mirror resolution', 'DECIMATE')
        mod.ratio = ratio
        b.ops.object.modifier_apply(modifier=mod.name)
    obj.select_set(False)

for obj in meshes:
    obj.select_set(True)
b.context.view_layer.objects.active = next(m for m in meshes if 'Body' in m.name)
b.ops.object.join()
model = b.context.object
model.name = 'LabelMan'
data = model.data
data.validate()
b.ops.object.vertex_group_limit_total(group_select_mode='ALL', limit=4)
b.ops.object.vertex_group_normalize_all(lock_active=False)
print('Joined', len(data.vertices), flush=True)

# Bake procedural fabrics and the projected face into portable vertex colors.
colors = data.color_attributes.new(name='Albedo', type='FLOAT_COLOR', domain='POINT')
data.color_attributes.active_color = colors
scene.render.engine = 'CYCLES'
scene.cycles.samples = 1
scene.render.bake.target = 'VERTEX_COLORS'
b.ops.object.bake(type='DIFFUSE', pass_filter={'COLOR'}, target='VERTEX_COLORS')
for attr in list(data.color_attributes):
    if attr.name != 'Albedo':
        data.color_attributes.remove(attr)
data.materials.clear()
ma = b.data.materials.new('Paint')
ma.use_nodes = True
tree = ma.node_tree
color = tree.nodes.new('ShaderNodeVertexColor')
color.layer_name = 'Albedo'
shader = tree.nodes.get('Principled BSDF')
tree.links.new(color.outputs[0], shader.inputs['Base Color'])
shader.inputs['Roughness'].default_value = .88
data.materials.append(ma)
mod = model.modifiers.new('Pose', 'ARMATURE')
mod.object = rig
model.parent = rig
rig.data.pose_position = 'POSE'
rig.select_set(True)
b.context.view_layer.update()
b.ops.export_scene.gltf(filepath=str(root.parents[2] / 'UI/PlayerMenu/label_man.glb'),
    use_selection=True, export_texcoords=False, export_animation_mode='ACTIVE_ACTIONS',
    export_nla_strips_merged_animation_name='Idle', export_frame_step=3, export_frame_range=True, export_vertex_color='ACTIVE',
    export_optimize_animation_size=True)

