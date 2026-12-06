"""Gnomes Day — storybook style pass 1: tree + rock + grass, and a before/after preview render.

  python stylized_kit.py <repo_root> [--samples 48] [--only after|before] [--no-export]

Original content only (procedural meshes + textures from stylized_textures.py). What changes vs the old look:
  * tree = branching trunk with root flares + canopy built from MANY leaf cards (painted leaf clumps) with
    spherical normals, so the crown shades like one soft painted mass instead of hard green balls;
  * rock = chunky faceted boulder (convex hull) — reads as big painted planes; moss grows on top by world normal;
  * grass = crossed blade cards, dark at the root, sunny tips;
  * light = warm low sun + cool sky fill, coloured distance haze (mountains go blue), never grey shadows.
Outputs: Assets/World/Stylized/{Models,Textures}, docs/team/shots/stylized/*.png
"""
import bpy, bmesh, os, sys, math, random
from mathutils import Vector, Matrix, noise

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
ROOT = os.path.abspath(argv[0] if argv and not argv[0].startswith("--") else os.path.join(os.path.dirname(__file__), "..", ".."))
SAMPLES = int(argv[argv.index("--samples") + 1]) if "--samples" in argv else 48
ONLY = argv[argv.index("--only") + 1] if "--only" in argv else None
EXPORT = "--no-export" not in argv
TEX = os.path.join(ROOT, "Assets", "World", "Stylized", "Textures")
MODELS = os.path.join(ROOT, "Assets", "World", "Stylized", "Models")
SHOTS = os.path.join(ROOT, "docs", "team", "shots", "stylized")
for d in (MODELS, SHOTS): os.makedirs(d, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene


# ------------------------------------------------------------------ small helpers
def fbm(p, s=1.0, seed=0, oct=4):
    v, a, f = 0.0, .5, s
    for i in range(oct):
        v += a * noise.noise(Vector(p) * f + Vector((seed * 7.1, seed * 3.3, seed * 1.7)))
        a *= .5; f *= 2.0
    return v


def two_sided(V, F, U, N, C):
    """Duplicate cards with reversed winding so BOTH sides keep the soft custom normal
    (renderers flip the normal on back faces, which made the back of every card dark)."""
    o = len(V)
    V2 = V + [v.copy() for v in V]; N2 = N + N; C2 = C + C
    F2 = F + [tuple(i + o for i in reversed(f)) for f in F]
    U2 = U + [tuple(reversed(u)) for u in U]
    return V2, F2, U2, N2, C2


def mesh_obj(name, verts, faces, uvs=None, normals=None, smooth=True, cols=None, coll=None):
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(v) for v in verts], [], faces)
    if uvs is not None:
        uvl = me.uv_layers.new(name="UVMap")
        for poly, fuv in zip(me.polygons, uvs):
            for li, uv in zip(poly.loop_indices, fuv): uvl.data[li].uv = uv
    for p in me.polygons: p.use_smooth = smooth
    if cols is not None:  # per-vertex RGBA → "Col"
        ca = me.color_attributes.new("Col", 'BYTE_COLOR', 'POINT')
        for i, c in enumerate(cols): ca.data[i].color = c
    me.update()
    if normals is not None:
        me.normals_split_custom_set_from_vertices([tuple(n) for n in normals])
        at = me.attributes.new("SoftN", 'FLOAT_VECTOR', 'POINT')  # same normal, readable by the preview shader on both sides
        for i, n in enumerate(normals): at.data[i].vector = tuple(n)
    ob = bpy.data.objects.new(name, me)
    (coll or scene.collection).objects.link(ob)
    return ob


def img(name, nonc=False):
    p = os.path.join(TEX, name + ".png")
    im = bpy.data.images.load(p, check_existing=True)
    if nonc: im.colorspace_settings.name = 'Non-Color'
    return im


def sock(node, ident, out=False):
    for s in (node.outputs if out else node.inputs):
        if s.identifier == ident: return s
    raise KeyError(ident)


# ------------------------------------------------------------------ materials
SUN_TO = (-.55, -.75, .55)  # direction TO the sun (after shot)
RAMP = {'shadow': (.22, .32, .55), 'mid': (.42, .52, .66), 'lit': (1.75, 1.52, 1.1)}
HAZE = {"on": False, "col": (0.78, 0.82, 0.88), "k": 0.0035}


def finish(mat, nt, shader_out):
    """Optionally mix toward the haze colour by camera distance (fake aerial perspective, cheap on CPU)."""
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    if HAZE["on"]:
        cam = nt.nodes.new("ShaderNodeCameraData")
        mth = nt.nodes.new("ShaderNodeMath"); mth.operation = 'MULTIPLY'; mth.inputs[1].default_value = -HAZE["k"]; mth.label = "haze_k"
        ex = nt.nodes.new("ShaderNodeMath"); ex.operation = 'EXPONENT'
        inv = nt.nodes.new("ShaderNodeMath"); inv.operation = 'SUBTRACT'; inv.inputs[0].default_value = 1.0
        nt.links.new(sock(cam, "View Distance", True), mth.inputs[0])
        nt.links.new(mth.outputs[0], ex.inputs[0]); nt.links.new(ex.outputs[0], inv.inputs[1])
        em = nt.nodes.new("ShaderNodeEmission"); em.label = "haze_col"; em.inputs[0].default_value = (*HAZE["col"], 1); em.inputs[1].default_value = 1.0
        mix = nt.nodes.new("ShaderNodeMixShader")
        nt.links.new(inv.outputs[0], mix.inputs[0]); nt.links.new(shader_out, mix.inputs[1]); nt.links.new(em.outputs[0], mix.inputs[2])
        # keep alpha cut-outs: transparent where the base shader is transparent is handled by the base shader already
        nt.links.new(mix.outputs[0], out.inputs[0])
    else:
        nt.links.new(shader_out, out.inputs[0])
    return mat


def new_mat(name):
    m = bpy.data.materials.new(name); m.use_nodes = True
    nt = m.node_tree; nt.nodes.clear()
    return m, nt


def flat_mat(name, col, rough=.6):
    m, nt = new_mat(name)
    b = nt.nodes.new("ShaderNodeBsdfPrincipled")
    b.inputs["Base Color"].default_value = (*col, 1); b.inputs["Roughness"].default_value = rough
    return finish(m, nt, b.outputs[0])


def tex_mat(name, tex, scale=1.0, box=False, normal=None, moss=None, rough=.85, tint=None, vcol=False, nstr=.6):
    m, nt = new_mat(name)
    b = nt.nodes.new("ShaderNodeBsdfPrincipled")
    b.inputs["Roughness"].default_value = rough
    tc = nt.nodes.new("ShaderNodeTexCoord")
    mp = nt.nodes.new("ShaderNodeMapping"); mp.inputs["Scale"].default_value = (scale, scale, scale)
    nt.links.new(tc.outputs["Object" if box else "UV"], mp.inputs[0])
    t = nt.nodes.new("ShaderNodeTexImage"); t.image = img(tex)
    if box: t.projection = 'BOX'; t.projection_blend = .3
    nt.links.new(mp.outputs[0], t.inputs[0])
    col = t.outputs["Color"]
    if moss:  # moss on up-facing surfaces (world normal), broken by noise — same rule the Unity shader uses
        mt = nt.nodes.new("ShaderNodeTexImage"); mt.image = img(moss); mt.projection = 'BOX'; mt.projection_blend = .3
        mp2 = nt.nodes.new("ShaderNodeMapping"); mp2.inputs["Scale"].default_value = (scale * 2.2,) * 3
        nt.links.new(tc.outputs["Object"], mp2.inputs[0]); nt.links.new(mp2.outputs[0], mt.inputs[0])
        geo = nt.nodes.new("ShaderNodeNewGeometry")
        sep = nt.nodes.new("ShaderNodeSeparateXYZ"); nt.links.new(geo.outputs["Normal"], sep.inputs[0])
        nz = nt.nodes.new("ShaderNodeTexNoise"); nz.inputs["Scale"].default_value = 1.6
        nt.links.new(tc.outputs["Object"], nz.inputs[0])
        add = nt.nodes.new("ShaderNodeMath"); add.operation = 'MULTIPLY_ADD'
        nt.links.new(nz.outputs["Fac"], add.inputs[0]); add.inputs[1].default_value = .6; nt.links.new(sep.outputs["Z"], add.inputs[2])
        mr = nt.nodes.new("ShaderNodeMapRange"); mr.inputs["From Min"].default_value = .95; mr.inputs["From Max"].default_value = 1.12
        nt.links.new(add.outputs[0], mr.inputs["Value"])
        mx = nt.nodes.new("ShaderNodeMix"); mx.data_type = 'RGBA'
        nt.links.new(mr.outputs[0], mx.inputs[0]); nt.links.new(col, sock(mx, "A_Color")); nt.links.new(mt.outputs["Color"], sock(mx, "B_Color"))
        col = sock(mx, "Result_Color", True)
    if vcol:
        at = nt.nodes.new("ShaderNodeVertexColor"); at.layer_name = "Col"
        mx = nt.nodes.new("ShaderNodeMix"); mx.data_type = 'RGBA'; mx.blend_type = 'MULTIPLY'; mx.inputs[0].default_value = 1
        nt.links.new(col, sock(mx, "A_Color")); nt.links.new(at.outputs["Color"], sock(mx, "B_Color"))
        col = sock(mx, "Result_Color", True)
    if tint:
        mx = nt.nodes.new("ShaderNodeMix"); mx.data_type = 'RGBA'; mx.blend_type = 'MULTIPLY'; mx.inputs[0].default_value = 1
        nt.links.new(col, sock(mx, "A_Color")); sock(mx, "B_Color").default_value = (*tint, 1)
        col = sock(mx, "Result_Color", True)
    nt.links.new(col, b.inputs["Base Color"])
    if normal:
        nm = nt.nodes.new("ShaderNodeTexImage"); nm.image = img(normal, True)
        if box: nm.projection = 'BOX'; nm.projection_blend = .3
        nt.links.new(mp.outputs[0], nm.inputs[0])
        nn = nt.nodes.new("ShaderNodeNormalMap"); nn.inputs["Strength"].default_value = nstr
        nt.links.new(nm.outputs["Color"], nn.inputs["Color"]); nt.links.new(nn.outputs[0], b.inputs["Normal"])
    return finish(m, nt, b.outputs[0])


def card_mat(name, tex, translucency=.35, flat=None, glow=.85):
    """Alpha-clipped two-sided card. flat=colour → old-style flat fill (for the 'before' shot)."""
    m, nt = new_mat(name)
    b = nt.nodes.new("ShaderNodeBsdfPrincipled"); b.inputs["Roughness"].default_value = .65
    t = nt.nodes.new("ShaderNodeTexImage"); t.image = img(tex)
    uv = nt.nodes.new("ShaderNodeTexCoord"); nt.links.new(uv.outputs["UV"], t.inputs[0])
    # alpha clip at .5 (like Unity Alpha Clip)
    gt = nt.nodes.new("ShaderNodeMath"); gt.operation = 'GREATER_THAN'; gt.inputs[1].default_value = .5
    nt.links.new(t.outputs["Alpha"], gt.inputs[0])
    if flat:
        b.inputs["Base Color"].default_value = (*flat, 1); colsock = None
    else:
        at = nt.nodes.new("ShaderNodeVertexColor"); at.layer_name = "Col"
        mx = nt.nodes.new("ShaderNodeMix"); mx.data_type = 'RGBA'; mx.blend_type = 'MULTIPLY'; mx.inputs[0].default_value = 1
        nt.links.new(t.outputs["Color"], sock(mx, "A_Color")); nt.links.new(at.outputs["Color"], sock(mx, "B_Color"))
        colsock = sock(mx, "Result_Color", True)
        nt.links.new(colsock, b.inputs["Base Color"])
    shader = b.outputs[0]
    if colsock is not None:
        # Same light model the Unity foliage shader uses: soft normal . sun -> wrap ramp -> cool shadow / warm light.
        # (Cycles kills reflection on the back of a card, so cards are lit "by hand" here, like in the game shader.)
        sa = nt.nodes.new("ShaderNodeAttribute"); sa.attribute_name = "SoftN"
        vt = nt.nodes.new("ShaderNodeVectorTransform"); vt.vector_type = 'NORMAL'; vt.convert_from = 'OBJECT'; vt.convert_to = 'WORLD'
        nt.links.new(sa.outputs["Vector"], vt.inputs[0])
        dp = nt.nodes.new("ShaderNodeVectorMath"); dp.operation = 'DOT_PRODUCT'
        L = Vector(SUN_TO).normalized(); dp.inputs[1].default_value = tuple(L)
        nt.links.new(vt.outputs[0], dp.inputs[0])
        cr = nt.nodes.new("ShaderNodeValToRGB"); e = cr.color_ramp.elements; cr.label = "card_ramp"; dp.label = "card_sun"
        mr = nt.nodes.new("ShaderNodeMapRange"); mr.inputs["From Min"].default_value = -1; mr.inputs["From Max"].default_value = 1
        nt.links.new(sock(dp, "Value", True), mr.inputs["Value"]); nt.links.new(mr.outputs[0], cr.inputs[0])
        e[0].position, e[0].color = .0, (*RAMP['shadow'], 1)   # cool sky-lit shadow
        e[1].position, e[1].color = .62, (*RAMP['lit'], 1)  # warm sun
        e.new(.47).color = (*RAMP['mid'], 1)
        mx = nt.nodes.new("ShaderNodeMix"); mx.data_type = 'RGBA'; mx.blend_type = 'MULTIPLY'; mx.inputs[0].default_value = 1
        nt.links.new(colsock, sock(mx, "A_Color")); nt.links.new(cr.outputs[0], sock(mx, "B_Color"))
        em = nt.nodes.new("ShaderNodeEmission"); nt.links.new(sock(mx, "Result_Color", True), em.inputs[0])
        em.inputs[1].default_value = glow
        # a little real diffuse on top so the tree still casts/receives shadow on the grass
        df = nt.nodes.new("ShaderNodeBsdfDiffuse"); nt.links.new(colsock, df.inputs[0])
        dm = nt.nodes.new("ShaderNodeMixShader"); dm.inputs[0].default_value = .3; dm.label = "card_diffuse"
        nt.links.new(em.outputs[0], dm.inputs[1]); nt.links.new(df.outputs[0], dm.inputs[2])
        shader = dm.outputs[0]
    # cut-out
    tp = nt.nodes.new("ShaderNodeBsdfTransparent")
    cut = nt.nodes.new("ShaderNodeMixShader")
    nt.links.new(gt.outputs[0], cut.inputs[0]); nt.links.new(tp.outputs[0], cut.inputs[1]); nt.links.new(shader, cut.inputs[2])
    # haze only on the visible part
    if HAZE["on"]:
        out = nt.nodes.new("ShaderNodeOutputMaterial")
        cam = nt.nodes.new("ShaderNodeCameraData")
        mth = nt.nodes.new("ShaderNodeMath"); mth.operation = 'MULTIPLY'; mth.inputs[1].default_value = -HAZE["k"]; mth.label = "haze_k"
        ex = nt.nodes.new("ShaderNodeMath"); ex.operation = 'EXPONENT'
        inv = nt.nodes.new("ShaderNodeMath"); inv.operation = 'SUBTRACT'; inv.inputs[0].default_value = 1.0
        nt.links.new(sock(cam, "View Distance", True), mth.inputs[0]); nt.links.new(mth.outputs[0], ex.inputs[0]); nt.links.new(ex.outputs[0], inv.inputs[1])
        em = nt.nodes.new("ShaderNodeEmission"); em.label = "haze_col"; em.inputs[0].default_value = (*HAZE["col"], 1)
        hz = nt.nodes.new("ShaderNodeMixShader"); nt.links.new(inv.outputs[0], hz.inputs[0])
        nt.links.new(shader, hz.inputs[1]); nt.links.new(em.outputs[0], hz.inputs[2])
        nt.links.new(hz.outputs[0], cut.inputs[2])
        nt.links.new(cut.outputs[0], out.inputs[0])
    else:
        out = nt.nodes.new("ShaderNodeOutputMaterial"); nt.links.new(cut.outputs[0], out.inputs[0])
    return m


def mtn_mat():
    m, nt = new_mat("M_SB_Mtn")
    b = nt.nodes.new("ShaderNodeBsdfPrincipled"); b.inputs["Roughness"].default_value = .9
    geo = nt.nodes.new("ShaderNodeNewGeometry"); sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(geo.outputs["Position"], sep.inputs[0])
    nz = nt.nodes.new("ShaderNodeTexNoise"); nz.inputs["Scale"].default_value = .02
    nt.links.new(geo.outputs["Position"], nz.inputs[0])
    ad = nt.nodes.new("ShaderNodeMath"); ad.operation = 'MULTIPLY_ADD'; ad.inputs[1].default_value = 40
    nt.links.new(nz.outputs["Fac"], ad.inputs[0]); nt.links.new(sep.outputs["Z"], ad.inputs[2])
    # snow also needs a flat-ish slope
    sl = nt.nodes.new("ShaderNodeSeparateXYZ"); nt.links.new(geo.outputs["Normal"], sl.inputs[0])
    mm = nt.nodes.new("ShaderNodeMath"); mm.operation = 'MULTIPLY_ADD'; mm.inputs[1].default_value = 60
    nt.links.new(sl.outputs["Z"], mm.inputs[0]); nt.links.new(ad.outputs[0], mm.inputs[2])
    cr = nt.nodes.new("ShaderNodeValToRGB"); e = cr.color_ramp.elements
    mr = nt.nodes.new("ShaderNodeMapRange"); mr.inputs["From Min"].default_value = 40; mr.inputs["From Max"].default_value = 230
    nt.links.new(mm.outputs[0], mr.inputs["Value"]); nt.links.new(mr.outputs[0], cr.inputs[0])
    e[0].position, e[0].color = 0, (.16, .26, .20, 1)
    e[1].position, e[1].color = 1, (.95, .95, 1.0, 1)
    e.new(.45).color = (.36, .40, .46, 1); e.new(.62).color = (.50, .50, .58, 1); el = e.new(.80); el.color = (.92, .92, .97, 1)
    cr.color_ramp.interpolation = 'CONSTANT'  # painted: hard colour steps, no gradient mush
    nt.links.new(cr.outputs[0], b.inputs["Base Color"])
    return finish(m, nt, b.outputs[0])


# ------------------------------------------------------------------ geometry: tree
def tube(path, radii, sides=10, flare=0.0, v_scale=1.0, u_rep=2.0):
    verts, faces, uvs, nrm = [], [], [], []
    L = 0.0; ring0 = None
    for i, (p, r) in enumerate(zip(path, radii)):
        if i > 0: L += (path[i] - path[i - 1]).length
        d = (path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]).normalized()
        a = d.cross(Vector((1, 0, 0)) if abs(d.x) < .9 else Vector((0, 1, 0))).normalized(); b = d.cross(a)
        ring = []
        for k in range(sides + 1):
            th = 2 * math.pi * k / sides
            rr = r
            if flare and i < 3:  # root flares at the trunk base
                rr *= 1 + flare * max(0, math.cos(5 * th + .7)) ** 2 * (1 - i / 3)
            rr *= 1 + .06 * noise.noise(Vector((math.cos(th) * 2, math.sin(th) * 2, L * .8)))
            n = a * math.cos(th) + b * math.sin(th)
            verts.append(p + n * rr); nrm.append(n); ring.append(len(verts) - 1)
        if ring0 is not None:
            for k in range(sides):
                faces.append((ring0[k], ring0[k + 1], ring[k + 1], ring[k]))
                v0 = (L - seglen) * v_scale; v1 = L * v_scale
                uvs.append(((k / sides * u_rep, v0), ((k + 1) / sides * u_rep, v0), ((k + 1) / sides * u_rep, v1), (k / sides * u_rep, v1)))
        ring0 = ring; seglen = (path[i] - path[i - 1]).length if i > 0 else 0
        if i < len(path) - 1: seglen = (path[i + 1] - path[i]).length
    return verts, faces, uvs


def branch_path(p0, d, length, n, bend, rng):
    pts = [p0.copy()]; p = p0.copy(); d = d.normalized()
    for i in range(n):
        d = (d + Vector((rng.gauss(0, bend), rng.gauss(0, bend), rng.gauss(0, bend * .5)))).normalized()
        p = p + d * (length / n); pts.append(p.copy())
    return pts


def build_tree(seed=3, coll=None, old_style=False):
    if not old_style:
        return build_tree_v2(seed, coll)
    rng = random.Random(seed)
    V, F, U = [], [], []

    def add_tube(path, r0, r1, flare=0.0):
        n = len(path); radii = [r0 + (r1 - r0) * (i / (n - 1)) ** .8 for i in range(n)]
        v, f, u = tube(path, radii, sides=12 if flare else 8, flare=flare, v_scale=.45, u_rep=2 if r0 > .2 else 1)
        o = len(V); V.extend(v); F.extend([tuple(i + o for i in q) for q in f]); U.extend(u)

    trunk = branch_path(Vector((0, 0, -.3)), Vector((.03, .02, 1)), 3.6, 8, .05, rng)
    add_tube(trunk, .7, .42, flare=1.0)
    tips = []
    top = trunk[-1]
    for k in range(4):
        ang = k * math.pi / 2 + rng.uniform(-.4, .4)
        d = Vector((math.cos(ang), math.sin(ang), .75))
        start = trunk[-2 - (k % 2)]
        lp = branch_path(start, d, rng.uniform(2.6, 3.4), 5, .12, rng)
        add_tube(lp, .3, .12)
        tips.append((lp[-1] + Vector((0, 0, .6)), 2.3))
        for j in range(2):
            a2 = ang + (j - .5) * 1.3 + rng.uniform(-.2, .2)
            d2 = Vector((math.cos(a2), math.sin(a2), .7))
            sp = branch_path(lp[2 + j], d2, rng.uniform(1.4, 2.0), 3, .15, rng)
            add_tube(sp, .12, .05)
            tips.append((sp[-1] + Vector((0, 0, .4)), 1.7))
    tips.append((top + Vector((0, 0, 2.2)), 2.6))
    trunk_ob = mesh_obj("SB_Oak_Trunk", V, F, U, coll=coll)
    trunk_ob.data.materials.append(MAT["trunk_old" if old_style else "bark"])

    # canopy
    LV, LF, LU, LN, LC = [], [], [], [], []
    center = sum((t[0] for t in tips), Vector()) / len(tips)
    if old_style:
        for i, (c, r) in enumerate(tips):  # old look: smooth green balls
            bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=3, radius=r * .95)
            for v in bm.verts: v.co = v.co * (1 + .08 * noise.noise(v.co * 1.3 + Vector((i, 0, 0)))) + c
            me = bpy.data.meshes.new("ball"); bm.to_mesh(me); bm.free()
            o = bpy.data.objects.new(f"SB_Old_Ball{i}", me); (coll or scene.collection).objects.link(o)
            for p in me.polygons: p.use_smooth = True
            me.materials.append(MAT["leaf_old"])
        return trunk_ob
    for ci, (c, r) in enumerate(tips):
        tint = (1 + rng.uniform(-.08, .08), 1 + rng.uniform(-.06, .06), 1 + rng.uniform(-.1, .05))
        ncard = int(260 * (r / 2.0) ** 2)
        for _ in range(ncard):
            # point inside a squashed sphere, biased to the shell
            while True:
                d = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-1, 1)))
                if d.length <= 1: break
            d = d * (.35 + .65 * d.length ** .3)
            p = c + Vector((d.x, d.y, d.z * .78)) * r
            out = (p - c).normalized() if (p - c).length > 1e-3 else Vector((0, 0, 1))
            # spherical normal: from the whole crown centre + clump centre, biased up (soft painted shading)
            nrm = ((p - center).normalized() * .6 + out * .4 + Vector((0, 0, .12))).normalized()
            s = rng.uniform(.62, .95) * (r / 2.0) ** .5
            # card faces roughly outward with a random roll
            z = (out + Vector((rng.gauss(0, .3), rng.gauss(0, .3), rng.gauss(0, .3)))).normalized()
            x = z.cross(Vector((0, 0, 1)))
            if x.length < 1e-3: x = Vector((1, 0, 0))
            x.normalize(); y = z.cross(x)
            roll = rng.uniform(0, 2 * math.pi)
            x, y = x * math.cos(roll) + y * math.sin(roll), -x * math.sin(roll) + y * math.cos(roll)
            o = len(LV)
            for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                LV.append(p + x * sx * s * .5 + y * sy * s * .5); LN.append(nrm)
                # darker deep inside the crown (painted AO), lighter on top
                inner = (p - center).length / 4.5
                ao = max(.5, min(1.12, .55 + .45 * inner + .25 * (p.z - center.z) / 3))
                LC.append((ao * tint[0], ao * tint[1], ao * tint[2], 1))
            LF.append((o, o + 1, o + 2, o + 3)); LU.append(((0, 0), (1, 0), (1, 1), (0, 1)))
    leaves = mesh_obj("SB_Oak_Leaves", LV, LF, LU, normals=LN, cols=LC, coll=coll)
    leaves.data.materials.append(MAT["leaf"])
    # dark core blobs so you never see the sky through the crown
    CV, CF, CN = [], [], []
    for ci, (c, r) in enumerate(tips):
        bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=2, radius=r * .62)
        bm.verts.ensure_lookup_table()
        o = len(CV)
        for v in bm.verts:
            CV.append(v.co + c); CN.append(((v.co + c - center).normalized() + Vector((0, 0, .3))).normalized())
        for f in bm.faces: CF.append(tuple(o + v.index for v in f.verts))
        bm.free()
    core = mesh_obj("SB_Oak_Core", CV, CF, normals=CN, coll=coll)
    core.data.materials.append(MAT["core"])
    return trunk_ob, leaves, core


def smooth_path(pts, sub=4):
    """Catmull-Rom resample so trunks/limbs bend smoothly instead of in kinks."""
    out = []
    P = [pts[0]] + pts + [pts[-1]]
    for i in range(1, len(P) - 2):
        p0, p1, p2, p3 = P[i - 1], P[i], P[i + 1], P[i + 2]
        for s in range(sub):
            u = s / sub
            out.append(0.5 * ((2 * p1) + (-p0 + p2) * u + (2 * p0 - 5 * p1 + 4 * p2 - p3) * u * u + (-p0 + 3 * p1 - 3 * p2 + p3) * u ** 3))
    out.append(pts[-1].copy())
    return out


def build_tree_v2(seed=3, coll=None):
    """Tidy storybook oak: smooth trunk with root flares, limbs that visibly reach into the crown,
    and a crown made of READABLE rounded leaf clumps (cards sit on each clump's shell and face outward)."""
    rng = random.Random(seed)
    V, F, U = [], [], []

    def add_tube(path, r0, r1, sides, flare=0.0, power=.8):
        path = smooth_path(path, 4)
        n = len(path); radii = [r0 + (r1 - r0) * (i / (n - 1)) ** power for i in range(n)]
        v, f, u = tube(path, radii, sides=sides, flare=flare, v_scale=.45, u_rep=2 if r0 > .2 else 1)
        o = len(V); V.extend(v); F.extend([tuple(i + o for i in q) for q in f]); U.extend(u)

    # trunk: gentle S-curve
    trunk = [Vector((0, 0, -.4)), Vector((.05, 0, 1.0)), Vector((.18, .05, 2.4)), Vector((.12, .1, 3.6)), Vector((0, .05, 4.6))]
    add_tube(trunk, .78, .34, 18, flare=1.1, power=.6)
    top = trunk[-1]
    clumps = [(Vector((0, .1, 7.4)), 2.1)]
    ring1 = []
    for k in range(5):
        a = k * 2 * math.pi / 5 + .3 + rng.uniform(-.15, .15)
        d = rng.uniform(2.8, 3.1)
        c = Vector((math.cos(a) * d, math.sin(a) * d, rng.uniform(5.7, 6.3)))
        ring1.append((c, rng.uniform(1.65, 1.85), a))
    ring2 = []
    for k in range(4):
        a = k * 2 * math.pi / 4 + 1.0 + rng.uniform(-.2, .2)
        d = rng.uniform(3.7, 4.1)
        ring2.append((Vector((math.cos(a) * d, math.sin(a) * d, rng.uniform(4.9, 5.3))), rng.uniform(1.2, 1.4), a))
    # limbs from the trunk top to every ring-1 clump centre (ends hidden inside the clump)
    for c, r, a in ring1:
        start = trunk[-2].lerp(trunk[-1], rng.uniform(.2, .8))
        mid = start.lerp(c, .5) + Vector((0, 0, .5))
        add_tube([start, mid, c], .3, .1, 10)
        clumps.append((c, r))
    for c, r, a in ring2:  # sub-branches from the nearest limb's midpoint
        near = min(ring1, key=lambda q: (Vector((math.cos(q[2]), math.sin(q[2]), 0)) - Vector((math.cos(a), math.sin(a), 0))).length)
        start = top.lerp(near[0], .45)
        add_tube([start, start.lerp(c, .5) + Vector((0, 0, .25)), c], .16, .06, 8)
        clumps.append((c, r))
    for k in range(3):  # inner clumps fill the gaps around the main stem
        a = k * 2 * math.pi / 3 + .9
        c = Vector((math.cos(a) * 1.4, math.sin(a) * 1.4, 6.6 + rng.uniform(-.2, .2)))
        clumps.append((c, rng.uniform(1.6, 1.8)))
    add_tube([top, top + Vector((0, 0, 1.2)), clumps[0][0]], .3, .12, 10)
    trunk_ob = mesh_obj("SB_Oak_Trunk", V, F, U, coll=coll)
    trunk_ob.data.materials.append(MAT["bark"])

    crown_c = sum((c for c, r in clumps), Vector()) / len(clumps)
    zmin = min(c.z - r * .6 for c, r in clumps); zmax = max(c.z + r * .8 for c, r in clumps)
    LV, LF, LU, LN, LC = [], [], [], [], []
    CV, CF, CN = [], [], []
    for ci, (c, r) in enumerate(clumps):
        tint = (1 + rng.uniform(-.06, .06), 1 + rng.uniform(-.05, .05), 1 + rng.uniform(-.08, .04))
        n = int(240 * (r / 2.0) ** 2)
        ga = math.pi * (3 - math.sqrt(5))
        for i in range(n):  # fibonacci sphere + jitter: even coverage = tidy clump
            z = 1 - 2 * (i + .5) / n
            rr = math.sqrt(1 - z * z); th = ga * i + rng.uniform(-.25, .25)
            d = Vector((math.cos(th) * rr, math.sin(th) * rr, z))
            sq = .82 if d.z > 0 else .55  # rounded top, flatter bottom (cloud-like)
            p = c + Vector((d.x, d.y, d.z * sq)) * r * rng.uniform(.86, .96)
            shell_n = Vector((d.x, d.y, d.z / sq)).normalized()
            nrm = (shell_n * .8 + (p - crown_c).normalized() * .2).normalized()
            s = rng.uniform(.8, 1.0) * r * .36
            zc = (shell_n + Vector((rng.gauss(0, .12), rng.gauss(0, .12), rng.gauss(0, .12)))).normalized()
            x = zc.cross(Vector((0, 0, 1)))
            if x.length < 1e-3: x = Vector((1, 0, 0))
            x.normalize(); y = zc.cross(x)
            roll = rng.uniform(-.5, .5)  # keep leaves roughly "upright" on the card: neater silhouette
            x, y = x * math.cos(roll) + y * math.sin(roll), -x * math.sin(roll) + y * math.cos(roll)
            h = (p.z - zmin) / (zmax - zmin)
            ao = max(.58, min(1.15, .66 + .3 * max(0, shell_n.z) + .25 * h - .12 * max(0, -shell_n.z)))
            o = len(LV)
            for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                LV.append(p + x * sx * s * .5 + y * sy * s * .5); LN.append(nrm)
                LC.append((ao * tint[0], ao * tint[1], ao * tint[2], 1))
            LF.append((o, o + 1, o + 2, o + 3)); LU.append(((0, 0), (1, 0), (1, 1), (0, 1)))
        bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=2, radius=1)
        bm.verts.ensure_lookup_table(); o = len(CV)
        for v in bm.verts:
            sq = .82 if v.co.z > 0 else .55
            q = Vector((v.co.x, v.co.y, v.co.z * sq)) * r * .66
            CV.append(q + c); CN.append(Vector((v.co.x, v.co.y, v.co.z / sq)).normalized())
        for f in bm.faces: CF.append(tuple(o + v.index for v in f.verts))
        bm.free()
    leaves = mesh_obj("SB_Oak_Leaves", LV, LF, LU, normals=LN, cols=LC, coll=coll)
    leaves.data.materials.append(MAT["leaf"])
    core = mesh_obj("SB_Oak_Core", CV, CF, normals=CN, coll=coll)
    core.data.materials.append(MAT["core"])
    return trunk_ob, leaves, core


def build_rock_v2(name, seed, dims=(1.6, 1.2, 1.0), coll=None):
    """Clean boulder: few big planes (convex hull) with rounded, bevelled edges — reads as 'painted planes'."""
    rng = random.Random(seed)
    bm = bmesh.new()
    for i in range(22):
        th = rng.uniform(0, 2 * math.pi); z = rng.uniform(-.35, 1.0)
        r = math.sqrt(max(0, 1 - z * z * .85)) * rng.uniform(.88, 1.0)
        bm.verts.new(Vector((math.cos(th) * r * dims[0], math.sin(th) * r * dims[1], max(z, -.2) * dims[2])))
    bmesh.ops.convex_hull(bm, input=bm.verts[:])
    bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(12), verts=bm.verts[:], edges=bm.edges[:])
    bmesh.ops.bevel(bm, geom=bm.edges[:] + bm.verts[:], offset=min(dims) * .13, offset_type='OFFSET', segments=3,
                    profile=.6, affect='EDGES', clamp_overlap=True)
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=1, use_grid_fill=True)
    for v in bm.verts:
        v.co += v.normal * .025 * fbm(v.co, 1.2, seed)
        v.co.z = max(v.co.z, -.25)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new(name, me); (coll or scene.collection).objects.link(ob)
    for p in me.polygons: p.use_smooth = True
    bpy.context.view_layer.update()
    bpy.context.view_layer.objects.active = ob
    for o in bpy.context.view_layer.objects: o.select_set(o is ob)
    try:
        bpy.ops.object.shade_smooth_by_angle(angle=math.radians(40))
    except Exception as e:
        print("smooth by angle:", e)
    me.materials.append(MAT["rock"])
    return ob


# ------------------------------------------------------------------ geometry: rock
def build_rock(name, seed, dims=(1.6, 1.2, 1.0), coll=None, old_style=False):
    if not old_style:
        return build_rock_v2(name, seed, dims, coll)
    rng = random.Random(seed)
    bm = bmesh.new()
    if old_style:
        bmesh.ops.create_icosphere(bm, subdivisions=3, radius=1)
        for v in bm.verts: v.co = Vector((v.co.x * dims[0], v.co.y * dims[1], v.co.z * dims[2])) * (1 + .18 * noise.noise(v.co * 1.7 + Vector((seed, 0, 0))))
    else:
        pts = []
        for i in range(38):
            th = rng.uniform(0, 2 * math.pi); z = rng.uniform(-.6, 1.0)
            r = math.sqrt(max(0, 1 - z * z)) * rng.uniform(.82, 1.0)
            pts.append(Vector((math.cos(th) * r * dims[0], math.sin(th) * r * dims[1], z * dims[2] * rng.uniform(.85, 1.0))))
        for p in pts: bm.verts.new(p)
        bmesh.ops.convex_hull(bm, input=bm.verts[:])
        bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(8), verts=bm.verts[:], edges=bm.edges[:])
        bmesh.ops.triangulate(bm, faces=bm.faces[:])
        bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=2, use_grid_fill=True)
        for v in bm.verts:  # gentle irregularity, keep planes
            v.co += v.normal * .03 * fbm(v.co, 1.4, seed)
    for v in bm.verts:
        v.co.z = max(v.co.z, -.25)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new(name, me); (coll or scene.collection).objects.link(ob)
    for p in me.polygons: p.use_smooth = True
    if not old_style:
        bpy.context.view_layer.objects.active = ob
        for o in bpy.context.view_layer.objects: o.select_set(o is ob)
        try:
            bpy.ops.object.shade_smooth_by_angle(angle=math.radians(22))
        except Exception as e:
            print("smooth by angle:", e)
    me.materials.append(MAT["rock_old" if old_style else "rock"])
    return ob


# ------------------------------------------------------------------ geometry: grass clump(s)
def grass_clumps(name, positions, rng, coll=None, mat="grass"):
    V, F, U, N, C = [], [], [], [], []
    for (p, s) in positions:
        yaw0 = rng.uniform(0, math.pi)
        hue = rng.uniform(.92, 1.08)
        for k in range(4):
            yaw = yaw0 + k * math.pi / 4
            dx, dy = math.cos(yaw), math.sin(yaw)
            w, h = .5 * s, .4 * s * rng.uniform(.7, 1.3)
            tilt = Vector((rng.gauss(0, .05), rng.gauss(0, .05), 0))
            o = len(V)
            for (u, v) in ((0, 0), (1, 0), (1, 1), (0, 1)):
                q = p + Vector((dx * (u - .5) * w, dy * (u - .5) * w, v * h)) + tilt * v * h
                V.append(q); N.append(Vector((dx * .15, dy * .15, 1)).normalized())
                g = 1.15 * rng.uniform(.95, 1.05); C.append((g * hue, g, g * .92, 1))
            F.append((o, o + 1, o + 2, o + 3)); U.append(((0, 0), (1, 0), (1, 1), (0, 1)))
    ob = mesh_obj(name, V, F, U, normals=N, cols=C, coll=coll)
    ob.data.materials.append(MAT[mat])
    return ob


# ------------------------------------------------------------------ ground, mountains, world
def ground_h(x, y):
    r = math.hypot(x, y)
    rim = max(0.0, r - 18) ** 1.5 * .035
    return .35 * fbm(Vector((x, y, 0)), .07, 11) + rim + .25 * math.sin(x * .15) * math.cos(y * .12)


def build_ground(coll, mat):
    n, S = 110, 120.0
    V, F, U = [], [], []
    for j in range(n + 1):
        for i in range(n + 1):
            x, y = (i / n - .5) * S, (j / n - .5) * S
            V.append(Vector((x, y, ground_h(x, y))));
    for j in range(n):
        for i in range(n):
            a = j * (n + 1) + i
            F.append((a, a + 1, a + n + 2, a + n + 1))
            U.append(((i / n, j / n), ((i + 1) / n, j / n), ((i + 1) / n, (j + 1) / n), (i / n, (j + 1) / n)))
    ob = mesh_obj("SB_Ground", V, F, U, coll=coll); ob.data.materials.append(MAT[mat]); return ob


def build_mountains(coll, mat):
    """Distant ridge band (ridged noise heightfield) — reads as a mountain range through the haze."""
    nx, ny = 160, 40
    V, F = [], []
    for j in range(ny + 1):
        for i in range(nx + 1):
            x = (i / nx - .5) * 900; y = 170 + j / ny * 260
            q = Vector((x * .006, y * .006, 0))
            ridge = 1 - abs(noise.noise(q) )
            ridge = ridge ** 2 * .7 + .3 * (1 - abs(noise.noise(q * 2.3 + Vector((3, 1, 0))))) ** 2
            band = math.sin(min(1, j / ny * 1.6) * math.pi * .5)
            h = band * (30 + 115 * ridge) + 15 * fbm(q * 4, 1, 5)
            V.append(Vector((x, y, h - 10)))
    for j in range(ny):
        for i in range(nx):
            a = j * (nx + 1) + i; F.append((a, a + 1, a + nx + 2, a + nx + 1))
    ob = mesh_obj("SB_Mountains", V, F, coll=coll); ob.data.materials.append(MAT[mat])


def world(style):
    w = bpy.data.worlds.new("W"); scene.world = w; w.use_nodes = True
    nt = w.node_tree; nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputWorld")
    tc = nt.nodes.new("ShaderNodeTexCoord"); sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(tc.outputs["Generated"], sep.inputs[0])
    cr = nt.nodes.new("ShaderNodeValToRGB"); nt.links.new(sep.outputs["Z"], cr.inputs[0])
    e = cr.color_ramp.elements
    if style == "after":
        e[0].position, e[0].color = 0.0, (.95, .86, .70, 1)
        e[1].position, e[1].color = .45, (.22, .46, .86, 1)
        e.new(.12).color = (.78, .82, .88, 1)
    else:
        e[0].position, e[0].color = 0.0, (.80, .84, .88, 1)
        e[1].position, e[1].color = .5, (.62, .72, .84, 1)
    bg_cam = nt.nodes.new("ShaderNodeBackground"); nt.links.new(cr.outputs[0], bg_cam.inputs[0])
    bg_amb = nt.nodes.new("ShaderNodeBackground")
    bg_amb.inputs[0].default_value = (.50, .64, .92, 1) if style == "after" else (.75, .75, .75, 1)
    bg_amb.inputs[1].default_value = .8 if style == "after" else .6
    lp = nt.nodes.new("ShaderNodeLightPath"); mx = nt.nodes.new("ShaderNodeMixShader")
    nt.links.new(lp.outputs["Is Camera Ray"], mx.inputs[0]); nt.links.new(bg_amb.outputs[0], mx.inputs[1]); nt.links.new(bg_cam.outputs[0], mx.inputs[2])
    nt.links.new(mx.outputs[0], out.inputs[0])
    ld = bpy.data.lights.new("Sun", 'SUN')
    if style == "after":
        ld.energy, ld.color, ld.angle = 6.0, (1.0, .82, .58), math.radians(3)
        rot = (-Vector(SUN_TO)).to_track_quat('-Z', 'Y').to_euler()
    else:
        ld.energy, ld.color, ld.angle = 3.2, (1, 1, 1), math.radians(1)
        rot = Vector((.3, .8, -.5)).to_track_quat('-Z', 'Y').to_euler()
    so = bpy.data.objects.new("Sun", ld); scene.collection.objects.link(so); so.rotation_euler = rot


def camera():
    cd = bpy.data.cameras.new("Cam"); cd.lens = 30
    co = bpy.data.objects.new("Cam", cd); scene.collection.objects.link(co)
    co.location = (-3.0, -17.5, 1.8)
    look = Vector((1.0, 0, 4.4)) - co.location
    co.rotation_euler = look.to_track_quat('-Z', 'Y').to_euler()
    scene.camera = co


def render(path, w=1280, h=720):
    scene.render.engine = 'CYCLES'; scene.cycles.device = 'CPU'; scene.cycles.samples = SAMPLES
    scene.cycles.use_denoising = True
    scene.cycles.transparent_max_bounces = 24; scene.cycles.max_bounces = 4
    scene.render.resolution_x, scene.render.resolution_y = w, h
    scene.view_settings.view_transform = 'AgX'
    try: scene.view_settings.look = 'AgX - Punchy'
    except Exception: pass
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    print("rendered", path)


# ------------------------------------------------------------------ build a shot
MAT = {}


def setup_mats(style):
    MAT.clear()
    HAZE["on"] = style == "after"
    if style == "after":
        MAT["bark"] = tex_mat("M_SB_Bark", "T_SB_Bark_BaseColor", normal="T_SB_Bark_Normal", nstr=.8)
        MAT["leaf"] = card_mat("M_SB_Leaf", "T_SB_LeafClump_BaseColor", .3)
        MAT["core"] = flat_mat("M_SB_LeafCore", (.025, .07, .03), 1.0)
        MAT["rock"] = tex_mat("M_SB_Stone", "T_SB_Stone_BaseColor", scale=.55, box=True, normal="T_SB_Stone_Normal", moss="T_SB_Moss_BaseColor", nstr=.5, tint=(.82, .79, .78))
        MAT["grass"] = card_mat("M_SB_Grass", "T_SB_GrassBlades_BaseColor", .45, glow=1.25)
        MAT["ground"] = tex_mat("M_SB_Meadow", "T_SB_Meadow_BaseColor", scale=12, normal="T_SB_Meadow_Normal", nstr=.3)
        MAT["mtn"] = mtn_mat()
    else:  # how the valley looks now: flat fills, neutral light
        MAT["trunk_old"] = flat_mat("M_Old_Trunk", (.33, .21, .12), .8)
        MAT["leaf_old"] = flat_mat("M_Old_Leaf", (.20, .55, .10), .7)
        MAT["rock_old"] = flat_mat("M_Old_Rock", (.45, .45, .45), .8)
        MAT["grass"] = card_mat("M_Old_Grass", "T_SB_GrassBlades_BaseColor", 0, flat=(.30, .55, .18))
        MAT["ground"] = flat_mat("M_Old_Ground", (.22, .20, .09), .9)
        MAT["mtn"] = flat_mat("M_Old_Mtn", (.42, .42, .42), .9)


def build_shot(style):
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    setup_mats(style)
    old = style == "before"
    coll = scene.collection
    world(style); camera()
    build_ground(coll, "ground"); build_mountains(coll, "mtn")
    tree = build_tree(3, coll, old_style=old)
    rocks = []
    for i, (x, y, rz, s, dims) in enumerate([(-4.2, -6.0, .4, 1.0, (1.6, 1.2, 1.0)), (4.6, -4.5, 1.9, 1.3, (1.9, 1.3, 1.2)),
                                             (-1.6, 2.6, 2.8, .8, (1.4, 1.0, .9)), (-6.5, 1.5, .9, 1.6, (2.0, 1.5, 1.4))]):
        r = build_rock(f"SB_Rock{i}", 10 + i, dims, coll, old_style=old)
        r.location = (x, y, ground_h(x, y)); r.rotation_euler = (0, 0, rz); r.scale = (s, s, s); rocks.append(r)
    rng = random.Random(4)
    pos = []
    for _ in range(4200):
        r = 19 * rng.random() ** .8; a = rng.uniform(0, 2 * math.pi)
        x, y = math.cos(a) * r, math.sin(a) * r
        if abs(x - (-3.0 + (y + 15.5) * .2)) < .8 and y < -8: continue  # little path toward the camera
        pos.append((Vector((x, y, ground_h(x, y) - .03)), rng.uniform(.6, 1.1)))
    grass = grass_clumps("SB_GrassField", pos, rng, coll)
    return tree, rocks


def export_assets():
    """Export standalone FBX for Unity (one clean model per file, pivot at the ground)."""
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    setup_mats("after")
    coll = bpy.data.collections.new("Export"); scene.collection.children.link(coll)

    def fbx(obs, fname):
        bpy.context.view_layer.update()
        for o in bpy.context.view_layer.objects: o.select_set(o in obs)
        bpy.context.view_layer.objects.active = obs[0]
        bpy.ops.export_scene.fbx(filepath=os.path.join(MODELS, fname), use_selection=True, apply_unit_scale=True,
                                 apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
                                 mesh_smooth_type='FACE', colors_type='SRGB', bake_space_transform=True,
                                 add_leaf_bones=False, path_mode='STRIP')
        print("exported", fname)
    t = build_tree(3, coll); fbx(list(t), "SB_Oak_A.fbx")
    r = build_rock("SB_Boulder_A", 10, (1.6, 1.2, 1.0), coll); r.location = (20, 0, 0); fbx([r], "SB_Boulder_A.fbx")
    g = grass_clumps("SB_GrassClump_A", [(Vector((0, 0, 0)), 1.0)], random.Random(1), coll); fbx([g], "SB_GrassClump_A.fbx")


if __name__ == "__main__":
    for style in ("before", "after"):
        if ONLY and ONLY != style: continue
        build_shot(style)
        render(os.path.join(SHOTS, f"sb_{style}.png"))
        if style == "after" and "--showcase" in argv:
            for nm, loc, look, lens in (("tree", (-6.5, -9.5, 2.2), (0, 0, 4.6), 32),
                                        ("rock", (2.2, -9.0, 1.2), (4.6, -4.5, .6), 40),
                                        ("grass", (-5.0, -10.5, .6), (-3.6, -6.0, .3), 35)):
                co = scene.camera; co.data.lens = lens; co.location = loc
                co.rotation_euler = (Vector(look) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
                render(os.path.join(SHOTS, f"sb_close_{nm}.png"))
    if EXPORT:
        export_assets()
