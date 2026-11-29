"""Cat clip definitions (CAT_ANIMATION_SPEC.md 2). 30 fps, in place, working size (head top 0.44 m).

A pose is a flat dict (missing keys = rest/neutral):
  "hips.loc": (x, y, z)        body offset in metres (armature space, +Y forward, +Z up)
  "<Bone>.rot": (x, y, z)      local euler degrees; every bone's local X = world +X at rest, so
                               +x = nose-up pitch (legs: swing forward), z = yaw/side bend (+ = cat's left)
  "tail": (base_pitch, base_yaw, curl_pitch, curl_yaw)   turtle directions per segment, pitch 0 = straight
                               back, 90 = straight up; the tail is kept above the floor automatically
  "tail.wave": (amp_deg, phase_rad, lag_per_segment)
  "ear": (pitch, yaw)          +pitch = flatten back
  "eye": 1 open .. 0.06 closed (eye bone local-Z scale)
  "<Leg>.ik": 1 IK (paw planted at contact) .. 0 FK      Legs: FL FR (front) HL HR (hind); L = cat's left
  "<Leg>.c": (x, y, z)         toe-tip contact offset from the neutral standing contact
  "<Leg>.p": deg               paw (front) / foot (hind) pitch relative to rest; "<Leg>.tp" extra toe pitch
  "<Leg>.fk": angles           FK local-X angles (front: upper, lower, paw; hind: thigh, shin, foot, toe)
"""
import math

FPS = 30
TAU = 2 * math.pi


def smooth(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3 - 2 * t)


def bump(f, at, dur):
    """0 -> 1 -> 0 over [at, at+dur]"""
    if f < at or f > at + dur:
        return 0.0
    return math.sin(math.pi * (f - at) / dur)


def default(k):
    if k.endswith(".ik"):
        return 1.0
    if k == "eye":
        return 1.0
    if k == "tail":
        return (72, 0, -24, 0)
    if k == "tail.wave":
        return (0, 0, 0.6)
    if k == "ear":
        return (0, 0)
    if k.endswith(".p") or k.endswith(".tp"):
        return 0.0
    if k.endswith(".fk"):
        return (0, 0, 0, 0) if k[0] == "H" else (0, 0, 0)
    return (0, 0, 0)


def lerp(a, b, t):
    if isinstance(a, tuple):
        return tuple(x + (y - x) * t for x, y in zip(a, b))
    return a + (b - a) * t


def add(a, b):
    if isinstance(a, tuple):
        return tuple(x + y for x, y in zip(a, b))
    return a + b


def merge(*ds):
    out = {}
    for d in ds:
        out.update(d)
    return out


class Clip:
    def __init__(self, name, frames, loop, keys, overlay=None, notes="", play_seconds=None, native_speed=None):
        self.name, self.frames, self.loop = name, frames, loop
        self.keys = sorted(keys, key=lambda k: k[0])
        self.overlay = overlay
        self.notes = notes
        self.play_seconds = play_seconds
        self.native_speed = native_speed
        self.params = set()
        for _, d in self.keys:
            self.params |= set(d)

    def pose(self, f):
        P = {}
        ks = self.keys
        for k in self.params:
            vals = [d.get(k, default(k)) for _, d in ks]
            if len(ks) == 1 or f <= ks[0][0]:
                P[k] = vals[0]
                continue
            if f >= ks[-1][0]:
                P[k] = vals[-1]
                continue
            j = max(i for i in range(len(ks)) if ks[i][0] <= f)
            t = (f - ks[j][0]) / (ks[j + 1][0] - ks[j][0])
            P[k] = lerp(vals[j], vals[j + 1], smooth(t))
        if self.overlay:
            for k, v in self.overlay(f).items():
                P[k] = add(P.get(k, default(k)), v)
        return P


# ------------------------------------------------------------------ key poses
STAND = {"tail": (72, 0, -24, 0)}

SIT = {
    "hips.loc": (0, -0.045, -0.112), "Hips.rot": (40, 0, 0),
    "Spine1.rot": (2, 0, 0), "Spine2.rot": (-4, 0, 0), "Neck.rot": (-10, 0, 0), "Head.rot": (-24, 0, 0),
    "HL.c": (0.004, 0.065, 0), "HR.c": (-0.004, 0.065, 0),
    "HL.p": 58, "HR.p": 58, "HL.tp": -58, "HR.tp": -58,
    "tail": (-35, 0, 0, 30),
}

CURL = {
    "hips.loc": (0.0, 0.0, -0.122), "Hips.rot": (0, 0, 16),
    "Spine1.rot": (0, 0, 22), "Spine2.rot": (-4, 0, 24), "Neck.rot": (-22, 0, 30), "Head.rot": (-10, 10, 28),
    "FL.ik": 0, "FR.ik": 0, "HL.ik": 0, "HR.ik": 0,
    "FL.fk": (-35, 115, 25), "FR.fk": (-35, 115, 25),
    "HL.fk": (60, -115, 70, 0), "HR.fk": (60, -115, 70, 0),
    "tail": (-20, 45, 0, 32), "eye": 0.06, "ear": (18, 0),
}

LOAF = {
    "hips.loc": (0, -0.01, -0.07), "Hips.rot": (0, 0, 6),
    "Spine2.rot": (-5, 0, 8), "Neck.rot": (-8, 0, 10), "Head.rot": (-4, 0, 8),
    "FL.ik": 0.45, "FR.ik": 0.45, "HL.ik": 0.45, "HR.ik": 0.45,
    "FL.fk": CURL["FL.fk"], "FR.fk": CURL["FR.fk"], "HL.fk": CURL["HL.fk"], "HR.fk": CURL["HR.fk"],
    "tail": (20, 20, -5, 15), "eye": 0.6,
}

HEADUP = merge(CURL, {"Neck.rot": (12, 0, 14), "Head.rot": (6, 0, 10), "eye": 1.0, "ear": (0, 0)})

STRETCH = {
    "hips.loc": (0, -0.02, -0.03), "Hips.rot": (-14, 0, 0),
    "Spine1.rot": (-4, 0, 0), "Spine2.rot": (-6, 0, 0), "Neck.rot": (12, 0, 0), "Head.rot": (14, 0, 0),
    "FL.c": (0, 0.10, 0), "FR.c": (0, 0.10, 0), "FL.p": 12, "FR.p": 12,
    "tail": (62, 0, -8, 0), "eye": 0.3, "ear": (12, 0),
}

EAT = {
    "hips.loc": (0, 0, -0.012),
    "Spine1.rot": (-5, 0, 0), "Spine2.rot": (-12, 0, 0), "Neck.rot": (-42, 0, 0), "Head.rot": (-28, 0, 0),
    "tail": (40, 0, -10, 0), "ear": (5, 0),
}

def contact_error(eng, P, legs=("FL", "FR")):
    """how far the planted toe tips miss their contacts (IK clamped) after eng.evaluate(P)"""
    e = 0.0
    for leg in legs:
        tip = eng.point(leg + ("_Paw" if leg[0] == "F" else "_Toe"))
        want = eng.neutral[leg] + type(tip)(P.get(leg + ".c", (0, 0, 0)))
        e = max(e, (tip - want).length)
    return e


def fit_sit(eng):
    """lower the sitting hips until both front paws reach the floor"""
    z = -0.06
    while z > -0.2:
        P = merge(SIT, {"hips.loc": (SIT["hips.loc"][0], SIT["hips.loc"][1], z)})
        eng.evaluate(P)
        for leg in ("FL", "FR"):                     # paws straight under the shoulders (upright front legs)
            A = eng.Wm[leg + "_Upper"].translation
            P[leg + ".c"] = (0, round(A.y - eng.neutral[leg].y + 0.035, 4), 0)
        eng.evaluate(P)
        if contact_error(eng, P) < 0.0015:
            break
        z -= 0.0025
    # margin so breathing / head overlays never straighten the front legs completely
    P["hips.loc"] = (P["hips.loc"][0], P["hips.loc"][1], round(z - 0.012, 4))
    SIT.update({k: P[k] for k in ("hips.loc", "FL.c", "FR.c")})


def descend(eng, base, variables, cost, iters=60):
    """coordinate descent; variables = [(key, index, lo, hi, step)]"""
    P = dict(base)
    def get(k, i):
        v = P.get(k, default(k))
        return v[i] if isinstance(v, tuple) else v
    def put(k, i, x):
        v = P.get(k, default(k))
        if isinstance(v, tuple):
            v = list(v); v[i] = x; P[k] = tuple(v)
        else:
            P[k] = x
    steps = [v[4] for v in variables]
    best = cost(P)
    for _ in range(iters):
        improved = False
        for j, (k, i, lo, hi, _) in enumerate(variables):
            x0 = get(k, i)
            for s in (steps[j], -steps[j]):
                x = max(lo, min(hi, x0 + s))
                put(k, i, x)
                c = cost(P)
                if c < best - 1e-9:
                    best, x0, improved = c, x, True
                    break
                put(k, i, x0)
        if not improved:
            steps = [s * 0.5 for s in steps]
            if max(steps) < 1e-3:
                break
    return P, best


EAT_NOSE = (0.34, 0.035)     # nose target (y forward, z) in working size; the treat itself lies 0.47 ahead


def fit_eat(eng):
    def cost(P):
        eng.evaluate(P)
        n = eng.point("Head")
        c = ((n.y - EAT_NOSE[0]) ** 2 + (n.z - EAT_NOSE[1]) ** 2) * 1e4
        c += contact_error(eng, P, ("FL", "FR", "HL", "HR")) * 2e4
        c += sum(P[k][0] ** 2 for k in ("Neck.rot", "Head.rot", "Spine2.rot", "Hips.rot") if k in P) * 2e-4
        return c
    var = [("hips.loc", 1, -0.02, 0.08, 0.01), ("hips.loc", 2, -0.08, 0.0, 0.01), ("Hips.rot", 0, -25, 5, 4),
           ("Spine2.rot", 0, -30, 5, 4), ("Neck.rot", 0, -70, 10, 6), ("Head.rot", 0, -60, 10, 6)]
    P, c = descend(eng, EAT, var, cost)
    EAT.update({k: tuple(round(x, 4) for x in v) if isinstance(v, tuple) else v for k, v in P.items()})
    return c

CROUCH = {"hips.loc": (0, 0, -0.035), "Hips.rot": (5, 0, 0), "Spine2.rot": (-4, 0, 0), "Head.rot": (6, 0, 0),
          "tail": (30, 0, -5, 0)}
AIR_UP = {"Hips.rot": (18, 0, 0), "Spine1.rot": (2, 0, 0), "Spine2.rot": (2, 0, 0), "Neck.rot": (-6, 0, 0),
          "Head.rot": (-14, 0, 0),
          "FL.ik": 0, "FR.ik": 0, "FL.fk": (75, -10, -20), "FR.fk": (70, -5, -20),
          "HL.ik": 0, "HR.ik": 0, "HL.fk": (-55, 25, -20, 0), "HR.fk": (-60, 25, -20, 0),
          "tail": (5, 0, 5, 0)}
AIR_TUCK = {"FL.ik": 0, "FR.ik": 0, "FL.fk": (30, -5, 20), "FR.fk": (35, -5, 20),
            "HL.ik": 0, "HR.ik": 0, "HL.fk": (35, -50, 40, 0), "HR.fk": (35, -50, 40, 0),
            "tail": (40, 0, -10, 0)}
AIR_DOWN = {"Hips.rot": (-22, 0, 0), "Spine2.rot": (-4, 0, 0), "Neck.rot": (6, 0, 0), "Head.rot": (18, 0, 0),
            "FL.ik": 0, "FR.ik": 0, "FL.fk": (35, -5, -10), "FR.fk": (38, -5, -10),
            "HL.ik": 0, "HR.ik": 0, "HL.fk": (30, -40, 30, 0), "HR.fk": (30, -40, 30, 0),
            "tail": (45, 0, 0, 0)}
LAND_FRONT = {"hips.loc": (0, 0, -0.02), "Hips.rot": (-12, 0, 0), "Head.rot": (8, 0, 0),
              "HL.ik": 0, "HR.ik": 0, "HL.fk": (20, -20, 10, 0), "HR.fk": (20, -20, 10, 0),
              "tail": (40, 0, -5, 0)}


# ------------------------------------------------------------------ procedural parts
def leg_cycle(u, duty, half, lift, flex):
    if u < duty:
        s = u / duty
        return half * (1 - 2 * s), 0.0, -22 * smooth((s - 0.7) / 0.3)          # heel lifts at push-off
    s = (u - duty) / (1 - duty)
    return -half + 2 * half * smooth(s), lift * math.sin(math.pi * s), -flex * math.sin(math.pi * s) - 22 * (1 - smooth(s / 0.35))


def gait(f, N, phases, duty, half, lift, flex):
    out = {}
    for leg, ph in phases.items():
        y, z, p = leg_cycle(((f / N) - ph) % 1.0, duty, half, lift, flex)
        out[leg + ".c"] = (0, y, z)
        if leg[0] == "F":
            out[leg + ".p"] = p
        else:
            out[leg + ".p"] = 0.8 * p
            out[leg + ".tp"] = -0.4 * p
    return out


def blinks(f, frames, dur=6):
    return {"eye": -0.94 * max([bump(f, a, dur) for a in frames] + [0])}


# ------------------------------------------------------------------ clips
def make_clips(eng):
    clips = []
    fit_sit(eng)
    fit_eat(eng)
    PETTED = merge(SIT, {"Neck.rot": (0, 0, 0), "Head.rot": (-4, 0, 0), "eye": 0.08, "ear": (14, 0)})
    BEG = merge(SIT, {"Neck.rot": (6, 0, 0), "Head.rot": (10, 0, 0), "ear": (-6, 0)})
    GROOM = merge(SIT, {"Neck.rot": (-16, 0, -10), "Head.rot": (-26, -12, -14), "eye": 0.45, "ear": (6, 0)})
    print("FIT sit hips.loc", SIT["hips.loc"], "front c", SIT["FL.c"], " eat", {k: EAT[k] for k in ("hips.loc", "Hips.rot", "Spine2.rot", "Neck.rot", "Head.rot")})

    N = 72
    def ov_idle(f):
        b = math.sin(TAU * 2 * f / N)
        d = {"hips.loc": (0, 0, 0.0015 * b), "Spine1.rot": (0.8 * b, 0, 0), "Spine2.rot": (-0.6 * b, 0, 0),
             "Head.rot": (2 * math.sin(TAU * f / N), 0, 8 * math.sin(TAU * f / N + 1.0)),
             "tail.wave": (10, TAU * 2 * f / N, 0.7), "ear": (4 * bump(f, 20, 5), 0)}
        d.update(blinks(f, [44]))
        return d
    clips.append(Clip("Cat_Stand_Idle", N, True, [(0, STAND)], ov_idle, "서서 숨쉬기, 꼬리 살랑, 44f 깜빡임"))

    # walk: lateral sequence LH, LF, RH, RF
    N = 12
    WALK = {"tail": (58, 0, -20, 0), "Head.rot": (-3, 0, 0)}
    def ov_walk(f):
        d = gait(f, N, {"HL": 0.0, "FL": 0.25, "HR": 0.5, "FR": 0.75}, 0.55, 0.10, 0.035, 45)
        d.update({"hips.loc": (0, 0, -0.005 - 0.005 * math.cos(TAU * 2 * f / N)),
                  "Hips.rot": (0, 0, 3 * math.sin(TAU * f / N)), "Spine2.rot": (0, 0, -3 * math.sin(TAU * f / N)),
                  "Head.rot": (1.5 * math.cos(TAU * 2 * f / N), 0, 0), "tail.wave": (8, TAU * f / N, 0.6)})
        return d
    walk_v = 2 * 0.10 / (0.55 * N / FPS)
    clips.append(Clip("Cat_Walk", N, True, [(0, WALK)], ov_walk, "0.8 m/s 블렌드 지점용 걷기(가로 순서 보행)",
                      native_speed=round(walk_v, 3)))

    # trot: diagonal pairs, tail up
    N = 8
    TROT = {"tail": (86, 0, -7, 0), "Head.rot": (-2, 0, 0), "ear": (-4, 0)}
    def ov_trot(f):
        d = gait(f, N, {"FL": 0.0, "HR": 0.03, "FR": 0.5, "HL": 0.53}, 0.42, 0.12, 0.05, 55)
        d.update({"hips.loc": (0, 0, -0.004 - 0.008 * math.cos(TAU * 2 * f / N)),
                  "Spine1.rot": (1.5 * math.sin(TAU * 2 * f / N), 0, 0),
                  "tail.wave": (5, TAU * f / N, 0.5)})
        return d
    trot_v = 2 * 0.12 / (0.42 * N / FPS)
    clips.append(Clip("Cat_Trot", N, True, [(0, TROT)], ov_trot, "1.6 m/s 따라오기, 꼬리 세움", native_speed=round(trot_v, 3)))

    clips.append(Clip("Cat_Sit", 12, False, [(0, STAND), (12, SIT)], None, "선 자세 -> 앉은 자세"))

    N = 105
    def ov_sit(f):
        b = math.sin(TAU * 3 * f / N)
        d = {"hips.loc": (0, 0, 0.0012 * b), "Spine2.rot": (0.8 * b, 0, 0),
             "Head.rot": (1.5 * math.sin(TAU * f / N), 0, 6 * math.sin(TAU * f / N + 0.5)),
             "tail.wave": (12, TAU * 2 * f / N, 0.9), "ear": (5 * bump(f, 60, 5), 0)}
        d.update(blinks(f, [30, 82]))
        return d
    clips.append(Clip("Cat_Sit_Idle", N, True, [(0, SIT)], ov_sit, "앉아서 꼬리 감고 살랑, 30/82f 깜빡임"))

    N = 45
    def ov_beg(f):
        return {"tail.wave": (32, TAU * 2 * f / N, 0.5), "Head.rot": (2 * math.sin(TAU * 2 * f / N), 0, 0),
                "FL.c": (0, 0, 0.012 * max(0, math.sin(TAU * f / N))),
                "FR.c": (0, 0, 0.012 * max(0, -math.sin(TAU * f / N)))}
    clips.append(Clip("Cat_Sit_Beg", N, True, [(0, BEG)], ov_beg, "올려다보며 꼬리를 크게 흔듦, 앞발 번갈아 꾹꾹"))

    # groom: right front paw raised to the mouth (target from the posed head)
    eng.evaluate(GROOM)
    nose = eng.point("Head", (0, 1, 0))
    tgt = nose + type(nose)((0.012, -0.012, -0.03))
    off = tuple(tgt - eng.neutral["FR"])
    G = merge(GROOM, {"FR.c": off, "FR.p": 105})
    N = 36
    def ov_groom(f):
        s = math.sin(TAU * f / N)
        return {"Head.rot": (9 * s, 0, 0), "Neck.rot": (3 * s, 0, 0), "FR.c": (0, 0, -0.006 * s),
                "tail.wave": (6, TAU * f / N, 0.7)}
    clips.append(Clip("Cat_Groom", N, True, [(0, G)], ov_groom, "오른 앞발 핥기 1.2초에 1번, 눈 반쯤 감음"))

    clips.append(Clip("Cat_Sleep_Enter", 24, False, [(0, STAND), (9, LOAF), (24, CURL)], None, "몸을 둥글게 말고 꼬리로 감쌈"))

    N = 120
    def ov_sleep(f):
        b = math.sin(TAU * f / N)
        return {"hips.loc": (0, 0, 0.002 * b), "Spine1.rot": (1.2 * b, 0, 0), "Spine2.rot": (0.8 * b, 0, 0),
                "ear": (-12 * bump(f, 70, 4), 0), "tail.wave": (4, TAU * f / N, 0.8)}
    clips.append(Clip("Cat_Sleep_Loop", N, True, [(0, CURL)], ov_sleep, "둥글게 누워 4초에 한 번 숨, 70f 귀 움찔"))

    STRETCH2 = merge(STRETCH, {"Head.rot": (22, 0, 0), "eye": 0.15})
    clips.append(Clip("Cat_Sleep_Exit", 30, False, [(0, CURL), (8, HEADUP), (15, STRETCH), (22, STRETCH2), (30, SIT)],
                      None, "고개 들고 기지개 -> 앉은 자세로 끝"))

    N = 78
    def ov_pet(f):
        return {"Head.rot": (4 * math.sin(TAU * 2 * f / N), 14 * math.sin(TAU * f / N), 0),
                "Spine1.rot": (0.35 * math.sin(TAU * 13 * f / N), 0, 0),
                "Spine2.rot": (-0.35 * math.sin(TAU * 13 * f / N), 0, 0),
                "tail.wave": (10, TAU * f / N, 0.6)}
    clips.append(Clip("Cat_Petted", N, True, [(0, PETTED)], ov_pet, "눈 감고 고개 좌우로 기울임 + 골골 미세 진동"))

    N = 21
    def ov_eat(f):
        s = math.sin(TAU * 2 * f / N)
        return {"Head.rot": (6 * s, 0, 0), "Neck.rot": (2 * s, 0, 0), "tail.wave": (6, TAU * f / N, 0.6)}
    clips.append(Clip("Cat_Eat", N, True, [(0, EAT)], ov_eat, "고개를 바닥까지 숙이고 0.35초에 한 번 씹기"))

    clips.append(Clip("Cat_Jump_Up", 16, False, [(0, CROUCH), (3, AIR_UP), (9, AIR_TUCK), (13, CROUCH), (16, STAND)],
                      None, "도약 -> 공중 -> 착지(스크립트가 0.55초 궤적을 움직임)", play_seconds=0.55))
    clips.append(Clip("Cat_Jump_Down", 16, False, [(0, CROUCH), (4, AIR_DOWN), (11, LAND_FRONT), (13, CROUCH), (16, STAND)],
                      None, "앞발부터 착지", play_seconds=0.55))
    return clips


def report(eng):
    out = {}
    eng.evaluate(SIT)
    out["sit front toe z"] = round(eng.point("FL_Paw").z, 3)
    out["sit hock z / hips z"] = (round(eng.point("HL_Shin").z, 3), round(eng.Wm["Hips"].translation.z, 3))
    out["sit head top z"] = round(eng.point("Ear_L").z, 3)
    eng.evaluate(EAT)
    out["eat nose (y, z)"] = (round(eng.point("Head").y, 3), round(eng.point("Head").z, 3))
    eng.evaluate(CURL)
    out["curl hips z"] = round(eng.Wm["Hips"].translation.z, 3)
    eng.evaluate(STAND)
    out["stand nose (y, z)"] = (round(eng.point("Head").y, 3), round(eng.point("Head").z, 3))
    out["stand ear top z"] = round(eng.point("Ear_L").z, 3)
    return out
