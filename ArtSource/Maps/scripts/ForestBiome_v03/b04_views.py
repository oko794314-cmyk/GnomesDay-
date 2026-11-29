import route, json, importlib
importlib.reload(route)
from mathutils import Vector
cfg = json.load(open(h.ROOT + "/scripts/bcfg.json"))
R = route.Route(cfg); H = R.H
sc = bpy.context.scene
mill = bpy.data.objects["FB_Mill"].matrix_world.translation
spots = {"camp": Vector((0, 0)), "glade": Vector((-24, 70)), "mill": Vector((mill.x, mill.y)), "village": Vector((6, 238)),
         "ruins": Vector((-39, 296)), "grotto": Vector((52, 400)), "lake": Vector((0, 478)), "lookout": Vector((10, 590))}
def cam(name, loc, tgt, lens=24):
    c = bpy.data.objects.get(name) or new_obj(name, bpy.data.cameras.new(name), bpy.data.collections["FC_CAMERAS"])
    c.data.clip_end = 4000
    return cam_look(loc, tgt, lens=lens, name=name)
for k, p in spots.items():
    i = min(range(len(R.rpts)), key=lambda j: (R.rpts[j] - Vector((p.x, p.y, 0))).length)
    j = max(0, i - 40)
    e = R.rpts[j]
    tz = H(p.x, p.y)
    cam("FB_View_" + k, (e.x, e.y, R.rz[j] + 1.7), (p.x, p.y, tz + 2.5), 26)
    sc.camera = bpy.data.objects["FB_View_" + k]
    print(render(f"v_{k}.png", pct=50, samples=20))
sc.camera = bpy.data.objects["FC_Cam_Camp"]
