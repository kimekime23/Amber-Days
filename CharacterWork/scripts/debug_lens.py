"""Probe what sits in front of the painted eyes: faces per part group, their texture colour/alpha."""
import bpy, os, sys
sys.path.insert(0, os.path.dirname(__file__))
import renderlib as rl
from collections import defaultdict

bpy.ops.wm.open_mainfile(filepath=os.path.join(rl.W, "blend", "02_rigged.blend"))
o = bpy.data.objects["AmberGirl"]
me = o.data
img = None
for m in me.materials:
    for n in m.node_tree.nodes:
        if n.type == 'TEX_IMAGE' and n.image:
            img = n.image
print("IMG", img.name, img.size[:], "channels", img.channels, "alpha_mode", img.alpha_mode, "depth", img.depth)
W, H = img.size
px = list(img.pixels)


def tex(uv):
    x = min(W - 1, max(0, int(uv.x % 1.0 * W))); y = min(H - 1, max(0, int(uv.y % 1.0 * H)))
    i = (y * W + x) * 4
    return px[i:i + 4]


uvl = me.uv_layers.active.data
gname = {g.index: g.name for g in o.vertex_groups}
part = {}
for v in me.vertices:
    best = max(((gname[g.group], g.weight) for g in v.groups if gname[g.group].startswith("PART_")), key=lambda t: t[1], default=("?", 0))
    part[v.index] = best[0]
# eye region: painted eyes around x +-0.12..0.25? use face_pts.json if present
import json
fp = os.path.join(rl.R, "face_pts.json")
print("FACEPTS", open(fp).read()[:600] if os.path.exists(fp) else None)
stats = defaultdict(lambda: [0, 0.0, [0, 0, 0, 0]])
for p in me.polygons:
    c = p.center
    if not (0.55 < c.z < 0.75 and abs(c.x) < 0.32 and c.y < -0.15):
        continue
    pr = part[p.vertices[0]]
    s = stats[pr]
    s[0] += 1; s[1] += p.area
    col = [0, 0, 0, 0]
    for li in p.loop_indices:
        t = tex(uvl[li].uv)
        col = [a + b for a, b in zip(col, t)]
    col = [x / p.loop_total for x in col]
    s[2] = [a + b for a, b in zip(s[2], col)]
for k, (n, a, col) in sorted(stats.items()):
    print("PART", k, n, round(a, 4), "avgRGBA", [round(x / n, 3) for x in col])
# lowest-alpha faces in the region
low = []
for p in me.polygons:
    c = p.center
    if not (0.5 < c.z < 0.8 and abs(c.x) < 0.35 and c.y < -0.1):
        continue
    a = sum(tex(uvl[li].uv)[3] for li in p.loop_indices) / p.loop_total
    if a < 0.9:
        low.append((part[p.vertices[0]], round(a, 2), tuple(round(x, 3) for x in c)))
print("LOWALPHA", len(low), low[:30])
