"""Winding of the face overlay patches: average face normal Y per UV group in the Blink shape (front = -Y)."""
import bpy, os, sys
sys.path.insert(0, os.path.dirname(__file__))
import renderlib as rl
from collections import defaultdict

bpy.ops.wm.open_mainfile(filepath=os.path.join(rl.W, "blend", "02_rigged.blend"))
o = bpy.data.objects["AmberGirl"]
me = o.data
kb = me.shape_keys.key_blocks
uvl = me.uv_layers.active.data
g = o.vertex_groups["PART_FACEFX"].index
fx = {v.index for v in me.vertices if any(e.group == g for e in v.groups)}
for key in ("Blink", "Eyes_Sleepy", "Mouth_Open"):
    co = kb[key].data
    acc = defaultdict(lambda: [0, 0.0, 0])
    for p in me.polygons:
        if p.vertices[0] not in fx:
            continue
        vs = [co[i].co for i in p.vertices]
        n = (vs[1] - vs[0]).cross(vs[2] - vs[0])
        if n.length < 1e-12:
            continue
        uv = uvl[p.loop_indices[0]].uv
        a = acc[(round(uv.x, 3), round(uv.y, 3))]
        a[0] += 1; a[1] += n.normalized().y; a[2] += 1 if n.y < 0 else 0
    for k, (c, ny, front) in sorted(acc.items()):
        print("WIND", key, k, "faces", c, "avg ny", round(ny / c, 2), "front-facing", front)
# head faces for reference
hi = o.vertex_groups["PART_HEAD"].index
n = sum(1 for p in me.polygons if p.center.y < -0.2 and p.normal.y < 0 and 0.55 < p.center.z < 0.7 and abs(p.center.x) < 0.2)
m = sum(1 for p in me.polygons if p.center.y < -0.2 and 0.55 < p.center.z < 0.7 and abs(p.center.x) < 0.2)
print("HEADREF front", n, "of", m)
