"""Cat interactions. SD arms are very short (0.148 m shoulder->wrist) and the head is huge, so the cat is
placed at the character's RIGHT-FRONT side, facing her: cat head ~0.19 m right, 0.08 m ahead, ~0.15 m high.
Pet/Feed/Play kneel down, act, and stand back up inside the clip (self-contained one-shots)."""
import math
from animlib import Clip
from poses import *
from clips_life import HUG_IK

TAU = 2 * math.pi
CAT_KNEEL = M(KNEEL, {"Spine": dict(fwd=6, turn=-14, lean=-6), "Chest": dict(turn=-8, lean=-4), "Head": dict(turn=-18, lean=-8, fwd=4)})
L_ON_LAP = hand_ik("L", (0.05, -0.07, 0.17), inward=70, tilt=20)
PET_AT = (-0.165, -0.076, 0.21)    # reachable wrist point on top of the cat head (verified)


def pet_hand(dx=0.0, dy=0.0, dz=0.0):
    return hand_ik("R", (PET_AT[0] + dx, PET_AT[1] + dy, PET_AT[2] + dz), inward=20, droop=35)


CAT_UP = {"Spine": dict(turn=-10), "Head": dict(turn=-14, lean=-6)}


def pet_ov(f):
    w = window(f, 30, 80, 3)
    ph = TAU * (f - 30) / 15.0
    return {"CTRL_Hand_IK_R@pos": (PET_AT[0] + 0.006 * math.sin(ph), PET_AT[1] + 0.016 * math.sin(ph), PET_AT[2] - 0.006 * abs(math.cos(ph))) if 30 <= f <= 80 else None,
            "Head": dict(lean=-6 * w * math.sin(TAU * f / 30.0)), "SK:Eyes_Happy": window(f, 32, 84, 5),
            "SK:Mouth_Smile": window(f, 24, 96, 6), "Hips@loc": (0.003 * math.sin(TAU * f / 30.0) * w, 0, 0)}


PET_CAT = Clip("Pet_Cat", 116, keys=[
    *kneel_path(0, CAT_UP, M(CAT_KNEEL, L_ON_LAP, pet_hand(0.03, 0.02, 0.05)), total=24),
    (30, M(CAT_KNEEL, L_ON_LAP, pet_hand())), (80, M(CAT_KNEEL, L_ON_LAP, pet_hand())),
    *kneel_path(90, CAT_UP, M(CAT_KNEEL, L_ON_LAP, pet_hand(0.04, 0.0, 0.05)), reverse=True, total=26),
], defaults={"IK:ik_leg_L": 1, "IK:ik_leg_R": 1, "IK:ik_arm_L": 0, "IK:ik_arm_R": 0}, overlay=pet_ov, world=["Cat"],
    events=[(30, "OnInteractionHit", "PetStart"), (80, "OnInteractionHit", "PetEnd")],
    notes="Kneel beside the cat (right-front) and stroke its head with the right hand (1.0-2.7 s).")

TREAT_AT = (-0.15, -0.078, 0.19)   # reachable (verified)
TREAT_HAND = hand_ik("R", TREAT_AT, inward=35, droop=10, roll=-60)
FEED_CAT = Clip("Feed_Cat", 116, keys=[
    *kneel_path(0, CAT_UP, M(CAT_KNEEL, L_ON_LAP, hand_ik("R", (-0.12, -0.10, 0.23), inward=40), R_GRIP), total=22),
    (30, M(CAT_KNEEL, L_ON_LAP, TREAT_HAND, HANDS_RELAX)), (64, M(CAT_KNEEL, L_ON_LAP, TREAT_HAND, HANDS_RELAX)),
    *kneel_path(76, CAT_UP, M(CAT_KNEEL, L_ON_LAP, hand_ik("R", (-0.10, -0.08, 0.22), inward=30)), reverse=True, total=40),
], defaults={"IK:ik_leg_L": 1, "IK:ik_leg_R": 1, "IK:ik_arm_L": 0, "IK:ik_arm_R": 0},
    overlay=lambda f: {"SK:Mouth_Smile": window(f, 20, 104, 6), "SK:Eyes_Happy": window(f, 58, 96, 5),
                       "Head": dict(lean=-8 * window(f, 40, 66, 6)), "SK:Blink": blink(f, [44])},
    props=[("Treat", "RightHand_Socket", 0, 54)], world=["Cat"],
    events=[(32, "OnInteractionHit", "OfferTreat"), (54, "OnPropDetach", "RightHand_Socket"), (55, "OnInteractionHit", "CatEat")],
    notes="Kneel, offer a treat on the open palm, the cat eats it (treat detaches f54), happy.")


def _hold_ov(f):
    s = math.sin(TAU * f / 90.0)
    return {"Hips@loc": (0.006 * s, 0, -0.002 * abs(s)), "Hips": dict(lean=-2 * s), "Chest": dict(turn=6 * s, lean=2 * s),
            "Head": dict(lean=10 + 4 * s, fwd=4), "SK:Eyes_Happy": 0.8 * window(f % 90, 20, 60, 8),
            "SK:Mouth_Smile": 0.8, "SK:Blink": blink(f, [78])}


HOLD_CAT = Clip("Hold_Cat", 90, loop=True, keys=[(0, M(STAND, HUG_IK, HANDS_GRIP, {"Chest": dict(fwd=-4)}))],
                overlay=_hold_ov, props=[("CatHeld", "Carry_Socket", 0, 90)],
                notes="Standing loop: cuddling the cat at Carry_Socket, gentle rocking.")

WAND_AT = (-0.12, -0.11, 0.24)


def _play_ov(f):
    w = window(f, 26, 100, 6)
    ph = TAU * (f - 26) / 20.0
    return {"CTRL_Hand_IK_R@pos": (WAND_AT[0] + 0.02 * math.sin(ph), WAND_AT[1] + 0.035 * math.sin(ph), WAND_AT[2] + 0.012 * abs(math.sin(ph))) if 26 <= f <= 100 else None,
            "CTRL_Hand_IK_R@rot": hrot(yaw=40 + 25 * math.sin(ph - 0.6) * w, droop=-10) if 26 <= f <= 100 else None,
            "Hips@loc": (0, 0, -0.006 * abs(math.sin(TAU * f / 14.0)) * w),
            "Head": dict(turn=-10 * math.sin(ph) * w, lean=-6 * w),
            "SK:Mouth_Happy": 0.7 * w, "SK:Eyes_Happy": 0.6 * window(f, 44, 84, 6)}


PLAY_WITH_CAT = Clip("Play_With_Cat", 126, keys=[
    *kneel_path(0, M(CAT_UP, R_GRIP), M(CAT_KNEEL, L_ON_LAP, hand_ik("R", WAND_AT, inward=40, droop=-10), R_GRIP), total=22),
    *kneel_path(100, M(CAT_UP, R_GRIP), M(CAT_KNEEL, L_ON_LAP, hand_ik("R", WAND_AT, inward=40, droop=-10), R_GRIP), reverse=True, total=26),
], defaults={"IK:ik_leg_L": 1, "IK:ik_leg_R": 1, "IK:ik_arm_L": 0, "IK:ik_arm_R": 0}, overlay=_play_ov,
    props=[("Wand", "RightHand_Socket", 0, 126)], world=["Cat"],
    notes="Kneel and swish a teaser wand for the cat, giggling.")

CLIPS = [PET_CAT, FEED_CAT, HOLD_CAT, PLAY_WITH_CAT]
