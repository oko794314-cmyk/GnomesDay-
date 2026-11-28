import forest
from mathutils import Vector
n = 0
for o in list(bpy.data.collections["FC_TREES"].objects):
    if not o.name.startswith("FC_Pine_"): continue
    d, t = forest.seg_dist2(Vector((o.location.x, o.location.y)), Vector((6, -16)), Vector((23.6, 52)))
    if d < 7 and t < 0.97:
        bpy.data.objects.remove(o); n += 1
print("cleared", n)
for e in bpy.data.collections["FC_SKYGOAL"].objects:
    e.location = (-30, 560, 175); e.scale = (2.6, 2.6, 2.6)
CC = coll("FC_CAMERAS")
def shot(name, loc, tgt, lens, fn):
    cam = bpy.data.objects.get(name) or new_obj(name, bpy.data.cameras.new(name), CC)
    cam.data.clip_end = 3000
    cam_look(loc, tgt, lens=lens, name=name)
    print(render(fn, pct=100, samples=64))
H = forest.H
ONLY = globals().get("ONLY")
S = [("FC_Cam_Camp", (14, -14, 6), (-4, 6, 1), 24, "01_camp.png"),
     ("FC_Cam_Valley", (6, -16, 3.0), (14, 40, 14), 22, "02_valley.png"),
     ("FC_Cam_Gnome", (2.6, -7.8, H(2.6, -7.8) + 1.0), (-3, 2.5, 1.4), 22, "03_gnome_eye.png"),
     ("FC_Cam_Acorn", (6.6, -5.6, H(6.6, -5.6) + 0.9), (4.8, -4.4, 0.6 + H(4.8, -4.4)), 35, "04_acorn.png"),
     ("FC_Cam_Overview", (-55, -55, 45), (5, 35, 5), 24, "05_overview.png")]
for s in S:
    if ONLY and s[0] not in ONLY: continue
    shot(*s)
scene().camera = bpy.data.objects["FC_Cam_Camp"]
bpy.ops.wm.save_mainfile(compress=True)
print("saved", bpy.data.filepath)
