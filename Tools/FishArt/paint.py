"""물고기 도감 수채화 그림(numpy로 그림). 실행: blender -b --factory-startup -P paint.py
out/fish_0~3.png(피라미·붕어·송어·잉어, 왼쪽을 봄, 투명 배경), out/photo_water.png(폴라로이드 물속 배경)."""
import os, sys, math
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "DiarySheet"))
from common import save_png

ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
CODEX = os.path.join(ROOT, "Assets", "AmberDays", "Resources", "UI", "FishCodex")
OUT = os.path.join(HERE, "out")
os.makedirs(OUT, exist_ok=True)
INK = np.array([0.36, 0.24, 0.16])

# ---------- 공용 ----------
def noise(h, w, cells, seed, octaves=3):
    rng = np.random.default_rng(seed)
    out = np.zeros((h, w), np.float32); amp = 1.0; tot = 0
    for o in range(octaves):
        c = cells * 2 ** o
        gh, gw = max(2, int(c * h / max(h, w)) + 2), c + 2
        g = rng.random((gh, gw)).astype(np.float32)
        out += amp * resize(g[..., None], h, w)[..., 0]; tot += amp; amp *= 0.5
    return out / tot

def resize(img, nh, nw):
    h, w = img.shape[:2]
    ys = np.linspace(0, h - 1, nh); xs = np.linspace(0, w - 1, nw)
    y0 = np.floor(ys).astype(int); x0 = np.floor(xs).astype(int)
    y1 = np.minimum(y0 + 1, h - 1); x1 = np.minimum(x0 + 1, w - 1)
    fy = (ys - y0)[:, None, None]; fx = (xs - x0)[None, :, None]
    a = img[y0][:, x0]; b = img[y0][:, x1]; c = img[y1][:, x0]; d = img[y1][:, x1]
    return (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy

def box(m, r):
    if r < 1: return m
    def along(a, ax):
        p = np.pad(a, [(r + 1, r) if i == ax else (0, 0) for i in range(a.ndim)], mode="edge")
        c = np.cumsum(p, axis=ax)
        hi = np.take(c, np.arange(2 * r + 1, c.shape[ax]), axis=ax)
        lo = np.take(c, np.arange(0, c.shape[ax] - 2 * r - 1), axis=ax)
        return (hi - lo) / (2 * r + 1)
    return along(along(m, 0), 1)

def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)

def downsample(rgb, a, k):
    h, w = a.shape
    pm = (rgb * a[..., None]).reshape(h // k, k, w // k, k, 3).mean((1, 3))
    aa = a.reshape(h // k, k, w // k, k).mean((1, 3))
    return np.dstack([pm / np.maximum(aa, 1e-6)[..., None], aa])

class Canvas:
    def __init__(s, w, h, seed):
        s.w, s.h = w, h
        s.rgb = np.zeros((h, w, 3), np.float32); s.a = np.zeros((h, w), np.float32)
        yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
        s.X, s.Y = xx / w, yy / w          # 가로 기준 정규 좌표
        s.seed = seed
        s.grain = noise(h, w, 90, seed + 1, 2)
        s.blot = noise(h, w, 7, seed + 2, 3)

    def over(s, color, alpha):
        alpha = np.clip(alpha, 0, 1)
        col = color if np.ndim(color) == 3 else np.broadcast_to(np.asarray(color, np.float32), s.rgb.shape)
        na = alpha + s.a * (1 - alpha)
        s.rgb = (col * alpha[..., None] + s.rgb * (s.a * (1 - alpha))[..., None]) / np.maximum(na, 1e-6)[..., None]
        s.a = na

    def poly(s, pts):
        """짝홀 규칙 다각형 마스크(정규 좌표)."""
        pts = np.asarray(pts, np.float32); m = np.zeros((s.h, s.w), bool)
        X, Y = s.X, s.Y
        for (x0, y0), (x1, y1) in zip(pts, np.roll(pts, -1, 0)):
            if y0 == y1: continue
            cond = (Y >= min(y0, y1)) & (Y < max(y0, y1))
            xi = x0 + (Y - y0) * (x1 - x0) / (y1 - y0)
            m ^= cond & (X < xi)
        return m.astype(np.float32)

    def stroke(s, pts, width, wob=0.25):
        """폴리라인까지 거리 → 붓 선 알파. width는 정규 좌표."""
        pts = np.asarray(pts, np.float32)
        lo = pts.min(0) - width * 2; hi = pts.max(0) + width * 2
        c0, c1 = max(0, int(lo[0] * s.w)), min(s.w, int(hi[0] * s.w) + 2)
        r0, r1 = max(0, int(lo[1] * s.w)), min(s.h, int(hi[1] * s.w) + 2)
        out = np.zeros((s.h, s.w), np.float32)
        if c0 >= c1 or r0 >= r1: return out
        X, Y = s.X[r0:r1, c0:c1], s.Y[r0:r1, c0:c1]
        d = np.full(X.shape, 1e9, np.float32)
        for (x0, y0), (x1, y1) in zip(pts[:-1], pts[1:]):
            vx, vy = x1 - x0, y1 - y0; L = vx * vx + vy * vy + 1e-12
            t = np.clip(((X - x0) * vx + (Y - y0) * vy) / L, 0, 1)
            d = np.minimum(d, np.hypot(X - x0 - t * vx, Y - y0 - t * vy))
        wv = width * (1 + wob * (s.grain[r0:r1, c0:c1] - 0.5) * 2)
        px = 1.0 / s.w
        out[r0:r1, c0:c1] = np.clip((wv * 0.5 - d) / px + 0.5, 0, 1)
        return out

    def outline(s, mask, width_px, strength=0.95):
        """마스크 테두리에 갈색 잉크 선(굵기 들쭉날쭉)."""
        r = max(2, int(width_px))
        b = box(box(mask, r // 2), r // 2)
        jit = (s.blot - 0.5) * 0.3
        line = smooth(0.08 + jit * 0.3, 0.3, b) * (1 - smooth(0.62, 0.9 + jit * 0.2, b))
        s.over(INK, line * strength)

    def wash(s, color, mask, edge_px=10, dark=0.22, var=0.12):
        """수채 물감 칠: 얼룩(저주파) + 가장자리 고임 + 입자."""
        inner = box(mask, edge_px)
        pool = np.clip((1 - inner) * 2.2, 0, 1) * mask
        col = np.asarray(color, np.float32) if np.ndim(color) == 1 else color
        f = 1 - var * (s.blot - 0.5) * 2 - dark * pool - 0.06 * (s.grain - 0.5)
        s.over(np.clip(col * f[..., None], 0, 1), mask)

    def paper(s):
        tex = noise(s.h, s.w, 160, s.seed + 9, 2)
        s.rgb = np.clip(s.rgb * (1 + 0.07 * (tex - 0.5) + 0.04 * (s.blot - 0.5))[..., None], 0, 1)

def lerp(a, b, t):
    a = np.asarray(a, np.float32); b = np.asarray(b, np.float32)
    t = np.asarray(t, np.float32)
    return a + (b - a) * (t[..., None] if t.ndim else t)

def bez(p0, p1, p2, n=24):
    t = np.linspace(0, 1, n)[:, None]
    p0, p1, p2 = map(np.asarray, (p0, p1, p2))
    return (1 - t) ** 2 * p0 + 2 * (1 - t) * t * p1 + t * t * p2

# ---------- 물고기 ----------
W, H, SS = 300, 144, 3
CY = H / W * 0.5

def fish(spec, seed):
    cv = Canvas(W * SS, H * SS, seed)
    n0, n1, hh = spec["n0"], spec["n1"], spec["hh"]
    up, dn, p, ped = spec.get("up", 1.0), spec.get("dn", 1.0), spec.get("p", 0.72), spec.get("ped", 0.32)
    cy = CY + spec.get("dy", 0.0)
    lw = 10.5 / (W * SS)  # 잉크 선 굵기(정규)

    def prof(t):
        t = np.clip(t, 0, 1); tp = spec.get("tp", 0.38)
        front = 1 - (1 - np.clip(t / tp, 0, 1)) ** p
        back = 1 - np.clip((t - tp) / (1 - tp), 0, 1) ** 1.9 * (1 - ped)
        return np.where(t < tp, front, back)
    def top(t): return cy - hh * prof(t) * up
    def bot(t): return cy + hh * prof(t) * dn
    def at(t): return n0 + (n1 - n0) * t

    ts = np.linspace(0, 1, 80)
    body_pts = [(at(t), top(t)) for t in ts] + [(at(t), bot(t)) for t in ts[::-1]]
    body = cv.poly(body_pts)

    def fin(base0, base1, edge, color, alpha=0.82, rays=7):
        pts = [base0] + list(map(tuple, edge)) + [base1]
        m = cv.poly(pts)
        cv.wash(np.asarray(color), m * alpha, edge_px=6, dark=0.25)
        e = np.asarray(edge); b0, b1 = np.asarray(base0), np.asarray(base1)
        for i in range(1, rays):
            k = i / rays
            bp = b0 + (b1 - b0) * k
            ep = e[min(len(e) - 1, int(k * (len(e) - 1) + 0.5))]
            q = bp + (ep - bp) * 0.92
            cv.over(INK * 0.9 + np.asarray(color) * 0.1, cv.stroke([bp, q], lw * 0.28, 0.4) * m * 0.35)
        cv.outline(m, 9)
        return m

    fc = np.asarray(spec["fin"], np.float32)
    # 꼬리(몸 뒤)
    L = spec.get("tail", 0.17); sp = spec.get("spread", 1.05) * hh; fd = spec.get("fork", 0.45)
    ty = hh * ped
    tail_edge = np.concatenate([
        bez((n1 + L * 0.9, cy - sp), (n1 + L * 1.02, cy - sp * 0.95), (n1 + L, cy - sp * 0.7), 8),
        bez((n1 + L, cy - sp * 0.7), (n1 + L * (1 - fd), cy - sp * 0.05), (n1 + L * (1 - fd * 0.9), cy), 10),
        bez((n1 + L * (1 - fd * 0.9), cy), (n1 + L * (1 - fd), cy + sp * 0.05), (n1 + L, cy + sp * 0.7), 10),
        bez((n1 + L, cy + sp * 0.7), (n1 + L * 1.02, cy + sp * 0.95), (n1 + L * 0.9, cy + sp), 8)])
    tail = fin((n1 - 0.02, cy - ty * 0.9), (n1 - 0.02, cy + ty * 0.9),
               [(n1 + L * 0.35, cy - sp * 0.55)] + list(map(tuple, tail_edge)) + [(n1 + L * 0.35, cy + sp * 0.55)],
               spec.get("tailc", fc), 0.9, rays=11)
    # 등지느러미·뒷지느러미·배지느러미(몸 뒤)
    d0, d1, dh = spec["dorsal"]
    dmask = fin((at(d0), top(d0) + 0.01), (at(d1), top(d1) + 0.01),
                bez((at(d0) + 0.01, top(d0) - hh * dh), (at((d0 + d1) / 2), top(d0) - hh * dh * 0.9), (at(d1) + 0.03, top(d1) - hh * dh * 0.25)),
                fc, 0.85, rays=spec.get("drays", 8))
    if spec.get("adipose"):
        ta = 0.86
        fin((at(ta - 0.03), top(ta - 0.03) + 0.005), (at(ta + 0.03), top(ta + 0.03) + 0.005),
            bez((at(ta - 0.02), top(ta) - hh * 0.22), (at(ta + 0.02), top(ta) - hh * 0.3), (at(ta + 0.05), top(ta) - hh * 0.12), 8), fc, 0.85, rays=1)
    a0, a1, ah = spec["anal"]
    fin((at(a0), bot(a0) - 0.01), (at(a1), bot(a1) - 0.01),
        bez((at(a0) + 0.01, bot(a0) + hh * ah), (at((a0 + a1) / 2), bot(a0) + hh * ah * 0.95), (at(a1) + 0.03, bot(a1) + hh * ah * 0.3)),
        spec.get("analc", fc), 0.85, rays=6)
    pv = spec.get("pelvic", 0.45)
    fin((at(pv - 0.04), bot(pv - 0.04) - 0.012), (at(pv + 0.05), bot(pv + 0.05) - 0.012),
        bez((at(pv), bot(pv) + hh * 0.5), (at(pv + 0.08), bot(pv) + hh * 0.55), (at(pv + 0.12), bot(pv + 0.1) + hh * 0.1), 10),
        spec.get("analc", fc), 0.8, rays=4)

    # 몸통 명암: 등 → 옆 → 배
    t_body = np.clip((cv.X - n0) / (n1 - n0), 0, 1)
    tp, bt = top(t_body), bot(t_body)
    v = np.clip((cv.Y - tp) / np.maximum(bt - tp, 1e-4), 0, 1)
    col = lerp(spec["back"], spec["side"], smooth(0.0, 0.5, v))
    col = lerp(col, spec["belly"], smooth(0.55, 0.92, v))
    col = col * (1 - 0.18 * smooth(0.82, 1.0, v))[..., None]          # 배 아래 그늘
    col = col * (1 + 0.16 * np.exp(-((v - 0.3) / 0.12) ** 2) * smooth(0.05, 0.3, t_body))[..., None]  # 몸 위쪽 빛
    col = col * (1 - 0.1 * smooth(0.75, 1.0, t_body))[..., None]
    cv.wash(np.clip(col, 0, 1), body, edge_px=14, dark=0.22, var=0.17)

    inside = body * smooth(0.04, 0.18, box(body, 6))
    # 무늬
    if spec.get("bands"):   # 피라미: 분홍·청록 비스듬한 띠
        ph = (cv.X + 0.3 * (cv.Y - cy)) / 0.05
        s = np.sin(ph * math.pi * 2)
        region = inside * smooth(0.25, 0.4, t_body) * (1 - smooth(0.85, 1.0, t_body)) * smooth(0.2, 0.38, v) * (1 - smooth(0.8, 0.94, v))
        cv.over((0.92, 0.55, 0.58), region * smooth(0.2, 0.7, s) * 0.45)
        cv.over((0.30, 0.60, 0.64), region * smooth(0.2, 0.7, -s) * 0.4)
    if spec.get("stripe"):  # 송어: 분홍 옆줄 띠
        sv = np.exp(-((v - 0.52) / 0.12) ** 2) * smooth(0.08, 0.25, t_body)
        cv.over((0.93, 0.45, 0.52), inside * sv * 0.8)
    if spec.get("scales"):
        s_ = spec["scales"]
        u, w_ = cv.X / s_, (cv.Y - cy) / (s_ * 0.85)
        row = np.floor(w_); u2 = u + 0.5 * (row % 2)
        fx, fy = u2 - np.floor(u2) - 0.5, w_ - row - 0.5
        d = np.hypot(fx, fy * 1.1)
        arc = (1 - smooth(0.03, 0.07, np.abs(d - 0.46))) * (fx > -0.05)
        sh = (1 - smooth(0.0, 0.45, d)) * 0.12  # 비늘 가운데 밝게
        reg = inside * smooth(0.12, 0.25, t_body) * (1 - smooth(0.93, 1.0, t_body))
        cv.over((1, 0.97, 0.88), reg * sh * smooth(0.0, 0.6, v))
        cv.over(spec.get("scalec", INK), reg * arc * spec.get("scalea", 0.45))
    if spec.get("spots"):
        rng = np.random.default_rng(seed + 50)
        m = np.zeros_like(body)
        for _ in range(90):
            t = rng.uniform(0.18, 0.98); vv = rng.uniform(0.03, 0.62) ** 1.3
            x = at(t); y = top(t) + (bot(t) - top(t)) * vv
            r = rng.uniform(1.0, 1.7) / W
            m = np.maximum(m, cv.stroke([(x, y), (x + r * 0.3, y + r * 0.2)], r * 2, 0.3))
        for _ in range(30):  # 꼬리·등지느러미
            x = rng.uniform(n1, n1 + L * 0.85); y = cy + rng.uniform(-sp * 0.75, sp * 0.75)
            r = rng.uniform(0.9, 1.4) / W
            m = np.maximum(m, cv.stroke([(x, y), (x + r * 0.3, y)], r * 2, 0.3) * tail)
        for _ in range(10):
            x = rng.uniform(at(d0), at(d1)); y = top(d0) - hh * dh * rng.uniform(0.1, 0.6)
            r = rng.uniform(0.9, 1.3) / W
            m = np.maximum(m, cv.stroke([(x, y), (x + r * 0.3, y)], r * 2, 0.3) * dmask)
        cv.over((0.2, 0.15, 0.1), m * np.maximum(body * (v < 0.72), (tail + dmask) > 0) * 0.8)
    # 반짝(은빛)
    if spec.get("shine"):
        sh = np.exp(-((v - 0.38) / 0.07) ** 2) * smooth(0.15, 0.4, t_body) * (1 - smooth(0.7, 0.95, t_body))
        cv.over((1, 1, 1), inside * sh * spec["shine"] * (0.6 + 0.8 * (cv.blot - 0.3)))
    cv.outline(body, 11)

    # 가슴지느러미(몸 위)
    pc = 0.27
    fin((at(pc), cy + hh * 0.25), (at(pc + 0.04), cy + hh * 0.1),
        bez((at(pc + 0.05), cy + hh * 0.75), (at(pc + 0.15), cy + hh * 0.8), (at(pc + 0.2), cy + hh * 0.45), 10),
        spec.get("analc", fc), 0.7, rays=5)
    # 아가미 선
    tg = spec.get("gill", 0.24)
    g = bez((at(tg), top(tg) + hh * 0.18), (at(tg) + hh * 0.42, cy), (at(tg), bot(tg) - hh * 0.16))
    cv.over(INK, cv.stroke(g, lw * 0.7) * 0.85)
    # 입
    mx, my = n0 + 0.004, cy + hh * spec.get("mouth", 0.12)
    cv.over(INK, cv.stroke(bez((mx, my), (mx + 0.012, my + 0.002), (mx + 0.022, my - 0.004), 8), lw * 0.55) * 0.85)
    if spec.get("barbel"):
        for k, ln in ((0, 1.0), (1, 0.65)):
            b0 = (mx + 0.008 + k * 0.012, my + 0.002)
            b = bez(b0, (b0[0] - 0.004, b0[1] + 0.035 * ln), (b0[0] - 0.02 * ln, b0[1] + 0.055 * ln), 14)
            cv.over(INK, cv.stroke(b, lw * 0.5) * 0.95)
    # 눈
    te = spec.get("eye", 0.1)
    ex, ey = at(te), cy - hh * 0.2
    er = spec.get("er", 0.022)
    d = np.hypot(cv.X - ex, cv.Y - ey)
    px = 1.0 / cv.w
    cv.over(spec.get("iris", (0.85, 0.72, 0.4)), np.clip((er - d) / px, 0, 1))
    cv.over(INK, np.clip((er - d) / px, 0, 1) * (1 - np.clip((er * 0.78 - d) / px, 0, 1)) * 0.9)
    cv.over((0.12, 0.08, 0.06), np.clip((er * 0.6 - d) / px, 0, 1))
    hd = np.hypot(cv.X - (ex - er * 0.22), cv.Y - (ey - er * 0.25))
    cv.over((1, 1, 1), np.clip((er * 0.22 - hd) / px, 0, 1) * 0.95)

    cv.paper()
    return downsample(cv.rgb, cv.a, SS)

SPECS = [
    dict(name="pirami", n0=0.07, n1=0.76, hh=0.072, up=0.95, dn=1.0, p=2.5, tp=0.36, ped=0.38, tail=0.17, spread=1.2, fork=0.55,
         back=(0.48, 0.58, 0.62), side=(0.78, 0.83, 0.86), belly=(0.96, 0.96, 0.95), fin=(0.80, 0.78, 0.74), analc=(0.95, 0.62, 0.58),
         dorsal=(0.47, 0.6, 1.45), anal=(0.62, 0.86, 1.4), pelvic=0.48, bands=True, shine=0.45, er=0.02, eye=0.08, iris=(0.86, 0.86, 0.84), mouth=0.05, gill=0.22),
    dict(name="bungeo", n0=0.1, n1=0.74, hh=0.15, up=1.05, dn=0.95, p=1.8, tp=0.42, ped=0.36, tail=0.16, spread=0.8, fork=0.3, dy=0.01,
         back=(0.46, 0.38, 0.17), side=(0.82, 0.67, 0.33), belly=(0.93, 0.86, 0.64), fin=(0.62, 0.52, 0.30),
         dorsal=(0.38, 0.82, 0.55), anal=(0.72, 0.87, 0.6), pelvic=0.5, scales=0.034, scalea=0.42, er=0.024, eye=0.1, mouth=0.05, gill=0.23, drays=12),
    dict(name="songeo", n0=0.06, n1=0.78, hh=0.098, up=1.0, dn=1.0, p=2.2, tp=0.38, ped=0.4, tail=0.16, spread=0.95, fork=0.18,
         back=(0.40, 0.46, 0.28), side=(0.74, 0.77, 0.66), belly=(0.96, 0.95, 0.9), fin=(0.62, 0.62, 0.48), analc=(0.86, 0.70, 0.62),
         dorsal=(0.38, 0.55, 0.85), anal=(0.66, 0.8, 0.8), pelvic=0.5, stripe=True, spots=True, adipose=True, shine=0.2,
         er=0.02, eye=0.09, iris=(0.82, 0.8, 0.7), mouth=0.15, gill=0.21),
    dict(name="ingeo", n0=0.06, n1=0.75, hh=0.13, up=1.05, dn=0.95, p=2.0, tp=0.4, ped=0.36, tail=0.18, spread=0.95, fork=0.35, dy=0.008,
         back=(0.78, 0.33, 0.10), side=(0.95, 0.56, 0.22), belly=(0.99, 0.85, 0.62), fin=(0.93, 0.52, 0.22),
         dorsal=(0.36, 0.86, 0.5), anal=(0.72, 0.87, 0.6), pelvic=0.5, scales=0.036, scalea=0.5, scalec=(0.55, 0.25, 0.08),
         barbel=True, er=0.021, eye=0.11, mouth=0.1, gill=0.24, drays=13, shine=0.15),
]

# ---------- 물속 배경 ----------
def load_img(path):
    import bpy
    img = bpy.data.images.load(path)
    img.colorspace_settings.name = 'Non-Color'
    w, h = img.size
    return np.array(img.pixels[:], np.float32).reshape(h, w, 4)[::-1]

def paste(cv, img, x, y, w):
    """img(RGBA)를 왼쪽 위 (x,y) 정규 좌표, 가로 w로 붙임."""
    ih, iw = img.shape[:2]
    nw = int(w * cv.w); nh = int(nw * ih / iw)
    r = resize(img, nh, nw)
    c0, r0 = int(x * cv.w), int(y * cv.w)
    ca, cb = max(0, c0), min(cv.w, c0 + nw); ra, rb = max(0, r0), min(cv.h, r0 + nh)
    col = np.zeros_like(cv.rgb); al = np.zeros_like(cv.a)
    col[ra:rb, ca:cb] = r[ra - r0:rb - r0, ca - c0:cb - c0, :3]
    al[ra:rb, ca:cb] = r[ra - r0:rb - r0, ca - c0:cb - c0, 3]
    cv.over(col, al)

def water():
    BW, BH = 804, 640
    cv = Canvas(BW, BH, 77)
    hN = BH / BW
    y = cv.Y / hN
    col = lerp((0.88, 0.95, 0.92), (0.66, 0.84, 0.83), smooth(0.0, 0.55, y))
    col = lerp(col, (0.42, 0.63, 0.67), smooth(0.45, 1.0, y))
    cv.over(np.clip(col * (1 - 0.07 * (cv.blot - 0.5) * 2)[..., None], 0, 1), np.ones_like(cv.a))
    # 수채 얼룩(물감 번짐 고리)
    bl = noise(BH, BW, 5, 91, 3)
    ring = np.exp(-((bl - 0.55) / 0.02) ** 2)
    cv.over((0.36, 0.58, 0.62), ring * 0.05)
    # 빛줄기
    for k, (x0, ang, wd, s) in enumerate([(0.18, 0.28, 0.05, 0.5), (0.38, 0.22, 0.035, 0.42), (0.56, 0.18, 0.06, 0.48), (0.78, 0.12, 0.03, 0.34)]):
        dx = cv.X - (x0 + ang * cv.Y)
        ray = np.exp(-(dx / wd) ** 2) * (1 - smooth(0.0, 0.85, y)) * (0.7 + 0.6 * (cv.blot - 0.5))
        cv.over((1, 1, 0.94), ray * s)
    # 수면 반짝임(위쪽 물결선)
    for yy, amp in ((0.025, 0.006), (0.06, 0.004)):
        wv = np.sin(cv.X * 38 + yy * 90) * amp + yy * hN
        cv.over((1, 1, 1), np.exp(-((cv.Y - wv) / 0.004) ** 2) * 0.35 * (0.5 + cv.grain))
    # 모래 바닥
    g = hN * (0.83 + 0.025 * np.sin(cv.X * 7.0 + 0.6) + 0.015 * np.sin(cv.X * 17 + 2.0))
    sand = smooth(-0.004, 0.004, cv.Y - g)
    scol = lerp((0.90, 0.82, 0.64), (0.76, 0.66, 0.48), smooth(0.0, 0.12, cv.Y - g))
    speck = (noise(BH, BW, 140, 13, 1) > 0.72).astype(np.float32) * 0.6
    cv.wash(np.clip(scol * (1 - 0.18 * speck)[..., None], 0, 1), sand, edge_px=8, dark=0.12, var=0.1)
    edge = np.exp(-((cv.Y - g) / 0.004) ** 2)
    cv.over(INK, edge * 0.35)
    cv.over((0.55, 0.72, 0.7), sand * 0.25 * (1 - smooth(0.0, 0.03, cv.Y - g)))  # 물빛이 모래 위에 살짝
    # 수초·물방울(기존 그림)
    plant = load_img(os.path.join(CODEX, "water_plant.png"))
    small = load_img(os.path.join(CODEX, "water_plant_small.png"))
    bub = load_img(os.path.join(CODEX, "bubble.png"))
    bsm = load_img(os.path.join(CODEX, "bubble_small.png"))
    paste(cv, plant, -0.06, hN * 0.53, 0.36)
    paste(cv, small, 0.80, hN * 0.66, 0.22)
    for x, yy, w, im in ((0.86, 0.48, 0.05, bub), (0.9, 0.38, 0.03, bsm), (0.84, 0.3, 0.025, bsm), (0.12, 0.3, 0.03, bsm), (0.15, 0.22, 0.02, bsm)):
        paste(cv, im, x, hN * yy, w)
    # 가장자리 어둡게
    vx = (cv.X - 0.5) / 0.5; vy = (y - 0.5) / 0.5
    cv.over((0.25, 0.4, 0.42), smooth(0.6, 1.5, np.hypot(vx, vy)) * 0.25)
    cv.paper()
    return downsample(cv.rgb, cv.a, 2)

if __name__ == "__main__":
    only = os.environ.get("FISH_ONLY")
    for i, s in enumerate(SPECS):
        if only and only != str(i): continue
        img = fish(s, 100 + i * 10)
        save_png(os.path.join(OUT, f"fish_{i}.png"), img)
        print("saved", i, img.shape)
    if not only or only == "w":
        save_png(os.path.join(OUT, "photo_water.png"), water())
        print("saved water")
