"""Outfit: pajamas (Tripo FBX, T-pose, unrigged) -> skinned to AmberGirl_Rig.
 in : blend/03_animated.blend, source/pajama/*.fbx (+ .fbm texture)
 out: blend/04_pajama.blend (AmberGirl_Pajama, _PajamaSlippers, _PajamaSocks parented to the rig)
      renders/pajama_*.png (rest + a few clip frames, outfit parts of the base mesh masked)

Method
 1. uniform scale so the collar top sits just above the neck base, feet on the floor, centred on the spine
 2. "fit pose": the rig's arms are raised to the pajama's T-pose sleeve axis (and legs leaned onto the pant legs)
 3. weights by distance to the POSED bone segments (torso / arm / leg / slipper regions, like 10_rig), smoothed
 4. inverse skinning: v_rest = (sum w_i * M_i)^-1 v_fit  -> the mesh is stored in the rig's rest pose (arms down)
 5. slippers split into their own object (hidden while lying in bed); simple cream socks underneath
"""
import bpy, bmesh, os, sys, glob, math
sys.path.insert(0, os.path.dirname(__file__))
import common as C
from mathutils import Vector, Matrix

SRC = os.path.join(C.W, "source", "pajama")
REN = os.path.join(C.W, "renders")
os.makedirs(REN, exist_ok=True)
COLLAR_Z = 0.445            # collar top (neck base 0.42, head shell starts 0.421)

bpy.ops.wm.open_mainfile(filepath=os.path.join(C.BLEND, "03_animated.blend"))
rig = bpy.data.objects["AmberGirl_Rig"]
body = bpy.data.objects["AmberGirl"]
sc = bpy.context.scene
rig.animation_data.action = None
if body.data.shape_keys and body.data.shape_keys.animation_data:
    body.data.shape_keys.animation_data.action = None
for pb in rig.pose.bones:
    pb.rotation_quaternion = (1, 0, 0, 0); pb.location = (0, 0, 0); pb.scale = (1, 1, 1)
for k in ("ik_leg_L", "ik_leg_R", "ik_arm_L", "ik_arm_R"):
    rig.pose.bones["Root"][k] = 0.0          # pure FK while fitting
bpy.context.view_layer.update()

# ------------------------------------------------------------------ 1. import + scale
before = set(bpy.data.objects)
bpy.ops.import_scene.fbx(filepath=glob.glob(os.path.join(SRC, "*.fbx"))[0])
pj = [o for o in bpy.data.objects if o not in before and o.type == 'MESH'][0]
for o in [o for o in bpy.data.objects if o not in before and o is not pj]:
    bpy.data.objects.remove(o)
C.set_active(pj)
pj.parent = None
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
pj.name = pj.data.name = "AmberGirl_Pajama"
me = pj.data
zs = [v.co.z for v in me.vertices]
s = COLLAR_Z / (max(zs) - min(zs))
z0 = min(zs)
for v in me.vertices:
    v.co = Vector((v.co.x * s, v.co.y * s, (v.co.z - z0) * s))
# centre: x on the spine, y on the chest centre (slice around chest height)
band = [v.co for v in me.vertices if 0.30 < v.co.z < 0.36 and abs(v.co.x) < 0.09]
cy = (min(p.y for p in band) + max(p.y for p in band)) / 2
cx = (min(v.co.x for v in me.vertices) + max(v.co.x for v in me.vertices)) / 2
chest_y = rig.data.bones["Chest"].head_local.y
for v in me.vertices:
    v.co.x -= cx; v.co.y += chest_y - cy
print("SCALE", round(s, 4), "shift y", round(chest_y - cy, 4))
# the head shell has no neck (the everyday coat collar reaches the chin, z~0.48-0.49): lift the pajama's upper chest ->
# collar smoothly so the collar meets the chin instead of leaving a gap (no separate neck: it looked odd on the SD head)
COLLAR_LIFT, LIFT_FROM = 0.045, 0.33
for v in me.vertices:
    if v.co.z > LIFT_FROM:
        k = min(1.0, (v.co.z - LIFT_FROM) / (COLLAR_Z - LIFT_FROM))
        v.co.z += COLLAR_LIFT * k * k * (3 - 2 * k)
print("COLLAR top", round(max(v.co.z for v in me.vertices), 3))

# ------------------------------------------------------------------ islands (slippers / hands)
bm = bmesh.new(); bm.from_mesh(me)
isl, groups = C.islands(bm)
bm.free()
part = [None] * len(me.vertices)
for gi, g in enumerate(groups):
    cos = [me.vertices[i].co for i in g]
    mn = Vector([min(p[k] for p in cos) for k in range(3)]); mx = Vector([max(p[k] for p in cos) for k in range(3)])
    lab = None
    if mx.z < 0.075:
        lab = "SLIPPER_" + ("L" if sum(p.x for p in cos) > 0 else "R")
    for i in g:
        part[i] = lab
    if len(g) > 30:
        print("ISLAND", gi, len(g), tuple(round(x, 3) for x in mn), tuple(round(x, 3) for x in mx), lab)


def slice_centroid(side, x0, x1):
    pts = [v.co for v in me.vertices if x0 <= v.co.x * side <= x1 and v.co.z > 0.25]
    return sum(pts, Vector()) / len(pts) if pts else None


# ------------------------------------------------------------------ 2. fit pose
pbs = rig.pose.bones


def aim(name, target_dir):
    """Rotate pose bone so its (armature-space) direction becomes target_dir, keeping head where the parent puts it."""
    pb = pbs[name]
    bpy.context.view_layer.update()
    cur = (pb.tail - pb.head).normalized()
    q = cur.rotation_difference(target_dir.normalized())
    m = pb.matrix.copy()
    loc = m.to_translation()
    rot = q.to_matrix().to_4x4() @ Matrix(m.to_3x3()).to_4x4()
    pb.matrix = Matrix.Translation(loc) @ rot
    bpy.context.view_layer.update()


for side, S in ((1, "Left"), (-1, "Right")):
    head = pbs[S + "UpperArm"].head.copy()
    # sleeve axis: from the shoulder joint to the centroid of the sleeve slice just before the wrist
    wrist_x = abs(rig.data.bones[S + "LowerArm"].tail_local.x)
    far = slice_centroid(side, 0.20, 0.23)
    mid = slice_centroid(side, 0.13, 0.16)
    print("SLEEVE", S, "mid", tuple(round(x, 3) for x in mid), "far", tuple(round(x, 3) for x in far))
    d = (far - head)
    aim(S + "UpperArm", d)
    aim(S + "LowerArm", d)
    aim(S + "Hand", d)
    # legs: aim the thigh/shin at the pant-leg centreline (centroid near the knee and above the ankle)
    def leg_c(z0, z1):
        pts = [v.co for v in me.vertices if z0 < v.co.z < z1 and v.co.x * side > 0.012 and part[v.index] is None]
        return sum(pts, Vector()) / len(pts)
    knee = leg_c(0.11, 0.14); ankle = leg_c(0.07, 0.09)
    print("LEG", S, "knee", tuple(round(x, 3) for x in knee), "ankle", tuple(round(x, 3) for x in ankle))
    aim(S + "UpperLeg", knee - pbs[S + "UpperLeg"].head)
    aim(S + "LowerLeg", ankle - pbs[S + "LowerLeg"].head)
bpy.context.view_layer.update()
for S in ("Left", "Right"):
    print("FIT", S, "hand tail", tuple(round(x, 3) for x in pbs[S + "Hand"].tail), "ankle", tuple(round(x, 3) for x in pbs[S + "LowerLeg"].tail))

# ------------------------------------------------------------------ 3. weights in the fit pose
seg = {pb.name: (pb.head.copy(), pb.tail.copy()) for pb in pbs if pb.bone.use_deform}


def segdist(p, name):
    a, b = seg[name]
    ab = b - a
    t = max(0.0, min(1.0, (p - a).dot(ab) / ab.length_squared))
    return (p - (a + ab * t)).length, t


def dist_weights(p, cands, power=4.0):
    out = {}
    for name, radius in cands:
        d, _ = segdist(p, name)
        if radius is not None:
            if d >= radius:
                continue
            fall = (1 - (d / radius) ** 2) ** 2
        else:
            fall = 1.0
        out[name] = fall / (d + 0.008) ** power
    tot = sum(out.values())
    return {k: v / tot for k, v in out.items()} if tot > 0 else {}


sm = lambda e0, e1, x: max(0.0, min(1.0, (x - e0) / (e1 - e0)))
Wt = [dict() for _ in me.vertices]
for v in me.vertices:
    p = v.co
    S, s_ = ("Left", "L") if p.x > 0 else ("Right", "R")
    pr = part[v.index]
    if pr and pr.startswith("SLIPPER"):
        S = "Left" if pr.endswith("L") else "Right"
        Wt[v.index] = dist_weights(p, [(S + "Foot", None), (S + "Toes", None)], power=3)
        continue
    torso = [("Hips", None), ("Spine", None), ("Chest", None)]
    if p.z > 0.40:
        torso.append(("Neck", 0.06))
    if abs(p.x) > 0.04 and p.z > 0.32:
        torso.append((S + "Shoulder", 0.07))
    w_t = dist_weights(p, torso)
    # arm membership: along the posed shoulder->hand axis and close to it
    a, b = seg[S + "UpperArm"][0], seg[S + "Hand"][1]
    ab = b - a
    t = (p - a).dot(ab) / ab.length_squared
    r = (p - (a + ab * max(0.0, min(1.0, t)))).length
    f_arm = sm(-0.04, 0.12, t) * (1 - sm(0.07, 0.11, r))
    # leg membership: close to the posed thigh/shin (pant legs); the cardigan hem flares further out
    dl = min(segdist(p, S + "UpperLeg")[0], segdist(p, S + "LowerLeg")[0])
    f_leg = (1 - sm(0.045, 0.075, dl)) * (1 - sm(0.20, 0.24, p.z))
    w = {k: x * (1 - max(f_arm, f_leg)) for k, x in w_t.items()}
    if f_arm > 0:
        wa = dist_weights(p, [(S + "Shoulder", 0.05), (S + "UpperArm", None), (S + "LowerArm", None), (S + "Hand", None)], power=3)
        for k, x in wa.items():
            w[k] = w.get(k, 0) + x * f_arm
    elif f_leg > 0:
        wl = dist_weights(p, [(S + "UpperLeg", None), (S + "LowerLeg", None), (S + "Foot", 0.03)], power=3)
        for k, x in wl.items():
            w[k] = w.get(k, 0) + x * f_leg
    # cardigan hem below the hips: follow the thighs a little (skirt-like) so legs don't punch through
    if p.z < 0.20 and f_leg < 0.5 and not (pr or "").startswith("SLIPPER"):
        k_leg = 0.35 * sm(0.20, 0.14, p.z)
        for k in list(w):
            w[k] *= (1 - k_leg)
        w[S + "UpperLeg"] = w.get(S + "UpperLeg", 0) + k_leg
    Wt[v.index] = w

nbr = [[] for _ in me.vertices]
for e in me.edges:
    i, j = e.vertices
    nbr[i].append(j); nbr[j].append(i)
for it in range(4):
    NW = []
    for i, w in enumerate(Wt):
        if not nbr[i] or (part[i] or "").startswith("SLIPPER"):
            NW.append(w); continue
        acc = {k: x * 0.5 for k, x in w.items()}
        f = 0.5 / len(nbr[i])
        for j in nbr[i]:
            for k, x in Wt[j].items():
                acc[k] = acc.get(k, 0) + x * f
        NW.append(acc)
    Wt = NW
for i, w in enumerate(Wt):
    items = sorted(w.items(), key=lambda kv: -kv[1])[:4]
    items = [(k, x) for k, x in items if x > 0.015]
    tot = sum(x for _, x in items) or 1
    Wt[i] = {k: x / tot for k, x in items}
print("UNWEIGHTED", sum(1 for w in Wt if not w))

# ------------------------------------------------------------------ 4. inverse skinning to the rest pose
skin = {pb.name: pb.matrix @ pb.bone.matrix_local.inverted() for pb in pbs if pb.bone.use_deform}
worst = 0.0
for v in me.vertices:
    w = Wt[v.index]
    M = Matrix(((0, 0, 0, 0),) * 4)
    for k, x in w.items():
        M = M + skin[k] * x
    v.co = M.inverted_safe() @ v.co
for pb in pbs:
    pb.matrix_basis = Matrix()
bpy.context.view_layer.update()

vgs = {}
for b in rig.data.bones:
    if b.use_deform:
        vgs[b.name] = pj.vertex_groups.new(name=b.name)
for i, w in enumerate(Wt):
    for k, x in w.items():
        vgs[k].add([i], x, 'REPLACE')
pj.parent = rig
mod = pj.modifiers.new("Armature", 'ARMATURE'); mod.object = rig

# ------------------------------------------------------------------ 5. slippers -> own object, socks
C.set_active(pj)
bpy.ops.object.mode_set(mode='EDIT')
bpy.ops.mesh.select_all(action='DESELECT')
bpy.ops.object.mode_set(mode='OBJECT')
for v in me.vertices:
    v.select = (part[v.index] or "").startswith("SLIPPER")
bpy.ops.object.mode_set(mode='EDIT')
bpy.ops.mesh.separate(type='SELECTED')
bpy.ops.object.mode_set(mode='OBJECT')
sl = [o for o in bpy.context.selected_objects if o is not pj][0]
sl.name = sl.data.name = "AmberGirl_PajamaSlippers"

# socks: a small rounded foot per side inside the slipper volume, UV pinned on a cream texel of the pajama map
# (the pant ruffle), weighted to the foot bones
def cream_uv():
    uvl = me.uv_layers.active.data
    best = None
    for poly in me.polygons:
        c = sum((me.vertices[i].co for i in poly.vertices), Vector()) / len(poly.vertices)
        if 0.075 < c.z < 0.09 and abs(c.x) > 0.03:
            best = uvl[poly.loop_start].uv.copy(); break
    return best or Vector((0.5, 0.5))

uv0 = cream_uv()
sock_me = bpy.data.meshes.new("AmberGirl_PajamaSocks")
socks = bpy.data.objects.new("AmberGirl_PajamaSocks", sock_me)
sc.collection.objects.link(socks)
bm = bmesh.new()
for S in ("Left", "Right"):
    pts = [sl.matrix_world @ v.co for v in sl.data.vertices if (v.co.x > 0) == (S == "Left")]
    mn = Vector([min(p[k] for p in pts) for k in range(3)]); mx = Vector([max(p[k] for p in pts) for k in range(3)])
    c = (mn + mx) / 2
    size = (mx - mn)
    r = bmesh.ops.create_uvsphere(bm, u_segments=12, v_segments=8, radius=0.5)
    for v in r["verts"]:
        v.co = Vector((c.x + v.co.x * size.x * 0.62, c.y + v.co.y * size.y * 0.80, max(0.004, mn.z + (v.co.z + 0.5) * size.z * 0.55)))
bm.to_mesh(sock_me); bm.free()
sock_me.uv_layers.new(name="UVMap")
for l in sock_me.uv_layers.active.data:
    l.uv = uv0
for poly in sock_me.polygons:
    poly.use_smooth = True
sock_me.materials.append(me.materials[0])
for b in rig.data.bones:
    if b.use_deform:
        socks.vertex_groups.new(name=b.name)
for v in sock_me.vertices:
    socks.vertex_groups[("Left" if v.co.x > 0 else "Right") + "Foot"].add([v.index], 1.0, 'REPLACE')
socks.parent = rig
m2 = socks.modifiers.new("Armature", 'ARMATURE'); m2.object = rig

# base mesh: outfit parts (hidden while the pajamas are worn) -> vertex group for the preview mask
og = body.vertex_groups.get("OUTFIT") or body.vertex_groups.new(name="OUTFIT")
ids = {body.vertex_groups["PART_" + p].index for p in C.OUTFIT_PARTS if "PART_" + p in body.vertex_groups}
for v in body.data.vertices:
    if any(g.group in ids and g.weight > 0.5 for g in v.groups):
        og.add([v.index], 1.0, 'REPLACE')
mask = body.modifiers.new("HideOutfit", 'MASK'); mask.vertex_group = "OUTFIT"; mask.invert_vertex_group = True
body.modifiers.move(body.modifiers.find("HideOutfit"), 0)

bpy.ops.wm.save_as_mainfile(filepath=os.path.join(C.BLEND, "04_pajama.blend"))
print("SAVED 04_pajama.blend")
