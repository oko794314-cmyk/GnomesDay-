import tree
from mathutils import Vector
g = tree.ground_fn([bpy.data.objects["Isle_Hero_Turf"], bpy.data.objects["Isle_B_Turf"]])
CC = coll("CAMERAS")


def mkcam(name, loc, target, lens=30, ortho=None):
    cam = bpy.data.objects.get(name)
    if cam is None:
        cam = new_obj(name, bpy.data.cameras.new(name), CC)
    cam.data.clip_end = 2000
    if ortho:
        cam.data.type = 'ORTHO'
        cam.data.ortho_scale = ortho
    return cam_look(loc, target, lens=lens, name=name)


gz = g(9.5, -4.5)
shots = [
    ("Cam_Wide", (-30, -44, 16), (4, 4, 3), 26, None, "01_wide.png"),
    ("Cam_Gnome", (9.8, -4.2, gz + 1.0), (-1.5, 1.5, 4.5), 22, None, "02_gnome_eye.png"),
    ("Cam_Bridge", (8.6, 2.6, g(8.6, 2.6) + 1.7), (26, 11.5, -1.5), 28, None, "03_bridge.png"),
    ("Cam_Camp", (36.8, 8.0, g(36.8, 8.0) + 1.5 if g(36.8, 8.0) else 0), (31, 13, -2.2), 28, None, "04_camp.png"),
    ("Cam_Top", (14, 5, 120), (14, 5.01, 0), 50, 85, "05_topdown.png"),
]
import sys
only = globals().get("ONLY")
for name, loc, tgt, lens, ortho, fn in shots:
    if only and name not in only:
        continue
    mkcam(name, loc, tgt, lens, ortho)
    print(render(fn, pct=100, samples=64))
