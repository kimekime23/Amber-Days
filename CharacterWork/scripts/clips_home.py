"""Indoor life: book, window, desk."""
import math
from animlib import Clip
from poses import *

TAU = 2 * math.pi
BOOK_HOLD = M(STAND, hands_ik((0.06, -0.12, 0.37), inward=115, tilt=-15), HANDS_GRIP,
              {"Head": dict(fwd=14), "Neck": dict(fwd=4), "Chest": dict(fwd=-2)})
BOOK_CLOSED = M(STAND, hand_ik("L", (0.05, -0.115, 0.33), inward=115, tilt=-10), L_GRIP, {"Head": dict(fwd=8)})


def _read_ov(f):
    flip = window(f, 66, 84, 4)
    return {"CTRL_Hand_IK_R@pos": (-0.06 + 0.09 * sm(66, 76, f) * (1 - sm(80, 88, f)), -0.13 - 0.015 * flip, 0.37 + 0.02 * flip),
            "Head": dict(turn=4 * math.sin(TAU * f / 40.0), lean=3 * math.sin(TAU * f / 120.0)),
            "Chest": dict(fwd=0.8 * math.sin(TAU * f / 60.0)), "SK:Blink": blink(f, [30, 100]),
            "SK:Mouth_Smile": 0.4 + 0.4 * window(f, 86, 110, 6)}


READ_BOOK = Clip("Read_Book", 120, loop=True, keys=[(0, BOOK_HOLD)], overlay=_read_ov,
                 props=[("BookOpen", "Carry_Socket", 0, 120)], events=[(74, "OnInteractionHit", "PageTurn")],
                 notes="Standing loop: reading an open book held with both hands, page turn at 2.5 s. Usable as upper-body layer when seated.")

OPEN_BOOK = Clip("Open_Book", 42, keys=[
    (0, BOOK_CLOSED), (12, M(BOOK_CLOSED, hand_ik("R", (-0.05, -0.12, 0.34), inward=115))),
    (22, M(BOOK_HOLD, hand_ik("R", (-0.01, -0.13, 0.37), inward=120))), (42, BOOK_HOLD),
], defaults={"IK:ik_arm_R": 0},
    overlay=lambda f: {"SK:Mouth_Smile": window(f, 20, 42, 5)},
    props=[("BookClosed", "LeftHand_Socket", 0, 21), ("BookOpen", "Carry_Socket", 22, 42)],
    events=[(22, "OnPropSwap", "BookOpen")],
    notes="Closed book in the left hand -> open it with the right hand (swap to open-book prop at f22) -> reading pose.")

CLOSE_BOOK = Clip("Close_Book", 40, keys=[
    (0, BOOK_HOLD), (12, M(BOOK_HOLD, hand_ik("R", (0.0, -0.13, 0.375), inward=125))),
    (20, M(BOOK_CLOSED, hand_ik("R", (-0.03, -0.12, 0.34), inward=120))), (40, BOOK_CLOSED),
], defaults={"IK:ik_arm_R": 0},
    overlay=lambda f: {"SK:Eyes_Happy": window(f, 18, 34, 4), "SK:Mouth_Smile": window(f, 16, 40, 4)},
    props=[("BookOpen", "Carry_Socket", 0, 17), ("BookClosed", "LeftHand_Socket", 18, 40)],
    events=[(18, "OnPropSwap", "BookClosed")],
    notes="Reading pose -> close the book (swap at f18), hold it in the left hand.")

# window sill ~0.44 m high, its front edge 0.16 m ahead of the root, window/wall plane >= 0.47 m ahead (head clearance)
SILL = M(STAND, {"Spine": dict(fwd=8), "Chest": dict(fwd=2), "Head": dict(fwd=-12), "Hips@loc": (0, 0.0, 0.0)},
         hands_ik((0.075, -0.168, 0.43), inward=95, tilt=30), HANDS_RELAX,
         feet_at((0, 0, 0.024), (0, 0, 0.024)), {"CTRL_Foot_IK_L@rot": (20, 0, 0), "CTRL_Foot_IK_R@rot": (20, 0, 0)})


def _window_ov(f):
    look = math.sin(TAU * f / 120.0)
    return {"Head": dict(turn=22 * look, lean=-6 * look), "Chest": dict(turn=5 * look),
            "Hips@loc": (0.004 * look, 0, -0.004 * abs(math.sin(TAU * f / 60.0))),
            "SK:Eyes_Happy": 0.8 * window(f, 50, 70, 6), "SK:Mouth_Smile": 0.5 + 0.5 * window(f, 45, 75, 8),
            "SK:Blink": blink(f, [20, 96])}


LOOK_OUT_WINDOW = Clip("Look_Out_Window", 120, loop=True, keys=[(0, SILL)], overlay=_window_ov, world=["Window"],
                       notes="On tiptoes, hands on the sill (~0.44 m high, front edge 0.16 m ahead, window/wall plane >= 0.47 m ahead), looking left and right.")

# desk top ~0.215 m above the seat surface (root), front edge 0.15 m ahead (tummy touches the edge)
DESK = M(SIT, {"Spine": dict(fwd=17), "Chest": dict(fwd=5), "Head": dict(fwd=-2)},
         hand_ik("L", (0.07, -0.162, 0.222), inward=105, tilt=40), HANDS_RELAX,
         hand_ik("R", (-0.055, -0.158, 0.228), inward=110, tilt=35), R_GRIP)


def _write_ov(f):
    w = math.sin(TAU * f / 9.0)
    line = (f % 45) / 45.0
    return {"CTRL_Hand_IK_R@pos": (-0.072 + 0.036 * line, -0.158 + 0.004 * w, 0.228 + 0.003 * abs(w)),
            "Head": dict(turn=-6 + 8 * line, lean=3 * math.sin(TAU * f / 90.0)), "SK:Blink": blink(f, [60]),
            "SK:Mouth_Smile": 0.3}


WRITE_DESK = Clip("Write_Desk", 90, loop=True, keys=[(0, DESK)], overlay=_write_ov,
                  props=[("Pen", "RightHand_Socket", 0, 90)], root_frame="seat", world=["Seat", "Desk"],
                  notes="Seated at a desk (top ~0.215 m above the seat, front edge 0.15 m ahead), writing in the diary with the right hand.")

CLIPS = [READ_BOOK, OPEN_BOOK, CLOSE_BOOK, LOOK_OUT_WINDOW, WRITE_DESK]
