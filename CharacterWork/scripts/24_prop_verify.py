"""Round-trip check of the normalized props + review sheet (front = camera on +Y looking -Y)."""
import bpy, os, sys, glob, math
sys.path.insert(0, os.path.dirname(__file__))
import renderlib as rl
from mathutils import Vector
OUT = os.path.join(rl.W, "export", "Props")
paths = []
for f in sorted(glob.glob(os.path.join(OUT, "*.fbx"))):
    name = os.path.splitext(os.path.basename(f))[0]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=f)
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    o = meshes[0]
    pts = [o.matrix_world @ v.co for v in o.data.vertices]
    mn = Vector([min(p[i] for p in pts) for i in range(3)]); mx = Vector([max(p[i] for p in pts) for i in range(3)])
    texs = [n.image.name for n in o.data.materials[0].node_tree.nodes if n.type == 'TEX_IMAGE' and n.image]
    grip = bpy.data.objects.get("Grip")
    gtxt = ""
    if grip:
        gw = grip.matrix_world
        gtxt = f" grip={[round(c, 3) for c in gw.translation]} gripY={[round(c, 2) for c in gw.to_3x3().col[1]]} gripZ={[round(c, 2) for c in gw.to_3x3().col[2]]}"
    print("CHK", name, "objs", len(bpy.data.objects), "mat", [m.name for m in o.data.materials], "tex", texs,
          "size WxDxH", [round(mx.x - mn.x, 3), round(mx.y - mn.y, 3), round(mx.z - mn.z, 3)],
          "minZ", round(mn.z, 4), "centerXY", [round((mn.x + mx.x) / 2, 4), round((mn.y + mx.y) / 2, 4)], gtxt)
    rl.setup_scene(color_type="TEXTURE", res=(320, 320))
    size = max(mx - mn); ctr = (mn + mx) / 2
    for yaw in (180, 90, 35):       # 180 = camera on +Y -> sees the +Y (front) side
        p = os.path.join(rl.R, "props", f"v_{name}_{yaw}.png"); paths.append(p)
        rl.shot(p, target=tuple(ctr), yaw=yaw, dist=3 * size + 1, height=0.5 * size, ortho=size * 1.35)
rl.contact_sheet(paths, os.path.join(rl.R, "props", "normalized_props.png"), 3)
