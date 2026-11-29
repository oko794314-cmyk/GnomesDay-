# Scene, world, light, camera, render settings, water
sc = bpy.data.scenes.get("SkyIsle_Hero")
if sc is None:
    sc = bpy.data.scenes.new("SkyIsle_Hero")
bpy.context.window.scene = sc
sc.unit_settings.system = 'METRIC'

r = sc.render
r.engine = 'BLENDER_EEVEE'
r.resolution_x, r.resolution_y, r.resolution_percentage = 1920, 1080, 100
ee = sc.eevee
for k, v in dict(taa_render_samples=64, use_shadows=True, use_raytracing=True, volumetric_tile_size='4',
                 volumetric_samples=64, volumetric_end=400.0, shadow_ray_count=2, shadow_step_count=8).items():
    try:
        setattr(ee, k, v)
    except Exception as e:
        print("eevee", k, e)
try:
    ee.ray_tracing_options.resolution_scale = '2'
    ee.fast_gi_method = 'GLOBAL_ILLUMINATION'
    ee.use_fast_gi = True
except Exception as e:
    print("rt", e)
sc.view_settings.view_transform = 'AgX'
try:
    sc.view_settings.look = 'AgX - Medium High Contrast'
except Exception:
    pass
sc.view_settings.exposure = 0.0

# ---- world: stylized sky gradient + aerial fog
w = bpy.data.worlds.get("SkyIsle_World") or bpy.data.worlds.new("SkyIsle_World")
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
# use normalized view dir z via 'Window'? use Generated z (0..1 on sphere): 0.5 = horizon
nt.links.new(sep.outputs["Z"], ramp.inputs[0])
cr = ramp.color_ramp
cr.elements[0].position = 0.35
cr.elements[0].color = (0.55, 0.78, 0.80, 1)
cr.elements[1].position = 0.85
cr.elements[1].color = (0.18, 0.45, 0.78, 1)
e = cr.elements.new(0.52)
e.color = (0.86, 0.93, 0.92, 1)
nt.links.new(ramp.outputs["Color"], bg.inputs["Color"])
bg.inputs["Strength"].default_value = 1.0
nt.links.new(bg.outputs[0], out.inputs["Surface"])
vol = nt.nodes.new("ShaderNodeVolumePrincipled")
vol.inputs["Density"].default_value = 0.0035
vol.inputs["Color"].default_value = (0.75, 0.88, 0.92, 1)
vol.inputs["Anisotropy"].default_value = 0.3
nt.links.new(vol.outputs[0], out.inputs["Volume"])

# ---- sun
L = coll("LIGHTS")
clear_coll("LIGHTS")
sd = bpy.data.lights.new("Sun", 'SUN')
sd.energy = 4.2
sd.color = (1.0, 0.90, 0.76)
sd.angle = math.radians(3)
sun = new_obj("Sun", sd, L)
sun.rotation_euler = (math.radians(52), math.radians(8), math.radians(-38))

# ---- water
WC = coll("WATER")
clear_coll("WATER")
bpy.ops.mesh.primitive_plane_add(size=1)
wo = bpy.context.active_object
for c_ in wo.users_collection:
    c_.objects.unlink(wo)
WC.objects.link(wo)
wo.name = "Water"
wo.scale = (900, 900, 1)
wo.location = (0, 0, -34)
wm = mat("M_Water", (0.02, 0.42, 0.45), rough=0.06)
b = wm.node_tree.nodes["Principled BSDF"]
b.inputs["Specular IOR Level"].default_value = 0.6
add_bump(wm, scale=0.06, strength=0.35, detail=3, dist=1.0)
set_mat(wo, wm)

# ---- camera
CC = coll("CAMERAS")
cam = bpy.data.objects.get("Cam_Hero")
if cam is None:
    cd = bpy.data.cameras.new("Cam_Hero")
    cam = new_obj("Cam_Hero", cd, CC)
cam.data.lens = 32
cam.data.clip_end = 2000
sc.camera = cam
print("scene ok", [c.name for c in sc.collection.children])
