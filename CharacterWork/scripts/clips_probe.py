"""Static pose probes for tuning (Probe_* actions are never exported)."""
from animlib import Clip
from poses import *

CLIPS = [
    Clip("Probe_Hug", 2, keys=[(0, M(STAND, HUG, HANDS_GRIP))], props=[("LogPair", "Carry_Socket", 0, 9)], secondary=False),
    Clip("Probe_CupSip", 2, keys=[(0, M(STAND, CUP_R, R_GRIP, BOW_SIP, L_SUPPORT))], props=[("Mug", "RightHand_Socket", 0, 9)], secondary=False),
    Clip("Probe_CupLow", 2, keys=[(0, M(STAND, CUP_R_LOW, R_GRIP))], props=[("Mug", "RightHand_Socket", 0, 9)], secondary=False),
    Clip("Probe_Squat", 2, keys=[(0, SQUAT)], world=["Cat"], secondary=False),
]
