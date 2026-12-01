"""검수용: 인자로 받은 final/ PNG들을 체커보드 위에 나란히(scale배) → view.png
python view.py 1 tab_leaf panel_label"""
import numpy as np, os, sys
d = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, d)
from common import save_png, load_png
scale = float(sys.argv[1]); names = sys.argv[2:]
tiles = []
for nm in names:
    c = load_png(os.path.join(d, "final", nm + ".png"))
    if scale != 1:
        h, w = int(c.shape[0] * scale), int(c.shape[1] * scale)
        c = c[(np.arange(h) / scale).astype(int)][:, (np.arange(w) / scale).astype(int)]
    yy, xx = np.mgrid[0:c.shape[0], 0:c.shape[1]]
    bg = np.where((((yy // 10) + (xx // 10)) % 2)[..., None] == 0, np.array([0.25, 0.3, 0.4]), np.array([0.92, 0.92, 0.92]))
    a = c[..., 3:4]; tiles.append(c[..., :3] * a + bg * (1 - a))
H = max(t.shape[0] for t in tiles); W = sum(t.shape[1] + 8 for t in tiles)
canvas = np.ones((H, W, 4), np.float32); x = 0
for t in tiles: canvas[:t.shape[0], x:x + t.shape[1], :3] = t; x += t.shape[1] + 8
save_png(os.path.join(d, "view.png"), canvas)
