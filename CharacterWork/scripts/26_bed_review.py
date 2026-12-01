"""Review: character (Sleep / Cover_Blanket) in classic_wooden_bed with the blanket shape keys."""
import bpy, os, sys, json, math
sys.path.insert(0, os.path.dirname(__file__))
import renderlib as rl, animlib as AL
from mathutils import Matrix, Vector
argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
clip = argv[0] if argv else "Sleep"
frames = [int(x) for x in argv[1].split(",")] if len(argv) > 1 else [0]
bpy.ops.wm.open_mainfile(filepath=os.path.join(rl.W, "blend", "03_animated.blend"))
rig = bpy.data.objects["AmberGirl_Rig"]; mesh = bpy.data.objects["AmberGirl"]
rig.hide_render = True
before = set(bpy.data.objects)
bpy.ops.import_scene.fbx(filepath=os.path.join(rl.W, "export", "Props", "classic_wooden_bed.fbx"))
new = [o for o in bpy.data.objects if o not in before]
bed = [o for o in new if o.name.startswith("classic_wooden_bed")][0]
bl = [o for o in new if o.name.startswith("Blanket")][0]
lie = [o for o in new if o.name.startswith("LieRoot")][0]
bpy.context.view_layer.update()
print("LIEROOT imported", [round(x, 3) for x in lie.matrix_world.translation], [round(math.degrees(x), 1) for x in lie.matrix_world.to_euler()], "bed", [round(math.degrees(x), 1) for x in bed.matrix_world.to_euler()])
info = json.load(open(os.path.join(rl.W, "export", "Props", "classic_wooden_bed_lie.json")))
L = Vector(info["lie_root"])
# bed space p_b -> character space: Rz(180) (p_b - L)
bed_from_local = bed.matrix_world.copy()
place = Matrix.Rotation(math.pi, 4, "Z") @ Matrix.Translation(-L)
for o in (bed, bl, lie):
    pass
for o in (bed, bl):
    if o.parent is None:
        o.matrix_world = place @ o.matrix_world
bpy.context.view_layer.update()
AL.assign(rig, mesh, bpy.data.actions[clip])
act = bpy.data.actions[clip]
curves = json.loads(act.get("curves", "{}"))
def cv(name, f, default):
    pts = curves.get(name)
    if not pts:
        return default
    pts = sorted(pts)
    if f <= pts[0][0]: return pts[0][1]
    for (a, va), (b, vb) in zip(pts, pts[1:]):
        if a <= f <= b:
            t = (f - a) / max(1e-6, b - a); t = t * t * (3 - 2 * t)
            return va + (vb - va) * t
    return pts[-1][1]
rl.setup_scene(color_type="TEXTURE", res=(420, 380))
kb = bl.data.shape_keys.key_blocks
paths = []
states = [(f, None) for f in frames] if clip != "Sleep" else [(0, (0, 0)), (0, (1, 0)), (0, (0, 1))]
for f, forced in states:
    bpy.context.scene.frame_set(f)
    fold, cover = forced if forced else (cv("BlanketFold", f, 0.0), cv("BlanketCover", f, 0.0))
    kb["Folded"].value = fold; kb["Covered"].value = cover
    mesh.hide_render = forced == (0, 0)
    bl.hide_render = "--noblanket" in argv
    for yaw, h in (((90, 0.0), (160, 1.4)) if "--side" in argv else ((90, 0.6), (160, 1.4))):
        p = os.path.join(rl.R, "props", f"bed_{clip}_{f}_{fold}_{cover}_{yaw}.png"); paths.append(p)
        rl.shot(p, target=(0, 0.25, 0.25), yaw=yaw, dist=3, height=h, ortho=1.45)
rl.contact_sheet(paths, os.path.join(rl.R, "props", f"bed_review_{clip}.png"), 2)
