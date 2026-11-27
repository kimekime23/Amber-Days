import bpy, os, sys
sys.path.insert(0, os.path.dirname(__file__))
import common as C
bpy.ops.wm.open_mainfile(filepath=os.path.join(C.BLEND, "02_rigged.blend"))
o = bpy.data.objects["AmberGirl"]
me = o.data
names = {g.index: g.name for g in o.vertex_groups}
cnt = 0
for v in me.vertices:
    p = v.co
    if 0.18 < p.x < 0.28 and 0.28 < p.z < 0.40 and cnt < 14 and v.index % 3 == 0:
        print("W", v.index, [round(c, 3) for c in p], sorted([(names[g.group], round(g.weight, 2)) for g in v.groups], key=lambda t: -t[1])[:6])
        cnt += 1
