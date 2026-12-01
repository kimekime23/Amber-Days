import numpy as np, os
d = os.path.dirname(os.path.abspath(__file__))
px = np.load(os.path.join(d, "sheet.npy"))
# diary_open png = sheet[6-2 : , 43-2 :] (pad 2)
ox, oy = 43 - 2, 6 - 2
def scan_row(y):
    r = px[y + oy, ox:ox + 887]
    lum = r[:, :3].mean(1); a = r[:, 3]
    prev = None; out = []
    for x in range(887):
        c = "." if a[x] < 0.5 else ("D" if lum[x] < 0.55 else ("m" if lum[x] < 0.85 else "L"))
        if c != prev: out.append(f"{x}{c}"); prev = c
    print("row", y, " ".join(out))
def scan_col(x):
    r = px[oy:oy + 537, x + ox]
    lum = r[:, :3].mean(1); a = r[:, 3]
    prev = None; out = []
    for y in range(537):
        c = "." if a[y] < 0.5 else ("D" if lum[y] < 0.55 else ("m" if lum[y] < 0.85 else "L"))
        if c != prev: out.append(f"{y}{c}"); prev = c
    print("col", x, " ".join(out))
for y in (150, 300, 450): scan_row(y)
for x in (60, 250, 445, 600, 800): scan_col(x)
