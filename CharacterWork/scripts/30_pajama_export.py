"""Export the pajama outfit for Unity.  in: blend/04_pajama.blend (28_pajama)
 out: export/Unity/AmberGirl_Pajama.fbx  (deform skeleton + AmberGirl_Pajama / _PajamaSlippers / _PajamaSocks, rest pose)
      export/Unity/Textures/T_AmberGirl_Pajama_BaseColor.jpg
      -> copied to Assets/AmberDays/Resources/Characters/ (loaded at runtime by CharacterOutfit.cs)
Same FBX settings and 180 deg rig turn as 17_export, so the bind poses match AmberGirl.fbx bone for bone
(Unity rebinds the outfit meshes onto the player's skeleton by bone name)."""
import bpy, os, sys, math, shutil
sys.path.insert(0, os.path.dirname(__file__))
import common as C

UNITY_DIR = os.path.join(os.path.dirname(C.W), "Assets", "AmberDays", "Resources", "Characters")
OUT = os.path.join(C.EXPORT, "Unity")
os.makedirs(os.path.join(OUT, "Textures"), exist_ok=True)
os.makedirs(UNITY_DIR, exist_ok=True)

bpy.ops.wm.open_mainfile(filepath=os.path.join(C.BLEND, "04_pajama.blend"))
rig = bpy.data.objects["AmberGirl_Rig"]
parts = [bpy.data.objects[n] for n in ("AmberGirl_Pajama", "AmberGirl_PajamaSlippers", "AmberGirl_PajamaSocks")]
for o in list(bpy.data.objects):
    if o is not rig and o not in parts:
        bpy.data.objects.remove(o)
for a in list(bpy.data.actions):
    bpy.data.actions.remove(a)
rig.animation_data_clear()
for pb in rig.pose.bones:
    pb.rotation_quaternion = (1, 0, 0, 0); pb.location = (0, 0, 0); pb.scale = (1, 1, 1)
mat = parts[0].data.materials[0]
mat.name = "M_AmberGirl_Pajama"
# texture: the Tripo .fbm jpg
img = next((n.image for n in mat.node_tree.nodes if n.type == 'TEX_IMAGE' and n.image), None)
src = bpy.path.abspath(img.filepath) if img else None
print("TEXTURE", src)
rig.rotation_euler = (0.0, 0.0, math.pi)
bpy.context.view_layer.update()
for o in bpy.context.view_layer.objects:
    o.select_set(o is rig or o in parts)
bpy.context.view_layer.objects.active = rig
path = os.path.join(OUT, "AmberGirl_Pajama.fbx")
bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'ARMATURE', 'MESH'}, use_armature_deform_only=True,
                         add_leaf_bones=False, apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', global_scale=1.0,
                         axis_forward='-Z', axis_up='Y', use_mesh_modifiers=False, mesh_smooth_type='FACE',
                         use_tspace=False, primary_bone_axis='Y', secondary_bone_axis='X', path_mode='STRIP',
                         embed_textures=False, use_custom_props=False, bake_space_transform=False, bake_anim=False)
tex = os.path.join(OUT, "Textures", "T_AmberGirl_Pajama_BaseColor.jpg")
if src and os.path.exists(src):
    shutil.copy2(src, tex)
shutil.copy2(path, os.path.join(UNITY_DIR, "AmberGirl_Pajama.fbx"))
if os.path.exists(tex):
    shutil.copy2(tex, os.path.join(UNITY_DIR, "T_AmberGirl_Pajama_BaseColor.jpg"))
print("EXPORTED", path)
