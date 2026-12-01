import bpy, os, sys, math
sys.path.insert(0, os.path.dirname(__file__))
import renderlib as rl
bpy.ops.wm.open_mainfile(filepath=os.path.join(rl.W, "blend", "props_classic_wooden_bed.blend"))
bl = bpy.data.objects["Blanket"]
kb = bl.data.shape_keys.key_blocks
print("KEYS", [(k.name, k.value) for k in kb])
rl.setup_scene(color_type="TEXTURE", res=(420, 380))
paths = []
for name, vals in (("made", (0, 0)), ("folded", (1, 0)), ("covered", (0, 1)), ("half", (0.5, 0.5))):
    kb["Folded"].value, kb["Covered"].value = vals
    for yaw, h in ((90, 0.0), (150, 1.2)):
        p = os.path.join(rl.R, "props", f"bedonly_{name}_{yaw}.png"); paths.append(p)
        rl.shot(p, target=(0, 0, 0.35), yaw=yaw, dist=3, height=h, ortho=1.5)
rl.contact_sheet(paths, os.path.join(rl.R, "props", "bedonly.png"), 4)
