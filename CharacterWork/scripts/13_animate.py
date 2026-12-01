"""Stage 3 ??bake all clips. in: blend/02_rigged.blend (or 03 to update)  out: blend/03_animated.blend
usage: blender -b -P 13_animate.py -- [module ...] [--only Name,Name]"""
import bpy, os, sys, time, importlib
sys.path.insert(0, os.path.dirname(__file__))
import common as C
import animlib as AL

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
only = None
if "--only" in argv:
    i = argv.index("--only"); only = set(argv[i + 1].split(",")); argv = argv[:i] + argv[i + 2:]
argv = [a for a in argv if not a.startswith("--")]
mods = argv or ["clips_core", "clips_sit", "clips_life", "clips_fire", "clips_cat", "clips_home", "clips_combat"]
src = os.path.join(C.BLEND, "03_animated.blend")
if not os.path.exists(src) or "--fresh" in sys.argv:
    src = os.path.join(C.BLEND, "02_rigged.blend")
bpy.ops.wm.open_mainfile(filepath=src)
bpy.context.scene.render.fps = AL.FPS
rig = bpy.data.objects["AmberGirl_Rig"]
mesh = bpy.data.objects["AmberGirl"]
mesh.hide_viewport = False
for m in mods:
    mod = importlib.import_module(m)
    for clip in mod.CLIPS:
        if only and clip.name not in only:
            continue
        t = time.time()
        AL.bake(clip, rig, mesh)
        print("BAKED", clip.name, clip.frames, "frames", round(time.time() - t, 1), "s")
# leave the rig in rest-ish state with Idle assigned
if "Idle" in bpy.data.actions:
    AL.assign(rig, mesh, bpy.data.actions["Idle"])
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(C.BLEND, "03_animated.blend"))
print("SAVED 03_animated", len([a for a in bpy.data.actions if not a.name.startswith("Face_")]), "actions")
