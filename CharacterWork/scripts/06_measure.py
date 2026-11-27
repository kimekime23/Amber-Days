import bpy, bmesh, os, sys, math
sys.path.insert(0, os.path.dirname(__file__))
import common as C
from mathutils import Vector
bpy.ops.wm.open_mainfile(filepath=os.path.join(C.BLEND, "00_imported_raw.blend"))
o = [x for x in bpy.data.objects if x.type == 'MESH'][0]
C.set_active(o)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
bm = bmesh.new(); bm.from_mesh(o.data)
isl, groups = C.islands(bm)
labels = {}
for gi, g in enumerate(groups):
    cos = [bm.verts[i].co for i in g]
    lab = C.classify_island(cos)
    labels[gi] = lab
    c = sum(cos, Vector()) / len(cos)
    print("LAB", gi, lab, len(g), [round(x, 3) for x in c])
# legs: cross-section radius per height
for lab in ("LEG_L",):
    vs = [bm.verts[i].co for gi, g in enumerate(groups) if labels[gi] == lab for i in g]
    for z0 in [0.0, 0.03, 0.06, 0.09, 0.12, 0.15, 0.18, 0.21, 0.225]:
        S = [v for v in vs if abs(v.z - z0) < 0.012]
        if S:
            print("LEGSEC", z0, "x", round(min(v.x for v in S), 3), round(max(v.x for v in S), 3),
                  "y", round(min(v.y for v in S), 3), round(max(v.y for v in S), 3))
# body (skirt/coat) radial extents per height
vs = [bm.verts[i].co for gi, g in enumerate(groups) if labels[gi] == "BODY" for i in g]
for z0 in [0.13, 0.16, 0.19, 0.22, 0.25, 0.28, 0.31, 0.34, 0.37, 0.40, 0.43, 0.46, 0.49]:
    S = [v for v in vs if abs(v.z - z0) < 0.01]
    if S:
        inner = [v for v in S if abs(v.x) < 0.03]
        print("BODYSEC", z0, "n", len(S), "x", round(min(v.x for v in S), 3), round(max(v.x for v in S), 3),
              "y", round(min(v.y for v in S), 3), round(max(v.y for v in S), 3),
              "front_y_at_x0", round(min((v.y for v in inner), default=0), 3), round(max((v.y for v in inner), default=0), 3))
# cap: horizontal faces inside the skirt
caps = [f for f in bm.faces if isl[f.verts[0].index] in [k for k, v in labels.items() if v == "BODY"] and abs(f.normal.z) > 0.9 and f.calc_center_median().z < 0.3]
if caps:
    zs = [f.calc_center_median().z for f in caps]
    print("CAP faces", len(caps), round(min(zs), 3), round(max(zs), 3))
# hands
for lab in ("HAND_L",):
    vs = [bm.verts[i].co for gi, g in enumerate(groups) if labels[gi] == lab for i in g]
    print("HAND", [round(min(v[i] for v in vs), 3) for i in range(3)], [round(max(v[i] for v in vs), 3) for i in range(3)])
# head bottom / neck
vs = [bm.verts[i].co for gi, g in enumerate(groups) if labels[gi] == "HEAD" for i in g]
S = [v for v in vs if v.z < 0.47]
print("HEADLOW", len(S), [round(min(v[i] for v in S), 3) for i in range(3)], [round(max(v[i] for v in S), 3) for i in range(3)])
# body top opening
vs = [bm.verts[i].co for gi, g in enumerate(groups) if labels[gi] == "BODY" for i in g]
S = [v for v in vs if v.z > 0.47]
print("BODYTOP", len(S), [round(min(v[i] for v in S), 3) for i in range(3)], [round(max(v[i] for v in S), 3) for i in range(3)])
