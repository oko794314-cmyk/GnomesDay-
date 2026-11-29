# Camp kit: campfire, tent, sitting logs, waterfall ribbons
import bpy, bmesh, math, random
from mathutils import Vector, Euler, noise
from h import *
from props import log_mesh, rope, lathe


def flame_mat():
    m = bpy.data.materials.get("M_Flame")
    if m:
        return m
    m = bpy.data.materials.new("M_Flame")
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    em = nt.nodes.new("ShaderNodeEmission")
    tc = nt.nodes.new("ShaderNodeTexCoord")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(tc.outputs["Generated"], sep.inputs[0])
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].color = (1.0, 0.45, 0.06, 1)
    ramp.color_ramp.elements[0].position = 0.1
    ramp.color_ramp.elements[1].color = (1.0, 0.08, 0.0, 1)
    ramp.color_ramp.elements[1].position = 0.9
    nt.links.new(sep.outputs["Z"], ramp.inputs[0])
    nt.links.new(ramp.outputs[0], em.inputs["Color"])
    em.inputs["Strength"].default_value = 3.5
    nt.links.new(em.outputs[0], out.inputs["Surface"])
    return m


def campfire(name, c, loc, pebbles, seed=0):
    r = random.Random(seed)
    root = bpy.data.objects.new(name, None)
    c.objects.link(root)
    root.location = Vector(loc)
    for i in range(9):
        a = 2 * math.pi * i / 9 + r.uniform(-0.1, 0.1)
        o = bpy.data.objects.new(f"{name}_st{i}", r.choice(pebbles).data)
        o.location = (math.cos(a) * 0.75, math.sin(a) * 0.75, 0.02)
        s = r.uniform(0.26, 0.34)
        o.scale = (s, s * 0.9, s * 1.4)
        o.rotation_euler = (0, 0, a + r.uniform(-0.4, 0.4))
        c.objects.link(o)
        o.parent = root
    lg = log_mesh("SM_FireLog", L=1.0, R=0.07, seed=7)
    for i in range(5):
        a = 2 * math.pi * i / 5
        o = bpy.data.objects.new(f"{name}_log{i}", lg.data)
        o.location = (math.cos(a) * 0.5, math.sin(a) * 0.5, -0.05)
        o.rotation_euler = (0, math.radians(-38), a)
        c.objects.link(o)
        o.parent = root
    fm = flame_mat()
    for i in range(5):
        h = r.uniform(0.45, 0.95)
        prof = [(0, h)] + [(0.22 * math.sin(math.pi * (1 - t) * 0.9) * (1 - t * 0.2), h * t) for t in (0.85, 0.65, 0.45, 0.25, 0.1)] + [(0.12, 0.0), (0, 0)]
        f = lathe(f"{name}_flame{i}", prof, seg=12, c=c)
        for v in f.data.vertices:
            k = v.co.z / h
            a = k * 2.2 + i
            v.co.x += 0.08 * math.sin(a) * k
            v.co.y += 0.08 * math.cos(a) * k
        smooth(f, 80)
        f.location = (r.uniform(-0.15, 0.15), r.uniform(-0.15, 0.15), 0.05)
        f.scale = (0.9 - i * 0.1, 0.9 - i * 0.1, 1)
        f.rotation_euler = (r.uniform(-0.15, 0.15), r.uniform(-0.15, 0.15), r.uniform(0, 6))
        f.parent = root
        f.visible_shadow = False
        set_mat(f, fm)
    ld = bpy.data.lights.new(name + "_L", 'POINT')
    ld.energy = 450
    ld.color = (1.0, 0.5, 0.18)
    ld.shadow_soft_size = 0.4
    lo = new_obj(name + "_Light", ld, c)
    lo.location = (0, 0, 0.7)
    lo.parent = root
    return root


def tent(name, c, loc, rot=0.0, seed=0, L=2.6, W=2.5, H=1.9):
    nx, ny = 14, 8
    bm = bmesh.new()
    grid = []
    for i in range(nx + 1):
        x = -L / 2 + L * i / nx
        row = []
        for j in range(ny * 2 + 1):
            t = j / (2 * ny)
            y = -W / 2 + W * t
            ridge_sag = 0.12 * math.sin(math.pi * i / nx)
            z = (H - ridge_sag) * (1 - abs(t - 0.5) * 2)
            belly = 0.08 * math.sin(math.pi * (1 - abs(t - 0.5) * 2)) * (0.6 + 0.4 * math.sin(math.pi * i / nx))
            if t != 0.5:
                y -= math.copysign(belly, t - 0.5)
            z -= belly * 0.6
            z += 0.015 * noise.noise(Vector((x * 3, y * 3, seed)))
            row.append(bm.verts.new((x, y, z)))
        grid.append(row)
    for i in range(nx):
        for j in range(ny * 2):
            bm.faces.new((grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1]))
    bm.faces.new([grid[0][j] for j in range(ny * 2 + 1)])
    me = bpy.data.meshes.new(name + "_Cloth")
    bm.to_mesh(me)
    bm.free()
    cl = new_obj(name + "_Cloth", me, c)
    so = cl.modifiers.new("s", "SOLIDIFY")
    so.thickness = 0.03
    ss = cl.modifiers.new("ss", "SUBSURF")
    ss.levels = 1
    apply_mods(cl)
    smooth(cl, 70)
    vc = vcol_layer(cl.data)
    for v in cl.data.vertices:
        stripe = int((v.co.x + L) / L * 4) % 2
        base = (0.45, 0.22, 0.07) if stripe else (0.55, 0.40, 0.18)
        t = 0.8 + 0.2 * noise.noise(v.co * 2.0)
        col = tuple(b * t for b in base)
        col = lerp(col, (0.12, 0.09, 0.05), smoothstep(0.5, 0.0, v.co.z) * 0.6)
        vc.data[v.index].color = (*col, 1)
    m = bpy.data.materials.get("M_Canvas")
    if m is None:
        m = mat("M_Canvas", rough=0.95, vcol="Col", sss=0.05)
        add_bump(m, scale=60.0, strength=0.15, detail=2, dist=0.005)
    set_mat(cl, m)
    pole = log_mesh("SM_TentPole", L=H + 0.25, R=0.045, seed=3)
    stake = log_mesh("SM_Stake", L=0.4, R=0.03, seed=4)
    parts = [cl]
    for x in (-L / 2 - 0.05, L / 2 + 0.05):
        o = bpy.data.objects.new(f"{name}_pole", pole.data)
        o.location = (x, 0, -0.1)
        c.objects.link(o)
        parts.append(o)
        st = bpy.data.objects.new(f"{name}_stake", stake.data)
        st.location = (x * 1.35, 0, -0.15)
        st.rotation_euler = (0, -0.35 * math.copysign(1, x), 0)
        c.objects.link(st)
        parts.append(st)
        parts.append(rope(c, [Vector((x, 0, H + 0.05)), Vector((x * 1.35, 0, 0.12))], 0.015, f"{name}_guy"))
    root = bpy.data.objects.new(name, None)
    c.objects.link(root)
    for p in parts:
        p.parent = root
    root.location = Vector(loc)
    root.rotation_euler = (0, 0, rot)
    return root


def sit_log(name, c, loc, rot=0):
    lg = bpy.data.objects.get("SM_SitLog") or log_mesh("SM_SitLog", L=1.7, R=0.22, seed=11)
    o = bpy.data.objects.new(name, lg.data)
    o.rotation_euler = (0, math.radians(90), rot)
    o.location = Vector(loc) + Vector((0, 0, 0.18)) - Vector((math.cos(rot), math.sin(rot), 0)) * 0.85
    c.objects.link(o)
    return o


def waterfall_mat():
    m = bpy.data.materials.get("M_Waterfall")
    if m:
        return m
    m = bpy.data.materials.new("M_Waterfall")
    m.use_nodes = True
    try:
        m.surface_render_method = 'BLENDED'
    except Exception:
        m.blend_method = 'BLEND'
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    pb = nt.nodes.new("ShaderNodeBsdfPrincipled")
    pb.inputs["Roughness"].default_value = 0.15
    tc = nt.nodes.new("ShaderNodeTexCoord")
    mp = nt.nodes.new("ShaderNodeMapping")
    mp.inputs["Scale"].default_value = (10.0, 0.6, 1.0)
    nt.links.new(tc.outputs["UV"], mp.inputs["Vector"])
    ns = nt.nodes.new("ShaderNodeTexNoise")
    ns.inputs["Scale"].default_value = 3.0
    ns.inputs["Detail"].default_value = 4
    nt.links.new(mp.outputs["Vector"], ns.inputs["Vector"])
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position = 0.35
    ramp.color_ramp.elements[0].color = (0.10, 0.45, 0.50, 1)
    ramp.color_ramp.elements[1].position = 0.65
    ramp.color_ramp.elements[1].color = (0.85, 0.97, 1.0, 1)
    nt.links.new(ns.outputs["Fac"], ramp.inputs[0])
    nt.links.new(ramp.outputs[0], pb.inputs["Base Color"])
    nt.links.new(ramp.outputs[0], pb.inputs["Emission Color"])
    pb.inputs["Emission Strength"].default_value = 0.25
    al = nt.nodes.new("ShaderNodeMapRange")
    al.inputs["From Min"].default_value = 0.2
    al.inputs["From Max"].default_value = 0.7
    al.inputs["To Min"].default_value = 0.45
    al.inputs["To Max"].default_value = 0.95
    nt.links.new(ns.outputs["Fac"], al.inputs["Value"])
    nt.links.new(al.outputs["Result"], pb.inputs["Alpha"])
    nt.links.new(pb.outputs[0], out.inputs["Surface"])
    return m


def waterfall(name, c, top, out_dir, width=2.2, drop=30.0):
    top = Vector(top)
    d = Vector((out_dir[0], out_dir[1], 0)).normalized()
    side = Vector((-d.y, d.x, 0))
    nseg = 40
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    rows = []
    for i in range(nseg + 1):
        t = i / nseg
        fwd = 1.6 * min(1.0, t * 6) + 1.2 * t
        z = -drop * (t ** 1.6)
        w = width * (1 + 0.9 * t)
        ctr = top + d * fwd + Vector((0, 0, z))
        row = []
        for k in range(5):
            s = k / 4 - 0.5
            bulge = 0.25 * math.cos(s * math.pi) * (0.3 + t)
            row.append(bm.verts.new(ctr + side * s * w + d * bulge))
        rows.append(row)
    for i in range(nseg):
        for k in range(4):
            f = bm.faces.new((rows[i][k], rows[i][k + 1], rows[i + 1][k + 1], rows[i + 1][k]))
            for lp, (uu, vv) in zip(f.loops, [(k / 4, i / nseg), ((k + 1) / 4, i / nseg), ((k + 1) / 4, (i + 1) / nseg), (k / 4, (i + 1) / nseg)]):
                lp[uv].uv = (uu, vv * 6)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = new_obj(name, me, c)
    smooth(o, 80)
    o.visible_shadow = False
    set_mat(o, waterfall_mat())
    return o
