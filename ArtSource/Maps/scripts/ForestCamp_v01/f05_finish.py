import camp, forest, importlib
importlib.reload(camp); importlib.reload(forest)
from mathutils import Vector
sc = scene()
# --- sky: warm horizon -> pink -> lavender -> blue
cr = sc.world.node_tree.nodes["Color Ramp"].color_ramp
while len(cr.elements) > 2:
    cr.elements.remove(cr.elements[-1])
cr.elements[0].position = 0.48; cr.elements[0].color = (1.0, 0.62, 0.38, 1)
cr.elements[1].position = 0.85; cr.elements[1].color = (0.16, 0.24, 0.62, 1)
for pos, col in ((0.515, (1.0, 0.55, 0.48)), (0.56, (0.78, 0.50, 0.72)), (0.66, (0.42, 0.42, 0.80))):
    e = cr.elements.new(pos); e.color = (*col, 1)
sc.world.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.7
bpy.data.objects["FC_Sun"].data.energy = 6.0
sc.view_settings.exposure = 0.25

# --- the goal on the horizon: the SkyIsle level, instanced far away
BG = coll("FC_SKYGOAL")
for o in list(BG.objects):
    bpy.data.objects.remove(o)
for cname in ("ISLANDS", "TREE", "FOLIAGE", "HOUSE", "BRIDGE", "CAMP", "WATERFALLS", "BACKGROUND", "PROPS"):
    src = bpy.data.collections.get(cname)
    if not src:
        continue
    e = bpy.data.objects.new("FC_Goal_" + cname, None)
    e.instance_type = 'COLLECTION'
    e.instance_collection = src
    e.location = (-60, 420, 150)
    e.scale = (2.2, 2.2, 2.2)
    e.rotation_euler = (0, 0, math.radians(160))
    BG.objects.link(e)

# --- waterfall from Ridge_2 into the stream
W = coll("FC_WATER")
for o in list(W.objects):
    bpy.data.objects.remove(o)
dg = bpy.context.evaluated_depsgraph_get()
best = None
for k in range(40):
    y = 50 + k * 0.5
    x = 19.0 + (y - 44) * (24 - 17) / (70 - 44)
    hit = sc.ray_cast(dg, Vector((x + 3.0, y + 2.0, 120)), Vector((0, 0, -1)))
    if hit[0] and "Turf" in hit[4].name:
        best = hit[1]
        break
if best is None:
    best = Vector((21.5, 56.0, forest.H(34, 58) + 10))
print("waterfall top", best)
camp.waterfall("FC_Waterfall", W, best + Vector((0, 0, 0.05)), (-0.35, -1.0), width=3.0, drop=best.z - forest.H(17, 44) - 0.2)
print("finish ok")
