"""Builds the level environments (Lab, City, Rainforest, Volcano) as baked vertex-colour meshes.

Run:  blender --background --factory-startup --python Tools/Blender/build_backdrops.py -- Lab City Rainforest Volcano all
      (theme names build the shared props, level names or "all" build the per-level ground; "all:1/8" builds a share)
Then in Unity: Temporal Echo/Art/Build Backdrop Assets, then Place Backdrops (All Levels).
level_layouts.json comes from Temporal Echo/Art/Export Level Layouts; export again after moving tiles or walls.

Two kinds of output:
  Backdrop_<Theme>.bytes  props around the board, shared by every level of the theme (static + animated + additive)
  Ground_<Level>.bytes    the ground of one level with its walkable slabs, blocks and pits set into it

Everything is authored in Unity space (x right, y up, z forward) around the point the level camera looks at.
The camera never moves (45 pitch, -45 yaw, orthographic), so faces it can never see are removed and light and
ambient occlusion are baked into vertex colours. In ground meshes vertex alpha is the sun's share of the light,
so real-time shadows of walls, crates and actors can remove exactly that part.
"""
import json
import math
import os
import random
import struct
import sys
import time

import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

S = math.sqrt(0.5)
RIGHT = np.array([S, 0, S])
UP = np.array([-0.5, S, 0.5])
TO_CAMERA = np.array([0.5, S, -0.5])
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "Editor", "BackdropData")

# Vertex animation ids, shared with Backdrop.shader.
ROTATE, SWAY, BLINK, TRAVEL, WATER, FALL, PULSE, RAIN = 1, 2, 3, 4, 5, 6, 7, 8


def W(u, d):
    """Ground position from screen-right distance u and screen-up ground distance d."""
    return (u - d) * S, (u + d) * S


def rgb(h):
    c = [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return np.array([x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c])


def norm(v):
    v = np.asarray(v, float)
    return v / max(1e-9, np.linalg.norm(v))


class Builder:
    def __init__(self, seed):
        self.r = random.Random(seed)
        self.tris = []  # (pts 3x3, normals 3x3, colour, emission, anim(5), layer, colours 3x3 or None)
        self.modes = []
        self.mode = "export"  # "ghost" casts but is not written, "board" is written but casts its shadow in real time
        self.lights = []

    def tri(self, p, n, col, e=0, anim=(0, 0, 0, 0, 0), fx=False, cols=None):
        p = np.asarray(p, float)
        g = np.cross(p[1] - p[0], p[2] - p[0])
        if np.dot(g, np.sum(n, axis=0)) < 0:
            p = p[[0, 2, 1]]
            n = np.asarray(n)[[0, 2, 1]]
            if cols is not None:
                cols = np.asarray(cols)[[0, 2, 1]]
        self.modes.append(self.mode)
        self.tris.append((p, np.asarray(n, float), np.asarray(col, float), e, anim, fx, cols))

    def quad(self, a, b, c, d, col, n=None, seg=1.3, cols=None, **k):
        a, b, c, d = (np.asarray(x, float) for x in (a, b, c, d))
        if n is None:
            n = norm(np.cross(b - a, d - a))
        ns = np.asarray(n, float)
        if ns.ndim == 1:
            ns = np.array([ns] * 4)
        nu = max(1, math.ceil(max(np.linalg.norm(b - a), np.linalg.norm(c - d)) / seg))
        nv = max(1, math.ceil(max(np.linalg.norm(d - a), np.linalg.norm(c - b)) / seg))

        def at(q, i, j):
            s, t = i / nu, j / nv
            return (q[0] * (1 - s) + q[1] * s) * (1 - t) + (q[3] * (1 - s) + q[2] * s) * t

        P = (a, b, c, d)
        for i in range(nu):
            for j in range(nv):
                ij = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]
                p = [at(P, *x) for x in ij]
                m = [norm(at(ns, *x)) for x in ij]
                cc = None if cols is None else [at(np.asarray(cols, float), *x) for x in ij]
                for t in ((0, 1, 2), (0, 2, 3)):
                    self.tri([p[x] for x in t], [m[x] for x in t], col,
                             cols=None if cc is None else [cc[x] for x in t], **k)

    def box(self, x, y, z, sx, sy, sz, col, top=None, yaw=0, seg=1.3, **k):
        """Box standing on y, centred on x/z. Only the three camera-facing sides matter, but all of them cast."""
        ca, sa = math.cos(yaw), math.sin(yaw)

        def P(i, j, l):
            dx, dz = i * sx / 2, l * sz / 2
            return np.array([x + dx * ca + dz * sa, y + j * sy, z - dx * sa + dz * ca])

        def N(i, l):
            return np.array([i * ca + l * sa, 0, -i * sa + l * ca])

        self.quad(P(-1, 1, -1), P(1, 1, -1), P(1, 1, 1), P(-1, 1, 1), col if top is None else top, (0, 1, 0), seg, **k)
        for (i, l) in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            if i:
                q = P(i, 0, -1), P(i, 0, 1), P(i, 1, 1), P(i, 1, -1)
            else:
                q = P(-1, 0, l), P(1, 0, l), P(1, 1, l), P(-1, 1, l)
            self.quad(*q, col, N(i, l), seg, **k)

    def cyl(self, x, y, z, r0, r1, h, col, n=16, top=True, topcol=None, seg=1.3, lean=(0, 0), **k):
        for i in range(n):
            a, b = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
            na, nb = np.array([math.cos(a), 0, math.sin(a)]), np.array([math.cos(b), 0, math.sin(b)])
            o = np.array([x, y, z])
            t = np.array([x + lean[0], y + h, z + lean[1]])
            slope = np.array([0, (r0 - r1) / max(h, 1e-6), 0])
            ns = [norm(na + slope), norm(nb + slope), norm(nb + slope), norm(na + slope)]
            self.quad(o + na * r0, o + nb * r0, t + nb * r1, t + na * r1, col, ns, seg, **k)
            if top and r1 > 0:
                self.tri([t, t + na * r1, t + nb * r1], [(0, 1, 0)] * 3, col if topcol is None else topcol, **k)

    def torus(self, x, y, z, R, r, col, n=32, m=6, tilt=None, **k):
        """Ring around the y axis, optionally tilted by a 3x3 matrix."""
        M = np.eye(3) if tilt is None else tilt
        c = np.array([x, y, z])

        def pn(i, j):
            a, b = 2 * math.pi * i / n, 2 * math.pi * j / m
            q = np.array([math.cos(a) * math.cos(b), math.sin(b), math.sin(a) * math.cos(b)])
            return c + M @ (np.array([math.cos(a) * R, 0, math.sin(a) * R]) + q * r), M @ q

        for i in range(n):
            for j in range(m):
                v = [pn(i, j), pn(i + 1, j), pn(i + 1, j + 1), pn(i, j + 1)]
                self.quad(*[q[0] for q in v], col, [q[1] for q in v], 9, **k)

    def ring(self, x, y, z, r0, r1, col, n=48, a0=0, a1=2 * math.pi, **k):
        for i in range(n):
            a, b = a0 + (a1 - a0) * i / n, a0 + (a1 - a0) * (i + 1) / n
            A, B = np.array([math.cos(a), 0, math.sin(a)]), np.array([math.cos(b), 0, math.sin(b)])
            c = np.array([x, y, z])
            self.quad(c + A * r0, c + B * r0, c + B * r1, c + A * r1, col, (0, 1, 0), 9, **k)

    def blob(self, x, y, z, rx, ry, rz, col, jitter=0.15, n=9, m=6, flat=True, **k):
        pts = {}
        for j in range(m + 1):
            for i in range(n):
                t = math.pi * j / m
                a = 2 * math.pi * (i + 0.5 * (j % 2)) / n
                f = 1 + self.r.uniform(-jitter, jitter)
                pts[i, j] = np.array([math.sin(t) * math.cos(a) * rx, math.cos(t) * ry, math.sin(t) * math.sin(a) * rz]) * f
        for i in range(n):
            pts[i, 0] = pts[0, 0]
            pts[i, m] = pts[0, m]
        c = np.array([x, y, z])
        for j in range(m):
            for i in range(n):
                k2 = (i + 1) % n
                a, b, e, f = pts[i, j], pts[k2, j], pts[k2, j + 1], pts[i, j + 1]
                faces = ((a, b, f), (b, e, f)) if j % 2 == 0 else ((a, b, e), (a, e, f))
                for t in faces:
                    g = np.cross(t[1] - t[0], t[2] - t[0])
                    if np.linalg.norm(g) < 1e-7:
                        continue
                    if np.dot(g, sum(t)) < 0:
                        g = -g
                    shade = col * self.r.uniform(0.86, 1.14)
                    ns = [norm(g)] * 3 if flat else [norm(q) for q in t]
                    self.tri([c + q for q in t], ns, shade, **k)

    def leaf(self, o, ang, length, width, lift, droop, col, segs=4, sway=0.0, tip=None):
        """Curved two-sided leaf folded along its spine; always turned toward the camera."""
        o = np.asarray(o, float)
        h = np.array([math.cos(ang), 0, math.sin(ang)])
        s = np.array([-h[2], 0, h[0]])
        prof = lambda t: width * (math.sin(math.pi * min(1, t * 0.92 + 0.1)) ** 0.8)
        spine = lambda t: o + h * length * t * (1 - 0.18 * droop * t) + np.array([0, lift * t - droop * t * t, 0]) * length
        phase = self.r.uniform(0, 6)
        tip = col if tip is None else tip
        for i in range(segs):
            t0, t1 = i / segs, (i + 1) / segs
            a, b = spine(t0), spine(t1)
            w0, w1 = prof(t0) if i else width * 0.12, prof(t1) if i < segs - 1 else 0.0
            c0, c1 = col * (1 - t0) + tip * t0, col * (1 - t1) + tip * t1
            for side, tone in ((1, 1.12), (-1, 0.86)):
                p, q = a + s * side * w0 - [0, w0 * 0.35, 0], b + s * side * w1 - [0, w1 * 0.35, 0]
                for tr, cc in (((a, b, q), (c0, c1, c1)), ((a, q, p), (c0, c1, c0))):
                    g = np.cross(tr[1] - tr[0], tr[2] - tr[0])
                    if np.linalg.norm(g) < 1e-7:
                        continue
                    g = norm(g)
                    if np.dot(g, TO_CAMERA) < 0:
                        g = -g
                    self.tri(tr, [g] * 3, col, anim=(SWAY, sway * (t0 + t1) / 2, phase, 0, 0) if sway else (0,) * 5,
                             cols=[x * tone for x in cc])

    def light(self, x, y, z, col, power, radius):
        self.lights.append((np.array([x, y, z], float), np.asarray(col, float) * power, radius))


# ------------------------------------------------------------------ bake and export

SUN = norm((-0.50, 0.766, -0.40))  # matches BackdropBuilder.KeyLightAngles: shadows fall to the right on screen
GROUND_Y = -0.02
TILE_TOP = 0.05


def visible_uv(p):
    u, v = p @ RIGHT, p @ UP
    return ((np.abs(u) < 14.6) & (np.abs(v) < 6.8)) | ((np.abs(u) < 6.8) & (np.abs(v) < 13.8))


def to_srgb(c):
    s = np.clip(c, 0, 1)
    s = np.where(s <= 0.0031308, s * 12.92, 1.055 * s ** (1 / 2.4) - 0.055)
    return tuple(int(round(x * 255)) for x in s)


def tree_of(P, mask):
    ids = np.nonzero(mask)[0]
    verts = P[ids].reshape(-1, 3)
    return BVHTree.FromPolygons([Vector(v) for v in verts], [(3 * i, 3 * i + 1, 3 * i + 2) for i in range(len(ids))],
                                all_triangles=True)


def bake(b, name, look, ground):
    t0 = time.time()
    P = np.array([t[0] for t in b.tris])
    modes = np.array(b.modes)
    fx = np.array([t[5] for t in b.tris])
    e = np.array([t[3] for t in b.tris], float)
    moving = np.array([t[4][0] in (ROTATE, TRAVEL, RAIN) for t in b.tris])
    casts = ~fx & ~moving & (e == 0)  # light strips must not blacken the surface they sit on
    tree = tree_of(P, casts)
    sun_tree = tree_of(P, casts & (modes != "board"))

    def hit(o, d, dist, t=tree):
        return t.ray_cast(Vector(o), Vector(d), dist)[0] is not None

    keep = []
    for i in range(len(b.tris)):
        if modes[i] == "ghost":
            continue
        g = np.cross(P[i][1] - P[i][0], P[i][2] - P[i][0])
        area = np.linalg.norm(g)
        if area < 1e-8:
            continue
        if fx[i] or moving[i]:
            keep.append(i)
            continue
        if np.dot(g / area, TO_CAMERA) < 0.01:
            continue
        c = P[i].mean(0)
        pts = np.vstack([P[i] * 0.94 + c * 0.06, c])
        if not visible_uv(pts).any():
            continue
        if all(hit(q + TO_CAMERA * 0.012, TO_CAMERA, 80) for q in pts):
            continue
        keep.append(i)

    n_rays = 20
    z = (np.arange(n_rays) + 0.5) / n_rays
    ph = np.arange(n_rays) * 2.39996
    hemi = np.stack([np.sqrt(z) * np.cos(ph), np.sqrt(1 - z), np.sqrt(z) * np.sin(ph)], 1)
    sky, bounce, sun = look["sky"], look["bounce"], look["sun"]
    cache = {}

    def shade(p, n, c):
        key = (round(p[0], 2), round(p[1], 2), round(p[2], 2), round(n[0], 1), round(n[1], 1), round(n[2], 1))
        if key not in cache:
            o = p + n * 0.03
            a = norm(np.cross(n, [0.3, 0.1, 0.95]))
            f = np.cross(n, a)
            occ = 0
            for h in hemi:
                if hit(o, a * h[0] + n * h[1] + f * h[2], 2.2):
                    occ += 1
            ao = 1 - occ / n_rays
            k = 0.5 + 0.5 * n[1]
            soft = (sky * k + bounce * (1 - k)) * (0.22 + 0.78 * ao)
            direct = np.zeros(3)
            nl = float(np.dot(n, SUN))
            # Short reach: far, tall props must not lay a shadow edge across the board.
            if nl > 0 and not hit(o, SUN, 3.5, sun_tree):
                direct = sun * nl
            for lp, lc, lr in b.lights:
                v = lp - p
                dist = np.linalg.norm(v)
                if dist < lr:
                    nd = np.dot(n, v / max(dist, 1e-6)) * 0.75 + 0.25
                    if nd > 0 and not hit(o, v / max(dist, 1e-6), max(0.0, dist - 0.5)):
                        soft = soft + lc * nd * (1 - dist / lr) ** 2
            total = soft + direct
            cache[key] = total, float(direct.sum() / max(1e-6, total.sum()))
        light, share = cache[key]
        return c * light, share

    vmap, V, tri = {}, [], [[], []]
    fog_col, fog_near, fog_far, fog_max = look["fog"]
    for i in keep:
        p, n, col, em, an, isfx, cols = b.tris[i]
        out = []
        cen = p.mean(0)
        for j in range(3):
            c = col if cols is None else np.asarray(cols[j])
            share = 0.0
            if em == 0 and not isfx:
                c, share = shade(p[j] * 0.97 + cen * 0.03, n[j], c)
            if not isfx:
                # Air between the board and the far edges keeps the eye in the middle without a hard border.
                r = math.hypot(p[j] @ RIGHT / 9.5, p[j] @ UP / 9.5)
                f = np.clip((r - fog_near) / (fog_far - fog_near), 0, 1) * fog_max
                c = c * (1 - f) + fog_col * f / max(em, 1)
                share *= 1 - f
            by = to_srgb(c)
            alpha = int(round(share * 255)) if ground else 255
            pos = tuple(np.round(p[j], 3))
            key = (pos, by, alpha) if ground else (pos, by, em, an)
            if key not in vmap:
                vmap[key] = len(V)
                V.append((*p[j], *by, alpha) if ground else (*p[j], *by, 255, em if em > 0 or not isfx else 1, *an))
            out.append(vmap[key])
        if len(set(out)) == 3:
            tri[1 if isfx else 0].extend(out)

    os.makedirs(OUT, exist_ok=True)
    path = os.path.join(OUT, ("Ground_" if ground else "Backdrop_") + name + ".bytes")
    with open(path, "wb") as f:
        f.write(struct.pack("<4sIII", b"TEG1" if ground else b"TEB1", len(V), len(tri[0]), len(tri[1])))
        for v in V:
            f.write(struct.pack("<3f4B" if ground else "<3f4B6f", *v))
        for t in tri:
            f.write(np.array(t, "<u4").tobytes())

    # Props on the camera's side of the board must not reach into its screen area.
    q = P[np.array(keep)].reshape(-1, 3)
    u, v = q @ RIGHT, q @ UP
    bad = (q[:, 1] > 0.3) & ((q[:, 0] > 4.5) | (q[:, 2] < -4.5)) & (np.abs(u) < 5.4) & (v > -4.7) & (v < 4.5)
    print(f"[{name}] source {len(b.tris)} -> opaque {len(tri[0]) // 3} tris, fx {len(tri[1]) // 3} tris, "
          f"{len(V)} verts, covers-board {0 if ground else int(bad.sum())}, {time.time() - t0:.1f}s")


# ------------------------------------------------------------------ ground and board, shared by the themes

def noise(x, z):
    """Smooth, cheap value in 0..1 used for colour patches."""
    return 0.5 + 0.25 * math.sin(x * 1.3 + 2.1 * math.sin(z * 0.7)) + 0.25 * math.sin(z * 1.7 + 1.6 * math.sin(x * 0.9 + 1.0))


class Level:
    def __init__(self, data):
        self.cx, self.cz = data["center"]
        cell = lambda q: (int(math.floor(q[0] + 0.5)), int(math.floor(q[2] + 0.5)))
        self.walls = {cell(q) for q in data["walls"]}
        self.uppers = {cell(q) for q in data["uppers"]}
        self.collapse = {cell(q) for q in data["collapse"]}
        self.tiles = {cell(q) for q in data["tiles"]} - self.walls - self.collapse
        self.ramps = {cell(q): q[3] for q in data.get("ramps", [])}
        self.objects = {cell(q) for q in data["objects"]} | set(self.ramps)
        self.solid = self.tiles | self.walls | self.collapse
        xs, zs = [c[0] for c in self.solid], [c[1] for c in self.solid]
        self.x0, self.x1, self.z0, self.z1 = min(xs), max(xs), min(zs), max(zs)

    def rel(self, x, z):
        return x - self.cx, z - self.cz

    def gaps(self, grow=0):
        for x in range(self.x0 - grow, self.x1 + grow + 1):
            for z in range(self.z0 - grow, self.z1 + grow + 1):
                if (x, z) not in self.solid and (x, z) not in self.objects:
                    yield x, z


def terrain(b, height, colour, level=None, trench=None, trench_depth=0.32):
    """Ground sheet: fine near the board, coarse elsewhere, with pits under collapsing tiles."""
    cx, cz = (level.cx, level.cz) if level else (0.0, 0.0)
    box = (level.x0 - 1.5, level.x1 + 1.5, level.z0 - 1.5, level.z1 + 1.5) if level else (0, 0, 0, 0)

    def H(x, z):
        if level:
            on_x = x in (box[0], box[1]) and box[2] <= z <= box[3] and (z * 2) % 1
            on_z = z in (box[2], box[3]) and box[0] <= x <= box[1] and (x * 2) % 1
            if on_x:
                return (height(x - cx, z - 0.25 - cz) + height(x - cx, z + 0.25 - cz)) / 2
            if on_z:
                return (height(x - 0.25 - cx, z - cz) + height(x + 0.25 - cx, z - cz)) / 2
        return height(x - cx, z - cz)

    def sheet(x, z, st):
        q = [(x, z), (x + st, z), (x + st, z + st), (x, z + st)]
        r = np.array([[X - cx, 0, Z - cz] for X, Z in q])
        if not visible_uv(r + [0, 0, 0]).any() and not visible_uv(r + [st, 0, -st]).any() and not visible_uv(r + [-st, 0, st]).any():
            return
        pts = [np.array([X - cx, H(X, Z), Z - cz]) for X, Z in q]
        cols = [colour(a[0], a[2]) for a in pts]
        nrm = []
        for a in pts:
            ex = height(a[0] + 0.2, a[2]) - height(a[0] - 0.2, a[2])
            ez = height(a[0], a[2] + 0.2) - height(a[0], a[2] - 0.2)
            nrm.append(norm((-ex / 0.4, 1, -ez / 0.4)))
        b.quad(*pts, cols[0], nrm, 9, cols=cols)

    pits = {}
    if level:
        for c in level.collapse:
            pits[c] = 1.5
        for c in trench or ():
            pits[c] = trench_depth
    for i in range(-44, 44):
        for j in range(-44, 44):
            x, z = i * 0.5, j * 0.5
            if level and box[0] <= x < box[1] and box[2] <= z < box[3]:
                for k in range(4):
                    X, Z = x + 0.25 * (k % 2), z + 0.25 * (k // 2)
                    if (math.floor(X + 0.625), math.floor(Z + 0.625)) not in pits:
                        sheet(X, Z, 0.25)
            else:
                sheet(x, z, 0.5)
    for (px, pz), depth in pits.items():
        rx, rz = px - cx, pz - cz
        base = colour(rx, rz)
        y0, y1 = GROUND_Y - depth, GROUND_Y
        dark = base * (0.25 if depth > 1 else 0.55)
        b.quad((rx - .5, y0, rz - .5), (rx + .5, y0, rz - .5), (rx + .5, y0, rz + .5), (rx - .5, y0, rz + .5), dark, (0, 1, 0), 0.3)
        for nx, nz in ((1, 0), (0, -1)):
            if (px - nx, pz - nz) in pits and pits[(px - nx, pz - nz)] == depth:
                continue
            ox, oz = rx - nx * 0.5, rz - nz * 0.5
            tx, tz = (0, 0.5) if nx else (0.5, 0)
            c0, c1 = base * 0.15 if depth > 1 else base * 0.4, base * 0.8
            b.quad((ox - tx, y0, oz - tz), (ox + tx, y0, oz + tz), (ox + tx, y1, oz + tz), (ox - tx, y1, oz - tz), base, (nx, 0, nz), 0.3,
                   cols=[c0, c0, c1, c1])


def outline(r, half, corner, jitter, n=5):
    """Rounded square as a list of (x, z), counter-clockwise, with slightly broken edges."""
    pts = []
    for q, (sx, sz) in enumerate(((1, 1), (-1, 1), (-1, -1), (1, -1))):
        for k in range(n):
            a = math.pi / 2 * (q + k / (n - 1))
            m = 1 + r.uniform(-jitter, jitter)
            pts.append(((sx * (half - corner) + corner * math.cos(a)) * m, (sz * (half - corner) + corner * math.sin(a)) * m))
        nx, nz = ((-1, 1), (-1, -1), (1, -1), (1, 1))[q]
        a = math.pi / 2 * (q + 1)
        for t in (0.33, 0.67):  # points along the straight side
            s0 = np.array([sx * (half - corner) + corner * math.cos(a), sz * (half - corner) + corner * math.sin(a)])
            s1 = np.array([nx * (half - corner) + corner * math.cos(a), nz * (half - corner) + corner * math.sin(a)])
            m = 1 + r.uniform(-jitter, jitter)
            pts.append(tuple((s0 * (1 - t) + s1 * t) * m))
    return pts


def solid(b, x, z, rings, shape, col, top, mottle, seg=0.34):
    """Lathe-like block: rings = [(y, scale)], sides shaded round, the last ring closed by a mottled top."""
    r = b.r
    P = [[np.array([x + px * s, y, z + pz * s]) for px, pz in shape] for y, s in rings]
    n = len(shape)
    side = [norm((px, 0, pz)) for px, pz in shape]
    tone = [[1 + r.uniform(-mottle, mottle) for _ in range(n)] for _ in rings]
    for k in range(len(rings) - 1):
        bevel = rings[k + 1][1] < rings[k][1] - 0.02
        for i in range(n):
            j = (i + 1) % n
            c = top if bevel else col
            na = [norm(side[i] + ([0, 0.9, 0] if bevel else [0, 0, 0])), norm(side[j] + ([0, 0.9, 0] if bevel else [0, 0, 0]))]
            b.quad(P[k][i], P[k][j], P[k + 1][j], P[k + 1][i], c, [na[0], na[1], na[1], na[0]], seg,
                   cols=[c * tone[k][i], c * tone[k][j], c * tone[k + 1][j], c * tone[k + 1][i]])
    y, s = rings[-1]
    inner = [np.array([x + px * s * 0.55, y, z + pz * s * 0.55]) for px, pz in shape]
    ti = [1 + r.uniform(-mottle, mottle) for _ in range(n)]
    up = [(0, 1, 0)] * 3
    for i in range(n):
        j = (i + 1) % n
        b.quad(P[-1][i], P[-1][j], inner[j], inner[i], top, (0, 1, 0), 9,
               cols=[top * tone[-1][i], top * tone[-1][j], top * ti[j], top * ti[i]])
        b.tri([(x, y, z), inner[i], inner[j]], up, top, cols=[top, top * ti[i], top * ti[j]])


def put_ramp(b, x, z, yaw, s, r):
    """A solid ramp from the floor to an upper block: block-coloured body, tile-coloured treads and a groove on each."""
    a = math.radians(yaw)
    ca, sa = math.cos(a), math.sin(a)

    def P(u, v, y):  # u to the right, v uphill
        return np.array([x + u * ca + v * sa, y, z - u * sa + v * ca])

    def N(u, v, y):
        return norm((u * ca + v * sa, y, -u * sa + v * ca))

    half, v0, v1, lift = 0.495, -0.49, 0.495, 0.03
    Y = lambda v: 0.515 + v
    up = N(0, -1, 1)
    block = s["block"]
    foot = GROUND_Y - 0.05

    def slope(u0, u1, va, vb, col):
        b.quad(P(u0, va, Y(va)), P(u1, va, Y(va)), P(u1, vb, Y(vb)), P(u0, vb, Y(vb)), col, up, 0.25)

    # Only the parts of the slope that show: a rail on each side here, the joints between the treads below.
    for side in (-1, 1):
        slope(min(side * 0.38, side * half), max(side * 0.38, side * half), v0, v1 + 0.02, block * 1.1)
    b.quad(P(-half, v0, foot), P(half, v0, foot), P(half, v0, Y(v0)), P(-half, v0, Y(v0)), block, N(0, -1, 0), 0.3)
    for side in (-1, 1):
        u = side * half
        n = N(side, 0, 0)
        for k in range(5):  # strips keep the baked shading even along the slope
            va, vb = v0 + (v1 - v0) * k / 5, v0 + (v1 - v0) * (k + 1) / 5
            ta, tb = (1 + r.uniform(-s["mottle"], s["mottle"]) for _ in range(2))
            b.quad(P(u, va, foot), P(u, vb, foot), P(u, vb, Y(vb)), P(u, va, Y(va)), block, n, 0.3,
                   cols=[block * ta, block * tb, block * tb, block * ta])
    count, pitch, j = 5, 0.194, s["jitter"]
    for k in range(count):
        va = v0 + 0.012 + k * pitch
        vb = va + pitch - 0.02
        tone = s["tile"] * (1.0 if k % 2 else s["checker"]) * r.uniform(0.97, 1.03)
        w = 0.405
        slope(-0.40, 0.40, vb - 0.003, vb + 0.023 if k < count - 1 else v1 + 0.02, block * 0.8)
        low = [(-w, va), (w, va), (w, vb), (-w, vb)]
        low = [(u * (1 + r.uniform(-j, j)), v) for u, v in low]
        mid = (va + vb) / 2
        top = [(u * 0.965, mid + (v - mid) * 0.84) for u, v in low]
        L = [P(u, v, Y(v)) for u, v in low]
        T = [P(u, v, Y(v)) + up * lift for u, v in top]
        m = [1 + r.uniform(-s["mottle"], s["mottle"]) for _ in range(4)]
        b.quad(*T, tone, up, 0.3, cols=[tone * q for q in m])
        for i, out in enumerate((N(0, -1, 0), N(1, 0, 0), N(0, 1, 0.2), N(-1, 0, 0))):
            q = (i + 1) % 4
            b.quad(L[i], L[q], T[q], T[i], tone * 0.85, norm(out + up), 0.4)
        if 0 < k < count - 1:  # an arrow cut into the middle treads points uphill
            g = up * (lift + 0.003)
            for side in (-1, 1):
                e = [(0, 0.045), (0, 0.0), (side * 0.13, -0.05), (side * 0.13, -0.005)]
                b.quad(*[P(u, mid + v, Y(mid + v)) + g for u, v in e], block * 0.75, up, 9)
    if s.get("ramp_detail"):
        s["ramp_detail"](b, P, N, Y, r)


def put_board(b, level, style):
    """Walkable slabs and blocks set into the ground."""
    b.mode = "board"
    r = b.r
    s = style
    for (cx, cz) in sorted(level.tiles):
        x, z = level.rel(cx, cz)
        tone = s["tile"] * (1.0 if (cx + cz) % 2 else s["checker"]) * r.uniform(0.97, 1.03)
        sh = outline(r, s["half"], s["corner"], s["jitter"])
        solid(b, x, z, [(GROUND_Y - 0.05, 1.03), (TILE_TOP - 0.03, 1.0), (TILE_TOP, 0.93)], sh, tone * 0.8, tone, s["mottle"])
        if s.get("inlay") is not None:
            b.mode = "export"
            for k in range(4):
                a = k * math.pi / 2
                ca, sa = math.cos(a), math.sin(a)
                p = lambda i, j: (x + i * ca - j * sa, TILE_TOP + 0.004, z + i * sa + j * ca)
                b.quad(p(0.30, 0.36), p(0.36, 0.36), p(0.36, 0.20), p(0.30, 0.20), s["inlay"], (0, 1, 0), 9)
            b.mode = "board"
    for (cx, cz) in sorted(level.walls):
        x, z = level.rel(cx, cz)
        upper = (cx, cz) in level.uppers
        sh = outline(r, 0.495, s["block_corner"], s["jitter"] * 0.6)
        c = s["block"] * r.uniform(0.93, 1.06)
        if upper:
            tone = s["tile"] * (1.0 if (cx + cz) % 2 else s["checker"])
            solid(b, x, z, [(GROUND_Y - 0.05, 1.0), (0.32, 1.0), (0.68, 1.0), (1.0, 1.0), (1.03, 0.965)], sh, c, c * 1.1, s["mottle"])
            sl = outline(r, s["half"] * 0.97, s["corner"], s["jitter"])
            solid(b, x, z, [(1.02, 1.0), (1.08, 1.0), (1.105, 0.94)], sl, tone * 0.8, tone, s["mottle"])
        else:
            solid(b, x, z, [(GROUND_Y - 0.05, 1.0), (0.3, 1.0), (0.62, 1.0), (0.93, 0.99), (1.0, 0.91)], sh, c, s["cap"], s["mottle"])
            if s.get("wall_detail"):
                s["wall_detail"](b, x, z)
    for (cx, cz), yaw in sorted(level.ramps.items()):
        # Its own random source: adding a ramp must not reshuffle the scenery around the board.
        put_ramp(b, *level.rel(cx, cz), yaw, s, random.Random(cx * 31 + cz))
    b.mode = "export"


# ------------------------------------------------------------------ Rainforest

GREENS = [rgb(x) for x in ("4f9a52", "5aa648", "3f8a63", "6fae4c", "3b7f5e", "7fb350")]
FOREST_LOOK = dict(sky=rgb("b4ddd6") * 0.54, bounce=rgb("4f7060") * 0.4, sun=rgb("ffeec2") * 0.80,
                   fog=(rgb("356a68"), 0.60, 1.45, 0.45))


def stream(d):
    """Screen-right position of the stream at ground depth d: falls behind the board, leaves on the right."""
    return 1.5 + 8.6 / (1 + math.exp((d - 9.2) * 0.9)) + 0.5 * math.sin(d * 0.5)


def bank(x, z):
    u, d = (x + z) * S, (z - x) * S
    return abs(u - stream(d)) / math.sqrt(1 + (1.9 * math.exp(-((d - 9.2) / 1.8) ** 2)) ** 2)


def forest_height(x, z):
    u, d = (x + z) * S, (z - x) * S
    out = max(0.0, max(abs(u) - 6.6, abs(d) - 7.4))
    k = min(1.0, out / 2.5)
    h = (0.22 * math.sin(x * 0.7 + 1) * math.cos(z * 0.6) + 0.08 * math.sin(x * 1.9 + z * 1.4) + 0.10 * out) * k
    return GROUND_Y + h - 0.75 * math.exp(-(bank(x, z) / 1.25) ** 4)


def forest_colour(x, z):
    soil, moss, mud = rgb("806c54"), rgb("55805a"), rgb("5d5140")
    u, d = (x + z) * S, (z - x) * S
    away = min(1.0, max(0.0, math.hypot(u / 6.0, d / 6.6) - 0.55) / 0.6)
    k = min(1.0, max(0.0, 0.15 + 0.75 * away + (noise(x * 1.4, z * 1.4) - 0.5) * 0.9))
    c = soil * (1 - k) + moss * k
    w = min(1.0, max(0.0, (bank(x, z) - 1.0) / 0.7))
    return (mud * (1 - w) + c * w) * (0.88 + 0.24 * noise(x * 3.1 + 5, z * 2.7))


def rosette(b, x, y, z, n, ln, wd, lift, droop, col, sway=0.05, tip=None, segs=4):
    r = b.r
    a0 = r.uniform(0, 6.28)
    for i in range(n):
        a = a0 + 2 * math.pi * i / n + r.uniform(-0.2, 0.2)
        b.leaf((x, y, z), a, ln * r.uniform(0.8, 1.15), wd, lift * r.uniform(0.8, 1.2), droop, col * r.uniform(0.85, 1.15), segs,
               sway, tip)


def grass(b, x, y, z, s, col, n=6):
    """Tuft of single-triangle blades, always facing the camera."""
    r = b.r
    for _ in range(n):
        a, k = r.uniform(0, 6.28), r.uniform(0.6, 1.2) * s
        o = np.array([x + math.cos(a) * 0.05, y - 0.02, z + math.sin(a) * 0.05])
        t = o + np.array([math.cos(a) * 0.45 * k, k, math.sin(a) * 0.45 * k])
        w = RIGHT * 0.028
        c = col * r.uniform(0.8, 1.2)
        b.tri([o - w, o + w, t], [norm((math.cos(a) * 0.3, 1, math.sin(a) * 0.3))] * 3, c, cols=[c * 0.55, c * 0.55, c * 1.35])


def stone(b, x, y, z, s, c):
    r = b.r
    b.blob(x, y, z, s * r.uniform(0.8, 1.2), s * r.uniform(0.5, 0.8), s * r.uniform(0.8, 1.2), c, 0.16, 7, 5)


def forest_props(b):
    R = b.r
    H = forest_height
    rock, moss = rgb("8b938c"), rgb("6d9a55")

    prev = None
    for i in range(0, 62):
        d = -20 + i * 0.6
        c = stream(d)
        slope = (stream(d + 0.1) - stream(d - 0.1)) / 0.2
        t = norm((1, -slope, 0))
        cur = []
        for o in (-1.35, -0.5, 0.5, 1.35):
            x, z = W(c + o * t[0], d + o * t[1])
            cur.append(np.array([x, GROUND_Y - 0.34, z]))
        if prev is not None and d < 13:
            for k in range(3):
                b.quad(prev[k], prev[k + 1], cur[k + 1], cur[k], rgb("4f8f98") * (0.6 if k != 1 else 0.75), (0, 1, 0), 9,
                       anim=(WATER, 0, 0, 0, 0))
        prev = cur
    for _ in range(44):
        d = R.uniform(-16, 12)
        x, z = W(stream(d) + R.choice((-1, 1)) * R.uniform(1.25, 1.7), d)
        if abs((x + z) * S) < 6.2 and abs(d) < 7:
            continue
        stone(b, x, H(x, z) + 0.05, z, R.uniform(0.15, 0.42), rock * R.uniform(0.8, 1.1))

    # Mossy terraces and a waterfall close the scene behind the board.
    for k in range(34):
        s = -15 + 30 * k / 33
        for lvl in range(5):
            u = s + R.uniform(-0.4, 0.4)
            d = 12.0 + lvl * 1.5 - abs(s) * 0.30
            if abs(u - 1.5) < 1.5:
                d += 1.0
            x, z = W(u, d)
            hh = 1.0 + lvl * 1.7 + R.uniform(-0.3, 0.3)
            b.box(x, -0.6, z, R.uniform(1.3, 2.0), hh + 0.6, R.uniform(1.3, 2.0), rgb("7c8a74") * R.uniform(0.8, 1.1),
                  moss * R.uniform(0.85, 1.15), yaw=R.uniform(-0.3, 0.3), seg=1.0)
    for d, y0, y1 in ((12.3, -0.36, 1.9), (13.8, 1.8, 3.6), (15.3, 3.5, 5.3)):
        a, c = W(0.6, d), W(2.4, d)
        b.quad((a[0], y0, a[1]), (c[0], y0, c[1]), (c[0], y1, c[1]), (a[0], y1, a[1]), rgb("8fc4c8"), norm((1, 0, -1)), 0.8,
               anim=(FALL, 0, 0, 0, 0), e=0.55)
        a2, c2 = W(0.6, d + 1.9), W(2.4, d + 1.9)
        b.quad((a[0], y1, a[1]), (c[0], y1, c[1]), (c2[0], y1, c2[1]), (a2[0], y1, a2[1]), rgb("8cc4c6"), (0, 1, 0), 0.9,
               anim=(WATER, 0, 0, 0, 0))
    for _ in range(9):
        x, z = W(1.5 + R.uniform(-1.2, 1.2), 11.9 + R.uniform(-0.5, 0.2))
        b.blob(x, -0.3, z, 0.35, 0.18, 0.35, rgb("dff5f3"), 0.1, 6, 4, e=0.7)

    def fern(u, d, s=1.0):
        x, z = W(u, d)
        c = R.choice(GREENS + [rgb("5f8fb0"), rgb("8a7cc0"), rgb("c2b04e")])
        rosette(b, x, H(x, z), z, R.randint(8, 11), 1.15 * s, 0.13 * s, 0.75, 0.85, c, 0.04, c * 1.35)

    def sprout(u, d, s):
        """Small layered plant in a dreamlike hue."""
        x, z = W(u, d)
        c = R.choice([rgb(q) for q in ("6fc3c4", "8f86d6", "c9c45a", "7fbf6a", "5f9fd0")])
        for k in range(4):
            rosette(b, x, H(x, z) + s * (0.12 + 0.26 * k), z, 7, s * (0.62 - 0.13 * k), 0.1 * s, 0.25, 0.75, c * (0.8 + 0.14 * k), 0.02,
                    c * 1.4, 2)

    def banana(u, d, s=1.0):
        x, z = W(u, d)
        y = H(x, z)
        b.cyl(x, y - 0.1, z, 0.12 * s, 0.08 * s, 0.7 * s, rgb("86a05a"), 7)
        rosette(b, x, y + 0.5 * s, z, 6, 1.7 * s, 0.34 * s, 0.95, 0.95, R.choice(GREENS[:4]), 0.07)

    def palm(u, d, h, s=1.0):
        x, z = W(u, d)
        y = H(x, z)
        lx, lz = R.uniform(-0.4, 0.4), R.uniform(-0.4, 0.4)
        b.cyl(x, y - 0.2, z, 0.2 * s, 0.12 * s, h, rgb("94805f"), 8, lean=(lx, lz))
        rosette(b, x + lx, y + h - 0.25, z + lz, 11, 2.0 * s, 0.24 * s, 0.45, 0.85, R.choice(GREENS), 0.10, rgb("9fcf68"))
        rosette(b, x + lx, y + h - 0.15, z + lz, 6, 1.4 * s, 0.2 * s, 0.95, 0.9, GREENS[3], 0.10)

    def giant(u, d, h, s=1.0):
        """Canopy tree: buttressed trunk with stacked leaf masses."""
        x, z = W(u, d)
        y = H(x, z)
        bark = rgb("80674f")
        b.cyl(x, y - 0.3, z, 0.62 * s, 0.34 * s, 1.1, bark, 10, top=False)
        b.cyl(x, y + 0.8, z, 0.34 * s, 0.26 * s, h, bark, 10)
        top = y + 0.8 + h
        for i in range(7):
            a = i * 0.9 + R.uniform(-0.2, 0.2)
            q = (0 if i == 0 else R.uniform(0.8, 1.35)) * s
            cx, cz, cy = x + math.cos(a) * q, z + math.sin(a) * q, top + (0.45 if i == 0 else R.uniform(-0.45, 0.15)) * s
            g = R.choice(GREENS)
            rad = R.uniform(0.75, 1.05) * s
            b.blob(cx, cy, cz, rad, rad * 0.62, rad, g * 0.8, 0.14, 9, 6)
            for _ in range(8):
                ph, k = R.uniform(0, 6.28), R.uniform(0.2, 0.95)
                rosette(b, cx + math.cos(ph) * rad * k, cy + rad * 0.62 * math.sqrt(1 - k * k) + 0.02, cz + math.sin(ph) * rad * k,
                        4, 0.42 * s, 0.1 * s, 0.35, 0.7, g * R.uniform(1.0, 1.35), 0.03, None, 3)

    def ruin(u, d):
        cx, cz = W(u, d)
        y = H(cx, cz)
        st = rgb("b9bda8")
        b.cyl(cx, y - 0.4, cz, 1.4, 1.35, 0.55, st * 0.8, 20, topcol=st)
        b.ring(cx, y + 0.165, cz, 0.9, 1.0, rgb("bfe6d2"), 28, e=0.6, anim=(PULSE, 0.7, 1, 0, 0))
        for i in range(8):
            a = i * math.pi / 4 + 0.2
            b.box(cx + 1.15 * math.cos(a), y + 0.1, cz + 1.15 * math.sin(a), 0.34, R.choice((0.4, 0.8, 1.3, 1.6)), 0.3,
                  st * R.uniform(0.8, 1.05), moss * 1.1, yaw=-a + R.uniform(-0.1, 0.1))

    ruin(-9.3, -4.0)
    ruin(-3.6, -12.8)
    for u, d, h, s in ((-12.0, 0.4, 2.4, 1.15), (13.4, -0.6, 2.4, 1.1), (-9.3, 5.2, 2.6, 1.0), (12.6, 4.8, 2.8, 1.0),
                       (-14.0, -6.2, 1.6, 1.0), (13.9, -7.0, 1.4, 1.0), (-4.6, 9.6, 2.2, 0.9), (6.4, 10.4, 2.4, 0.95),
                       (4.6, -14.6, 0.9, 0.95)):
        giant(u, d, h, s)
    for u, d, h, s in ((-8.0, 1.6, 1.9, 0.8), (-11.4, -7.2, 1.2, 0.85), (7.8, 5.2, 1.9, 0.8), (-13.2, 4.6, 2.6, 0.9),
                       (13.0, -4.0, 1.7, 0.85), (-2.2, 10.0, 1.7, 0.75), (0.4, -14.6, 0.8, 0.85), (7.3, -7.0, 1.3, 0.75)):
        palm(u, d, h, s)
    for u, d, s in ((-7.6, -1.0, 0.8), (-7.6, -6.6, 0.8), (7.4, 1.8, 0.75), (-10.8, -1.6, 0.9), (-6.6, 7.6, 0.8), (4.4, 8.6, 0.75),
                    (4.8, -10.8, 0.7), (-5.2, -9.8, 0.65), (12.2, 1.6, 0.9), (0.6, -11.6, 0.6)):
        banana(u, d, s)
    placed = 0
    while placed < 85:
        u, d = R.uniform(-14.5, 14.5), R.uniform(-17.5, 11.5)
        x, z = W(u, d)
        if bank(x, z) < 1.7 or (abs(u) < 6.7 and -7.6 < d < 6.6) or not visible_uv(np.array([[x, 0, z]]))[0]:
            continue
        placed += 1
        if R.random() < 0.62:
            fern(u, d, R.uniform(0.55, 1.05))
        else:
            sprout(u, d, R.uniform(0.7, 1.2))
    for _ in range(30):
        u, d = R.uniform(-14, 14), R.uniform(-16, 11)
        x, z = W(u, d)
        if bank(x, z) < 1.6 or (abs(u) < 6.7 and -7.6 < d < 6.6):
            continue
        stone(b, x, H(x, z) + 0.05, z, R.uniform(0.25, 0.7), (rock * 0.65 + moss * 0.35) * R.uniform(0.8, 1.1))
    for _ in range(26):
        u = R.uniform(-13, 13)
        x, z = W(u, 11.4 - abs(u) * 0.28)
        if abs(u - 1.5) > 1.6:
            rosette(b, x, R.uniform(1.0, 3.8), z, 7, 0.95, 0.16, 0.5, 1.15, R.choice(GREENS), 0.05)

    for _ in range(130):
        u, v = R.uniform(-14.5, 14.5), R.uniform(-13, 13)
        if (abs(u) > 7 and abs(v) > 7) or (abs(u) < 5.8 and abs(v) < 6):
            continue
        p = RIGHT * u + UP * v + TO_CAMERA * 4.0
        s, w = R.uniform(0.35, 0.7), RIGHT * 0.011
        c = rgb("c8e4e6") * R.uniform(0.08, 0.16)
        b.quad(p - w, p + w, p + w + [0, s, 0], p - w + [0, s, 0], c, TO_CAMERA, 9, fx=True,
               anim=(RAIN, R.uniform(0, 8), R.uniform(8, 11), 8.0, 0), cols=[c, c, c * 0, c * 0])
    for u, d, w in ((-7.4, 3.0, 1.0), (-3.0, 5.0, 0.8), (3.4, 3.6, 1.1), (8.6, 0.6, 0.9), (0.8, 8.8, 0.8)):
        x, z = W(u, d)
        o = np.array([x, 0.05, z])
        t = o + np.array([0, 9.0, 0]) + RIGHT * 2.6
        c = rgb("f4f2c4") * 0.075
        for s0, s1, k0, k1 in ((-1, 0, 0, 1), (0, 1, 1, 0)):
            b.quad(o + RIGHT * w * s0, o + RIGHT * w * s1, t + RIGHT * w * s1, t + RIGHT * w * s0, c, TO_CAMERA, 9, fx=True,
                   cols=[c * 0, c * 0, c * k1, c * k0])


def forest_level(b, level):
    r = b.r

    def moss_cap(b, x, z):
        for _ in range(4):
            grass(b, x + r.uniform(-.36, .36), 1.0, z + r.uniform(-.36, .36), r.uniform(0.10, 0.2), r.choice(GREENS), 4)

    def ramp_grass(b, P, N, Y, q):
        for _ in range(9):
            side, v = q.choice((-1, 1)), q.uniform(-.45, .45)
            p = P(side * q.uniform(.50, .56), v, 0)
            grass(b, p[0], GROUND_Y, p[2], q.uniform(0.10, 0.2), q.choice(GREENS), 4)

    put_board(b, level, dict(ramp_detail=ramp_grass, half=0.455, corner=0.13, jitter=0.03, mottle=0.075, checker=0.90, tile=rgb("e2dfca"),
                             block=rgb("a9aea0"), block_corner=0.07, cap=rgb("93a878"), wall_detail=moss_cap))
    terrain(b, forest_height, forest_colour, level)
    # Grass grows along the outer edge of the slabs and in a few joints.
    for cx, cz in sorted(level.solid - level.collapse):
        for dx, dz in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            nb = (cx + dx, cz + dz)
            if nb in level.solid:
                continue
            for _ in range(3):
                t, o = r.uniform(-0.48, 0.48), r.uniform(0.5, 0.62)
                x, z = level.rel(cx + dx * o + dz * t, cz + dz * o + dx * t)
                grass(b, x, GROUND_Y, z, r.uniform(0.12, 0.26), r.choice(GREENS), 5)
        if r.random() < 0.4:
            x, z = level.rel(cx + 0.5, cz + 0.5)
            grass(b, x, GROUND_Y, z, 0.12, r.choice(GREENS), 4)
    for cx, cz in level.gaps(2):
        inside = level.x0 <= cx <= level.x1 and level.z0 <= cz <= level.z1
        x, z = level.rel(cx, cz)
        for _ in range(r.randint(3, 5)):
            X, Z = x + r.uniform(-.42, .42), z + r.uniform(-.42, .42)
            grass(b, X, forest_height(X, Z), Z, r.uniform(0.14, 0.30), r.choice(GREENS), 6)
        k = r.random()
        if k < (0.55 if inside else 0.25):
            stone(b, x + r.uniform(-.2, .2), 0.03, z + r.uniform(-.2, .2), r.uniform(0.13, 0.25), rgb("9aa096") * r.uniform(0.8, 1.05))
        elif k < 0.8:
            c = r.choice(GREENS + [rgb("7fc4c4"), rgb("9a92d8")])
            rosette(b, x, GROUND_Y, z, 7, 0.38, 0.055, 0.6, 0.9, c, 0, c * 1.3, 3)


# ------------------------------------------------------------------ Lab

LAB_LOOK = dict(sky=rgb("bccfee") * 0.44, bounce=rgb("7486a8") * 0.4, sun=rgb("fff2e2") * 0.62,
                fog=(rgb("16233a"), 0.65, 1.5, 0.55))
LAB_GLOW, LAB_VIOLET = rgb("bfe4ff"), rgb("b7a4ff")
DIAL = 8.0


def lab_height(x, z):
    return GROUND_Y


def lab_colour(x, z):
    """Metal floor plates on the same grid as the board."""
    r = math.hypot(x, z)
    c = rgb("64748c")
    if DIAL - 0.55 < r < DIAL + 0.45:
        c = rgb("55637a")
    return c * (0.97 + 0.06 * noise(x * 2.3, z * 2.1))


def lab_props(b):
    R = b.r
    F = GROUND_Y
    steel, dark, white = rgb("9aa8bc"), rgb("4a566a"), rgb("d8dfe8")
    glow, violet = LAB_GLOW, LAB_VIOLET
    y = F + 0.012

    # Chronometer inlaid in the floor around the board.
    b.ring(0, y, 0, DIAL + 0.12, DIAL + 0.19, glow, 80, e=0.85)
    b.ring(0, y, 0, DIAL - 0.62, DIAL - 0.58, violet, 72, e=0.7)
    for i in range(60):
        a = 2 * math.pi * i / 60
        big = i % 5 == 0
        r0, r1, w = (DIAL - 0.45, DIAL + 0.02, 0.05) if big else (DIAL - 0.2, DIAL + 0.02, 0.022)
        h, s, o = np.array([math.cos(a), 0, math.sin(a)]), np.array([-math.sin(a), 0, math.cos(a)]), np.array([0, y, 0])
        b.quad(o + h * r0 - s * w, o + h * r0 + s * w, o + h * r1 + s * w, o + h * r1 - s * w, white, (0, 1, 0), 9, e=0.75 if big else 0.4)
    for a0, span, sp, c in ((0, 0.9, 0.10, glow), (2.4, 0.5, 0.10, glow), (4.2, 0.7, 0.10, violet)):
        b.ring(0, y + 0.01, 0, DIAL - 0.55, DIAL - 0.48, c, 18, a0, a0 + span, e=1.0, anim=(ROTATE, sp, 0, 0, 0))

    # Two walls meeting behind the board.
    wall, wall2, D = rgb("8391a6"), rgb("66748a"), 8.9
    for side in (0, 1):
        def P(s, yy, out=0.0):
            return np.array([-D + out, yy, D - s]) if side == 0 else np.array([-D + s, yy, D - out])

        n = (1, 0, 0) if side == 0 else (0, 0, -1)

        def panel(s0, s1, y0, y1, out, c, **k):
            b.quad(P(s0, y0, out), P(s1, y0, out), P(s1, y1, out), P(s0, y1, out), c, n, 1.0, **k)

        def block(s0, s1, y0, y1, d, c, **k):
            m = P((s0 + s1) / 2, y0, d / 2)
            b.box(m[0], y0, m[2], d if side == 0 else s1 - s0, y1 - y0, s1 - s0 if side == 0 else d, c, **k)

        panel(0, 30, F, 13, 0, wall2)
        for i in range(10):
            s = i * 3
            block(s + 0.12, s + 2.88, F, F + 0.5, 0.35, dark)
            block(s + 0.15, s + 2.85, F + 0.6, F + 2.6, 0.16, wall * R.uniform(0.94, 1.06))
            block(s - 0.14, s + 0.14, F, 9, 0.5, steel * 0.85)
            block(s + 0.15, s + 2.85, F + 5.0, F + 8.2, 0.16, wall2)
            panel(s + 0.35, s + 2.65, F + 0.24, F + 0.31, 0.37, glow, e=0.9)
            if i % 3 == 1:
                block(s + 0.2, s + 2.8, F + 2.65, F + 4.9, 0.3, dark)
                panel(s + 0.4, s + 2.6, F + 2.85, F + 4.7, 0.32, rgb("7fa9cf"), e=0.9)
                for q in range(4):
                    x0 = s + 0.5 + q * 0.52
                    panel(x0, x0 + 0.34, F + 2.9, F + 3.2 + R.random() * 0.9, 0.335, rgb("3f5a7c"), e=0.95)
            else:
                block(s + 0.15, s + 2.85, F + 2.7, F + 4.9, 0.12, wall2 * 1.1)
                for q in range(3):
                    yy = F + 3.0 + q * 0.55
                    panel(s + 0.6, s + 2.4, yy, yy + 0.16, 0.14, dark)
        for yy, r in ((F + 5.2, 0.2), (F + 5.7, 0.12), (F + 6.0, 0.12)):
            block(0, 30, yy, yy + r * 2, 0.45, steel * 0.85)

    def pod(x, z, c, phase):
        """Stasis tube holding a time echo of the robot."""
        b.cyl(x, F, z, 0.95, 0.85, 0.4, dark, 18, topcol=steel)
        b.torus(x, F + 0.42, z, 0.78, 0.06, c, 20, 5, e=1.0, anim=(PULSE, 1.3, phase, 0, 0))
        b.cyl(x, F + 2.75, z, 0.8, 0.9, 0.35, steel, 18, topcol=white * 0.8)
        b.cyl(x, F + 3.1, z, 0.55, 0.35, 0.3, dark, 14)
        for i in range(4):
            a = math.pi / 4 + i * math.pi / 2
            b.cyl(x + 0.8 * math.cos(a), F + 0.3, z + 0.8 * math.sin(a), 0.06, 0.06, 2.5, steel, 6)
        body = c * 0.7
        b.box(x, F + 0.95, z, 0.5, 0.6, 0.4, body, e=0.7)
        b.box(x, F + 1.62, z, 0.62, 0.46, 0.5, body * 1.2, e=0.75)
        for sx in (-0.16, 0.16):
            b.box(x + sx, F + 0.6, z, 0.16, 0.34, 0.2, body, e=0.6)
        for i in range(18):
            a, a2 = 2 * math.pi * i / 18, 2 * math.pi * (i + 1) / 18
            p, q = np.array([math.cos(a), 0, math.sin(a)]) * 0.72, np.array([math.cos(a2), 0, math.sin(a2)]) * 0.72
            m = norm(p + q)
            facing = np.dot(m, norm([0.5, 0, -0.5]))
            if facing < -0.1:
                continue
            k = c * (0.10 + 0.30 * (1 - abs(facing)) ** 2)
            o = np.array([x, F + 0.45, z])
            b.quad(o + p, o + q, o + q + [0, 2.3, 0], o + p + [0, 2.3, 0], k, m, 9, fx=True)
        b.light(x + 0.4, F + 1.3, z - 0.4, c, 0.8, 4.2)

    def rack(x, z, face, n=3):
        for i in range(n):
            X, Z = (x, z + i * 1.05) if face == 0 else (x + i * 1.05, z)
            b.box(X, F, Z, 0.95, 2.3, 0.95, rgb("4d5a70"), rgb("8391a6"))
            for q in range(8):
                yy = F + 0.25 + q * 0.24
                for w in range(3):
                    if R.random() < 0.3:
                        continue
                    t = -0.32 + w * 0.22
                    an = (BLINK, R.uniform(1, 5), R.uniform(0, 6), 0, 0) if R.random() < 0.5 else (0,) * 5
                    pts = [(X + 0.485, yy, Z + t), (X + 0.485, yy, Z + t + 0.15), (X + 0.485, yy + 0.07, Z + t + 0.15), (X + 0.485, yy + 0.07, Z + t)] \
                        if face == 0 else [(X + t, yy, Z - 0.485), (X + t + 0.15, yy, Z - 0.485), (X + t + 0.15, yy + 0.07, Z - 0.485), (X + t, yy + 0.07, Z - 0.485)]
                    b.quad(*pts, R.choice((glow, glow, violet, white)), (1, 0, 0) if face == 0 else (0, 0, -1), 9, e=0.95, anim=an)

    def console(x, z, yaw, w=2.0):
        b.box(x, F, z, w, 0.85, 0.8, white * 0.85, steel, yaw)
        fx, fz = math.sin(yaw), math.cos(yaw)
        sx, sz = math.cos(yaw), -math.sin(yaw)
        b.box(x + fx * 0.25, F + 0.85, z + fz * 0.25, w * 0.9, 0.8, 0.1, dark, steel, yaw)
        for i, t in enumerate((-0.28, 0.02, 0.29)):
            c = np.array([x + fx * 0.19 + sx * t * w, 0, z + fz * 0.19 + sz * t * w])
            h = np.array([sx, 0, sz]) * w * 0.125
            q = lambda s, yy: c + h * s + [0, yy, 0]
            b.quad(q(-1, F + .98), q(1, F + .98), q(1, F + 1.54), q(-1, F + 1.54), rgb("6fb0dd") if i != 1 else rgb("9384d8"),
                   (-fx, 0, -fz), 9, e=0.9, anim=(PULSE, 0.9, i * 2.0, 0, 0))
        for i in range(6):
            t = (-0.4 + i * 0.16) * w
            b.box(x - fx * 0.15 + sx * t, F + 0.85, z - fz * 0.15 + sz * t, 0.2, 0.03, 0.22, glow if i % 2 else dark, yaw=yaw, e=0.6 if i % 2 else 0)

    def reactor(x, z, s=1.0):
        """Time core: glowing column inside slow counter-rotating rings."""
        b.cyl(x, F, z, 1.9 * s, 1.75 * s, 0.3, dark, 28, topcol=steel)
        b.cyl(x, F + 0.3, z, 1.2 * s, 1.0 * s, 0.4, steel, 24, topcol=white * 0.8)
        b.torus(x, F + 0.32, z, 1.5 * s, 0.05, glow, 32, 4, e=1.0)
        b.cyl(x, F + 0.7, z, 0.4 * s, 0.4 * s, 2.3 * s, rgb("dff2ff"), 14, e=1.0, anim=(PULSE, 1.1, 0, 0, 0))
        b.cyl(x, F + 0.7 + 2.3 * s, z, 0.95 * s, 1.1 * s, 0.35, steel, 24, topcol=white * 0.75)
        for i in range(3):
            a = 0.5 + i * 2 * math.pi / 3
            b.box(x + 1.2 * s * math.cos(a), F + 0.3, z + 1.2 * s * math.sin(a), 0.24, 2.3 * s + 0.7, 0.24, steel * 0.85, yaw=-a)
        for i, (r, yy, t, sp) in enumerate(((1.7, 1.1, 0.16, 0.5), (1.9, 1.7, -0.2, -0.35), (1.65, 2.3, 0.12, 0.6))):
            M = np.array([[math.cos(t), -math.sin(t), 0], [math.sin(t), math.cos(t), 0], [0, 0, 1]])
            b.torus(x, F + 0.3 + yy * s, z, r * s, 0.07, violet if i == 1 else glow, 36, 5, M, e=0.95, anim=(ROTATE, sp, 0, x, z))
        b.light(x + 1.2, F + 1.8, z - 1.2, glow, 1.3, 7.0)

    def crate(u, d, s, yaw):
        x, z = W(u, d)
        b.box(x, F, z, s, s * 0.8, s, steel * 0.95, white * 0.85, yaw)
        b.box(x, F + s * 0.32, z, s * 1.03, s * 0.12, s * 1.03, dark, yaw=yaw)

    reactor(*W(-9.4, -1.6))
    for u, d, c, ph in ((8.6, 0.9, glow, 0), (10.4, -0.9, violet, 2), (12.2, -2.7, glow, 4), (-12.6, -3.0, violet, 1),
                        (-1.7, 9.7, violet, 3), (1.7, 9.7, glow, 5)):
        pod(*W(u, d), c, ph)
    rack(-8.1, 0.2, 0, 3)
    rack(-3.0, 8.1, 1, 3)
    console(*W(-8.7, -6.2), -math.pi / 2, 2.2)
    console(*W(8.8, -5.0), 0.0, 2.2)
    rack(*W(12.0, -6.4), 1, 2)
    for u, d, s, yaw in ((-11.8, -7.4, 1.0, 0.2), (-13.0, -6.4, 1.2, 0), (10.6, -8.0, 1.0, 0.35), (-4.4, -15.0, 1.1, 0.3), (4.2, -15.4, 1.2, 0.1)):
        crate(u, d, s, yaw)
    reactor(*W(0.4, -13.6), 0.75)
    console(*W(-4.3, -11.6), -math.pi / 2, 1.8)
    console(*W(4.5, -11.8), 0.0, 1.8)
    for u, d in ((-3.2, 2.0), (3.2, 2.0), (0, -3.0), (-8, -5), (8, -4), (0, 7)):
        x, z = W(u, d)
        b.light(x, 4.2, z, rgb("e2eeff"), 0.42, 8.5)


def floor_fan(b, x, z):
    """Ventilation shaft for cells nobody can enter: steel plate, round opening, angled blades over a dark shaft."""
    F = GROUND_Y
    plate, lip, blade, shaft = rgb("56647b"), rgb("a9b6c8"), rgb("8b99af"), rgb("2a3446")
    n, hole, half = 32, 0.385, 0.485
    o = np.array([x, F, z])

    def at(a, r, y=0.0):
        return o + [math.cos(a) * r, y, math.sin(a) * r]

    def edge(a):
        return at(a, half / max(abs(math.cos(a)), abs(math.sin(a))), 0.012)

    for i in range(n):
        a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        inward = [-np.array([math.cos(a), 0, math.sin(a)]) for a in (a0, a1)]
        b.quad(at(a0, hole, 0.012), at(a1, hole, 0.012), edge(a1), edge(a0), plate, (0, 1, 0), 9)
        b.quad(at(a0, hole, 0.045), at(a1, hole, 0.045), at(a1, hole + 0.045, 0.045), at(a0, hole + 0.045, 0.045), lip, (0, 1, 0), 9)
        b.quad(at(a0, hole + 0.045, 0.045), at(a1, hole + 0.045, 0.045), at(a1, hole + 0.06, 0.012), at(a0, hole + 0.06, 0.012),
               lip * 0.7, [-inward[0], -inward[1], -inward[1], -inward[0]], 9)
        b.quad(at(a0, hole, -0.5), at(a1, hole, -0.5), at(a1, hole, 0.045), at(a0, hole, 0.045), shaft,
               [inward[0], inward[1], inward[1], inward[0]], 0.3, cols=[shaft * 0.3, shaft * 0.3, plate, plate])
    for sx in (-1, 1):
        for sz in (-1, 1):
            b.cyl(x + sx * 0.415, F + 0.012, z + sz * 0.415, 0.028, 0.024, 0.018, lip, 8)
    for i in range(6):
        a = 2 * math.pi * i / 6 + 0.2
        for k in range(3):  # each blade sweeps back and sinks towards its trailing edge
            t0, t1 = k / 3, (k + 1) / 3
            b.quad(at(a + t0 * 0.62, 0.085, -0.07 - t0 * 0.05), at(a + t1 * 0.62, 0.085, -0.07 - t1 * 0.05),
                   at(a + 0.16 + t1 * 0.72, hole - 0.02, -0.07 - t1 * 0.13), at(a + 0.16 + t0 * 0.72, hole - 0.02, -0.07 - t0 * 0.13),
                   blade * (1.12 - 0.2 * k), None, 9)
    b.cyl(x, F - 0.14, z, 0.105, 0.09, 0.12, blade * 0.8, 16, topcol=lip)


def lab_level(b, level):
    r = b.r
    F = GROUND_Y
    dark = rgb("4a566a")

    def vents(b, x, z):
        b.mode = "export"
        for k in range(3):
            yy = 0.32 + k * 0.17
            b.quad((x + .502, yy, z - .28), (x + .502, yy, z + .28), (x + .502, yy + .07, z + .28), (x + .502, yy + .07, z - .28), dark * .7, (1, 0, 0), 9)
            b.quad((x - .28, yy, z - .502), (x + .28, yy, z - .502), (x + .28, yy + .07, z - .502), (x - .28, yy + .07, z - .502), dark * .7, (0, 0, -1), 9)
        b.box(x, 0.995, z, 0.5, 0.05, 0.5, dark, rgb("7a879c"))
        b.mode = "board"

    def ramp_slots(b, P, N, Y, q):
        for side in (-1, 1):
            for k in range(3):
                v, u = 0.02 + k * 0.14, side * 0.502
                top = Y(v) - 0.16
                b.quad(P(u, v, 0.14), P(u, v + .06, 0.14), P(u, v + .06, top + .06), P(u, v, top), dark * .7, N(side, 0, 0), 9)

    put_board(b, level, dict(ramp_detail=ramp_slots, half=0.475, corner=0.05, jitter=0.0, mottle=0.012, checker=0.88, tile=rgb("dbe4ef"),
                             block=rgb("8492a8"), block_corner=0.05, cap=rgb("66748a"), wall_detail=vents))
    trench = [c for c in level.gaps() if level.x0 <= c[0] <= level.x1 and level.z0 <= c[1] <= level.z1]
    terrain(b, lab_height, lab_colour, level, trench, 0.55)
    for c in trench:
        floor_fan(b, *level.rel(*c))
    # Plate seams continue the board's grid across the whole room.
    for k in range(-24, 25):
        for m in range(-24, 24):
            for ax in (0, 1):
                gx, gz = (k + 0.5, m) if ax == 0 else (m, k + 0.5)
                side = [(math.floor(gx), math.floor(gz + 0.5)), (math.floor(gx) + 1, math.floor(gz + 0.5))] if ax == 0 else \
                    [(math.floor(gx + 0.5), math.floor(gz)), (math.floor(gx + 0.5), math.floor(gz) + 1)]
                if any(c in level.solid or c in trench for c in side) or (k + (0 if ax else 1)) % 2:
                    continue
                x, z = level.rel(gx, gz)
                if not visible_uv(np.array([[x, 0, z]]))[0] or x < -8.9 or z > 8.9:
                    continue
                w, l = (0.018, 0.5) if ax == 0 else (0.5, 0.018)
                b.quad((x - w, F + .004, z - l), (x + w, F + .004, z - l), (x + w, F + .004, z + l), (x - w, F + .004, z + l), rgb("46536a"), (0, 1, 0), 9)


# ------------------------------------------------------------------ City

CITY_LOOK = dict(sky=rgb("9a9ae0") * 0.36, bounce=rgb("8a5aa8") * 0.36, sun=rgb("d8dcff") * 0.50,
                 fog=(rgb("1c1640"), 0.75, 1.7, 0.40))
PINK, BLUE, WARM, PURPLE = rgb("ff62ac"), rgb("5fa8ff"), rgb("ffb878"), rgb("9d72ff")
ROAD0, ROAD1 = 8.2, 11.2  # street in front of the plaza, along +x and -z


def road_inset(x, z):
    """Distance to the nearest kerb inside either street (they cross at the corner), negative beside them."""
    return max(min(x - ROAD0, ROAD1 - x), min(-z - ROAD0, ROAD1 + z))


def city_height(x, z):
    return GROUND_Y - 0.12 * min(1.0, max(0.0, road_inset(x, z)) / 0.12)


def city_colour(x, z):
    k = max(x, -z)
    if road_inset(x, z) > 0:
        return rgb("4b4d68") * (0.9 + 0.2 * noise(x * 2, z * 2))
    c = rgb("6f6f92") * (0.86 + 0.28 * noise(x * 1.1, z * 1.3))
    return c * (1.12 if ROAD0 - 0.35 < k < ROAD0 else 1)


def check_street(feet, cars, mid, length):
    """Fails the build when a car would drive through a prop, props overlap each other, or two cars meet."""
    road = 1.06 + 0.1  # lane offset + half a car + clearance
    lanes = (("x street", -99, 99, -mid - road, -mid + road), ("z street", mid - road, mid + road, -99, 99))

    def hit(p, q):
        return p[1] < q[2] and q[1] < p[2] and p[3] < q[4] and q[3] < p[4]

    solids = [f for f in feet if f[0] != "tunnel top"]
    bad = [(p, q) for p in solids for q in lanes if hit(p, q)]
    bad += [(p, q) for i, p in enumerate(solids) for q in solids[:i] if hit(p, q)]
    for k in range(int(length * 20)):
        at = []
        for ax, lane, sgn, s0 in cars:
            pos = (-28 if ax == 0 else -16) + (s0 + sgn * k / 20) % length
            x, z, sx, sz = (pos, -mid + lane, 0.65, 0.31) if ax == 0 else (mid + lane, pos, 0.31, 0.65)
            at.append(("car", x - sx, x + sx, z - sz, z + sz))
        bad += [(k / 20, p, q) for i, p in enumerate(at) for q in at[:i] if hit(p, q)]
    if bad:
        raise ValueError("street overlap: %d, first %s" % (len(bad), bad[:4]))


def city_props(b):
    R = b.r
    F = GROUND_Y
    D = 8.6

    def strip(face, x, z, s0, s1, y0, y1, out, c, e, anim=(0,) * 5):
        if face == 0:
            q = [(x + out, y0, z + s0), (x + out, y0, z + s1), (x + out, y1, z + s1), (x + out, y1, z + s0)]
        else:
            q = [(x + s0, y0, z - out), (x + s1, y0, z - out), (x + s1, y1, z - out), (x + s0, y1, z - out)]
        b.quad(*q, c, (1, 0, 0) if face == 0 else (0, 0, -1), 9 if e else 1.0, e=e, anim=anim)

    def facade(face, x, z, w, y0, y1, col, step=0.55):
        """Grid of windows, part of them lit."""
        n = max(2, int(w / 0.5))
        st = w / n
        yy = y0
        while yy + 0.32 < y1:
            for i in range(n):
                k = R.random()
                c = col * R.uniform(0.7, 1.0) if k < 0.5 else rgb("3a4878")
                an = (BLINK, R.uniform(0.2, 0.6), R.uniform(0, 6), 0, 0) if R.random() < 0.05 else (0,) * 5
                strip(face, x, z, -w / 2 + i * st + 0.09, -w / 2 + (i + 1) * st - 0.09, yy, yy + 0.32, 0.012, c, 1.25 if k < 0.5 else 0.5, an)
            yy += step

    def sign(face, x, z, y0, y1, w, c):
        nx, nz = (1, 0) if face == 0 else (0, -1)
        b.box(x + nx * 0.2, y0, z + nz * 0.2, 0.16 if face == 0 else w, y1 - y0, w if face == 0 else 0.16, rgb("2c2c4a"))
        an = (BLINK, R.uniform(0.4, 1.0), R.uniform(0, 6), 0, 0)
        yy = y1 - 0.12
        while yy > y0 + 0.25:
            h = R.choice((0.07, 0.07, 0.24))
            for k in ((-0.32, 0.32),) if h < 0.2 else ((-0.32, -0.12), (0.10, 0.32)):
                strip(face, x, z, k[0] * w, k[1] * w, yy - h, yy, 0.285, c, 1.5, an)
            yy -= h + 0.1
        b.light(x + nx * 0.9, (y0 + y1) / 2, z + nz * 0.9, c, 2.2, 5.0)

    def shop(face, x, z, w, c, height, wallcol):
        """Building with a lit shop front facing the plaza."""
        nx, nz = (1, 0) if face == 0 else (0, -1)
        dp = 3.0
        X, Z = x - nx * dp / 2, z - nz * dp / 2
        b.box(X, F, Z, dp if face == 0 else w, height, w if face == 0 else dp, wallcol, wallcol * 1.2, seg=1.0)
        strip(face, x, z, -w * 0.42, w * 0.10, F + 0.25, F + 1.25, 0.015, c * 0.9, 1.2)
        for k in range(3):
            t = -w * 0.42 + (k + 0.5) * w * 0.52 / 3
            strip(face, x, z, t - 0.12, t + 0.12, F + 0.25, F + 0.55 + R.random() * 0.35, 0.03, c * 0.3, 0.9)
        strip(face, x, z, w * 0.18, w * 0.38, F, F + 1.2, 0.015, rgb("5a5f8c"), 0.7)
        aw = (0.6, 0.08, w * 0.94) if face == 0 else (w * 0.94, 0.08, 0.6)
        b.box(x + nx * 0.3, F + 1.42, z + nz * 0.3, *aw, c * 0.55, c * 0.62)
        strip(face, x, z, -w * 0.47, w * 0.47, F + 1.40, F + 1.47, 0.61, c, 1.6)
        facade(face, x, z, w * 0.92, F + 1.9, F + height - 0.2, R.choice((WARM, WARM, BLUE, PURPLE)))
        b.light(x + nx * 1.2, F + 1.1, z + nz * 1.2, c, 2.6, 6.0)

    walls = [rgb(q) for q in ("6a6796", "5d6a98", "7a6294", "5a7494")]
    cols = [WARM, PINK, BLUE, PURPLE]
    s = 0.0
    i = 0
    while s < 26:
        w = R.choice((2.4, 2.8, 3.2))
        for face in (0, 1):
            c = cols[(i + face * 2) % 4]
            hh = R.uniform(3.6, 5.4) if s > 3 else 6.5
            m = s + w / 2
            x, z = (-D, D - m) if face == 0 else (-D + m, D)
            shop(face, x, z, w - 0.06, c, hh, walls[(i + face) % 4])
            if (i + face) % 2 == 0:
                sign(face, x + (0 if face == 0 else w * 0.32), z + (w * 0.32 if face == 0 else 0), F + 1.7, F + 3.1, 0.55, cols[(i + face + 1) % 4])
        s += w
        i += 1
    # Skyline above the shops, seen in portrait.
    for k in range(9):
        for face in (0, 1):
            m = k * 3.1 + R.uniform(-0.3, 0.3)
            w, h = R.uniform(2.2, 2.9), R.uniform(8, 13)
            x, z = (-D - 3.3, D - m + 2.0) if face == 0 else (-D + m - 2.0, D + 3.3)
            c = walls[(k + face * 2) % 4] * 0.8
            b.box(x - (w / 2 if face == 0 else 0), F, z + (w / 2 if face else 0), w, h, w, c, c * 1.2, seg=1.3)
            facade(face, x, z, w * 0.9, F + 3.5, F + h - 0.3, R.choice(cols), 0.6)

    # Street furniture beside the plaza. Every footprint is kept, so check_street can prove the cars stay clear of it.
    feet = []

    def foot(name, x, z, sx, sz):
        feet.append((name, x - sx / 2, x + sx / 2, z - sz / 2, z + sz / 2))

    def lamp(u, d, c):
        x, z = W(u, d)
        foot("lamp", x, z, 0.42, 0.42)
        b.cyl(x, F, z, 0.14, 0.10, 0.2, rgb("4a4d70"), 8)
        b.cyl(x, F + 0.2, z, 0.045, 0.04, 2.1, rgb("6a6e96"), 6)
        b.box(x, F + 2.3, z, 0.42, 0.10, 0.42, rgb("4a4d70"), rgb("8286b0"))
        b.box(x, F + 2.2, z, 0.34, 0.10, 0.34, c, e=1.0)
        b.light(x, F + 2.0, z, c, 1.7, 5.0)
        x0 = np.array([x, F + 0.01, z])
        for q in range(14):
            a, a2 = 2 * math.pi * q / 14, 2 * math.pi * (q + 1) / 14
            k = c * 0.16
            b.tri([x0, x0 + [1.5 * math.cos(a), 0, 1.5 * math.sin(a)], x0 + [1.5 * math.cos(a2), 0, 1.5 * math.sin(a2)]], [(0, 1, 0)] * 3, k,
                  fx=True, cols=[k, k * 0, k * 0])

    def planter(u, d, w=1.6, along=0):
        x, z = W(u, d)
        sx, sz = (w, 0.7) if along == 0 else (0.7, w)
        foot("planter", x, z, sx, sz)
        b.box(x, F, z, sx, 0.42, sz, rgb("77789c"), rgb("5a4c50"))
        b.box(x, F + 0.06, z, sx + 0.02, 0.05, sz + 0.02, BLUE, e=0.8)
        for q in range(4):
            t = (-0.36 + q * 0.24) * w
            c = R.choice((rgb("5f9a80"), rgb("6aa28f"), rgb("8a7fc0")))
            rosette(b, x + (t if along == 0 else 0), F + 0.4, z + (0 if along == 0 else t), 8, 0.55, 0.09, 0.8, 0.8, c, 0.03, c * 1.3, 3)

    def vending(u, d, face, c):
        x, z = W(u, d)
        foot("vending", x, z, 0.8, 0.8)
        b.box(x, F, z, 0.8, 1.5, 0.8, rgb("6d6f9c"), rgb("8c8fb8"))
        strip(face, x, z, -0.30, 0.16, F + 0.5, F + 1.35, 0.415, c, 0.95, (PULSE, 0.8, R.uniform(0, 6), 0, 0))
        for q in range(3):
            strip(face, x, z, -0.26, 0.12, F + 0.62 + q * 0.24, F + 0.66 + q * 0.24, 0.42, c * 0.25, 0.9)
        nx, nz = (1, 0) if face == 0 else (0, -1)
        b.light(x + nx * 0.8, F + 0.9, z + nz * 0.8, c, 0.8, 2.6)

    def bench(u, d, along):
        x, z = W(u, d)
        sx, sz = (1.5, 0.45) if along == 0 else (0.45, 1.5)
        foot("bench", x, z, sx, sz)
        b.box(x, F + 0.28, z, sx, 0.09, sz, rgb("a08a90"), rgb("c0a8a4"))
        b.box(x, F, z, sx * 0.8, 0.28, sz * 0.7, rgb("50527a"))

    def holo(u, d, c):
        """Slow holographic ring over a round base."""
        x, z = W(u, d)
        foot("holo", x, z, 1.9, 1.9)
        b.cyl(x, F, z, 0.95, 0.85, 0.3, rgb("5a5d88"), 22, topcol=rgb("8286b0"))
        b.torus(x, F + 0.32, z, 0.7, 0.045, c, 26, 4, e=1.0)
        for q in range(3):
            b.torus(x, F + 0.95 + q * 0.42, z, 0.72 - q * 0.17, 0.035, c * 0.8, 26, 4, fx=True, anim=(ROTATE, 0.5, 0, x, z))
        b.light(x, F + 1.2, z, c, 1.0, 3.8)

    for u, d, c in ((-7.0, -1.4, WARM), (7.0, -1.4, WARM), (-6.1, -3.9, PINK), (6.1, -3.9, BLUE), (-5.4, 5.4, WARM), (5.4, 5.4, WARM),
                    (-3.4, -8.2, WARM), (3.4, -8.2, WARM)):
        if abs(u) < 5 and d < 0:
            continue
        lamp(u, d, c)
    for u, d, w, al in ((-7.8, 1.3, 1.8, 1), (7.8, 1.3, 1.8, 0), (-4.2, -5.6, 1.6, 0), (4.2, -5.6, 1.6, 1), (-9.0, -0.9, 1.8, 0),
                        (9.1, -0.6, 1.8, 1), (-1.6, 9.2, 1.6, 1), (1.6, 9.2, 1.6, 0), (0, -9.6, 1.5, 0)):
        planter(u, d, w, al)
    vending(-9.8, 0.9, 0, BLUE)
    vending(-10.6, 0.1, 0, PINK)
    vending(9.9, 0.7, 1, PURPLE)
    bench(-7.5, -2.4, 0)
    bench(7.5, -2.4, 1)
    holo(-2.6, -6.8, PURPLE)
    holo(2.6, -6.8, BLUE)
    holo(0.0, 7.6, PURPLE)

    # Street in front of the plaza with slow traffic, and low roofs beyond it.
    mid = (ROAD0 + ROAD1) / 2
    for k in range(-24, 12):
        t = k * 1.0
        if t < mid - 1:
            b.quad((t, F - .115, -mid - .04), (t + .5, F - .115, -mid - .04), (t + .5, F - .115, -mid + .04), (t, F - .115, -mid + .04), rgb("b9b6e0"), (0, 1, 0), 9)
            b.quad((mid - .04, F - .115, -t - .5), (mid + .04, F - .115, -t - .5), (mid + .04, F - .115, -t), (mid - .04, F - .115, -t), rgb("b9b6e0"), (0, 1, 0), 9)
    # The cars leave through a tunnel in each facade and drive straight on over the crossing.
    for face in (0, 1):
        x, z = (-D, -mid) if face == 0 else (mid, D)
        nx, nz = (1, 0) if face == 0 else (0, -1)
        for o, y0, h, w in ((0, F + 1.1, 0.9, 3.6), (-1.65, F, 1.1, 0.3), (1.65, F, 1.1, 0.3)):
            bx, bz = x + nx * 0.5 + (0 if face == 0 else o), z + nz * 0.5 + (o if face == 0 else 0)
            b.box(bx, y0, bz, 1.0 if face == 0 else w, h, w if face == 0 else 1.0, rgb("5a5d88"), rgb("7478a4"))
            foot("tunnel top" if o == 0 else "tunnel side", bx, bz, 1.0 if face == 0 else w, w if face == 0 else 1.0)
        strip(face, x, z, -1.5, 1.5, F - 0.12, F + 1.1, 0.06, rgb("14142a"), 0)
        strip(face, x, z, -1.7, 1.7, F + 1.2, F + 1.27, 1.01, BLUE, 1.4)
    cars = []
    L = 44.0
    for ax in (0, 1):
        for lane, sgn in ((-0.75, 1), (0.75, -1)):
            for q in range(4):
                # The two streets reach the crossing half a gap apart, so their cars never meet there.
                gap = q * L / 4 + ax * L / 8 + R.uniform(-0.7, 0.7)
                s0 = (mid + 28 - sgn * gap if ax == 0 else -mid + 16 - sgn * gap) % L
                cars.append((ax, lane, sgn, s0))
                pos = (-28 if ax == 0 else -16) + s0
                x, z = (pos, -mid + lane) if ax == 0 else (mid + lane, pos)
                an = (TRAVEL, s0, sgn * 1.7, L, ax)
                body = R.choice((rgb("8a7fd0"), rgb("6f9fd8"), rgb("d08ab0"), rgb("c8b090"))) * 0.75
                a, c2 = (1.25, 0.62) if ax == 0 else (0.62, 1.25)
                y = F - 0.06
                b.box(x, y, z, a, 0.24, c2, body, body * 1.25, seg=9, e=0.8, anim=an)
                b.box(x, y + 0.24, z, a * (0.55 if ax == 0 else 0.82), 0.18, c2 * (0.82 if ax == 0 else 0.55), rgb("37406a"), rgb("8f9cc8"), seg=9, e=0.9, anim=an)
                for f, c in ((sgn, rgb("fff0cc")), (-sgn, rgb("ff6a78"))):
                    o = f * 0.635
                    for t in (-0.2, 0.2):
                        b.box(x + (o if ax == 0 else t), y + 0.09, z + (t if ax == 0 else o), 0.03 if ax == 0 else 0.14, 0.08, 0.14 if ax == 0 else 0.03, c, seg=9, e=1.4, anim=an)
    for k in range(9):
        for ax in (0, 1):
            t = -14 + k * 2.9
            if t > mid - 2.6:
                continue  # the crossing street runs on here
            c = walls[(k + ax) % 4]
            h = R.uniform(0.9, 1.9)
            x, z = (t, -ROAD1 - 1.9) if ax == 0 else (ROAD1 + 1.9, -t)
            foot("roof", x, z, 2.7, 2.7)
            b.box(x, F, z, 2.7, h, 2.7, c, c * 1.15, seg=1.0)
            b.box(x + 0.5, F + h, z - 0.4, 0.7, 0.35, 0.6, c * 1.2)
            for g in (0, 1):
                facade(g, x + (1.35 if g == 0 else 0), z - (0 if g == 0 else 1.35), 2.5, F + 0.35, F + h - 0.1, WARM)
    foot("roof", ROAD1 + 2.4, -ROAD1 - 2.4, 3.6, 3.6)
    check_street(feet, cars, mid, L)
    b.box(ROAD1 + 2.4, F, -ROAD1 - 2.4, 3.6, 1.2, 3.6, walls[0], walls[0] * 1.15, seg=1.0)
    for u, d in ((-3, 1.5), (3, 1.5), (0, -3.5), (0, 4.5)):
        x, z = W(u, d)
        b.light(x, 4.0, z, rgb("f1e6ff"), 0.40, 7.5)


def city_level(b, level):
    r = b.r
    F = GROUND_Y

    def cap(b, x, z):
        b.mode = "export"
        for sx, sz, w, dd in ((0.46, 0, 0.03, 0.8), (0, -0.46, 0.8, 0.03)):
            b.box(x + sx, 0.965, z + sz, w, 0.05, dd, rgb("b7a6ff"), e=0.75)
        b.mode = "board"

    def ramp_lights(b, P, N, Y, q):
        b.mode = "export"
        for u in (-0.455, 0.455):
            g = N(0, -1, 1) * 0.006
            b.quad(*[P(u + du, v, Y(v)) + g for du, v in ((-.014, -.44), (.014, -.44), (.014, .44), (-.014, .44))], rgb("b7a6ff"), N(0, -1, 1), 9, e=0.75)
        b.mode = "board"

    put_board(b, level, dict(ramp_detail=ramp_lights, half=0.47, corner=0.06, jitter=0.006, mottle=0.035, checker=0.87, tile=rgb("e2deee"),
                             block=rgb("8583ae"), block_corner=0.06, cap=rgb("6d6b96"), wall_detail=cap))
    terrain(b, city_height, city_colour, level)
    # Small paving joints around the board, planters and grates where the board has gaps.
    for k in range(-24, 25):
        for ax in (0, 1):
            for m in range(-24, 24):
                gx, gz = (k + 0.5, m) if ax == 0 else (m, k + 0.5)
                side = [(math.floor(gx), math.floor(gz + 0.5)), (math.floor(gx) + 1, math.floor(gz + 0.5))] if ax == 0 else \
                    [(math.floor(gx + 0.5), math.floor(gz)), (math.floor(gx + 0.5), math.floor(gz) + 1)]
                x, z = level.rel(gx, gz)
                if any(c in level.solid for c in side) or max(x, -z) > ROAD0 - 0.5 or x < -8.6 or z > 8.6 or not visible_uv(np.array([[x, 0, z]]))[0]:
                    continue
                w, l = (0.014, 0.5) if ax == 0 else (0.5, 0.014)
                b.quad((x - w, F + .004, z - l), (x + w, F + .004, z - l), (x + w, F + .004, z + l), (x - w, F + .004, z + l), rgb("50506f"), (0, 1, 0), 9)
    for cx, cz in level.gaps():
        x, z = level.rel(cx, cz)
        # Scattered flower beds; the rest stays open plaza, so the board never reads as one separate square.
        if r.random() > 0.38:
            continue
        b.box(x, F, z, 0.88, 0.14, 0.88, rgb("8f90b4"), rgb("6a6470"))
        for _ in range(12):
            grass(b, x + r.uniform(-.36, .36), F + 0.14, z + r.uniform(-.36, .36), r.uniform(0.16, 0.30),
                  r.choice((rgb("7cc4a4"), rgb("6fb898"), rgb("a595e0"), rgb("62a89c"))), 6)


# ------------------------------------------------------------------ Volcano

VOLCANO_LOOK = dict(sky=rgb("b8a6b4") * 0.46, bounce=rgb("a2563c") * 0.50, sun=rgb("ffdcc0") * 0.72,
                    fog=(rgb("3a1a1e"), 0.62, 1.55, 0.42))
# Deep red-orange, so lava never reads as the amber of plates and doors.
LAVA, LAVA_HOT, LAVA_DARK = rgb("dd3014"), rgb("ff6a2c"), rgb("861a12")
BASALT = [rgb(q) for q in ("5d5560", "6a5f66", "514a57", "746468")]
MOAT = 9.0


def moat(x, z):
    """Distance to the middle of the lava river that circles the board's island."""
    u, d = (x + z) * S, (z - x) * S
    a = math.atan2(d, u)
    r = MOAT * (1 + 0.035 * math.sin(3 * a + 0.6) + 0.03 * math.sin(7 * a))
    return abs(math.hypot(u, d * 0.97) - r)


def volcano_height(x, z):
    u, d = (x + z) * S, (z - x) * S
    out = max(0.0, max(abs(u) - 6.4, abs(d) - 6.8))
    k = min(1.0, out / 2.0)
    h = (0.20 * math.sin(x * 0.9 + 1) * math.cos(z * 0.8) + 0.10 * math.sin(x * 2.3 + z * 1.7) + 0.05 * out) * k
    return GROUND_Y + h - 0.85 * math.exp(-(moat(x, z) / 1.05) ** 4)


def volcano_colour(x, z):
    ash, rock, ember = rgb("6b5f66"), rgb("4c444e"), rgb("e0552a")
    k = noise(x * 1.5 + 3, z * 1.3)
    c = ash * k + rock * (1 - k)
    w = math.exp(-(max(0.0, moat(x, z) - 0.75) / 0.55) ** 2)
    return (c * (1 - 0.75 * w) + ember * 0.75 * w) * (0.86 + 0.28 * noise(x * 3.3, z * 2.9 + 4))


def crack(b, pts, w, y=0.006):
    """Thin glowing fissure that narrows toward both ends."""
    n = len(pts)
    wd = [w * math.sin(math.pi * (i + 0.35) / (n - 0.3)) for i in range(n)]
    for i in range(n - 1):
        p, q = np.array(pts[i], float), np.array(pts[i + 1], float)
        t = (q - p) / max(1e-6, np.linalg.norm(q - p))
        o = np.array([-t[1], t[0]])
        for k, c, yy in ((1.9, LAVA_DARK, y), (0.8, LAVA_HOT, y + 0.004)):
            a0, a1, c0, c1 = p - o * wd[i] * k, p + o * wd[i] * k, q + o * wd[i + 1] * k, q - o * wd[i + 1] * k
            b.quad(*[(v[0], GROUND_Y + yy, v[1]) for v in (a0, a1, c0, c1)], c, (0, 1, 0), 9, e=1.0)


def columns(b, x, y, z, n, spread, h, col):
    """Cluster of six-sided basalt columns."""
    r = b.r
    for i in range(n):
        a, q = i * 2.4, spread * math.sqrt(i / max(1, n))
        hh = h * (1.05 - 0.6 * q / max(spread, 1e-6)) * r.uniform(0.75, 1.15)
        c = col * r.uniform(0.85, 1.15)
        b.cyl(x + math.cos(a) * q, y - 0.3, z + math.sin(a) * q, 0.27, 0.25, hh + 0.3, c, 6, topcol=c * 1.35)


def volcano_props(b):
    R = b.r
    H = volcano_height

    # Lava river around the island.
    n = 120
    prev = None
    for i in range(n + 1):
        a = 2 * math.pi * i / n
        r = MOAT * (1 + 0.035 * math.sin(3 * a + 0.6) + 0.03 * math.sin(7 * a))
        cur = []
        for o in (-1.3, -0.45, 0.45, 1.3):
            x, z = W((r + o) * math.cos(a), (r + o) * math.sin(a) / 0.97)
            cur.append(np.array([x, GROUND_Y - 0.36, z]))
        if prev is not None:
            for k in range(3):
                b.quad(prev[k], prev[k + 1], cur[k + 1], cur[k], LAVA if k != 1 else LAVA * 0.55 + LAVA_HOT * 0.45, (0, 1, 0), 9,
                       e=0.9 if k != 1 else 1.0, anim=(WATER, 0, 0, 0, 0))
        prev = cur
    # Cooled crust drifting in the river.
    for _ in range(70):
        a = R.uniform(0, 6.28)
        r = MOAT * (1 + 0.035 * math.sin(3 * a + 0.6) + 0.03 * math.sin(7 * a)) + R.uniform(-0.85, 0.85)
        x, z = W(r * math.cos(a), r * math.sin(a) / 0.97)
        b.cyl(x, GROUND_Y - 0.40, z, R.uniform(0.14, 0.34), R.uniform(0.12, 0.26), 0.08, BASALT[2] * 0.7, R.choice((5, 6, 7)))
    for i in range(18):
        a = 2 * math.pi * i / 18
        x, z = W(MOAT * math.cos(a), MOAT * math.sin(a))
        b.light(x, 0.35, z, LAVA_HOT, 1.5, 3.4)

    def cone(u, d, rad, h, seed, flows):
        """Volcano with a glowing crater and lava running down the side the camera sees."""
        cx, cz = W(u, d)
        m, rings = 26, 7
        rr = random.Random(seed)
        rough = [[rr.uniform(-1, 1) for _ in range(m)] for _ in range(rings + 1)]

        def at(a, t):
            i = (a / (2 * math.pi) * m) % m
            j = min(rings - 1e-6, t * rings)
            i0, j0 = int(i), int(j)
            f, g = i - i0, j - j0
            q = lambda I, J: rough[J][I % m]
            e = (q(i0, j0) * (1 - f) + q(i0 + 1, j0) * f) * (1 - g) + (q(i0, j0 + 1) * (1 - f) + q(i0 + 1, j0 + 1) * f) * g
            rr2 = rad * (1 - t) ** 1.35 + rad * 0.25 * t + e * 0.10 * rad * (1 - t * 0.6)
            return np.array([cx + math.cos(a) * rr2, GROUND_Y - 0.2 + (h + 0.2) * t, cz + math.sin(a) * rr2])

        for j in range(rings):
            for i in range(m):
                a, a2 = 2 * math.pi * i / m, 2 * math.pi * (i + 1) / m
                t, t2 = j / rings, (j + 1) / rings
                q = [at(a, t), at(a2, t), at(a2, t2), at(a, t2)]
                g = norm(np.cross(q[1] - q[0], q[3] - q[0]))
                out = q[0] + q[2] - 2 * np.array([cx, q[0][1], cz])
                g = g if np.dot(g, out) > 0 else -g
                c = BASALT[(i * 7 + j * 3) % 4] * R.uniform(0.85, 1.1)
                hot = max(0.0, t2 - 0.72) * 1.5
                b.quad(*q, c * (1 - hot) + LAVA_DARK * hot, g, 0.9)
        top = GROUND_Y + h
        b.ring(cx, top - 0.10, cz, 0.0, rad * 0.25, LAVA_HOT, 20, e=1.0, anim=(PULSE, 1.4, seed, 0, 0))
        for a0, w in flows:
            steps = 16
            last = None
            for i in range(steps + 1):
                t = 1 - i / steps
                a = a0 + 0.22 * math.sin(i * 0.8 + seed)
                wd = w * (0.55 + 0.75 * i / steps)
                p = at(a, t)
                o = np.array([-math.sin(a), 0, math.cos(a)]) * wd
                lift = norm(np.array([math.cos(a), 0.8, math.sin(a)])) * 0.10
                cur = (p - o + lift, p + lift * 1.5, p + o + lift)
                if last is not None:
                    for k in (0, 1):
                        nn = norm(np.array([math.cos(a), 0.7, math.sin(a)]))
                        b.quad(last[k], last[k + 1], cur[k + 1], cur[k], LAVA * 0.75 + LAVA_HOT * 0.25, nn, 9, e=1.15, anim=(FALL, 0, 0, 0, 0))
                last = cur
        b.light(cx + 0.6, top + 1.0, cz - 0.6, LAVA_HOT, 3.0, 5.0)
        # Slow smoke and sparks over the crater.
        for i in range(22):
            p = np.array([cx, top + 1.2, cz]) + RIGHT * R.uniform(-0.5, 0.5) * rad * 0.35
            s = R.uniform(0.05, 0.10)
            c = LAVA_HOT * R.uniform(0.5, 0.9)
            b.quad(p - RIGHT * s * .5 - UP * s * .5, p + RIGHT * s * .5 - UP * s * .5, p + RIGHT * s * .5 + UP * s * .5,
                   p - RIGHT * s * .5 + UP * s * .5, c, TO_CAMERA, 9, fx=True, anim=(RAIN, R.uniform(0, 3), -R.uniform(0.7, 1.5), 3.0, 0))

    south = -math.pi / 4  # world angle that faces the camera
    cone(-11.6, 2.6, 3.5, 3.5, 1, ((south - 0.1, 0.30), (south + 0.85, 0.20)))
    cone(12.0, 2.8, 3.1, 3.0, 2, ((south + 0.25, 0.26),))
    cone(-3.2, 14.6, 4.6, 5.0, 3, ((south, 0.40), (south - 0.8, 0.24), (south + 0.8, 0.24)))
    cone(5.2, 15.4, 4.0, 3.9, 4, ((south + 0.1, 0.3),))

    for u, d, k, sp, h in ((-7.0, -6.6, 9, 0.75, 1.0), (11.6, -2.2, 14, 1.0, 1.7), (12.8, -6.0, 12, 0.9, 1.3), (-12.4, -4.2, 15, 1.1, 1.8),
                           (7.2, 9.3, 12, 1.0, 2.0), (-8.2, 9.2, 12, 1.0, 2.1), (1.8, 11.4, 12, 1.0, 2.0), (-4.6, -12.6, 10, 0.9, 0.9),
                           (4.8, -12.8, 12, 1.0, 1.0), (-13.6, -7.6, 10, 1.0, 1.1), (0.2, -14.8, 10, 0.9, 0.8)):
        x, z = W(u, d)
        columns(b, x, H(x, z), z, k, sp, h, R.choice(BASALT))

    placed = 0
    while placed < 95:
        u, d = R.uniform(-14.5, 14.5), R.uniform(-17, 12)
        x, z = W(u, d)
        if moat(x, z) < 1.25 or (abs(u) < 6.5 and abs(d) < 6.9) or not visible_uv(np.array([[x, 0, z]]))[0]:
            continue
        placed += 1
        s = R.uniform(0.18, 0.62)
        stone(b, x, H(x, z) + s * 0.15, z, s, R.choice(BASALT) * R.uniform(0.85, 1.15))

    def shard(u, d, s):
        """Obsidian spikes."""
        x, z = W(u, d)
        for _ in range(4):
            a = R.uniform(0, 6.28)
            hh = s * R.uniform(0.8, 1.7)
            b.cyl(x + math.cos(a) * s * .3, H(x, z) - 0.1, z + math.sin(a) * s * .3, 0.17 * s, 0.0, hh, rgb("453c5a") * R.uniform(0.9, 1.3), 5, top=False,
                  lean=(math.cos(a) * .35 * s, math.sin(a) * .35 * s))

    def snag(u, d, s):
        """Charred tree."""
        x, z = W(u, d)
        y = H(x, z)
        bark = rgb("3d3238")
        b.cyl(x, y - 0.1, z, 0.13 * s, 0.07 * s, 1.5 * s, bark, 7, lean=(0.12 * s, 0.05))
        for k in range(5):
            a = k * 1.9 + R.uniform(-.3, .3)
            yy = y + s * (0.6 + 0.17 * k)
            b.cyl(x + 0.06 * s, yy, z, 0.045 * s, 0.015 * s, 0.5 * s, bark * 1.2, 5, lean=(math.cos(a) * .5 * s, math.sin(a) * .5 * s))

    for u, d, s in ((-6.9, 2.4, 0.9), (7.0, -3.4, 0.9), (-11.0, -1.2, 1.2), (10.9, 0.3, 1.1), (6.7, 6.2, 1.0), (-6.4, 6.4, 1.1), (-9.6, -8.6, 1.0),
                    (9.8, -7.9, 1.1), (2.4, -11.6, 0.8), (-2.2, -11.6, 0.9)):
        shard(u, d, s)
    for u, d, s in ((7.0, 2.2, 1.0), (-7.1, -2.0, 1.0), (13.4, -0.4, 1.2), (-13.6, -1.4, 1.2), (-4.0, 7.0, 0.9), (3.8, 7.1, 1.0), (-11.2, -6.6, 1.1)):
        snag(u, d, s)
    for _ in range(26):
        u, d = R.uniform(-14, 14), R.uniform(-14, 11)
        x, z = W(u, d)
        if moat(x, z) < 1.5 or (abs(u) < 6.3 and abs(d) < 6.6):
            continue
        a, ln = R.uniform(0, 6.28), R.uniform(0.5, 1.1)
        pts = [(x + math.cos(a) * ln * (k / 4 - .5) + R.uniform(-.08, .08), z + math.sin(a) * ln * (k / 4 - .5) + R.uniform(-.08, .08)) for k in range(5)]
        crack(b, pts, 0.05, H(x, z) - GROUND_Y + 0.05)

    # Embers rise everywhere except over the board.
    for _ in range(150):
        u, v = R.uniform(-14.5, 14.5), R.uniform(-12, 12)
        if (abs(u) > 7 and abs(v) > 7) or (abs(u) < 5.6 and abs(v) < 5.6):
            continue
        p = RIGHT * u + UP * v + TO_CAMERA * 4.0
        s = R.uniform(0.03, 0.075)
        c = (LAVA if R.random() < 0.5 else LAVA_HOT) * R.uniform(0.35, 0.85)
        b.quad(p - RIGHT * s * .5 - UP * s * .5, p + RIGHT * s * .5 - UP * s * .5, p + RIGHT * s * .5 + UP * s * .5,
               p - RIGHT * s * .5 + UP * s * .5, c, TO_CAMERA, 9, fx=True, anim=(RAIN, R.uniform(0, 7), -R.uniform(0.35, 1.0), 7.0, 0))


def volcano_level(b, level):
    r = b.r

    def chips(b, x, z):
        for _ in range(3):
            s = r.uniform(0.07, 0.13)
            stone(b, x + r.uniform(-.3, .3), 1.0, z + r.uniform(-.3, .3), s, r.choice(BASALT) * 1.1)

    def ramp_rubble(b, P, N, Y, q):
        for _ in range(6):
            p, size = P(q.choice((-1, 1)) * q.uniform(.50, .58), q.uniform(-.4, .4), 0), q.uniform(0.07, 0.13)
            stone(b, p[0], GROUND_Y + size * 0.3, p[2], size, q.choice(BASALT) * 1.1)

    put_board(b, level, dict(ramp_detail=ramp_rubble, half=0.46, corner=0.09, jitter=0.022, mottle=0.06, checker=0.88, tile=rgb("ddd5d3"),
                             block=rgb("766a74"), block_corner=0.06, cap=rgb("5d535d"), wall_detail=chips))
    pools = [c for c in level.gaps() if r.random() < 0.34 and not any((c[0] + i, c[1] + j) in level.collapse for i in (-1, 0, 1) for j in (-1, 0, 1))]
    terrain(b, volcano_height, volcano_colour, level, pools)
    for cx, cz in pools:
        x, z = level.rel(cx, cz)
        y = GROUND_Y - 0.17
        b.quad((x - .5, y, z - .5), (x + .5, y, z - .5), (x + .5, y, z + .5), (x - .5, y, z + .5), LAVA * 0.62, (0, 1, 0), 9, e=1.0)
        for _ in range(3):
            X, Z = x + r.uniform(-.3, .3), z + r.uniform(-.3, .3)
            pts = [(X + r.uniform(-.14, .14) + (k - 1.5) * .11, Z + r.uniform(-.1, .1)) for k in range(4)]
            crack(b, pts, 0.035, -0.165)
        for _ in range(5):
            s = r.uniform(0.07, 0.16)
            b.cyl(x + r.uniform(-.38, .38), y - 0.02, z + r.uniform(-.38, .38), s, s * .85, 0.05, rgb("43363e"), 6)
    for cx, cz in level.gaps(2):
        if (cx, cz) in pools:
            continue
        x, z = level.rel(cx, cz)
        for _ in range(r.randint(2, 4)):
            s = r.uniform(0.06, 0.24)
            stone(b, x + r.uniform(-.34, .34), GROUND_Y + s * 0.3, z + r.uniform(-.34, .34), s, r.choice(BASALT) * r.uniform(0.85, 1.2))
        if r.random() < 0.28:
            a = r.uniform(0, 6.28)
            pts = [(x + math.cos(a) * (k - 2) * .2 + r.uniform(-.06, .06), z + math.sin(a) * (k - 2) * .2 + r.uniform(-.06, .06)) for k in range(5)]
            crack(b, pts, 0.035)


THEMES = {
    "Lab": (lab_props, lab_level, lab_height, lab_colour, LAB_LOOK, 11),
    "City": (city_props, city_level, city_height, city_colour, CITY_LOOK, 27),
    "Rainforest": (forest_props, forest_level, forest_height, forest_colour, FOREST_LOOK, 5),
    "Volcano": (volcano_props, volcano_level, volcano_height, volcano_colour, VOLCANO_LOOK, 19),
}


def build_theme(name):
    props, _, height, colour, look, seed = THEMES[name]
    b = Builder(seed)
    props(b)
    b.mode = "ghost"
    terrain(b, height, colour)
    bake(b, name, look, False)


def build_level(data):
    props, board, _, _, look, seed = THEMES[data["theme"]]
    b = Builder(seed)
    b.mode = "ghost"
    props(b)
    b.mode = "export"
    b.r = random.Random(data["name"])
    board(b, Level(data))
    bake(b, data["name"], look, True)


def menu_layout(theme):
    """Main menu ground: three branches from the start cell (4, 0), walked by the tracks in MenuBackdropShow."""
    cells = {(x, 0) for x in range(1, 8)} | {(7, z) for z in range(4)} | {(4, z) for z in range(8)}
    # Plates, doors and the exit stand on slabs, so nothing here counts as an object.
    return dict(name="Menu_" + theme, theme=theme, center=[4, 2], tiles=[[x, 0, z] for x, z in sorted(cells)],
                walls=[], uppers=[], collapse=[], objects=[])


if __name__ == "__main__":
    here = os.path.dirname(os.path.abspath(__file__))
    with open(os.path.join(here, "level_layouts.json"), encoding="utf-8") as f:
        layouts = json.load(f)
    for arg in sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else ["Lab", "City", "Rainforest", "Volcano", "all"]:
        if arg in THEMES:
            build_theme(arg)
        elif arg.startswith("Menu_"):
            build_level(menu_layout(arg[5:]))
        elif arg.startswith("all"):
            part, count = (int(q) for q in arg[4:].split("/")) if ":" in arg else (1, 1)
            for data in layouts[part - 1::count]:
                build_level(data)
        else:
            build_level(next(q for q in layouts if q["name"] == arg))
