"""Amber Days cat: Tripo static mesh -> rigged + animated FBX for Unity.

Run (whole pipeline, ~1 min):
  blender -b --factory-startup --python CharacterWork/Cat/scripts/cat_build.py
Optional args after "--": norender (skip review sheet), noexport (skip FBX/Unity copy)

Stages
 1. prepare  : import 00_original/cat_tripo.fbx, face Blender +Y, scale so the head top is 0.44 m,
               origin = floor between the four paws (CAT_ANIMATION_SPEC.md 1)
 2. rig      : 30-bone armature (spine 2 + hips, neck, head, ears, eyelid-scale eye bones,
               6 tail bones, 3-bone front legs, 4-bone hind legs), distance weights + smoothing
 3. animate  : 14 clips from cat_clips.py (key poses + procedural overlays, legs by analytic IK)
 4. export   : export/Unity/Cat.fbx (mesh + skeleton) + Animations/Cat@<Clip>.fbx, manifest json,
               copied to Assets/AmberDays/Art/Characters/Cat/
 5. review   : renders/cat_review.png (every clip, 3 side frames + 1 three-quarter frame)
"""
import bpy, bmesh, math, os, sys, json, shutil
import numpy as np
from mathutils import Vector, Matrix, Quaternion, Euler
from mathutils.kdtree import KDTree

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
W = os.path.dirname(HERE)                                   # CharacterWork/Cat
REPO = os.path.dirname(os.path.dirname(W))
SRC = os.path.join(W, "00_original", "cat_tripo.fbx")
TEX = os.path.join(W, "00_original", "cat_tripo_basecolor.jpg")
BLEND = os.path.join(W, "blend")
RENDERS = os.path.join(W, "renders")
EXPORT = os.path.join(W, "export", "Unity")
UNITY_DIR = os.path.join(REPO, "Assets", "AmberDays", "Art", "Characters", "Cat")
ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []

FPS = 30
HEAD_TOP = 0.44
for d in (BLEND, RENDERS, EXPORT, os.path.join(EXPORT, "Animations")):
    os.makedirs(d, exist_ok=True)


# ============================================================== 1. prepare
def prepare():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=SRC)
    ob = [o for o in bpy.data.objects if o.type == 'MESH'][0]
    for o in list(bpy.data.objects):
        if o != ob:
            bpy.data.objects.remove(o)
    me = ob.data
    me.transform(ob.matrix_world)
    ob.matrix_world = Matrix.Identity(4)
    P = [v.co.copy() for v in me.vertices]
    zmax = max(p.z for p in P)
    S = HEAD_TOP / zmax
    # paw centres (source faces -X, its left side is -Y)
    low = [p for p in P if p.z < 0.03 * zmax / 0.664]
    xs = sorted(p.x for p in low)
    xmid = 0.5 * (xs[0] + xs[-1])
    quads = []
    for front in (True, False):
        for left in (True, False):
            q = [p for p in low if (p.x < xmid) == front and (p.y < 0) == left]
            quads.append(sum(q, Vector()) / len(q))
    C = sum(quads, Vector()) / 4
    C.z = 0.0
    # new = Rz(-90) * S * (p - C) : source -X (head) -> +Y, source -Y (cat's left) -> -X
    M = Matrix.Rotation(math.radians(-90), 4, 'Z') @ Matrix.Scale(S, 4) @ Matrix.Translation(-C)
    me.transform(M)
    me.update()
    ob.name = me.name = "CatMesh"
    # material with the Tripo texture (Unity builds its own URP material)
    mat = bpy.data.materials.new("M_Cat")
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    img = nt.nodes.new("ShaderNodeTexImage")
    img.image = bpy.data.images.load(TEX)
    nt.links.new(img.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.8
    me.materials.clear()
    me.materials.append(mat)
    for m in list(bpy.data.materials):
        if m != mat:
            bpy.data.materials.remove(m)
    for im in list(bpy.data.images):
        if im != img.image:
            bpy.data.images.remove(im)
    print(f"PREPARE scale {S:.4f}  paw centre (src) {C.x:.3f},{C.y:.3f}")

    def T(x, y, z):                       # source guide point -> new space
        return M @ Vector((x, y, z))
    return ob, S, T


# ============================================================== 2. rig
# Guide points are measured on the SOURCE mesh (faces -X, up Z, 1 m long; cat's left = -Y).
# Lengths of left/right legs are equalised; knees/elbows are solved from hip/shoulder + hock/wrist.
def bone_guides(T):
    g = {}
    g["Root"] = (Vector((0, 0, 0)), Vector((0, 0.08, 0)))
    g["Hips"] = (T(0.17, 0, 0.33), T(0.03, 0, 0.355))
    g["Spine1"] = (T(0.03, 0, 0.355), T(-0.12, 0, 0.37))
    g["Spine2"] = (T(-0.12, 0, 0.37), T(-0.27, 0, 0.39))
    g["Neck"] = (T(-0.27, 0, 0.39), T(-0.35, 0, 0.46))
    g["Head"] = (T(-0.35, 0, 0.46), T(-0.50, 0, 0.47))
    for s, sy in (("L", -1), ("R", 1)):
        g["Ear_" + s] = (T(-0.39, 0.065 * sy, 0.575), T(-0.38, 0.11 * sy, 0.655))
    g["Eye_L"] = (T(-0.443, -0.043, 0.499), T(-0.483, -0.043, 0.499))
    g["Eye_R"] = (T(-0.441, 0.051, 0.499), T(-0.481, 0.051, 0.499))
    tail = [(0.215, -0.03, 0.40), (0.235, -0.032, 0.47), (0.265, -0.035, 0.545), (0.315, -0.038, 0.60),
            (0.38, -0.045, 0.615), (0.44, -0.055, 0.575), (0.485, -0.06, 0.495)]
    tp = [T(*p) for p in tail]
    for i in range(6):
        g[f"Tail{i + 1}"] = (tp[i], tp[i + 1])
    # front legs: shoulder, wrist, toe (source); elbow solved
    front = {"FL": ((-0.265, -0.075, 0.34), (-0.31, -0.09, 0.065), (-0.39, -0.095, 0.015)),
             "FR": ((-0.265, 0.075, 0.34), (-0.255, 0.09, 0.065), (-0.33, 0.095, 0.015))}
    hind = {"HL": ((0.14, -0.085, 0.33), (0.185, -0.11, 0.09), (0.14, -0.115, 0.025), (0.10, -0.12, 0.015)),
            "HR": ((0.14, 0.085, 0.33), (0.105, 0.11, 0.09), (0.06, 0.115, 0.025), (0.02, 0.12, 0.015))}
    S = (T(1, 0, 0) - T(0, 0, 0)).length
    LU, LL = 0.150 * S, 0.135 * S
    LT, LS = 0.150 * S, 0.155 * S
    for leg, (sh, wr, toe) in front.items():
        A, Cw = T(*sh), T(*wr)
        E = two_bone(A, Cw, LU, LL, Vector((0, -1, 0)))
        g[leg + "_Upper"] = (A, E)
        g[leg + "_Lower"] = (E, Cw)
        g[leg + "_Paw"] = (Cw, T(*toe))
    for leg, (hip, hock, ball, toe) in hind.items():
        A, H = T(*hip), T(*hock)
        K = two_bone(A, H, LT, LS, Vector((0, 1, 0)))
        g[leg + "_Thigh"] = (A, K)
        g[leg + "_Shin"] = (K, H)
        g[leg + "_Foot"] = (H, T(*ball))
        g[leg + "_Toe"] = (T(*ball), T(*toe))
    return g


PARENTS = {"Root": None, "Hips": "Root", "Spine1": "Hips", "Spine2": "Spine1", "Neck": "Spine2", "Head": "Neck",
           "Ear_L": "Head", "Ear_R": "Head", "Eye_L": "Head", "Eye_R": "Head", "Tail1": "Hips"}
for _i in range(2, 7):
    PARENTS[f"Tail{_i}"] = f"Tail{_i - 1}"
for _l in ("FL", "FR"):
    PARENTS.update({_l + "_Upper": "Spine2", _l + "_Lower": _l + "_Upper", _l + "_Paw": _l + "_Lower"})
for _l in ("HL", "HR"):
    PARENTS.update({_l + "_Thigh": "Hips", _l + "_Shin": _l + "_Thigh", _l + "_Foot": _l + "_Shin", _l + "_Toe": _l + "_Foot"})
ORDER = ["Root", "Hips", "Spine1", "Spine2", "Neck", "Head", "Ear_L", "Ear_R", "Eye_L", "Eye_R"] + \
        [f"Tail{i}" for i in range(1, 7)] + \
        [l + b for l in ("FL", "FR") for b in ("_Upper", "_Lower", "_Paw")] + \
        [l + b for l in ("HL", "HR") for b in ("_Thigh", "_Shin", "_Foot", "_Toe")]
CONNECT = {n for n in ORDER if n.startswith("Tail") and n != "Tail1"} | \
          {l + b for l in ("FL", "FR") for b in ("_Lower", "_Paw")} | \
          {l + b for l in ("HL", "HR") for b in ("_Shin", "_Foot", "_Toe")}
# weighting radius (m, working size) -> how far a bone's influence reaches through the fur
RADIUS = {"Hips": 0.075, "Spine1": 0.075, "Spine2": 0.072, "Neck": 0.06, "Head": 0.06, "Ear": 0.018,
          "Tail": 0.032, "Upper": 0.03, "Lower": 0.022, "Paw": 0.02, "Thigh": 0.038, "Shin": 0.024,
          "Foot": 0.02, "Toe": 0.017}


def two_bone(A, C, L1, L2, pole):
    d = C - A
    D = min(d.length, (L1 + L2) * 0.999)
    D = max(D, abs(L1 - L2) + 1e-5)
    dn = d.normalized()
    n = pole - dn * pole.dot(dn)
    n.normalize()
    a = (L1 * L1 - L2 * L2 + D * D) / (2 * D)
    h = math.sqrt(max(0.0, L1 * L1 - a * a))
    return A + dn * a + n * h


def radius_of(name):
    for k, v in RADIUS.items():
        if k in name:
            return v
    return 0.04


def build_rig(ob, T):
    guides = bone_guides(T)
    arm = bpy.data.armatures.new("CatRig")
    rig = bpy.data.objects.new("CatRig", arm)
    bpy.context.scene.collection.objects.link(rig)
    if ob.name not in bpy.context.scene.collection.objects:
        for c in ob.users_collection:
            c.objects.unlink(ob)
        bpy.context.scene.collection.objects.link(ob)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode='EDIT')
    for n in ORDER:
        h, t = guides[n]
        eb = arm.edit_bones.new(n)
        eb.head, eb.tail = h, t
        y = (t - h).normalized()
        x = Vector((1, 0, 0))
        x = (x - y * y.dot(x)).normalized()
        eb.align_roll(x.cross(y))           # local X = world +X: rotations about X are sagittal pitch
    for n in ORDER:
        eb = arm.edit_bones[n]
        if PARENTS[n]:
            eb.parent = arm.edit_bones[PARENTS[n]]
            eb.use_connect = n in CONNECT
    bpy.ops.object.mode_set(mode='OBJECT')
    for pb in rig.pose.bones:
        pb.rotation_mode = 'QUATERNION'
    # ---------------------------------------------------------------- weights
    me = ob.data
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.verts.ensure_lookup_table()
    isl = [-1] * len(bm.verts)
    groups = []
    for v in bm.verts:
        if isl[v.index] >= 0:
            continue
        g, st = [], [v]
        while st:
            x = st.pop()
            if isl[x.index] >= 0:
                continue
            isl[x.index] = len(groups)
            g.append(x.index)
            st.extend(e.other_vert(x) for e in x.link_edges if isl[e.other_vert(x).index] < 0)
        groups.append(g)
    main = max(range(len(groups)), key=lambda i: len(groups[i]))
    nv = len(me.vertices)
    co = np.array([v.co[:] for v in me.vertices])
    wbones = [n for n in ORDER if n not in ("Root", "Eye_L", "Eye_R")]
    Wt = np.zeros((nv, len(wbones)))
    for j, n in enumerate(wbones):
        b = arm.bones[n]
        h = np.array(b.head_local[:]); t = np.array(b.tail_local[:])
        d = t - h
        u = np.clip(((co - h) @ d) / (d @ d), 0, 1)
        dist = np.linalg.norm(co - (h + u[:, None] * d), axis=1)
        Wt[:, j] = 1.0 / np.maximum(dist / radius_of(n), 0.05) ** 4
    # side gating: a left-side bone never weights a vertex on the far right side (and vice versa)
    for j, n in enumerate(wbones):
        if n[:2] in ("FL", "HL") or n == "Ear_L":
            Wt[co[:, 0] > 0.02, j] = 0
        if n[:2] in ("FR", "HR") or n == "Ear_R":
            Wt[co[:, 0] < -0.02, j] = 0
    # keep 4 strongest, normalise
    def limit(Wm):
        idx = np.argsort(-Wm, axis=1)[:, 4:]
        np.put_along_axis(Wm, idx, 0, axis=1)
        s = Wm.sum(axis=1, keepdims=True)
        s[s == 0] = 1
        return Wm / s
    Wt = limit(Wt)
    # smoothing over the main island's edges
    mv = set(groups[main])
    nbrs = [[] for _ in range(nv)]
    for e in bm.edges:
        a, b2 = e.verts[0].index, e.verts[1].index
        if a in mv:
            nbrs[a].append(b2); nbrs[b2].append(a)
    for _ in range(3):
        avg = np.array([Wt[nb].mean(axis=0) if nb else Wt[i] for i, nb in enumerate(nbrs)])
        Wt = 0.5 * Wt + 0.5 * avg
    Wt = limit(Wt)
    # small islands (whiskers, ear tufts, strands): copy from nearest main-island vertex; eyes -> eye bones
    kd = KDTree(len(mv))
    for i in mv:
        kd.insert(me.vertices[i].co, i)
    kd.balance()
    eye_islands = {}
    for gi, g in enumerate(groups):
        if gi == main:
            continue
        c = sum((me.vertices[i].co for i in g), Vector()) / len(g)
        if len(g) == 62:                       # eyeball spheres
            eye_islands[gi] = "Eye_L" if c.x < 0 else "Eye_R"
            continue
        for i in g:
            _, k, _ = kd.find(me.vertices[i].co)
            Wt[i] = Wt[k]
    vgs = {n: ob.vertex_groups.new(name=n) for n in ORDER if n != "Root"}
    for j, n in enumerate(wbones):
        col = Wt[:, j]
        for i in np.nonzero(col > 1e-4)[0]:
            if isl[i] in eye_islands:
                continue
            vgs[n].add([int(i)], float(col[i]), 'REPLACE')
    for gi, n in eye_islands.items():
        vgs[n].add(groups[gi], 1.0, 'REPLACE')
    mod = ob.modifiers.new("Armature", 'ARMATURE')
    mod.object = rig
    ob.parent = rig
    print("RIG bones", len(arm.bones), "eye islands", list(eye_islands.values()))
    return rig


# ============================================================== 3. pose engine
class Engine:
    """Evaluates a flat pose dict into local bone transforms (FK + analytic leg IK)."""

    def __init__(self, rig):
        self.rig = rig
        B = rig.data.bones
        self.rest = {n: B[n].matrix_local.copy() for n in ORDER}
        self.rel = {n: (self.rest[PARENTS[n]].inverted() @ self.rest[n]) if PARENTS[n] else self.rest[n] for n in ORDER}
        self.len = {n: B[n].length for n in ORDER}
        self.head = {n: B[n].head_local.copy() for n in ORDER}
        self.tail = {n: B[n].tail_local.copy() for n in ORDER}
        # neutral (symmetric) contacts: toe tips
        self.neutral = {}
        for pair, tip in ((("FL", "FR"), "_Paw"), (("HL", "HR"), "_Toe")):
            a, b = self.tail[pair[0] + tip], self.tail[pair[1] + tip]
            x = 0.5 * (abs(a.x) + abs(b.x)); y = 0.5 * (a.y + b.y); z = 0.5 * (a.z + b.z)
            self.neutral[pair[0]] = Vector((-x, y, z))
            self.neutral[pair[1]] = Vector((x, y, z))
        self.vec = {n: self.tail[n] - self.head[n] for n in ORDER}
        self.clamped = 0

    @staticmethod
    def eul(v):
        return Euler([math.radians(a) for a in v], 'XYZ').to_quaternion()

    def _set(self, n, loc=None, q=None, s=None):
        loc = loc if loc is not None else Vector()
        q = q if q is not None else Quaternion()
        s = s if s is not None else (1.0, 1.0, 1.0)
        self.B[n] = (loc, q, s)
        par = PARENTS[n]
        Mp = self.Wm[par] if par else Matrix.Identity(4)
        M = Matrix.Translation(loc) @ q.to_matrix().to_4x4() @ Matrix.Diagonal((s[0], s[1], s[2], 1.0))
        self.Wm[n] = Mp @ self.rel[n] @ M

    def _swing(self, n, d):
        par = PARENTS[n]
        U = self.Wm[par] @ self.rel[n]
        R = U.to_quaternion()
        rd = R @ Vector((0, 1, 0))
        qw = rd.rotation_difference(d.normalized())
        return R.inverted() @ qw @ R

    def delta(self, n):
        """world rotation of bone n relative to its rest orientation"""
        return self.Wm[n].to_quaternion() @ self.rest[n].to_quaternion().inverted()

    def evaluate(self, P):
        g = lambda k, d=(0, 0, 0): P.get(k, d)
        self.B, self.Wm = {}, {}
        self._set("Root")
        off = Vector(g("hips.loc"))
        self._set("Hips", loc=self.rel["Hips"].to_3x3().inverted() @ off, q=self.eul(g("Hips.rot")))
        for n in ("Spine1", "Spine2", "Neck", "Head"):
            self._set(n, q=self.eul(g(n + ".rot")))
        ep, ey = g("ear", (0, 0))[:2]
        self._set("Ear_L", q=self.eul((ep, 0, ey)))
        self._set("Ear_R", q=self.eul((ep, 0, -ey)))
        e = max(0.06, min(1.0, P.get("eye", 1.0)))
        for n in ("Eye_L", "Eye_R"):
            self._set(n, s=(1.0, 1.0, e))
        self._tail(P)
        for leg in ("FL", "FR"):
            self._front(leg, P)
        for leg in ("HL", "HR"):
            self._hind(leg, P)
        return self.B

    # tail: turtle directions in the body-yaw frame, segments kept above the floor
    def _tail(self, P):
        bp, by, cp, cy = P.get("tail", (70, 0, -25, 0))
        amp, ph, k = P.get("tail.wave", (0, 0, 0.6))
        Ry = Matrix.Rotation(math.radians(P.get("Hips.rot", (0, 0, 0))[2]), 3, 'Z')
        p = None
        for i in range(6):
            n = f"Tail{i + 1}"
            pitch = math.radians(bp + cp * i)
            yaw = math.radians(by + cy * i + amp * math.sin(ph - k * i) * (0.4 + 0.6 * i / 5))
            d = Vector((math.cos(pitch) * math.sin(yaw), -math.cos(pitch) * math.cos(yaw), math.sin(pitch)))
            d = Ry @ d
            if p is None:
                p = (self.Wm["Hips"] @ self.rel[n]).translation
            L = self.len[n]
            nxt = p + d * L
            zmin = 0.018
            if nxt.z < zmin:
                dz = (zmin - p.z) / L
                dz = max(-1.0, min(1.0, dz))
                hxy = Vector((d.x, d.y, 0))
                if hxy.length < 1e-4:
                    hxy = Vector((0, -1, 0))
                d = hxy.normalized() * math.sqrt(max(0.0, 1 - dz * dz)) + Vector((0, 0, dz))
            self._set(n, q=self._swing(n, d))
            p = p + d * L

    def _limb(self, names, A, Ct, L1, L2, pole, w, fk):
        d = Ct - A
        if d.length > (L1 + L2) * 0.999 and w > 0.5:
            self.clamped += 1
        E = two_bone(A, Ct, L1, L2, pole)
        if (Ct - A).length > (L1 + L2) * 0.999:
            Ct = A + (Ct - A).normalized() * (L1 + L2) * 0.999
        q = self._swing(names[0], E - A)
        self._set(names[0], q=self.eul((fk[0], 0, 0)).slerp(q, w))
        Ew = self.Wm[names[0]].translation + self.Wm[names[0]].to_3x3() @ Vector((0, self.len[names[0]], 0))
        q = self._swing(names[1], Ct - Ew)
        self._set(names[1], q=self.eul((fk[1], 0, 0)).slerp(q, w))

    def _front(self, leg, P):
        n = [leg + "_Upper", leg + "_Lower", leg + "_Paw"]
        w = P.get(leg + ".ik", 1.0)
        fk = P.get(leg + ".fk", (0, 0, 0))
        A = (self.Wm["Spine2"] @ self.rel[n[0]]).translation
        C = self.neutral[leg] + Vector(P.get(leg + ".c", (0, 0, 0)))
        pv = Matrix.Rotation(math.radians(P.get(leg + ".p", 0)), 3, 'X') @ self.vec[n[2]]
        pole = self.delta("Spine2") @ Vector((0, -1, 0))
        self._limb(n, A, C - pv, self.len[n[0]], self.len[n[1]], pole, w, fk)
        q = self._swing(n[2], pv)
        self._set(n[2], q=self.eul((fk[2], 0, 0)).slerp(q, w))

    def _hind(self, leg, P):
        n = [leg + "_Thigh", leg + "_Shin", leg + "_Foot", leg + "_Toe"]
        w = P.get(leg + ".ik", 1.0)
        fk = P.get(leg + ".fk", (0, 0, 0, 0))
        A = (self.Wm["Hips"] @ self.rel[n[0]]).translation
        C = self.neutral[leg] + Vector(P.get(leg + ".c", (0, 0, 0)))
        fp, tp = P.get(leg + ".p", 0), P.get(leg + ".tp", 0)
        fv = Matrix.Rotation(math.radians(fp), 3, 'X') @ self.vec[n[2]]
        tv = Matrix.Rotation(math.radians(fp + tp), 3, 'X') @ self.vec[n[3]]
        pole = self.delta("Hips") @ Vector((0, 1, 0))
        self._limb(n, A, C - tv - fv, self.len[n[0]], self.len[n[1]], pole, w, fk)
        self._set(n[2], q=self.eul((fk[2], 0, 0)).slerp(self._swing(n[2], fv), w))
        self._set(n[3], q=self.eul((fk[3], 0, 0)).slerp(self._swing(n[3], tv), w))

    def point(self, bone, local=(0, 1, 0)):
        """armature-space point on a bone after evaluate (local in bone space, y=1 -> tail)"""
        L = self.len[bone]
        return self.Wm[bone] @ Vector((local[0] * L, local[1] * L, local[2] * L))


# ============================================================== action helpers (Blender 5 slotted actions)
def new_action(name, rig):
    act = bpy.data.actions.get(name)
    if act:
        bpy.data.actions.remove(act)
    act = bpy.data.actions.new(name)
    act.use_fake_user = True
    slot = act.slots.new(id_type='OBJECT', name=rig.name)
    layer = act.layers.new("Base")
    strip = layer.strips.new(type='KEYFRAME')
    cb = strip.channelbag(slot, ensure=True)
    return act, cb


def write_curve(cb, path, index, values, group):
    fc = cb.fcurves.new(path, index=index, group_name=group)
    fc.keyframe_points.add(len(values))
    co = []
    for f, v in enumerate(values):
        co += [float(f), float(v)]
    fc.keyframe_points.foreach_set("co", co)
    for kp in fc.keyframe_points:
        kp.interpolation = 'LINEAR'
    fc.update()


def bake_clip(eng, rig, clip):
    frames = [clip.pose(f) for f in range(clip.frames + 1)]
    data = {n: {"q": [], "l": [], "s": []} for n in ORDER}
    eng.clamped = 0
    for P in frames:
        B = eng.evaluate(P)
        for n in ORDER:
            l, q, s = B[n]
            data[n]["q"].append(q.copy()); data[n]["l"].append(l.copy()); data[n]["s"].append(s)
    if clip.loop:
        for n in ORDER:
            for k in ("q", "l", "s"):
                data[n][k][-1] = data[n][k][0]
    act, cb = new_action(clip.name, rig)
    for n in ORDER:
        qs = data[n]["q"]
        for f in range(1, len(qs)):
            if qs[f].dot(qs[f - 1]) < 0:
                qs[f] = -qs[f]
        for i in range(4):
            write_curve(cb, f'pose.bones["{n}"].rotation_quaternion', i, [q[i] for q in qs], n)
        for i in range(3):
            write_curve(cb, f'pose.bones["{n}"].location', i, [l[i] for l in data[n]["l"]], n)
            write_curve(cb, f'pose.bones["{n}"].scale', i, [s[i] for s in data[n]["s"]], n)
    act.frame_range = (0, clip.frames)
    act.use_frame_range = True
    act["loop"] = clip.loop
    act["notes"] = clip.notes
    return act, eng.clamped


def assign(rig, act):
    rig.animation_data_create()
    rig.animation_data.action = act
    rig.animation_data.action_slot = act.slots[0]
    sc = bpy.context.scene
    sc.frame_start, sc.frame_end = 0, int(act.frame_range[1])
    sc.frame_set(1)
    sc.frame_set(0)


# ============================================================== 4. export
COMMON = dict(use_selection=True, use_armature_deform_only=True, add_leaf_bones=False, apply_unit_scale=True,
              apply_scale_options='FBX_SCALE_UNITS', global_scale=1.0, axis_forward='-Z', axis_up='Y',
              use_mesh_modifiers=False, mesh_smooth_type='FACE', use_tspace=False, primary_bone_axis='Y',
              secondary_bone_axis='X', path_mode='STRIP', embed_textures=False, use_custom_props=False,
              bake_space_transform=False)


def export_all(rig, ob, acts, clips):
    sc = bpy.context.scene
    sc.render.fps = FPS

    def select(objs):
        for o in bpy.context.view_layer.objects:
            o.select_set(o in objs)
        bpy.context.view_layer.objects.active = rig
    rig.animation_data.action = None
    for pb in rig.pose.bones:
        pb.rotation_quaternion = Quaternion(); pb.location = Vector(); pb.scale = Vector((1, 1, 1))
    sc.frame_set(0)
    select([rig, ob])
    bpy.ops.export_scene.fbx(filepath=os.path.join(EXPORT, "Cat.fbx"), object_types={'ARMATURE', 'MESH'},
                             bake_anim=False, **COMMON)
    manifest = {"fps": FPS, "character": "Cat.fbx", "clips": []}
    for clip in clips:
        act = acts[clip.name]
        assign(rig, act)
        select([rig])
        bpy.ops.export_scene.fbx(filepath=os.path.join(EXPORT, "Animations", f"Cat@{clip.name}.fbx"),
                                 object_types={'ARMATURE'}, bake_anim=True, bake_anim_use_all_bones=True,
                                 bake_anim_use_nla_strips=False, bake_anim_use_all_actions=False,
                                 bake_anim_force_startend_keying=True, bake_anim_step=1.0,
                                 bake_anim_simplify_factor=0.0, **COMMON)
        manifest["clips"].append({"name": clip.name, "file": f"Animations/Cat@{clip.name}.fbx", "frames": clip.frames,
                                  "seconds": round(clip.frames / FPS, 4), "loop": clip.loop,
                                  "playSeconds": clip.play_seconds or round(clip.frames / FPS, 4),
                                  "nativeSpeed": clip.native_speed, "notes": clip.notes})
    json.dump(manifest, open(os.path.join(EXPORT, "Cat_animations.json"), "w", encoding="utf-8"), indent=1, ensure_ascii=False)
    os.makedirs(os.path.join(EXPORT, "Textures"), exist_ok=True)
    shutil.copy2(TEX, os.path.join(EXPORT, "Textures", "T_Cat_BaseColor.jpg"))
    # copy into Unity
    for sub in ("", "Animations", "Textures"):
        os.makedirs(os.path.join(UNITY_DIR, sub), exist_ok=True)
    for rel in ["Cat.fbx", "Cat_animations.json", os.path.join("Textures", "T_Cat_BaseColor.jpg")] + \
               [os.path.join("Animations", f) for f in os.listdir(os.path.join(EXPORT, "Animations"))]:
        shutil.copy2(os.path.join(EXPORT, rel), os.path.join(UNITY_DIR, rel))
    print("EXPORTED", len(clips), "clips ->", UNITY_DIR)


# ============================================================== 5. review sheet
def review(rig, ob, acts, clips, path, cols_override=None):
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_WORKBENCH'
    sc.display.shading.light = 'STUDIO'
    sc.display.shading.color_type = 'TEXTURE'
    sc.render.resolution_x, sc.render.resolution_y = 320, 240
    sc.render.image_settings.file_format = 'PNG'
    if not sc.world:
        sc.world = bpy.data.worlds.new("w")
    cam = bpy.data.objects.get("ReviewCam")
    if cam is None:
        cd = bpy.data.cameras.new("ReviewCam"); cd.type = 'ORTHO'
        cam = bpy.data.objects.new("ReviewCam", cd)
        sc.collection.objects.link(cam)
    sc.camera = cam
    # floor reference
    if "ReviewFloor" not in bpy.data.objects:
        bpy.ops.mesh.primitive_plane_add(size=1.6, location=(0, 0, 0))
        fl = bpy.context.active_object; fl.name = "ReviewFloor"
        m = bpy.data.materials.new("Floor"); m.diffuse_color = (0.55, 0.5, 0.45, 1); fl.data.materials.append(m)
    tmp = os.path.join(RENDERS, "_tmp.png")
    tiles = []
    for clip in clips:
        assign(rig, acts[clip.name])
        N = clip.frames
        fr = cols_override or [0, N // 3, (2 * N) // 3, N // 2]
        row = []
        for ci, f in enumerate(fr):
            sc.frame_set(f)
            three_q = ci == 3
            tgt = Vector((0, 0.02, 0.18)) if three_q else Vector((0, -0.04, 0.2))
            pos = tgt + (Vector((0.55, 0.73, 0.27)) if three_q else Vector((1.5, 0.0, 0.0)))
            cam.location = pos
            cam.rotation_euler = (tgt - pos).to_track_quat('-Z', 'Y').to_euler()
            cam.data.ortho_scale = 0.8 if three_q else 0.95
            sc.render.filepath = tmp
            bpy.ops.render.render(write_still=True)
            img = bpy.data.images.load(tmp)
            a = np.array(img.pixels[:]).reshape(240, 320, 4)
            bpy.data.images.remove(img)
            row.append(a)
        tiles.append(np.concatenate(row, axis=1))
    sheet = np.concatenate(tiles[::-1], axis=0)        # images are bottom-up
    H, Wd = sheet.shape[:2]
    out = bpy.data.images.new("sheet", Wd, H, alpha=True)
    out.pixels = sheet.ravel()
    out.filepath_raw = path
    out.file_format = 'PNG'
    out.save()
    if os.path.exists(tmp):
        os.remove(tmp)
    print("REVIEW", path, "rows:", [c.name for c in clips])


# ============================================================== main
def main():
    import importlib
    import cat_clips as CC
    importlib.reload(CC)
    ob, S, T = prepare()
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(BLEND, "Cat_00_prepared.blend"))
    rig = build_rig(ob, T)
    eng = Engine(rig)
    clips = CC.make_clips(eng)
    acts = {}
    for clip in clips:
        act, clamped = bake_clip(eng, rig, clip)
        acts[clip.name] = act
        print(f"CLIP {clip.name:16s} frames {clip.frames:3d} loop {clip.loop}  ik-clamped {clamped}")
    for k, v in CC.report(eng).items():
        print("CHECK", k, v)
    assign(rig, acts[clips[0].name])
    bpy.ops.file.pack_all()
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(BLEND, "Cat_01_rigged_animated.blend"))
    if "noexport" not in ARGS:
        export_all(rig, ob, acts, clips)
    if "norender" not in ARGS:
        review(rig, ob, acts, clips, os.path.join(RENDERS, "cat_review.png"))


if __name__ == "__main__":
    main()
