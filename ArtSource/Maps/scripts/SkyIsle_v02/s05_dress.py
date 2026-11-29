import rocks, scatter, tree, importlib
for m in (rocks, tree, scatter): importlib.reload(m)
from mathutils import Vector
for o in bpy.data.collections["KIT_ROCKS"].objects:
    rocks.rock_vcol(o, seed=int(o.name[-2:]))
nuke_coll("KIT_FOLIAGE"); nuke_coll("FOLIAGE")
F = coll("FOLIAGE")
tufts = [scatter.grass_tuft(f"SM_Tuft_{i}", seed=i) for i in range(6)]
tufts += [scatter.grass_tuft(f"SM_TuftTall_{i}", seed=50 + i, blades=16, hmin=0.45, hmax=0.9, spread=0.25) for i in range(2)]
bushes = [scatter.bush(f"SM_Bush_{i}", seed=i, R=0.8 + 0.25 * i) for i in range(3)]
flowers = [scatter.flower(f"SM_Flower_{i}", seed=i, col=c) for i, c in enumerate([(0.85, 0.82, 0.72), (0.85, 0.62, 0.08), (0.55, 0.32, 0.75)])]
pebs = scatter.pebble_kit(4)
hero = bpy.data.objects["Isle_Hero_Turf"]; isb = bpy.data.objects["Isle_B_Turf"]
g = tree.ground_fn([hero, isb])
pathA = [Vector(p) for p in [(7.2, -7.9), (9.3, -5.2), (10.4, -1.5), (10.2, 2.3), (10.8, 4.6)]]
pathB = [Vector(p) for p in [(9.9, -3.0), (6.5, -1.2), (3.0, 0.2), (1.2, 0.8)]]
pathC = [Vector(p) for p in [(24.8, 10.4), (27.5, 11.4), (30.0, 12.8)]]
scatter.paint_path(hero, pathA, 0.95); scatter.paint_path(hero, pathB, 0.8); scatter.paint_path(isb, pathC, 0.9)
house = Vector((5.5, -6.5)); trunk = Vector((-1.5, 1.5)); camp = Vector((31, 13))
def free(p, r, trunk_r=3.2, path_r=0.85):
    q = Vector((p.x, p.y))
    if (q - house).length < 2.7: return False
    if (q - trunk).length < trunk_r: return False
    for pp in (pathA, pathB, pathC):
        if scatter.path_dist(p, pp) < path_r: return False
    return True
def clumpy(p, r):
    return free(p, r) and (noise.noise(p * 0.25) * 0.5 + 0.5) > r.random() * 0.9
for isl, nt in ((hero, 2600), (isb, 900)):
    pts = scatter.sample_surface(isl, nt, seed=len(isl.name), mask=clumpy)
    scatter.scatter(tufts, pts, F, isl.name[:6] + "_g", 0.6, 1.25, seed=1, ground=g)
    pts = scatter.sample_surface(isl, nt // 9, seed=3, mask=free)
    scatter.scatter(flowers, pts, F, isl.name[:6] + "_f", 0.8, 1.3, seed=2, ground=g)
    pts = scatter.sample_surface(isl, nt // 45, seed=5, mask=lambda p, r: free(p, r, 4.0, 1.4))
    scatter.scatter(pebs, pts, F, isl.name[:6] + "_p", 0.2, 0.55, seed=3, ground=g, sink=0.1)
# bushes: near rims and around trunk ring
pts = scatter.sample_surface(hero, 22, seed=11, mask=lambda p, r: free(p, r, 4.5, 1.6) and Vector((p.x, p.y)).length > 7)
scatter.scatter(bushes, pts, F, "Bush_", 0.7, 1.3, seed=4, ground=g, sink=0.15, align=0.2)
pts = scatter.sample_surface(isb, 8, seed=12, mask=lambda p, r: free(p, r, 3, 1.6) and (Vector((p.x, p.y)) - camp).length > 3)
scatter.scatter(bushes, pts, F, "BushB_", 0.6, 1.1, seed=5, ground=g, sink=0.15, align=0.2)
# look tweaks
sc = scene(); nt = sc.world.node_tree
nt.nodes["Background"].inputs["Strength"].default_value = 0.55
fm = bpy.data.materials["M_Fog"].node_tree.nodes["Principled Volume"]
fm.inputs["Density"].default_value = 0.0005
sun = bpy.data.objects["Sun"]; sun.data.energy = 4.5; sun.data.color = (1.0, 0.86, 0.68)
sun.rotation_euler = (math.radians(58), 0, math.radians(20))
print("foliage objs", len(F.objects))
cam_look((26, -30, 9), (6, 0, 1), lens=30)
print(render("t11_dress.png", pct=50, samples=32))
