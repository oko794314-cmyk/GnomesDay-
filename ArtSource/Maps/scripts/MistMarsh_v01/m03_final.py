import tod, marsh, importlib
importlib.reload(tod); importlib.reload(marsh)
sc = bpy.context.scene
H = marsh.H
gm = bpy.data.materials["M_LanternGlow"].node_tree.nodes["Principled BSDF"]
gm.inputs["Emission Color"].default_value = (1.0, 0.42, 0.08, 1)
gm.inputs["Base Color"].default_value = (1.0, 0.5, 0.15, 1)
tod.PRESETS["night"]["lantern"] = 9.0
tod.PRESETS["day"]["lantern"] = 3.0
CC = bpy.data.collections["MM_CAMERAS"]
def cam(name, loc, tgt, lens):
    c = bpy.data.objects.get(name) or new_obj(name, bpy.data.cameras.new(name), CC)
    c.data.clip_end = 3000
    cam_look(loc, tgt, lens=lens, name=name)
    return c
shots = [("MM_Cam_Path", None, None, None, [("01_path_day", 0.0), ("02_path_dusk", 0.55), ("03_path_night", 1.0)]),
         ("MM_Cam_Wide", (-34, -22, 17), (4, 30, 2), 24, [("04_wide_day", 0.0), ("05_wide_night", 1.0)]),
         ("MM_Cam_Willow", (-2.5, 9.0, 1.2), (-12, 24, 3.5), 22, [("06_willow_night", 1.0)])]
for name, loc, tgt, lens, outs in shots:
    c = bpy.data.objects[name] if loc is None else cam(name, loc, tgt, lens)
    sc.camera = c
    for fn, n in outs:
        tod.apply(sc, n)
        print(render(fn + ".png", pct=100, samples=48))
sc.camera = bpy.data.objects["MM_Cam_Path"]
tod.apply(sc, 0.0)
tod.export_presets(h.ROOT + "/MistMarsh_time_of_day.json")
