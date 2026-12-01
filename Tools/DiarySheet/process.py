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
    icon = dilate(icon, 3) & inner
    blank = inpaint(img, icon)
    save_png(os.path.join(OUT, nm + "_blank.png"), blank)
    print(nm, "icon px", int(icon.sum()))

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
