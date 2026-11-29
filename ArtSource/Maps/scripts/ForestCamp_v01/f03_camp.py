import forest, campkit, camp, props, tree, flora, importlib
for m in (tree, props, camp, forest, campkit, flora): importlib.reload(m)
from mathutils import Vector
import random
exec(open(h.ROOT + "/scripts/f01_scene.py", encoding="utf-8").read())
for cn in ("FC_CAMP", "FC_KIT_CAMP", "FC_KIT_PROPS"):
    nuke_coll(cn)
for o in list(bpy.data.collections["KIT_PROPS"].objects):
    if o.name.startswith("FC_") or o.name.startswith("SM_FireLog."):
        bpy.data.objects.remove(o)
if bpy.data.materials.get("M_Flame"):
    bpy.data.materials["M_Flame"].node_tree.nodes["Emission"].inputs["Strength"].default_value = 3.5
C = coll("FC_CAMP")
H = forest.H
gz = lambda x, y: H(x, y)

# --- kit pieces
campkit.leaf_mesh()
stump = campkit.stump_mesh()
stump_s = campkit.stump_mesh("FC_SM_StumpSmall", R=0.38, Hh=0.45, seed=3)
barrel = campkit.barrel_mesh()
crate = campkit.crate_mesh()
mug = campkit.mug_mesh()
fpebs = [o for o in bpy.data.collections["FC_KIT_ROCKS"].objects][:4]

# --- the camp
fx, fy = 0.5, 0.5
camp.campfire("FC_Campfire", C, (fx, fy, gz(fx, fy) - 0.05), fpebs)
for o in bpy.data.objects["FC_Campfire"].children:
    if o.name.startswith("FC_Campfire_st"):
        o.scale = (o.scale.x * 0.07, o.scale.y * 0.07, o.scale.z * 0.07)   # warm boulders are large: shrink to stones
campkit.cook_tripod("FC_CookTripod", C, (fx, fy, gz(fx, fy)), rot=0.3)
campkit.leaf_tent("FC_Tent_A", C, (-4.4, 0.8, gz(-4.4, 0.8) - 0.05), rot=-0.05, seed=1)
campkit.leaf_tent("FC_Tent_B", C, (-2.2, 5.4, gz(-2.2, 5.4) - 0.05), rot=math.radians(-65), seed=2, L=2.4, W=2.3, H=1.9)
campkit.backpack("FC_Backpack", C, (-1.6, -2.0, gz(-1.6, -2.0) - 0.02), rot=0.7)
for i, (x, y, s) in enumerate([(3.0, -1.5, stump), (-1.3, -3.4, stump_s), (3.2, 2.4, stump), (-6.6, -1.6, stump_s)]):
    campkit.inst(s, f"FC_StumpSeat_{i}", C, loc=(x, y, gz(x, y) - 0.05), rot=(0, 0, i * 1.7))
campkit.inst(mug, "FC_Mug", C, loc=(3.0, -1.5, gz(3.0, -1.5) + 0.56))
campkit.inst(barrel, "FC_Barrel", C, loc=(-6.2, 0.4, gz(-6.2, 0.4) - 0.05))
campkit.inst(crate, "FC_Crate", C, loc=(-6.4, -0.6, gz(-6.4, -0.6) - 0.05), rot=(0, 0, 0.4))
campkit.inst(crate, "FC_Crate2", C, loc=(-6.4, -0.6, gz(-6.4, -0.6) + 0.55), rot=(0, 0, 0.9), sc=(0.7, 0.7, 0.7))
campkit.acorn_banner("FC_Banner", C, (-5.8, 3.4, gz(-5.8, 3.4)), rot=math.radians(-20))
for i, (x, y) in enumerate([(4.2, 4.6), (-0.6, 9.2), (-4.6, 18.5)]):
    props.lantern(f"FC_Lantern_{i}", C, (x, y, gz(x, y) - 0.05), rot=random.Random(i).uniform(0, 6), seed=i)
campkit.rope_fence("FC_Fence", C, [(7.6, -6), (8.2, -2), (8.4, 2), (8.0, 6), (7.4, 10)], gz)
# the acorn that just fell: lodged in a little crater, tilted
ax, ay = 4.8, -4.4
campkit.acorn("FC_Acorn", C, (ax, ay, gz(ax, ay) + 0.32), rot=(0.5, 0.25, 0.8), size=1.0)
# stepping stones along the path
r = random.Random(4)
pts = tree.catmull(forest.PATH, 4)
for i, p in enumerate(pts[1::2]):
    x, y = p.x + r.uniform(-.25, .25), p.y + r.uniform(-.25, .25)
    o = campkit.inst(r.choice(fpebs), f"FC_Step_{i}", C, loc=(x, y, gz(x, y) - 0.12), rot=(0, 0, r.uniform(0, 6)), sc=(0.32, 0.28, 0.06))
print("camp built")
cam_look((-1, -11, 1.6), (2, 12, 2.5), lens=24, name="FC_Cam")
print(render("t05_camp.png", pct=50, samples=24))
cam_look((1.5, -5.5, 1.3), (-3, 3, 1.0), lens=26, name="FC_Cam")
print(render("t05_campclose.png", pct=50, samples=24))
