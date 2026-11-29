# Forest-floor flora kit: ferns + autumn recolour helper
import bpy, bmesh, math, random
from mathutils import Vector, noise
from h import *


def fern(name, seed=0, fronds=8, Lmin=0.7, Lmax=1.2, c=None):
    c = c or coll("FC_KIT_FLORA")
    c.hide_render = True
    r = random.Random(seed)
    bm = bmesh.new()
    for f in range(fronds):
        a = 2 * math.pi * f / fronds + r.uniform(-0.3, 0.3)
        L = r.uniform(Lmin, Lmax)
        d = Vector((math.cos(a), math.sin(a), 0))
        side = Vector((-d.y, d.x, 0))
        lift = r.uniform(0.6, 1.0)
        n = 10
        spine = []
        for i in range(n + 1):
            t = i / n
            # arching frond: up then drooping
            spine.append(d * (L * t) + Vector((0, 0, L * lift * (math.sin(t * math.pi * 0.8) * 0.7 - t * t * 0.35))))
        for i in range(n):
            p0, p1 = spine[i], spine[i + 1]
            t = i / n
            w = 0.16 * math.sin(math.pi * (t * 0.85 + 0.1)) * (L / 1.0)
            for s in (-1, 1):
                tip = (p0 + p1) * 0.5 + side * s * w + Vector((0, 0, -0.03))
                v0 = bm.verts.new(p0); v1 = bm.verts.new(p1); v2 = bm.verts.new(tip)
                bm.faces.new((v0, v1, v2) if s > 0 else (v1, v0, v2))
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.001)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = new_obj(name, me, c)
    for p in me.polygons:
        p.use_smooth = True
    vc = vcol_layer(me)
    for v in me.vertices:
        rr = Vector((v.co.x, v.co.y)).length / Lmax
        col = lerp((0.02, 0.07, 0.015), (0.14, 0.26, 0.04), clamp(rr * 1.2))
        vc.data[v.index].color = (*col, 1)
    m = bpy.data.materials.get("FC_M_Fern")
    if m is None:
        m = mat("FC_M_Fern", rough=0.7, vcol="Col", sss=0.2)
        m.use_backface_culling = False
    set_mat(o, m)
    return o


def autumn_recolor(o, seed=0):
    vc = vcol_layer(o.data)
    zs = [v.co.z for v in o.data.vertices]
    zmin, zmax = min(zs), max(zs)
    off = Vector((seed, 2, 3))
    for v in o.data.vertices:
        lit = clamp(0.5 + 0.5 * v.normal.z) * 0.6 + (v.co.z - zmin) / (zmax - zmin + 1e-6) * 0.4
        col = lerp((0.16, 0.025, 0.005), (0.85, 0.28, 0.03), lit)
        col = lerp(col, (0.95, 0.55, 0.08), smoothstep(0.8, 1.0, lit) * 0.6)
        t = noise.noise(v.co * 0.3 + off) * 0.5 + 0.5
        col = lerp(col, (col[0] * 0.8, col[1] * 1.3, col[2]), t * 0.4)
        vc.data[v.index].color = (*col, 1)
