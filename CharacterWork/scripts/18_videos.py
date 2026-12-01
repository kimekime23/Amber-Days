"""Review videos: one MP4 per clip (loops play twice), 3/4 view with proxies, name/frame stamp.
Then a second pass (--concat) joins them into AmberGirl_AnimationReview.mp4 with the sequencer."""
import bpy, os, sys, json, math
sys.path.insert(0, os.path.dirname(__file__))
import renderlib as rl, animlib as AL, proxies as PX
from mathutils import Vector

VID = os.path.join(rl.W, "export", "ReviewVideos")
os.makedirs(VID, exist_ok=True)
argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


def set_video(sc, path):
    s = sc.render.image_settings
    if hasattr(s, "media_type"):
        s.media_type = 'VIDEO'
    s.file_format = 'FFMPEG'
    ff = sc.render.ffmpeg
    ff.format = 'MPEG4'
    ff.codec = 'H264'
    ff.constant_rate_factor = 'HIGH'
    ff.gopsize = 15
    sc.render.filepath = path


if "--concat" in argv:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.render.fps = 30
    sc.render.resolution_x, sc.render.resolution_y = 640, 640
    sc.sequence_editor_create()
    ed = sc.sequence_editor
    strips = ed.strips if hasattr(ed, "strips") else ed.sequences
    order = json.load(open(os.path.join(rl.W, "export", "Unity", "AmberGirl_animations.json"), encoding="utf-8"))["clips"]
    f = 1
    for c in order:
        p = os.path.join(VID, f"AmberGirl_{c['name']}.mp4")
        if not os.path.exists(p):
            continue
        st = strips.new_movie(c["name"], p, channel=1, frame_start=f)
        f = st.frame_final_end
    sc.frame_start, sc.frame_end = 1, f - 1
    set_video(sc, os.path.join(VID, "AmberGirl_AnimationReview.mp4"))
    bpy.ops.render.render(animation=True)
    print("CONCAT", f - 1, "frames")
    raise SystemExit

names = argv[0].split(",") if argv and not argv[0].startswith("--") else None
bpy.ops.wm.open_mainfile(filepath=os.path.join(rl.W, "blend", "03_animated.blend"))
rig = bpy.data.objects["AmberGirl_Rig"]
mesh = bpy.data.objects["AmberGirl"]
rig.hide_render = True
sc = rl.setup_scene(color_type="TEXTURE", res=(640, 640))
sc.render.fps = 30
sc.render.use_stamp = True
for a in ("use_stamp_date", "use_stamp_time", "use_stamp_render_time", "use_stamp_camera", "use_stamp_lens",
          "use_stamp_scene", "use_stamp_filename", "use_stamp_memory", "use_stamp_hostname", "use_stamp_marker", "use_stamp_sequencer_strip"):
    if hasattr(sc.render, a):
        setattr(sc.render, a, False)
sc.render.use_stamp_frame = True
sc.render.use_stamp_note = True
sc.render.stamp_font_size = 20
PX.get("Floor", world=True)
SEAT_PT = Vector((0, 0.16, 0.22))
BED_PT = Vector((0, 0.0, 0.24))
acts = sorted([a for a in bpy.data.actions if "loop" in a and not a.name.startswith("Face_")], key=lambda a: a.name)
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


cam = rl.get_cam()
for act in acts:
    AL.assign(rig, mesh, act)
    T = int(act.frame_range[1])
    loop = bool(act["loop"])
    world = json.loads(act.get("world", "[]"))
    props = json.loads(act.get("props", "[]"))
    curves = json.loads(act.get("curves", "{}"))
    rf = act.get("root_frame", "floor")
    base = SEAT_PT if rf.startswith("seat") else (BED_PT if rf.startswith("bed") else Vector())
    for o in PX.coll().objects:
        o.animation_data_clear()
        o.hide_render = o.name != "PX_Floor"
    for w in world:
        o = PX.get(w, world=True)
        o.hide_render = False
        o.location = SEAT_PT if w == "Seat" else (BED_PT if w == "Bed" else base.copy())
    prop_objs = []
    for pname, sock, a, b in props:
        o = PX.get(pname)
        PX.attach(o, rig, sock)
        prop_objs.append((o, a, b))
    # keyframe visibility / root offset into a temporary scene animation
    n = T * 2 if loop else T + 10
    for o in [rig] + [p[0] for p in prop_objs]:
        o.animation_data_clear() if o is not rig else None
    for i in range(n + 1):
        f = i % T if loop else min(i, T)
        for o, a, b in prop_objs:
            o.hide_render = not (a <= f <= b)
            o.keyframe_insert("hide_render", frame=i)
    tz = {"floor": 0.40, "seat": 0.26, "seat_blend": 0.30, "bed": 0.14, "bed_blend": 0.2}[rf] + base.z
    yaw = 72 if any(w in ("Fireplace", "Window") for w in world) else 32   # set pieces in front would hide her
    if any(p[0] == "FryingPan" for p in props):
        yaw = -35                                                           # right-hand weapon: film from her right
    rl.aim(cam, (0, -0.08 if yaw > 60 else -0.02, tz), yaw, 3, 0.75, ortho=1.2)
    sc.render.stamp_note_text = f"{act.name}   ({T} f @30fps{' loop' if loop else ''})"
    set_video(sc, os.path.join(VID, f"AmberGirl_{act.name}.mp4"))
    # drive the clip frame with a handler-free approach: render frame by frame into the movie
    sc.frame_start, sc.frame_end = 0, n
    # the action is on the rig; remap time for loops / root offset by baking an object-level offset
    if loop:
        for o in (rig,):
            pass
    # NLA-free time remap: use action repeat via frame offset driver is overkill -> extend with Cycles modifier
    if loop:
        for fc in act.layers[0].strips[0].channelbag(act.slots[0]).fcurves:
            if not any(m.type == 'CYCLES' for m in fc.modifiers):
                fc.modifiers.new('CYCLES')
        fa = bpy.data.actions.get(act.get("face_action", ""))
        if fa:
            for fc in fa.layers[0].strips[0].channelbag(fa.slots[0]).fcurves:
                if not any(m.type == 'CYCLES' for m in fc.modifiers):
                    fc.modifiers.new('CYCLES')
    # root offset for seat/bed transitions
    for i in range(n + 1):
        f = min(i, T)
        if rf == "seat_blend":
            rig.location = SEAT_PT * curve_val(curves["RootBlend"], f)
        elif rf == "bed_blend":
            rig.location = BED_PT + Vector((0, -0.25, 0)) * (1 - curve_val(curves["RootBlend"], f))
        else:
            rig.location = base
        rig.keyframe_insert("location", frame=i)
    bpy.ops.render.render(animation=True)
    # clean temporary object animation (location keys live in the clip action slot otherwise)
    print("VIDEO", act.name, n + 1, "frames")
