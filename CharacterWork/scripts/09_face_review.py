import bpy, os, sys, math
sys.path.insert(0, os.path.dirname(__file__))
import renderlib as rl
blend = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else os.path.join(rl.W, "blend", "01_retouched.blend")
bpy.ops.wm.open_mainfile(filepath=blend)
o = bpy.data.objects["AmberGirl"]
rl.setup_scene(color_type="TEXTURE", res=(420, 420))
kb = o.data.shape_keys.key_blocks
names = ["Basis"] + [k.name for k in kb if k.name != "Basis"]
paths = []
for n in names:
    for k in kb:
        k.value = 0.0
    if n != "Basis":
        kb[n].value = 1.0
    p = os.path.join(rl.R, f"face_{n}.png"); paths.append(p)
    rl.shot(p, target=(0.003, 0, 0.615), yaw=0, dist=3, height=0.15, ortho=0.3)
rl.contact_sheet(paths, os.path.join(rl.R, "sheet_face_keys.png"), 3)
print("KEYS", names)
