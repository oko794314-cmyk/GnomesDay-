# Forest biome v03 landmarks: water mill with turning wheel, the giant village tree (stairs, decks, doors,
# glowing windows, lantern strings) and a stone dungeon built from the fkit3 dungeon kit.
import bpy, bmesh, math, random
from mathutils import Vector, Matrix, Euler, noise
from h import *
import tree as T
import fkit3 as K


def place(src, name, c, loc, rot=(0, 0, 0), sc=(1, 1, 1)):
    o = bpy.data.objects.new(name, src.data)
    o.location = loc
    o.rotation_euler = rot
    o.scale = sc if isinstance(sc, (tuple, list)) else (sc, sc, sc)
    c.objects.link(o)
    return o


# ---------------------------------------------------------------- mill
def mill_house(name="FB_Mill"):
    parts = []
    base = K.box(name + "_base", (6.0, 5.0, 2.6), (0, 0, 1.0))
    K.paint(base, K.stone_paint(11, 0.5)); set_mat(base, K.vm("FB_M_Stone", 0.85)); parts.append(base)
    upper = K.box(name + "_upper", (6.2, 5.2, 3.0), (0, 0, 3.8), clay=False)
    bm = bmesh.new(); bm.from_mesh(upper.data)
    bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=14, use_grid_fill=True)
    bm.to_mesh(upper.data); bm.free()

    def timber(p, n):
        # local coords: x -3.1..3.1, y -2.6..2.6, z -1.5..1.5
        edge_x = abs(abs(p.x) - 3.05) < 0.22
        edge_y = abs(abs(p.y) - 2.55) < 0.22
        corner = edge_x and edge_y
        sill = abs(p.z + 1.42) < 0.13 or abs(p.z - 1.42) < 0.13
        post = (abs(p.x) < 0.12 and abs(p.y) > 2.5) or (abs(p.y) < 0.12 and abs(p.x) > 3.0)
        brace = abs(abs(p.x) - 1.6 - p.z * 0.55) < 0.1 and abs(p.y) > 2.5
        if corner or sill or post or brace:
            return (0.14, 0.08, 0.04)
        t = 0.9 + 0.1 * noise.noise(p * 3)
        return (0.86 * t, 0.79 * t, 0.64 * t)          # lime plaster
    K.paint(upper, timber); set_mat(upper, K.vm("FB_M_Plaster", 0.85)); parts.append(upper)
    for s in (-1, 1):
        rf = K.box(name + "_roof", (7.2, 3.9, 0.22), (0, s * 1.5, 6.55), rot=(-s * math.radians(42), 0, 0))
        K.paint(rf, lambda p, n: lerp((0.30, 0.08, 0.04), (0.50, 0.16, 0.07), 0.5 + 0.5 * math.sin(p.y * 22)))
        set_mat(rf, K.vm("FB_M_Roof", 0.7)); parts.append(rf)
    for xs in (-3.05, 3.05):                            # triangular gables, plain plaster
        bm = bmesh.new()
        vs = [bm.verts.new(v) for v in ((xs, -2.6, 5.3), (xs, 2.6, 5.3), (xs, 0.0, 7.7))]
        f = bm.faces.new(vs)
        ex = bmesh.ops.extrude_face_region(bm, geom=[f])
        for v in [e for e in ex['geom'] if isinstance(e, bmesh.types.BMVert)]:
            v.co.x -= math.copysign(0.2, xs)
        me = bpy.data.meshes.new(name + "_gable"); bm.to_mesh(me); bm.free()
        g = new_obj(name + "_gable", me, K.KIT())
        K.paint(g, lambda p, n: (0.82, 0.74, 0.58)); set_mat(g, K.vm("FB_M_Plaster", 0.85)); parts.append(g)
    ch = K.box(name + "_chimney", (0.8, 0.8, 2.6), (-1.8, -1.2, 7.4))
    K.paint(ch, K.stone_paint(12, 0.3)); set_mat(ch, K.vm("FB_M_Stone", 0.85)); parts.append(ch)
    door = K.box(name + "_door", (1.3, 0.25, 2.2), (1.2, -2.55, 1.1))
    K.paint(door, K.wood_paint((0.28, 0.14, 0.06))); set_mat(door, K.vm("FB_M_Wood", 0.8)); parts.append(door)
    for (x, z) in ((-1.5, 3.9), (1.5, 3.9), (-1.6, 1.4)):
        wnd = K.box(name + "_win", (0.9, 0.2, 0.9), (x, -2.62, z), clay=False)
        K.paint(wnd, lambda p, n: (1.0, 0.65, 0.3)); set_mat(wnd, K.vm("FB_M_WindowGlow", 0.4, emit=(1.0, 0.55, 0.2), emit_str=3.0)); parts.append(wnd)
    o = K.join(name, parts)
    return o


def water_wheel(name="PZ_Spin_mill_wheel", R=2.6, W=1.0):
    parts = []
    for s in (-1, 1):
        rim = K.lathe_o(name + "_rim", [(R - 0.15, 0.06), (R, 0.06), (R, -0.06), (R - 0.15, -0.06)], seg=32)
        rim.location = (0, 0, s * W / 2); parts.append(rim)
    hub = K.lathe_o(name + "_hub", [(0, W / 2 + 0.15), (0.35, W / 2 + 0.15), (0.35, -W / 2 - 0.15), (0, -W / 2 - 0.15)], seg=16)
    parts.append(hub)
    for i in range(8):
        a = 2 * math.pi * i / 8
        sp = K.box(name + "_spoke", (R * 0.95, 0.14, 0.12), (math.cos(a) * R * 0.47, math.sin(a) * R * 0.47, 0), rot=(0, 0, a), clay=False)
        parts.append(sp)
    for i in range(16):
        a = 2 * math.pi * i / 16
        pd = K.box(name + "_paddle", (0.6, 0.08, W + 0.1), (math.cos(a) * (R - 0.2), math.sin(a) * (R - 0.2), 0), rot=(0, 0, a), clay=False)
        parts.append(pd)
    for p in parts:
        K.paint(p, K.wood_paint((0.26, 0.15, 0.07)))
        set_mat(p, K.vm("FB_M_Wood", 0.8))
    o = K.join(name, parts)
    # wheel axle along X in the world: rotate so the disc stands upright; the Unity Spinner turns about local Z
    return o


# ---------------------------------------------------------------- dungeon
def build_dungeon(c, origin, yaw, kit):
    """Three-room dungeon on a 4 m grid (local X right, local Y forward, floor at origin.z).
    Room A: three levers (two up, one down - the hint tablet shows it). Room B: push the block onto the plate.
    Room C: turn four rune drums to the glyphs on the tablet; the treasure door opens onto the chest."""
    R = Matrix.Rotation(yaw, 4, 'Z')
    O = Vector(origin)

    def W(x, y, z=0.0):
        return O + (R @ Vector((x, y, z)))

    def put(key, name, x, y, z=0.0, rz=0.0, sc=(1, 1, 1)):
        return place(kit[key], name, c, W(x, y, z), (0, 0, yaw + rz), sc)

    # layout: corridor 0..3 (y 0..12), room A y 12..24 (x -6..6), corridor, room B y 28..40, room C y 44..56
    floors = []
    def room(x0, x1, y0, y1, tag):
        for gx in range(int(x0), int(x1), 4):
            for gy in range(int(y0), int(y1), 4):
                put("floor", f"FB_D_floor_{tag}", gx + 2, gy + 2)
                put("ceil", f"FB_D_ceil_{tag}", gx + 2, gy + 2, 5.0)
        for gx in range(int(x0), int(x1), 4):
            for (gy, rz) in ((y0, 0), (y1, math.pi)):
                put("wall", f"FB_D_wall_{tag}", gx + 2, gy, 0, rz)
        for gy in range(int(y0), int(y1), 4):
            for (gx, rz) in ((x0, math.pi / 2), (x1, -math.pi / 2)):
                put("wall", f"FB_D_wall_{tag}", gx, gy + 2, 0, rz)
    # entrance corridor (4 wide) and rooms; door openings are left by skipping wall pieces afterwards
    room(-2, 2, 0, 12, "c0")
    room(-6, 6, 12, 24, "a")
    room(-2, 2, 24, 28, "c1")
    room(-6, 6, 28, 40, "b")
    room(-2, 2, 40, 44, "c2")
    room(-6, 6, 44, 56, "c")
    # remove walls that block the corridors (any wall whose centre lies on the x=0 axis between two spaces)
    for o in list(c.objects):
        if o.name.startswith("FB_D_wall"):
            p = (R.inverted() @ (o.location - O))
            if abs(p.x) < 2.1 and round(p.y) in (0, 12, 24, 28, 40, 44):
                bpy.data.objects.remove(o)
    for (x, y) in ((-5.5, 13), (5.5, 13), (-5.5, 23), (5.5, 23), (-5.5, 29), (5.5, 39), (-5.5, 45), (5.5, 55)):
        put("pillar", "FB_D_pillar", x, y)
    for (x, y, rz) in ((-1.6, 4, math.pi / 2), (1.6, 8, -math.pi / 2), (-5.6, 18, math.pi / 2), (5.6, 18, -math.pi / 2),
                       (-5.6, 34, math.pi / 2), (5.6, 34, -math.pi / 2), (-5.6, 50, math.pi / 2), (5.6, 50, -math.pi / 2)):
        put("torch", "FB_D_torch", x, y, 2.4, rz)
    # room A: levers (A1 up, A2 down, A3 up) + tablet; door A between room A and corridor c1
    for i, (x, want) in enumerate(((-3.5, "on"), (0.0, "off"), (3.5, "on"))):
        put("leverbase", "FB_D_leverbase", x, 20.0)
        o = put("lever", f"PZ_Lever_A_{i}_{want}", x, 20.0, 0.25)
    put("tablet", "FB_D_tablet_A", 0, 23.4, 1.2, math.pi)
    put("door", "PZ_Door_A", 0, 24.0, 0, 0, (1.36, 1, 1))
    # room B: plate at the far side, block near the entrance
    put("plate", "PZ_Plate_B_0", 3.5, 36.0)
    put("block", "PZ_Block_B_0", -3.0, 31.5)
    put("door", "PZ_Door_B", 0, 40.0, 0, 0, (1.36, 1, 1))
    # room C: four rune drums, tablet with the answer, treasure door and chest
    for i, (x, t) in enumerate(((-4.5, 2), (-1.5, 0), (1.5, 3), (4.5, 1))):
        put("rune", f"PZ_Rune_C_{i}_t{t}", x, 48.0)
    put("tablet", "FB_D_tablet_C", 0, 44.6, 1.3)
    put("door", "PZ_Door_C", 0, 53.0, 0, 0, (1.0, 1, 1))
    for x in (-3.75, 3.75):                     # alcove wall around the treasure gate
        put("wall", "FB_D_wall_alcove", x, 53.0, 0, 0, (0.75, 1, 1))
    put("chest", "PZ_Chest_C", 0, 54.8, 0, math.pi)
    put("lid", "PZ_Lid_C", 0, 54.8 - 0.0, 0.55, math.pi)
    return W
