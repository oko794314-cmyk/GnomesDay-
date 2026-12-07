"""Gnomes Day — v2 of the valley vibe map (painterly post, friends camp, terrace view, day/night).
v1 (valley_map.py) stays unchanged.

Gnomes Day — «Dolyna Splyachoho Duba» (biome 1) as a full vibe map, rendered in Blender (Cycles).

  python valley_map.py <repo_root> [--res 1600x900] [--samples 64] [--shots morning,overview,golden,night] [--quick]

A real 2 x 3 km glacial valley at gnome scale: sheer limestone walls with forest on the shelves above, waterfall,
lake, meadow with flowers, a path that winds to a Hutsul-style gnome village with warm windows, a wooden church as
the landmark, snowy peaks and huge clouds on the horizon, low mist over the water. A small gnome on the path in the
foreground (the "tiny figure in a huge landscape" from Svat's references). Everything original and procedural;
uses the biome kit from biome_kit.py (open BiomeKit_Batch1.blend first).
Writes ArtSource/Biomes/ValleyMap_v1.blend and docs/team/shots/valley_map/*.png.
"""
import bpy, bmesh, math, os, sys, random, time
import numpy as np
from mathutils import Vector, Matrix, noise

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
ROOT = os.path.abspath(argv[0])


def arg(k, d):
    return argv[argv.index(k) + 1] if k in argv else d


RES = [int(v) for v in arg("--res", "1600x900").split("x")]
SAMPLES = int(arg("--samples", "64"))
SHOTS_WANTED = arg("--shots", "camp,terrace,golden,night,overview").split(",")
QUICK = "--quick" in argv
TEX = os.path.join(ROOT, "Assets/World/Biomes/Textures")
OUT = os.path.join(ROOT, "docs/team/shots/valley_map_v2"); os.makedirs(OUT, exist_ok=True)
T0 = time.time()


def log(*a): print("[valley %4ds]" % (time.time() - T0), *a, flush=True)


bpy.ops.wm.open_mainfile(filepath=os.path.join(ROOT, "ArtSource/Biomes/BiomeKit_Batch1.blend"))
scene = bpy.context.scene
KIT = {o.name: o for o in bpy.data.objects}
for o in KIT.values():
    o.hide_render = True; o.hide_viewport = True
rng = np.random.default_rng(7)
R = random.Random(7)


# ================================================================== noise helpers (numpy)
def fnoise(n, m, scale, seed, aniso=(1.0, 1.0)):
    g = np.random.default_rng(seed)
    w = g.standard_normal((n, m))
    fy = np.fft.fftfreq(n)[:, None] * n / aniso[1]
    fx = np.fft.fftfreq(m)[None, :] * m / aniso[0]
    f = np.sqrt(fx ** 2 + fy ** 2)
    r = np.real(np.fft.ifft2(np.fft.fft2(w) * np.exp(-(f / scale) ** 2)))
    r -= r.min(); r /= r.max() + 1e-9
    return r


def sstep(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


# ================================================================== heightfield: the valley
NX, NY = (201, 331) if QUICK else (401, 661)
X0, X1, Y0, Y1 = -1000.0, 1000.0, -900.0, 2400.0
xs = np.linspace(X0, X1, NX); ys = np.linspace(Y0, Y1, NY)
xx, yy = np.meshgrid(xs, ys)  # (NY, NX)


def centre(y):
    return 110 * np.sin(y / 650) + 40 * np.sin(y / 230 + 1)


n1 = fnoise(NY, NX, 3, 1); n2 = fnoise(NY, NX, 5, 2); n3 = fnoise(NY, NX, 12, 3); n4 = fnoise(NY, NX, 30, 4)
nb = fnoise(NY, NX, 6, 5, (1, 3))  # buttresses / bays along the walls
xc = centre(yy)
d = np.abs(xx - xc)
side = np.sign(xx - xc)
w = 300 + 70 * np.sin(yy / 520 + 1) + 110 * (nb - .5) + 35 * side
Hw = 330 + 140 * (n1 - .5) + 50 * side + 60 * sstep(1200, 2300, yy)
# forested talus / lower slope (~30 deg), then a lower cliff band, a wooded bench, and the upper cliff band
slope_lo = 70 * sstep(w - 120, w + 20, d) * (0.7 + .6 * n2)
band1 = sstep(w + 20, w + 70, d) * .42
bench_w = 70 + 60 * n3
band2 = sstep(w + 70 + bench_w, w + 120 + bench_w, d) * .58
t = band1 + band2
# strata wobble on the faces (horizontal banding like the reference cliffs)
face = (t > .03) & (t < .97)
gully = np.abs(np.sin(yy / 17.0 + n2 * 9 + n3 * 3)) ** 10 * (0.6 + .8 * n4)
h = Hw * t + slope_lo + 9 * np.sin(t * np.pi * 16 + n2 * 4) * face - 22 * gully * face * (t < .9)
w_top = w + 120 + bench_w
beyond = np.clip(d - w_top, 0, None)
h += beyond * (.25 + .25 * n2) + 90 * (n3 - .5) * sstep(0, 200, beyond)
# valley floor: gentle undulation, climbs a little up-valley; head of the valley closes with a step
h += 6 * (n3 - .5) + 2.5 * (n4 - .5) + .004 * (yy - Y0)
h += 330 * sstep(1850, 2400, yy) * (1 + .4 * (n1 - .5))
# lake
LAKE = (centre(1250.0) - 10, 1250.0)
lake = np.exp(-((xx - LAKE[0]) / 155) ** 2 - ((yy - LAKE[1]) / 250) ** 2)
h -= 16 * lake
WATER_Z = 3.6

# path: from the camera meadow to the village on the east shore
PATH = [(centre(-480) + 50, -480), (centre(-300) + 70, -300), (centre(-100) + 40, -100), (centre(120) + 80, 120),
        (centre(350) + 50, 350), (centre(560) + 95, 560), (centre(780) + 70, 780), (centre(960) + 120, 960),
        (centre(1060) + 150, 1060)]
VILLAGE = Vector((centre(1060) + 170, 1060, 0))


def seg_dist(px, py, pts):
    dm = np.full(px.shape, 1e9)
    for (ax, ay), (bx, by) in zip(pts[:-1], pts[1:]):
        vx, vy = bx - ax, by - ay
        tt = np.clip(((px - ax) * vx + (py - ay) * vy) / (vx * vx + vy * vy), 0, 1)
        dm = np.minimum(dm, np.hypot(px - ax - tt * vx, py - ay - tt * vy))
    return dm


_cd = Vector((PATH[1][0] - PATH[0][0], PATH[1][1] - PATH[0][1], 0)).normalized()
CAMP = Vector(PATH[0]).to_3d().lerp(Vector(PATH[1]).to_3d(), .16) + _cd.cross(Vector((0, 0, 1))) * 7.0
pd = seg_dist(xx, yy, PATH)
h -= .35 * np.exp(-(pd / 2.0) ** 2)  # trodden
# flatten the village terrace
vd = np.hypot(xx - VILLAGE.x, yy - VILLAGE.y)
vf = sstep(170, 90, vd)
h = h * (1 - vf) + (np.median(h[vd < 90]) if (vd < 90).any() else 8) * vf
H = h


def height_at(x, y):
    fx = (x - X0) / (X1 - X0) * (NX - 1); fy = (y - Y0) / (Y1 - Y0) * (NY - 1)
    fx = np.clip(fx, 0, NX - 1.001); fy = np.clip(fy, 0, NY - 1.001)
    ix, iy = np.floor(fx).astype(int), np.floor(fy).astype(int); ax, ay = fx - ix, fy - iy
    return (H[iy, ix] * (1 - ax) * (1 - ay) + H[iy, ix + 1] * ax * (1 - ay) + H[iy + 1, ix] * (1 - ax) * ay + H[iy + 1, ix + 1] * ax * ay)


gy, gx = np.gradient(H, ys, xs)
NZ = 1 / np.sqrt(gx ** 2 + gy ** 2 + 1)


def nz_at(x, y):
    fx = np.clip(((x - X0) / (X1 - X0) * (NX - 1)).astype(int), 0, NX - 1)
    fy = np.clip(((y - Y0) / (Y1 - Y0) * (NY - 1)).astype(int), 0, NY - 1)
    return NZ[fy, fx]


def grid_mesh(name, xs_, ys_, Z, attrs=None):
    ny_, nx_ = Z.shape
    X_, Y_ = np.meshgrid(xs_, ys_)
    co = np.stack([X_, Y_, Z], -1).reshape(-1, 3).astype(np.float32)
    ii = np.arange(ny_ * nx_).reshape(ny_, nx_)
    q = np.stack([ii[:-1, :-1], ii[:-1, 1:], ii[1:, 1:], ii[1:, :-1]], -1).reshape(-1, 4)
    me = bpy.data.meshes.new(name)
    me.vertices.add(len(co)); me.vertices.foreach_set("co", co.ravel())
    me.loops.add(q.size); me.loops.foreach_set("vertex_index", q.ravel().astype(np.int32))
    me.polygons.add(len(q)); me.polygons.foreach_set("loop_start", np.arange(0, q.size, 4, dtype=np.int32))
    me.update(calc_edges=True)
    me.polygons.foreach_set("use_smooth", np.ones(len(q), dtype=bool))
    for an, arr in (attrs or {}).items():
        a = me.color_attributes.new(an, 'FLOAT_COLOR', 'POINT')
        a.data.foreach_set("color", arr.reshape(-1, 4).astype(np.float32).ravel())
    me.update()
    ob = bpy.data.objects.new(name, me); scene.collection.objects.link(ob)
    return ob


# per-vertex mask: R = path, G = flower/meadow variation, B = wetness (near water), A = village yard
mask = np.zeros(H.shape + (4,))
mask[..., 0] = np.exp(-(pd / 1.6) ** 2) + .5 * np.exp(-(vd / 60) ** 2) * (n4 > .5)
mask[..., 1] = n3
mask[..., 2] = np.clip(1 - (H - WATER_Z) / 3, 0, 1) * (lake > .03)
mask[..., 3] = sstep(130, 60, vd)
terrain = grid_mesh("Valley_Terrain", xs, ys, H, {"Mask": mask})

def export_for_unity():
    """Heightmap (16-bit PNG, 1025^2, Unity Terrain import) + splat/mask PNG + layout JSON (path, village, lake)."""
    import json
    from PIL import Image
    d_ = os.path.join(ROOT, "Assets/World/Biomes/ValleyMap"); os.makedirs(d_, exist_ok=True)
    n = 1025
    sx_ = np.linspace(X0, X1, n); sy_ = np.linspace(Y0, Y1, n)
    gx2, gy2 = np.meshgrid(sx_, sy_)
    hh = height_at(gx2, gy2)
    lo, hi_ = float(hh.min()), float(hh.max())
    h16 = ((hh - lo) / (hi_ - lo) * 65535).astype(np.uint16)
    Image.fromarray(np.ascontiguousarray(h16[::-1])).save(os.path.join(d_, "Valley_Height_1025.png"))
    np.ascontiguousarray(h16[::-1]).astype("<u2").tofile(os.path.join(d_, "Valley_Height_1025.raw"))
    m_ = np.stack([np.clip(field_m(mask[..., k], gx2, gy2), 0, 1) for k in range(4)], -1)
    Image.fromarray((m_[::-1] * 255).astype(np.uint8), "RGBA").save(os.path.join(d_, "Valley_Masks_1025.png"))
    json.dump({"size_m": [X1 - X0, Y1 - Y0], "origin_m": [X0, Y0], "height_min_m": lo, "height_max_m": hi_,
               "water_z": WATER_Z, "lake_centre": list(LAKE), "village": [VILLAGE.x, VILLAGE.y],
               "path": PATH, "masks": "R path, G meadow variation, B wet shore, A village yard",
               "note": "PNG rows are flipped so +Y (up-valley) is the top of the image, as Unity expects"},
              open(os.path.join(d_, "valley_layout.json"), "w"), indent=1)
    log("exported heightmap", lo, hi_)


def field_m(F, x, y):
    fx = np.clip(((x - X0) / (X1 - X0) * (NX - 1)).astype(int), 0, NX - 1)
    fy = np.clip(((y - Y0) / (Y1 - Y0) * (NY - 1)).astype(int), 0, NY - 1)
    return F[fy, fx]


if "--export" in argv:
    export_for_unity()
    if "--export-only" in argv:
        sys.exit(0)

log("terrain", NX * NY, "verts")

# far mountains: a wide ring of snowy peaks around the valley
FN = 140 if QUICK else 260
fxs = np.linspace(-9000, 9000, FN); fys = np.linspace(-5000, 13000, FN)
fxx, fyy = np.meshgrid(fxs, fys)
outside = np.maximum(np.maximum(X0 - fxx, fxx - X1), np.maximum(Y0 - fyy, fyy - Y1))
r1 = fnoise(FN, FN, 7, 11); r2 = fnoise(FN, FN, 18, 12)
ridged = (1 - np.abs(2 * r1 - 1)) ** 2 * .7 + (1 - np.abs(2 * r2 - 1)) ** 2 * .3
FH = (500 + 2600 * ridged * (0.55 + .45 * sstep(0, 5000, fyy))) * sstep(150, 1400, outside) * (.15 + .85 * sstep(-1800, 1200, fyy)) - 80 * (outside < 120)
far = grid_mesh("Far_Mountains", fxs, fys, FH)
log("far mountains")


# ================================================================== materials
def img(name, cs="sRGB"):
    im = bpy.data.images.load(os.path.join(TEX, name), check_existing=True)
    im.colorspace_settings.name = cs
    return im


def node(nt, typ, **kw):
    n = nt.nodes.new(typ)
    for k, v in kw.items():
        setattr(n, k, v)
    return n


def boxtex(nt, image, scale, cs="sRGB", blend=.25):
    tc = nt.nodes.get("_tc") or node(nt, "ShaderNodeTexCoord", name="_tc")
    mp = node(nt, "ShaderNodeMapping"); mp.inputs["Scale"].default_value = (scale, scale, scale)
    nt.links.new(tc.outputs["Object"], mp.inputs["Vector"])
    ti = node(nt, "ShaderNodeTexImage", projection='BOX', projection_blend=blend)
    ti.image = img(image, cs)
    nt.links.new(mp.outputs["Vector"], ti.inputs["Vector"])
    return ti


def mixc(nt, fac, a, b, blend='MIX'):
    m = node(nt, "ShaderNodeMix", data_type='RGBA', blend_type=blend)
    if isinstance(fac, float): m.inputs["Factor"].default_value = fac
    else: nt.links.new(fac, m.inputs["Factor"])
    for sock, v in ((6, a), (7, b)):
        if isinstance(v, tuple): m.inputs[sock].default_value = v
        else: nt.links.new(v, m.inputs[sock])
    return m.outputs[2]


def maprange(nt, val, a, b, c=0.0, d_=1.0):
    m = node(nt, "ShaderNodeMapRange"); m.clamp = True
    m.inputs[1].default_value = a; m.inputs[2].default_value = b; m.inputs[3].default_value = c; m.inputs[4].default_value = d_
    nt.links.new(val, m.inputs[0]); return m.outputs[0]


def math_(nt, op, a, b=None):
    m = node(nt, "ShaderNodeMath", operation=op)
    for i, v in enumerate((a, b)):
        if v is None: continue
        if isinstance(v, (int, float)): m.inputs[i].default_value = v
        else: nt.links.new(v, m.inputs[i])
    return m.outputs[0]


def terrain_material(far_=False):
    m = bpy.data.materials.new("VM_Terrain_Far" if far_ else "VM_Terrain"); m.use_nodes = True
    nt = m.node_tree; bsdf = nt.nodes["Principled BSDF"]
    geo = node(nt, "ShaderNodeNewGeometry")
    sep = node(nt, "ShaderNodeSeparateXYZ"); nt.links.new(geo.outputs["Normal"], sep.inputs[0])
    pos = node(nt, "ShaderNodeSeparateXYZ"); nt.links.new(geo.outputs["Position"], pos.inputs[0])
    big = node(nt, "ShaderNodeTexNoise"); big.inputs["Scale"].default_value = .004 if not far_ else .0006
    big.inputs["Detail"].default_value = 3
    tcn = node(nt, "ShaderNodeTexCoord"); nt.links.new(tcn.outputs["Object"], big.inputs["Vector"])
    grass = boxtex(nt, "T_Ground_Meadow_BaseColor.png", 1 / 9)
    grass_far = boxtex(nt, "T_Ground_Meadow_BaseColor.png", 1 / 90)
    rock = boxtex(nt, "T_Rock_Limestone_BaseColor.png", 1 / 45)
    rock2 = boxtex(nt, "T_Rock_Limestone_BaseColor.png", 1 / 140)
    moss = boxtex(nt, "T_Moss_BaseColor.png", 1 / 6)
    # meadow: near detail + far macro + hue drift (warm dry patches / deep green hollows)
    g = mixc(nt, .45, grass.outputs["Color"], grass_far.outputs["Color"])
    g = mixc(nt, maprange(nt, big.outputs["Fac"], .35, .7), g, mixc(nt, .5, g, (.62, .6, .28, 1), 'MULTIPLY' if False else 'MIX'))
    g = mixc(nt, maprange(nt, big.outputs["Fac"], .55, .3, 0, .5), g, (.16, .28, .12, 1))
    # rock: two scales, warmer at the base, cooler and greyer up high
    rk = mixc(nt, .5, rock.outputs["Color"], rock2.outputs["Color"])
    rk = mixc(nt, maprange(nt, pos.outputs["Z"], 40, 600, .25, 0), rk, (.62, .48, .34, 1))
    streak = node(nt, "ShaderNodeTexNoise"); streak.inputs["Detail"].default_value = 4
    smp = node(nt, "ShaderNodeMapping"); smp.inputs["Scale"].default_value = (1 / 18, 1 / 18, 1 / 260)
    nt.links.new(tcn.outputs["Object"], smp.inputs["Vector"]); nt.links.new(smp.outputs["Vector"], streak.inputs["Vector"])
    rk = mixc(nt, maprange(nt, streak.outputs["Fac"], .5, .7, 0, .65), rk, (.3, .3, .3, 1), 'MULTIPLY')
    rk = mixc(nt, maprange(nt, streak.outputs["Fac"], .42, .3, 0, .5), rk, (.78, .55, .34, 1))
    rk = mixc(nt, maprange(nt, big.outputs["Fac"], .3, .7, 0, .4), rk, (.85, .8, .7, 1))
    if far_:
        rk = mixc(nt, 1.0, rk, (.5, .5, .56, 1), 'MULTIPLY')
    # slope: cliffs where the normal is steep; noise breaks the border, moss in the transition
    sl = maprange(nt, math_(nt, 'ADD', sep.outputs["Z"], math_(nt, 'MULTIPLY', math_(nt, 'SUBTRACT', big.outputs["Fac"], .5), .25)), .62, .8)
    trans = maprange(nt, sep.outputs["Z"], .55, .72)
    col = mixc(nt, sl, rk, g)
    col = mixc(nt, math_(nt, 'MULTIPLY', trans, math_(nt, 'SUBTRACT', 1.0, sl)), col, mixc(nt, .5, moss.outputs["Color"], (.2, .27, .14, 1)))
    if not far_:
        attr = node(nt, "ShaderNodeAttribute", attribute_name="Mask")
        sepm = node(nt, "ShaderNodeSeparateColor"); nt.links.new(attr.outputs["Color"], sepm.inputs[0])
        col = mixc(nt, sepm.outputs[2], col, (.18, .16, .1, 1))                  # wet shore
        col = mixc(nt, math_(nt, 'MULTIPLY', sepm.outputs[0], .95), col, (.42, .33, .22, 1))  # path dirt
    # snow above the tree line, only on flatter faces
    sn = math_(nt, 'MULTIPLY', maprange(nt, math_(nt, 'ADD', pos.outputs["Z"], math_(nt, 'MULTIPLY', big.outputs["Fac"], 700)), 2100, 2400),
               maprange(nt, sep.outputs["Z"], .35, .55))
    col = mixc(nt, sn, col, (.86, .9, .97, 1))
    nt.links.new(col, bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = .92
    try: bsdf.inputs["Specular IOR Level"].default_value = .25
    except Exception: pass
    # normal detail from the painted rock
    rn = boxtex(nt, "T_Rock_Limestone_Normal.png", 1 / 28, "Non-Color")
    nm = node(nt, "ShaderNodeNormalMap")
    nt.links.new(math_(nt, 'MULTIPLY', math_(nt, 'SUBTRACT', 1.0, sl), .8), nm.inputs["Strength"])
    nt.links.new(rn.outputs["Color"], nm.inputs["Color"]); nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
    return m


terrain.data.materials.append(terrain_material())
far.data.materials.append(terrain_material(True))


def simple_mat(name, col, rough=.6, emis=None, emis_str=0.0, alpha=1.0, metal=0.0):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*col, 1); b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    if emis:
        b.inputs["Emission Color"].default_value = (*emis, 1); b.inputs["Emission Strength"].default_value = emis_str
    if alpha < 1: b.inputs["Alpha"].default_value = alpha
    return m


# water
wm = bpy.data.materials.new("VM_Water"); wm.use_nodes = True
b = wm.node_tree.nodes["Principled BSDF"]
b.inputs["Base Color"].default_value = (.02, .09, .1, 1); b.inputs["Roughness"].default_value = .04
try:
    b.inputs["Specular IOR Level"].default_value = .6
except Exception:
    pass
wn = wm.node_tree.nodes.new("ShaderNodeTexNoise"); wn.inputs["Scale"].default_value = .4; wn.inputs["Detail"].default_value = 6
bump = wm.node_tree.nodes.new("ShaderNodeBump"); bump.inputs["Strength"].default_value = .04
wm.node_tree.links.new(wn.outputs["Fac"], bump.inputs["Height"]); wm.node_tree.links.new(bump.outputs["Normal"], b.inputs["Normal"])
me = bpy.data.meshes.new("Lake"); me.from_pydata([(LAKE[0] - 400, LAKE[1] - 500, WATER_Z), (LAKE[0] + 400, LAKE[1] - 500, WATER_Z),
                                                  (LAKE[0] + 400, LAKE[1] + 500, WATER_Z), (LAKE[0] - 400, LAKE[1] + 500, WATER_Z)], [], [(0, 1, 2, 3)])
lake_ob = bpy.data.objects.new("Lake", me); scene.collection.objects.link(lake_ob); me.materials.append(wm)


# ================================================================== instancing helpers
def inst(src, loc, rot=0.0, scale=1.0, tilt=(0, 0), name=None):
    o = bpy.data.objects.new(name or (src.name + "_i"), src.data)
    scene.collection.objects.link(o)
    o.location = loc; o.rotation_euler = (tilt[0], tilt[1], rot)
    o.scale = (scale,) * 3 if isinstance(scale, (int, float)) else scale
    return o


# ================================================================== village: Hutsul-style gnome huts + wooden church
MAT_LOG = bpy.data.materials.new("VM_Logs"); MAT_LOG.use_nodes = True
MAT_SHG = bpy.data.materials.new("VM_Shingles"); MAT_SHG.use_nodes = True
for m_, tx in ((MAT_LOG, "T_Logs"), (MAT_SHG, "T_Shingles")):
    nt = m_.node_tree; ti = nt.nodes.new("ShaderNodeTexImage"); ti.image = img(tx + "_BaseColor.png")
    tc = nt.nodes.new("ShaderNodeTexCoord"); nt.links.new(tc.outputs["UV"], ti.inputs["Vector"])
    nt.links.new(ti.outputs["Color"], nt.nodes["Principled BSDF"].inputs["Base Color"])
    tn = nt.nodes.new("ShaderNodeTexImage"); tn.image = img(tx + "_Normal.png", "Non-Color"); nt.links.new(tc.outputs["UV"], tn.inputs["Vector"])
    nm = nt.nodes.new("ShaderNodeNormalMap"); nt.links.new(tn.outputs["Color"], nm.inputs["Color"])
    nt.links.new(nm.outputs["Normal"], nt.nodes["Principled BSDF"].inputs["Normal"])
    nt.nodes["Principled BSDF"].inputs["Roughness"].default_value = .85
MAT_WIN = simple_mat("VM_Window", (.9, .6, .3), .4, (1, .58, .25), 6.0)
MAT_DOOR = simple_mat("VM_Door", (.12, .07, .04), .8)
MAT_STONE = bpy.data.materials.get("BM_RuinStone")


class MB:
    def __init__(self): self.v, self.f, self.uv, self.m = [], [], [], []

    def quad(self, ps, uvs, mat):
        i = len(self.v); self.v += [Vector(p) for p in ps]; self.f.append(list(range(i, i + len(ps)))); self.uv.append(uvs); self.m.append(mat)

    def build(self, name, mats):
        me = bpy.data.meshes.new(name); me.from_pydata([tuple(v) for v in self.v], [], self.f)
        uvl = me.uv_layers.new(name="UVMap")
        for poly, uvs in zip(me.polygons, self.uv):
            for li, uv in zip(poly.loop_indices, uvs): uvl.data[li].uv = uv
        for poly, mi in zip(me.polygons, self.m): poly.material_index = mi; poly.use_smooth = True
        me.update()
        for mt in mats: me.materials.append(mt)
        ob = bpy.data.objects.new(name, me); scene.collection.objects.link(ob); return ob


def log_cyl(mb, a, b, r, mat, sides=7):
    a, b = Vector(a), Vector(b); ax = (b - a); L = ax.length; ax.normalize()
    s1 = ax.cross(Vector((0, 0, 1))); s1 = s1.normalized() if s1.length > 1e-3 else Vector((1, 0, 0)); s2 = ax.cross(s1)
    for k in range(sides):
        t0, t1 = k / sides * math.tau, (k + 1) / sides * math.tau
        o0 = (s1 * math.cos(t0) + s2 * math.sin(t0)) * r; o1 = (s1 * math.cos(t1) + s2 * math.sin(t1)) * r
        mb.quad([a + o0, b + o0, b + o1, a + o1], [(0, k / sides * .25), (L / 3, k / sides * .25), (L / 3, (k + 1) / sides * .25), (0, (k + 1) / sides * .25)], mat)


def hut(name, seed, W=7.0, D=5.5, Hw=2.6, pitch=52):
    r = random.Random(seed); mb = MB()
    rl = .17
    # stone plinth
    for (x0, y0, x1, y1) in ((-W / 2 - .2, -D / 2 - .2, W / 2 + .2, D / 2 + .2),):
        z0, z1 = -.6, .45
        P = [(x0, y0), (x1, y0), (x1, y1), (x0, y1)]
        for i in range(4):
            (ax, ay), (bx, by) = P[i], P[(i + 1) % 4]
            L = math.hypot(bx - ax, by - ay)
            mb.quad([(ax, ay, z0), (bx, by, z0), (bx, by, z1), (ax, ay, z1)], [(0, 0), (L / 3, 0), (L / 3, .35), (0, .35)], 3)
    # log walls, ends cross at the corners
    z = .45 + rl
    k = 0
    while z < .45 + Hw:
        jitter = r.uniform(-.03, .03)
        if k % 2 == 0:
            log_cyl(mb, (-W / 2 - .35, -D / 2, z), (W / 2 + .35, -D / 2, z + jitter), rl, 0)
            log_cyl(mb, (-W / 2 - .35, D / 2, z), (W / 2 + .35, D / 2, z + jitter), rl, 0)
        else:
            log_cyl(mb, (-W / 2, -D / 2 - .35, z), (-W / 2, D / 2 + .35, z + jitter), rl, 0)
            log_cyl(mb, (W / 2, -D / 2 - .35, z), (W / 2, D / 2 + .35, z + jitter), rl, 0)
        z += rl * 1.02; k += 1
    top = z
    # gables (log texture) and roof (shingles), ridge along X, big overhang
    rise = (D / 2 + .9) * math.tan(math.radians(pitch))
    for sy in (-1, 1):
        y = sy * D / 2
        mb.quad([(-W / 2, y, top), (W / 2, y, top), (0, y, top + (D / 2) * math.tan(math.radians(pitch)))], [(0, 0), (W / 3, 0), (W / 6, 1)], 0)
    ov, ovx = .9, .7
    for sy in (-1, 1):
        e = Vector((0, sy * (D / 2 + ov), top - ov * math.tan(math.radians(pitch))))
        ridge = Vector((0, 0, top + (D / 2) * math.tan(math.radians(pitch)) + .1))
        Ls = (ridge - e).length
        a, b_ = Vector((-W / 2 - ovx, e.y, e.z)), Vector((W / 2 + ovx, e.y, e.z))
        c, d_ = Vector((W / 2 + ovx, 0, ridge.z)), Vector((-W / 2 - ovx, 0, ridge.z))
        q = [a, b_, c, d_] if sy < 0 else [b_, a, d_, c]
        mb.quad(q, [(0, 0), ((W + 2 * ovx) / 2.5, 0), ((W + 2 * ovx) / 2.5, Ls / 2.5), (0, Ls / 2.5)], 1)
        th = Vector((0, 0, -.18))  # roof thickness: underside
        mb.quad([v + th for v in reversed(q)], [(0, 0), (0, .1), (.1, .1), (.1, 0)], 0)
    # door and windows (front = -Y), warm glow
    fy = -D / 2 - rl - .02
    mb.quad([(-.5, fy, .45), (.5, fy, .45), (.5, fy, 2.3), (-.5, fy, 2.3)], [(0, 0), (1, 0), (1, 1), (0, 1)], 4)
    for wx in (-W * .3, W * .3):
        mb.quad([(wx - .45, fy, 1.25), (wx + .45, fy, 1.25), (wx + .45, fy, 2.0), (wx - .45, fy, 2.0)], [(0, 0), (1, 0), (1, 1), (0, 1)], 2)
    for wy in (-D * .15,):
        for sx in (-1, 1):
            x = sx * (W / 2 + rl + .02)
            mb.quad([(x, wy - .4, 1.25), (x, wy + .4, 1.25), (x, wy + .4, 1.95), (x, wy - .4, 1.95)][::sx], [(0, 0), (1, 0), (1, 1), (0, 1)], 2)
    # chimney
    cx, cy = W * .25, D * .1
    cz0, cz1 = top, top + (D / 2) * math.tan(math.radians(pitch)) + 1.0
    for (ax, ay), (bx, by) in (((-.35, -.35), (.35, -.35)), ((.35, -.35), (.35, .35)), ((.35, .35), (-.35, .35)), ((-.35, .35), (-.35, -.35))):
        mb.quad([(cx + ax, cy + ay, cz0), (cx + bx, cy + by, cz0), (cx + bx, cy + by, cz1), (cx + ax, cy + ay, cz1)], [(0, 0), (.3, 0), (.3, 1), (0, 1)], 3)
    return mb.build(name, [MAT_LOG, MAT_SHG, MAT_WIN, MAT_STONE, MAT_DOOR])


def church(name):
    """Wooden three-domed church (Carpathian style): octagon log frames, stacked tent roofs, little lantern spires."""
    mb = MB()

    def octa(cx, cy, z0, Hh, Rr, roof_h, spire=True):
        sides = 8
        # walls: horizontal logs as octagon rings
        z = z0
        while z < z0 + Hh:
            for k in range(sides):
                a0, a1 = k / sides * math.tau + math.pi / 8, (k + 1) / sides * math.tau + math.pi / 8
                log_cyl(mb, (cx + math.cos(a0) * Rr, cy + math.sin(a0) * Rr, z), (cx + math.cos(a1) * Rr, cy + math.sin(a1) * Rr, z), .16, 0, 6)
            z += .3
        # stacked tent roofs (two tiers), shingles
        tiers = [(Rr + .8, z, Rr * .55, z + roof_h * .55), (Rr * .7, z + roof_h * .5, .12, z + roof_h)]
        for (r0, za, r1, zb) in tiers:
            for k in range(sides):
                a0, a1 = k / sides * math.tau + math.pi / 8, (k + 1) / sides * math.tau + math.pi / 8
                p = [(cx + math.cos(a0) * r0, cy + math.sin(a0) * r0, za), (cx + math.cos(a1) * r0, cy + math.sin(a1) * r0, za),
                     (cx + math.cos(a1) * r1, cy + math.sin(a1) * r1, zb), (cx + math.cos(a0) * r1, cy + math.sin(a0) * r1, zb)]
                mb.quad(p, [(0, 0), (1.2, 0), (1.2 * r1 / r0, 2), (0, 2)], 1)
        if spire:
            log_cyl(mb, (cx, cy, z + roof_h), (cx, cy, z + roof_h + 2.2), .08, 4, 6)
            log_cyl(mb, (cx - .5, cy, z + roof_h + 1.6), (cx + .5, cy, z + roof_h + 1.6), .06, 4, 6)
        return z

    octa(0, 0, 0, 5.4, 3.0, 9.0)
    octa(0, -5.6, 0, 3.9, 2.3, 6.5)
    octa(0, 5.6, 0, 3.9, 2.3, 6.5)
    # windows
    for (y, z) in ((-5.6, 2.4), (0, 3.2), (5.6, 2.4)):
        mb.quad([(-3.1 if y == 0 else -2.4, y - .3, z), (-3.1 if y == 0 else -2.4, y + .3, z), (-3.1 if y == 0 else -2.4, y + .3, z + .8), (-3.1 if y == 0 else -2.4, y - .3, z + .8)], [(0, 0), (1, 0), (1, 1), (0, 1)], 2)
    return mb.build(name, [MAT_LOG, MAT_SHG, MAT_WIN, MAT_STONE, MAT_DOOR])


village_lights = []
hut_srcs = [hut("VM_Hut_%d" % i, 30 + i, R.uniform(5.5, 8.5), R.uniform(4.5, 6), R.uniform(2.3, 3.0), R.uniform(48, 58)) for i in range(4)]
for o in hut_srcs: o.hide_render = True
church_src = church("VM_Church"); church_src.hide_render = True
placed = []
# huts on the terrace and along the shore, facing roughly the lake / the path
for i in range(17):
    for _ in range(40):
        a = R.uniform(0, math.tau); rr = R.uniform(15, 150)
        p = VILLAGE + Vector((math.cos(a) * rr * .8, math.sin(a) * rr, 0))
        if all((p - q).length > 18 for q in placed) and height_at(p.x, p.y) > WATER_Z + 1 and nz_at(np.array(p.x), np.array(p.y)) > .9:
            break
    placed.append(p)
    z = float(height_at(p.x, p.y))
    face = math.atan2(LAKE[1] - p.y, LAKE[0] - p.x) + math.pi / 2 + R.uniform(-.5, .5)
    inst(hut_srcs[i % 4], (p.x, p.y, z), face, 1.0, name="Hut_%d" % i)
    village_lights.append((Vector((p.x, p.y, z + 1.6)), face))
CH = VILLAGE + Vector((-30, 95, 0))
inst(church_src, (CH.x, CH.y, float(height_at(CH.x, CH.y)) - .3), .2, 1.15, name="Church")
log("village", len(placed), "huts")

# ================================================================== waterfall on the west wall
def waterfall(y0, x_dir=-1, width=9.0):
    # walk out from the valley centre to the wall top, then follow the wall face down
    xcen = float(centre(y0))
    xs_ = np.linspace(xcen, xcen + x_dir * 650, 700)
    hs = height_at(xs_, np.full_like(xs_, y0))
    i_top = int(np.argmax(np.gradient(hs) * x_dir < .3 * (np.arange(len(hs)) > np.argmax(np.abs(np.gradient(hs))))))
    steep = np.where(np.abs(np.gradient(hs, xs_)) > 1.2)[0]
    if len(steep) == 0: return None
    a, b_ = steep[0], steep[-1]
    pts = [(xs_[i], hs[i]) for i in range(max(0, a - 3), min(len(xs_), b_ + 4))]
    mb = MB(); prev = None
    tot = 0
    for (x, z) in pts:
        p = Vector((x - x_dir * 1.5, y0, z + .5))
        if prev is not None:
            seg = (p - prev).length; v0, v1 = tot / 40, (tot + seg) / 40; tot += seg
            mb.quad([prev + Vector((0, -width / 2, 0)), prev + Vector((0, width / 2, 0)), p + Vector((0, width / 2, 0)), p + Vector((0, -width / 2, 0))],
                    [(0, v0), (1, v0), (1, v1), (0, v1)], 0)
        prev = p
    m = bpy.data.materials.new("VM_Waterfall"); m.use_nodes = True; nt = m.node_tree
    bsdf = nt.nodes["Principled BSDF"]; bsdf.inputs["Base Color"].default_value = (.85, .92, .95, 1)
    bsdf.inputs["Emission Color"].default_value = (.8, .9, 1, 1); bsdf.inputs["Emission Strength"].default_value = .25
    wave = nt.nodes.new("ShaderNodeTexWave"); wave.wave_type = 'BANDS'; wave.bands_direction = 'X'
    wave.inputs["Scale"].default_value = 9; wave.inputs["Distortion"].default_value = 6; wave.inputs["Detail"].default_value = 4
    tc = nt.nodes.new("ShaderNodeTexCoord"); nt.links.new(tc.outputs["UV"], wave.inputs["Vector"])
    nt.links.new(maprange(nt, wave.outputs["Fac"], .25, .85, .15, 1.0), bsdf.inputs["Alpha"])
    ob = mb.build("Waterfall", [m])
    return ob, Vector((pts[-1][0] - x_dir * 8, y0, pts[-1][1]))


wf = waterfall(760.0, -1)
wf2 = waterfall(1500.0, 1, 6.0)
log("waterfalls")

# ================================================================== scatter: forest in clumps, boulders on talus, cliffs dressing
CAM_MAIN = Vector((PATH[0][0] + 2, PATH[0][1] + 25, 0))
sp_a0, sp_a1 = KIT["BM_Spruce_Carpathian_A_LOD0"], KIT["BM_Spruce_Carpathian_A_LOD1"]
sp_b0, sp_b1 = KIT["BM_Spruce_Carpathian_B_LOD0"], KIT["BM_Spruce_Carpathian_B_LOD1"]
NT = 15000 if QUICK else 70000
cx_ = rng.uniform(X0 + 20, X1 - 20, NT * 6); cy_ = rng.uniform(Y0 + 20, Y1 - 20, NT * 6)
clump = fnoise(NY, NX, 14, 21)


def field_at(F, x, y):
    fx = np.clip(((x - X0) / (X1 - X0) * (NX - 1)).astype(int), 0, NX - 1)
    fy = np.clip(((y - Y0) / (Y1 - Y0) * (NY - 1)).astype(int), 0, NY - 1)
    return F[fy, fx]


hz = height_at(cx_, cy_); nzv = nz_at(cx_, cy_); cl = field_at(clump, cx_, cy_)
pdist = seg_dist(cx_, cy_, PATH); vdist = np.hypot(cx_ - VILLAGE.x, cy_ - VILLAGE.y)
dcen = np.abs(cx_ - centre(cy_))
dens = np.clip((cl - .42) * 3.2, 0, 1)
dens *= (nzv > .72)
dens *= (hz > WATER_Z + 1.5) & (hz < 1450)
dens *= np.clip((pdist - 6) / 12, 0, 1) * np.clip((vdist - 120) / 60, 0, 1)
# keep the valley floor near the camera an open meadow, the shelves above the walls densely wooded
floor = dcen < 200
dens *= np.where(floor, .5, 1.25)
open_meadow = (np.hypot(cx_ - CAM_MAIN.x, (cy_ - CAM_MAIN.y) * .6) < 230)
dens *= ~open_meadow
keep = rng.random(len(cx_)) < dens
tx, ty, tz = cx_[keep][:NT], cy_[keep][:NT], hz[keep][:NT]
def gn_scatter(name, srcs, P, idx, rotz, scl, tilt=None):
    """Real instancing for tens of thousands of objects: a vertex cloud + Geometry Nodes Instance on Points."""
    col = bpy.data.collections.new(name + "_src"); scene.collection.children.link(col)
    for i, s_ in enumerate(srcs):
        o = bpy.data.objects.new("%s_%02d" % (name, i), s_.data); col.objects.link(o)
    bpy.context.view_layer.layer_collection.children[col.name].exclude = True
    me = bpy.data.meshes.new(name); me.vertices.add(len(P)); me.vertices.foreach_set("co", P.astype(np.float32).ravel())
    a_i = me.attributes.new("idx", 'INT', 'POINT'); a_i.data.foreach_set("value", idx.astype(np.int32))
    rot = np.zeros((len(P), 3), np.float32); rot[:, 2] = rotz
    if tilt is not None: rot[:, 0] = tilt[:, 0]; rot[:, 1] = tilt[:, 1]
    a_r = me.attributes.new("rot", 'FLOAT_VECTOR', 'POINT'); a_r.data.foreach_set("vector", rot.ravel())
    a_s = me.attributes.new("scl", 'FLOAT', 'POINT'); a_s.data.foreach_set("value", scl.astype(np.float32))
    ob = bpy.data.objects.new(name, me); scene.collection.objects.link(ob)
    ng = bpy.data.node_groups.new(name + "_GN", 'GeometryNodeTree')
    ng.interface.new_socket("Geometry", in_out='INPUT', socket_type='NodeSocketGeometry')
    ng.interface.new_socket("Geometry", in_out='OUTPUT', socket_type='NodeSocketGeometry')
    N = ng.nodes; L = ng.links
    gi = N.new("NodeGroupInput"); go = N.new("NodeGroupOutput")
    ci = N.new("GeometryNodeCollectionInfo"); ci.inputs["Collection"].default_value = col
    ci.inputs["Separate Children"].default_value = True; ci.inputs["Reset Children"].default_value = True
    ip = N.new("GeometryNodeInstanceOnPoints")
    na_i = N.new("GeometryNodeInputNamedAttribute"); na_i.data_type = 'INT'; na_i.inputs["Name"].default_value = "idx"
    na_r = N.new("GeometryNodeInputNamedAttribute"); na_r.data_type = 'FLOAT_VECTOR'; na_r.inputs["Name"].default_value = "rot"
    na_s = N.new("GeometryNodeInputNamedAttribute"); na_s.data_type = 'FLOAT'; na_s.inputs["Name"].default_value = "scl"
    L.new(gi.outputs[0], ip.inputs["Points"]); L.new(ci.outputs[0], ip.inputs["Instance"])
    ip.inputs["Pick Instance"].default_value = True
    L.new(na_i.outputs["Attribute"], ip.inputs["Instance Index"])
    L.new(na_r.outputs["Attribute"], ip.inputs["Rotation"])
    L.new(na_s.outputs["Attribute"], ip.inputs["Scale"])
    L.new(ip.outputs[0], go.inputs[0])
    mod = ob.modifiers.new("scatter", 'NODES'); mod.node_group = ng
    return ob


NEAR = [CAM_MAIN, VILLAGE]
near_mask = np.zeros(len(tx), bool)
for c_ in NEAR:
    near_mask |= np.hypot(tx - c_.x, ty - c_.y) < 380
n_trees = 0
for x, y, z in zip(tx[near_mask], ty[near_mask], tz[near_mask]):
    big = R.random() < .55
    s = R.uniform(.7, 1.25)
    inst(sp_a0 if big else sp_b0, (float(x), float(y), float(z) - .4), R.uniform(0, 6.28), s, (R.uniform(-.03, .03), R.uniform(-.03, .03)))
    n_trees += 1
fx_, fy_, fz_ = tx[~near_mask], ty[~near_mask], tz[~near_mask]
nf = len(fx_)
gn_scatter("Forest", [sp_a1, sp_b1, sp_a0, sp_b0], np.stack([fx_, fy_, fz_ - .5], 1),
           np.where(rng.random(nf) < .55, 0, 1) + 2 * (np.hypot(fx_ - CAM_MAIN.x, fy_ - CAM_MAIN.y) < 900),
           rng.uniform(0, 6.28, nf), rng.uniform(.65, 1.3, nf), rng.normal(0, .025, (nf, 2)))
n_trees += nf
log("trees", n_trees)

# boulders: talus below the walls and a few erratic blocks in the meadow
bA, bB = KIT["BM_Boulder_A_LOD0"], KIT["BM_Boulder_B_LOD0"]
cand_x = rng.uniform(X0, X1, 20000); cand_y = rng.uniform(Y0, Y1, 20000)
cnz = nz_at(cand_x, cand_y); cd = np.abs(cand_x - centre(cand_y))
talus = (cnz > .6) & (cnz < .9) & (height_at(cand_x, cand_y) < 120) & (height_at(cand_x, cand_y) > WATER_Z + .5)
ib = np.where(talus)[0][:260 if not QUICK else 80]
for i in ib:
    x, y = float(cand_x[i]), float(cand_y[i])
    inst(bA if R.random() < .5 else bB, (x, y, float(height_at(x, y)) - .3), R.uniform(0, 6.28), R.uniform(1.0, 4.0))
for k in range(25):
    a = R.uniform(-1.2, 1.2); rr = R.uniform(25, 220)
    x, y = CAM_MAIN.x + math.sin(a) * rr, CAM_MAIN.y + math.cos(a) * rr
    if seg_dist(np.array([x]), np.array([y]), PATH)[0] > 5:
        inst(bA if k % 2 else bB, (x, y, float(height_at(x, y)) - .25), R.uniform(0, 6.28), R.uniform(.5, 2.2))
# cliff dressing: limestone chunks set into the steep walls for real strata and overhangs
cliff = KIT["BM_Cliff_Limestone_LOD0"]; cliff1 = KIT["BM_Cliff_Limestone_LOD1"]
steep_i = np.where((cnz < .45) & (height_at(cand_x, cand_y) > 30))[0]
rng.shuffle(steep_i)
nc = 0
for i in steep_i[: (0 if QUICK else 0)]:  # disabled: chunks read as ladders on the terrain walls
    x, y = float(cand_x[i]), float(cand_y[i])
    out = Vector((float(centre(y)) - x, 0, 0)).normalized()
    s = R.uniform(2.5, 5.0)
    src = cliff if math.hypot(x - CAM_MAIN.x, y - CAM_MAIN.y) < 900 else cliff1
    inst(src, (x - out.x * 6 * s, y, float(height_at(x, y)) - 8 * s), math.atan2(out.y, out.x) + math.pi / 2 + R.uniform(-.4, .4),
         (s, s * .9, s * R.uniform(.8, 1.3)))
    nc += 1
log("cliff dressing", nc)
pin = KIT["BM_Pinnacle_Limestone_LOD0"]
PIN = Vector((float(centre(420)) - 120, 420, 0))
inst(pin, (PIN.x, PIN.y, float(height_at(PIN.x, PIN.y)) - 2), .4, (2.0, 2.0, 2.4), name="KamyanyiPalets")

# ================================================================== the near meadow: grass + flowers (particles), ferns, path lanterns
patch_c = CAM_MAIN
PS = 14.0 if QUICK else 26.0
pn = 70
pxs = np.linspace(patch_c.x - PS, patch_c.x + PS, pn); pys = np.linspace(patch_c.y - 25 - PS * .4, patch_c.y - 25 + PS * 1.8, pn)
pxs = np.linspace(CAMP.x - PS, CAMP.x + PS, pn); pys = np.linspace(CAMP.y - PS * .5, CAMP.y + PS * 1.5, pn)
PX, PY = np.meshgrid(pxs, pys)
PZ = height_at(PX, PY) + .02
pmask = np.zeros(PZ.shape + (4,))
pmask[..., 0] = (1 - np.exp(-(seg_dist(PX, PY, PATH) / 1.2) ** 2)) * (1 - np.exp(-(np.hypot(PX - CAMP.x, PY - CAMP.y) / 1.1) ** 2))
patch = grid_mesh("Meadow_Patch", pxs, pys, PZ, {"Dens": pmask})
# the carrier mesh itself is fully transparent (hidden objects would also hide their hair)
tm_ = bpy.data.materials.new("VM_Invisible"); tm_.use_nodes = True; tnt = tm_.node_tree
tnt.nodes.remove(tnt.nodes["Principled BSDF"]); tr_ = tnt.nodes.new("ShaderNodeBsdfTransparent")
tnt.links.new(tr_.outputs[0], tnt.nodes["Material Output"].inputs["Surface"])
patch.data.materials.append(tm_)

# vertex group from the path mask so grass avoids the path
vg = patch.vertex_groups.new(name="grass")
dens_v = pmask[..., 0].ravel()
for i, dv in enumerate(dens_v):
    if dv > .05: vg.add([i], float(dv), 'REPLACE')
gm = bpy.data.materials.new("VM_Grass"); gm.use_nodes = True; gnt = gm.node_tree
hi = gnt.nodes.new("ShaderNodeHairInfo")
gcol = mixc(gnt, hi.outputs["Intercept"], (.05, .12, .03, 1), (.42, .55, .2, 1))
rnd = maprange(gnt, hi.outputs["Random"], 0, 1)
gcol = mixc(gnt, math_(gnt, 'MULTIPLY', rnd, .5), gcol, (.62, .58, .3, 1))
gnt.links.new(gcol, gnt.nodes["Principled BSDF"].inputs["Base Color"])
gnt.nodes["Principled BSDF"].inputs["Roughness"].default_value = .7
patch.data.materials.append(gm)
psys_mod = patch.modifiers.new("grass", 'PARTICLE_SYSTEM')
ps = patch.particle_systems[0].settings
ps.type = 'HAIR'; ps.count = 40000 if QUICK else 160000; ps.hair_length = .075
ps.use_advanced_hair = True; ps.material_slot = "VM_Grass"
ps.child_type = 'INTERPOLATED'; ps.child_percent = 8 if QUICK else 16; ps.rendered_child_count = 8 if QUICK else 16
ps.child_length = .9; ps.child_length_threshold = .3
ps.roughness_1 = .04; ps.roughness_2 = .08; ps.roughness_endpoint = .03
ps.brownian_factor = .02; ps.factor_random = .02; ps.normal_factor = .085
ps.root_radius = .004; ps.tip_radius = 0.0; ps.radius_scale = 1.0
try:
    ps.display_step = 3; ps.render_step = 3
except Exception:
    pass
patch.particle_systems[0].vertex_group_density = "grass"
patch.particle_systems[0].vertex_group_length = "grass"
# flowers: small instanced meshes (white, yellow, violet)
flowers = []
for i, col in enumerate(((.95, .93, .85), (.98, .78, .18), (.55, .4, .85), (.9, .3, .25))):
    mb = MB()
    for k in range(5):
        a = k / 5 * math.tau
        c0 = Vector((0, 0, .16)); c1 = c0 + Vector((math.cos(a) * .025, math.sin(a) * .025, .004)); c2 = c0 + Vector((math.cos(a + .6) * .025, math.sin(a + .6) * .025, .004))
        mb.quad([c0, c1, c2], [(0, 0), (1, 0), (1, 1)], 0)
    mb.quad([(-.002, 0, 0), (.002, 0, 0), (.002, 0, .16), (-.002, 0, .16)], [(0, 0), (1, 0), (1, 1), (0, 1)], 1)
    fo = mb.build("Flower_%d" % i, [simple_mat("VM_Petal_%d" % i, col, .5), simple_mat("VM_Stem_%d" % i, (.15, .3, .08), .6)])
    fo.hide_render = False; fo.location = (0, 0, -1000)
    flowers.append(fo)
fcol = bpy.data.collections.new("Flowers"); scene.collection.children.link(fcol)
for fo in flowers:
    for c in fo.users_collection: c.objects.unlink(fo)
    fcol.objects.link(fo)
fcol.hide_render = False
fm = patch.modifiers.new("flowers", 'PARTICLE_SYSTEM')
fps = patch.particle_systems[1].settings
fps.type = 'HAIR'; fps.count = 3000 if QUICK else 7000; fps.render_type = 'COLLECTION'; fps.instance_collection = fcol
fps.use_collection_pick_random = True; fps.particle_size = 1.0; fps.size_random = .5
fps.use_rotations = True; fps.rotation_mode = 'NOR'; fps.phase_factor_random = 2.0; fps.hair_length = .1
patch.particle_systems[1].vertex_group_density = "grass"
# hide the flower sources far below so they never show up
for fo in flowers: fo.hide_render = True
# ferns along the forest edge near the camera
fern = KIT["BM_Fern_A"]
for k in range(60 if QUICK else 220):
    a = R.uniform(-1.4, 1.4); rr = R.uniform(4, 120)
    x, y = CAM_MAIN.x + math.sin(a) * rr * 1.2, CAM_MAIN.y + math.cos(a) * rr
    if seg_dist(np.array([x]), np.array([y]), PATH)[0] > 2.0 and field_at(clump, np.array([x]), np.array([y]))[0] > .35:
        inst(fern, (x, y, float(height_at(x, y)) - .05), R.uniform(0, 6.28), R.uniform(.4, 1.0))

# lanterns on posts along the path (warm guides at dusk/night)
lant_mat = simple_mat("VM_Lantern", (1, .7, .35), .4, (1, .62, .28), 12)
post_mat = MAT_DOOR
lanterns = []
pts = [Vector((x, y, 0)) for x, y in PATH]
acc = 0
for a_, b_ in zip(pts[:-1], pts[1:]):
    L = (b_ - a_).length; n_ = int(L // 45)
    for k in range(n_):
        p = a_.lerp(b_, (k + .5) / n_); side_ = (b_ - a_).normalized().cross(Vector((0, 0, 1)))
        p = p + side_ * 1.6; z = float(height_at(p.x, p.y))
        mb = MB(); log_cyl(mb, (0, 0, -.2), (0, 0, 1.1), .045, 0, 6)
        for kk in range(4):
            a0 = kk / 4 * math.tau
            o0 = Vector((math.cos(a0), math.sin(a0), 0)) * .09; o1 = Vector((math.cos(a0 + math.tau / 4), math.sin(a0 + math.tau / 4), 0)) * .09
            mb.quad([Vector((0, 0, 1.1)) + o0, Vector((0, 0, 1.1)) + o1, Vector((0, 0, 1.32)) + o1, Vector((0, 0, 1.32)) + o0], [(0, 0), (1, 0), (1, 1), (0, 1)], 1)
        lo = mb.build("Lantern", [post_mat, lant_mat]); lo.location = (p.x, p.y, z)
        lanterns.append(lo.location.copy() + Vector((0, 0, 1.21)))
log("lanterns", len(lanterns))

# ================================================================== the gnome (tiny figure in the huge landscape)
def gnome():
    mb = MB(); skin = simple_mat("VM_GnomeSkin", (.85, .58, .45), .6); hat = simple_mat("VM_GnomeHat", (.7, .07, .05), .7)
    coat = simple_mat("VM_GnomeCoat", (.12, .25, .3), .8); beard = simple_mat("VM_GnomeBeard", (.92, .9, .85), .9)
    pack = simple_mat("VM_GnomePack", (.42, .27, .14), .8)

    def lathe(prof, mat, cx=0, cy=0, sides=14):
        for i in range(len(prof) - 1):
            (r0, z0), (r1, z1) = prof[i], prof[i + 1]
            for k in range(sides):
                a0, a1 = k / sides * math.tau, (k + 1) / sides * math.tau
                mb.quad([(cx + math.cos(a0) * r0, cy + math.sin(a0) * r0, z0), (cx + math.cos(a1) * r0, cy + math.sin(a1) * r0, z0),
                         (cx + math.cos(a1) * r1, cy + math.sin(a1) * r1, z1), (cx + math.cos(a0) * r1, cy + math.sin(a0) * r1, z1)],
                        [(0, 0), (1, 0), (1, 1), (0, 1)], mat)
    lathe([(.0, 0), (.055, .005), (.065, .06), (.06, .13), (.045, .17), (0.001, .18)], 1)  # coat body
    lathe([(0.001, .16), (.04, .175), (.045, .2), (.035, .225), (0.001, .235)], 0)       # head
    lathe([(.04, .2), (.05, .21), (.042, .25), (.028, .3), (.012, .35), (0.001, .37)], 2)  # tall hat
    lathe([(0.001, .13), (.03, .15), (.035, .175), (0.001, .2)], 3, 0, -.025, 10)        # beard
    lathe([(0.001, .07), (.045, .08), (.05, .13), (.035, .165), (0.001, .17)], 4, 0, .06, 8)  # backpack
    return mb.build("Gnome", [skin, coat, hat, beard, pack])


G = gnome()
GP = Vector(PATH[0]) * 1.0
gx_, gy_ = PATH[0][0] + (PATH[1][0] - PATH[0][0]) * .12, PATH[0][1] + (PATH[1][1] - PATH[0][1]) * .12
G.location = (gx_, gy_, float(height_at(gx_, gy_)) - .01)
G.rotation_euler = (0, 0, math.atan2(PATH[1][1] - PATH[0][1], PATH[1][0] - PATH[0][0]) - math.pi / 2)
G.scale = (1.0, 1.0, 1.0)
log("gnome at", tuple(round(v, 1) for v in G.location))

# ================================================================== atmosphere: clouds, valley haze, low mist over the water
def volume_mat(name, density, color, kind="haze", zfade=None, anis=.3):
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree
    nt.nodes.remove(nt.nodes["Principled BSDF"])
    v = nt.nodes.new("ShaderNodeVolumePrincipled"); v.inputs["Color"].default_value = (*color, 1)
    v.inputs["Anisotropy"].default_value = anis
    if kind == "cloud":
        v.inputs["Absorption Color"].default_value = (.92, .94, 1, 1)
    tc = nt.nodes.new("ShaderNodeTexCoord")
    dens = None
    if kind == "cloud":
        nz_ = nt.nodes.new("ShaderNodeTexNoise"); nz_.inputs["Scale"].default_value = 1.6; nz_.inputs["Detail"].default_value = 6
        nz_.inputs["Roughness"].default_value = .55
        nt.links.new(tc.outputs["Object"], nz_.inputs["Vector"])
        ln = nt.nodes.new("ShaderNodeVectorMath"); ln.operation = 'LENGTH'; nt.links.new(tc.outputs["Object"], ln.inputs[0])
        sep = nt.nodes.new("ShaderNodeSeparateXYZ"); nt.links.new(tc.outputs["Object"], sep.inputs[0])
        shape = math_(nt, 'SUBTRACT', math_(nt, 'MULTIPLY', nz_.outputs["Fac"], 1.0), math_(nt, 'MULTIPLY', ln.outputs["Value"], .55))
        flatb = maprange(nt, sep.outputs["Z"], -.55, -.25)  # flat cloud bases
        dens = math_(nt, 'MULTIPLY', maprange(nt, math_(nt, 'MULTIPLY', shape, flatb), .02, .12, 0, density), 1.0)
    elif zfade:
        sep = nt.nodes.new("ShaderNodeSeparateXYZ"); geo = nt.nodes.new("ShaderNodeNewGeometry")
        nt.links.new(geo.outputs["Position"], sep.inputs[0])
        nz_ = nt.nodes.new("ShaderNodeTexNoise"); nz_.inputs["Scale"].default_value = .006; nz_.inputs["Detail"].default_value = 2
        nt.links.new(geo.outputs["Position"], nz_.inputs["Vector"])
        fade = maprange(nt, sep.outputs["Z"], zfade[0], zfade[1], density, 0)
        dens = math_(nt, 'MULTIPLY', fade, maprange(nt, nz_.outputs["Fac"], .35, .65, .2, 1.4))
    if dens is not None:
        nt.links.new(dens, v.inputs["Density"])
    else:
        v.inputs["Density"].default_value = density
    nt.links.new(v.outputs[0], nt.nodes["Material Output"].inputs["Volume"])
    return m


def vbox(name, center, size, mat):
    bpy.ops.mesh.primitive_cube_add(size=2, location=center); o = bpy.context.active_object; o.name = name
    o.scale = size; o.data.materials.append(mat); return o


haze_mat = volume_mat("VM_Haze", .00008, (.78, .86, 1.0))
haze = vbox("Haze", (0, 3000, 1400), (9000, 8000, 1500), haze_mat)
mist_mat = volume_mat("VM_LowMist", .004, (.9, .95, 1.0), zfade=(WATER_Z + 1, WATER_Z + 22))
mist = vbox("LowMist", (LAKE[0], LAKE[1] + 150, 30), (900, 1100, 40), mist_mat)
cloud_mat = volume_mat("VM_Cloud", .03, (1, 1, 1), "cloud", anis=.35)
clouds = []
for k in range(5 if QUICK else 11):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=1)
    c = bpy.context.active_object; c.name = "Cloud_%d" % k
    sx = R.uniform(700, 1500)
    c.scale = (sx, sx * R.uniform(.6, 1.0), sx * R.uniform(.45, .7))
    if k % 2 == 0:
        c.location = (R.uniform(-2500, 2500), R.uniform(3200, 6500), R.uniform(1300, 2100))
    else:
        c.location = (R.uniform(-4500, 4500), R.uniform(-4000, 9500), R.uniform(2300, 3600))
    c.data.materials.append(cloud_mat); clouds.append(c)
log("atmosphere")

# ================================================================== lights, sky, render settings
def setup_sky(elev, rot, strength, sun_e, sun_col, night=False):
    w = bpy.data.worlds.get("BM_World"); scene.world = w; nt = w.node_tree
    sk = [n for n in nt.nodes if n.type == 'TEX_SKY'][0]; bg = [n for n in nt.nodes if n.type == 'BACKGROUND'][0]
    sk.sun_elevation = math.radians(max(elev, -5)); sk.sun_rotation = math.radians(rot)
    bg.inputs["Strength"].default_value = strength
    if night:
        # dark blue sky with stars
        for l in list(bg.inputs["Color"].links): nt.links.remove(l)
        vor = nt.nodes.get("Stars") or nt.nodes.new("ShaderNodeTexVoronoi"); vor.name = "Stars"; vor.inputs["Scale"].default_value = 900
        vor.feature = 'F1' if hasattr(vor, "feature") else vor.feature
        tc = nt.nodes.get("_tcw") or nt.nodes.new("ShaderNodeTexCoord"); tc.name = "_tcw"
        nt.links.new(tc.outputs["Generated"], vor.inputs["Vector"])
        star = maprange(nt, vor.outputs["Distance"], .045, .0, 0, 25)
        gr = nt.nodes.new("ShaderNodeSeparateXYZ"); nt.links.new(tc.outputs["Generated"], gr.inputs[0])
        skyc = mixc(nt, maprange(nt, gr.outputs["Z"], 0, .35), (.02, .035, .075, 1), (.003, .006, .02, 1))
        col = node(nt, "ShaderNodeMix", data_type='RGBA', blend_type='ADD'); col.inputs["Factor"].default_value = 1
        nt.links.new(skyc, col.inputs[6]); sc = node(nt, "ShaderNodeCombineColor")
        nt.links.new(star, sc.inputs[0]); nt.links.new(star, sc.inputs[1]); nt.links.new(star, sc.inputs[2])
        nt.links.new(sc.outputs[0], col.inputs[7]); nt.links.new(col.outputs[2], bg.inputs["Color"])
        bg.inputs["Strength"].default_value = 1.0
    else:
        for l in list(bg.inputs["Color"].links): nt.links.remove(l)
        nt.links.new(sk.outputs["Color"], bg.inputs["Color"])
    s = bpy.data.objects.get("SunLamp")
    if not s:
        s = bpy.data.objects.new("SunLamp", bpy.data.lights.new("SunLamp", 'SUN')); scene.collection.objects.link(s)
    s.data.energy = sun_e; s.data.color = sun_col; s.data.angle = math.radians(1.5)
    # sky texture: sun_rotation 0 = +Y, rotating towards +X; the lamp must shine *from* there
    sd = Vector((math.sin(math.radians(rot)) * math.cos(math.radians(elev)), math.cos(math.radians(rot)) * math.cos(math.radians(elev)), math.sin(math.radians(elev))))
    s.rotation_euler = (-sd).to_track_quat('-Z', 'Y').to_euler()
    return s


point_lights = []


def village_lamps(on, strength=60):
    global point_lights
    for o in point_lights: bpy.data.objects.remove(o)
    point_lights = []
    MAT_WIN.node_tree.nodes["Principled BSDF"].inputs["Emission Strength"].default_value = 14 if on else 1.5
    lant_mat.node_tree.nodes["Principled BSDF"].inputs["Emission Strength"].default_value = 25 if on else 3
    if not on: return
    for (p, face) in village_lights:
        L = bpy.data.objects.new("HutLight", bpy.data.lights.new("HutLight", 'POINT')); scene.collection.objects.link(L)
        f = Vector((math.cos(face - math.pi / 2), math.sin(face - math.pi / 2), 0))
        L.location = p + f * 4.5; L.data.energy = strength; L.data.color = (1, .6, .3); L.data.shadow_soft_size = .5
        point_lights.append(L)
    for p in lanterns:
        L = bpy.data.objects.new("LanternLight", bpy.data.lights.new("LanternLight", 'POINT')); scene.collection.objects.link(L)
        L.location = p; L.data.energy = 25; L.data.color = (1, .62, .3); L.data.shadow_soft_size = .1
        point_lights.append(L)


scene.render.engine = 'CYCLES'; scene.cycles.device = 'CPU'; scene.cycles.samples = SAMPLES
scene.cycles.use_denoising = True
scene.cycles.max_bounces = 4; scene.cycles.diffuse_bounces = 2; scene.cycles.glossy_bounces = 2
scene.cycles.transparent_max_bounces = 12; scene.cycles.volume_bounces = 1 if QUICK else 2
scene.cycles.volume_step_rate = 4.0 if QUICK else 2.0
try:
    scene.cycles.volume_max_steps = 256
except Exception:
    pass
scene.view_settings.view_transform = 'AgX'
try:
    scene.view_settings.look = 'AgX - Medium High Contrast'
except Exception:
    pass
scene.render.resolution_x, scene.render.resolution_y = RES


def cam(name, loc, look, lens):
    c = bpy.data.objects.get(name)
    if not c:
        c = bpy.data.objects.new(name, bpy.data.cameras.new(name)); scene.collection.objects.link(c)
    c.location = loc; c.rotation_euler = (Vector(look) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    c.data.lens = lens; c.data.clip_start = .03; c.data.clip_end = 30000
    scene.camera = c; return c


def shot(name, exposure):
    scene.view_settings.exposure = exposure
    scene.render.filepath = os.path.join(OUT, name + ".png")
    t = time.time(); bpy.ops.render.render(write_still=True); log("RENDERED", name, int(time.time() - t), "s")


bpy.ops.wm.save_as_mainfile(filepath=os.path.join(ROOT, "ArtSource/Biomes/ValleyMap_v2.blend"))
log("saved blend")

GL = Vector(G.location)
fwd = Vector((PATH[1][0] - PATH[0][0], PATH[1][1] - PATH[0][1], 0)).normalized()
rightv = fwd.cross(Vector((0, 0, 1)))
G.hide_render = True  # v2: the gnome lives in the camp with friends


# ================================================================== painterly post (compositor): Kuwahara brush look + soft glow
def painterly(size=4):
    ng = bpy.data.node_groups.new("VM_Painterly", 'CompositorNodeTree')
    ng.interface.new_socket("Image", in_out='OUTPUT', socket_type='NodeSocketColor')
    N = ng.nodes; L = ng.links
    rl = N.new("CompositorNodeRLayers"); out = N.new("NodeGroupOutput")
    kw = N.new("CompositorNodeKuwahara")
    try:
        kw.inputs["Size"].default_value = size
        kw.inputs["Type"].default_value = 'Anisotropic'
        kw.inputs["Sharpness"].default_value = .6
    except Exception as e:
        log("kuwahara opts", e)
    gl = N.new("CompositorNodeGlare")
    try:
        gl.inputs["Type"].default_value = 'Bloom'
        gl.inputs["Threshold"].default_value = .9
        gl.inputs["Strength"].default_value = .35
    except Exception as e:
        log("glare opts", e)
    L.new(rl.outputs["Image"], kw.inputs["Image"]); L.new(kw.outputs[0], gl.inputs["Image"]); L.new(gl.outputs[0], out.inputs[0])
    scene.compositing_node_group = ng
    scene.render.use_compositing = True
    try:
        scene.render.compositor_device = "CPU"
    except Exception as e:
        log("compositor device", e)


painterly(3 if RES[0] <= 960 else 4)


# ================================================================== camp of friends: 4 gnomes, campfire, tent, backpacks
HATS = [(.7, .07, .05), (.1, .35, .65), (.85, .6, .1), (.25, .5, .2)]


def friend(i, pos, face):
    me = G.data.copy(); me.materials[2] = simple_mat("VM_Hat_%d" % i, HATS[i], .7)
    me.materials[1] = simple_mat("VM_Coat_%d" % i, [(.12, .25, .3), (.45, .2, .12), (.2, .18, .3), (.35, .3, .18)][i], .85)
    o = bpy.data.objects.new("Friend_%d" % i, me); scene.collection.objects.link(o)
    o.location = (pos.x, pos.y, float(height_at(pos.x, pos.y)) - .01); o.rotation_euler = (0, 0, face)
    return o


fire_mat = simple_mat("VM_Fire", (1, .5, .15), .5, (1, .45, .12), 30)
fire_core = simple_mat("VM_FireCore", (1, .85, .5), .5, (1, .8, .45), 60)
tent_mat = simple_mat("VM_Tent", (.78, .42, .2), .9)


def campfire(p):
    z = float(height_at(p.x, p.y))
    mb = MB()
    for k in range(5):  # logs in a star
        a = k / 5 * math.tau
        log_cyl(mb, (math.cos(a) * .16, math.sin(a) * .16, .02), (math.cos(a) * .02, math.sin(a) * .02, .07), .022, 0, 6)
    for k in range(8):  # ring of stones
        a = k / 8 * math.tau
        log_cyl(mb, (math.cos(a) * .22, math.sin(a) * .22, 0), (math.cos(a) * .22, math.sin(a) * .22, .05), .035, 3, 6)
    for (r0, h0, mt, n) in ((.09, .26, 1, 7), (.05, .17, 2, 5)):  # flame tongues
        for k in range(n):
            a = k / n * math.tau
            b0 = Vector((math.cos(a) * r0, math.sin(a) * r0, .05)); b1 = Vector((math.cos(a + 1.2) * r0, math.sin(a + 1.2) * r0, .05))
            tip = Vector((math.cos(a + .6) * r0 * .2, math.sin(a + .6) * r0 * .2, .05 + h0 * (.7 + .3 * math.sin(k * 3.1))))
            mb.quad([b0, b1, tip], [(0, 0), (1, 0), (.5, 1)], mt)
    o = mb.build("Campfire", [MAT_LOG, fire_mat, fire_core, MAT_STONE, MAT_DOOR]); o.location = (p.x, p.y, z)
    L = bpy.data.objects.new("FireLight", bpy.data.lights.new("FireLight", 'POINT')); scene.collection.objects.link(L)
    L.location = (p.x, p.y, z + .2); L.data.color = (1, .55, .22); L.data.shadow_soft_size = .08
    return o, L


def tent(p, face):
    z = float(height_at(p.x, p.y)); mb = MB()
    Wt, Dt, Ht = .55, .7, .45
    a, b_ = Vector((-Wt / 2, -Dt / 2, 0)), Vector((Wt / 2, -Dt / 2, 0)); c, d_ = Vector((Wt / 2, Dt / 2, 0)), Vector((-Wt / 2, Dt / 2, 0))
    r0, r1 = Vector((0, -Dt / 2 - .04, Ht)), Vector((0, Dt / 2 + .04, Ht))
    mb.quad([a, d_, r1, r0], [(0, 0), (1, 0), (1, 1), (0, 1)], 0); mb.quad([c, b_, r0, r1], [(0, 0), (1, 0), (1, 1), (0, 1)], 0)
    mb.quad([d_, c, r1], [(0, 0), (1, 0), (.5, 1)], 0)
    o = mb.build("Tent", [tent_mat]); o.location = (p.x, p.y, z); o.rotation_euler = (0, 0, face); return o


fire_ob, fire_light = campfire(CAMP)
friends = []
for i in range(4):
    a = math.atan2(-fwd.y, -fwd.x) + (i - 1.5) * .95  # half ring on the camera side, faces the fire
    p = CAMP + Vector((math.cos(a), math.sin(a), 0)) * (.5 if i in (1, 2) else .62)
    friends.append(friend(i, p, a + math.pi / 2 + math.pi))
tent(CAMP + fwd * .95 + rightv * .55, math.atan2(fwd.y, fwd.x) + .4)
for k in range(3):  # backpacks resting on the ground
    p = CAMP + rightv * (-.75 + k * .12) - fwd * .2
    mb = MB(); log_cyl(mb, (0, 0, 0), (0, 0, .11), .05, 0, 8)
    o = mb.build("Pack_%d" % k, [bpy.data.materials["VM_GnomePack"]]); o.location = (p.x, p.y, float(height_at(p.x, p.y)))
log("camp at", tuple(round(v, 1) for v in CAMP))

# ================================================================== terrace viewpoint above the village
def find_terrace():
    """Walk a cross-section from the village up the east wall; stop on the bench above the first cliff band."""
    y0 = VILLAGE.y - 260
    xs_ = np.linspace(VILLAGE.x, VILLAGE.x + 900, 1800)
    hs = height_at(xs_, np.full_like(xs_, y0))
    sl = np.abs(np.gradient(hs, xs_))
    cliff = np.where(sl > 1.5)[0]
    if len(cliff) == 0: return None
    i = cliff[0]
    while i < len(xs_) - 1 and sl[i] > .35: i += 1  # top of the band
    i = min(i + 2, len(xs_) - 1)
    p = Vector((xs_[i], y0, 0)); toward = (Vector((VILLAGE.x, VILLAGE.y + 150, 0)) - p).normalized()
    log("terrace height", float(hs[i]), "lip slope", float(sl[i]))
    return p, toward


TER = find_terrace()
log("terrace", TER and tuple(round(v, 1) for v in TER[0]))


def hide_trees_near(p, r):
    """v2: clear the view at a viewpoint (near trees are real objects, far ones are GN points)."""
    for o in list(scene.objects):
        if o.name.startswith("BM_Spruce") and (o.location.xy - p.xy).length < r:
            o.hide_render = True
    fo = bpy.data.objects.get("Forest")
    if fo:
        me = fo.data; co = np.zeros(len(me.vertices) * 3, np.float32); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
        far_away = np.hypot(co[:, 0] - p.x, co[:, 1] - p.y) < r
        co[far_away, 2] -= 5000; me.vertices.foreach_set("co", co.ravel()); me.update()


GT = None
if TER:
    hide_trees_near(TER[0], 30)
    tp = TER[0] + TER[1] * 1.5
    GT = friend(0, tp, math.atan2(TER[1].y, TER[1].x) - math.pi / 2); GT.name = "TerraceGnome"
    friend(1, tp + Vector((-TER[1].y, TER[1].x, 0)) * .45, math.atan2(TER[1].y, TER[1].x) - math.pi / 2)


def fire(on, energy):
    fire_light.data.energy = energy if on else 0
    for m_, e in ((fire_mat, 30), (fire_core, 60)):
        m_.node_tree.nodes["Principled BSDF"].inputs["Emission Strength"].default_value = e if on else 0


def set_haze(col):
    haze_mat.node_tree.nodes["Principled Volume"].inputs["Color"].default_value = (*col, 1)


if "camp" in SHOTS_WANTED:
    setup_sky(26, 150, .25, 4.2, (1, .92, .78)); village_lamps(False); fire(True, 3)
    c = CAMP - fwd * 1.55 + rightv * .25; c.z = float(height_at(c.x, c.y)) + .42
    cam("Cam_Camp", c, CAMP + fwd * 60 + Vector((0, 0, 9)), 22)
    shot("01_friends_camp_day", .25)
if "terrace" in SHOTS_WANTED and TER:
    setup_sky(32, 110, .25, 4.2, (1, .93, .8)); village_lamps(False); fire(False, 0)
    c = TER[0] - TER[1] * .6; c.z = float(height_at(TER[0].x, TER[0].y)) + 2.4
    vz = float(height_at(VILLAGE.x, VILLAGE.y))
    cam("Cam_Terrace", c, Vector((LAKE[0] - 250, LAKE[1] - 150, vz + 40)), 17)
    shot("02_terrace_view_village", .2)
if "overview" in SHOTS_WANTED:
    setup_sky(30, 120, .25, 4.2, (1, .94, .85)); village_lamps(False); fire(False, 0)
    cam("Cam_Over", (float(centre(-700)) + 60, -820, 260), (float(centre(1100)), 1300, 0), 24)
    shot("05_overview_valley", .2)
if "golden" in SHOTS_WANTED:
    setup_sky(7, 205, .3, 4.5, (1, .5, .22)); village_lamps(True, 25); fire(True, 6)
    set_haze((1, .78, .55))
    mist_mat.node_tree.nodes["Principled Volume"].inputs["Color"].default_value = (1, .85, .7, 1)
    c = CAMP - fwd * 1.2 - rightv * 1.1; c.z = float(height_at(c.x, c.y)) + .45
    cam("Cam_Golden", c, CAMP + fwd * 60 + rightv * 25 + Vector((0, 0, 10)), 22)
    shot("03_golden_hour_camp", .45)
    set_haze((.78, .86, 1.0))
    mist_mat.node_tree.nodes["Principled Volume"].inputs["Color"].default_value = (.9, .95, 1.0, 1)
if "night" in SHOTS_WANTED:
    setup_sky(-4, 215, .0, .9, (.45, .58, 1.0), night=True); village_lamps(True, 80); fire(True, 9)
    bpy.data.objects['SunLamp'].rotation_euler = (math.radians(55), 0, math.radians(30))
    set_haze((.35, .45, .8))
    c = CAMP - fwd * 1.3 + rightv * .5; c.z = float(height_at(c.x, c.y)) + .38
    cam("Cam_Night", c, CAMP + fwd * 50 + Vector((0, 0, 14)), 22)
    shot("04_night_camp_stars", .9)
log("done")
