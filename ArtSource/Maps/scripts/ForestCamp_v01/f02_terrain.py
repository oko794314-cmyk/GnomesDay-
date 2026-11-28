import forest, rocks, isle2, tree, importlib
for m in (rocks, isle2, tree, forest): importlib.reload(m)
exec(open(h.ROOT + "/scripts/f01_scene.py", encoding="utf-8").read())
nuke_coll("FC_TERRACES")
kit = list(bpy.data.collections["FC_KIT_ROCKS"].objects)
# cliff ridges, stepping up away from camp; the stream valley cuts between them
RID = [("FC_Ridge_1", (-14, 42), (-46, 34), (6, 46), 7, 61, 7, 11, 8),
       ("FC_Ridge_2", (34, 58), (20, 56), (60, 66), 10, 62, 7, 11, 8),
       ("FC_Ridge_3", (-18, 80), (-60, 74), (12, 86), 16, 63, 9, 13, 12),
       ("FC_Ridge_4", (30, 106), (4, 104), (70, 112), 24, 64, 10, 15, 14)]
for nm, ctr, a, b, hh, sd, rmin, rmax, back in RID:
    lob = forest.ridge_lobes((a[0] - ctr[0], a[1] - ctr[1]), (b[0] - ctr[0], b[1] - ctr[1]), sd, rmin, rmax, back)
    forest.plateau(nm, (ctr[0], ctr[1], forest.H(*ctr) + hh), 10.0, hh, sd, kit, lobes=lob, count=900)
cam_look((-60, -50, 40), (5, 50, 5), lens=24, name="FC_Cam")
print(render("t03_overview.png", pct=50, samples=24))
cam_look((-7, -14, 2.2), (6, 30, 6), lens=24, name="FC_Cam")
print(render("t03_terrain.png", pct=50, samples=24))
