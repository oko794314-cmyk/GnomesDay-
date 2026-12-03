"""Sleeping Oak Valley kit, pack 1 (trees + rocks), generated in Blender and exported to Unity.

  blender -b -P oak_kit.py -- <out_dir>

Spruces: tapered bending trunk with root flare, whorls of drooping branch blades with jagged (needle-clump) edges and
side sprays; vertex paint dark inside -> fresh tips. 3 LODs each (LOD2 = stacked jagged cones). Dead spruce snag.
Rocks: displaced, strata-cut boulders / slabs / crags with moss painted on the up-facing parts; 2 LODs.
Materials: slot 0 'OV_Bark' / 'OV_Rock', slot 1 'OV_Needles' / 'OV_Moss'. Units: metres, origin at the base.
Writes one FBX per asset+LOD, kit.json (sizes, triangle counts) and a review render sheet.
"""
import bpy, bmesh, math, random, json, os, sys
from mathutils import Vector, noise

out = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else os.path.join(os.path.dirname(__file__), "export")
os.makedirs(out, exist_ok=True)
info = {}


def clear():
    bpy.ops.wm.read_factory_settings(use_empty=True)


class MB:
    """Mesh builder: vertices, faces with per-corner colours and a material slot."""
    def __init__(self):
        self.v, self.f, self.c, self.m = [], [], [], []

    def add(self, p):
        # assets are modelled y-up (as in Unity); Blender is z-up: a proper rotation (x, y, z) -> (x, -z, y)
        p = Vector(p)
        self.v.append(Vector((p.x, -p.z, p.y))); return len(self.v) - 1

    def face(self, idx, cols, mat=0):
        self.f.append(idx); self.c.append(cols); self.m.append(mat)

    def build(self, name, mats, smooth=True):
        me = bpy.data.meshes.new(name)
        me.from_pydata([tuple(v) for v in self.v], [], self.f)
        me.update()
        attr = me.color_attributes.new("Col", 'BYTE_COLOR', 'CORNER')
        k = 0
        for poly, cols in zip(me.polygons, self.c):
            for li, col in zip(poly.loop_indices, cols):
                attr.data[li].color = (col[0], col[1], col[2], 1.0)
        for poly, mi in zip(me.polygons, self.m):
            poly.material_index = mi
            poly.use_smooth = smooth
        ob = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(ob)
        for mn in mats:
            mat = bpy.data.materials.get(mn) or bpy.data.materials.new(mn)
            ob.data.materials.append(mat)
        return ob


def lerp(a, b, t): return a + (b - a) * t


def mix(c1, c2, t): return tuple(lerp(a, b, t) for a, b in zip(c1, c2))


def jitter(col, r, amt=.06):
    return tuple(max(0, min(1, x * (1 + (r.random() - .5) * amt * 2))) for x in col)


# ---------------------------------------------------------------- spruce
BARK = (.20, .13, .09)
BARK2 = (.33, .24, .17)
NEEDLE_IN = (.035, .085, .055)
NEEDLE_OUT = (.13, .26, .14)
NEEDLE_TIP = (.24, .40, .18)


def trunk(mb, r, H, r0, bend, sides=10, rings=14, mat=0, dead=False):
    rings_v = []
    for i in range(rings + 1):
        t = i / rings
        y = t * H * .985
        rad = r0 * (1 - t) ** .85 + .025
        flare = max(0, 1 - t / .06)
        cx = bend[0] * t * t * H * .02 + noise.noise(Vector((0, t * 3, r.random()))) * .1 * t
        cz = bend[1] * t * t * H * .02
        ring = []
        for s in range(sides):
            a = s / sides * math.tau
            lobes = 1 + .55 * flare * flare * (1 + math.cos(a * 5 + r.random() * .2))
            ridge = 1 + .05 * math.sin(a * 9 + t * 25)
            rr = rad * lobes * ridge
            yy = y - (flare * .25 * (1 + math.cos(a * 5)) * .5 if i == 0 else 0)
            ring.append(mb.add((cx + math.cos(a) * rr, yy, cz + math.sin(a) * rr)))
        rings_v.append(ring)
    for i in range(rings):
        for s in range(sides):
            a, b = rings_v[i][s], rings_v[i][(s + 1) % sides]
            c, d = rings_v[i + 1][(s + 1) % sides], rings_v[i + 1][s]
            col = mix(BARK, BARK2, r.random() * .6) if not dead else mix((.36, .32, .28), (.5, .46, .41), r.random())
            mb.face([a, b, c, d], [col, jitter(col, r), jitter(col, r), col], mat)
    return lambda t: Vector((bend[0] * t * t * H * .02, t * H * .985, bend[1] * t * t * H * .02))


def blade(mb, r, base, az, L, W, droop, segs, mat, colin, colout, coltip, jag=True, under=True):
    """One branch blade: an arched strip from the trunk outward, drooping, tip turned up, saw-tooth edges."""
    d = Vector((math.cos(az), 0, math.sin(az)))
    side = Vector((-d.z, 0, d.x))
    top, bot = [], []
    for i in range(segs + 1):
        s = i / segs
        p = base + d * (L * s) + Vector((0, -droop * L * s * s + .12 * L * s ** 4, 0))
        w = W * (math.sin(math.pi * min(1, s * 1.15)) ** .7 * (1 - .35 * s) + .04)
        tooth = (1.25 if (i % 2 == 1 and jag) else .8) if 0 < i < segs else 1
        w *= tooth
        arch = .22 * w
        col = mix(colin, colout, s) if s < .75 else mix(colout, coltip, (s - .75) / .25)
        col = jitter(col, r, .1)
        l = mb.add(p - side * w + Vector((0, -arch * .4, 0)))
        cnt = mb.add(p + Vector((0, arch, 0)))
        rr = mb.add(p + side * w + Vector((0, -arch * .4, 0)))
        top.append((l, cnt, rr, col))
        if under:
            bot.append(mb.add(p + Vector((0, -arch * .9, 0))))
    for i in range(segs):
        l0, c0, r0, col0 = top[i]
        l1, c1, r1, col1 = top[i + 1]
        dk0, dk1 = mix(col0, NEEDLE_IN, .25), mix(col1, NEEDLE_IN, .25)
        mb.face([l0, c0, c1, l1], [dk0, col0, col1, dk1], mat)
        mb.face([c0, r0, r1, c1], [col0, dk0, dk1, col1], mat)
        if under:
            b0, b1 = bot[i], bot[i + 1]
            u0, u1 = mix(col0, NEEDLE_IN, .7), mix(col1, NEEDLE_IN, .7)
            mb.face([l1, b1, b0, l0], [u1, u1, u0, u0], mat)
            mb.face([r0, b0, b1, r1], [u0, u0, u1, u1], mat)


def spruce(name, seed, H, lod, dead=False):
    r = random.Random(seed)
    mb = MB()
    r0 = H * .021 + .08
    bend = (r.uniform(-1, 1), r.uniform(-1, 1))
    axis = trunk(mb, r, H, r0, bend, sides=10 if lod == 0 else 7 if lod == 1 else 5, rings=14 if lod == 0 else 6 if lod == 1 else 3, dead=dead)
    R = H * r.uniform(.24, .3)
    y0 = H * r.uniform(.14, .26)
    tint = r.uniform(-.1, .1)
    cin = mix(NEEDLE_IN, (.05, .07, .06), max(0, tint))
    cout = mix(NEEDLE_OUT, (.10, .22, .16), max(0, -tint) * 3)
    if lod == 2 and not dead:
        # stacked jagged cones
        tiers = 4
        for k in range(tiers):
            t0 = k / tiers
            ya = lerp(y0, H, t0 * .92)
            yb = lerp(y0, H * 1.02, (k + 1.35) / tiers)
            rad = R * (1 - t0) ** 1.05 + .3
            n = 12
            ring = []
            for s in range(n):
                a = s / n * math.tau + k * .4
                rr = rad * (1.15 if s % 2 else .82)
                ring.append(mb.add(axis(ya / H) + Vector((math.cos(a) * rr, -.3 * rad * (1 if s % 2 else .5), math.sin(a) * rr))))
            tip = mb.add(axis(min(1, yb / H)) + Vector((0, 0, 0)))
            under = mb.add(axis(ya / H) + Vector((0, rad * .1, 0)))
            for s in range(n):
                a, b = ring[s], ring[(s + 1) % n]
                far = mix(cin, cout, .45)
                mb.face([a, tip, b], [far, mix(far, cout, .4), far], 1)
                mb.face([b, under, a], [cin, cin, cin], 1)
    else:
        y = y0
        k = 0
        golden = 2.39996
        while y < H * .95:
            t = (y - y0) / (H - y0)
            L = R * (1 - t) ** 1.08 * r.uniform(.85, 1.1) + .35
            n = (7 if lod == 0 else 6) + int(round(2 * (1 - t)))
            base = axis(y / H)
            for j in range(n):
                az = j / n * math.tau + k * golden + r.uniform(-.25, .25)
                if dead:
                    if r.random() < .55:
                        d = Vector((math.cos(az), -r.uniform(.15, .45), math.sin(az))).normalized()
                        tip = base + d * L * r.uniform(.35, .8)
                        a = mb.add(base + Vector((0, .04, 0))); b = mb.add(base - Vector((0, .04, 0))); c = mb.add(tip)
                        col = (.3, .26, .22)
                        mb.face([a, c, b], [col, mix(col, (.5, .46, .4), .6), col], 0)
                        mb.face([b, c, a], [col, col, col], 0)
                    continue
                W = (.26 * L + .22) * (1.45 if lod == 1 else 1)
                segs = 5 if lod == 0 else 3
                blade(mb, r, base + Vector((math.cos(az), 0, math.sin(az))) * r0 * (1 - t) * .7, az, L, W,
                      r.uniform(.28, .42), segs, 1, cin, cout, NEEDLE_TIP, jag=lod == 0, under=True)
                if lod == 0 and t < .7 and L > 1.2:
                    for sgn in (-1, 1):
                        sub = base + Vector((math.cos(az), 0, math.sin(az))) * L * .45 + Vector((0, -L * .06, 0))
                        blade(mb, r, sub, az + sgn * r.uniform(.5, .8), L * .45, W * .7, .35, 3, 1,
                              mix(cin, cout, .3), cout, NEEDLE_TIP, jag=True, under=False)
            step = lerp(.62, .38, t) * (1.4 if lod == 1 else 1) * r.uniform(.9, 1.1)
            y += step
            k += 1
        if not dead:
            # leader shoot
            top = axis(1.0)
            blade(mb, r, top - Vector((0, .9, 0)), 0, .01, .01, 0, 1, 1, cout, cout, NEEDLE_TIP, jag=False, under=False)
            ring = [mb.add(top + Vector((math.cos(a) * .18, -.9, math.sin(a) * .18))) for a in [i / 5 * math.tau for i in range(5)]]
            tip = mb.add(top + Vector((0, .5, 0)))
            for s in range(5):
                mb.face([ring[s], tip, ring[(s + 1) % 5]], [cout, NEEDLE_TIP, cout], 1)
    ob = mb.build(name, ["OV_Bark", "OV_Needles"], smooth=True)
    return ob


# ---------------------------------------------------------------- rocks
ROCK = (.30, .29, .28)
ROCK_DK = (.15, .15, .16)
MOSS = (.13, .22, .08)


def rock(name, seed, size, kind, lod):
    r = random.Random(seed)
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=4 if lod == 0 else 3, radius=1.0)
    sx, sy, sz = {"boulder": (1, .72, .9), "slab": (1.4, .38, 1.1), "crag": (.7, 1.8, .65)}[kind]
    off = Vector((r.random() * 50, r.random() * 50, r.random() * 50))
    for v in bm.verts:
        p = v.co.copy()
        n = noise.fractal(p * 1.3 + off, 1.0, 2.0, 4) * .28 + noise.noise(p * 3.1 + off) * .08
        p *= 1 + n
        # chiselled planes: pull points toward a few cut planes
        for k in range(3):
            pl = Vector((math.cos(seed + k * 2.1), .3 * (k - 1), math.sin(seed + k * 2.1))).normalized()
            dd = p.dot(pl) - .62
            if dd > 0: p -= pl * dd * .8
        p.x *= sx; p.y *= sy; p.z *= sz
        # strata: soft terraces
        if kind != "slab":
            band = p.y * 3.2
            p.y = (math.floor(band) + .5 + (band - math.floor(band) - .5) * .55) / 3.2
        v.co = p * size
    # flatten the bottom
    miny = min(v.co.y for v in bm.verts)
    for v in bm.verts:
        if v.co.y < miny + size * .25: v.co.y = miny + size * .25 - (miny + size * .25 - v.co.y) * .15
    miny = min(v.co.y for v in bm.verts)
    for v in bm.verts: v.co.y -= miny + size * .08     # sink 8% below the ground line
    bm.normal_update()
    mb = MB()
    idx = {}
    for v in bm.verts: idx[v] = mb.add(v.co)
    for f in bm.faces:
        cols, mats = [], 0
        up = f.normal.y
        for v in f.verts:
            crack = noise.noise(v.co * 2.2 + off)
            col = mix(ROCK, ROCK_DK, max(0, crack) * 1.4)
            col = jitter(col, r, .05)
            moss = max(0, min(1, (v.normal.y - .3) * 2.2 + noise.noise(v.co * .9 + off) * .5))
            if moss > .05:
                col = mix(col, MOSS, moss)
            cols.append(col)
        if up > .55: mats = 1
        mb.face([idx[v] for v in f.verts], cols, mats)
    bm.free()
    return mb.build(name, ["OV_Rock", "OV_Moss"], smooth=lod == 0)


# ---------------------------------------------------------------- export
def export(ob, fname):
    bpy.ops.object.select_all(action='DESELECT')
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.fbx(filepath=os.path.join(out, fname), use_selection=True, apply_unit_scale=True,
                             apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
                             mesh_smooth_type='FACE', colors_type='SRGB', bake_space_transform=True, add_leaf_bones=False)


def tris(ob): return sum(len(p.vertices) - 2 for p in ob.data.polygons)


clear()
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import oak_bake
_w = bpy.data.worlds.new("bakeworld"); bpy.context.scene.world = _w; _w.light_settings.distance = 2.5
assets = []
spruces = [("OV_Spruce_0", 11, 24.0, False), ("OV_Spruce_1", 23, 18.0, False), ("OV_Spruce_2", 37, 13.0, False),
           ("OV_Spruce_3", 51, 28.0, False), ("OV_Spruce_Young", 61, 6.5, False), ("OV_Spruce_Dead", 71, 17.0, True)]
for name, seed, H, dead in spruces:
    lods = []
    for lod in range(3):
        ob = spruce(f"{name}_LOD{lod}", seed, H, lod, dead)
        oak_bake.bake(ob, ao_strength=.7 if lod < 2 else .4, edge=.3, ao_distance=2.5)
        export(ob, f"{name}_LOD{lod}.fbx")
        lods.append(tris(ob))
        assets.append(ob)
    info[name] = {"kind": "spruce", "height": H, "dead": dead, "tris": lods}
rocks = [("OV_Boulder_0", 5, 2.2, "boulder"), ("OV_Boulder_1", 9, 1.4, "boulder"), ("OV_Boulder_2", 13, 3.4, "boulder"),
         ("OV_Slab_0", 17, 2.8, "slab"), ("OV_Slab_1", 21, 4.5, "slab"), ("OV_Crag_0", 25, 3.5, "crag"), ("OV_Crag_1", 29, 5.5, "crag")]
for name, seed, size, kind in rocks:
    lods = []
    for lod in range(2):
        ob = rock(f"{name}_LOD{lod}", seed, size, kind, lod)
        oak_bake.bake(ob, ao_strength=.6, edge=.5, ao_distance=size * .6)
        export(ob, f"{name}_LOD{lod}.fbx")
        lods.append(tris(ob))
        assets.append(ob)
    info[name] = {"kind": kind, "size": size, "tris": lods}
with open(os.path.join(out, "kit.json"), "w") as fh:
    json.dump(info, fh, indent=1)

# ---------------------------------------------------------------- review sheet (LOD0 lineup, gnome-eye camera)
scene = bpy.context.scene
for ob in assets:
    ob.hide_render = not ob.name.endswith("LOD0")
x = 0
for ob in [o for o in assets if o.name.endswith("LOD0")]:
    w = max(ob.dimensions.x, 2)
    ob.location = (x + w / 2, 0, 0)
    x += w + 1.5
for mat in bpy.data.materials:
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    attr = nt.nodes.new("ShaderNodeVertexColor"); attr.layer_name = "Col"
    nt.links.new(attr.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = .8
ground = bpy.data.meshes.new("ground"); ground.from_pydata([(-20, -60, 0), (x + 20, -60, 0), (x + 20, 60, 0), (-20, 60, 0)], [], [(0, 1, 2, 3)])
g = bpy.data.objects.new("ground", ground); scene.collection.objects.link(g)
gm = bpy.data.materials.new("groundmat"); gm.use_nodes = True
gm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (.12, .16, .08, 1); g.data.materials.append(gm)
sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", 'SUN')); scene.collection.objects.link(sun)
sun.rotation_euler = (math.radians(50), 0, math.radians(30)); sun.data.energy = 3.2
world = bpy.context.scene.world; world.use_nodes = True
world.node_tree.nodes["Background"].inputs["Color"].default_value = (.45, .55, .7, 1)
world.node_tree.nodes["Background"].inputs["Strength"].default_value = .8
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); scene.collection.objects.link(cam)
cam.location = (x / 2, -42, 6); cam.rotation_euler = (math.radians(84), 0, 0); cam.data.lens = 24
scene.camera = cam
scene.render.engine = 'BLENDER_EEVEE' if 'BLENDER_EEVEE' in [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties['engine'].enum_items] else 'BLENDER_EEVEE_NEXT'
scene.render.resolution_x, scene.render.resolution_y = 1920, 900
scene.render.filepath = os.path.join(out, "pack1_sheet.png")
bpy.ops.render.render(write_still=True)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out, "OakValley_Pack1.blend"))
print("OAKKIT", json.dumps(info))
