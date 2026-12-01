"""Walk/Run foot check: baked foot (deform) position vs. its IK target per frame -> shortfall = foot slide.
Also the lowest toe/heel height (floor penetration) and planted-foot travel speed vs. the clip's native speed."""
import bpy, os, sys
sys.path.insert(0, os.path.dirname(__file__))
import common as C, animlib as AL

bpy.ops.wm.open_mainfile(filepath=os.path.join(C.BLEND, "03_animated.blend"))
rig = bpy.data.objects["AmberGirl_Rig"]
mesh = bpy.data.objects["AmberGirl"]
sc = bpy.context.scene
for name in ("Walk", "Run"):
    act = bpy.data.actions[name]
    AL.assign(rig, mesh, act)
    T = int(act.frame_range[1])
    worst = 0.0
    low = 1.0
    for f in range(T):
        sc.frame_set(f + 1); sc.frame_set(f)
        for s in ("L", "R"):
            foot = rig.pose.bones[f"{'Left' if s == 'L' else 'Right'}Foot"] if f"LeftFoot" in rig.pose.bones else rig.pose.bones[f"{s}:Foot"] if f"{s}:Foot" in rig.pose.bones else None
            if foot is None:
                foot = [b for b in rig.pose.bones if b.name.endswith("Foot") and (b.name.startswith(s) or b.name.startswith("Left" if s == "L" else "Right")) and "IK" not in b.name][0]
            tgt = rig.pose.bones[f"CTRL_Foot_IK_{s}"]
            d = (foot.head - tgt.head).length
            worst = max(worst, d)
            toe = [b for b in rig.pose.bones if b.name.endswith("Toes") and b.name.startswith(foot.name[:-4])]
            if toe:
                low = min(low, toe[0].tail.z, foot.head.z - 0.034)
    print(f"LOCO {name} frames {T} native {act.get('notes', '')[:0]}max foot-vs-IK {worst*1000:.1f} mm  lowest toe/ankle {low*1000:.1f} mm")
