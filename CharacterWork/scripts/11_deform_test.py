"""Deformation review: extreme poses rendered from front and side."""
import bpy, os, sys
sys.path.insert(0, os.path.dirname(__file__))
import renderlib as rl, poselib as PL
from mathutils import Vector
blend = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else os.path.join(rl.W, "blend", "02_rigged.blend")
tag = sys.argv[sys.argv.index("--") + 2] if "--" in sys.argv and len(sys.argv) > sys.argv.index("--") + 2 else "a"
bpy.ops.wm.open_mainfile(filepath=blend)
rig = bpy.data.objects["AmberGirl_Rig"]
rig.hide_render = True
rl.setup_scene(color_type="TEXTURE", res=(380, 420))
root = rig.pose.bones["Root"]

POSES = {
    "rest": ({}, 1),
    "arms_down": ({"*:UpperArm": dict(down=55), "*:LowerArm": dict(bend=20)}, 1),
    "arms_fwd": ({"*:UpperArm": dict(fwd=75, down=15), "*:LowerArm": dict(bend=70), "*:Hand": dict(down=10)}, 1),
    "arm_up": ({"L:UpperArm": dict(down=-75), "L:LowerArm": dict(bend=25), "R:UpperArm": dict(down=50)}, 1),
    "sit": ({"*:UpperLeg": dict(fwd=85), "*:LowerLeg": dict(bend=80), "Spine": dict(fwd=-5)}, 0),
    "squat": ({"Hips@loc": (0, 0.02, -0.075), "Spine": dict(fwd=25), "Chest": dict(fwd=10),
               "*:UpperArm": dict(fwd=50, down=30), "*:LowerArm": dict(bend=40)}, 1),
    "kneel": ({"Hips@loc": (0, 0.03, -0.095), "*:UpperLeg": dict(fwd=10), "*:LowerLeg": dict(bend=150),
               "*:Foot": dict(up=-40), "Spine": dict(fwd=10)}, 0),
    "twist": ({"Spine": dict(fwd=15, turn=15), "Chest": dict(turn=15, lean=8), "Neck": dict(turn=15),
               "Head": dict(turn=20, lean=12), "*:UpperArm": dict(down=40)}, 1),
}
paths = []
for name, (spec, ikleg) in POSES.items():
    root["ik_leg_L"] = root["ik_leg_R"] = float(ikleg)
    PL.apply_pose(rig, spec)
    bpy.context.view_layer.update()
    for yaw in (20, 90):
        p = os.path.join(rl.R, f"def_{tag}_{name}_{yaw}.png"); paths.append(p)
        rl.shot(p, target=(0, 0, 0.47), yaw=yaw, dist=3, height=0.6, ortho=1.2)
rl.contact_sheet(paths[:8], os.path.join(rl.R, f"sheet_deform_{tag}_1.png"), 4)
rl.contact_sheet(paths[8:], os.path.join(rl.R, f"sheet_deform_{tag}_2.png"), 4)
