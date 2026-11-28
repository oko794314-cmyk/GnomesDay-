import os
p = ROOT + "/SkyIsle_v02.blend"
bpy.ops.wm.save_as_mainfile(filepath=p, compress=True)
print("saved", p, os.path.getsize(p))
