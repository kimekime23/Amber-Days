"""Stage 2 ??rig + weights.  in: blend/01_retouched.blend  out: blend/02_rigged.blend"""
import bpy, bmesh, os, sys, math
sys.path.insert(0, os.path.dirname(__file__))
import common as C, rigdef as RD
from mathutils import Vector, Matrix

bpy.ops.wm.open_mainfile(filepath=os.path.join(C.BLEND, "01_retouched.blend"))
mesh = bpy.data.objects["AmberGirl"]

# ------------------------------------------------------------------ armature
arm_data = bpy.data.armatures.new("AmberGirl_Skeleton")
rig = bpy.data.objects.new("AmberGirl_Rig", arm_data)
bpy.context.scene.collection.objects.link(rig)
C.set_active(rig)
bpy.ops.object.mode_set(mode='EDIT')
eb = arm_data.edit_bones
bones = RD.full()
for name, h, t, p, d in bones:
    b = eb.new(name)
    b.head, b.tail = h, t
    b.use_deform = d
for name, h, t, p, d in bones:
    b = eb[name]
    if p:
        b.parent = eb[p]
        # connect chains where head == parent tail
        if (eb[p].tail - b.head).length < 1e-5 and not name.endswith("Socket"):
            b.use_connect = True
    # consistent rolls: local Z points forward (-Y) for everything except up/down-facing feet
    if name == "Root" or name.endswith("Socket"):
        b.align_roll(Vector((0, 0, 1)))      # sockets: +Y forward, +Z up
    elif "Foot" in name or "Toes" in name:
        b.align_roll(Vector((0, 0, 1)))
    else:
        b.align_roll(Vector((0, -1, 0)))
bpy.ops.object.mode_set(mode='OBJECT')

# bone collections
cols = {}
for cname in ("Deform", "Fingers", "Secondary", "Sockets", "Controls"):
    cols[cname] = arm_data.collections.new(cname)
SECONDARY_KEYS = ("Hair", "Twintail", "TailRibbon", "Skirt", "Cape", "HeadBow")
for b in arm_data.bones:
    n = b.name
    if n.startswith("CTRL_"):
        cols["Controls"].assign(b)
    elif n.endswith("Socket"):
        cols["Sockets"].assign(b)
    elif any(k in n for k in SECONDARY_KEYS):
        cols["Secondary"].assign(b)
    elif "Thumb" in n or "Index" in n:
        cols["Fingers"].assign(b)
    else:
        cols["Deform"].assign(b)
arm_data.display_type = 'STICK'
rig.show_in_front = True

# ------------------------------------------------------------------ IK / FK
pbs = rig.pose.bones
root = pbs["Root"]
for side in ("L", "R"):
    for prop in ("ik_leg_", "ik_arm_"):
        root[prop + side] = 1.0 if prop == "ik_leg_" else 0.0
        root.id_properties_ui(prop + side).update(min=0.0, max=1.0, description="0 = FK, 1 = IK")
for b in pbs:
    b.rotation_mode = 'QUATERNION'


def drive(con, prop):
    fc = con.driver_add("influence")
    drv = fc.driver
    drv.type = 'AVERAGE'
    v = drv.variables.new()
    v.type = 'SINGLE_PROP'
    v.targets[0].id = rig
    v.targets[0].data_path = f'pose.bones["Root"]["{prop}"]'


for side, S in (("L", "Left"), ("R", "Right")):
    ik = pbs[S + "LowerLeg"].constraints.new('IK')
    ik.name = "IK_Leg"
    ik.target, ik.subtarget = rig, "CTRL_Foot_IK_" + side
    ik.pole_target, ik.pole_subtarget = rig, "CTRL_Knee_Pole_" + side
    ik.chain_count = 2
    drive(ik, "ik_leg_" + side)
    cr = pbs[S + "Foot"].constraints.new('COPY_ROTATION')
    cr.name = "IK_FootRot"
    cr.target, cr.subtarget = rig, "CTRL_Foot_IK_" + side
    drive(cr, "ik_leg_" + side)
    ik = pbs[S + "LowerArm"].constraints.new('IK')
    ik.name = "IK_Arm"
    ik.target, ik.subtarget = rig, "CTRL_Hand_IK_" + side
    ik.pole_target, ik.pole_subtarget = rig, "CTRL_Elbow_Pole_" + side
    ik.chain_count = 2
    drive(ik, "ik_arm_" + side)
    cr = pbs[S + "Hand"].constraints.new('COPY_ROTATION')
    cr.name = "IK_HandRot"
    cr.target, cr.subtarget = rig, "CTRL_Hand_IK_" + side
    drive(cr, "ik_arm_" + side)

# solve pole angles so IK at rest reproduces the rest pose
def rest_err(bname):
    bpy.context.view_layer.update()
    pb = pbs[bname]
    return (pb.head - pb.bone.head_local).length + (pb.tail - pb.bone.tail_local).length

for side, S in (("L", "Left"), ("R", "Right")):
    for chain, ikname, mid in (("Leg", "IK_Leg", S + "LowerLeg"), ("Arm", "IK_Arm", S + "LowerArm")):
        con = pbs[mid].constraints[ikname]
        prop = ("ik_leg_" if chain == "Leg" else "ik_arm_") + side
        old = root[prop]
        root[prop] = 1.0
        best = None
        for a in range(-180, 180, 1):
            con.pole_angle = math.radians(a)
            e = rest_err(mid) + rest_err(S + ("UpperLeg" if chain == "Leg" else "UpperArm"))
            if best is None or e < best[0]:
                best = (e, a)
        con.pole_angle = math.radians(best[1])
        root[prop] = old
        print("POLE", mid, best[1], round(best[0] * 1000, 3), "mm")
bpy.context.view_layer.update()

# ------------------------------------------------------------------ weights
me = mesh.data
parts = {}
sleeve_set = {"Left": set(), "Right": set()}
for g in mesh.vertex_groups:
    if g.name.startswith("PART_SLEEVE_"):
        side = "Left" if g.name.endswith("_L") else "Right"
        sleeve_set[side] = {v.index for v in mesh.data.vertices if any(x.group == g.index and x.weight > 0.5 for x in v.groups)}
    elif g.name.startswith("PART_"):
        parts[g.index] = g.name[5:]
vpart = [None] * len(me.vertices)
for v in me.vertices:
    for gg in v.groups:
        if gg.group in parts and gg.weight > 0.5:
            vpart[v.index] = parts[gg.group]
            break
seg = {b.name: (b.head_local.copy(), b.tail_local.copy()) for b in arm_data.bones}


def segdist(p, name):
    a, b = seg[name]
    ab = b - a
    t = max(0.0, min(1.0, (p - a).dot(ab) / ab.length_squared))
    return (p - (a + ab * t)).length


def dist_weights(p, cands, power=4.0):
    out = {}
    for name, radius in cands:
        d = segdist(p, name)
        if radius is not None:
            if d >= radius:
                continue
            fall = (1 - (d / radius) ** 2) ** 2
        else:
            fall = 1.0
        out[name] = fall / (d + 0.008) ** power
    s = sum(out.values())
    return {k: v / s for k, v in out.items()} if s > 0 else {}


def side_of(p):
    return ("Left", "L") if p.x > 0 else ("Right", "R")


W = [dict() for _ in me.vertices]
for v in me.vertices:
    p = v.co
    part = vpart[v.index]
    S, s = side_of(p)
    if part == "BODY":
        c = [("Hips", None), ("Spine", None), ("Chest", None)]
        if p.z > 0.41:
            c.append(("Neck", 0.07))
        if abs(p.x) > 0.05 and p.z > 0.30:
            c += [(S + "Shoulder", 0.07)]     # coat never follows the upper arm (the sleeve shell does)
        if p.z < 0.30:
            c += [("Skirt_Front", 0.12), ("Skirt_FrontSide_" + s, 0.12), ("Skirt_Side_" + s, 0.12),
                  ("Skirt_BackSide_" + s, 0.12)]
        if p.y > 0.04 and p.z < 0.43:
            c += [("Cape_01", 0.10), ("Cape_02", 0.11)]
        w_torso = dist_weights(p, c)
        # sleeve membership: distance along / around the shoulder->wrist axis
        a, b = seg[S + "UpperArm"][0], seg[S + "LowerArm"][1]
        ab = b - a
        t = (p - a).dot(ab) / ab.length_squared
        r = (p - (a + ab * max(0.0, min(1.0, t)))).length
        sm = lambda e0, e1, x: max(0.0, min(1.0, (x - e0) / (e1 - e0)))
        # sleeves are cut free from the coat (08_retouch) except at the shoulder seam:
        # sleeve verts follow the arm (blending into the torso only near the seam), coat verts stay on the torso
        # The sleeves are fused into the coat sides (Tripo shell). Instead of a narrow 3 cm transition (which
        # stretched a web under the arm), the coat side follows the arm with a wide, soft falloff
        # (cape / batwing behaviour) so the deformation is spread over ~15-20 cm.
        f = sm(-0.05, 0.25, t) * sm(0.13, 0.33, p.z) * (1 - sm(0.10, 0.22, r))
        if f > 0:
            w_arm = dist_weights(p, [(S + "Shoulder", None), (S + "UpperArm", None), (S + "LowerArm", None)], power=2.5)
            w = {k: x * (1 - f) for k, x in w_torso.items()}
            for k, x in w_arm.items():
                w[k] = w.get(k, 0) + x * f
            W[v.index] = w
        else:
            W[v.index] = w_torso
    elif part in ("HAND_L", "HAND_R"):
        c = [(S + "Hand", None), (S + "ThumbProximal", 0.03), (S + "ThumbIntermediate", 0.03),
             (S + "IndexProximal", 0.04), (S + "IndexIntermediate", 0.04)]
        W[v.index] = dist_weights(p, c, power=5)
    elif part in ("LEG_L", "LEG_R"):
        c = [(S + "UpperLeg", None), (S + "LowerLeg", None), (S + "Foot", None), (S + "Toes", 0.03)]
        if p.z > 0.19:
            c.append(("Hips", 0.06))
        W[v.index] = dist_weights(p, c)
    elif part in ("SHOEBOW_L", "SHOEBOW_R"):
        W[v.index] = {S + "Foot": 1.0}
    elif part == "NECKRIBBON":
        W[v.index] = {"Chest": 0.6, "Neck": 0.4}
    elif part == "BLOOMERS":
        W[v.index] = dist_weights(p, [("Hips", None), ("LeftUpperLeg", 0.10), ("RightUpperLeg", 0.10)], power=3)
    elif part == "HEADBOW":
        W[v.index] = {"HeadBow": 1.0}
    elif part in ("TAILRIBBON_L", "TAILRIBBON_R"):
        W[v.index] = {"TailRibbon_" + s: 0.85, "Twintail_01_" + s: 0.15}
    elif part == "HEAD":
        w = {}
        ax = abs(p.x)
        face = p.y < -0.12 and ax < 0.15 and p.z < 0.705
        if not face:
            if p.y < -0.15 and p.z > 0.705 and ax < 0.19:
                w["Hair_Front"] = max(0.0, min(1.0, (0.80 - p.z) / 0.10)) * 0.55
            if ax > 0.19 and p.y > -0.02 and p.z < 0.63:
                t = max(0.0, min(1.0, (0.63 - p.z) / 0.07)) * 0.95
                lo = max(0.0, min(1.0, (0.53 - p.z) / 0.06))
                w["Twintail_01_" + s] = t * (1 - lo)
                w["Twintail_02_" + s] = t * lo
            elif ax > 0.15 and p.y < -0.0 and p.z < 0.65:
                t = max(0.0, min(1.0, (0.65 - p.z) / 0.10)) * 0.85
                lo = max(0.0, min(1.0, (0.57 - p.z) / 0.07))
                w["Hair_Side_01_" + s] = t * (1 - lo)
                w["Hair_Side_02_" + s] = t * lo
            elif p.y > 0.10 and p.z < 0.75:
                t = max(0.0, min(1.0, (0.75 - p.z) / 0.16)) * 0.8
                lo = max(0.0, min(1.0, (0.60 - p.z) / 0.08))
                w["Hair_Back_01"] = t * (1 - lo)
                w["Hair_Back_02"] = t * lo
        tot = sum(w.values())
        if tot > 1:
            w = {k: x / tot for k, x in w.items()}
            tot = 1
        w["Head"] = 1 - tot
        W[v.index] = w
    else:  # GLASSES, HEADACC, FACEFX, anything else on the head
        W[v.index] = {"Head": 1.0}

# smoothing inside each part (edge neighbours), keeping locked face region on Head
nbr = [[] for _ in me.vertices]
for e in me.edges:
    a, b = e.vertices
    if vpart[a] == vpart[b]:
        nbr[a].append(b); nbr[b].append(a)
SMOOTH = {"BODY": 8, "HEAD": 3, "LEG_L": 3, "LEG_R": 3, "HAND_L": 2, "HAND_R": 2, "BLOOMERS": 2}
for it in range(max(SMOOTH.values())):
    NW = []
    for i, w in enumerate(W):
        part = vpart[i]
        if SMOOTH.get(part, 0) <= it or not nbr[i]:
            NW.append(w); continue
        acc = dict((k, x * 0.5) for k, x in w.items())
        f = 0.5 / len(nbr[i])
        for j in nbr[i]:
            for k, x in W[j].items():
                acc[k] = acc.get(k, 0) + x * f
        NW.append(acc)
    W = NW
for i, w in enumerate(W):
    p = me.vertices[i].co
    if vpart[i] == "HEAD" and p.y < -0.12 and abs(p.x) < 0.15 and p.z < 0.705:
        W[i] = {"Head": 1.0}
# limit 4, prune, normalise
for i, w in enumerate(W):
    items = sorted(w.items(), key=lambda kv: -kv[1])[:4]
    items = [(k, x) for k, x in items if x > 0.015]
    s = sum(x for _, x in items) or 1
    W[i] = {k: x / s for k, x in items}
vgs = {}
for b in arm_data.bones:
    if b.use_deform:
        vgs[b.name] = mesh.vertex_groups.new(name=b.name)
for i, w in enumerate(W):
    for k, x in w.items():
        vgs[k].add([i], x, 'REPLACE')
unweighted = sum(1 for w in W if not w)
print("WEIGHTS done, unweighted:", unweighted)

# ------------------------------------------------------------------ parent
mesh.parent = rig
mod = mesh.modifiers.new("Armature", 'ARMATURE')
mod.object = rig
mod.use_deform_preserve_volume = False
rig["character_height_m"] = 1.0
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(C.BLEND, "02_rigged.blend"))
print("SAVED")
