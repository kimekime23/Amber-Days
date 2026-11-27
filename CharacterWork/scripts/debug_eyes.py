import bpy, os, sys
sys.path.insert(0, os.path.dirname(__file__))
import renderlib as rl
paths = []
for f in ("01_retouched", "02_rigged"):
    bpy.ops.wm.open_mainfile(filepath=os.path.join(rl.W, "blend", f + ".blend"))
    o = bpy.data.objects["AmberGirl"]
    print("KEYS", f, [(k.name, k.value, k.mute) for k in o.data.shape_keys.key_blocks], o.active_shape_key_index, o.show_only_shape_key)
    rl.setup_scene(color_type="TEXTURE", res=(400, 400))
    for yaw, h in ((20, 0.4), (0, 0.0)):
        p = os.path.join(rl.R, f"dbg_{f}_{yaw}.png"); paths.append(p)
        rl.shot(p, target=(0, 0, 0.62), yaw=yaw, dist=3, height=h, ortho=0.4)
rl.contact_sheet(paths, os.path.join(rl.R, "sheet_dbg_eyes.png"), 4)
