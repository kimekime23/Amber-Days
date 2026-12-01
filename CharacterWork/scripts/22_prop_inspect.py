"""Inspect downloaded prop FBX files: size, origin, orientation, topology, materials/textures + review renders."""
import bpy, bmesh, os, sys, glob, json, math
sys.path.insert(0, os.path.dirname(__file__))
import renderlib as rl
from mathutils import Vector

files = sorted(glob.glob(r"C:\Users\mbc\Downloads\제목 없음-Generate 3D-*.fbx"))
OUT = os.path.join(rl.R, "props"); os.makedirs(OUT, exist_ok=True)
report = {}
for path in files:
    short = os.path.basename(path).split("Generate 3D-")[1].rsplit("-1-", 1)[0].replace(" ", "_")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path)
    objs = [o for o in bpy.data.objects if o.type == 'MESH']
    dg = bpy.context.evaluated_depsgraph_get()
    allpts = []
    rec = {"objects": [], "materials": [], "images": []}
    for o in objs:
        me = o.data
        pts = [o.matrix_world @ v.co for v in me.vertices]
        allpts += pts
        bm = bmesh.new(); bm.from_mesh(me)
        nonman = sum(1 for e in bm.edges if not e.is_manifold)
        boundary = sum(1 for e in bm.edges if e.is_boundary)
        loose = sum(1 for v in bm.verts if not v.link_faces)
        degen = sum(1 for f in bm.faces if f.calc_area() < 1e-10)
        # islands
        seen = set(); nisl = 0
        for v in bm.verts:
            if v.index in seen: continue
            nisl += 1; st = [v]
            while st:
                x = st.pop()
                if x.index in seen: continue
                seen.add(x.index); st.extend(e.other_vert(x) for e in x.link_edges)
        tris = sum(len(f.verts) - 2 for f in bm.faces)
        # inverted normals estimate: faces whose normal points toward object centre
        c = sum((v.co for v in bm.verts), Vector()) / max(1, len(bm.verts))
        inward = sum(1 for f in bm.faces if (f.calc_center_median() - c).dot(f.normal) < 0)
        bm.free()
        rec["objects"].append(dict(name=o.name, parent=o.parent.name if o.parent else None,
            loc=[round(x, 4) for x in o.location], rot_deg=[round(math.degrees(x), 1) for x in o.rotation_euler],
            scale=[round(x, 4) for x in o.scale], verts=len(me.vertices), tris=tris, islands=nisl,
            nonmanifold_edges=nonman, boundary_edges=boundary, loose_verts=loose, degenerate_faces=degen,
            inward_facing_pct=round(100 * inward / max(1, len(me.polygons)), 1),
            uv_layers=[u.name for u in me.uv_layers], vcols=len(me.color_attributes),
            mats=[m.name if m else None for m in me.materials]))
    mn = Vector([min(p[i] for p in allpts) for i in range(3)]); mx = Vector([max(p[i] for p in allpts) for i in range(3)])
    rec["size_m_WxDxH"] = [round(mx.x - mn.x, 4), round(mx.y - mn.y, 4), round(mx.z - mn.z, 4)]
    rec["bbox_min"] = [round(x, 4) for x in mn]; rec["bbox_max"] = [round(x, 4) for x in mx]
    rec["origin_offset_from_bottom_center"] = [round(-(mn.x + mx.x) / 2, 4), round(-(mn.y + mx.y) / 2, 4), round(-mn.z, 4)]
    for m in bpy.data.materials:
        nodes = [(n.type, getattr(n, "image", None) and n.image.name) for n in m.node_tree.nodes] if m.node_tree else []
        rec["materials"].append(dict(name=m.name, nodes=[n for n in nodes if n[0] in ("TEX_IMAGE", "NORMAL_MAP", "BSDF_PRINCIPLED")]))
    for im in bpy.data.images:
        rec["images"].append(dict(name=im.name, size=list(im.size), packed=bool(im.packed_file), path=im.filepath))
    report[short] = rec
    print("PROP", short, json.dumps({k: rec[k] for k in ("size_m_WxDxH", "origin_offset_from_bottom_center")}),
          json.dumps(rec["objects"]), json.dumps(rec["images"]))
    # renders: 4 views + solid
    rl.setup_scene(color_type="TEXTURE", res=(380, 380))
    ctr = (mn + mx) / 2
    size = max(mx - mn)
    paths = []
    for yaw, h in ((0, 0.35), (90, 0.35), (180, 0.35), (35, 1.2)):
        p = os.path.join(OUT, f"{short}_{yaw}.png"); paths.append(p)
        rl.shot(p, target=tuple(ctr), yaw=yaw, dist=3 * size + 1, height=h * size, ortho=size * 1.3)
    rl.setup_scene(color_type="MATERIAL", res=(380, 380))
    bpy.context.scene.display.shading.show_cavity = True
    for yaw in (0, 35):
        p = os.path.join(OUT, f"{short}_solid{yaw}.png"); paths.append(p)
        rl.shot(p, target=tuple(ctr), yaw=yaw, dist=3 * size + 1, height=0.6 * size, ortho=size * 1.3)
    rl.contact_sheet(paths, os.path.join(OUT, f"sheet_{short}.png"), 6)
json.dump(report, open(os.path.join(OUT, "props_report.json"), "w", encoding="utf-8"), indent=1, ensure_ascii=False)
