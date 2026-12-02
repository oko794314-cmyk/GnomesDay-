"""Gnomes Day — biome kit, batch 1 (Blender 4.x/5.x, also runs as `python biome_kit.py` with the `bpy` module).

  blender -b -P biome_kit.py -- <repo_root>        or        python biome_kit.py <repo_root>

Original procedural models for the 7-biome world (docs/design/WORLD_7_BIOMES_UA.md):
  BM_Spruce_Carpathian_A/B (LOD0, LOD1)  — biome 1, narrow drooping-branch spruce, bark + needle cards
  BM_Cliff_Limestone (LOD0, LOD1)        — biome 1, strata wall chunk with flat facets, moss on top faces
  BM_Pinnacle_Limestone (LOD0, LOD1)     — biome 1 «Kamianyi Palets», needle rock
  BM_Boulder_A/B                         — boulders with moss
  BM_Fern_A                              — fern rosette (cards)
  BM_GiantMushroom_A                     — biome 2 «Korolivska Shapka», stem + cap + glowing gills
  BM_RuinColumn_Whole / _Broken, BM_RuinArch — biome 5 ruins
  BM_SaltCluster_A                       — biome 3 crystals

Every mesh: metres, origin on the ground, UVs, vertex colour `Col` = baked ambient occlusion (RGB) + moss mask (A).
Materials (Unity: multiply BaseColor by Col.rgb; for rock/ruin lerp to T_Moss by Col.a):
  BM_Bark, BM_Needles(alpha), BM_Limestone, BM_Fern(alpha), BM_MushCap, BM_MushGills(emission), BM_MushStem,
  BM_RuinStone, BM_Salt.
Writes FBX to Assets/World/Biomes/Models, previews to docs/team/shots/biomes, the .blend to ArtSource/Biomes.
"""
import bpy, bmesh, math, random, os, sys, json, time
from mathutils import Vector, noise, Matrix

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
ROOT = os.path.abspath(argv[0]) if argv else os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
TEX = os.path.join(ROOT, "Assets/World/Biomes/Textures")
MODELS = os.path.join(ROOT, "Assets/World/Biomes/Models")
SHOTS = os.path.join(ROOT, "docs/team/shots/biomes")
FAST = "--fast" in argv
for d in (MODELS, SHOTS):
    os.makedirs(d, exist_ok=True)
info = {}

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene


# ------------------------------------------------------------------ mesh builder
class MB:
    def __init__(self):
        self.v, self.f, self.uv, self.m, self.nrm = [], [], [], [], []

    def add(self, p, n=None):
        self.v.append(Vector(p)); self.nrm.append(n); return len(self.v) - 1

    def face(self, idx, uvs, mat=0):
        self.f.append(list(idx)); self.uv.append(list(uvs)); self.m.append(mat)

    def build(self, name, mats, smooth=True):
        me = bpy.data.meshes.new(name)
        me.from_pydata([tuple(v) for v in self.v], [], self.f)
        uvl = me.uv_layers.new(name="UVMap")
        for poly, uvs in zip(me.polygons, self.uv):
            for li, uv in zip(poly.loop_indices, uvs):
                uvl.data[li].uv = uv
        for poly, mi in zip(me.polygons, self.m):
            poly.material_index = mi; poly.use_smooth = smooth
        me.color_attributes.new("Col", 'BYTE_COLOR', 'CORNER')
        me.update()
        if any(n is not None for n in self.nrm):  # custom (e.g. spherical foliage) normals
            vn = []
            for i, n in enumerate(self.nrm):
                vn.append(tuple(n) if n is not None else tuple(me.vertices[i].normal))
            try:
                me.normals_split_custom_set_from_vertices(vn)
            except Exception as e:
                print("custom normals skipped:", e)
        ob = bpy.data.objects.new(name, me)
        scene.collection.objects.link(ob)
        for mn in mats:
            ob.data.materials.append(MATS[mn])
        return ob


def tris(ob): return sum(len(p.vertices) - 2 for p in ob.data.polygons)


# ------------------------------------------------------------------ materials (preview in Blender; Unity rebuilds from the same textures)
def img(name, colorspace="sRGB"):
    p = os.path.join(TEX, name)
    im = bpy.data.images.load(p, check_existing=True)
    im.colorspace_settings.name = colorspace
    return im


def make_mat(name, base, normal=None, alpha=False, emission=None, emis_col=(1, .7, .35), emis_str=3.0,
             moss=False, rough=.85, tint=(1, 1, 1), sss=0.0, ao_strength=1.0):
    m = bpy.data.materials.new(name); m.use_nodes = True
    nt = m.node_tree; N = nt.nodes; L = nt.links
    bsdf = N["Principled BSDF"]
    tc = N.new("ShaderNodeTexCoord")
    ti = N.new("ShaderNodeTexImage"); ti.image = img(base); L.new(tc.outputs["UV"], ti.inputs["Vector"])
    col = ti.outputs["Color"]
    vc = N.new("ShaderNodeVertexColor"); vc.layer_name = "Col"
    if moss:
        tm = N.new("ShaderNodeTexImage"); tm.image = img("T_Moss_BaseColor.png")
        mp = N.new("ShaderNodeMapping"); mp.inputs["Scale"].default_value = (2.5, 2.5, 2.5)
        L.new(tc.outputs["UV"], mp.inputs["Vector"]); L.new(mp.outputs["Vector"], tm.inputs["Vector"])
        mx = N.new("ShaderNodeMix"); mx.data_type = 'RGBA'
        md = N.new("ShaderNodeMix"); md.data_type = 'RGBA'; md.blend_type = 'MULTIPLY'; md.inputs["Factor"].default_value = 1
        L.new(tm.outputs["Color"], md.inputs[6]); md.inputs[7].default_value = (.62, .66, .55, 1)
        L.new(vc.outputs["Alpha"], mx.inputs["Factor"]); L.new(col, mx.inputs[6]); L.new(md.outputs[2], mx.inputs[7])
        col = mx.outputs[2]
    # tint and painted/baked AO multiply
    mt = N.new("ShaderNodeMix"); mt.data_type = 'RGBA'; mt.blend_type = 'MULTIPLY'
    mt.inputs["Factor"].default_value = 1.0; L.new(col, mt.inputs[6]); mt.inputs[7].default_value = (*tint, 1)
    ma = N.new("ShaderNodeMix"); ma.data_type = 'RGBA'; ma.blend_type = 'MULTIPLY'
    ma.inputs["Factor"].default_value = ao_strength; L.new(mt.outputs[2], ma.inputs[6]); L.new(vc.outputs["Color"], ma.inputs[7])
    L.new(ma.outputs[2], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = rough
    if normal:
        tn = N.new("ShaderNodeTexImage"); tn.image = img(normal, "Non-Color"); L.new(tc.outputs["UV"], tn.inputs["Vector"])
        nm = N.new("ShaderNodeNormalMap"); nm.inputs["Strength"].default_value = .8
        L.new(tn.outputs["Color"], nm.inputs["Color"]); L.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
    if alpha:
        L.new(ti.outputs["Alpha"], bsdf.inputs["Alpha"])
        try:
            m.blend_method = 'CLIP'
        except Exception:
            pass
        bsdf.inputs["Subsurface Weight"].default_value = 0.0
        # thin foliage: a little light comes through
        try:
            bsdf.inputs["Transmission Weight"].default_value = 0.12
        except Exception:
            pass
    if emission:
        te = N.new("ShaderNodeTexImage"); te.image = img(emission, "Non-Color"); L.new(tc.outputs["UV"], te.inputs["Vector"])
        L.new(te.outputs["Color"], bsdf.inputs["Emission Strength"])
        bsdf.inputs["Emission Color"].default_value = (*emis_col, 1)
        # scale strength with a math node
        mul = N.new("ShaderNodeMath"); mul.operation = 'MULTIPLY'; mul.inputs[1].default_value = emis_str
        L.new(te.outputs["Color"], mul.inputs[0]); L.new(mul.outputs[0], bsdf.inputs["Emission Strength"])
    if sss:
        bsdf.inputs["Subsurface Weight"].default_value = sss
    return m


MATS = {
    "BM_Bark": make_mat("BM_Bark", "T_Bark_Spruce_BaseColor.png", "T_Bark_Spruce_Normal.png", moss=True),
    "BM_Needles": make_mat("BM_Needles", "T_SpruceBranch_Card_BaseColor.png", alpha=True, rough=.7, ao_strength=1.0),
    "BM_Limestone": make_mat("BM_Limestone", "T_Rock_Limestone_BaseColor.png", "T_Rock_Limestone_Normal.png", moss=True),
    "BM_Fern": make_mat("BM_Fern", "T_Fern_Card_BaseColor.png", alpha=True, rough=.6),
    "BM_MushCap": make_mat("BM_MushCap", "T_GiantMushroom_Cap_BaseColor.png", "T_GiantMushroom_Cap_Normal.png", rough=.45, sss=.15),
    "BM_MushGills": make_mat("BM_MushGills", "T_GiantMushroom_Gills_BaseColor.png", "T_GiantMushroom_Gills_Normal.png",
                             emission="T_GiantMushroom_Gills_Emission.png", emis_col=(1, .62, .3), emis_str=2.5),
    "BM_MushStem": make_mat("BM_MushStem", "T_GiantMushroom_Stem_BaseColor.png", "T_GiantMushroom_Stem_Normal.png", rough=.6, sss=.1),
    "BM_RuinStone": make_mat("BM_RuinStone", "T_RuinStone_BaseColor.png", "T_RuinStone_Normal.png", moss=True),
    "BM_Salt": make_mat("BM_Salt", "T_SaltCrystal_BaseColor.png", "T_SaltCrystal_Normal.png", rough=.25, sss=.35),
}


# ------------------------------------------------------------------ helpers
def n3(p, s=1.0, seed=0):
    return noise.noise(Vector(p) * s + Vector((seed * 13.1, seed * 7.7, seed * 3.3)))


def fbm(p, s=1.0, seed=0, oct=4):
    a, f, t = 1.0, s, 0.0
    for _ in range(oct):
        t += a * n3(p, f, seed); a *= .5; f *= 2.03
    return t


# ------------------------------------------------------------------ 1. Carpathian spruce
def spruce(name, seed, H, lod):
    r = random.Random(seed)
    mb = MB()
    sides = 12 if lod == 0 else 7
    rings = 22 if lod == 0 else 8
    r0 = H * .018 + .12
    bend = Vector((r.uniform(-1, 1), r.uniform(-1, 1), 0)) * H * .012

    def axis(t):  # gentle lean
        return Vector((bend.x * t * t, bend.y * t * t, t * H))

    # trunk with root buttresses
    ring_ids = []
    for i in range(rings + 1):
        t = i / rings
        tt = t * .97
        c = axis(tt)
        rad = r0 * (1 - tt) ** .9 + .02
        flare = max(0.0, 1 - tt / .08)
        ids = []
        for k in range(sides + 1):
            th = k / sides * math.tau
            roots = 1 + flare * (.55 * max(0, math.cos(5 * th + seed)) ** 2 + .25)
            nn = 1 + .08 * fbm((math.cos(th) * 2, math.sin(th) * 2, tt * 6), 1, seed) if lod == 0 else 1
            rr = rad * roots * nn
            p = c + Vector((math.cos(th) * rr, math.sin(th) * rr, 0))
            if i == 0: p.z -= .15
            ids.append((mb.add(p), (k / sides * 2.0, tt * H / 3.2)))
        ring_ids.append(ids)
    for i in range(rings):
        for k in range(sides):
            a, b = ring_ids[i][k], ring_ids[i][k + 1]
            c2, d = ring_ids[i + 1][k + 1], ring_ids[i + 1][k]
            mb.face([a[0], b[0], c2[0], d[0]], [a[1], b[1], c2[1], d[1]], 0)

    # branches: drooping ribbons with the needle card, two planes per branch (V-fold) + hanging sprays
    z0 = H * .14
    step = (.55 if lod == 0 else 1.0) * (H / 24) ** .5
    segs = 5 if lod == 0 else 2
    z = z0
    whorl = 0
    while z < H * .985:
        t = (z - z0) / (H - z0)
        nb = (6 if lod == 0 else 5) if t < .85 else 4
        Lmax = H * .145 * (1 - t) ** .9 + .3
        for b in range(nb):
            az = b / nb * math.tau + whorl * 2.39996 + r.uniform(-.3, .3)
            L = Lmax * r.uniform(.8, 1.1) * (1.0 if lod == 0 else 1.15)
            droop = (.35 + .55 * (1 - t)) * L * r.uniform(.8, 1.2)
            lift = .25 * L * t  # upper branches reach up a bit
            W = L * (.55 if lod == 0 else .8)
            dirv = Vector((math.cos(az), math.sin(az), 0))
            side = Vector((-dirv.y, dirv.x, 0))
            base = axis(z / H) + Vector((0, 0, r.uniform(-.1, .1)))
            pts = []
            for s in range(segs + 1):
                u = s / segs
                p = base + dirv * (L * u) + Vector((0, 0, lift * u - droop * u ** 2.2))
                pts.append(p)
            def card(cen, fwd, roll, Lc, Wc, flip=False):
                fwd = fwd.normalized()
                sd0 = fwd.cross(Vector((0, 0, 1)))
                sd0 = sd0.normalized() if sd0.length > 1e-3 else Vector((1, 0, 0))
                upv = sd0.cross(fwd)
                sdv = (sd0 * math.cos(roll) + upv * math.sin(roll)) * Wc * .5
                nrm = (cen - axis(min(1, z / H))).normalized()
                nrm = (nrm + Vector((0, 0, .45))).normalized()
                b0, b1 = cen - fwd * Lc * .5, cen + fwd * Lc * .5
                ids = [mb.add(b0 - sdv, nrm), mb.add(b0 + sdv, nrm), mb.add(b1 + sdv, nrm), mb.add(b1 - sdv, nrm)]
                mb.face(ids, [(0, .02), (1, .02), (1, .99), (0, .99)], 1)

            if lod == 0:
                # many overlapping spray cards along the branch: soft, layered silhouette
                nspr = max(2, int(L / .5))
                for k in range(nspr):
                    u = (k + .6) / nspr
                    i0 = min(int(u * segs), segs - 1); f = u * segs - i0
                    p = pts[i0].lerp(pts[i0 + 1], f)
                    tang = (pts[i0 + 1] - pts[i0]).normalized()
                    Lc = min(2.2, .55 + L * .45) * r.uniform(.8, 1.2)
                    yaw = r.uniform(-.7, .7)
                    fwd = Matrix.Rotation(yaw, 3, 'Z') @ tang
                    fwd.z -= r.uniform(.0, .35) * u
                    card(p + fwd.normalized() * Lc * .3, fwd, r.uniform(-.5, .5), Lc, Lc * .62)
                    if r.random() < .55:  # second card, crossed, for volume
                        card(p + fwd.normalized() * Lc * .25, fwd, r.uniform(.9, 1.4) * (1 if r.random() < .5 else -1), Lc * .8, Lc * .5)
                # a couple of hanging sprays (comb look) on bigger branches
                if L > 1.6:
                    for hs in range(int(L / 2.2)):
                        u = r.uniform(.4, .85)
                        i0 = min(int(u * segs), segs - 1)
                        p = pts[i0].lerp(pts[i0 + 1], u * segs - i0)
                        hl = r.uniform(.9, 1.5)
                        card(p + Vector((0, 0, -hl * .45)), Vector((r.uniform(-.2, .2), r.uniform(-.2, .2), -1)) + dirv * .3,
                             r.uniform(0, 3.14), hl, hl * .7)
            else:
                rows = []
                for s_, p in enumerate(pts):
                    u = s_ / segs
                    w = W * (.3 + .7 * math.sin(min(1, u * 1.35) * math.pi / 2))
                    off = side * w * .5
                    nrm = ((p - axis(min(1, z / H))).normalized() + Vector((0, 0, .45))).normalized()
                    rows.append((mb.add(p - off, nrm), mb.add(p + off, nrm), u))
                for s_ in range(segs):
                    a0, a1, u0 = rows[s_]; b0, b1, u1 = rows[s_ + 1]
                    mb.face([a0, a1, b1, b0], [(0, u0 * .97 + .02), (1, u0 * .97 + .02), (1, u1 * .97 + .02), (0, u1 * .97 + .02)], 1)
        z += step * r.uniform(.85, 1.15) * (1 - .35 * t)
        whorl += 1
    # leader tip
    tip = axis(1.0) + Vector((0, 0, H * .02))
    for k in range(3):
        az = k / 3 * math.pi
        sd = Vector((math.cos(az), math.sin(az), 0)) * H * .035
        b0 = axis(.93)
        ids = [mb.add(b0 - sd, Vector((0, 0, 1))), mb.add(b0 + sd, Vector((0, 0, 1))), mb.add(tip + sd * .2, Vector((0, 0, 1))), mb.add(tip - sd * .2, Vector((0, 0, 1)))]
        mb.face(ids, [(0, .02), (1, .02), (1, 1), (0, 1)], 1)
    return mb.build(name, ["BM_Bark", "BM_Needles"])


# ------------------------------------------------------------------ 2. limestone: wall chunk, pinnacle, boulders
def rock(name, seed, dims, lod, kind="wall", mat="BM_Limestone", tile=6.0):
    r = random.Random(seed)
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=(5 if lod == 0 else 3), radius=1.0)
    planes = []
    for _ in range(20 if kind != "boulder" else 11):
        if kind == "boulder":
            n = Vector((r.uniform(-1, 1), r.uniform(-1, 1), r.uniform(-.4, 1)))
        else:  # mostly vertical facets: the sheer faces of the limestone walls
            n = Vector((r.uniform(-1, 1), r.uniform(-1, 1), r.uniform(-.12, .3)))
        planes.append((n.normalized(), r.uniform(.6, .88)))
    sx, sy, sz = dims
    S = max(sx, sy)
    for v in bm.verts:
        d = v.co.copy()
        # towards a rounded box (superellipsoid), then flat cuts
        den = (abs(d.x) ** 4 + abs(d.y) ** 4 + abs(d.z) ** 4) ** .25
        d = d / den
        d = d.lerp(v.co, .35)
        for n, dd in planes:
            k = d.dot(n)
            if k > dd: d -= n * (k - dd)
        p = Vector((d.x * sx / 2, d.y * sy / 2, (d.z * .5 + .5) * sz))
        if kind == "pinnacle":  # taper to a needle
            t = max(0, p.z / sz)
            sc = (1 - t) ** .6 * .88 + .12
            p.x *= sc; p.y *= sc
        hd = Vector((p.x, p.y, 0)); hn = hd.normalized() if hd.length > .01 else Vector((0, 0, 0))
        if kind != "boulder":
            # strata: each band is inset towards its bottom -> overhanging lips (limestone ledges)
            band = p.z / 2.6 + .35 * fbm(p, .05, seed)
            st = band - math.floor(band)
            p -= hn * (st ** 1.5) * .9 * (1 + .6 * fbm(p, .15, seed + 1))
            # vertical cracks / chimneys
            ang = math.atan2(p.y, p.x)
            p -= hn * min(1.1, .05 * S) * max(0, math.sin(ang * 7 + 2 * fbm(p, .04, seed + 4))) ** 12
        # low-frequency shape noise + small surface noise
        p += hn * fbm(p, 1.2 / S, seed + 2) * .09 * S
        p += hn * fbm(p, 6 / S, seed + 5, 3) * .018 * S
        p.z += .015 * sz * fbm(p, .4, seed + 3)
        if p.z < 0: p.z = p.z * .1 - .3  # sunk into the ground
        v.co = p
    bm.normal_update()
    # sharp edges stay sharp (painted facets), the rest is smooth
    sharp = [e for e in bm.edges if len(e.link_faces) == 2 and e.calc_face_angle(0) > math.radians(38)]
    bmesh.ops.split_edges(bm, edges=sharp)
    bm.normal_update()
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    # box UVs: walls use (horizontal, z) so strata in the texture stay horizontal
    uvl = me.uv_layers.new(name="UVMap")
    for poly in me.polygons:
        n = poly.normal
        for li in poly.loop_indices:
            co = me.vertices[me.loops[li].vertex_index].co
            if abs(n.z) > .7:
                uv = (co.x / tile, co.y / tile)
            elif abs(n.x) > abs(n.y):
                uv = (co.y / tile, co.z / tile)
            else:
                uv = (co.x / tile, co.z / tile)
            uvl.data[li].uv = uv
        poly.use_smooth = True
    me.color_attributes.new("Col", 'BYTE_COLOR', 'CORNER')
    ob = bpy.data.objects.new(name, me); scene.collection.objects.link(ob)
    ob.data.materials.append(MATS[mat])
    # flat-ish painted facets but no faceted noise: auto smooth by angle
    if kind != "boulder":
        for poly in me.polygons: poly.use_smooth = True
        try:
            mod = ob.modifiers.new("smooth", 'NODES')
            ob.modifiers.remove(mod)
        except Exception:
            pass
    return ob


# ------------------------------------------------------------------ lathe helper
def lathe(mb, prof, sides, mat, uv_u=1.0, wobble=None, closed_top=False):
    """prof: list of (r, z, v). Returns rings of vertex ids."""
    rings = []
    for (rad, z, v) in prof:
        ids = []
        for k in range(sides + 1):
            th = k / sides * math.tau
            rr = rad * (wobble(th, z) if wobble else 1)
            ids.append((mb.add((math.cos(th) * rr, math.sin(th) * rr, z)), (k / sides * uv_u, v)))
        rings.append(ids)
    for i in range(len(rings) - 1):
        for k in range(sides):
            a, b, c, d = rings[i][k], rings[i][k + 1], rings[i + 1][k + 1], rings[i + 1][k]
            mb.face([a[0], b[0], c[0], d[0]], [a[1], b[1], c[1], d[1]], mat)
    return rings


# ------------------------------------------------------------------ 3. giant mushroom (biome 2)
def giant_mushroom(name, seed, H):
    r = random.Random(seed)
    mb = MB()
    sides = 36
    lean = Vector((r.uniform(-1, 1), r.uniform(-1, 1), 0)).normalized() * H * .08
    R = H * .55  # cap radius
    stem_r = H * .105

    def wob(th, z):
        return 1 + .06 * math.sin(3 * th + seed) + .04 * n3((math.cos(th), math.sin(th), z * .3), 1.5, seed)

    # stem: bulbous foot, slim neck, little skirt (annulus) under the cap
    prof = []
    n = 16
    for i in range(n + 1):
        t = i / n
        rad = stem_r * (1 + 1.4 * max(0, 1 - t / .18) ** 2 - .15 * t) * (1 + .1 * math.sin(t * 9))
        prof.append((rad, -0.3 + t * (H * .86 + .3), 1 - t))
    mb_start = len(mb.v)
    rings = lathe(mb, prof, sides, 2, uv_u=2.0, wobble=wob)
    # skirt
    sk = [(stem_r * 1.05, H * .66, 0.1), (stem_r * 2.3, H * .6, 0.0), (stem_r * 2.6, H * .55, 0.0)]
    lathe(mb, sk, sides, 2, uv_u=2.0, wobble=lambda th, z: 1 + .12 * math.sin(7 * th + seed))
    # cap: centre top -> rim -> curls under (gills face from rim to stem)
    capz = H * .84
    cprof = []
    m = 18
    for i in range(m + 1):
        t = i / m  # 0 centre, 1 rim
        rad = R * math.sin(t * math.pi / 2) ** .9
        z = capz + H * .32 * math.cos(t * math.pi / 2) ** 1.4 - H * .05 * t ** 4
        cprof.append((rad + .001, z, 1 - t * .985))
    capwob = lambda th, z: 1 + .05 * math.sin(4 * th + seed * 2) + .03 * math.sin(9 * th)
    lathe(mb, cprof, sides * 2, 0, uv_u=3.0, wobble=capwob)
    # rim lip + gills underside (rim -> stem)
    gprof = [(R * 1.0, capz - H * .05 + .0, 1.0), (R * .93, capz - H * .09, .97), (R * .6, capz - H * .06, .55),
             (stem_r * 1.3, capz - H * .03, .02)]
    lathe(mb, gprof, sides * 2, 1, uv_u=1.0, wobble=capwob)
    ob = mb.build(name, ["BM_MushCap", "BM_MushGills", "BM_MushStem"])
    # lean the whole thing slightly by shearing x/y with height
    for v in ob.data.vertices:
        t = max(0, v.co.z) / H
        v.co.x += lean.x * t * t; v.co.y += lean.y * t * t
    return ob


# ------------------------------------------------------------------ 4. fern rosette
def fern(name, seed, size):
    r = random.Random(seed)
    mb = MB()
    nf = 15
    for i in range(nf):
        az = i / nf * math.tau + r.uniform(-.2, .2)
        L = size * r.uniform(.75, 1.1)
        W = L * .7
        rise = r.uniform(.9, 1.4)
        dirv = Vector((math.cos(az), math.sin(az), 0)); side = Vector((-dirv.y, dirv.x, 0))
        segs = 6; rows = []
        for s in range(segs + 1):
            u = s / segs
            p = dirv * (L * .75 * u) + Vector((0, 0, L * rise * .6 * math.sin(u * math.pi * .75) - L * .25 * u ** 3))
            tw = (math.sin(u * 2.5) * .25) * (1 if i % 2 else -1)
            off = (side * math.cos(tw) + Vector((0, 0, math.sin(tw)))) * W * .5
            nrm = (dirv * .4 + Vector((0, 0, 1))).normalized()
            rows.append((mb.add(p - off, nrm), mb.add(p + off, nrm), u))
        for s in range(segs):
            a0, a1, u0 = rows[s]; b0, b1, u1 = rows[s + 1]
            mb.face([a0, a1, b1, b0], [(0, u0 * .95 + .02), (1, u0 * .95 + .02), (1, u1 * .95 + .02), (0, u1 * .95 + .02)], 0)
    return mb.build(name, ["BM_Fern"])


# ------------------------------------------------------------------ 5. ruins (biome 5): fluted column, broken column, arch
def column(name, seed, H, broken=False):
    r = random.Random(seed)
    mb = MB()
    R = H * .085
    sides = 48
    flutes = 16

    def chip(th, z):
        return 1 + .035 * fbm((math.cos(th) * 3, math.sin(th) * 3, z * .8), 1, seed) + .02 * n3((th * 4, z * 2, 0), 2, seed)

    # square plinth (4-side lathe rotated) + round torus + fluted shaft + capital
    pl = []
    for (rr, z) in [(R * 1.75, -.2), (R * 1.75, H * .05), (R * 1.6, H * .07)]:
        pl.append((rr, z, z / 3))
    lathe(mb, pl, 4, 0, uv_u=2, wobble=lambda th, z: 1.414 * (1 + .03 * n3((th, z, 0), 3, seed)))
    tor = [(R * 1.35, H * .07, 0), (R * 1.45, H * .09, .05), (R * 1.25, H * .115, .1)]
    lathe(mb, tor, sides, 0, uv_u=3, wobble=chip)
    top = H * (r.uniform(.45, .7) if broken else .88)
    shaft = []
    n = 24
    for i in range(n + 1):
        t = i / n
        z = H * .115 + t * (top - H * .115)
        rr = R * (1.08 - .12 * (z / H)) * (1 + .03 * math.sin(z / H * math.pi))
        shaft.append((rr, z, z / 2.5))
    rings = lathe(mb, shaft, sides, 0, uv_u=3, wobble=lambda th, z: chip(th, z) * (1 - .045 * (math.cos(th * flutes) + 1) ** 1.5 / 2.8))
    if broken:
        # jagged break: move the last ring down per vertex and cap it with a fan
        last = rings[-1]
        cid = mb.add((0, 0, top - H * .04))
        for k, (vi, uv) in enumerate(last):
            th = k / sides * math.tau
            mb.v[vi].z -= abs(fbm((math.cos(th) * 2, math.sin(th) * 2, seed), 1, seed)) * H * .12
        for k in range(sides):
            a, b = last[k], last[k + 1]
            mb.face([a[0], b[0], cid], [(mb.v[a[0]].x / 2, mb.v[a[0]].y / 2), (mb.v[b[0]].x / 2, mb.v[b[0]].y / 2), (0, 0)], 0)
        # lean the broken column a little
        for vi in range(len(mb.v)):
            t = max(0, mb.v[vi].z) / H
            mb.v[vi].x += .12 * H * t * t
    else:
        cap = [(R * .96, top, 0), (R * 1.25, top + H * .025, .05), (R * 1.25, top + H * .04, .1)]
        lathe(mb, cap, sides, 0, uv_u=3, wobble=chip)
        ab = [(R * 1.8, top + H * .04, 0), (R * 1.8, top + H * .1, .2), (0.001, top + H * .1, .3)]
        lathe(mb, ab, 4, 0, uv_u=2, wobble=lambda th, z: 1.414 * (1 + .04 * n3((th, z, 0), 3, seed)))
    return mb.build(name, ["BM_RuinStone"])


def arch(name, seed, span, H):
    """Ruined arch: two piers of stacked blocks + voussoir ring; blocks are chipped, worn, mossy on top."""
    r = random.Random(seed)
    bm = bmesh.new()
    blocks = []
    bw = span * .22  # pier width
    depth = bw * .9
    # piers
    for sgn in (-1, 1):
        z = 0.0
        while z < H * .55:
            h = r.uniform(.8, 1.1) * bw * .55
            blocks.append((Vector((sgn * (span / 2 + bw / 2), 0, z + h / 2)), Vector((bw, depth, h)), r.uniform(-.04, .04), 0))
            z += h
    # voussoirs on a half circle (a couple missing at the top-right: it is a ruin)
    nv = 13
    rad = span / 2 + bw / 2
    springz = H * .55
    for i in range(nv):
        if i in (9, 10) : continue
        a0 = math.pi * i / nv; a1 = math.pi * (i + 1) / nv; am = (a0 + a1) / 2
        c = Vector((math.cos(am) * rad, 0, springz + math.sin(am) * rad))
        L = rad * (a1 - a0) * .97
        blocks.append((c, Vector((bw * 1.0, depth, L)), 0, -am))
    tmpme = bpy.data.meshes.new("_tmp")
    for (c, s, rz, ry) in blocks:
        tb = bmesh.new()
        bmesh.ops.create_cube(tb, size=1.0)
        bmesh.ops.subdivide_edges(tb, edges=list(tb.edges), cuts=3, use_grid_fill=True)
        sd = r.random() * 100
        M = Matrix.Rotation(ry, 3, 'Y') @ Matrix.Rotation(rz, 3, 'Z')
        for v in tb.verts:
            p = v.co.copy()
            q = Vector((p.x * s.x, p.y * s.y, p.z * s.z))
            corner = (abs(p.x) * 2) ** 4 * (abs(p.y) * 2) ** 4 + (abs(p.y) * 2) ** 4 * (abs(p.z) * 2) ** 4 + (abs(p.x) * 2) ** 4 * (abs(p.z) * 2) ** 4
            q -= q.normalized() * min(s) * .12 * min(1, corner)
            q += q.normalized() * min(s) * .05 * fbm(q + Vector((sd, 0, 0)), 1.2, seed)
            v.co = M @ q + c
        tb.to_mesh(tmpme); tb.free()
        bm.from_mesh(tmpme)
    bpy.data.meshes.remove(tmpme)
    bm.normal_update()
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    uvl = me.uv_layers.new(name="UVMap")
    tile = 3.0
    for poly in me.polygons:
        n = poly.normal
        for li in poly.loop_indices:
            co = me.vertices[me.loops[li].vertex_index].co
            if abs(n.z) > .7: uv = (co.x / tile, co.y / tile)
            elif abs(n.x) > abs(n.y): uv = (co.y / tile, co.z / tile)
            else: uv = (co.x / tile, co.z / tile)
            uvl.data[li].uv = uv
        poly.use_smooth = True
    me.color_attributes.new("Col", 'BYTE_COLOR', 'CORNER')
    ob = bpy.data.objects.new(name, me); scene.collection.objects.link(ob)
    ob.data.materials.append(MATS["BM_RuinStone"])
    return ob


# ------------------------------------------------------------------ 6. salt crystal cluster (biome 3)
def salt_cluster(name, seed, size):
    r = random.Random(seed)
    mb = MB()
    n = 13
    for i in range(n):
        if i == 0:
            d = Vector((0, 0, 1)); L = size; R = size * .14
        else:
            d = Vector((r.uniform(-1, 1), r.uniform(-1, 1), r.uniform(.25, 1.2))).normalized()
            L = size * r.uniform(.3, .8); R = size * r.uniform(.05, .11)
        base = Vector((r.uniform(-.15, .15), r.uniform(-.15, .15), -.1)) * size
        up = d; sd = up.cross(Vector((0, 0, 1)) if abs(up.z) < .99 else Vector((1, 0, 0))).normalized(); fw = up.cross(sd)
        k = 6
        rot = r.random()
        ring0, ring1 = [], []
        for j in range(k + 1):
            th = (j / k + rot) * math.tau
            o = (sd * math.cos(th) + fw * math.sin(th)) * R
            ring0.append((mb.add(base + o), (j / k, 0)))
            ring1.append((mb.add(base + o * .92 + up * L * .78), (j / k, .78)))
        tip = mb.add(base + up * L)
        for j in range(k):
            a, b, c, dd = ring0[j], ring0[j + 1], ring1[j + 1], ring1[j]
            mb.face([a[0], b[0], c[0], dd[0]], [a[1], b[1], c[1], dd[1]], 0)
            mb.face([dd[0], c[0], tip], [dd[1], c[1], ((j + .5) / k, 1)], 0)
    return mb.build(name, ["BM_Salt"], smooth=False)


# ------------------------------------------------------------------ bake AO into Col.rgb, paint moss into Col.a
def setup_cycles(samples):
    scene.render.engine = 'CYCLES'
    scene.cycles.device = 'CPU'
    scene.cycles.samples = samples
    try:
        scene.cycles.use_denoising = True
    except Exception:
        pass


def bake_ao(ob, samples=48, moss=None, floor=.15):
    setup_cycles(samples)
    hidden = {}
    for o in scene.objects:
        o.select_set(False)
        if o is not ob: hidden[o] = o.hide_render; o.hide_render = True
    ob.hide_render = False
    ob.select_set(True); bpy.context.view_layer.objects.active = ob
    ob.data.color_attributes.active_color = ob.data.color_attributes["Col"]
    try:
        ob.data.attributes.active_color = ob.data.color_attributes["Col"]
    except Exception:
        pass
    scene.render.bake.target = 'VERTEX_COLORS'
    scene.world.light_settings.distance = max(ob.dimensions) * .25 if scene.world else 10
    # bake with an opaque plain material: alpha cards would otherwise read as holes (black AO)
    plain = bpy.data.materials.get("_bake_plain") or bpy.data.materials.new("_bake_plain")
    saved = [s.material for s in ob.material_slots]
    for sl in ob.material_slots: sl.material = plain
    try:
        bpy.ops.object.bake(type='AO', target='VERTEX_COLORS')
    except Exception as e:
        print("AO bake failed", ob.name, e)
    for o, h in hidden.items(): o.hide_render = h
    for sl, m in zip(ob.material_slots, saved): sl.material = m
    col = ob.data.color_attributes["Col"]
    me = ob.data
    for poly in me.polygons:
        for li in poly.loop_indices:
            c = list(col.data[li].color)
            ao = c[0] ** .8 * (1 - floor) + floor  # keep it soft (painterly, not black)
            m = 0.0
            if moss is not None:
                co = me.vertices[me.loops[li].vertex_index].co
                m = moss(co, poly.normal)
            col.data[li].color = (ao, ao, ao, m)


def moss_top(co, nrm, seed=0, cover=.55):
    f = nrm.z + .35 * fbm(co, .35, seed)
    return max(0.0, min(1.0, (f - cover) * 2.2))


def moss_bark(co, nrm):  # moss only near the roots, on the shaded north-ish side
    h = co.z
    return max(0.0, min(1.0, (1.4 - h) * .8 + .5 * fbm(co, .8, 5) - .2 + .25 * (nrm.y > .2)))


# ------------------------------------------------------------------ export
def export(ob, fname):
    for o in scene.objects: o.select_set(False)
    ob.select_set(True); bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.fbx(filepath=os.path.join(MODELS, fname), use_selection=True, apply_unit_scale=True,
                             apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
                             mesh_smooth_type='FACE', colors_type='SRGB', bake_space_transform=True,
                             add_leaf_bones=False, path_mode='STRIP')


# ------------------------------------------------------------------ world + light for bakes and previews
def make_world(kind="day"):
    w = bpy.data.worlds.get("BM_World") or bpy.data.worlds.new("BM_World")
    scene.world = w; w.use_nodes = True
    nt = w.node_tree; N = nt.nodes
    for nd in list(N):
        if nd.type not in ('OUTPUT_WORLD',): N.remove(nd)
    bg = N.new("ShaderNodeBackground")
    sky = N.new("ShaderNodeTexSky")
    ok = False
    for t in ("MULTIPLE_SCATTERING", "NISHITA", "SINGLE_SCATTERING", "HOSEK_WILKIE"):
        try:
            sky.sky_type = t; ok = True; break
        except Exception:
            continue
    try:
        sky.sun_elevation = math.radians(28 if kind == "day" else 6)
        sky.sun_rotation = math.radians(200)
        sky.air_density = 1.2; sky.aerosol_density = 1.6 if hasattr(sky, "aerosol_density") else 1
        sky.sun_disc = False
    except Exception:
        pass
    nt.links.new(sky.outputs["Color"], bg.inputs["Color"])
    bg.inputs["Strength"].default_value = .22 if kind == "day" else .08
    out = [n for n in N if n.type == 'OUTPUT_WORLD'][0]
    nt.links.new(bg.outputs["Background"], out.inputs["Surface"])
    return w


make_world()
scene.view_settings.view_transform = 'AgX'
try:
    scene.view_settings.look = 'AgX - Medium High Contrast'
except Exception:
    pass
scene.view_settings.exposure = .35

# ------------------------------------------------------------------ build
t0 = time.time()
assets = {}


def reg(key, ob, lod_obs=None, kind=""):
    assets[key] = ob
    info[key] = {"kind": kind, "tris": [tris(o) for o in (lod_obs or [ob])],
                 "size_m": [round(x, 2) for x in ob.dimensions]}


S = 24 if FAST else 48
for key, seed, H in (("BM_Spruce_Carpathian_A", 11, 24.0), ("BM_Spruce_Carpathian_B", 29, 17.0)):
    l0 = spruce(key + "_LOD0", seed, H, 0); l1 = spruce(key + "_LOD1", seed, H, 1)
    for o in (l0, l1):
        bake_ao(o, S, moss=lambda co, n: 0.0 if co.z > 2.5 else moss_bark(co, n), floor=.5); export(o, o.name + ".fbx")
    l1.hide_render = True; l1.hide_viewport = True
    reg(key, l0, [l0, l1], "spruce")
    print(key, info[key], round(time.time() - t0))

for key, seed, dims, kind in (("BM_Cliff_Limestone", 3, (28, 16, 30), "wall"),
                              ("BM_Pinnacle_Limestone", 7, (8, 7, 30), "pinnacle"),
                              ("BM_Boulder_A", 13, (4.2, 3.4, 2.6), "boulder"),
                              ("BM_Boulder_B", 17, (2.4, 2.0, 1.5), "boulder")):
    lods = [rock(key + "_LOD0", seed, dims, 0, kind)]
    if kind != "boulder": lods.append(rock(key + "_LOD1", seed, dims, 1, kind))
    for o in lods:
        bake_ao(o, S, moss=lambda co, n, s=seed: moss_top(co, n, s, .5 if kind != "boulder" else .25)); export(o, o.name + ".fbx")
    for o in lods[1:]: o.hide_render = True; o.hide_viewport = True
    reg(key, lods[0], lods, kind)
    print(key, info[key], round(time.time() - t0))

o = fern("BM_Fern_A", 5, 1.1); bake_ao(o, S, floor=.65); export(o, "BM_Fern_A.fbx"); reg("BM_Fern_A", o, kind="fern")
o = giant_mushroom("BM_GiantMushroom_A", 9, 14.0); bake_ao(o, S); export(o, "BM_GiantMushroom_A.fbx"); reg("BM_GiantMushroom_A", o, kind="mushroom")
o = column("BM_RuinColumn_Whole", 21, 9.0); bake_ao(o, S, moss=lambda co, n: moss_top(co, n, 21, .45)); export(o, o.name + ".fbx"); reg(o.name, o, kind="ruin")
o = column("BM_RuinColumn_Broken", 23, 9.0, broken=True); bake_ao(o, S, moss=lambda co, n: moss_top(co, n, 23, .3)); export(o, o.name + ".fbx"); reg(o.name, o, kind="ruin")
o = arch("BM_RuinArch", 31, 7.0, 11.0); bake_ao(o, S, moss=lambda co, n: moss_top(co, n, 31, .35)); export(o, o.name + ".fbx"); reg(o.name, o, kind="ruin")
o = salt_cluster("BM_SaltCluster_A", 41, 2.4); bake_ao(o, S); export(o, o.name + ".fbx"); reg(o.name, o, kind="crystal")
print("built", round(time.time() - t0))

with open(os.path.join(MODELS, "biome_kit_batch1.json"), "w") as fh:
    json.dump(info, fh, indent=1)
for o in list(scene.objects):
    o.hide_render = True
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(ROOT, "ArtSource/Biomes/BiomeKit_Batch1.blend"))
print("BIOMEKIT", json.dumps(info))
