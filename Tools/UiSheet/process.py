"""2단계: 반짝임 조각 정리, 글자 지우기, 아이콘 없는 버튼·빈 원형 바탕 만들기, 가장자리 정리 → final/*.png + slices.json"""
import numpy as np, os, json, zlib, struct
from collections import deque
d = os.path.dirname(os.path.abspath(__file__))
RAW, OUT = os.path.join(d, "raw"), os.path.join(d, "final")
os.makedirs(OUT, exist_ok=True)
px = np.load(os.path.join(d, "sheet.npy"))
meta = json.load(open(os.path.join(RAW, "meta.json")))
def save_png(path, arr):
    a = (np.clip(arr, 0, 1) * 255 + 0.5).astype(np.uint8)
    h, w, _ = a.shape
    raw = b"".join(b"\x00" + a[y].tobytes() for y in range(h))
    def chunk(t, data):
        c = struct.pack(">I", len(data)) + t + data
        return c + struct.pack(">I", zlib.crc32(t + data) & 0xffffffff)
    open(path, "wb").write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0))
                           + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b""))

def components(mask):
    h, w = mask.shape
    lab = np.zeros((h, w), np.int32); n = 0; sizes = {}
    for y in range(h):
        for x in range(w):
            if mask[y, x] and not lab[y, x]:
                n += 1; q = deque([(y, x)]); lab[y, x] = n; c = 0
                while q:
                    cy, cx = q.popleft(); c += 1
                    for ny, nx in ((cy+1, cx), (cy-1, cx), (cy, cx+1), (cy, cx-1)):
                        if 0 <= ny < h and 0 <= nx < w and mask[ny, nx] and not lab[ny, nx]:
                            lab[ny, nx] = n; q.append((ny, nx))
                sizes[n] = c
    return lab, sizes

def dilate(m, r):
    o = m.copy()
    for _ in range(r):
        o = o | np.roll(o, 1, 0) | np.roll(o, -1, 0) | np.roll(o, 1, 1) | np.roll(o, -1, 1)
    return o

def main_body(img):
    """불투명(α>0.5) 가장 큰 덩어리 + 그 3px 안의 반투명만 남김 → 떨어져 있던 반짝임 조각 제거."""
    lab, sizes = components(img[..., 3] > 0.5)
    big = max(sizes, key=sizes.get)
    keep = dilate(lab == big, 3)
    out = img.copy(); out[~keep, 3] = 0
    ys, xs = np.where(out[..., 3] > 0.004)
    return out[ys.min():ys.max()+1, xs.min():xs.max()+1]

def defringe(img):
    """α<0.04 노이즈 제거, 반투명 가장자리 색을 가장 가까운 불투명 픽셀 색으로(흰 테두리·알파 프린지 제거)."""
    out = img.copy()
    a = out[..., 3]
    out[a < 0.04, 3] = 0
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

def load(name): return np.load(os.path.join(RAW, name + ".npy"))

slices = {}
# ------------------------------------------------------------ 버튼: 글자 지우기
def clean_button(img, name):
    h, w, _ = img.shape
    a = img[..., 3]
    rows = np.where(a[:, w // 2] > 0.9)[0]
    top, bot = rows.min(), rows.max()
    inner = slice(top + 7, bot - 6)                      # 위아래 테두리 줄 제외
    ref_x = int(round(w * 0.405))
    ref = img[:, ref_x]
    # 글자 칸: 기준 열과 색이 크게 다른 픽셀이 있는 열(가운데~오른쪽)
    # 오른쪽 끝 둥근 부분 시작: 위쪽 불투명 경계가 처음 내려가기 시작하는 열
    topedge = np.array([np.argmax(a[:, x] > 0.5) if (a[:, x] > 0.5).any() else h for x in range(w)])
    straight_top = np.median(topedge[int(w * 0.4):int(w * 0.6)])
    cap = next(x for x in range(w - 1, 0, -1) if topedge[x] <= straight_top + 0.5)
    # 글자 칸: 기준 열과 색이 크게 다른 픽셀이 있는 열(둥근 끝 전까지만 — 테두리 곡선을 글자로 오인하지 않게)
    diff = np.abs(img[inner, :, :3] - ref[inner, None, :3]).max(axis=2)
    textcol = (diff > 0.10).sum(axis=0) > 1
    xs = [x for x in range(int(w * 0.42), cap - 2) if textcol[x]]
    t0, t1 = (min(xs), max(xs)) if xs else (int(w * 0.45), int(w * 0.8))
    # 둥근 끝 안쪽에 글자 픽셀이 남았는지(안쪽 판 영역만) 확인용
    capdiff = diff[:, cap:w - 12]
    residue = int((capdiff > 0.25).sum())
    out = img.copy()
    x_end = cap                                           # 둥근 끝부터는 원래 그림
    # 채움 열 = 아이콘과 글자 사이 여러 열의 평균(한 열만 반복하면 붓 질감이 가로 줄무늬로 보임)
    gap = img[:, ref_x:max(ref_x + 2, t0 - 3)]
    fill = gap.mean(axis=1)
    out[:, ref_x] = fill
    for x in range(ref_x + 1, min(x_end, w)):
        out[:, x] = fill
    # 둥근 끝과 이어지는 곳은 4px에 걸쳐 섞음
    for i in range(4):
        x = x_end - 4 + i
        k = (i + 1) / 5
        out[:, x] = fill * (1 - k) + img[:, x_end] * k
    print(f"  {name}: 글자 x {t0}~{t1}, 둥근 끝 시작 {cap}, 채움 {ref_x+1}~{x_end}, w {w}, 둥근 끝 안 진한 픽셀 {residue}")
    return out, ref_x, w - x_end, (t0, t1, cap)

def plain_pill(img, ref_x, right_from):
    """아이콘 없는 버튼: 왼쪽 끝 = 오른쪽 끝 좌우 반전, 가운데 = 기준 열."""
    h, w, _ = img.shape
    rc = img[:, right_from:]
    lc = rc[:, ::-1]
    mid = np.repeat(img[:, ref_x + 1:ref_x + 2], 24, axis=1)
    return np.concatenate([lc, mid, rc], axis=1), rc.shape[1]

report = {}
for kind in ("confirm", "cancel", "use"):
    for st in ("normal", "hover", "selected", "disabled"):
        nm = f"btn_{kind}_{st}"
        img = main_body(load(nm))
        clean, ref_x, right_w, info = clean_button(img, nm)
        clean = defringe(clean)
        save_png(os.path.join(OUT, nm + ".png"), clean)
        # 9-slice: 왼쪽(아이콘까지)·오른쪽(둥근 끝) 고정, 가운데(기준 열 반복)만 늘어남
        slices[nm] = dict(w=clean.shape[1], h=clean.shape[0], left=ref_x + 1, right=right_w, top=0, bottom=0, textX=ref_x + 4)
        pill, cap_w = plain_pill(clean, ref_x, clean.shape[1] - right_w)
        pn = f"pill_{kind}_{st}"
        save_png(os.path.join(OUT, pn + ".png"), pill)
        slices[pn] = dict(w=pill.shape[1], h=pill.shape[0], left=cap_w, right=cap_w, top=0, bottom=0)

# ------------------------------------------------------------ 원형 아이콘 + 빈 바탕
for nm in ("close", "back", "settings", "home", "book", "bag", "fish", "camera"):
    save_png(os.path.join(OUT, f"icon_{nm}.png"), defringe(load(f"icon_{nm}")))
img = load("icon_close")
h, w, _ = img.shape
cy, cx = (h - 1) / 2, (w - 1) / 2
yy, xx = np.mgrid[0:h, 0:w]
r = np.hypot(yy - cy, xx - cx)
ang = np.arctan2(yy - cy, xx - cx)
# 안쪽 크림 판의 반지름: 가운데서 오른쪽으로 가며 밝은 칸이 끝나는 곳
lum = img[..., :3].mean(axis=2)
row = lum[int(cy)]
rin = next(x for x in range(int(cx) + 20, w) if row[x] < 0.75) - cx - 3
icon = (r < rin) & (lum < 0.80)                          # 갈색 X 그림
blank = img.copy()
for ri in range(int(rin) + 1):
    ringm = (r >= ri) & (r < ri + 1) & (r < rin)
    good = ringm & ~dilate(icon, 2)
    if good.sum() > 3:
        col = np.median(img[good][:, :3], axis=0)
    else:
        col = np.median(img[(r < rin) & ~dilate(icon, 2)][:, :3], axis=0)
    blank[ringm & dilate(icon, 2), :3] = col
save_png(os.path.join(OUT, "icon_blank.png"), defringe(blank))
print("  icon_blank: 안쪽 반지름", round(float(rin), 1))

# ------------------------------------------------------------ 나머지(글자 없음): 가장자리만 정리
for nm in ("panel_large", "panel_bubble", "panel_dialog", "banner_notice", "popup_acquire", "bar_progress", "slider_h", "scroll_v",
           "check_off", "check_on", "toggle_off", "toggle_on", "slot_normal", "slot_selected", "slot_equipped", "slot_locked", "slot_empty"):
    save_png(os.path.join(OUT, nm + ".png"), defringe(load(nm)))

json.dump(slices, open(os.path.join(OUT, "slices.json"), "w"), indent=1)
print("done", len(os.listdir(OUT)))
