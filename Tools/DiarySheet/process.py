"""2단계(cut.py 다음): 파생 그림 만들기 → final/
- tab_*_blank: 탭 깃발의 흰 그림을 지운 빈 탭(Unity에서 아이콘을 따로 얹음)
- panel_label_tall: 라벨 판을 세로로 늘인 서랍 판(점선 주기에 맞춰 가운데 줄을 반복 → 점선·질감이 늘어나지 않음)
"""
import numpy as np, os, sys
d = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, d)
from common import save_png, load_png, dilate
OUT = os.path.join(d, "final")

def inpaint(img, mask, iters=60):
    """mask 픽셀을 바깥(알려진) 이웃 평균으로 안쪽까지 채움."""
    out = img.copy()
    known = ~mask & (img[..., 3] > 0.9)
    rgb = out[..., :3].copy()
    for _ in range(iters):
        todo = mask & ~known
        if not todo.any(): break
        acc = np.zeros_like(rgb); cnt = np.zeros(mask.shape)
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, -1), (1, -1), (-1, 1)):
            f = np.roll(np.roll(known, dy, 0), dx, 1)
            c = np.roll(np.roll(rgb, dy, 0), dx, 1)
            acc += c * f[..., None]; cnt += f
        grow = todo & (cnt > 0)
        rgb[grow] = acc[grow] / cnt[grow][:, None]
        known |= grow
    out[mask, :3] = rgb[mask]
    return out

for nm in ("tab_leaf", "tab_paw", "tab_fish", "tab_star"):
    img = load_png(os.path.join(OUT, nm + ".png"))
    h, w, _ = img.shape
    lum = img[..., :3].mean(2)
    sat = img[..., :3].max(2) - img[..., :3].min(2)
    # 깃발 안쪽(테두리에서 14px 이상) 중 밝고 채도 낮은 픽셀 = 흰 아이콘
    solid = img[..., 3] > 0.9
    inner = solid.copy()
    for _ in range(14):
        inner = inner & np.roll(inner, 1, 0) & np.roll(inner, -1, 0) & np.roll(inner, 1, 1) & np.roll(inner, -1, 1)
    icon = inner & (lum > 0.80) & (sat < 0.22)
    # 아이콘 둘레의 옅은 그림자까지 지우게 아이콘을 감싼 상자 전체(+6px)를 깃발 안쪽에서 다시 칠함
    ys, xs = np.where(icon)
    box = np.zeros_like(icon)
    box[max(0, ys.min() - 6):ys.max() + 7, max(0, xs.min() - 6):xs.max() + 7] = True
    icon = box & inner
    # 상자 둘레(깃발 안쪽 8px 띠)의 색에 평면(밝기 기울기)을 맞춰 칠하고, 둘레의 종이결 세기만큼 잔결을 얹음
    ring = inner & ~box & dilate(box, 8)
    yy, xx = np.mgrid[0:h, 0:w]
    A = np.stack([np.ones(ring.sum()), xx[ring], yy[ring]], 1)
    blank = img.copy()
    rng = np.random.default_rng(len(nm))
    grain = rng.normal(0, 1, (h, w))
    grain = (grain + np.roll(grain, 1, 0) + np.roll(grain, 1, 1) + np.roll(grain, -1, 0) + np.roll(grain, -1, 1)) / 5
    for ch in range(3):
        coef, *_ = np.linalg.lstsq(A, img[..., ch][ring], rcond=None)
        plane = coef[0] + coef[1] * xx + coef[2] * yy
        std = (img[..., ch][ring] - plane[ring]).std()
        blank[..., ch][icon] = (plane + grain * std * 0.8)[icon]
    # 경계 3px는 섞어서 이음매가 안 보이게
    core = icon & np.roll(icon, 2, 0) & np.roll(icon, -2, 0) & np.roll(icon, 2, 1) & np.roll(icon, -2, 1)
    edge = dilate(icon, 2) & ~core
    acc = np.zeros_like(blank[..., :3]); n = 0
    for dy in (-1, 0, 1):
        for dx in (-1, 0, 1):
            acc += np.roll(np.roll(blank[..., :3], dy, 0), dx, 1); n += 1
    blank[edge & inner, :3] = (acc / n)[edge & inner]
    save_png(os.path.join(OUT, nm + "_blank.png"), blank)
    print(nm, "icon px", int(icon.sum()))

# ------------------------------------------------------------ 창을 뚫은 사진 틀(사진을 틀 뒤에 깔면 기울어진 창 모양 그대로 보임)
from collections import deque
img = load_png(os.path.join(OUT, "photo_frame.png"))
h, w, _ = img.shape
lum = img[..., :3].mean(2)
inner = img[..., 3] > 0.9
for _ in range(10):
    inner = inner & np.roll(inner, 1, 0) & np.roll(inner, -1, 0) & np.roll(inner, 1, 1) & np.roll(inner, -1, 1)
m = inner & (lum < 0.72)
# 가장 큰 덩어리 = 창
lab = np.zeros((h, w), np.int32); n = 0; best = (0, 0)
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
win = lab == best[0]
# 창 안쪽 구멍(밝은 얼룩)도 메움: 창 상자 안에서 바깥과 안 이어진 곳
ys, xs = np.where(win)
box = np.zeros_like(win); box[ys.min():ys.max() + 1, xs.min():xs.max() + 1] = True
outside = ~win & box
# 상자 가장자리에서 닿는 비창 픽셀만 바깥으로(흐름 채우기)
reach = np.zeros_like(win); q = deque()
for y in range(ys.min(), ys.max() + 1):
    for x in (xs.min(), xs.max()):
        if outside[y, x] and not reach[y, x]: reach[y, x] = True; q.append((y, x))
for x in range(xs.min(), xs.max() + 1):
    for y in (ys.min(), ys.max()):
        if outside[y, x] and not reach[y, x]: reach[y, x] = True; q.append((y, x))
while q:
    cy, cx = q.popleft()
    for ny, nx in ((cy+1, cx), (cy-1, cx), (cy, cx+1), (cy, cx-1)):
        if box[ny, nx] and outside[ny, nx] and not reach[ny, nx]:
            reach[ny, nx] = True; q.append((ny, nx))
win = box & ~reach
hole = img.copy()
hole[win, 3] = 0
edge = dilate(win, 1) & ~win
hole[edge, 3] *= 0.6            # 창 테두리 1px은 반투명 → 사진과 부드럽게 이어짐
save_png(os.path.join(OUT, "photo_frame_open.png"), hole)
print("photo_frame_open window bbox", int(xs.min()), int(ys.min()), int(xs.max() - xs.min() + 1), int(ys.max() - ys.min() + 1), "px", int(win.sum()))

# ------------------------------------------------------------ 세로로 긴 라벨 판
img = load_png(os.path.join(OUT, "panel_label.png"))
h, w, _ = img.shape
# 왼쪽 점선 열 찾기: 가운데 높이에서 왼쪽부터 밝기가 처음 확 내려가는 두 번째 지점 근처
lum = img[..., :3].mean(2)
col = None
for x in range(10, w // 3):
    seg = lum[h // 2 - 40:h // 2 + 40, x]
    if seg.std() > 0.05 and seg.min() < 0.85 and img[h // 2, x, 3] > 0.9 and x > 18:
        col = x; break
sig = lum[:, col] - lum[:, col].mean()
# 점선 주기(자기상관)
best, period = -1e9, 12
for p in range(8, 40):
    c = float((sig[90:h - 60] * sig[90 + p:h - 60 + p]).mean())
    if c > best: best, period = c, p
band0 = 110
nrep = 9
band = img[band0:band0 + period * 3]
tall = np.concatenate([img[:band0]] + [band] * nrep + [img[band0 + period * 3:]], axis=0)
save_png(os.path.join(OUT, "panel_label_tall.png"), tall)
print("panel_label_tall", tall.shape[1], "x", tall.shape[0], "dash col", col, "period", period)
