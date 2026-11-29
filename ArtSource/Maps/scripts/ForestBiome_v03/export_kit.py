# Instanced export for big maps (run on the *_export.blend copy, before export_map.py).
# Every mesh datablock used by >= MIN_USERS placed objects (or marked as kit) becomes one FBX in
# Assets/Maps/<Name>/Kit/<mesh>.fbx; its placements go to <Name>_props.json (Unity coordinates) and the
# placed objects are removed, so export_map.py only bakes the ground and one-off meshes.
# Usage inside the runner: set MAP_NAME and OUT_DIR, then exec this file.
import bpy, os, re, json
from mathutils import Matrix

MIN_USERS = globals().get("MIN_USERS", 2)
MAP_NAME = globals()["MAP_NAME"]
OUT_DIR = globals()["OUT_DIR"]                     # e.g. .../Assets/Maps/ForestBiome
KIT_DIR = os.path.join(OUT_DIR, "Kit")
os.makedirs(KIT_DIR, exist_ok=True)
sc = bpy.context.scene
M = Matrix(((-1, 0, 0), (0, 0, 1), (0, -1, 0)))     # Blender -> Unity (matches export_map's FBX axes)

DEC = re.compile(r"(_nocol|grass|tuft|fern|bush|flower|canopy|leaf|cloud|fog|water|stream|flame|cloth|glow|moss|ivy|vine|reed|spark|pebble|_g\d|_fl\d|_bu\d|cattail|lily|lotus|firefl|strands|banner|_dec)", re.I)
CLIMB = re.compile(r"(ridge|rock|boulder|stone|cliff|stack|pine|tree|trunk|root|turf|step|log|stump|crystal|wall|arch|pillar|block|ground|ruin)", re.I)
NOCLIMB = re.compile(r"(noclimb|post|rope|rail|lantern|sign|fence|pole|chime|string)", re.I)


def category(name, mesh_name):
    n = (name + " " + mesh_name).lower()
    if DEC.search(n):
        return "DEC"
    if NOCLIMB.search(n):
        return "NOCLIMB"
    if CLIMB.search(n):
        return "CLIMB"
    return "COL"


def safe(n):
    return re.sub(r"[^A-Za-z0-9_\-]", "_", n)


# 1) gather placements
users = {}
for o in sc.objects:
    if o.type != 'MESH' or o.hide_render or o.name.startswith("GD_"):
        continue
    users.setdefault(o.data, []).append(o)
kit = {me: obs for me, obs in users.items() if len(obs) >= MIN_USERS or me.get("gd_kit") or any(o.name.startswith("PZ_") for o in obs)}
prefabs, items = [], []
index = {}
for me, obs in kit.items():
    key = safe(me.name)
    index[me] = len(prefabs)
    prefabs.append(key)
    for o in obs:
        loc, rot, scl = o.matrix_world.decompose()
        R = M @ rot.to_matrix() @ M.transposed()
        q = R.to_quaternion()
        cat = category(o.name, me.name)
        if o.name.startswith("PZ_"):
            cat = "COL"
        items.append(dict(p=index[me], c=cat, n=o.name.split(".")[0] if o.name.startswith("PZ_") else "",
                          t=[round(-loc.x, 4), round(loc.z, 4), round(-loc.y, 4),
                             round(q.x, 5), round(q.y, 5), round(q.z, 5), round(q.w, 5),
                             round(scl.x, 4), round(scl.z, 4), round(scl.y, 4)]))
# 2) one FBX per kit mesh, at the origin
tmp = bpy.data.collections.new("_kit_tmp")
sc.collection.children.link(tmp)
written = 0
for me, i in index.items():
    path = os.path.join(KIT_DIR, prefabs[i] + ".fbx")
    o = bpy.data.objects.new(prefabs[i], me)
    tmp.objects.link(o)
    for ob in bpy.context.view_layer.objects:
        ob.select_set(False)
    o.select_set(True)
    bpy.context.view_layer.objects.active = o
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'MESH'}, use_mesh_modifiers=True,
                             apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
                             axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', colors_type='SRGB',
                             add_leaf_bones=False, bake_anim=False, path_mode='STRIP')
    bpy.data.objects.remove(o)
    written += 1
bpy.data.collections.remove(tmp)
# 3) remove placed instances from the bake
for obs in kit.values():
    for o in obs:
        bpy.data.objects.remove(o)
json.dump(dict(map=MAP_NAME, prefabs=prefabs, items=items), open(os.path.join(OUT_DIR, MAP_NAME + "_props.json"), "w"), separators=(",", ":"))
print("KIT prefabs", len(prefabs), "fbx written", written, "placements", len(items))
