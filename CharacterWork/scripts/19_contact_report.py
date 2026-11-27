"""Contact accuracy: intended IK hand target (clip definition) vs. baked target after reach clamping.
Read-only on 03_animated.blend. Prints the max shortfall per clip/hand (frames where IK arm weight > 0.5)."""
import bpy, os, sys, importlib, json
sys.path.insert(0, os.path.dirname(__file__))
import common as C, animlib as AL
from mathutils import Vector

bpy.ops.wm.open_mainfile(filepath=os.path.join(C.BLEND, "03_animated.blend"))
rig = bpy.data.objects["AmberGirl_Rig"]
out = {}
for m in ["clips_core", "clips_sit", "clips_life", "clips_fire", "clips_cat", "clips_home"]:
    for clip in importlib.import_module(m).CLIPS:
        act = bpy.data.actions.get(clip.name)
        if act is None:
            continue
        frames = AL.sample_keys(clip, rig)
        cb = act.layers[0].strips[0].channelbag(act.slots[0])
        rec = {}
        for s in ("L", "R"):
            key = f"CTRL_Hand_IK_{s}@pos"
            ik = f"IK:ik_arm_{s}"
            fcs = [cb.fcurves.find(f'pose.bones["CTRL_Hand_IK_{s}"].location', index=i) for i in range(3)]
            if any(fc is None for fc in fcs):
                continue
            pb = rig.pose.bones[f"CTRL_Hand_IK_{s}"]
            M3 = pb.bone.matrix_local.to_3x3()
            worst = 0.0
            for f, d in enumerate(frames):
                w = d.get((ik, 0), AL.default_value((ik, 0), rig, clip.defaults))
                if w < 0.5 or (key, 0) not in d:
                    continue
                want = Vector([d[(key, i)] for i in range(3)])
                got = pb.bone.head_local + M3 @ Vector([fc.evaluate(f) for fc in fcs])
                if (want - got).length > worst:
                    worst = (want - got).length
                    rec["at_" + s] = (f, [round(x, 3) for x in want], [round(x, 3) for x in got])
            if worst > 0:
                rec[s] = round(worst * 1000, 1)
        if rec:
            out[clip.name] = rec
for k, v in sorted(out.items()):
    print("CONTACT", k, v)
json.dump(out, open(os.path.join(C.W, "renders", "contact_shortfall_mm.json"), "w"), indent=1)
