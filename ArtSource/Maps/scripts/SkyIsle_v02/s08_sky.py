import random
from mathutils import Vector, noise
nuke_coll("CLOUDS")
C = coll("CLOUDS")
r = random.Random(77)
cm = bpy.data.materials.get("M_Cloud") or mat("M_Cloud", (0.95, 0.97, 1.0), rough=1.0, sss=0.3, emit=(0.75, 0.85, 0.95), emit_str=0.35)
for i in range(9):
    a = r.uniform(0, 2 * math.pi)
    d = r.uniform(110, 170)
    ctr = Vector((math.cos(a) * d, math.sin(a) * d, r.uniform(18, 45)))
    mb = bpy.data.metaballs.new(f"cl{i}")
    mb.resolution = 1.2
    mb.render_resolution = 1.2
    n = r.randint(6, 10)
    L = r.uniform(18, 34)
    for k in range(n):
        e = mb.elements.new()
        t = k / (n - 1) - 0.5
        e.radius = r.uniform(5, 9) * (1 - abs(t) * 0.9)
        e.co = (t * L + r.uniform(-2, 2), r.uniform(-4, 4), r.uniform(0, 3) * (1 - abs(t)))
    mo = new_obj(f"cl{i}_mb", mb, C)
    bpy.context.view_layer.update()
    me = bpy.data.meshes.new_from_object(mo.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(mo)
    bpy.data.metaballs.remove(mb)
    o = new_obj(f"Cloud_{i}", me, C)
    for v in o.data.vertices:
        if v.co.z < 0:
            v.co.z *= 0.25          # flat cloud bottoms
    decimate(o, 0.3)
    smooth(o, 80)
    o.location = ctr
    o.rotation_euler = (0, 0, a + math.pi / 2 + r.uniform(-0.5, 0.5))
    o.visible_shadow = False
    set_mat(o, cm)
fm = bpy.data.materials["M_Fog"].node_tree.nodes["Principled Volume"]
fm.inputs["Density"].default_value = 0.0013
print("clouds ok")
cam_look((-30, -44, 16), (4, 4, 3), lens=26)
print(render("t15_wide.png", pct=50, samples=32))
