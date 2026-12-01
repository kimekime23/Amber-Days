"""Unity 배치용 치수 재기: 사진 틀 창, 메모지·라벨·꼬리표 안쪽 영역(px, PNG 기준)."""
import numpy as np, os, sys
d = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, d)
from common import load_png

def bbox(m):
    ys, xs = np.where(m)
    return int(xs.min()), int(ys.min()), int(xs.max() - xs.min() + 1), int(ys.max() - ys.min() + 1)

def largest(m):
    from collections import deque
    h, w = m.shape; lab = np.zeros((h, w), np.int32); best = (0, 0); n = 0
    for y in range(h):
        for x in np.where(m[y] & (lab[y] == 0))[0]:
            if lab[y, x]: continue
            n += 1; q = deque([(y, x)]); lab[y, x] = n; c = 0
            while q:
                cy, cx = q.popleft(); c += 1
                for ny, nx in ((cy+1, cx), (cy-1, cx), (cy, cx+1), (cy, cx-1)):
                    if 0 <= ny < h and 0 <= nx < w and m[ny, nx] and not lab[ny, nx]:
                        lab[ny, nx] = n; q.append((ny, nx))
            if c > best[1]: best = (n, c)
    return lab == best[0]

for nm in ("photo_frame", "note_taped", "panel_label", "panel_tag", "panel_pill"):
    img = load_png(os.path.join(d, "final", nm + ".png"))
    h, w, _ = img.shape
    lum = img[..., :3].mean(2); a = img[..., 3]
    if nm == "photo_frame":
        # 창 = 틀 안쪽(투명에서 10px 이상)의 어두운 칸(가장자리 쪽이 더 어두워 색 기준보다 밝기 기준이 정확)
        inner = a > 0.9
        for _ in range(10):
            inner = inner & np.roll(inner, 1, 0) & np.roll(inner, -1, 0) & np.roll(inner, 1, 1) & np.roll(inner, -1, 1)
        m = largest(inner & (lum < 0.70))
        ys, xs = np.where(m)
        print("  window rows: top-left", (int(xs[ys == ys.min()].min()), int(ys.min())), "bottom-right", (int(xs[ys == ys.max()].max()), int(ys.max())))
        print(nm, w, h, "window", bbox(m))
    else:
        # 밝은 종이 면(가장 큰 덩어리) 안쪽
        m = largest((a > 0.9) & (lum > 0.86))
        print(nm, w, h, "paper", bbox(m))
