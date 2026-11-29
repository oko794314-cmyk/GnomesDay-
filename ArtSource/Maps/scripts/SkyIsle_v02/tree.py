# Hero tree: twisted strand trunk fused by voxel remesh, terrain-hugging roots, clay leaf clumps
import bpy, bmesh, math, random
from mathutils import Vector, noise
from mathutils.bvhtree import BVHTree
from h import *


def ground_fn(objs):
    bpy.context.view_layer.update()
    trees = []
    for o in objs:
        bm = bmesh.new()
        bm.from_mesh(o.data)
        bm.transform(o.matrix_world)
        trees.append(BVHTree.FromBMesh(bm))
        bm.free()

    def g(x, y):
        best = None
        for t in trees:
            hit = t.ray_cast(Vector((x, y, 60)), Vector((0, 0, -1)))
            if hit[0] is not None and (best is None or hit[0].z > best):
                best = hit[0].z
        return best
    return g


def catmull(pts, n=6):
    out = []
    P = [pts[0]] + pts + [pts[-1]]
    for i in range(1, len(P) - 2):
        p0, p1, p2, p3 = P[i - 1], P[i], P[i + 1], P[i + 2]
        for k in range(n):
            t = k / n
            t2, t3 = t * t, t * t * t
            out.append(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (-p0 + 3 * p1 - 3 * p2 + p3) * t3))
    out.append(pts[-1])
    return out


def add_tube(cu, pts, radii):
    sp = cu.splines.new('POLY')
    sp.points.add(len(pts) - 1)
    for p, (co, r) in zip(sp.points, zip(pts, radii)):
        p.co = (co.x, co.y, co.z, 1)
        p.radius = r


def tube(cu, ctrl, r0, r1, n=6, curve=1.0):
    pts = catmull(ctrl, n)
    N = len(pts)
    rad = [r0 + (r1 - r0) * ((i / (N - 1)) ** curve) for i in range(N)]
    add_tube(cu, pts, rad)
    return pts


def build_tree(name="Tree_Hero", base=(-1.5, 2.0), seed=3, ground_objs=(), c=None, height=10.0):
    c = c or coll("TREE")
    r = random.Random(seed)
    g = ground_fn(ground_objs)
    bx, by = base
    gz = g(bx, by) or 0.0
    cu = bpy.data.curves.new(name + "_crv", 'CURVE')
    cu.dimensions = '3D'
    cu.bevel_depth = 1.0
    cu.bevel_resolution = 4
    cu.use_fill_caps = True
    ends = []
    # trunk axis
    def axis(t):
        return Vector((bx + 0.9 * math.sin(t * 2.2) - 0.6 * t, by + 0.7 * math.sin(t * 1.4 + 1.0), gz - 0.6 + height * t))
    NS = 6
    twist = 1.7
    for k in range(NS):
        th0 = 2 * math.pi * k / NS + r.uniform(-0.2, 0.2)
        ctrl = []
        for i in range(9):
            t = i / 8
            R = 2.3 * (1 - t) ** 1.6 + 0.75
            th = th0 + twist * t
            ctrl.append(axis(t) + Vector((math.cos(th) * R, math.sin(th) * R, 0)))
        tube(cu, ctrl, 1.25, 0.7, n=5)
        # root continuing from the strand base, hugging terrain
        th = th0 + r.uniform(-0.25, 0.25)
        L = r.uniform(4.5, 8.5)
        rc = []
        start = axis(0) + Vector((math.cos(th0) * 2.9, math.sin(th0) * 2.9, 0.5))
        rc.append(axis(0.12) + Vector((math.cos(th0) * 1.8, math.sin(th0) * 1.8, 0)))
        rc.append(start)
        steps = 6
        for i in range(1, steps + 1):
            d = 2.9 + L * i / steps
            wob = 0.35 * math.sin(i * 1.7 + k)
            x = bx + math.cos(th + wob * 0.3) * d
            y = by + math.sin(th + wob * 0.3) * d
            z = g(x, y)
            if z is None:   # went over the edge: drape down
                last = rc[-1]
                rc.append(Vector((last.x + math.cos(th) * 0.6, last.y + math.sin(th) * 0.6, last.z - 1.8)))
                rc.append(Vector((last.x + math.cos(th) * 0.8, last.y + math.sin(th) * 0.8, last.z - 4.0)))
                break
            arch = 0.25 + 0.35 * max(0, math.sin(i * 1.3 + k * 2.0))
            rc.append(Vector((x, y, z + arch * (1 - i / steps) + 0.05)))
        tube(cu, rc, 1.05, 0.14, n=5, curve=0.8)
        # small side root
        if r.random() < 0.7:
            j = r.randint(2, min(4, len(rc) - 1))
            p0 = rc[j]
            th2 = th + r.choice((-1, 1)) * r.uniform(0.6, 1.1)
            sc_ = [p0]
            for i in range(1, 4):
                x = p0.x + math.cos(th2) * i * 1.1
                y = p0.y + math.sin(th2) * i * 1.1
                z = g(x, y)
                if z is None:
                    break
                sc_.append(Vector((x, y, z + 0.08)))
            if len(sc_) > 2:
                tube(cu, sc_, 0.35, 0.08, n=4)
    # limbs from trunk top
    top = axis(1.0)
    limb_dirs = [r.uniform(0, 2 * math.pi) for _ in range(1)]
    base_a = r.uniform(0, 2 * math.pi)
    limbs = []
    for li in range(4):
        a = base_a + li * (2 * math.pi / 4) + r.uniform(-0.35, 0.35)
        L = r.uniform(7.0, 10.0)
        up = r.uniform(4.5, 8.0)
        p0 = axis(0.82)
        p1 = top + Vector((math.cos(a) * 1.2, math.sin(a) * 1.2, 1.2))
        p2 = top + Vector((math.cos(a) * L * 0.55, math.sin(a) * L * 0.55, up * 0.6))
        p3 = top + Vector((math.cos(a + 0.3) * L, math.sin(a + 0.3) * L, up))
        pts = tube(cu, [p0, p1, p2, p3], 1.2, 0.32, n=6, curve=0.9)
        ends.append((p3, 1.0))
        ends.append((p2 + Vector((0, 0, 1.0)), 0.75))
        # sub branches
        for sb in range(2):
            j = int(len(pts) * r.uniform(0.45, 0.75))
            q0 = pts[j]
            b = a + r.choice((-1, 1)) * r.uniform(0.7, 1.3)
            q1 = q0 + Vector((math.cos(b) * 2.0, math.sin(b) * 2.0, r.uniform(1.0, 2.2)))
            q2 = q1 + Vector((math.cos(b) * 1.8, math.sin(b) * 1.8, r.uniform(0.6, 1.6)))
            tube(cu, [q0, q1, q2], 0.38, 0.12, n=4)
            ends.append((q2, 0.7))
    co = new_obj(name + "_crv", cu, c)
    bpy.context.view_layer.update()
    me = bpy.data.meshes.new_from_object(co.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(co)
    bpy.data.curves.remove(cu)
    o = new_obj(name, me, c)
    remesh(o, 0.11)
    sm = o.modifiers.new("sm", "SMOOTH")
    sm.iterations = 6
    sm.factor = 0.7
    apply_mods(o)
    # bark: vertical-ish fibres + knots
    off = Vector((seed * 1.3, 2.0, 5.0))
    for v in o.data.vertices:
        p = v.co
        n = v.normal
        q = Vector((p.x * 2.2, p.y * 2.2, p.z * 0.35)) + off
        fib = (1.0 - abs(noise.noise(q))) ** 3
        knot = max(0.0, noise.noise(p * 0.7 + off) - 0.35) * 0.6
        p += n * (fib * 0.07 + knot * 0.5 - 0.03)
    o.data.update()
    decimate(o, 0.09)
    smooth(o, 60)
    bark_vcol(o, off)
    set_mat(o, bark_material())
    print("trunk tris", len(o.data.polygons))
    # extra clumps: drooping skirt + crown, for a fuller layered silhouette
    ctr = Vector((sum(p.x for p, _ in ends) / len(ends), sum(p.y for p, _ in ends) / len(ends), 0))
    extra = []
    for (p, s) in ends:
        out = Vector((p.x - ctr.x, p.y - ctr.y, 0))
        if out.length > 1e-3:
            out.normalize()
        if s >= 0.95:
            extra.append((p + out * 2.6 + Vector((0, 0, -2.2)), 0.65))
    topz = max(p.z for p, _ in ends)
    extra.append((Vector((ctr.x, ctr.y, topz + 1.2)), 1.0))
    extra.append((Vector((ctr.x + 2, ctr.y - 1.5, topz + 0.3)), 0.8))
    ends = ends + extra
    return o, ends


def bark_vcol(o, off):
    vc = vcol_layer(o.data)
    for v in o.data.vertices:
        p, n = v.co, v.normal
        t = clamp(noise.noise(Vector((p.x * 1.5, p.y * 1.5, p.z * 0.25)) + off) * 0.7 + 0.5)
        c = lerp((0.045, 0.028, 0.018), (0.13, 0.085, 0.05), t)
        mn = noise.noise(p * 0.5 + off) * 0.5 + 0.5
        moss = smoothstep(0.35, 0.8, n.z + 0.5 * mn) * 0.9
        moss = max(moss, smoothstep(1.5, 0.4, p.z - (o.location.z)) * 0.5 * mn)
        c = lerp(c, lerp((0.04, 0.09, 0.012), (0.11, 0.19, 0.025), mn), moss)
        vc.data[v.index].color = (*c, 1)


def bark_material():
    m = bpy.data.materials.get("M_Bark")
    if m:
        return m
    m = mat("M_Bark", rough=0.85, vcol="Col")
    nt = m.node_tree
    b = nt.nodes["Principled BSDF"]
    tc = nt.nodes.new("ShaderNodeTexCoord")
    mp = nt.nodes.new("ShaderNodeMapping")
    mp.inputs["Scale"].default_value = (6.0, 6.0, 0.9)
    nt.links.new(tc.outputs["Object"], mp.inputs["Vector"])
    wv = nt.nodes.new("ShaderNodeTexNoise")
    wv.inputs["Scale"].default_value = 1.5
    wv.inputs["Detail"].default_value = 6
    nt.links.new(mp.outputs["Vector"], wv.inputs["Vector"])
    bp = nt.nodes.new("ShaderNodeBump")
    bp.inputs["Strength"].default_value = 0.5
    bp.inputs["Distance"].default_value = 0.06
    nt.links.new(wv.outputs["Fac"], bp.inputs["Height"])
    nt.links.new(bp.outputs["Normal"], b.inputs["Normal"])
    return m


def build_canopy(name, ends, seed=5, c=None):
    c = c or coll("TREE")
    r = random.Random(seed)
    mb = bpy.data.metaballs.new(name + "_mb")
    mb.resolution = 0.45
    mb.render_resolution = 0.45
    mb.threshold = 0.6
    for (p, s) in ends:
        nb = r.randint(6, 9)
        for i in range(nb):
            e = mb.elements.new()
            e.type = 'ELLIPSOID'
            rad = r.uniform(2.6, 3.8) * s
            e.radius = rad
            e.size_x = 1.0
            e.size_y = 1.0
            e.size_z = 0.7
            e.co = p + Vector((r.uniform(-2.8, 2.8) * s, r.uniform(-2.8, 2.8) * s, r.uniform(-0.8, 1.6) * s))
    mo = new_obj(name + "_mb", mb, c)
    bpy.context.view_layer.update()
    me = bpy.data.meshes.new_from_object(mo.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(mo)
    bpy.data.metaballs.remove(mb)
    o = new_obj(name, me, c)
    remesh(o, 0.22)
    off = Vector((seed * 3.3, 1.1, 7.7))
    # leaf clumps: puffy cells pushed outward, flattened undersides
    for v in o.data.vertices:
        p, n = v.co, v.normal
        d, _ = noise.voronoi(p * 0.55 + off, distance_metric='DISTANCE')
        puff = 1.0 - smoothstep(0.0, 0.9, d[0])
        p += n * (puff * 0.55 + 0.15 * noise.noise(p * 2.0 + off))
        if n.z < -0.4:
            p.z += 0.25 * (-n.z)
    o.data.update()
    sm = o.modifiers.new("sm", "SMOOTH")
    sm.iterations = 2
    sm.factor = 0.5
    apply_mods(o)
    decimate(o, 0.12)
    smooth(o, 80)
    vc = vcol_layer(o.data)
    zmin = min(v.co.z for v in o.data.vertices)
    zmax = max(v.co.z for v in o.data.vertices)
    for v in o.data.vertices:
        p, n = v.co, v.normal
        hgt = (p.z - zmin) / (zmax - zmin + 1e-6)
        lit = clamp(0.5 + 0.5 * n.z) * 0.6 + hgt * 0.4
        c_ = lerp((0.012, 0.045, 0.012), (0.07, 0.17, 0.02), lit)
        c_ = lerp(c_, (0.22, 0.30, 0.04), smoothstep(0.75, 1.0, lit) * 0.6)
        tn = noise.noise(p * 0.3 + off) * 0.5 + 0.5
        c_ = lerp(c_, (c_[0] * 1.3, c_[1] * 1.05, c_[2] * 0.6), tn * 0.5)
        vc.data[v.index].color = (*c_, 1)
    m = bpy.data.materials.get("M_Leaves")
    if m is None:
        m = mat("M_Leaves", rough=0.75, vcol="Col", sss=0.15)
        b = m.node_tree.nodes["Principled BSDF"]
        b.inputs["Subsurface Radius"].default_value = (0.4, 0.8, 0.2)
        add_bump(m, scale=4.0, strength=0.45, dist=0.15, voronoi=True)
    set_mat(o, m)
    print("canopy tris", len(o.data.polygons))
    return o
