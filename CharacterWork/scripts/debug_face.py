import bpy, os, sys, bmesh
sys.path.insert(0, os.path.dirname(__file__))
import common as C
from mathutils import Vector
from mathutils.bvhtree import BVHTree
bpy.ops.wm.open_mainfile(filepath=os.path.join(C.BLEND, "01_retouched.blend"))
o = bpy.data.objects["AmberGirl"]
me = o.data
g = o.vertex_groups["PART_HEAD"].index
head = set(v.index for v in me.vertices if any(x.group == g for x in v.groups))
fx = o.vertex_groups["PART_FACEFX"].index
fxv = [v.index for v in me.vertices if any(x.group == fx for x in v.groups)]
bm = bmesh.new(); bm.from_mesh(me)
bm.verts.ensure_lookup_table()
kill = [v for v in bm.verts if v.index not in head]
bmesh.ops.delete(bm, geom=kill, context='VERTS')
bvh = BVHTree.FromBMesh(bm)
kb = me.shape_keys.key_blocks["Blink_L"]
n = 0
for i in fxv:
    co = kb.data[i].co
    if (co - me.vertices[i].co).length < 1e-6:
        continue
    loc, nor, idx, d = bvh.find_nearest(co)
    side = (co - loc).dot(nor)
    # ray from front
    hit = bvh.ray_cast(Vector((co.x, -1, co.z)), Vector((0, 1, 0)))
    print("V", i, [round(c, 4) for c in co], "near", round(d * 1000, 2), "mm side", round(side * 1000, 2), "nor", [round(c, 2) for c in nor], "rayhit_y", round(hit[0].y, 4) if hit[0] else None)
    n += 1
    if n > 25:
        break
