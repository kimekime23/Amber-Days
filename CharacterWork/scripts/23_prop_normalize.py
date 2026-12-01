"""Normalize downloaded Tripo props to the project FBX spec (Handoff/export_fbx/FBX_LIST.md):
one object + one material named after the file, <name>_BaseColor.png / <name>_Normal.png beside it,
real size in metres, origin = bottom centre, front = Blender +Y. The frying pan also gets a 'Grip' empty
(weapon / hand-socket attach point) at the handle."""
import bpy, os, sys, glob, math, json
sys.path.insert(0, os.path.dirname(__file__))
import renderlib as rl
from mathutils import Vector, Matrix

SRC = r"C:\Users\mbc\Downloads"
OUT = os.path.join(rl.W, "export", "Props")
os.makedirs(OUT, exist_ok=True)
# name, source key, uniform scale, rotation about Z (deg) so the front faces +Y
SPEC = [
    ("classic_wooden_bed", "Classic Wooden Bed", 1.30, 180),
    ("wood_logs_stack", "Wood Logs Stack", 0.66, 0),
    ("vintage_kitchen_stove", "Vintage Kitchen Stove", 1.25, 90),
    ("stylized_floral_mug", "Stylized Floral Mug", 0.125, 0),
    ("frying_pan", "Low Poly Frying Pan", 0.30, None),     # None: rotate so the handle points +X
]
report = {}
for name, key, scale, rotz in SPEC:
    path = glob.glob(os.path.join(SRC, f"*Generate 3D-{key}-*.fbx"))[0]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path)
    o = [x for x in bpy.data.objects if x.type == 'MESH'][0]
    for x in list(bpy.data.objects):
        if x is not o:
            bpy.data.objects.remove(x)
    bpy.context.view_layer.objects.active = o; o.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    me = o.data
    if rotz is None:
        # handle tip = farthest vertex from the pan bowl centre in XY; turn it to +X
        c = sum((v.co for v in me.vertices), Vector()) / len(me.vertices)
        tip = max(me.vertices, key=lambda v: (v.co.xy - c.xy).length).co
        rotz = -math.degrees(math.atan2(tip.y - c.y, tip.x - c.x))
    me.transform(Matrix.Rotation(math.radians(rotz), 4, 'Z') @ Matrix.Scale(scale, 4))
    mn = Vector([min(v.co[i] for v in me.vertices) for i in range(3)])
    mx = Vector([max(v.co[i] for v in me.vertices) for i in range(3)])
    me.transform(Matrix.Translation(Vector((-(mn.x + mx.x) / 2, -(mn.y + mx.y) / 2, -mn.z))))
    me.update()
    o.name = name; me.name = name
    mat = me.materials[0]; mat.name = name
    # textures -> PNG beside the FBX (normal map down to 1024 for WebGL)
    for img in list(bpy.data.images):
        kind = "Normal" if "normal" in img.name.lower() else "BaseColor"
        if kind == "Normal" and img.size[0] > 1024:
            img.scale(1024, 1024)
        img.name = f"{name}_{kind}"
        dst = os.path.join(OUT, f"{name}_{kind}.png")
        img.file_format = 'PNG'
        img.save(filepath=dst)
        img.filepath = dst
        if img.packed_file:
            img.unpack(method='REMOVE')
    grip = None
    if name == "frying_pan":
        vs = [v.co.copy() for v in me.vertices]
        bowl = [p for p in vs if p.x < 0.0]
        bc = sum(bowl, Vector()) / len(bowl)
        tipx = max(p.x for p in vs)
        gx = bc.x + 0.72 * (tipx - bc.x)                   # 72% along the handle toward its end
        sect = [p for p in vs if abs(p.x - gx) < 0.012]
        gp = sum(sect, Vector()) / len(sect)
        grip = bpy.data.objects.new("Grip", None)
        grip.empty_display_type = 'ARROWS'; grip.empty_display_size = 0.05
        bpy.context.scene.collection.objects.link(grip)
        # Grip axes (Blender): +Y = toward the pan head along the handle, +Z = pan top (Unity: +Z / +Y)
        hdir = (Vector((bc.x, bc.y, gp.z)) - gp).normalized()
        y = hdir; z = Vector((0, 0, 1)); x = y.cross(z).normalized(); z = x.cross(y).normalized()
        grip.matrix_world = Matrix.Translation(gp) @ Matrix((x, y, z)).transposed().to_4x4()
        grip.parent = o
        grip.matrix_parent_inverse = o.matrix_world.inverted()
    dims = [round(x, 4) for x in o.dimensions]
    for x in bpy.context.view_layer.objects:
        x.select_set(True)
    print("EXPORTING", name, [(x.name, x.type, x.select_get(), x.parent.name if x.parent else None) for x in bpy.context.view_layer.objects])
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, f"{name}.fbx"), use_selection=False,
                             object_types={'MESH', 'EMPTY'}, apply_scale_options='FBX_SCALE_ALL',
                             axis_forward='-Z', axis_up='Y', bake_space_transform=True, add_leaf_bones=False,
                             path_mode='STRIP', embed_textures=False, mesh_smooth_type='FACE', use_custom_props=False)
    report[name] = dict(source=os.path.basename(path), scale=scale, rot_z_deg=round(rotz, 1), size_WxDxH=dims,
                        tris=sum(len(p.vertices) - 2 for p in me.polygons),
                        grip=None if grip is None else [round(c, 4) for c in grip.matrix_world.translation])
    print("NORM", name, json.dumps(report[name]))
json.dump(report, open(os.path.join(OUT, "props_normalized.json"), "w", encoding="utf-8"), indent=1, ensure_ascii=False)
