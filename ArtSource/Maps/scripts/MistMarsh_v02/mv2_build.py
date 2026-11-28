# MistMarsh v02: route map. Entry arch from the forest -> boardwalk over the ponds -> ruins -> terraces ->
# rope bridge over the misty chasm -> switchback climb -> exit gate to SkyIsle.
import route, mcfg, marsh, tod, props, camp, tree, forest, importlib
for m in (tree, props, camp, forest, marsh, tod, route, mcfg): importlib.reload(m)
from mathutils import Vector, noise
import random
sc = bpy.context.scene
assert sc.name == "MistMarsh", sc.name
for cn in ("MM_TERRAIN", "MM_RUINS", "MM_RIDGES", "MM_TREES", "MM_FLORA", "MM_PROPS", "MM_WATERFALLS", "MM_MARKERS", "MM_ROUTE"):
    nuke_coll(cn)
R = route.Route(mcfg.CFG)
XR, YR = mcfg.XR, mcfg.YR
H = R.H


def palette(r, x, y, z, n):
    p = Vector((x, y, 0))
    a = clamp(noise.noise(p * 0.09) * 0.7 + 0.5)
    b = clamp(noise.noise(p * 0.5) * 0.8 + 0.5)
    col = lerp((0.04, 0.09, 0.02), (0.12, 0.19, 0.035), a)
    col = lerp(col, (0.17, 0.18, 0.05), 0.25 * b)
    col = lerp(col, lerp((0.10, 0.10, 0.09), (0.2, 0.19, 0.17), b), smoothstep(0.75, 0.55, n.z))   # grey cliff rock
    col = lerp(col, (0.05, 0.04, 0.025), (1 - smoothstep(-0.05, 0.4, z)) * 0.9)                    # mud at waterline
    dp = r.path_dist(x, y)
    col = lerp(col, lerp((0.10, 0.065, 0.035), (0.18, 0.12, 0.065), b), (1 - smoothstep(0.9, 1.8, dp)) * 0.9)
    return col


TER = coll("MM_TERRAIN")
gnd = R.ground("MM_Ground", XR, YR, 0.8, TER, palette)
set_mat(gnd, bpy.data.materials["FC_M_Ground"])
bd, Hb = route.backdrop(R, "MM_Backdrop_noclimb", XR, YR, (-200, 200), (-190, 490), 3.2, TER, palette, wall_h=55)
set_mat(bd, bpy.data.materials["FC_M_Ground"])
wat = marsh.marsh_water("MM_Water", TER, size=(400, 690), center=(0, 150))
print("terrain ok")
# cliffs: deeply embedded boulders, never on the walk route
fk = list(bpy.data.collections["FC_KIT_ROCKS"].objects)
RK = coll("MM_RIDGES")
route.dress_cliffs(R, fk, RK, "MM_CliffRock_", XR, YR, step=2.3, min_slope=1.05, seed=4, keep_path=4.5, embed=0.62, maxn=2600)
# ---- route furniture: boardwalk where the route crosses water, bridge over the chasm
RT = coll("MM_ROUTE")
plank = bpy.data.objects.get("MM_SM_Plank") or props.plank_mesh("MM_SM_Plank", L=1.6, seed=3)
post = bpy.data.objects.get("MM_SM_BoardPost") or props.log_mesh("MM_SM_BoardPost", L=1.4, R=0.08, seed=4)
rr = random.Random(11)
for i in range(0, len(R.rpts), 1):
    if not R.board[i]:
        continue
    p = R.rpts[i]
    a_ = R.rpts[max(i - 1, 0)]; b_ = R.rpts[min(i + 1, len(R.rpts) - 1)]
    d = (b_ - a_); d.z = 0; d.normalize(); yaw = math.atan2(d.y, d.x)
    o = bpy.data.objects.new(f"MM_Board_{i:04d}", plank.data)
    o.location = (p.x, p.y, R.rz[i] - 0.04)
    o.rotation_euler = (rr.uniform(-.02, .02), rr.uniform(-.02, .02), yaw + math.pi / 2 + rr.uniform(-.05, .05))
    o.scale = (1.15, 1.6, 1.0)
    RT.objects.link(o)
    if i % 5 == 0:
        for s_ in (-1, 1):
            q = Vector((p.x, p.y, 0)) + Vector((-d.y, d.x, 0)) * 0.85 * s_
            o = bpy.data.objects.new(f"MM_BoardPost_{i}_{s_}_nocol", post.data)
            o.location = (q.x, q.y, min(H(q.x, q.y), 0) - 0.9)
            RT.objects.link(o)
bi = [i for i, b in enumerate(R.bridged) if b]
pa, pb = R.rpts[bi[0]], R.rpts[bi[-1]]
props.rope_bridge("MM_ChasmBridge", Vector((pa.x, pa.y, R.rz[bi[0]] + 0.05)), Vector((pb.x, pb.y, R.rz[bi[-1]] + 0.05)), sag=1.6, width=1.8, c=RT)
print("bridge", pa, pb, len(bi))
# mist filling the chasm
bpy.ops.mesh.primitive_cube_add(size=1)
mo = bpy.context.active_object
for cc in mo.users_collection: cc.objects.unlink(mo)
A = bpy.data.collections["MM_ATMOS"]
old = bpy.data.objects.get("MM_ChasmMist")
if old: bpy.data.objects.remove(old)
A.objects.link(mo); mo.name = "MM_ChasmMist"
mo.scale = (400, 20, 18); mo.location = (0, 256, -2)
mm = bpy.data.materials.get("M_MM_ChasmMist") or bpy.data.materials["M_MM_Mist"].copy()
mm.name = "M_MM_ChasmMist"
mm.node_tree.nodes["Principled Volume"].inputs["Density"].default_value = 0.06
set_mat(mo, mm); mo.visible_shadow = False
# waterfalls pouring into the chasm from the far rim
WF = coll("MM_WATERFALLS")
for i, x in enumerate((-34, 30)):
    y = 264
    for k in range(40):
        z0 = H(x, y + k * 0.25)
        if z0 > 8:
            top = Vector((x, y + k * 0.25, z0 + 0.05)); break
    else:
        continue
    camp.waterfall(f"MM_Waterfall_{i}", WF, top, (0, -1), width=3.0, drop=top.z + 1.0)
# ---- ruins along the route: arches the path walks through, pillars, a broken arch off-path
RU = coll("MM_RUINS")
if not bpy.data.collections.get("MM_KIT") or not [o for o in bpy.data.collections["MM_KIT"].objects if o.name.startswith("MM_SM_Block_")]:
    marsh.block_kit()
for j, frac in enumerate((0.33, 0.55)):
    i = int(frac * len(R.rpts))
    while R.board[i]: i += 3
    p = R.rpts[i]; d = (R.rpts[i + 2] - R.rpts[i - 2]); d.z = 0; d.normalize()
    marsh.ruin_arch(f"MM_Arch_Path{j}", RU, (p.x, p.y, R.rz[i] - 0.25), rot=math.atan2(d.y, d.x) - math.pi / 2, span=3.8, pier_h=2.9, seed=10 + j)
r = random.Random(4)
k = 0
for t in range(200):
    x, y = r.uniform(-45, 45), r.uniform(-20, 240)
    if R.path_dist(x, y) < 6 or H(x, y) < 0.3 or R.slope(x, y)[0] > 0.4: continue
    if k < 3:
        marsh.ruin_arch(f"MM_Arch_Broken{k}", RU, (x, y, H(x, y) - 0.25), rot=r.uniform(0, 3), span=4.0, pier_h=3.0, broken=0.45, seed=20 + k)
    else:
        marsh.ruin_pillar(f"MM_Pillar_{k}", RU, (x, y, H(x, y) - 0.2), h=r.uniform(1.4, 4.2), seed=k)
    k += 1
    if k >= 12: break
# ---- trees: willows by the water, a giant tree, pines on the terraces and the far rim
TR = coll("MM_TREES")
for i, (x, y) in enumerate([(-14, 22), (16, 98), (-20, 160)]):
    if H(x, y) < 0.3:
        x += 6
    marsh.willow(f"MM_Willow{i}_tree", (x, y), 41 + i, [gnd], TR)
gt, ge = tree.build_tree("MM_Tree_Giant", base=(12.0, -18.0), seed=31, ground_objs=[gnd], height=9.0, c=TR)
tree.build_canopy("MM_Tree_Giant_Canopy", ge, seed=32, c=TR)
pines = [bpy.data.objects[f"FC_SM_Pine_{i}"] for i in range(3)]
placed = []
for i in range(3000):
    x, y = r.uniform(*XR), r.uniform(120, 335)
    if R.path_dist(x, y) < 6 or H(x, y) < 0.5 or R.slope(x, y)[0] > 0.55: continue
    if any((Vector((x, y)) - q).length < 6.5 for q in placed): continue
    placed.append(Vector((x, y)))
    o = bpy.data.objects.new(f"MM_Pine_{len(placed):03d}", r.choice(pines).data)
    s = r.uniform(0.6, 1.1); o.location = (x, y, H(x, y) - 0.3); o.scale = (s, s, s); o.rotation_euler = (0, 0, r.uniform(0, 6))
    TR.objects.link(o)
    if len(placed) >= 150: break
k = 0
for i in range(4000):
    x, y = r.uniform(-170, 170), r.uniform(-150, 460)
    if XR[0] - 2 < x < XR[1] + 2 and YR[0] - 2 < y < YR[1] + 2: continue
    e = Hb(x + 1, y) - Hb(x - 1, y); f_ = Hb(x, y + 1) - Hb(x, y - 1)
    if math.sqrt(e * e + f_ * f_) / 2 > 0.9: continue
    o = bpy.data.objects.new(f"MM_BdPine_{k:04d}", r.choice(pines).data)
    s = r.uniform(0.8, 1.4); o.location = (x, y, Hb(x, y) - 0.4); o.scale = (s, s, s); o.rotation_euler = (0, 0, r.uniform(0, 6))
    TR.objects.link(o); k += 1
    if k > 600: break
print("pines", len(placed), "backdrop", k)
# ---- flora (knee-high at most, nothing on the route)
FL = coll("MM_FLORA")
def put(srcs, n, prefix, smin, smax, cond, seed, zf=None):
    q = random.Random(seed); c = 0
    for i in range(n):
        x, y = q.uniform(*XR), q.uniform(*YR)
        z = H(x, y)
        if not cond(x, y, z, q): continue
        o = bpy.data.objects.new(f"{prefix}{c:05d}", q.choice(srcs).data)
        s = q.uniform(smin, smax)
        o.location = (x, y, zf(z) if zf else z - 0.03); o.scale = (s, s, s); o.rotation_euler = (0, 0, q.uniform(0, 6.28))
        FL.objects.link(o); c += 1
    return c
dry = lambda x, y, z, q: z > 0.15 and R.path_dist(x, y) > 1.8 and R.slope(x, y)[0] < 0.7
shore = lambda x, y, z, q: -0.25 < z < 0.15 and R.path_dist(x, y) > 1.6
deep = lambda x, y, z, q: z < -0.12 and R.path_dist(x, y) > 1.3 and (noise.noise(Vector((x, y, 0)) * 0.35) * 0.5 + 0.5) > q.random() * 0.85
tufts = [o for o in bpy.data.objects if o.name.startswith("SM_Tuft_") and o.type == 'MESH']
flowers = [o for o in bpy.data.objects if o.name.startswith("SM_Flower_") and o.type == 'MESH']
bushes = [o for o in bpy.data.objects if o.name.startswith("SM_Bush_") and o.type == 'MESH']
ferns = [o for o in bpy.data.objects if o.name.startswith("FC_SM_Fern_") and o.type == 'MESH']
cats = [bpy.data.objects[f"MM_SM_Cattail_{i}"] for i in range(3)]
pads = [bpy.data.objects[f"MM_SM_LilyPad_{i}"] for i in range(3)]
lot = bpy.data.objects["MM_SM_Lotus"]
gb = [o for o in bpy.data.objects if o.name.startswith("MM_SM_GlowBlue_")]
gp = [o for o in bpy.data.objects if o.name.startswith("MM_SM_GlowPurple_")]
mossy = list(bpy.data.collections["KIT_ROCKS"].objects)
print("grass", put(tufts, 24000, "MM_g", 0.45, 0.8, lambda x, y, z, q: dry(x, y, z, q) and (noise.noise(Vector((x, y, 0)) * 0.12) * 0.5 + 0.5) > q.random() * 0.8, 1))
print("ferns", put(ferns, 2500, "MM_fern", 0.6, 1.1, dry, 2))
print("flowers", put(flowers, 1500, "MM_fl", 0.9, 1.4, dry, 3))
print("bushes", put(bushes, 220, "MM_bu", 0.6, 1.2, lambda x, y, z, q: dry(x, y, z, q) and R.path_dist(x, y) > 3, 4))
print("cattails", put(cats, 6000, "MM_cat", 0.7, 1.2, shore, 5))
print("lilies", put(pads + [lot], 9000, "MM_Lily", 0.8, 1.4, deep, 6, zf=lambda z: 0.005))
print("rocks", put(mossy, 160, "MM_rock", 0.3, 0.9, lambda x, y, z, q: z > -0.2 and R.path_dist(x, y) > 2.5, 8, zf=lambda z: z - 0.25))
print("glowB", put(gb, 2400, "MM_glowB", 0.8, 1.6, lambda x, y, z, q: dry(x, y, z, q) and q.random() < 0.15, 9))
print("glowP", put(gp, 1400, "MM_glowP", 0.8, 1.5, lambda x, y, z, q: dry(x, y, z, q) and q.random() < 0.12, 10))
# ---- lanterns along the route, fireflies, exit gate, markers
for j, i in enumerate(range(30, len(R.rpts) - 10, 50)):
    p = R.rpts[i]; d = (R.rpts[i + 2] - R.rpts[i]); d.z = 0; d.normalize()
    side = Vector((-d.y, d.x, 0)) * (1.7 if j % 2 else -1.7)
    x, y = p.x + side.x, p.y + side.y
    z = R.rz[i] if R.board[i] else H(x, y)
    marsh.tpost_lantern(f"MM_Lantern_{j}", RT, (x, y, max(z, 0.3) - 0.05), rot=math.atan2(side.y, side.x) + math.pi, seed=j)
ff = bpy.data.objects.get("MM_Fireflies")
if ff: bpy.data.objects.remove(ff)
marsh.H = H
f = marsh.fireflies("MM_Fireflies", RT, 900, (XR, (-40, 330)), (0.5, 3.0), seed=3)
MK = coll("MM_MARKERS")
def marker(name, loc, size=1.0):
    e = bpy.data.objects.new(name, None); e.location = loc; e.empty_display_size = size; e.empty_display_type = 'CUBE'
    MK.objects.link(e); return e
s0 = R.rpts[8]
marker("GD_Spawn", (s0.x, s0.y, R.rz[8] + 0.3))
i_in = 2; d0 = (R.rpts[i_in + 4] - R.rpts[i_in]); d0.z = 0; d0.normalize()
marsh.ruin_arch("MM_EntryArch", RT, (R.rpts[i_in].x, R.rpts[i_in].y, R.rz[i_in] - 0.25), rot=math.atan2(d0.y, d0.x) - math.pi / 2, span=3.6, pier_h=3.0, seed=7)
ie = len(R.rpts) - 6; e_ = R.rpts[ie]; de = (R.rpts[-1] - R.rpts[-12]); de.z = 0; de.normalize()
yaw = math.atan2(de.y, de.x) - math.pi / 2
marsh.ruin_arch("MM_ExitArch", RT, (e_.x, e_.y, R.rz[ie] - 0.25), rot=yaw, span=3.6, pier_h=3.2, seed=8)
marker("GD_Exit_SkyIsle", (e_.x, e_.y, R.rz[ie] + 1.5), 1.5)
glow = bpy.data.materials.get("M_ExitGlow") or mat("M_ExitGlow", (0.6, 0.9, 1.0), rough=0.5, emit=(0.55, 0.85, 1.0), emit_str=4.0)
bpy.ops.mesh.primitive_plane_add(size=1)
pv = bpy.context.active_object
for cc in pv.users_collection: cc.objects.unlink(pv)
RT.objects.link(pv); pv.name = "MM_ExitGlow_portal"
pv.scale = (3.4, 4.6, 1); pv.rotation_euler = (math.pi / 2, 0, yaw); pv.location = (e_.x, e_.y, R.rz[ie] + 2.1)
set_mat(pv, glow); pv.visible_shadow = False
for e in bpy.data.collections["MM_SKYGOAL"].objects:
    e.location = (30, 720, 230); e.scale = (2.8, 2.8, 2.8)
bad = route.walk_check(R)
# ---- cameras + renders
CC = bpy.data.collections["MM_CAMERAS"]
def cam(name, loc, tgt, lens):
    c = bpy.data.objects.get(name) or new_obj(name, bpy.data.cameras.new(name), CC)
    c.data.clip_end = 3000
    return cam_look(loc, tgt, lens=lens, name=name)
i1 = 60
cam("MM_Cam_Path", (R.rpts[i1].x, R.rpts[i1].y, R.rz[i1] + 1.5), (R.rpts[i1 + 40].x, R.rpts[i1 + 40].y, R.rz[i1 + 40] + 1.2), 22)
cam("MM_Cam_Overview", (-100, -70, 110), (0, 150, 5), 24)
ib = bi[0] - 30
cam("MM_Cam_Bridge", (R.rpts[ib].x + 4, R.rpts[ib].y, R.rz[ib] + 3.0), (pb.x, pb.y, R.rz[bi[-1]] + 1.0), 22)
for nm, fn, n in (("MM_Cam_Overview", "v2_overview", 0.0), ("MM_Cam_Path", "v2_path_day", 0.0), ("MM_Cam_Path", "v2_path_night", 1.0), ("MM_Cam_Bridge", "v2_bridge_night", 1.0)):
    sc.camera = bpy.data.objects[nm]
    tod.apply(sc, n)
    print(render(fn + ".png", pct=50, samples=24))
tod.apply(sc, 0.0)
sc.camera = bpy.data.objects["MM_Cam_Path"]
