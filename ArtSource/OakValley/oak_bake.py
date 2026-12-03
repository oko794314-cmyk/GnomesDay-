"""Painted-shading bake for the Oak Valley kits (used by oak_kit.py and oak_pack2.py).

PEAK-style readability without textures: dark cavities and light convex edges baked into the vertex colour `Col`.
  * ambient occlusion: Cycles AO bake into a temporary colour attribute (self-occlusion of the mesh)
  * curvature: per-vertex convexity from the neighbour positions (bmesh), convex edges brighter, creases darker
Result multiplies into `Col`, which the Unity shaders already use as paint.
"""
import bpy, bmesh
from mathutils import Vector


def _cycles(samples=24):
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.samples = samples
    sc.cycles.device = 'CPU'
    sc.render.bake.target = 'VERTEX_COLORS'
    sc.render.bake.use_selected_to_active = False


def _ensure_nodes(ob):
    for slot in ob.material_slots:
        m = slot.material
        if m and not m.use_nodes:
            m.use_nodes = True


def curvature(me):
    bm = bmesh.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table(); bm.normal_update()
    curv = [0.0] * len(bm.verts)
    for v in bm.verts:
        if not v.link_edges: continue
        s = 0.0
        for e in v.link_edges:
            o = e.other_vert(v)
            d = (o.co - v.co)
            if d.length > 1e-6: s += v.normal.dot(d.normalized())
        curv[v.index] = -s / len(v.link_edges)      # > 0 convex (neighbours fall away), < 0 concave
    bm.free()
    return curv


def bake(ob, ao_strength=.65, edge=.35, samples=24, ao_distance=None):
    me = ob.data
    if "Col" not in me.color_attributes: return
    _cycles(samples)
    _ensure_nodes(ob)
    for o in bpy.context.view_layer.objects: o.select_set(False)
    ob.hide_render = False
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    ao = me.color_attributes.new("AO", 'BYTE_COLOR', 'CORNER')
    me.color_attributes.active_color = ao
    world = bpy.context.scene.world
    if ao_distance is not None and world:
        world.light_settings.distance = ao_distance
    bpy.ops.object.bake(type='AO')
    curv = curvature(me)
    col = me.color_attributes["Col"]
    ao = me.color_attributes["AO"]
    for poly in me.polygons:
        for li, vi in zip(poly.loop_indices, poly.vertices):
            a = ao.data[li].color[0]
            k = (1 - ao_strength) + ao_strength * a            # cavities darker
            c = curv[vi]
            k *= 1 + edge * max(-1.0, min(1.0, c * 2.2))       # convex edges lighter, creases darker
            r, g, b, al = col.data[li].color
            col.data[li].color = (min(1, r * k), min(1, g * k), min(1, b * k), al)
    me.color_attributes.remove(me.color_attributes["AO"])
    me.color_attributes.active_color = me.color_attributes["Col"]
    ob.select_set(False)
