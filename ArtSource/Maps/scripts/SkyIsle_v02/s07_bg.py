import tree, isle2, rocks, scatter, bg, importlib
for m in (tree, rocks, isle2, scatter, bg): importlib.reload(m)
from mathutils import Vector
import random
# --- rebuild hero tree with fuller canopy (same seed => same trunk & roots)
nuke_coll("TREE")
turf = bpy.data.objects["Isle_Hero_Turf"]
trunk, ends = tree.build_tree("Tree_Hero", base=(-1.5, 1.5), seed=3, ground_objs=[turf], height=12.5)
tree.build_canopy("Tree_Hero_Canopy", ends, seed=5)
# --- background
nuke_coll("BACKGROUND"); nuke_coll("KIT_TREES")
B = coll("BACKGROUND")
kit = list(bpy.data.collections["KIT_ROCKS"].objects)
trees = bg.small_tree_kit(3)
bushes = [bpy.data.objects[f"SM_Bush_{i}"] for i in range(3)]
tufts = [o for o in bpy.data.collections["KIT_FOLIAGE"].objects if o.name.startswith("SM_Tuft")]
isles = [("Isle_BG1", (-48, 34, 7), 10, 15, 31), ("Isle_BG2", (62, -30, 11), 8.5, 13, 32),
         ("Isle_BG3", (18, 72, 3), 12, 18, 33), ("Isle_BG4", (-72, -26, -3), 8, 12, 34)]
turfs = []
for nm, loc, R, D, sd in isles:
    core = bpy.data.objects.get(nm)
    core, t, rc = isle2.build_island(nm, R=R, depth=D, seed=sd, loc=loc, kit=kit, lobes_n=2, boulder_scale=1.1, count=150)
    for o in [core, t]:
        o.users_collection[0].objects.unlink(o); B.objects.link(o)
    turfs.append(t)
for nm, loc, R, H, sd in [("Stack_1", (-30, 48, 2), 6, 36, 41), ("Stack_2", (52, 42, -6), 5, 28, 42), ("Stack_3", (44, -58, 5), 7, 39, 43)]:
    o, t = bg.build_stack(nm, loc, R=R, H=H, seed=sd, kit=kit, c=B)
    turfs.append(t)
    bg.foam_ring(nm + "_Foam", B, (loc[0], loc[1], -33.9), R * 1.15)
g = tree.ground_fn(turfs)
for t in turfs:
    pts = scatter.sample_surface(t, 6, seed=len(t.name), min_up=0.85)
    scatter.scatter(trees, pts, B, t.name[:8] + "_tr", 0.8, 1.3, seed=1, ground=g, sink=0.2, align=0.1)
    pts = scatter.sample_surface(t, 10, seed=7, min_up=0.8)
    scatter.scatter(bushes, pts, B, t.name[:8] + "_bu", 0.8, 1.6, seed=2, ground=g, sink=0.15, align=0.2)
    pts = scatter.sample_surface(t, 250, seed=9, min_up=0.8)
    scatter.scatter(tufts, pts, B, t.name[:8] + "_g", 0.9, 1.6, seed=3, ground=g)
# a couple of small trees on the hero & B islands too
hg = tree.ground_fn([bpy.data.objects["Isle_Hero_Turf"], bpy.data.objects["Isle_B_Turf"]])
F = bpy.data.collections["FOLIAGE"]
for i, (x, y, s) in enumerate([(-9.5, -1.0, 0.9), (2.0, 10.0, 1.0), (27.5, 9.0, 0.75)]):
    z = hg(x, y)
    if z is None: continue
    o = bpy.data.objects.new(f"SmallTree_{i}", trees[i % 3].data)
    o.location = (x, y, z - 0.2); o.scale = (s, s, s); o.rotation_euler = (0, 0, i * 2.1)
    F.objects.link(o)
print("bg done")
cam_look((-30, -44, 16), (4, 4, 3), lens=26)
print(render("t14_wide.png", pct=50, samples=32))
