"""Shared key poses (semantic specs) and small helpers for clip definitions."""
import math
from mathutils import Vector

ANKLE_L = Vector((0.064, 0.002, 0.052))
ANKLE_R = Vector((-0.064, 0.002, 0.052))
WRIST_L = Vector((0.218, -0.008, 0.335))
WRIST_R = Vector((-0.218, -0.008, 0.335))


def M(*specs, **extra):
    """Merge specs; bone kwarg dicts are merged per parameter (later wins)."""
    out = {}
    for s in list(specs) + [extra]:
        for k, v in s.items():
            if isinstance(v, dict) and isinstance(out.get(k), dict):
                d = dict(out[k]); d.update(v); out[k] = d
            else:
                out[k] = dict(v) if isinstance(v, dict) else v
    return out


def add(spec, k, **kw):
    """Additive tweak of a single bone entry."""
    d = dict(spec.get(k, {}))
    for p, x in kw.items():
        d[p] = d.get(p, 0) + x
    out = dict(spec); out[k] = d
    return out


def sm(e0, e1, x):
    t = max(0.0, min(1.0, (x - e0) / (e1 - e0)))
    return t * t * (3 - 2 * t)


def tri(x):
    """0..1..0 bump over x in [0,1]."""
    return math.sin(math.pi * max(0.0, min(1.0, x)))


HANDS_RELAX = {"*:IndexProximal": dict(curl=14), "*:IndexIntermediate": dict(curl=12),
               "*:ThumbProximal": dict(curl=6)}
HANDS_GRIP = {"*:IndexProximal": dict(curl=55), "*:IndexIntermediate": dict(curl=50),
              "*:ThumbProximal": dict(curl=25, fwd=10), "*:ThumbIntermediate": dict(curl=20)}
L_GRIP = {"L:IndexProximal": dict(curl=55), "L:IndexIntermediate": dict(curl=50),
          "L:ThumbProximal": dict(curl=25, fwd=10), "L:ThumbIntermediate": dict(curl=20)}
R_GRIP = {"R:IndexProximal": dict(curl=55), "R:IndexIntermediate": dict(curl=50),
          "R:ThumbProximal": dict(curl=25, fwd=10), "R:ThumbIntermediate": dict(curl=20)}

STAND = M({
    "Spine": dict(fwd=1), "Chest": dict(fwd=-1), "Neck": dict(fwd=1), "Head": dict(fwd=2),
    "*:Shoulder": dict(down=4),
    "*:UpperArm": dict(down=36, fwd=8, twist=-10),
    "*:LowerArm": dict(bend=14),
    "*:Hand": dict(down=6),
}, HANDS_RELAX)

# crouch with feet planted (IK legs)
SQUAT = M(STAND, {
    "Hips@loc": (0, 0.03, -0.085), "Hips": dict(fwd=10),
    "Spine": dict(fwd=14), "Chest": dict(fwd=8), "Head": dict(fwd=-6),
    "*:UpperArm": dict(down=28, fwd=40), "*:LowerArm": dict(bend=40),
    # FK legs matching the IK solution, so IK<->FK blends (e.g. squat -> kneel) stay above the floor
    "*:UpperLeg": dict(fwd=82), "*:LowerLeg": dict(bend=124), "*:Foot": dict(up=42),
})

# kneeling, sitting on the heels (FK legs)
KNEEL = M(STAND, {
    "IK:ik_leg_L": 0, "IK:ik_leg_R": 0,
    "Hips@loc": (0, 0.03, -0.128), "Hips": dict(fwd=4),
    "*:UpperLeg": dict(fwd=74, out=4), "*:LowerLeg": dict(bend=158), "*:Foot": dict(up=-55),
    "Spine": dict(fwd=6), "Chest": dict(fwd=2), "Head": dict(fwd=-2),
    "*:UpperArm": dict(down=40, fwd=30), "*:LowerArm": dict(bend=35), "*:Hand": dict(down=10),
})

# seated on a seat whose top surface is the root plane (FK legs dangling)
SIT = M(STAND, {
    "IK:ik_leg_L": 0, "IK:ik_leg_R": 0,
    "Hips@loc": (0, 0.012, -0.140), "Hips": dict(fwd=-4),
    "*:UpperLeg": dict(fwd=84, out=5), "*:LowerLeg": dict(bend=78), "*:Foot": dict(up=-10),
    "Spine": dict(fwd=2), "Chest": dict(fwd=0), "Head": dict(fwd=3),
    "*:UpperArm": dict(down=40, fwd=30), "*:LowerArm": dict(bend=45), "*:Hand": dict(down=12),
})


def hrot(yaw=0.0, tilt=0.0, roll=0.0, droop=0.0):
    """Armature-space euler (YXZ, deg): twist `roll` about the hand's rest axis (X), droop about Y
    (pitch of a sideways-pointing hand), then yaw about Z, then tilt about world X (pitch of a forward hand)."""
    from mathutils import Matrix
    r = lambda d, a: Matrix.Rotation(math.radians(d), 3, a)
    m = r(tilt, 'X') @ r(yaw, 'Z') @ r(droop, 'Y') @ r(roll, 'X')
    e = m.to_euler('YXZ')
    return tuple(math.degrees(x) for x in e)


def hand_ik(side, pos, inward=0.0, tilt=0.0, roll=0.0, on=1.0, droop=0.0):
    """IK hand: wrist position (root space) + orientation. inward=90 points the hand straight forward,
    120 forward-and-inward; droop tips a sideways hand downward. Right hand mirrored (pos given as-is)."""
    s = side.upper()[0]
    sg = 1 if s == "L" else -1
    rot = hrot(yaw=-sg * inward, tilt=tilt, roll=sg * roll, droop=sg * droop)
    return {f"IK:ik_arm_{s}": on, f"CTRL_Hand_IK_{s}@pos": tuple(pos), f"CTRL_Hand_IK_{s}@rot": rot}


def hand_ik_axes(side, pos, hand_dir, socket_dir, on=1.0):
    """IK hand oriented by directions (armature space): hand_dir = where the fingers point,
    socket_dir = where the held item (socket +Y, e.g. the pan head) points. Rest: hand -X/+X outward, socket -Y."""
    from mathutils import Matrix, Vector
    s = side.upper()[0]
    sg = 1 if s == "L" else -1
    a0 = Vector((sg, 0, 0)); s0 = Vector((0, -1, 0))
    a1 = Vector(hand_dir).normalized()
    s1 = Vector(socket_dir)
    s1 = (s1 - a1 * s1.dot(a1)).normalized()          # make it perpendicular to the hand axis
    r0 = Matrix((a0, s0, a0.cross(s0))).transposed()
    r1 = Matrix((a1, s1, a1.cross(s1))).transposed()
    e = (r1 @ r0.inverted()).to_euler('YXZ')
    rot = tuple(math.degrees(x) for x in e)
    return {f"IK:ik_arm_{s}": on, f"CTRL_Hand_IK_{s}@pos": tuple(pos), f"CTRL_Hand_IK_{s}@rot": rot}


def hands_ik(posL, posR=None, inward=110, tilt=0, roll=0, **kw):
    """Symmetric pair (posR defaults to mirrored posL)."""
    if posR is None:
        posR = (-posL[0], posL[1], posL[2])
    return M(hand_ik("L", posL, inward, tilt, roll, **kw), hand_ik("R", posR, inward, tilt, roll, **kw))


# held-item poses (FK) ------------------------------------------------------
HUG = {   # both forearms wrapped in front of the chest (Carry_Socket)
    "*:UpperArm": dict(down=22, fwd=62, twist=-20), "*:LowerArm": dict(bend=78, down=-12), "*:Hand": dict(down=8, fwd=10)}
CUP_R = {  # right hand holds a mug in front of the chin
    "R:UpperArm": dict(down=18, fwd=70, twist=-25), "R:LowerArm": dict(bend=92, down=-28), "R:Hand": dict(down=-8, fwd=12)}
CUP_R_LOW = {  # mug held at belly height
    "R:UpperArm": dict(down=34, fwd=42, twist=-15), "R:LowerArm": dict(bend=70, down=-8), "R:Hand": dict(down=0, fwd=10)}
L_SUPPORT = {  # left hand supporting under the right hand / item
    "L:UpperArm": dict(down=30, fwd=55, twist=-20), "L:LowerArm": dict(bend=78, down=-10), "L:Hand": dict(down=10)}
BOW_SIP = {"Head": dict(fwd=16), "Neck": dict(fwd=6)}


def kneel_path(t0=0, upper=None, end_pose=None, reverse=False, total=22):
    """Keys for stand -> kneel (or reverse) that keep the toes above the floor:
    squat -> squat on toes (heels up, IK) -> knees down with toes planted (FK) -> roll feet flat -> sit on heels.
    `upper` is merged into the kneeling keys (e.g. torso turn / arms)."""
    upper = upper or {}
    toes = M(SQUAT, {"Hips@loc": (0, 0.03, -0.055)}, feet_at((0, 0, 0.05), (0, 0, 0.05)),
             {"CTRL_Foot_IK_L@rot": (55, 0, 0), "CTRL_Foot_IK_R@rot": (55, 0, 0)})
    tall = M(KNEEL, {"Hips@loc": (0, 0.02, -0.099), "*:UpperLeg": dict(fwd=10, out=4), "*:LowerLeg": dict(bend=136),
                     "*:Foot": dict(up=42), "Spine": dict(fwd=8)}, upper)
    mid = M(KNEEL, {"Hips@loc": (0, 0.025, -0.115), "*:UpperLeg": dict(fwd=45, out=4), "*:LowerLeg": dict(bend=162),
                    "*:Foot": dict(up=-8)}, upper)
    end = end_pose if end_pose is not None else M(KNEEL, upper)
    seq = [STAND, SQUAT, toes, tall, mid, end]
    fr = [0, 0.30, 0.45, 0.66, 0.84, 1.0]
    if reverse:
        seq = seq[::-1]
    return [(t0 + round(total * f), s) for f, s in zip(fr, seq)]


def feet_at(dl=(0, 0, 0), dr=(0, 0, 0)):
    return {"CTRL_Foot_IK_L@pos": tuple(ANKLE_L + Vector(dl)), "CTRL_Foot_IK_R@pos": tuple(ANKLE_R + Vector(dr))}


def blink(frame, centers, close=3, hold=2, open_=4):
    """Blink weight at frame for blinks centred at the given frames."""
    v = 0.0
    for c in centers:
        t0 = c - close - hold / 2.0
        if t0 <= frame < t0 + close:
            v = max(v, sm(t0, t0 + close, frame))
        elif t0 + close <= frame <= t0 + close + hold:
            v = 1.0
        elif t0 + close + hold < frame <= t0 + close + hold + open_:
            v = max(v, 1 - sm(t0 + close + hold, t0 + close + hold + open_, frame))
    return v


def window(frame, a, b, fade=6):
    """1 inside [a,b] with smooth fades."""
    return sm(a - fade, a, frame) * (1 - sm(b, b + fade, frame))
