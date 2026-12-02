"""Review renders for the pajama outfit: rest (front/side/back) + clip frames.  in: blend/04_pajama.blend
 out: renders/pajama_review.png (contact sheet), renders/pajama_*.png"""
import bpy, os, sys
sys.path.insert(0, os.path.dirname(__file__))
import common as C, animlib as AL, renderlib as RL

bpy.ops.wm.open_mainfile(filepath=os.path.join(C.BLEND, "04_pajama.blend"))
rig = bpy.data.objects["AmberGirl_Rig"]; body = bpy.data.objects["AmberGirl"]
sc = RL.setup_scene(res=(520, 640))
socks = bpy.data.objects["AmberGirl_PajamaSocks"]
slippers = bpy.data.objects["AmberGirl_PajamaSlippers"]
socks.hide_render = True
out = []


def snap(name, yaw=0, target=(0, 0, 0.5), ortho=1.1):
    p = os.path.join(RL.R, f"pajama_{name}.png")
    RL.shot(p, target=target, yaw=yaw, ortho=ortho)
    out.append(p)


rig.animation_data.action = None
for pb in rig.pose.bones:
    pb.matrix_basis.identity() if False else None
    pb.rotation_quaternion = (1, 0, 0, 0); pb.location = (0, 0, 0)
sc.frame_set(0)
snap("rest_front", 0)
snap("rest_side", 90)
snap("rest_back", 180)
CLIPS = [("Walk", 0.25), ("Run", 0.3), ("Sit_Idle", 0.5), ("Wave", 0.5), ("Pick_Up", 0.45), ("Kneel_Idle", 0.5), ("Drink", 0.5), ("Sleep", 0.5)]
for clip, k in CLIPS:
    act = bpy.data.actions.get(clip)
    if act is None:
        print("NO CLIP", clip); continue
    AL.assign(rig, body, act)
    f = int(act.frame_range[0] + (act.frame_range[1] - act.frame_range[0]) * k)
    sc.frame_set(f)
    if clip == "Sleep":
        slippers.hide_render = True; socks.hide_render = False
    snap(clip.lower(), 35, target=(0, 0, 0.45) if clip != "Sleep" else (0, 0, 0.3))
    slippers.hide_render = False; socks.hide_render = True
RL.contact_sheet(out, os.path.join(RL.R, "pajama_review.png"), 4)
print("REVIEW", len(out))
