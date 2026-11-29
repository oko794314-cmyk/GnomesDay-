import route, json, importlib
importlib.reload(route)
cfg = json.load(open(h.ROOT + "/scripts/bcfg.json"))
R = route.Route(cfg)
rm = 0
for o in list(bpy.context.scene.objects):
    if o.name.startswith(("FB_Broad_", "FB_Autumn_")):
        base_x = o.location.x + (-15.0 if "Broad" in o.name else -14.0) * o.scale.x
        base_y = o.location.y + (-6.0 if "Broad" in o.name else 22.0) * o.scale.y
        if R.path_dist(base_x, base_y) < 14:
            bpy.data.objects.remove(o); rm += 1
print("removed big trees near route", rm)
bad = route.walk_check(R)
