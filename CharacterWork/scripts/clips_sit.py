"""Chair / rest / kneel transitions.
Seated clips: the ROOT is the seat surface point (game places the root at seat + sitHeight).
Sit_Down / Stand_Up carry a 'RootBlend' curve (0 = stand point on the floor, 1 = seat point)."""
import math
from animlib import Clip
from poses import *

TAU = 2 * math.pi

CROUCH_PREP = M(STAND, {"Hips@loc": (0, 0.01, -0.04), "Hips": dict(fwd=8), "Spine": dict(fwd=10),
                        "*:UpperArm": dict(down=40, fwd=-18), "*:LowerArm": dict(bend=20)})

SIT_DOWN = Clip("Sit_Down", 45, keys=[
    (0, STAND),
    (11, CROUCH_PREP),
    (17, M(STAND, {"Hips@loc": (0, 0.0, -0.03), "Spine": dict(fwd=4), "*:UpperArm": dict(down=10, fwd=30),
                   "*:LowerArm": dict(bend=30), "*:UpperLeg": dict(fwd=20), "*:LowerLeg": dict(bend=40),
                   "IK:ik_leg_L": 0.6, "IK:ik_leg_R": 0.6})),
    (23, M(SIT, {"Hips@loc": (0, 0.01, -0.10), "*:UpperLeg": dict(fwd=70), "*:LowerLeg": dict(bend=95),
                 "*:UpperArm": dict(down=15, fwd=45), "Spine": dict(fwd=-4)})),
    (31, M(SIT, {"Hips@loc": (0, 0.012, -0.146), "Spine": dict(fwd=9), "Head": dict(fwd=6),
                 "*:LowerLeg": dict(bend=60)})),
    (37, M(SIT, {"Spine": dict(fwd=-2), "*:LowerLeg": dict(bend=86)})),
    (45, SIT),
], defaults={"IK:ik_leg_L": 1.0, "IK:ik_leg_R": 1.0},
    overlay=lambda f: {"SK:Blink": blink(f, [12])},
    curves={"RootBlend": [(0, 0), (13, 0), (21, 0.55), (29, 1), (45, 1)]},
    root_frame="seat_blend", world=["Seat"], notes="Hop backward onto a seat. Game: lerp root from standUp point (RootBlend 0) to seat point + sitHeight (RootBlend 1).")


def _sit_idle_ov(f):
    T = 120.0
    a = math.sin(TAU * f / T * 2)
    b = math.sin(TAU * f / T)
    return {
        "L:LowerLeg": dict(bend=14 * a), "R:LowerLeg": dict(bend=-14 * a),
        "Spine": dict(fwd=0.8 * math.sin(TAU * f / T * 3)), "Chest": dict(fwd=-1 * math.sin(TAU * f / T * 3)),
        "Head": dict(lean=5 * b, turn=6 * math.sin(TAU * f / T + 0.8)),
        "Hips": dict(lean=1.2 * b),
        "SK:Blink": blink(f, [30, 95]), "SK:Mouth_Smile": 0.5 + 0.5 * window(f, 40, 85, 12),
    }


SIT_IDLE = Clip("Sit_Idle", 120, loop=True, keys=[(0, SIT)], overlay=_sit_idle_ov,
                root_frame="seat", world=["Seat"], notes="Seated loop, legs swinging alternately. Root = seat surface.")

STAND_UP = Clip("Stand_Up", 42, keys=[
    (0, SIT),
    (8, M(SIT, {"Spine": dict(fwd=18), "Head": dict(fwd=-6), "*:UpperArm": dict(down=30, fwd=50),
                "*:LowerLeg": dict(bend=55)})),
    (14, M(SIT, {"Hips@loc": (0, 0.0, -0.10), "Spine": dict(fwd=10), "*:UpperLeg": dict(fwd=45),
                 "*:LowerLeg": dict(bend=30), "*:UpperArm": dict(down=10, fwd=30)})),
    (21, M(STAND, {"Hips@loc": (0, 0.0, -0.05), "IK:ik_leg_L": 0.4, "IK:ik_leg_R": 0.4,
                   "*:UpperLeg": dict(fwd=15), "*:LowerLeg": dict(bend=25), "*:UpperArm": dict(down=12, fwd=25)})),
    (27, M(STAND, {"Hips@loc": (0, 0.01, -0.06), "Hips": dict(fwd=6), "Spine": dict(fwd=10),
                   "IK:ik_leg_L": 1, "IK:ik_leg_R": 1, "*:UpperArm": dict(down=45, fwd=-10)})),
    (34, M(STAND, {"Hips@loc": (0, 0.0, -0.005), "Spine": dict(fwd=-3)})),
    (42, STAND),
], defaults={"IK:ik_leg_L": 0.0, "IK:ik_leg_R": 0.0},
    curves={"RootBlend": [(0, 1), (10, 1), (18, 0.5), (25, 0), (42, 0)]},
    root_frame="seat_blend", world=["Seat"], notes="Hop forward off a seat. Game: lerp root from seat (RootBlend 1) to standUp point (0).")

KNEEL_DOWN = Clip("Kneel_Down", 30, keys=kneel_path(0, total=30), defaults={"IK:ik_leg_L": 1.0, "IK:ik_leg_R": 1.0},
                  overlay=lambda f: {"SK:Blink": blink(f, [6])},
                  notes="Stand -> squat on toes -> knees down -> sit on the heels (feet roll flat), in front of the fireplace / low target.")

KNEEL_UP = Clip("Kneel_Up", 28, keys=kneel_path(0, total=28, reverse=True), defaults={"IK:ik_leg_L": 1.0, "IK:ik_leg_R": 1.0},
                notes="Kneel -> stand (reverse path; extra clip so the kneeling state has an exit).")
CLIPS = [SIT_DOWN, SIT_IDLE, STAND_UP, KNEEL_DOWN, KNEEL_UP]

