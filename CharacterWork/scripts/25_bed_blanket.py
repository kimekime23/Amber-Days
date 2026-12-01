"""classic_wooden_bed: split the blanket into its own object with shape keys, add a mattress sheet under it,
and a 'LieRoot' empty where the character's root goes when lying (Sleep / Cover_Blanket clips).

Blanket shape keys:  Folded  - head half folded back over the foot half (bed opened, ready to get in)
                     Covered - draped over the lying character (computed from her Sleep pose)
The character clips drive them through Animator curves BlanketFold / BlanketCover (0..1)."""
import bpy, bmesh, os, sys, glob, math, json
sys.path.insert(0, os.path.dirname(__file__))
import common as C, animlib as AL
from mathutils import Vector, Matrix

OUT = os.path.join(C.EXPORT, "Props")
SCALE, ROTZ = 1.30, 180
PILLOW_Y = -0.30          # blanket starts below the pillow (bed space, headboard at -Y)
FOLD_Y = 0.14             # fold line for the Folded key
SHEET_TOP = 0.372

# ---------------------------------------------------------------- 1. character hull in Sleep pose
bpy.ops.wm.open_mainfile(filepath=os.path.join(C.BLEND, "03_animated.blend"))
rig = bpy.data.objects["AmberGirl_Rig"]; mesh = bpy.data.objects["AmberGirl"]
AL.assign(rig, mesh, bpy.data.actions["Sleep"])
bpy.context.scene.frame_set(0)
ev = mesh.evaluated_get(bpy.context.evaluated_depsgraph_get())
_hg = {g.index for g in mesh.vertex_groups if g.name in ("PART_HEAD", "PART_HEADACC", "PART_GLASSES", "PART_HEADBOW", "PART_FACEFX", "PART_TAILRIBBON_L", "PART_TAILRIBBON_R")}
_head_v = {v.index for v in mesh.data.vertices if any(g.group in _hg and g.weight > 0.5 for g in v.groups)}
_evm = ev.to_mesh()
char_pts = [v.co.copy() for v in _evm.vertices]
body_pts_char = [v.co.copy() for v in _evm.vertices if v.index not in _head_v]
ev.to_mesh_clear()
neck_char = rig.pose.bones["Neck"].head.copy()
head_top_y = max(p.y for p in char_pts)          # character space: head toward +Y when lying
print("CHAR lying extent y", round(min(p.y for p in char_pts), 3), round(head_top_y, 3), "z", round(min(p.z for p in char_pts), 3), round(max(p.z for p in char_pts), 3))

# ---------------------------------------------------------------- 2. bed (same normalization as 23_prop_normalize)
bpy.ops.wm.read_factory_settings(use_empty=True)
src = glob.glob(r"C:\Users\mbc\Downloads\*Generate 3D-Classic Wooden Bed-*.fbx")[0]
bpy.ops.import_scene.fbx(filepath=src)
bed = [x for x in bpy.data.objects if x.type == 'MESH'][0]
for x in list(bpy.data.objects):
    if x is not bed:
        bpy.data.objects.remove(x)
C.set_active(bed)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
me = bed.data
me.transform(Matrix.Rotation(math.radians(ROTZ), 4, 'Z') @ Matrix.Scale(SCALE, 4))
mn = Vector([min(v.co[i] for v in me.vertices) for i in range(3)]); mx = Vector([max(v.co[i] for v in me.vertices) for i in range(3)])
me.transform(Matrix.Translation(Vector((-(mn.x + mx.x) / 2, -(mn.y + mx.y) / 2, -mn.z))))
me.update()
bed.name = me.name = "classic_wooden_bed"
mat = me.materials[0]; mat.name = "classic_wooden_bed"
for img in list(bpy.data.images):
    kind = "Normal" if "normal" in img.name.lower() else "BaseColor"
    if kind == "Normal" and img.size[0] > 1024:
        img.scale(1024, 1024)
    img.name = f"classic_wooden_bed_{kind}"
    dst = os.path.join(OUT, f"classic_wooden_bed_{kind}.png")
    img.file_format = 'PNG'; img.save(filepath=dst); img.filepath = dst

# ---------------------------------------------------------------- 3. select the blanket faces
bm = bmesh.new(); bm.from_mesh(me)
isl, groups = C.islands(bm)
bm.faces.ensure_lookup_table()
uvl = bm.loops.layers.uv.active
blanket = set()
for gi, g in enumerate(groups):
    cos = [bm.verts[i].co for i in g]
    gmn = Vector([min(v[k] for v in cos) for k in range(3)]); gmx = Vector([max(v[k] for v in cos) for k in range(3)])
    top = gmx.z - gmn.z < 0.22 and gmn.z > 0.30 and (gmx.x - gmn.x) > 0.8        # cover over the mattress
    drape = len(g) > 30 and gmn.z < 0.08 and 0.33 < gmx.z < 0.40 and (gmx.x - gmn.x > 0.8 or gmx.y - gmn.y > 0.8)
    if top or drape:
        for f in bm.faces:
            if isl[f.verts[0].index] == gi:
                c = f.calc_center_median()
                if not (top and c.y < PILLOW_Y):       # pillow + the cover under it stay on the bed
                    blanket.add(f)
print("BLANKET faces", len(blanket))
blanket_idx = {f.index for f in blanket}
# sheet texel: median-bright cream of the cover
img = bpy.data.images["classic_wooden_bed_BaseColor"]
W, H = img.size
pix = img.pixels[:]
def lum_at(uv):
    i = (min(H - 1, int(uv.y * H)) * W + min(W - 1, int(uv.x * W))) * 4
    return 0.3 * pix[i] + 0.59 * pix[i + 1] + 0.11 * pix[i + 2]
cands = sorted(((lum_at(l[uvl].uv), l[uvl].uv.copy()) for f in blanket for l in f.loops if f.normal.z > 0.8), key=lambda t: t[0])
sheet_uv = cands[int(len(cands) * 0.8)][1]
edges = [e for e in bm.edges if len(e.link_faces) == 2 and (e.link_faces[0] in blanket) != (e.link_faces[1] in blanket)]
bmesh.ops.split_edges(bm, edges=edges)
# mattress sheet box under the blanket (so the bed is not hollow when the blanket moves)
x0, x1, y0b, y1b, z0, z1 = -0.43, 0.43, -0.56, 0.585, 0.22, SHEET_TOP
res = bmesh.ops.create_cube(bm, size=1.0)
for v in res["verts"]:
    v.co = Vector(((x0 + x1) / 2 + v.co.x * (x1 - x0), (y0b + y1b) / 2 + v.co.y * (y1b - y0b), (z0 + z1) / 2 + v.co.z * (z1 - z0)))
for f in {f for v in res["verts"] for f in v.link_faces}:
    for l in f.loops:
        l[uvl].uv = sheet_uv
    f.smooth = False
bm.to_mesh(me); bm.free()
me.update()
# separate the blanket object
for v in me.vertices: v.select = False
for e in me.edges: e.select = False
for p in me.polygons:
    p.select = p.index in blanket_idx
    if p.select:
        for vi in p.vertices: me.vertices[vi].select = True
C.set_active(bed)
bpy.ops.object.mode_set(mode='EDIT')
bpy.ops.mesh.select_mode(type='FACE')
bpy.ops.mesh.separate(type='SELECTED')
bpy.ops.object.mode_set(mode='OBJECT')
bl = [o for o in bpy.data.objects if o.type == 'MESH' and o is not bed][0]
bl.name = "Blanket"; bl.data.name = "classic_wooden_bed_Blanket"
bl.parent = bed; bl.matrix_parent_inverse = bed.matrix_world.inverted()     # child of the bed in Unity

# ---------------------------------------------------------------- 4. lying root + body height field
LIE_Y = head_top_y - 0.55                      # head top 0.55 m toward the headboard from the bed centre
lie = bpy.data.objects.new("LieRoot", None)
bpy.context.scene.collection.objects.link(lie)
lie.empty_display_type = 'ARROWS'; lie.empty_display_size = 0.15
lie.location = (0.0, LIE_Y, SHEET_TOP); lie.rotation_euler = (0, 0, math.pi)
lie.parent = bed
to_bed = lambda p: Vector((-p.x, LIE_Y - p.y, p.z + SHEET_TOP))
body = [to_bed(p) for p in body_pts_char]
CELL = 0.02
grid = {}
for p in body:
    k = (int(math.floor(p.x / CELL)), int(math.floor(p.y / CELL)))
    grid[k] = max(grid.get(k, -1), p.z)
def hfield(x, y, r=3):
    i, j = int(math.floor(x / CELL)), int(math.floor(y / CELL))
    best = -1.0
    for di in range(-r, r + 1):
        for dj in range(-r, r + 1):
            h = grid.get((i + di, j + dj))
            if h is not None:
                fall = 1 - (di * di + dj * dj) ** 0.5 / (r + 1)
                best = max(best, h - (1 - fall) * 0.05)
    return best
# chest line: where the head ends (neck) in bed space -> turned-down hem of the covering blanket
CHEST_Y = LIE_Y - neck_char.y + 0.03        # just below the chin

# ---------------------------------------------------------------- 5. shape keys
bme = bl.data
bl.shape_key_add(name="Basis", from_mix=False)
k_fold = bl.shape_key_add(name="Folded", from_mix=False)
k_cov = bl.shape_key_add(name="Covered", from_mix=False)
TOP = 0.39
Y0, Y1 = min(v.co.y for v in bme.vertices), max(v.co.y for v in bme.vertices)
for v in bme.vertices:
    p = v.co.copy()
    t = (p.y - Y0) / (Y1 - Y0)                       # 0 at the head end .. 1 at the foot
    top = p.z > 0.33
    # Folded: gathered toward the foot (accordion), head end piled a little higher
    fy = 0.36 + (Y1 - 0.36) * t
    fz = p.z + (0.05 * (1 - t) + 0.012 * math.sin(t * math.pi * 6)) * (1.0 if top else 0.6)
    k_fold.data[v.index].co = Vector((p.x, fy, fz))
    # Covered: spread from the chest line to the foot and lifted over the body (head excluded)
    cy = CHEST_Y + (Y1 - CHEST_Y) * t
    xc = max(-0.42, min(0.42, p.x)); yc = max(-0.55, min(0.57, cy))
    lift = max(0.0, hfield(xc, yc) + 0.02 - TOP)
    lift = min(lift, 0.30)
    k_cov.data[v.index].co = Vector((p.x, cy, p.z + lift))
for k in bl.data.shape_keys.key_blocks:
    k.value = 0.0
# smooth the Covered key a little (neighbour average on the lifted region)
nb = {i: [] for i in range(len(bme.vertices))}
for e in bme.edges:
    a, b = e.vertices; nb[a].append(b); nb[b].append(a)
for it in range(3):
    cur = [k_cov.data[i].co.copy() for i in range(len(bme.vertices))]
    for i, ns in nb.items():
        if ns:
            avg = sum((cur[j] for j in ns), Vector()) / len(ns)
            k_cov.data[i].co = cur[i].lerp(avg, 0.35)

print("BED lie_root", [round(c, 3) for c in lie.location], "chest_y", round(CHEST_Y, 3), "blanket verts", len(bme.vertices))
# ---------------------------------------------------------------- 6. export
# Built around the 1 m character (bed 1.30 m, lying pose, blanket height field). In Unity the character is scaled to its
# play height (PlayerController.characterHeight, default 1.48 = the prototype the house was built for), so the whole bed
# (LieRoot, blanket shape keys) is exported at the same scale -> bed ~1.92 m, mattress top ~0.55 m.
EXPORT_SCALE = 1.48
# bake the scale into the data (FBX global_scale ends up as a root-node scale that the furniture swapper would lose)
_roots = [o for o in bpy.context.scene.objects if o.parent is None]
for o in _roots:
    o.scale = o.scale * EXPORT_SCALE
    o.location = o.location * EXPORT_SCALE
bpy.context.view_layer.update()
bpy.ops.object.select_all(action='SELECT')
bpy.context.view_layer.objects.active = _roots[0]
bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, "classic_wooden_bed.fbx"), use_selection=False,
                         object_types={'MESH', 'EMPTY'}, apply_scale_options='FBX_SCALE_ALL',
                         axis_forward='-Z', axis_up='Y', bake_space_transform=True, add_leaf_bones=False,
                         path_mode='STRIP', embed_textures=False, mesh_smooth_type='FACE', use_custom_props=False)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(C.BLEND, "props_classic_wooden_bed.blend"))
json.dump({"export_scale": EXPORT_SCALE, "lie_root": list(lie.location), "lie_root_rot_z_deg": 180, "sheet_top": SHEET_TOP, "fold_y": FOLD_Y, "chest_y": CHEST_Y},
          open(os.path.join(OUT, "classic_wooden_bed_lie.json"), "w"), indent=1)