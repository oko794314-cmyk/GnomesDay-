# ForestCamp v02: big route map. Camp -> forest trail -> stream bridge -> terraces (gorge ramps) -> exit arch to MistMarsh.
import route, campkit, camp, props, tree, flora, forest, marsh, importlib
for m in (tree, props, camp, forest, campkit, flora, marsh, route): importlib.reload(m)
from mathutils import Vector, noise
import random
sc = bpy.context.scene
assert sc.name == "ForestCamp", sc.name
for cn in ("FC_TERRAIN", "FC_TERRACES", "FC_CAMP", "FC_TREES", "FC_FLORA", "FC_WATER", "FC_ROUTE", "FC_MARKERS", "MM_KIT"):
    nuke_coll(cn)
CFG = dict(seed=5,
           terraces=[(75, 7, 10), (150, 9, 12), (215, 10, 10), (270, 8, 8)],
           side_x=50, side_h=30, base_noise=1.1, corridor=2.8,
           route=[(0, -6), (1, 6), (3, 20), (-4, 38), (-10, 58), (-8, 80), (-6, 100), (10, 118), (27, 131), (42, 150),
                  (36, 172), (16, 188), (-8, 204), (-14, 224), (-4, 244), (12, 260), (14, 280), (4, 298), (0, 316)],
           stream=[(34, 340), (36, 290), (30, 250), (36, 205), (30, 165), (26, 131), (12, 100), (8, 62), (16, 28), (22, -5), (26, -45)])
R = route.Route(CFG)
XR, YR = (-72, 72), (-45, 335)


def palette(r, x, y, z, n):
    p = Vector((x, y, 0))
    a = clamp(noise.noise(p * 0.08) * 0.7 + 0.5)
    b = clamp(noise.noise(p * 0.45) * 0.8 + 0.5)
    col = lerp((0.05, 0.11, 0.015), (0.15, 0.23, 0.03), a)
    col = lerp(col, (0.23, 0.21, 0.05), 0.25 * b)
    steep = smoothstep(0.75, 0.55, n.z)
    col = lerp(col, lerp((0.12, 0.09, 0.07), (0.24, 0.18, 0.14), b), steep)            # bare sandstone on cliffs
    ds = r.stream_dist(x, y)
    col = lerp(col, (0.06, 0.045, 0.03), (1 - smoothstep(1.5, 3.5, ds)) * 0.85)
    dp = r.path_dist(x, y)
    camp_k = 1 - smoothstep(4.0, 7.0, (Vector((x, y)) - Vector((0, 0))).length)
    dirt = max(1 - smoothstep(1.0, 2.0, dp), camp_k)
    col = lerp(col, lerp((0.12, 0.075, 0.04), (0.21, 0.14, 0.075), b), dirt * 0.9)
    return col


TER = coll("FC_TERRAIN")
gnd = R.ground("FC_Ground", XR, YR, 0.8, TER, palette)
set_mat(gnd, bpy.data.materials["FC_M_Ground"])
w = R.water_ribbon("FC_Stream_water", TER, width=3.2)
set_mat(w, bpy.data.materials["FC_M_Stream"])
print("terrain ok", len(gnd.data.vertices))
# cliffs dressed with deeply embedded boulders, kept off the walk route
fk = list(bpy.data.collections["FC_KIT_ROCKS"].objects)
RK = coll("FC_TERRACES")
route.dress_cliffs(R, fk, RK, "FC_CliffRock_", XR, YR, step=2.3, min_slope=1.05, seed=3, keep_path=4.5, embed=0.62, maxn=2600)
# ---- bridge where the route crosses the stream
RT = coll("FC_ROUTE")
best = min(range(len(R.rpts)), key=lambda i: R.stream_dist(R.rpts[i].x, R.rpts[i].y))
pc = R.rpts[best]
a_ = R.rpts[max(best - 9, 0)]; b_ = R.rpts[min(best + 9, len(R.rpts) - 1)]
za, zb = R.rz[max(best - 9, 0)], R.rz[min(best + 9, len(R.rpts) - 1)]
props.rope_bridge("FC_StreamBridge", Vector((a_.x, a_.y, za + 0.05)), Vector((b_.x, b_.y, zb + 0.05)), sag=0.35, width=1.8, c=RT)
print("bridge at", pc)
# ---- camp at the start
C = coll("FC_CAMP")
H = R.H
campkit.leaf_mesh()
stump = campkit.stump_mesh(); stump_s = campkit.stump_mesh("FC_SM_StumpSmall", R=0.38, Hh=0.45, seed=3)
barrel = campkit.barrel_mesh(); crate = campkit.crate_mesh(); mug = campkit.mug_mesh()
fpebs = fk[:4]
camp.campfire("FC_Campfire", C, (0.5, 0.5, H(0.5, 0.5) - 0.05), fpebs)
for o in bpy.data.objects["FC_Campfire"].children:
    if o.name.startswith("FC_Campfire_st"):
        o.scale = (0.11, 0.1, 0.12)
        o.name = o.name + "_nocol"
campkit.cook_tripod("FC_CookTripod", C, (0.5, 0.5, H(0.5, 0.5)), rot=0.3)
campkit.leaf_tent("FC_Tent_A", C, (-5.0, 0.8, H(-5.0, 0.8) - 0.05), rot=-0.05, seed=1)
campkit.leaf_tent("FC_Tent_B", C, (-3.0, -5.2, H(-3.0, -5.2) - 0.05), rot=math.radians(60), seed=2, L=2.4, W=2.3, H=1.9)
campkit.backpack("FC_Backpack", C, (-2.0, -2.2, H(-2.0, -2.2) - 0.02), rot=0.7)
for i, (x, y, s) in enumerate([(3.4, -1.8, stump), (-1.6, -3.6, stump_s), (3.6, 2.6, stump), (-7.0, -1.8, stump_s)]):
    campkit.inst(s, f"FC_StumpSeat_{i}", C, loc=(x, y, H(x, y) - 0.05), rot=(0, 0, i * 1.7))
campkit.inst(mug, "FC_Mug_nocol", C, loc=(3.4, -1.8, H(3.4, -1.8) + 0.56))
campkit.inst(barrel, "FC_Barrel", C, loc=(-6.8, 0.6, H(-6.8, 0.6) - 0.05))
campkit.inst(crate, "FC_Crate", C, loc=(-7.0, -0.6, H(-7.0, -0.6) - 0.05), rot=(0, 0, 0.4))
campkit.acorn_banner("FC_Banner", C, (-6.4, 3.6, H(-6.4, 3.6)), rot=math.radians(-20))
ax, ay = 5.2, -3.6
campkit.acorn("FC_Acorn", C, (ax, ay, H(ax, ay) + 0.32), rot=(0.5, 0.25, 0.8), size=1.0)
# ---- trees
TR = coll("FC_TREES")
gt, ge = tree.build_tree("FC_Tree_Giant", base=(-15.0, -6.0), seed=11, ground_objs=[gnd], height=11.0, c=TR)
tree.build_canopy("FC_Tree_Giant_Canopy", ge, seed=12, c=TR)
at, ae = tree.build_tree("FC_Tree_Autumn", base=(-14.0, 22.0), seed=21, ground_objs=[gnd], height=7.0, c=TR)
ac = tree.build_canopy("FC_Tree_Autumn_Canopy", ae, seed=22, c=TR)
flora.autumn_recolor(ac, 3)
pines = [bpy.data.objects[f"FC_SM_Pine_{i}"] for i in range(3)]
r = random.Random(7)
placed = []
for i in range(1400):
    x, y = r.uniform(XR[0] + 4, XR[1] - 4), r.uniform(YR[0] + 4, YR[1] - 4)
    if R.path_dist(x, y) < 6.5 or R.stream_dist(x, y) < 4.5 or Vector((x, y)).length < 14:
        continue
    s_, n_ = R.slope(x, y)
    if s_ > 0.6 or any((Vector((x, y)) - q).length < 6.5 for q in placed):
        continue
    placed.append(Vector((x, y)))
    o = bpy.data.objects.new(f"FC_Pine_{len(placed):03d}", r.choice(pines).data)
    sc_ = r.uniform(0.65, 1.2)
    o.location = (x, y, H(x, y) - 0.3); o.scale = (sc_, sc_, sc_ * r.uniform(0.9, 1.15)); o.rotation_euler = (0, 0, r.uniform(0, 6.28))
    TR.objects.link(o)
    if len(placed) >= 260:
        break
print("pines", len(placed))
# ---- ground cover: low grass (knee height), ferns, flowers, bushes, mushrooms, lanterns
FL = coll("FC_FLORA")
tufts = [o for o in bpy.data.objects if o.name.startswith("SM_Tuft_") and o.type == 'MESH']
flowers = [o for o in bpy.data.objects if o.name.startswith("SM_Flower_") and o.type == 'MESH']
bushes = [o for o in bpy.data.objects if o.name.startswith("SM_Bush_") and o.type == 'MESH']
ferns = [o for o in bpy.data.objects if o.name.startswith("FC_SM_Fern_") and o.type == 'MESH']
def put(srcs, n, prefix, smin, smax, cond, seed, sink=0.03, area=(XR, YR)):
    rr = random.Random(seed); k = 0
    for i in range(n):
        x, y = rr.uniform(*area[0]), rr.uniform(*area[1])
        if not cond(x, y, rr): continue
        o = bpy.data.objects.new(f"{prefix}{k:05d}", rr.choice(srcs).data)
        s = rr.uniform(smin, smax)
        o.location = (x, y, H(x, y) - sink); o.scale = (s, s, s); o.rotation_euler = (0, 0, rr.uniform(0, 6.28))
        FL.objects.link(o); k += 1
    return k
def meadow(x, y, rr, pd=1.8):
    if R.path_dist(x, y) < pd or R.stream_dist(x, y) < 2.2 or Vector((x, y)).length < 6: return False
    s_, n_ = R.slope(x, y)
    return s_ < 0.7 and (noise.noise(Vector((x, y, 0)) * 0.12) * 0.5 + 0.5) > rr.random() * 0.75
print("grass", put(tufts, 26000, "FC_g", 0.45, 0.8, meadow, 1))
print("ferns", put(ferns, 2200, "FC_fern", 0.6, 1.1, lambda x, y, rr: meadow(x, y, rr, 2.5), 2))
print("flowers", put(flowers, 2500, "FC_fl", 0.9, 1.4, meadow, 3))
print("bushes", put(bushes, 260, "FC_bu", 0.7, 1.3, lambda x, y, rr: meadow(x, y, rr, 3.5), 4, sink=0.15))
MU = coll("FC_FLORA")
rr = random.Random(5)
k = 0
for i in range(400):
    x, y = rr.uniform(*XR), rr.uniform(*YR)
    if not meadow(x, y, rr, 3.0): continue
    s = rr.uniform(0.6, 1.5)
    for p in props.mushroom(f"FC_Mush_{k}", MU, h=1.6 * s, capR=1.25 * s, seed=k, cap_col=(0.5, 0.07, 0.05)):
        p.location = (x, y, H(x, y) - 0.05); p.rotation_euler = (0, 0, rr.uniform(0, 6))
    k += 1
    if k >= 26: break
# lanterns every ~28 m along the route
LN = coll("FC_ROUTE")
step_i = int(28 / 0.5)
for j, i in enumerate(range(20, len(R.rpts) - 10, step_i)):
    p = R.rpts[i]; q = R.rpts[i + 2]
    d = (q - p); d.z = 0; d.normalize(); side = Vector((-d.y, d.x, 0)) * (2.2 if j % 2 else -2.2)
    x, y = p.x + side.x, p.y + side.y
    props.lantern(f"FC_Lantern_{j}", LN, (x, y, H(x, y) - 0.05), rot=math.atan2(-side.y, -side.x), seed=j)
# ---- exit arch to the marsh + markers
marsh.block_kit()
end = R.rpts[-12]
endz = R.rz[-12]
d = (R.rpts[-1] - R.rpts[-20]); d.z = 0; d.normalize()
yaw = math.atan2(d.y, d.x) - math.pi / 2
marsh.ruin_arch("FC_ExitArch", RT, (end.x, end.y, endz - 0.25), rot=yaw, span=3.6, pier_h=3.0, seed=4)
MK = coll("FC_MARKERS")
def marker(name, loc, size=1.0):
    e = bpy.data.objects.new(name, None); e.location = loc; e.empty_display_size = size; e.empty_display_type = 'CUBE'
    MK.objects.link(e); return e
marker("GD_Spawn", (1.5, -7.5, H(1.5, -7.5) + 0.3))
marker("GD_Exit_MistMarsh", (end.x, end.y, endz + 1.5), 1.5)
glow = bpy.data.materials.get("M_ExitGlow") or mat("M_ExitGlow", (0.6, 0.9, 1.0), rough=0.5, emit=(0.55, 0.85, 1.0), emit_str=4.0)
bpy.ops.mesh.primitive_plane_add(size=1)
pv = bpy.context.active_object
for cc in pv.users_collection: cc.objects.unlink(pv)
RT.objects.link(pv); pv.name = "FC_ExitGlow_portal"
pv.scale = (3.4, 4.6, 1); pv.rotation_euler = (math.pi / 2, 0, yaw); pv.location = (end.x, end.y, endz + 2.0)
set_mat(pv, glow); pv.visible_shadow = False
# sky goal: above the exit, far
for e in bpy.data.collections["FC_SKYGOAL"].objects:
    e.location = (-40, 760, 230); e.scale = (2.8, 2.8, 2.8)
# ---- small clutter must not block: tag as no-collision
for o in list(sc.objects):
    n = o.name
    if any(t in n for t in ("_rail", "_hang", "_under", "_guy", "_chain", "_hook", "FC_Mug", "_flame", "_Knob", "_stake")) and not n.endswith("_nocol"):
        o.name = n + "_nocol"
bad = route.walk_check(R)
CC = bpy.data.collections["FC_CAMERAS"]
def cam(name, loc, tgt, lens):
    c = bpy.data.objects.get(name) or new_obj(name, bpy.data.cameras.new(name), CC)
    c.data.clip_end = 3000
    return cam_look(loc, tgt, lens=lens, name=name)
cam("FC_Cam_Camp", (14, -14, 6 + H(14, -14)), (-4, 6, 1 + H(-4, 6)), 24)
cam("FC_Cam_Overview", (-95, -60, 120), (0, 150, 10), 24)
cam("FC_Cam_Route", (R.rpts[150].x, R.rpts[150].y, R.rz[150] + 1.5), (R.rpts[190].x, R.rpts[190].y, R.rz[190] + 1.2), 22)
for nm, fn in (("FC_Cam_Overview", "v2_overview"), ("FC_Cam_Camp", "v2_camp"), ("FC_Cam_Route", "v2_route")):
    sc.camera = bpy.data.objects[nm]
    print(render(fn + ".png", pct=50, samples=24))
sc.camera = bpy.data.objects["FC_Cam_Camp"]
import json
json.dump(dict(route=[[p.x, p.y, z] for p, z in zip(R.rpts[::4], R.rz[::4])], problems=[list(map(str, b)) for b in bad]),
          open(h.ROOT + "/route_check.json", "w"), indent=1)
