import route, fcfg, importlib
importlib.reload(route); importlib.reload(fcfg)
from mathutils import Vector, noise
import random
exec(open(h.ROOT + "/scripts/fv2_palette.py", encoding="utf-8").read())
sc = bpy.context.scene
R = route.Route(fcfg.CFG)
TER = coll("FC_TERRAIN")
old = bpy.data.objects.get("FC_Backdrop")
if old: bpy.data.objects.remove(old)
bd, Hb = route.backdrop(R, "FC_Backdrop", fcfg.XR, fcfg.YR, (-200, 200), (-180, 480), 3.2, TER, palette, wall_h=60)
set_mat(bd, bpy.data.materials["FC_M_Ground"])
bd.name = "FC_Backdrop_noclimb"
# pines on the near slopes of the backdrop
TR = bpy.data.collections["FC_TREES"]
for o in list(TR.objects):
    if o.name.startswith("FC_BdPine"): bpy.data.objects.remove(o)
pines = [bpy.data.objects[f"FC_SM_Pine_{i}"] for i in range(3)]
r = random.Random(9); k = 0
for i in range(5000):
    x, y = r.uniform(-130, 130), r.uniform(-110, 410)
    if fcfg.XR[0] - 2 < x < fcfg.XR[1] + 2 and fcfg.YR[0] - 2 < y < fcfg.YR[1] + 2: continue
    e = Hb(x + 1, y) - Hb(x - 1, y); f_ = Hb(x, y + 1) - Hb(x, y - 1)
    if math.sqrt(e * e + f_ * f_) / 2 > 0.9: continue
    o = bpy.data.objects.new(f"FC_BdPine_{k:04d}", r.choice(pines).data)
    s = r.uniform(0.8, 1.4)
    o.location = (x, y, Hb(x, y) - 0.4); o.scale = (s, s, s); o.rotation_euler = (0, 0, r.uniform(0, 6.28))
    TR.objects.link(o); k += 1
    if k > 700: break
print("backdrop pines", k)
bad = route.walk_check(R)
for nm, fn in (("FC_Cam_Overview", "v2b_overview"), ("FC_Cam_Route", "v2b_route")):
    sc.camera = bpy.data.objects[nm]
    print(render(fn + ".png", pct=50, samples=24))
sc.camera = bpy.data.objects["FC_Cam_Camp"]
