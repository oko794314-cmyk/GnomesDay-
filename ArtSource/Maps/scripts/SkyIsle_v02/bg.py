# Background: distant islands, sea stacks rising from the water, small tree kit
import bpy, math, random
from mathutils import Vector, noise
from h import *
import isle2, rocks, tree, scatter


def small_tree_kit(n=3):
    c = coll("KIT_TREES")
    c.hide_render = True
    out = []
    for i in range(n):
        r = random.Random(40 + i)
        cu = bpy.data.curves.new(f"st{i}", 'CURVE')
        cu.dimensions = '3D'
        cu.bevel_depth = 1.0
        cu.bevel_resolution = 3
        cu.use_fill_caps = True
        h = r.uniform(4.0, 6.0)
        ctrl = [Vector((0, 0, -0.3)), Vector((0.2, 0.1, h * 0.3)), Vector((-0.3, 0.2, h * 0.65)), Vector((0.2, -0.1, h))]
        tree.tube(cu, ctrl, 0.38, 0.12, n=5)
        ends = [(Vector((0.2, -0.1, h + 0.4)), 0.55)]
        for k in range(2):
            a = r.uniform(0, 6.28)
            q0 = ctrl[2]
            q1 = q0 + Vector((math.cos(a) * 1.5, math.sin(a) * 1.5, 1.0))
            tree.tube(cu, [q0, q1], 0.16, 0.06, n=3)
            ends.append((q1 + Vector((0, 0, 0.4)), 0.42))
        o = new_obj(f"tmp{i}", cu, c)
        bpy.context.view_layer.update()
        me = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()))
        bpy.data.objects.remove(o)
        bpy.data.curves.remove(cu)
        tr = new_obj(f"SM_SmallTreeTrunk_{i}", me, c)
        remesh(tr, 0.06)
        decimate(tr, 0.15)
        smooth(tr, 60)
        tree.bark_vcol(tr, Vector((i, 2, 3)))
        set_mat(tr, tree.bark_material())
        can = tree.build_canopy(f"SM_SmallTreeCanopy_{i}", ends, seed=60 + i, c=c)
        # join trunk + canopy into one kit piece (two materials)
        with bpy.context.temp_override(active_object=tr, selected_editable_objects=[tr, can], selected_objects=[tr, can]):
            bpy.ops.object.join()
        tr.name = f"SM_SmallTree_{i}"
        tr.location = (i * 8, -90, 0)
        out.append(tr)
    return out


def build_stack(name, loc, R=6.0, H=40.0, seed=1, kit=None, c=None):
    c = c or coll("BACKGROUND")
    prof = [(0, 0.3), (R * 0.6, 0.25), (R * 0.85, 0.0), (R * 0.95, -0.8)]
    rnd = random.Random(seed)
    for i in range(1, 10):
        t = i / 9
        prof.append((R * (0.9 + 0.35 * t) * rnd.uniform(0.92, 1.08), -0.8 - H * t))
    prof.append((0, -H - 1))
    o = lathe(name, prof, seg=40, c=c)
    remesh(o, 0.6)
    sm = o.modifiers.new("s", "SMOOTH"); sm.iterations = 6; apply_mods(o)
    off = Vector((seed * 3.0, 1.0, 2.0))
    for v in o.data.vertices:
        p, n = v.co, v.normal
        side = 1 - smoothstep(0.6, 0.9, n.z)
        p += n * side * 1.4 * fbm(p * 0.08 + off, 3)
    o.data.update()
    smooth(o, 50)
    isle2.core_vcol(o, off)
    turf = isle2.make_turf_cap(o, off, cut_z=-0.9)
    rc = coll(name + "_Rocks", c)
    rocks.dress_cliff(o, kit, rc, seed=seed, smin=3.0, smax=6.0, count=160, min_d=1.6, embed=0.5)
    for ob in [o, turf] + list(rc.objects):
        ob.location = Vector(ob.location) + Vector(loc)
    return o, turf


def foam_ring(name, c, loc, R):
    bpy.ops.mesh.primitive_torus_add(major_radius=R, minor_radius=0.9, major_segments=48, minor_segments=6)
    o = bpy.context.active_object
    for cc in o.users_collection:
        cc.objects.unlink(o)
    c.objects.link(o)
    o.name = name
    o.scale = (1, 1, 0.15)
    o.location = loc
    for v in o.data.vertices:
        v.co += Vector((v.co.x, v.co.y, 0)).normalized() * 0.8 * noise.noise(v.co * 0.3)
    m = bpy.data.materials.get("M_Foam") or mat("M_Foam", (0.8, 0.92, 0.95), rough=0.6)
    set_mat(o, m)
    return o
