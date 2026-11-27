"""Stack several clip sheets (optionally only the front row) into one overview image.
usage: blender -b -P overview.py -- out_name Clip1,Clip2,... [front|side|both]"""
import bpy, os, sys, array
sys.path.insert(0, os.path.dirname(__file__))
import renderlib as rl
argv = sys.argv[sys.argv.index("--") + 1:]
out, names = argv[0], argv[1].split(",")
mode = argv[2] if len(argv) > 2 else "front"
imgs = []
for n in names:
    im = bpy.data.images.load(os.path.join(rl.R, f"clip_{n}.png"))
    w, h = im.size
    px = array.array('f', [0.0]) * (w * h * 4)
    im.pixels.foreach_get(px)
    half = h // 2
    if mode == "front":
        rows = px[half * w * 4:]        # top half (Blender images are bottom-up)
        hh = h - half
    elif mode == "side":
        rows = px[:half * w * 4]
        hh = half
    else:
        rows = px; hh = h
    imgs.append((w, hh, rows))
W = max(i[0] for i in imgs)
H = sum(i[1] for i in imgs)
buf = array.array('f', [0.0]) * (W * H * 4)
y = H
for w, hh, rows in imgs:
    y -= hh
    for r in range(hh):
        d = ((y + r) * W) * 4
        buf[d:d + w * 4] = rows[r * w * 4:(r + 1) * w * 4]
sheet = bpy.data.images.new("ov", W, H)
sheet.pixels.foreach_set(buf)
sheet.filepath_raw = os.path.join(rl.R, f"ov_{out}.png")
sheet.file_format = 'PNG'
sheet.save()
