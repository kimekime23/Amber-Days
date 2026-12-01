"""Arm stretch check: close-up renders of the left arm in several clips + edge-stretch statistics."""
import bpy, os, sys, bmesh
sys.path.insert(0, os.path.dirname(__file__))
import renderlib as rl, animlib as AL
argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
tag = argv[0] if argv else "a"
bpy.ops.wm.open_mainfile(filepath=os.path.join(rl.W, "blend", "03_animated.blend"))
rig = bpy.data.objects["AmberGirl_Rig"]; mesh = bpy.data.objects["AmberGirl"]
rig.hide_render = True
if "--nosleeve" in argv:
    for side in ("L", "R"):
        m = mesh.modifiers.new("hide_" + side, 'MASK'); m.vertex_group = "PART_SLEEVE_" + side; m.invert_vertex_group = True
rl.setup_scene(color_type="TEXTURE", res=(420, 420))
me0 = mesh.data
g = {vg.name: vg.index for vg in mesh.vertex_groups}
armg = {g[n] for n in ("LeftUpperArm", "LeftLowerArm", "LeftShoulder", "RightUpperArm", "RightLowerArm", "RightShoulder") if n in g}
arm_v = {v.index for v in me0.vertices if sum(x.weight for x in v.groups if x.group in armg) > 0.05}
edges = [(e.vertices[0], e.vertices[1], (me0.vertices[e.vertices[0]].co - me0.vertices[e.vertices[1]].co).length)
         for e in me0.edges if e.vertices[0] in arm_v or e.vertices[1] in arm_v]
SHOTS = [("Idle", 30), ("Walk", 5), ("Carry", 10), ("Wave", 30), ("Drink", 30), ("Pet_Cat", 50)]
paths = []
for clip, f in SHOTS:
    AL.assign(rig, mesh, bpy.data.actions[clip])
    bpy.context.scene.frame_set(f)
    ev = mesh.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
    ratios = sorted(((ev.vertices[a].co - ev.vertices[b].co).length / max(l, 1e-6), a, b) for a, b, l in edges if l > 0.002)
    worst = ratios[-5:]
    print("STRETCH", clip, f, "max x%.2f" % worst[-1][0], "p99 x%.2f" % ratios[int(len(ratios) * 0.99)][0],
          "at", [tuple(round(c, 3) for c in me0.vertices[w[1]].co) for w in worst[-2:]])
    mesh.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh_clear()
    for yaw in (25, 120):
        p = os.path.join(rl.R, f"arm_{tag}_{clip}_{yaw}.png"); paths.append(p)
        rl.shot(p, target=(0.15, 0, 0.33), yaw=yaw, dist=3, height=0.3, ortho=0.42)
rl.contact_sheet(paths, os.path.join(rl.R, f"sheet_arm_{tag}.png"), 4)
