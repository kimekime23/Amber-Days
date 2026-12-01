import bpy, numpy as np, os
out = os.path.dirname(os.path.abspath(__file__))
img = bpy.data.images.load(os.path.join(out, "source_sheet.webp"))
img.colorspace_settings.name = 'Non-Color'
w, h = img.size
px = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)[::-1]
np.save(os.path.join(out, "sheet.npy"), px)
c = [px[2,2], px[2,w-3], px[h-3,2], px[h-3,w-3], px[h//2, 940]]
print("SIZE", w, h, [tuple(np.round(x*255).astype(int)) for x in c])
