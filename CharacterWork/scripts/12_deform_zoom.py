import bpy, os, sys, json
sys.path.insert(0, os.path.dirname(__file__))
import renderlib as rl, poselib as PL
blend = os.path.join(rl.W, "blend", sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else "02_rigged.blend")
tag = sys.argv[sys.argv.index("--") + 2] if "--" in sys.argv and len(sys.argv) > sys.argv.index("--") + 2 else "z"
bpy.ops.wm.open_mainfile(filepath=blend)
rig = bpy.data.objects["AmberGirl_Rig"]
rig.hide_render = True
rl.setup_scene(color_type="TEXTURE", res=(560, 560))
root = rig.pose.bones["Root"]
SHOTS = [
    ("arms_fwd", {"*:UpperArm": dict(fwd=75, down=15), "*:LowerArm": dict(bend=70)}, 1, (0.12, 0, 0.33), 60, 0.1, 0.5),
    ("arms_fwd", {"*:UpperArm": dict(fwd=75, down=15), "*:LowerArm": dict(bend=70)}, 1, (0.0, 0, 0.33), 0, 0.2, 0.55),
    ("arm_up", {"L:UpperArm": dict(down=-75), "L:LowerArm": dict(bend=25)}, 1, (0.12, 0, 0.4), 120, 0.2, 0.5),
    ("arm_up", {"L:UpperArm": dict(down=-75), "L:LowerArm": dict(bend=25)}, 1, (0.1, 0, 0.4), 0, 0.1, 0.5),
    ("arms_down", {"*:UpperArm": dict(down=60), "*:LowerArm": dict(bend=15)}, 1, (0.1, 0, 0.33), 30, 0.1, 0.45),
    ("sit", {"*:UpperLeg": dict(fwd=85), "*:LowerLeg": dict(bend=80)}, 0, (0, 0, 0.17), 70, -0.1, 0.45),
    ("sit", {"*:UpperLeg": dict(fwd=85), "*:LowerLeg": dict(bend=80)}, 0, (0, 0, 0.17), 10, -0.6, 0.45),
    ("kneel", {"Hips@loc": (0, 0.03, -0.095), "*:UpperLeg": dict(fwd=10), "*:LowerLeg": dict(bend=150), "*:Foot": dict(up=-40)}, 0, (0, 0, 0.12), 80, 0.0, 0.45),
]
paths = []
for i, (name, spec, ik, tgt, yaw, h, orth) in enumerate(SHOTS):
    root["ik_leg_L"] = root["ik_leg_R"] = float(ik)
    PL.apply_pose(rig, spec)
    bpy.context.view_layer.update()
    p = os.path.join(rl.R, f"dz_{tag}_{i}.png"); paths.append(p)
    rl.shot(p, target=tgt, yaw=yaw, dist=3, height=h * 3, ortho=orth)
rl.contact_sheet(paths, os.path.join(rl.R, f"sheet_dz_{tag}.png"), 4)
