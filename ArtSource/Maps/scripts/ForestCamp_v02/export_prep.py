# Generic pre-step before ArtSource/Maps/export_map.py: works on a throw-away copy.
# Unlinks kit / source / sky-goal / light / fog / camera-only collections from the active scene and saves
# <blend>_export.blend next to the source. Usage: set EXPORT_COPY before exec, or default path is used.
import re
sc = bpy.context.scene
PAT = re.compile(r"(KIT|_SRC|SKYGOAL|ATMOS|LIGHTS)")


def strip(col):
    for ch in list(col.children):
        if PAT.search(ch.name):
            col.children.unlink(ch)
        else:
            strip(ch)


strip(sc.collection)
# objects that should never collide: tag (export_map treats *_nocol as DEC)
TAGS = (r"_rail|_hang|_under|_guy|_chain|_hook|Mug|_flame|_Knob|_stake|_Ivy|Fireflies|_strap|_roll$|_Strands",)
n = 0
for o in sc.objects:
    if o.type == 'MESH' and re.search(TAGS[0], o.name) and not o.name.endswith("_nocol"):
        o.name += "_nocol"
        n += 1
# game LODs: heavy kit meshes used by many instances get a decimated copy for the export only
LOD = {"MM_SM_Glow": 0.06, "MM_SM_Cattail": 0.5, "FC_SM_Fern": 0.6, "FC_SM_Pine_": 0.14, "SM_SmallTree": 0.3, "FC_Boulder_": 0.6, "SM_Boulder_": 0.6, "SM_Tuft": 0.4, "SM_Bush_": 0.5}
users = {}
for o in sc.objects:
    if o.type == 'MESH':
        users.setdefault(o.data, []).append(o)
lod_done = 0
for me, obs in users.items():
    ratio = next((v for k, v in LOD.items() if me.name.startswith(k)), None)
    if ratio is None or len(obs) < 3:
        continue
    tmp = bpy.data.objects.new("_lod_tmp", me.copy())
    sc.collection.objects.link(tmp)
    d = tmp.modifiers.new("d", 'DECIMATE'); d.ratio = ratio
    dg = bpy.context.evaluated_depsgraph_get()
    low = bpy.data.meshes.new_from_object(tmp.evaluated_get(dg), preserve_all_data_layers=True, depsgraph=dg)
    low.name = me.name + "_lod"
    bpy.data.objects.remove(tmp)
    for o in obs:
        o.data = low
    lod_done += 1
# distant backdrop trees: thin them out for the game, no collision (player can't reach them anyway)
import random as _r
_rr = _r.Random(1)
for o in list(sc.objects):
    if o.name.startswith(("FC_BdPine", "MM_BdPine", "BdPine")) and _rr.random() < 0.55:
        bpy.data.objects.remove(o)
for o in sc.objects:
    if o.name.startswith(("FC_BdPine", "MM_BdPine", "BdPine")) and not o.name.endswith("_nocol"):
        o.name += "_nocol"
print("prep: tagged", n, "lods", lod_done, "objects", len(sc.objects))
out = globals().get("EXPORT_COPY") or bpy.data.filepath.replace(".blend", "_export.blend")
bpy.ops.wm.save_as_mainfile(filepath=out, compress=True)
print("saved", out)
