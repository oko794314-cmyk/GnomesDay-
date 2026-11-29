import marsh, tod, forest, tree, props, camp, flora, rocks, isle2, scatter, importlib
for m in (rocks, isle2, tree, props, camp, forest, flora, scatter, marsh, tod): importlib.reload(m)
from mathutils import Vector, Matrix
import random
sc = bpy.context.scene
H = marsh.H
forest.H = marsh.H          # plateau() uses it to cull buried boulders
tod.setup(sc)
for cn in ("MM_TERRAIN", "MM_KIT", "MM_RUINS", "MM_RIDGES", "MM_TREES", "MM_FLORA", "MM_PROPS", "MM_WATERFALLS", "MM_KIT_PROPS"):
    nuke_coll(cn)
TER = coll("MM_TERRAIN")
gnd = marsh.terrain()
marsh.marsh_water()
# ---- kit
blocks = marsh.block_kit()
cats = [marsh.cattail_clump(f"MM_SM_Cattail_{i}", seed=i) for i in range(3)]
pads = [marsh.lily_pad(f"MM_SM_LilyPad_{i}", seed=i, R=r_) for i, r_ in enumerate((0.4, 0.55, 0.32))]
lot = marsh.lotus("MM_SM_Lotus")
gblue = [marsh.glow_mushroom(f"MM_SM_GlowBlue_{i}", seed=i, col=(0.1, 0.55, 1.0)) for i in range(2)]
gpurp = [marsh.glow_mushroom(f"MM_SM_GlowPurple_{i}", seed=5 + i, col=(0.55, 0.2, 1.0), h=0.6, capR=0.32, n=2) for i in range(2)]
fung = marsh.shelf_fungus("MM_SM_ShelfFungus")
print("kit ok")
# ---- cliffs behind, waterfalls, misty rope bridge
RID = coll("MM_RIDGES")
fk = list(bpy.data.collections["FC_KIT_ROCKS"].objects)
ridges = [("MM_Ridge_A", (-24, 56), (-44, 52), (-6, 60), 9, 71, 7, 11, 8),
          ("MM_Ridge_B", (30, 54), (14, 56), (48, 50), 11, 72, 7, 11, 8),
          ("MM_Ridge_C", (0, 86), (-45, 80), (45, 88), 20, 73, 10, 15, 14)]
for nm, ctr, a, b, hh, sd, rmin, rmax, back in ridges:
    lob = forest.ridge_lobes((a[0] - ctr[0], a[1] - ctr[1]), (b[0] - ctr[0], b[1] - ctr[1]), sd, rmin, rmax, back)
    forest.plateau(nm, (ctr[0], ctr[1], H(*ctr) + hh), 10.0, hh, sd, fk, lobes=lob, count=700, c=RID)
print("ridges ok")
dg = bpy.context.evaluated_depsgraph_get()
def top_at(x, y):
    hit = sc.ray_cast(dg, Vector((x, y, 120)), Vector((0, 0, -1)))
    return hit[1] if hit[0] else None
def edge_from(x, y, dx, dy, name_has="Turf"):
    """walk from a point on a ridge top toward (dx,dy) until we fall off the turf"""
    last = None
    for i in range(120):
        p = Vector((x + dx * i * 0.3, y + dy * i * 0.3))
        hit = sc.ray_cast(dg, Vector((p.x, p.y, 120)), Vector((0, 0, -1)))
        if not hit[0] or name_has not in hit[4].name:
            break
        last = hit[1]
    return last
WF = coll("MM_WATERFALLS")
for i, (x, y) in enumerate([(-20, 58), (26, 56)]):
    e = edge_from(x, y, 0, -1)
    if e:
        camp.waterfall(f"MM_Waterfall_{i}", WF, e + Vector((0, 0.6, 0.05)), (0, -1), width=2.6, drop=e.z - H(e.x, e.y - 3) + 0.3)
a_ = edge_from(-10, 58, 1, 0)
b_ = edge_from(16, 55, -1, 0)
print("bridge ends", a_, b_)
if a_ and b_:
    props.rope_bridge("MM_MistBridge", a_ - Vector((0.8, 0, 0)), b_ + Vector((0.8, 0, 0)), sag=2.0, width=1.6, c=coll("MM_PROPS"))
# ---- ruins
RU = coll("MM_RUINS")
marsh.ruin_arch("MM_Arch_Main", RU, (6.2, 23.0, H(6.2, 23.0) - 0.25), rot=math.radians(8), span=3.6, pier_h=2.8, seed=1)
marsh.ruin_arch("MM_Arch_Broken", RU, (-15, 38, H(-15, 38) - 0.25), rot=math.radians(25), span=4.2, pier_h=3.2, broken=0.45, seed=2)
marsh.ruin_arch("MM_Arch_Far", RU, (12, 44, H(12, 44) - 0.25), rot=math.radians(-15), span=3.0, pier_h=2.4, broken=0.2, seed=3)
for i, (x, y, hh) in enumerate([(12.5, 17, 3.6), (-4, 46, 2.3), (19, 36, 4.2), (-2.5, 15, 1.4)]):
    marsh.ruin_pillar(f"MM_Pillar_{i}", RU, (x, y, H(x, y) - 0.2), h=hh, seed=i)
# ---- trees
TR = coll("MM_TREES")
marsh.willow("MM_Willow", (-12.0, 24.0), 41, [gnd], TR)
gt, ge = tree.build_tree("MM_Tree_Giant", base=(15.0, -5.0), seed=31, ground_objs=[gnd], height=9.0, c=TR)
tree.build_canopy("MM_Tree_Giant_Canopy", ge, seed=32, c=TR)
r = random.Random(3)
bvh_tr = tree.ground_fn([gt])
for k in range(7):          # shelf fungi climbing the giant trunk
    a = r.uniform(-1.2, 1.2) + math.pi
    z = 1.0 + k * 0.6
    best = None
    for rr in (4.0, 3.5, 3.0, 2.6, 2.2, 1.9, 1.6):
        p = Vector((15.0 + math.cos(a) * rr, -5.0 + math.sin(a) * rr, 0))
        hit = sc.ray_cast(bpy.context.evaluated_depsgraph_get(), Vector((p.x, p.y, z + H(15, -5))), Vector((-math.cos(a), -math.sin(a), 0)))
        if hit[0] and hit[4].name == "MM_Tree_Giant":
            best = hit[1]; break
    if best:
        o = bpy.data.objects.new(f"MM_Fungus_{k}", fung.data)
        o.location = best
        o.rotation_euler = (0, 0, a - math.pi / 2)
        s = r.uniform(0.7, 1.3); o.scale = (s, s, s)
        TR.objects.link(o)
pines = [bpy.data.objects[f"FC_SM_Pine_{i}"] for i in range(3)]
placed = []
for i in range(120):
    x, y = r.uniform(-60, 60), r.uniform(40, 100)
    p = top_at(x, y)
    if not p or p.z < 4 or any((Vector((x, y)) - q).length < 7 for q in placed):
        continue
    placed.append(Vector((x, y)))
    o = bpy.data.objects.new(f"MM_Pine_{len(placed):03d}", r.choice(pines).data)
    s = r.uniform(0.6, 1.1)
    o.location = (x, y, p.z - 0.3); o.scale = (s, s, s); o.rotation_euler = (0, 0, r.uniform(0, 6))
    TR.objects.link(o)
print("pines on ridges", len(placed))
# ---- flora
FL = coll("MM_FLORA")
def put(srcs, n, prefix, smin, smax, cond, seed, sink=0.02, area=((-40, 40), (-20, 48))):
    rr = random.Random(seed); k = 0
    for i in range(n):
        x, y = rr.uniform(*area[0]), rr.uniform(*area[1])
        z = H(x, y)
        if not cond(x, y, z, rr): continue
        o = bpy.data.objects.new(f"{prefix}{k:04d}", rr.choice(srcs).data)
        s = rr.uniform(smin, smax)
        o.location = (x, y, max(z, marsh.WATER_Z) - sink if "Lily" in prefix or "Lotus" in prefix else z - sink)
        o.scale = (s, s, s); o.rotation_euler = (0, 0, rr.uniform(0, 6.28))
        FL.objects.link(o); k += 1
    return k
dry = lambda x, y, z, rr: z > 0.12 and marsh.pdist(x, y, marsh.PATH) > 1.1
shore = lambda x, y, z, rr: -0.25 < z < 0.12 and marsh.pdist(x, y, marsh.PATH) > 1.2
deep = lambda x, y, z, rr: z < -0.3 and (noise.noise(Vector((x, y, 0)) * 0.3) * 0.5 + 0.5) > rr.random() * 0.9
tufts = [o for o in bpy.data.objects if o.name.startswith(("SM_Tuft_", "SM_TuftTall_")) and o.type == 'MESH']
flowers = [o for o in bpy.data.objects if o.name.startswith("SM_Flower_") and o.type == 'MESH']
bushes = [o for o in bpy.data.objects if o.name.startswith("SM_Bush_") and o.type == 'MESH']
ferns = [o for o in bpy.data.objects if o.name.startswith("FC_SM_Fern_") and o.type == 'MESH']
mossy = list(bpy.data.collections["KIT_ROCKS"].objects)
print("grass", put(tufts, 9000, "MM_g", 0.8, 1.5, lambda x, y, z, rr: dry(x, y, z, rr) and (noise.noise(Vector((x, y, 0)) * 0.15) * 0.5 + 0.5) > rr.random() * 0.8, 1))
print("ferns", put(ferns, 700, "MM_fern", 0.7, 1.4, dry, 2))
print("flowers", put(flowers, 500, "MM_fl", 1.0, 1.5, dry, 3))
print("bushes", put(bushes, 60, "MM_bu", 0.7, 1.3, lambda x, y, z, rr: dry(x, y, z, rr) and marsh.pdist(x, y, marsh.PATH) > 3, 4, sink=0.15))
print("cattails", put(cats, 900, "MM_cat", 0.8, 1.3, shore, 5, sink=0.1))
print("lilies", put(pads, 700, "MM_Lily", 0.8, 1.4, deep, 6, sink=-0.01))
print("lotus", put([lot], 90, "MM_Lotus", 0.9, 1.4, deep, 7, sink=-0.03))
print("mossy rocks", put(mossy, 70, "MM_rock", 0.3, 1.0, lambda x, y, z, rr: z > -0.2 and marsh.pdist(x, y, marsh.PATH) > 1.8, 8, sink=0.25))
print("glow blue", put(gblue, 500, "MM_glowB", 0.8, 1.6, lambda x, y, z, rr: z > 0.05 and marsh.pdist(x, y, marsh.PATH) > 0.9 and rr.random() < 0.12, 9))
print("glow purple", put(gpurp, 300, "MM_glowP", 0.8, 1.5, lambda x, y, z, rr: z > 0.1 and marsh.pdist(x, y, marsh.PATH) > 1.5 and rr.random() < 0.1, 10))
# ---- path: boardwalk over the wet stretch, stepping stones elsewhere, lanterns
PR = coll("MM_PROPS")
plank = props.plank_mesh("MM_SM_Plank", L=1.5, seed=3)
post = props.log_mesh("MM_SM_BoardPost", L=1.2, R=0.08, seed=4)
pts = tree.catmull(marsh.PATH, 10)
rr = random.Random(11)
for i, p in enumerate(pts):
    a = pts[max(i - 1, 0)]; b = pts[min(i + 1, len(pts) - 1)]
    d = (b - a); d.z = 0; d.normalize(); yaw = math.atan2(d.y, d.x)
    z = H(p.x, p.y)
    if z < 0.45:                                       # boardwalk
        o = bpy.data.objects.new(f"MM_Board_{i:03d}", plank.data)
        o.location = (p.x, p.y, 0.42); o.rotation_euler = (rr.uniform(-.03, .03), rr.uniform(-.03, .03), yaw + math.pi / 2 + rr.uniform(-.06, .06))
        PR.objects.link(o)
        if i % 4 == 0:
            for s_ in (-1, 1):
                q = Vector((p.x, p.y, 0)) + Vector((-d.y, d.x, 0)) * 0.7 * s_
                o = bpy.data.objects.new(f"MM_BoardPost_{i}", post.data)
                o.location = (q.x, q.y, H(q.x, q.y) - 0.7); PR.objects.link(o)
    elif i % 2 == 0:                                   # flat stepping stones
        o = bpy.data.objects.new(f"MM_Step_{i:03d}", rr.choice(fk).data)
        o.location = (p.x + rr.uniform(-.2, .2), p.y + rr.uniform(-.2, .2), z - 0.1)
        o.scale = (0.32, 0.28, 0.06); o.rotation_euler = (0, 0, rr.uniform(0, 6))
        PR.objects.link(o)
for i, t in enumerate((0.08, 0.22, 0.36, 0.5, 0.64, 0.8)):
    p = pts[int(t * (len(pts) - 1))]
    q = Vector((p.x, p.y, 0)) + Vector((1.5 if i % 2 else -1.5, 0, 0))
    marsh.tpost_lantern(f"MM_Lantern_{i}", PR, (q.x, q.y, H(q.x, q.y) - 0.05), rot=(0 if i % 2 else math.pi) + math.pi, seed=i)
marsh.fireflies("MM_Fireflies", PR, 350, ((-30, 30), (-15, 50)), (0.4, 3.0))
# ---- the goal: SkyIsle far above the cliffs
G = coll("MM_SKYGOAL")
for o in list(G.objects): bpy.data.objects.remove(o)
for cname in ("ISLANDS", "TREE", "FOLIAGE", "HOUSE", "BRIDGE", "CAMP", "WATERFALLS", "BACKGROUND", "PROPS"):
    src = bpy.data.collections.get(cname)
    if not src: continue
    e = bpy.data.objects.new("MM_Goal_" + cname, None)
    e.instance_type = 'COLLECTION'; e.instance_collection = src
    e.location = (40, 520, 190); e.scale = (2.6, 2.6, 2.6); e.rotation_euler = (0, 0, math.radians(200))
    G.objects.link(e)
CC = coll("MM_CAMERAS")
cam = bpy.data.objects.get("MM_Cam_Path") or new_obj("MM_Cam_Path", bpy.data.cameras.new("MM_Cam_Path"), CC)
cam.data.clip_end = 3000
cam_look((1.5, -15.5, 1.7), (5, 25, 4.0), lens=22, name="MM_Cam_Path")
tod.apply(sc, 0.0)
print(render("t01_day.png", pct=50, samples=24))
tod.apply(sc, 1.0)
print(render("t01_night.png", pct=50, samples=24))
