# SkyIsle v03: a chain of islands. Spawn on the low western isle -> bridges -> hero isle (tree, house) ->
# camp isle -> rising stepping isle -> summit shrine on the high eastern isle. Knee-high grass, clean colliders.
import isle2, rocks, tree, props, scatter, camp, importlib
for m in (rocks, isle2, tree, props, scatter, camp): importlib.reload(m)
from mathutils import Vector, noise
import random
sc = bpy.context.scene
assert sc.name == "SkyIsle_Hero", sc.name
kit = list(bpy.data.collections["KIT_ROCKS"].objects)
for cn in ("ISLANDS_V3", "BRIDGES_V3", "MARKERS"):
    nuke_coll(cn)
IC = coll("ISLANDS_V3")
NEW = [("Isle_E1", 7.5, 11, 61, (-46, -18, -2.0)), ("Isle_E2", 6.5, 10, 62, (50, -8, 4.0))]
for nm, Rr, dep, sd, loc in NEW:
    for o in [bpy.data.objects.get(nm), bpy.data.objects.get(nm + "_Turf")]:
        if o: bpy.data.objects.remove(o)
    nuke_coll(nm + "_Rocks")
    core, turf, rc = isle2.build_island(nm, R=Rr, depth=dep, seed=sd, loc=loc, kit=kit, lobes_n=2, boulder_scale=0.8, count=120)
    for o in (core, turf):
        for c_ in list(o.users_collection): c_.objects.unlink(o)
        IC.objects.link(o)
# the far isles BG4 (west, low) and BG2 (east, high) become part of the route
turf_names = ["Isle_BG4_Turf", "Isle_E1_Turf", "Isle_Hero_Turf", "Isle_B_Turf", "Isle_E2_Turf", "Isle_BG2_Turf"]
turfs = [bpy.data.objects[n] for n in turf_names]
bpy.context.view_layer.update()
g = tree.ground_fn(turfs)
centers = {}
for t in turfs:
    vs = [t.matrix_world @ v.co for v in t.data.vertices]
    c = sum(vs, Vector()) / len(vs)
    centers[t.name] = Vector((c.x, c.y))
def rim(a, b):
    a, b = Vector(a), Vector(b)
    d = (b - a); L = d.length; d.normalize()
    last = None; t = 0.0
    while t < L:
        p = a + d * t
        z = g(p.x, p.y)
        if z is None: break
        last = Vector((p.x, p.y, z)); t += 0.25
    return last
BC = coll("BRIDGES_V3")
pairs = [("Isle_BG4_Turf", "Isle_E1_Turf"), ("Isle_E1_Turf", "Isle_Hero_Turf"), ("Isle_B_Turf", "Isle_E2_Turf"), ("Isle_E2_Turf", "Isle_BG2_Turf")]
for k, (A, B) in enumerate(pairs):
    ca, cb = centers[A], centers[B]
    pa = rim(ca, cb); pb = rim(cb, ca)
    d = (cb - ca).normalized()
    pa = pa - Vector((d.x, d.y, 0)) * 1.0; pb = pb + Vector((d.x, d.y, 0)) * 1.0
    pa.z = g(pa.x, pa.y) + 0.06; pb.z = g(pb.x, pb.y) + 0.06
    span = (pb - pa).length
    grade = abs(pb.z - pa.z) / max(span, 1)
    print("bridge", A, "->", B, "span %.1f m grade %.2f" % (span, grade))
    props.rope_bridge(f"Bridge_V3_{k}", pa, pb, sag=min(1.2, span * 0.05), width=1.8, c=BC)
    for i, p in enumerate((pa, pb)):
        side = Vector((-d.y, d.x, 0)) * 1.6
        q = p - Vector((d.x, d.y, 0)) * (1.6 if i == 0 else -1.6) + side
        z = g(q.x, q.y)
        if z is not None:
            props.lantern(f"Lantern_V3_{k}_{i}", BC, (q.x, q.y, z - 0.05), rot=math.atan2(-side.y, -side.x), seed=k * 2 + i)
# ---- dress the new isles + make all grass knee-high
F = bpy.data.collections["FOLIAGE"]
tufts = [o for o in bpy.data.objects if o.name.startswith("SM_Tuft_") and o.type == 'MESH']
flowers = [o for o in bpy.data.objects if o.name.startswith("SM_Flower_") and o.type == 'MESH']
bushes = [o for o in bpy.data.objects if o.name.startswith("SM_Bush_") and o.type == 'MESH']
trees_k = [bpy.data.objects[f"SM_SmallTree_{i}"] for i in range(3)]
for t in (bpy.data.objects["Isle_E1_Turf"], bpy.data.objects["Isle_E2_Turf"]):
    pts = scatter.sample_surface(t, 700, seed=len(t.name), min_up=0.8)
    scatter.scatter(tufts, pts, F, t.name[:7] + "_g", 0.45, 0.8, seed=1, ground=g)
    pts = scatter.sample_surface(t, 90, seed=3, min_up=0.8)
    scatter.scatter(flowers, pts, F, t.name[:7] + "_f", 0.8, 1.3, seed=2, ground=g)
    pts = scatter.sample_surface(t, 6, seed=5, min_up=0.85)
    scatter.scatter(bushes, pts, F, t.name[:7] + "_bu", 0.6, 1.1, seed=4, ground=g, sink=0.15, align=0.2)
    pts = scatter.sample_surface(t, 3, seed=7, min_up=0.9)
    scatter.scatter(trees_k, pts, F, t.name[:7] + "_tr", 0.7, 1.0, seed=5, ground=g, sink=0.2, align=0.1)
for col in (bpy.data.collections["FOLIAGE"], bpy.data.collections["BACKGROUND"]):
    for o in col.objects:
        if o.type == 'MESH' and o.data.name.startswith("SM_Tuft") and o.scale.x > 0.85:
            k_ = 0.85 / o.scale.x
            o.scale = (o.scale.x * k_, o.scale.y * k_, o.scale.z * k_)
# summit shrine on BG2: a ring of stones around the goal (where the acorn goes)
MK = coll("MARKERS")
top = centers["Isle_BG2_Turf"]
tz = g(top.x, top.y)
pebs = [o for o in bpy.data.objects if o.name.startswith("SM_Pebble_")]
r = random.Random(3)
for i in range(10):
    a = 2 * math.pi * i / 10
    o = bpy.data.objects.new(f"Summit_Stone_{i}", r.choice(pebs).data)
    x, y = top.x + math.cos(a) * 2.6, top.y + math.sin(a) * 2.6
    z = g(x, y) or tz
    o.location = (x, y, z - 0.1); o.scale = (0.6, 0.5, 1.4); o.rotation_euler = (0, 0, a)
    BC.objects.link(o)
def marker(name, loc, size=1.0):
    e = bpy.data.objects.new(name, None); e.location = loc; e.empty_display_size = size; e.empty_display_type = 'CUBE'
    MK.objects.link(e); return e
sp = centers["Isle_BG4_Turf"]
marker("GD_Spawn", (sp.x, sp.y, g(sp.x, sp.y) + 0.3))
marker("GD_Goal", (top.x, top.y, tz + 1.0), 1.5)
# walk check: centre-to-centre along the chain (straight lines; bridges must carry the gnome)
dg = bpy.context.evaluated_depsgraph_get()
order = ["Isle_BG4_Turf", "Isle_E1_Turf", "Isle_Hero_Turf", "Isle_B_Turf", "Isle_E2_Turf", "Isle_BG2_Turf"]
gaps = 0
for A, B in zip(order, order[1:]):
    a, b = centers[A], centers[B]
    L = (b - a).length
    n = int(L / 0.5)
    for i in range(n):
        p = a.lerp(b, i / n)
        hit = sc.ray_cast(dg, Vector((p.x, p.y, 80)), Vector((0, 0, -1)))
        if not hit[0] or hit[1].z < -15:
            gaps += 1
print("CHAIN gaps (samples with no floor):", gaps)
for nm, loc, tgt, fn in (("Cam_Chain", (-90, -70, 40), (0, -10, -2), "v3_chain.png"), ("Cam_Wide", None, None, "v3_wide.png")):
    c = bpy.data.objects.get(nm) or new_obj(nm, bpy.data.cameras.new(nm), coll("CAMERAS"))
    c.data.clip_end = 3000
    if loc: cam_look(loc, tgt, lens=24, name=nm)
    sc.camera = c
    print(render(fn, pct=50, samples=24))
