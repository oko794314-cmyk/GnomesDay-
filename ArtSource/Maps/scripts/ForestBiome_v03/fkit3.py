# Forest biome v03 detail kit: cozy props, landmarks and dungeon pieces. Every builder returns ONE mesh object
# (materials per part, vertex colours "Col") placed at the origin in collection FB_KIT, ready to be instanced.
import bpy, bmesh, math, random
from mathutils import Vector, Matrix, Euler, noise
from h import *
import tree as T


def KIT():
    c = coll("FB_KIT")
    c.hide_render = True
    return c


def vm(name, rough=0.7, sss=0.0, metal=0.0, emit=None, emit_str=0.0):
    m = bpy.data.materials.get(name)
    if m:
        return m
    m = mat(name, (1, 1, 1), rough=rough, vcol="Col", sss=sss, metal=metal, emit=emit, emit_str=emit_str)
    return m


def paint(o, fn):
    vc = vcol_layer(o.data)
    for v in o.data.vertices:
        vc.data[v.index].color = (*fn(v.co, v.normal), 1)


def solid(col, var=0.12, sc=3.0, seed=0):
    def f(p, n):
        t = 1 + var * noise.noise(p * sc + Vector((seed, 0, 0)))
        return (col[0] * t, col[1] * t, col[2] * t)
    return f


def join(name, parts):
    parts = [p for p in parts if p]
    bpy.context.view_layer.update()
    with bpy.context.temp_override(active_object=parts[0], selected_editable_objects=parts, selected_objects=parts):
        bpy.ops.object.join()
    o = parts[0]
    o.name = name
    o.data.name = name
    o.data["gd_kit"] = 1
    # move transform into the mesh, origin stays where the builder put it
    o.data.transform(o.matrix_world)
    o.matrix_world = Matrix()
    return o


def box(name, size, loc=(0, 0, 0), bevel=0.03, rot=(0, 0, 0), seg=2, clay=True):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=size, verts=bm.verts)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = new_obj(name, me, KIT())
    if bevel:
        b = o.modifiers.new("b", "BEVEL"); b.width = bevel; b.segments = seg
        apply_mods(o)
    if clay:
        # soft clay volume with enough vertices to carry painted grain / mortar / bands
        vs = max(0.02, min(size) * 0.18, max(size) / 70)
        remesh(o, vs)
        sm = o.modifiers.new("s", "SMOOTH"); sm.iterations = 2; sm.factor = 0.5
        apply_mods(o)
        for v in o.data.vertices:
            v.co += v.normal * vs * 0.35 * noise.noise(v.co * (1.2 / vs))
    o.location = loc
    o.rotation_euler = rot
    smooth(o, 35)
    return o


def tube(name, pts, r0, r1, n=4, res=3):
    cu = bpy.data.curves.new(name, 'CURVE')
    cu.dimensions = '3D'; cu.bevel_depth = 1.0; cu.bevel_resolution = res; cu.use_fill_caps = True
    T.tube(cu, [Vector(p) for p in pts], r0, r1, n=n)
    o = new_obj(name + "_c", cu, KIT())
    bpy.context.view_layer.update()
    me = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(o)
    bpy.data.curves.remove(cu)
    ob = new_obj(name, me, KIT())
    smooth(ob, 60)
    return ob


def lathe_o(name, prof, seg=24):
    o = lathe(name, prof, seg=seg, c=KIT())
    smooth(o, 45)
    return o


WOOD = (0.30, 0.18, 0.09)
DARKWOOD = (0.16, 0.09, 0.045)
STONE = (0.30, 0.29, 0.26)
MOSS = (0.10, 0.19, 0.03)


def wood_paint(base=WOOD, seed=0):
    def f(p, n):
        g = 0.75 + 0.25 * (0.5 + 0.5 * math.sin(p.x * 23 + 3 * noise.noise(p * 4 + Vector((seed, 0, 0)))))
        return (base[0] * g, base[1] * g, base[2] * g)
    return f


def stone_paint(seed=0, moss=0.6):
    def f(p, n):
        t = clamp(noise.noise(p * 2.5 + Vector((seed, 1, 2))) * 0.6 + 0.5)
        c = lerp((0.17, 0.16, 0.15), (0.36, 0.34, 0.30), t)
        mn = noise.noise(p * 2 + Vector((0, seed, 0))) * 0.5 + 0.5
        return lerp(c, MOSS, smoothstep(0.5, 0.9, n.z + 0.4 * mn) * moss)
    return f


# ---------------------------------------------------------------- cozy props
def fallen_log(name="FB_SM_FallenLog", L=4.5, R=0.45, seed=1):
    r = random.Random(seed)
    o = tube(name + "_bark", [(-L / 2, 0, R), (-L / 6, 0.1, R * 1.05), (L / 6, -0.1, R * 0.98), (L / 2, 0, R * 0.9)], R, R * 0.85, n=5, res=4)
    remesh(o, 0.06)
    for v in o.data.vertices:
        a = math.atan2(v.co.z - R, v.co.y)
        v.co += v.normal * 0.025 * (1 - abs(math.sin(a * 10 + v.co.x * 0.7)))
        if abs(v.co.x) > L / 2 - 0.05:                     # hollow ends: push the cap inward
            rr = Vector((0, v.co.y, v.co.z - R)).length
            if rr < R * 0.7:
                v.co.x -= math.copysign(0.25 * (1 - rr / (R * 0.7)), v.co.x)
    o.data.update()
    decimate(o, 0.35)
    smooth(o, 50)

    def f(p, n):
        rr = Vector((0, p.y, p.z - R)).length
        if abs(p.x) > L / 2 - 0.3 and rr < R * 0.8:
            ring = 0.5 + 0.5 * math.sin(rr * 40)
            return lerp((0.25, 0.14, 0.06), (0.42, 0.28, 0.14), ring)
        c = wood_paint((0.20, 0.12, 0.06), seed)(p, n)
        mn = noise.noise(p * 1.5) * 0.5 + 0.5
        return lerp(c, MOSS, smoothstep(0.35, 0.85, n.z + 0.4 * mn))
    paint(o, f)
    set_mat(o, vm("FB_M_Bark", 0.85))
    parts = [o]
    import props
    for k in range(3):        # little mushrooms on top
        for p in props.mushroom(f"{name}_m{k}", KIT(), h=0.28, capR=0.13 + 0.03 * k, seed=seed * 7 + k, cap_col=(0.55, 0.32, 0.12)):
            p.location = (r.uniform(-L / 3, L / 3), r.uniform(-0.15, 0.15), 2 * R - 0.05)
            parts.append(p)
    return join(name, parts)


def signpost(name="FB_SM_Signpost", seed=2):
    post = tube(name + "_p", [(0, 0, -0.3), (0.02, 0.01, 1.2), (0, 0, 2.3)], 0.07, 0.06, n=3)
    paint(post, wood_paint(DARKWOOD))
    set_mat(post, vm("FB_M_Wood", 0.8))
    parts = [post]
    for i, (z, a, L) in enumerate(((1.95, 0.3, 0.9), (1.6, 2.6, 0.8), (1.25, -0.9, 0.7))):
        bm = bmesh.new()
        pts = [(0, -0.09), (L - 0.15, -0.09), (L, 0), (L - 0.15, 0.09), (0, 0.09)]
        vs = [bm.verts.new((x, 0, y)) for x, y in pts]
        f = bm.faces.new(vs)
        ex = bmesh.ops.extrude_face_region(bm, geom=[f])
        for v in [e for e in ex['geom'] if isinstance(e, bmesh.types.BMVert)]:
            v.co.y += 0.035
        me = bpy.data.meshes.new(name + f"_a{i}")
        bm.to_mesh(me); bm.free()
        b = new_obj(name + f"_a{i}", me, KIT())
        bv = b.modifiers.new("b", "BEVEL"); bv.width = 0.012; bv.segments = 2
        apply_mods(b)
        paint(b, lambda p, n: (0.55, 0.40, 0.22) if abs(n.y) > 0.9 and 0.12 < p.x < L - 0.3 and abs(p.z) < 0.035 else (0.36, 0.22, 0.11))
        set_mat(b, vm("FB_M_Wood", 0.8))
        b.location = (0, 0, z)
        b.rotation_euler = (0, 0, a)
        parts.append(b)
    return join(name, parts)


def beehive(name="FB_SM_Beehive"):
    prof = [(0, 0.95)]
    for i in range(1, 9):
        t = i / 8
        prof.append((0.42 * math.sin(math.pi * 0.5 * t) ** 0.7, 0.95 - 0.8 * t))
    prof += [(0.43, 0.12), (0, 0.12)]
    o = lathe_o(name + "_skep", prof, seg=28)
    for v in o.data.vertices:                     # coiled straw ridges
        rr = Vector((v.co.x, v.co.y, 0))
        if rr.length > 0.05:
            v.co += rr.normalized() * 0.02 * abs(math.sin(v.co.z * 45))
    o.data.update()
    paint(o, lambda p, n: lerp((0.55, 0.38, 0.14), (0.75, 0.56, 0.22), 0.5 + 0.5 * math.sin(p.z * 45)) if not (abs(math.atan2(p.y, p.x)) < 0.25 and 0.15 < p.z < 0.3) else (0.05, 0.03, 0.02))
    set_mat(o, vm("FB_M_Straw", 0.9))
    stand = box(name + "_stand", (0.9, 0.9, 0.08), (0, 0, 0.08))
    paint(stand, wood_paint())
    set_mat(stand, vm("FB_M_Wood", 0.8))
    legs = []
    for x in (-0.35, 0.35):
        for y in (-0.35, 0.35):
            l = box(name + "_leg", (0.08, 0.08, 0.5), (x, y, -0.2))
            paint(l, wood_paint(DARKWOOD)); set_mat(l, vm("FB_M_Wood", 0.8)); legs.append(l)
    o.location = (0, 0, 0.0)
    for p in [o]:
        p.location.z += 0.12
    allp = [stand] + legs + [o]
    for p in allp:
        p.location.z += 0.45
    return join(name, allp)


def birdhouse(name="FB_SM_Birdhouse"):
    pole = tube(name + "_pole", [(0, 0, -0.4), (0.03, 0, 1.2), (0, 0, 2.2)], 0.05, 0.045, n=3)
    paint(pole, wood_paint(DARKWOOD)); set_mat(pole, vm("FB_M_Wood", 0.8))
    body = box(name + "_body", (0.32, 0.32, 0.38), (0, 0, 2.38))
    paint(body, lambda p, n: (0.05, 0.03, 0.02) if n.x < -0.9 and (Vector((p.y, p.z - 2.42)).length < 0.06) else (0.62, 0.45, 0.28))
    set_mat(body, vm("FB_M_Wood", 0.8))
    roof = []
    for s in (-1, 1):
        rf = box(name + "_roof", (0.46, 0.25, 0.03), (0, s * 0.1, 2.63), rot=(s * math.radians(38), 0, 0))
        paint(rf, solid((0.45, 0.12, 0.06))); set_mat(rf, vm("FB_M_Roof", 0.7)); roof.append(rf)
    return join(name, [pole, body] + roof)


def well(name="FB_SM_Well"):
    ring = lathe_o(name + "_ring", [(0.75, 0.0), (0.95, 0.0), (0.98, 0.85), (0.92, 0.9), (0.72, 0.9), (0.72, 0.2), (0.0, 0.2)], seg=32)
    remesh(ring, 0.04)
    for v in ring.data.vertices:
        d, _ = noise.voronoi(Vector((math.atan2(v.co.y, v.co.x) * 2.2, v.co.z * 3.5, 0)), distance_metric='DISTANCE')
        rr = Vector((v.co.x, v.co.y, 0))
        if rr.length > 0.8 and 0.02 < v.co.z < 0.86:
            v.co += rr.normalized() * 0.035 * smoothstep(0, 0.15, d[1] - d[0])
    ring.data.update(); decimate(ring, 0.3); smooth(ring, 40)
    paint(ring, stone_paint(4, 0.5)); set_mat(ring, vm("FB_M_Stone", 0.85))
    water = lathe_o(name + "_water", [(0, 0.55), (0.73, 0.55), (0.73, 0.5), (0, 0.5)], seg=24)
    paint(water, solid((0.03, 0.12, 0.14))); set_mat(water, vm("FB_M_WaterDark", 0.05))
    parts = [ring, water]
    for s in (-1, 1):
        pst = box(name + "_post", (0.12, 0.12, 1.9), (s * 0.85, 0, 1.4))
        paint(pst, wood_paint(DARKWOOD)); set_mat(pst, vm("FB_M_Wood", 0.8)); parts.append(pst)
    axle = tube(name + "_axle", [(-0.9, 0, 2.05), (0.9, 0, 2.05)], 0.05, 0.05, n=2)
    paint(axle, wood_paint()); set_mat(axle, vm("FB_M_Wood", 0.8)); parts.append(axle)
    for s in (-1, 1):
        rf = box(name + "_roof", (2.2, 0.85, 0.05), (0, s * 0.34, 2.62), rot=(s * math.radians(35), 0, 0))
        paint(rf, lambda p, n: lerp((0.35, 0.10, 0.05), (0.52, 0.18, 0.08), 0.5 + 0.5 * math.sin(p.y * 30)))
        set_mat(rf, vm("FB_M_Roof", 0.7)); parts.append(rf)
    rope = tube(name + "_rope", [(0.1, 0, 2.0), (0.1, 0, 1.2)], 0.015, 0.015, n=2)
    paint(rope, solid((0.45, 0.33, 0.18))); set_mat(rope, vm("FB_M_Rope", 0.9)); parts.append(rope)
    bucket = lathe_o(name + "_bucket", [(0, 0.0), (0.14, 0.0), (0.17, 0.25), (0.15, 0.25), (0.12, 0.03), (0, 0.03)], seg=16)
    paint(bucket, wood_paint((0.35, 0.2, 0.1))); set_mat(bucket, vm("FB_M_Wood", 0.8))
    bucket.location = (0.1, 0, 0.95); parts.append(bucket)
    return join(name, parts)


def cart(name="FB_SM_Cart"):
    parts = []
    bed = box(name + "_bed", (1.7, 1.1, 0.08), (0, 0, 0.75))
    parts.append(bed)
    for s in (-1, 1):
        parts.append(box(name + "_side", (1.7, 0.06, 0.35), (0, s * 0.55, 0.95)))
        parts.append(box(name + "_end", (0.06, 1.1, 0.35), (s * 0.85, 0, 0.95)))
    for p in parts:
        paint(p, wood_paint()); set_mat(p, vm("FB_M_Wood", 0.8))
    for s in (-1, 1):
        w = lathe_o(name + "_wheel", [(0, 0.06), (0.15, 0.06), (0.15, 0.04), (0.42, 0.04), (0.46, 0.05), (0.46, -0.05), (0.42, -0.04), (0.15, -0.04), (0.15, -0.06), (0, -0.06)], seg=24)
        for v in w.data.vertices:
            a = math.atan2(v.co.y, v.co.x)
            rr = Vector((v.co.x, v.co.y)).length
            if 0.16 < rr < 0.4 and abs(math.sin(a * 4)) > 0.25:   # spokes: thin the web between them
                v.co.z *= 0.25
        paint(w, lambda p, n: (0.12, 0.08, 0.05) if Vector((p.x, p.y)).length > 0.43 else (0.33, 0.2, 0.1))
        set_mat(w, vm("FB_M_Wood", 0.8))
        w.rotation_euler = (math.pi / 2, 0, 0)
        w.location = (0, s * 0.65, 0.46)
        parts.append(w)
    for s in (-1, 1):
        sh = tube(name + "_shaft", [(0.85, s * 0.35, 0.8), (1.6, s * 0.38, 0.55), (2.3, s * 0.4, 0.3)], 0.04, 0.035, n=3)
        paint(sh, wood_paint(DARKWOOD)); set_mat(sh, vm("FB_M_Wood", 0.8)); parts.append(sh)
    for k, (x, y) in enumerate(((-0.4, -0.2), (0.3, 0.15), (-0.05, 0.25))):     # pumpkins in the bed
        pk = pumpkin_mesh(name + f"_pk{k}", R=0.22, seed=k)
        pk.location = (x, y, 0.79)
        parts.append(pk)
    return join(name, parts)


def pumpkin_mesh(name, R=0.35, seed=0):
    o = lathe_o(name, [(0, R * 1.1)] + [(R * math.sin(math.pi * t) * 1.1, R * 1.1 * (1 - t) * 0.95 + 0.02) for t in (0.15, 0.3, 0.5, 0.7, 0.85)] + [(R * 0.25, 0.0), (0, 0.0)], seg=32)
    for v in o.data.vertices:
        a = math.atan2(v.co.y, v.co.x)
        rr = Vector((v.co.x, v.co.y, 0))
        if rr.length > 0.02:
            v.co += rr.normalized() * -0.06 * R * (1 - abs(math.cos(a * 4)) ** 0.4)
    o.data.update()
    rnd = random.Random(seed)
    base = rnd.choice([(0.85, 0.32, 0.04), (0.75, 0.45, 0.08), (0.9, 0.55, 0.12)])
    paint(o, lambda p, n: lerp(base, (base[0] * 0.6, base[1] * 0.5, base[2] * 0.4), (1 - abs(math.cos(math.atan2(p.y, p.x) * 4))) * 0.5))
    set_mat(o, vm("FB_M_Pumpkin", 0.45, sss=0.1))
    st = tube(name + "_stem", [(0, 0, R * 1.0), (0.02, 0.01, R * 1.25), (0.06, 0, R * 1.32)], 0.035, 0.02, n=3)
    paint(st, solid((0.18, 0.22, 0.06))); set_mat(st, vm("FB_M_Pumpkin", 0.45))
    return join(name, [o, st])


def haybale(name="FB_SM_Haybale"):
    o = box(name, (1.1, 0.7, 0.6), (0, 0, 0.3), bevel=0.14, seg=4)
    for v in o.data.vertices:
        v.co += v.normal * 0.02 * noise.noise(v.co * 9)
    o.data.update()
    paint(o, lambda p, n: (0.42, 0.28, 0.08) if abs(abs(p.x) - 0.25) < 0.025 else lerp((0.72, 0.58, 0.25), (0.85, 0.72, 0.35), clamp(noise.noise(p * 15) + 0.5)))
    set_mat(o, vm("FB_M_Straw", 0.95))
    return join(name, [o])


def bench(name="FB_SM_Bench"):
    seat = tube(name + "_seat", [(-0.9, 0, 0.45), (0.9, 0, 0.45)], 0.16, 0.15, n=2, res=4)
    for v in seat.data.vertices:
        if v.co.z > 0.45:
            v.co.z = 0.45 + (v.co.z - 0.45) * 0.25         # flattened top
    paint(seat, wood_paint()); set_mat(seat, vm("FB_M_Wood", 0.8))
    legs = []
    for x in (-0.65, 0.65):
        l = tube(name + "_leg", [(x, 0, 0.0), (x, 0, 0.4)], 0.1, 0.09, n=2)
        paint(l, wood_paint(DARKWOOD)); set_mat(l, vm("FB_M_Wood", 0.8)); legs.append(l)
    return join(name, [seat] + legs)


def standing_stone(name="FB_SM_StandingStone", seed=3):
    import rocks
    me = rocks.boulder_mesh(name, seed=seed, cuts=(9, 13), squash=(0.55, 0.45, 1.9))
    o = new_obj(name, me, KIT())
    bv = o.modifiers.new("b", "BEVEL"); bv.width = 0.05; bv.segments = 2; bv.limit_method = 'ANGLE'
    apply_mods(o)
    for v in o.data.vertices:
        v.co.z += 1.3
    smooth(o, 30)

    def f(p, n):
        c = stone_paint(seed, 0.7)(p, n)
        # carved glowing rune band
        if 1.2 < p.z < 1.9 and abs(n.z) < 0.4 and abs(math.sin(p.z * 18 + math.atan2(p.y, p.x) * 3)) > 0.92:
            return (0.25, 0.75, 0.9)
        return c
    paint(o, f)
    set_mat(o, vm("FB_M_Stone", 0.85))
    return join(name, [o])


def crystal_cluster(name="FB_SM_Crystals", seed=0, col=(0.55, 0.25, 0.95)):
    r = random.Random(seed)
    bm = bmesh.new()
    for k in range(r.randint(6, 10)):
        h = r.uniform(0.5, 1.6) * (1.4 if k == 0 else 1)
        rad = r.uniform(0.08, 0.18) * (1.4 if k == 0 else 1)
        tilt = Euler((r.uniform(-0.6, 0.6), r.uniform(-0.6, 0.6), r.uniform(0, 6))) if k else Euler((0, 0, 0))
        g = bmesh.ops.create_cone(bm, cap_ends=True, segments=6, radius1=rad, radius2=rad, depth=h)
        top = [v for v in g['verts'] if v.co.z > 0]
        for v in top:                      # pointed tip
            v.co.z -= 0.0
        tip = bm.verts.new((0, 0, h / 2 + rad * 1.8))
        topf = [f for f in bm.faces if all(v in top for v in f.verts) and len(f.verts) == 6]
        for f in topf:
            bmesh.ops.delete(bm, geom=[f], context='FACES_ONLY')
        ring = sorted(top, key=lambda v: math.atan2(v.co.y, v.co.x))
        for i in range(6):
            bm.faces.new((ring[i], ring[(i + 1) % 6], tip))
        M = tilt.to_matrix().to_4x4() @ Matrix.Translation((0, 0, h / 2))
        bmesh.ops.transform(bm, matrix=Matrix.Translation((r.uniform(-.25, .25), r.uniform(-.25, .25), 0)) @ M, verts=list(g['verts']) + [tip])
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me); bm.free()
    o = new_obj(name, me, KIT())
    bmesh_ok = True
    for p in o.data.polygons:
        p.use_smooth = False
    paint(o, lambda p, n: lerp((col[0] * 0.5, col[1] * 0.5, col[2] * 0.6), (min(1, col[0] * 1.4), min(1, col[1] * 1.4), min(1, col[2] * 1.2)), clamp(p.z / 1.8)))
    set_mat(o, vm("FB_M_CrystalGlow", 0.15, sss=0.3, emit=col, emit_str=2.5))
    return join(name, [o])


def lantern_string_kit(name="FB_SM_PaperLantern"):
    """Small round paper lantern (glowing) used along strings between trees/houses."""
    o = lathe_o(name, [(0, 0.18), (0.05, 0.18), (0.14, 0.12), (0.16, 0.0), (0.14, -0.12), (0.05, -0.18), (0, -0.18)], seg=14)
    for v in o.data.vertices:
        a = math.atan2(v.co.y, v.co.x)
        rr = Vector((v.co.x, v.co.y, 0))
        if rr.length > 0.03:
            v.co += rr.normalized() * 0.01 * abs(math.sin(a * 6))
    o.data.update()
    rnd = random.Random(len(name))
    paint(o, lambda p, n: (1.0, 0.62, 0.25))
    set_mat(o, vm("FB_M_LanternGlow", 0.5, sss=0.3, emit=(1.0, 0.55, 0.2), emit_str=4.0))
    return join(name, [o])


def mush_cluster(name="FB_SM_MushCluster", seed=0, glow=False):
    import props
    r = random.Random(seed)
    parts = []
    for k in range(r.randint(3, 6)):
        s = r.uniform(0.15, 0.45)
        for p in props.mushroom(f"{name}_{k}", KIT(), h=s, capR=s * 0.6, seed=seed * 13 + k, cap_col=(0.12, 0.45, 0.85) if glow else (0.6, 0.12, 0.06)):
            p.location = (r.uniform(-.3, .3), r.uniform(-.3, .3), 0)
            parts.append(p)
    o = join(name, parts)
    if glow:
        o.data.materials.clear()
        o.data.materials.append(vm("FB_M_MushGlow", 0.4, sss=0.2, emit=(0.2, 0.6, 1.0), emit_str=1.5))
    decimate(o, 0.25)
    return o


def giant_mushroom(name="FB_SM_GiantMushroom", seed=0, glow=True):
    import props
    parts = props.mushroom(name + "_t", KIT(), h=4.2, capR=3.0, seed=seed, cap_col=(0.35, 0.18, 0.55) if glow else (0.6, 0.1, 0.05))
    o = join(name, parts)
    decimate(o, 0.3)
    if glow:
        vc = vcol_layer(o.data)
        for v in o.data.vertices:
            if v.normal.z < -0.3 and v.co.z > 3.5:       # glowing gills
                vc.data[v.index].color = (0.4, 0.85, 1.0, 1)
        o.data.materials.append(vm("FB_M_MushGlow", 0.4, sss=0.2, emit=(0.2, 0.6, 1.0), emit_str=1.5))
        for p in o.data.polygons:
            if p.normal.z < -0.3 and p.center.z > 3.5:
                p.material_index = len(o.data.materials) - 1
    return o


# ---------------------------------------------------------------- dungeon pieces
def dungeon_kit():
    out = {}
    # floor tile 4x4 with flagstones
    t = box("FB_SM_DFloor", (4, 4, 0.3), (0, 0, -0.15), bevel=0.02, clay=False)
    bm = bmesh.new(); bm.from_mesh(t.data)
    bmesh.ops.subdivide_edges(bm, edges=[e for e in bm.edges if abs((e.verts[0].co - e.verts[1].co).z) < 0.01], cuts=7, use_grid_fill=True)
    bm.to_mesh(t.data); bm.free()
    for v in t.data.vertices:
        if v.co.z > 0:
            d, _ = noise.voronoi(Vector((v.co.x * 1.3, v.co.y * 1.3, 0)), distance_metric='DISTANCE')
            v.co.z -= 0.04 * (1 - smoothstep(0, 0.12, d[1] - d[0]))
    t.data.update()
    paint(t, stone_paint(1, 0.25)); set_mat(t, vm("FB_M_Stone", 0.85))
    out["floor"] = join("FB_SM_DFloor", [t])
    # wall segment 4 wide x 5 high, block courses
    w = box("FB_SM_DWall", (4, 0.8, 5), (0, 0, 2.5), bevel=0.02, clay=False)
    bm = bmesh.new(); bm.from_mesh(w.data)
    bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=8, use_grid_fill=True)
    bm.to_mesh(w.data); bm.free()
    for v in w.data.vertices:
        row = int(v.co.z / 0.5)
        x = v.co.x + (0.35 if row % 2 else 0)
        dx = abs((x / 0.9) % 1.0 - 0.5); dz = abs((v.co.z / 0.5) % 1.0 - 0.5)
        mortar = max(1 - smoothstep(0.42, 0.5, dx) * 0, 0)
        if abs(v.co.y) > 0.3:
            v.co.y -= math.copysign(0.04 * (smoothstep(0.38, 0.5, dx) + smoothstep(0.38, 0.5, dz)), v.co.y)
    w.data.update()
    paint(w, stone_paint(2, 0.3)); set_mat(w, vm("FB_M_Stone", 0.85))
    out["wall"] = join("FB_SM_DWall", [w])
    # ceiling slab
    c = box("FB_SM_DCeil", (4, 4, 0.5), (0, 0, 0.25), bevel=0.02, clay=False)
    paint(c, stone_paint(3, 0.0)); set_mat(c, vm("FB_M_Stone", 0.85))
    out["ceil"] = join("FB_SM_DCeil", [c])
    # pillar
    p = lathe_o("FB_SM_DPillar", [(0, 5), (0.5, 5), (0.55, 4.75), (0.42, 4.6), (0.38, 0.4), (0.5, 0.25), (0.55, 0.0), (0, 0)], seg=16)
    paint(p, stone_paint(4, 0.4)); set_mat(p, vm("FB_M_Stone", 0.85))
    out["pillar"] = join("FB_SM_DPillar", [p])
    # torch sconce with flame (flame material glows)
    br = tube("FB_SM_DTorch_b", [(0, 0, 0), (0.25, 0, 0.1), (0.3, 0, 0.35)], 0.04, 0.03, n=3)
    paint(br, solid((0.08, 0.07, 0.06))); set_mat(br, vm("FB_M_Iron", 0.5, metal=0.8))
    cup = lathe_o("FB_SM_DTorch_c", [(0, 0.5), (0.1, 0.5), (0.07, 0.35), (0, 0.33)], seg=10)
    cup.location = (0.3, 0, 0); paint(cup, solid((0.08, 0.07, 0.06))); set_mat(cup, vm("FB_M_Iron", 0.5, metal=0.8))
    fl = lathe_o("FB_SM_DTorch_f", [(0, 0.95), (0.05, 0.8), (0.09, 0.62), (0.07, 0.5), (0, 0.5)], seg=10)
    fl.location = (0.3, 0, 0); paint(fl, lambda q, n: (1.0, 0.55, 0.15)); set_mat(fl, vm("FB_M_Flame", 0.5, emit=(1.0, 0.45, 0.1), emit_str=6))
    out["torch"] = join("FB_SM_DTorch", [br, cup, fl])
    # door slab (puzzle door), 3 wide x 3.4 high, iron-banded wood
    d = box("FB_SM_DDoor", (3.0, 0.3, 3.4), (0, 0, 1.7), bevel=0.04)
    paint(d, lambda q, n: (0.09, 0.08, 0.07) if abs(q.z - 0.6) < 0.08 or abs(q.z - 2.8) < 0.08 else wood_paint((0.26, 0.15, 0.07))(q, n))
    set_mat(d, vm("FB_M_Wood", 0.8))
    out["door"] = join("FB_SM_DDoor", [d])
    # lever: base (static prop) + handle (rotating, pivot at origin)
    lb = box("FB_SM_DLeverBase", (0.5, 0.35, 0.3), (0, 0, 0.15))
    paint(lb, stone_paint(5, 0.2)); set_mat(lb, vm("FB_M_Stone", 0.85))
    out["leverbase"] = join("FB_SM_DLeverBase", [lb])
    lh = tube("FB_SM_DLever", [(0, 0, 0), (0, 0, 0.8)], 0.04, 0.035, n=2)
    knob = lathe_o("FB_SM_DLever_k", [(0, 0.95), (0.08, 0.9), (0.09, 0.82), (0.06, 0.76), (0, 0.75)], seg=12)
    paint(lh, solid((0.12, 0.1, 0.08))); set_mat(lh, vm("FB_M_Iron", 0.5, metal=0.8))
    paint(knob, solid((0.75, 0.15, 0.08))); set_mat(knob, vm("FB_M_Pumpkin", 0.45))
    out["lever"] = join("FB_SM_DLever", [lh, knob])
    # rune drum: 4 faces with different glyphs (glowing)
    rd = lathe_o("FB_SM_DRune", [(0, 1.2), (0.45, 1.2), (0.5, 1.12), (0.5, 0.1), (0.45, 0.0), (0, 0.0)], seg=4)
    rd.rotation_euler = (0, 0, math.pi / 4)
    apply_mods(rd)
    bpy.context.view_layer.update()
    rd.data.transform(rd.matrix_world); rd.matrix_world = Matrix()
    bm = bmesh.new(); bm.from_mesh(rd.data)
    bmesh.ops.subdivide_edges(bm, edges=[e for e in bm.edges if abs((e.verts[0].co - e.verts[1].co).z) > 0.5], cuts=10, use_grid_fill=False)
    bm.to_mesh(rd.data); bm.free()
    remesh(rd, 0.03)

    def glyph(face, u, v):
        if face == 0: return abs(u) < 0.06 or abs(v) < 0.06                         # cross
        if face == 1: return abs(Vector((u, v)).length - 0.22) < 0.05                 # ring
        if face == 2: return abs(v - abs(u) * 1.2 + 0.15) < 0.06 and abs(u) < 0.3     # chevron
        return abs(u - v) < 0.06 or abs(u + v) < 0.06                                  # X
    def rf(q, n):
        a = math.atan2(n.y, n.x)
        face = int(round(a / (math.pi / 2))) % 4
        if abs(n.z) < 0.3:
            t_ = Vector((-math.sin(face * math.pi / 2), math.cos(face * math.pi / 2), 0))
            u = q.dot(t_); v = q.z - 0.6
            if abs(v) < 0.4 and glyph(face, u, v):
                return (0.3, 0.85, 1.0)
        return stone_paint(6, 0.3)(q, n)
    paint(rd, rf)
    set_mat(rd, vm("FB_M_RuneStone", 0.7, emit=(0.15, 0.55, 0.8), emit_str=0.0))
    out["rune"] = join("FB_SM_DRune", [rd])
    # pressure plate slab
    pl = box("FB_SM_DPlate", (1.4, 1.4, 0.12), (0, 0, 0.06), bevel=0.03)
    paint(pl, lambda q, n: (0.3, 0.8, 0.95) if n.z > 0.9 and abs(Vector((q.x, q.y)).length - 0.4) < 0.05 else stone_paint(7, 0.0)(q, n))
    set_mat(pl, vm("FB_M_Stone", 0.85))
    out["plate"] = join("FB_SM_DPlate", [pl])
    # push block
    pb = box("FB_SM_DBlock", (1.3, 1.3, 1.3), (0, 0, 0.65), bevel=0.07, seg=3)
    paint(pb, lambda q, n: (0.3, 0.8, 0.95) if abs(n.x) > 0.9 and abs(q.z - 0.65) < 0.08 else stone_paint(8, 0.35)(q, n))
    set_mat(pb, vm("FB_M_Stone", 0.85))
    out["block"] = join("FB_SM_DBlock", [pb])
    # chest body + lid (lid pivot on its back edge, at origin)
    cb = box("FB_SM_DChest", (1.1, 0.7, 0.55), (0, 0, 0.275), bevel=0.04)
    paint(cb, lambda q, n: (0.55, 0.42, 0.12) if abs(abs(q.x) - 0.35) < 0.05 else wood_paint((0.32, 0.16, 0.07))(q, n))
    set_mat(cb, vm("FB_M_Wood", 0.8))
    gold = lathe_o("FB_SM_DChest_g", [(0, 0.58), (0.35, 0.56), (0.42, 0.5), (0, 0.5)], seg=16)
    gold.scale = (1.1, 0.7, 1)
    paint(gold, solid((1.0, 0.75, 0.25))); set_mat(gold, vm("FB_M_GoldGlow", 0.3, metal=1.0, emit=(1.0, 0.7, 0.2), emit_str=2.0))
    out["chest"] = join("FB_SM_DChest", [cb, gold])
    lid = lathe_o("FB_SM_DLid", [(0, 0.3), (0.2, 0.28), (0.33, 0.2), (0.36, 0.0), (0, 0.0)], seg=16)
    lid.rotation_euler = (0, math.pi / 2, 0); lid.scale = (1, 1.0, 1.6)
    apply_mods(lid); bpy.context.view_layer.update()
    lid.data.transform(lid.matrix_world); lid.matrix_world = Matrix()
    for v in lid.data.vertices:
        if v.co.z < 0: v.co.z = 0
    for v in lid.data.vertices:
        v.co.y += 0.35
    paint(lid, wood_paint((0.32, 0.16, 0.07))); set_mat(lid, vm("FB_M_Wood", 0.8))
    out["lid"] = join("FB_SM_DLid", [lid])
    # hint tablet: 4 glyph slots showing the answer order
    tb = box("FB_SM_DTablet", (1.6, 0.15, 1.0), (0, 0, 0.5), bevel=0.03)
    paint(tb, stone_paint(9, 0.2)); set_mat(tb, vm("FB_M_Stone", 0.85))
    out["tablet"] = join("FB_SM_DTablet", [tb])
    return out
