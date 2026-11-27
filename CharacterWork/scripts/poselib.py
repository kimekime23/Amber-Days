"""Semantic posing in body space, independent of bone rolls.
Body axes (Blender armature space): +X = character's left, -Y = forward, +Z = up.
Every rotation is expressed in the bone's *rest* frame relative to its parent, so values are
anatomical (e.g. UpperArm down=60 always lowers the arm toward the body)."""
import math
from mathutils import Euler, Matrix, Quaternion, Vector

ARM = ("Shoulder", "UpperArm", "LowerArm", "Hand", "ThumbProximal", "ThumbIntermediate",
       "IndexProximal", "IndexIntermediate")
LEG = ("UpperLeg", "LowerLeg", "Foot", "Toes")


def kind(name):
    for k in ARM:
        if name.endswith(k) and (name.startswith("Left") or name.startswith("Right")):
            return "arm"
    for k in LEG:
        if name.endswith(k) and (name.startswith("Left") or name.startswith("Right")):
            return "leg"
    return "center"


def side_sign(name):
    if name.startswith("Left") or name.endswith("_L"):
        return 1
    if name.startswith("Right") or name.endswith("_R"):
        return -1
    return 1


def body_euler(name, fwd=0, lean=0, turn=0, down=0, twist=0, bend=0, out=0, up=0, curl=0, x=0, y=0, z=0):
    """Return armature-space (x, y, z) degrees."""
    s = side_sign(name)
    k = kind(name)
    ax, ay, az = x, y * s, z * s     # raw values are mirrored for the right side
    if k == "center":
        ax += fwd; ay += lean * (1 if s > 0 else 1); az += turn
        # side secondaries (hair_L/R ...) mirror lean/turn
        if name.endswith("_R"):
            ay -= 2 * lean; az -= 2 * turn
    elif k == "arm":
        ay += s * down + s * curl
        az += -s * fwd - s * bend
        ax += s * twist
    elif k == "leg":
        ax += -fwd + bend - up
        ay += -s * out
        az += s * twist
    return ax, ay, az


def local_quat(pb, ex, ey, ez):
    R = Euler((math.radians(ex), math.radians(ey), math.radians(ez)), 'YXZ').to_matrix()
    M = pb.bone.matrix_local.to_3x3()
    return (M.inverted() @ R @ M).to_quaternion()


def rot(rig, name, **kw):
    pb = rig.pose.bones[name]
    pb.rotation_mode = 'QUATERNION'
    pb.rotation_quaternion = local_quat(pb, *body_euler(name, **kw))
    return pb


def expand(spec):
    """'*:UpperArm' -> LeftUpperArm & RightUpperArm, '*:Twintail_01' -> Twintail_01_L/_R."""
    out = {}
    for key, val in spec.items():
        if key.startswith("*:") or key.startswith("L:") or key.startswith("R:"):
            sides = {"*": ("Left", "Right"), "L": ("Left",), "R": ("Right",)}[key[0]]
            base = key[2:]
            for sd in sides:
                if kind("Left" + base) in ("arm", "leg") or base.endswith("Socket"):
                    out[sd + base] = val
                else:
                    out[base + ("_L" if sd == "Left" else "_R")] = val
        else:
            out[key] = val
    return out


def apply_pose(rig, spec, reset=True):
    if reset:
        for pb in rig.pose.bones:
            pb.rotation_mode = 'QUATERNION'
            pb.rotation_quaternion = Quaternion()
            pb.location = Vector()
    for name, kw in expand(spec).items():
        if name == "Hips@loc":
            continue
        if name not in rig.pose.bones:
            continue
        rot(rig, name, **kw)
    if "Hips@loc" in spec:
        set_loc(rig, "Hips", Vector(spec["Hips@loc"]), relative=True)


def set_loc(rig, name, vec, relative=False):
    """Set pose-bone location from an armature-space offset (relative) or absolute world position
    (only valid for bones whose parents are at rest, e.g. CTRL_* under Root)."""
    pb = rig.pose.bones[name]
    M = pb.bone.matrix_local.to_3x3()
    off = vec if relative else vec - pb.bone.head_local
    pb.location = M.inverted() @ off
    return pb


def set_ctrl(rig, name, pos, euler=(0, 0, 0)):
    pb = set_loc(rig, name, Vector(pos))
    pb.rotation_mode = 'QUATERNION'
    pb.rotation_quaternion = local_quat(pb, *euler)
    return pb
