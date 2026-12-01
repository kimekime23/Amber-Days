"""다이어리 수채화 시트 → 요소별 투명 PNG (final/) + 검수용 contact.png.
순서: blender -b --factory-startup -P load.py → python cut.py (Blender 내장 파이썬, numpy)
- 영역(대략) 안에서 α>0.5 덩어리 중 무게중심이 영역 안에 있는 것만 남기고 3px 팽창(부드러운 가장자리 포함)
- 옆 요소에서 번진 반투명 조각·떨어진 노이즈 제거, 반투명 가장자리 색을 안쪽 색으로(흰 테두리 프린지 방지)
"""
import numpy as np, os, json, zlib, struct
from collections import deque
d = os.path.dirname(os.path.abspath(__file__))
px = np.load(os.path.join(d, "sheet.npy"))
H, W, _ = px.shape
OUT = os.path.join(d, "final")
os.makedirs(OUT, exist_ok=True)

def save_png(path, arr):
    a = (np.clip(arr, 0, 1) * 255 + 0.5).astype(np.uint8)
    h, w, _ = a.shape
    raw = b"".join(b"\x00" + a[y].tobytes() for y in range(h))
    def chunk(t, data):
        c = struct.pack(">I", len(data)) + t + data
        return c + struct.pack(">I", zlib.crc32(t + data) & 0xffffffff)
    open(path, "wb").write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0))
                           + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b""))

def dilate(m, r):
    o = m.copy()
    for _ in range(r):
        o = o | np.roll(o, 1, 0) | np.roll(o, -1, 0) | np.roll(o, 1, 1) | np.roll(o, -1, 1)
    return o

def components(mask):
    h, w = mask.shape
    lab = np.zeros((h, w), np.int32); n = 0; info = {}
    for y in range(h):
        for x in np.where(mask[y] & (lab[y] == 0))[0]:
            if lab[y, x]: continue
            n += 1; q = deque([(y, x)]); lab[y, x] = n; c = 0; sy = sx = 0
            while q:
                cy, cx = q.popleft(); c += 1; sy += cy; sx += cx
                for ny, nx in ((cy+1, cx), (cy-1, cx), (cy, cx+1), (cy, cx-1)):
                    if 0 <= ny < h and 0 <= nx < w and mask[ny, nx] and not lab[ny, nx]:
                        lab[ny, nx] = n; q.append((ny, nx))
            info[n] = (c, sy / c, sx / c)
    return lab, info

def defringe(img):
    out = img.copy()
    out[out[..., 3] < 0.04, 3] = 0
    solid = out[..., 3] >= 0.9
    rgb = out[..., :3].copy()
    filled = solid.copy()
    for _ in range(6):
        grow = dilate(filled, 1) & ~filled
        if not grow.any(): break
        acc = np.zeros_like(rgb); cnt = np.zeros(filled.shape)
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            f = np.roll(np.roll(filled, dy, 0), dx, 1)
            c = np.roll(np.roll(rgb, dy, 0), dx, 1)
            acc += c * f[..., None]; cnt += f
        sel = grow & (cnt > 0)
        rgb[sel] = acc[sel] / cnt[sel][:, None]
        filled |= sel
    semi = (out[..., 3] > 0) & ~solid
    out[semi, :3] = rgb[semi]
    return out

# 이름: (x0, y0, x1, y1) 대략 범위. 무게중심이 이 안에 있는 덩어리만 그 요소로 봄
R = {
    "diary_open":     (30, 0, 935, 540),
    "diary_closed":   (955, 30, 1375, 545),
    "tab_leaf":       (1380, 35, 1520, 160),
    "tab_paw":        (1380, 160, 1520, 278),
    "tab_fish":       (1380, 278, 1520, 393),
    "tab_star":       (1380, 393, 1520, 520),
    "tape_gingham_pink":   (25, 545, 222, 622),
    "tape_gingham_yellow": (25, 622, 222, 688),
    "tape_plain_beige":    (25, 688, 222, 746),
    "tape_plain_green":    (25, 746, 222, 810),
    "panel_label":    (225, 538, 640, 810),
    "panel_pill":     (640, 565, 1030, 662),
    "panel_tag":      (640, 662, 1030, 795),
    "note_taped":     (1035, 575, 1250, 790),
    "photo_frame":    (1250, 540, 1515, 805),
    "corner_left":    (20, 805, 238, 1012),
    "sticker_maple":  (238, 815, 408, 990),
    "sticker_ginkgo": (408, 830, 556, 980),
    "sticker_berry":  (556, 820, 702, 985),
    "sticker_leaf":   (702, 820, 858, 970),
    "sticker_paw":    (858, 830, 995, 955),
    "sticker_cat":    (995, 810, 1290, 995),
    "corner_right":   (1290, 800, 1515, 1012),
}

solid_all = px[..., 3] > 0.5
lab, info = components(solid_all)
meta = {}
crops = {}
for name, (x0, y0, x1, y1) in R.items():
    keep = np.zeros((H, W), bool)
    big = max(c for (c, cy, cx) in info.values() if x0 <= cx < x1 and y0 <= cy < y1)
    for n, (c, cy, cx) in info.items():
        if x0 <= cx < x1 and y0 <= cy < y1 and c >= max(30, big * 0.002):
            keep |= lab == n
    keep = dilate(keep, 3)
    img = px.copy(); img[~keep, 3] = 0
    ys, xs = np.where(img[..., 3] > 0.004)
    by0, by1, bx0, bx1 = ys.min(), ys.max() + 1, xs.min(), xs.max() + 1
    crop = defringe(img[by0:by1, bx0:bx1])
    # 위아래·좌우 2px 여백(9-slice·필터링 가장자리용)
    crop = np.pad(crop, ((2, 2), (2, 2), (0, 0)))
    save_png(os.path.join(OUT, name + ".png"), crop)
    crops[name] = crop
    meta[name] = dict(x=int(bx0), y=int(by0), w=int(crop.shape[1]), h=int(crop.shape[0]))
    print(f"{name:22s} {crop.shape[1]:4d}x{crop.shape[0]:<4d} at {bx0},{by0}")
json.dump(meta, open(os.path.join(OUT, "meta.json"), "w"), indent=1)

# 검수용: 체커보드 위에 모두 배치
cell = 230
names = list(R)
cols = 6
rows = (len(names) + cols - 1) // cols
sheet = np.zeros((rows * cell, cols * cell, 4), np.float32)
yy, xx = np.mgrid[0:rows * cell, 0:cols * cell]
chk = (((yy // 12) + (xx // 12)) % 2).astype(np.float32)
sheet[..., :3] = (0.55 + 0.2 * chk)[..., None]; sheet[..., 3] = 1
for i, nm in enumerate(names):
    c = crops[nm]
    s = min(1.0, (cell - 10) / max(c.shape[0], c.shape[1]))
    h, w = int(c.shape[0] * s), int(c.shape[1] * s)
    iy = (np.arange(h) / s).astype(int); ix = (np.arange(w) / s).astype(int)
    small = c[iy][:, ix]
    oy, ox = (i // cols) * cell + (cell - h) // 2, (i % cols) * cell + (cell - w) // 2
    a = small[..., 3:4]
    reg = sheet[oy:oy + h, ox:ox + w, :3]
    sheet[oy:oy + h, ox:ox + w, :3] = small[..., :3] * a + reg * (1 - a)
save_png(os.path.join(d, "contact.png"), sheet)
print("done", len(names))
