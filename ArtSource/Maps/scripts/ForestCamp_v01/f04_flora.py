import forest, campkit, props, tree, flora, scatter, importlib
for m in (tree, props, forest, campkit, flora, scatter): importlib.reload(m)
from mathutils import Vector
import random
H = forest.H
# --- quick fixes: rounder leaf shingles, fire stones, flame colour
old = bpy.data.objects["FC_SM_Leaf"]
oldme = old.data
bpy.data.objects.remove(old)
new = campkit.leaf_mesh("FC_SM_Leaf", L=0.75, W=0.62)
for o in bpy.data.objects:
    if o.type == 'MESH' and o.data == oldme:
        o.data = new.data
fl = bpy.data.materials["M_Flame"].node_tree.nodes
fl["Color Ramp"].color_ramp.elements[0].color = (1.0, 0.42, 0.05, 1)
fl["Color Ramp"].color_ramp.elements[1].color = (0.9, 0.06, 0.0, 1)
fl["Emission"].inputs["Strength"].default_value = 3.0
for o in bpy.data.objects["FC_Campfire"].children:
    if o.name.startswith("FC_Campfire_st"):
        o.scale = (0.11, 0.1, 0.12)

for cn in ("FC_KIT_TREES", "FC_TREES", "FC_KIT_FLORA", "FC_FLORA"):
    nuke_coll(cn)
TR = coll("FC_TREES")
FL = coll("FC_FLORA")
gnd = bpy.data.objects["FC_Ground"]
# --- tree kit
pines = [forest.pine(f"FC_SM_Pine_{i}", seed=i, H_=h_) for i, h_ in enumerate((14, 18, 22))]
# hero broadleaf giant at the left edge of the camp (frames the shot like the reference)
trunk, ends = tree.build_tree("FC_Tree_Giant", base=(-12.5, -4.0), seed=11, ground_objs=[gnd], height=11.0, c=TR)
can = tree.build_canopy("FC_Tree_Giant_Canopy", ends, seed=12, c=TR)
# autumn tree on the rise behind the camp
trunk2, ends2 = tree.build_tree("FC_Tree_Autumn", base=(-17.0, 17.0), seed=21, ground_objs=[gnd], height=7.0, c=TR)
can2 = tree.build_canopy("FC_Tree_Autumn_Canopy", ends2, seed=22, c=TR)
flora.autumn_recolor(can2, 3)
for o in (trunk2, can2):
    o.scale = (0.75, 0.75, 0.75)
    o.location = Vector((-17.0, 17.0, 0)) * 0.25
# --- pines: valley floor + ridge tops
r = random.Random(7)
camp_c = Vector((0, 0))
def ok(x, y, rc=13):
    if Vector((x, y)).length < rc: return False
    if forest.poly_dist(Vector((x, y)), [Vector((q.x, q.y)) for q in forest.STREAM]) < 4.5: return False
    if forest.poly_dist(Vector((x, y)), [Vector((q.x, q.y)) for q in forest.PATH]) < 3.0: return False
    return True
placed = []
for i in range(140):
    x, y = r.uniform(-60, 70), r.uniform(-30, 120)
    if not ok(x, y) or any((Vector((x, y)) - q).length < 7 for q in placed):
        continue
    hit = scene().ray_cast(bpy.context.evaluated_depsgraph_get(), Vector((x, y, 150)), Vector((0, 0, -1)))
    if not hit[0] or hit[4].name.startswith(("FC_Haze", "FC_Valley")):
        continue
    if hit[2].z < 0.75:
        continue
    placed.append(Vector((x, y)))
    o = bpy.data.objects.new(f"FC_Pine_{len(placed):03d}", r.choice(pines).data)
    s = r.uniform(0.7, 1.25)
    o.location = (x, y, hit[1].z - 0.3)
    o.scale = (s, s, s * r.uniform(0.9, 1.15))
    o.rotation_euler = (0, 0, r.uniform(0, 6.28))
    TR.objects.link(o)
print("pines", len(placed))
# --- big mushrooms around the camp
for i, (x, y, s) in enumerate([(6.5, 8.5, 1.5), (-8.5, 9.5, 1.2), (-10.0, 2.0, 0.6), (5.5, -7.5, 0.7), (10.5, -9, 1.0), (-3.5, 12.5, 0.5)]):
    for p in props.mushroom(f"FC_Mush_{i}", FL, h=1.6 * s, capR=1.25 * s, seed=i + 3, cap_col=(0.5, 0.07, 0.05)):
        p.location = (x, y, H(x, y) - 0.05)
        p.rotation_euler = (0, 0, i * 1.3)
# --- ground cover: grass, ferns, flowers, bushes, stream rocks
ferns = [flora.fern(f"FC_SM_Fern_{i}", seed=i) for i in range(3)]
tufts = [o for o in bpy.data.objects if o.name.startswith(("SM_Tuft_", "SM_TuftTall_")) and o.type == 'MESH']
flowers = [o for o in bpy.data.objects if o.name.startswith("SM_Flower_") and o.type == 'MESH']
bushes = [o for o in bpy.data.objects if o.name.startswith("SM_Bush_") and o.type == 'MESH']
def put(src_list, n, prefix, smin, smax, area, rc, seed, sink=0.03):
    rr = random.Random(seed)
    k = 0
    for i in range(n):
        x, y = rr.uniform(*area[0]), rr.uniform(*area[1])
        if Vector((x, y)).length < rc: continue
        if forest.poly_dist(Vector((x, y)), [Vector((q.x, q.y)) for q in forest.PATH]) < 1.0: continue
        if forest.poly_dist(Vector((x, y)), [Vector((q.x, q.y)) for q in forest.STREAM]) < 2.0: continue
        if (noise.noise(Vector((x, y, 0)) * 0.15) * 0.5 + 0.5) < rr.random() * 0.8: continue
        o = bpy.data.objects.new(f"{prefix}{k:04d}", rr.choice(src_list).data)
        s = rr.uniform(smin, smax)
        o.location = (x, y, H(x, y) - sink)
        o.scale = (s, s, s)
        o.rotation_euler = (0, 0, rr.uniform(0, 6.28))
        FL.objects.link(o)
        k += 1
    return k
print("grass", put(tufts, 9000, "FC_g", 0.8, 1.5, ((-35, 40), (-20, 45)), 5.0, 1))
print("ferns", put(ferns, 500, "FC_fern", 0.7, 1.4, ((-35, 40), (-20, 45)), 6.0, 2))
print("flowers", put(flowers, 900, "FC_fl", 1.0, 1.6, ((-25, 30), (-15, 35)), 4.0, 3))
print("bushes", put(bushes, 90, "FC_bu", 0.8, 1.5, ((-35, 40), (-20, 45)), 7.0, 4, sink=0.15))
# stream bank rocks
fk = list(bpy.data.collections["FC_KIT_ROCKS"].objects)
pts = tree.catmull(forest.STREAM, 6)
rr = random.Random(9)
for i, p in enumerate(pts):
    if p.y > 50 or p.y < -35: continue
    for s_ in (-1, 1):
        if rr.random() < 0.55: continue
        a = pts[max(i - 1, 0)]; b = pts[min(i + 1, len(pts) - 1)]
        d = (b - a); d.z = 0; d.normalize(); side = Vector((-d.y, d.x, 0))
        q = Vector((p.x, p.y, 0)) + side * s_ * rr.uniform(1.4, 2.4)
        o = bpy.data.objects.new(f"FC_StreamRock_{i}_{s_}", rr.choice(fk).data)
        sc_ = rr.uniform(0.25, 0.7)
        o.location = (q.x, q.y, H(q.x, q.y) - 0.1)
        o.scale = (sc_, sc_ * 0.9, sc_ * 0.6)
        o.rotation_euler = (0, 0, rr.uniform(0, 6))
        FL.objects.link(o)
cam_look((-1, -11, 1.6), (2, 12, 2.5), lens=24, name="FC_Cam")
print(render("t06_camp.png", pct=50, samples=24))
