import os
p = "C:/Users/182ze/Downloads/GnomesDay_Maps/MistMarsh_v01/MistMarsh_v01.blend"
sc = bpy.data.scenes.new("MistMarsh")
KITS = sc.collection.children
holder = bpy.data.collections.new("MM_KITS_SRC")
KITS.link(holder)
for cn in ("KIT_ROCKS", "KIT_FOLIAGE", "KIT_TREES", "FC_KIT_ROCKS", "FC_KIT_TREES", "FC_KIT_FLORA", "FC_KIT_CAMP", "FC_KIT_PROPS"):
    c = bpy.data.collections.get(cn)
    if c and cn not in holder.children:
        holder.children.link(c)
goal = bpy.data.collections.new("MM_SKYISLE_SRC")
KITS.link(goal)
for cn in ("ISLANDS", "TREE", "FOLIAGE", "HOUSE", "BRIDGE", "CAMP", "WATERFALLS", "BACKGROUND", "PROPS"):
    c = bpy.data.collections.get(cn)
    if c:
        goal.children.link(c)
# make it the active scene, drop the others from this copy (their files stay untouched on disk)
bpy.context.window_manager.windows[0].scene = sc if bpy.context.window_manager.windows else None
for s in list(bpy.data.scenes):
    if s != sc:
        bpy.data.scenes.remove(s)
holder.hide_render = True
goal.hide_render = True
print("scenes", [s.name for s in bpy.data.scenes], bpy.context.scene.name)
bpy.ops.wm.save_as_mainfile(filepath=p, compress=True)
print("saved as", p)
