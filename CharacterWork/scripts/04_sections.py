import bpy, os, sys, math
sys.path.insert(0, os.path.dirname(__file__))
import renderlib as rl
blend = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else os.path.join(rl.W, "blend", "00_imported_raw.blend")
tag = sys.argv[sys.argv.index("--") + 2] if "--" in sys.argv and len(sys.argv) > sys.argv.index("--") + 2 else "raw"
bpy.ops.wm.open_mainfile(filepath=blend)
rl.setup_scene(color_type="TEXTURE", res=(600, 600))
sh = bpy.context.scene.display.shading
sh.show_backface_culling = False
cam = rl.get_cam()
paths = []

def section(name, loc, rot, cut, ortho, center_shift=(0, 0)):
    cam.location = loc
    cam.rotation_euler = rot
    cam.data.type = 'ORTHO'
    cam.data.ortho_scale = ortho
    cam.data.clip_start = cut
    cam.data.clip_end = 100
    cam.data.shift_x, cam.data.shift_y = center_shift
    p = os.path.join(rl.R, f"sec_{tag}_{name}.png")
    bpy.context.scene.render.filepath = p
    bpy.ops.render.render(write_still=True)
    paths.append(p)

r90 = math.radians(90)
# side section at x=0 (camera at +X looking -X)
section("x0", (3, 0, 0.3), (r90, 0, r90), 3.0, 0.7)
# side section at x=+0.06 (through left leg)
section("x06", (3, 0, 0.3), (r90, 0, r90), 2.94, 0.7)
# front section at y=0 (camera at -Y looking +Y)
section("y0", (0, -3, 0.3), (r90, 0, 0), 3.0, 0.7)
# top-down section at z=0.33 (sleeves/hands)
section("z33", (0, 0, 3), (0, 0, 0), 3 - 0.33, 0.7)
# top-down at z=0.2 (inside skirt)
section("z20", (0, 0, 3), (0, 0, 0), 3 - 0.20, 0.7)
# bottom-up view
section("under", (0, 0, -3), (math.radians(180), 0, 0), 0.1, 0.7)
rl.contact_sheet(paths, os.path.join(rl.R, f"sheet_sections_{tag}.png"), 3)
