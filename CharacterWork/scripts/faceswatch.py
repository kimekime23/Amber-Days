"""Mip-safe colour swatches for the face overlay patches (eyelids, lash lines, mouth).

The overlay patches used to point their UVs at a single texel picked next to the painted eye / pupil.
At a distance Unity samples a smaller mip, so the neighbouring eye outline bled in: closed lids turned
grey and the lash lines went pale. This paints solid swatches into unused texture space and points
each patch colour group at the centre of its own swatch.

The swatch layout is stored in renders/face_swatches.json the first time it runs, so later runs
(01/02/03 blends, re-running 08_retouch) reuse the same location.
"""
import os, json, math
import numpy as np
from mathutils import Vector

SW = 40          # swatch size in texels (mip-safe down to ~1/32)


def _layout_path(W):
    return os.path.join(W, "renders", "face_swatches.json")


def _coverage(me, uvl, skip, n):
    """n x n occupancy grid of every non-skipped face's UV triangle."""
    occ = np.zeros((n, n), bool)
    for p in me.polygons:
        if p.vertices[0] in skip:
            continue
        uv = [uvl[li].uv for li in p.loop_indices]
        xs = [min(n - 1, max(0, int(u.x % 1.0 * n))) for u in uv]
        ys = [min(n - 1, max(0, int(u.y % 1.0 * n))) for u in uv]
        occ[min(ys):max(ys) + 1, min(xs):max(xs) + 1] = True
    return occ


def _find_free(occ, k, count, avoid=()):
    """`count` free k x k cell blocks (with a 1-cell border), scanning from the texture corners."""
    n = occ.shape[0]
    grown = occ.copy()
    grown[1:, :] |= occ[:-1, :]; grown[:-1, :] |= occ[1:, :]
    grown[:, 1:] |= grown[:, :-1].copy(); grown[:, :-1] |= grown[:, 1:].copy()
    out = []
    used = np.zeros_like(occ)
    for y in range(0, n - k):
        for x in range(0, n - k):
            if not grown[y:y + k, x:x + k].any() and not used[max(0, y - 1):y + k + 1, max(0, x - 1):x + k + 1].any():
                out.append((x, y))
                used[y:y + k, x:x + k] = True
                if len(out) == count:
                    return out
    raise RuntimeError("no free texture space for face swatches")


EYES = {"L": (0.1025, 0.6335, 0.0485, 0.0505), "R": (-0.0975, 0.6335, 0.0485, 0.0505)}   # cx, cz, hw, hv (08_retouch)


def default_colors(o, img):
    """Swatch colours: lids = median skin on a ring around the eye (upper half, no blush / lashes),
    dark lines / mouth interior = their original texel, slightly deepened; other skin covers = their texel."""
    me = o.data
    uvl = me.uv_layers.active.data
    TW, TH = img.size
    px = np.empty(TW * TH * 4, np.float32)
    img.pixels.foreach_get(px)
    px = px.reshape(TH, TW, 4)[:, :, :3]

    def tex(uv):
        return px[min(TH - 1, max(0, int(uv.y % 1.0 * TH))), min(TW - 1, max(0, int(uv.x % 1.0 * TW)))]

    lum = lambda c: 0.3 * c[0] + 0.59 * c[1] + 0.11 * c[2]
    hi = o.vertex_groups["PART_HEAD"].index
    head = {v.index for v in me.vertices if any(e.group == hi and e.weight > 0.5 for e in v.groups)}
    ring = []
    for p in me.polygons:
        if p.vertices[0] not in head or p.normal.y > -0.3:
            continue
        c = p.center
        for cx, cz, hw, hv in EYES.values():
            r = math.hypot((c.x - cx) / hw, (c.z - cz) / hv)
            if 1.15 < r < 1.7 and c.z > cz - 0.2 * hv:
                for li in p.loop_indices:
                    t = tex(uvl[li].uv)
                    if lum(t) > 0.72 and t[0] - t[2] < 0.22 and not (t[1] > t[0]):
                        ring.append(t)
    lid = np.median(np.array(ring), 0) if ring else None
    print("FACESWATCH lid skin", len(ring), None if lid is None else np.round(lid, 3))

    def colors(groups):
        out = {}
        for key, polys in groups.items():
            t = tex(Vector(key))
            if lum(t) > 0.6:
                out[key] = lid if (lid is not None and len(polys) >= 60) else t     # eyelids are the big skin groups
            else:
                out[key] = t * 0.85                                                  # crisp dark line / mouth
        return out
    return colors


def fix_winding(o):
    """Overlay patch grids were built row by row from the lid edge toward the closing line, so the lower lid
    (and the open-mouth rings) came out wound backwards. Blender lights back faces, Unity URP (Cull Off) shades
    them dark -> grey closed eyes. Flip every FACEFX face whose normal, in the shape where it is largest, faces
    away from the viewer (front = -Y)."""
    import bmesh
    me = o.data
    kb = me.shape_keys.key_blocks
    gi = o.vertex_groups["PART_FACEFX"].index
    fx = {v.index for v in me.vertices if any(e.group == gi for e in v.groups)}
    flip = []
    for p in me.polygons:
        if p.vertices[0] not in fx:
            continue
        best = None
        for k in kb:
            vs = [k.data[i].co for i in p.vertices]
            n = (vs[1] - vs[0]).cross(vs[2] - vs[0]) + (vs[2] - vs[0]).cross(vs[3] - vs[0]) if len(vs) > 3 else (vs[1] - vs[0]).cross(vs[2] - vs[0])
            if best is None or n.length > best.length:
                best = n
        if best.y > 0:
            flip.append(p.index)
    if flip:
        bm = bmesh.new()
        bm.from_mesh(me)
        bm.faces.ensure_lookup_table()
        bmesh.ops.reverse_faces(bm, faces=[bm.faces[i] for i in flip])
        bm.to_mesh(me)
        bm.free()
        me.update()
    return len(flip)


def apply(W, o, img, colors_fn, paint=True):
    """colors_fn(groups) -> {group_uv_key: (r,g,b)}. groups = {uv_key: [poly indices]} of FACEFX faces."""
    me = o.data
    uvl = me.uv_layers.active.data
    gi = o.vertex_groups["PART_FACEFX"].index
    fx = {v.index for v in me.vertices if any(e.group == gi for e in v.groups)}
    groups = {}
    for p in me.polygons:
        if p.vertices[0] in fx:
            uv = uvl[p.loop_indices[0]].uv
            groups.setdefault((round(uv.x, 5), round(uv.y, 5)), []).append(p.index)
    TW, TH = img.size
    lp = _layout_path(W)
    if os.path.exists(lp):
        layout = json.load(open(lp))
    else:
        cell = 8
        n = TW // cell
        occ = _coverage(me, uvl, fx, n)
        k = math.ceil(SW / cell)
        cols = colors_fn(groups)
        spots = _find_free(occ, k, len(cols))
        layout = {"groups": []}
        for (key, rgb), (cx, cy) in zip(sorted(cols.items()), spots):
            px0, py0 = cx * cell, cy * cell
            layout["groups"].append({"old_uv": list(key), "rgb": [round(float(c), 4) for c in rgb],
                                     "rect": [px0, py0, k * cell, k * cell]})
        os.makedirs(os.path.dirname(lp), exist_ok=True)
        json.dump(layout, open(lp, "w"), indent=1)
    if paint:
        px = np.empty(TW * TH * 4, np.float32)
        img.pixels.foreach_get(px)
        px = px.reshape(TH, TW, 4)
        for g in layout["groups"]:
            x, y, w, h = g["rect"]
            px[y:y + h, x:x + w, :3] = g["rgb"]
            px[y:y + h, x:x + w, 3] = 1.0
        img.pixels.foreach_set(px.ravel())
        img.update()
    moved = 0
    for g in layout["groups"]:
        key = tuple(round(c, 5) for c in g["old_uv"])
        polys = groups.get(key)
        if not polys:
            # already remapped (second run on the same mesh): match by new uv
            continue
        x, y, w, h = g["rect"]
        nu = Vector(((x + w / 2) / TW, (y + h / 2) / TH))
        for pi in polys:
            for li in me.polygons[pi].loop_indices:
                uvl[li].uv = nu
            moved += 1
    return layout, moved
