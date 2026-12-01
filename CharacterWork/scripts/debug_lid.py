"""Lid / lash patch UVs: texel colour vs. mip-blurred neighbourhood (what Unity shows at a distance)."""
import bpy, os, sys
sys.path.insert(0, os.path.dirname(__file__))
import renderlib as rl
import numpy as np
from collections import Counter

bpy.ops.wm.open_mainfile(filepath=os.path.join(rl.W, "blend", "02_rigged.blend"))
o = bpy.data.objects["AmberGirl"]
me = o.data
img = [n.image for m in me.materials for n in m.node_tree.nodes if n.type == 'TEX_IMAGE' and n.image][0]
W, H = img.size
px = np.empty(W * H * 4, np.float32); img.pixels.foreach_get(px); px = px.reshape(H, W, 4)[:, :, :3]
g = o.vertex_groups["PART_FACEFX"].index
fx = {v.index for v in me.vertices if any(e.group == g for e in v.groups)}
uvl = me.uv_layers.active.data
cnt = Counter()
for p in me.polygons:
    if p.vertices[0] in fx:
        uv = uvl[p.loop_indices[0]].uv
        cnt[(round(uv.x, 5), round(uv.y, 5))] += 1
for (u, v), n in cnt.most_common():
    x, y = int(u * W), int(v * H)
    row = [f"uv=({u:.4f},{v:.4f}) faces={n} texel={np.round(px[y, x], 3)}"]
    for r in (4, 16, 32, 64):
        win = px[max(0, y - r):y + r, max(0, x - r):x + r].reshape(-1, 3)
        row.append(f"w{2*r}={np.round(win.mean(0), 3)}")
    print("LIDUV", " ".join(row))
