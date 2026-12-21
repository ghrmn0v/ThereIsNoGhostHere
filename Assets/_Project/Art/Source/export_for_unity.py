# Blender 4.2+ / 5.x: Scripting tab -> Open -> Run Script.
# Writes one .glb per group into  <blend folder>/UnityExport/  (import with glTFast in Unity).
# Player also goes out as Player.fbx (Humanoid, Idle / Walk / Run takes, embedded textures).
# Objects are moved to the origin for export and put back afterwards.
import bpy, os

out = os.path.join(os.path.dirname(bpy.data.filepath), 'UnityExport'); os.makedirs(out, exist_ok=True)

def objs_of(cn):
    c = bpy.data.collections[cn]; return [o for o in c.all_objects if o.type in ('MESH','ARMATURE','EMPTY')]

def prep(objs, recenter):
    for o in bpy.context.view_layer.objects: o.select_set(False)
    objs = [o for o in objs if o.name in bpy.context.view_layer.objects]
    tops = [o for o in objs if o.parent is None or o.parent not in objs]; saved = [(o, o.location.copy()) for o in tops]
    if recenter and tops:
        pts = [o.matrix_world.translation for o in tops]; cx = sum(p.x for p in pts)/len(pts); cy = sum(p.y for p in pts)/len(pts)
        for o in tops: o.location.x -= cx; o.location.y -= cy
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    return objs, saved

def restore(saved):
    for o, l in saved: o.location = l
    for o in bpy.context.view_layer.objects: o.select_set(False)

def export(name, objs, vcol='MATERIAL', recenter=True):
    objs, saved = prep(objs, recenter)
    kw = dict(filepath=os.path.join(out, name+'.glb'), export_format='GLB', use_selection=True, export_apply=False, export_cameras=False, export_lights=False, export_animations=False, export_skins=True, export_yup=True)
    try: bpy.ops.export_scene.gltf(export_vertex_color=vcol, **kw)
    except TypeError: bpy.ops.export_scene.gltf(**kw)
    restore(saved)
    print('exported', name, len(objs), 'objects')

def export_player():
    # Vertex colors OFF: they would tint the model. Cloth mask is in UV2 (ClothMax).
    # Cloth modifier is muted during export: Unity uses its own Cloth component (see README.md).
    objs = [o for o in bpy.data.objects if o.name.startswith(('Player_','Wrap_','Shoe_','Fingers_'))]
    muted = []
    for o in objs:
        for m in o.modifiers:
            if m.type == 'CLOTH' and m.show_viewport:
                m.show_viewport = False; muted.append(m)
    objs, saved = prep(objs, True)
    try:
        kw = dict(filepath=os.path.join(out, 'Player.glb'), export_format='GLB', use_selection=True, export_apply=False, export_cameras=False, export_lights=False, export_animations=True, export_animation_mode='ACTIONS', export_skins=True, export_yup=True)
        try: bpy.ops.export_scene.gltf(export_vertex_color='NONE', **kw)
        except TypeError: bpy.ops.export_scene.gltf(**kw)
        bpy.ops.export_scene.fbx(filepath=os.path.join(out, 'Player.fbx'), use_selection=True, object_types={'ARMATURE','MESH'}, add_leaf_bones=False,
            bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False, bake_anim_use_all_bones=True, bake_anim_force_startend_keying=True, bake_anim_step=1.0, bake_anim_simplify_factor=0.0,
            path_mode='COPY', embed_textures=True, axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_ALL', colors_type='NONE', mesh_smooth_type='FACE', use_mesh_modifiers=False)
    finally:
        for m in muted: m.show_viewport = True
        restore(saved)
    print('exported Player (glb + fbx)', len(objs), 'objects; actions:', [a.name for a in bpy.data.actions])

only = os.environ.get('ONLY')
jobs = {
 'Map_House': lambda: export('Map_House', objs_of('01_Map_House')+objs_of('02_Entrance_Decor_Dead_Plants'), recenter=False),
 'Van_Exterior': lambda: export('Van_Exterior', objs_of('10_Van_Exterior')),
 'Van_Interior': lambda: export('Van_Interior', objs_of('11_Van_Interior_Assembled')),
 'Player': export_player,
 'Ritual_Circle': lambda: export('Ritual_Circle', [o for o in objs_of('08_Ritual_Circle') if o.type == 'MESH']),
}
for cn in ('04_Ritual_Items_WhiteOutline', '05_Pocket_Items_YellowOutline', '06_Movable_Props_WhiteOutline', '07_Interactables', '09_Book_And_Stand', '12_Van_Interior_Props_Loose'):
    for o in objs_of(cn):
        if o.type == 'MESH' and o.parent is None:
            jobs['Prop_'+o.name] = (lambda o=o: export(o.name, [o]))
for k, f in jobs.items():
    if only and only not in k: continue
    f()
