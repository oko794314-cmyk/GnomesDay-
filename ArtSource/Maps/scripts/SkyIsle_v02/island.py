# Floating rock island generator: sculpt-style deformation done per-vertex.
import bpy, math, random
from mathutils import Vector, noise
from h import *

ROCK_A = (0.20, 0.19, 0.175)  # warm grey
ROCK_B = (0.105, 0.11, 0.12)  # cool dark grey
ROCK_C = (0.30, 0.26, 0.20)   # sandy light band
MOSS_A = (0.05, 0.11, 0.015)
MOSS_B = (0.12, 0.21, 0.03)
GRASS = (0.10, 0.20, 0.03)


def facet(o, off, cell_xy=0.2, cell_z=0.35, seed=0, strength=1.0):
    """Carved-stone look: every voronoi cell becomes a flat chiselled plane."""
    me = o.data
    rnd = random.Random(seed)
    sc_ = Vector((cell_xy, cell_xy, cell_z))
    acc = {}
    keys = []
    for v in me.vertices:
        p = v.co
        q = Vector((p.x * sc_.x, p.y * sc_.y, p.z * sc_.z)) + off
        d, pts = noise.voronoi(q, distance_metric='DISTANCE')
        k = tuple(round(c, 3) for c in pts[0])
        keys.append(k)
        a = acc.get(k)
        if a is None:
            a = acc[k] = [Vector(), Vector(), 0]
        a[0] += v.normal
        a[1] += p
        a[2] += 1
    planes = {}
    for k, (sn, sp, cnt) in acc.items():
        n = sn.normalized()
        r = random.Random(hash(k) & 0xffffffff)
        n = (n + Vector((r.uniform(-.25, .25), r.uniform(-.25, .25), r.uniform(-.15, .15)))).normalized()
        c = sp / cnt
        planes[k] = (n, n.dot(c) - r.uniform(0.0, 0.25))
    for v, k in zip(me.vertices, keys):
        n, d = planes[k]
        flat = v.normal.z > 0.8
        w = strength * (0.0 if flat else 1.0)
        v.co = v.co - n * ((n.dot(v.co) - d) * w)
    me.update()


def island_profile(R, top_h, depth, seed):
    rnd = random.Random(seed)
    pr = [(0, top_h + 0.25)]
    for t in (0.25, 0.5, 0.75):
        pr.append((R * t, top_h + 0.25 * (1 - t * t)))
    pr += [(R * 0.92, top_h), (R, top_h - 0.5), (R * 1.02, top_h - 1.4)]
    n = 9
    for i in range(1, n + 1):
        t = i / n
        z = top_h - 1.4 - depth * t
        rr = R * (1.0 - t ** 1.35) * (0.92 + 0.12 * rnd.random()) + 0.25
        pr.append((rr, z))
    pr.append((0, top_h - depth - 2.5))
    return pr


def make_island(name, R=12.0, depth=18.0, seed=1, loc=(0, 0, 0), squash=(1.0, 0.85), voxel=0.32,
                dec=0.22, c=None, top_noise=0.7, grass_top=True, lobes_n=3):
    c = c or coll("ISLANDS")
    rl = random.Random(seed * 13 + 5)
    parts = []
    lobes = [(0, 0, 0, 1.0, 1.0)] + [None] * lobes_n
    for i in range(1, lobes_n + 1):
        a = rl.uniform(0, 2 * math.pi)
        d = R * rl.uniform(0.45, 0.75)
        lobes[i] = (d * math.cos(a), d * math.sin(a), rl.uniform(-2.2, 1.6), rl.uniform(0.38, 0.6), rl.uniform(0.4, 0.75))
    for i, (lx, ly, lz, rs, ds) in enumerate(lobes):
        po = lathe(name + "_l%d" % i, island_profile(R * rs, 0.0, depth * ds, seed + i), seg=48, c=c)
        me = po.data
        for v in me.vertices:
            v.co.x = v.co.x * squash[0] + lx
            v.co.y = v.co.y * squash[1] + ly
            v.co.z += lz
        parts.append(po)
    o = parts[0]
    with bpy.context.temp_override(active_object=o, selected_editable_objects=parts, selected_objects=parts):
        bpy.ops.object.join()
    o.name = name
    remesh(o, voxel)
    sm = o.modifiers.new("cs", "CORRECTIVE_SMOOTH")
    sm.iterations = 4
    sm.use_only_smooth = True
    apply_mods(o)
    rnd = random.Random(seed)
    off = Vector((rnd.random() * 100, rnd.random() * 100, rnd.random() * 100))
    band_h = 1.7
    band_j = [rnd.uniform(-0.55, 0.55) for _ in range(200)]
    me = o.data
    info = []
    for v in me.vertices:
        p = v.co.copy()
        z = p.z
        n0 = v.normal
        side = 1.0 - smoothstep(0.45, 0.8, n0.z)          # 0 on flat tops, 1 on cliffs
        horiz = Vector((n0.x, n0.y, 0))
        if horiz.length < 0.15:
            horiz = Vector((p.x, p.y, 0))
        dirr = horiz.normalized()
        q = p * 0.11 + off
        # top terrain: rolling clay hills
        if side < 1.0:
            h = fbm(q * 1.3, 4) * top_noise + 0.25 * fbm(q * 4.0, 2)
            p.z += h * (1 - side)
        # cliffs: strata ledges + vertical columns + cracks
        if side > 0.0:
            bz = z + 0.6 * noise.noise(q * 2.0)
            bi = int(math.floor(-bz / band_h)) % 200
            led = band_j[bi]
            frac = (-bz / band_h) % 1.0
            lip = smoothstep(0.0, 0.18, frac) * 0.35          # rounded lip at top of each band
            col = ridge(Vector((q.x * 2.2, q.y * 2.2, q.z * 0.45)), 3) * 0.9
            ck = cell(Vector((p.x * 0.35, p.y * 0.35, p.z * 0.16)) + off)
            crack = -0.55 * (1 - smoothstep(0.0, 0.12, ck))
            big = fbm(q * 0.7, 3) * 1.4
            dr = (led + lip + col + crack + big) * side
            p += dirr * dr
            # drippy underside points
            if z < -depth * 0.55:
                p.z -= max(0.0, noise.noise(q * 3.0)) * 2.0 * side
            info.append((v.index, ck, frac))
        else:
            info.append((v.index, 1.0, 0.5))
        v.co = p
    me.update()
    facet(o, off, cell_xy=0.22, cell_z=0.38, seed=seed)
    m_ = o.modifiers.new("dp", "DECIMATE")
    m_.decimate_type = 'DISSOLVE'
    m_.angle_limit = math.radians(4)
    apply_mods(o)
    tri = o.modifiers.new("tr", "TRIANGULATE")
    apply_mods(o)
    smooth(o, 32)
    # ---- vertex colours: rock bands, cracks darker, moss & grass on top and over the rim
    me = o.data
    me.calc_loop_triangles()
    vc = vcol_layer(me)
    nrm = [v.normal.copy() for v in me.vertices]
    for v in me.vertices:
        p = v.co
        q = p * 0.11 + off
        up = nrm[v.index].z
        bz = p.z + 0.6 * noise.noise(q * 2.0)
        bi = int(math.floor(-bz / band_h)) % 200
        t = (band_j[bi] + 0.55) / 1.1
        base = lerp(ROCK_B, ROCK_A, t)
        base = lerp(base, ROCK_C, 0.35 * max(0, noise.noise(q * 0.6)))
        n2 = noise.noise(p * 0.9 + off)
        base = lerp(base, (base[0] * 0.75, base[1] * 0.75, base[2] * 0.8), clamp(0.5 + n2))
        # AO-ish darkening downward
        base = lerp(base, (base[0] * 0.55, base[1] * 0.58, base[2] * 0.65), smoothstep(-2, -depth, p.z) * 0.6)
        # moss on upward faces, more near top
        mn = noise.noise(q * 3.0) * 0.5 + 0.5
        moss = smoothstep(0.45, 0.8, up + mn * 0.35) * (0.6 + 0.4 * smoothstep(-depth * 0.5, 0, p.z))
        mc = lerp(MOSS_A, MOSS_B, clamp(noise.noise(q * 1.7) * 0.6 + 0.5))
        if grass_top and p.z > -0.4 and up > 0.6:
            mc = lerp(mc, GRASS, 0.6)
        col = lerp(base, mc, clamp(moss))
        vc.data[v.index].color = (*col, 1)
    o.location = loc
    m = bpy.data.materials.get("M_IslandRock")
    if m is None:
        m = mat("M_IslandRock", rough=0.88, vcol="Col")
        add_bump(m, scale=3.5, strength=0.35, detail=8, dist=0.08)
    set_mat(o, m)
    print(name, "tris", sum(len(p.vertices) - 2 for p in me.polygons))
    if grass_top:
        make_turf(o, off)
    return o


def make_turf(rock, off, min_area=3.0, thick=0.45):
    """Clay 'frosting' turf layer over flat tops, with a soft overhanging lip."""
    import bmesh
    bm = bmesh.new()
    bm.from_mesh(rock.data)
    bm.normal_update()
    kill = [f for f in bm.faces if f.normal.z < 0.62]
    bmesh.ops.delete(bm, geom=kill, context='FACES')
    # drop tiny patches
    bm.faces.ensure_lookup_table()
    seen = set()
    for f in list(bm.faces):
        if f in seen or not f.is_valid:
            continue
        comp, stack = [], [f]
        seen.add(f)
        while stack:
            g = stack.pop()
            comp.append(g)
            for e in g.edges:
                for h2 in e.link_faces:
                    if h2 not in seen:
                        seen.add(h2)
                        stack.append(h2)
        if sum(x.calc_area() for x in comp) < min_area:
            bmesh.ops.delete(bm, geom=comp, context='FACES')
    loose = [v for v in bm.verts if not v.link_faces]
    bmesh.ops.delete(bm, geom=loose, context='VERTS')
    # soften boundary inward a bit and droop
    bnd = [v for v in bm.verts if v.is_boundary]
    for v in bnd:
        v.co.z -= 0.12
    for _ in range(3):
        bmesh.ops.smooth_vert(bm, verts=bnd, factor=0.6, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    me = bpy.data.meshes.new(rock.name + "_Turf")
    bm.to_mesh(me)
    bm.free()
    t = new_obj(rock.name + "_Turf", me, rock.users_collection[0])
    t.location = rock.location
    for v in me.vertices:
        v.co.z += 0.06
    so = t.modifiers.new("sol", "SOLIDIFY")
    so.thickness = thick
    so.offset = 0.15
    so.use_rim = True
    so.use_even_offset = True
    sub = t.modifiers.new("ss", "SUBSURF")
    sub.levels = 1
    sub.render_levels = 1
    apply_mods(t)
    # lumpy clay surface
    for v in t.data.vertices:
        q = v.co * 0.6 + off
        v.co.z += 0.12 * noise.noise(q) + 0.05 * noise.noise(q * 3.1)
    decimate(t, 0.5)
    smooth(t, 60)
    vc = vcol_layer(t.data)
    for v in t.data.vertices:
        q = v.co * 0.15 + off
        n = clamp(noise.noise(q) * 0.7 + 0.5)
        n2 = clamp(noise.noise(q * 4.0) * 0.8 + 0.5)
        c = lerp((0.055, 0.13, 0.018), (0.17, 0.29, 0.035), n)
        c = lerp(c, (0.26, 0.28, 0.06), 0.3 * n2)
        if v.normal.z < 0.3:        # lip side: darker, mossy
            c = lerp(c, (0.04, 0.08, 0.015), 0.6)
        vc.data[v.index].color = (*c, 1)
    m = bpy.data.materials.get("M_Turf")
    if m is None:
        m = mat("M_Turf", rough=0.92, vcol="Col")
        b = m.node_tree.nodes["Principled BSDF"]
        b.inputs["Sheen Weight"].default_value = 0.4
        b.inputs["Sheen Tint"].default_value = (0.7, 0.9, 0.4, 1)
        add_bump(m, scale=14.0, strength=0.3, detail=4, dist=0.04)
    set_mat(t, m)
    print(t.name, "tris", sum(len(p.vertices) - 2 for p in t.data.polygons))
    return t
