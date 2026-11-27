"""Texture/UV helpers: sample basecolor at UV, map UV -> 3D on the head surface."""
import bpy, array
from mathutils import Vector
from mathutils.geometry import barycentric_transform


class Tex:
    def __init__(self, img):
        self.w, self.h = img.size
        self.px = array.array('f', [0.0]) * (self.w * self.h * 4)
        img.pixels.foreach_get(self.px)

    def sample(self, u, v):
        x = min(self.w - 1, max(0, int(u * self.w)))
        y = min(self.h - 1, max(0, int(v * self.h)))
        i = (y * self.w + x) * 4
        return self.px[i], self.px[i + 1], self.px[i + 2]


def classify(c):
    r, g, b = c
    lum = 0.3 * r + 0.59 * g + 0.11 * b
    if g > r + 0.03 and g > b:           # green iris
        return "iris"
    if lum < 0.30:                        # lashes / pupil / mouth line
        return "dark"
    if b > r and lum > 0.55:              # bluish white highlight
        return "white"
    return "skin"


def tri_samples(me, poly_indices, uvl, steps=4):
    """Yield (poly_index, local_co, uv) sample points over given polygons."""
    for pi in poly_indices:
        p = me.polygons[pi]
        loops = list(p.loop_indices)
        for t in range(1, len(loops) - 1):
            L = (loops[0], loops[t], loops[t + 1])
            co = [me.vertices[me.loops[l].vertex_index].co for l in L]
            uv = [uvl[l].uv for l in L]
            for a in range(steps + 1):
                for b in range(steps + 1 - a):
                    c = steps - a - b
                    wa, wb, wc = a / steps, b / steps, c / steps
                    yield pi, co[0] * wa + co[1] * wb + co[2] * wc, uv[0] * wa + uv[1] * wb + uv[2] * wc
