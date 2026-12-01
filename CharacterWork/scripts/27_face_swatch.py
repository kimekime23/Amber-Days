"""Patch the existing blends with the mip-safe face swatches (see faceswatch.py) without re-running the pipeline.
Paints the swatches into export/Textures/T_AmberGirl_BaseColor.png and remaps the FACEFX UVs in 01/02/03."""
import bpy, os, sys
sys.path.insert(0, os.path.dirname(__file__))
import common as C, faceswatch as FS

saved_png = False
for f in ("01_retouched", "02_rigged", "03_animated"):
    path = os.path.join(C.BLEND, f + ".blend")
    bpy.ops.wm.open_mainfile(filepath=path)
    o = bpy.data.objects["AmberGirl"]
    img = bpy.data.images["T_AmberGirl_BaseColor"]
    if img.packed_file:
        img.unpack(method='REMOVE')
    img.filepath = os.path.join(C.EXPORT, "Textures", "T_AmberGirl_BaseColor.png")
    img.reload()
    layout, moved = FS.apply(C.W, o, img, FS.default_colors(o, img), paint=not saved_png)
    print("FACESWATCH", f, "remapped faces", moved, "swatches", [(g["rect"], g["rgb"]) for g in layout["groups"]])
    print("FACESWATCH", f, "flipped faces", FS.fix_winding(o))
    if not saved_png:
        img.save()
        saved_png = True
    else:
        img.reload()
    bpy.ops.wm.save_mainfile()
