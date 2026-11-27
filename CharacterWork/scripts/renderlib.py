"""Shared render helpers for review renders (Workbench textured / EEVEE)."""
import bpy, math, os
from mathutils import Vector

W = r"C:\Users\mbc\Desktop\UnityProjects\Amber Days\CharacterWork"
R = os.path.join(W, "renders")


def setup_scene(engine="BLENDER_WORKBENCH", res=(640, 800), color_type="TEXTURE"):
    sc = bpy.context.scene
    sc.render.engine = engine
    sc.render.resolution_x, sc.render.resolution_y = res
    sc.render.resolution_percentage = 100
    sc.render.film_transparent = False
    if engine == "BLENDER_WORKBENCH":
        sh = sc.display.shading
        sh.light = 'STUDIO'
        sh.color_type = color_type
        sh.show_cavity = False
        sh.show_shadows = False
        sh.background_type = 'VIEWPORT' if hasattr(sh, "background_type") else None
    if sc.world is None:
        sc.world = bpy.data.worlds.new("World")
    sc.world.color = (0.82, 0.78, 0.72)
    sc.view_settings.view_transform = 'Standard'
    return sc


def get_cam(name="ReviewCam"):
    cam = bpy.data.objects.get(name)
    if cam is None:
        cd = bpy.data.cameras.new(name)
        cam = bpy.data.objects.new(name, cd)
        bpy.context.scene.collection.objects.link(cam)
    bpy.context.scene.camera = cam
    return cam


def aim(cam, target, yaw_deg, dist, height, ortho=None, lens=50):
    t = Vector(target)
    a = math.radians(yaw_deg)
    # yaw 0 = front (camera on -Y looking +Y)
    pos = t + Vector((math.sin(a) * dist, -math.cos(a) * dist, height))
    cam.location = pos
    d = t - pos
    cam.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
    if ortho:
        cam.data.type = 'ORTHO'
        cam.data.ortho_scale = ortho
    else:
        cam.data.type = 'PERSP'
        cam.data.lens = lens
    cam.data.clip_start = 0.01


def shot(path, target=(0, 0, 0.5), yaw=0, dist=3.0, height=0.0, ortho=1.15):
    cam = get_cam()
    aim(cam, target, yaw, dist, height, ortho=ortho)
    bpy.context.scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


def contact_sheet(paths, out, cols):
    """Combine PNGs into a grid using Blender image API (no PIL needed)."""
    imgs = [bpy.data.images.load(p, check_existing=False) for p in paths]
    w, h = imgs[0].size
    rows = (len(imgs) + cols - 1) // cols
    sheet = bpy.data.images.new("sheet", w * cols, h * rows, alpha=False)
    import array
    px = array.array('f', [0.0]) * (w * cols * h * rows * 4)
    for i, im in enumerate(imgs):
        src = array.array('f', [0.0]) * (w * h * 4)
        im.pixels.foreach_get(src)
        c = i % cols
        r = rows - 1 - i // cols
        for y in range(h):
            dst0 = ((r * h + y) * w * cols + c * w) * 4
            px[dst0:dst0 + w * 4] = src[y * w * 4:(y + 1) * w * 4]
    sheet.pixels.foreach_set(px)
    sheet.filepath_raw = out
    sheet.file_format = 'PNG'
    sheet.save()
    for im in imgs:
        bpy.data.images.remove(im)
    bpy.data.images.remove(sheet)
