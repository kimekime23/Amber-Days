"""Stage 1 ??retouch.
- Re-import the original FBX (original file is never modified), apply transforms.
- Rename object/material, convert the basecolor to PNG and relink.
- Label every vertex with a PART_* group (by mesh island).
- Restore the missing body under the skirt (bloomers that cover the hip/leg joint).
- Build eyelid / mouth overlay patches + shape keys (eyes and mouth are painted on the texture).
Output: blend/01_retouched.blend
"""
import bpy, bmesh, os, sys, math, array
sys.path.insert(0, os.path.dirname(__file__))
import common as C
from mathutils import Vector
from mathutils.bvhtree import BVHTree

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=os.path.join(C.W, "00_original", "cute_girl_3d_model.fbx"))
o = [x for x in bpy.data.objects if x.type == 'MESH'][0]
C.set_active(o)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
o.name = "AmberGirl"
o.data.name = "AmberGirl_Mesh"
mat = o.data.materials[0]
mat.name = "M_AmberGirl"

# ---------------------------------------------------------------- texture -> PNG
img = bpy.data.images[0]
tex_dir = os.path.join(C.EXPORT, "Textures")
os.makedirs(tex_dir, exist_ok=True)
png = os.path.join(tex_dir, "T_AmberGirl_BaseColor.png")
img.file_format = 'PNG'
img.save(filepath=png)
img.filepath = png
img.name = "T_AmberGirl_BaseColor"
img.reload()
nt = mat.node_tree
for n in list(nt.nodes):
    if n.type == 'NORMAL_MAP':
        nt.nodes.remove(n)
bsdf = [n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'][0]
bsdf.inputs["Roughness"].default_value = 0.75
bsdf.inputs["Metallic"].default_value = 0.0
tex = array.array('f', [0.0]) * (img.size[0] * img.size[1] * 4)
img.pixels.foreach_get(tex)
TW, TH = img.size


def tex_rgb(uv):
    x = min(TW - 1, max(0, int(uv.x * TW))); y = min(TH - 1, max(0, int(uv.y * TH)))
    i = (y * TW + x) * 4
    return tex[i], tex[i + 1], tex[i + 2]


me = o.data

# ---------------------------------------------------------------- part labels
bm = bmesh.new(); bm.from_mesh(me)
isl, groups = C.islands(bm)
labels = []
for g in groups:
    cos = [bm.verts[i].co.copy() for i in g]
    lab = C.classify_island(cos)
    cen = sum(cos, Vector()) / len(cos)
    labels.append(lab)
part_of_vert = [labels[isl[i]] for i in range(len(bm.verts))]
print("PARTS", sorted(set(labels)))

uv_layer = bm.loops.layers.uv.active

# head-only BVH for projecting overlay patches onto the face
head_bm = bmesh.new()
hv_map = {}
for v in bm.verts:
    if part_of_vert[v.index] == "HEAD":
        hv_map[v.index] = head_bm.verts.new(v.co)
head_faces = []
for f in bm.faces:
    if part_of_vert[f.verts[0].index] == "HEAD":
        nf = head_bm.faces.new([hv_map[v.index] for v in f.verts])
        head_faces.append(f)
head_bm.faces.ensure_lookup_table()
head_bm.normal_update()
head_bvh = BVHTree.FromBMesh(head_bm)


def face_hit(x, z):
    loc, nor, idx, d = head_bvh.ray_cast(Vector((x, -1.0, z)), Vector((0, 1, 0)))
    return loc, nor, idx


def face_uv(x, z):
    loc, nor, idx = face_hit(x, z)
    f = head_faces[idx]
    # barycentric over the face's triangle fan
    from mathutils.geometry import intersect_point_tri, barycentric_transform
    vs = f.loops
    for t in range(1, len(vs) - 1):
        a, b, c = vs[0], vs[t], vs[t + 1]
        if intersect_point_tri(loc, a.vert.co, b.vert.co, c.vert.co):
            uv = barycentric_transform(loc, a.vert.co, b.vert.co, c.vert.co,
                                       a[uv_layer].uv.to_3d(), b[uv_layer].uv.to_3d(), c[uv_layer].uv.to_3d())
            return uv.to_2d()
    return vs[0][uv_layer].uv.copy()


def lum(c):
    return 0.3 * c[0] + 0.59 * c[1] + 0.11 * c[2]


# ---------------------------------------------------------------- eye / mouth parameters
EYES = {"L": dict(cx=0.1025, cz=0.6335, hw=0.0485, hv=0.0505),
        "R": dict(cx=-0.0975, cz=0.6335, hw=0.0485, hv=0.0505)}
MOUTH = dict(cx=0.0025, cz=0.545)

# skin UV: average-looking skin between the eyes and the cheeks
skin_uv = face_uv(0.0, 0.625)
print("SKIN", tuple(round(c, 3) for c in tex_rgb(skin_uv)))
# per-eye lid skin: median-luminance skin texel on a ring just outside the painted eye
lid_uv = {}
for side, e in EYES.items():
    cands = []
    for deg in range(0, 360, 12):
        a = math.radians(deg)
        x = e["cx"] + 1.18 * e["hw"] * math.cos(a)
        z = e["cz"] + 1.12 * e["hv"] * math.sin(a)
        uv = face_uv(x, z)
        c = tex_rgb(uv)
        # skin only: bright, reddish, not blush-saturated, not hair-pink-dark
        if lum(c) > 0.72 and c[0] - c[2] < 0.2:
            cands.append((lum(c), uv))
    cands.sort(key=lambda t: t[0])
    lid_uv[side] = cands[len(cands) // 4][1] if cands else skin_uv
    print("LIDSKIN", side, len(cands), tuple(round(c, 3) for c in tex_rgb(lid_uv[side])))
# dark line UV: darkest point inside the left pupil
best = None
for dx in range(-8, 9):
    for dz in range(-8, 9):
        uv = face_uv(0.1075 + dx * 0.0015, 0.645 + dz * 0.0015)
        l = lum(tex_rgb(uv))
        if best is None or l < best[0]:
            best = (l, uv)
line_uv = best[1]
print("LINE", tuple(round(c, 3) for c in tex_rgb(line_uv)))
# mouth interior UV: dark red of the heart clip (search texture region)
best = None
for x in range(int(0.84 * TW), int(0.93 * TW), 3):
    for y in range(int(0.01 * TH), int(0.09 * TH), 3):
        i = (y * TW + x) * 4
        r, g, b = tex[i], tex[i + 1], tex[i + 2]
        if r > g * 1.25 and r > b * 1.1 and 0.15 < lum((r, g, b)) < 0.4:
            score = abs(lum((r, g, b)) - 0.27)
            if best is None or score < best[0]:
                best = (score, Vector(((x + 0.5) / TW, (y + 0.5) / TH)))
mouth_uv = best[1]
print("MOUTHIN", tuple(round(c, 3) for c in tex_rgb(mouth_uv)))

# ---------------------------------------------------------------- overlay patch builder
patch_verts = []           # (BMVert, {key: Vector})
deform_layer = bm.verts.layers.deform.verify()


def surf(x, z, off):
    loc, nor, idx = face_hit(x, z)
    if nor.y > 0:
        nor = -nor
    return loc + nor * off


def add_grid(rows, uv, keyfn, restfn):
    """rows: list of lists of (u, t) parameters; keyfn(key, u, t) -> (x, z, off) ; restfn(u, t)->(x,z,off)"""
    grid = []
    for row in rows:
        r = []
        for (u, t) in row:
            x, z, off = restfn(u, t)
            v = bm.verts.new(surf(x, z, off))
            keys = {}
            for k in SHAPE_KEYS:
                res = keyfn(k, u, t)
                if res is not None:
                    keys[k] = surf(*res)
            patch_verts.append((v, keys))
            r.append(v)
        grid.append(r)
    for j in range(len(grid) - 1):
        for i in range(len(grid[j]) - 1):
            f = bm.faces.new([grid[j][i], grid[j][i + 1], grid[j + 1][i + 1], grid[j + 1][i]])
            for l in f.loops:
                l[uv_layer].uv = uv
    return grid


SHAPE_KEYS = ["Blink_L", "Blink_R", "Eyes_Happy", "Eyes_Sleepy", "Mouth_Smile", "Mouth_Open", "Mouth_Happy"]
NCOL, NROW = 14, 4
IN, OUT_LID, OUT_LASH = -0.0006, 0.0011, 0.0017

for side, e in EYES.items():
    cx, cz, hw, hv = e["cx"], e["cz"], e["hw"], e["hv"]
    us = [-1 + 2 * i / NCOL for i in range(NCOL + 1)]
    s = lambda u: math.sqrt(max(0.0, 1 - u * u))
    top = lambda u: cz + hv * s(u)
    bot = lambda u: cz - 0.93 * hv * s(u)
    lines = {
        "blink": lambda u: cz - 0.32 * hv * s(u),                 # gentle smile-curve closed eye
        "happy": lambda u: cz - 0.30 * hv + 0.62 * hv * s(u),     # ^ shape
        "sleepy": lambda u: cz + 0.10 * hv * s(u) + 0.02 * hv,
    }
    blink_key = "Blink_" + side

    def lid_key(edge, which_line_for_key):
        def fn(k, u, t):
            ln = which_line_for_key.get(k)
            if ln is None:
                return None
            x = cx + u * hw
            z = edge(u) + (lines[ln](u) - edge(u)) * t
            return (x, z, OUT_LID)
        return fn

    def lid_rest(edge):
        return lambda u, t: (cx + u * hw, edge(u) - 0.0004 * t * (1 if edge is top else -1), IN)

    rows = [[(u, j / NROW) for u in us] for j in range(NROW + 1)]
    add_grid(rows, lid_uv[side], lid_key(top, {blink_key: "blink", "Eyes_Happy": "happy", "Eyes_Sleepy": "sleepy"}), lid_rest(top))
    add_grid(rows, lid_uv[side], lid_key(bot, {blink_key: "blink", "Eyes_Happy": "happy"}), lid_rest(bot))

    # lash line strip (dark), thicker in the middle, slight flick at the outer corner
    outer = 1 if side == "L" else -1

    def lash_key(k, u, t):
        ln = {blink_key: "blink", "Eyes_Happy": "happy", "Eyes_Sleepy": "sleepy"}.get(k)
        if ln is None:
            return None
        th = 0.0011 + 0.0011 * s(u)
        x = cx + u * hw * 1.04
        z = lines[ln](u) + (t - 0.5) * 2 * th
        if u * outer > 0.85 and ln != "happy":   # little flick
            z += (u * outer - 0.85) * 0.04
        return (x, z, OUT_LASH)

    lash_rows = [[(u, t) for u in us] for t in (0.0, 1.0)]
    add_grid(lash_rows, line_uv, lash_key, lambda u, t: (cx + u * hw, top(u) - 0.0003 * t, IN))

# mouth: skin cover + smile line + open mouth (fan as grid of rings)
mx, mz = MOUTH["cx"], MOUTH["cz"]
cover_us = [-1 + 2 * i / 10 for i in range(11)]


def cover_key(k, u, t):
    if k not in ("Mouth_Smile", "Mouth_Open", "Mouth_Happy"):
        return None
    s_ = math.sqrt(max(0.0, 1 - u * u))
    return (mx + u * 0.019, mz + (t - 0.5) * 2 * 0.0085 * max(s_, 0.35), 0.0009)


add_grid([[(u, t) for u in cover_us] for t in (0.0, 0.5, 1.0)], skin_uv, cover_key,
         lambda u, t: (mx + u * 0.001, mz + (t - 0.5) * 0.0004, IN))


def smile_key(k, u, t):
    if k != "Mouth_Smile":
        return None
    z = mz - 0.0035 + 0.0055 * u * u + (t - 0.5) * 2 * (0.0007 + 0.0004 * (1 - u * u))
    return (mx + u * 0.0115, z, 0.0015)


add_grid([[(u, t) for u in cover_us] for t in (0.0, 1.0)], line_uv, smile_key,
         lambda u, t: (mx + u * 0.001, mz + t * 0.0002, IN))

# open mouth: rings of an ellipse (r = 0.. 1) ??"O" and "D" shapes
NR = 16
angles = [2 * math.pi * i / NR for i in range(NR + 1)]


def open_key(k, a, r):
    c, s_ = math.cos(a), math.sin(a)
    if k == "Mouth_Open":
        return (mx + 0.0078 * r * c, mz - 0.0015 + 0.0085 * r * s_, 0.0016)
    if k == "Mouth_Happy":
        zz = 0.0015 * s_ if s_ > 0 else 0.0095 * s_
        return (mx + 0.0115 * r * c, mz + 0.0025 + r * zz, 0.0016)
    return None


add_grid([[(a, r) for a in angles] for r in (0.0, 0.5, 1.0)], mouth_uv, open_key,
         lambda a, r: (mx + 0.0004 * r * math.cos(a), mz + 0.0004 * r * math.sin(a), IN))

# ---------------------------------------------------------------- bloomers (restored body under the skirt)
brown = None
for xx in (0.0, 0.02, -0.02):
    for zz in (0.24, 0.26, 0.28, 0.3):
        # body is not in head bvh: build a ray cast on full mesh later; sample via object after to_mesh
        pass
bl_center = Vector((0.0, -0.012, 0.200))
bl_rad = Vector((0.148, 0.086, 0.058))      # top at ~0.258 (was 0.275): less exposed when the coat side lifts
res = bmesh.ops.create_uvsphere(bm, u_segments=20, v_segments=12, radius=1.0)
bl_verts = res["verts"]
for v in bl_verts:
    p = v.co.copy()
    # pumpkin-pants: flatten the top a bit, slight split between the legs at the bottom front/back
    z = p.z
    x = p.x * bl_rad.x
    y = p.y * bl_rad.y
    zz = z * bl_rad.z
    if z < -0.3:
        zz += 0.012 * (1 - min(1, abs(p.x) / 0.35)) * (-z - 0.3)  # crotch notch
    v.co = bl_center + Vector((x, y, zz))
bl_faces = list({f for v in bl_verts for f in v.link_faces})
bm.normal_update()
bm.verts.index_update()
patch_verts = [(v.index, keys) for v, keys in patch_verts]
bl_idx = [v.index for v in bl_verts]
bm.to_mesh(me)
nverts_after = len(me.vertices)
bm.free()

# bloomer UV: pick a brown dress texel via ray cast on the original body from the front
deps = bpy.context.evaluated_depsgraph_get()
o.data.update()
cands = []
uvl = me.uv_layers.active.data
me.calc_loop_triangles()
from mathutils.geometry import intersect_point_tri, barycentric_transform
bl_set = set(bl_idx)
for xx in (0.0, 0.015, -0.015, 0.03):
    for zz in (0.22, 0.25, 0.28, 0.31, 0.34):
        ok, loc, nor, fi = o.ray_cast(Vector((xx, -1, zz)), Vector((0, 1, 0)))
        if not ok:
            continue
        p = me.polygons[fi]
        lp = p.loop_indices[0]
        uv = uvl[lp].uv.copy()
        c = tex_rgb(uv)
        if c[0] > c[1] > c[2] and 0.22 < lum(c) < 0.45:
            cands.append((lum(c), uv, (xx, zz)))
cands.sort(key=lambda t: t[0])
bloomer_uv = cands[len(cands) // 2][1] if cands else skin_uv
# Cream instead of dress-brown: when an arm lifts the coat side (cape-like weights) the body interior opens
# and a brown bloomer top read as a dark blob on the coat. Use the coat's own cream texel so it reads as lining.
ok, loc, nor, fi = o.ray_cast(Vector((1.0, 0.02, 0.23)), Vector((-1, 0, 0)))
if ok:
    p = me.polygons[fi]
    cream = uvl[p.loop_indices[0]].uv.copy()
    if lum(tex_rgb(cream)) > 0.6:
        bloomer_uv = cream
print("BLOOMER", cands[len(cands) // 2][2] if cands else None, tuple(round(c, 3) for c in tex_rgb(bloomer_uv)))
for p in me.polygons:
    if all(v in bl_set for v in p.vertices):
        for li in p.loop_indices:
            uvl[li].uv = bloomer_uv

# ---------------------------------------------------------------- vertex groups (PART_*)
vg = {}
def group(name):
    if name not in vg:
        vg[name] = o.vertex_groups.new(name="PART_" + name)
    return vg[name]
by = {}
for i, lab in enumerate(part_of_vert):
    by.setdefault(lab, []).append(i)
for lab, ids in by.items():
    group(lab).add(ids, 1.0, 'REPLACE')
group("BLOOMERS").add(sorted(bl_set), 1.0, 'REPLACE')
pv_ids = [vi for vi, _ in patch_verts]
group("FACEFX").add(pv_ids, 1.0, 'REPLACE')
for side in ("L", "R"):
    pass

# ---------------------------------------------------------------- shape keys
o.shape_key_add(name="Basis", from_mix=False)
for k in SHAPE_KEYS:
    sk = o.shape_key_add(name=k, from_mix=False)
    for vi, keys in patch_verts:
        if k in keys:
            sk.data[vi].co = keys[k]
# combined blink (both eyes) for convenience
sk = o.shape_key_add(name="Blink", from_mix=False)
kb = o.data.shape_keys.key_blocks
for i in range(len(me.vertices)):
    a = kb["Blink_L"].data[i].co - kb["Basis"].data[i].co
    b = kb["Blink_R"].data[i].co - kb["Basis"].data[i].co
    sk.data[i].co = kb["Basis"].data[i].co + a + b
o.data.shape_keys.name = "AmberGirl_Face"
for k in o.data.shape_keys.key_blocks:   # Blender 5.x creates new keys at value 1.0
    k.value = 0.0
    k.slider_min, k.slider_max = 0.0, 1.0

# smooth shading for the patches
for p in me.polygons:
    p.use_smooth = True

# overlay patches: consistent winding (Unity shades back faces dark) + mip-safe colour swatches
import faceswatch as FS
print("FACESWATCH flipped", FS.fix_winding(o))
FS.apply(C.W, o, img, FS.default_colors(o, img))
img.save()

o["parts"] = sorted(by.keys()) + ["BLOOMERS", "FACEFX"]
print("VERTS", len(me.vertices), "FACES", len(me.polygons), "PATCH", len(pv_ids), "BLOOMER", len(bl_set))
os.makedirs(C.BLEND, exist_ok=True)
bpy.ops.file.pack_all() if False else None
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(C.BLEND, "01_retouched.blend"))
