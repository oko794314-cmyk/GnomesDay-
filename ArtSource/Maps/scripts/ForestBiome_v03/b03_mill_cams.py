import fland3, fkit3, route, json, importlib
for m in (fkit3, fland3, route): importlib.reload(m)
from mathutils import Vector
cfg = json.load(open(h.ROOT + "/scripts/bcfg.json"))
R = route.Route(cfg); H = R.H
sc = bpy.context.scene
old = bpy.data.objects["FB_Mill"]
mw = old.matrix_world.copy()
oldme = old.data
bpy.data.objects.remove(old)
m = fland3.mill_house()
for c_ in list(m.users_collection): c_.objects.unlink(m)
bpy.data.collections["FB_VILLAGE"].objects.link(m)
m.matrix_world = mw
# preview cameras that look at the landmarks from outside
def cam(name, loc, tgt, lens=24):
    c = bpy.data.objects.get(name) or new_obj(name, bpy.data.cameras.new(name), bpy.data.collections["FC_CAMERAS"])
    c.data.clip_end = 4000
    return cam_look(loc, tgt, lens=lens, name=name)
mp = mw.translation
cam("FB_Cam_Mill", (mp.x - 14, mp.y - 16, H(mp.x - 14, mp.y - 16) + 4), (mp.x, mp.y, mp.z + 3))
vt = bpy.data.objects["FB_VillageTree"]
vx, vy = 6, 238
cam("FB_Cam_Village", (vx - 10, vy - 62, H(vx - 10, vy - 62) + 9), (vx, vy, H(vx, vy) + 14), 22)
cam("FB_Cam_Glade", (-24 + 4, 70 - 30, H(-20, 40) + 5), (-24, 70, H(-24, 70) + 3), 24)
for nm, fn in (("FB_Cam_Mill", "w2_mill"), ("FB_Cam_Village", "w2_village"), ("FB_Cam_Glade", "w2_glade")):
    sc.camera = bpy.data.objects[nm]
    print(render(fn + ".png", pct=50, samples=24))
sc.camera = bpy.data.objects["FC_Cam_Camp"]
