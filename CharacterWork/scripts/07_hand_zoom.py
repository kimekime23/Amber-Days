import bpy, os, sys, math
sys.path.insert(0, os.path.dirname(__file__))
import renderlib as rl
bpy.ops.wm.open_mainfile(filepath=os.path.join(rl.W, "blend", "00_imported_raw.blend"))
rl.setup_scene(color_type="TEXTURE", res=(500, 500))
paths = []
for i, (yaw, h) in enumerate([(0, 0), (90, 0), (0, 2.5), (180, 0)]):
    p = os.path.join(rl.R, f"hand_{i}.png"); paths.append(p)
    rl.shot(p, target=(0.25, 0, 0.33), yaw=yaw, dist=3, height=h, ortho=0.22)
rl.contact_sheet(paths, os.path.join(rl.R, "sheet_hand.png"), 4)
