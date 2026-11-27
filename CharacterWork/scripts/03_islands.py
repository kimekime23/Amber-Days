import bpy, bmesh, json, os, sys
sys.path.insert(0, os.path.dirname(__file__))
import renderlib as rl
from mathutils import Vector
bpy.ops.wm.open_mainfile(filepath=os.path.join(rl.W, "blend", "00_imported_raw.blend"))
o = [x for x in bpy.data.objects if x.type == 'MESH'][0]
me = o.data
mw = o.matrix_world
bm = bmesh.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table()
isl = [-1] * len(bm.verts)
n = 0
for v in bm.verts:
    if isl[v.index] >= 0: continue
    st = [v]
    while st:
        x = st.pop()
        if isl[x.index] >= 0: continue
        isl[x.index] = n
        st.extend(e.other_vert(x) for e in x.link_edges if isl[e.other_vert(x).index] < 0)
    n += 1
info = []
for i in range(n):
    vs = [mw @ bm.verts[j].co for j in range(len(bm.verts)) if isl[j] == i]
    c = sum(vs, Vector()) / len(vs)
    bnd = sum(1 for e in bm.edges if e.is_boundary and isl[e.verts[0].index] == i)
    info.append(dict(i=i, n=len(vs), c=[round(x, 3) for x in c],
                     mn=[round(min(p[k] for p in vs), 3) for k in range(3)],
                     mx=[round(max(p[k] for p in vs), 3) for k in range(3)], boundary_edges=bnd))
info.sort(key=lambda d: -d["n"])
json.dump(info, open(os.path.join(rl.R, "islands.json"), "w"))
for d in info:
    print("ISL", d)
# edge length stats per height band (density)
import statistics
bands = {}
for e in bm.edges:
    z = (mw @ e.verts[0].co).z
    b = round(z, 1)
    bands.setdefault(b, []).append(e.calc_length())
for b in sorted(bands):
    print("BAND", b, len(bands[b]), round(statistics.median(bands[b]) * 1000, 1), "mm")
