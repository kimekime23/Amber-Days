"""Find the brown 'sleeve-opening shadow' painted on the coat sides that becomes visible when the arm lifts.
Render poses where it shows, ray-cast brown pixels on the coat back to UV texels, grow the region in texture
space by colour similarity, and save the mask (renders/texfix_mask.json) for 08_retouch to inpaint."""
import bpy, os, sys, json, math, array
import numpy as np
sys.path.insert(0, os.path.dirname(__file__))
import renderlib as rl, animlib as AL
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.geometry import barycentric_transform, intersect_point_tri

bpy.ops.wm.open_mainfile(filepath=os.path.join(rl.W, "blend", "03_animated.blend"))
rig = bpy.data.objects["AmberGirl_Rig"]; mesh = bpy.data.objects["AmberGirl"]
rig.hide_render = True
sc = rl.setup_scene(color_type="TEXTURE", res=(500, 500))
sc.display.shading.light = 'FLAT'
img = bpy.data.images["T_AmberGirl_BaseColor"]
TW, TH = img.size
tex = np.array(img.pixels[:], dtype=np.float32).reshape(TH, TW, 4)[:, :, :3]
body_g = mesh.vertex_groups["PART_BODY"].index
body_v = {v.index for v in mesh.data.vertices if any(g.group == body_g and g.weight > 0.5 for g in v.groups)}
seeds = set()
cam = rl.get_cam()
for clip, f in (("Carry", 10), ("Drink", 30), ("Pour_Drink", 30), ("Pet_Cat", 50), ("Hold_Cat", 20)):
    AL.assign(rig, mesh, bpy.data.actions[clip])
    sc.frame_set(f)
    dg = bpy.context.evaluated_depsgraph_get()
    ev = mesh.evaluated_get(dg)
    me = ev.to_mesh()
    me.calc_loop_triangles()
    verts = [v.co.copy() for v in me.vertices]
    tris = [tuple(lt.vertices) for lt in me.loop_triangles]
    bvh = BVHTree.FromPolygons(verts, tris)
    uvl = me.uv_layers.active.data
    tri_uv = [[uvl[l].uv.to_3d() for l in lt.loops] for lt in me.loop_triangles]
    ev.to_mesh_clear()          # copy everything first: rendering invalidates the evaluated mesh
    for yaw in (110, -110, 70, -70):
        rl.aim(cam, (0, 0, 0.3), yaw, 3, 0.2, ortho=0.6)
        p = os.path.join(rl.R, "texfix_probe.png")
        sc.render.filepath = p
        bpy.ops.render.render(write_still=True)
        im = bpy.data.images.load(p)
        W, H = im.size
        pix = np.array(im.pixels[:], dtype=np.float32).reshape(H, W, 4)
        bpy.data.images.remove(im)
        M = cam.matrix_world
        right, up, fwd = M.to_3x3() @ Vector((1, 0, 0)), M.to_3x3() @ Vector((0, 1, 0)), M.to_3x3() @ Vector((0, 0, -1))
        s = cam.data.ortho_scale
        for y in range(0, H, 2):
            for x in range(0, W, 2):
                r, g, b = pix[y, x, :3]
                lum = 0.3 * r + 0.59 * g + 0.11 * b
                if not (0.18 < lum < 0.5 and r > g + 0.06 and r > b + 0.06):
                    continue
                o = M.translation + right * ((x + 0.5) / W - 0.5) * s + up * ((y + 0.5) / H - 0.5) * s
                hit = bvh.ray_cast(o, fwd)
                if hit[0] is None:
                    continue
                tv = tris[hit[2]]
                if not all(v in body_v for v in tv):
                    continue
                loc = hit[0]
                if abs(loc.x) < 0.17 or loc.z < 0.12:      # coat sides only (front dress stays brown)
                    continue
                cos = [verts[v] for v in tv]
                uvs = tri_uv[hit[2]]
                uv = barycentric_transform(loc, *cos, *uvs)
                seeds.add((min(TW - 1, int(uv.x * TW)), min(TH - 1, int(uv.y * TH))))
                if len(seeds) % 5 == 1:
                    tc = tex[min(TH - 1, int(uv.y * TH)), min(TW - 1, int(uv.x * TW))]
                    print("HIT", clip, yaw, [round(c, 3) for c in loc], "render", [round(float(c), 2) for c in (r, g, b)], "tex", [round(float(c), 2) for c in tc], "facing", round(hit[1].dot(-fwd), 2), "uv", [round(uv.x, 3), round(uv.y, 3)])
    print("SEEDS after", clip, len(seeds))
# grow in texture space by colour similarity to the seed colours
seed_cols = np.array([tex[y, x] for x, y in seeds]) if seeds else np.zeros((0, 3))
mean = seed_cols.mean(axis=0) if len(seed_cols) else None
mask = np.zeros((TH, TW), dtype=bool)
stack = list(seeds)
while stack:
    x, y = stack.pop()
    if x < 0 or y < 0 or x >= TW or y >= TH or mask[y, x]:
        continue
    if np.linalg.norm(tex[y, x] - mean) > 0.16:
        continue
    mask[y, x] = True
    stack += [(x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)]
ys, xs = np.nonzero(mask)
print("MASK texels", len(xs), "seed mean", None if mean is None else [round(float(c), 3) for c in mean],
      "bbox", (int(xs.min()), int(ys.min()), int(xs.max()), int(ys.max())) if len(xs) else None)
json.dump({"size": [TW, TH], "texels": [[int(x), int(y)] for x, y in zip(xs, ys)]}, open(os.path.join(rl.R, "texfix_mask.json"), "w"))
