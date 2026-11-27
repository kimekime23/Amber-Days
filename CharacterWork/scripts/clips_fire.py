"""Fireplace & cooking. Kneeling clips start/end in the KNEEL pose (enter with Kneel_Down, leave with Kneel_Up).
Fireplace opening assumed ~0.4 m in front of the root, hearth floor level."""
import math
from animlib import Clip
from poses import *
from clips_life import HUG_IK, CUP_CHIN_R, CUP_BELLY_R, SIP_TILT

TAU = 2 * math.pi
KDZ = -0.128      # kneeling hips drop (shoulders roughly follow)


def k_hand(side, p, **kw):
    return hand_ik(side, (p[0], p[1] + 0.02, p[2] + KDZ), **kw)


KNEEL_HUG = M(KNEEL, hands_ik((0.055, -0.105, 0.36 + KDZ), inward=120), HANDS_GRIP)
KNEEL_REACH = M(KNEEL, {"Spine": dict(fwd=30), "Chest": dict(fwd=14), "Head": dict(fwd=-10), "Hips@loc": (0, 0.0, -0.12)},
                hands_ik((0.05, -0.19, 0.16), inward=100, tilt=20), HANDS_GRIP)

ADD_FIREWOOD = Clip("Add_Firewood", 52, keys=[
    (0, KNEEL_HUG), (10, M(KNEEL_HUG, {"Spine": dict(fwd=-4), "Chest": dict(fwd=-4)})),
    (20, KNEEL_REACH), (26, M(KNEEL_REACH, hands_ik((0.06, -0.20, 0.155), inward=95, tilt=30))),
    (32, M(KNEEL, {"Spine": dict(fwd=10)}, hands_ik((0.04, -0.13, 0.22), inward=110))),
    (37, M(KNEEL, {"Spine": dict(fwd=8)}, hands_ik((0.012, -0.13, 0.23), inward=120))),   # clap
    (41, M(KNEEL, {"Spine": dict(fwd=8)}, hands_ik((0.04, -0.13, 0.23), inward=110))),
    (44, M(KNEEL, {"Spine": dict(fwd=8)}, hands_ik((0.012, -0.13, 0.23), inward=120))),   # clap
    (52, KNEEL),
], defaults={"IK:ik_leg_L": 0, "IK:ik_leg_R": 0, "IK:ik_arm_L": 0, "IK:ik_arm_R": 0},
    overlay=lambda f: {"SK:Mouth_Smile": window(f, 34, 52, 5), "SK:Eyes_Happy": 0.7 * window(f, 36, 48, 4)},
    props=[("LogPair", "Carry_Socket", 0, 25)], world=["Fireplace"],
    events=[(25, "OnPropDetach", "Carry_Socket"), (26, "OnInteractionHit", "LogIntoFire")],
    notes="Kneeling: push the hugged logs into the hearth (release f25), dust off hands with two claps.")

STRIKE_R = lambda dx: k_hand("R", (-0.05 + dx, -0.12, 0.33), inward=110, tilt=-10)
LIGHT_FIRE = Clip("Light_Fire", 78, keys=[
    (0, KNEEL), (10, M(KNEEL, STRIKE_R(0.0), R_GRIP, hand_ik("L", (0.03, -0.11, 0.33 + KDZ), inward=120), L_GRIP)),
    (40, M(KNEEL, STRIKE_R(0.0), R_GRIP, hand_ik("L", (0.03, -0.11, 0.33 + KDZ), inward=120), L_GRIP)),
    (46, M(KNEEL, {"Spine": dict(fwd=30), "Chest": dict(fwd=12), "Hips@loc": (0, 0.0, -0.12)},
           hand_ik("R", (-0.03, -0.19, 0.165), inward=100, tilt=25), R_GRIP)),
    (54, M(KNEEL, {"Spine": dict(fwd=30), "Chest": dict(fwd=12), "Hips@loc": (0, 0.0, -0.12)},
           hand_ik("R", (-0.03, -0.195, 0.16), inward=100, tilt=25), R_GRIP)),
    (62, M(KNEEL, {"Spine": dict(fwd=-4), "Head": dict(fwd=-6)}, k_hand("R", (-0.09, -0.06, 0.35), inward=60, tilt=-20), R_GRIP)),
    (78, KNEEL),
], defaults={"IK:ik_leg_L": 0, "IK:ik_leg_R": 0, "IK:ik_arm_L": 0, "IK:ik_arm_R": 0},
    overlay=lambda f: {
        # quick strikes 0.5 s .. 1.4 s (15..42)
        "CTRL_Hand_IK_R@pos": (-0.05 + 0.03 * math.sin(TAU * f / 5.0), -0.10 + 0.012 * math.cos(TAU * f / 5.0), 0.33 + KDZ + 0.02)
        if 15 <= f <= 40 else None,
        "SK:Eyes_Happy": window(f, 46, 70, 4), "SK:Mouth_Smile": window(f, 44, 76, 4), "SK:Mouth_Open": 0.4 * window(f, 42, 47, 2),
        "R:Hand": dict(down=10 * math.sin(TAU * f / 4.0) * window(f, 62, 70, 2))},
    props=[("Match", "RightHand_Socket", 6, 70)], world=["Fireplace"],
    events=[(21, "OnInteractionHit", "Spark"), (28, "OnInteractionHit", "Spark"), (36, "OnInteractionHit", "Spark"),
            (44, "OnInteractionHit", "Ignite")],
    notes="Kneeling: strike a match (fast strokes 0.5-1.4 s), touch it to the kindling (ignite 1.45 s), happy eyes, shake it out.")

ROAST_POSE = M(KNEEL, {"Spine": dict(fwd=12), "Chest": dict(fwd=4), "Head": dict(fwd=6)},
               hand_ik("R", (-0.03, -0.16, 0.21), inward=95, tilt=15), R_GRIP,
               hand_ik("L", (0.06, -0.06, 0.21), inward=60))


def _roast_ov(f):
    s = math.sin(TAU * f / 60.0)
    return {"CTRL_Hand_IK_R@rot": hrot(yaw=95, tilt=15, roll=-30 * s), "Hips@loc": (0.003 * s, 0, 0),
            "Head": dict(lean=3 * math.sin(TAU * f / 60.0 + 1)), "SK:Blink": blink(f, [45]),
            "SK:Mouth_Smile": 0.4}


ROAST_FOOD = Clip("Roast_Food", 60, loop=True, keys=[(0, ROAST_POSE)], overlay=_roast_ov,
                  defaults={"IK:ik_leg_L": 0, "IK:ik_leg_R": 0},
                  props=[("Skewer", "RightHand_Socket", 0, 60)], world=["Fireplace"],
                  notes="Kneeling loop: skewer held into the fire, slowly turning it.")

FLIP_FOOD = Clip("Flip_Food", 30, keys=[
    (0, ROAST_POSE), (8, M(ROAST_POSE, hand_ik("R", (-0.035, -0.14, 0.24), inward=95, tilt=0))),
    (15, M(ROAST_POSE, hand_ik("R", (-0.035, -0.14, 0.25), inward=95, tilt=0, roll=180))),
    (22, M(ROAST_POSE, hand_ik("R", (-0.03, -0.16, 0.21), inward=95, tilt=15, roll=180))),
    (30, M(ROAST_POSE, hand_ik("R", (-0.03, -0.16, 0.21), inward=95, tilt=15, roll=0))),
], defaults={"IK:ik_leg_L": 0, "IK:ik_leg_R": 0},
    overlay=lambda f: {"SK:Mouth_Open": 0.5 * window(f, 8, 16, 2), "SK:Eyes_Happy": window(f, 18, 30, 3)},
    props=[("Skewer", "RightHand_Socket", 0, 30)], world=["Fireplace"], events=[(15, "OnInteractionHit", "Flip")],
    notes="Kneeling: lift the skewer, flip it with a wrist twist, put it back. Starts/ends in Roast_Food pose.")

FOOD_LOW = M(STAND, hand_ik("R", (-0.06, -0.12, 0.31), inward=110), R_GRIP)
FOOD_MOUTH = M(STAND, hand_ik("R", (-0.04, -0.135, 0.40), inward=125, tilt=-10), R_GRIP, {"Head": dict(fwd=12)})
EAT_FOOD = Clip("Eat_Food", 84, keys=[
    (0, FOOD_LOW), (14, FOOD_MOUTH), (20, M(FOOD_MOUTH, {"Head": dict(fwd=17)})), (28, FOOD_MOUTH),
    (52, FOOD_MOUTH), (64, M(FOOD_LOW, {"Hips@loc": (0, 0, -0.008)})), (72, M(FOOD_LOW, {"Hips@loc": (0, 0, 0.0)})), (84, FOOD_LOW),
], overlay=lambda f: {"SK:Mouth_Open": 0.95 * window(f, 15, 20, 2),
                      "Head": dict(fwd=2.5 * math.sin(TAU * f / 8.0) * window(f, 24, 50, 3)),
                      "SK:Mouth_Happy": 0.6 * window(f, 24, 50, 3),
                      "SK:Eyes_Happy": window(f, 26, 74, 4), "SK:Mouth_Smile": window(f, 52, 80, 4),
                      "Hips@loc": (0, 0, -0.012 * abs(math.sin(TAU * f / 16.0)) * window(f, 56, 76, 3))},
    props=[("Skewer", "RightHand_Socket", 0, 84)],
    events=[(18, "OnInteractionHit", "Bite")],
    notes="Standing: bite the roasted food, chew, little happy bounce (interactions: food.eat).")

POUR = M(STAND, hand_ik("L", (0.03, -0.12, 0.31), inward=120), L_GRIP,
         hand_ik("R", (-0.06, -0.13, 0.37), inward=100), R_GRIP, {"Head": dict(fwd=10), "Spine": dict(fwd=4)})
POUR_TILT = M(POUR, hand_ik("R", (-0.05, -0.135, 0.37), inward=100, tilt=-10, roll=-40))
POUR_DRINK = Clip("Pour_Drink", 80, keys=[
    (0, M(STAND, hand_ik("L", (0.05, -0.10, 0.30), inward=110), L_GRIP, hand_ik("R", (-0.07, -0.10, 0.30), inward=90), R_GRIP)),
    (14, POUR), (24, POUR_TILT), (52, POUR_TILT), (60, POUR),
    (80, M(STAND, hand_ik("L", (0.05, -0.10, 0.30), inward=110), L_GRIP, hand_ik("R", (-0.07, -0.10, 0.30), inward=90), R_GRIP)),
], overlay=lambda f: {"SK:Mouth_Smile": window(f, 20, 70, 6), "SK:Blink": blink(f, [40])},
    props=[("Mug", "LeftHand_Socket", 0, 80), ("Kettle", "RightHand_Socket", 0, 80)],
    events=[(24, "OnInteractionHit", "PourStart"), (52, "OnInteractionHit", "PourEnd")],
    notes="Standing: mug in the left hand, kettle in the right, pour 0.8-1.7 s.")

DRINK = Clip("Drink", 80, keys=[
    (0, M(STAND, CUP_BELLY_R, L_SUPPORT)), (12, M(STAND, CUP_CHIN_R)),
    (20, M(STAND, CUP_CHIN_R, SIP_TILT, {"Head": dict(fwd=12), "Neck": dict(fwd=4)})),
    (40, M(STAND, CUP_CHIN_R, SIP_TILT, {"Head": dict(fwd=12), "Neck": dict(fwd=4)})),
    (50, M(STAND, CUP_CHIN_R, {"Head": dict(fwd=-8), "Chest": dict(fwd=-4)})),
    (66, M(STAND, CUP_BELLY_R)), (80, M(STAND, CUP_BELLY_R)),
], overlay=lambda f: {"SK:Mouth_Open": 0.35 * window(f, 20, 40, 3), "SK:Blink": 0.6 * window(f, 22, 38, 3),
                      "SK:Eyes_Happy": window(f, 44, 70, 4), "SK:Mouth_Happy": 0.7 * window(f, 44, 60, 4),
                      "SK:Mouth_Smile": window(f, 58, 78, 4)},
    props=[("Mug", "RightHand_Socket", 0, 80)],
    events=[(30, "OnInteractionHit", "Sip")],
    notes="Standing: sip from the mug, 'ahh' with happy eyes (interactions: mug.drink).")

def _kneel_idle_ov(f):
    b = math.sin(TAU * f / 45.0)
    return {"Spine": dict(fwd=0.8 * b), "Chest": dict(fwd=-1.0 * b), "*:Shoulder": dict(down=-1 * b),
            "Head": dict(lean=3 * math.sin(TAU * f / 90.0), turn=4 * math.sin(TAU * f / 90.0 + 1)),
            "SK:Blink": blink(f, [50]), "SK:Mouth_Smile": 0.3}


KNEEL_IDLE = Clip("Kneel_Idle", 90, loop=True, keys=[(0, KNEEL)], overlay=_kneel_idle_ov,
                  defaults={"IK:ik_leg_L": 0, "IK:ik_leg_R": 0},
                  notes="Kneeling (sitting on the heels) breathing loop - the resting state between fireplace actions.")

CLIPS = [KNEEL_IDLE, ADD_FIREWOOD, LIGHT_FIRE, ROAST_FOOD, FLIP_FOOD, EAT_FOOD, POUR_DRINK, DRINK]
