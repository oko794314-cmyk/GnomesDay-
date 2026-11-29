# Day/night: one parameter (night 0..1) drives sun/moon, sky, mist and every glow in the biome.
import bpy, math, json
from mathutils import Vector
from h import *

PRESETS = {
    "day": dict(sun_elev=24, sun_azim=-35, sun_energy=4.2, sun_col=(1.0, 0.80, 0.62),
                fill_energy=0.7, fill_col=(0.6, 0.62, 1.0),
                sky=[(0.47, (1.0, 0.78, 0.72)), (0.53, (0.92, 0.72, 0.85)), (0.62, (0.62, 0.56, 0.88)), (0.85, (0.28, 0.36, 0.78))],
                sky_strength=0.8, haze=0.0007, haze_col=(0.92, 0.86, 0.98), mist=0.006, mist_col=(0.95, 0.92, 1.0),
                glow=1.2, lantern=3.0, lantern_light=25.0, fire_fly=0.0, exposure=0.15),
    "night": dict(sun_elev=38, sun_azim=140, sun_energy=0.55, sun_col=(0.50, 0.66, 1.0),
                  fill_energy=0.12, fill_col=(0.3, 0.5, 1.0),
                  sky=[(0.47, (0.08, 0.16, 0.22)), (0.53, (0.05, 0.10, 0.18)), (0.62, (0.03, 0.05, 0.12)), (0.85, (0.01, 0.015, 0.05))],
                  sky_strength=0.6, haze=0.0016, haze_col=(0.45, 0.72, 0.8), mist=0.016, mist_col=(0.5, 0.8, 0.85),
                  glow=9.0, lantern=9.0, lantern_light=140.0, fire_fly=9.0, exposure=0.6),
}


def lerpv(a, b, t):
    if isinstance(a, (int, float)):
        return a + (b - a) * t
    return tuple(x + (y - x) * t for x, y in zip(a, b))


def mix(night):
    d, n = PRESETS["day"], PRESETS["night"]
    out = {}
    for k in d:
        if k == "sky":
            out[k] = [(pa, lerpv(ca, cb, night)) for (pa, ca), (_, cb) in zip(d[k], n[k])]
        else:
            out[k] = lerpv(d[k], n[k], night)
    return out


def apply(sc, night):
    P = mix(night)
    sc["night"] = night
    sun = bpy.data.objects["MM_Sun"]
    sun.rotation_euler = (math.radians(90 - P["sun_elev"]), 0, math.radians(P["sun_azim"]))
    sun.data.energy = P["sun_energy"]
    sun.data.color = P["sun_col"]
    fill = bpy.data.objects["MM_Fill"]
    fill.data.energy = P["fill_energy"]
    fill.data.color = P["fill_col"]
    nt = sc.world.node_tree
    cr = nt.nodes["Color Ramp"].color_ramp
    for e, (pos, col) in zip(cr.elements, P["sky"]):
        e.position = pos
        e.color = (*col, 1)
    nt.nodes["Background"].inputs["Strength"].default_value = P["sky_strength"]
    for nm, dk, ck in (("MM_Haze", "haze", "haze_col"), ("MM_Mist", "mist", "mist_col")):
        o = bpy.data.objects.get(nm)
        if o:
            v = o.active_material.node_tree.nodes["Principled Volume"]
            v.inputs["Density"].default_value = P[dk]
            v.inputs["Color"].default_value = (*P[ck], 1)
    for m in bpy.data.materials:
        if m.name.startswith("MM_M_Glow_") and m.node_tree:
            m.node_tree.nodes["Principled BSDF"].inputs["Emission Strength"].default_value = P["glow"]
    for nm in ("M_LanternGlow", "M_WindowGlow"):
        m = bpy.data.materials.get(nm)
        if m:
            m.node_tree.nodes["Principled BSDF"].inputs["Emission Strength"].default_value = P["lantern"]
    ff = bpy.data.materials.get("MM_M_Firefly")
    if ff:
        ff.node_tree.nodes["Principled BSDF"].inputs["Emission Strength"].default_value = P["fire_fly"]
    for o in sc.objects:
        if o.type == 'LIGHT' and o.data.type == 'POINT' and "Lantern" in o.name:
            o.data.energy = P["lantern_light"]
        if o.name.startswith("MM_Fireflies"):
            o.hide_render = night < 0.3
    sc.view_settings.exposure = P["exposure"]


def setup(sc):
    """World nodes, sun + fill, haze + low mist volumes."""
    w = bpy.data.worlds.get("MM_World") or bpy.data.worlds.new("MM_World")
    sc.world = w
    w.use_nodes = True
    nt = w.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputWorld")
    bg = nt.nodes.new("ShaderNodeBackground")
    tc = nt.nodes.new("ShaderNodeTexCoord")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    nt.links.new(tc.outputs["Generated"], sep.inputs[0])
    nt.links.new(sep.outputs["Z"], ramp.inputs[0])
    ramp.color_ramp.elements.new(0.55)
    ramp.color_ramp.elements.new(0.6)
    nt.links.new(ramp.outputs["Color"], bg.inputs["Color"])
    nt.links.new(bg.outputs[0], out.inputs["Surface"])
    L = coll("MM_LIGHTS")
    clear_coll("MM_LIGHTS")
    s = new_obj("MM_Sun", bpy.data.lights.new("MM_Sun", 'SUN'), L)
    s.data.angle = math.radians(3)
    f = new_obj("MM_Fill", bpy.data.lights.new("MM_Fill", 'SUN'), L)
    f.data.use_shadow = False
    f.rotation_euler = (math.radians(50), 0, math.radians(160))
    A = coll("MM_ATMOS")
    clear_coll("MM_ATMOS")
    for nm, scl, loc in (("MM_Haze", (700, 700, 160), (0, 0, 70)), ("MM_Mist", (260, 260, 5), (0, 60, 0.8))):
        bpy.ops.mesh.primitive_cube_add(size=1)
        o = bpy.context.active_object
        for cc in o.users_collection:
            cc.objects.unlink(o)
        A.objects.link(o)
        o.name = nm
        o.scale = scl
        o.location = loc
        m = bpy.data.materials.get("M_" + nm) or bpy.data.materials.new("M_" + nm)
        m.use_nodes = True
        n = m.node_tree
        n.nodes.clear()
        oo = n.nodes.new("ShaderNodeOutputMaterial")
        v = n.nodes.new("ShaderNodeVolumePrincipled")
        v.inputs["Anisotropy"].default_value = 0.5
        n.links.new(v.outputs[0], oo.inputs["Volume"])
        set_mat(o, m)
        o.visible_shadow = False
    r = sc.render
    r.engine = 'BLENDER_EEVEE'
    r.resolution_x, r.resolution_y = 1920, 1080
    ee = sc.eevee
    for k, v in dict(taa_render_samples=64, use_shadows=True, use_raytracing=True, volumetric_tile_size='4',
                     volumetric_samples=64, volumetric_end=500.0, use_fast_gi=True).items():
        try:
            setattr(ee, k, v)
        except Exception as e:
            print("eevee", k, e)
    sc.view_settings.view_transform = 'AgX'
    try:
        sc.view_settings.look = 'AgX - Medium High Contrast'
    except Exception:
        pass


def export_presets(path):
    data = {"description": "Gnomes Day time-of-day presets (linear colours). Blend by 'night' 0..1.", "presets": {}}
    for k, P in PRESETS.items():
        data["presets"][k] = {kk: (list(vv) if isinstance(vv, tuple) else ([[p, list(c)] for p, c in vv] if kk == "sky" else vv)) for kk, vv in P.items()}
    open(path, "w", encoding="utf-8").write(json.dumps(data, indent=2))
