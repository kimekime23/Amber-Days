"""Side-view contact sheet of Walk / Run frames, plus numeric foot-vs-IK-target shortfall."""
import bpy, os, sys
sys.path.insert(0, os.path.dirname(__file__))
import renderlib as rl, animlib as AL, proxies as PX

bpy.ops.wm.open_mainfile(filepath=os.path.join(rl.W, "blend", "03_animated.blend"))
rig = bpy.data.objects["AmberGirl_Rig"]
mesh = bpy.data.objects["AmberGirl"]
rig.hide_render = True
sc = rl.setup_scene(color_type="TEXTURE", res=(300, 360))
PX.get("Floor", world=True); _bed = PX.get("Bed", world=True); _bed.location = (0, 0, 0)
print("BONES", [b.name for b in rig.pose.bones if "Foot" in b.name or "Toe" in b.name])
for name in ("Bed_Scoot_In", "Bed_Scoot_Out", "Lie_Down", "Wake_Up"):
    act = bpy.data.actions[name]
    AL.assign(rig, mesh, act)
    T = int(act.frame_range[1])
    paths = []
    worst = 0.0
    for f in range(T):
        sc.frame_set(f)
        bpy.context.view_layer.update()
        for s, side in (("L", "Left"), ("R", "Right")):
            ft = rig.pose.bones.get(side + "Foot")
            tg = rig.pose.bones.get("CTRL_Foot_IK_" + s)
            if ft and tg:
                worst = max(worst, (rig.matrix_world @ ft.head - rig.matrix_world @ tg.head).length)
        if f % max(2, T // 8) == 0:
            p = os.path.join(rl.R, f"loco_{name}_{f:02d}.png")
            rl.shot(p, target=(0, 0, 0.32), yaw=60, dist=3, height=0.1, ortho=1.15)
            paths.append(p)
    print(f"LOCO {name} T={T} max foot-vs-IK {worst*1000:.1f} mm")
    rl.contact_sheet(paths, os.path.join(rl.R, f"sheet_loco_{name}.png"), len(paths))

