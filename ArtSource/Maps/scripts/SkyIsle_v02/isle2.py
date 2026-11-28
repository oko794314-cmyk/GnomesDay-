# Island v2: smooth clay core + boulder-dressed cliffs + overhanging turf cap
import bpy, bmesh, math, random
from mathutils import Vector, noise
from h import *
import island


def make_core(name, R, depth, seed, lobes_n=3, c=None, voxel=0.45):
    c = c or coll("ISLANDS")
    rl = random.Random(seed * 13 + 5)
    lobes = [(0, 0, 0, 1.0, 1.0)]
    for i in range(lobes_n):
        a = rl.uniform(0, 2 * math.pi)
        d = R * rl.uniform(0.5, 0.8)
        lobes.append((d * math.cos(a), d * math.sin(a), rl.uniform(-2.0, 1.4), rl.uniform(0.35, 0.55), rl.uniform(0.35, 0.7)))
    parts = []
    for i, (lx, ly, lz, rs, ds) in enumerate(lobes):
        po = lathe(name + "_l%d" % i, island.island_profile(R * rs, 0.0, depth * ds, seed + i), seg=48, c=c)
        for v in po.data.vertices:
            v.co.x = v.co.x * 1.0 + lx
            v.co.y = v.co.y * 0.86 + ly
            v.co.z += lz
        parts.append(po)
    o = parts[0]
    with bpy.context.temp_override(active_object=o, selected_editable_objects=parts, selected_objects=parts):
        bpy.ops.object.join()
    o.name = name
    o.data.name = name
    remesh(o, voxel)
    sm = o.modifiers.new("cs", "SMOOTH")
    sm.iterations = 10
    sm.factor = 0.8
    apply_mods(o)
    off = Vector((seed * 7.3, seed * 3.1, seed * 5.7))
    for v in o.data.vertices:
        p = v.co
        n = v.normal
        top = smoothstep(0.6, 0.9, n.z)
        q = p * 0.09 + off
        # rolling top terrain, lumpy sides
        p.z += top * (0.8 * fbm(q * 1.2, 3) + 0.2 * fbm(q * 4, 2))
        p += n * (1 - top) * 0.9 * fbm(q * 1.5, 3)
    o.data.update()
    smooth(o, 50)
    return o, off


def make_turf_cap(core, off, cut_z=-0.9, lip=0.55, droop=0.35, thick=0.5):
    bm = bmesh.new()
    bm.from_mesh(core.data)
    geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
    bmesh.ops.bisect_plane(bm, geom=geom, plane_co=(0, 0, cut_z), plane_no=(0, 0, 1), clear_inner=True)
    # keep only faces mostly facing up OR near top (removes lobe walls rising above the cut)
    bm.normal_update()
    kill = [f for f in bm.faces if f.normal.z < 0.25]
    bmesh.ops.delete(bm, geom=kill, context='FACES')
    # keep only the largest connected patch
    comps, seen = [], set()
    for f in bm.faces:
        if f in seen:
            continue
        comp, st = [], [f]
        seen.add(f)
        while st:
            g = st.pop(); comp.append(g)
            for e in g.edges:
                for h2 in e.link_faces:
                    if h2 not in seen:
                        seen.add(h2); st.append(h2)
        comps.append(comp)
    comps.sort(key=len, reverse=True)
    for comp in comps[1:]:
        bmesh.ops.delete(bm, geom=comp, context='FACES')
    loose = [v for v in bm.verts if not v.link_faces]
    bmesh.ops.delete(bm, geom=loose, context='VERTS')
    # dissolve spiky boundary verts (boundary verts with only 1 face)
    for _ in range(3):
        sp = [v for v in bm.verts if v.is_boundary and len(v.link_faces) < 2]
        if not sp: break
        bmesh.ops.delete(bm, geom=sp, context='VERTS')
    bm.verts.ensure_lookup_table()
    # push boundary outward & down to form an overhanging lip
    for _ in range(2):
        bnd = [v for v in bm.verts if v.is_boundary]
        bmesh.ops.smooth_vert(bm, verts=bnd, factor=0.7, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    for v in bm.verts:
        if v.is_boundary:
            nb = Vector((0, 0, 0))
            for e in v.link_edges:
                if e.is_boundary:
                    continue
                nb += (v.co - e.other_vert(v).co)
            hz = Vector((nb.x, nb.y, 0))
            if hz.length > 1e-4:
                hz.normalize()
                w = 0.6 + 0.8 * (noise.noise(v.co * 0.4 + off) * 0.5 + 0.5)
                v.co += hz * lip * w
                v.co.z -= droop * w
    me = bpy.data.meshes.new(core.name + "_Turf")
    bm.to_mesh(me)
    bm.free()
    t = new_obj(core.name + "_Turf", me, core.users_collection[0])
    t.location = core.location
    for v in me.vertices:
        v.co.z += 0.12
    so = t.modifiers.new("sol", "SOLIDIFY")
    so.thickness = thick
    so.offset = 0.0
    so.use_rim = True
    so.use_even_offset = False
    apply_mods(t)
    zmax = max(v.co.z for v in core.data.vertices) + 0.7
    for v in t.data.vertices:
        if v.co.z > zmax:
            v.co.z = zmax
    sub = t.modifiers.new("ss", "SUBSURF")
    sub.levels = 1
    apply_mods(t)
    dec = t.modifiers.new("dec", "DECIMATE")
    dec.ratio = 0.45
    apply_mods(t)
    smooth(t, 70)
    vc = vcol_layer(t.data)
    for v in t.data.vertices:
        q = v.co * 0.12 + off
        n = clamp(noise.noise(q) * 0.8 + 0.5)
        n2 = clamp(noise.noise(q * 5.0) * 0.8 + 0.5)
        c = lerp((0.03, 0.075, 0.01), (0.09, 0.17, 0.02), n)
        c = lerp(c, (0.15, 0.16, 0.035), 0.3 * n2)
        if v.normal.z < 0.35:
            c = lerp(c, (0.035, 0.075, 0.012), 0.7)
        vc.data[v.index].color = (*c, 1)
    m = bpy.data.materials.get("M_Turf")
    if m is None:
        m = mat("M_Turf", rough=0.9, vcol="Col")
        add_bump(m, scale=12.0, strength=0.25, detail=4, dist=0.04)
    else:
        b = m.node_tree.nodes["Principled BSDF"]
        b.inputs["Sheen Weight"].default_value = 0.0
    set_mat(t, m)
    return t


def core_vcol(core, off):
    vc = vcol_layer(core.data)
    for v in core.data.vertices:
        t = clamp(noise.noise(v.co * 0.2 + off) * 0.6 + 0.5)
        c = lerp((0.07, 0.072, 0.075), (0.12, 0.115, 0.105), t)
        vc.data[v.index].color = (*c, 1)
    set_mat(core, bpy.data.materials.get("M_Rock"))


def build_island(name, R, depth, seed, loc, kit, lobes_n=3, boulder_scale=1.0, count=400):
    c = coll("ISLANDS")
    core, off = make_core(name, R, depth, seed, lobes_n=lobes_n, c=c)
    core_vcol(core, off)
    turf = make_turf_cap(core, off)
    rc = coll(name + "_Rocks", c)
    import rocks
    rocks.dress_cliff(core, kit, rc, seed=seed, smin=2.4 * boulder_scale, smax=5.0 * boulder_scale, count=count, min_d=1.5, embed=0.5)
    for o in [core, turf] + list(rc.objects):
        o.location = Vector(o.location) + Vector(loc)
    return core, turf, rc
