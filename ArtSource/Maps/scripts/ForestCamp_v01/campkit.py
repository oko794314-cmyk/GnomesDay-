# Starting-camp kit for the forest biome: leaf tent, cooking tripod, stumps, banner, backpack,
# bedroll, barrel, crate, mug, rope fence, the giant acorn.
import bpy, bmesh, math, random
from mathutils import Vector, Euler, Matrix, noise
from h import *
from props import log_mesh, rope, wood_mat, catenary
import tree as T


def KC():
    c = coll("FC_KIT_CAMP")
    c.hide_render = True
    return c


def group(name, parts, c, loc, rot=0.0):
    root = bpy.data.objects.new(name, None)
    c.objects.link(root)
    for p in parts:
        p.parent = root
    root.location = Vector(loc)
    root.rotation_euler = (0, 0, rot)
    return root


def inst(src, name, c, loc=(0, 0, 0), rot=(0, 0, 0), sc=(1, 1, 1)):
    o = bpy.data.objects.new(name, src.data)
    o.location, o.rotation_euler, o.scale = loc, rot, sc
    c.objects.link(o)
    return o


def solid_col(o, col):
    vc = vcol_layer(o.data)
    for v in o.data.vertices:
        t = 0.85 + 0.15 * noise.noise(v.co * 3)
        vc.data[v.index].color = (col[0] * t, col[1] * t, col[2] * t, 1)


def vmat(name, rough=0.7, sss=0.0, metal=0.0):
    return bpy.data.materials.get(name) or mat(name, rough=rough, vcol="Col", sss=sss, metal=metal)


# ---------------- leaf ----------------
def leaf_mesh(name="FC_SM_Leaf", L=0.9, W=0.42, seed=0):
    bm = bmesh.new()
    nu, nv = 8, 4
    grid = []
    for i in range(nu + 1):
        u = i / nu
        w = W * math.sin(math.pi * u) ** 0.8 * (1 - 0.25 * u)
        row = []
        for j in range(-nv, nv + 1):
            s = j / nv
            x = u * L
            y = s * w / 2
            z = -0.10 * abs(s) * (0.4 + u) + 0.12 * u * u     # V-fold along the midrib, tip curls up
            row.append(bm.verts.new((x, y, z)))
        grid.append(row)
    for i in range(nu):
        for j in range(2 * nv):
            bm.faces.new((grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1]))
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = new_obj(name, me, KC())
    so = o.modifiers.new("s", "SOLIDIFY"); so.thickness = 0.02
    apply_mods(o)
    smooth(o, 80)
    vc = vcol_layer(o.data)
    for v in o.data.vertices:
        mid = 1 - smoothstep(0.0, 0.03, abs(v.co.y))
        t = 0.5 + 0.5 * noise.noise(v.co * 4 + Vector((seed, 0, 0)))
        col = lerp((0.10, 0.17, 0.03), (0.22, 0.30, 0.05), t)
        col = lerp(col, (0.30, 0.34, 0.10), mid * 0.7)
        col = lerp(col, (0.35, 0.22, 0.05), smoothstep(0.75, 1.0, v.co.x / L) * 0.4)   # sun-burnt tips
        vc.data[v.index].color = (*col, 1)
    set_mat(o, vmat("FC_M_Leaf", 0.6, 0.15))
    return o


# ---------------- tent ----------------
def leaf_tent(name, c, loc, rot=0.0, L=2.8, W=2.6, H=2.2, seed=1):
    r = random.Random(seed)
    parts = []
    # inner canvas (cream) - A-frame with slight sag
    nx, ny = 12, 8
    bm = bmesh.new()
    g = []
    for i in range(nx + 1):
        x = -L / 2 + L * i / nx
        row = []
        for j in range(2 * ny + 1):
            t = j / (2 * ny)
            y = -W / 2 + W * t
            z = H * (1 - abs(t - 0.5) * 2) - 0.1 * math.sin(math.pi * i / nx) * (1 - abs(t - 0.5) * 2)
            z -= 0.06 * math.sin(math.pi * (1 - abs(t - 0.5) * 2))
            row.append(bm.verts.new((x, y, z)))
        g.append(row)
    for i in range(nx):
        for j in range(2 * ny):
            bm.faces.new((g[i][j], g[i + 1][j], g[i + 1][j + 1], g[i][j + 1]))
    bm.faces.new([g[0][j] for j in range(2 * ny + 1)])
    me = bpy.data.meshes.new(name + "_Canvas"); bm.to_mesh(me); bm.free()
    cv = new_obj(name + "_Canvas", me, c)
    so = cv.modifiers.new("s", "SOLIDIFY"); so.thickness = 0.03
    ss = cv.modifiers.new("ss", "SUBSURF"); ss.levels = 1
    apply_mods(cv)
    smooth(cv, 70)
    solid_col(cv, (0.62, 0.50, 0.32))
    set_mat(cv, vmat("FC_M_Canvas", 0.95, 0.25))
    parts.append(cv)
    # leaf shingles on both slopes
    leaf = bpy.data.objects.get("FC_SM_Leaf") or leaf_mesh()
    slope = math.atan2(H, W / 2)
    rows = 6
    for side in (-1, 1):
        for k in range(rows):
            f = (k + 0.3) / rows          # 0 near ridge, 1 near ground
            ya = (W / 2) * f - 0.25       # leaf anchor sits up-slope, leaf hangs down over the row
            y = side * (W / 2) * f
            z = H * (1 - max(ya, 0) / (W / 2)) + 0.07 + 0.02 * k
            n = 6
            for i in range(n):
                x = -L / 2 + L * (i + 0.5 + (0.5 if k % 2 else 0) - 0.25) / n
                if abs(x) > L / 2 + 0.1:
                    continue
                o = inst(leaf, f"{name}_lf", c,
                         loc=(x + r.uniform(-.05, .05), y - side * 0.25, z + 0.12),
                         rot=(side * (math.pi / 2 - slope) * -1 + r.uniform(-.1, .1), 0, side * math.pi / 2 + r.uniform(-.25, .25)),
                         sc=(1.35 + r.uniform(-.1, .15),) * 3)
                # leaves point down the slope: local +X -> outward/down
                o.rotation_euler = Euler((0, slope * 1.0 + r.uniform(-.08, .08), (-math.pi / 2 if side < 0 else math.pi / 2) + r.uniform(-.2, .2)), 'XYZ')
                o.rotation_euler = (Euler((0, 0, (-math.pi / 2 if side < 0 else math.pi / 2) + r.uniform(-.2, .2))).to_matrix() @
                                    Euler((0, slope + r.uniform(-.08, .08), 0)).to_matrix()).to_euler()
                parts.append(o)
    # crossed ridge poles sticking out at the ends (like the reference)
    pole = bpy.data.objects.get("FC_SM_TentPole") or log_mesh("FC_SM_TentPole", L=H * 1.45, R=0.06, seed=5)
    for x in (-L / 2 - 0.08, L / 2 + 0.08):
        for side in (-1, 1):
            o = inst(pole, f"{name}_pole", c, loc=(x, side * W / 2 * 1.02, -0.05), rot=(side * (math.pi / 2 - slope), 0, 0))
            parts.append(o)
    ridge = bpy.data.objects.get("FC_SM_Ridge") or log_mesh("FC_SM_Ridge", L=L + 0.9, R=0.055, seed=6)
    parts.append(inst(ridge, f"{name}_ridge", c, loc=(-L / 2 - 0.45, 0, H + 0.02), rot=(0, math.pi / 2, 0)))
    # warm glow inside
    ld = bpy.data.lights.new(name + "_L", 'POINT'); ld.energy = 60; ld.color = (1.0, 0.6, 0.3); ld.shadow_soft_size = 0.3
    lo = new_obj(name + "_Light", ld, c); lo.location = (L / 2 - 0.5, 0, 0.9)
    parts.append(lo)
    return group(name, parts, c, loc, rot)


# ---------------- stump ----------------
def stump_mesh(name="FC_SM_Stump", R=0.55, Hh=0.6, seed=0):
    cu = bpy.data.curves.new(name + "_c", 'CURVE')
    cu.dimensions = '3D'; cu.bevel_depth = 1.0; cu.bevel_resolution = 3; cu.use_fill_caps = True
    T.tube(cu, [Vector((0, 0, -0.2)), Vector((0, 0, Hh))], R, R * 0.95, n=2)
    r = random.Random(seed)
    for k in range(5):
        a = 2 * math.pi * k / 5 + r.uniform(-.3, .3)
        T.tube(cu, [Vector((math.cos(a) * R * 0.5, math.sin(a) * R * 0.5, Hh * 0.6)),
                    Vector((math.cos(a) * R * 1.1, math.sin(a) * R * 1.1, 0.05)),
                    Vector((math.cos(a) * R * 1.7, math.sin(a) * R * 1.7, -0.15))], R * 0.45, R * 0.12, n=3)
    o = new_obj(name + "_t", cu, KC())
    bpy.context.view_layer.update()
    me = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(o); bpy.data.curves.remove(cu)
    s = new_obj(name, me, KC())
    remesh(s, 0.035)
    # flat cut top with slight bevel, bark grooves
    for v in s.data.vertices:
        p = v.co
        if p.z > Hh - 0.02:
            p.z = Hh + 0.01 * noise.noise(p * 5)
        else:
            rr = Vector((p.x, p.y, 0))
            if rr.length > 0.05:
                a = math.atan2(p.y, p.x)
                p += rr.normalized() * 0.025 * (1 - abs(math.sin(a * 9 + p.z * 2)))
    s.data.update()
    decimate(s, 0.15)
    smooth(s, 45)
    vc = vcol_layer(s.data)
    for v in s.data.vertices:
        p = v.co
        if v.normal.z > 0.85 and p.z > Hh - 0.05:
            rr = Vector((p.x, p.y)).length
            ring = 0.5 + 0.5 * math.sin(rr * 55)
            col = lerp((0.42, 0.27, 0.13), (0.55, 0.38, 0.19), ring)
            col = lerp((0.20, 0.10, 0.05), col, smoothstep(R * 0.98, R * 0.85, rr))
        else:
            t = 0.5 + 0.5 * noise.noise(p * 4)
            col = lerp((0.07, 0.04, 0.025), (0.17, 0.10, 0.055), t)
            col = lerp(col, (0.06, 0.12, 0.02), smoothstep(0.1, -0.1, p.z) * 0.6)
        vc.data[v.index].color = (*col, 1)
    set_mat(s, vmat("FC_M_Stump", 0.8))
    return s


# ---------------- cooking tripod + pot ----------------
def cook_tripod(name, c, loc, rot=0.0):
    parts = []
    lg = bpy.data.objects.get("FC_SM_TripodLeg") or log_mesh("FC_SM_TripodLeg", L=2.3, R=0.06, seed=9)
    for side in (-1, 1):
        for s2 in (-1, 1):
            parts.append(inst(lg, f"{name}_leg", c, loc=(side * 1.1, s2 * 0.45, -0.05), rot=(s2 * 0.2, 0, 0)))
    bar = bpy.data.objects.get("FC_SM_TripodBar") or log_mesh("FC_SM_TripodBar", L=2.7, R=0.05, seed=10)
    parts.append(inst(bar, f"{name}_bar", c, loc=(-1.35, 0, 2.12), rot=(0, math.pi / 2, 0)))
    parts.append(rope(c, [Vector((0, 0, 2.1)), Vector((0, 0.01, 1.55))], 0.015, name + "_chain"))
    pot = lathe(name + "_Pot", [(0, 0.0), (0.25, 0.02), (0.38, 0.12), (0.42, 0.3), (0.38, 0.5), (0.36, 0.56), (0.41, 0.6), (0.39, 0.63), (0.33, 0.58), (0.33, 0.52), (0, 0.5)], seg=28, c=c)
    smooth(pot, 40)
    solid_col(pot, (0.06, 0.055, 0.05))
    set_mat(pot, vmat("FC_M_Iron", 0.45, metal=0.85))
    pot.location = (0, 0, 0.9)
    parts.append(pot)
    bpy.ops.mesh.primitive_torus_add(major_radius=0.38, minor_radius=0.015, major_segments=24, minor_segments=6)
    hd = bpy.context.active_object
    for cc in hd.users_collection: cc.objects.unlink(hd)
    c.objects.link(hd); hd.name = name + "_Handle"
    hd.rotation_euler = (math.pi / 2, 0, 0); hd.location = (0, 0, 1.55); hd.scale = (1, 1.3, 1)
    set_mat(hd, pot.active_material); solid_col(hd, (0.06, 0.055, 0.05))
    parts.append(hd)
    # stew surface
    st = lathe(name + "_Stew", [(0, 0.53), (0.33, 0.53), (0.33, 0.5), (0, 0.5)], seg=20, c=c)
    solid_col(st, (0.30, 0.16, 0.05)); set_mat(st, vmat("FC_M_Stew", 0.3))
    st.location = (0, 0, 0.9)
    parts.append(st)
    return group(name, parts, c, loc, rot)


# ---------------- banner ----------------
def acorn_banner(name, c, loc, rot=0.0, Wd=0.9, Hd=1.5):
    parts = []
    nx, ny = 10, 16
    bm = bmesh.new()
    g = []
    for j in range(ny + 1):
        v_ = j / ny
        row = []
        for i in range(nx + 1):
            u = i / nx
            x = (u - 0.5) * Wd
            z = -v_ * Hd
            # swallow-tail notch at the bottom
            if v_ > 0.82:
                z += (1 - abs(u - 0.5) * 2) * (v_ - 0.82) * Hd * 0.9
            y = 0.06 * math.sin(u * 3.0 + v_ * 2.0) * v_ + 0.04 * v_ * v_
            row.append(bm.verts.new((x, y, z)))
        g.append(row)
    for j in range(ny):
        for i in range(nx):
            bm.faces.new((g[j][i], g[j][i + 1], g[j + 1][i + 1], g[j + 1][i]))
    me = bpy.data.meshes.new(name + "_Cloth"); bm.to_mesh(me); bm.free()
    cl = new_obj(name + "_Cloth", me, c)
    so = cl.modifiers.new("s", "SOLIDIFY"); so.thickness = 0.02
    ss = cl.modifiers.new("ss", "SUBSURF"); ss.levels = 2
    apply_mods(cl); smooth(cl, 80)
    vc = vcol_layer(cl.data)
    for v in cl.data.vertices:
        x, z = v.co.x / Wd, (v.co.z / Hd) + 0.42     # emblem centre ~ 42% down
        # acorn emblem: nut ellipse + cap band
        nut = (x / 0.24) ** 2 + ((z + 0.05) / 0.26) ** 2 < 1.0 and z < 0.08
        cap = (x / 0.27) ** 2 + ((z - 0.1) / 0.11) ** 2 < 1.0
        stem = abs(x) < 0.025 and 0.18 < z < 0.27
        border = abs(x) > 0.42
        if nut:
            col = (0.80, 0.55, 0.25)
        elif cap or stem:
            col = (0.55, 0.32, 0.14)
        elif border:
            col = (0.75, 0.48, 0.15)
        else:
            col = (0.42, 0.06, 0.03)
        t = 0.9 + 0.1 * noise.noise(v.co * 6)
        vc.data[v.index].color = (col[0] * t, col[1] * t, col[2] * t, 1)
    set_mat(cl, vmat("FC_M_Banner", 0.9, 0.1))
    cl.location = (0, 0, 2.55)
    parts.append(cl)
    post = bpy.data.objects.get("FC_SM_BannerPost") or log_mesh("FC_SM_BannerPost", L=2.8, R=0.07, seed=12)
    parts.append(inst(post, name + "_post", c, loc=(-0.65, 0, -0.1)))
    bar = bpy.data.objects.get("FC_SM_BannerBar") or log_mesh("FC_SM_BannerBar", L=1.5, R=0.04, seed=13)
    parts.append(inst(bar, name + "_bar", c, loc=(-0.75, 0, 2.6), rot=(0, math.pi / 2, 0)))
    return group(name, parts, c, loc, rot)


# ---------------- backpack + bedroll ----------------
def backpack(name, c, loc, rot=0.0):
    parts = []
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=(0.55, 0.35, 0.7), verts=bm.verts)
    me = bpy.data.meshes.new(name + "_Body"); bm.to_mesh(me); bm.free()
    b = new_obj(name + "_Body", me, c)
    bv = b.modifiers.new("bv", "BEVEL"); bv.width = 0.12; bv.segments = 4
    rm = b.modifiers.new("rm", "REMESH"); rm.mode = 'VOXEL'; rm.voxel_size = 0.025
    apply_mods(b)
    for v in b.data.vertices:
        v.co.z += 0.35
        v.co += v.normal * 0.02 * noise.noise(v.co * 6)
        if v.co.z < 0.1:
            v.co.x *= 1.06; v.co.y *= 1.05      # slumped bottom
    b.data.update(); smooth(b, 60)
    solid_col(b, (0.30, 0.08, 0.04))
    lm = vmat("FC_M_Leather", 0.6)
    add_bump(lm, scale=30, strength=0.2, detail=3, dist=0.005) if not lm.node_tree.nodes.get("Bump") else None
    set_mat(b, lm)
    parts.append(b)
    # flap
    fl = lathe(name + "_Flap", [(0, 0.04), (0.2, 0.035), (0.29, 0.0), (0, -0.01)], seg=24, c=c)
    fl.scale = (1.0, 0.65, 1.0); fl.location = (0, 0.0, 0.72)
    solid_col(fl, (0.36, 0.11, 0.05)); set_mat(fl, lm); parts.append(fl)
    for x in (-0.13, 0.13):          # buckle straps
        bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1.0)
        bmesh.ops.scale(bm, vec=(0.06, 0.02, 0.45), verts=bm.verts)
        me = bpy.data.meshes.new(name + "_strap"); bm.to_mesh(me); bm.free()
        s = new_obj(name + "_strap", me, c)
        s.location = (x, -0.185, 0.55)
        solid_col(s, (0.16, 0.06, 0.03)); set_mat(s, lm); parts.append(s)
    # bedroll on top
    br = bpy.data.objects.get("FC_SM_Bedroll") or bedroll_mesh()
    parts.append(inst(br, name + "_roll", c, loc=(0, 0.02, 0.86), rot=(0, math.pi / 2, 0), sc=(0.85, 0.85, 0.85)))
    return group(name, parts, c, loc, rot)


def bedroll_mesh(name="FC_SM_Bedroll", L=0.8, R=0.13):
    prof = [(0, L / 2), (R * 0.6, L / 2), (R * 0.95, L / 2 - 0.02), (R, L / 2 - 0.08), (R, -L / 2 + 0.08), (R * 0.95, -L / 2 + 0.02), (R * 0.6, -L / 2), (0, -L / 2)]
    o = lathe(name, prof, seg=18, c=KC())
    vc = vcol_layer(o.data)
    for v in o.data.vertices:
        stripe = int((v.co.z + L / 2) / L * 6) % 2
        col = (0.55, 0.45, 0.30) if stripe else (0.40, 0.25, 0.12)
        if abs(abs(v.co.z) - 0.22) < 0.03:
            col = (0.12, 0.06, 0.03)                      # tie straps
        vc.data[v.index].color = (*col, 1)
    smooth(o, 60)
    set_mat(o, vmat("FC_M_Canvas", 0.95, 0.25))
    return o


# ---------------- barrel, crate, mug ----------------
def barrel_mesh(name="FC_SM_Barrel", Hh=1.0, R=0.42):
    prof = [(0, Hh)]
    for i in range(9):
        t = i / 8
        prof.append((R * (0.86 + 0.14 * math.sin(math.pi * t)), Hh * (1 - t)))
    prof.append((0, 0))
    o = lathe(name, prof, seg=24, c=KC())
    for v in o.data.vertices:
        if 0.01 < v.co.z < Hh - 0.01:
            a = math.atan2(v.co.y, v.co.x)
            rr = Vector((v.co.x, v.co.y, 0))
            v.co += rr.normalized() * 0.012 * (abs(math.sin(a * 12)) - 0.5)
    smooth(o, 35)
    vc = vcol_layer(o.data)
    for v in o.data.vertices:
        z = v.co.z / Hh
        hoop = min(abs(z - 0.12), abs(z - 0.88), abs(z - 0.35), abs(z - 0.65)) < 0.025
        a = math.atan2(v.co.y, v.co.x)
        stave = 0.85 + 0.15 * ((int((a + 4) * 12 / math.pi) % 3) / 2)
        col = (0.07, 0.065, 0.06) if hoop else (0.32 * stave, 0.18 * stave, 0.08 * stave)
        if v.normal.z > 0.9 and z > 0.95:
            col = (0.38, 0.24, 0.12)
        vc.data[v.index].color = (*col, 1)
    set_mat(o, vmat("FC_M_Props", 0.7))
    return o


def crate_mesh(name="FC_SM_Crate", s=0.6):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=s)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = new_obj(name, me, KC())
    bv = o.modifiers.new("b", "BEVEL"); bv.width = 0.03; bv.segments = 2
    apply_mods(o)
    for v in o.data.vertices:
        v.co.z += s / 2
    smooth(o, 35)
    vc = vcol_layer(o.data)
    for v in o.data.vertices:
        p = v.co
        edge = max(abs(p.x), abs(p.y)) > s / 2 - 0.05 and (abs(p.x) > s / 2 - 0.05 or abs(p.y) > s / 2 - 0.05)
        plank = int((p.z / s) * 4) % 2
        col = (0.25, 0.15, 0.07) if plank else (0.32, 0.20, 0.10)
        if edge:
            col = (0.18, 0.10, 0.05)
        vc.data[v.index].color = (*col, 1)
    set_mat(o, vmat("FC_M_Props", 0.7))
    return o


def mug_mesh(name="FC_SM_Mug"):
    o = lathe(name, [(0, 0.0), (0.07, 0.0), (0.075, 0.13), (0.065, 0.135), (0.06, 0.02), (0, 0.02)], seg=16, c=KC())
    smooth(o, 40)
    solid_col(o, (0.35, 0.30, 0.26))
    set_mat(o, vmat("FC_M_Iron", 0.45, metal=0.85))
    return o


# ---------------- rope fence ----------------
def rope_fence(name, c, pts, ground):
    post = bpy.data.objects.get("FC_SM_FencePost") or log_mesh("FC_SM_FencePost", L=1.0, R=0.07, seed=14)
    tops = []
    for i, p in enumerate(pts):
        z = ground(p[0], p[1])
        o = inst(post, f"{name}_p{i}", c, loc=(p[0], p[1], z - 0.15), rot=(random.uniform(-.06, .06), random.uniform(-.06, .06), 0))
        tops.append(Vector((p[0], p[1], z + 0.72)))
    for a, b in zip(tops, tops[1:]):
        rope(c, catenary(a, b, 0.18, 10), 0.025, f"{name}_r")


# ---------------- the acorn (quest item) ----------------
def acorn(name, c, loc, rot=(0, 0, 0), size=1.0):
    parts = []
    nut = lathe(name + "_Nut", [(0, -0.55), (0.12, -0.53), (0.28, -0.42), (0.38, -0.2), (0.4, 0.05), (0.37, 0.2), (0, 0.22)], seg=32, c=c)
    remesh(nut, 0.02); smooth(nut, 80)
    vc = vcol_layer(nut.data)
    for v in nut.data.vertices:
        t = 0.5 + 0.5 * noise.noise(Vector((v.co.x * 3, v.co.y * 3, v.co.z * 12)))
        col = lerp((0.30, 0.14, 0.04), (0.55, 0.30, 0.09), t)
        col = lerp(col, (0.20, 0.10, 0.04), smoothstep(-0.45, -0.55, v.co.z))       # dark tip
        col = lerp(col, (0.62, 0.45, 0.20), smoothstep(0.12, 0.2, v.co.z) * 0.6)      # pale band under cap
        vc.data[v.index].color = (*col, 1)
    nm = vmat("FC_M_AcornNut", 0.28, 0.05)
    set_mat(nut, nm)
    parts.append(nut)
    cap = lathe(name + "_Cap", [(0, 0.42), (0.12, 0.41), (0.32, 0.33), (0.45, 0.18), (0.46, 0.1), (0.4, 0.08), (0.36, 0.16), (0, 0.2)], seg=32, c=c)
    remesh(cap, 0.018)
    for v in cap.data.vertices:     # scaly cap
        if v.normal.z > -0.3:
            a = math.atan2(v.co.y, v.co.x)
            band = (v.co.z * 30) % 1.0
            sc = abs(math.sin(a * 14 + int(v.co.z * 30) * 0.8))
            v.co += v.normal * 0.025 * smoothstep(0.1, 0.7, band) * (0.5 + 0.5 * sc)
    cap.data.update(); decimate(cap, 0.35); smooth(cap, 50)
    vc = vcol_layer(cap.data)
    for v in cap.data.vertices:
        t = 0.5 + 0.5 * noise.noise(v.co * 15)
        vc.data[v.index].color = (*lerp((0.16, 0.10, 0.05), (0.33, 0.23, 0.12), t), 1)
    set_mat(cap, vmat("FC_M_AcornCap", 0.85))
    parts.append(cap)
    stem = rope(c, [Vector((0, 0, 0.4)), Vector((0.02, 0.01, 0.52)), Vector((0.07, 0, 0.58))], 0.03, name + "_Stem")
    solid_col(stem, (0.2, 0.12, 0.06)); set_mat(stem, cap.active_material)
    parts.append(stem)
    g_ = group(name, parts, c, loc)
    g_.rotation_euler = rot
    g_.scale = (size, size, size)
    return g_
