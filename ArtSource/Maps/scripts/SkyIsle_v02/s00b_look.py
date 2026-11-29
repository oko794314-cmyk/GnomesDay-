# lighting/fog/water look pass
sc = scene()
w = sc.world
nt = w.node_tree
for l in [l for l in nt.links if l.to_socket.name == "Volume"]:
    nt.links.remove(l)
cr = nt.nodes["Color Ramp"].color_ramp
cr.elements[0].color = (0.30, 0.62, 0.70, 1)
cr.elements[1].color = (0.08, 0.30, 0.66, 1)
cr.elements[2].color = (0.78, 0.90, 0.92, 1)
nt.nodes["Background"].inputs["Strength"].default_value = 0.75
sun = bpy.data.objects["Sun"]
sun.data.energy = 5.0
sun.rotation_euler = (math.radians(55), 0, math.radians(35))
# fog volume box
F = coll("ATMOS")
clear_coll("ATMOS")
bpy.ops.mesh.primitive_cube_add(size=1)
fo = bpy.context.active_object
for c_ in fo.users_collection: c_.objects.unlink(fo)
F.objects.link(fo)
fo.name = "FogVolume"
fo.scale = (700, 700, 140)
fo.location = (0, 0, 30)
fm = bpy.data.materials.get("M_Fog") or bpy.data.materials.new("M_Fog")
fm.use_nodes = True
fn = fm.node_tree
fn.nodes.clear()
o_ = fn.nodes.new("ShaderNodeOutputMaterial")
v_ = fn.nodes.new("ShaderNodeVolumePrincipled")
v_.inputs["Density"].default_value = 0.0009
v_.inputs["Color"].default_value = (0.78, 0.90, 0.95, 1)
v_.inputs["Anisotropy"].default_value = 0.4
fn.links.new(v_.outputs[0], o_.inputs["Volume"])
set_mat(fo, fm)
fo.visible_shadow = False
# water
wm = bpy.data.materials["M_Water"]
b = wm.node_tree.nodes["Principled BSDF"]
b.inputs["Base Color"].default_value = (0.0, 0.30, 0.33, 1)
b.inputs["Roughness"].default_value = 0.03
print("look ok")
