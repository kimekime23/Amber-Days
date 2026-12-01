import bpy, os, sys, array
sys.path.insert(0, os.path.dirname(__file__))
import common as C, renderlib as rl
from mathutils import Vector
bpy.ops.wm.open_mainfile(filepath=os.path.join(C.BLEND, "01_retouched.blend"))
o = bpy.data.objects["AmberGirl"]; me = o.data
img = bpy.data.images["T_AmberGirl_BaseColor"]
W, H = img.size
px = array.array('f', [0.0]) * (W * H * 4); img.pixels.foreach_get(px)
def col(uv):
    x = min(W - 1, max(0, int(uv.x * W))); y = min(H - 1, max(0, int(uv.y * H)))
    i = (y * W + x) * 4
    return px[i], px[i + 1], px[i + 2]
body = o.vertex_groups["PART_BODY"].index
bv = {v.index for v in me.vertices if any(g.group == body and g.weight > 0.5 for g in v.groups)}
uvl = me.uv_layers.active.data
hits = []
for p in me.polygons:
    if not all(v in bv for v in p.vertices):
        continue
    c = p.center
    if abs(c.x) < 0.14 or not (0.15 < c.z < 0.40):
        continue
    uv = sum((uvl[l].uv for l in p.loop_indices), Vector((0, 0))) / p.loop_total
    r, g, b = col(uv)
    lum = 0.3 * r + 0.59 * g + 0.11 * b
    if lum < 0.5 and r > b + 0.06:
        hits.append((p.index, tuple(round(x, 3) for x in c), tuple(round(x, 2) for x in (r, g, b)), tuple(round(x, 3) for x in p.normal)))
print("HITS", len(hits))
for h in hits[:60]:
    print("H", h)
