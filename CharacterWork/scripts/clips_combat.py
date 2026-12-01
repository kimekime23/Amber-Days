"""Frying pan as a weapon. The pan's 'Grip' empty is aligned to RightHand_Socket
(Grip +Y = toward the pan head = socket +Y, Grip +Z = pan top = socket +Z).
The right hand is IK-driven with explicit hand / pan directions so the pan stays on her right side and in
front of the body (never hidden behind the big head)."""
import math
from animlib import Clip
from poses import *

R_HAND = lambda pos, hand, pan: hand_ik_axes("R", pos, hand, pan)

# The head is ~0.7 m wide and starts at z 0.42: the pan must stay below it or outside its width to be visible.
PAN_HOLD = M(STAND, R_GRIP,
             R_HAND((-0.13, -0.09, 0.29), (0.05, -1.0, -0.1), (-0.3, -1.0, -0.6)),        # resting forward-down, front right
             {"Chest": dict(turn=-2)})
WIND = M(STAND, R_GRIP,
         R_HAND((-0.15, 0.02, 0.33), (-1.0, 0.3, 0.15), (-0.9, 0.55, 0.2)),             # back-swing out to the right side
         {"Hips@loc": (0, 0.004, -0.015), "Hips": dict(turn=-10), "Spine": dict(turn=-8, fwd=-2), "Chest": dict(turn=-10, lean=-4),
          "Head": dict(turn=8), "L:UpperArm": dict(down=28, fwd=40), "L:LowerArm": dict(bend=40)})
STRIKE = M(STAND, R_GRIP,
           R_HAND((-0.09, -0.14, 0.30), (0.3, -1.0, 0.0), (0.45, -1.0, 0.05)),          # forehand across the front, chest height
           {"Hips@loc": (0, -0.008, -0.028), "Hips": dict(turn=8), "Spine": dict(turn=6, fwd=8), "Chest": dict(turn=8, fwd=4),
            "Head": dict(turn=-4, fwd=3), "L:UpperArm": dict(down=40, fwd=-12), "L:LowerArm": dict(bend=25)})
FOLLOW = M(STAND, R_GRIP,
           R_HAND((-0.03, -0.12, 0.28), (0.8, -0.6, 0.0), (1.0, -0.35, -0.15)),         # finishes toward the left front
           {"Hips@loc": (0, -0.006, -0.025), "Hips": dict(turn=14), "Spine": dict(turn=8, fwd=8), "Chest": dict(turn=10, fwd=3),
            "Head": dict(turn=-6, fwd=4), "L:UpperArm": dict(down=42, fwd=-15), "L:LowerArm": dict(bend=20)})
SWING_PAN = Clip("Swing_Pan", 38, keys=[
    (0, PAN_HOLD), (9, WIND), (11, WIND), (14, STRIKE), (18, FOLLOW), (22, FOLLOW), (31, M(PAN_HOLD, {"Hips@loc": (0, 0, -0.008)})),
    (38, PAN_HOLD),
], defaults={"IK:ik_arm_R": 1.0},
    overlay=lambda f: {"SK:Mouth_Open": 0.8 * window(f, 9, 16, 2), "SK:Blink": 0.55 * window(f, 12, 18, 2),
                       "SK:Mouth_Smile": window(f, 26, 38, 4)},
    props=[("FryingPan", "RightHand_Socket", 0, 38)],
    events=[(14, "OnInteractionHit", "SwingHit")],
    notes="Frying pan forehand swing: back-swing out to the right, sweep across the front at chest height (hit event 0.47 s), follow-through to the left, recover.")

PAN_IDLE = Clip("Pan_Hold", 60, loop=True, keys=[(0, PAN_HOLD)], defaults={"IK:ik_arm_R": 1.0},
                overlay=lambda f: {"Spine": dict(fwd=0.8 * math.sin(2 * math.pi * f / 60)),
                                   "SK:Blink": blink(f, [40])},
                props=[("FryingPan", "RightHand_Socket", 0, 60)],
                notes="Standing with the pan resting forward-down at the right front (also the upper-body layer while walking).")

CLIPS = [SWING_PAN, PAN_IDLE]
