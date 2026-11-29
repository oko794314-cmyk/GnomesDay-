import fkit3, importlib
importlib.reload(fkit3)
from mathutils import Vector
sc = bpy.context.scene
nuke_coll("FB_KIT"); nuke_coll("FB_GALLERY")
K = {}
K["log"] = fkit3.fallen_log()
K["sign"] = fkit3.signpost()
K["hive"] = fkit3.beehive()
K["bird"] = fkit3.birdhouse()
K["well"] = fkit3.well()
K["cart"] = fkit3.cart()
for i in range(3):
    K[f"pump{i}"] = fkit3.pumpkin_mesh(f"FB_SM_Pumpkin_{i}", R=0.3 + 0.08 * i, seed=i)
K["hay"] = fkit3.haybale()
K["bench"] = fkit3.bench()
for i in range(3):
    K[f"stone{i}"] = fkit3.standing_stone(f"FB_SM_StandingStone_{i}", seed=3 + i)
K["crys0"] = fkit3.crystal_cluster("FB_SM_Crystals_0", seed=0)
K["crys1"] = fkit3.crystal_cluster("FB_SM_Crystals_1", seed=1, col=(0.3, 0.5, 1.0))
K["plant"] = fkit3.lantern_string_kit()
K["mc0"] = fkit3.mush_cluster("FB_SM_MushCluster_0", seed=0)
K["mc1"] = fkit3.mush_cluster("FB_SM_MushCluster_1", seed=1, glow=True)
K["giant0"] = fkit3.giant_mushroom("FB_SM_GiantMushroom_0", seed=0)
D = fkit3.dungeon_kit()
K.update({"d_" + k: v for k, v in D.items()})
G = coll("FB_GALLERY")
x = 0.0
for i, (k, o) in enumerate(K.items()):
    g = bpy.data.objects.new("gal_" + k, o.data)
    w = max(o.dimensions.x, o.dimensions.y, 1.0)
    g.location = (x + w / 2, 0, 0)
    x += w + 1.0
    G.objects.link(g)
    print(k, len(o.data.polygons), tuple(round(c, 2) for c in o.dimensions))
CC = coll("FC_CAMERAS")
cam = bpy.data.objects.get("FB_Cam_Gallery") or new_obj("FB_Cam_Gallery", bpy.data.cameras.new("FB_Cam_Gallery"), CC)
cam.data.clip_end = 2000
half = x / 2
# place gallery far from the map, on a flat pad
for o in G.objects:
    o.location.x -= half
    o.location.y += 600
pad = bpy.data.objects.get("FB_GalleryPad")
bpy.ops.mesh.primitive_plane_add(size=1)
pd = bpy.context.active_object
for cc in pd.users_collection: cc.objects.unlink(pd)
G.objects.link(pd); pd.scale = (x + 10, 30, 1); pd.location = (0, 600, 0)
set_mat(pd, bpy.data.materials["FC_M_Ground"])
for part in range(3):
    xs = -half + part * x / 3 + x / 6
    cam_look((xs, 600 - 13, 5), (xs, 600, 0.8), lens=35, name="FB_Cam_Gallery")
    print(render(f"k00_gallery_{part}.png", pct=50, samples=16))
