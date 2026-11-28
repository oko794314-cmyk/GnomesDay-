# Prepare a throw-away copy of MistMarsh for ArtSource/Maps/export_map.py:
# unlink kit / sky-goal / light / fog collections, and tag object names so the exporter's
# DEC / CLIMB rules classify the marsh pieces correctly. Saves to MistMarsh_export.blend (the real file is untouched).
import re
sc = bpy.context.scene
for cn in ("MM_KITS_SRC", "MM_SKYISLE_SRC", "MM_KIT", "MM_KIT_PROPS", "MM_SKYGOAL", "MM_ATMOS", "MM_LIGHTS"):
    c = bpy.data.collections.get(cn)
    if c and cn in sc.collection.children:
        sc.collection.children.unlink(c)
TAGS = [(r"^MM_Lily|^MM_Lotus", "_flower"), (r"^MM_cat", "_reed"), (r"^MM_Fireflies", "_spark"),
        (r"_Strands", "_vine"), (r"^MM_Willow$", "_tree"), (r"^MM_Spire$", "_ridge"),
        (r"^MM_Arch_.*_(p|v)(\.\d+)?$|^MM_Pillar_.*_(b|fallen)(\.\d+)?$", "_stone")]
n = 0
for o in sc.objects:
    for pat, tag in TAGS:
        if re.search(pat, o.name):
            o.name = o.name + tag
            n += 1
            break
print("tagged", n)
bpy.ops.wm.save_as_mainfile(filepath="C:/Users/182ze/Downloads/GnomesDay_Maps/MistMarsh_v01/MistMarsh_export.blend", compress=True)
print("saved export copy")
