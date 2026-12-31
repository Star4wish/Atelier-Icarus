#!/usr/bin/env python3
"""
Procedural 3D model + PBR texture generator for the Atelier-Icarus Calibration Station
("calibration_cauldron"), inspired by the alchemy cauldron from Atelier Sophie 2
and fused with Dyson Sphere Program's calibration astrolabe aesthetic.

Pure Python 3 standard library (math, struct, zlib, os) - zero third-party deps.

Outputs (Unity left-handed Y-up, DSPM v1 binary + 512x512 RGBA PNGs):
  src/Atelier-Icarus/Assets/Models/calibration_cauldron/
    - calibration_cauldron.dspm
    - albedo.png   (sRGB RGBA)
    - ms.png       (Linear RGBA: R=Metallic, G=AO, B=0, A=Smoothness)
    - normal.png   (Linear RGBA: tangent-space normal map)
    - emission.png (sRGB RGBA)
"""

import math
import os
import struct
import zlib

# ==============================================================================
# Minimal PNG writer (RGBA8, pure stdlib)
# ==============================================================================

def _png_chunk(tag: bytes, data: bytes) -> bytes:
    crc = zlib.crc32(tag + data) & 0xFFFFFFFF
    return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", crc)


def write_png_rgba(path: str, width: int, height: int, rgba_bytes: bytes) -> None:
    """Write top-to-bottom RGBA8 image bytes to a PNG file."""
    assert len(rgba_bytes) == width * height * 4
    raw = bytearray()
    stride = width * 4
    for y in range(height):
        raw.append(0)  # filter type 0 (None)
        raw.extend(rgba_bytes[y * stride : (y + 1) * stride])
    ihdr = struct.pack(">IIBBBBB", width, height, 8, 6, 0, 0, 0)
    idat = zlib.compress(bytes(raw), level=6)
    with open(path, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n")
        f.write(_png_chunk(b"IHDR", ihdr))
        f.write(_png_chunk(b"IDAT", idat))
        f.write(_png_chunk(b"IEND", b""))


# ==============================================================================
# Vector math helpers
# ==============================================================================

def v_add(a, b):
    return (a[0] + b[0], a[1] + b[1], a[2] + b[2])


def v_sub(a, b):
    return (a[0] - b[0], a[1] - b[1], a[2] - b[2])


def v_scale(a, s):
    return (a[0] * s, a[1] * s, a[2] * s)


def v_dot(a, b):
    return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]


def v_cross(a, b):
    return (
        a[1] * b[2] - a[2] * b[1],
        a[2] * b[0] - a[0] * b[2],
        a[0] * b[1] - a[1] * b[0],
    )


def v_len(a):
    return math.sqrt(v_dot(a, a))


def v_norm(a):
    l = v_len(a)
    if l < 1e-8:
        return (0.0, 1.0, 0.0)
    return (a[0] / l, a[1] / l, a[2] / l)


def rot_x(p, angle):
    c, s = math.cos(angle), math.sin(angle)
    return (p[0], p[1] * c - p[2] * s, p[1] * s + p[2] * c)


def rot_y(p, angle):
    c, s = math.cos(angle), math.sin(angle)
    return (p[0] * c + p[2] * s, p[1], -p[0] * s + p[2] * c)


def rot_z(p, angle):
    c, s = math.cos(angle), math.sin(angle)
    return (p[0] * c - p[1] * s, p[0] * s + p[1] * c, p[2])


def bezier3(p0, p1, p2, p3, t):
    u = 1.0 - t
    w0, w1, w2, w3 = u * u * u, 3.0 * u * u * t, 3.0 * u * t * t, t * t * t
    return (
        w0 * p0[0] + w1 * p1[0] + w2 * p2[0] + w3 * p3[0],
        w0 * p0[1] + w1 * p1[1] + w2 * p2[1] + w3 * p3[1],
        w0 * p0[2] + w1 * p1[2] + w2 * p2[2] + w3 * p3[2],
    )


def clamp01(x):
    return 0.0 if x < 0.0 else (1.0 if x > 1.0 else x)


def lerp(a, b, t):
    return a + (b - a) * t


def smoothstep(e0, e1, x):
    t = clamp01((x - e0) / max(1e-6, e1 - e0))
    return t * t * (3.0 - 2.0 * t)


# ==============================================================================
# UV Atlas layout (4 x 2 tiles in [0,1]x[0,1])
# Note: Unity Texture2D LoadImage sets v=0 at BOTTOM of image.
# Each tile rect is (u0, v0, u1, v1) with a small gutter margin inside.
# ==============================================================================

ATLAS_TILES = {
    "stone":      (0.00, 0.50, 0.25, 1.00),  # dark basalt stone pedestal
    "gold":       (0.25, 0.50, 0.50, 1.00),  # brushed antique gold / brass trim
    "bronze":     (0.50, 0.50, 0.75, 1.00),  # hammered dark bronze cauldron body
    "crystal":    (0.75, 0.50, 1.00, 1.00),  # luminous cyan-teal crystal / gem
    "wood":       (0.00, 0.00, 0.25, 0.50),  # lacquered dark mahogany staff wood
    "potion":     (0.25, 0.00, 0.50, 0.50),  # glowing teal-gold swirling potion
    "rune_base":  (0.50, 0.00, 0.75, 0.50),  # glowing alchemy circle on stone top
    "amber":      (0.75, 0.00, 1.00, 0.50),  # glowing warm amber hearth core
}


def map_uv(tile_name: str, lu: float, lv: float, pad: float = 0.012):
    u0, v0, u1, v1 = ATLAS_TILES[tile_name]
    return (
        lerp(u0 + pad, u1 - pad, clamp01(lu)),
        lerp(v0 + pad, v1 - pad, clamp01(lv)),
    )


# ==============================================================================
# Procedural Mesh Builder (enforces Unity LH winding: dot(cross(p1-p0,p2-p0), n) > 0)
# ==============================================================================

class MeshBuilder:
    def __init__(self):
        self.pos = []
        self.nrm = []
        self.uv = []
        self.tris = []

    def add_vert(self, p, n, uv):
        idx = len(self.pos)
        self.pos.append((float(p[0]), float(p[1]), float(p[2])))
        self.nrm.append(v_norm(n))
        self.uv.append((float(uv[0]), float(uv[1])))
        return idx

    def add_tri(self, i0, i1, i2, ref_normal=None):
        p0, p1, p2 = self.pos[i0], self.pos[i1], self.pos[i2]
        cr = v_cross(v_sub(p1, p0), v_sub(p2, p0))
        if v_len(cr) < 1e-10:
            return
        if ref_normal is None:
            rn = v_norm(v_add(v_add(self.nrm[i0], self.nrm[i1]), self.nrm[i2]))
        else:
            rn = ref_normal
        if v_dot(cr, rn) < 0.0:
            self.tris.append((i0, i2, i1))
        else:
            self.tris.append((i0, i1, i2))

    def add_quad(self, i0, i1, i2, i3, ref_normal=None):
        self.add_tri(i0, i1, i2, ref_normal)
        self.add_tri(i0, i2, i3, ref_normal)

    def add_lathe(self, profile, segs, tile, smooth_v=True, u_repeat=1.0,
                  close_bottom=False, close_top=False, xform=None,
                  angle_offset=0.0):
        """
        profile: list of (radius, y) points in order along the surface.
        Automatically computes outward normals based on path tangent rotated 90 deg.
        """
        rings = len(profile)
        assert rings >= 2

        # Compute cumulative arc length for V coordinate
        arc = [0.0]
        for i in range(1, rings):
            dr = profile[i][0] - profile[i - 1][0]
            dy = profile[i][1] - profile[i - 1][1]
            arc.append(arc[-1] + math.hypot(dr, dy))
        total_arc = max(arc[-1], 1e-6)

        # Compute 2D profile normals (r, y) assuming CCW outer surface
        # Tangent (dr, dy) -> right-hand outward normal (dy, -dr)
        # Ensure orientation points outward relative to winding order supplied by caller.
        prof_nrm = []
        for i in range(rings):
            i0 = max(0, i - 1) if smooth_v else i
            i1 = min(rings - 1, i + 1) if smooth_v else min(rings - 1, i + 1)
            if i0 == i1:
                i0 = max(0, i - 1)
            dr = profile[i1][0] - profile[i0][0]
            dy = profile[i1][1] - profile[i0][1]
            nr, ny = dy, -dr
            nl = math.hypot(nr, ny)
            if nl < 1e-6:
                nr, ny = 1.0, 0.0
            else:
                nr, ny = nr / nl, ny / nl
            prof_nrm.append((nr, ny))

        grid = []
        for i in range(rings):
            r, y = profile[i]
            nr, ny = prof_nrm[i]
            lv = arc[i] / total_arc
            row = []
            for j in range(segs + 1):
                lu = ((j / segs) * u_repeat) % 1.0
                if j == segs and u_repeat == 1.0:
                    lu = 1.0
                ang = angle_offset + (j / segs) * math.tau
                ca, sa = math.cos(ang), math.sin(ang)
                p = (r * ca, y, r * sa)
                n = (nr * ca, ny, nr * sa)
                if xform is not None:
                    p, n = xform(p, n)
                row.append(self.add_vert(p, n, map_uv(tile, lu, lv)))
            grid.append(row)

        for i in range(rings - 1):
            for j in range(segs):
                self.add_quad(grid[i][j], grid[i][j + 1], grid[i + 1][j + 1], grid[i + 1][j])

        if close_bottom and profile[0][0] > 1e-5:
            p_c = (0.0, profile[0][1], 0.0)
            n_c = (0.0, -1.0, 0.0)
            if xform is not None:
                p_c, n_c = xform(p_c, n_c)
            ic = self.add_vert(p_c, n_c, map_uv(tile, 0.5, 0.5))
            ring_idx = []
            for j in range(segs + 1):
                ang = angle_offset + (j / segs) * math.tau
                ca, sa = math.cos(ang), math.sin(ang)
                p = (profile[0][0] * ca, profile[0][1], profile[0][0] * sa)
                n = (0.0, -1.0, 0.0)
                if xform is not None:
                    p, n = xform(p, n)
                ring_idx.append(self.add_vert(p, n, map_uv(tile, 0.5 + 0.45 * ca, 0.5 + 0.45 * sa)))
            for j in range(segs):
                self.add_tri(ic, ring_idx[j], ring_idx[j + 1], n_c)

        if close_top and profile[-1][0] > 1e-5:
            p_c = (0.0, profile[-1][1], 0.0)
            n_c = (0.0, 1.0, 0.0)
            if xform is not None:
                p_c, n_c = xform(p_c, n_c)
            ic = self.add_vert(p_c, n_c, map_uv(tile, 0.5, 0.5))
            ring_idx = []
            for j in range(segs + 1):
                ang = angle_offset + (j / segs) * math.tau
                ca, sa = math.cos(ang), math.sin(ang)
                p = (profile[-1][0] * ca, profile[-1][1], profile[-1][0] * sa)
                n = (0.0, 1.0, 0.0)
                if xform is not None:
                    p, n = xform(p, n)
                ring_idx.append(self.add_vert(p, n, map_uv(tile, 0.5 + 0.45 * ca, 0.5 + 0.45 * sa)))
            for j in range(segs):
                self.add_tri(ic, ring_idx[j], ring_idx[j + 1], n_c)

    def add_disc(self, radius, y, segs, tile, up=True, wave_fn=None, rings=1,
                 angle_offset=0.0, xform=None):
        """Planar (or wave-displaced) disc with clean polar UV mapping onto tile."""
        sign = 1.0 if up else -1.0
        n_base = (0.0, sign, 0.0)
        dy_c = wave_fn(0.0, 0.0) if wave_fn else 0.0
        pc = (0.0, y + dy_c, 0.0)
        nc = n_base
        if xform:
            pc, nc = xform(pc, nc)
        ic = self.add_vert(pc, nc, map_uv(tile, 0.5, 0.5))

        ring_verts = []
        for ri in range(1, rings + 1):
            rr = radius * (ri / rings)
            row = []
            for j in range(segs + 1):
                ang = angle_offset + (j / segs) * math.tau
                ca, sa = math.cos(ang), math.sin(ang)
                x, z = rr * ca, rr * sa
                dy = wave_fn(x, z) if wave_fn else 0.0
                if wave_fn:
                    eps = 0.02
                    hx = (wave_fn(x + eps, z) - wave_fn(x - eps, z)) / (2.0 * eps)
                    hz = (wave_fn(x, z + eps) - wave_fn(x, z - eps)) / (2.0 * eps)
                    n = v_norm((-hx * sign, sign, -hz * sign))
                else:
                    n = n_base
                p = (x, y + dy, z)
                if xform:
                    p, n = xform(p, n)
                lu = 0.5 + 0.48 * (ri / rings) * ca
                lv = 0.5 + 0.48 * (ri / rings) * sa
                row.append(self.add_vert(p, n, map_uv(tile, lu, lv)))
            ring_verts.append(row)

        for j in range(segs):
            self.add_tri(ic, ring_verts[0][j], ring_verts[0][j + 1], nc)
        for ri in range(rings - 1):
            r0 = ring_verts[ri]
            r1 = ring_verts[ri + 1]
            for j in range(segs):
                self.add_quad(r0[j], r0[j + 1], r1[j + 1], r1[j])

    def add_sphere(self, center, radius, segs_u, segs_v, tile, scale_xyz=(1.0, 1.0, 1.0)):
        grid = []
        sx, sy, sz = scale_xyz
        for i in range(segs_v + 1):
            phi = (i / segs_v) * math.pi
            sp, cp = math.sin(phi), math.cos(phi)
            lv = i / segs_v
            row = []
            for j in range(segs_u + 1):
                theta = (j / segs_u) * math.tau
                st, ct = math.sin(theta), math.cos(theta)
                lu = j / segs_u
                ux, uy, uz = sp * ct, cp, sp * st
                p = (center[0] + ux * radius * sx,
                     center[1] + uy * radius * sy,
                     center[2] + uz * radius * sz)
                n = v_norm((ux / max(sx, 1e-4), uy / max(sy, 1e-4), uz / max(sz, 1e-4)))
                row.append(self.add_vert(p, n, map_uv(tile, lu, lv)))
            grid.append(row)
        for i in range(segs_v):
            for j in range(segs_u):
                self.add_quad(grid[i][j], grid[i][j + 1], grid[i + 1][j + 1], grid[i + 1][j])

    def add_octahedron(self, center, rx, ry, rz, tile, rot_y_ang=0.0):
        """Faceted crystal / diamond with flat shading per face."""
        pts = [
            (0.0, ry, 0.0),
            (rx, 0.0, 0.0),
            (0.0, 0.0, rz),
            (-rx, 0.0, 0.0),
            (0.0, 0.0, -rz),
            (0.0, -ry, 0.0),
        ]
        pts = [v_add(center, rot_y(p, rot_y_ang)) for p in pts]
        faces = [
            (0, 1, 2), (0, 2, 3), (0, 3, 4), (0, 4, 1),
            (5, 2, 1), (5, 3, 2), (5, 4, 3), (5, 1, 4),
        ]
        for a, b, c in faces:
            pa, pb, pc = pts[a], pts[b], pts[c]
            n = v_norm(v_cross(v_sub(pb, pa), v_sub(pc, pa)))
            # ensure outward from center
            mid = v_scale(v_add(v_add(pa, pb), pc), 1.0 / 3.0)
            if v_dot(n, v_sub(mid, center)) < 0.0:
                n = v_scale(n, -1.0)
            i0 = self.add_vert(pa, n, map_uv(tile, 0.5, 0.92))
            i1 = self.add_vert(pb, n, map_uv(tile, 0.15, 0.25))
            i2 = self.add_vert(pc, n, map_uv(tile, 0.85, 0.25))
            self.add_tri(i0, i1, i2, n)

    def add_torus(self, major_r, minor_r, segs_u, segs_v, tile, xform=None):
        grid = []
        for i in range(segs_u + 1):
            u = (i / segs_u) * math.tau
            cu, su = math.cos(u), math.sin(u)
            row = []
            for j in range(segs_v + 1):
                v = (j / segs_v) * math.tau
                cv, sv = math.cos(v), math.sin(v)
                r = major_r + minor_r * cv
                p = (r * cu, minor_r * sv, r * su)
                n = (cv * cu, sv, cv * su)
                if xform:
                    p, n = xform(p, n)
                row.append(self.add_vert(p, n, map_uv(tile, i / segs_u, j / segs_v)))
            grid.append(row)
        for i in range(segs_u):
            for j in range(segs_v):
                self.add_quad(grid[i][j], grid[i][j + 1], grid[i + 1][j + 1], grid[i + 1][j])

    def add_tube(self, path_pts, radii, segs, tile, cap_start=True, cap_end=True):
        """Sweep a circular cross-section along a 3D polyline using parallel transport frames."""
        n_pts = len(path_pts)
        assert n_pts >= 2 and len(radii) == n_pts

        tangents = []
        for i in range(n_pts):
            if i == 0:
                t = v_sub(path_pts[1], path_pts[0])
            elif i == n_pts - 1:
                t = v_sub(path_pts[-1], path_pts[-2])
            else:
                t = v_sub(path_pts[i + 1], path_pts[i - 1])
            tangents.append(v_norm(t))

        # Initial frame
        up_ref = (0.0, 1.0, 0.0) if abs(tangents[0][1]) < 0.92 else (1.0, 0.0, 0.0)
        b0 = v_norm(v_cross(tangents[0], up_ref))
        n0 = v_norm(v_cross(b0, tangents[0]))

        frames = [(n0, b0)]
        for i in range(1, n_pts):
            prev_n, _ = frames[-1]
            t = tangents[i]
            proj = v_dot(prev_n, t)
            cand = v_sub(prev_n, v_scale(t, proj))
            if v_len(cand) < 1e-5:
                alt = (1.0, 0.0, 0.0) if abs(t[0]) < 0.9 else (0.0, 0.0, 1.0)
                cand = v_cross(t, alt)
            ni = v_norm(cand)
            bi = v_norm(v_cross(t, ni))
            frames.append((ni, bi))

        grid = []
        for i in range(n_pts):
            pt = path_pts[i]
            rad = radii[i]
            ni, bi = frames[i]
            lv = i / (n_pts - 1)
            row = []
            for j in range(segs + 1):
                ang = (j / segs) * math.tau
                ca, sa = math.cos(ang), math.sin(ang)
                dir_v = v_add(v_scale(ni, ca), v_scale(bi, sa))
                p = v_add(pt, v_scale(dir_v, rad))
                row.append(self.add_vert(p, dir_v, map_uv(tile, j / segs, lv)))
            grid.append(row)

        for i in range(n_pts - 1):
            for j in range(segs):
                self.add_quad(grid[i][j], grid[i][j + 1], grid[i + 1][j + 1], grid[i + 1][j])

        if cap_start:
            nc = v_scale(tangents[0], -1.0)
            ic = self.add_vert(path_pts[0], nc, map_uv(tile, 0.5, 0.5))
            ring = []
            ni, bi = frames[0]
            for j in range(segs + 1):
                ang = (j / segs) * math.tau
                dir_v = v_add(v_scale(ni, math.cos(ang)), v_scale(bi, math.sin(ang)))
                p = v_add(path_pts[0], v_scale(dir_v, radii[0]))
                ring.append(self.add_vert(p, nc, map_uv(tile, 0.5 + 0.4 * math.cos(ang), 0.5 + 0.4 * math.sin(ang))))
            for j in range(segs):
                self.add_tri(ic, ring[j], ring[j + 1], nc)

        if cap_end:
            nc = tangents[-1]
            ic = self.add_vert(path_pts[-1], nc, map_uv(tile, 0.5, 0.5))
            ring = []
            ni, bi = frames[-1]
            for j in range(segs + 1):
                ang = (j / segs) * math.tau
                dir_v = v_add(v_scale(ni, math.cos(ang)), v_scale(bi, math.sin(ang)))
                p = v_add(path_pts[-1], v_scale(dir_v, radii[-1]))
                ring.append(self.add_vert(p, nc, map_uv(tile, 0.5 + 0.4 * math.cos(ang), 0.5 + 0.4 * math.sin(ang))))
            for j in range(segs):
                self.add_tri(ic, ring[j], ring[j + 1], nc)


# ==============================================================================
# Build the Atelier Sophie 2 inspired Alchemy Cauldron + DSP Calibration Astrolabe
# ==============================================================================

def build_cauldron() -> MeshBuilder:
    mb = MeshBuilder()

    # 1. Octagonal alchemy stone pedestal (y = 0.00 .. 0.22, max r = 1.08)
    pedestal_profile = [
        (1.08, 0.00),
        (1.08, 0.07),
        (1.02, 0.12),
        (0.98, 0.19),
        (0.94, 0.22),
    ]
    mb.add_lathe(pedestal_profile, segs=8, tile="stone", smooth_v=False,
                 close_bottom=True, close_top=False, angle_offset=math.pi / 8.0)

    # Gold beveled trim ring around pedestal shoulder
    trim_profile = [
        (1.03, 0.125),
        (1.01, 0.175),
        (0.96, 0.225),
        (0.91, 0.225),
    ]
    mb.add_lathe(trim_profile, segs=8, tile="gold", smooth_v=False,
                 angle_offset=math.pi / 8.0)

    # Glowing alchemy circle top disc on pedestal
    mb.add_disc(0.92, 0.222, segs=40, tile="rune_base", up=True, rings=1)

    # 2. Central brazier hearth + luminous amber alchemy core (y = 0.22 .. 0.58)
    brazier_profile = [
        (0.40, 0.22),
        (0.43, 0.26),
        (0.36, 0.30),
        (0.45, 0.36),
        (0.41, 0.40),
        (0.34, 0.37),
    ]
    mb.add_lathe(brazier_profile, segs=24, tile="gold", smooth_v=True)

    # Faceted glowing amber core floating just above the brazier
    mb.add_octahedron((0.0, 0.44, 0.0), 0.17, 0.20, 0.17, tile="amber", rot_y_ang=math.pi / 4.0)
    # Four tiny glowing hearth shards around the core
    for k in range(4):
        ang = k * (math.pi * 0.5) + math.pi * 0.25
        cx, cz = 0.24 * math.cos(ang), 0.24 * math.sin(ang)
        mb.add_octahedron((cx, 0.38, cz), 0.045, 0.075, 0.045, tile="crystal", rot_y_ang=ang)

    # 3. Four ornate S-curved bronze legs with gold ankle bands & paw pads
    for k in range(4):
        ang = k * (math.pi * 0.5) + math.pi * 0.25
        p0 = (0.86, 0.19, 0.0)
        p1 = (0.98, 0.36, 0.0)
        p2 = (0.76, 0.68, 0.0)
        p3 = (0.64, 0.88, 0.0)
        steps = 12
        pts = [rot_y(bezier3(p0, p1, p2, p3, i / steps), ang) for i in range(steps + 1)]
        radii = [lerp(0.11, 0.085, i / steps) + 0.02 * math.sin(math.pi * i / steps)
                 for i in range(steps + 1)]
        mb.add_tube(pts, radii, segs=12, tile="bronze")

        # Paw foot pad seated firmly on the stone top
        foot_c = rot_y((0.88, 0.23, 0.0), ang)
        mb.add_sphere(foot_c, 0.125, 12, 8, tile="gold", scale_xyz=(1.15, 0.55, 1.0))

        # Knee ornamental gold ring
        knee = rot_y(bezier3(p0, p1, p2, p3, 0.45), ang)
        mb.add_sphere(knee, 0.118, 12, 8, tile="gold", scale_xyz=(1.05, 0.65, 1.05))

    # 4. Wide-bellied Sophie 2 cauldron body (y = 0.52 .. 1.88, outer + thick lip + inner wall)
    # Profile runs bottom-center -> outer belly -> rolled gold-rim lip -> inner wall down to y=1.48
    cauldron_profile = [
        (0.02, 0.52),
        (0.32, 0.54),
        (0.56, 0.62),
        (0.75, 0.76),
        (0.87, 0.94),
        (0.92, 1.13),  # widest belly
        (0.90, 1.32),
        (0.82, 1.50),
        (0.73, 1.66),  # neck waist
        (0.76, 1.75),
        (0.83, 1.81),  # flared rim outer
        (0.85, 1.855),
        (0.81, 1.89),  # top rounded lip
        (0.74, 1.88),
        (0.69, 1.82),  # inner lip curve
        (0.67, 1.70),  # inner neck
        (0.73, 1.52),  # below potion level
    ]
    mb.add_lathe(cauldron_profile, segs=48, tile="bronze", smooth_v=True)

    # Bottom golden rosette cap under belly
    cap_profile = [
        (0.02, 0.495),
        (0.24, 0.51),
        (0.36, 0.55),
    ]
    mb.add_lathe(cap_profile, segs=24, tile="gold", smooth_v=True)

    # Ornamental gold belly band (y = 1.05 .. 1.21)
    band_profile = [
        (0.926, 1.045),
        (0.946, 1.075),
        (0.948, 1.185),
        (0.926, 1.215),
    ]
    mb.add_lathe(band_profile, segs=48, tile="gold", smooth_v=False)

    # 12 spherical gold rivets along upper & lower band borders
    for k in range(12):
        ang = k * (math.tau / 12.0)
        for ry in (1.075, 1.185):
            rc = (0.953 * math.cos(ang), ry, 0.953 * math.sin(ang))
            mb.add_sphere(rc, 0.026, 8, 6, tile="gold")

    # 6 luminous cyan diamond medallions centered on the belly band
    for k in range(6):
        ang = k * (math.tau / 6.0) + math.pi / 6.0
        mc = (0.962 * math.cos(ang), 1.13, 0.962 * math.sin(ang))
        mb.add_octahedron(mc, 0.052, 0.068, 0.052, tile="crystal", rot_y_ang=ang)

    # Thick gold collar & rolled lip torus at the cauldron mouth
    mb.add_torus(0.755, 0.036, 48, 14, tile="gold",
                 xform=lambda p, n: ((p[0], p[1] + 1.66, p[2]), n))
    mb.add_torus(0.79, 0.048, 48, 16, tile="gold",
                 xform=lambda p, n: ((p[0], p[1] + 1.855, p[2]), n))

    # 5. Twin side ring handles (gold mounts + hefty rings on +X and -X)
    for side in (-1.0, 1.0):
        mount_c = (side * 0.895, 1.38, 0.0)
        mb.add_sphere(mount_c, 0.085, 12, 8, tile="gold", scale_xyz=(0.65, 1.0, 1.0))
        def handle_xform(p, n, s=side):
            # Ring sits in YZ plane hanging slightly downward from mount
            pr = rot_z(p, math.pi * 0.5)
            nr = rot_z(n, math.pi * 0.5)
            # Tilt outward slightly so it clears the curved belly
            pr = rot_z(pr, s * -0.26)
            nr = rot_z(nr, s * -0.26)
            return ((pr[0] + s * 0.96, pr[1] + 1.28, pr[2]), nr)
        mb.add_torus(0.145, 0.034, 24, 12, tile="gold", xform=handle_xform)

    # 6. Luminous swirling alchemy potion surface + 7 glowing bubbles (y = 1.60)
    def potion_wave(x, z):
        r = math.hypot(x, z)
        return 0.022 * math.sin(r * 11.0) + 0.010 * math.cos(math.atan2(z, x) * 3.0 + r * 6.0)

    mb.add_disc(0.72, 1.60, segs=40, tile="potion", up=True, wave_fn=potion_wave, rings=8)

    bubbles = [
        (0.22, 0.14, 0.072),
        (-0.28, 0.19, 0.058),
        (0.10, -0.34, 0.064),
        (-0.18, -0.26, 0.044),
        (0.41, -0.10, 0.048),
        (-0.42, -0.05, 0.052),
        (0.02, 0.37, 0.040),
    ]
    for bx, bz, br in bubbles:
        by = 1.60 + potion_wave(bx, bz) + br * 0.55
        mb.add_sphere((bx, by, bz), br, 12, 8, tile="crystal")

    # 7. Iconic Atelier Sophie 2 stirring staff resting at a ~24 deg angle inside cauldron
    staff_tilt = 0.42  # radians (~24 deg)
    staff_yaw = 0.58   # slight forward-right diagonal for dynamic silhouette
    def staff_xform(p, n):
        p1 = rot_z(p, -staff_tilt)
        n1 = rot_z(n, -staff_tilt)
        p2 = rot_y(p1, staff_yaw)
        n2 = rot_y(n1, staff_yaw)
        return ((p2[0] + 0.14, p2[1] + 1.38, p2[2] + 0.08), n2)

    staff_profile = [
        (0.015, 0.00),
        (0.062, 0.06),  # ladle dip bottom
        (0.055, 0.18),
        (0.036, 0.30),
        (0.034, 0.96),
        (0.048, 1.02),  # collar
        (0.038, 1.08),
        (0.052, 1.15),
    ]
    mb.add_lathe(staff_profile, segs=16, tile="wood", smooth_v=True, xform=staff_xform)

    # Brass ferrule rings along the staff handle
    for ry, rr in ((0.30, 0.044), (0.72, 0.042), (1.02, 0.056)):
        mb.add_torus(rr, 0.013, 16, 8, tile="gold",
                     xform=lambda p, n, y0=ry: staff_xform((p[0], p[1] + y0, p[2]), n))

    # Star-ring finial + luminous cyan gem orb at staff crown
    mb.add_torus(0.11, 0.018, 20, 8, tile="gold",
                 xform=lambda p, n: staff_xform(
                     (rot_x(p, math.pi * 0.5)[0], rot_x(p, math.pi * 0.5)[1] + 1.24, rot_x(p, math.pi * 0.5)[2]),
                     rot_x(n, math.pi * 0.5)))
    orb_p, _ = staff_xform((0.0, 1.24, 0.0), (0.0, 1.0, 0.0))
    mb.add_octahedron(orb_p, 0.068, 0.085, 0.068, tile="crystal", rot_y_ang=staff_yaw)

    # 8. DSP Calibration Fusion: floating dual-track golden astrolabe ring + 4 cyan prisms
    ring_tilt_x = 0.24
    ring_tilt_z = -0.14
    def astro_outer(p, n):
        p1 = rot_x(p, ring_tilt_x)
        n1 = rot_x(n, ring_tilt_x)
        p2 = rot_z(p1, ring_tilt_z)
        n2 = rot_z(n1, ring_tilt_z)
        return ((p2[0], p2[1] + 2.08, p2[2]), n2)

    def astro_inner(p, n):
        p1 = rot_x(p, -0.32)
        n1 = rot_x(n, -0.32)
        p2 = rot_z(p1, 0.22)
        n2 = rot_z(n1, 0.22)
        return ((p2[0], p2[1] + 2.08, p2[2]), n2)

    mb.add_torus(1.00, 0.022, 56, 10, tile="gold", xform=astro_outer)
    mb.add_torus(0.86, 0.015, 48, 8, tile="gold", xform=astro_inner)

    for k in range(4):
        ang = k * (math.pi * 0.5)
        pc_local = (1.00 * math.cos(ang), 0.0, 1.00 * math.sin(ang))
        pc_world, _ = astro_outer(pc_local, (0.0, 1.0, 0.0))
        mb.add_octahedron(pc_world, 0.055, 0.115, 0.055, tile="crystal", rot_y_ang=ang)

    # Phase 2 enrichment: 4 angled brass + glowing crystal calibration pylons on the octagonal pedestal perimeter
    for k in range(4):
        ang = k * (math.pi * 0.5) + math.pi * 0.25
        def pylon_xform(p, n, a=ang):
            p1 = rot_z(p, 0.26)
            n1 = rot_z(n, 0.26)
            p2 = (p1[0] + 0.96, p1[1] + 0.24, p1[2])
            return (rot_y(p2, a), rot_y(n1, a))

        mb.add_lathe([(0.01, 0.00), (0.095, 0.02), (0.075, 0.16), (0.055, 0.42), (0.072, 0.46), (0.048, 0.52)],
                     12, tile="gold", smooth_v=True, xform=pylon_xform)
        tip_w, _ = pylon_xform((0.0, 0.64, 0.0), (0.0, 1.0, 0.0))
        mb.add_octahedron(tip_w, 0.062, 0.135, 0.062, tile="crystal", rot_y_ang=ang)

    # Phase 2 enrichment: floating crystal/gold calibration halo ring hovering above bubbling potion rim
    mb.add_torus(0.79, 0.022, 48, 10, tile="gold", xform=lambda p, n: ((p[0], p[1] + 1.82, p[2]), n))
    mb.add_torus(0.75, 0.014, 44, 8, tile="crystal", xform=lambda p, n: ((p[0], p[1] + 1.82, p[2]), n))

    return mb


# ==============================================================================
# Tangent calculation & DSPM v1 writer
# ==============================================================================

def compute_tangents(mb: MeshBuilder):
    vc = len(mb.pos)
    tx = [0.0] * vc
    ty = [0.0] * vc
    tz = [0.0] * vc
    for i0, i1, i2 in mb.tris:
        p0, p1, p2 = mb.pos[i0], mb.pos[i1], mb.pos[i2]
        u0, u1, u2 = mb.uv[i0], mb.uv[i1], mb.uv[i2]
        dx1, dy1, dz1 = p1[0] - p0[0], p1[1] - p0[1], p1[2] - p0[2]
        dx2, dy2, dz2 = p2[0] - p0[0], p2[1] - p0[1], p2[2] - p0[2]
        du1, dv1 = u1[0] - u0[0], u1[1] - u0[1]
        du2, dv2 = u2[0] - u0[0], u2[1] - u0[1]
        denom = du1 * dv2 - du2 * dv1
        if abs(denom) < 1e-8:
            continue
        inv = 1.0 / denom
        sx = (dv2 * dx1 - dv1 * dx2) * inv
        sy = (dv2 * dy1 - dv1 * dy2) * inv
        sz = (dv2 * dz1 - dv1 * dz2) * inv
        for idx in (i0, i1, i2):
            tx[idx] += sx
            ty[idx] += sy
            tz[idx] += sz

    tans = []
    for i in range(vc):
        n = mb.nrm[i]
        t = (tx[i], ty[i], tz[i])
        # Gram-Schmidt orthogonalize
        d = v_dot(n, t)
        t_ortho = (t[0] - n[0] * d, t[1] - n[1] * d, t[2] - n[2] * d)
        if v_len(t_ortho) < 1e-6:
            alt = (1.0, 0.0, 0.0) if abs(n[0]) < 0.9 else (0.0, 0.0, 1.0)
            t_ortho = v_cross(n, alt)
        t_unit = v_norm(t_ortho)
        tans.append((t_unit[0], t_unit[1], t_unit[2], 1.0))
    return tans


def write_dspm(path: str, mb: MeshBuilder):
    vc = len(mb.pos)
    tans = compute_tangents(mb)
    bmin = (
        min(p[0] for p in mb.pos),
        min(p[1] for p in mb.pos),
        min(p[2] for p in mb.pos),
    )
    bmax = (
        max(p[0] for p in mb.pos),
        max(p[1] for p in mb.pos),
        max(p[2] for p in mb.pos),
    )
    idx_count = len(mb.tris) * 3
    with open(path, "wb") as f:
        f.write(struct.pack(
            "<4sII6fII",
            b"DSPM", 1, 1,
            bmin[0], bmin[1], bmin[2],
            bmax[0], bmax[1], bmax[2],
            vc, 1,
        ))
        for p in mb.pos:
            f.write(struct.pack("<3f", *p))
        for n in mb.nrm:
            f.write(struct.pack("<3f", *n))
        for t in tans:
            f.write(struct.pack("<4f", *t))
        for uv in mb.uv:
            f.write(struct.pack("<2f", *uv))
        f.write(struct.pack("<II", 0, idx_count))
        for a, b, c in mb.tris:
            f.write(struct.pack("<3I", a, b, c))

    # Self-check winding order
    good = 0
    for a, b, c in mb.tris:
        p0, p1, p2 = mb.pos[a], mb.pos[b], mb.pos[c]
        cr = v_cross(v_sub(p1, p0), v_sub(p2, p0))
        if v_dot(cr, mb.nrm[a]) > 0.0:
            good += 1
    ratio = good / max(1, len(mb.tris))
    return vc, len(mb.tris), bmin, bmax, ratio


# ==============================================================================
# Procedural 512x512 PBR Texture Atlas (pure Python stdlib)
# ==============================================================================

def _hash2(ix: int, iy: int) -> float:
    n = (ix * 374761393 + iy * 668265263) & 0xFFFFFFFF
    n = ((n ^ (n >> 13)) * 1274126177) & 0xFFFFFFFF
    return ((n ^ (n >> 16)) & 0xFFFFFF) / 0x1000000


def vnoise(x: float, y: float) -> float:
    ix, iy = math.floor(x), math.floor(y)
    fx, fy = x - ix, y - iy
    ux, uy = fx * fx * (3.0 - 2.0 * fx), fy * fy * (3.0 - 2.0 * fy)
    a = _hash2(ix, iy)
    b = _hash2(ix + 1, iy)
    c = _hash2(ix, iy + 1)
    d = _hash2(ix + 1, iy + 1)
    return lerp(lerp(a, b, ux), lerp(c, d, ux), uy)


def fbm(x: float, y: float, octaves: int = 3) -> float:
    val = 0.0
    amp = 0.5
    freq = 1.0
    norm = 0.0
    for _ in range(octaves):
        val += amp * vnoise(x * freq, y * freq)
        norm += amp
        amp *= 0.5
        freq *= 2.0
    return val / max(norm, 1e-6)


def generate_textures(out_dir: str, size: int = 512):
    albedo = bytearray(size * size * 4)
    ms = bytearray(size * size * 4)
    emission = bytearray(size * size * 4)
    height = [0.5] * (size * size)

    def set_px(buf, idx, r, g, b, a=255):
        o = idx * 4
        buf[o] = int(clamp01(r) * 255)
        buf[o + 1] = int(clamp01(g) * 255)
        buf[o + 2] = int(clamp01(b) * 255)
        buf[o + 3] = int(clamp01(a) * 255)

    for py in range(size):
        # Unity LoadImage flips image vertically: row 0 (top) -> v=1.0
        v = 1.0 - (py + 0.5) / size
        row_off = py * size
        top_half = v >= 0.5
        lv = (v - 0.5) * 2.0 if top_half else v * 2.0
        for px in range(size):
            u = (px + 0.5) / size
            col = min(3, int(u * 4.0))
            lu = u * 4.0 - col
            idx = row_off + px

            # Aspect-compensated circular coords for 1:2 tall atlas tiles (128x256)
            dx_c = (lu - 0.5) * 0.5
            dy_c = (lv - 0.5) * 1.0
            r_circ = math.hypot(dx_c, dy_c) * 4.0  # 1.0 at tile half-width
            ang_c = math.atan2(dy_c, dx_c)

            # Default neutral material values
            ar = ag = ab = 0.5
            met = 0.0
            ao = 1.0
            sm = 0.35
            er = eg = eb = 0.0
            h = 0.5

            if top_half:
                if col == 0:
                    # stone: crisp light moonstone-slate carved pedestal (bright outdoor PBR)
                    n = fbm(lu * 10.0 + 1.3, lv * 20.0 + 2.7, 3)
                    vein = abs(math.sin((lu * 6.0 + lv * 10.0 + n * 2.2) * math.pi))
                    ar = lerp(0.42, 0.58, n)
                    ag = lerp(0.46, 0.62, n)
                    ab = lerp(0.54, 0.70, n)
                    if vein < 0.06:
                        ao = 0.78
                        h = 0.25
                    else:
                        ao = lerp(0.90, 1.0, n)
                        h = 0.45 + 0.18 * n
                    met = 0.08
                    sm = lerp(0.36, 0.52, n)
                elif col == 1:
                    # gold: luminous warm antique brass/gold (lower metallic for bright outdoor look)
                    brush = fbm(lu * 16.0, lv * 8.0 + 5.1, 2)
                    pat = fbm(lu * 6.0 + 9.2, lv * 12.0 + 3.4, 3)
                    g_mix = lerp(brush, pat, 0.45)
                    ar = lerp(0.94, 1.00, g_mix)
                    ag = lerp(0.74, 0.92, g_mix)
                    ab = lerp(0.34, 0.52, g_mix)
                    met = 0.46
                    ao = lerp(0.90, 1.0, pat)
                    sm = lerp(0.64, 0.82, brush)
                    h = 0.55 + 0.12 * g_mix
                elif col == 2:
                    # bronze: bright royal-cobalt-violet hammered cauldron body (lower metallic)
                    cell = fbm(lu * 12.0 + 3.1, lv * 24.0 + 7.4, 3)
                    dents = math.sin(lu * 18.0 + cell * 4.0) * math.cos(lv * 32.0 + cell * 3.5)
                    rim_glow = smoothstep(0.0, 0.14, lv) * (1.0 - smoothstep(0.86, 1.0, lv))
                    ar = lerp(0.44, 0.62, cell)
                    ag = lerp(0.48, 0.66, cell)
                    ab = lerp(0.68, 0.86, cell)
                    # Bright gold filigree wave band mid-height
                    band_d = abs(lv - 0.52)
                    if band_d < 0.028:
                        wave = math.sin(lu * math.tau * 8.0) * 0.012
                        if abs(lv - (0.52 + wave)) < 0.014:
                            ar, ag, ab = 0.98, 0.82, 0.40
                            met = 0.50
                            sm = 0.78
                            h = 0.82
                        else:
                            met = 0.34
                            sm = 0.58
                            h = 0.50 + 0.08 * dents
                    else:
                        met = 0.34
                        sm = lerp(0.52, 0.70, cell)
                        h = 0.50 + 0.09 * dents
                    ao = lerp(0.88, 1.0, rim_glow * 0.5 + 0.5)
                else:
                    # crystal: punchy luminous cyan-teal arcane crystal (full emission)
                    facet = fbm(lu * 6.0 + 2.2, lv * 12.0 + 8.1, 2)
                    ar = lerp(0.48, 0.88, facet)
                    ag = lerp(0.92, 1.00, facet)
                    ab = lerp(0.96, 1.00, facet)
                    met = 0.08
                    ao = 1.0
                    sm = 0.92
                    er = lerp(0.58, 0.96, facet)
                    eg = lerp(0.92, 1.00, facet)
                    eb = lerp(0.98, 1.00, facet)
                    h = 0.55 + 0.25 * facet
            else:
                if col == 0:
                    # wood: warm sunlit lacquered chestnut-mahogany staff
                    grain = fbm(lu * 4.0 + 1.0, lv * 28.0 + 2.0, 3)
                    stripes = 0.5 + 0.5 * math.sin((lu * 14.0 + grain * 2.5) * math.pi)
                    w_t = lerp(grain, stripes, 0.5)
                    ar = lerp(0.52, 0.74, w_t)
                    ag = lerp(0.26, 0.42, w_t)
                    ab = lerp(0.14, 0.24, w_t)
                    met = 0.04
                    ao = lerp(0.88, 1.0, grain)
                    sm = lerp(0.45, 0.64, w_t)
                    h = 0.45 + 0.18 * w_t
                elif col == 1:
                    # potion: glowing teal-gold swirling alchemy liquid (vivid emission)
                    swirl = 0.5 + 0.5 * math.sin(ang_c * 4.0 + r_circ * 9.0 + fbm(lu * 6.0, lv * 12.0, 2) * 3.0)
                    core = math.exp(-r_circ * r_circ * 2.2)
                    gold_ribbon = smoothstep(0.70, 0.94, swirl) * (1.0 - smoothstep(0.85, 1.15, r_circ))
                    ar = lerp(0.18, 0.42, swirl) + core * 0.45 + gold_ribbon * 0.54
                    ag = lerp(0.68, 1.00, swirl) + core * 0.26 + gold_ribbon * 0.24
                    ab = lerp(0.80, 1.00, swirl) + core * 0.18 - gold_ribbon * 0.28
                    er = clamp01(ar * 1.02)
                    eg = clamp01(ag * 1.04)
                    eb = clamp01(ab * 1.04)
                    met = 0.04
                    ao = 1.0
                    sm = 0.95
                    h = 0.50 + 0.16 * swirl
                elif col == 2:
                    # rune_base: light slate stone with vivid glowing circular cyan-gold alchemy circle
                    n = fbm(lu * 10.0, lv * 20.0, 2)
                    ar = lerp(0.38, 0.52, n)
                    ag = lerp(0.42, 0.56, n)
                    ab = lerp(0.52, 0.66, n)
                    met = 0.08
                    sm = 0.46
                    h = 0.46 + 0.10 * n
                    ring1 = abs(r_circ - 0.86) < 0.036
                    ring2 = abs(r_circ - 0.68) < 0.026
                    ring3 = abs(r_circ - 0.48) < 0.022
                    spoke = (0.68 < r_circ < 0.86) and (abs(math.sin(ang_c * 4.0)) < 0.09)
                    star = False
                    if 0.22 < r_circ < 0.68:
                        for offset in (0.0, math.pi / 3.0):
                            a_mod = ((ang_c + offset) % (2.0 * math.pi / 3.0)) - math.pi / 3.0
                            dist_line = r_circ * math.cos(a_mod)
                            if abs(dist_line - 0.34) < 0.028:
                                star = True
                    if ring1 or ring2 or ring3 or spoke or star:
                        if ring1 or spoke:
                            ar, ag, ab = 1.00, 0.84, 0.40
                            er, eg, eb = 1.00, 0.76, 0.28
                            met = 0.48
                            sm = 0.80
                        else:
                            ar, ag, ab = 0.48, 0.98, 1.00
                            er, eg, eb = 0.56, 0.98, 1.00
                            met = 0.12
                            sm = 0.90
                        h = 0.78
                else:
                    # amber: warm glowing alchemy furnace crystal (full emission)
                    facet = fbm(lu * 6.0 + 4.4, lv * 12.0 + 1.9, 2)
                    ar = lerp(0.98, 1.00, facet)
                    ag = lerp(0.68, 0.92, facet)
                    ab = lerp(0.22, 0.46, facet)
                    er = 1.00
                    eg = lerp(0.66, 0.92, facet)
                    eb = lerp(0.20, 0.38, facet)
                    met = 0.05
                    ao = 1.0
                    sm = 0.88
                    h = 0.60 + 0.20 * facet

            set_px(albedo, idx, ar, ag, ab, 1.0)
            set_px(ms, idx, met, ao, 0.0, sm)
            set_px(emission, idx, er, eg, eb, 1.0)
            height[idx] = h

    # Compute tangent-space normal map from height field (Sobel)
    normal = bytearray(size * size * 4)
    strength = 2.6
    for py in range(size):
        ym = max(0, py - 1)
        yp = min(size - 1, py + 1)
        for px in range(size):
            xm = max(0, px - 1)
            xp = min(size - 1, px + 1)
            h_l = height[py * size + xm]
            h_r = height[py * size + xp]
            h_u = height[ym * size + px]  # smaller py = higher v
            h_d = height[yp * size + px]  # larger py = lower v
            dx = (h_r - h_l) * strength
            dy = (h_u - h_d) * strength
            nx, ny, nz = v_norm((-dx, -dy, 1.0))
            set_px(normal, py * size + px, nx * 0.5 + 0.5, ny * 0.5 + 0.5, nz * 0.5 + 0.5, 1.0)

    write_png_rgba(os.path.join(out_dir, "albedo.png"), size, size, bytes(albedo))
    write_png_rgba(os.path.join(out_dir, "ms.png"), size, size, bytes(ms))
    write_png_rgba(os.path.join(out_dir, "normal.png"), size, size, bytes(normal))
    write_png_rgba(os.path.join(out_dir, "emission.png"), size, size, bytes(emission))


def main():
    repo_root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    out_dir = os.path.join(repo_root, "src", "Atelier-Icarus", "Assets", "Models", "calibration_cauldron")
    os.makedirs(out_dir, exist_ok=True)

    mb = build_cauldron()
    dspm_path = os.path.join(out_dir, "calibration_cauldron.dspm")
    vc, tc, bmin, bmax, ratio = write_dspm(dspm_path, mb)
    generate_textures(out_dir, size=512)

    print(f"OUT_DIR: {out_dir}")
    print(f"VERTICES: {vc}  TRIANGLES: {tc}")
    print(f"BMIN: ({bmin[0]:.3f}, {bmin[1]:.3f}, {bmin[2]:.3f})  BMAX: ({bmax[0]:.3f}, {bmax[1]:.3f}, {bmax[2]:.3f})")
    print(f"SIZE: ({bmax[0]-bmin[0]:.3f} x {bmax[1]-bmin[1]:.3f} x {bmax[2]-bmin[2]:.3f})")
    print(f"WINDING_DOT>0 RATIO: {ratio:.4f}")
    assert ratio >= 0.99, f"Winding check failed: {ratio}"
    for name in ("calibration_cauldron.dspm", "albedo.png", "ms.png", "normal.png", "emission.png"):
        p = os.path.join(out_dir, name)
        print(f"  {name}: {os.path.getsize(p):,} bytes")


if __name__ == "__main__":
    main()
