import rocks, isle2, props, tree, importlib
for m in (rocks, isle2, tree, props): importlib.reload(m)
from mathutils import Vector
for cn in ("Isle_B", "Isle_B_Turf"):
    o = bpy.data.objects.get(cn)
    if o: bpy.data.objects.remove(o)
nuke_coll("Isle_B_Rocks")
kit = [o for o in bpy.data.collections["KIT_ROCKS"].objects]
isle2.build_island("Isle_B", R=7.5, depth=12, seed=21, loc=(31, 13, -2.8), kit=kit, lobes_n=2, boulder_scale=0.8)
for cn in ("BRIDGE", "HOUSE", "PROPS", "KIT_PROPS"):
    nuke_coll(cn)
g = tree.ground_fn([bpy.data.objects["Isle_Hero_Turf"], bpy.data.objects["Isle_B_Turf"]])
def rim(a, b, step=0.25):
    a, b = Vector(a), Vector(b)
    d = (b - a); d.z = 0; L = d.length; d.normalize()
    last = None
    t = 0
    while t < L:
        p = a + d * t
        z = g(p.x, p.y)
        if z is None: break
        last = Vector((p.x, p.y, z)); t += step
    return last
pA = rim((0, 0, 0), (31, 13, 0)) - Vector((31, 13, 0)).normalized() * 0.9
pB = rim((31, 13, 0), (0, 0, 0)) + Vector((31, 13, 0)).normalized() * 0.9
pA.z = g(pA.x, pA.y) + 0.1; pB.z = g(pB.x, pB.y) + 0.1
print("bridge", pA, pB)
props.rope_bridge("Bridge_A", pA, pB, sag=1.4, width=1.7)
hz = g(5.5, -6.5)
props.gnome_house("House_A", (5.5, -6.5, hz - 0.15), rot=math.radians(-40))
P = coll("PROPS")
import random
rr = random.Random(9)
spots = [(-6.5, -5, 1.0), (-8, -3.2, 0.6), (-5.2, -7.3, 0.45), (8.4, 3.2, 0.8), (3.0, -10.0, 0.5), (34, 15, 1.2), (32.5, 10.5, 0.6)]
for i, (x, y, s) in enumerate(spots):
    z = g(x, y)
    if z is None: continue
    parts = props.mushroom(f"Mush_{i}", P, h=1.6 * s, capR=1.2 * s, seed=i)
    for p in parts:
        p.location = (x, y, z - 0.05)
        p.rotation_euler = (0, 0, rr.uniform(0, 6.28))
for i, (x, y) in enumerate([(9.0, -1.8), (7.8, 5.6), (2.5, -8.8)]):
    z = g(x, y)
    props.lantern(f"Lantern_{i}", P, (x, y, z - 0.05), rot=rr.uniform(0, 6.28), seed=i)
cam_look((26, -30, 9), (6, 0, 1), lens=30)
print(render("t09_area.png", pct=50, samples=32))
