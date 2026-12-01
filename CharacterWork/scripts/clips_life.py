"""Everyday clips: stretch, wave, turns, sleep cycle, carrying, seated drink / eat."""
import math
from mathutils import Vector
from animlib import Clip
from poses import *

TAU = 2 * math.pi

# ------------------------------------------------------------------ held-item IK presets (standing)
HUG_IK = hands_ik((0.055, -0.125, 0.36), inward=120, tilt=0)
CUP_CHIN_R = M(hand_ik("R", (-0.045, -0.125, 0.395), inward=120, tilt=-5), R_GRIP,
               hand_ik("L", (0.05, -0.12, 0.36), inward=125, tilt=-10))   # left hand supports under
CUP_BELLY_R = M(hand_ik("R", (-0.06, -0.12, 0.31), inward=110), R_GRIP)
SIP_TILT = hand_ik("R", (-0.04, -0.13, 0.405), inward=120, tilt=-32)

# ------------------------------------------------------------------ Stretch
TIPTOE = M(feet_at((0, 0, 0.028), (0, 0, 0.028)), {"CTRL_Foot_IK_L@rot": (24, 0, 0), "CTRL_Foot_IK_R@rot": (24, 0, 0)})
ARMS_UP = {"*:Shoulder": dict(down=-12), "*:UpperArm": dict(down=-85, fwd=12), "*:LowerArm": dict(bend=8),
           "*:Hand": dict(down=-10), "*:IndexProximal": dict(curl=-5)}
STRETCH = Clip("Stretch", 80, keys=[
    (0, STAND),
    (12, M(STAND, {"*:UpperArm": dict(down=20, fwd=55), "*:LowerArm": dict(bend=60), "Spine": dict(fwd=4)}, HANDS_GRIP)),
    (28, M(STAND, ARMS_UP, TIPTOE, {"Spine": dict(fwd=-10), "Chest": dict(fwd=-6), "Head": dict(fwd=-10),
                                    "Hips@loc": (0, 0, 0.0)})),
    (40, M(STAND, ARMS_UP, TIPTOE, {"Spine": dict(fwd=-8, lean=10), "Chest": dict(lean=6), "Head": dict(fwd=-8, lean=6)})),
    (51, M(STAND, ARMS_UP, TIPTOE, {"Spine": dict(fwd=-8, lean=-10), "Chest": dict(lean=-6), "Head": dict(fwd=-8, lean=-6)})),
    (60, M(STAND, {"*:UpperArm": dict(down=50, fwd=-5), "*:LowerArm": dict(bend=5), "Hips@loc": (0, 0, -0.012),
                   "Spine": dict(fwd=3)})),
    (68, M(STAND, {"Hips@loc": (0, 0, -0.004)})),
    (80, STAND),
], overlay=lambda f: {"SK:Eyes_Happy": window(f, 24, 56, 6), "SK:Mouth_Open": 0.8 * window(f, 30, 50, 6),
                      "SK:Mouth_Smile": window(f, 60, 74, 5)},
    notes="Big morning stretch on tiptoes with a yawn.")

# ------------------------------------------------------------------ Wave
WAVE_ARM = {"R:Shoulder": dict(down=-10), "R:UpperArm": dict(down=-18, fwd=22), "R:LowerArm": dict(bend=20, down=-75),
            "R:Hand": dict(down=-10), "R:IndexProximal": dict(curl=-5), "R:IndexIntermediate": dict(curl=0)}


def _wave_ov(f):
    w = window(f, 12, 50, 6)
    return {"R:LowerArm": dict(down=22 * math.sin(TAU * f / 11.0) * w), "R:Hand": dict(down=12 * math.sin(TAU * f / 11.0 - 0.8) * w),
            "Hips@loc": (0, 0, -0.006 * abs(math.sin(TAU * f / 22.0)) * w),
            "Head": dict(lean=-8 * w), "SK:Mouth_Smile": window(f, 8, 52, 6), "SK:Eyes_Happy": 0.9 * window(f, 14, 48, 5)}


WAVE = Clip("Wave", 64, keys=[(0, STAND), (12, M(STAND, WAVE_ARM, {"Chest": dict(lean=4)})),
                              (50, M(STAND, WAVE_ARM, {"Chest": dict(lean=4)})), (64, STAND)],
            overlay=_wave_ov, notes="Cheerful right-hand wave with a smile.")


# ------------------------------------------------------------------ Turns (root-motion rotation)
def turn_clip(name, deg):
    s = 1 if deg > 0 else -1
    lead, trail = ("L", "R") if s > 0 else ("R", "L")
    a = math.radians(deg)
    rotp = lambda p: Vector((p.x * math.cos(a) - p.y * math.sin(a), p.x * math.sin(a) + p.y * math.cos(a), p.z))
    end = {"L": rotp(ANKLE_L), "R": rotp(ANKLE_R)}
    start = {"L": ANKLE_L, "R": ANKLE_R}

    def foot_key(side, t0, t1):
        def pos(f):
            u = sm(t0, t1, f)
            p = start[side].lerp(end[side], u)
            p.z += 0.03 * tri((f - t0) / (t1 - t0)) if t0 <= f <= t1 else 0
            return tuple(p)
        return pos

    fl, fr = foot_key(lead, 3, 13), foot_key(trail, 10, 21)

    def ov(f):
        u = sm(2, 21, f)
        return {f"CTRL_Foot_IK_{lead}@pos": fl(f), f"CTRL_Foot_IK_{trail}@pos": fr(f),
                f"CTRL_Foot_IK_{lead}@rot": (0, 0, deg * sm(3, 13, f)), f"CTRL_Foot_IK_{trail}@rot": (0, 0, deg * sm(10, 21, f)),
                "Hips": dict(turn=deg * u), "Chest": dict(turn=6 * s * tri(f / 18.0)),
                "Head": dict(turn=12 * s * tri(f / 16.0)),
                "Hips@loc": (0, 0, -0.01 - 0.006 * tri((f - 2) / 20.0))}

    return Clip(name, 24, keys=[(0, STAND), (24, STAND)], overlay=ov, root_motion_rotation=True,
                notes=f"In-place stepping turn of {abs(deg)} deg; enable root-motion rotation for this clip.")


TURN_L = turn_clip("Turn_Left", 90)
TURN_R = turn_clip("Turn_Right", -90)

# ------------------------------------------------------------------ Sleep cycle (bed)
LIE = M(STAND, {
    "IK:ik_leg_L": 0, "IK:ik_leg_R": 0,
    # reclined on the pillow (not flat): the SD head is ~0.6 m, lying flat would push it through the mattress
    "Hips": dict(fwd=-60), "Hips@loc": (0, 0.02, -0.12),
    "Spine": dict(fwd=4), "Chest": dict(fwd=2), "Neck": dict(fwd=6), "Head": dict(fwd=14, lean=6),
    "*:UpperLeg": dict(fwd=22, out=4), "*:LowerLeg": dict(bend=6), "*:Foot": dict(up=-10),
    "*:UpperArm": dict(down=30, fwd=35), "*:LowerArm": dict(bend=55), "*:Hand": dict(down=5)})


def _sleep_ov(f):
    T = 120.0
    b = math.sin(TAU * f / T * 2)
    return {"Chest": dict(fwd=-1.6 * b), "Spine": dict(fwd=0.8 * b), "Head": dict(lean=2 * math.sin(TAU * f / T)),
            "SK:Blink": 1.0, "SK:Mouth_Open": 0.25 + 0.15 * b}


SLEEP = Clip("Sleep", 120, loop=True, keys=[(0, LIE)], overlay=_sleep_ov, root_frame="bed", world=["Bed"],
             curves={"BlanketCover": [(0, 1), (120, 1)], "BlanketFold": [(0, 0), (120, 0)]},
             notes="Lying on the back, slow breathing. Root = lying point on the mattress; head toward root +Y(Blender)/-Z(Unity).")

# sitting up in bed, legs stretched forward on the mattress (start of Lie_Down, end of Wake_Up, between the scoot clips)
BED_SIT = M(STAND, {"IK:ik_leg_L": 0, "IK:ik_leg_R": 0, "Hips": dict(fwd=-10), "Hips@loc": (0, 0.03, -0.14),
                    "*:UpperLeg": dict(fwd=90, out=6), "*:LowerLeg": dict(bend=5), "Spine": dict(fwd=6), "Head": dict(fwd=4),
                    "*:UpperArm": dict(down=40, fwd=30), "*:LowerArm": dict(bend=20)})
# leaning back on both hands planted behind the hips, knees drawn up (pushing the body across the mattress)
_PLANT = {"*:UpperArm": dict(down=62, fwd=-32, twist=0), "*:LowerArm": dict(bend=8), "*:Hand": dict(down=-30), "Spine": dict(fwd=-8), "Chest": dict(fwd=-4)}

LIE_DOWN = Clip("Lie_Down", 48, keys=[
    (0, BED_SIT),
    (14, M(LIE, {"Hips": dict(fwd=-40), "*:UpperLeg": dict(fwd=60), "*:LowerLeg": dict(bend=20), "Head": dict(fwd=30),
                 "*:UpperArm": dict(down=55, fwd=-10), "*:LowerArm": dict(bend=20)})),
    (30, M(LIE, {"*:UpperLeg": dict(fwd=18), "*:LowerLeg": dict(bend=10)})),
    (48, LIE),
], overlay=lambda f: {"SK:Blink": sm(30, 46, f), "SK:Mouth_Smile": window(f, 20, 36, 6)},
    curves={"RootBlend": [(0, 0), (6, 0), (30, 1), (48, 1)],
            "BlanketFold": [(0, 0), (12, 1), (48, 1)], "BlanketCover": [(0, 0), (48, 0)]}, root_frame="bed_blend", world=["Bed"],
    notes="From sitting up in bed with the legs stretched out (RootBlend 0, after Bed_Scoot_In) lie back to the lying point (RootBlend 1).")

BED_SCOOT_IN = Clip("Bed_Scoot_In", 44, keys=[
    (0, SIT),
    (10, M(SIT, _PLANT, {"*:UpperLeg": dict(fwd=100), "*:LowerLeg": dict(bend=95)})),
    (24, M(BED_SIT, _PLANT, {"Hips@loc": (0, 0.03, -0.12), "*:UpperLeg": dict(fwd=108, out=10), "*:LowerLeg": dict(bend=70)})),
    (36, M(BED_SIT, {"*:UpperArm": dict(down=50, fwd=10), "*:LowerArm": dict(bend=15)})),
    (44, BED_SIT),
], overlay=lambda f: {"SK:Mouth_Smile": window(f, 30, 44, 6)},
    curves={"RootBlend": [(0, 0), (8, 0), (32, 1), (44, 1)]}, root_frame="bed", world=["Bed"],
    notes="Sitting on the bed's side edge facing out (RootBlend 0) -> hands planted behind, knees up, swing the legs onto the bed "
          "and push back to sitting up in bed (RootBlend 1). Game: move root edge -> sit point and turn 90 deg along the same curve.")

BED_SCOOT_OUT = Clip("Bed_Scoot_Out", 44, keys=[
    (0, BED_SIT),
    (8, M(BED_SIT, {"*:UpperArm": dict(down=50, fwd=10), "*:LowerArm": dict(bend=15)})),
    (20, M(BED_SIT, _PLANT, {"Hips@loc": (0, 0.03, -0.12), "*:UpperLeg": dict(fwd=108, out=10), "*:LowerLeg": dict(bend=70)})),
    (34, M(SIT, _PLANT, {"*:UpperLeg": dict(fwd=100), "*:LowerLeg": dict(bend=95)})),
    (44, SIT),
], curves={"RootBlend": [(0, 1), (10, 1), (34, 0), (44, 0)]}, root_frame="bed", world=["Bed"],
    notes="Sitting up in bed (RootBlend 1) -> hands planted, swing the legs off the side and push to the edge (RootBlend 0), "
          "sitting with the legs down. Follow with Stand_Up.")

WAKE_UP = Clip("Wake_Up", 96, keys=[
    (0, LIE),
    (16, M(LIE, {"Hips": dict(fwd=-60), "Head": dict(fwd=10), "*:UpperArm": dict(down=40, fwd=20)})),
    (30, M(STAND, {"IK:ik_leg_L": 0, "IK:ik_leg_R": 0, "Hips": dict(fwd=-10), "Hips@loc": (0, 0.03, -0.14),
                   "*:UpperLeg": dict(fwd=90, out=6), "*:LowerLeg": dict(bend=5), "Spine": dict(fwd=10), "Head": dict(fwd=4),
                   "*:UpperArm": dict(down=40, fwd=30)})),
    # rub eyes with both hands
    (42, M(STAND, {"IK:ik_leg_L": 0, "IK:ik_leg_R": 0, "Hips": dict(fwd=-10), "Hips@loc": (0, 0.03, -0.14),
                   "*:UpperLeg": dict(fwd=90, out=6), "*:LowerLeg": dict(bend=5), "Spine": dict(fwd=6), "Head": dict(fwd=14),
                   "*:UpperArm": dict(down=10, fwd=70, twist=-20), "*:LowerArm": dict(bend=110, down=-40)}, HANDS_GRIP)),
    (60, M(STAND, {"IK:ik_leg_L": 0, "IK:ik_leg_R": 0, "Hips": dict(fwd=-10), "Hips@loc": (0, 0.03, -0.14),
                   "*:UpperLeg": dict(fwd=90, out=6), "*:LowerLeg": dict(bend=5), "Spine": dict(fwd=6), "Head": dict(fwd=12),
                   "*:UpperArm": dict(down=10, fwd=70, twist=-20), "*:LowerArm": dict(bend=110, down=-40)}, HANDS_GRIP)),
    (78, M(BED_SIT, {"Spine": dict(fwd=4)})),
    (96, BED_SIT),
], overlay=lambda f: {"SK:Blink": max(1 - sm(14, 22, f), 0.7 * window(f, 40, 62, 3), blink(f, [84])),
                      "SK:Mouth_Open": 0.9 * window(f, 24, 38, 5),
                      "L:LowerArm": dict(bend=6 * math.sin(TAU * f / 7.0) * window(f, 42, 60, 3)),
                      "R:LowerArm": dict(bend=6 * math.sin(TAU * f / 7.0 + 1.5) * window(f, 42, 60, 3)),
                      "SK:Mouth_Smile": window(f, 80, 96, 6)},
    curves={"RootBlend": [(0, 1), (62, 1), (86, 0), (96, 0)],
            "BlanketCover": [(0, 1), (6, 1), (26, 0), (96, 0)], "BlanketFold": [(0, 0), (6, 0), (26, 1), (96, 1)]}, root_frame="bed_blend", world=["Bed"],
    notes="Lying (RootBlend 1) -> sit up, yawn, rub eyes -> scoot down the bed to sitting up with the legs out (RootBlend 0). "
          "Follow with Bed_Scoot_Out (automatic in the controller), then Stand_Up.")

# ------------------------------------------------------------------ Pick up / carry / put down
REACH_LOW = M(SQUAT, {"Hips@loc": (0, 0.035, -0.09), "Spine": dict(fwd=30), "Chest": dict(fwd=15), "Head": dict(fwd=-12)},
              hands_ik((0.047, -0.19, 0.176), inward=100, tilt=25))   # reachable grab point (verified, 19_contact_report)
CARRY_POSE = M(STAND, HUG_IK, HANDS_GRIP, {"Chest": dict(fwd=-3), "Head": dict(fwd=-2)})

PICK_UP = Clip("Pick_Up", 44, keys=[
    (0, STAND), (8, M(STAND, {"Hips@loc": (0, 0.01, -0.02), "Spine": dict(fwd=8)})),
    (18, REACH_LOW), (24, M(REACH_LOW, HANDS_GRIP)),
    (34, M(CARRY_POSE, {"Hips@loc": (0, 0.01, -0.015), "Spine": dict(fwd=-4)})),
    (44, CARRY_POSE),
], defaults={"IK:ik_arm_L": 0, "IK:ik_arm_R": 0},
    props=[("LogPair", "Carry_Socket", 24, 44)], world=["LogPile"],
    events=[(23, "OnPropAttach", "Carry_Socket")],
    notes="Squat-reach to an item about 0.17 m high, 0.2 m ahead (basket/crate top), hug it to the chest. Ends in Carry.")


def _carry_ov(f):
    b = math.sin(TAU * f / 60.0)
    return {"Spine": dict(fwd=0.8 * b), "Chest": dict(fwd=-1.0 * b), "Hips@loc": (0.002 * math.sin(TAU * f / 60.0 + 1), 0, -0.002 * (1 + b)),
            "Head": dict(lean=2 * math.sin(TAU * f / 60.0 + 0.5)), "SK:Blink": blink(f, [40])}


CARRY = Clip("Carry", 60, loop=True, keys=[(0, CARRY_POSE)], overlay=_carry_ov, props=[("LogPair", "Carry_Socket", 0, 60)],
             notes="Hugging a two-handed item at Carry_Socket. Also usable as an upper-body layer over Walk/Run.")

PUT_DOWN = Clip("Put_Down", 44, keys=[
    (0, CARRY_POSE), (10, M(CARRY_POSE, {"Hips@loc": (0, 0.02, -0.04), "Spine": dict(fwd=12)})),
    (21, M(REACH_LOW, HANDS_GRIP)), (27, REACH_LOW),
    (36, M(STAND, {"Hips@loc": (0, 0.01, -0.02), "Spine": dict(fwd=6)})), (44, STAND),
], defaults={"IK:ik_arm_L": 0, "IK:ik_arm_R": 0},
    props=[("LogPair", "Carry_Socket", 0, 23)], world=["LogPile"],
    events=[(24, "OnPropDetach", "Carry_Socket")],
    notes="Carry -> squat and place the item ~0.17 m high in front -> stand.")

# ------------------------------------------------------------------ Seated drink / eat (root = seat surface)
SIT_DZ = -0.140   # seated shoulders are 0.14 m lower than standing


def sit_hand(side, p, **kw):
    return hand_ik(side, (p[0], p[1] - 0.01, p[2] + SIT_DZ), **kw)


SIT_CUP_LOW = M(SIT, sit_hand("R", (-0.06, -0.12, 0.31), inward=110), R_GRIP, sit_hand("L", (0.06, -0.11, 0.30), inward=110))
SIT_CUP_CHIN = M(SIT, sit_hand("R", (-0.045, -0.125, 0.395), inward=120, tilt=-5), R_GRIP,
                 sit_hand("L", (0.05, -0.12, 0.36), inward=125, tilt=-10))
SIT_SIP = M(SIT_CUP_CHIN, sit_hand("R", (-0.04, -0.13, 0.405), inward=120, tilt=-32), {"Head": dict(fwd=12), "Neck": dict(fwd=4)})

SIT_DRINK = Clip("Sit_Drink", 96, keys=[
    (0, SIT_CUP_LOW), (14, SIT_CUP_CHIN), (24, SIT_SIP), (38, SIT_SIP), (46, SIT_CUP_CHIN), (54, SIT_SIP), (64, SIT_SIP),
    (74, M(SIT_CUP_LOW, {"Head": dict(fwd=-6), "Spine": dict(fwd=-3)})), (96, SIT_CUP_LOW),
], overlay=lambda f: {"SK:Mouth_Open": 0.35 * (window(f, 24, 38, 4) + window(f, 54, 64, 4)),
                      "SK:Eyes_Happy": window(f, 70, 90, 5), "SK:Mouth_Smile": window(f, 70, 92, 5),
                      "SK:Blink": 0.6 * (window(f, 26, 36, 3) + window(f, 56, 62, 3))},
    props=[("Mug", "RightHand_Socket", 0, 96)], root_frame="seat", world=["Seat"],
    notes="Seated: two sips from a mug in the right hand, happy 'ahh'.")

COOKIE_MOUTH = M(SIT, sit_hand("R", (-0.04, -0.135, 0.40), inward=125, tilt=-10), R_GRIP, {"Head": dict(fwd=12)})
SIT_EAT = Clip("Sit_Eat", 96, keys=[
    (0, M(SIT_CUP_LOW, {})), (14, COOKIE_MOUTH), (20, M(COOKIE_MOUTH, {"Head": dict(fwd=16)})),
    (30, COOKIE_MOUTH), (44, COOKIE_MOUTH), (50, M(COOKIE_MOUTH, {"Head": dict(fwd=16)})), (60, COOKIE_MOUTH),
    (76, SIT_CUP_LOW), (96, SIT_CUP_LOW),
], overlay=lambda f: {"SK:Mouth_Open": 0.9 * (window(f, 16, 20, 2) + window(f, 46, 50, 2)),
                      "Head": dict(fwd=2 * math.sin(TAU * f / 8.0) * (window(f, 22, 42, 3) + window(f, 52, 72, 3))),
                      "SK:Mouth_Happy": 0.5 * (window(f, 24, 40, 3) + window(f, 54, 70, 3)),
                      "SK:Eyes_Happy": window(f, 24, 42, 4) + window(f, 54, 86, 4)},
    props=[("Cookie", "RightHand_Socket", 0, 96)], root_frame="seat", world=["Seat"],
    notes="Seated: two bites of a snack, chewing with happy eyes.")

# ------------------------------------------------------------------ Cover_Blanket (lying, pull the blanket up to the chin)
REACH_BLANKET = M(LIE, {"*:UpperArm": dict(down=40, fwd=60), "*:LowerArm": dict(bend=15), "*:Hand": dict(down=25),
                        "Neck": dict(fwd=14), "Head": dict(fwd=22), "Chest": dict(fwd=8)}, HANDS_GRIP)
PULL_HIGH = M(LIE, {"*:UpperArm": dict(down=20, fwd=55), "*:LowerArm": dict(bend=95), "*:Hand": dict(down=10)}, HANDS_GRIP)
COVER_BLANKET = Clip("Cover_Blanket", 54, keys=[
    (0, LIE), (12, REACH_BLANKET), (16, REACH_BLANKET), (34, PULL_HIGH), (42, M(PULL_HIGH, {"Chest": dict(fwd=-2)})),
    (54, LIE),
], overlay=lambda f: {"SK:Mouth_Smile": window(f, 34, 54, 6), "SK:Eyes_Happy": window(f, 36, 46, 4),
                      "SK:Blink": sm(44, 54, f)},
    curves={"BlanketFold": [(0, 1), (16, 1), (34, 0), (54, 0)], "BlanketCover": [(0, 0), (16, 0), (34, 1), (54, 1)]},
    root_frame="bed", world=["Bed"],
    notes="Lying in bed (Lie_Down -> Cover_Blanket -> Sleep): grab the folded blanket and pull it up to the chest. "
          "BlanketFold/BlanketCover curves drive the bed blanket blend shapes (BedBlanket component).")

CLIPS = [STRETCH, WAVE, TURN_L, TURN_R, SLEEP, LIE_DOWN, BED_SCOOT_IN, BED_SCOOT_OUT, COVER_BLANKET, WAKE_UP, PICK_UP, CARRY, PUT_DOWN, SIT_DRINK, SIT_EAT]
