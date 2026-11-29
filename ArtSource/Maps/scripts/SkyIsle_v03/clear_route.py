# keep the walk line clear: no tree/bush/mushroom within 3.5 m of spawn, goal, or the centre-to-centre route
from mathutils import Vector
import tree
order = ["Isle_BG4_Turf", "Isle_E1_Turf", "Isle_Hero_Turf", "Isle_B_Turf", "Isle_E2_Turf", "Isle_BG2_Turf"]
cent = []
for n in order:
    t = bpy.data.objects[n]
    vs = [t.matrix_world @ v.co for v in t.data.vertices]
    c = sum(vs, Vector()) / len(vs); cent.append(Vector((c.x, c.y)))
pts = [Vector((bpy.data.objects["GD_Spawn"].location.x, bpy.data.objects["GD_Spawn"].location.y))] + cent + [Vector((bpy.data.objects["GD_Goal"].location.x, bpy.data.objects["GD_Goal"].location.y))]
def dist(p):
    best = 1e9
    for a, b in zip(pts, pts[1:]):
        ab = b - a; t = max(0, min(1, (p - a).dot(ab) / max(ab.length_squared, 1e-6)))
        best = min(best, (a + ab * t - p).length)
    return best
rm = 0
for o in list(bpy.context.scene.objects):
    if o.type != 'MESH': continue
    dn = o.data.name
    is_tree = dn.startswith(("SM_SmallTree", "st")) or __import__("re").search(r"_tr\d+$", o.name)
    if is_tree or dn.startswith(("SM_Bush", "SM_Pebble")) or "Mush" in o.name or o.name.startswith("Summit_Stone"):
        if o.name.startswith("Summit_Stone"): continue
        lim = 6.5 if is_tree else 3.5
        if dist(Vector((o.location.x, o.location.y))) < lim:
            bpy.data.objects.remove(o); rm += 1
print("removed", rm)
