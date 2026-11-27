"""Review renders of baked clips: contact sheet of N frames per clip (Workbench, textured).
usage: blender -b -P 15_review.py -- Name,Name [--frames 8] [--yaw 35] [--video]"""
import bpy, os, sys, json, math
sys.path.insert(0, os.path.dirname(__file__))
import renderlib as rl, animlib as AL, proxies as PX
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
names = argv[0].split(",") if argv and not argv[0].startswith("--") else None
nfr = int(argv[argv.index("--frames") + 1]) if "--frames" in argv else 6
yaw = float(argv[argv.index("--yaw") + 1]) if "--yaw" in argv else 35
video = "--video" in argv
TZ = float(argv[argv.index("--tz") + 1]) if "--tz" in argv else None
ORTHO = float(argv[argv.index("--ortho") + 1]) if "--ortho" in argv else 1.15
SEAT_PT = Vector((0, 0.16, 0.22))       # review seat: 0.22 m high, 0.16 m behind the stand point
BED_PT = Vector((0, 0.0, 0.24))

bpy.ops.wm.open_mainfile(filepath=os.path.join(rl.W, "blend", "03_animated.blend"))
rig = bpy.data.objects["AmberGirl_Rig"]
mesh = bpy.data.objects["AmberGirl"]
rig.hide_render = True
rl.setup_scene(color_type="TEXTURE", res=(320, 380))
sc = bpy.context.scene
floor = PX.get("Floor", world=True)
acts = [a for a in bpy.data.actions if not a.name.startswith("Face_") and "loop" in a]
if names:
    acts = [a for a in acts if a.name in names]


def curve_val(curve, f):
    pts = sorted(curve)
    if f <= pts[0][0]:
        return pts[0][1]
    for (a, va), (b, vb) in zip(pts, pts[1:]):
        if a <= f <= b:
            t = (f - a) / max(1e-6, b - a)
            t = t * t * (3 - 2 * t)
            return va + (vb - va) * t
    return pts[-1][1]


def setup_clip(act):
    AL.assign(rig, mesh, act)
    for o in list(PX.coll().objects):
        if o.name != "PX_Floor":
            o.hide_render = True
    world = json.loads(act.get("world", "[]"))
    props = json.loads(act.get("props", "[]"))
    rf = act.get("root_frame", "floor")
    base = Vector()
    if rf in ("seat", "seat_blend"):
        base = SEAT_PT
    elif rf == "bed":
        base = BED_PT
    for w in world:
        o = PX.get(w, world=True)
        o.hide_render = False
        o.location = SEAT_PT if w == "Seat" else (BED_PT if w == "Bed" else base.copy())
    return world, props, rf, base


def place(act, f, props, rf, base):
    curves = json.loads(act.get("curves", "{}"))
    if rf == "seat_blend":
        rb = curve_val(curves["RootBlend"], f)
        rig.location = SEAT_PT * rb
    elif rf == "bed_blend":
        rb = curve_val(curves["RootBlend"], f)
        rig.location = BED_PT + Vector((0, -0.25, 0)) * (1 - rb)    # foot-edge sit point -> lying point
    else:
        rig.location = base
    for pname, sock, a, b in props:
        o = PX.get(pname)
        PX.attach(o, rig, sock)
        o.hide_render = not (a <= f <= b)
    sc.frame_set(f)


os.makedirs(os.path.join(rl.R, "clips"), exist_ok=True)
for act in acts:
    world, props, rf, base = setup_clip(act)
    T = int(act.frame_range[1])
    frames = [0] if nfr == 1 else sorted(set(round(i * T / (nfr - 1)) for i in range(nfr)))
    paths = []
    tz = (TZ if TZ is not None else {"floor": 0.42, "seat": 0.26, "seat_blend": 0.30, "bed": 0.14, "bed_blend": 0.2}[rf]) \
        + (base.z if rf != "floor" else 0)
    for view_yaw, h in ((yaw, 0.7), (90, 0.25)):
        for f in frames:
            place(act, f, props, rf, base)
            p = os.path.join(rl.R, "clips", f"{act.name}_{view_yaw}_{f:03d}.png"); paths.append(p)
            rl.shot(p, target=(0, -0.04, tz), yaw=view_yaw, dist=3, height=h, ortho=ORTHO)
    rl.contact_sheet(paths, os.path.join(rl.R, f"clip_{act.name}.png"), len(frames))
    for p in paths:
        os.remove(p)
    print("SHEET", act.name, frames)
