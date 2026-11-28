# Export the active scene for Unity: one FBX per unique mesh (prefab) + layout JSON of every placement.
# Coordinates in the JSON are already converted to Unity (Y-up, left-handed):
#   pos_unity = (-x, z, -y); rot_unity = C R C^T with C = [[-1,0,0],[0,0,1],[0,-1,0]]; scale_unity = (sx, sz, sy).
# FBX files are exported with Unity's defaults in mind: import them with "Bake Axis Conversion" ON.
import bpy, json, os, re
from mathutils import Matrix, Vector

SKIP_COLL = ("ATMOS", "LIGHTS", "CAMERAS", "SKYGOAL", "KITS_SRC", "SKYISLE_SRC")
C = Matrix(((-1, 0, 0), (0, 0, 1), (0, -1, 0)))


def visible_objects(sc):
    out = []
    def walk(col, hidden=False):
        h = hidden or col.hide_render or any(s in col.name for s in SKIP_COLL)
        for o in col.objects:
            if not h and not o.hide_render:
                out.append(o)
        for ch in col.children:
            walk(ch, h)
    walk(sc.collection)
    return out


def safe(n):
    return re.sub(r"[^A-Za-z0-9_\-]", "_", n)


def export(sc, outdir, biome):
    os.makedirs(os.path.join(outdir, "Meshes"), exist_ok=True)
    objs = visible_objects(sc)
    meshes = {}
    layout = []
    lights = []
    for o in objs:
        mw = o.matrix_world
        loc, rot, scl = mw.decompose()
        R = C @ rot.to_matrix() @ C.transposed()
        q = R.to_quaternion()
        rec = dict(name=o.name, pos=[-loc.x, loc.z, -loc.y], rot=[q.x, q.y, q.z, q.w], scale=[scl.x, scl.z, scl.y])
        if o.type == 'MESH':
            key = safe(o.data.name)
            meshes.setdefault(key, o)
            rec["prefab"] = key
            rec["materials"] = [m.name for m in o.data.materials if m]
            layout.append(rec)
        elif o.type == 'LIGHT':
            rec.update(type=o.data.type, color=list(o.data.color), energy_w=o.data.energy)
            lights.append(rec)
    # FBX per unique mesh, exported at the origin with identity transform
    tmp_coll = bpy.data.collections.new("_export_tmp")
    sc.collection.children.link(tmp_coll)
    n = 0
    for key, src in meshes.items():
        path = os.path.join(outdir, "Meshes", key + ".fbx")
        if os.path.exists(path):
            continue
        o = bpy.data.objects.new(key, src.data)
        tmp_coll.objects.link(o)
        for ob in bpy.context.view_layer.objects:
            ob.select_set(False)
        o.select_set(True)
        bpy.context.view_layer.objects.active = o
        bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'MESH'}, use_mesh_modifiers=True,
                                 mesh_smooth_type='FACE', colors_type='SRGB', add_leaf_bones=False, bake_anim=False,
                                 apply_scale_options='FBX_SCALE_UNITS', path_mode='STRIP')
        bpy.data.objects.remove(o)
        n += 1
    bpy.data.collections.remove(tmp_coll)
    mats = {}
    for o in meshes.values():
        for m in o.data.materials:
            if m and m.node_tree and m.name not in mats:
                b = m.node_tree.nodes.get("Principled BSDF")
                if b:
                    mats[m.name] = dict(base=list(b.inputs["Base Color"].default_value)[:3], roughness=b.inputs["Roughness"].default_value,
                                        metallic=b.inputs["Metallic"].default_value, uses_vertex_color=bool(m.node_tree.nodes.get("vc") or any(nd.type == 'VERTEX_COLOR' for nd in m.node_tree.nodes)),
                                        emission=list(b.inputs["Emission Color"].default_value)[:3], emission_strength=b.inputs["Emission Strength"].default_value)
    data = dict(biome=biome, units="meters", coords="Unity (Y-up, left-handed), already converted",
                fbx_import_note="Import FBX with Bake Axis Conversion ON, scale factor 1.",
                prefabs=sorted(meshes.keys()), placements=layout, lights=lights, materials=mats)
    json.dump(data, open(os.path.join(outdir, biome + "_layout.json"), "w"), indent=1)
    print("export:", biome, "fbx new", n, "prefabs", len(meshes), "placements", len(layout), "lights", len(lights))
