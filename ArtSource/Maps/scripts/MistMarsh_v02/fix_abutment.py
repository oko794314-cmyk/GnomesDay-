# carve a notch under the chasm-bridge deck where the far wall rises above the sagging planks
import route, mcfg, importlib
importlib.reload(route)
from mathutils import Vector
from mathutils.kdtree import KDTree
R = route.Route(mcfg.CFG)
planks = [o for o in bpy.context.scene.objects if o.name.startswith("MM_ChasmBridge_plank")]
kd = KDTree(len(planks))
for i, o in enumerate(planks):
    kd.insert((o.location.x, o.location.y, 0), i)
kd.balance()
g = bpy.data.objects["MM_Ground"]
n = 0
for v in g.data.vertices:
    x, y, z = v.co
    if not (238 < y < 274): continue
    co, i, d = kd.find((x, y, 0))
    if d > 2.6: continue
    deck = planks[i].location.z
    if z > deck - 0.35:
        v.co.z = deck - 0.35 - 0.15 * d
        n += 1
g.data.update()
print("lowered", n)
bad = route.walk_check(R)
