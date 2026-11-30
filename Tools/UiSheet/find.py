import numpy as np, os
from collections import deque
d = os.path.dirname(os.path.abspath(__file__))
px = np.load(os.path.join(d, "sheet.npy"))
h, w, _ = px.shape
a = px[..., 3]
B = 4
ch, cw = h // B, w // B
coarse = a[:ch*B, :cw*B].reshape(ch, B, cw, B).max(axis=(1, 3)) > 0.03
lab = np.zeros((ch, cw), np.int32)
n = 0
boxes = []
for y in range(ch):
    for x in range(cw):
        if coarse[y, x] and lab[y, x] == 0:
            n += 1
            q = deque([(y, x)]); lab[y, x] = n
            y0, y1, x0, x1 = y, y, x, x
            while q:
                cy, cx = q.popleft()
                y0, y1, x0, x1 = min(y0, cy), max(y1, cy), min(x0, cx), max(x1, cx)
                for dy in (-1, 0, 1):
                    for dx in (-1, 0, 1):
                        ny, nx = cy + dy, cx + dx
                        if 0 <= ny < ch and 0 <= nx < cw and coarse[ny, nx] and lab[ny, nx] == 0:
                            lab[ny, nx] = n; q.append((ny, nx))
            boxes.append((y0*B, y1*B+B, x0*B, x1*B+B))
boxes.sort(key=lambda b: (b[0]//40, b[2]))
for i, (y0, y1, x0, x1) in enumerate(boxes):
    if (y1-y0)*(x1-x0) < 150: continue
    print(f"{i:3d} x {x0:4d}-{x1:4d} y {y0:4d}-{y1:4d}  ({x1-x0}x{y1-y0})")
# alpha stats
semi = ((a > 0.02) & (a < 0.98)).sum()
print("semi-alpha px", semi, "opaque", (a >= 0.98).sum())
