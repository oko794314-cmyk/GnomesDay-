# Forest biome kit: ground tile, stream, terrace plateaus, pine kit, warm rock palette
import bpy, bmesh, math, random
from mathutils import Vector, noise
from h import *
import rocks, isle2, island

STREAM = [Vector((p[0], p[1], 0.0)) for p in [(34, 140), (30, 100), (24, 70), (17, 44), (13, 22), (12, 6), (10, -14), (7, -40)]]
PATH = [Vector((p[0], p[1], 0.0)) for p in [(0.5, 1.5), (2.0, 7.0), (1.0, 13.0), (-2.5, 19.0), (-5.0, 25.5)]]


def seg_dist2(p, a, b):
    ab = b - a
    t = clamp((p - a).dot(ab) / max(ab.length_squared, 1e-6))
    return (a + ab * t - p).length, t


def poly_dist(p, pts):
    best = 1e9
    for a, b in zip(pts, pts[1:]):
        d, _ = seg_dist2(p, a, b)
        best = min(best, d)
    return best


def H(x, y):
    """Analytic ground height (also used for placement)."""
    p = Vector((x, y, 0))
    h = 0.9 * fbm(p * 0.035 + Vector((3, 7, 1)), 3) + 0.25 * fbm(p * 0.12, 2)
    h += max(0.0, y) * 0.04            # valley floor rises gently toward the cliffs
    d = poly_dist(Vector((x, y)), [Vector((q.x, q.y)) for q in STREAM])
    h -= 1.4 * (1 - smoothstep(1.2, 4.5, d))          # stream bed
    dc = Vector((x, y)).length
    h = h * smoothstep(3, 9, dc) + (h * 0.3) * (1 - smoothstep(3, 9, dc))   # flatter camp clearing
    return h


def ground(name="FC_Ground", size=(140, 170), center=(5, 40), res=0.9, c=None):
    c = c or coll("FC_TERRAIN")
    nx, ny = int(size[0] / res), int(size[1] / res)
    bm = bmesh.new()
    verts = []
    for j in range(ny + 1):
        row = []
        for i in range(nx + 1):
            x = center[0] - size[0] / 2 + i * res
            y = center[1] - size[1] / 2 + j * res
            row.append(bm.verts.new((x, y, H(x, y))))
        verts.append(row)
    for j in range(ny):
        for i in range(nx):
            bm.faces.new((verts[j][i], verts[j][i + 1], verts[j + 1][i + 1], verts[j + 1][i]))
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = new_obj(name, me, c)
    smooth(o, 80)
    vc = vcol_layer(me)
    s2 = [Vector((q.x, q.y)) for q in STREAM]
    p2 = [Vector((q.x, q.y)) for q in PATH]
    for v in me.vertices:
        x, y = v.co.x, v.co.y
        p = Vector((x, y, 0))
        n = clamp(noise.noise(p * 0.08) * 0.7 + 0.5)
        n2 = clamp(noise.noise(p * 0.4) * 0.8 + 0.5)
        col = lerp((0.05, 0.11, 0.015), (0.16, 0.24, 0.03), n)
        col = lerp(col, (0.24, 0.22, 0.05), 0.3 * n2)            # sun-dried patches
        ds = poly_dist(Vector((x, y)), s2)
        col = lerp(col, (0.07, 0.05, 0.03), (1 - smoothstep(1.5, 3.5, ds)) * 0.85)   # wet bank
        dp = poly_dist(Vector((x, y)), p2)
        dc = Vector((x, y)).length
        dirt = max(1 - smoothstep(0.8, 1.6, dp), 1 - smoothstep(3.0, 5.0, dc))
        col = lerp(col, lerp((0.13, 0.08, 0.04), (0.22, 0.15, 0.08), n2), dirt * 0.9)
        vc.data[v.index].color = (*col, 1)
    m = bpy.data.materials.get("FC_M_Ground")
    if m is None:
        m = mat("FC_M_Ground", rough=0.92, vcol="Col")
        add_bump(m, scale=9.0, strength=0.25, detail=5, dist=0.04)
    set_mat(o, m)
    return o


def stream_water(name="FC_Stream", c=None, width=3.2):
    c = c or coll("FC_TERRAIN")
    import tree as T
    pts = T.catmull(STREAM, 8)
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    rows = []
    acc = 0.0
    for i, p in enumerate(pts):
        a = pts[max(i - 1, 0)]
        b = pts[min(i + 1, len(pts) - 1)]
        d = (b - a)
        d.z = 0
        d.normalize()
        side = Vector((-d.y, d.x, 0))
        if i:
            acc += (pts[i] - pts[i - 1]).length
        row = []
        for k in range(5):
            s = (k / 4 - 0.5) * width
            q = Vector((p.x, p.y, 0)) + side * s
            row.append((bm.verts.new((q.x, q.y, 0)), k / 4, acc / width))
        rows.append(row)
    for i in range(len(rows) - 1):
        for k in range(4):
            vs = (rows[i][k], rows[i][k + 1], rows[i + 1][k + 1], rows[i + 1][k])
            f = bm.faces.new([v[0] for v in vs])
            for lp, v in zip(f.loops, vs):
                lp[uv].uv = (v[1], v[2])
    # water surface follows the bed, sits ~0.75 m below bank level
    for v in bm.verts:
        v.co.z = H(v.co.x, v.co.y) + 0.0
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = new_obj(name, me, c)
    # flatten across width: use centre-line height
    for v in me.vertices:
        p2 = Vector((v.co.x, v.co.y))
        best, bz = 1e9, 0
        for q in pts:
            dd = (Vector((q.x, q.y)) - p2).length
            if dd < best:
                best, bz = dd, H(q.x, q.y)
        v.co.z = bz + 0.55
    smooth(o, 80)
    m = bpy.data.materials.get("FC_M_Stream")
    if m is None:
        m = mat("FC_M_Stream", (0.03, 0.22, 0.22), rough=0.04)
        b = m.node_tree.nodes["Principled BSDF"]
        b.inputs["Transmission Weight"].default_value = 0.0
        nt = m.node_tree
        tc = nt.nodes.new("ShaderNodeTexCoord")
        mp = nt.nodes.new("ShaderNodeMapping")
        mp.inputs["Scale"].default_value = (3.0, 0.4, 1.0)
        nt.links.new(tc.outputs["UV"], mp.inputs["Vector"])
        ns = nt.nodes.new("ShaderNodeTexNoise")
        ns.inputs["Scale"].default_value = 4.0
        nt.links.new(mp.outputs["Vector"], ns.inputs["Vector"])
        bp = nt.nodes.new("ShaderNodeBump")
        bp.inputs["Strength"].default_value = 0.3
        nt.links.new(ns.outputs["Fac"], bp.inputs["Height"])
        nt.links.new(bp.outputs["Normal"], b.inputs["Normal"])
    set_mat(o, m)
    return o


def warm_rock_vcol(o, seed=0):
    vc = vcol_layer(o.data)
    off = Vector((seed * 3.1, seed * 1.7, seed * 2.3))
    for v in o.data.vertices:
        p, n = v.co, v.normal
        t = clamp(noise.noise(p * 0.8 + off) * 0.6 + 0.5)
        base = lerp((0.10, 0.075, 0.07), (0.27, 0.20, 0.16), t)          # warm sandstone
        base = lerp(base, (0.34, 0.26, 0.19), 0.3 * clamp(n.z))
        base = lerp(base, (base[0] * 0.5, base[1] * 0.5, base[2] * 0.58), clamp(-n.z) * 0.7)
        mn = noise.noise(p * 1.7 + off) * 0.5 + 0.5
        moss = smoothstep(0.5, 0.85, n.z + 0.35 * mn) * 0.9
        col = lerp(base, lerp((0.04, 0.09, 0.012), (0.12, 0.19, 0.025), mn), moss)
        vc.data[v.index].color = (*col, 1)


def warm_kit(n=10):
    c = coll("FC_KIT_ROCKS")
    c.hide_render = True
    for o in list(c.objects):
        bpy.data.objects.remove(o)
    m = rocks.rock_material("FC_M_Rock")
    out = []
    for i in range(n):
        sq = [(1.0, 0.8, 0.6), (1.0, 0.9, 0.8), (1.2, 0.7, 0.45), (0.9, 0.85, 1.0), (0.7, 0.6, 1.4)][i % 5]
        me = rocks.boulder_mesh(f"FC_Boulder_{i:02d}", seed=300 + i * 11, squash=sq)
        o = new_obj(f"FC_Boulder_{i:02d}", me, c)
        bv = o.modifiers.new("bev", "BEVEL")
        bv.width = 0.06; bv.segments = 2; bv.limit_method = 'ANGLE'; bv.angle_limit = math.radians(25); bv.harden_normals = True
        apply_mods(o)
        smooth(o, 30)
        warm_rock_vcol(o, seed=i)
        set_mat(o, m)
        o.location = (i * 3.0, -120, 0)
        out.append(o)
    return out


def ridge_lobes(p0, p1, seed, rmin=7, rmax=12, back=10):
    """Lobes for a cliff ridge module running from p0 to p1 (relative coords)."""
    rl = random.Random(seed)
    p0, p1 = Vector(p0), Vector(p1)
    L = (p1 - p0).length
    n = max(2, int(L / 9))
    d = (p1 - p0).normalized()
    nrm = Vector((-d.y, d.x))
    out = []
    for i in range(n + 1):
        q = p0.lerp(p1, i / n) + nrm * rl.uniform(-2.5, 2.5)
        out.append((q.x, q.y, rl.uniform(-1.6, 0.9), rl.uniform(rmin, rmax)))
        if back:
            qb = q + nrm * rl.uniform(back * 0.6, back)
            out.append((qb.x, qb.y, rl.uniform(-0.5, 1.2), rl.uniform(rmin, rmax)))
    return out


def plateau(name, loc, R, h, seed, kit, lobes_n=3, c=None, lobes=None, count=500):
    """Terrace module: flat-topped mesa / ridge whose walls are dressed in boulders; base buried in the ground."""
    c = c or coll("FC_TERRACES")
    rl = random.Random(seed)
    if lobes is None:
        lobes = [(0, 0, 0, 1.0)]
        for i in range(lobes_n):
            a = rl.uniform(0, 2 * math.pi)
            d = R * rl.uniform(0.5, 0.8)
            lobes.append((d * math.cos(a), d * math.sin(a), rl.uniform(-1.5, 0.8), rl.uniform(0.4, 0.6)))
    else:
        lobes = [(x, y, dz, r_ / R) for (x, y, dz, r_) in lobes]
    parts = []
    for i, (lx, ly, lz, rs) in enumerate(lobes):
        Rr = R * rs
        prof = [(0, 0.25), (Rr * 0.5, 0.2), (Rr * 0.85, 0.05), (Rr * 0.97, -0.4), (Rr * 1.0, -1.2)]
        for k in range(1, 6):
            t = k / 5
            prof.append((Rr * (1.0 + 0.12 * t) * rl.uniform(0.95, 1.05), -1.2 - (h + 3) * t))
        prof.append((0, -h - 4.5))
        po = lathe(name + f"_l{i}", prof, seg=48, c=c)
        for v in po.data.vertices:
            v.co.x += lx; v.co.y = v.co.y * 0.9 + ly; v.co.z += lz
        parts.append(po)
    o = parts[0]
    with bpy.context.temp_override(active_object=o, selected_editable_objects=parts, selected_objects=parts):
        bpy.ops.object.join()
    o.name = name
    remesh(o, 0.5)
    sm = o.modifiers.new("s", "SMOOTH"); sm.iterations = 8; sm.factor = 0.8; apply_mods(o)
    off = Vector((seed * 2.7, 1.3, 4.1))
    for v in o.data.vertices:
        p, n = v.co, v.normal
        top = smoothstep(0.6, 0.9, n.z)
        q = p * 0.09 + off
        p.z += top * 0.6 * fbm(q * 1.2, 3)
        p += n * (1 - top) * 0.8 * fbm(q * 1.5, 3)
    o.data.update()
    smooth(o, 50)
    vc = vcol_layer(o.data)
    for v in o.data.vertices:
        t = clamp(noise.noise(v.co * 0.2 + off) * 0.6 + 0.5)
        vc.data[v.index].color = (*lerp((0.08, 0.06, 0.055), (0.16, 0.12, 0.1), t), 1)
    set_mat(o, bpy.data.materials["FC_M_Rock"])
    turf = isle2.make_turf_cap(o, off, cut_z=-0.9)
    turf.name = name + "_Turf"
    rc = coll(name + "_Rocks", c)
    rocks.dress_cliff(o, kit, rc, seed=seed, smin=2.4, smax=5.2, count=count, min_d=1.5, embed=0.5, zmax=-0.7)
    # drop boulders buried under the ground
    for ob in list(rc.objects):
        if ob.location.z + loc[2] < H(ob.location.x + loc[0], ob.location.y + loc[1]) - ob.scale.z * 0.9:
            bpy.data.objects.remove(ob)
    for ob in [o, turf] + list(rc.objects):
        ob.location = Vector(ob.location) + Vector(loc)
    return o, turf


# ---------------- pine kit ----------------
def pine(name, seed=0, H_=16.0, c=None):
    c = c or coll("FC_KIT_TREES")
    r = random.Random(seed)
    import tree as T
    cu = bpy.data.curves.new(name + "_c", 'CURVE')
    cu.dimensions = '3D'; cu.bevel_depth = 1.0; cu.bevel_resolution = 3; cu.use_fill_caps = True
    ctrl = [Vector((0, 0, -0.5)), Vector((r.uniform(-.2, .2), r.uniform(-.2, .2), H_ * 0.35)), Vector((r.uniform(-.3, .3), r.uniform(-.3, .3), H_ * 0.7)), Vector((0, 0, H_))]
    T.tube(cu, ctrl, 0.55, 0.08, n=5)
    # root flare
    for k in range(5):
        a = 2 * math.pi * k / 5 + r.uniform(-.3, .3)
        T.tube(cu, [Vector((0, 0, 0.8)), Vector((math.cos(a) * 0.9, math.sin(a) * 0.9, 0.1)), Vector((math.cos(a) * 1.6, math.sin(a) * 1.6, -0.4))], 0.35, 0.08, n=3)
    o = new_obj(name + "_tmp", cu, c)
    bpy.context.view_layer.update()
    me = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(o); bpy.data.curves.remove(cu)
    trunk = new_obj(name, me, c)
    remesh(trunk, 0.08)
    decimate(trunk, 0.12)
    smooth(trunk, 60)
    T.bark_vcol(trunk, Vector((seed, 1, 2)))
    set_mat(trunk, T.bark_material())
    # foliage tiers: droopy skirts, stacked
    tiers = r.randint(9, 11)
    skirts = []
    for t in range(tiers):
        f = t / (tiers - 1)
        z0 = H_ * (0.22 + 0.74 * f)
        R = ((1 - f) ** 0.9 * H_ * 0.25 + 0.6) * r.uniform(0.82, 1.15)
        prof = [(0, z0 + R * 0.55), (R * 0.35, z0 + R * 0.35), (R * 0.75, z0 + R * 0.05), (R * 1.0, z0 - R * 0.25), (R * 0.9, z0 - R * 0.38), (R * 0.4, z0 - R * 0.15), (0, z0 - R * 0.1)]
        sk = lathe(name + f"_t{t}", prof, seg=10, c=c)
        for v in sk.data.vertices:
            a = math.atan2(v.co.y, v.co.x)
            rr = Vector((v.co.x, v.co.y, 0)).length
            # scalloped edge: branch tips
            lobe = (0.5 + 0.5 * math.cos(a * r.choice((5, 6, 7)) + t * 1.3)) * (0.7 + 0.3 * math.cos(a * 2 + t))
            v.co.x *= 1 + 0.18 * lobe * (rr / (R + 1e-3))
            v.co.y *= 1 + 0.18 * lobe * (rr / (R + 1e-3))
            v.co.z -= 0.45 * R * lobe * (rr / (R + 1e-3)) ** 2
        sk.rotation_euler = (r.uniform(-.12, .12), r.uniform(-.12, .12), r.uniform(0, 6.28))
        sk.location = (r.uniform(-.25, .25), r.uniform(-.25, .25), 0)
        skirts.append(sk)
    fo = skirts[0]
    with bpy.context.temp_override(active_object=fo, selected_editable_objects=skirts, selected_objects=skirts):
        bpy.ops.object.join()
    remesh(fo, 0.12)
    off = Vector((seed * 1.9, 0.7, 3.3))
    for v in fo.data.vertices:
        d, _ = noise.voronoi(v.co * 0.9 + off, distance_metric='DISTANCE')
        v.co += v.normal * ((1 - smoothstep(0, 0.9, d[0])) * 0.3 + 0.12 * noise.noise(v.co * 0.6 + off))
    fo.data.update()
    decimate(fo, 0.06)
    smooth(fo, 70)
    vc = vcol_layer(fo.data)
    for v in fo.data.vertices:
        p, n = v.co, v.normal
        lit = clamp(0.5 + 0.5 * n.z) * 0.6 + clamp(p.z / H_) * 0.25 + 0.15 * clamp(noise.noise(p * 0.5 + off) + 0.5)
        col = lerp((0.006, 0.03, 0.02), (0.04, 0.12, 0.05), lit)
        col = lerp(col, (0.12, 0.17, 0.05), smoothstep(0.75, 1.0, lit) * 0.5)
        vc.data[v.index].color = (*col, 1)
    m = bpy.data.materials.get("FC_M_PineNeedles")
    if m is None:
        m = mat("FC_M_PineNeedles", rough=0.8, vcol="Col", sss=0.08)
        add_bump(m, scale=8.0, strength=0.5, dist=0.08, voronoi=True)
    set_mat(fo, m)
    with bpy.context.temp_override(active_object=trunk, selected_editable_objects=[trunk, fo], selected_objects=[trunk, fo]):
        bpy.ops.object.join()
    trunk.name = name
    print(name, "tris", sum(len(p.vertices) - 2 for p in trunk.data.polygons))
    return trunk
