import tree, importlib; importlib.reload(tree)
nuke_coll("TREE")
turf = bpy.data.objects["Isle_Hero_Turf"]
trunk, ends = tree.build_tree("Tree_Hero", base=(-1.5, 1.5), seed=3, ground_objs=[turf], height=12.5)
can = tree.build_canopy("Tree_Hero_Canopy", ends, seed=5)
cam_look((40, -36, 12), (0, 0, 2), lens=28)
print(render("t08_tree.png", pct=50, samples=32))
