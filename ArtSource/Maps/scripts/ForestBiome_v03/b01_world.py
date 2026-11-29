# Forest biome v03: one big hand-dressed valley (300 x 680 m).
# Camp -> Mushroom Glade -> Old Mill -> Village Tree -> Ruin Hill (dungeon) -> Crystal Grotto -> Waterfall Lake -> Lookout (exit)
import route, fkit3, fland3, campkit, camp, props, tree, flora, forest, marsh, importlib
for m in (tree, props, camp, forest, campkit, flora, marsh, route, fkit3, fland3): importlib.reload(m)
from mathutils import Vector, noise, Matrix
import random, json
sc = bpy.context.scene
assert sc.name == "ForestCamp", sc.name
_keep = {}
for nm in ("FC_Tree_Giant", "FC_Tree_Giant_Canopy", "FC_Tree_Autumn", "FC_Tree_Autumn_Canopy"):
    o = bpy.data.objects.get(nm)
    if o and not bpy.data.objects.get("FB_SM_" + nm):
        kc = coll("FB_KIT_KEEP"); kc.hide_render = True
        new_obj("FB_SM_" + nm, o.data, kc)
    if bpy.data.objects.get("FB_SM_" + nm):
        _keep[nm] = bpy.data.objects["FB_SM_" + nm]
for cn in ("FC_TERRAIN", "FC_TERRACES", "FC_CAMP", "FC_TREES", "FC_FLORA", "FC_WATER", "FC_ROUTE", "FC_MARKERS",
           "FB_WORLD", "FB_PROPS", "FB_DUNGEON", "FB_VILLAGE", "FB_GALLERY"):
    nuke_coll(cn)
CFG = dict(seed=21,
           terraces=[(190, 8, 12), (370, 10, 14), (515, 12, 12)],
           side_x=128, side_h=34, base_noise=1.4, corridor=3.0,
           hills=[(-52, 332, 40, 17, 0.78), (12, 598, 34, 12, 0.55), (70, 250, 30, 9, 0.4), (-80, 150, 35, 10, 0.4)],
           ponds=[(0, 478, 30, 3.2, ), (-36, 70, 8, 1.0), (40, 40, 10, 1.2)],
           route=[(0, -6), (2, 14), (-6, 40), (-18, 66), (-14, 92), (4, 112), (18, 130), (24, 152), (16, 176), (4, 200),
                  (0, 222), (-8, 252), (-20, 276), (-30, 296), (-18, 318), (-2, 340), (12, 362), (26, 384), (36, 406),
                  (30, 430), (14, 450), (-14, 466), (-24, 492), (-16, 520), (0, 540), (10, 562), (12, 584), (10, 604)],
           stream=[(-46, 660), (-30, 600), (-14, 548), (-4, 520), (2, 496), (22, 452), (46, 412), (44, 360), (38, 300),
                   (30, 230), (36, 160), (30, 140), (14, 112), (10, 62), (20, 10), (28, -70)])
R = route.Route(CFG)
H = R.H
XR, YR = (-150, 150), (-60, 625)
json.dump(CFG, open(h.ROOT + "/scripts/bcfg.json", "w"))
exec(open("C:/Users/182ze/Downloads/GnomesDay_Maps/ForestCamp_v02/scripts/fv2_palette.py", encoding="utf-8").read())
W = coll("FB_WORLD")
gnd = R.ground("FC_Ground", XR, YR, 1.0, W, palette)
set_mat(gnd, bpy.data.materials["FC_M_Ground"])
bd, Hb = route.backdrop(R, "FC_Backdrop_noclimb", XR, YR, (-330, 330), (-240, 820), 4.0, W, palette, wall_h=70)
set_mat(bd, bpy.data.materials["FC_M_Ground"])
wr = R.water_ribbon("FC_Stream_water", W, width=3.4)
set_mat(wr, bpy.data.materials["FC_M_Stream"])
lake = marsh.marsh_water("FB_Lake_water", W, size=(64, 64), center=(0, 478))
lake.location.z = R.raw(0, 478) + 2.6
print("terrain", len(gnd.data.vertices))
fk = list(bpy.data.collections["FC_KIT_ROCKS"].objects)
RK = coll("FC_TERRACES")
route.dress_cliffs(R, fk, RK, "FC_CliffRock_", XR, YR, step=2.4, min_slope=1.05, seed=3, keep_path=4.5, embed=0.62, maxn=4200)
# ---------------------------------------------------------------- kit (built here so the file carries it)
nuke_coll("FB_KIT")
KT = {}
KT["log"] = fkit3.fallen_log(); KT["sign"] = fkit3.signpost(); KT["hive"] = fkit3.beehive(); KT["bird"] = fkit3.birdhouse()
KT["well"] = fkit3.well(); KT["cart"] = fkit3.cart(); KT["hay"] = fkit3.haybale(); KT["bench"] = fkit3.bench()
KT["pump"] = [fkit3.pumpkin_mesh(f"FB_SM_Pumpkin_{i}", R=0.3 + 0.08 * i, seed=i) for i in range(3)]
KT["stone"] = [fkit3.standing_stone(f"FB_SM_StandingStone_{i}", seed=3 + i) for i in range(3)]
KT["crys"] = [fkit3.crystal_cluster("FB_SM_Crystals_0", seed=0), fkit3.crystal_cluster("FB_SM_Crystals_1", seed=1, col=(0.3, 0.5, 1.0)),
              fkit3.crystal_cluster("FB_SM_Crystals_2", seed=2, col=(0.75, 0.3, 0.95))]
KT["paper"] = fkit3.lantern_string_kit()
KT["mc"] = [fkit3.mush_cluster("FB_SM_MushCluster_0", seed=0), fkit3.mush_cluster("FB_SM_MushCluster_1", seed=1)]
KT["mcg"] = [fkit3.mush_cluster("FB_SM_MushGlow_0", seed=2, glow=True), fkit3.mush_cluster("FB_SM_MushGlow_1", seed=3, glow=True)]
KT["giant"] = [fkit3.giant_mushroom("FB_SM_GiantMushroom_0", seed=0), fkit3.giant_mushroom("FB_SM_GiantMushroom_1", seed=1, glow=False)]
DK = fkit3.dungeon_kit()
lan = props.lantern("FB_tmpLantern", fkit3.KIT(), (0, 0, 0))
lparts = [o for o in lan.children if o.type == 'MESH']
for o in lparts: o.parent = None
KT["lantern"] = fkit3.join("FB_SM_LanternPost", lparts)
bpy.data.objects.remove(lan)
for o in list(bpy.data.objects):
    if o.name.startswith("FB_tmpLantern"): bpy.data.objects.remove(o)
print("kit ok")
P = coll("FB_PROPS")
r = random.Random(7)


def put(src, name, x, y, rz=None, s=1.0, sink=0.0, z=None, c=None):
    zz = (H(x, y) if z is None else z) - sink
    return fland3.place(src, name, c or P, (x, y, zz), (0, 0, r.uniform(0, 6.28) if rz is None else rz), (s, s, s))


def rp(i):
    i = max(0, min(len(R.rpts) - 1, i))
    return R.rpts[i], R.rz[i]


def side_of_route(i, off):
    p, z = rp(i)
    q, _ = rp(i + 2)
    d = (q - p); d.z = 0; d.normalize()
    sd = Vector((-d.y, d.x, 0))
    return p + sd * off, math.atan2(d.y, d.x)


def route_index_near(x, y):
    return min(range(len(R.rpts)), key=lambda i: (R.rpts[i].x - x) ** 2 + (R.rpts[i].y - y) ** 2)


def clear(x, y, rad):
    """keep the walk corridor free"""
    return R.path_dist(x, y) > rad and R.stream_dist(x, y) > 2.5


# ---------------------------------------------------------------- Z0 camp (re-placed on the new ground)
C = coll("FC_CAMP")
campkit.leaf_mesh()
stump = campkit.stump_mesh(); stump_s = campkit.stump_mesh("FC_SM_StumpSmall", R=0.38, Hh=0.45, seed=3)
barrel = campkit.barrel_mesh(); crate = campkit.crate_mesh(); mug = campkit.mug_mesh()
camp.campfire("FC_Campfire", C, (0.5, 0.5, H(0.5, 0.5) - 0.05), fk[:4])
for o in bpy.data.objects["FC_Campfire"].children:
    if o.name.startswith("FC_Campfire_st"):
        o.scale = (0.11, 0.1, 0.12); o.name += "_nocol"
campkit.cook_tripod("FC_CookTripod", C, (0.5, 0.5, H(0.5, 0.5)), rot=0.3)
campkit.leaf_tent("FC_Tent_A", C, (-5.0, 0.8, H(-5.0, 0.8) - 0.05), rot=-0.05, seed=1)
campkit.leaf_tent("FC_Tent_B", C, (-3.0, -5.2, H(-3.0, -5.2) - 0.05), rot=math.radians(60), seed=2, L=2.4, W=2.3, H=1.9)
campkit.backpack("FC_Backpack", C, (-2.0, -2.2, H(-2.0, -2.2) - 0.02), rot=0.7)
for i, (x, y, s_) in enumerate([(3.4, -1.8, stump), (-1.6, -3.6, stump_s), (3.6, 2.6, stump), (-7.0, -1.8, stump_s)]):
    campkit.inst(s_, f"FC_StumpSeat_{i}", C, loc=(x, y, H(x, y) - 0.05), rot=(0, 0, i * 1.7))
campkit.inst(barrel, "FC_Barrel", C, loc=(-6.8, 0.6, H(-6.8, 0.6) - 0.05))
campkit.inst(crate, "FC_Crate", C, loc=(-7.0, -0.6, H(-7.0, -0.6) - 0.05), rot=(0, 0, 0.4))
campkit.acorn_banner("FC_Banner", C, (-6.4, 3.6, H(-6.4, 3.6)), rot=math.radians(-20))
campkit.acorn("FC_Acorn", C, (5.2, -3.6, H(5.2, -3.6) + 0.32), rot=(0.5, 0.25, 0.8), size=1.0)
for k, (x, y) in enumerate(((-9, -4), (-8.5, -2.5), (-10, -3.3))):
    put(KT["pump"][k], f"FB_Pumpkin_camp{k}", x, y)
put(KT["log"], "FB_Log_camp", 7.5, 3.0, rz=1.2)
put(KT["sign"], "FB_Sign_camp", 2.8, 9.0, rz=1.6)
put(KT["bench"], "FB_Bench_camp", -2.5, 4.2, rz=0.3)
# ---------------------------------------------------------------- Z1 mushroom glade
gx, gy = -24, 70
for k in range(7):
    a = 2 * math.pi * k / 7 + 0.3
    x, y = gx + math.cos(a) * 13, gy + math.sin(a) * 11
    if clear(x, y, 4.0):
        put(KT["giant"][k % 2], f"FB_GiantMush_{k}", x, y, s=r.uniform(0.8, 1.4), sink=0.1)
for k in range(28):                              # fairy ring
    a = 2 * math.pi * k / 28
    x, y = gx + 3 + math.cos(a) * 4.2, gy + 2 + math.sin(a) * 4.2
    put(KT["mcg"][k % 2], f"FB_FairyRing_{k}", x, y, s=0.7)
for k in range(5):
    a = 2 * math.pi * k / 5
    put(KT["stone"][k % 3], f"FB_GladeStone_{k}", gx + 3 + math.cos(a) * 7.5, gy + 2 + math.sin(a) * 7.5, rz=a, s=0.75, sink=0.3)
# ---------------------------------------------------------------- Z2 old mill on the stream
mill = fland3.mill_house()
wheel = fland3.water_wheel()
si = min(range(len(R.spts)), key=lambda i: (R.spts[i].x - 33) ** 2 + (R.spts[i].y - 146) ** 2)
sp = R.spts[si]; sq = R.spts[min(si + 2, len(R.spts) - 1)]
sd = (sq - sp); sd.z = 0; sd.normalize()
yaw = math.atan2(sd.y, sd.x)
side = Vector((-sd.y, sd.x, 0))
mpos = sp + side * 7.0
mz = H(mpos.x, mpos.y)
mill.location = (mpos.x, mpos.y, mz - 0.3); mill.rotation_euler = (0, 0, yaw)
MV = coll("FB_VILLAGE")
for c_ in list(mill.users_collection): c_.objects.unlink(mill)
MV.objects.link(mill)
for c_ in list(wheel.users_collection): c_.objects.unlink(wheel)
MV.objects.link(wheel)
wp = sp + side * 3.2
wheel.location = (wp.x, wp.y, R.sz[si] + 1.2)
wheel.rotation_euler = (math.pi / 2, 0, yaw)
for k in range(3):
    put(KT["hay"], f"FB_Hay_{k}", mpos.x - sd.x * (5 + k * 1.3) + side.x * 2, mpos.y - sd.y * (5 + k * 1.3) + side.y * 2, rz=yaw)
put(KT["cart"], "FB_Cart_mill", mpos.x + sd.x * 6, mpos.y + sd.y * 6, rz=yaw + 0.6)
# ---------------------------------------------------------------- Z3 village tree
vx, vy = 6, 238
vt, ve = tree.build_tree("FB_VillageTree", base=(0, 0), seed=77, ground_objs=[gnd], height=12.5, c=MV)
vc = tree.build_canopy("FB_VillageTree_Canopy", ve, seed=78, c=MV)
for o in (vt, vc):
    o.scale = (2.4, 2.4, 2.4)
    o.location = (vx, vy, H(vx, vy) - 1.8)
bpy.context.view_layer.update()
dg = bpy.context.evaluated_depsgraph_get()


def trunk_hit(a, z):
    d = Vector((math.cos(a), math.sin(a), 0))
    hit = sc.ray_cast(dg, Vector((vx, vy, z)) + d * 30, -d)
    if hit[0] and hit[4] == vt:
        return hit[1], hit[2]
    return None, None


# spiral stair of planks around the trunk up to a ring deck
plank = bpy.data.objects.get("SM_Plank_0") or props.plank_mesh("SM_Plank_0", L=1.7, seed=1)
z0 = H(vx, vy)
steps = 70
for k in range(steps):
    a = -1.2 + k * 0.16
    z = z0 + 0.25 + k * 0.17
    p, n = trunk_hit(a, z)
    if p is None:
        continue
    out = Vector((math.cos(a), math.sin(a), 0))
    c_ = p + out * 0.95
    fland3.place(plank, f"FB_VStair_{k:02d}", MV, (c_.x, c_.y, z), (0, 0, a))
deck_z = z0 + 0.25 + steps * 0.17
for k in range(48):
    a = 2 * math.pi * k / 48
    p, n = trunk_hit(a, deck_z)
    if p is None:
        continue
    out = Vector((math.cos(a), math.sin(a), 0))
    for ring in (0.9, 2.4):
        c_ = p + out * ring
        fland3.place(plank, f"FB_VDeck_{k:02d}", MV, (c_.x, c_.y, deck_z), (0, 0, a), (1.0, 1.4, 1.0))
# round doors + glowing windows on the trunk
dmesh = fkit3.box("FB_SM_RoundDoor", (1.4, 0.25, 2.3), (0, 0, 1.15))
fkit3.paint(dmesh, fkit3.wood_paint((0.30, 0.12, 0.05)))
set_mat(dmesh, fkit3.vm("FB_M_Wood", 0.8))
dmesh = fkit3.join("FB_SM_RoundDoor", [dmesh])
wmesh = fkit3.lathe_o("FB_SM_TreeWindow", [(0, 0.06), (0.42, 0.06), (0.42, -0.06), (0, -0.06)], seg=20)
fkit3.paint(wmesh, lambda p, n: (1.0, 0.65, 0.3))
set_mat(wmesh, fkit3.vm("FB_M_WindowGlow", 0.4, emit=(1.0, 0.55, 0.2), emit_str=3.0))
wmesh = fkit3.join("FB_SM_TreeWindow", [wmesh])
for k, a in enumerate((-1.6, 0.4, 2.3)):
    p, n = trunk_hit(a, z0 + 1.2)
    if p is not None:
        fland3.place(dmesh, f"FB_VDoor_{k}", MV, (p.x, p.y, z0 - 0.05), (0, 0, a + math.pi / 2))
for k in range(9):
    a = k * 1.3
    z = z0 + 3 + (k % 4) * 3.5
    p, n = trunk_hit(a, z)
    if p is not None:
        fland3.place(wmesh, f"FB_VWindow_{k}", MV, (p.x, p.y, z), (math.pi / 2, 0, a + math.pi / 2))
# houses ring, well, market, lantern strings
import props as PR
houses = []
for k, a in enumerate((0.8, 2.0, 3.6, 4.9)):
    x, y = vx + math.cos(a) * 24, vy + math.sin(a) * 22
    if not clear(x, y, 5.0):
        continue
    PR.gnome_house(f"FB_House_{k}", (x, y, H(x, y) - 0.15), rot=a + math.pi, c=MV, seed=20 + k)
    houses.append(Vector((x, y, H(x, y))))
put(KT["well"], "FB_Well_village", vx + 14, vy - 10, rz=0.4)
put(KT["cart"], "FB_Cart_market", vx - 15, vy - 8, rz=1.0)
for k in range(6):
    put(KT["pump"][k % 3], f"FB_Pumpkin_mkt{k}", vx - 14 + r.uniform(-2, 2), vy - 11 + r.uniform(-1.5, 1.5))
for k in range(4):
    put(KT["hive"], f"FB_Hive_{k}", vx + 30 + k * 2.2, vy + 12 + r.uniform(-1, 1), rz=r.uniform(0, 6))
for k in range(5):
    x, y = vx + r.uniform(-30, 30), vy + r.uniform(-28, 28)
    if clear(x, y, 3) and (Vector((x, y)) - Vector((vx, vy))).length > 12:
        put(KT["bird"], f"FB_Birdhouse_{k}", x, y, sink=0.3)
for k, hp in enumerate(houses):        # paper lantern strings from each house to the tree
    a_ = hp + Vector((0, 0, 3.2))
    b_ = Vector((vx, vy, z0 + 6.0)) + (hp - Vector((vx, vy, hp.z))).normalized() * 6.0
    pts = props.catenary(a_, b_, 1.4, 14)
    props.rope(MV, pts, 0.02, f"FB_LanternString_{k}_nocol")
    for j in range(1, 14, 2):
        fland3.place(KT["paper"], f"FB_Paper_{k}_{j}", MV, pts[j] - Vector((0, 0, 0.25)))
# ---------------------------------------------------------------- Z4 ruin hill + dungeon
hx, hy, hrad = -52, 332, 40
ent_dir = Vector((0.35, -1.0, 0)).normalized()          # entrance faces the route (south-east)
yaw_d = math.atan2(-ent_dir.y, -ent_dir.x) - math.pi / 2  # dungeon +Y points into the hill
best = None
for k in range(140):
    q = Vector((hx, hy, 0)) + ent_dir * (hrad * 0.55 + k * 0.25)
    if R.raw(q.x, q.y) < R.raw(hx, hy) - 15:
        best = q; break
mouth = best if best else Vector((hx, hy, 0)) + ent_dir * hrad * 0.95
floor_z = H(mouth.x, mouth.y) + 0.05
DG = coll("FB_DUNGEON")
Wf = fland3.build_dungeon(DG, (mouth.x, mouth.y, floor_z), yaw_d, DK)
# cut the hill face where the corridor enters
bm_cut = 0
gm = gnd.data
Rinv = Matrix.Rotation(-yaw_d, 4, 'Z')
import bmesh
bm = bmesh.new(); bm.from_mesh(gm)
kill = []
for f in bm.faces:
    c_ = f.calc_center_median()
    lp = Rinv @ (c_ - Vector((mouth.x, mouth.y, 0)))
    if abs(lp.x) < 2.2 and -1.0 < lp.y < 58 and floor_z - 0.3 < c_.z < floor_z + 5.4:
        kill.append(f)
bmesh.ops.delete(bm, geom=kill, context='FACES')
bm.to_mesh(gm); bm.free()
print("dungeon mouth", mouth, "floor", floor_z, "cut faces", len(kill))
# ruin dressing around the mouth
marsh.block_kit()
for k in range(5):
    q = mouth + Vector((r.uniform(-14, 14), r.uniform(-14, 4), 0))
    if clear(q.x, q.y, 3) and R.slope(q.x, q.y)[0] < 0.4:
        marsh.ruin_pillar(f"FB_RuinPillar_{k}", DG, (q.x, q.y, H(q.x, q.y) - 0.2), h=r.uniform(1.5, 4.2), seed=40 + k)
marsh.ruin_arch("FB_RuinArch_mouth", DG, (mouth.x, mouth.y, floor_z - 0.25), rot=yaw_d, span=3.8, pier_h=3.2, seed=41)
for k in range(10):
    q = mouth + Vector((r.uniform(-12, 12), r.uniform(-10, 6), 0))
    if clear(q.x, q.y, 2.5):
        put(KT["crys"][k % 3], f"FB_RuinCrystal_{k}", q.x, q.y, s=r.uniform(0.6, 1.2), sink=0.2)
# ---------------------------------------------------------------- Z5 crystal grotto: ring of standing stones + crystals in the cliffs
cx_, cy_ = 52, 400
for k in range(9):
    a = 2 * math.pi * k / 9
    put(KT["stone"][k % 3], f"FB_GrottoStone_{k}", cx_ + math.cos(a) * 9, cy_ + math.sin(a) * 9, rz=a, s=r.uniform(1.0, 1.6), sink=0.4)
n_cr = 0
for k in range(900):
    x, y = r.uniform(-120, 120), r.uniform(300, 600)
    s_, nrm = R.slope(x, y)
    if s_ > 0.9 and R.path_dist(x, y) > 5:
        put(KT["crys"][k % 3], f"FB_CliffCrystal_{n_cr}", x, y, s=r.uniform(0.6, 1.4), sink=0.3)
        n_cr += 1
        if n_cr > 70: break
for k in range(22):
    a = r.uniform(0, 6.28); d = r.uniform(1, 7)
    put(KT["crys"][k % 3], f"FB_GrottoCrystal_{k}", cx_ + math.cos(a) * d, cy_ + math.sin(a) * d, s=r.uniform(0.7, 1.8), sink=0.2)
# ---------------------------------------------------------------- Z6 waterfall lake
WF = coll("FC_WATER")
top = None
for k in range(len(R.spts) - 1):
    if R.sz[k] - R.sz[k + 1] > 0.4 and 500 < R.spts[k].y < 540:
        top = Vector((R.spts[k].x, R.spts[k].y, R.sz[k] - 0.5)); break
if top is not None:
    camp.waterfall("FB_LakeFall", WF, top, (0, -1), width=4.0, drop=max(4, top.z - lake.location.z))
for k in range(14):                          # stepping stones across the lake shallows
    t_ = k / 13
    x, y = -20 + 40 * t_, 466 + 6 * math.sin(t_ * 3)
    if H(x, y) < lake.location.z - 0.1:
        put(fk[k % 4], f"FB_LakeStep_{k}", x, y, s=0.5, z=lake.location.z - 0.15)
for k in range(40):
    a = r.uniform(0, 6.28); d = r.uniform(4, 24)
    x, y = 0 + math.cos(a) * d, 478 + math.sin(a) * d
    if H(x, y) < lake.location.z - 0.2:
        pads = [bpy.data.objects.get(f"MM_SM_LilyPad_{i}") for i in range(3)]
        pads = [p for p in pads if p]
        if pads:
            fland3.place(r.choice(pads), f"FB_Lily_{k}", P, (x, y, lake.location.z + 0.01), (0, 0, r.uniform(0, 6)))
# ---------------------------------------------------------------- Z7 lookout + exit
lx, ly = R.rpts[-6].x, R.rpts[-6].y
for k in range(7):
    a = 2 * math.pi * k / 7
    put(KT["stone"][k % 3], f"FB_LookoutStone_{k}", lx + math.cos(a) * 8, ly + 4 + math.sin(a) * 8, rz=a, sink=0.3)
put(KT["bench"], "FB_Bench_lookout", lx - 2.5, ly + 1.0, rz=math.pi)
end = R.rpts[-3]; endz = R.rz[-3]
d = (R.rpts[-1] - R.rpts[-12]); d.z = 0; d.normalize()
yaw = math.atan2(d.y, d.x) - math.pi / 2
marsh.ruin_arch("FC_ExitArch", P, (end.x, end.y, endz - 0.25), rot=yaw, span=3.6, pier_h=3.0, seed=4)
MK = coll("FC_MARKERS")
def marker(name, loc, size=1.0):
    e = bpy.data.objects.new(name, None); e.location = loc; e.empty_display_size = size; e.empty_display_type = 'CUBE'
    MK.objects.link(e); return e
marker("GD_Spawn", (1.5, -7.5, H(1.5, -7.5) + 0.3))
marker("GD_Exit_MistMarsh", (end.x, end.y, endz + 1.5), 1.5)
glow = bpy.data.materials.get("M_ExitGlow") or mat("M_ExitGlow", (0.6, 0.9, 1.0), rough=0.5, emit=(0.55, 0.85, 1.0), emit_str=4.0)
bpy.ops.mesh.primitive_plane_add(size=1)
pv = bpy.context.active_object
for cc in pv.users_collection: cc.objects.unlink(pv)
P.objects.link(pv); pv.name = "FC_ExitGlow_portal"
pv.scale = (3.4, 4.6, 1); pv.rotation_euler = (math.pi / 2, 0, yaw); pv.location = (end.x, end.y, endz + 2.0)
set_mat(pv, glow); pv.visible_shadow = False
# ---------------------------------------------------------------- route furniture: lanterns, signposts, bridges, logs
lantern = KT["lantern"]
for j, i in enumerate(range(16, len(R.rpts) - 8, 40)):
    q, a = side_of_route(i, 2.3 if j % 2 else -2.3)
    if clear(q.x, q.y, 1.6) or True:
        put(lantern, f"FB_RouteLantern_{j}", q.x, q.y, rz=a + (math.pi if j % 2 else 0))
for j, i in enumerate(range(60, len(R.rpts) - 8, 160)):
    q, a = side_of_route(i, 2.8)
    put(KT["sign"], f"FB_RouteSign_{j}", q.x, q.y, rz=a)
# bridges where the route crosses the stream
for i in range(5, len(R.rpts) - 5):
    p = R.rpts[i]
    if R.stream_dist(p.x, p.y) < 1.0 and R.stream_dist(R.rpts[i - 4].x, R.rpts[i - 4].y) > 1.0:
        a_ = R.rpts[i - 10]; b_ = R.rpts[min(i + 10, len(R.rpts) - 1)]
        props.rope_bridge(f"FB_StreamBridge_{i}", Vector((a_.x, a_.y, R.rz[i - 10] + 0.05)), Vector((b_.x, b_.y, R.rz[min(i + 10, len(R.rpts) - 1)] + 0.05)), sag=0.3, width=1.8, c=P)
# ---------------------------------------------------------------- forest: trees, logs, mushrooms, flora (instanced)
TR = coll("FC_TREES")
pines = [bpy.data.objects[f"FC_SM_Pine_{i}"] for i in range(3)]
def _kitobj(nm):
    return _keep.get(nm)
giant = _kitobj("FC_Tree_Giant"); gcan = _kitobj("FC_Tree_Giant_Canopy")
autumn = _kitobj("FC_Tree_Autumn"); acan = _kitobj("FC_Tree_Autumn_Canopy")
zones = [Vector((0, 0)), Vector((gx, gy)), Vector((mpos.x, mpos.y)), Vector((vx, vy)), Vector((mouth.x, mouth.y)), Vector((cx_, cy_)), Vector((0, 478)), Vector((lx, ly))]
def far_from_zones(x, y, d):
    return all((Vector((x, y)) - z).length > d for z in zones)
placed = []
for k in range(9000):
    x, y = r.uniform(XR[0] + 3, XR[1] - 3), r.uniform(YR[0] + 3, YR[1] - 3)
    if not clear(x, y, 6.0) or not far_from_zones(x, y, 16) or R.slope(x, y)[0] > 0.6:
        continue
    if any((Vector((x, y)) - q).length < 6.0 for q in placed[-400:]):
        continue
    placed.append(Vector((x, y)))
    roll = r.random()
    if roll < 0.05 and giant:
        s_ = r.uniform(0.8, 1.2)
        for src, sfx in ((giant, "t"), (gcan, "c")):
            o = fland3.place(src, f"FB_Broad_{len(placed)}_{sfx}", TR, (x + 15 * s_, y + 6 * s_, H(x, y) - 0.4), (0, 0, 0), (s_, s_, s_))
            o.location = Vector((x, y, H(x, y) - 0.3)) - Vector((-15.0, -6.0, 0)) * s_ * 0  # trunk modelled at (-15,-6)
            o.location = (x - (-15.0) * s_, y - (-6.0) * s_, H(x, y) - 0.4)
    elif roll < 0.08 and autumn:
        s_ = r.uniform(0.7, 1.0)
        for src, sfx in ((autumn, "t"), (acan, "c")):
            fland3.place(src, f"FB_Autumn_{len(placed)}_{sfx}", TR, (x - (-14.0) * s_, y - 22.0 * s_, H(x, y) - 0.4), (0, 0, 0), (s_, s_, s_))
    else:
        s_ = r.uniform(0.65, 1.25)
        fland3.place(r.choice(pines), f"FC_Pine_{len(placed):04d}", TR, (x, y, H(x, y) - 0.3), (0, 0, r.uniform(0, 6.28)), (s_, s_, s_ * r.uniform(0.9, 1.15)))
    if len(placed) > 1500:
        break
print("trees", len(placed))
# backdrop pines
for k in range(9000):
    x, y = r.uniform(-300, 300), r.uniform(-200, 780)
    if XR[0] - 2 < x < XR[1] + 2 and YR[0] - 2 < y < YR[1] + 2: continue
    e = Hb(x + 1, y) - Hb(x - 1, y); f_ = Hb(x, y + 1) - Hb(x, y - 1)
    if math.sqrt(e * e + f_ * f_) / 2 > 0.9: continue
    s_ = r.uniform(0.9, 1.5)
    fland3.place(r.choice(pines), f"FC_BdPine_{k:05d}", TR, (x, y, Hb(x, y) - 0.4), (0, 0, r.uniform(0, 6.28)), (s_, s_, s_))
FL = coll("FC_FLORA")
tufts = [o for o in bpy.data.objects if o.name.startswith("SM_Tuft_") and o.type == 'MESH']
flowers = [o for o in bpy.data.objects if o.name.startswith("SM_Flower_") and o.type == 'MESH']
bushes = [o for o in bpy.data.objects if o.name.startswith("SM_Bush_") and o.type == 'MESH']
ferns = [o for o in bpy.data.objects if o.name.startswith("FC_SM_Fern_") and o.type == 'MESH']
def scat(srcs, n, prefix, smin, smax, cond, seed, sink=0.03):
    q = random.Random(seed); k = 0
    for i in range(n):
        x, y = q.uniform(*XR), q.uniform(*YR)
        if not cond(x, y, q): continue
        s_ = q.uniform(smin, smax)
        fland3.place(q.choice(srcs), f"{prefix}{k:05d}", FL, (x, y, H(x, y) - sink), (0, 0, q.uniform(0, 6.28)), (s_, s_, s_))
        k += 1
    return k
def meadow(x, y, q, pd=1.8):
    if not clear(x, y, pd): return False
    return R.slope(x, y)[0] < 0.7 and (noise.noise(Vector((x, y, 0)) * 0.1) * 0.5 + 0.5) > q.random() * 0.75
print("grass", scat(tufts, 60000, "FC_g", 0.45, 0.8, meadow, 1))
print("ferns", scat(ferns, 7000, "FC_fern", 0.6, 1.1, lambda x, y, q: meadow(x, y, q, 2.5), 2))
print("flowers", scat(flowers, 8000, "FC_fl", 0.9, 1.4, meadow, 3))
print("bushes", scat(bushes, 1200, "FC_bu", 0.7, 1.3, lambda x, y, q: meadow(x, y, q, 3.5), 4, sink=0.15))
print("logs", scat([KT["log"]], 400, "FB_Log_", 0.7, 1.2, lambda x, y, q: meadow(x, y, q, 4.0) and q.random() < 0.4, 5, sink=0.2))
print("mush", scat(KT["mc"] + KT["mcg"], 3000, "FB_Mush_", 0.7, 1.4, lambda x, y, q: meadow(x, y, q, 2.0) and q.random() < 0.3, 6))
print("giantmush", scat(KT["giant"], 300, "FB_GMush_", 0.5, 1.0, lambda x, y, q: meadow(x, y, q, 5.0) and q.random() < 0.25, 7, sink=0.1))
print("pumpkins", scat(KT["pump"], 400, "FB_Pump_", 0.8, 1.3, lambda x, y, q: meadow(x, y, q, 2.5) and q.random() < 0.15, 8))
print("stones", scat(KT["stone"], 300, "FB_Stand_", 0.6, 1.1, lambda x, y, q: meadow(x, y, q, 4.0) and q.random() < 0.15, 9, sink=0.3))
ff = bpy.data.objects.get("MM_Fireflies")
marsh.H = H
fireflies = marsh.fireflies("FB_Fireflies", P, 2500, (XR, YR), (0.5, 3.5), seed=5)
bpy.data.materials["MM_M_Firefly"].node_tree.nodes["Principled BSDF"].inputs["Emission Color"].default_value = (0.85, 1.0, 0.35, 1)
for e in bpy.data.collections["FC_SKYGOAL"].objects:
    e.location = (-40, 1050, 260); e.scale = (3.2, 3.2, 3.2)
bad = route.walk_check(R)
CC = bpy.data.collections["FC_CAMERAS"]
def cam(name, loc, tgt, lens):
    c = bpy.data.objects.get(name) or new_obj(name, bpy.data.cameras.new(name), CC)
    c.data.clip_end = 4000
    return cam_look(loc, tgt, lens=lens, name=name)
cam("FC_Cam_Camp", (14, -14, 6 + H(14, -14)), (-4, 6, 1 + H(-4, 6)), 24)
cam("FC_Cam_Overview", (-200, -120, 200), (0, 280, 10), 24)
cam("FB_Cam_Glade", (gx + 18, gy - 16, H(gx + 18, gy - 16) + 2.0), (gx, gy, H(gx, gy) + 2.5), 24)
cam("FB_Cam_Mill", (mpos.x - side.x * 2 - sd.x * 16, mpos.y - side.y * 2 - sd.y * 16, mz + 3), (mpos.x, mpos.y, mz + 3), 26)
cam("FB_Cam_Village", (vx + 30, vy - 30, H(vx + 30, vy - 30) + 4), (vx, vy, z0 + 9), 24)
cam("FB_Cam_Dungeon", tuple(Wf(0, 14, 1.6)), tuple(Wf(0, 22, 1.2)), 22)
cam("FB_Cam_Lake", (18, 452, lake.location.z + 3), (-4, 500, lake.location.z + 6), 24)
for nm, fn in (("FC_Cam_Overview", "w_overview"), ("FC_Cam_Camp", "w_camp"), ("FB_Cam_Glade", "w_glade"), ("FB_Cam_Mill", "w_mill"),
               ("FB_Cam_Village", "w_village"), ("FB_Cam_Dungeon", "w_dungeon"), ("FB_Cam_Lake", "w_lake")):
    sc.camera = bpy.data.objects[nm]
    print(render(fn + ".png", pct=50, samples=24))
sc.camera = bpy.data.objects["FC_Cam_Camp"]
