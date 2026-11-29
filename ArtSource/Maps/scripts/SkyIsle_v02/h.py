# Helpers for the SkyIsle hero area. Runs inside Blender (bpy).
import bpy, bmesh, math, random
from mathutils import Vector, Matrix, noise

ROOT = r"C:\Users\182ze\Downloads\GnomesDay_Maps\SkyIsle_v02"


def scene():
    return bpy.context.scene


def coll(name, parent=None):
    c = bpy.data.collections.get(name)
    if c is None:
        c = bpy.data.collections.new(name)
        (parent or scene().collection).children.link(c)
    return c


def clear_coll(name):
    c = bpy.data.collections.get(name)
    if not c:
        return
    for o in list(c.objects):
        d = o.data
        bpy.data.objects.remove(o, do_unlink=True)
        if d is not None and getattr(d, "users", 1) == 0:
            if isinstance(d, bpy.types.Mesh):
                bpy.data.meshes.remove(d)
            elif isinstance(d, bpy.types.Curve):
                bpy.data.curves.remove(d)


def new_obj(name, me, c):
    o = bpy.data.objects.new(name, me)
    c.objects.link(o)
    return o


def mesh_from_bm(name, bm):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    return me


def lathe(name, prof, seg=48, c=None):
    """prof: list of (r, z) from top centre to bottom centre."""
    bm = bmesh.new()
    rings = []
    for (r, z) in prof:
        ring = []
        if r < 1e-4:
            ring = [bm.verts.new((0, 0, z))]
        else:
            for i in range(seg):
                a = 2 * math.pi * i / seg
                ring.append(bm.verts.new((r * math.cos(a), r * math.sin(a), z)))
        rings.append(ring)
    for A, B in zip(rings, rings[1:]):
        if len(A) == 1 and len(B) == 1:
            continue
        for i in range(seg):
            j = (i + 1) % seg
            if len(A) == 1:
                bm.faces.new((A[0], B[i], B[j]))
            elif len(B) == 1:
                bm.faces.new((A[i], B[0], A[j]))
            else:
                bm.faces.new((A[i], B[i], B[j], A[j]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = mesh_from_bm(name, bm)
    return new_obj(name, me, c or scene().collection)


def apply_mods(o):
    dg = bpy.context.evaluated_depsgraph_get()
    oe = o.evaluated_get(dg)
    me = bpy.data.meshes.new_from_object(oe, preserve_all_data_layers=True, depsgraph=dg)
    old = o.data
    o.modifiers.clear()
    o.data = me
    if old.users == 0:
        bpy.data.meshes.remove(old)
    return o


def remesh(o, voxel):
    m = o.modifiers.new("rm", "REMESH")
    m.mode = "VOXEL"
    m.voxel_size = voxel
    m.adaptivity = 0
    apply_mods(o)


def decimate(o, ratio):
    m = o.modifiers.new("dec", "DECIMATE")
    m.ratio = ratio
    apply_mods(o)


def subsurf(o, lv):
    m = o.modifiers.new("ss", "SUBSURF")
    m.levels = lv
    m.render_levels = lv
    apply_mods(o)


def smooth(o, angle=40):
    for p in o.data.polygons:
        p.use_smooth = True
    try:
        bpy.context.view_layer.objects.active = o
        o.select_set(True)
        with bpy.context.temp_override(object=o, active_object=o, selected_objects=[o], selected_editable_objects=[o]):
            bpy.ops.object.shade_auto_smooth(angle=math.radians(angle))
    except Exception as e:
        print("autosmooth fail", e)


def fbm(p, oct=4, lac=2.0, gain=0.5):
    a, f, s = 1.0, 1.0, 0.0
    for _ in range(oct):
        s += a * noise.noise(p * f)
        a *= gain
        f *= lac
    return s


def ridge(p, oct=4):
    a, f, s = 1.0, 1.0, 0.0
    for _ in range(oct):
        n = 1.0 - abs(noise.noise(p * f))
        s += a * n * n
        a *= 0.5
        f *= 2.0
    return s


def cell(p):
    # voronoi F2-F1 -> cracks between plates
    d, _ = noise.voronoi(p, distance_metric='DISTANCE', exponent=2.5)
    return d[1] - d[0]


# ---------------- materials -----------------

def _bsdf(m):
    return m.node_tree.nodes.get("Principled BSDF")


def mat(name, color=(0.5, 0.5, 0.5), rough=0.8, vcol=None, emit=None, emit_str=0.0, sss=0.0, metal=0.0, alpha=None):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    b = _bsdf(m)
    b.inputs["Base Color"].default_value = (*color, 1)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    if sss:
        b.inputs["Subsurface Weight"].default_value = sss
        b.inputs["Subsurface Radius"].default_value = (0.3, 0.2, 0.1)
    if vcol:
        a = nt.nodes.get("vc") or nt.nodes.new("ShaderNodeVertexColor")
        a.name = "vc"
        a.layer_name = vcol
        nt.links.new(a.outputs["Color"], b.inputs["Base Color"])
    if emit:
        b.inputs["Emission Color"].default_value = (*emit, 1)
        b.inputs["Emission Strength"].default_value = emit_str
    if alpha is not None:
        b.inputs["Alpha"].default_value = alpha
    return m


def add_bump(m, scale=6.0, strength=0.25, detail=6, dist=0.05, voronoi=False):
    nt = m.node_tree
    b = _bsdf(m)
    if voronoi:
        t = nt.nodes.new("ShaderNodeTexVoronoi")
        t.feature = "DISTANCE_TO_EDGE"
        t.inputs["Scale"].default_value = scale
        out = t.outputs["Distance"]
    else:
        t = nt.nodes.new("ShaderNodeTexNoise")
        t.inputs["Scale"].default_value = scale
        t.inputs["Detail"].default_value = detail
        out = t.outputs["Fac"]
    bp = nt.nodes.new("ShaderNodeBump")
    bp.inputs["Strength"].default_value = strength
    bp.inputs["Distance"].default_value = dist
    nt.links.new(out, bp.inputs["Height"])
    nt.links.new(bp.outputs["Normal"], b.inputs["Normal"])
    return bp


def set_mat(o, m):
    o.data.materials.clear()
    o.data.materials.append(m)


def vcol_layer(me, name="Col"):
    a = me.color_attributes.get(name)
    if a is None:
        a = me.color_attributes.new(name, 'FLOAT_COLOR', 'POINT')
    return a


def lerp(a, b, t):
    return tuple(a[i] + (b[i] - a[i]) * t for i in range(3))


def clamp(x, a=0.0, b=1.0):
    return max(a, min(b, x))


def smoothstep(e0, e1, x):
    t = clamp((x - e0) / (e1 - e0))
    return t * t * (3 - 2 * t)


def cam_look(loc, target, lens=32, name="Cam_Hero"):
    cam = bpy.data.objects[name]
    cam.location = loc
    d = Vector(target) - Vector(loc)
    cam.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
    cam.data.lens = lens
    scene().camera = cam
    return cam


def render(fname, pct=50, samples=None):
    sc = scene()
    sc.render.resolution_percentage = pct
    if samples:
        sc.eevee.taa_render_samples = samples
    sc.render.filepath = ROOT + "/renders/" + fname
    sc.render.image_settings.file_format = 'PNG'
    bpy.ops.render.render(write_still=True)
    return sc.render.filepath


def nuke_coll(name):
    c = bpy.data.collections.get(name)
    if not c:
        return
    for ch in list(c.children):
        nuke_coll(ch.name)
    clear_coll(name)
    bpy.data.collections.remove(c)
    for me in list(bpy.data.meshes):
        if me.users == 0:
            bpy.data.meshes.remove(me)
