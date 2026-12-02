import bpy, numpy as np, os
d = os.path.dirname(os.path.abspath(__file__))
img = bpy.data.images.load(os.path.join(d, "source_logo.webp"))
w, h = img.size
px = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)
a = px[..., 3]
print("SIZE", w, h, "alpha0", int((a < 0.01).sum()), "corner", px[0, 0].round(2), px[h-1, 0].round(2))
img.filepath_raw = os.path.join(d, "logo.png"); img.file_format = 'PNG'; img.save()
