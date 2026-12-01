"""Locomotion + base clips."""
import math
from mathutils import Vector
from animlib import Clip
from poses import *

TAU = 2 * math.pi


# ------------------------------------------------------------------ Idle
def _idle_overlay(f):
    T = 90.0
    b = math.sin(TAU * f / T * 2)          # 2 breaths per loop
    s = math.sin(TAU * f / T)
    return {
        "Spine": dict(fwd=0.8 * b), "Chest": dict(fwd=-1.2 * b),
        "*:Shoulder": dict(down=-1.2 * b),
        "Hips@loc": (0.003 * s, 0, -0.0015 * (1 + b)),
        "Hips": dict(lean=-1.2 * s),
        "Head": dict(lean=2.0 * math.sin(TAU * f / T + 1.0), turn=3.0 * math.sin(TAU * f / T * 0.5 * 2 + 0.4)),
        "SK:Blink": blink(f, [38, 76]),
    }


IDLE = Clip("Idle", 90, loop=True, keys=[(0, STAND)], overlay=_idle_overlay,
            notes="Neutral breathing idle, 2 blinks.")


# ------------------------------------------------------------------ Idle_Relax
def _relax_overlay(f):
    T = 120.0
    rock = math.sin(TAU * f / T * 2)
    look = math.sin(TAU * f / T)
    return {
        "Hips@loc": (0.002 * look, 0.004 * rock, -0.002 + 0.002 * abs(rock)),
        "Hips": dict(fwd=-1.5 * rock, lean=1.5 * look),
        "Spine": dict(fwd=1.5 * rock), "Chest": dict(turn=3 * look),
        "Head": dict(turn=14 * math.sin(TAU * f / T), lean=-6 * math.sin(TAU * f / T * 2 + 0.6), fwd=-2),
        "CTRL_Foot_IK_L@rot": (6 * max(0, rock), 0, 0), "CTRL_Foot_IK_R@rot": (6 * max(0, rock), 0, 0),
        "SK:Mouth_Smile": 0.6 + 0.4 * window(f, 30, 90, 15),
        "SK:Blink": blink(f, [20, 100]),
    }


RELAX_POSE = M(STAND, {
    # hands clasped behind the back
    "*:UpperArm": dict(down=40, fwd=-34, twist=-15), "*:LowerArm": dict(bend=-50), "*:Hand": dict(down=10),
    "Chest": dict(fwd=-4), "Head": dict(fwd=-3),
}, HANDS_GRIP)
IDLE_RELAX = Clip("Idle_Relax", 120, loop=True, keys=[(0, RELAX_POSE)], overlay=_relax_overlay,
                  notes="Hands behind back, rocking heel-toe, looking around with a soft smile.")


# ------------------------------------------------------------------ Walk / Run (analytic, in place)
def locomotion(name, T, S, beta, lift, hip_drop, bob, sway, spine_fwd, arm_swing, elbow, notes):
    speed = S / (beta * T / 30.0)

    def foot(phase):
        phase %= 1.0
        if phase < beta:
            u = phase / beta
            y = -S / 2 + S * u
            z = 0.0
            pitch = 22 * sm(0.75, 1.0, u)            # heel peel (toe down)
            return y, z, pitch
        w = (phase - beta) / (1 - beta)
        e = sm(0.0, 1.0, w)
        y = S / 2 - S * e
        z = lift * math.sin(math.pi * w) ** 1.2
        pitch = 22 * (1 - sm(0.0, 0.35, w)) - 18 * sm(0.55, 0.9, w) * (1 - sm(0.97, 1.0, w))
        return y, z, pitch

    def pivot_lift(p):
        """Raise the ankle so the toe (toe-down) or heel (toe-up) stays on/above the floor."""
        a = math.radians(p)
        toe = 0.074 * math.sin(a) + 0.034 * math.cos(a) - 0.034
        heel = -0.02 * math.sin(a) + 0.05 * math.cos(a) - 0.05
        return max(0.0, toe, heel)

    def hip_z(ph):
        """Per step (half cycle): dip while a foot is planted, rise through the flight phase (beta < 0.5:
        bouncy trot / run, both feet off the ground between steps). beta >= 0.5: the old double-bob walk."""
        if beta >= 0.5:
            return -hip_drop - bob * math.cos(2 * TAU * ph)
        q = (ph % 0.5) / 0.5
        b2 = beta / 0.5
        if q < b2:
            return -hip_drop - bob * math.sin(math.pi * q / b2)
        return -hip_drop + bob * 1.4 * math.sin(math.pi * (q - b2) / (1 - b2))

    def ov(f):
        ph = f / T
        yl, zl, pl = foot(ph)
        yr, zr, pr = foot(ph + 0.5)
        zl = max(zl, pivot_lift(pl)) if zl < 0.02 else zl + pivot_lift(pl) * 0.5
        zr = max(zr, pivot_lift(pr)) if zr < 0.02 else zr + pivot_lift(pr) * 0.5
        c = math.cos(TAU * ph)
        s2 = math.sin(TAU * ph)
        c4 = math.cos(2 * TAU * ph)
        return {
            "CTRL_Foot_IK_L@pos": tuple(ANKLE_L + Vector((0, yl, zl))),
            "CTRL_Foot_IK_R@pos": tuple(ANKLE_R + Vector((0, yr, zr))),
            "CTRL_Foot_IK_L@rot": (pl, 0, 0), "CTRL_Foot_IK_R@rot": (pr, 0, 0),
            "Hips@loc": (sway * s2, 0.0, hip_z(ph)),
            "Hips": dict(turn=-6 * c, lean=3 * s2),
            "Spine": dict(turn=3 * c), "Chest": dict(turn=5 * c, fwd=1.5 * c4),
            "Head": dict(turn=-2 * c, lean=-2 * s2, fwd=-1.5 * c4),
            "L:UpperArm": dict(fwd=-arm_swing * c), "R:UpperArm": dict(fwd=arm_swing * c),
            "L:LowerArm": dict(bend=elbow * 0.35 * (1 - c)), "R:LowerArm": dict(bend=elbow * 0.35 * (1 + c)),
        }

    base = M(STAND, {"Spine": dict(fwd=spine_fwd), "Head": dict(fwd=-spine_fwd * 0.6),
                     "*:UpperArm": dict(down=34), "*:LowerArm": dict(bend=elbow)})
    return Clip(name, T, loop=True, keys=[(0, base)], overlay=ov,
                notes=f"{notes} In-place. Native ground speed {speed:.3f} m/s (stride {2*S/ (1) :.2f} m/cycle-foot travel {S:.2f}). "
                      f"Drive Animator speed = moveSpeed / {speed:.3f} to keep feet planted."), speed


# Legs are only 0.15 m (hip 0.205 -> ankle 0.052), so a planted foot can travel ~0.2 m. The game moves her at
# 1.3 / 2.1 m/s, so speed comes from a short flight between steps (beta < 0.5) instead of a faster cadence:
# Walk = bouncy trot 4 steps/s, Run = bounding run 4.3 steps/s (was: 0.375 / 1.24 m/s played up to 2.8x).
WALK, WALK_SPEED = locomotion("Walk", 15, 0.20, 0.31, 0.04, 0.038, 0.008, 0.008, 6, 28, 30,
                              "Bouncy SD trot (short hop between steps).")
RUN, RUN_SPEED = locomotion("Run", 14, 0.22, 0.22, 0.06, 0.05, 0.012, 0.006, 12, 40, 70,
                            "Bounding SD run.")
WALK.notes_speed = WALK_SPEED
RUN.notes_speed = RUN_SPEED

CLIPS = [IDLE, IDLE_RELAX, WALK, RUN]
