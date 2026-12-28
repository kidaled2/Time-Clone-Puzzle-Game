"""Renders the TEMPORAL ECHO main menu title: extruded block letters, with ECHO trailing its own fading copies.

Run: blender --background --factory-startup --python Tools/Blender/build_title.py
Writes Assets/Images/Title_TemporalEcho.png (transparent). MenuSceneBuilder imports and places it.
"""
import math
import os

import bpy
import numpy as np
from mathutils import Vector

W, H = 1600, 700
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "Images", "Title_TemporalEcho.png")
OUT = os.path.normpath(OUT)
STROKE = 0.17


def ring(cx, cy, r, a0, a1, n=28):
    return [(cx + r * math.cos(math.radians(a0 + (a1 - a0) * i / n)), cy + r * math.sin(math.radians(a0 + (a1 - a0) * i / n)))
            for i in range(n + 1)]


# A list is a stroked line (closed when it ends where it starts), a tuple is a filled polygon.
BOWL = [(0, 1), (0.6, 1), (0.76, 0.84), (0.76, 0.58), (0.6, 0.42), (0, 0.42), (0, 1)]
STEM = [(0, 0), (0, 0.335)]
GLYPHS = {
    "T": (0.80, [[(0, 1), (0.8, 1)], [(0.4, 1), (0.4, 0)]]),
    "E": (0.68, [[(0.68, 1), (0, 1), (0, 0), (0.68, 0)], [(0, 0.5), (0.58, 0.5)]]),
    "M": (0.92, [[(0, 0), (0, 1)], [(0.92, 0), (0.92, 1)],
                 ((-0.085, 1), (0.13, 1), (0.46, 0.60), (0.79, 1), (1.005, 1), (1.005, 0.93), (0.46, 0.30), (-0.085, 0.93))]),
    "P": (0.76, [BOWL, STEM]),
    "O": (0.84, [[(0.18, 0), (0, 0.18), (0, 0.82), (0.18, 1), (0.66, 1), (0.84, 0.82), (0.84, 0.18), (0.66, 0), (0.18, 0)]]),
    "R": (0.78, [BOWL, STEM, ((0.27, 0.335), (0.49, 0.335), (0.86, 0), (0.62, 0))]),
    "A": (0.88, [[(0, 0), (0.37, 1), (0.51, 1), (0.88, 0)]]),
    "L": (0.66, [[(0, 1), (0, 0), (0.66, 0)]]),
    "C": (0.74, [[(0.74, 1), (0.18, 1), (0, 0.82), (0, 0.18), (0.18, 0), (0.74, 0)]]),
    "H": (0.76, [[(0, 1), (0, 0)], [(0.76, 1), (0.76, 0)], [(0, 0.5), (0.76, 0.5)]]),
    "I": (0.0, [[(0, 0), (0, 1)]]),
    "N": (0.78, [[(0, 0), (0, 1)], [(0.78, 0), (0.78, 1)], ((-0.085, 1), (0.13, 1), (0.865, 0), (0.65, 0))]),
    "W": (1.0, [[(0, 1), (0.25, 0), (0.5, 0.75), (0.75, 0), (1.0, 1)]]),
    # The last letter of ECHO is a clock: a broken dial with two hands.
    "@": (1.0, [ring(0.5, 0.5, 0.5, -42, 268), ((0.455, 0.455), (0.455, 0.80), (0.545, 0.80), (0.545, 0.545), (0.74, 0.545), (0.74, 0.455))]),
    " ": (0.45, []),
}


def outline(line, w):
    """Closed polygons around a polyline with mitred corners: one for an open line, outer and inner for a loop."""
    p = [np.array(q, float) for q in line]
    loop = line[0] == line[-1]
    if loop:
        p = p[:-1]
    sides = ([], [])
    for i, q in enumerate(p):
        d = [v / np.linalg.norm(v) for v in ([p[i] - p[i - 1]] if i or loop else []) + ([p[(i + 1) % len(p)] - p[i]] if i < len(p) - 1 or loop else [])]
        n = [np.array([-v[1], v[0]]) for v in d]
        m = sum(n) / np.linalg.norm(sum(n))
        k = min(w / 2 / max(0.35, float(m @ n[0])), w)
        sides[0].append(q + m * k)
        sides[1].append(q - m * k)
    return [sides[0], sides[1]] if loop else [sides[0] + sides[1][::-1]]


def material(name, front, side, glow, alpha=1.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    t = m.node_tree
    t.nodes.clear()
    out = t.nodes.new("ShaderNodeOutputMaterial")
    geo, sep = t.nodes.new("ShaderNodeNewGeometry"), t.nodes.new("ShaderNodeSeparateXYZ")
    t.links.new(geo.outputs["True Normal"], sep.inputs[0])
    face = t.nodes.new("ShaderNodeMath")
    face.operation = "GREATER_THAN"
    face.inputs[1].default_value = 0.9
    t.links.new(sep.outputs["Z"], face.inputs[0])
    emit, diff = t.nodes.new("ShaderNodeEmission"), t.nodes.new("ShaderNodeBsdfDiffuse")
    emit.inputs[0].default_value = (*front, 1)
    emit.inputs[1].default_value = glow
    diff.inputs[0].default_value = (*side, 1)
    mix = t.nodes.new("ShaderNodeMixShader")
    t.links.new(face.outputs[0], mix.inputs[0])
    t.links.new(diff.outputs[0], mix.inputs[1])
    t.links.new(emit.outputs[0], mix.inputs[2])
    if alpha < 1:
        clear, fade = t.nodes.new("ShaderNodeBsdfTransparent"), t.nodes.new("ShaderNodeMixShader")
        fade.inputs[0].default_value = alpha
        t.links.new(clear.outputs[0], fade.inputs[1])
        t.links.new(mix.outputs[0], fade.inputs[2])
        mix = fade
    t.links.new(mix.outputs[0], out.inputs[0])
    return m


def width(text, size, gap):
    return sum(GLYPHS[c][0] * size + gap for c in text) - gap


def word(text, y, size, gap, mat, depth, z=0.0, dx=0.0, stroke=STROKE):
    x = -width(text, size, gap) / 2 + dx
    for c in text:
        w, lines = GLYPHS[c]
        for line in lines:
            curve = bpy.data.curves.new(c, "CURVE")
            curve.dimensions = "2D"
            curve.fill_mode = "BOTH"
            curve.extrude = depth / 2
            scaled = [(a * size, b * size) for a, b in line]
            for pts in [scaled] if isinstance(line, tuple) else outline(scaled, stroke * size):
                spline = curve.splines.new("POLY")
                spline.points.add(len(pts) - 1)
                for q, v in zip(spline.points, pts):
                    q.co = (v[0], v[1], 0, 1)
                spline.use_cyclic_u = True
            obj = bpy.data.objects.new(c, curve)
            obj.location = (x, y, z)
            curve.materials.append(mat)
            bpy.context.collection.objects.link(obj)
        x += w * size + gap


def blur(a, r):
    k = np.exp(-0.5 * (np.arange(-3 * r, 3 * r + 1) / r) ** 2)
    k /= k.sum()
    for axis in (0, 1):
        a = np.apply_along_axis(lambda q: np.convolve(q, k, "same"), axis, a)
    return a


bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
ICE = material("Temporal", (0.62, 0.95, 1.0), (0.05, 0.30, 0.42), 1.0)
PINK = material("Echo", (1.0, 0.09, 0.74), (0.30, 0.03, 0.30), 1.0)
word("TEMPORAL", 1.12, 1.0, 0.30, ICE, 0.42)
word("ECH@", -0.66, 1.36, 0.42, PINK, 0.50, stroke=0.18)
# Echoes: the same word again, further back and fainter, trailing off like clones of one move.
for i, (col, alpha) in enumerate((((0.62, 0.16, 1.0), 0.62), ((0.28, 0.30, 1.0), 0.42), ((0.08, 0.70, 1.0), 0.26))):
    ghost = material("Ghost%d" % i, col, col, 0.8, alpha)
    word("ECH@", -0.66 + 0.05 * (i + 1), 1.36, 0.42, ghost, 0.01, z=-0.6 - 0.25 * i, dx=0.24 * (i + 1), stroke=0.18)
TAG = material("Tag", (0.75, 0.95, 1.0), (0.75, 0.95, 1.0), 0.95)
word("REWRITE THE TIMELINE", -1.30, 0.20, 0.13, TAG, 0.01, stroke=0.15)

cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
bpy.context.collection.objects.link(cam)
cam.data.type = "PERSP"
cam.data.lens = 70
tilt = math.radians(-13)  # from below: the letters stand tall over the menu
dist = 17.6
cam.location = (0, 0.38 + dist * math.sin(tilt), dist * math.cos(tilt))
cam.rotation_euler = (-tilt, 0, 0)
scene.camera = cam
for loc, energy, col in (((-4, -6, 6), 900, (0.8, 0.95, 1.0)), ((5, 5, 5), 500, (1.0, 0.75, 1.0))):
    lamp = bpy.data.objects.new("Lamp", bpy.data.lights.new("Lamp", "AREA"))
    lamp.data.energy, lamp.data.color, lamp.data.size = energy, col, 4
    lamp.location = loc
    lamp.rotation_euler = Vector([-q for q in loc]).to_track_quat("-Z", "Y").to_euler()
    bpy.context.collection.objects.link(lamp)

scene.render.engine = "CYCLES"
scene.cycles.device = "CPU"
scene.cycles.samples = 40
scene.cycles.transparent_max_bounces = 16
scene.render.film_transparent = True
scene.view_settings.view_transform = "Standard"
scene.render.resolution_x, scene.render.resolution_y = W, H
scene.render.image_settings.file_format = "PNG"
scene.render.image_settings.color_mode = "RGBA"
raw = os.path.join(bpy.app.tempdir, "title_raw.png")
scene.render.filepath = raw
bpy.ops.render.render(write_still=True)

# Soft dark halo and a faint colour glow, so the title reads over bright and busy backdrops.
img = bpy.data.images.load(raw)
px = np.array(img.pixels[:], np.float32).reshape(H, W, 4)
rgb, a = px[..., :3], px[..., 3]
halo = np.clip(blur(a, 20) * 1.3, 0, 0.68)
glow = np.stack([blur(rgb[..., c] * a, 9) for c in range(3)], -1) * 0.45
under = np.array([0.015, 0.02, 0.07]) * halo[..., None] + glow
under_a = np.clip(halo + glow.max(-1) * 0.6, 0, 1)
out_a = a + under_a * (1 - a)
out = (rgb * a[..., None] + under * (1 - a[..., None])) / np.maximum(out_a, 1e-4)[..., None]
edge = [float(out_a[0].max()), float(out_a[-1].max()), float(out_a[:, 0].max()), float(out_a[:, -1].max())]
res = bpy.data.images.new("Title", W, H, alpha=True)
res.pixels = np.concatenate([np.clip(out, 0, 1), out_a[..., None]], -1).astype(np.float32).ravel().tolist()
res.filepath_raw = OUT
res.file_format = "PNG"
res.save()
print("[Title] %s, edge alpha %s" % (OUT, ["%.3f" % e for e in edge]))
