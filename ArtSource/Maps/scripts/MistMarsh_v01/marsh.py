# Mist Marsh biome kit: ruins (arch / pillar / wall), willow, cattails, lily pads + lotus,
# glowing mushrooms, shelf fungi, T-post lanterns, boardwalk, fireflies, marsh terrain + water.
import bpy, bmesh, math, random
from mathutils import Vector, Euler, Matrix, noise
from h import *
import tree as T


def KIT():
    c = coll("MM_KIT")
    c.hide_render = True
    return c


def vm(name, rough=0.7, sss=0.0, metal=0.0):
    return bpy.data.materials.get(name) or mat(name, rough=rough, vcol="Col", sss=sss, metal=metal)


def to_mesh_obj(name, curve_obj, c):
    bpy.context.view_layer.update()
    me = bpy.data.meshes.new_from_object(curve_obj.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    cu = curve_obj.data
    bpy.data.objects.remove(curve_obj)
    bpy.data.curves.remove(cu)
    return new_obj(name, me, c)


# ---------------- terrain ----------------
WATER_Z = 0.0
PATH = [Vector(p) for p in [(1.0, -14, 0), (2.5, -6, 0), (0.5, 2, 0), (2.5, 10, 0), (5.0, 17, 0), (6.0, 24, 0), (4.0, 32, 0), (1.0, 40, 0)]]


def pdist(x, y, pts):
    p = Vector((x, y))
    best = 1e9
    for a, b in zip(pts, pts[1:]):
        a2, b2 = Vector((a.x, a.y)), Vector((b.x, b.y))
        ab = b2 - a2
        t = clamp((p - a2).dot(ab) / max(ab.length_squared, 1e-6))
        best = min(best, (a2 + ab * t - p).length)
    return best


def H(x, y):
    p = Vector((x, y, 0))
    h = 0.55 * fbm(p * 0.06 + Vector((11, 3, 0)), 3) + 0.2 * fbm(p * 0.22, 2) + 0.15
    # pond basins
    for (cx, cy, r, d) in ((-8, 8, 9, 1.3), (12, 6, 6, 1.0), (-4, 30, 8, 1.1), (16, 30, 7, 0.9)):
        k = 1 - smoothstep(r * 0.4, r, (Vector((x, y)) - Vector((cx, cy))).length)
        h -= d * k
    # raise the path a little so it stays dry
    k = 1 - smoothstep(1.0, 3.5, pdist(x, y, PATH))
    h = h * (1 - k) + max(h, 0.25) * k
    h += max(0.0, y - 40) * 0.08
    return h


def terrain(name="MM_Ground", size=(130, 150), center=(0, 35), res=0.8, c=None):
    c = c or coll("MM_TERRAIN")
    nx, ny = int(size[0] / res), int(size[1] / res)
    bm = bmesh.new()
    rows = []
    for j in range(ny + 1):
        row = []
        for i in range(nx + 1):
            x = center[0] - size[0] / 2 + i * res
            y = center[1] - size[1] / 2 + j * res
            row.append(bm.verts.new((x, y, H(x, y))))
        rows.append(row)
    for j in range(ny):
        for i in range(nx):
            bm.faces.new((rows[j][i], rows[j][i + 1], rows[j + 1][i + 1], rows[j + 1][i]))
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = new_obj(name, me, c)
    smooth(o, 80)
    vc = vcol_layer(me)
    for v in me.vertices:
        x, y, z = v.co
        p = Vector((x, y, 0))
        n = clamp(noise.noise(p * 0.09) * 0.7 + 0.5)
        n2 = clamp(noise.noise(p * 0.5) * 0.8 + 0.5)
        col = lerp((0.04, 0.09, 0.02), (0.12, 0.19, 0.035), n)
        col = lerp(col, (0.17, 0.18, 0.05), 0.25 * n2)
        wet = 1 - smoothstep(WATER_Z - 0.05, WATER_Z + 0.35, z)
        col = lerp(col, (0.05, 0.04, 0.025), wet * 0.9)                  # mud at the waterline
        pth = 1 - smoothstep(0.7, 1.4, pdist(x, y, PATH))
        col = lerp(col, lerp((0.10, 0.065, 0.035), (0.18, 0.12, 0.065), n2), pth * 0.9)
        vc.data[v.index].color = (*col, 1)
    m = bpy.data.materials.get("FC_M_Ground") or mat("FC_M_Ground", rough=0.92, vcol="Col")
    set_mat(o, m)
    return o


def marsh_water(name="MM_Water", c=None, size=(130, 150), center=(0, 35)):
    c = c or coll("MM_TERRAIN")
    bpy.ops.mesh.primitive_plane_add(size=1)
    o = bpy.context.active_object
    for cc in o.users_collection:
        cc.objects.unlink(o)
    c.objects.link(o)
    o.name = name
    o.scale = (size[0], size[1], 1)
    o.location = (center[0], center[1], WATER_Z)
    m = bpy.data.materials.get("MM_M_Water")
    if m is None:
        m = mat("MM_M_Water", (0.015, 0.06, 0.05), rough=0.03)
        add_bump(m, scale=0.8, strength=0.15, detail=2, dist=0.2)
    set_mat(o, m)
    return o


# ---------------- ruins ----------------
def stone_block(name, seed=0, size=(0.9, 0.5, 0.45)):
    r = random.Random(seed)
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=size, verts=bm.verts)
    bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=3, use_grid_fill=True)
    off = Vector((seed * 3.3, 1, 2))
    for v in bm.verts:
        v.co += v.co.normalized() * 0.025 * noise.noise(v.co * 4 + off)
        # chipped corners
        if abs(v.co.x) > size[0] * 0.45 and abs(v.co.z) > size[2] * 0.4 and r.random() < 0.5:
            v.co *= 0.94
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = new_obj(name, me, KIT())
    bv = o.modifiers.new("b", "BEVEL"); bv.width = 0.035; bv.segments = 2; bv.limit_method = 'ANGLE'; bv.angle_limit = math.radians(30)
    apply_mods(o)
    smooth(o, 35)
    vc = vcol_layer(o.data)
    for v in o.data.vertices:
        t = clamp(noise.noise(v.co * 3 + off) * 0.6 + 0.5)
        base = lerp((0.16, 0.16, 0.15), (0.32, 0.31, 0.28), t)
        mn = noise.noise(v.co * 2.5 + off) * 0.5 + 0.5
        moss = smoothstep(0.4, 0.9, v.normal.z + 0.45 * mn)
        col = lerp(base, lerp((0.04, 0.09, 0.015), (0.12, 0.2, 0.03), mn), moss)
        vc.data[v.index].color = (*col, 1)
    set_mat(o, vm("MM_M_RuinStone", 0.85))
    return o


def block_kit():
    return [stone_block(f"MM_SM_Block_{i}", seed=i, size=s) for i, s in enumerate(
        [(0.9, 0.55, 0.45), (0.7, 0.55, 0.45), (1.0, 0.6, 0.5), (0.8, 0.55, 0.4), (0.6, 0.5, 0.42)])]


def place(src, name, c, M, sc=(1, 1, 1)):
    o = bpy.data.objects.new(name, src.data)
    o.matrix_world = M @ Matrix.Diagonal((*sc, 1.0))
    c.objects.link(o)
    return o


def ruin_arch(name, c, loc, rot=0.0, span=4.0, pier_h=3.0, depth=0.6, broken=0.0, seed=0, ground=None):
    """Arch = two block piers + voussoir ring + keystone. broken: share of missing top blocks."""
    r = random.Random(seed)
    kit = [o for o in bpy.data.collections["MM_KIT"].objects if o.name.startswith("MM_SM_Block_")]
    root = bpy.data.objects.new(name, None)
    c.objects.link(root)
    parts = []
    bh = 0.45
    for side in (-1, 1):
        x = side * (span / 2 + 0.35)
        z = 0.0
        k = 0
        while z < pier_h:
            Ms = Matrix.Translation((x + r.uniform(-.03, .03), 0, z + bh / 2)) @ Matrix.Rotation(r.uniform(-.04, .04), 4, 'Z') @ Matrix.Rotation(math.pi / 2, 4, 'Z')
            parts.append(place(r.choice(kit), f"{name}_p", c, Ms, (depth / 0.55 * 1.0, 1.25, 1.0)))
            z += bh
            k += 1
    # voussoirs
    R = span / 2 + 0.35
    n = 13
    for i in range(n):
        a = math.pi * (i + 0.5) / n
        if broken and (0.25 < i / n < 0.75) and r.random() < broken * 1.6:
            continue
        if broken and i > n * (1 - broken * 0.6):
            continue
        x = -math.cos(a) * R
        z = pier_h + math.sin(a) * R
        rad = Vector((-math.cos(a), 0, math.sin(a)))
        tan = Vector((math.sin(a), 0, math.cos(a)))
        B = Matrix((rad, Vector((0, 1, 0)), -tan)).transposed().to_4x4()
        M = Matrix.Translation((x + rad.x * 0.25, 0, z + rad.z * 0.25)) @ B
        arc = math.pi * R / n
        parts.append(place(r.choice(kit), f"{name}_v", c, M, (0.7 + (0.2 if i == n // 2 else 0), depth / 0.55, arc / 0.45 * 0.97)))
    for p in parts:
        p.parent = root
    root.location = Vector(loc)
    root.rotation_euler = (0, 0, rot)
    # hanging ivy from the arch
    ivy(name + "_Ivy", c, root, R, pier_h, seed)
    return root


def ivy(name, c, root, R, pier_h, seed):
    r = random.Random(seed + 9)
    cu = bpy.data.curves.new(name, 'CURVE')
    cu.dimensions = '3D'; cu.bevel_depth = 1.0; cu.bevel_resolution = 1
    for k in range(9):
        a = r.uniform(0.25, 2.9)
        x0, z0 = -math.cos(a) * (R - 0.2), pier_h + math.sin(a) * (R - 0.2)
        L = r.uniform(0.8, 2.4)
        pts = [Vector((x0, r.uniform(-.3, .3), z0))]
        for i in range(1, 6):
            pts.append(pts[-1] + Vector((r.uniform(-.08, .08), r.uniform(-.06, .06), -L / 5)))
        T.tube(cu, pts, 0.07, 0.03, n=3)
    o = new_obj(name + "_c", cu, c)
    iv = to_mesh_obj(name, o, c)
    for v in iv.data.vertices:            # leafy lumps along the vine
        v.co += v.normal * 0.06 * (noise.noise(v.co * 9) + 0.6)
    smooth(iv, 80)
    vc = vcol_layer(iv.data)
    for v in iv.data.vertices:
        t = noise.noise(v.co * 4) * 0.5 + 0.5
        vc.data[v.index].color = (*lerp((0.03, 0.08, 0.015), (0.12, 0.22, 0.03), t), 1)
    set_mat(iv, vm("FC_M_Leaf", 0.6, 0.15))
    iv.parent = root


def ruin_pillar(name, c, loc, h=3.5, seed=0, lean=0.06):
    r = random.Random(seed)
    kit = [o for o in bpy.data.collections["MM_KIT"].objects if o.name.startswith("MM_SM_Block_")]
    root = bpy.data.objects.new(name, None)
    c.objects.link(root)
    z = 0
    while z < h:
        M = Matrix.Translation((0, 0, z + 0.22)) @ Matrix.Rotation(r.uniform(0, 6.28), 4, 'Z')
        o = place(r.choice(kit), name + "_b", c, M, (1.0, 1.4, 1.0))
        o.parent = root
        z += 0.45
    # fallen top block at the foot
    o = place(r.choice(kit), name + "_fallen", c, Matrix.Translation((1.1, 0.4, 0.2)) @ Matrix.Rotation(0.7, 4, 'Z') @ Matrix.Rotation(0.3, 4, 'X'))
    o.parent = root
    root.location = Vector(loc)
    root.rotation_euler = (r.uniform(-lean, lean), r.uniform(-lean, lean), r.uniform(0, 6))
    return root


# ---------------- plants ----------------
def cattail_clump(name, seed=0):
    r = random.Random(seed)
    cu = bpy.data.curves.new(name, 'CURVE')
    cu.dimensions = '3D'; cu.bevel_depth = 1.0; cu.bevel_resolution = 1
    heads = []
    for k in range(r.randint(4, 7)):
        a = r.uniform(0, 6.28); d = r.uniform(0, 0.25)
        base = Vector((math.cos(a) * d, math.sin(a) * d, -0.1))
        hgt = r.uniform(1.3, 2.1)
        lean = Vector((r.uniform(-.25, .25), r.uniform(-.25, .25), 0))
        top = base + lean + Vector((0, 0, hgt))
        T.tube(cu, [base, base + lean * 0.4 + Vector((0, 0, hgt * 0.5)), top], 0.025, 0.012, n=3)
        heads.append(top - Vector((0, 0, 0.25)) - lean * 0.1)
    o = new_obj(name + "_c", cu, KIT())
    st = to_mesh_obj(name, o, KIT())
    bm = bmesh.new()
    bm.from_mesh(st.data)
    for hp in heads:
        g = bmesh.ops.create_cone(bm, cap_ends=True, segments=8, radius1=0.055, radius2=0.055, depth=0.32)
        for v in g['verts']:
            v.co.x *= 1.0 - (abs(v.co.z) / 0.16) ** 4 * 0.4
            v.co.y *= 1.0 - (abs(v.co.z) / 0.16) ** 4 * 0.4
            v.co += hp
    # long blades
    for k in range(r.randint(5, 8)):
        a = r.uniform(0, 6.28)
        d = Vector((math.cos(a), math.sin(a), 0))
        side = Vector((-d.y, d.x, 0))
        L = r.uniform(0.8, 1.5)
        prev = None
        for i in range(6):
            t = i / 5
            c_ = d * (0.5 * L * t * t) + Vector((0, 0, L * math.sin(t * 1.4)))
            w = 0.035 * (1 - t)
            vs = [bm.verts.new(c_ - side * w), bm.verts.new(c_ + side * w)]
            if prev:
                bm.faces.new((prev[0], prev[1], vs[1], vs[0]))
            prev = vs
    bm.to_mesh(st.data)
    bm.free()
    vc = vcol_layer(st.data)
    for v in st.data.vertices:
        rr = Vector((v.co.x, v.co.y)).length
        is_head = any((v.co - hp).length < 0.2 for hp in heads)
        col = (0.22, 0.11, 0.05) if is_head else lerp((0.05, 0.1, 0.02), (0.22, 0.28, 0.07), clamp(v.co.z / 1.8))
        vc.data[v.index].color = (*col, 1)
    for p in st.data.polygons:
        p.use_smooth = True
    m = vm("MM_M_Reed", 0.7, 0.1)
    m.use_backface_culling = False
    set_mat(st, m)
    return st


def lily_pad(name, seed=0, R=0.45):
    bm = bmesh.new()
    ctr = bm.verts.new((0, 0, 0.01))
    ring = []
    n = 20
    for i in range(n + 1):
        a = 0.35 + (2 * math.pi - 0.7) * i / n         # notch
        rr = R * (1 + 0.04 * math.sin(i * 1.7 + seed))
        ring.append(bm.verts.new((math.cos(a) * rr, math.sin(a) * rr, 0.03)))
    for i in range(n):
        bm.faces.new((ctr, ring[i], ring[i + 1]))
    bm.faces.new((ctr, ring[-1], ring[0])) if False else None
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = new_obj(name, me, KIT())
    so = o.modifiers.new("s", "SOLIDIFY"); so.thickness = 0.015
    apply_mods(o)
    smooth(o, 60)
    vc = vcol_layer(o.data)
    for v in o.data.vertices:
        rr = Vector((v.co.x, v.co.y)).length / R
        col = lerp((0.05, 0.12, 0.02), (0.14, 0.25, 0.04), rr)
        col = lerp(col, (0.25, 0.12, 0.06), smoothstep(0.9, 1.0, rr) * 0.5)
        vc.data[v.index].color = (*col, 1)
    set_mat(o, vm("MM_M_Lily", 0.35, 0.1))
    return o


def lotus(name, seed=0):
    r = random.Random(seed)
    bm = bmesh.new()
    for layer, (n, L, tilt) in enumerate(((7, 0.22, 0.95), (6, 0.18, 0.55), (5, 0.12, 0.25))):
        for i in range(n):
            a = 2 * math.pi * (i + 0.5 * layer) / n
            d = Vector((math.cos(a), math.sin(a), 0))
            side = Vector((-d.y, d.x, 0))
            pts = []
            for k in range(5):
                t = k / 4
                w = 0.06 * math.sin(math.pi * min(t * 1.1, 1.0)) * (L / 0.2)
                c_ = d * (L * t * math.sin(tilt + 0.3)) + Vector((0, 0, 0.03 + L * t * math.cos(tilt + 0.3) * 0.9))
                pts.append((bm.verts.new(c_ - side * w), bm.verts.new(c_ + side * w)))
            for k in range(4):
                bm.faces.new((pts[k][0], pts[k][1], pts[k + 1][1], pts[k + 1][0]))
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = new_obj(name, me, KIT())
    smooth(o, 80)
    vc = vcol_layer(o.data)
    for v in o.data.vertices:
        rr = Vector((v.co.x, v.co.y, v.co.z - 0.03)).length / 0.22
        col = lerp((0.9, 0.85, 0.75), (0.85, 0.35, 0.5), smoothstep(0.4, 1.0, rr))
        vc.data[v.index].color = (*col, 1)
    m = vm("MM_M_Lotus", 0.5, 0.35)
    m.use_backface_culling = False
    set_mat(o, m)
    return o


def glow_mat(name, col):
    m = bpy.data.materials.get(name)
    if m:
        return m
    m = mat(name, rough=0.4, vcol="Col", sss=0.2, emit=col, emit_str=1.5)
    return m


def glow_mushroom(name, seed=0, col=(0.1, 0.55, 1.0), h=0.35, capR=0.18, n=3):
    """Small cluster of glowing mushrooms as ONE kit mesh (stem + cap per shroom)."""
    import props
    r = random.Random(seed)
    parts = []
    for k in range(n):
        s = r.uniform(0.6, 1.2)
        pp = props.mushroom(f"{name}_tmp{k}", KIT(), h=h * s, capR=capR * s, seed=seed * 10 + k, cap_col=(col[0] * 0.5, col[1] * 0.5, col[2] * 0.5))
        off = Vector((r.uniform(-.22, .22), r.uniform(-.22, .22), 0))
        for p in pp:
            p.location = off
            p.rotation_euler = (r.uniform(-.15, .15), r.uniform(-.15, .15), r.uniform(0, 6))
        parts += pp
    bpy.context.view_layer.update()
    for p in parts:
        p.data.transform(p.matrix_world)
        p.matrix_world = Matrix()
    with bpy.context.temp_override(active_object=parts[0], selected_editable_objects=parts, selected_objects=parts):
        bpy.ops.object.join()
    o = parts[0]
    o.name = name
    o.data.materials.clear()
    vc = vcol_layer(o.data)
    for v in o.data.vertices:
        is_cap = v.co.z > h * 0.55 * 0.6
        c_ = (col[0] * 0.9 + 0.1, col[1] * 0.9 + 0.1, col[2] * 0.9 + 0.1) if is_cap else (0.75, 0.82, 0.85)
        vc.data[v.index].color = (*c_, 1)
    o.data.materials.append(glow_mat("MM_M_Glow_" + ("Blue" if col[2] > col[0] else "Purple"), col))
    return o


def shelf_fungus(name, seed=0, R=0.35):
    prof = [(0, 0.06), (R * 0.6, 0.05), (R, 0.0), (R * 0.95, -0.03), (R * 0.5, -0.02), (0, -0.02)]
    o = lathe(name, prof, seg=18, c=KIT())
    for v in o.data.vertices:
        if v.co.y < 0:
            v.co.y *= 0.1                 # half disc: flat against the trunk
    smooth(o, 50)
    vc = vcol_layer(o.data)
    for v in o.data.vertices:
        rr = Vector((v.co.x, v.co.y)).length / R
        ring = 0.5 + 0.5 * math.sin(rr * 18)
        col = lerp((0.35, 0.18, 0.07), (0.75, 0.48, 0.22), rr * 0.7 + ring * 0.3)
        if v.co.z < -0.01:
            col = (0.85, 0.75, 0.6)
        vc.data[v.index].color = (*col, 1)
    set_mat(o, vm("MM_M_Fungus", 0.6, 0.2))
    return o


# ---------------- willow ----------------
def willow(name, base, seed, ground_objs, c):
    trunk, ends = T.build_tree(name, base=base, seed=seed, ground_objs=ground_objs, height=8.0, c=c)
    can = T.build_canopy(name + "_Canopy", ends, seed=seed + 1, c=c)
    # hanging curtain of leafy strands below the canopy
    r = random.Random(seed)
    bm = bmesh.new()
    bm.from_mesh(can.data)
    cand = [v.co.copy() for v in bm.verts if v.normal.z < -0.2]
    bm.free()
    r.shuffle(cand)
    sb = bmesh.new()
    for p in cand[:420]:
        L = r.uniform(2.0, 6.0)
        w = r.uniform(0.18, 0.3)
        a = r.uniform(0, 6.28)
        side = Vector((math.cos(a), math.sin(a), 0))
        prev = None
        n = 8
        for i in range(n + 1):
            t = i / n
            c_ = p + Vector((0.15 * math.sin(t * 3 + a), 0.15 * math.cos(t * 2 + a), -L * t))
            ww = w * (1 - 0.7 * t)
            vs = (sb.verts.new(c_ - side * ww), sb.verts.new(c_ + side * ww))
            if prev:
                sb.faces.new((prev[0], prev[1], vs[1], vs[0]))
            prev = vs
    me = bpy.data.meshes.new(name + "_Strands")
    sb.to_mesh(me)
    sb.free()
    st = new_obj(name + "_Strands", me, c)
    for p in me.polygons:
        p.use_smooth = True
    vc = vcol_layer(me)
    zmax = max(v.co.z for v in me.vertices)
    for v in me.vertices:
        t = clamp((zmax - v.co.z) / 6)
        n_ = noise.noise(v.co * 2) * 0.5 + 0.5
        col = lerp((0.10, 0.20, 0.035), (0.22, 0.32, 0.06), n_)
        col = lerp(col, (col[0] * 1.3, col[1] * 1.15, col[2]), t)
        vc.data[v.index].color = (*col, 1)
    m = vm("MM_M_Willow", 0.6, 0.25)
    m.use_backface_culling = False
    set_mat(st, m)
    # lighter, yellow-green willow foliage
    vc = vcol_layer(can.data)
    for v in can.data.vertices:
        lit = clamp(0.5 + 0.5 * v.normal.z)
        vc.data[v.index].color = (*lerp((0.04, 0.09, 0.015), (0.2, 0.3, 0.05), lit), 1)
    return trunk, can, st


# ---------------- T-post lantern ----------------
def tpost_lantern(name, c, loc, rot=0.0, seed=0):
    from props import log_mesh, rope, lathe as lt
    parts = []
    post = bpy.data.objects.get("MM_SM_TPost") or log_mesh("MM_SM_TPost", L=2.6, R=0.09, seed=21)
    arm = bpy.data.objects.get("MM_SM_TArm") or log_mesh("MM_SM_TArm", L=1.2, R=0.065, seed=22)
    brace = bpy.data.objects.get("MM_SM_TBrace") or log_mesh("MM_SM_TBrace", L=0.75, R=0.045, seed=23)
    for src, nm, M in ((post, "post", Matrix.Translation((0, 0, -0.2))),
                       (arm, "arm", Matrix.Translation((-0.15, 0, 2.3)) @ Matrix.Rotation(math.pi / 2, 4, 'Y')),
                       (brace, "brace", Matrix.Translation((0.0, 0, 1.75)) @ Matrix.Rotation(math.radians(45), 4, 'Y'))):
        o = bpy.data.objects.new(f"{name}_{nm}", src.data)
        o.matrix_world = M
        c.objects.link(o)
        parts.append(o)
    parts.append(rope(c, [Vector((0.8, 0, 2.3)), Vector((0.8, 0, 2.0))], 0.012, name + "_hook"))
    body = lt(name + "_Body", [(0, 0.05), (0.06, 0.05), (0.07, 0.0), (0.17, -0.06), (0.16, -0.12), (0.14, -0.38), (0.17, -0.43), (0.12, -0.48), (0, -0.48)], seg=12, c=c)
    smooth(body, 40)
    set_mat(body, bpy.data.materials.get("M_LanternMetal") or mat("M_LanternMetal", (0.08, 0.07, 0.06), rough=0.5, metal=0.8))
    glass = lt(name + "_Glass", [(0, -0.1), (0.135, -0.12), (0.125, -0.38), (0, -0.39)], seg=12, c=c)
    set_mat(glass, bpy.data.materials.get("M_LanternGlow") or mat("M_LanternGlow", (1, 0.7, 0.3), rough=0.3, emit=(1.0, 0.62, 0.22), emit_str=12.0))
    for o in (body, glass):
        o.location = (0.8, 0, 2.0)
        parts.append(o)
    ld = bpy.data.lights.new(name + "_L", 'POINT')
    ld.energy = 60; ld.color = (1.0, 0.6, 0.26); ld.shadow_soft_size = 0.15
    lo = new_obj(name + "_Light", ld, c)
    lo.location = (0.8, 0, 1.75)
    parts.append(lo)
    root = bpy.data.objects.new(name, None)
    c.objects.link(root)
    for p in parts:
        p.parent = root
    root.location = Vector(loc)
    root.rotation_euler = (0, 0, rot)
    return root


def fireflies(name, c, n, area, zr, seed=0):
    r = random.Random(seed)
    bm = bmesh.new()
    for i in range(n):
        p = Vector((r.uniform(*area[0]), r.uniform(*area[1]), 0))
        p.z = H(p.x, p.y) + r.uniform(*zr)
        g = bmesh.ops.create_icosphere(bm, subdivisions=1, radius=r.uniform(0.025, 0.05))
        for v in g['verts']:
            v.co += p
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = new_obj(name, me, c)
    m = bpy.data.materials.get("MM_M_Firefly") or mat("MM_M_Firefly", (1, 0.9, 0.4), emit=(1.0, 0.85, 0.35), emit_str=25.0)
    set_mat(o, m)
    o.visible_shadow = False
    return o
