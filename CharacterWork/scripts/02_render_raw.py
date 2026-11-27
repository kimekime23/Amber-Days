import bpy, sys, os
sys.path.insert(0, os.path.dirname(__file__))
import renderlib as rl
bpy.ops.wm.open_mainfile(filepath=os.path.join(rl.W, "blend", "00_imported_raw.blend"))
rl.setup_scene()
paths = []
for i, yaw in enumerate([0, 45, 90, 180, 270]):
    p = os.path.join(rl.R, f"raw_{i}.png"); paths.append(p)
    rl.shot(p, yaw=yaw)
# below view (under skirt)
p = os.path.join(rl.R, "raw_5.png"); paths.append(p)
rl.shot(p, target=(0, 0, 0.3), yaw=0, dist=2.5, height=-1.5, ortho=1.0)
rl.contact_sheet(paths, os.path.join(rl.R, "sheet_raw.png"), 3)
# solid shading to see geometry
rl.setup_scene(color_type="MATERIAL")
bpy.context.scene.display.shading.show_cavity = True
paths = []
for i, yaw in enumerate([0, 90, 180]):
    p = os.path.join(rl.R, f"rawsolid_{i}.png"); paths.append(p)
    rl.shot(p, yaw=yaw)
rl.contact_sheet(paths, os.path.join(rl.R, "sheet_raw_solid.png"), 3)
