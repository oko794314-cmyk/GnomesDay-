# Modelled props: planks, posts, rope bridge, gnome house, mushrooms, lanterns, campfire, tent
import bpy, bmesh, math, random
from mathutils import Vector, Matrix, Euler, noise
from h import *
import tree as T


# ---------------- materials ----------------
def wood_mat(name="M_Wood", c0=(0.16, 0.085, 0.04), c1=(0.32, 0.19, 0.09)):
    m = bpy.data.materials.get(name)
    if m:
        return m
    m = mat(name, rough=0.8)
    nt = m.node_tree
    b = nt.nodes["Principled BSDF"]
    tc = nt.nodes.new("ShaderNodeTexCoord")
    mp = nt.nodes.new("ShaderNodeMapping")
    mp.inputs["Scale"].default_value = (1.0, 14.0, 14.0)
    nt.links.new(tc.outputs["Object"], mp.inputs["Vector"])
    ns = nt.nodes.new("ShaderNodeTexNoise")
    ns.inputs["Scale"].default_value = 2.0
    ns.inputs["Detail"].default_value = 8
    ns.inputs["Distortion"].default_value = 0.6
    nt.links.new(mp.outputs["Vector"], ns.inputs["Vector"])
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].color = (*c0, 1)
    ramp.color_ramp.elements[1].color = (*c1, 1)
    nt.links.new(ns.outputs["Fac"], ramp.inputs[0])
    vc = nt.nodes.new("ShaderNodeVertexColor")
    vc.layer_name = "Col"
    mul = nt.nodes.new("ShaderNodeMix")
    mul.data_type = 'RGBA'
    mul.blend_type = 'MULTIPLY'
    mul.inputs["Factor"].default_value = 1.0
    nt.links.new(ramp.outputs["Color"], mul.inputs[6])
    nt.links.new(vc.outputs["Color"], mul.inputs[7])
    nt.links.new(mul.outputs[2], b.inputs["Base Color"])
    bp = nt.nodes.new("ShaderNodeBump")
    bp.inputs["Strength"].default_value = 0.4
    bp.inputs["Distance"].default_value = 0.01
    nt.links.new(ns.outputs["Fac"], bp.inputs["Height"])
    nt.links.new(bp.outputs["Normal"], b.inputs["Normal"])
    return m


def white_vcol(o, val=1.0, ao=True):
    vc = vcol_layer(o.data)
    zmin = min(v.co.z for v in o.data.vertices) if o.data.vertices else 0
    for v in o.data.vertices:
        k = val
        vc.data[v.index].color = (k, k, k, 1)


def kit_coll():
    c = coll({"ForestCamp": "FC_KIT_PROPS", "MistMarsh": "MM_KIT_PROPS"}.get(bpy.context.scene.name, "KIT_PROPS"))
    c.hide_render = True
    return c


# ---------------- plank ----------------
def plank_mesh(name, L=1.7, W=0.34, H=0.08, seed=0):
    r = random.Random(seed)
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=(L, W, H), verts=bm.verts)
    # subdivide along length for warp & chipped ends
    edges = [e for e in bm.edges if abs((e.verts[0].co - e.verts[1].co).x) > 0.5]
    bmesh.ops.subdivide_edges(bm, edges=edges, cuts=6, use_grid_fill=True)
    for v in bm.verts:
        x = v.co.x / L
        v.co.z += 0.03 * math.sin(x * 3.0 + seed) + 0.012 * noise.noise(v.co * 6 + Vector((seed, 0, 0)))
        v.co.y *= 1.0 + 0.06 * noise.noise(Vector((x * 3, seed, 0)))
        if abs(x) > 0.45:   # chipped ends
            v.co.x -= math.copysign(r.uniform(0, 0.05), x)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = new_obj(name, me, kit_coll())
    bv = o.modifiers.new("b", "BEVEL")
    bv.width = 0.018
    bv.segments = 2
    bv.harden_normals = True
    apply_mods(o)
    smooth(o, 35)
    vc = vcol_layer(o.data)
    for v in o.data.vertices:
        t = 0.75 + 0.25 * noise.noise(v.co * 3 + Vector((seed, 1, 2)))
        vc.data[v.index].color = (t, t * 0.97, t * 0.94, 1)
    set_mat(o, wood_mat())
    return o


def log_mesh(name, L=2.0, R=0.16, seed=0, bark=True):
    """Round log / post with soft bevelled top and slight bend."""
    prof = [(0, L), (R * 0.75, L), (R * 0.97, L - 0.04), (R, L - 0.12)]
    for i in range(1, 8):
        z = L - 0.12 - (L - 0.12) * i / 7
        prof.append((R * (1 + 0.06 * math.sin(i * 1.7 + seed)), z))
    prof.append((0, 0))
    o = lathe(name, prof, seg=14, c=kit_coll())
    for v in o.data.vertices:
        h = v.co.z / L
        v.co.x += 0.06 * math.sin(h * 2.0 + seed) * L / 2
        q = Vector((v.co.x * 6, v.co.y * 6, v.co.z * 1.2 + seed))
        rr = Vector((v.co.x, v.co.y, 0))
        if rr.length > 0.02 and 0.02 < v.co.z < L - 0.05:
            v.co += rr.normalized() * 0.018 * noise.noise(q)
    smooth(o, 50)
    vc = vcol_layer(o.data)
    for v in o.data.vertices:
        top = v.co.z > L - 0.06
        t = 0.55 + 0.2 * noise.noise(v.co * 2 + Vector((seed, 0, 0)))
        c = (t * 1.25, t * 1.05, t * 0.8) if top else (t, t * 0.95, t * 0.9)
        vc.data[v.index].color = (*c, 1)
    set_mat(o, wood_mat())
    return o


def rope_mat():
    m = bpy.data.materials.get("M_Rope")
    if m:
        return m
    m = mat("M_Rope", (0.36, 0.26, 0.14), rough=0.9)
    add_bump(m, scale=40.0, strength=0.5, detail=2, dist=0.01)
    return m


def rope(c, pts, r=0.035, name="Rope"):
    cu = bpy.data.curves.new(name, 'CURVE')
    cu.dimensions = '3D'
    cu.bevel_depth = r
    cu.bevel_resolution = 1
    sp = cu.splines.new('POLY')
    sp.points.add(len(pts) - 1)
    for p, co in zip(sp.points, pts):
        p.co = (co.x, co.y, co.z, 1)
    o = new_obj(name + "_c", cu, c)
    bpy.context.view_layer.update()
    me = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(o)
    bpy.data.curves.remove(cu)
    ob = new_obj(name, me, c)
    smooth(ob, 60)
    set_mat(ob, rope_mat())
    return ob


def catenary(p0, p1, sag, n):
    out = []
    for i in range(n + 1):
        t = i / n
        p = p0.lerp(p1, t)
        p.z -= sag * 4 * t * (1 - t)
        out.append(p)
    return out


def rope_bridge(name, p0, p1, sag=1.2, width=1.7, c=None, seed=1):
    c = c or coll("BRIDGE")
    r = random.Random(seed)
    p0, p1 = Vector(p0), Vector(p1)
    kit = [plank_mesh(f"SM_Plank_{i}", L=width, seed=i * 3 + 1) for i in range(4)]
    post = log_mesh("SM_Post", L=2.1, R=0.15, seed=2)
    d = p1 - p0
    hz = Vector((d.x, d.y, 0)).normalized()
    side = Vector((-hz.y, hz.x, 0))
    yaw = math.atan2(hz.y, hz.x)
    span = d.length
    n = int(span / 0.42)
    deck = catenary(p0, p1, sag, n)
    for i, p in enumerate(deck):
        if 0 < i < n and r.random() < 0.0:   # (no missing planks: the gnome capsule would drop through)
            continue        # a missing plank: adds danger
        nx = deck[min(i + 1, n)] - deck[max(i - 1, 0)]
        pitch = math.atan2(nx.z, Vector((nx.x, nx.y, 0)).length)
        o = bpy.data.objects.new(f"{name}_plank{i:02d}", r.choice(kit).data)
        o.location = p + side * r.uniform(-0.05, 0.05)
        o.rotation_euler = Euler((-pitch + r.uniform(-0.03, 0.03), r.uniform(-0.03, 0.03), yaw + math.pi / 2 + r.uniform(-0.06, 0.06)))
        c.objects.link(o)
    # stringers under planks (two thin ropes), railings
    for s in (-1, 1):
        off = side * (width * 0.45 * s)
        rope(c, [p + off + Vector((0, 0, -0.07)) for p in deck], 0.04, f"{name}_under{s}")
        rail = catenary(p0 + off * 1.05 + Vector((0, 0, 1.05)), p1 + off * 1.05 + Vector((0, 0, 1.05)), sag * 0.85, n)
        rope(c, rail, 0.045, f"{name}_rail{s}")
        for i in range(0, n + 1, 3):
            rope(c, [deck[i] + off, rail[i]], 0.022, f"{name}_hang{s}_{i}")
        for e, pe in ((0, p0), (1, p1)):
            o = bpy.data.objects.new(f"{name}_post{s}{e}", post.data)
            o.location = pe + off * 1.1 + hz * (-0.3 if e == 0 else 0.3) + Vector((0, 0, -0.6))
            o.rotation_euler = (r.uniform(-0.08, 0.08), r.uniform(-0.08, 0.08), r.uniform(0, 6))
            c.objects.link(o)
    return c


# ---------------- gnome house ----------------
def stone_wall_vcol(o, seed=0):
    vc = vcol_layer(o.data)
    for v in o.data.vertices:
        d, _ = noise.voronoi(Vector((v.co.x * 2.2, v.co.y * 2.2, v.co.z * 3.0)) + Vector((seed, 0, 0)), distance_metric='DISTANCE')
        edge = smoothstep(0.0, 0.12, d[1] - d[0])
        t = 0.5 + 0.5 * noise.noise(v.co * 3 + Vector((0, seed, 0)))
        stone = lerp((0.16, 0.15, 0.14), (0.30, 0.28, 0.25), t)
        col = lerp((0.06, 0.055, 0.05), stone, edge)
        vc.data[v.index].color = (*col, 1)


def gnome_house(name, loc, rot=0.0, c=None, seed=4):
    c = c or coll("HOUSE")
    r = random.Random(seed)
    loc = Vector(loc)
    parts = []
    # stone base: slightly barrel-shaped, stones displaced per voronoi cell
    prof = [(0, 2.3), (1.55, 2.3), (1.7, 2.2), (1.85, 1.6), (1.9, 0.9), (1.95, 0.3), (2.05, 0.0), (2.05, -0.5), (0, -0.5)]
    base = lathe(name + "_Base", prof, seg=40, c=c)
    remesh(base, 0.07)
    for v in base.data.vertices:
        p = v.co
        rr = Vector((p.x, p.y, 0))
        if rr.length > 1.2 and p.z < 2.25:
            d, _ = noise.voronoi(Vector((p.x * 2.2, p.y * 2.2, p.z * 3.0)) + Vector((seed, 0, 0)), distance_metric='DISTANCE')
            bulge = smoothstep(0.0, 0.18, d[1] - d[0])
            p += rr.normalized() * (bulge * 0.09 - 0.03)
    base.data.update()
    decimate(base, 0.25)
    smooth(base, 40)
    stone_wall_vcol(base, seed)
    set_mat(base, bpy.data.materials.get("M_Rock"))
    parts.append(base)
    # roof: droopy cone with shingle rings and bent tip
    rp = [(0, 5.6)]
    for i in range(1, 15):
        t = i / 14
        z = 5.6 - 3.8 * t
        rad = 2.65 * (t ** 0.85)
        rp.append((rad, z))
    rp += [(2.75, 1.72), (2.6, 1.6), (1.5, 1.95), (0, 2.0)]
    roof = lathe(name + "_Roof", rp, seg=40, c=c)
    remesh(roof, 0.06)
    for v in roof.data.vertices:
        p = v.co
        h = (p.z - 1.8) / 3.8
        rr = Vector((p.x, p.y, 0))
        if 0 < h < 1 and rr.length > 0.05:
            ring = (h * 9.0) % 1.0
            sh = smoothstep(0.0, 0.85, ring) * 0.09
            a = math.atan2(p.y, p.x)
            tile = 0.03 * abs(math.sin(a * 11 + int(h * 9) * 1.3))
            p += rr.normalized() * (sh + tile) * (1 - h * 0.5)
        if h > 0.55:
            k = (h - 0.55) / 0.45
            p.x += 1.1 * k * k
            p.z -= 0.5 * k * k
    roof.data.update()
    decimate(roof, 0.3)
    smooth(roof, 45)
    vc = vcol_layer(roof.data)
    for v in roof.data.vertices:
        t = 0.5 + 0.5 * noise.noise(v.co * 1.5 + Vector((seed, 4, 0)))
        col = lerp((0.30, 0.07, 0.035), (0.55, 0.16, 0.06), t)     # terracotta clay
        mn = noise.noise(v.co * 0.9) * 0.5 + 0.5
        col = lerp(col, (0.08, 0.15, 0.03), smoothstep(0.6, 0.9, mn) * 0.7 * smoothstep(3.5, 1.8, v.co.z))
        vc.data[v.index].color = (*col, 1)
    rm = bpy.data.materials.get("M_Roof") or mat("M_Roof", rough=0.7, vcol="Col")
    set_mat(roof, rm)
    parts.append(roof)
    # door: rounded top planks + frame, facing +X
    dw, dh = 0.95, 1.55
    bm = bmesh.new()
    outline = []
    for i in range(13):
        a = math.pi * i / 12
        outline.append((0, math.cos(a) * dw / 2, dh - dw / 2 + math.sin(a) * dw / 2))
    outline = [(0, -dw / 2, 0)] + outline[::-1][::-1] + [(0, dw / 2, 0)]
    outline = [(0, -dw / 2, 0)] + [(0, math.cos(math.pi - math.pi * i / 12) * dw / 2, dh - dw / 2 + math.sin(math.pi * i / 12) * dw / 2) for i in range(13)] + [(0, dw / 2, 0)]
    vs = [bm.verts.new(p) for p in outline]
    f = bm.faces.new(vs)
    ex = bmesh.ops.extrude_face_region(bm, geom=[f])
    for v in [e for e in ex['geom'] if isinstance(e, bmesh.types.BMVert)]:
        v.co.x += 0.12
    me = bpy.data.meshes.new(name + "_Door")
    bm.to_mesh(me)
    bm.free()
    door = new_obj(name + "_Door", me, c)
    bv = door.modifiers.new("b", "BEVEL")
    bv.width = 0.03
    bv.segments = 2
    apply_mods(door)
    smooth(door, 35)
    door.location = (1.88, 0, 0.0)
    white_vcol(door, 0.85)
    set_mat(door, wood_mat("M_DoorWood", (0.12, 0.05, 0.025), (0.30, 0.14, 0.06)))
    parts.append(door)
    # door knob + round window (emissive)
    bpy.ops.mesh.primitive_uv_sphere_add(radius=0.06, segments=10, ring_count=6, location=(2.03, 0.3, 0.8))
    knob = bpy.context.active_object
    for cc in knob.users_collection: cc.objects.unlink(knob)
    c.objects.link(knob); knob.name = name + "_Knob"
    set_mat(knob, mat("M_Brass", (0.6, 0.42, 0.15), rough=0.35, metal=1.0))
    parts.append(knob)
    bpy.ops.mesh.primitive_torus_add(major_radius=0.36, minor_radius=0.07, major_segments=24, minor_segments=8)
    wf = bpy.context.active_object
    for cc in wf.users_collection: cc.objects.unlink(wf)
    c.objects.link(wf); wf.name = name + "_WindowFrame"
    wf.rotation_euler = (0, math.radians(90), 0)
    wf.location = (0.55, -1.86, 1.35)
    wf.rotation_euler = (math.radians(90), 0, 0)
    white_vcol(wf, 0.8)
    set_mat(wf, bpy.data.materials["M_DoorWood"])
    parts.append(wf)
    bpy.ops.mesh.primitive_circle_add(radius=0.33, vertices=20, fill_type='TRIFAN')
    gl = bpy.context.active_object
    for cc in gl.users_collection: cc.objects.unlink(gl)
    c.objects.link(gl); gl.name = name + "_WindowGlow"
    gl.rotation_euler = (math.radians(90), 0, 0)
    gl.location = (0.55, -1.84, 1.35)
    set_mat(gl, mat("M_WindowGlow", (1.0, 0.6, 0.25), rough=0.4, emit=(1.0, 0.55, 0.2), emit_str=6.0))
    parts.append(gl)
    # chimney: stacked stones
    ch = lathe(name + "_Chimney", [(0, 1.3), (0.32, 1.3), (0.36, 1.1), (0.3, 0.6), (0.36, 0.0), (0, 0)], seg=16, c=c)
    remesh(ch, 0.05)
    for v in ch.data.vertices:
        p = v.co
        rr = Vector((p.x, p.y, 0))
        if rr.length > 0.1:
            d, _ = noise.voronoi(p * 6, distance_metric='DISTANCE')
            p += rr.normalized() * smoothstep(0, 0.2, d[1] - d[0]) * 0.04
    decimate(ch, 0.3)
    smooth(ch, 40)
    stone_wall_vcol(ch, seed + 3)
    set_mat(ch, bpy.data.materials["M_Rock"])
    ch.location = (-0.9, 0.9, 3.4)
    parts.append(ch)
    # place everything
    root = bpy.data.objects.new(name, None)
    c.objects.link(root)
    root.location = loc
    root.rotation_euler = (0, 0, rot)
    for p in parts:
        p.parent = root
    # warm interior light
    ld = bpy.data.lights.new(name + "_L", 'POINT')
    ld.energy = 120
    ld.color = (1.0, 0.6, 0.3)
    ld.shadow_soft_size = 0.3
    lo = new_obj(name + "_Light", ld, c)
    lo.location = (0.6, -2.3, 1.35)
    lo.parent = root
    return root


# ---------------- mushrooms ----------------
def mushroom(name, c, h=1.6, capR=1.2, seed=0, cap_col=(0.55, 0.05, 0.02)):
    r = random.Random(seed)
    stem = lathe(name + "_Stem", [(0, h), (0.22 * capR, h), (0.26 * capR, h * 0.6), (0.3 * capR, h * 0.2), (0.38 * capR, 0.05), (0.3 * capR, -0.15), (0, -0.15)], seg=16, c=c)
    for v in stem.data.vertices:
        v.co.x += 0.15 * capR * math.sin(v.co.z / h * 2.5 + seed) * (v.co.z / h)
    smooth(stem, 60)
    vc = vcol_layer(stem.data)
    for v in stem.data.vertices:
        t = 0.75 + 0.1 * noise.noise(v.co * 4)
        vc.data[v.index].color = (t, t * 0.95, t * 0.82, 1)
    sm = bpy.data.materials.get("M_MushStem") or mat("M_MushStem", (0.8, 0.76, 0.66), rough=0.6, vcol="Col", sss=0.2)
    set_mat(stem, sm)
    cp = []
    for i in range(10):
        a = (math.pi / 2) * i / 9
        cp.append((capR * math.sin(a), h + 0.55 * capR * math.cos(a)))
    cp += [(capR * 1.02, h - 0.08), (capR * 0.9, h - 0.12), (capR * 0.3, h - 0.02), (0, h)]
    cap = lathe(name + "_Cap", cp, seg=28, c=c)
    remesh(cap, 0.05 * capR)
    off = Vector((seed * 3, 1, 0))
    tilt = Vector((r.uniform(-0.2, 0.2), r.uniform(-0.2, 0.2), 0))
    vc = vcol_layer(cap.data)
    for v in cap.data.vertices:
        p = v.co
        p += v.normal * 0.04 * capR * noise.noise(p * 2 / capR + off)
        p.z += tilt.x * p.x + tilt.y * p.y
    cap.data.update()
    decimate(cap, 0.35)
    smooth(cap, 60)
    vc = vcol_layer(cap.data)
    for v in cap.data.vertices:
        p = v.co
        if v.normal.z < -0.3:
            col = (0.75, 0.68, 0.55)      # gills
        else:
            d, _ = noise.voronoi(p * (2.6 / capR) + off, distance_metric='DISTANCE')
            spot = 1 - smoothstep(0.18, 0.26, d[0])
            t = 0.5 + 0.5 * noise.noise(p * 1.5 / capR)
            base = lerp(cap_col, (cap_col[0] * 1.5, cap_col[1] * 2.5, cap_col[2] * 1.5), t * (v.co.z - h) / (0.55 * capR + 1e-3))
            col = lerp(base, (0.85, 0.82, 0.74), spot)
        vc.data[v.index].color = (*col, 1)
    cm = bpy.data.materials.get("M_MushCap") or mat("M_MushCap", rough=0.45, vcol="Col", sss=0.1)
    set_mat(cap, cm)
    return [stem, cap]


# ---------------- lantern ----------------
def lantern(name, c, loc, rot=0.0, seed=0):
    r = random.Random(seed)
    loc = Vector(loc)
    post = T  # noqa
    cu = bpy.data.curves.new(name + "_pc", 'CURVE')
    cu.dimensions = '3D'
    cu.bevel_depth = 1.0
    cu.bevel_resolution = 3
    cu.use_fill_caps = True
    pts = T.catmull([Vector((0, 0, -0.3)), Vector((0.05, 0, 0.9)), Vector((0.0, 0.02, 1.8)), Vector((0.25, 0, 2.25)), Vector((0.65, 0, 2.2))], 6)
    T.add_tube(cu, pts, [0.09 - 0.04 * i / len(pts) for i in range(len(pts))])
    po = new_obj(name + "_pc", cu, c)
    bpy.context.view_layer.update()
    me = bpy.data.meshes.new_from_object(po.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(po); bpy.data.curves.remove(cu)
    pole = new_obj(name + "_Pole", me, c)
    smooth(pole, 50)
    white_vcol(pole, 0.7)
    set_mat(pole, wood_mat())
    body = lathe(name + "_Body", [(0, 0.05), (0.06, 0.05), (0.07, 0.0), (0.16, -0.06), (0.15, -0.12), (0.13, -0.35), (0.16, -0.4), (0.12, -0.45), (0, -0.45)], seg=12, c=c)
    smooth(body, 40)
    set_mat(body, mat("M_LanternMetal", (0.08, 0.07, 0.06), rough=0.5, metal=0.8))
    glass = lathe(name + "_Glass", [(0, -0.1), (0.125, -0.12), (0.115, -0.36), (0, -0.37)], seg=12, c=c)
    set_mat(glass, mat("M_LanternGlow", (1, 0.7, 0.3), rough=0.3, emit=(1.0, 0.62, 0.22), emit_str=12.0))
    for o in (body, glass):
        o.location = (0.62, 0, 2.15)
    ld = bpy.data.lights.new(name + "_L", 'POINT')
    ld.energy = 40
    ld.color = (1.0, 0.62, 0.28)
    ld.shadow_soft_size = 0.15
    lo = new_obj(name + "_Light", ld, c)
    lo.location = (0.62, 0, 1.92)
    root = bpy.data.objects.new(name, None)
    c.objects.link(root)
    for o in (pole, body, glass, lo):
        o.parent = root
    root.location = loc
    root.rotation_euler = (0, 0, rot)
    return root
