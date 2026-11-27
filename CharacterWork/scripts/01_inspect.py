import bpy, bmesh, json, sys, os
from mathutils import Vector
W = r"C:\Users\mbc\Desktop\UnityProjects\Amber Days\CharacterWork"
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=os.path.join(W, "00_original", "cute_girl_3d_model.fbx"))
out = {}
for o in bpy.data.objects:
    d = {"type": o.type, "parent": o.parent.name if o.parent else None,
         "loc": list(o.location), "rot": list(o.rotation_euler), "scale": list(o.scale),
         "dims": list(o.dimensions)}
    if o.type == 'MESH':
        me = o.data
        bm = bmesh.new(); bm.from_mesh(me)
        islands = 0
        seen = set()
        for v in bm.verts:
            if v.index in seen: continue
            islands += 1
            stack = [v]
            while stack:
                x = stack.pop()
                if x.index in seen: continue
                seen.add(x.index)
                for e in x.link_edges:
                    y = e.other_vert(x)
                    if y.index not in seen: stack.append(y)
        nonman = sum(1 for e in bm.edges if not e.is_manifold)
        tris = sum(1 for f in bm.faces if len(f.verts) == 3)
        quads = sum(1 for f in bm.faces if len(f.verts) == 4)
        bm.free()
        ws = [o.matrix_world @ v.co for v in me.vertices]
        d.update(verts=len(me.vertices), faces=len(me.polygons), tris=tris, quads=quads,
                 islands=islands, nonmanifold_edges=nonman,
                 uv=[u.name for u in me.uv_layers], vcols=[c.name for c in me.color_attributes],
                 mats=[m.name if m else None for m in me.materials],
                 shapekeys=[k.name for k in me.shape_keys.key_blocks] if me.shape_keys else [],
                 vgroups=[g.name for g in o.vertex_groups][:20], nvgroups=len(o.vertex_groups),
                 bbox_min=[min(p[i] for p in ws) for i in range(3)],
                 bbox_max=[max(p[i] for p in ws) for i in range(3)])
    if o.type == 'ARMATURE':
        d["bones"] = [b.name for b in o.data.bones]
    out[o.name] = d
out["_materials"] = {}
for m in bpy.data.materials:
    nodes = []
    if m.use_nodes:
        for n in m.node_tree.nodes:
            nodes.append((n.type, n.name, getattr(n, "image", None) and n.image.filepath))
    out["_materials"][m.name] = nodes
out["_images"] = [(i.name, i.filepath, list(i.size)) for i in bpy.data.images]
out["_actions"] = [a.name for a in bpy.data.actions]
json.dump(out, open(os.path.join(W, "renders", "inspect.json"), "w"), indent=1)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(W, "blend", "00_imported_raw.blend"))
