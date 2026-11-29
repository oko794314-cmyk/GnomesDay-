# Export a Gnomes Day map scene from Blender to a Unity-ready FBX.
# blender -b <map.blend> --python export_map.py -- <SceneName> <OutName> <out_dir>
# - realizes collection instances, applies modifiers
# - drops kit masters (SM_*, FC_SM_*, FC_KIT_*), cameras, lights, fog volumes and the sky-goal instances
# - classifies every mesh: COL (solid), CLIMB (solid + climbable), DEC (no collision)
# - joins pieces per class and 40 m cell to keep draw calls low; decimates dense rock rubble
# - adds GD_Spawn / GD_MenuEye / GD_MenuFocus empties for the Unity scene builder
import bpy, sys, re, os, math, mathutils, collections

args = sys.argv[sys.argv.index("--") + 1:]
SCENE, OUT, OUTDIR = args[0], args[1], args[2]
sc = bpy.data.scenes[SCENE]
bpy.context.window.scene = sc if bpy.context.window else None
for s in bpy.data.scenes:
    if s != sc:
        bpy.data.scenes.remove(s)
vl = sc.view_layers[0]

EXCLUDE_COLL = re.compile(r"^(FC_KIT_|FC_CAMERAS|FC_LIGHTS|FC_ATMOS|FC_SKYGOAL)")
DEC = re.compile(r"(_nocol|^fc_g[_\d.]|^fc_g$|_g\d*$|_g_|_g\.|_f$|_f\d|_f\.|_fl|fern|_bu|bush|canopy|leaf|cloud|fog|water|stream|flame|cloth|grass|flower|_p$|_p\d|_p\.|pebble|smoke|spark|glow|moss|ivy|vine|reed)")
CLIMB = re.compile(r"(ridge|_rk|rock|boulder|stone|cliff|stack|pine|tree|trunk|root|turf|step|_tr$|_tr\.|_tr\d|isle_hero$|isle_b$|isle_bg\d?$|isle_bg\d?\.|ground)")


def excluded(o):
    if o.name.startswith(("SM_", "FC_SM_")): return True
    if "fogvolume" in o.name.lower(): return True
    return any(EXCLUDE_COLL.match(c.name) for c in o.users_collection)


def category(name):
    n = name.lower()
    if DEC.search(n): return "DEC"
    if CLIMB.search(n): return "CLIMB"
    return "COL"


# 1. realize instances (outside excluded collections)
bpy.ops.object.select_all(action='DESELECT')
inst = [o for o in sc.objects if o.instance_type == 'COLLECTION' and o.instance_collection and not excluded(o)]
for o in inst:
    o.hide_set(False); o.select_set(True)
if inst:
    vl.objects.active = inst[0]
    bpy.ops.object.duplicates_make_real(use_base_parent=False, use_hierarchy=False)
vl.update()

# 2. evaluated copies, classified
dg = bpy.context.evaluated_depsgraph_get()
groups = collections.defaultdict(list)
cams = {o.name: o.matrix_world.copy() for o in sc.objects if o.type == 'CAMERA'}
stats = collections.Counter()
src = [o for o in sc.objects if o.type == 'MESH' and not excluded(o) and not o.hide_render and o.visible_get()]
for o in src:
    ev = o.evaluated_get(dg)
    try:
        me = bpy.data.meshes.new_from_object(ev, preserve_all_data_layers=False, depsgraph=dg)
    except Exception:
        continue
    if len(me.polygons) == 0:
        bpy.data.meshes.remove(me); continue
    me.transform(o.matrix_world)
    cat = category(o.name)
    c = o.matrix_world.translation
    cell = (int(math.floor(c.x / 40)), int(math.floor(c.y / 40)))
    groups[(cat, cell)].append(me)
    stats[cat] += len(me.polygons)
print("CLASSES", dict(stats))

# authored markers (GD_Spawn, GD_Exit, ...) placed as empties in the .blend survive the wipe
authored = {o.name.split(".")[0]: (o.matrix_world.copy(), o.empty_display_size) for o in sc.objects if o.type == 'EMPTY' and o.name.startswith("GD_")}
print("AUTHORED MARKERS", sorted(authored))

# 3. wipe the scene and build joined objects
for o in list(sc.objects):
    bpy.data.objects.remove(o, do_unlink=True)
root = bpy.data.objects.new(OUT, None); sc.collection.objects.link(root)
import bmesh
made = 0
for (cat, cell), meshes in groups.items():
    bm = bmesh.new()
    mats, mat_index = [], {}
    for me in meshes:
        remap = []
        for m in me.materials:
            key = m.name if m else "__none__"
            if key not in mat_index:
                mat_index[key] = len(mats); mats.append(m)
            remap.append(mat_index[key])
        base = len(bm.faces)
        bm.from_mesh(me)
        bm.faces.ensure_lookup_table()
        for f in bm.faces[base:]:
            f.material_index = remap[f.material_index] if remap and f.material_index < len(remap) else 0
        bpy.data.meshes.remove(me)
    name = f"{cat}_{OUT}_{cell[0]}_{cell[1]}"
    out = bpy.data.meshes.new(name)
    bm.to_mesh(out); bm.free()
    for m in mats: out.materials.append(m)
    ob = bpy.data.objects.new(name, out); ob.parent = root
    sc.collection.objects.link(ob)
    # dense climbable rubble: halve it, the clay look survives
    if cat == "CLIMB" and len(out.polygons) > 60000:
        d = ob.modifiers.new("dec", 'DECIMATE'); d.ratio = .5
    made += 1
print("JOINED OBJECTS", made)

# 4. markers
def marker(name, loc):
    e = bpy.data.objects.new(name, None); e.location = loc; e.parent = root; sc.collection.objects.link(e)

def pick(*keys):
    for k in keys:
        for n, c in cams.items():
            if k.lower() in n.lower(): return c
    return next(iter(cams.values()), None)

gnome = pick("Gnome", "Camp", "Hero")
menu = pick("Camp", "Hero", "Overview")
for n, (mw, size) in authored.items():
    e = bpy.data.objects.new(n, None); e.matrix_world = mw; e.empty_display_size = size
    e.parent = root; sc.collection.objects.link(e)
if gnome and "GD_Spawn" not in authored:
    marker("GD_Spawn", (gnome.translation.x, gnome.translation.y, gnome.translation.z + 20))
if menu and "GD_MenuEye" not in authored:
    m = menu
    marker("GD_MenuEye", m.translation)
    marker("GD_MenuFocus", m.translation + (m.to_3x3() @ mathutils.Vector((0, 0, -12))))

os.makedirs(OUTDIR, exist_ok=True)
path = os.path.join(OUTDIR, OUT + ".fbx")
bpy.ops.export_scene.fbx(filepath=path, use_selection=False, object_types={'MESH', 'EMPTY'},
                         use_mesh_modifiers=True, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
                         bake_space_transform=True, axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE',
                         colors_type='SRGB', add_leaf_bones=False, bake_anim=False, path_mode='STRIP')
print("EXPORTED", path, os.path.getsize(path) // 1048576, "MB")
