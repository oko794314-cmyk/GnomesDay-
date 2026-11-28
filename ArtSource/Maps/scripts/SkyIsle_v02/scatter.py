# Kit pieces for ground cover + scatter logic
import bpy, bmesh, math, random
from mathutils import Vector, Euler, noise
from h import *
import tree as T


def _kit():
    c = coll("KIT_FOLIAGE")
    c.hide_render = True
    return c


def grass_tuft(name, seed=0, blades=11, hmin=0.25, hmax=0.55, spread=0.18):
    r = random.Random(seed)
    bm = bmesh.new()
    for b in range(blades):
        a = r.uniform(0, 2 * math.pi)
        rad = r.uniform(0, spread)
        base = Vector((math.cos(a) * rad, math.sin(a) * rad, 0))
        h = r.uniform(hmin, hmax)
        lean = Vector((math.cos(a), math.sin(a), 0)) * r.uniform(0.08, 0.25) * h / 0.4
        w = r.uniform(0.045, 0.075)
        side = Vector((-math.sin(a + 1.3), math.cos(a + 1.3), 0))
        segs = 4
        prev = None
        for s in range(segs + 1):
            t = s / segs
            c_ = base + lean * (t * t) + Vector((0, 0, h * t))
            ww = w * (1 - t) ** 0.9
            if s == segs:
                v = [bm.verts.new(c_)]
            else:
                v = [bm.verts.new(c_ - side * ww), bm.verts.new(c_ + side * ww)]
            if prev:
                if len(v) == 1:
                    f = bm.faces.new((prev[0], prev[1], v[0]))
                else:
                    f = bm.faces.new((prev[0], prev[1], v[1], v[0]))
            prev = v
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = new_obj(name, me, _kit())
    vc = vcol_layer(me)
    tip = r.uniform(0.0, 1.0)
    for v in me.vertices:
        t = clamp(v.co.z / hmax)
        c_ = lerp((0.02, 0.06, 0.01), lerp((0.13, 0.25, 0.03), (0.26, 0.30, 0.06), tip), t)
        vc.data[v.index].color = (*c_, 1)
    for p in me.polygons:
        p.use_smooth = True
    m = bpy.data.materials.get("M_Grass")
    if m is None:
        m = mat("M_Grass", rough=0.7, vcol="Col", sss=0.2)
        m.use_backface_culling = False
    set_mat(o, m)
    return o


def bush(name, seed=0, R=0.9):
    r = random.Random(seed)
    mb = bpy.data.metaballs.new(name + "_mb")
    mb.resolution = 0.12 * R
    mb.render_resolution = 0.12 * R
    for i in range(r.randint(5, 8)):
        e = mb.elements.new()
        e.radius = R * r.uniform(0.45, 0.75)
        e.co = (r.uniform(-0.6, 0.6) * R, r.uniform(-0.6, 0.6) * R, r.uniform(0.1, 0.6) * R)
    mo = new_obj(name + "_mb", mb, _kit())
    bpy.context.view_layer.update()
    me = bpy.data.meshes.new_from_object(mo.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(mo)
    bpy.data.metaballs.remove(mb)
    o = new_obj(name, me, _kit())
    remesh(o, 0.07 * R)
    off = Vector((seed * 2.1, 3, 1))
    for v in o.data.vertices:
        d, _ = noise.voronoi(v.co * (2.4 / R) + off, distance_metric='DISTANCE')
        v.co += v.normal * (1 - smoothstep(0, 0.9, d[0])) * 0.14 * R
        if v.co.z < 0:
            v.co.z *= 0.3
    o.data.update()
    decimate(o, 0.12)
    smooth(o, 80)
    vc = vcol_layer(o.data)
    for v in o.data.vertices:
        lit = clamp(0.5 + 0.5 * v.normal.z) * 0.6 + clamp(v.co.z / (R * 1.2)) * 0.4
        c_ = lerp((0.012, 0.04, 0.01), (0.09, 0.19, 0.025), lit)
        vc.data[v.index].color = (*c_, 1)
    set_mat(o, bpy.data.materials["M_Leaves"])
    return o


def flower(name, seed=0, col=(0.9, 0.85, 0.7)):
    r = random.Random(seed)
    bm = bmesh.new()
    h = r.uniform(0.25, 0.45)
    # stem (thin triangle strip)
    a = bm.verts.new((-0.012, 0, 0)); b = bm.verts.new((0.012, 0, 0)); cc = bm.verts.new((0, 0.02, h))
    bm.faces.new((a, b, cc))
    # 5 petals
    centre = bm.verts.new((0, 0.02, h + 0.01))
    ring = []
    for i in range(10):
        ang = 2 * math.pi * i / 10
        rr = 0.07 if i % 2 == 0 else 0.03
        ring.append(bm.verts.new((math.cos(ang) * rr, 0.02 + math.sin(ang) * rr, h + (0.015 if i % 2 == 0 else 0.0))))
    for i in range(10):
        bm.faces.new((centre, ring[i], ring[(i + 1) % 10]))
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = new_obj(name, me, _kit())
    vc = vcol_layer(me)
    for v in me.vertices:
        if v.co.z < h - 0.005:
            c_ = (0.04, 0.1, 0.015)
        elif (v.co - Vector((0, 0.02, h + 0.01))).length < 0.005:
            c_ = (0.9, 0.55, 0.05)
        else:
            c_ = col
        vc.data[v.index].color = (*c_, 1)
    m = bpy.data.materials.get("M_Flower")
    if m is None:
        m = mat("M_Flower", rough=0.6, vcol="Col", sss=0.2)
        m.use_backface_culling = False
    set_mat(o, m)
    return o


def pebble_kit(n=4):
    import rocks
    out = []
    for i in range(n):
        me = rocks.boulder_mesh(f"SM_Pebble_{i}", seed=500 + i, cuts=(6, 9), squash=(1, 0.8, 0.55))
        o = new_obj(f"SM_Pebble_{i}", me, _kit())
        bv = o.modifiers.new("b", "BEVEL"); bv.width = 0.05; bv.segments = 2; bv.limit_method = 'ANGLE'
        apply_mods(o)
        smooth(o, 30)
        rocks.rock_vcol(o, seed=i + 20)
        set_mat(o, bpy.data.materials["M_Rock"])
        out.append(o)
    return out


def sample_surface(o, n, seed, min_up=0.75, mask=None):
    r = random.Random(seed)
    mw = o.matrix_world
    faces = [(p.center.copy(), p.normal.copy(), p.area) for p in o.data.polygons if p.normal.z > min_up]
    tot = sum(a for _, _, a in faces)
    acc = []
    s = 0
    for f in faces:
        s += f[2]
        acc.append(s)
    import bisect
    out = []
    tries = 0
    while len(out) < n and tries < n * 8:
        tries += 1
        k = bisect.bisect(acc, r.random() * tot)
        k = min(k, len(faces) - 1)
        co, nrm, a = faces[k]
        jitter = Vector((r.uniform(-1, 1), r.uniform(-1, 1), 0)) * math.sqrt(a) * 0.5
        p = mw @ (co + jitter)
        if mask and not mask(p, r):
            continue
        out.append((p, nrm))
    return out


def scatter(kit, pts, c, prefix, smin, smax, seed=0, sink=0.03, ground=None, align=0.5):
    r = random.Random(seed)
    for i, (p, n) in enumerate(pts):
        src = r.choice(kit)
        o = bpy.data.objects.new(f"{prefix}{i:04d}", src.data)
        z = ground(p.x, p.y) if ground else p.z
        if z is None:
            continue
        o.location = (p.x, p.y, z - sink)
        s = r.uniform(smin, smax)
        o.scale = (s, s, s * r.uniform(0.85, 1.2))
        o.rotation_euler = (n.y * -align, n.x * align, r.uniform(0, 2 * math.pi))
        c.objects.link(o)


def seg_dist(p, a, b):
    ab = b - a
    t = clamp((p - a).dot(ab) / max(ab.length_squared, 1e-6))
    return (a + ab * t - p).length


def path_dist(p, pts):
    p2 = Vector((p.x, p.y))
    return min(seg_dist(p2, Vector((a.x, a.y)), Vector((b.x, b.y))) for a, b in zip(pts, pts[1:]))


def paint_path(turf, pts, width=0.9, seed=0):
    vc = vcol_layer(turf.data)
    mw = turf.matrix_world
    for v in turf.data.vertices:
        if v.normal.z < 0.3:
            continue
        p = mw @ v.co
        d = path_dist(p, pts)
        w = width * (0.85 + 0.3 * noise.noise(p * 0.7))
        k = 1 - smoothstep(w * 0.6, w, d)
        if k > 0:
            c0 = vc.data[v.index].color
            t = 0.5 + 0.5 * noise.noise(p * 2.0)
            dirt = lerp((0.11, 0.07, 0.035), (0.2, 0.14, 0.07), t)
            vc.data[v.index].color = (*lerp(c0[:3], dirt, k), 1)
            v.co.z -= 0.06 * k
