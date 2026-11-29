# ForestCamp: golden-hour world, sun, haze, camera
sc = bpy.data.scenes["ForestCamp"]
r = sc.render
r.engine = 'BLENDER_EEVEE'
r.resolution_x, r.resolution_y = 1920, 1080
ee = sc.eevee
for k, v in dict(taa_render_samples=64, use_shadows=True, use_raytracing=True, volumetric_tile_size='4',
                 volumetric_samples=64, volumetric_end=600.0, use_fast_gi=True).items():
    try:
        setattr(ee, k, v)
    except Exception as e:
        print("eevee", k, e)
sc.view_settings.view_transform = 'AgX'
try:
    sc.view_settings.look = 'AgX - Medium High Contrast'
except Exception:
    pass

w = bpy.data.worlds.get("FC_World") or bpy.data.worlds.new("FC_World")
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
cr = ramp.color_ramp
cr.elements[0].position = 0.45
cr.elements[0].color = (0.95, 0.55, 0.38, 1)
cr.elements[1].position = 0.9
cr.elements[1].color = (0.18, 0.20, 0.55, 1)
e = cr.elements.new(0.53); e.color = (1.0, 0.62, 0.42, 1)
e = cr.elements.new(0.64); e.color = (0.72, 0.48, 0.70, 1)
nt.links.new(ramp.outputs["Color"], bg.inputs["Color"])
bg.inputs["Strength"].default_value = 0.55
nt.links.new(bg.outputs[0], out.inputs["Surface"])

L = coll("FC_LIGHTS")
clear_coll("FC_LIGHTS")
sd = bpy.data.lights.new("FC_Sun", 'SUN')
sd.energy = 4.8
sd.color = (1.0, 0.70, 0.45)
sd.angle = math.radians(2.5)
sun = new_obj("FC_Sun", sd, L)
# low sun from the back-right (rim light like the reference)
sun.rotation_euler = (math.radians(70), 0, math.radians(-50))
fill = bpy.data.lights.new("FC_SkyFill", 'SUN')
fill.energy = 0.6
fill.color = (0.55, 0.6, 1.0)
fo = new_obj("FC_SkyFill", fill, L)
fo.rotation_euler = (math.radians(40), 0, math.radians(150))
fill.use_shadow = False

A = coll("FC_ATMOS")
clear_coll("FC_ATMOS")


def fogbox(name, scale, loc, dens, col):
    bpy.ops.mesh.primitive_cube_add(size=1)
    o = bpy.context.active_object
    for c_ in o.users_collection:
        c_.objects.unlink(o)
    A.objects.link(o)
    o.name = name
    o.scale = scale
    o.location = loc
    m = bpy.data.materials.get("M_" + name) or bpy.data.materials.new("M_" + name)
    m.use_nodes = True
    n = m.node_tree
    n.nodes.clear()
    oo = n.nodes.new("ShaderNodeOutputMaterial")
    v = n.nodes.new("ShaderNodeVolumePrincipled")
    v.inputs["Density"].default_value = dens
    v.inputs["Color"].default_value = (*col, 1)
    v.inputs["Anisotropy"].default_value = 0.55
    n.links.new(v.outputs[0], oo.inputs["Volume"])
    set_mat(o, m)
    o.visible_shadow = False
    return o


fogbox("FC_Haze", (900, 900, 200), (0, 0, 80), 0.00025, (1.0, 0.85, 0.8))
fogbox("FC_ValleyMist", (600, 220, 16), (0, 270, 2), 0.006, (1.0, 0.92, 0.95))

CC = coll("FC_CAMERAS")
cam = bpy.data.objects.get("FC_Cam")
if cam is None:
    cam = new_obj("FC_Cam", bpy.data.cameras.new("FC_Cam"), CC)
cam.data.clip_end = 3000
sc.camera = cam
print("scene ok")
