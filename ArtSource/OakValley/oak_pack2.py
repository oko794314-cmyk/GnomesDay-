"""Sleeping Oak Valley kit, pack 2: gnome settlement pieces (Blender, exported to Unity).

  blender -b -P oak_pack2.py -- <out_dir>

Stump houses (flared root trunk, mushroom-cap roof with spots, arched plank door, round glowing windows, stone chimney,
log steps), a mushroom house, a gnome windmill (blades exported separately: they turn in Unity), a waterwheel (wheel
separate: it turns), a log watchtower with ladder and shingle roof, a stone well. Modelled y-up in metres, origin at
the base. Material slots by name: OV_Bark, OV_Wood, OV_Cap, OV_Stone, OV_Glow, OV_Thatch (Unity maps them to the
storybook-realism surfaces). Writes FBX per piece, pack2.json and a review sheet.
"""
import bpy, bmesh, math, random, json, os, sys
from mathutils import Vector, noise

sys.path.insert(0, os.path.dirname(__file__))
out = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else os.path.join(os.path.dirname(__file__), "export2")
os.makedirs(out, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
import oak_bake
_w = bpy.data.worlds.new("bakeworld"); bpy.context.scene.world = _w; _w.light_settings.distance = 1.6
MATS = ["OV_Bark", "OV_Wood", "OV_Cap", "OV_Stone", "OV_Glow", "OV_Thatch"]
BARK, WOOD, CAP, STONE, GLOW, THATCH = range(6)
info = {}


def mix(a, b, t): return tuple(x + (y - x) * t for x, y in zip(a, b))


class MB:
    def __init__(self, seed=1):
        self.v, self.f, self.c, self.m = [], [], [], []
        self.r = random.Random(seed)

    def add(self, p):
        p = Vector(p); self.v.append(Vector((p.x, -p.z, p.y))); return len(self.v) - 1

    def face(self, idx, col, mat):
        cols = col if isinstance(col, list) else [col] * len(idx)
        self.f.append(idx); self.c.append(cols); self.m.append(mat)

    def jit(self, col, a=.06):
        return tuple(max(0, min(1, x * (1 + (self.r.random() - .5) * 2 * a))) for x in col)

    # ---- primitives (all with soft irregularity so nothing reads as a CAD shape)
    def lathe(self, profile, seg, mat, col, wob=0.0, seed=0, cap_top=True, cap_bottom=False, center=(0, 0, 0), col_fn=None):
        """profile: list of (radius, y). Returns ring vertex ids."""
        cx, cy, cz = center
        rings = []
        for i, (rad, y) in enumerate(profile):
            ring = []
            for s in range(seg):
                a = s / seg * math.tau
                w = 1 + wob * noise.noise(Vector((math.cos(a) * 1.7, y * .8, math.sin(a) * 1.7 + seed)))
                ring.append(self.add((cx + math.cos(a) * rad * w, cy + y, cz + math.sin(a) * rad * w)))
            rings.append(ring)
        for i in range(len(rings) - 1):
            for s in range(seg):
                q = [rings[i][s], rings[i][(s + 1) % seg], rings[i + 1][(s + 1) % seg], rings[i + 1][s]]
                c = col_fn(i, s) if col_fn else self.jit(col)
                self.face(q, c, mat)
        if cap_top:
            top = self.add((cx, cy + profile[-1][1], cz))
            for s in range(seg):
                self.face([rings[-1][s], rings[-1][(s + 1) % seg], top], self.jit(col), mat)
        if cap_bottom:
            bot = self.add((cx, cy + profile[0][1], cz))
            for s in range(seg):
                self.face([rings[0][(s + 1) % seg], rings[0][s], bot], self.jit(col), mat)
        return rings

    def box(self, c, size, rot_y, mat, col, bevel=.0):
        hx, hy, hz = size[0] / 2, size[1] / 2, size[2] / 2
        ca, sa = math.cos(rot_y), math.sin(rot_y)
        def P(x, y, z):
            return (c[0] + x * ca - z * sa, c[1] + y, c[2] + x * sa + z * ca)
        v = [self.add(P(x, y, z)) for x, y, z in
             [(-hx, -hy, -hz), (hx, -hy, -hz), (hx, hy, -hz), (-hx, hy, -hz), (-hx, -hy, hz), (hx, -hy, hz), (hx, hy, hz), (-hx, hy, hz)]]
        for q in [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (2, 3, 7, 6), (1, 2, 6, 5), (0, 4, 7, 3)]:
            self.face([v[i] for i in q], self.jit(col), mat)

    def tube(self, pts, radii, seg, mat, col, caps=True):
        rings = []
        for i, p in enumerate(pts):
            p = Vector(p)
            d = (Vector(pts[min(i + 1, len(pts) - 1)]) - Vector(pts[max(i - 1, 0)])).normalized()
            up = Vector((0, 1, 0)) if abs(d.y) < .95 else Vector((1, 0, 0))
            s1 = d.cross(up).normalized(); s2 = d.cross(s1).normalized()
            rings.append([self.add(p + (s1 * math.cos(a) + s2 * math.sin(a)) * radii[i]) for a in [k / seg * math.tau for k in range(seg)]])
        for i in range(len(rings) - 1):
            for s in range(seg):
                self.face([rings[i][s], rings[i][(s + 1) % seg], rings[i + 1][(s + 1) % seg], rings[i + 1][s]], self.jit(col), mat)
        if caps:
            for ring, rev in ((rings[0], True), (rings[-1], False)):
                c = self.add(sum((self.v[k] for k in ring), Vector()) / len(ring) * 1)
                # c was added in Blender space; convert back is not needed for a fan
                self.v[c] = sum((self.v[k] for k in ring), Vector()) / len(ring)
                for s in range(seg):
                    a, b = ring[s], ring[(s + 1) % seg]
                    self.face([b, a, c] if rev else [a, b, c], self.jit(col), mat)

    def build(self, name):
        me = bpy.data.meshes.new(name)
        me.from_pydata([tuple(v) for v in self.v], [], self.f)
        me.validate(); me.update()
        attr = me.color_attributes.new("Col", 'BYTE_COLOR', 'CORNER')
        for poly, cols, mi in zip(me.polygons, self.c, self.m):
            for li, col in zip(poly.loop_indices, cols):
                attr.data[li].color = (col[0], col[1], col[2], 1)
            poly.material_index = mi
            poly.use_smooth = True
        ob = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(ob)
        for mn in MATS:
            ob.data.materials.append(bpy.data.materials.get(mn) or bpy.data.materials.new(mn))
        return ob


# palette (sRGB-ish, Unity multiplies with textures)
C_BARK = (.36, .25, .17); C_BARK2 = (.46, .34, .24)
C_WOOD = (.55, .38, .24); C_WOOD_DK = (.36, .24, .15)
C_CAP = (.78, .22, .14); C_SPOT = (.96, .92, .84); C_GILL = (.92, .84, .70)
C_STONE = (.52, .50, .47); C_GLOW = (1.0, .78, .42); C_THATCH = (.62, .52, .30); C_MOSS = (.30, .40, .16)


def cap(mb, center, R, dome, rim_drop, seg=28, spots=True, color=C_CAP):
    """Mushroom cap roof: smooth dome, soft overhang rim, pale gills underneath, raised white spots."""
    cx, cy, cz = center
    prof = [(t / 10, dome * (1 - (t / 10) ** 2.3)) for t in range(10)] + [(1.0, .05), (1.04, -rim_drop)]
    rings = []
    for t, y in prof:
        ring = []
        for s in range(seg):
            a = s / seg * math.tau
            w = 1 + .05 * noise.noise(Vector((math.cos(a) * 2, t * 2, math.sin(a) * 2)))
            ring.append(mb.add((cx + math.cos(a) * R * t * w, cy + y, cz + math.sin(a) * R * t * w)))
        rings.append(ring)
    for i in range(len(rings) - 1):
        t = prof[i][0]
        for s in range(seg):
            q = [rings[i][s], rings[i][(s + 1) % seg], rings[i + 1][(s + 1) % seg], rings[i + 1][s]]
            c = mix(color, (color[0] * .72, color[1] * .66, color[2] * .66), t * t)
            mb.face(q[::-1], mb.jit(c, .03), CAP)
    under = mb.add((cx, cy + dome * .1, cz))
    for s in range(seg):
        mb.face([rings[-1][s], rings[-1][(s + 1) % seg], under], mb.jit(C_GILL), CAP)
    if not spots:
        return
    r = mb.r
    for _ in range(int(R * 7)):
        a = r.uniform(0, math.tau); t = math.sqrt(r.uniform(.02, .78))
        y = dome * (1 - t ** 2.3)
        p = Vector((cx + math.cos(a) * R * t, cy + y + .03, cz + math.sin(a) * R * t))
        # surface normal of the dome
        dy = -dome * 2.3 * t ** 1.3 / R
        n = Vector((-math.cos(a) * dy, 1, -math.sin(a) * dy)).normalized()
        t1 = n.cross(Vector((0, 0, 1)) if abs(n.z) < .9 else Vector((1, 0, 0))).normalized(); t2 = n.cross(t1)
        sr = r.uniform(.12, .32) * R / 3
        rim = [mb.add(p + (t1 * math.cos(k / 9 * math.tau) + t2 * math.sin(k / 9 * math.tau)) * sr * (1 + .2 * r.random())) for k in range(9)]
        top = mb.add(p + n * sr * .25)
        for k in range(9):
            mb.face([rim[k], top, rim[(k + 1) % 9]], mb.jit(C_SPOT, .03), CAP)

def door(mb, base, facing, w=1.0, h=1.7):
    """Arched plank door with a heavy frame, set on the trunk surface facing `facing` (radians)."""
    d = Vector((math.cos(facing), 0, math.sin(facing))); side = Vector((-d.z, 0, d.x))
    pts = []
    for k in range(13):
        a = math.pi * k / 12
        pts.append(base + side * (math.cos(a) * w * .5) + Vector((0, h - w * .5 + math.sin(a) * w * .5, 0)))
    frame = [base + side * (-w * .5)] + pts[::-1] + [base + side * (w * .5)]
    mb.tube([p + d * .06 for p in frame], [.09] * len(frame), 6, WOOD, C_WOOD_DK, caps=False)
    # planks: vertical strips filling the arch
    for i in range(5):
        x0 = -w * .5 + w * i / 5 + .02; x1 = -w * .5 + w * (i + 1) / 5 - .02
        xm = (x0 + x1) / 2
        top = h - w * .5 + math.sqrt(max(0, (w * .5) ** 2 - xm ** 2))
        a = mb.add(base + side * x0 + d * .03); b = mb.add(base + side * x1 + d * .03)
        c = mb.add(base + side * x1 + d * .03 + Vector((0, top, 0))); e = mb.add(base + side * x0 + d * .03 + Vector((0, top, 0)))
        col = mb.jit(mix(C_WOOD, C_WOOD_DK, (i % 2) * .4))
        mb.face([a, b, c, e], col, WOOD); mb.face([e, c, b, a], col, WOOD)
    # iron ring handle
    mb.tube([base + side * (w * .25) + d * .1 + Vector((0, h * .45 + math.sin(k / 8 * math.tau) * .07, math.cos(k / 8 * math.tau) * .0)) + side * (math.cos(k / 8 * math.tau) * .07) for k in range(9)],
            [.015] * 9, 4, STONE, (.2, .2, .2), caps=False)


def window(mb, center, facing, r=.38):
    d = Vector((math.cos(facing), 0, math.sin(facing))); side = Vector((-d.z, 0, d.x))
    ring = [center + d * .05 + side * (math.cos(k / 16 * math.tau) * r) + Vector((0, math.sin(k / 16 * math.tau) * r, 0)) for k in range(17)]
    mb.tube(ring, [.07] * 17, 6, WOOD, C_WOOD_DK, caps=False)
    c = mb.add(center + d * .02)
    rim = [mb.add(center + d * .02 + side * (math.cos(k / 16 * math.tau) * r) + Vector((0, math.sin(k / 16 * math.tau) * r, 0))) for k in range(16)]
    for k in range(16):
        mb.face([rim[k], rim[(k + 1) % 16], c], C_GLOW, GLOW)
        mb.face([rim[(k + 1) % 16], rim[k], c], C_GLOW, GLOW)
    # cross mullions
    mb.box(center + d * .06, (r * 2, .05, .05), facing + math.pi / 2, WOOD, C_WOOD_DK)
    mb.box(center + d * .06, (.05, r * 2, .05), facing + math.pi / 2, WOOD, C_WOOD_DK)


def stones_stack(mb, base, h, r=.35):
    y = 0
    while y < h:
        s = mb.r.uniform(.18, .26)
        for k in range(5):
            a = k / 5 * math.tau + y * 3
            p = base + Vector((math.cos(a) * r, y + s * .5, math.sin(a) * r))
            mb.box(p, (s * 1.3, s, s * 1.1), a, STONE, mix(C_STONE, C_MOSS, .15 if y < .3 else 0))
        y += s * .92


def stump_house(name, seed, R=2.4, H=3.8):
    mb = MB(seed)
    r = mb.r
    prof = []
    for i in range(13):
        t = i / 12
        flare = (1 - t / .2) ** 2 if t < .2 else 0
        prof.append((R * (1 - .12 * t) * (1 + .38 * flare), H * t))

    def bark_col(i, s):
        stripe = .5 + .5 * math.sin(s * 2.3 + i * .4)
        c = mix(C_BARK, C_BARK2, stripe * .7)
        if i < 2: c = mix(c, C_MOSS, .45)
        return mb.jit(c, .05)
    mb.lathe(prof, 30, BARK, C_BARK, wob=.06, seed=seed, cap_top=True, col_fn=bark_col)
    # roots reaching out
    for k in range(6):
        a = k / 6 * math.tau + r.uniform(-.2, .2)
        d = Vector((math.cos(a), 0, math.sin(a)))
        pts = [d * R * .9 + Vector((0, .5, 0)), d * (R * 1.35) + Vector((0, .15, 0)), d * (R * 1.8) + Vector((0, -.1, 0))]
        mb.tube(pts, [.38, .22, .08], 7, BARK, mix(C_BARK, C_MOSS, .3))
    # mushroom-cap roof
    cap(mb, (0, H - .05, 0), R * 1.55, R * .75, .25, seg=32, color=C_CAP if seed % 2 else (.82, .45, .18))
    face = r.uniform(0, math.tau)
    dpos = Vector((math.cos(face), .2, math.sin(face))) * 1 + Vector((math.cos(face), 0, math.sin(face))) * (R * 1.02 - 1)
    door(mb, dpos, face, 1.25, 2.05)
    # door step logs
    mb.tube([dpos + Vector((math.cos(face + 1.57), .12, math.sin(face + 1.57))) * 1 * 0 + Vector((math.cos(face + 1.57) * .7, .12, math.sin(face + 1.57) * .7)) + Vector((math.cos(face), 0, math.sin(face))) * .45,
             dpos + Vector((-math.cos(face + 1.57) * .7, .12, -math.sin(face + 1.57) * .7)) + Vector((math.cos(face), 0, math.sin(face))) * .45], [.16, .15], 8, WOOD, C_WOOD)
    for k, off in enumerate((1.15, -1.25)):
        wa = face + off
        window(mb, Vector((math.cos(wa) * R * .96, H * .58 + k * .25, math.sin(wa) * R * .96)), wa, .46)
    # chimney through the cap
    ca = face + math.pi * .8
    stones_stack(mb, Vector((math.cos(ca) * R * .55, H * .6, math.sin(ca) * R * .55)), R * .75 + 1.1, .3)
    # lantern bracket by the door
    la = face + .5
    lp = Vector((math.cos(la) * R * 1.06, 2.0, math.sin(la) * R * 1.06))
    mb.tube([lp, lp + Vector((math.cos(la), 0, math.sin(la))) * .45], [.04, .04], 5, WOOD, C_WOOD_DK)
    mb.box(lp + Vector((math.cos(la), 0, math.sin(la))) * .45 - Vector((0, .28, 0)), (.2, .3, .2), la, GLOW, C_GLOW)
    return mb.build(name)


def mushroom_house(name, seed):
    mb = MB(seed)
    prof = [(1.55, 0), (1.42, .4), (1.3, 1.5), (1.22, 3.0), (1.18, 4.4), (1.25, 5.0)]
    mb.lathe(prof, 28, CAP, C_GILL, wob=.04, seed=seed, cap_top=True, col_fn=lambda i, s: mb.jit(mix((.92, .86, .74), (.80, .72, .58), i / 6), .03))
    cap(mb, (0, 4.9, 0), 4.2, 2.3, .35, seg=36, color=(.62, .26, .55))
    door(mb, Vector((1.32, 0, 0)), 0, .9, 1.6)
    window(mb, Vector((math.cos(1.9) * 1.25, 2.9, math.sin(1.9) * 1.25)), 1.9, .3)
    window(mb, Vector((math.cos(-1.7) * 1.22, 3.3, math.sin(-1.7) * 1.22)), -1.7, .28)
    # spiral of shelf steps round the stem
    for k in range(7):
        a = 2.4 + k * .55
        mb.box(Vector((math.cos(a) * 1.55, .35 + k * .55, math.sin(a) * 1.55)), (.7, .12, .45), a, WOOD, C_WOOD)
    return mb.build(name)


def windmill(name, seed):
    mb = MB(seed)
    prof = [(2.0, 0), (1.85, 1.5), (1.6, 3.5), (1.4, 5.2), (1.35, 5.4)]
    mb.lathe(prof, 8, WOOD, C_WOOD, wob=.02, seed=seed, cap_top=False,
             col_fn=lambda i, s: mb.jit(mix(C_WOOD, C_WOOD_DK, (s % 2) * .35), .05))
    # stone base ring
    for k in range(14):
        a = k / 14 * math.tau
        mb.box(Vector((math.cos(a) * 2.05, .25, math.sin(a) * 2.05)), (.95, .5, .6), a, STONE, C_STONE)
    # thatched cone roof
    mb.lathe([(1.9, 0), (1.2, 1.0), (.5, 1.9), (.05, 2.5)], 16, THATCH, C_THATCH, wob=.05, seed=seed, cap_top=True,
             center=(0, 5.3, 0), col_fn=lambda i, s: mb.jit(mix(C_THATCH, (.5, .4, .22), (i % 2) * .5), .08))
    door(mb, Vector((2.0, 0, 0)), 0, .9, 1.6)
    window(mb, Vector((math.cos(.6) * 1.7, 3.2, math.sin(.6) * 1.7)), .6, .28)
    # axle housing (the blades are a separate object)
    mb.box(Vector((0, 4.6, -1.55)), (.5, .5, .6), 0, WOOD, C_WOOD_DK)
    house = mb.build(name)
    mb2 = MB(seed + 1)
    mb2.tube([Vector((0, 0, -.2)), Vector((0, 0, .4))], [.22, .22], 10, WOOD, C_WOOD_DK)
    for k in range(4):
        a = k * math.pi / 2
        d = Vector((math.cos(a), math.sin(a), 0))
        s = Vector((-d.y, d.x, 0))
        mb2.box(d * 2.0 + Vector((0, 0, .1)), (.16, .16, .16), 0, WOOD, C_WOOD_DK)
        mb2.tube([d * .2, d * 4.4], [.09, .07], 6, WOOD, C_WOOD_DK)
        # sail: lattice frame + cloth panel
        for t in (1.2, 4.3):
            a0 = mb2.add(d * t + s * .05); a1 = mb2.add(d * t + s * .95)
        p = [mb2.add(d * 1.2 + s * .08), mb2.add(d * 4.3 + s * .08), mb2.add(d * 4.3 + s * .9), mb2.add(d * 1.2 + s * .9)]
        mb2.face(p, (.86, .80, .66), THATCH); mb2.face(p[::-1], (.80, .74, .60), THATCH)
        for t in (1.2, 2.2, 3.2, 4.3):
            mb2.tube([d * t + s * .05, d * t + s * .95], [.035, .035], 4, WOOD, C_WOOD_DK)
    blades = mb2.build(name + "_Blades")
    return house, blades


def waterwheel(name, seed):
    mb = MB(seed)
    for side in (-1, 1):
        for k in range(2):
            mb.tube([Vector((side * .9, 0, -1.6 + k * 3.2)), Vector((side * .9, 3.2, -1.6 + k * 3.2 * .0 + (1.6 if k == 0 else -1.6) * 0 + (-1.6 + k * 3.2)))],
                    [.15, .13], 7, WOOD, C_WOOD_DK)
        mb.box(Vector((side * .9, 3.2, 0)), (.25, .25, 3.6), 0, WOOD, C_WOOD)
    frame = mb.build(name)
    mb2 = MB(seed + 1)
    R = 2.6
    for x in (-.55, .55):
        ring = [Vector((x, math.sin(k / 24 * math.tau) * R, math.cos(k / 24 * math.tau) * R)) for k in range(25)]
        mb2.tube(ring, [.09] * 25, 5, WOOD, C_WOOD_DK, caps=False)
    mb2.tube([Vector((-1.0, 0, 0)), Vector((1.0, 0, 0))], [.18, .18], 10, WOOD, C_WOOD_DK)
    for k in range(12):
        a = k / 12 * math.tau
        d = Vector((0, math.sin(a), math.cos(a)))
        mb2.tube([d * .2, d * R], [.05, .05], 4, WOOD, C_WOOD)
        t = Vector((0, math.cos(a), -math.sin(a)))
        mb2.box(d * (R - .25), (1.15, .5, .07), 0, WOOD, mix(C_WOOD, C_WOOD_DK, .3))
    wheel = mb2.build(name + "_Wheel")
    return frame, wheel


def watchtower(name, seed):
    mb = MB(seed)
    H = 6.5
    for k in range(4):
        a = k / 4 * math.tau + math.pi / 4
        b = Vector((math.cos(a) * 1.6, 0, math.sin(a) * 1.6)); t = Vector((math.cos(a) * 1.15, H, math.sin(a) * 1.15))
        mb.tube([b, t + Vector((0, 2.2, 0)) * 0 + Vector((0, 0, 0)), t + Vector((0, 2.4, 0))], [.18, .15, .13], 8, WOOD, C_WOOD_DK)
    # cross braces
    for y in (1.8, 4.2):
        for k in range(4):
            a0 = k / 4 * math.tau + math.pi / 4; a1 = (k + 1) / 4 * math.tau + math.pi / 4
            f = lambda a, yy: Vector((math.cos(a) * (1.6 - .45 * yy / H), yy, math.sin(a) * (1.6 - .45 * yy / H)))
            mb.tube([f(a0, y - 1.1), f(a1, y + 1.1)], [.07, .07], 5, WOOD, C_WOOD)
    # platform planks
    for i in range(9):
        x = -1.5 + i * .375
        mb.box(Vector((x, H, 0)), (.34, .1, 3.2), 0, WOOD, mb.jit(C_WOOD))
    # railing
    for k in range(4):
        a0 = k / 4 * math.tau + math.pi / 4; a1 = (k + 1) / 4 * math.tau + math.pi / 4
        p0 = Vector((math.cos(a0) * 2.05, H + .9, math.sin(a0) * 2.05)); p1 = Vector((math.cos(a1) * 2.05, H + .9, math.sin(a1) * 2.05))
        mb.tube([p0, p1], [.06, .06], 5, WOOD, C_WOOD_DK)
    # ladder
    for side in (-.3, .3):
        mb.tube([Vector((side, 0, 2.0)), Vector((side, H + .3, 1.55))], [.05, .05], 5, WOOD, C_WOOD_DK)
    for i in range(14):
        y = .35 + i * .45
        z = 2.0 - .45 * y / H
        mb.tube([Vector((-.3, y, z)), Vector((.3, y, z))], [.035, .035], 4, WOOD, C_WOOD)
    # shingle roof
    mb.lathe([(2.4, 0), (1.5, .9), (.6, 1.6), (.05, 2.1)], 4, THATCH, C_WOOD_DK, wob=.0, seed=seed, cap_top=True,
             center=(0, H + 2.3, 0), col_fn=lambda i, s: mb.jit(mix((.42, .30, .2), (.32, .22, .15), i % 2 * .6), .06))
    mb.box(Vector((0, H + .4, -1.0)), (.25, .5, .25), 0, GLOW, C_GLOW)
    return mb.build(name)


def well(name, seed):
    mb = MB(seed)
    for k in range(16):
        a = k / 16 * math.tau
        for y in range(3):
            mb.box(Vector((math.cos(a + y * .2) * 1.0, .17 + y * .3, math.sin(a + y * .2) * 1.0)), (.42, .28, .3), a + y * .2, STONE,
                   mix(C_STONE, C_MOSS, .3 if y == 0 else 0))
    for side in (-1, 1):
        mb.tube([Vector((side * 1.05, 0, 0)), Vector((side * 1.05, 2.0, 0))], [.09, .08], 6, WOOD, C_WOOD_DK)
    mb.tube([Vector((-1.15, 1.75, 0)), Vector((1.15, 1.75, 0))], [.07, .07], 6, WOOD, C_WOOD)
    mb.lathe([(1.5, 0), (.05, .9)], 4, THATCH, C_WOOD_DK, cap_top=True, center=(0, 2.0, 0),
             col_fn=lambda i, s: mb.jit((.4, .29, .19)))
    mb.lathe([(.18, 0), (.2, .3), (.17, .32)], 8, WOOD, C_WOOD, center=(0, 1.0, 0))
    return mb.build(name)


def export(ob, fname):
    bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True); bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.fbx(filepath=os.path.join(out, fname), use_selection=True, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
                             axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', colors_type='SRGB', bake_space_transform=True, add_leaf_bones=False)


objs = []
for name, ob in [("OV_StumpHouse_0", stump_house("OV_StumpHouse_0", 3, 2.4, 3.8)), ("OV_StumpHouse_1", stump_house("OV_StumpHouse_1", 8, 2.9, 4.4)),
                 ("OV_MushroomHouse", mushroom_house("OV_MushroomHouse", 5))]:
    objs.append(ob)
for ob in windmill("OV_Windmill", 12): objs.append(ob)
for ob in waterwheel("OV_Waterwheel", 21): objs.append(ob)
objs.append(watchtower("OV_Watchtower", 31))
objs.append(well("OV_Well", 41))
for ob in objs:
    oak_bake.bake(ob, ao_strength=.7, edge=.35, ao_distance=1.6)
    export(ob, ob.name + ".fbx")
    info[ob.name] = {"tris": sum(len(p.vertices) - 2 for p in ob.data.polygons), "size": list(ob.dimensions)}
with open(os.path.join(out, "pack2.json"), "w") as fh:
    json.dump(info, fh, indent=1)

# review sheet
scene = bpy.context.scene
x = 0
for ob in objs:
    if ob.name.endswith("_Blades"):
        ob.location = next(o for o in objs if o.name == "OV_Windmill").location + Vector((0, -1.9, 4.6)); continue
    if ob.name.endswith("_Wheel"):
        ob.location = next(o for o in objs if o.name == "OV_Waterwheel").location + Vector((0, 0, 3.2)); continue
    w = max(ob.dimensions.x, 3)
    ob.location = (x + w / 2, 0, 0); x += w + 2
for mat in bpy.data.materials:
    mat.use_nodes = True
    nt = mat.node_tree; bsdf = nt.nodes.get("Principled BSDF")
    vc = nt.nodes.new("ShaderNodeVertexColor"); vc.layer_name = "Col"
    nt.links.new(vc.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = .75
    if mat.name == "OV_Glow":
        nt.links.new(vc.outputs["Color"], bsdf.inputs["Emission Color"]); bsdf.inputs["Emission Strength"].default_value = 3
g = bpy.data.meshes.new("ground"); g.from_pydata([(-10, -40, 0), (x + 10, -40, 0), (x + 10, 40, 0), (-10, 40, 0)], [], [(0, 1, 2, 3)])
go = bpy.data.objects.new("ground", g); scene.collection.objects.link(go)
gm = bpy.data.materials.new("gm"); gm.use_nodes = True; gm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (.14, .18, .09, 1); go.data.materials.append(gm)
sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", 'SUN')); scene.collection.objects.link(sun)
sun.rotation_euler = (math.radians(55), 0, math.radians(-35)); sun.data.energy = 3.5
world = bpy.context.scene.world; world.use_nodes = True
world.node_tree.nodes["Background"].inputs["Color"].default_value = (.5, .6, .75, 1); world.node_tree.nodes["Background"].inputs["Strength"].default_value = .9
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); scene.collection.objects.link(cam)
cam.location = (x / 2, -30, 5.5); cam.rotation_euler = (math.radians(82), 0, 0); cam.data.lens = 22; scene.camera = cam
engines = [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties['engine'].enum_items]
scene.render.engine = 'BLENDER_EEVEE' if 'BLENDER_EEVEE' in engines else 'BLENDER_EEVEE_NEXT'
scene.render.resolution_x, scene.render.resolution_y = 1920, 900
scene.render.filepath = os.path.join(out, "pack2_sheet.png")
bpy.ops.render.render(write_still=True)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(os.path.dirname(__file__), "OakValley_Pack2.blend"))
print("OAKPACK2", json.dumps(info))
