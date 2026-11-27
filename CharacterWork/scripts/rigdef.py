"""Skeleton definition (Blender space: Z up, character faces -Y, character LEFT = +X).
Deform/export bones use Unity Humanoid names. CTRL_* bones are animation controls (not exported)."""
from mathutils import Vector

# name: (head, tail, parent, deform)
L = {}


def add(name, head, tail, parent, deform=True):
    L[name] = (Vector(head), Vector(tail), parent, deform)


add("Root", (0, 0, 0), (0, 0.12, 0), None)
add("Hips", (0, -0.004, 0.212), (0, -0.004, 0.27), "Root")
add("Spine", (0, -0.004, 0.27), (0, -0.002, 0.335), "Hips")
add("Chest", (0, -0.002, 0.335), (0, 0.0, 0.42), "Spine")
add("Neck", (0, 0.0, 0.42), (0, 0.0, 0.455), "Chest")
add("Head", (0, 0.0, 0.455), (0, 0.0, 0.76), "Neck")

# --- left side (mirrored to Right automatically)
SIDE = {}


def addL(name, head, tail, parent, deform=True):
    SIDE[name] = (Vector(head), Vector(tail), parent, deform)


addL("Shoulder", (0.02, -0.002, 0.405), (0.085, -0.002, 0.40), "Chest")
addL("UpperArm", (0.085, -0.002, 0.40), (0.158, -0.006, 0.36), "Shoulder")
addL("LowerArm", (0.158, -0.006, 0.36), (0.218, -0.008, 0.335), "UpperArm")
addL("Hand", (0.218, -0.008, 0.335), (0.262, -0.008, 0.330), "LowerArm")
addL("ThumbProximal", (0.238, -0.022, 0.324), (0.254, -0.036, 0.317), "Hand")
addL("ThumbIntermediate", (0.254, -0.036, 0.317), (0.268, -0.046, 0.312), "ThumbProximal")
addL("IndexProximal", (0.262, -0.008, 0.330), (0.292, -0.008, 0.328), "Hand")
addL("IndexIntermediate", (0.292, -0.008, 0.328), (0.322, -0.006, 0.326), "IndexProximal")
addL("Hand_Socket", (0.272, -0.036, 0.322), (0.272, -0.066, 0.322), "Hand")
addL("UpperLeg", (0.062, -0.004, 0.205), (0.064, -0.010, 0.128), "Hips")
addL("LowerLeg", (0.064, -0.010, 0.128), (0.064, 0.002, 0.052), "UpperLeg")
addL("Foot", (0.064, 0.002, 0.052), (0.064, -0.042, 0.018), "LowerLeg")
addL("Toes", (0.064, -0.042, 0.018), (0.064, -0.072, 0.018), "Foot")
# secondary (hair / ribbons / clothes)
addL("Hair_Side_01", (0.19, -0.13, 0.70), (0.215, -0.15, 0.58), "Head")
addL("Hair_Side_02", (0.215, -0.15, 0.58), (0.215, -0.15, 0.47), "Hair_Side_01")
addL("Twintail_01", (0.235, 0.12, 0.60), (0.29, 0.13, 0.52), "Head")
addL("Twintail_02", (0.29, 0.13, 0.52), (0.315, 0.11, 0.43), "Twintail_01")
addL("TailRibbon", (0.27, 0.15, 0.545), (0.33, 0.20, 0.545), "Twintail_01")
addL("Skirt_Side", (0.11, -0.004, 0.27), (0.245, -0.004, 0.13), "Hips")
addL("Skirt_FrontSide", (0.075, -0.085, 0.27), (0.17, -0.19, 0.13), "Hips")
addL("Skirt_BackSide", (0.075, 0.07, 0.27), (0.17, 0.16, 0.13), "Hips")
# controls
# IK controls share the rest orientation of the bone they drive (Copy Rotation stays neutral at rest)
addL("CTRL_Foot_IK", (0.064, 0.002, 0.052), (0.064, -0.042, 0.018), "Root", False)
addL("CTRL_Knee_Pole", (0.064, -0.30, 0.13), (0.064, -0.33, 0.13), "Root", False)
addL("CTRL_Hand_IK", (0.218, -0.008, 0.335), (0.262, -0.008, 0.330), "Root", False)
addL("CTRL_Elbow_Pole", (0.158, 0.25, 0.36), (0.158, 0.28, 0.36), "Root", False)

# center secondary
add("Hair_Front", (0.0, -0.17, 0.83), (0.0, -0.265, 0.71), "Head")
add("Hair_Back_01", (0.0, 0.19, 0.72), (0.0, 0.25, 0.60), "Head")
add("Hair_Back_02", (0.0, 0.25, 0.60), (0.0, 0.245, 0.47), "Hair_Back_01")
add("HeadBow", (-0.19, -0.21, 0.735), (-0.25, -0.255, 0.74), "Head")
add("Skirt_Front", (0.0, -0.10, 0.27), (0.0, -0.215, 0.13), "Hips")
add("Carry_Socket", (0.0, -0.155, 0.355), (0.0, -0.185, 0.355), "Chest")   # two-handed items (logs, cat)
add("Cape_01",(0.0, 0.12, 0.40), (0.0, 0.165, 0.27), "Chest")
add("Cape_02", (0.0, 0.165, 0.27), (0.0, 0.20, 0.14), "Cape_01")


def mirror(v):
    return Vector((-v.x, v.y, v.z))


def full():
    """Return ordered list of (name, head, tail, parent, deform) with Left/Right expansion."""
    out = []
    for n, (h, t, p, d) in L.items():
        out.append((n, h, t, p, d))
    for side, f in (("Left", lambda v: v), ("Right", mirror)):
        for n, (h, t, p, d) in SIDE.items():
            nm = sname(n, side)
            pn = sname(p, side) if p in SIDE else p
            out.append((nm, f(h), f(t), pn, d))
    return out


def sname(n, side):
    """Unity humanoid style for body bones (LeftUpperArm), suffix style for extras (Twintail_01_L)."""
    if n.startswith("CTRL_"):
        return n + ("_L" if side == "Left" else "_R")
    if n in ("Shoulder", "UpperArm", "LowerArm", "Hand", "UpperLeg", "LowerLeg", "Foot", "Toes",
             "ThumbProximal", "ThumbIntermediate", "IndexProximal", "IndexIntermediate", "Hand_Socket"):
        return side + n
    return n + ("_L" if side == "Left" else "_R")


HUMANOID = ["Hips", "Spine", "Chest", "Neck", "Head"] + [s + n for s in ("Left", "Right") for n in (
    "Shoulder", "UpperArm", "LowerArm", "Hand", "UpperLeg", "LowerLeg", "Foot", "Toes",
    "ThumbProximal", "ThumbIntermediate", "IndexProximal", "IndexIntermediate")]
