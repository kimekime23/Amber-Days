import bpy, numpy as np, sys, os
src = r"C:\Users\mbc\AppData\Local\Temp\claude\C--Users-mbc-Desktop-UnityProjects-Amber-Days\7e6c47ce-da2a-40a4-8cba-4476476dcc4b\images\3.webp"
out = os.path.dirname(os.path.abspath(__file__))
img = bpy.data.images.load(src)
w, h = img.size
px = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)[::-1]  # top-left origin
np.save(os.path.join(out, "sheet.npy"), px)
# save png copy
img.filepath_raw = os.path.join(out, "sheet.png")
img.file_format = 'PNG'
img.save()
corners = [px[2,2], px[2,w-3], px[h-3,2], px[h-3,w-3]]
print("SIZE", w, h, "corners", [tuple(np.round(c*255).astype(int)) for c in corners])
