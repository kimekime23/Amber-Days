import bpy, os, sys
sys.path.insert(0, os.path.dirname(__file__))
import common as C, animlib as AL, poses as PS
bpy.ops.wm.open_mainfile(filepath=os.path.join(C.BLEND, "02_rigged.blend"))
rig = bpy.data.objects["AmberGirl_Rig"]; mesh = bpy.data.objects["AmberGirl"]
name = sys.argv[sys.argv.index("--") + 1]
spec = getattr(PS, name)
AL.bake(AL.Clip("probe", 2, keys=[(0, spec)], secondary=False), rig, mesh)
bpy.context.scene.frame_set(1);
print("IK", rig.pose.bones["Root"]["ik_leg_L"], rig.pose.bones["LeftLowerLeg"].constraints["IK_Leg"].influence)
P = rig.pose.bones
for b in ("Hips", "LeftUpperLeg", "LeftLowerLeg", "LeftFoot", "LeftToes", "LeftHand", "Head"):
    print("POS", b, "head", [round(x, 3) for x in P[b].head], "tail", [round(x, 3) for x in P[b].tail])
# lowest deformed vertex of legs
dg = bpy.context.evaluated_depsgraph_get()
ev = mesh.evaluated_get(dg)
me = ev.to_mesh()
g = {vg.name: vg.index for vg in mesh.vertex_groups}
legs = [v for v in me.vertices]
zs = sorted(v.co.z for v in me.vertices)
print("MINZ", round(zs[0], 4), round(zs[20], 4))
