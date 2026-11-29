# Export the forest biome for Unity (run on ForestBiome_v03.blend with --nosave; works on an in-memory copy).
# 1) strip kits / fog / lights, tag clutter _nocol, decimate heavy kit meshes, thin grass for the game
# 2) vertex-colour materials get a white base so Unity's clay tint does not darken the painted colours
# 3) every repeated mesh -> Kit/<mesh>.fbx + ForestCamp_props.json (instanced in Unity)
# 4) what is left (ground, unique landmarks, markers) is saved to ForestBiome_v03_export.blend for export_map.py
import random
REPO = "C:/Users/182ze/Downloads/GnomesDay-repo"
MAP_NAME = "ForestCamp"
OUT_DIR = REPO + "/Assets/Maps/ForestCamp"
EXPORT_COPY = h.ROOT + "/ForestBiome_v03_export.blend"
sc = bpy.context.scene
rr = random.Random(2)
thin = 0
for o in list(sc.objects):
    if o.name.startswith("FC_g") and rr.random() < 0.5:
        bpy.data.objects.remove(o); thin += 1
    elif o.name.startswith("FC_BdPine") and rr.random() < 0.6:
        bpy.data.objects.remove(o); thin += 1
print("thinned", thin)
for m in bpy.data.materials:
    if m.node_tree and any(n.type == 'VERTEX_COLOR' for n in m.node_tree.nodes):
        b = m.node_tree.nodes.get("Principled BSDF")
        if b:
            b.inputs["Base Color"].default_value = (1, 1, 1, 1)
src = open("C:/Users/182ze/Downloads/GnomesDay_Maps/ForestCamp_v02/scripts/export_prep.py", encoding="utf-8").read()
src = src.replace("bpy.ops.wm.save_as_mainfile(filepath=out, compress=True)", "pass")
exec(src)
# export_prep may leave unlinked kit collections' objects in bpy.data; only scene objects matter below
exec(open(h.ROOT + "/scripts/export_kit.py", encoding="utf-8").read())
bpy.ops.wm.save_as_mainfile(filepath=EXPORT_COPY, compress=True)
print("saved", EXPORT_COPY)
