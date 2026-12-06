"""Gnomes Day — biome 1 "Valley of the Sleeping Oak": START AREA in the storybook style (300 x 300 m).

  python valley_start_map.py <repo_root> [--samples 40] [--shots camp,bridge,overview,ruins,night] [--quick]

Layout (metres, +Y = up-valley/north, matches the valley path start in valley_layout.json):
  camp (start, 2 gnome huts, campfire with pot, benches, map table, banners, lanterns)
  -> winding dirt path through a flower meadow
  -> gorge with a stream, rope bridge across it, waterfall falling from the east cliff
  -> north slope, stone steps up to a ruined arch (glowing flowers/mushrooms for the night)
  -> the Sleeping Oak on a hill to the north-east, mountains behind.
Everything is original procedural content (valley_kit.py + stylized_kit.py).
Outputs: docs/team/shots/stylized/map_*.png, Assets/World/Stylized/Map/start_area_layout.json, ArtSource/Stylized/ValleyStart_v1.blend
"""
import os, sys, math, random, json, time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import valley_kit as VK  # noqa: E402
SK = VK.SK
import bpy  # noqa: E402
from mathutils import Vector, Matrix, noise  # noqa: E402

argv = sys.argv[1:]
ROOT = SK.ROOT
SAMPLES = int(argv[argv.index("--samples") + 1]) if "--samples" in argv else 40
SHOTS = (argv[argv.index("--shots") + 1].split(",") if "--shots" in argv else ["camp", "bridge", "gorge", "overview", "ruins", "night"])
QUICK = "--quick" in argv
SK.SAMPLES = SAMPLES
T0 = time.time()
scene = SK.scene
MAT = SK.MAT


def log(*a): print("[map %4ds]" % (time.time() - T0), *a, flush=True)


def sstep(a, b, x):
    t = max(0.0, min(1.0, (x - a) / (b - a))); return t * t * (3 - 2 * t)


# ------------------------------------------------------------------ geography
CAMP = Vector((0, -55, 0))
RUINS = Vector((6, 84, 0))
OAK = Vector((95, 135, 0))
FALL_X = 50.0


def stream_y(x): return 18 + 6 * math.sin(x * .03) - 2 * math.sin(x * .011)


PATH = [Vector(p) for p in ((0, -50), (-7, -36), (-4, -22), (2, -10), (0, 3), (0, 33), (5, 46), (8, 58), (5, 70), (6, 76))]
BRIDGE_Y0, BRIDGE_Y1 = 3.5, 32.5


def seg_dist(p, pts):
    best = 1e9
    for a, b in zip(pts[:-1], pts[1:]):
        ab = b - a; t = max(0, min(1, (p - a).dot(ab) / max(1e-6, ab.length_squared)))
        best = min(best, (p - (a + ab * t)).length)
    return best


def gorge_depth(x, y):
    d = abs(y - stream_y(x))
    if x > FALL_X + 2: return 0.0  # gorge ends at the waterfall cliff
    w_floor, w_top = 3.2 + .6 * math.sin(x * .07), 10.0 + 1.5 * math.sin(x * .05)
    dep = 13.0 + 2 * math.sin(x * .04)
    return dep * sstep(w_top, w_floor, d) * sstep(FALL_X + 2, FALL_X - 1, x) + dep * sstep(w_top, w_floor, d) * 0


def height(x, y):
    p2 = Vector((x, y, 0))
    h = .045 * y + 1.6 * fbm2(x, y, .02, 1) + .5 * fbm2(x, y, .08, 2)
    # camp plateau + path terraces: flatten
    dc = (Vector((x, y)) - CAMP.xy).length
    h = h * sstep(10, 22, dc) + (.045 * CAMP.y) * (1 - sstep(10, 22, dc))
    # east cliff block where the stream falls from
    yy = y - stream_y(x)
    cliff = 15.0 * sstep(FALL_X - 3, FALL_X + 3, x) * (1 - sstep(26, 46, abs(yy)))
    h += cliff
    # notch at the top of the waterfall
    if x > FALL_X - 3: h -= 2.0 * sstep(5, 1.5, abs(yy)) * sstep(FALL_X - 3, FALL_X + 1, x)
    h -= gorge_depth(x, y)
    # ruins hill + the oak hill
    h += 5.5 * math.exp(-((x - RUINS.x) ** 2 + (y - RUINS.y - 4) ** 2) / (2 * 22 ** 2))
    h += 42 * math.exp(-((x - OAK.x) ** 2 + (y - OAK.y) ** 2) / (2 * 34 ** 2))
    # valley rim rises at the edges (frames the views, hides the map border)
    r = math.hypot(x * 1.05, (y - 10) * .9)
    h += max(0.0, r - 115) ** 1.35 * .12 * (1 + .35 * fbm2(x, y, .015, 3))
    return h


def fbm2(x, y, s, seed): return SK.fbm(Vector((x, y, 0)), s, seed)


def ground_z(x, y): return height(x, y)


# ------------------------------------------------------------------ terrain mesh + material
def terrain_mat():
    m, nt = SK.new_mat("M_SB_Terrain")
    b = nt.nodes.new("ShaderNodeBsdfPrincipled"); b.inputs["Roughness"].default_value = .9
    tc = nt.nodes.new("ShaderNodeTexCoord")

    def tex(name, scale, box=True):
        mp = nt.nodes.new("ShaderNodeMapping"); mp.inputs["Scale"].default_value = (scale,) * 3
        nt.links.new(tc.outputs["Object"], mp.inputs[0])
        t = nt.nodes.new("ShaderNodeTexImage"); t.image = SK.img(name)
        if box: t.projection = 'BOX'; t.projection_blend = .3
        nt.links.new(mp.outputs[0], t.inputs[0]); return t.outputs["Color"]
    meadow = tex("T_SB_Meadow_BaseColor", .09)
    meadow2 = tex("T_SB_Meadow_BaseColor", .021)
    dirt = tex("T_SB_PathDirt_BaseColor", .22)
    stone = tex("T_SB_Stone_BaseColor", .07)
    moss = tex("T_SB_Moss_BaseColor", .18)
    at = nt.nodes.new("ShaderNodeVertexColor"); at.layer_name = "Col"
    sp = nt.nodes.new("ShaderNodeSeparateColor"); nt.links.new(at.outputs["Color"], sp.inputs[0])

    def mix(fac, a, b_, blend='MIX'):
        mx = nt.nodes.new("ShaderNodeMix"); mx.data_type = 'RGBA'; mx.blend_type = blend
        if isinstance(fac, float): mx.inputs[0].default_value = fac
        else: nt.links.new(fac, mx.inputs[0])
        nt.links.new(a, SK.sock(mx, "A_Color")); nt.links.new(b_, SK.sock(mx, "B_Color"))
        return SK.sock(mx, "Result_Color", True)
    c = mix(.35, meadow, meadow2, 'MULTIPLY')
    c = mix(.5, meadow, c)
    # forest floor: meadow toward mossy dark
    c = mix(sp.outputs["Blue"], c, moss)
    # steep = stone
    c = mix(sp.outputs["Green"], c, stone)
    # path
    c = mix(sp.outputs["Red"], c, dirt)
    nt.links.new(c, b.inputs["Base Color"])
    return SK.finish(m, nt, b.outputs[0])


def build_terrain(coll, half=150.0, step=1.0):
    n = int(2 * half / step)
    xs = [-half + i * step for i in range(n + 1)]
    V, F, U, C = [], [], [], []
    H = [[height(x, y) for x in xs] for y in xs]
    for j, y in enumerate(xs):
        for i, x in enumerate(xs):
            V.append(Vector((x, y, H[j][i])))
    for j in range(n):
        for i in range(n):
            a = j * (n + 1) + i
            F.append((a, a + 1, a + n + 2, a + n + 1))
            U.append(((0, 0), (1, 0), (1, 1), (0, 1)))
    log("terrain verts", len(V))
    cols = []
    for j, y in enumerate(xs):
        for i, x in enumerate(xs):
            i0, i1 = max(0, i - 1), min(n, i + 1); j0, j1 = max(0, j - 1), min(n, j + 1)
            gx = (H[j][i1] - H[j][i0]) / ((i1 - i0) * step); gy = (H[j1][i] - H[j0][i]) / ((j1 - j0) * step)
            slope = math.hypot(gx, gy)
            steep = sstep(.75, 1.25, slope + .15 * fbm2(x, y, .2, 4))
            pd = seg_dist(Vector((x, y)), [p.xy for p in PATH])
            cd = (Vector((x, y)) - CAMP.xy).length
            path = max(sstep(2.3, 1.0, pd + .6 * fbm2(x, y, .4, 5)), sstep(9, 5, cd + 1.5 * fbm2(x, y, .3, 6)) * .85)
            if BRIDGE_Y0 < y < BRIDGE_Y1: path = 0.0
            forest = sstep(.45, .7, forest_density(x, y))
            cols.append((path, steep, forest * .55, 1))
    ob = SK.mesh_obj("SB_Terrain", V, F, U, cols=cols, coll=coll)
    ob.data.materials.append(MAT["terrain"])
    return ob


# ------------------------------------------------------------------ zoning for scatter
def forest_density(x, y):
    d = .5 + .5 * fbm2(x, y, .025, 7) * 1.6
    p = Vector((x, y))
    d -= 1.2 * sstep(18, 6, seg_dist(p, [q.xy for q in PATH]))
    d -= 1.5 * sstep(30, 16, (p - CAMP.xy).length)
    d -= 1.0 * sstep(26, 12, (p - RUINS.xy).length)
    # the central meadow (camp -> gorge) stays open
    if -40 < x < 40 and -75 < y < 6: d -= .55 * (1 - sstep(25, 40, abs(x)))
    d += .35 * sstep(70, 110, math.hypot(x, y))
    return d


def in_gorge(x, y, pad=0.0):
    return gorge_depth(x, y) > .3 - pad or (x > FALL_X - 4 and abs(y - stream_y(x)) < 30 and x < FALL_X + 4)


def place(src, loc, rot=0.0, scale=1.0, coll=None, name=None, tilt=(0, 0)):
    o = bpy.data.objects.new(name or src.name + "_i", src.data)
    (coll or scene.collection).objects.link(o)
    o.location = loc; o.rotation_euler = (tilt[0], tilt[1], rot); o.scale = (scale,) * 3
    LAYOUT.append({"asset": src.name, "pos": [round(loc[0], 2), round(loc[1], 2), round(loc[2], 2)],
                   "rotZ": round(math.degrees(rot), 1), "scale": round(scale, 3)})
    return o


LAYOUT = []


def scatter(coll, K):
    rng = random.Random(42)
    half = 148
    # --- trees (spruce forest + a few oaks)
    n_try = 9000 if not QUICK else 2500
    trees = []
    for _ in range(n_try):
        x, y = rng.uniform(-half, half), rng.uniform(-half, half)
        if in_gorge(x, y): continue
        fd = forest_density(x, y)
        if rng.random() > fd: continue
        p = Vector((x, y))
        if any((p - q).length < 3.2 for q in trees[-60:]): continue
        trees.append(p)
        z = ground_z(x, y) - .2
        k = rng.choice(["Spruce_A", "Spruce_A", "Spruce_B", "Spruce_C"])
        place(K[k], (x, y, z), rng.uniform(0, 6.28), rng.uniform(.8, 1.25), coll)
    log("trees", len(trees))
    for (x, y, s) in ((-30, -40, 1.0), (28, -28, .9), (-22, 46, 1.05), (34, 58, .85), (-48, -5, .95), (20, -82, .8)):
        place(K["Oak_A"], (x, y, ground_z(x, y) - .2), rng.uniform(0, 6.28), s, coll)
    # Sleeping Oak: huge, on its hill
    big = place(K["Oak_A"], (OAK.x, OAK.y, ground_z(OAK.x, OAK.y) - 1), .6, 5.2, coll, "SleepingOak")
    # --- understorey
    def scatter_kind(kind, count, cond, smin, smax, zoff=0.0):
        n = 0
        for _ in range(count * 6):
            if n >= count: break
            x, y = rng.uniform(-half * .8, half * .8), rng.uniform(-half * .8, half * .8)
            if in_gorge(x, y) and kind not in ("Fern_A", "GlowShroom_A", "Rock_C"): continue
            if not cond(x, y): continue
            place(K[kind], (x, y, ground_z(x, y) + zoff), rng.uniform(0, 6.28), rng.uniform(smin, smax), coll)
            n += 1
        log(kind, n)
    near_forest = lambda x, y: .25 < forest_density(x, y) < .75 and seg_dist(Vector((x, y)), [q.xy for q in PATH]) > 2.5
    meadow = lambda x, y: forest_density(x, y) < .35 and seg_dist(Vector((x, y)), [q.xy for q in PATH]) > 2.2 and (Vector((x, y)) - CAMP.xy).length > 9
    near_gorge = lambda x, y: 9 < abs(y - stream_y(x)) < 16 and x < FALL_X
    near_ruins = lambda x, y: (Vector((x, y)) - RUINS.xy).length < 20
    flowers = lambda x, y: meadow(x, y) and fbm2(x, y, .06, 9) > -.12
    scatter_kind("Bush_A", 140, near_forest, .8, 1.5, -.1)
    scatter_kind("Bush_B", 160, lambda x, y: near_forest(x, y) or near_gorge(x, y), .8, 1.4, -.1)
    scatter_kind("Fern_A", 520, lambda x, y: near_forest(x, y) or near_gorge(x, y) or forest_density(x, y) > .6, .8, 1.6)
    scatter_kind("Bell_A", 700, flowers, .8, 1.3)
    scatter_kind("Daisy_A", 900, flowers, .8, 1.3)
    scatter_kind("Glow_A", 160, lambda x, y: near_gorge(x, y) or near_ruins(x, y) or (near_forest(x, y) and rng.random() < .3), .8, 1.2)
    scatter_kind("Amanita_A", 90, near_forest, .8, 1.6)
    scatter_kind("GlowShroom_A", 90, lambda x, y: near_ruins(x, y) or near_gorge(x, y) or forest_density(x, y) > .7, .8, 1.8)
    scatter_kind("Rock_C", 260, lambda x, y: True, .7, 1.8, -.1)
    scatter_kind("Rock_A", 90, lambda x, y: near_forest(x, y) or near_gorge(x, y), .7, 1.5, -.25)
    # gorge walls: big boulders hugging the slopes
    for i in range(140):
        x = rng.uniform(-140, FALL_X - 1)
        side = rng.choice((-1, 1))
        d = rng.uniform(4.5, 10.5)
        y = stream_y(x) + side * d
        if BRIDGE_Y0 - 1 < y < BRIDGE_Y1 + 1 and abs(x) < 3: continue
        z = ground_z(x, y)
        place(K["Rock_B"], (x, y, z - 1.2), rng.uniform(0, 6.28), rng.uniform(.8, 1.9), coll, tilt=(rng.uniform(-.3, .3), rng.uniform(-.3, .3)))
    # cliff face boulders at the waterfall
    for i in range(40):
        y = stream_y(FALL_X) + rng.uniform(-24, 24)
        if abs(y - stream_y(FALL_X)) < 3.5: continue
        z = rng.uniform(-10, 10)
        place(K["Rock_B"], (FALL_X + rng.uniform(-1.5, 1.5), y, z), rng.uniform(0, 6.28), rng.uniform(1.2, 2.4), coll)
    # --- grass: one merged mesh of clumps where the camera will look
    pos = []
    gr = 1 if not QUICK else 3
    for _ in range(int(110000 / gr)):
        x, y = rng.uniform(-75, 75), rng.uniform(-95, 95)
        if in_gorge(x, y): continue
        fd = forest_density(x, y)
        if fd > .75: continue
        pd = seg_dist(Vector((x, y)), [q.xy for q in PATH])
        if pd < 1.5 or (Vector((x, y)) - CAMP.xy).length < 7.5: continue
        if BRIDGE_Y0 < y < BRIDGE_Y1 and abs(x) < 4: continue
        pos.append((Vector((x, y, ground_z(x, y) - .04)), rng.uniform(.55, 1.05) * (1 - .3 * sstep(1.5, 3.5, -pd + 3.5))))
    SK.grass_clumps("SB_GrassField", pos, rng, coll)
    log("grass clumps", len(pos))
    return big


def set_pieces(coll, K):
    rng = random.Random(7)
    # camp
    cz = ground_z(CAMP.x, CAMP.y)
    place(K["Campfire_A"], (CAMP.x, CAMP.y, cz), 0, 1, coll)
    for i, a in enumerate((.3, 2.3, 4.3)):
        place(K["Bench_A"], (CAMP.x + math.cos(a) * 3.0, CAMP.y + math.sin(a) * 3.0, cz), a + math.pi / 2, 1, coll)
    place(K["Hut_A"], (CAMP.x - 12, CAMP.y + 6, cz), math.radians(-120), 1.15, coll)
    place(K["Hut_A"], (CAMP.x + 13, CAMP.y + 2, cz), math.radians(105), 1.0, coll)
    place(K["Table_A"], (CAMP.x - 5, CAMP.y + 6, cz), .4, 1, coll)
    place(K["Banner_A"], (CAMP.x + 4, CAMP.y + 7, cz), .5, 1, coll)
    place(K["Log_A"], (CAMP.x + 6.5, CAMP.y - 1, cz), 1.2, .8, coll)
    # lanterns along the path
    for i in range(len(PATH) - 1):
        a, b = PATH[i], PATH[i + 1]
        if BRIDGE_Y0 - 1 < (a.y + b.y) / 2 < BRIDGE_Y1 + 1 and abs(a.x) < 3: continue
        m = (a + b) / 2; d = (b - a).normalized(); side = Vector((-d.y, d.x))
        p = m + side * 2.0 * (1 if i % 2 else -1)
        place(K["Lantern_A"], (p.x, p.y, ground_z(p.x, p.y)), math.atan2(-side.y, -side.x) * 0 + rng.uniform(-.3, .3), 1, coll)
    # bridge across the gorge
    by = (BRIDGE_Y0 + BRIDGE_Y1) / 2
    bz = (ground_z(0, BRIDGE_Y0) + ground_z(0, BRIDGE_Y1)) / 2 + .2
    place(K["Bridge_A"], (0, by, bz), 0, 1, coll)
    for y in (BRIDGE_Y0 - 2.5, BRIDGE_Y1 + 2.5):
        place(K["Banner_A"], (2.4, y, ground_z(2.4, y)), 0, 1, coll)
    for x0 in (-12, -7.5, 7.5, 12):  # fences along the gorge edges near the bridge
        for y in (BRIDGE_Y0 - .5, BRIDGE_Y1 + .5):
            place(K["Fence_A"], (x0, y, ground_z(x0, y)), rng.uniform(-.06, .06), 1, coll)
    # ruins: steps + arch
    sy = 70.0
    place(K["Steps_A"], (5, sy, ground_z(5, sy) - .1), 0, 1.1, coll)
    place(K["Arch_A"], (RUINS.x, RUINS.y - 4, ground_z(RUINS.x, RUINS.y - 4) - .15), .05, 1.25, coll)
    for (dx, dy) in ((-6, 2), (7, 3), (-4, 9)):
        p = RUINS + Vector((dx, dy, 0)); p = p.xy
        place(K["Arch_A"], (p.x, p.y, ground_z(p.x, p.y) - 1.8), rng.uniform(0, 6), .7, coll)  # half-buried fragments
    place(K["Banner_A"], (RUINS.x + 4, RUINS.y - 8, ground_z(RUINS.x + 4, RUINS.y - 8)), -.4, 1.1, coll)


def water(coll):
    # stream ribbon along the gorge floor
    V, F, U = [], [], []
    xs = [x * 1.0 for x in range(-150, int(FALL_X) + 2)]
    for i, x in enumerate(xs):
        y = stream_y(x)
        zf = min(ground_z(x, y + dy) for dy in (-1.5, 0, 1.5)) + .35
        w = 3.6 + .6 * math.sin(x * .07)
        V += [Vector((x, y - w, zf)), Vector((x, y + w, zf))]
        if i:
            a = 2 * (i - 1); F.append((a, a + 2, a + 3, a + 1)); U.append(((0, 0), (1, 0), (1, 1), (0, 1)))
    st = SK.mesh_obj("SB_Stream", V, F, U, coll=coll); st.data.materials.append(MAT["water"])
    # upper stream on the cliff + the waterfall curtain
    ys = stream_y(FALL_X)
    ztop = ground_z(FALL_X + 3, ys) + .3
    zbot = min(ground_z(FALL_X - 2, ys + dy) for dy in (-1.5, 0, 1.5)) + .3
    V, F, U = [], [], []
    for j in range(13):
        t = j / 12
        x = FALL_X - .5 - 1.6 * t ** 2 + 0 * t
        z = ztop + (zbot - ztop) * t
        w = 2.3 + .8 * t
        V += [Vector((x, ys - w, z)), Vector((x, ys + w, z))]
        if j:
            a = 2 * (j - 1); F.append((a, a + 2, a + 3, a + 1)); U.append(((0, (j - 1) / 12), (0, j / 12), (1, j / 12), (1, (j - 1) / 12)))
    wf = SK.mesh_obj("SB_Waterfall", V, F, U, coll=coll); wf.data.materials.append(MAT["waterfall"])
    V, F, U = [], [], []
    for i, x in enumerate([FALL_X - .5 + k * 2.0 for k in range(50)]):
        V += [Vector((x, ys - 2.4, ztop)), Vector((x, ys + 2.4, ztop))]
        if i: a = 2 * (i - 1); F.append((a, a + 2, a + 3, a + 1)); U.append(((0, 0), (1, 0), (1, 1), (0, 1)))
    up = SK.mesh_obj("SB_StreamUpper", V, F, U, coll=coll); up.data.materials.append(MAT["water"])
    # foam / spray cards at the bottom
    V, F, U, N, C = [], [], [], [], []
    rng = random.Random(3)
    for k in range(10):
        a = rng.uniform(0, 3.14)
        VK.card(V, F, U, N, C, Vector((FALL_X - 2.5 + rng.uniform(-1, 1), ys + rng.uniform(-2.5, 2.5), zbot - .2)),
                Vector((math.cos(a), math.sin(a), 0)), Vector((0, 0, 1)), rng.uniform(3, 5), rng.uniform(2, 4), Vector((0, 0, 1)))
    sp = SK.mesh_obj("SB_Spray", V, F, U, normals=N, cols=C, coll=coll); sp.data.materials.append(MAT["waterfall"])
    return ztop, zbot


# ------------------------------------------------------------------ lights + world per mood
WORLD = {}


def build_world():
    w = bpy.data.worlds.new("W"); scene.world = w; w.use_nodes = True
    nt = w.node_tree; nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputWorld")
    tc = nt.nodes.new("ShaderNodeTexCoord"); sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(tc.outputs["Generated"], sep.inputs[0])
    cr = nt.nodes.new("ShaderNodeValToRGB"); nt.links.new(sep.outputs["Z"], cr.inputs[0])
    cr.color_ramp.elements.new(.15)
    # painted clouds: noise in the sky
    nz = nt.nodes.new("ShaderNodeTexNoise"); nz.inputs["Scale"].default_value = 3.0; nz.inputs["Detail"].default_value = 4
    mp = nt.nodes.new("ShaderNodeMapping"); mp.inputs["Scale"].default_value = (1, 1, 3.5)
    nt.links.new(tc.outputs["Generated"], mp.inputs[0]); nt.links.new(mp.outputs[0], nz.inputs[0])
    cm = nt.nodes.new("ShaderNodeMapRange"); cm.inputs["From Min"].default_value = .55; cm.inputs["From Max"].default_value = .7
    nt.links.new(nz.outputs["Fac"], cm.inputs["Value"])
    hz = nt.nodes.new("ShaderNodeMapRange"); hz.inputs["From Min"].default_value = .5; hz.inputs["From Max"].default_value = .62
    nt.links.new(sep.outputs["Z"], hz.inputs["Value"])
    cl = nt.nodes.new("ShaderNodeMath"); cl.operation = 'MULTIPLY'; nt.links.new(cm.outputs[0], cl.inputs[0]); nt.links.new(hz.outputs[0], cl.inputs[1])
    mx = nt.nodes.new("ShaderNodeMix"); mx.data_type = 'RGBA'
    nt.links.new(cl.outputs[0], mx.inputs[0]); nt.links.new(cr.outputs[0], SK.sock(mx, "A_Color"))
    bg_cam = nt.nodes.new("ShaderNodeBackground"); nt.links.new(SK.sock(mx, "Result_Color", True), bg_cam.inputs[0])
    bg_amb = nt.nodes.new("ShaderNodeBackground")
    lp = nt.nodes.new("ShaderNodeLightPath"); ms = nt.nodes.new("ShaderNodeMixShader")
    nt.links.new(lp.outputs["Is Camera Ray"], ms.inputs[0]); nt.links.new(bg_amb.outputs[0], ms.inputs[1]); nt.links.new(bg_cam.outputs[0], ms.inputs[2])
    nt.links.new(ms.outputs[0], out.inputs[0])
    ld = bpy.data.lights.new("Sun", 'SUN'); so = bpy.data.objects.new("Sun", ld); scene.collection.objects.link(so)
    WORLD.update(ramp=cr.color_ramp, cloud=SK.sock(mx, "B_Color"), amb=bg_amb, cam=bg_cam, sun=so)


MOODS = {
    "day": dict(sun_to=(-.78, -.25, .58), sun_col=(1, .88, .70), sun_e=5.5, angle=3,
                sky=[(0, (.96, .88, .74)), (.15, (.78, .84, .9)), (.5, (.30, .52, .88))], cloud=(1, .97, .92), amb=((.5, .64, .92), .75),
                ramp=dict(shadow=(.24, .34, .56), mid=(.46, .55, .68), lit=(1.75, 1.55, 1.15)), haze=((.76, .82, .9), .0028), night=False),
    "golden": dict(sun_to=(-.85, .25, .2), sun_col=(1, .62, .32), sun_e=5.0, angle=2,
                   sky=[(0, (1.0, .72, .45)), (.15, (.95, .7, .6)), (.5, (.36, .44, .78))], cloud=(1, .78, .6), amb=((.55, .5, .8), .6),
                   ramp=dict(shadow=(.28, .26, .52), mid=(.55, .45, .55), lit=(2.0, 1.35, .8)), haze=((.95, .76, .62), .0035), night=False),
    "night": dict(sun_to=(.35, .55, .75), sun_col=(.55, .65, 1.0), sun_e=.35, angle=1,
                  sky=[(0, (.10, .10, .22)), (.15, (.07, .07, .18)), (.5, (.02, .03, .09))], cloud=(.16, .14, .3), amb=((.18, .22, .45), .2),
                  ramp=dict(shadow=(.025, .035, .09), mid=(.05, .07, .15), lit=(.16, .2, .38)), haze=((.05, .06, .14), .0065), night=True),
}
LIGHTS = []


def set_mood(name):
    M = MOODS[name]
    r = WORLD["ramp"].elements
    for e, (pos, col) in zip(r, M["sky"]): e.position = pos; e.color = (*col, 1)
    WORLD["cloud"].default_value = (*M["cloud"], 1)
    WORLD["amb"].inputs[0].default_value = (*M["amb"][0], 1); WORLD["amb"].inputs[1].default_value = M["amb"][1]
    WORLD["cam"].inputs[1].default_value = 1.0 if not M["night"] else .6
    so = WORLD["sun"]; so.data.color = M["sun_col"]; so.data.energy = M["sun_e"]; so.data.angle = math.radians(M["angle"])
    so.rotation_euler = (-Vector(M["sun_to"])).to_track_quat('-Z', 'Y').to_euler()
    L = Vector(M["sun_to"]).normalized()
    for m in bpy.data.materials:
        if not m.node_tree: continue
        for n in m.node_tree.nodes:
            if n.label == "card_sun": n.inputs[1].default_value = tuple(L)
            elif n.label == "card_ramp":
                e = n.color_ramp.elements
                e[0].color = (*M["ramp"]["shadow"], 1); e[-1].color = (*M["ramp"]["lit"], 1); e[1].color = (*M["ramp"]["mid"], 1)
            elif n.label == "card_diffuse": n.inputs[0].default_value = .75 if M["night"] else .3
            elif n.label == "haze_col": n.inputs[0].default_value = (*M["haze"][0], 1)
            elif n.label == "haze_k": n.inputs[1].default_value = -M["haze"][1]
    # night glows
    k = 1.0 if not M["night"] else 1.0
    for nm, day, night in (("M_SB_Window", 1.5, 8.0), ("M_SB_LanternGlass", 3.0, 18.0)):
        mt = bpy.data.materials.get(nm)
        if mt:
            for n in mt.node_tree.nodes:
                if n.type == 'EMISSION': n.inputs[1].default_value = night if M["night"] else day
    for nm in ("M_SB_GlowFlower",):
        mt = bpy.data.materials.get(nm)
        for n in mt.node_tree.nodes:
            if n.type == 'MATH' and n.operation == 'MULTIPLY' and n.inputs[1].default_value in (1.2, 6.0):
                n.inputs[1].default_value = 6.0 if M["night"] else 1.2
    mt = bpy.data.materials.get("M_SB_GlowCap")
    for n in mt.node_tree.nodes:
        if n.type == 'EMISSION': n.inputs[1].default_value = 4.0 if M["night"] else .5
    for l in LIGHTS:
        l.data.energy = l["night_e"] if M["night"] else l["day_e"]


def point_light(name, loc, col, night_e, day_e=0.0, radius=.3):
    ld = bpy.data.lights.new(name, 'POINT'); ld.color = col; ld.shadow_soft_size = radius
    o = bpy.data.objects.new(name, ld); scene.collection.objects.link(o); o.location = loc
    o["night_e"] = night_e; o["day_e"] = day_e; LIGHTS.append(o)


def scene_lights():
    cz = ground_z(CAMP.x, CAMP.y)
    point_light("L_Fire", (CAMP.x, CAMP.y, cz + .7), (1, .55, .2), 900, 60, .5)
    for e in LAYOUT:
        if e["asset"] == "SB_LanternPost_A":
            s = e["scale"]; a = math.radians(e["rotZ"])
            off = Vector((.55 * math.cos(a), .55 * math.sin(a), 0)) * s
            point_light("L_Lantern", (e["pos"][0] + off.x, e["pos"][1] + off.y, e["pos"][2] + 1.9 * s), (1, .66, .3), 160, 0, .15)
        if e["asset"] == "SB_Hut_A":
            point_light("L_Hut", (e["pos"][0], e["pos"][1], e["pos"][2] + 1.5), (1, .6, .28), 220, 0, .8)
    # the Sleeping Oak's beacon: a soft glow
    oz = ground_z(OAK.x, OAK.y)
    point_light("L_Oak", (OAK.x, OAK.y, oz + 40), (1, .85, .5), 60000, 0, 10)


def camera(name, loc, look, lens=26):
    cd = bpy.data.cameras.new(name); cd.lens = lens; cd.clip_end = 3000
    co = bpy.data.objects.new(name, cd); scene.collection.objects.link(co)
    co.location = loc; co.rotation_euler = (Vector(look) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    return co


def eye(x, y, h=1.5): return (x, y, ground_z(x, y) + h)


# ------------------------------------------------------------------ Unity export
def export_unity(K, water_objs):
    """Heightmap (513^2 raw 16-bit) + masks + one FBX per kit asset + the water meshes.
    Unity mapping (Blender FBX -Z fwd / Y up, Unity negates X on import): Blender (x, y, z) -> Unity (-x, z, -y), rotY = -rotZ.
    Heightmap/masks are written in UNITY order: row j = Unity z, col i = Unity x, both from -150 to +150."""
    import struct
    import numpy as np
    from PIL import Image
    out = os.path.join(ROOT, "Assets", "World", "Stylized", "Map"); os.makedirs(out, exist_ok=True)
    N = 513; half = 150.0
    H = np.zeros((N, N)); M = np.zeros((N, N, 4))
    for j in range(N):
        uz = -half + j * 2 * half / (N - 1)
        for i in range(N):
            ux = -half + i * 2 * half / (N - 1)
            x, y = -ux, -uz
            H[j, i] = height(x, y)
    hmin, hmax = float(H.min()), float(H.max())
    raw = np.round((H - hmin) / (hmax - hmin) * 65535).astype("<u2")
    raw.tofile(os.path.join(out, "StartArea_Height_513.raw"))
    for j in range(N):
        uz = -half + j * 2 * half / (N - 1)
        for i in range(N):
            ux = -half + i * 2 * half / (N - 1)
            x, y = -ux, -uz
            gx = (H[j, min(N - 1, i + 1)] - H[j, max(0, i - 1)]) / (2 * 2 * half / (N - 1))
            gy = (H[min(N - 1, j + 1), i] - H[max(0, j - 1), i]) / (2 * 2 * half / (N - 1))
            steep = sstep(.75, 1.25, math.hypot(gx, gy) + .15 * fbm2(x, y, .2, 4))
            pd = seg_dist(Vector((x, y)), [p.xy for p in PATH]); cd = (Vector((x, y)) - CAMP.xy).length
            path = max(sstep(2.3, 1.0, pd + .6 * fbm2(x, y, .4, 5)), sstep(9, 5, cd + 1.5 * fbm2(x, y, .3, 6)) * .85)
            if BRIDGE_Y0 < y < BRIDGE_Y1: path = 0.0
            M[j, i] = (path, steep, sstep(.45, .7, forest_density(x, y)) * .55, 1)
    Image.fromarray((M * 255).astype(np.uint8), "RGBA").save(os.path.join(out, "StartArea_Masks_513.png"))
    models = os.path.join(ROOT, "Assets", "World", "Stylized", "Models"); os.makedirs(models, exist_ok=True)

    def fbx(obs, fname):
        bpy.context.view_layer.update()
        for o in bpy.context.view_layer.objects: o.select_set(o in obs)
        bpy.context.view_layer.objects.active = obs[0]
        bpy.ops.export_scene.fbx(filepath=os.path.join(models, fname), use_selection=True, apply_unit_scale=True,
                                 apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE',
                                 colors_type='SRGB', bake_space_transform=True, add_leaf_bones=False, path_mode='STRIP')
    for k, o in K.items():
        hid = (o.hide_render, o.hide_viewport); o.hide_viewport = False; o.hide_set(False)
        loc = o.location.copy(); o.location = (0, 0, 0)
        fbx([o], o.name + ".fbx")
        o.location = loc; o.hide_viewport = hid[1]
    fbx(water_objs, "SB_StartArea_Water.fbx")
    meta = {"heightmap": "StartArea_Height_513.raw", "masks": "StartArea_Masks_513.png", "resolution": N,
            "size_m": 2 * half, "height_min": hmin, "height_max": hmax,
            "mapping": "Unity pos = (-x, z, -y) of Blender; rotY = -rotZ; heightmap row = Unity z, col = Unity x (both -150..150)",
            "masks_channels": "R path dirt, G steep stone, B forest floor moss"}
    with open(os.path.join(out, "start_area_terrain.json"), "w") as f: json.dump(meta, f, indent=1)
    log("exported for Unity: heightmap, masks, %d models" % len(K))


# ------------------------------------------------------------------ main
def main():
    VK.setup_kit_mats()
    MAT["terrain"] = terrain_mat()
    SK.HAZE["on"] = True
    build_world()
    kit_coll = bpy.data.collections.new("Kit"); scene.collection.children.link(kit_coll)
    K = VK.build_kit(kit_coll)
    for o in kit_coll.objects: o.hide_render = True; o.hide_viewport = True
    world_coll = bpy.data.collections.new("World"); scene.collection.children.link(world_coll)
    log("kit built")
    mtn = SK.MAT.get("mtn")
    SK.build_mountains(world_coll, "mtn")
    for o in world_coll.objects:
        if o.name.startswith("SB_Mountains"): o.scale = (1.4, 1.3, 1.25); o.location.z = -30
    build_terrain(world_coll, 150, 1.0 if not QUICK else 2.0)
    log("terrain built")
    ztop, zbot = water(world_coll)
    water_objs = [o for o in world_coll.objects if o.name.startswith(("SB_Stream", "SB_Waterfall", "SB_Spray"))]
    set_pieces(world_coll, K)
    scatter(world_coll, K)
    scene_lights()
    log("scene built, objects:", len(scene.objects))
    os.makedirs(os.path.join(ROOT, "Assets", "World", "Stylized", "Map"), exist_ok=True)
    with open(os.path.join(ROOT, "Assets", "World", "Stylized", "Map", "start_area_layout.json"), "w") as f:
        json.dump({"note": "Biome 1 start area (storybook style). Metres, Blender Z-up: Unity = (-x, z, -y), rotY = -rotZ (see start_area_terrain.json). Origin = camp area origin; "
                           "place at the valley path start (valley_layout.json path[0]).",
                   "camp": list(CAMP), "ruins": list(RUINS), "sleeping_oak": list(OAK), "path": [list(p.xy) for p in PATH],
                   "bridge_y": [BRIDGE_Y0, BRIDGE_Y1], "waterfall_x": FALL_X, "instances": LAYOUT}, f)
    cams = {
        "camp": ("day", camera("cam_camp", eye(-3, -68, 1.5), eye(4, -30, 2.0), 24)),
        "bridge": ("golden", camera("cam_bridge", eye(0, BRIDGE_Y1 + 4.5, 2.3), (0, -40, ground_z(0, -40) - 3), 24)),
        "gorge": ("day", camera("cam_gorge", (-34, stream_y(-34) - 1.5, ground_z(-34, stream_y(-34)) + 1.6), (46, 20, ground_z(44, 20) + 4), 24)),
        "overview": ("day", camera("cam_overview", (-45, -150, 105), (8, 5, 0), 30)),
        "ruins": ("golden", camera("cam_ruins", eye(2, 52, 1.7), (14, 110, 25), 24)),
        "night": ("night", camera("cam_night", eye(9, -68, 1.5), eye(-4, -50, 1.4), 26)),
    }
    if "--export" in argv:
        export_unity(K, water_objs)
        if "--export-only" in argv: return
    if not QUICK:
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "ValleyStart_v1.blend"), compress=True)
        log("saved blend")
    for nm in SHOTS:
        mood, cam = cams[nm]
        set_mood(mood); scene.camera = cam
        if nm == "overview":
            for m in bpy.data.materials:
                if m.node_tree:
                    for n in m.node_tree.nodes:
                        if n.label == "haze_k": n.inputs[1].default_value = -.0011
        SK.render(os.path.join(SK.SHOTS, f"map_{nm}.png"), 1280 if not QUICK else 640, 720 if not QUICK else 360)
        log("rendered", nm)


if __name__ == "__main__":
    main()
