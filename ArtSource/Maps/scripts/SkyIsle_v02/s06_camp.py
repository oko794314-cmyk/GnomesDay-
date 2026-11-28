import props, tree, camp, importlib
for m in (tree, props, camp): importlib.reload(m)
from mathutils import Vector
nuke_coll("CAMP"); nuke_coll("WATERFALLS")
C = coll("CAMP")
g = tree.ground_fn([bpy.data.objects["Isle_Hero_Turf"], bpy.data.objects["Isle_B_Turf"]])
cx, cy = 31.0, 13.0
pebs = [bpy.data.objects[f"SM_Pebble_{i}"] for i in range(4)]
camp.campfire("Campfire", C, (cx, cy, g(cx, cy) - 0.05), pebs)
tx, ty = cx + 2.4, cy + 2.6
camp.tent("Tent", C, (tx, ty, g(tx, ty) - 0.05), rot=math.radians(200))
for i, a in enumerate((math.radians(-110), math.radians(-20))):
    x, y = cx + math.cos(a) * 2.0, cy + math.sin(a) * 2.0
    camp.sit_log(f"SitLog_{i}", C, (x, y, g(x, y) - 0.1), rot=a + math.pi / 2)
props.lantern("Lantern_Camp", C, (cx - 2.6, cy + 1.8, g(cx - 2.6, cy + 1.8) - 0.05), rot=1.0, seed=7)
F = bpy.data.collections["FOLIAGE"]
for o in list(F.objects):
    p = o.location
    if (Vector((p.x, p.y)) - Vector((cx, cy))).length < 2.0 or (Vector((p.x, p.y)) - Vector((tx, ty))).length < 2.3:
        bpy.data.objects.remove(o)
W = coll("WATERFALLS")


def rim_from(cx_, cy_, ang):
    d = Vector((math.cos(ang), math.sin(ang), 0))
    last = None
    for i in range(200):
        p = Vector((cx_, cy_, 0)) + d * (i * 0.2)
        z = g(p.x, p.y)
        if z is None:
            break
        last = Vector((p.x, p.y, z))
    return last, d


for i, (cx_, cy_, ang, w) in enumerate([(0, 0, math.radians(200), 2.4), (31, 13, math.radians(60), 1.6)]):
    top, d = rim_from(cx_, cy_, ang)
    top = top - d * 0.6 + Vector((0, 0, 0.05))
    camp.waterfall(f"Waterfall_{i}", W, top, d, width=w, drop=33)
print("camp ok")
cam_look((40, -2, 4.5), (31, 13, -1.5), lens=35)
print(render("t12_camp.png", pct=50, samples=32))
