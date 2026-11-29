# make both bridge heads flush: ground under the first/last planks sits just below the deck, ramping out
import re
from mathutils import Vector
pl = sorted([o for o in bpy.context.scene.objects if re.match(r"MM_ChasmBridge_plank\d+$", o.name)], key=lambda o: int(o.name[-2:]))
heads = pl[:5] + pl[-5:]
g = bpy.data.objects["MM_Ground"]
n = 0
for v in g.data.vertices:
    p = Vector((v.co.x, v.co.y))
    best = min(heads, key=lambda o: (Vector((o.location.x, o.location.y)) - p).length)
    d = (Vector((best.location.x, best.location.y)) - p).length
    if d < 3.0:
        target = best.location.z - 0.05
        w = 1 - max(0.0, d - 1.2) / 1.8
        v.co.z = v.co.z * (1 - w) + target * w
        n += 1
g.data.update()
print("flushed", n)
from mathutils import Vector as V
sc = bpy.context.scene; dg = bpy.context.evaluated_depsgraph_get()
for o in (pl[0], pl[-1]):
    for off in (-1.2, -0.6, 0.0):
        q = o.location + V((0, off if o is pl[0] else -off, 0))
        hit = sc.ray_cast(dg, V((q.x, q.y, o.location.z + 3)), V((0, 0, -1)))
        print(o.name, off, round(hit[1].z, 2), hit[4].name)
