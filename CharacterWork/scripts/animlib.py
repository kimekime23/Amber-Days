"""Clip authoring + baking.

A clip is a list of key poses (frame, spec) interpolated with Catmull-Rom splines per channel
(cyclic for loops) plus an optional procedural overlay(frame) that returns an additive spec.
Spec keys:
  "Spine": {"fwd": 5}            semantic rotation params (see poselib.body_euler)
  "*:UpperArm" / "L:..." / "R:..."  side expansion
  "Hips@loc": (x, y, z)          hips offset in body space (m)
  "CTRL_Foot_IK_L@pos": (x,y,z)  absolute armature-space control position
  "CTRL_Foot_IK_L@rot": (x,y,z)  body-space euler (deg) for the control
  "IK:ik_leg_L": 1.0             IK/FK switch (0 FK .. 1 IK)
  "SK:Blink": 1.0                shape key weight
Baked result: one Action per clip (rig) + one Action per clip (shape keys), every frame keyed.
"""
import bpy, math, json
from mathutils import Vector, Quaternion, Matrix
import poselib as PL

FPS = 30
SEC_LEVEL1 = ["Hair_Front", "Hair_Back_01", "Hair_Side_01_L", "Hair_Side_01_R", "Twintail_01_L", "Twintail_01_R",
              "HeadBow", "Skirt_Front", "Skirt_FrontSide_L", "Skirt_FrontSide_R", "Skirt_Side_L", "Skirt_Side_R",
              "Skirt_BackSide_L", "Skirt_BackSide_R", "Cape_01"]
SEC_LEVEL2 = ["Hair_Back_02", "Hair_Side_02_L", "Hair_Side_02_R", "Twintail_02_L", "Twintail_02_R",
              "TailRibbon_L", "TailRibbon_R", "Cape_02"]
# (stiffness, damping ratio, gravity, max angle deg)
SPRING = {
    "Hair_Front": (260, 0.55, 0.15, 18), "Hair_Back": (150, 0.45, 0.35, 35), "Hair_Side": (140, 0.45, 0.35, 35),
    "Twintail": (95, 0.38, 0.45, 50), "TailRibbon": (70, 0.32, 0.4, 55), "HeadBow": (300, 0.45, 0.1, 15),
    "Skirt": (230, 0.5, 0.15, 35), "Cape": (170, 0.5, 0.3, 30),
}


def spring_params(name):
    for k, v in SPRING.items():
        if name.startswith(k):
            return v
    return (150, 0.5, 0.2, 30)


class Clip:
    def __init__(self, name, frames, loop=False, keys=None, overlay=None, defaults=None,
                 props=None, events=None, curves=None, root_motion_rotation=False, notes="", secondary=True,
                 world=None, root_frame="floor"):
        self.name, self.frames, self.loop = name, frames, loop
        self.world = world or []          # review set pieces (proxies.WORLD)
        self.root_frame = root_frame      # floor | seat | bed  (what the root stands on)
        self.keys = keys or []
        self.overlay = overlay
        self.defaults = defaults or {}
        self.props = props or []          # [(prop_name, socket_bone, start_frame, end_frame)]
        self.events = events or []        # [(frame, "FunctionName", "stringParam")]
        self.curves = curves or {}        # {"RootBlend": [(frame, value), ...]}
        self.root_motion_rotation = root_motion_rotation
        self.notes = notes
        self.secondary = secondary


# ---------------------------------------------------------------- flattening
def flatten(spec, rig):
    out = {}
    for k, v in spec.items():
        if v is None:
            continue
        if k.startswith("SK:") or k.startswith("IK:"):
            out[(k, 0)] = float(v)
        elif "@" in k:
            for i, x in enumerate(v):
                out[(k, i)] = float(x)
        else:
            for bone, kw in PL.expand({k: v}).items():
                for p, x in kw.items():
                    out[((bone, p), 0)] = out.get(((bone, p), 0), 0.0) + float(x)
    return out


def default_value(ch, rig, clip_defaults):
    key, i = ch
    if isinstance(key, str):
        if key in clip_defaults:
            return float(clip_defaults[key][i]) if isinstance(clip_defaults[key], (tuple, list)) else float(clip_defaults[key])
        if key.startswith("IK:ik_leg"):
            return 1.0
        if key.startswith("IK:"):
            return 0.0
        if key.startswith("SK:"):
            return 0.0
        if key.endswith("@pos"):
            b = rig.data.bones[key[:-4]]
            return b.head_local[i]
        return 0.0
    return 0.0


def catmull(p0, p1, p2, p3, t):
    t2, t3 = t * t, t * t * t
    return 0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (-p0 + 3 * p1 - 3 * p2 + p3) * t3)


def sample_keys(clip, rig):
    """Return list(frame) of flattened channel dicts."""
    keys = sorted(clip.keys, key=lambda k: k[0])
    if clip.loop:
        keys = [k for k in keys if k[0] < clip.frames]   # key at T duplicates key at 0
    flat = [(f, flatten(s, rig)) for f, s in keys]
    chans = set()
    for _, d in flat:
        chans |= set(d)
    n = len(flat)
    res = []
    for fr in range(clip.frames + 1):
        d = {}
        for ch in chans:
            vals = [fl.get(ch, default_value(ch, rig, clip.defaults)) for _, fl in flat]
            times = [f for f, _ in flat]
            if n == 1:
                d[ch] = vals[0]; continue
            # find segment
            if clip.loop:
                T = clip.frames
                ft = fr % T
                if ft < times[0]:
                    ft += T
                j = max(i for i in range(n) if times[i] <= ft)
                t0 = times[j]
                t1 = times[j + 1] if j + 1 < n else times[0] + T
                u = (ft - t0) / max(1e-6, (t1 - t0))
                v = catmull(vals[(j - 1) % n], vals[j], vals[(j + 1) % n], vals[(j + 2) % n], u)
            else:
                if fr <= times[0]:
                    d[ch] = vals[0]; continue
                if fr >= times[-1]:
                    d[ch] = vals[-1]; continue
                j = max(i for i in range(n) if times[i] <= fr)
                u = (fr - times[j]) / (times[j + 1] - times[j])
                p0 = vals[j - 1] if j > 0 else vals[j]
                p3 = vals[j + 2] if j + 2 < n else vals[j + 1]
                v = catmull(p0, vals[j], vals[j + 1], p3, u)
            d[ch] = v
        if clip.overlay:
            for ch, v in flatten(clip.overlay(fr), rig).items():
                base = d.get(ch, default_value(ch, rig, clip.defaults))
                if isinstance(ch[0], str) and (ch[0].endswith("@pos") or ch[0].startswith("IK:")):
                    # absolute override for controls / switches given by overlay
                    if ch[0].startswith("IK:") or ch[0].endswith("@pos"):
                        d[ch] = v
                        continue
                d[ch] = base + v
        res.append(d)
    return res


# ---------------------------------------------------------------- applying a flattened pose
def apply_flat(rig, mesh, d):
    for pb in rig.pose.bones:
        pb.rotation_mode = 'QUATERNION'
        pb.rotation_quaternion = Quaternion()
        pb.location = Vector()
    rotkw = {}
    vecs = {}
    for (key, i), v in d.items():
        if isinstance(key, tuple):
            rotkw.setdefault(key[0], {})[key[1]] = v
        elif key.startswith("SK:"):
            kb = mesh.data.shape_keys.key_blocks.get(key[3:])
            if kb:
                kb.value = max(0.0, min(1.0, v))
        elif key.startswith("IK:"):
            rig.pose.bones["Root"][key[3:]] = max(0.0, min(1.0, v))
        else:
            vecs.setdefault(key, [0.0, 0.0, 0.0])[i] = v
    for bone, kw in rotkw.items():
        if bone in rig.pose.bones:
            PL.rot(rig, bone, **kw)
    for key, v in vecs.items():
        name, kind = key.split("@")
        if name == "Hips" and kind == "loc":
            PL.set_loc(rig, "Hips", Vector(v), relative=True)
        elif kind == "pos":
            PL.set_loc(rig, name, Vector(v))
        elif kind == "rot":
            pb = rig.pose.bones[name]
            pb.rotation_quaternion = PL.local_quat(pb, *v)


# ---------------------------------------------------------------- action helpers (Blender 5 slotted actions)
def new_action(name, idtype, idname):
    act = bpy.data.actions.get(name)
    if act:
        bpy.data.actions.remove(act)
    act = bpy.data.actions.new(name)
    act.use_fake_user = True
    slot = act.slots.new(id_type=idtype, name=idname)
    layer = act.layers.new("Base")
    strip = layer.strips.new(type='KEYFRAME')
    cb = strip.channelbag(slot, ensure=True)
    return act, slot, cb


def write_curve(cb, path, index, values, group):
    fc = cb.fcurves.find(path, index=index) if hasattr(cb.fcurves, "find") else None
    if fc is None:
        fc = cb.fcurves.new(path, index=index, group_name=group)
    n = len(values)
    fc.keyframe_points.clear()
    fc.keyframe_points.add(n)
    co = []
    for f, v in enumerate(values):
        co += [float(f), float(v)]
    fc.keyframe_points.foreach_set("co", co)
    for kp in fc.keyframe_points:
        kp.interpolation = 'LINEAR'
    fc.update()
    return fc


KEY_BONES_SKIP = set(SEC_LEVEL1 + SEC_LEVEL2)


def bake(clip, rig, mesh):
    frames = sample_keys(clip, rig)
    bones = [pb for pb in rig.pose.bones if pb.name not in KEY_BONES_SKIP and not pb.name.endswith("Socket")]
    rot = {pb.name: [[], [], [], []] for pb in bones}
    loc = {pb.name: [[], [], []] for pb in bones}
    props = {p: [] for p in ("ik_leg_L", "ik_leg_R", "ik_arm_L", "ik_arm_R")}
    sks = {kb.name: [] for kb in mesh.data.shape_keys.key_blocks if kb.name != "Basis"}
    for d in frames:
        for kb in mesh.data.shape_keys.key_blocks:
            kb.value = 0.0
        rig.pose.bones["Root"]["ik_leg_L"] = rig.pose.bones["Root"]["ik_leg_R"] = 1.0
        rig.pose.bones["Root"]["ik_arm_L"] = rig.pose.bones["Root"]["ik_arm_R"] = 0.0
        for k in clip.defaults:
            if k.startswith("IK:"):
                rig.pose.bones["Root"][k[3:]] = clip.defaults[k]
        apply_flat(rig, mesh, d)
        for pb in bones:
            q = pb.rotation_quaternion
            for i in range(4):
                rot[pb.name][i].append(q[i])
            for i in range(3):
                loc[pb.name][i].append(pb.location[i])
        for p in props:
            props[p].append(rig.pose.bones["Root"][p])
        for k in sks:
            sks[k].append(mesh.data.shape_keys.key_blocks[k].value)
    # make loops exactly seamless
    if clip.loop:
        for dct in (rot, loc):
            for b in dct:
                for ch in dct[b]:
                    ch[-1] = ch[0]
        # quaternion sign continuity
    for b in rot:
        qs = [Quaternion([rot[b][i][f] for i in range(4)]) for f in range(len(rot[b][0]))]
        for f in range(1, len(qs)):
            if qs[f].dot(qs[f - 1]) < 0:
                qs[f].negate()
        for i in range(4):
            rot[b][i] = [q[i] for q in qs]
    act, slot, cb = new_action(clip.name, 'OBJECT', rig.name)
    for b in rot:
        for i in range(4):
            write_curve(cb, f'pose.bones["{b}"].rotation_quaternion', i, rot[b][i], b)
        # always key location too: un-keyed channels would inherit the previous action's pose
        if True:
            for i in range(3):
                write_curve(cb, f'pose.bones["{b}"].location', i, loc[b][i], b)
    for p, vals in props.items():
        write_curve(cb, f'pose.bones["Root"]["{p}"]', 0, vals, "Root")
    act.frame_range = (0, clip.frames)
    act.use_frame_range = True
    act["loop"] = clip.loop
    act["props"] = json.dumps(clip.props)
    act["events"] = json.dumps(clip.events)
    act["curves"] = json.dumps(clip.curves)
    act["root_motion_rotation"] = clip.root_motion_rotation
    act["notes"] = clip.notes
    act["world"] = json.dumps(clip.world)
    act["root_frame"] = clip.root_frame
    act["fps"] = FPS
    # shape key action
    key = mesh.data.shape_keys
    sact, sslot, scb = new_action("Face_" + clip.name, 'KEY', key.name)
    for k, vals in sks.items():
        write_curve(scb, f'key_blocks["{k}"].value', 0, vals, "Face")
    act["face_action"] = sact.name
    assign(rig, mesh, act)
    clamp_reach(clip, rig, cb)
    if clip.secondary:
        simulate_secondary(clip, rig, cb)
    return act


def assign(rig, mesh, act):
    for pb in rig.pose.bones:          # clear any pose left over from the previous action
        pb.rotation_quaternion = Quaternion()
        pb.location = Vector()
    rig.animation_data_create()
    rig.animation_data.action = act
    rig.animation_data.action_slot = act.slots[0]
    key = mesh.data.shape_keys
    key.animation_data_create()
    sact = bpy.data.actions.get(act.get("face_action", ""))
    if sact:
        key.animation_data.action = sact
        key.animation_data.action_slot = sact.slots[0]
    sc = bpy.context.scene
    sc.frame_start, sc.frame_end = 0, int(act.frame_range[1])
    # force a real re-evaluation of frame 0 with the new action (same-frame frame_set is a no-op)
    sc.frame_set(1)
    sc.frame_set(0)


REACH = 0.143   # shoulder->wrist distance kept below full extension (0.148) so the elbow never snaps


def clamp_reach(clip, rig, cb):
    """Pull IK hand targets that lie beyond the arm's reach back toward the shoulder (per frame).
    The shoulder does not depend on the hand target, so a single evaluation pass is exact."""
    sc = bpy.context.scene
    T = clip.frames
    P = rig.pose.bones
    fixes = {}
    for s, S in (("L", "Left"), ("R", "Right")):
        path = f'pose.bones["CTRL_Hand_IK_{s}"].location'
        fcs = [cb.fcurves.find(path, index=i) for i in range(3)]
        if any(fc is None for fc in fcs):
            continue
        new = [[kp.co[1] for kp in fc.keyframe_points] for fc in fcs]
        changed = 0
        for f in range(T + 1):
            sc.frame_set(f)
            if P["Root"]["ik_arm_" + s] < 0.01:
                continue
            sh = P[S + "UpperArm"].head.copy()
            tgt = P["CTRL_Hand_IK_" + s].head.copy()
            d = tgt - sh
            if d.length > REACH:
                fixes.setdefault("pos_" + s, tuple(round(x, 3) for x in (sh + d.normalized() * REACH)))
                fixes.setdefault("shoulder_" + s, tuple(round(x, 3) for x in sh))
                fixes["max_mm_" + s] = max(fixes.get("max_mm_" + s, 0), round((d.length - REACH) * 1000, 1))
                want = sh + d.normalized() * REACH
                pb = P["CTRL_Hand_IK_" + s]
                M3 = pb.bone.matrix_local.to_3x3()
                loc = M3.inverted() @ (want - pb.bone.head_local)
                for i in range(3):
                    new[i][f] = loc[i]
                changed += 1
        if changed:
            for i in range(3):
                write_curve(cb, path, i, new[i], "CTRL_Hand_IK_" + s)
            fixes[s] = changed
        elif "max_mm_" + s in fixes:
            del fixes["max_mm_" + s]
    if fixes:
        print("REACH-CLAMP", clip.name, fixes)
    sc.frame_set(0)


# ---------------------------------------------------------------- secondary dynamics
def _skirt_lift(rig, name):
    """Extra rotation (deg about the bone's outward-swing axis) to keep the skirt off the thighs."""
    def thigh_fwd(side):
        pb = rig.pose.bones[side + "UpperLeg"]
        hips = rig.pose.bones["Hips"].matrix.to_3x3()
        d = hips.inverted() @ (pb.tail - pb.head).normalized()
        # angle of thigh from straight-down toward forward (-Y) in hips space
        return math.degrees(math.atan2(-d.y, -d.z))
    l, r = thigh_fwd("Left"), thigh_fwd("Right")
    if name == "Skirt_Front":
        a = max(l, r)
    elif name.startswith("Skirt_FrontSide"):
        a = l if name.endswith("_L") else r
    elif name.startswith("Skirt_Side"):
        a = (l if name.endswith("_L") else r) * 0.4
    elif name.startswith("Skirt_BackSide"):
        a = -(l if name.endswith("_L") else r)          # leg swinging back pushes the back skirt
    elif name == "Cape_02":
        a = -min(l, r) * 0.6
    else:
        return 0.0
    return max(0.0, a - 18.0) * 0.75


def simulate_secondary(clip, rig, cb):
    sc = bpy.context.scene
    arm = rig.data
    T = clip.frames
    cycles = 3 if clip.loop else 1
    sub = 4
    dt = 1.0 / FPS / sub
    for level in (SEC_LEVEL1, SEC_LEVEL2):
        names = [n for n in level if n in rig.pose.bones]
        state = {}
        out = {n: [] for n in names}
        total = T * cycles + 1 if clip.loop else T + 1
        for step in range(total):
            fr = (step % T) if clip.loop else step
            if clip.loop and step == total - 1:
                fr = T
            sc.frame_set(fr)
            for n in names:
                pb = rig.pose.bones[n]
                par = pb.parent
                Prest = par.bone.matrix_local
                Rrest = Prest.inverted() @ pb.bone.matrix_local
                Mrest_world = par.matrix @ Rrest            # bone frame if its own rotation were identity
                L = pb.bone.length
                h = Mrest_world.translation.copy()
                rest_dir = (Mrest_world.to_3x3() @ Vector((0, 1, 0))).normalized()
                k, zeta, grav, maxang = spring_params(n)
                # gravity relative to rest (so the rest pose stays the rest pose)
                parent_rot = par.matrix.to_3x3() @ Prest.to_3x3().inverted()
                down = Vector((0, 0, -1))
                g = (down - parent_rot @ down) * grav
                target_dir = (rest_dir + g).normalized()
                lift = _skirt_lift(rig, n)
                if lift > 0:
                    # swing outward: rotate toward the bone's horizontal outward direction
                    outward = Vector((rest_dir.x, rest_dir.y, 0))
                    if outward.length > 1e-4:
                        axis = rest_dir.cross(Vector((0, 0, 1))).normalized()
                        target_dir = (Matrix.Rotation(math.radians(-lift), 3, axis) @ target_dir).normalized()
                tgt = h + target_dir * L
                if n not in state:
                    state[n] = [tgt.copy(), Vector()]
                p, v = state[n]
                c = 2 * zeta * math.sqrt(k)
                for _ in range(sub):
                    a = (tgt - p) * k - v * c
                    v = v + a * dt
                    p = p + v * dt
                    dd = p - h
                    if dd.length > 1e-6:
                        p = h + dd.normalized() * L
                state[n] = [p, v]
                d = (p - h).normalized()
                ang = rest_dir.angle(d, 0.0)
                if math.degrees(ang) > maxang:
                    axis = rest_dir.cross(d).normalized()
                    d = (Matrix.Rotation(math.radians(maxang), 3, axis) @ rest_dir).normalized()
                qw = rest_dir.rotation_difference(d)
                R = Mrest_world.to_quaternion()
                qloc = R.inverted() @ qw @ R
                pb.rotation_quaternion = qloc     # so children (level 2) see it during this pass
                if (not clip.loop) or step >= T * (cycles - 1):
                    out[n].append(qloc.copy())
        for n in names:
            qs = out[n]
            if clip.loop:
                qs = qs[-(T + 1):]
                qs[-1] = qs[0].copy()
            for f in range(1, len(qs)):
                if qs[f].dot(qs[f - 1]) < 0:
                    qs[f].negate()
            for i in range(4):
                write_curve(cb, f'pose.bones["{n}"].rotation_quaternion', i, [q[i] for q in qs], n)
    sc.frame_set(0)
