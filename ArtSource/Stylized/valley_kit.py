"""Gnomes Day — biome-1 stylized kit: plants + decorations (original, procedural), on top of stylized_kit.py.

Used by valley_start_map.py; can also render a gallery of every asset:
  python valley_kit.py <repo_root> --gallery [--samples 32]
"""
import os, sys, math, random

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
_root = next((a for a in sys.argv[1:] if not a.startswith("--")), os.path.join(HERE, "..", ".."))
_saved = sys.argv[:]
sys.argv = [sys.argv[0], _root, "--no-export"]
import stylized_kit as SK  # noqa: E402  (resets the scene once)
sys.argv = _saved

import bpy, bmesh  # noqa: E402
from mathutils import Vector, Matrix, noise  # noqa: E402

scene = SK.scene
MAT = SK.MAT
mesh_obj, tube, smooth_path, sock, img, new_mat, finish = SK.mesh_obj, SK.tube, SK.smooth_path, SK.sock, SK.img, SK.new_mat, SK.finish
fbm = SK.fbm


# ------------------------------------------------------------------ extra materials
def emis_mat(name, col, strength=4.0):
    m, nt = new_mat(name)
    e = nt.nodes.new("ShaderNodeEmission"); e.inputs[0].default_value = (*col, 1); e.inputs[1].default_value = strength
    out = nt.nodes.new("ShaderNodeOutputMaterial"); nt.links.new(e.outputs[0], out.inputs[0])
    return m


def glow_card_mat(name, tex, emis_tex, col=(.6, .45, 1.0), strength=3.0):
    """Card with painted albedo + emission mask (glowing petals / caps)."""
    m = SK.card_mat(name, tex, .2)
    nt = m.node_tree
    cut = next(n for n in nt.nodes if n.type == 'MIX_SHADER' and n.inputs[1].is_linked and n.inputs[1].links[0].from_node.type == 'BSDF_TRANSPARENT')
    lit = cut.inputs[2].links[0].from_socket
    t = nt.nodes.new("ShaderNodeTexImage"); t.image = img(emis_tex, True)
    uv = nt.nodes.new("ShaderNodeTexCoord"); nt.links.new(uv.outputs["UV"], t.inputs[0])
    em = nt.nodes.new("ShaderNodeEmission"); em.inputs[0].default_value = (*col, 1)
    ms = nt.nodes.new("ShaderNodeMath"); ms.operation = 'MULTIPLY'; ms.inputs[1].default_value = strength
    nt.links.new(t.outputs["Color"], ms.inputs[0]); nt.links.new(ms.outputs[0], em.inputs[1])
    add = nt.nodes.new("ShaderNodeAddShader")
    nt.links.new(lit, add.inputs[0]); nt.links.new(em.outputs[0], add.inputs[1])
    nt.links.new(add.outputs[0], cut.inputs[2])
    return m


def glow_tex_mat(name, tex, col, strength):
    m, nt = new_mat(name)
    t = nt.nodes.new("ShaderNodeTexImage"); t.image = img(tex)
    uv = nt.nodes.new("ShaderNodeTexCoord"); nt.links.new(uv.outputs["UV"], t.inputs[0])
    b = nt.nodes.new("ShaderNodeBsdfPrincipled"); nt.links.new(t.outputs["Color"], b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = .5
    em = nt.nodes.new("ShaderNodeEmission"); nt.links.new(t.outputs["Color"], em.inputs[0]); em.inputs[1].default_value = strength
    add = nt.nodes.new("ShaderNodeAddShader"); nt.links.new(b.outputs[0], add.inputs[0]); nt.links.new(em.outputs[0], add.inputs[1])
    return finish(m, nt, add.outputs[0])


def water_mat():
    m, nt = new_mat("M_SB_Water")
    b = nt.nodes.new("ShaderNodeBsdfPrincipled")
    b.inputs["Base Color"].default_value = (.10, .32, .36, 1); b.inputs["Roughness"].default_value = .08
    nz = nt.nodes.new("ShaderNodeTexNoise"); nz.inputs["Scale"].default_value = 3.0
    tc = nt.nodes.new("ShaderNodeTexCoord"); mp = nt.nodes.new("ShaderNodeMapping"); mp.inputs["Scale"].default_value = (1, 4, 1)
    nt.links.new(tc.outputs["Object"], mp.inputs[0]); nt.links.new(mp.outputs[0], nz.inputs[0])
    bm = nt.nodes.new("ShaderNodeBump"); bm.inputs["Strength"].default_value = .25
    nt.links.new(nz.outputs["Fac"], bm.inputs["Height"]); nt.links.new(bm.outputs[0], b.inputs["Normal"])
    # foam streaks
    cr = nt.nodes.new("ShaderNodeMapRange"); cr.inputs["From Min"].default_value = .62; cr.inputs["From Max"].default_value = .72
    nt.links.new(nz.outputs["Fac"], cr.inputs["Value"])
    mx = nt.nodes.new("ShaderNodeMix"); mx.data_type = 'RGBA'
    nt.links.new(cr.outputs[0], mx.inputs[0]); sock(mx, "A_Color").default_value = (.10, .34, .38, 1); sock(mx, "B_Color").default_value = (.85, .95, .97, 1)
    nt.links.new(sock(mx, "Result_Color", True), b.inputs["Base Color"])
    return finish(m, nt, b.outputs[0])


def waterfall_mat():
    m, nt = new_mat("M_SB_Waterfall")
    tc = nt.nodes.new("ShaderNodeTexCoord"); mp = nt.nodes.new("ShaderNodeMapping"); mp.inputs["Scale"].default_value = (6, .6, 1)
    nt.links.new(tc.outputs["UV"], mp.inputs[0])
    nz = nt.nodes.new("ShaderNodeTexNoise"); nz.inputs["Scale"].default_value = 4; nz.inputs["Detail"].default_value = 6
    nt.links.new(mp.outputs[0], nz.inputs[0])
    cr = nt.nodes.new("ShaderNodeValToRGB"); nt.links.new(nz.outputs["Fac"], cr.inputs[0])
    e = cr.color_ramp.elements
    e[0].position, e[0].color = .35, (.35, .62, .70, 1); e[1].position, e[1].color = .62, (.95, .99, 1.0, 1)
    em = nt.nodes.new("ShaderNodeEmission"); nt.links.new(cr.outputs[0], em.inputs[0]); em.inputs[1].default_value = .9
    df = nt.nodes.new("ShaderNodeBsdfDiffuse"); nt.links.new(cr.outputs[0], df.inputs[0])
    ad = nt.nodes.new("ShaderNodeMixShader"); ad.inputs[0].default_value = .5
    nt.links.new(em.outputs[0], ad.inputs[1]); nt.links.new(df.outputs[0], ad.inputs[2])
    # soft edges
    sep = nt.nodes.new("ShaderNodeSeparateXYZ"); nt.links.new(tc.outputs["UV"], sep.inputs[0])
    edge = nt.nodes.new("ShaderNodeMath"); edge.operation = 'PINGPONG'; edge.inputs[1].default_value = .5
    nt.links.new(sep.outputs["X"], edge.inputs[0])
    em2 = nt.nodes.new("ShaderNodeMapRange"); em2.inputs["From Min"].default_value = 0; em2.inputs["From Max"].default_value = .12
    nt.links.new(edge.outputs[0], em2.inputs["Value"])
    a2 = nt.nodes.new("ShaderNodeMath"); a2.operation = 'MULTIPLY'; nt.links.new(em2.outputs[0], a2.inputs[0]); nt.links.new(nz.outputs["Fac"], a2.inputs[1])
    a3 = nt.nodes.new("ShaderNodeMath"); a3.operation = 'GREATER_THAN'; a3.inputs[1].default_value = .22; nt.links.new(a2.outputs[0], a3.inputs[0])
    tp = nt.nodes.new("ShaderNodeBsdfTransparent")
    cut = nt.nodes.new("ShaderNodeMixShader"); nt.links.new(a3.outputs[0], cut.inputs[0])
    nt.links.new(tp.outputs[0], cut.inputs[1]); nt.links.new(ad.outputs[0], cut.inputs[2])
    out = nt.nodes.new("ShaderNodeOutputMaterial"); nt.links.new(cut.outputs[0], out.inputs[0])
    return m


def fire_mat():
    m, nt = new_mat("M_SB_Fire")
    tc = nt.nodes.new("ShaderNodeTexCoord"); sep = nt.nodes.new("ShaderNodeSeparateXYZ"); nt.links.new(tc.outputs["UV"], sep.inputs[0])
    nz = nt.nodes.new("ShaderNodeTexNoise"); nz.inputs["Scale"].default_value = 3.5
    mp = nt.nodes.new("ShaderNodeMapping"); mp.inputs["Scale"].default_value = (2, .7, 1); nt.links.new(tc.outputs["UV"], mp.inputs[0]); nt.links.new(mp.outputs[0], nz.inputs[0])
    # flame shape: wide at bottom, tip at top
    ctr = nt.nodes.new("ShaderNodeMath"); ctr.operation = 'PINGPONG'; ctr.inputs[1].default_value = .5; nt.links.new(sep.outputs["X"], ctr.inputs[0])
    w = nt.nodes.new("ShaderNodeMath"); w.operation = 'MULTIPLY'; nt.links.new(ctr.outputs[0], w.inputs[0]); nt.links.new(sep.outputs["Y"], w.inputs[1])  # no-op shaping base
    sh = nt.nodes.new("ShaderNodeMath"); sh.operation = 'SUBTRACT'; nt.links.new(ctr.outputs[0], sh.inputs[0])
    hy = nt.nodes.new("ShaderNodeMath"); hy.operation = 'MULTIPLY'; hy.inputs[1].default_value = .45; nt.links.new(sep.outputs["Y"], hy.inputs[0])
    nt.links.new(hy.outputs[0], sh.inputs[1])
    nn = nt.nodes.new("ShaderNodeMath"); nn.operation = 'MULTIPLY_ADD'; nn.inputs[1].default_value = .25
    nt.links.new(nz.outputs["Fac"], nn.inputs[0]); nt.links.new(sh.outputs[0], nn.inputs[2])
    gt = nt.nodes.new("ShaderNodeMath"); gt.operation = 'GREATER_THAN'; gt.inputs[1].default_value = .18; nt.links.new(nn.outputs[0], gt.inputs[0])
    cr = nt.nodes.new("ShaderNodeValToRGB"); nt.links.new(sep.outputs["Y"], cr.inputs[0])
    e = cr.color_ramp.elements; e[0].color = (1, .85, .35, 1); e[1].color = (1, .25, .03, 1)
    em = nt.nodes.new("ShaderNodeEmission"); nt.links.new(cr.outputs[0], em.inputs[0]); em.inputs[1].default_value = 12
    tp = nt.nodes.new("ShaderNodeBsdfTransparent")
    cut = nt.nodes.new("ShaderNodeMixShader"); nt.links.new(gt.outputs[0], cut.inputs[0]); nt.links.new(tp.outputs[0], cut.inputs[1]); nt.links.new(em.outputs[0], cut.inputs[2])
    out = nt.nodes.new("ShaderNodeOutputMaterial"); nt.links.new(cut.outputs[0], out.inputs[0])
    return m


def setup_kit_mats(night=False):
    """Kit materials on top of SK.setup_mats('after')."""
    SK.setup_mats("after")
    T = SK.card_mat
    MAT["spruce"] = T("M_SB_Spruce", "T_SB_SpruceSpray_BaseColor", .2, glow=1.25)
    MAT["fern"] = T("M_SB_Fern", "T_SB_Fern_BaseColor", .35)
    MAT["bell"] = T("M_SB_Bell", "T_SB_Bellflowers_BaseColor", .3)
    MAT["daisy"] = T("M_SB_Daisy", "T_SB_Daisies_BaseColor", .3, glow=1.0)
    MAT["glowflower"] = glow_card_mat("M_SB_GlowFlower", "T_SB_GlowFlowers_BaseColor", "T_SB_GlowFlowers_Emission",
                                      (.65, .45, 1.0), 6.0 if night else 1.2)
    MAT["banner"] = T("M_SB_Banner", "T_SB_Banner_BaseColor", .25, glow=1.0)
    MAT["planks"] = SK.tex_mat("M_SB_Planks", "T_SB_Planks_BaseColor", normal="T_SB_Planks_Normal", nstr=.5)
    MAT["planks_box"] = SK.tex_mat("M_SB_PlanksBox", "T_SB_Planks_BaseColor", scale=.5, box=True, normal="T_SB_Planks_Normal", nstr=.5)
    MAT["shingles"] = SK.tex_mat("M_SB_Shingles", "T_SB_Shingles_BaseColor", normal="T_SB_Shingles_Normal", nstr=.6)
    MAT["path"] = None
    MAT["amanita"] = SK.tex_mat("M_SB_Amanita", "T_SB_AmanitaCap_BaseColor", rough=.5)
    MAT["stem"] = SK.flat_mat("M_SB_MushStem", (.86, .80, .68), .7)
    MAT["glowcap"] = glow_tex_mat("M_SB_GlowCap", "T_SB_GlowCap_BaseColor", (.3, .8, 1), 3.5 if night else .5)
    MAT["rope"] = SK.flat_mat("M_SB_Rope", (.55, .42, .26), .9)
    MAT["iron"] = SK.flat_mat("M_SB_Iron", (.08, .07, .07), .45)
    MAT["window"] = emis_mat("M_SB_Window", (1.0, .62, .25), 6.0 if night else 1.5)
    MAT["lantern"] = emis_mat("M_SB_LanternGlass", (1.0, .7, .3), 14.0 if night else 3.0)
    MAT["fire"] = fire_mat()
    MAT["water"] = water_mat()
    MAT["waterfall"] = waterfall_mat()
    MAT["darkwood"] = SK.flat_mat("M_SB_DarkWood", (.16, .09, .06), .8)
    MAT["ruin"] = SK.tex_mat("M_SB_RuinStone", "T_SB_Stone_BaseColor", scale=.7, box=True, normal="T_SB_Stone_Normal",
                             moss="T_SB_Moss_BaseColor", nstr=.6, tint=(.78, .78, .8))
    MAT["leaf_autumn"] = T("M_SB_LeafAutumn", "T_SB_LeafClump_BaseColor", .3)


# ------------------------------------------------------------------ geometry helpers
def lathe(name, prof, sides, mat, coll, uv_v=None):
    """prof: [(r, z)] bottom->top. UV: u around, v along the profile."""
    V, F, U = [], [], []
    n = len(prof)
    for i, (r, z) in enumerate(prof):
        for k in range(sides + 1):
            th = 2 * math.pi * k / sides
            V.append(Vector((math.cos(th) * r, math.sin(th) * r, z)))
    for i in range(n - 1):
        for k in range(sides):
            a = i * (sides + 1) + k
            F.append((a, a + 1, a + sides + 2, a + sides + 1))
            v0 = (uv_v[i] if uv_v else i / (n - 1)); v1 = (uv_v[i + 1] if uv_v else (i + 1) / (n - 1))
            U.append(((k / sides, v0), ((k + 1) / sides, v0), ((k + 1) / sides, v1), (k / sides, v1)))
    ob = mesh_obj(name, V, F, U, coll=coll); ob.data.materials.append(MAT[mat]); return ob


def bbox(name, size, mat, coll, bevel=.04, loc=(0, 0, 0), rot=(0, 0, 0), seg=2):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts: v.co = Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2]))
    if bevel: bmesh.ops.bevel(bm, geom=bm.edges[:], offset=bevel, segments=seg, profile=.6, affect='EDGES', clamp_overlap=True)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new(name, me); coll.objects.link(ob)
    ob.location = loc; ob.rotation_euler = rot
    uvl = me.uv_layers.new(name="UVMap")
    for p in me.polygons:
        p.use_smooth = True
        for li in p.loop_indices:
            co = me.vertices[me.loops[li].vertex_index].co
            nrm = p.normal
            ax = max(range(3), key=lambda i: abs(nrm[i]))
            a, b = [c for i, c in enumerate(co) if i != ax]
            uvl.data[li].uv = (a * .5, b * .5)
    me.materials.append(MAT[mat]); return ob


def tube_obj(name, path, r0, r1, mat, coll, sides=8, sub=3):
    p = smooth_path(path, sub) if sub > 1 else path
    n = len(p); radii = [r0 + (r1 - r0) * i / (n - 1) for i in range(n)]
    v, f, u = tube(p, radii, sides=sides, v_scale=.5, u_rep=1)
    ob = mesh_obj(name, v, f, u, coll=coll); ob.data.materials.append(MAT[mat]); return ob


def join(obs, name):
    """Join objects into one (keeps materials)."""
    obs = [o for o in obs if o is not None]
    bpy.context.view_layer.update()
    for o in bpy.context.view_layer.objects: o.select_set(o in obs)
    bpy.context.view_layer.objects.active = obs[0]
    bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active; ob.name = name
    return ob


def card(V, F, U, N, C, p, x, y, w, h, nrm, col=(1, 1, 1, 1), anchor="bottom"):
    """Append a quad: p = anchor point, x = width axis, y = height axis (unit vectors)."""
    o = len(V)
    if anchor == "bottom":
        q = [p - x * w / 2, p + x * w / 2, p + x * w / 2 + y * h, p - x * w / 2 + y * h]
    else:  # "left": p is the left-centre (bough base)
        q = [p - y * h / 2, p + x * w - y * h / 2, p + x * w + y * h / 2, p + y * h / 2]
    V.extend(q); N.extend([nrm] * 4); C.extend([col] * 4)
    F.append((o, o + 1, o + 2, o + 3)); U.append(((0, 0), (1, 0), (1, 1), (0, 1)))


# ------------------------------------------------------------------ plants
def spruce(name, coll, H=11.0, seed=1):
    rng = random.Random(seed)
    trunk = tube_obj(name + "_Trunk", [Vector((0, 0, -.3)), Vector((0, 0, H * .5)), Vector((0, 0, H))], .32 * H / 11, .04, "bark", coll, 10, 2)
    V, F, U, N, C = [], [], [], [], []
    z = H * .16
    tier = 0
    while z < H * .97:
        t = (z - H * .16) / (H * .84)
        R = (1 - t) ** 1.05 * H * .30 + .3
        nb = max(5, int(11 * (1 - t) + 5))
        for b in range(nb):
            a = (b + rng.uniform(-.25, .25)) * 2 * math.pi / nb + tier * .4
            d = Vector((math.cos(a), math.sin(a), 0))
            droop = -.10 - .12 * (1 - t)
            x = (d + Vector((0, 0, droop))).normalized()
            L = R * rng.uniform(.9, 1.08)
            base = Vector((0, 0, z + rng.uniform(-.15, .15))) + d * .08
            ao = .62 + .38 * t + .1 * rng.random()
            col = (ao, ao, ao * .98, 1)
            for roll in (0.0, math.pi / 2.6):  # two crossed planes per bough = volume from every angle
                side = d.cross(Vector((0, 0, 1))).normalized()
                yv = (Vector((0, 0, 1)) * math.cos(roll) + side * math.sin(roll))
                yv = (yv - x * yv.dot(x)).normalized()
                nrm = (d * .6 + Vector((0, 0, .55 + .3 * t))).normalized()
                card(V, F, U, N, C, base, x, yv, L, L * .62, nrm, col, anchor="left")
        z += (H * .84) / (11 + H * .45) * rng.uniform(.85, 1.1)
        tier += 1
    # top spike
    card(V, F, U, N, C, Vector((0, 0, H * .93)), Vector((0, 0, 1)), Vector((1, 0, 0)), H * .12, H * .06, Vector((0, 0, 1)), (1.1, 1.1, 1.1, 1), "left")
    card(V, F, U, N, C, Vector((0, 0, H * .93)), Vector((0, 0, 1)), Vector((0, 1, 0)), H * .12, H * .06, Vector((0, 0, 1)), (1.1, 1.1, 1.1, 1), "left")
    br = mesh_obj(name + "_Boughs", V, F, U, normals=N, cols=C, coll=coll); br.data.materials.append(MAT["spruce"])
    return join([trunk, br], name)


def leaf_clumps(name, coll, clumps, mat="leaf", density=240, size=.36, seed=2):
    """Cards on clump shells (same recipe as the approved oak crown)."""
    rng = random.Random(seed)
    crown_c = sum((c for c, r in clumps), Vector()) / len(clumps)
    zmin = min(c.z - r * .6 for c, r in clumps); zmax = max(c.z + r * .8 for c, r in clumps)
    V, F, U, N, C = [], [], [], [], []
    for c, r in clumps:
        n = max(12, int(density * (r / 2.0) ** 2))
        ga = math.pi * (3 - math.sqrt(5))
        for i in range(n):
            zz = 1 - 2 * (i + .5) / n
            rr = math.sqrt(max(0, 1 - zz * zz)); th = ga * i + rng.uniform(-.25, .25)
            d = Vector((math.cos(th) * rr, math.sin(th) * rr, zz))
            sq = .82 if d.z > 0 else .55
            p = c + Vector((d.x, d.y, d.z * sq)) * r * rng.uniform(.86, .96)
            sn = Vector((d.x, d.y, d.z / sq)).normalized()
            nrm = (sn * .8 + (p - crown_c).normalized() * .2).normalized()
            s = rng.uniform(.8, 1.0) * r * size + .08
            zc = (sn + Vector((rng.gauss(0, .12), rng.gauss(0, .12), rng.gauss(0, .12)))).normalized()
            x = zc.cross(Vector((0, 0, 1)))
            if x.length < 1e-3: x = Vector((1, 0, 0))
            x.normalize(); y = zc.cross(x)
            h = (p.z - zmin) / max(.01, zmax - zmin)
            ao = max(.58, min(1.15, .66 + .3 * max(0, sn.z) + .25 * h - .12 * max(0, -sn.z)))
            card(V, F, U, N, C, p - y * s * .5, x, y, s, s, nrm, (ao, ao, ao, 1))
    ob = mesh_obj(name, V, F, U, normals=N, cols=C, coll=coll); ob.data.materials.append(MAT[mat]); return ob


def bush(name, coll, R=1.0, seed=3):
    rng = random.Random(seed)
    cl = [(Vector((0, 0, R * .7)), R * .8)]
    for k in range(4):
        a = k * math.pi / 2 + rng.uniform(-.4, .4)
        cl.append((Vector((math.cos(a) * R * .65, math.sin(a) * R * .65, R * .45)), R * rng.uniform(.5, .62)))
    return leaf_clumps(name, coll, cl, density=200, size=.42, seed=seed)


def fern(name, coll, S=1.0, seed=4):
    rng = random.Random(seed)
    V, F, U, N, C = [], [], [], [], []
    nf = 9
    for i in range(nf):
        a = i * 2 * math.pi / nf + rng.uniform(-.2, .2)
        d = Vector((math.cos(a), math.sin(a), 0))
        side = Vector((-d.y, d.x, 0))
        L = S * rng.uniform(.85, 1.1); W = L * .5
        # arching frond in 3 segments (UV v 0->1 along the frond)
        pts = [Vector((0, 0, 0))]
        for k, (dh, dz) in enumerate(((.35, .32), (.35, .12), (.3, -.12))):
            pts.append(pts[-1] + d * dh * L + Vector((0, 0, dz * L)))
        o0 = len(V)
        for k, p in enumerate(pts):
            w = W * (.5 if k in (0, 3) else 1.0) * (.35 if k == 0 else 1)
            V.extend([p - side * w / 2, p + side * w / 2])
            nrm = (Vector((0, 0, 1)) * .8 + d * .4).normalized(); N.extend([nrm, nrm])
            ao = .7 + .3 * k / 3; C.extend([(ao, ao, ao, 1)] * 2)
        for k in range(3):
            a0 = o0 + k * 2
            F.append((a0, a0 + 1, a0 + 3, a0 + 2)); U.append(((0, k / 3), (1, k / 3), (1, (k + 1) / 3), (0, (k + 1) / 3)))
    ob = mesh_obj(name, V, F, U, normals=N, cols=C, coll=coll); ob.data.materials.append(MAT["fern"]); return ob


def flower_patch(name, coll, mat, W=1.0, H=.7, n=3, seed=5):
    rng = random.Random(seed)
    V, F, U, N, C = [], [], [], [], []
    for i in range(n):
        a = i * math.pi / n + rng.uniform(-.2, .2)
        x = Vector((math.cos(a), math.sin(a), 0))
        card(V, F, U, N, C, Vector((rng.uniform(-.1, .1), rng.uniform(-.1, .1), -.02)), x, Vector((0, 0, 1)), W, H,
             Vector((0, 0, 1)), (1, 1, 1, 1))
    ob = mesh_obj(name, V, F, U, normals=N, cols=C, coll=coll); ob.data.materials.append(MAT[mat]); return ob


def mushroom(name, coll, H=.5, cap="amanita", seed=6, lean=0.0):
    rng = random.Random(seed)
    R = H * rng.uniform(.5, .65)
    stem = lathe(name + "_Stem", [(H * .16, 0), (H * .13, H * .5), (H * .11, H * .85), (H * .12, H * .92)], 10, "stem", coll)
    capm = lathe(name + "_Cap", [(.001, H * 1.12), (R * .45, H * 1.08), (R * .8, H * .98), (R, H * .85), (R * .93, H * .8), (H * .1, H * .86)],
                 16, "amanita" if cap == "amanita" else "glowcap", coll, uv_v=[0, .25, .5, .8, .95, 1])
    gills = lathe(name + "_Gills", [(R * .92, H * .8), (H * .11, H * .86)], 16, "stem", coll)
    ob = join([stem, capm, gills], name)
    ob.rotation_euler = (lean, 0, rng.uniform(0, 6.28))
    return ob


def mushroom_cluster(name, coll, cap="amanita", n=3, S=1.0, seed=7):
    rng = random.Random(seed)
    obs = []
    for i in range(n):
        h = S * rng.uniform(.25, .6) * (1.0 if i == 0 else .7)
        m = mushroom(f"{name}_{i}", coll, h, cap, seed + i, lean=rng.uniform(-.15, .15))
        m.location = (rng.uniform(-.3, .3) * S * (i > 0), rng.uniform(-.3, .3) * S * (i > 0), 0)
        obs.append(m)
    bpy.context.view_layer.update()
    for o in obs:  # apply transforms before join
        o.data.transform(o.matrix_world); o.matrix_world = Matrix.Identity(4)
    return join(obs, name)


# ------------------------------------------------------------------ decorations
def hut(name, coll, seed=8):
    """Round gnome hut: plank walls (octagon), steep mossy shingle cone roof, round door, round glowing windows, chimney."""
    rng = random.Random(seed)
    R, Hw, Hr = 2.0, 2.2, 3.6
    sides = 12
    walls = lathe(name + "_Walls", [(R * 1.05, -.2), (R, .1), (R * .97, Hw * .5), (R * .95, Hw)], sides, "planks", coll)
    for p in walls.data.polygons: p.use_smooth = False
    roof = lathe(name + "_Roof", [(R * 1.35, Hw - .25), (R * 1.2, Hw + .25), (R * .85, Hw + Hr * .45), (R * .35, Hw + Hr * .85), (.05, Hw + Hr)],
                 sides, "shingles", coll)
    # bend the roof tip a bit (storybook)
    for v in roof.data.vertices:
        h = max(0, (v.co.z - Hw) / Hr)
        v.co.x += h ** 3 * .6
    door_fr = lathe(name + "_DoorFrame", [(.75, 0), (.75, .12)], 20, "darkwood", coll)
    door = lathe(name + "_Door", [(.001, .1), (.62, .1), (.64, .02)], 20, "planks", coll)
    for o in (door_fr, door):
        o.rotation_euler = (math.pi / 2, 0, 0); o.location = (0, -R * .97, .72)
    knob = bbox(name + "_Knob", (.08, .08, .08), "iron", coll, .03, loc=(.35, -R * 1.07, .7))
    wins = []
    for a in (-.9, .9, math.pi):
        wf = lathe(name + f"_WinF{a}", [(.38, 0), (.38, .1)], 16, "darkwood", coll)
        wg = lathe(name + f"_WinG{a}", [(.001, .06), (.3, .06)], 16, "window", coll)
        for o in (wf, wg):
            o.rotation_euler = (math.pi / 2, 0, a); o.location = (math.sin(a) * R * .96, -math.cos(a) * R * .96, Hw * .62)
        wins += [wf, wg]
    chim = bbox(name + "_Chimney", (.55, .55, 1.6), "ruin", coll, .08, loc=(R * .55, R * .4, Hw + Hr * .55))
    step = bbox(name + "_Step", (1.4, .7, .18), "ruin", coll, .05, loc=(0, -R - .35, .02))
    bpy.context.view_layer.update()
    obs = [walls, roof, door_fr, door, knob, chim, step] + wins
    for o in obs:
        o.data.transform(o.matrix_world); o.matrix_world = Matrix.Identity(4)
    return join(obs, name)


def log_bench(name, coll, L=2.4):
    seat = tube_obj(name + "_Seat", [Vector((-L / 2, 0, .45)), Vector((L / 2, 0, .45))], .2, .19, "bark", coll, 10, 1)
    for v in seat.data.vertices:  # flatten the top (cut log)
        if v.co.z > .55: v.co.z = .55
    l1 = tube_obj(name + "_L1", [Vector((-L * .35, 0, 0)), Vector((-L * .35, 0, .3))], .17, .16, "bark", coll, 8, 1)
    l2 = tube_obj(name + "_L2", [Vector((L * .35, 0, 0)), Vector((L * .35, 0, .3))], .17, .16, "bark", coll, 8, 1)
    return join([seat, l1, l2], name)


def campfire(name, coll, seed=9):
    rng = random.Random(seed)
    obs = []
    for i in range(10):
        a = i * 2 * math.pi / 10
        r = SK.build_rock_v2(f"{name}_R{i}", 40 + i, (.22, .18, .16), coll)
        r.location = (math.cos(a) * .75, math.sin(a) * .75, 0); r.rotation_euler = (0, 0, a)
        obs.append(r)
    for i in range(4):
        a = i * math.pi / 4 + .3
        d = Vector((math.cos(a), math.sin(a), 0))
        obs.append(tube_obj(f"{name}_Log{i}", [-d * .5 + Vector((0, 0, .08)), d * .5 + Vector((0, 0, .22))], .07, .06, "bark", coll, 7, 1))
    # tripod + pot
    top = Vector((0, 0, 1.6))
    for i in range(3):
        a = i * 2 * math.pi / 3 + .2
        obs.append(tube_obj(f"{name}_Leg{i}", [Vector((math.cos(a) * .95, math.sin(a) * .95, 0)), top + Vector((0, 0, .15))], .04, .03, "darkwood", coll, 6, 1))
    obs.append(tube_obj(f"{name}_Chain", [top, top - Vector((0, 0, .55))], .01, .01, "iron", coll, 4, 1))
    pot = lathe(f"{name}_Pot", [(.12, .55), (.3, .62), (.34, .8), (.3, .98), (.32, 1.02), (.28, 1.02)], 16, "iron", coll)
    obs.append(pot)
    # flames: crossed cards
    V, F, U, N, C = [], [], [], [], []
    for i in range(4):
        a = i * math.pi / 4
        card(V, F, U, N, C, Vector((0, 0, .05)), Vector((math.cos(a), math.sin(a), 0)), Vector((0, 0, 1)), .8, .9, Vector((0, 0, 1)))
    fl = mesh_obj(f"{name}_Flames", V, F, U, normals=N, cols=C, coll=coll); fl.data.materials.append(MAT["fire"])
    obs.append(fl)
    bpy.context.view_layer.update()
    for o in obs:
        o.data.transform(o.matrix_world); o.matrix_world = Matrix.Identity(4)
    return join(obs, name)


def lantern_post(name, coll, H=2.4):
    post = tube_obj(name + "_Post", [Vector((0, 0, -.2)), Vector((0, 0, H * .55)), Vector((0, .02, H))], .09, .07, "planks_box", coll, 8, 2)
    arm = tube_obj(name + "_Arm", [Vector((0, 0, H - .1)), Vector((.25, 0, H + .05)), Vector((.55, 0, H - .05))], .04, .035, "darkwood", coll, 6, 2)
    lz = H - .5
    glass = bbox(name + "_Glass", (.22, .22, .3), "lantern", coll, .02, loc=(.55, 0, lz))
    cap = lathe(name + "_Cap", [(.2, lz + .16), (.02, lz + .32)], 8, "iron", coll)
    cap.location = (.55, 0, 0)
    base = bbox(name + "_Base", (.26, .26, .05), "iron", coll, .01, loc=(.55, 0, lz - .17))
    bars = [bbox(name + f"_Bar{i}", (.025, .025, .32), "iron", coll, 0, loc=(.55 + sx * .11, sy * .11, lz)) for i, (sx, sy) in enumerate(((1, 1), (1, -1), (-1, 1), (-1, -1)))]
    hook = tube_obj(name + "_Hook", [Vector((.55, 0, H - .05)), Vector((.55, 0, lz + .32))], .01, .01, "iron", coll, 4, 1)
    obs = [post, arm, glass, cap, base, hook] + bars
    bpy.context.view_layer.update()
    for o in obs:
        o.data.transform(o.matrix_world); o.matrix_world = Matrix.Identity(4)
    return join(obs, name)


def banner_pole(name, coll, H=3.4, seed=10):
    pole = tube_obj(name + "_Pole", [Vector((0, 0, -.3)), Vector((0, 0, H))], .07, .05, "darkwood", coll, 8, 1)
    bar = tube_obj(name + "_Bar", [Vector((-.1, 0, H - .15)), Vector((1.0, 0, H - .15))], .035, .03, "darkwood", coll, 6, 1)
    # cloth: 4x6 grid with a gentle wave
    V, F, U = [], [], []
    nx, ny = 4, 8
    W, Hc = .95, 1.9
    for j in range(ny + 1):
        for i in range(nx + 1):
            u, v = i / nx, j / ny
            x = .05 + u * W
            z = H - .2 - (1 - v) * Hc
            y = .06 * math.sin(u * 3.0 + v * 2.0) * (1 - v * .3)
            V.append(Vector((x, y, z)))
    for j in range(ny):
        for i in range(nx):
            a = j * (nx + 1) + i
            F.append((a, a + 1, a + nx + 2, a + nx + 1))
            U.append(((i / nx, j / ny), ((i + 1) / nx, j / ny), ((i + 1) / nx, (j + 1) / ny), (i / nx, (j + 1) / ny)))
    nrm = [Vector((0, -1, .2)).normalized()] * len(V)
    cloth = mesh_obj(name + "_Cloth", V, F, U, normals=nrm, cols=[(1, 1, 1, 1)] * len(V), coll=coll)
    cloth.data.materials.append(MAT["banner"])
    return join([pole, bar, cloth], name)


def fence(name, coll, L=4.0, seed=11):
    rng = random.Random(seed)
    obs = []
    for i, x in enumerate((-L / 2, L / 2)):
        obs.append(tube_obj(f"{name}_P{i}", [Vector((x, 0, -.3)), Vector((x + rng.uniform(-.05, .05), 0, 1.15))], .09, .08, "bark", coll, 8, 1))
    for h in (.55, 1.0):
        sag = [Vector((-L / 2, 0, h)), Vector((0, 0, h - .12)), Vector((L / 2, 0, h))]
        obs.append(tube_obj(f"{name}_Rope{h}", sag, .025, .025, "rope", coll, 6, 4))
    return join(obs, name)


def rope_bridge(name, coll, L=26.0, W=1.6, sag=1.2):
    """Planks hang on a catenary between two post pairs; rope rails; a few planks missing/tilted (adventure)."""
    rng = random.Random(12)
    obs = []
    n = int(L / .32)

    def deck_z(t): return -sag * 4 * t * (1 - t)
    for i in range(n):
        t = (i + .5) / n
        if rng.random() < .05: continue  # missing plank
        y = -L / 2 + t * L
        p = bbox(f"{name}_Pl{i}", (W * rng.uniform(.94, 1.04), .26, .06), "planks_box", coll, .012,
                 loc=(rng.uniform(-.05, .05), y, deck_z(t)), rot=(rng.uniform(-.06, .06), rng.uniform(-.05, .05), rng.uniform(-.04, .04)))
        obs.append(p)
    for sx in (-1, 1):
        for zoff in (0.0, .95):
            pts = [Vector((sx * W * .55, -L / 2 + t * L, deck_z(t) + zoff + (.15 if zoff else 0))) for t in [k / 12 for k in range(13)]]
            obs.append(tube_obj(f"{name}_R{sx}{zoff}", pts, .035, .035, "rope", coll, 6, 2))
        for k in range(1, 26):  # vertical ties
            t = k / 26
            p0 = Vector((sx * W * .55, -L / 2 + t * L, deck_z(t)))
            obs.append(tube_obj(f"{name}_T{sx}{k}", [p0, p0 + Vector((0, 0, 1.1))], .012, .012, "rope", coll, 4, 1))
        for sy in (-1, 1):
            obs.append(tube_obj(f"{name}_Post{sx}{sy}", [Vector((sx * W * .6, sy * (L / 2 + .3), -1.2)), Vector((sx * W * .6, sy * (L / 2 + .3), 1.5))],
                                .13, .11, "bark", coll, 8, 1))
    bpy.context.view_layer.update()
    for o in obs:
        o.data.transform(o.matrix_world); o.matrix_world = Matrix.Identity(4)
    return join(obs, name)


def ruin_arch(name, coll, span=4.4, H=5.2, seed=13):
    """Broken stone arch: two pillars of stacked blocks + voussoirs, a few missing, moss on top surfaces."""
    rng = random.Random(seed)
    obs = []
    for sx in (-1, 1):
        z = 0.0
        for k in range(5):
            h = rng.uniform(.7, .9)
            obs.append(bbox(f"{name}_B{sx}{k}", (1.05 + rng.uniform(-.05, .1), 1.1, h), "ruin", coll, .09,
                            loc=(sx * span / 2 + rng.uniform(-.04, .04), rng.uniform(-.04, .04), z + h / 2), rot=(0, 0, rng.uniform(-.05, .05))))
            z += h
    zs = z
    nv = 11
    for k in range(nv):
        if k in (7, 8): continue  # broken gap
        a0 = math.pi * k / nv; a1 = math.pi * (k + 1) / nv; a = (a0 + a1) / 2
        r = span / 2
        loc = (-math.cos(a) * r, 0, zs + math.sin(a) * r * .9)
        obs.append(bbox(f"{name}_V{k}", (.62, 1.05, .9), "ruin", coll, .08, loc=loc, rot=(0, a - math.pi / 2, 0)))
    for i in range(5):  # fallen blocks
        obs.append(bbox(f"{name}_F{i}", (rng.uniform(.5, .9), rng.uniform(.5, .9), rng.uniform(.4, .6)), "ruin", coll, .08,
                        loc=(rng.uniform(.5, 3.5), rng.uniform(-1.8, 1.8), .2), rot=(rng.uniform(-.3, .3), rng.uniform(-.3, .3), rng.uniform(0, 3))))
    bpy.context.view_layer.update()
    for o in obs:
        o.data.transform(o.matrix_world); o.matrix_world = Matrix.Identity(4)
    return join(obs, name)


def stone_steps(name, coll, n=8, W=2.4, rise=.32, run=.75, seed=14):
    rng = random.Random(seed)
    obs = []
    for i in range(n):
        obs.append(bbox(f"{name}_{i}", (W * rng.uniform(.9, 1.05), run * 1.15, rise * 1.6), "ruin", coll, .07,
                        loc=(rng.uniform(-.1, .1), i * run, i * rise - rise * .4), rot=(0, 0, rng.uniform(-.06, .06))))
    bpy.context.view_layer.update()
    for o in obs:
        o.data.transform(o.matrix_world); o.matrix_world = Matrix.Identity(4)
    return join(obs, name)


def fallen_log(name, coll, L=5.0):
    lg = tube_obj(name, [Vector((-L / 2, 0, .3)), Vector((0, .2, .35)), Vector((L / 2, 0, .28))], .42, .34, "bark", coll, 12, 2)
    return lg


def map_table(name, coll):
    top = bbox(name + "_Top", (1.6, .9, .1), "planks_box", coll, .02, loc=(0, 0, .8))
    legs = [bbox(name + f"_L{i}", (.1, .1, .8), "darkwood", coll, .02, loc=(sx * .7, sy * .35, .4)) for i, (sx, sy) in enumerate(((1, 1), (1, -1), (-1, 1), (-1, -1)))]
    paper = bbox(name + "_Map", (.9, .6, .01), "banner", coll, 0, loc=(-.1, 0, .86), rot=(0, 0, .12))
    paper.data.materials.clear(); paper.data.materials.append(SK.flat_mat("M_SB_Parchment", (.85, .74, .52), .9))
    bpy.context.view_layer.update()
    obs = [top, paper] + legs
    for o in obs:
        o.data.transform(o.matrix_world); o.matrix_world = Matrix.Identity(4)
    return join(obs, name)


# ------------------------------------------------------------------ registry: everything the map / Unity export uses
def build_kit(coll):
    K = {}
    K["Spruce_A"] = spruce("SB_Spruce_A", coll, 12.0, 1)
    K["Spruce_B"] = spruce("SB_Spruce_B", coll, 8.5, 2)
    K["Spruce_C"] = spruce("SB_Spruce_C", coll, 16.0, 3)
    o = SK.build_tree_v2(3, coll); K["Oak_A"] = join(list(o), "SB_Oak_A")
    K["Bush_A"] = bush("SB_Bush_A", coll, 1.0, 3)
    K["Bush_B"] = bush("SB_Bush_B", coll, .7, 4)
    K["Fern_A"] = fern("SB_Fern_A", coll, 1.0, 4)
    K["Bell_A"] = flower_patch("SB_Bellflowers_A", coll, "bell", .9, .75, 3, 5)
    K["Glow_A"] = flower_patch("SB_GlowFlowers_A", coll, "glowflower", .8, .65, 3, 6)
    K["Daisy_A"] = flower_patch("SB_Daisies_A", coll, "daisy", 1.2, .55, 2, 7)
    K["Amanita_A"] = mushroom_cluster("SB_Amanita_A", coll, "amanita", 3, 1.0, 7)
    K["GlowShroom_A"] = mushroom_cluster("SB_GlowShroom_A", coll, "glow", 5, .7, 9)
    K["Rock_A"] = SK.build_rock_v2("SB_Rock_A", 10, (1.6, 1.2, 1.0), coll)
    K["Rock_B"] = SK.build_rock_v2("SB_Rock_B", 21, (2.6, 1.8, 1.7), coll)
    K["Rock_C"] = SK.build_rock_v2("SB_Rock_C", 33, (.6, .5, .4), coll)
    K["Hut_A"] = hut("SB_Hut_A", coll)
    K["Bench_A"] = log_bench("SB_Bench_A", coll)
    K["Campfire_A"] = campfire("SB_Campfire_A", coll)
    K["Lantern_A"] = lantern_post("SB_LanternPost_A", coll)
    K["Banner_A"] = banner_pole("SB_Banner_A", coll)
    K["Fence_A"] = fence("SB_Fence_A", coll)
    K["Bridge_A"] = rope_bridge("SB_RopeBridge_A", coll)
    K["Arch_A"] = ruin_arch("SB_RuinArch_A", coll)
    K["Steps_A"] = stone_steps("SB_StoneSteps_A", coll)
    K["Log_A"] = fallen_log("SB_FallenLog_A", coll)
    K["Table_A"] = map_table("SB_MapTable_A", coll)
    return K


def gallery():
    SK.HAZE["on"] = False
    setup_kit_mats()
    SK.world("after")
    coll = scene.collection
    K = build_kit(coll)
    g = SK.mesh_obj("Floor", [Vector((-60, -60, 0)), Vector((60, -60, 0)), Vector((60, 60, 0)), Vector((-60, 60, 0))], [(0, 1, 2, 3)],
                    [((0, 0), (1, 0), (1, 1), (0, 1))], coll=coll)
    g.data.materials.append(MAT["ground"])
    # lay out in rows
    order = list(K.items())
    x = -22.0; y = 0.0; rowmax = 0
    for i, (k, o) in enumerate(order):
        dims = o.dimensions
        w = max(dims.x, 1.0)
        if x + w > 22:
            x = -22.0; y += rowmax + 2.5; rowmax = 0
        o.location = (x + w / 2, y, 0)
        x += w + 1.2; rowmax = max(rowmax, dims.y)
    cd = bpy.data.cameras.new("C"); cd.lens = 28
    c = bpy.data.objects.new("C", cd); coll.objects.link(c); scene.camera = c
    c.location = (0, -26, 22)
    c.rotation_euler = (Vector((0, y * .45, 1)) - c.location).to_track_quat('-Z', 'Y').to_euler()
    SK.render(os.path.join(SK.SHOTS, "kit_gallery.png"), 1600, 900)


if __name__ == "__main__":
    if "--samples" in sys.argv: SK.SAMPLES = int(sys.argv[sys.argv.index("--samples") + 1])
    if "--gallery" in sys.argv:
        gallery()
