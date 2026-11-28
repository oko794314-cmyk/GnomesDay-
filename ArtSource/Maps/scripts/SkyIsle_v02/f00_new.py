import os
bpy.ops.wm.save_mainfile(compress=True)          # keep SkyIsle_v02 as is
p = r"C:/Users/182ze/Downloads/GnomesDay_Maps/ForestCamp_v01/ForestCamp_v01.blend"
bpy.ops.wm.save_as_mainfile(filepath=p, compress=True)
sc = bpy.data.scenes.get("ForestCamp") or bpy.data.scenes.new("ForestCamp")
bpy.context.window.scene = sc
print(bpy.data.filepath, [s.name for s in bpy.data.scenes])
