"""Shared helpers for the Amber Days character pipeline."""
import bpy, bmesh, os
from mathutils import Vector
from mathutils.geometry import intersect_point_tri, barycentric_transform

W = r"C:\Users\mbc\Desktop\UnityProjects\Amber Days\CharacterWork"
BLEND = os.path.join(W, "blend")
EXPORT = os.path.join(W, "export")
B = r"C:\Program Files\Blender Foundation\Blender 5.2\blender.exe"


def islands(bm):
    bm.verts.ensure_lookup_table()
    isl = [-1] * len(bm.verts)
    groups = []
    for v in bm.verts:
        if isl[v.index] >= 0:
            continue
        gid = len(groups)
        st = [v]; g = []
        while st:
            x = st.pop()
            if isl[x.index] >= 0:
                continue
            isl[x.index] = gid; g.append(x.index)
            st.extend(e.other_vert(x) for e in x.link_edges if isl[e.other_vert(x).index] < 0)
        groups.append(g)
    return isl, groups


def classify_island(cos):
    """Return part label for an island given its vertex coordinates (world, Z-up, front -Y)."""
    n = len(cos)
    c = sum(cos, Vector()) / n
    mn = Vector([min(p[i] for p in cos) for i in range(3)])
    mx = Vector([max(p[i] for p in cos) for i in range(3)])
    side = "L" if c.x > 0 else "R"   # character left = +X (faces -Y)
    if n > 1500:
        return "HEAD"
    if n > 1000:
        return "BODY"
    if n > 200 and mx.z < 0.25:
        return "LEG_" + side
    if 100 < n < 140 and 0.28 < c.z < 0.38 and abs(c.x) > 0.18:
        return "HAND_" + side
    if mx.y - mn.y < 0.02 and mn.y < -0.24 and 0.5 < c.z < 0.75:
        return "GLASSES"
    if c.z < 0.1:
        return "SHOEBOW_" + side
    if 0.42 < c.z < 0.5 and abs(c.x) < 0.07:
        return "NECKRIBBON"
    if c.y > 0.05 and 0.45 < c.z < 0.62 and abs(c.x) > 0.2:
        return "TAILRIBBON_" + side
    if c.y > 0.05 and 0.45 < c.z < 0.62 and abs(c.x) > 0.1:
        return "TAILRIBBON_" + side
    if c.x < -0.1 and c.z > 0.65:
        return "HEADBOW"
    return "HEADACC"   # heart clip, pearl clip, wheat clip, hair pearls


def uv_at(obj, me, point, direction, depsgraph=None):
    """Ray-cast in object space and return (hit_co, uv) using barycentric interpolation."""
    ok, loc, nor, fi = obj.ray_cast(point, direction)
    if not ok:
        return None, None
    uvl = me.uv_layers.active.data
    me.calc_loop_triangles()
    for lt in me.loop_triangles:
        if lt.polygon_index != fi:
            continue
        cos = [me.vertices[v].co for v in lt.vertices]
        if intersect_point_tri(loc, *cos) or True:
            uvs = [uvl[l].uv.to_3d() for l in lt.loops]
            uv = barycentric_transform(loc, *cos, *uvs)
            # accept the triangle whose barycentric coords are inside
            from mathutils.geometry import intersect_point_tri as ipt
            if ipt(loc, *cos):
                return loc, uv.to_2d()
    # fallback: first triangle of polygon
    for lt in me.loop_triangles:
        if lt.polygon_index == fi:
            return loc, uvl[lt.loops[0]].uv.copy()
    return loc, None


def sleeve_f(p):
    """0..1 sleeve membership of a BODY point (arm axis = rest shoulder -> wrist of the side the point is on)."""
    sx = 1 if p.x > 0 else -1
    a = Vector((0.085 * sx, -0.002, 0.40))
    b = Vector((0.218 * sx, -0.008, 0.335))
    ab = b - a
    t = (p - a).dot(ab) / ab.length_squared
    r = (p - (a + ab * max(0.0, min(1.0, t)))).length
    sm = lambda e0, e1, x: max(0.0, min(1.0, (x - e0) / (e1 - e0)))
    return sm(0.262, 0.292, p.z) * sm(0.0, 0.25, t) * (1 - sm(0.12, 0.16, r)), t


SLEEVE_SEAM_Z = 0.375     # sleeve stays attached to the coat only above this height (shoulder seam)

# base-mesh parts that make up the everyday outfit (hidden while another outfit, e.g. pajamas, is worn).
# 17_export puts these faces in material slot 1 (M_AmberGirl_Outfit); head / hair / face stay in slot 0.
OUTFIT_PARTS = ("BODY", "HAND_L", "HAND_R", "LEG_L", "LEG_R", "SHOEBOW_L", "SHOEBOW_R", "NECKRIBBON", "BLOOMERS")


def set_active(o):
    for x in bpy.context.view_layer.objects:
        x.select_set(False)
    bpy.context.view_layer.objects.active = o
    o.select_set(True)
