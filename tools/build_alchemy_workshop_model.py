#!/usr/bin/env python3
"""
Procedural 3D model + PBR texture generator for the Atelier-Icarus Alchemy Workshop
("alchemy_workshop", building #9905), designed as a distinct Atelier Sophie 2 transmutation
atelier fused with Dyson Sphere Program precision gantry engineering.

Pure Python 3 standard library (math, struct, zlib, os) - zero third-party deps.

Outputs (Unity left-handed Y-up, DSPM v1 binary + 512x512 RGBA PNGs):
  src/Atelier-Icarus/Assets/Models/alchemy_workshop/
    - alchemy_workshop.dspm
    - albedo.png   (sRGB RGBA, 4x2 UV atlas)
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
    assert len(rgba_bytes) == width * height * 4
    raw = bytearray()
    stride = width * 4
    for y in range(height):
        raw.append(0)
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
# Top row (v in [0.5, 1.0]): slate | brass | bronze | crystal
# Bottom row (v in [0.0, 0.5]): mahogany | potion | synth_grid | amber
# ==============================================================================

ATLAS_TILES = {
    "slate":      (0.00, 0.50, 0.25, 1.00),  # crisp blue-slate steel foundation
    "brass":      (0.25, 0.50, 0.50, 1.00),  # warm brushed antique brass/gold
    "bronze":     (0.50, 0.50, 0.75, 1.00),  # bright royal slate-bronze structure
    "crystal":    (0.75, 0.50, 1.00, 1.00),  # luminous cyan-aqua crystal / glass
    "mahogany":   (0.00, 0.00, 0.25, 0.50),  # rich warm lacquered mahogany wood
    "potion":     (0.25, 0.00, 0.50, 0.50),  # glowing cyan-teal alchemy elixir
    "synth_grid": (0.50, 0.00, 0.75, 0.50),  # glowing 3x3 elemental synthesis board
    "amber":      (0.75, 0.00, 1.00, 0.50),  # glowing warm amber/fire reagent & nodes
}


def map_uv(tile_name: str, lu: float, lv: float, pad: float = 0.012):
    u0, v0, u1, v1 = ATLAS_TILES[tile_name]
    return (
        lerp(u0 + pad, u1 - pad, clamp01(lu)),
        lerp(v0 + pad, v1 - pad, clamp01(lv)),
    )


# ==============================================================================
# Procedural Mesh Builder (Unity LH winding: dot(cross(p1-p0,p2-p0), n) > 0)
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

    def add_face_quad(self, p0, p1, p2, p3, n, tile, uv0=(0, 0), uv1=(1, 0), uv2=(1, 1), uv3=(0, 1)):
        nn = v_norm(n)
        i0 = self.add_vert(p0, nn, map_uv(tile, uv0[0], uv0[1]))
        i1 = self.add_vert(p1, nn, map_uv(tile, uv1[0], uv1[1]))
        i2 = self.add_vert(p2, nn, map_uv(tile, uv2[0], uv2[1]))
        i3 = self.add_vert(p3, nn, map_uv(tile, uv3[0], uv3[1]))
        self.add_quad(i0, i1, i2, i3, nn)

    def add_box(self, center, size_xyz, tile, top_tile=None, bottom_tile=None, xform=None):
        """Axis-aligned box (optionally transformed) with clean per-face normals and tile UVs."""
        hx, hy, hz = size_xyz[0] * 0.5, size_xyz[1] * 0.5, size_xyz[2] * 0.5
        cx, cy, cz = center
        faces = [
            # (+Y top)
            ([(-hx, hy, -hz), (hx, hy, -hz), (hx, hy, hz), (-hx, hy, hz)], (0, 1, 0), top_tile or tile),
            # (-Y bottom)
            ([(-hx, -hy, hz), (hx, -hy, hz), (hx, -hy, -hz), (-hx, -hy, -hz)], (0, -1, 0), bottom_tile or tile),
            # (+Z front)
            ([(-hx, -hy, hz), (hx, -hy, hz), (hx, hy, hz), (-hx, hy, hz)], (0, 0, 1), tile),
            # (-Z back)
            ([(hx, -hy, -hz), (-hx, -hy, -hz), (-hx, hy, -hz), (hx, hy, -hz)], (0, 0, -1), tile),
            # (+X right)
            ([(hx, -hy, hz), (hx, -hy, -hz), (hx, hy, -hz), (hx, hy, hz)], (1, 0, 0), tile),
            # (-X left)
            ([(-hx, -hy, -hz), (-hx, -hy, hz), (-hx, hy, hz), (-hx, hy, -hz)], (-1, 0, 0), tile),
        ]
        for corners, n, t_name in faces:
            pts = []
            nn = n
            for c in corners:
                p = (cx + c[0], cy + c[1], cz + c[2])
                if xform is not None:
                    p, nn = xform(p, n)
                pts.append(p)
            if xform is None:
                nn = n
            self.add_face_quad(pts[0], pts[1], pts[2], pts[3], nn, t_name)

    def add_beveled_slab(self, half_x, half_z, chamfer, y0, y1, tile_side, tile_top, xform=None):
        """Chamfered-rectangle deck slab with vertical wall and clean top cap."""
        hx, hz, ch = half_x, half_z, chamfer
        ring_2d = [
            (hx - ch, hz),
            (hx, hz - ch),
            (hx, -(hz - ch)),
            (hx - ch, -hz),
            (-(hx - ch), -hz),
            (-hx, -(hz - ch)),
            (-hx, hz - ch),
            (-(hx - ch), hz),
        ]
        n_pts = len(ring_2d)
        # Side faces
        for i in range(n_pts):
            x0, z0 = ring_2d[i]
            x1, z1 = ring_2d[(i + 1) % n_pts]
            dx, dz = x1 - x0, z1 - z0
            # Outward horizontal normal for CW-from-top ring: (dz, 0, -dx)
            mid_x, mid_z = (x0 + x1) * 0.5, (z0 + z1) * 0.5
            cand = v_norm((dz, 0.0, -dx))
            if cand[0] * mid_x + cand[2] * mid_z < 0.0:
                cand = v_scale(cand, -1.0)
            p0, p1, p2, p3 = (x0, y0, z0), (x1, y0, z1), (x1, y1, z1), (x0, y1, z0)
            n = cand
            if xform:
                p0, n = xform(p0, cand)
                p1, _ = xform(p1, cand)
                p2, _ = xform(p2, cand)
                p3, _ = xform(p3, cand)
            self.add_face_quad(p0, p1, p2, p3, n, tile_side)
        # Top cap
        pc, nc = (0.0, y1, 0.0), (0.0, 1.0, 0.0)
        if xform:
            pc, nc = xform(pc, nc)
        ic = self.add_vert(pc, nc, map_uv(tile_top, 0.5, 0.5))
        cap_idx = []
        for x, z in ring_2d:
            p, n = (x, y1, z), (0.0, 1.0, 0.0)
            if xform:
                p, n = xform(p, n)
            lu = 0.5 + 0.48 * (x / max(hx, 1e-4))
            lv = 0.5 + 0.48 * (z / max(hz, 1e-4))
            cap_idx.append(self.add_vert(p, n, map_uv(tile_top, lu, lv)))
        for i in range(n_pts):
            self.add_tri(ic, cap_idx[i], cap_idx[(i + 1) % n_pts], nc)
        # Bottom cap
        pb, nb = (0.0, y0, 0.0), (0.0, -1.0, 0.0)
        if xform:
            pb, nb = xform(pb, nb)
        ib = self.add_vert(pb, nb, map_uv(tile_side, 0.5, 0.5))
        bot_idx = []
        for x, z in ring_2d:
            p, n = (x, y0, z), (0.0, -1.0, 0.0)
            if xform:
                p, n = xform(p, n)
            bot_idx.append(self.add_vert(p, n, map_uv(tile_side, 0.5 + 0.4 * (x / hx), 0.5 + 0.4 * (z / hz))))
        for i in range(n_pts):
            self.add_tri(ib, bot_idx[(i + 1) % n_pts], bot_idx[i], nb)

    def add_lathe(self, profile, segs, tile, smooth_v=True, u_repeat=1.0,
                  close_bottom=False, close_top=False, xform=None, angle_offset=0.0):
        rings = len(profile)
        assert rings >= 2
        arc = [0.0]
        for i in range(1, rings):
            arc.append(arc[-1] + math.hypot(profile[i][0] - profile[i - 1][0], profile[i][1] - profile[i - 1][1]))
        total_arc = max(arc[-1], 1e-6)

        prof_nrm = []
        for i in range(rings):
            i0 = max(0, i - 1) if smooth_v else i
            i1 = min(rings - 1, i + 1)
            if i0 == i1:
                i0 = max(0, i - 1)
            dr = profile[i1][0] - profile[i0][0]
            dy = profile[i1][1] - profile[i0][1]
            nr, ny = dy, -dr
            nl = math.hypot(nr, ny)
            prof_nrm.append((1.0, 0.0) if nl < 1e-6 else (nr / nl, ny / nl))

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
                if xform:
                    p, n = xform(p, n)
                row.append(self.add_vert(p, n, map_uv(tile, lu, lv)))
            grid.append(row)

        for i in range(rings - 1):
            for j in range(segs):
                self.add_quad(grid[i][j], grid[i][j + 1], grid[i + 1][j + 1], grid[i + 1][j])

        if close_bottom and profile[0][0] > 1e-5:
            p_c, n_c = (0.0, profile[0][1], 0.0), (0.0, -1.0, 0.0)
            if xform:
                p_c, n_c = xform(p_c, n_c)
            ic = self.add_vert(p_c, n_c, map_uv(tile, 0.5, 0.5))
            ring_idx = []
            for j in range(segs + 1):
                ang = angle_offset + (j / segs) * math.tau
                ca, sa = math.cos(ang), math.sin(ang)
                p, n = (profile[0][0] * ca, profile[0][1], profile[0][0] * sa), (0.0, -1.0, 0.0)
                if xform:
                    p, n = xform(p, n)
                ring_idx.append(self.add_vert(p, n, map_uv(tile, 0.5 + 0.45 * ca, 0.5 + 0.45 * sa)))
            for j in range(segs):
                self.add_tri(ic, ring_idx[j], ring_idx[j + 1], n_c)

        if close_top and profile[-1][0] > 1e-5:
            p_c, n_c = (0.0, profile[-1][1], 0.0), (0.0, 1.0, 0.0)
            if xform:
                p_c, n_c = xform(p_c, n_c)
            ic = self.add_vert(p_c, n_c, map_uv(tile, 0.5, 0.5))
            ring_idx = []
            for j in range(segs + 1):
                ang = angle_offset + (j / segs) * math.tau
                ca, sa = math.cos(ang), math.sin(ang)
                p, n = (profile[-1][0] * ca, profile[-1][1], profile[-1][0] * sa), (0.0, 1.0, 0.0)
                if xform:
                    p, n = xform(p, n)
                ring_idx.append(self.add_vert(p, n, map_uv(tile, 0.5 + 0.45 * ca, 0.5 + 0.45 * sa)))
            for j in range(segs):
                self.add_tri(ic, ring_idx[j], ring_idx[j + 1], n_c)

    def add_disc(self, radius, y, segs, tile, up=True, xform=None, angle_offset=0.0):
        sign = 1.0 if up else -1.0
        n_base = (0.0, sign, 0.0)
        pc, nc = (0.0, y, 0.0), n_base
        if xform:
            pc, nc = xform(pc, nc)
        ic = self.add_vert(pc, nc, map_uv(tile, 0.5, 0.5))
        ring_idx = []
        for j in range(segs + 1):
            ang = angle_offset + (j / segs) * math.tau
            ca, sa = math.cos(ang), math.sin(ang)
            p, n = (radius * ca, y, radius * sa), n_base
            if xform:
                p, n = xform(p, n)
            ring_idx.append(self.add_vert(p, n, map_uv(tile, 0.5 + 0.47 * ca, 0.5 + 0.47 * sa)))
        for j in range(segs):
            self.add_tri(ic, ring_idx[j], ring_idx[j + 1], nc)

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
                ux, uy, uz = sp * ct, cp, sp * st
                p = (center[0] + ux * radius * sx, center[1] + uy * radius * sy, center[2] + uz * radius * sz)
                n = v_norm((ux / max(sx, 1e-4), uy / max(sy, 1e-4), uz / max(sz, 1e-4)))
                row.append(self.add_vert(p, n, map_uv(tile, j / segs_u, lv)))
            grid.append(row)
        for i in range(segs_v):
            for j in range(segs_u):
                self.add_quad(grid[i][j], grid[i][j + 1], grid[i + 1][j + 1], grid[i + 1][j])

    def add_octahedron(self, center, rx, ry, rz, tile, rot_y_ang=0.0):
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

        up_ref = (0.0, 1.0, 0.0) if abs(tangents[0][1]) < 0.92 else (1.0, 0.0, 0.0)
        b0 = v_norm(v_cross(tangents[0], up_ref))
        n0 = v_norm(v_cross(b0, tangents[0]))
        frames = [(n0, b0)]
        for i in range(1, n_pts):
            prev_n, _ = frames[-1]
            t = tangents[i]
            cand = v_sub(prev_n, v_scale(t, v_dot(prev_n, t)))
            if v_len(cand) < 1e-5:
                alt = (1.0, 0.0, 0.0) if abs(t[0]) < 0.9 else (0.0, 0.0, 1.0)
                cand = v_cross(t, alt)
            ni = v_norm(cand)
            bi = v_norm(v_cross(t, ni))
            frames.append((ni, bi))

        grid = []
        for i in range(n_pts):
            pt, rad = path_pts[i], radii[i]
            ni, bi = frames[i]
            lv = i / (n_pts - 1)
            row = []
            for j in range(segs + 1):
                ang = (j / segs) * math.tau
                ca, sa = math.cos(ang), math.sin(ang)
                dir_v = v_add(v_scale(ni, ca), v_scale(bi, sa))
                row.append(self.add_vert(v_add(pt, v_scale(dir_v, rad)), dir_v, map_uv(tile, j / segs, lv)))
            grid.append(row)

        for i in range(n_pts - 1):
            for j in range(segs):
                self.add_quad(grid[i][j], grid[i][j + 1], grid[i + 1][j + 1], grid[i + 1][j])

        if cap_start:
            nc = v_scale(tangents[0], -1.0)
            ic = self.add_vert(path_pts[0], nc, map_uv(tile, 0.5, 0.5))
            ni, bi = frames[0]
            ring = [
                self.add_vert(
                    v_add(path_pts[0], v_scale(v_add(v_scale(ni, math.cos(j / segs * math.tau)), v_scale(bi, math.sin(j / segs * math.tau))), radii[0])),
                    nc, map_uv(tile, 0.5 + 0.4 * math.cos(j / segs * math.tau), 0.5 + 0.4 * math.sin(j / segs * math.tau))
                )
                for j in range(segs + 1)
            ]
            for j in range(segs):
                self.add_tri(ic, ring[j], ring[j + 1], nc)

        if cap_end:
            nc = tangents[-1]
            ic = self.add_vert(path_pts[-1], nc, map_uv(tile, 0.5, 0.5))
            ni, bi = frames[-1]
            ring = [
                self.add_vert(
                    v_add(path_pts[-1], v_scale(v_add(v_scale(ni, math.cos(j / segs * math.tau)), v_scale(bi, math.sin(j / segs * math.tau))), radii[-1])),
                    nc, map_uv(tile, 0.5 + 0.4 * math.cos(j / segs * math.tau), 0.5 + 0.4 * math.sin(j / segs * math.tau))
                )
                for j in range(segs + 1)
            ]
            for j in range(segs):
                self.add_tri(ic, ring[j], ring[j + 1], nc)


# ==============================================================================
# Build the Alchemy Workshop (#9905): Transmutation Bench + Gantry + Prism
# ==============================================================================

def build_workshop() -> MeshBuilder:
    mb = MeshBuilder()

    # 1. Chamfered-square slate/steel foundation deck (y = 0.00 .. 0.22, ~2.10 x 2.10 m)
    mb.add_beveled_slab(1.05, 1.05, 0.24, 0.00, 0.14, "slate", "slate")
    mb.add_beveled_slab(0.98, 0.98, 0.22, 0.14, 0.22, "brass", "slate")

    # Glowing alchemy floor circle inlay slightly raised above deck
    mb.add_disc(0.84, 0.225, segs=40, tile="potion", up=True)
    mb.add_torus(0.84, 0.020, 48, 10, tile="brass", xform=lambda p, n: ((p[0], p[1] + 0.228, p[2]), n))

    # Four brass corner anchor bumpers
    for sx in (-1.0, 1.0):
        for sz in (-1.0, 1.0):
            mb.add_box((sx * 0.85, 0.18, sz * 0.85), (0.20, 0.18, 0.20), "brass", "bronze")
            mb.add_sphere((sx * 0.85, 0.27, sz * 0.85), 0.068, 12, 8, "amber", (1.0, 0.6, 1.0))

    # 2. Central multi-tier alchemy workbench (y = 0.22 .. 1.05)
    # Sturdy bronze plinth
    mb.add_box((0.0, 0.31, 0.0), (1.36, 0.18, 0.92), "bronze", "brass")
    # Mahogany cabinet body with recessed drawers
    mb.add_box((0.0, 0.66, 0.0), (1.28, 0.56, 0.84), "mahogany", "brass")
    # Front & back brass vertical trim rails
    for sz in (-0.435, 0.435):
        for sx in (-0.62, -0.22, 0.22, 0.62):
            mb.add_box((sx, 0.66, sz), (0.045, 0.54, 0.035), "brass")
    # Drawer fronts & gold pulls (front +Z and back -Z so it reads well from any orbit angle)
    for sz_sign in (1.0, -1.0):
        for row_y in (0.50, 0.72):
            for col_x in (-0.42, 0.0, 0.42):
                mb.add_box((col_x, row_y, sz_sign * 0.43), (0.34, 0.16, 0.03), "bronze")
                mb.add_sphere((col_x, row_y, sz_sign * 0.455), 0.025, 10, 8, "brass")

    # Overhanging tabletop (y = 0.94 .. 1.04)
    mb.add_beveled_slab(0.84, 0.54, 0.10, 0.94, 1.03, "brass", "mahogany")

    # 3. Sloped Glowing 3x3 Elemental Synthesis Board on tabletop center (y = 1.04 .. 1.15)
    board_tilt = -0.18  # tilted slightly forward (+Z) toward viewer
    def board_xform(p, n):
        pr = rot_x(p, board_tilt)
        nr = rot_x(n, board_tilt)
        return ((pr[0], pr[1] + 1.10, pr[2] + 0.02), nr)

    mb.add_box((0.0, 0.0, 0.0), (0.78, 0.06, 0.72), "brass", "bronze", xform=board_xform)
    # Main glowing 3x3 synthesis grid surface panel
    mb.add_face_quad(
        *([board_xform(p, (0, 1, 0))[0] for p in [(-0.34, 0.033, -0.31), (0.34, 0.033, -0.31), (0.34, 0.033, 0.31), (-0.34, 0.033, 0.31)]]),
        board_xform((0, 0, 0), (0, 1, 0))[1],
        "synth_grid",
    )
    # 9 raised elemental crystal tiles arranged in a crisp 3x3 grid
    tile_cycle = ["amber", "crystal", "potion", "crystal", "amber", "crystal", "potion", "crystal", "amber"]
    for ri in range(3):
        for ci in range(3):
            tx = (ci - 1) * 0.21
            tz = (ri - 1) * 0.19
            t_col = tile_cycle[ri * 3 + ci]
            mb.add_box((tx, 0.048, tz), (0.145, 0.026, 0.130), "brass", t_col, xform=board_xform)
            mb.add_octahedron(
                board_xform((tx, 0.072, tz), (0, 1, 0))[0],
                0.036, 0.022, 0.036, t_col, rot_y_ang=(ri + ci) * 0.4
            )

    # 4. Left Wing (x = -0.60): Glass Alembic & Distillation Retort Tower
    flask_x, flask_z = -0.58, 0.04
    # Tiered brass burner stand
    stand_prof = [(0.19, 1.03), (0.19, 1.07), (0.14, 1.11), (0.16, 1.24), (0.14, 1.27)]
    mb.add_lathe(stand_prof, 24, "brass", smooth_v=True, xform=lambda p, n: ((p[0] + flask_x, p[1], p[2] + flask_z), n))
    # Glowing amber heater gem under flask
    mb.add_octahedron((flask_x, 1.17, flask_z), 0.065, 0.055, 0.065, "amber")
    # Round-bottom luminous cyan-teal alembic flask
    flask_prof = [
        (0.015, 1.24), (0.11, 1.26), (0.18, 1.33), (0.20, 1.43),
        (0.18, 1.53), (0.11, 1.60), (0.068, 1.65), (0.066, 1.78),
        (0.088, 1.81), (0.084, 1.84), (0.055, 1.84),
    ]
    mb.add_lathe(flask_prof, 28, "potion", smooth_v=True, xform=lambda p, n: ((p[0] + flask_x, p[1], p[2] + flask_z), n))
    # Brass flask collar & dome cap
    mb.add_torus(0.078, 0.016, 20, 8, "brass", xform=lambda p, n: ((p[0] + flask_x, p[1] + 1.68, p[2] + flask_z), n))
    mb.add_sphere((flask_x, 1.86, flask_z), 0.072, 16, 10, "brass", (1.0, 0.85, 1.0))

    # Sweeping brass condenser coil looping from alembic head to collector vial
    coil_pts = []
    coil_rads = []
    steps = 28
    for i in range(steps + 1):
        t = i / steps
        if t < 0.35:
            u = t / 0.35
            pt = bezier3((flask_x, 1.89, flask_z), (flask_x, 2.04, flask_z - 0.14), (flask_x + 0.10, 1.98, flask_z - 0.30), (flask_x + 0.06, 1.76, flask_z - 0.32), u)
        else:
            u = (t - 0.35) / 0.65
            ang = u * math.tau * 2.0
            cx = flask_x + 0.02 + 0.09 * math.cos(ang)
            cz = flask_z - 0.30 + 0.09 * math.sin(ang)
            cy = lerp(1.76, 1.24, u)
            pt = (cx, cy, cz)
        coil_pts.append(pt)
        coil_rads.append(0.019)
    mb.add_tube(coil_pts, coil_rads, 10, "brass")

    # Small glowing collector vial receiving condensate
    vial_x, vial_z = flask_x + 0.02, flask_z - 0.30
    mb.add_lathe([(0.01, 1.03), (0.09, 1.04), (0.10, 1.15), (0.06, 1.22), (0.045, 1.26)], 18, "crystal",
                 xform=lambda p, n: ((p[0] + vial_x, p[1], p[2] + vial_z), n))

    # 5. Right Wing (x = +0.58): Catalyst Reagent Rack & Brass Mortar/Pestle
    rack_x, rack_z = 0.58, -0.06
    # Brass carousel base & top plate
    mb.add_box((rack_x, 1.06, rack_z), (0.34, 0.05, 0.38), "brass", "bronze")
    mb.add_box((rack_x, 1.38, rack_z), (0.30, 0.035, 0.34), "brass", "bronze")
    for dz in (-0.14, 0.14):
        mb.add_tube([(rack_x + 0.12, 1.08, rack_z + dz), (rack_x + 0.12, 1.38, rack_z + dz)], [0.018, 0.018], 8, "brass")
    # Triple luminous reagent vials (amber / crystal / potion)
    vial_specs = [(-0.11, "amber", 1.46), (0.0, "crystal", 1.54), (0.11, "potion", 1.44)]
    for vz_off, v_tile, top_y in vial_specs:
        vx, vz = rack_x - 0.01, rack_z + vz_off
        mb.add_lathe([(0.01, 1.08), (0.058, 1.10), (0.062, top_y - 0.10), (0.032, top_y - 0.03), (0.032, top_y)],
                     16, v_tile, xform=lambda p, n, x0=vx, z0=vz: ((p[0] + x0, p[1], p[2] + z0), n))
        mb.add_sphere((vx, top_y + 0.015, vz), 0.032, 10, 6, "brass")

    # Brass & slate mortar + pestle at front-right corner of tabletop
    mx, mz = 0.58, 0.30
    mortar_prof = [(0.01, 1.03), (0.095, 1.04), (0.125, 1.13), (0.135, 1.21), (0.105, 1.22), (0.085, 1.13), (0.015, 1.09)]
    mb.add_lathe(mortar_prof, 20, "brass", smooth_v=True, xform=lambda p, n: ((p[0] + mx, p[1], p[2] + mz), n))
    pestle_pts = [(mx - 0.01, 1.11, mz), (mx + 0.09, 1.28, mz - 0.04)]
    mb.add_tube(pestle_pts, [0.026, 0.018], 10, "mahogany")

    # 6. Four Corner Curved Industrial-Gothic Brass/Bronze Gantry Struts (y = 0.22 .. 2.18)
    for k in range(4):
        ang = k * (math.pi * 0.5) + math.pi * 0.25
        p0 = (1.16, 0.20, 0.0)
        p1 = (1.22, 0.96, 0.0)
        p2 = (0.98, 1.72, 0.0)
        p3 = (0.76, 2.08, 0.0)
        s_steps = 16
        pts = [rot_y(bezier3(p0, p1, p2, p3, i / s_steps), ang) for i in range(s_steps + 1)]
        rads = [lerp(0.082, 0.048, i / s_steps) + 0.012 * math.sin(i / s_steps * math.pi) for i in range(s_steps + 1)]
        mb.add_tube(pts, rads, 10, "bronze")
        # Brass collar bands & luminous node at strut shoulder
        for bt in (0.32, 0.72):
            cp = rot_y(bezier3(p0, p1, p2, p3, bt), ang)
            mb.add_sphere(cp, 0.088, 10, 8, "brass", (1.0, 0.65, 1.0))
        tip = pts[-1]
        mb.add_octahedron(tip, 0.06, 0.09, 0.06, "amber", rot_y_ang=ang)

    # 7. Elevated Brass Halo Gantry Ring (y = 2.08) + 4 DSP Calibration Fins
    mb.add_torus(0.78, 0.042, 48, 12, "brass", xform=lambda p, n: ((p[0], p[1] + 2.08, p[2]), n))
    mb.add_torus(0.68, 0.018, 44, 8, "crystal", xform=lambda p, n: ((p[0], p[1] + 2.08, p[2]), n))
    for k in range(8):
        ang = k * (math.tau / 8.0)
        fx, fz = 0.84 * math.cos(ang), 0.84 * math.sin(ang)
        mb.add_box((fx, 2.08, fz), (0.09, 0.14, 0.04), "bronze", "brass",
                   xform=lambda p, n, a=ang: (rot_y(p, -a), rot_y(n, -a)))

    # 8. Floating Central Transmutation Crystal Prism & Dual Focusing Astrolabe Rings
    prism_c = (0.0, 2.24, 0.0)
    mb.add_octahedron(prism_c, 0.24, 0.44, 0.24, "crystal", rot_y_ang=math.pi / 8.0)
    # Inner bright amber heart shard & brass equatorial belt
    mb.add_torus(0.27, 0.022, 32, 10, "brass", xform=lambda p, n: ((p[0], p[1] + prism_c[1], p[2]), n))
    for k in range(4):
        ang = k * (math.pi * 0.5)
        mb.add_octahedron((0.28 * math.cos(ang), prism_c[1], 0.28 * math.sin(ang)), 0.045, 0.085, 0.045, "amber", rot_y_ang=ang)

    # Outer tilted dual focusing caliper rings
    def caliper_a(p, n):
        p1 = rot_x(p, 0.48)
        n1 = rot_x(n, 0.48)
        p2 = rot_z(p1, -0.26)
        n2 = rot_z(n1, -0.26)
        return ((p2[0], p2[1] + prism_c[1], p2[2]), n2)

    def caliper_b(p, n):
        p1 = rot_x(p, -0.52)
        n1 = rot_x(n, -0.52)
        p2 = rot_z(p1, 0.34)
        n2 = rot_z(n1, 0.34)
        return ((p2[0], p2[1] + prism_c[1], p2[2]), n2)

    mb.add_torus(0.46, 0.018, 40, 8, "brass", xform=caliper_a)
    mb.add_torus(0.55, 0.014, 40, 8, "brass", xform=caliper_b)
    for k in range(4):
        ang = k * (math.pi * 0.5) + math.pi * 0.25
        np_w, _ = caliper_b((0.55 * math.cos(ang), 0.0, 0.55 * math.sin(ang)), (0, 1, 0))
        mb.add_sphere(np_w, 0.042, 10, 8, "amber")

    # Phase 2 enrichment: 4 luminous cyan crystal corner finials in brass collars on pedestal corners
    for k in range(4):
        ang = k * (math.pi * 0.5) + math.pi * 0.25
        cx, cz = 0.96 * math.cos(ang), 0.96 * math.sin(ang)
        mb.add_lathe([(0.01, 0.22), (0.105, 0.23), (0.095, 0.30), (0.072, 0.36), (0.088, 0.39)], 12, "brass",
                     xform=lambda p, n, x0=cx, z0=cz: ((p[0] + x0, p[1], p[2] + z0), n))
        mb.add_octahedron((cx, 0.51, cz), 0.068, 0.145, 0.068, "crystal", rot_y_ang=ang)

    # Phase 2 enrichment: 4 glowing amber energy conduit nodes spaced along the 4 curved gantry arches
    for k in range(4):
        ang = k * (math.pi * 0.5) + math.pi * 0.25
        p0 = (1.16, 0.20, 0.0)
        p1 = (1.22, 0.96, 0.0)
        p2 = (0.98, 1.72, 0.0)
        p3 = (0.76, 2.08, 0.0)
        ap = rot_y(bezier3(p0, p1, p2, p3, 0.52), ang)
        mb.add_octahedron(ap, 0.078, 0.105, 0.078, "amber", rot_y_ang=ang)

    # Phase 2 enrichment: tilted luminous brass + crystal orbital halo ring encircling the central crystal
    def apex_halo(p, n):
        p1 = rot_x(p, 0.22)
        n1 = rot_x(n, 0.22)
        p2 = rot_z(p1, 0.16)
        n2 = rot_z(n1, 0.16)
        return ((p2[0], p2[1] + 2.34, p2[2]), n2)

    mb.add_torus(0.64, 0.022, 44, 10, "brass", xform=apex_halo)
    mb.add_torus(0.60, 0.014, 40, 8, "crystal", xform=apex_halo)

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
        d = v_dot(n, t)
        t_ortho = (t[0] - n[0] * d, t[1] - n[1] * d, t[2] - n[2] * d)
        if v_len(t_ortho) < 1e-6:
            alt = (1.0, 0.0, 0.0) if abs(n[0]) < 0.9 else (0.0, 0.0, 1.0)
            t_ortho = v_cross(n, alt)
        tu = v_norm(t_ortho)
        tans.append((tu[0], tu[1], tu[2], 1.0))
    return tans


def write_dspm(path: str, mb: MeshBuilder):
    vc = len(mb.pos)
    tans = compute_tangents(mb)
    bmin = (min(p[0] for p in mb.pos), min(p[1] for p in mb.pos), min(p[2] for p in mb.pos))
    bmax = (max(p[0] for p in mb.pos), max(p[1] for p in mb.pos), max(p[2] for p in mb.pos))
    idx_count = len(mb.tris) * 3
    with open(path, "wb") as f:
        f.write(struct.pack("<4sII6fII", b"DSPM", 1, 1, bmin[0], bmin[1], bmin[2], bmax[0], bmax[1], bmax[2], vc, 1))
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

    good = 0
    for a, b, c in mb.tris:
        p0, p1, p2 = mb.pos[a], mb.pos[b], mb.pos[c]
        if v_dot(v_cross(v_sub(p1, p0), v_sub(p2, p0)), mb.nrm[a]) > 0.0:
            good += 1
    return vc, len(mb.tris), bmin, bmax, good / max(1, len(mb.tris))


# ==============================================================================
# Procedural 512x512 PBR Texture Atlas (bright mid-tones + strong crisp emission)
# ==============================================================================

def _hash2(ix: int, iy: int) -> float:
    n = (ix * 374761393 + iy * 668265263) & 0xFFFFFFFF
    n = ((n ^ (n >> 13)) * 1274126177) & 0xFFFFFFFF
    return ((n ^ (n >> 16)) & 0xFFFFFF) / 0x1000000


def vnoise(x: float, y: float) -> float:
    ix, iy = math.floor(x), math.floor(y)
    fx, fy = x - ix, y - iy
    ux, uy = fx * fx * (3.0 - 2.0 * fx), fy * fy * (3.0 - 2.0 * fy)
    return lerp(
        lerp(_hash2(ix, iy), _hash2(ix + 1, iy), ux),
        lerp(_hash2(ix, iy + 1), _hash2(ix + 1, iy + 1), ux),
        uy,
    )


def fbm(x: float, y: float, octaves: int = 3) -> float:
    val, amp, freq, norm = 0.0, 0.5, 1.0, 0.0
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

    def set_px(buf, idx, r, g, b, a=1.0):
        o = idx * 4
        buf[o] = int(clamp01(r) * 255)
        buf[o + 1] = int(clamp01(g) * 255)
        buf[o + 2] = int(clamp01(b) * 255)
        buf[o + 3] = int(clamp01(a) * 255)

    for py in range(size):
        v = 1.0 - (py + 0.5) / size
        row_off = py * size
        top_half = v >= 0.5
        lv = (v - 0.5) * 2.0 if top_half else v * 2.0
        for px in range(size):
            u = (px + 0.5) / size
            col = min(3, int(u * 4.0))
            lu = u * 4.0 - col
            idx = row_off + px

            dx_c = (lu - 0.5) * 0.5
            dy_c = (lv - 0.5) * 1.0
            r_circ = math.hypot(dx_c, dy_c) * 4.0
            ang_c = math.atan2(dy_c, dx_c)

            ar = ag = ab = 0.5
            met, ao, sm = 0.0, 1.0, 0.38
            er = eg = eb = 0.0
            h = 0.5

            if top_half:
                if col == 0:
                    # slate: crisp lighter moonstone-slate carved deck (bright outdoor PBR)
                    n = fbm(lu * 8.0 + 1.1, lv * 16.0 + 2.3, 3)
                    panel_seam = (abs((lu * 2.0) % 1.0 - 0.5) > 0.46) or (abs((lv * 2.0) % 1.0 - 0.5) > 0.46)
                    ar = lerp(0.44, 0.62, n)
                    ag = lerp(0.48, 0.66, n)
                    ab = lerp(0.56, 0.74, n)
                    met = 0.14
                    sm = lerp(0.40, 0.55, n)
                    ao = 0.80 if panel_seam else lerp(0.92, 1.0, n)
                    h = 0.28 if panel_seam else 0.50 + 0.16 * n
                elif col == 1:
                    # brass: bright warm antique gold/brass trim (lower metallic so dark sky stays golden)
                    brush = fbm(lu * 14.0, lv * 6.0 + 4.1, 2)
                    pat = fbm(lu * 5.0 + 7.2, lv * 10.0 + 2.4, 3)
                    gm = lerp(brush, pat, 0.45)
                    ar = lerp(0.94, 1.00, gm)
                    ag = lerp(0.76, 0.92, gm)
                    ab = lerp(0.36, 0.54, gm)
                    met = 0.46
                    ao = lerp(0.92, 1.0, pat)
                    sm = lerp(0.66, 0.82, brush)
                    h = 0.58 + 0.12 * gm
                elif col == 2:
                    # bronze: bright royal steel-indigo structural metal (lower metallic for bright arches)
                    cell = fbm(lu * 10.0 + 2.1, lv * 20.0 + 5.4, 3)
                    ar = lerp(0.48, 0.64, cell)
                    ag = lerp(0.54, 0.70, cell)
                    ab = lerp(0.68, 0.86, cell)
                    met = 0.34
                    sm = lerp(0.56, 0.72, cell)
                    ao = lerp(0.90, 1.0, cell)
                    h = 0.48 + 0.12 * cell
                else:
                    # crystal: punchy luminous cyan-aqua crystal (full emission)
                    facet = fbm(lu * 6.0 + 2.2, lv * 12.0 + 8.1, 2)
                    ar = lerp(0.48, 0.88, facet)
                    ag = lerp(0.92, 1.00, facet)
                    ab = lerp(0.96, 1.00, facet)
                    er = lerp(0.58, 0.96, facet)
                    eg = lerp(0.92, 1.00, facet)
                    eb = lerp(0.98, 1.00, facet)
                    met = 0.08
                    ao = 1.0
                    sm = 0.94
                    h = 0.58 + 0.24 * facet
            else:
                if col == 0:
                    # mahogany: warm sunlit cherry-mahogany cabinet wood
                    grain = fbm(lu * 4.0 + 0.8, lv * 24.0 + 1.5, 3)
                    stripes = 0.5 + 0.5 * math.sin((lu * 12.0 + grain * 2.2) * math.pi)
                    wt = lerp(grain, stripes, 0.45)
                    ar = lerp(0.58, 0.80, wt)
                    ag = lerp(0.34, 0.52, wt)
                    ab = lerp(0.20, 0.32, wt)
                    met = 0.04
                    ao = lerp(0.90, 1.0, grain)
                    sm = lerp(0.44, 0.62, wt)
                    h = 0.45 + 0.16 * wt
                elif col == 1:
                    # potion: bright glowing teal-cyan-gold swirling alchemy elixir (full emission)
                    swirl = 0.5 + 0.5 * math.sin(ang_c * 3.0 + r_circ * 8.0 + fbm(lu * 6.0, lv * 12.0, 2) * 3.0)
                    core = math.exp(-r_circ * r_circ * 1.8)
                    gold_arc = smoothstep(0.72, 0.95, swirl) * (1.0 - smoothstep(0.88, 1.15, r_circ))
                    ar = lerp(0.18, 0.42, swirl) + core * 0.42 + gold_arc * 0.54
                    ag = lerp(0.72, 1.00, swirl) + core * 0.24 + gold_arc * 0.22
                    ab = lerp(0.84, 1.00, swirl) + core * 0.16 - gold_arc * 0.26
                    er = clamp01(ar * 1.02)
                    eg = clamp01(ag * 1.04)
                    eb = clamp01(ab * 1.04)
                    met = 0.04
                    ao = 1.0
                    sm = 0.95
                    h = 0.52 + 0.15 * swirl
                elif col == 2:
                    # synth_grid: glowing 3x3 elemental synthesis board pattern (vivid emission)
                    gx = (lu * 3.0) % 1.0
                    gy = (lv * 3.0) % 1.0
                    ci = min(2, int(lu * 3.0))
                    ri = min(2, int(lv * 3.0))
                    border = gx < 0.10 or gx > 0.90 or gy < 0.10 or gy > 0.90
                    cell_d = math.hypot(gx - 0.5, gy - 0.5)
                    # Elemental hues per tile
                    palette = [
                        (1.00, 0.62, 0.28),  # fire/amber
                        (0.36, 0.96, 1.00),  # ice/cyan
                        (0.46, 1.00, 0.72),  # wind/emerald
                        (0.74, 0.58, 1.00),  # lightning/violet
                        (1.00, 0.92, 0.46),  # light/gold
                    ]
                    pr, pg, pb = palette[(ri * 3 + ci) % len(palette)]
                    if border:
                        ar, ag, ab = 0.96, 0.80, 0.40
                        er, eg, eb = 0.65, 0.50, 0.22
                        met = 0.48
                        sm = 0.78
                        h = 0.74
                    else:
                        glow = math.exp(-cell_d * cell_d * 4.5)
                        ar = lerp(0.32, pr, 0.60 + 0.40 * glow)
                        ag = lerp(0.36, pg, 0.60 + 0.40 * glow)
                        ab = lerp(0.48, pb, 0.60 + 0.40 * glow)
                        er = clamp01(pr * (0.68 + 0.34 * glow))
                        eg = clamp01(pg * (0.68 + 0.34 * glow))
                        eb = clamp01(pb * (0.68 + 0.34 * glow))
                        met = 0.08
                        sm = 0.88
                        h = 0.52 + 0.22 * glow
                else:
                    # amber: warm luminous amber/gold catalyst crystal (full emission)
                    facet = fbm(lu * 6.0 + 3.4, lv * 12.0 + 1.9, 2)
                    ar = lerp(0.98, 1.00, facet)
                    ag = lerp(0.68, 0.92, facet)
                    ab = lerp(0.24, 0.48, facet)
                    er = 1.00
                    eg = lerp(0.68, 0.92, facet)
                    eb = lerp(0.24, 0.42, facet)
                    met = 0.05
                    ao = 1.0
                    sm = 0.90
                    h = 0.62 + 0.20 * facet

            set_px(albedo, idx, ar, ag, ab, 1.0)
            set_px(ms, idx, met, ao, 0.0, sm)
            set_px(emission, idx, er, eg, eb, 1.0)
            height[idx] = h

    normal = bytearray(size * size * 4)
    strength = 2.4
    for py in range(size):
        ym, yp = max(0, py - 1), min(size - 1, py + 1)
        for px in range(size):
            xm, xp = max(0, px - 1), min(size - 1, px + 1)
            dx = (height[py * size + xp] - height[py * size + xm]) * strength
            dy = (height[ym * size + px] - height[yp * size + px]) * strength
            nx, ny, nz = v_norm((-dx, -dy, 1.0))
            set_px(normal, py * size + px, nx * 0.5 + 0.5, ny * 0.5 + 0.5, nz * 0.5 + 0.5, 1.0)

    write_png_rgba(os.path.join(out_dir, "albedo.png"), size, size, bytes(albedo))
    write_png_rgba(os.path.join(out_dir, "ms.png"), size, size, bytes(ms))
    write_png_rgba(os.path.join(out_dir, "normal.png"), size, size, bytes(normal))
    write_png_rgba(os.path.join(out_dir, "emission.png"), size, size, bytes(emission))


def main():
    repo_root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    out_dir = os.path.join(repo_root, "src", "Atelier-Icarus", "Assets", "Models", "alchemy_workshop")
    os.makedirs(out_dir, exist_ok=True)

    mb = build_workshop()
    dspm_path = os.path.join(out_dir, "alchemy_workshop.dspm")
    vc, tc, bmin, bmax, ratio = write_dspm(dspm_path, mb)
    generate_textures(out_dir, size=512)

    print(f"OUT_DIR: {out_dir}")
    print(f"VERTICES: {vc}  TRIANGLES: {tc}")
    print(f"BMIN: ({bmin[0]:.3f}, {bmin[1]:.3f}, {bmin[2]:.3f})  BMAX: ({bmax[0]:.3f}, {bmax[1]:.3f}, {bmax[2]:.3f})")
    print(f"SIZE: ({bmax[0]-bmin[0]:.3f} x {bmax[1]-bmin[1]:.3f} x {bmax[2]-bmin[2]:.3f})")
    print(f"WINDING_DOT>0 RATIO: {ratio:.4f}")
    assert ratio >= 0.99, f"Winding check failed: {ratio}"
    for name in ("alchemy_workshop.dspm", "albedo.png", "ms.png", "normal.png", "emission.png"):
        p = os.path.join(out_dir, name)
        print(f"  {name}: {os.path.getsize(p):,} bytes")


if __name__ == "__main__":
    main()
