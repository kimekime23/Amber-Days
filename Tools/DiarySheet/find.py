import numpy as np, os
from collections import deque
d = os.path.dirname(os.path.abspath(__file__))
px = np.load(os.path.join(d, "sheet.npy"))
a = px[..., 3] > 0.03
# downsample for speed: 2x
H, W = a.shape
lab = np.zeros(a.shape, np.int32); n = 0; out = []
for y in range(0, H):
    row = a[y]
    for x in np.where(row & (lab[y] == 0))[0]:
        if lab[y, x]: continue
        n += 1; q = deque([(y, x)]); lab[y, x] = n; ys=[y]; xs=[x]; c=0; y0=y1=y; x0=x1=x
        while q:
            cy, cx = q.popleft(); c += 1
            y0=min(y0,cy); y1=max(y1,cy); x0=min(x0,cx); x1=max(x1,cx)
            for ny, nx in ((cy+1,cx),(cy-1,cx),(cy,cx+1),(cy,cx-1)):
                if 0<=ny<H and 0<=nx<W and a[ny,nx] and not lab[ny,nx]:
                    lab[ny,nx]=n; q.append((ny,nx))
        if c > 200: out.append((x0,y0,x1,y1,c))
np.save(os.path.join(d,"labels.npy"), lab)
for o in sorted(out, key=lambda t:(t[1]//100, t[0])): print(o)
# alpha histogram
al = px[...,3]
print("semi count", int(((al>0.03)&(al<0.9)).sum()), "solid", int((al>=0.9).sum()))
