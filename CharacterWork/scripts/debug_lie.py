import bpy, os, sys
sys.path.insert(0, os.path.dirname(__file__))
import common as C, animlib as AL
bpy.ops.wm.open_mainfile(filepath=os.path.join(C.BLEND, "03_animated.blend"))
rig = bpy.data.objects["AmberGirl_Rig"]; mesh = bpy.data.objects["AmberGirl"]
AL.assign(rig, mesh, bpy.data.actions[sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else "Sleep"])
bpy.context.scene.frame_set(0)
me = mesh.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
parts = {g.index: g.name[5:] for g in mesh.vertex_groups if g.name.startswith("PART_")}
grp = {}
for v in mesh.data.vertices:
    for g in v.groups:
        if g.group in parts and g.weight > 0.5:
            grp.setdefault(parts[g.group], []).append(v.index)
for name in ("HEAD", "BODY", "LEG_L", "BLOOMERS", "HAND_L"):
    ids = grp.get(name, [])
    zs = [me.vertices[i].co.z for i in ids]; ys = [me.vertices[i].co.y for i in ids]
    print("LIE", name, "z", round(min(zs), 3), round(max(zs), 3), "y", round(min(ys), 3), round(max(ys), 3))
