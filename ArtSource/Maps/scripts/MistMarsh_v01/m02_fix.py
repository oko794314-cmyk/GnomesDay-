import marsh, tod, forest, tree, props, importlib
for m in (tree, props, forest, marsh, tod): importlib.reload(m)
from mathutils import Vector
import random
sc = bpy.context.scene
H = marsh.H
forest.H = marsh.H
# 1) lanterns: open frame so the glowing glass shows
prof = [(0, 0.05), (0.06, 0.05), (0.07, 0.0), (0.17, -0.06), (0.16, -0.11), (0.09, -0.12), (0.09, -0.37), (0.16, -0.38), (0.17, -0.43), (0.12, -0.48), (0, -0.48)]
tmp = lathe("MM_tmp_body", prof, seg=12, c=coll("MM_KIT"))
smooth(tmp, 40)
newme = tmp.data
for o in list(sc.objects):
    if o.type == 'MESH' and o.name.endswith("_Body") and "Lantern" in o.name:
        old = o.data
        o.data = newme
        o.data.materials.clear(); o.data.materials.append(old.materials[0])
bpy.data.objects.remove(tmp)
gm = bpy.data.materials["M_LanternGlow"]
gm.node_tree.nodes["Principled BSDF"].inputs["Emission Color"].default_value = (1.0, 0.55, 0.18, 1)
# 2) fireflies: smaller, warmer, fewer
ff = bpy.data.objects.get("MM_Fireflies")
if ff:
    bpy.data.objects.remove(ff)
bpy.data.materials["MM_M_Firefly"].node_tree.nodes["Principled BSDF"].inputs["Emission Color"].default_value = (0.85, 1.0, 0.35, 1)
f = marsh.fireflies("MM_Fireflies", coll("MM_PROPS"), 220, ((-30, 30), (-5, 50)), (0.5, 3.0), seed=3)
for v in f.data.vertices:
    pass
f.scale = (1, 1, 1)
bm_scale = 0.45
import bmesh
bm = bmesh.new(); bm.from_mesh(f.data)
# shrink every firefly around its own centre
for comp in [bm.verts[i:i + 12] for i in range(0, len(bm.verts), 12)]:
    c = sum((v.co for v in comp), Vector()) / len(comp)
    for v in comp:
        v.co = c + (v.co - c) * bm_scale
bm.to_mesh(f.data); bm.free()
tod.PRESETS["night"]["fire_fly"] = 9.0
# 3) a rock spire + the misty rope bridge to Ridge_B
for o in list(bpy.data.collections["MM_PROPS"].objects):
    if o.name.startswith("MM_MistBridge"):
        bpy.data.objects.remove(o)
mb = bpy.data.collections.get("MM_MistBridge")
fk = list(bpy.data.collections["FC_KIT_ROCKS"].objects)
RID = bpy.data.collections["MM_RIDGES"]
sx, sy = 23.0, 38.0
if not bpy.data.objects.get("MM_Spire"):
    forest.plateau("MM_Spire", (sx, sy, H(sx, sy) + 9.0), 4.5, 9.0, 77, fk, lobes=[(0, 0, 0, 4.5), (1.5, 1.0, -0.6, 3.2)], count=220, c=RID)
dg = bpy.context.evaluated_depsgraph_get()
def edge_from(x, y, dx, dy):
    last = None
    for i in range(160):
        p = Vector((x + dx * i * 0.25, y + dy * i * 0.25))
        hit = sc.ray_cast(dg, Vector((p.x, p.y, 120)), Vector((0, 0, -1)))
        if not hit[0] or "Turf" not in hit[4].name:
            break
        last = hit[1]
    return last
d = Vector((26 - sx, 54 - sy)).normalized()
a_ = edge_from(sx, sy, d.x, d.y)
b_ = edge_from(26, 54, -d.x, -d.y)
print("bridge", a_, b_)
if a_ and b_:
    props.rope_bridge("MM_MistBridge", a_ - Vector((d.x, d.y, 0)) * 0.8, b_ + Vector((d.x, d.y, 0)) * 0.8, sag=1.8, width=1.6, c=coll("MM_PROPS"))
    # lanterns at both bridge heads
    for i, p in enumerate((a_, b_)):
        marsh.tpost_lantern(f"MM_Lantern_Bridge{i}", coll("MM_PROPS"), p - Vector((d.x, d.y, 0)) * (1.5 if i == 0 else -1.5) + Vector((-d.y, d.x, 0)) * 1.4, rot=math.atan2(d.y, d.x), seed=10 + i)
# 4) more lily pads in the shallows
FL = bpy.data.collections["MM_FLORA"]
pads = [bpy.data.objects[f"MM_SM_LilyPad_{i}"] for i in range(3)]
lot = bpy.data.objects["MM_SM_Lotus"]
r = random.Random(12)
k = 0
for i in range(5000):
    x, y = r.uniform(-30, 30), r.uniform(-15, 45)
    z = H(x, y)
    if z > -0.12 or (noise.noise(Vector((x, y, 0)) * 0.35) * 0.5 + 0.5) < r.random() * 0.85:
        continue
    src = lot if r.random() < 0.08 else r.choice(pads)
    o = bpy.data.objects.new(f"MM_Lily_b{k:04d}", src.data)
    s = r.uniform(0.8, 1.4)
    o.location = (x, y, 0.005); o.scale = (s, s, s); o.rotation_euler = (0, 0, r.uniform(0, 6.28))
    FL.objects.link(o); k += 1
print("extra lilies", k)
PRES = tod.PRESETS
PRES["day"]["mist"] = 0.006
PRES["day"]["haze"] = 0.0007
cam = bpy.data.objects["MM_Cam_Path"]
cam_look((-0.5, -5.5, 1.6), (6.0, 24, 3.2), lens=22, name="MM_Cam_Path")
CC = bpy.data.collections["MM_CAMERAS"]
c2 = bpy.data.objects.get("MM_Cam_Bridge") or new_obj("MM_Cam_Bridge", bpy.data.cameras.new("MM_Cam_Bridge"), CC)
c2.data.clip_end = 3000
cam_look((8, 12, 3.0), (24, 46, 9), lens=24, name="MM_Cam_Bridge")
for nm, cm in (("path", "MM_Cam_Path"), ("bridge", "MM_Cam_Bridge")):
    sc.camera = bpy.data.objects[cm]
    for lbl, n in (("day", 0.0), ("night", 1.0)):
        tod.apply(sc, n)
        print(render(f"t02_{nm}_{lbl}.png", pct=50, samples=24))
sc.camera = bpy.data.objects["MM_Cam_Path"]
tod.apply(sc, 0.0)
