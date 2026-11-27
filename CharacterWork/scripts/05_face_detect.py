"""Detect painted eyes / mouth by rendering an ortho front view (glasses hidden, flat light)
and classifying pixels, then ray-cast onto the head to get 3D points."""
import bpy, bmesh, os, sys, json, math, array
sys.path.insert(0, os.path.dirname(__file__))
import renderlib as rl
from mathutils import Vector
bpy.ops.wm.open_mainfile(filepath=os.path.join(rl.W, "blend", "00_imported_raw.blend"))
o = [x for x in bpy.data.objects if x.type == 'MESH'][0]
bpy.context.view_layer.objects.active = o
o.select_set(True)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
# remove glasses island (thin, y ~ -0.254) in this temp file
bm = bmesh.new(); bm.from_mesh(o.data); bm.verts.ensure_lookup_table()
seen = set(); kill = []
for v in bm.verts:
    if v.index in seen: continue
    st = [v]; isl = []
    while st:
        x = st.pop()
        if x.index in seen: continue
        seen.add(x.index); isl.append(x)
        st.extend(e.other_vert(x) for e in x.link_edges)
    ys = [p.co.y for p in isl]; zs = [p.co.z for p in isl]
    if max(ys) - min(ys) < 0.02 and min(ys) < -0.24 and 0.5 < sum(zs) / len(zs) < 0.75 and len(isl) > 100:
        kill += isl
bmesh.ops.delete(bm, geom=kill, context='VERTS'); bm.to_mesh(o.data); bm.free()
print("FACE removed glasses verts", len(kill))

rl.setup_scene(color_type="TEXTURE", res=(1000, 1000))
sc = bpy.context.scene
sc.display.shading.light = 'FLAT'
cam = rl.get_cam()
X0, X1, Z0, Z1 = -0.25, 0.25, 0.45, 0.95
cam.location = (0, -3, (Z0 + Z1) / 2)
cam.rotation_euler = (math.radians(90), 0, 0)
cam.data.type = 'ORTHO'; cam.data.ortho_scale = X1 - X0
p = os.path.join(rl.R, "face_front_flat.png")
sc.render.filepath = p
bpy.ops.render.render(write_still=True)
img = bpy.data.images.load(p)
W, H = img.size
px = array.array('f', [0.0]) * (W * H * 4); img.pixels.foreach_get(px)

def cls(r, g, b):
    lum = 0.3 * r + 0.59 * g + 0.11 * b
    if g > r + 0.02 and g > b + 0.05: return 1      # iris green
    if lum < 0.33 and r < 0.55: return 2             # dark lash / pupil / mouth
    return 0

deps = bpy.context.evaluated_depsgraph_get()
res = {1: [], 2: []}
for y in range(0, H, 2):
    for x in range(0, W, 2):
        i = (y * W + x) * 4
        k = cls(px[i], px[i + 1], px[i + 2])
        if k:
            wx = X0 + (x + 0.5) / W * (X1 - X0)
            wz = Z0 + (y + 0.5) / H * (Z1 - Z0)
            hit, loc, nor, fi, ob, _ = sc.ray_cast(deps, Vector((wx, -2, wz)), Vector((0, 1, 0)))
            if hit and loc.y < -0.15:
                res[k].append((round(loc.x, 4), round(loc.y, 4), round(loc.z, 4)))
json.dump({"iris": res[1], "dark": res[2]}, open(os.path.join(rl.R, "face_pts.json"), "w"))
for k, name in ((1, "iris"), (2, "dark")):
    for side, s in (("L", 1), ("R", -1)):
        S = [q for q in res[k] if q[0] * s > 0.025 and q[2] > 0.55]
        if S:
            print("FACE", name, side, len(S), [round(min(q[i] for q in S), 3) for i in range(3)],
                  [round(max(q[i] for q in S), 3) for i in range(3)])
S = [q for q in res[2] if abs(q[0]) < 0.03 and q[2] < 0.65]
if S:
    print("FACE mouth", len(S), [round(min(q[i] for q in S), 3) for i in range(3)], [round(max(q[i] for q in S), 3) for i in range(3)])
