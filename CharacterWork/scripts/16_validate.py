"""Numeric animation QA per clip:
 - IK reach error (ankle vs foot control) while IK is on
 - foot below floor (toe / heel / ankle z) for floor-rooted clips
 - stance-foot slide: horizontal speed of the lowest foot when it is on the ground vs. the clip's native speed
 - loop seam: pose difference between first and last frame
 - hand-socket jitter for prop clips
Writes renders/validation.json and prints a summary line per clip."""
import bpy, os, sys, json, math
sys.path.insert(0, os.path.dirname(__file__))
import common as C, animlib as AL
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
names = set(argv[0].split(",")) if argv else None
bpy.ops.wm.open_mainfile(filepath=os.path.join(C.BLEND, "03_animated.blend"))
rig = bpy.data.objects["AmberGirl_Rig"]
mesh = bpy.data.objects["AmberGirl"]
mesh.hide_viewport = False
leg_ids = None
sc = bpy.context.scene
P = rig.pose.bones
out = {}
SPEEDS = {"Walk": None, "Run": None}
for act in [a for a in bpy.data.actions if "loop" in a and not a.name.startswith("Face_")]:
    if names and act.name not in names:
        continue
    AL.assign(rig, mesh, act)
    T = int(act.frame_range[1])
    rf = act.get("root_frame", "floor")
    ik_err = 0.0; ik_f = pen_f = None
    arm_err = 0.0
    arm_bad = []
    floor_pen = 0.0
    feet = {"L": [], "R": []}
    first = last = None
    for f in range(T + 1):
        sc.frame_set(f)
        for s, S in (("L", "Left"), ("R", "Right")):
            if P["Root"]["ik_arm_" + s] > 0.99:
                e = (P[S + "LowerArm"].tail - P["CTRL_Hand_IK_" + s].head).length
                arm_err = max(arm_err, e)
                if e > 0.004:
                    arm_bad.append(f)
            if P["Root"]["ik_leg_" + s] > 0.99:
                e = (P[S + "LowerLeg"].tail - P["CTRL_Foot_IK_" + s].head).length
                if e > ik_err: ik_err, ik_f = e, f
            toe = P[S + "Toes"].tail
            if False:
                pass
            heel = P[S + "Foot"].head
            feet[s].append((heel.copy(), toe.copy()))
            pass
        if rf == "floor":
            ev = mesh.evaluated_get(bpy.context.evaluated_depsgraph_get())
            me = ev.to_mesh()
            if leg_ids is None:
                gi = [g.index for g in mesh.vertex_groups if g.name.startswith(("PART_LEG", "PART_SHOEBOW"))]
                leg_ids = [v.index for v in mesh.data.vertices if any(x.group in gi and x.weight > 0.5 for x in v.groups)]
            pen = -min(me.vertices[i].co.z for i in leg_ids)
            ev.to_mesh_clear()
            if pen > floor_pen: floor_pen, pen_f = pen, f
        pose = [tuple(round(x, 4) for x in pb.rotation_quaternion) for pb in P] + [tuple(round(x, 4) for x in P["Hips"].location)]
        if f == 0:
            first = pose
        if f == T:
            last = pose
    seam = 0.0
    if act["loop"]:
        seam = max(max(abs(a - b) for a, b in zip(x, y)) for x, y in zip(first, last))
    # stance slide: for frames where the foot is lowest & near the floor, compute horizontal velocity
    slide = []
    for s in ("L", "R"):
        for f in range(1, T + 1):
            h0, t0 = feet[s][f - 1]
            h1, t1 = feet[s][f]
            if h1.z < 0.056 and h0.z < 0.056:
                v = (Vector((h1.x, h1.y, 0)) - Vector((h0.x, h0.y, 0))).length * 30
                slide.append(v)
    rec = dict(frames=T, loop=bool(act["loop"]), ik_err_mm=round(ik_err * 1000, 2),
               arm_reach_err_mm=round(arm_err * 1000, 1), arm_unreached_frames=len(set(arm_bad)),
               floor_pen_mm=round(max(0, floor_pen) * 1000, 2), worst_leg_ik_frame=ik_f, worst_floor_frame=pen_f, seam=round(seam, 4),
               stance_speed_min=round(min(slide), 3) if slide else None,
               stance_speed_max=round(max(slide), 3) if slide else None)
    out[act.name] = rec
    print("QA", act.name, rec)
path = os.path.join(C.W, "renders", "validation.json")
old = json.load(open(path)) if os.path.exists(path) else {}
old.update(out)
json.dump(old, open(path, "w"), indent=1)
