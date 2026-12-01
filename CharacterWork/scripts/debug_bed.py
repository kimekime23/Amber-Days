import bpy, bmesh, os, sys, array
sys.path.insert(0, os.path.dirname(__file__))
import common as C
from mathutils import Vector
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=os.path.join(C.EXPORT, "Props", "classic_wooden_bed.fbx"))
o = [x for x in bpy.data.objects if x.type == 'MESH'][0]
bpy.context.view_layer.objects.active = o; o.select_set(True)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
me = o.data
img = [n.image for n in me.materials[0].node_tree.nodes if n.type == 'TEX_IMAGE' and "Base" in n.image.name][0]
W, H = img.size; px = array.array('f', [0.0]) * (W * H * 4); img.pixels.foreach_get(px)
uvl = me.uv_layers.active.data
def col(p):
    uv = sum((uvl[l].uv for l in p.loop_indices), Vector((0, 0))) / p.loop_total
    i = (min(H - 1, int(uv.y * H)) * W + min(W - 1, int(uv.x * W))) * 4
    return px[i], px[i + 1], px[i + 2]
bm = bmesh.new(); bm.from_mesh(me)
isl, groups = C.islands(bm)
me.calc_loop_triangles()
for gi, g in sorted(enumerate(groups), key=lambda t: -len(t[1]))[:15]:
    cos = [bm.verts[i].co for i in g]
    faces = [p for p in me.polygons if isl[p.vertices[0]] == gi]
    cs = [col(p) for p in faces]
    avg = [round(sum(c[k] for c in cs) / len(cs), 2) for k in range(3)]
    print("ISL", gi, len(g), "min", [round(min(v[k] for v in cos), 3) for k in range(3)], "max", [round(max(v[k] for v in cos), 3) for k in range(3)], "col", avg)
# height profile of the top surface along Y at x=0
for y in [-0.6, -0.4, -0.2, 0.0, 0.2, 0.4, 0.6]:
    ok, loc, nor, fi = o.ray_cast(Vector((0, y, 2)), Vector((0, 0, -1)))
    print("TOP", y, round(loc.z, 3) if ok else None, col(me.polygons[fi]) if ok else None)
for x in [-0.5, -0.4, -0.3, 0.3, 0.4, 0.5]:
    ok, loc, nor, fi = o.ray_cast(Vector((x, 0.1, 2)), Vector((0, 0, -1)))
    print("SIDE", x, round(loc.z, 3) if ok else None, [round(c, 2) for c in col(me.polygons[fi])] if ok else None)
