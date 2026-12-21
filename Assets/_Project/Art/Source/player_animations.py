# player_animations.py - Blender 4.2+ / 5.x: Scripting tab -> Open -> Run Script.
# Builds Idle / Walk / Run actions on Player_Rig (24 fps, in place, seamless loop) and saves the .blend.
# Character faces -Y, up is +Z. Angles are degrees about armature axes: rx>0 = lean forward, leg forward = rx<0.
import bpy, math
from mathutils import Matrix, Vector

arm = bpy.data.objects['Player_Rig']

def local_quat(bone, rx, ry, rz):
    M = arm.data.bones[bone].matrix_local.to_3x3()
    R = (Matrix.Rotation(math.radians(rx), 3, 'X') @
         Matrix.Rotation(math.radians(ry), 3, 'Y') @
         Matrix.Rotation(math.radians(rz), 3, 'Z'))
    return (M.inverted() @ R @ M).to_quaternion()

def local_loc(bone, dx, dy, dz):
    M = arm.data.bones[bone].matrix_local.to_3x3()
    return M.inverted() @ Vector((dx, dy, dz))

# sole contact points (rest pose, armature space) used to snap the hips to the ground
CONTACT = {}
for _s in ('Left', 'Right'):
    _f = arm.data.bones[_s + 'Foot']; _t = arm.data.bones[_s + 'Toes']
    CONTACT[_s + 'Foot'] = [Vector((_f.head_local.x, _f.head_local.y + 0.055, 0.0)),
                            Vector((_f.tail_local.x, _f.tail_local.y, 0.0))]
    CONTACT[_s + 'Toes'] = [Vector((_t.tail_local.x, _t.tail_local.y - 0.01, 0.0))]

def lowest_z():
    bpy.context.view_layer.update()
    z = 1e9
    for bname, pts in CONTACT.items():
        b = arm.data.bones[bname]; pb = arm.pose.bones[bname]
        M = pb.matrix @ b.matrix_local.inverted()
        for p in pts:
            z = min(z, (M @ p).z)
    return z

def set_pose(pose, hips_loc=(0.0, 0.0, 0.0)):
    for pb in arm.pose.bones:
        rx, ry, rz = pose.get(pb.name, (0.0, 0.0, 0.0))
        pb.rotation_quaternion = local_quat(pb.name, rx, ry, rz)
        if pb.name == 'Hips':
            pb.location = local_loc('Hips', *hips_loc)

def clear_pose():
    for pb in arm.pose.bones:
        pb.rotation_mode = 'QUATERNION'
        pb.rotation_quaternion = (1.0, 0.0, 0.0, 0.0)
        pb.location = (0.0, 0.0, 0.0)
        pb.scale = (1.0, 1.0, 1.0)

def all_fcurves(act):
    fcs = []
    try:
        for layer in act.layers:
            for strip in layer.strips:
                for cb in strip.channelbags:
                    fcs.extend(cb.fcurves)
    except AttributeError:
        pass
    if not fcs:
        fcs = list(getattr(act, 'fcurves', []))
    return fcs

def build_action(name, keys):
    # keys: list of (frame, pose dict, hips xy, ground snap bool, extra lift)
    ad = arm.animation_data or arm.animation_data_create()
    ad.action = None
    clear_pose()
    zs = []
    for f, pose, xy, snap, lift in keys:
        if snap:
            set_pose(pose, (xy[0], xy[1], 0.0))
            zs.append(-lowest_z() + lift)
        else:
            zs.append(lift)
    if name in bpy.data.actions:
        bpy.data.actions.remove(bpy.data.actions[name])
    act = bpy.data.actions.new(name)
    act.use_fake_user = True
    ad.action = act
    for (f, pose, xy, snap, lift), z in zip(keys, zs):
        set_pose(pose, (xy[0], xy[1], z))
        for pb in arm.pose.bones:
            pb.keyframe_insert('rotation_quaternion', frame=f - 1, group=pb.name)
            if pb.name == 'Hips':
                pb.keyframe_insert('location', frame=f - 1, group=pb.name)
    fcs = all_fcurves(act)
    for fc in fcs:
        for kp in fc.keyframe_points:
            kp.interpolation = 'BEZIER'
            kp.handle_left_type = 'AUTO_CLAMPED'
            kp.handle_right_type = 'AUTO_CLAMPED'
        if not any(m.type == 'CYCLES' for m in fc.modifiers):
            fc.modifiers.new('CYCLES')
        fc.update()
    print('action', name, 'frames', keys[0][0], '-', keys[-1][0], 'fcurves', len(fcs))

def shift(vals, k, n):
    # cyclic shift of an n-key cycle, repeated endpoint appended
    return [vals[(i + k) % n] for i in range(n)] + [vals[k % n]]

def make_idle():
    keys = []
    n = 8                                  # 8 x 12 frames = 96 frames = 4 s loop
    for i in range(n + 1):
        t = (i % n) / n                    # frame 97 == frame 1
        p = 2 * math.pi * t
        b = 4 * math.pi * t                # two breaths per loop
        sway = math.sin(p); br = math.sin(b)
        dx = 0.008 * sway
        leg_ry = math.degrees(math.asin(dx / 0.86))   # keep feet under the body
        pose = {
            'Hips': (0.0, 0.0, 1.0 * sway),
            'Spine': (-1.2 - 1.0 * br, -0.6 * sway, -0.6 * sway),
            'Chest': (-0.8 - 1.4 * br, -0.6 * sway, -0.8 * sway),
            'Neck': (3.0 + 0.6 * br, 0.0, 3.0 * sway),
            'Head': (2.0 + 0.8 * br, 2.0 * math.sin(p + 0.8), 5.5 * sway),
            'RightShoulder': (0.0, 0.8 + 0.5 * br, 0.0),
            'LeftShoulder': (0.0, -0.8 - 0.5 * br, 0.0),
            'RightUpperArm': (1.0 * sway, 1.2 + 0.6 * br, 0.0),
            'LeftUpperArm': (-1.0 * sway, -1.2 - 0.6 * br, 0.0),
            'RightLowerArm': (-5.0 - 1.5 * br, 0.0, 0.0),
            'LeftLowerArm': (-5.0 - 1.5 * br, 0.0, 0.0),
            'RightHand': (-2.0, 0.0, 0.0),
            'LeftHand': (-2.0, 0.0, 0.0),
            'RightUpperLeg': (0.0, leg_ry, 0.0),
            'LeftUpperLeg': (0.0, leg_ry, 0.0),
            'RightLowerLeg': (1.0, 0.0, 0.0),
            'LeftLowerLeg': (1.0, 0.0, 0.0),
            'RightFoot': (-1.0, 0.0, 0.0),
            'LeftFoot': (-1.0, 0.0, 0.0),
        }
        keys.append((1 + 12 * i, pose, (dx, 0.0), False, 0.0))
    return keys

def make_walk():
    F = [1, 5, 9, 13, 17, 21, 25, 29, 33]      # 32-frame loop (1.33 s)
    r_hip  = [-24, -14, 0, 12, 20, 12, -6, -20]; r_hip  += [r_hip[0]]
    r_knee = [5, 16, 10, 5, 14, 62, 52, 40];    r_knee += [r_knee[0]]
    r_foot = [-8, 2, 0, 8, 22, 12, -4, -10];    r_foot += [r_foot[0]]
    r_toes = [0, 0, 0, 0, -28, -6, 0, 0];       r_toes += [r_toes[0]]
    l_hip = shift(r_hip[:8], 4, 8); l_knee = shift(r_knee[:8], 4, 8)
    l_foot = shift(r_foot[:8], 4, 8); l_toes = shift(r_toes[:8], 4, 8)
    hx = [0, -0.010, -0.016, -0.010, 0, 0.010, 0.016, 0.010, 0]
    h_rx = [2.0] * 9
    h_ry = [0, 2, 3, 2, 0, -2, -3, -2, 0]
    h_rz = [6, 4, 0, -4, -6, -4, 0, 4, 6]
    s_ry = [0, -1, -1.5, -1, 0, 1, 1.5, 1, 0]
    s_rz = [-3, -2, 0, 2, 3, 2, 0, -2, -3]
    c_rz = [-4, -3, 0, 3, 4, 3, 0, -3, -4]
    n_ry = [0, 0.5, 0.8, 0.5, 0, -0.5, -0.8, -0.5, 0]
    n_rz = [2, 1.5, 0, -1.5, -2, -1.5, 0, 1.5, 2]
    hd_rx = [-2.5, -1.5, -2.5, -1.5, -2.5, -1.5, -2.5, -1.5, -2.5]
    hd_rz = [3, 2, 0, -2, -3, -2, 0, 2, 3]
    ra = [22, 14, 0, -14, -24, -16, -2, 12]; ra_rx = ra + [ra[0]]; la_rx = shift(ra, 4, 8)
    rl = [-10, -8, -10, -18, -26, -20, -14, -10]; rl_rx = rl + [rl[0]]; ll_rx = shift(rl, 4, 8)
    rh_rx = [-3, -3, -3, -4, -5, -4, -3, -3, -3]
    lh_rx = [-5, -4, -3, -3, -3, -3, -3, -4, -5]
    rs_rz = [-2, -1, 0, 1, 2, 1, 0, -1, -2]; ls_rz = [2, 1, 0, -1, -2, -1, 0, 1, 2]
    keys = []
    for i in range(9):
        pose = {
            'Hips': (h_rx[i], h_ry[i], h_rz[i]),
            'Spine': (3.0, s_ry[i], s_rz[i]),
            'Chest': (2.0, s_ry[i], c_rz[i]),
            'Neck': (-2.0, n_ry[i], n_rz[i]),
            'Head': (hd_rx[i], n_ry[i], hd_rz[i]),
            'RightShoulder': (0.0, 0.0, rs_rz[i]),
            'LeftShoulder': (0.0, 0.0, ls_rz[i]),
            'RightUpperArm': (ra_rx[i], 3.0, 0.0),
            'LeftUpperArm': (la_rx[i], -3.0, 0.0),
            'RightLowerArm': (rl_rx[i], 0.0, 0.0),
            'LeftLowerArm': (ll_rx[i], 0.0, 0.0),
            'RightHand': (rh_rx[i], 0.0, 0.0),
            'LeftHand': (lh_rx[i], 0.0, 0.0),
            'RightUpperLeg': (r_hip[i], 0.0, 0.0),
            'RightLowerLeg': (r_knee[i], 0.0, 0.0),
            'RightFoot': (r_foot[i], 0.0, 0.0),
            'RightToes': (r_toes[i], 0.0, 0.0),
            'LeftUpperLeg': (l_hip[i], 0.0, 0.0),
            'LeftLowerLeg': (l_knee[i], 0.0, 0.0),
            'LeftFoot': (l_foot[i], 0.0, 0.0),
            'LeftToes': (l_toes[i], 0.0, 0.0),
        }
        keys.append((F[i], pose, (hx[i], 0.0), True, 0.0))
    return keys

def make_run():
    F = [1 + 2 * i for i in range(11)]        # 20-frame loop (0.83 s)
    # right leg, 10 keys (f1..f19). Values come from world-space angles: thigh -26..+34, shin -8..+117, foot -12..+38
    r_hip  = [-38, -22, -7, 13, 26, 18, 0, -23, -35, -42]; r_hip  += [r_hip[0]]
    r_knee = [18, 28, 22, 6, 2, 70, 105, 95, 60, 28];      r_knee += [r_knee[0]]
    r_foot = [0, -22, -24, 10, 2, -70, -107, -97, -46, -4]; r_foot += [r_foot[0]]
    r_toes = [0, 0, 0, -32, -32, -10, 0, 0, 0, 0];         r_toes += [r_toes[0]]
    l_hip = shift(r_hip[:10], 5, 10); l_knee = shift(r_knee[:10], 5, 10)
    l_foot = shift(r_foot[:10], 5, 10); l_toes = shift(r_toes[:10], 5, 10)
    hx = [0, -0.008, -0.010, -0.005, 0, 0, 0.008, 0.010, 0.005, 0, 0]
    h_rx = [12, 12, 11, 9, 8, 12, 12, 11, 9, 8, 12]
    h_ry = [0, 4, 5, 3, 0, 0, -4, -5, -3, 0, 0]
    h_rz = [8, 7, 3, -3, -7, -8, -7, -3, 3, 7, 8]
    s_rx = [7, 7, 6, 5, 5, 7, 7, 6, 5, 5, 7]
    s_ry = [0, -2, -2.5, -1.5, 0, 0, 2, 2.5, 1.5, 0, 0]
    s_rz = [-5, -4, -2, 2, 4, 5, 4, 2, -2, -4, -5]
    c_rx = [6, 6, 5, 4, 4, 6, 6, 5, 4, 4, 6]
    c_rz = [-6.5, -5.5, -2.5, 2.5, 5.5, 6.5, 5.5, 2.5, -2.5, -5.5, -6.5]
    n_rx = [-7, -8, -8, -7, -7, -7, -8, -8, -7, -7, -7]
    n_ry = [0, 1, 1.5, 1, 0, 0, -1, -1.5, -1, 0, 0]
    n_rz = [3, 2.5, 1, -1, -2.5, -3, -2.5, -1, 1, 2.5, 3]
    hd_rx = [-9, -10, -11, -10, -9, -9, -10, -11, -10, -9, -9]
    hd_rz = [4, 3, 1, -1, -3, -4, -3, -1, 1, 3, 4]
    ra = [44, 34, 10, -18, -40, -44, -34, -10, 18, 40]; ra_rx = ra + [ra[0]]; la_rx = shift(ra, 5, 10)
    rl = [-70, -75, -80, -88, -95, -92, -85, -78, -72, -68]; rl_rx = rl + [rl[0]]; ll_rx = shift(rl, 5, 10)
    rs_rz = [-3, -2, 0, 2, 3, 3, 2, 0, -2, -3, -3]; ls_rz = [3, 2, 0, -2, -3, -3, -2, 0, 2, 3, 3]
    lift = {4: 0.045, 9: 0.045}                # flight frames (toe-off -> next strike)
    keys = []
    for i in range(11):
        pose = {
            'Hips': (h_rx[i], h_ry[i], h_rz[i]),
            'Spine': (s_rx[i], s_ry[i], s_rz[i]),
            'Chest': (c_rx[i], s_ry[i], c_rz[i]),
            'Neck': (n_rx[i], n_ry[i], n_rz[i]),
            'Head': (hd_rx[i], n_ry[i], hd_rz[i]),
            'RightShoulder': (0.0, 0.0, rs_rz[i]),
            'LeftShoulder': (0.0, 0.0, ls_rz[i]),
            'RightUpperArm': (ra_rx[i], 6.0, 0.0),
            'LeftUpperArm': (la_rx[i], -6.0, 0.0),
            'RightLowerArm': (rl_rx[i], 0.0, 0.0),
            'LeftLowerArm': (ll_rx[i], 0.0, 0.0),
            'RightHand': (-6.0, 0.0, 0.0),
            'LeftHand': (-6.0, 0.0, 0.0),
            'RightUpperLeg': (r_hip[i], 0.0, 0.0),
            'RightLowerLeg': (r_knee[i], 0.0, 0.0),
            'RightFoot': (r_foot[i], 0.0, 0.0),
            'RightToes': (r_toes[i], 0.0, 0.0),
            'LeftUpperLeg': (l_hip[i], 0.0, 0.0),
            'LeftLowerLeg': (l_knee[i], 0.0, 0.0),
            'LeftFoot': (l_foot[i], 0.0, 0.0),
            'LeftToes': (l_toes[i], 0.0, 0.0),
        }
        keys.append((F[i], pose, (hx[i], 0.0), True, lift.get(i, 0.0)))
    return keys

# ---------------- build + save ----------------
scene = bpy.context.scene
scene.render.fps = 24
for nm, fn in (('Idle', make_idle), ('Walk', make_walk), ('Run', make_run)):
    build_action(nm, fn())

# stash every action in a muted NLA track and leave Idle active
ad = arm.animation_data
for tr in list(ad.nla_tracks):
    ad.nla_tracks.remove(tr)
for nm in ('Idle', 'Walk', 'Run'):
    act = bpy.data.actions[nm]
    tr = ad.nla_tracks.new(); tr.name = nm
    st = tr.strips.new(nm, int(act.frame_range[0]), act)
    if hasattr(st, 'action_slot') and len(act.slots):
        st.action_slot = act.slots[0]
    tr.mute = True
ad.action = bpy.data.actions['Idle']
if hasattr(ad, 'action_slot') and len(ad.action.slots):
    ad.action_slot = ad.action.slots[0]
scene.frame_start = 0; scene.frame_end = 96; scene.frame_set(0)
clear_pose()
scene.frame_set(0)
bpy.ops.wm.save_mainfile()
print('saved actions:', [(a.name, tuple(a.frame_range)) for a in bpy.data.actions])


