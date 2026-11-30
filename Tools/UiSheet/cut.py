"""시트에서 요소를 잘라 개별 PNG로. 1단계: 자르기 + 가장자리 진단(글자 지우기 전)."""
import numpy as np, os, sys, json, zlib, struct
from collections import deque
d = os.path.dirname(os.path.abspath(__file__))
px = np.load(os.path.join(d, "sheet.npy"))
H, W, _ = px.shape
OUT = os.path.join(d, "raw")
os.makedirs(OUT, exist_ok=True)

def save_png(path, arr):
    a = (np.clip(arr, 0, 1) * 255 + 0.5).astype(np.uint8)
    h, w, _ = a.shape
    raw = b"".join(b"\x00" + a[y].tobytes() for y in range(h))
    def chunk(t, data):
        c = struct.pack(">I", len(data)) + t + data
        return c + struct.pack(">I", zlib.crc32(t + data) & 0xffffffff)
    png = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0)) + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b"")
    open(path, "wb").write(png)

def largest(region, thr=0.03):
    """region 안에서 가장 큰 연결 덩어리만 남기고 꽉 맞게 자름."""
    a = region[..., 3] > thr
    h, w = a.shape
    lab = np.zeros((h, w), np.int32); n = 0; best = (0, 0)
    for y in range(h):
        for x in range(w):
            if a[y, x] and not lab[y, x]:
                n += 1; q = deque([(y, x)]); lab[y, x] = n; cnt = 0
                while q:
                    cy, cx = q.popleft(); cnt += 1
                    for ny, nx in ((cy+1, cx), (cy-1, cx), (cy, cx+1), (cy, cx-1), (cy+1, cx+1), (cy-1, cx-1), (cy+1, cx-1), (cy-1, cx+1)):
                        if 0 <= ny < h and 0 <= nx < w and a[ny, nx] and not lab[ny, nx]:
                            lab[ny, nx] = n; q.append((ny, nx))
                if cnt > best[1]: best = (n, cnt)
    keep = lab == best[0]
    # 아주 옅은 가장자리(임계값 아래)도 덩어리 옆이면 포함
    k = keep.copy()
    for dy in (-1, 0, 1):
        for dx in (-1, 0, 1):
            k |= np.roll(np.roll(keep, dy, 0), dx, 1)
    out = region.copy()
    out[~k, 3] = 0
    ys, xs = np.where(out[..., 3] > 0.004)
    y0, y1, x0, x1 = ys.min(), ys.max() + 1, xs.min(), xs.max() + 1
    return out[y0:y1, x0:x1], (int(x0), int(y0))

# 이름: (x0, x1, y0, y1) 대략 범위(여유 포함)
R = {
    "panel_large": (4, 732, 0, 460),
    "panel_bubble": (2, 420, 458, 700),
    "panel_dialog": (416, 746, 450, 694),
    "banner_notice": (838, 1182, 886, 1010),
    "popup_acquire": (1218, 1518, 874, 1014),
    "bar_progress": (430, 798, 770, 834),
    "slider_h": (430, 726, 934, 998),
    "scroll_v": (734, 786, 838, 1006),
    "check_off": (38, 102, 926, 994), "check_on": (122, 190, 926, 994),
    "toggle_off": (210, 310, 930, 994), "toggle_on": (306, 406, 930, 994),
}
cols = [("normal", 756, 950), ("hover", 950, 1135), ("selected", 1135, 1326), ("disabled", 1326, 1518)]
rows = [("confirm", 112, 198), ("cancel", 204, 292), ("use", 296, 388)]
for rn, y0, y1 in rows:
    for cn, x0, x1 in cols:
        R[f"btn_{rn}_{cn}"] = (x0, x1, y0, y1)
for i, (nm, x0, x1) in enumerate([("normal", 778, 926), ("selected", 924, 1074), ("equipped", 1074, 1218), ("locked", 1216, 1362), ("empty", 1360, 1512)]):
    R[f"slot_{nm}"] = (x0, x1, 478, 628)
for nm, x0, x1 in [("close", 844, 926), ("back", 926, 1010), ("settings", 1010, 1094), ("home", 1094, 1178), ("book", 1178, 1262), ("bag", 1262, 1346), ("fish", 1346, 1428), ("camera", 1426, 1512)]:
    R[f"icon_{nm}"] = (x0, x1, 746, 836)

meta = {}
for name, (x0, x1, y0, y1) in R.items():
    crop, (ox, oy) = largest(px[y0:y1, x0:x1])
    save_png(os.path.join(OUT, name + ".png"), crop)
    np.save(os.path.join(OUT, name + ".npy"), crop)
    a = crop[..., 3]
    semi = (a > 0.02) & (a < 0.95)
    rgb = crop[..., :3]
    light = semi & (rgb.min(axis=2) > 0.88)
    meta[name] = dict(x=x0 + ox, y=y0 + oy, w=crop.shape[1], h=crop.shape[0], semi=int(semi.sum()), light_semi=int(light.sum()))
    print(f"{name:22s} {crop.shape[1]:4d}x{crop.shape[0]:<4d} semi {semi.sum():5d} light-semi {light.sum():4d}")
json.dump(meta, open(os.path.join(OUT, "meta.json"), "w"), indent=1)
