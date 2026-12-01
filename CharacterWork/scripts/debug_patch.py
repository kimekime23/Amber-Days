import bpy, os, sys
sys.path.insert(0, os.path.dirname(__file__))
import renderlib as rl, animlib as AL
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.geometry import barycentric_transform
bpy.ops.wm.open_mainfile(filepath=os.path.join(rl.W, "blend", "03_animated.blend"))
rig = bpy.data.objects["AmberGirl_Rig"]; mesh = bpy.data.objects["AmberGirl"]
rl.setup_scene(color_type="TEXTURE", res=(420, 420))
cam = rl.get_cam()
rl.aim(cam, (0.15, 0, 0.33), 120, 3, 0.3, ortho=0.42)
parts = {g.index: g.name for g in mesh.vertex_groups if g.name.startswith("PART_")}
vpart = {}
for v in mesh.data.vertices:
    for g in v.groups:
        if g.group in parts and g.weight > 0.5:
            vpart[v.index] = parts[g.group]
img = bpy.data.images["T_AmberGirl_BaseColor"]
W0, H0 = img.size
px = img.pixels[:]
AL.assign(rig, mesh, bpy.data.actions["Carry"])
bpy.context.scene.frame_set(10)
me = mesh.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
me.calc_loop_triangles()
verts = [v.co.copy() for v in me.vertices]
tris = [tuple(lt.vertices) for lt in me.loop_triangles]
polys = [lt.polygon_index for lt in me.loop_triangles]
uvl = me.uv_layers.active.data
tuv = [[uvl[l].uv.to_3d() for l in lt.loops] for lt in me.loop_triangles]
bvh = BVHTree.FromPolygons(verts, tris)
M = cam.matrix_world; R3 = M.to_3x3()
right, up, fwd = R3 @ Vector((1, 0, 0)), R3 @ Vector((0, 1, 0)), R3 @ Vector((0, 0, -1))
s = cam.data.ortho_scale
seen = {}
for py in range(255, 340, 6):          # image rows from top
    for pxl in range(190, 280, 6):
        y = 420 - py
        o = M.translation + right * ((pxl + 0.5) / 420 - 0.5) * s + up * ((y + 0.5) / 420 - 0.5) * s
        hit = bvh.ray_cast(o, fwd)
        if hit[0] is None:
            continue
        t = hit[2]
        uv = barycentric_transform(hit[0], *[verts[v] for v in tris[t]], *tuv[t])
        x, yy = int(uv.x * W0), int(uv.y * H0)
        i = (yy * W0 + x) * 4
        col = tuple(round(px[i + k], 2) for k in range(3))
        key = polys[t]
        if key not in seen:
            seen[key] = (vpart.get(tris[t][0]), [round(c, 3) for c in hit[0]], col, round(hit[1].dot(-fwd), 2), [round(uv.x, 3), round(uv.y, 3)])
for k, v in seen.items():
    print("P", k, v)
bpy.context.scene.render.filepath = os.path.join(rl.R, "dbg_patch.png")
bpy.ops.render.render(write_still=True)
