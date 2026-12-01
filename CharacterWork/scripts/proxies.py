"""Review-only proxy props / set pieces (never exported with the character)."""
import bpy, bmesh, math, json
from mathutils import Vector, Matrix

COLORS = {"wood": (0.45, 0.27, 0.14, 1), "cream": (0.93, 0.88, 0.76, 1), "food": (0.85, 0.45, 0.15, 1),
          "cat": (0.85, 0.62, 0.38, 1), "dark": (0.25, 0.18, 0.15, 1), "metal": (0.55, 0.45, 0.35, 1),
          "red": (0.75, 0.2, 0.2, 1), "paper": (0.97, 0.95, 0.88, 1), "fire": (1.0, 0.55, 0.1, 1),
          "stone": (0.55, 0.52, 0.5, 1), "green": (0.45, 0.55, 0.3, 1), "pink": (0.95, 0.6, 0.7, 1)}


def mat(name):
    m = bpy.data.materials.get("PX_" + name)
    if m is None:
        m = bpy.data.materials.new("PX_" + name)
        m.diffuse_color = COLORS[name]
        m.use_nodes = True
        m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = COLORS[name]
    return m


def coll():
    c = bpy.data.collections.get("ReviewProxies")
    if c is None:
        c = bpy.data.collections.new("ReviewProxies")
        bpy.context.scene.collection.children.link(c)
    return c


def _obj(name, parts):
    """parts: list of (kind, matname, matrix, size)"""
    me = bpy.data.meshes.new("PXM_" + name)
    bm = bmesh.new()
    mats = []
    for kind, mn, mtx, size in parts:
        if mn not in mats:
            mats.append(mn)
        mi = mats.index(mn)
        if kind == "cyl":
            r = bmesh.ops.create_cone(bm, cap_ends=True, segments=14, radius1=size[0], radius2=size[0], depth=size[1])
        elif kind == "box":
            r = bmesh.ops.create_cube(bm, size=1.0)
            bmesh.ops.scale(bm, vec=size, verts=r["verts"])
        else:
            r = bmesh.ops.create_uvsphere(bm, u_segments=14, v_segments=8, radius=1.0)
            bmesh.ops.scale(bm, vec=size, verts=r["verts"])
        bmesh.ops.transform(bm, matrix=mtx, verts=r["verts"])
        for f in {f for v in r["verts"] for f in v.link_faces}:
            f.material_index = mi
            f.smooth = True
    bm.to_mesh(me); bm.free()
    for mn in mats:
        me.materials.append(mat(mn))
    o = bpy.data.objects.new("PX_" + name, me)
    coll().objects.link(o)
    return o


T = Matrix.Translation
R = lambda deg, ax: Matrix.Rotation(math.radians(deg), 4, ax)

# geometry in socket space: +Y forward, +Z up, origin = grip point
DEFS = {
    "Mug": [("cyl", "cream", T((0, 0.012, 0.004)), (0.021, 0.045)), ("cyl", "cream", T((0.0, 0.035, 0.004)) @ R(90, 'Y'), (0.008, 0.012))],
    "Kettle": [("sph", "metal", T((0, 0.03, 0.0)), (0.045, 0.045, 0.038)), ("cyl", "metal", T((0, 0.08, 0.01)) @ R(60, 'X'), (0.008, 0.05)),
               ("cyl", "dark", T((0, 0.01, 0.045)) @ R(90, 'Y'), (0.006, 0.05))],
    "BookClosed": [("box", "red", T((0, 0.03, 0.0)), (0.075, 0.06, 0.018))],
    "BookOpen": [("box", "paper", T((0.0, 0.035, 0.012)) @ R(-8, 'Y'), (0.13, 0.085, 0.006)), ("box", "red", T((0.0, 0.035, 0.008)), (0.135, 0.09, 0.004))],
    "Log": [("cyl", "wood", R(90, 'Y'), (0.028, 0.17))],
    "LogPair": [("cyl", "wood", T((0, 0, 0.02)) @ R(90, 'Y'), (0.026, 0.17)), ("cyl", "wood", T((0, 0.0, -0.02)) @ R(90, 'Y'), (0.026, 0.16))],
    "Skewer": [("cyl", "wood", T((0, 0.09, 0.02)) @ R(-80, 'X'), (0.003, 0.2)), ("sph", "food", T((0, 0.165, 0.035)), (0.022, 0.022, 0.026))],
    "Match": [("cyl", "wood", T((0, 0.02, 0.0)) @ R(-90, 'X'), (0.002, 0.04)), ("sph", "red", T((0, 0.04, 0.0)), (0.004, 0.005, 0.004))],
    "Treat": [("sph", "food", T((0, 0.012, 0.004)), (0.012, 0.012, 0.009))],
    "Cookie": [("cyl", "food", T((0, 0.02, 0.0)) @ R(90, 'X'), (0.025, 0.008))],
    "Wand": [("cyl", "wood", T((0, 0.08, 0.02)) @ R(-80, 'X'), (0.003, 0.16)), ("sph", "pink", T((0, 0.16, 0.035)), (0.015, 0.025, 0.015))],
    "Pen": [("cyl", "dark", T((0, 0.012, 0.012)) @ R(-30, 'X'), (0.003, 0.06))],
    "CatHeld": [("sph", "cat", T((0, 0.03, -0.02)), (0.09, 0.07, 0.06)), ("sph", "cat", T((0.06, 0.03, 0.05)), (0.05, 0.05, 0.045)),
                ("sph", "cat", T((0.08, 0.03, 0.095)), (0.012, 0.012, 0.02)), ("sph", "cat", T((0.04, 0.03, 0.095)), (0.012, 0.012, 0.02))],
}
# world set pieces (character root at origin facing -Y)
WORLD = {
    # cat sitting at the character's right-front, facing her (head ~0.19 m right, 0.08 m ahead, 0.15 m high)
    "Cat": [("sph", "cat", T((-0.25, -0.08, 0.065)), (0.085, 0.06, 0.07)), ("sph", "cat", T((-0.195, -0.08, 0.145)), (0.048, 0.052, 0.046)),
            ("sph", "cat", T((-0.19, -0.055, 0.19)), (0.012, 0.012, 0.02)), ("sph", "cat", T((-0.19, -0.105, 0.19)), (0.012, 0.012, 0.02)),
            ("cyl", "cat", T((-0.34, -0.06, 0.03)) @ R(90, 'Y'), (0.012, 0.12))],
    "Seat": [("box", "wood", T((0, 0.075, -0.13)), (0.3, 0.3, 0.26))],     # front edge 0.075 m ahead of the root
    "Bed": [("box", "cream", T((0, 0.1, -0.12)), (0.42, 0.85, 0.24)), ("box", "pink", T((0, 0.42, 0.03)), (0.2, 0.12, 0.05))],
    "Fireplace": [("box", "stone", T((0, -0.62, 0.25)), (0.6, 0.2, 0.5)), ("box", "dark", T((0, -0.515, 0.12)), (0.36, 0.02, 0.22)),
                  ("sph", "fire", T((0, -0.57, 0.06)), (0.07, 0.05, 0.06))],      # front face 0.5 m ahead (head clearance)
    "Window": [("box", "wood", T((0, -0.315, 0.22)), (0.6, 0.31, 0.44)), ("box", "paper", T((0, -0.48, 0.75)), (0.5, 0.02, 0.6))],   # sill front 0.16, pane 0.47
    "Desk": [("box", "wood", T((0, -0.275, 0.20)), (0.5, 0.25, 0.03))],   # top 0.215 above the seat, front edge 0.15 ahead
    "Table": [("box", "wood", T((0, -0.25, 0.27)), (0.45, 0.25, 0.03)), ("cyl", "cream", T((0.03, -0.24, 0.305)), (0.022, 0.045))],
    "LogPile": [("box", "wood", T((0, -0.25, 0.07)), (0.2, 0.14, 0.14)), ("cyl", "wood", T((0, -0.22, 0.165)) @ R(90, 'Y'), (0.026, 0.16))],
    "Floor": [("box", "wood", T((0, 0, -0.005)), (1.6, 1.6, 0.01))],
}


def _frying_pan():
    """Real frying_pan.fbx with its mesh re-expressed in Grip space (origin = Grip)."""
    import os
    path = os.path.join(os.path.dirname(os.path.dirname(__file__)), "export", "Props", "frying_pan.fbx")
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    pan = [o for o in new if o.type == 'MESH'][0]
    grip = [o for o in new if o.name.startswith("Grip")][0]
    bpy.context.view_layer.update()
    me = pan.data.copy()
    me.transform(grip.matrix_world.inverted() @ pan.matrix_world)
    o = bpy.data.objects.new("PX_FryingPan", me)
    coll().objects.link(o)
    for x in new:
        bpy.data.objects.remove(x)
    return o


def get(name, world=False):
    o = bpy.data.objects.get("PX_" + name)
    if o:
        return o
    if name == "FryingPan":
        return _frying_pan()
    return _obj(name, (WORLD if world else DEFS)[name])


def attach(o, rig, bone):
    for c in list(o.constraints):
        o.constraints.remove(c)
    c = o.constraints.new('COPY_TRANSFORMS')
    c.target, c.subtarget = rig, bone
