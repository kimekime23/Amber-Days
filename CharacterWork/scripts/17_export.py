"""Stage 4 ??export.
 - export/Blender/AmberGirl_01_Retouched.blend, AmberGirl_02_Rigged_Animated.blend (texture packed)
 - export/Unity/AmberGirl.fbx                     character: mesh + deform skeleton (no controls), rest pose
 - export/Unity/Animations/AmberGirl@<Clip>.fbx   one take per file (skeleton + mesh for blend-shape curves)
 - export/Unity/AmberGirl_animations.json         clip manifest for the Unity importer (loop, events, curves)
 - copies everything into Assets/AmberDays/Art/Characters/AmberGirl/
"""
import bpy, os, sys, json, shutil
sys.path.insert(0, os.path.dirname(__file__))
import common as C, animlib as AL
from mathutils import Quaternion, Vector

ONLY = None
if "--" in sys.argv and "--only" in sys.argv:
    ONLY = set(sys.argv[sys.argv.index("--only") + 1].split(","))
CHAR = "--char" in sys.argv          # with --only: also re-export the character FBX (mesh / UV changes)
UNITY_DIR = os.path.join(os.path.dirname(C.W), "Assets", "AmberDays", "Art", "Characters", "AmberGirl")
OUT = os.path.join(C.EXPORT, "Unity")
ANIM = os.path.join(OUT, "Animations")
BL = os.path.join(C.EXPORT, "Blender")
for d in (OUT, ANIM, BL):
    os.makedirs(d, exist_ok=True)

# ---------------------------------------------------------------- blend deliverables
for src, dst in ((() if ONLY else (("01_retouched.blend", "AmberGirl_01_Retouched.blend"),)) + (("03_animated.blend", "AmberGirl_02_Rigged_Animated.blend"),)):
    bpy.ops.wm.open_mainfile(filepath=os.path.join(C.BLEND, src))
    for a in [a for a in bpy.data.actions if a.name.startswith("Probe_")]:
        bpy.data.actions.remove(a)
    bpy.ops.file.pack_all()
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(BL, dst), copy=True)

bpy.ops.wm.open_mainfile(filepath=os.path.join(C.BLEND, "03_animated.blend"))
rig = bpy.data.objects["AmberGirl_Rig"]
mesh = bpy.data.objects["AmberGirl"]
sc = bpy.context.scene
sc.render.fps = AL.FPS
for o in list(bpy.data.objects):
    if o not in (rig, mesh):
        bpy.data.objects.remove(o)
for a in [a for a in bpy.data.actions if a.name.startswith("Probe_")]:
    bpy.data.actions.remove(a)
# outfit faces -> material slot 1 so Unity can hide the everyday outfit (other outfits, e.g. pajamas; CharacterOutfit.cs)
if len(mesh.data.materials) == 1:
    m_out = mesh.data.materials[0].copy()
    m_out.name = "M_AmberGirl_Outfit"
    mesh.data.materials.append(m_out)
out_ids = {mesh.vertex_groups["PART_" + p].index for p in C.OUTFIT_PARTS if "PART_" + p in mesh.vertex_groups}
in_out = [any(g.group in out_ids and g.weight > 0.5 for g in v.groups) for v in mesh.data.vertices]
n_out = 0
for poly in mesh.data.polygons:
    poly.material_index = 1 if all(in_out[i] for i in poly.vertices) else 0
    n_out += poly.material_index
print("OUTFIT faces", n_out, "/", len(mesh.data.polygons))
# vertex groups that are not bones are only labels for the pipeline
for g in list(mesh.vertex_groups):
    if g.name.startswith("PART_"):
        mesh.vertex_groups.remove(g)
for kb in mesh.data.shape_keys.key_blocks:
    kb.value = 0.0
# The character faces Blender -Y; Unity (bake axis conversion) maps Blender +Y -> Unity +Z, so turn the rig
# 180 deg for export only -> the prefab faces local +Z like every other model in the project (verified in Unity).
import math
rig.rotation_euler = (0.0, 0.0, math.pi)


def select_export():
    for o in bpy.context.view_layer.objects:
        o.select_set(o in (rig, mesh))
    bpy.context.view_layer.objects.active = rig


COMMON = dict(use_selection=True, object_types={'ARMATURE', 'MESH'}, use_armature_deform_only=True,
              add_leaf_bones=False, apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', global_scale=1.0,
              axis_forward='-Z', axis_up='Y', use_mesh_modifiers=False, mesh_smooth_type='FACE',
              use_tspace=False, primary_bone_axis='Y', secondary_bone_axis='X', path_mode='STRIP',
              embed_textures=False, use_custom_props=False, bake_space_transform=False)

# ---------------------------------------------------------------- character
rig.animation_data.action = None
mesh.data.shape_keys.animation_data.action = None
for pb in rig.pose.bones:
    pb.rotation_quaternion = Quaternion(); pb.location = Vector()
sc.frame_set(0)
select_export()
if not ONLY or CHAR:
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, "AmberGirl.fbx"), bake_anim=False, **COMMON)
print("EXPORTED AmberGirl.fbx")

# ---------------------------------------------------------------- clips
manifest = {"fps": AL.FPS, "character": "AmberGirl.fbx", "clips": []}
acts = sorted([a for a in bpy.data.actions if "loop" in a and not a.name.startswith("Face_")], key=lambda a: a.name)
for act in acts:
    AL.assign(rig, mesh, act)
    T = int(act.frame_range[1])
    sc.frame_start, sc.frame_end = 0, T
    select_export()
    path = os.path.join(ANIM, f"AmberGirl@{act.name}.fbx")
    if not ONLY or act.name in ONLY:
      bpy.ops.export_scene.fbx(filepath=path, bake_anim=True, bake_anim_use_all_bones=True,
                             bake_anim_use_nla_strips=False, bake_anim_use_all_actions=False,
                             bake_anim_force_startend_keying=True, bake_anim_step=1.0,
                             bake_anim_simplify_factor=0.0, **COMMON)
    ev = json.loads(act.get("events", "[]"))
    cv = json.loads(act.get("curves", "{}"))
    manifest["clips"].append({
        "name": act.name, "file": f"Animations/AmberGirl@{act.name}.fbx", "frames": T,
        "seconds": round(T / AL.FPS, 4), "loop": bool(act["loop"]),
        "rootMotionRotation": bool(act.get("root_motion_rotation", False)),
        "rootFrame": act.get("root_frame", "floor"),
        "events": [{"time": round(f / T, 5), "function": fn, "param": p} for f, fn, p in ev],
        "curves": {k: [[round(f / T, 5), v] for f, v in pts] for k, pts in cv.items()},
        "props": [{"prop": p, "socket": s, "from": round(a / T, 4), "to": round(min(b, T) / T, 4)} for p, s, a, b in json.loads(act.get("props", "[]"))],
        "notes": act.get("notes", ""),
    })
    print("EXPORTED", act.name)
# footstep events for locomotion
for c in manifest["clips"]:
    if c["name"] == "Walk":
        c["events"] += [{"time": 0.0, "function": "OnFootstep", "param": "L"}, {"time": 0.5, "function": "OnFootstep", "param": "R"}]
    if c["name"] == "Run":
        c["events"] += [{"time": 0.0, "function": "OnFootstep", "param": "L"}, {"time": 0.5, "function": "OnFootstep", "param": "R"}]
from clips_core import WALK_SPEED, RUN_SPEED
manifest["nativeSpeeds"] = {"Walk": round(WALK_SPEED, 4), "Run": round(RUN_SPEED, 4)}
json.dump(manifest, open(os.path.join(OUT, "AmberGirl_animations.json"), "w", encoding="utf-8"), indent=1, ensure_ascii=False)

# texture
tex_src = os.path.join(C.EXPORT, "Textures", "T_AmberGirl_BaseColor.png")
os.makedirs(os.path.join(OUT, "Textures"), exist_ok=True)
shutil.copy2(tex_src, os.path.join(OUT, "Textures", "T_AmberGirl_BaseColor.png"))

# ---------------------------------------------------------------- copy into the Unity project
os.makedirs(os.path.join(UNITY_DIR, "Animations"), exist_ok=True)
os.makedirs(os.path.join(UNITY_DIR, "Textures"), exist_ok=True)
if not ONLY or CHAR:
    shutil.copy2(os.path.join(OUT, "AmberGirl.fbx"), os.path.join(UNITY_DIR, "AmberGirl.fbx"))
shutil.copy2(os.path.join(OUT, "Textures", "T_AmberGirl_BaseColor.png"), os.path.join(UNITY_DIR, "Textures", "T_AmberGirl_BaseColor.png"))
shutil.copy2(os.path.join(OUT, "AmberGirl_animations.json"), os.path.join(UNITY_DIR, "AmberGirl_animations.json"))
for f in os.listdir(ANIM):
    if ONLY and f.replace("AmberGirl@", "").replace(".fbx", "") not in ONLY:
        continue
    shutil.copy2(os.path.join(ANIM, f), os.path.join(UNITY_DIR, "Animations", f))
print("DONE", len(manifest["clips"]), "clips")
