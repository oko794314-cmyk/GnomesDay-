# Chiselled clay boulders (modelled kit pieces) + cliff dressing (placement logic)
import bpy, bmesh, math, random
from mathutils import Vector, Matrix, Euler, noise
from h import *


def boulder_mesh(name, seed, cuts=(8, 12), squash=(1.0, 0.8, 0.65), bevel=0.07):
    r = random.Random(seed)
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=3, radius=1.0)
    off = Vector((r.random() * 50, r.random() * 50, r.random() * 50))
    sx, sy, sz = squash[0] * r.uniform(0.9, 1.15), squash[1] * r.uniform(0.85, 1.15), squash[2] * r.uniform(0.85, 1.2)
    for v in bm.verts:
        p = v.co
        p.x *= sx; p.y *= sy; p.z *= sz
        p += p.normalized() * 0.18 * noise.noise(p * 1.3 + off)
    # chisel with random planes
    n_cuts = r.randint(*cuts)
    for i in range(n_cuts):
        # bias normals toward sides/top for a stratified look
        th = r.uniform(0, 2 * math.pi)
        ph = r.uniform(-0.9, 1.0)
        n = Vector((math.cos(th) * math.sqrt(1 - ph * ph), math.sin(th) * math.sqrt(1 - ph * ph), ph))
        ext = max(abs(n.x) * sx, abs(n.y) * sy, abs(n.z) * sz)
        d = ext * r.uniform(0.62, 0.86)
        geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
        res = bmesh.ops.bisect_plane(bm, geom=geom, plane_co=n * d, plane_no=n, clear_outer=True)
        edges = [e for e in res['geom_cut'] if isinstance(e, bmesh.types.BMEdge)]
        if edges:
            try:
                bmesh.ops.edgeloop_fill(bm, edges=edges)
            except Exception:
                bmesh.ops.holes_fill(bm, edges=edges, sides=0)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.01)
    bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(3), verts=bm.verts, edges=bm.edges)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    return me


def make_kit(prefix="SM_Boulder", n=10, c=None, mat_name="M_Rock"):
    c = c or coll("KIT_ROCKS")
    for o in list(c.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    m = rock_material(mat_name)
    objs = []
    for i in range(n):
        sq = [(1.0, 0.8, 0.6), (1.0, 0.9, 0.8), (1.2, 0.7, 0.45), (0.9, 0.85, 1.0)][i % 4]
        me = boulder_mesh(f"{prefix}_{i:02d}", seed=100 + i * 7, squash=sq)
        o = new_obj(f"{prefix}_{i:02d}", me, c)
        bv = o.modifiers.new("bev", "BEVEL")
        bv.width = 0.06
        bv.segments = 2
        bv.limit_method = 'ANGLE'
        bv.angle_limit = math.radians(25)
        bv.harden_normals = True
        apply_mods(o)
        o.data.validate()
        smooth(o, 30)
        rock_vcol(o, seed=i)
        set_mat(o, m)
        o.location = (i * 3.0, -60, 0)
        objs.append(o)
    c.hide_render = True
    c.hide_viewport = False
    return objs


def rock_vcol(o, seed=0):
    me = o.data
    vc = vcol_layer(me)
    off = Vector((seed * 3.1, seed * 1.7, seed * 2.3))
    for v in me.vertices:
        p = v.co
        n = v.normal
        t = clamp(noise.noise(p * 0.8 + off) * 0.6 + 0.5)
        base = lerp((0.055, 0.058, 0.065), (0.15, 0.135, 0.115), t)
        # top faces lighter/warm (sun-bleached), undersides dark
        base = lerp(base, (0.20, 0.175, 0.14), 0.3 * clamp(n.z))
        base = lerp(base, (base[0] * 0.5, base[1] * 0.52, base[2] * 0.6), clamp(-n.z) * 0.7)
        # moss on up-facing
        mn = noise.noise(p * 1.7 + off) * 0.5 + 0.5
        moss = smoothstep(0.55, 0.85, n.z + 0.3 * mn) * 0.85
        mc = lerp((0.035, 0.075, 0.012), (0.085, 0.15, 0.022), mn)
        col = lerp(base, mc, moss)
        vc.data[v.index].color = (*col, 1)


def rock_material(name="M_Rock"):
    m = bpy.data.materials.get(name)
    if m:
        return m
    m = mat(name, rough=0.82, vcol="Col")
    nt = m.node_tree
    b = nt.nodes["Principled BSDF"]
    # subtle grain + small chips, keeps the clay feel
    tex = nt.nodes.new("ShaderNodeTexNoise")
    tex.inputs["Scale"].default_value = 9.0
    tex.inputs["Detail"].default_value = 8.0
    vor = nt.nodes.new("ShaderNodeTexVoronoi")
    vor.feature = "DISTANCE_TO_EDGE"
    vor.inputs["Scale"].default_value = 2.5
    mr = nt.nodes.new("ShaderNodeMapRange")
    mr.inputs["From Min"].default_value = 0.0
    mr.inputs["From Max"].default_value = 0.06
    nt.links.new(vor.outputs["Distance"], mr.inputs["Value"])
    mx = nt.nodes.new("ShaderNodeMath")
    mx.operation = "MULTIPLY_ADD"
    mx.inputs[1].default_value = 0.25
    nt.links.new(tex.outputs["Fac"], mx.inputs[0])
    nt.links.new(mr.outputs["Result"], mx.inputs[2])
    bp = nt.nodes.new("ShaderNodeBump")
    bp.inputs["Strength"].default_value = 0.35
    bp.inputs["Distance"].default_value = 0.05
    nt.links.new(mx.outputs[0], bp.inputs["Height"])
    nt.links.new(bp.outputs["Normal"], b.inputs["Normal"])
    return m


def instance(src, name, loc, rot, scale, c):
    o = bpy.data.objects.new(name, src.data)
    o.location = loc
    o.rotation_euler = rot
    o.scale = scale
    c.objects.link(o)
    return o


def dress_cliff(core, kit, c, seed=1, min_d=2.4, smin=1.6, smax=3.6, zmax=-0.7, count=400, embed=0.45, zcap=-0.5):
    """Place kit boulders over the steep faces of a core mesh."""
    r = random.Random(seed)
    me = core.data
    mw = core.matrix_world
    cands = []
    for p in me.polygons:
        if p.normal.z < 0.55 and p.center.z < zmax:
            cands.append((p.center.copy(), p.normal.copy(), p.area))
    r.shuffle(cands)
    placed = []
    for (co, n, a) in cands:
        if len(placed) >= count:
            break
        s = r.uniform(smin, smax)
        # bigger boulders lower, smaller near the rim
        if co.z > -3:
            s *= 0.8
        if any((co - q).length < (s + qs) * 0.5 * min_d / 2.4 for q, qs in placed):
            continue
        placed.append((co, s))
        src = r.choice(kit)
        hz = Vector((n.x, n.y, 0)).normalized() if Vector((n.x, n.y, 0)).length > 1e-3 else Vector((1, 0, 0))
        yaw = math.atan2(hz.y, hz.x)
        rot = Euler((r.uniform(-0.25, 0.25), r.uniform(-0.2, 0.2) - (1 - abs(n.z)) * 0.0, yaw + r.uniform(-0.6, 0.6)))
        loc = mw @ (co - n * s * embed)
        sc = (s * r.uniform(1.0, 1.5), s * r.uniform(0.8, 1.1), s * r.uniform(0.4, 0.65))
        if loc.z + sc[2] * 0.75 > zcap:
            placed.pop()
            continue
        instance(src, f"{core.name}_rk{len(placed):03d}", loc, rot, sc, c)
    print("boulders", len(placed))
    return placed
