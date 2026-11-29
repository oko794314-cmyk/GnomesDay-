# Route-first terrain for Gnomes Day maps.
# One continuous heightfield: terraces (cliff steps) + side mountains + a walk route that is carved into a
# grade-limited ramp/gorge so the gnome can always walk from GD_Spawn to GD_Exit. Stream optional.
import bpy, bmesh, math, random
from mathutils import Vector, noise
from mathutils.kdtree import KDTree
from h import *
import tree as T

GNOME_STEP = 0.255       # CharacterController.stepOffset (Unity)
GNOME_RADIUS = 0.29
MAX_GRADE = 0.34         # ~19 deg along the route


class Route:
    def __init__(self, cfg):
        self.cfg = cfg
        r = random.Random(cfg.get("seed", 1))
        self.seed = cfg.get("seed", 1)
        self.terraces = cfg["terraces"]           # list of (y_boundary, height, wiggle)
        self.side_x = cfg.get("side_x", 52)
        self.side_h = cfg.get("side_h", 28)
        self.base_noise = cfg.get("base_noise", 1.2)
        # dense route samples
        pts = T.catmull([Vector((p[0], p[1], 0)) for p in cfg["route"]], 12)
        dense = [pts[0]]
        for p in pts[1:]:
            while (p - dense[-1]).length > 0.5:
                dense.append(dense[-1] + (p - dense[-1]).normalized() * 0.5)
        self.rpts = dense
        self.rkd = self._kd(dense)
        # stream
        self.spts = []
        if cfg.get("stream"):
            sp = T.catmull([Vector((p[0], p[1], 0)) for p in cfg["stream"]], 12)
            dd = [sp[0]]
            for p in sp[1:]:
                while (p - dd[-1]).length > 0.6:
                    dd.append(dd[-1] + (p - dd[-1]).normalized() * 0.6)
            self.spts = dd
            self.skd = self._kd(dd)
        # grade-limited route profile: never higher than the raw ground, climbs at most MAX_GRADE
        raw = [self.raw(p.x, p.y) for p in self.rpts]
        # bridged spans (e.g. over a chasm): the profile must not be dragged down into the gap
        self._spans = []
        for (y0, y1) in cfg.get("bridges", []):
            idx = [i for i, p in enumerate(self.rpts) if y0 <= p.y <= y1]
            if idx:
                i0, i1 = max(idx[0] - 1, 0), min(idx[-1] + 1, len(raw) - 1)
                self._spans.append((i0, i1))
                for i in range(i0, i1 + 1):
                    t = (i - i0) / max(i1 - i0, 1)
                    raw[i] = raw[i0] + (raw[i1] - raw[i0]) * t
        z = raw[:]
        flat = cfg.get("flats", [])          # (index_fraction_a, index_fraction_b) kept as level landings
        for _ in range(2):
            for i in range(1, len(z)):
                z[i] = min(z[i], z[i - 1] + MAX_GRADE * 0.5)
            for i in range(len(z) - 2, -1, -1):
                z[i] = min(z[i], z[i + 1] + MAX_GRADE * 0.5)
        # light smoothing for comfort
        for _ in range(6):
            z = [z[0]] + [(z[i - 1] + 2 * z[i] + z[i + 1]) / 4 for i in range(1, len(z) - 1)] + [z[-1]]
        # bridged spans keep a straight deck between their ends (terrain below untouched, e.g. a chasm)
        self.bridged = [False] * len(z)
        for (i0, i1) in self._spans:
            za, zb = z[i0], z[i1]
            for i in range(i0, i1 + 1):
                t = (i - i0) / max(i1 - i0, 1)
                z[i] = za + (zb - za) * t
                self.bridged[i] = True
        # boardwalk: where the route would sink below the marsh level it becomes a plank walk at that level
        self.board_level = cfg.get("boardwalk_level")
        self.board = [False] * len(z)
        if self.board_level is not None:
            for i in range(len(z)):
                if z[i] < self.board_level and not self.bridged[i]:
                    z[i] = self.board_level
                    self.board[i] = True
        self.rz = z
        if self.spts:
            sraw = [self.raw(p.x, p.y) for p in self.spts]
            # stream always flows downhill from first point: running minimum
            sz = sraw[:]
            for i in range(1, len(sz)):
                sz[i] = min(sz[i], sz[i - 1])
            self.sz = sz

    @staticmethod
    def _kd(pts):
        kd = KDTree(len(pts))
        for i, p in enumerate(pts):
            kd.insert((p.x, p.y, 0), i)
        kd.balance()
        return kd

    # ---------- height ----------
    def raw(self, x, y):
        p = Vector((x, y, 0))
        s = self.seed
        h = self.base_noise * fbm(p * 0.03 + Vector((s, 3, 0)), 3) + 0.35 * fbm(p * 0.11 + Vector((0, s, 1)), 2)
        for (yb, hh, wig) in self.terraces:
            yy = yb + wig * noise.noise(Vector((x * 0.025, yb * 0.01, s)))
            h += hh * smoothstep(yy - 2.2, yy + 2.2, y)
        ax = abs(x - self.cfg.get("side_cx", 0) - 4 * noise.noise(Vector((0, y * 0.02, s))))
        h += self.side_h * smoothstep(self.side_x, self.side_x + 14, ax) * (0.75 + 0.5 * (noise.noise(Vector((x * 0.04, y * 0.04, s + 5))) * 0.5 + 0.5))
        for hl in self.cfg.get("hills", []):
            cx, cy, rad, hh = hl[:4]
            inner = hl[4] if len(hl) > 4 else 0.3
            d = (Vector((x, y)) - Vector((cx, cy))).length
            d += 3.0 * noise.noise(Vector((x * 0.05, y * 0.05, s + 9))) * (1 - inner)
            h += hh * (1 - smoothstep(rad * inner, rad, d))
        h += self.cfg.get("offset", 0.0)
        for (yc, wdt, dep) in self.cfg.get("chasms", []):
            yy = yc + 3.0 * noise.noise(Vector((x * 0.04, s, 2)))
            h -= dep * (1 - smoothstep(wdt * 0.35, wdt * 0.5, abs(y - yy)))
        for (cx, cy, rad, dd) in self.cfg.get("ponds", []):
            d = (Vector((x, y)) - Vector((cx, cy))).length
            h -= dd * (1 - smoothstep(rad * 0.4, rad, d))
        return h

    def route_info(self, x, y):
        co, i, d = self.rkd.find((x, y, 0))
        return d, self.rz[i], i

    def stream_info(self, x, y):
        if not self.spts:
            return 1e9, 0, 0
        co, i, d = self.skd.find((x, y, 0))
        return d, self.sz[i], i

    def H(self, x, y):
        h = self.raw(x, y)
        cw = self.cfg.get("corridor", 2.6)
        d, rz, i = self.route_info(x, y)
        k = 1 - smoothstep(cw, cw + 5.5, d)
        if self.board[i] or (self.bridged[i] and self._mid_span(i)):
            k = 0.0
        h = h * (1 - k) + rz * k + 0.0
        ds, sz, j = self.stream_info(x, y)
        if ds < 7:
            bed = sz - 1.1
            kk = 1 - smoothstep(1.4, 5.0, ds)
            h = min(h, h * (1 - kk) + bed * kk)
        return h

    def _mid_span(self, i, keep=8):
        """inside a bridged span but away from its abutments (the abutments are carved to deck level)"""
        for (i0, i1) in self._spans:
            if i0 + keep <= i <= i1 - keep:
                return True
        return False

    def path_dist(self, x, y):
        return self.route_info(x, y)[0]

    def stream_dist(self, x, y):
        return self.stream_info(x, y)[0]

    def slope(self, x, y, e=0.6):
        dx = (self.H(x + e, y) - self.H(x - e, y)) / (2 * e)
        dy = (self.H(x, y + e) - self.H(x, y - e)) / (2 * e)
        return math.sqrt(dx * dx + dy * dy), Vector((-dx, -dy, 1)).normalized()

    # ---------- meshes ----------
    def ground(self, name, xr, yr, res, c, palette):
        nx, ny = int((xr[1] - xr[0]) / res), int((yr[1] - yr[0]) / res)
        bm = bmesh.new()
        rows = []
        for j in range(ny + 1):
            row = []
            y = yr[0] + j * res
            for i in range(nx + 1):
                x = xr[0] + i * res
                row.append(bm.verts.new((x, y, self.H(x, y))))
            rows.append(row)
        for j in range(ny):
            for i in range(nx):
                bm.faces.new((rows[j][i], rows[j][i + 1], rows[j + 1][i + 1], rows[j + 1][i]))
        me = bpy.data.meshes.new(name)
        bm.to_mesh(me)
        bm.free()
        o = new_obj(name, me, c)
        smooth(o, 70)
        vc = vcol_layer(me)
        for v in me.vertices:
            x, y, z = v.co
            vc.data[v.index].color = (*palette(self, x, y, z, v.normal), 1)
        return o

    def water_ribbon(self, name, c, width=3.0):
        """Stream surface; steep drops become waterfall faces automatically (same ribbon)."""
        if not self.spts:
            return None
        bm = bmesh.new()
        uv = bm.loops.layers.uv.new("UVMap")
        rows = []
        acc = 0
        for i, p in enumerate(self.spts):
            a = self.spts[max(i - 1, 0)]; b = self.spts[min(i + 1, len(self.spts) - 1)]
            d = (b - a); d.z = 0; d.normalize()
            side = Vector((-d.y, d.x, 0))
            if i:
                acc += 0.6
            z = self.sz[i] - 0.55
            row = [(bm.verts.new(Vector((p.x, p.y, z)) + side * s * width / 2), (s + 1) / 2, acc / width) for s in (-1, -0.5, 0, 0.5, 1)]
            rows.append(row)
        for i in range(len(rows) - 1):
            for k in range(4):
                vs = (rows[i][k], rows[i][k + 1], rows[i + 1][k + 1], rows[i + 1][k])
                f = bm.faces.new([v[0] for v in vs])
                for lp, v in zip(f.loops, vs):
                    lp[uv].uv = (v[1], v[2])
        me = bpy.data.meshes.new(name)
        bm.to_mesh(me)
        bm.free()
        o = new_obj(name, me, c)
        smooth(o, 80)
        return o


def dress_cliffs(route, kit, c, prefix, xr, yr, step=2.2, min_slope=1.1, seed=1, keep_path=4.0, embed=0.62, smin=1.6, smax=3.6, maxn=2500):
    """Boulders over steep heightfield faces, embedded deep and kept away from the walk route."""
    r = random.Random(seed)
    n = 0
    y = yr[0]
    while y < yr[1] and n < maxn:
        x = xr[0]
        while x < xr[1] and n < maxn:
            jx, jy = x + r.uniform(-step * 0.4, step * 0.4), y + r.uniform(-step * 0.4, step * 0.4)
            s, nrm = route.slope(jx, jy)
            if s > min_slope and route.path_dist(jx, jy) > keep_path and route.stream_dist(jx, jy) > 3.0:
                sc_ = r.uniform(smin, smax)
                z = route.H(jx, jy)
                hz = Vector((nrm.x, nrm.y, 0))
                yaw = math.atan2(hz.y, hz.x) if hz.length > 1e-3 else r.uniform(0, 6.28)
                o = bpy.data.objects.new(f"{prefix}{n:04d}", r.choice(kit).data)
                o.location = Vector((jx, jy, z)) - nrm * sc_ * embed
                o.rotation_euler = (r.uniform(-.2, .2), r.uniform(-.2, .2), yaw + r.uniform(-.5, .5))
                o.scale = (sc_ * r.uniform(1.0, 1.4), sc_ * r.uniform(0.8, 1.1), sc_ * r.uniform(0.45, 0.7))
                c.objects.link(o)
                n += 1
            x += step
        y += step
    print(prefix, "boulders", n)
    return n


import re as _re
_DEC = _re.compile(r"(_nocol|glow|grass|fern|bush|flower|canopy|leaf|water|stream|flame|cloth|ivy|vine|reed|spark|_g\d|_fl\d|_bu\d)", _re.I)


def _hidden(o):
    return any(c.hide_render or "KIT" in c.name or "SRC" in c.name for c in o.users_collection)


def walk_check(route, name_filter=None, report=20):
    """Walk the route with the gnome capsule: ground steps and blocking geometry (non-DEC meshes)."""
    sc = bpy.context.scene
    hidden = [o for o in sc.objects if o.type == 'MESH' and (_hidden(o) or _DEC.search(o.name)) and not o.hide_get()]
    for o in hidden:
        o.hide_set(True)
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()
    bad = []
    prev = None
    for i in range(0, len(route.rpts), 2):
        p = route.rpts[i]
        hit = sc.ray_cast(dg, Vector((p.x, p.y, route.rz[i] + 6)), Vector((0, 0, -1)))
        if not hit[0]:
            bad.append((i, "no ground", tuple(round(c, 1) for c in p)))
            continue
        z = hit[1].z
        if prev is not None:
            dz = z - prev[1]
            dist = (p - prev[0]).length
            if dz > GNOME_STEP + dist * 0.7:          # neither a step nor a walkable slope
                bad.append((i, f"step {dz:.2f}m by {hit[4].name}", tuple(round(c, 1) for c in p)))
        # obstruction at knee/chest height toward the next sample
        if i + 4 < len(route.rpts):
            q = route.rpts[i + 4]
            d = (q - p); d.z = 0
            if d.length > 1e-3:
                d.normalize()
                for hgt in (0.5, 1.2):
                    h2 = sc.ray_cast(dg, Vector((p.x, p.y, z + hgt)), d, distance=2.0)
                    if h2[0] and h2[2].z < 0.6:
                        bad.append((i, f"blocked by {h2[4].name} at {hgt}m", tuple(round(c, 1) for c in p)))
                        break
        prev = (p, z)
    for o in hidden:
        o.hide_set(False)
    print("WALKCHECK samples", len(route.rpts) // 2, "problems", len(bad))
    for b in bad[:report]:
        print("  ", b)
    return bad


def backdrop(route, name, inner_x, inner_y, outer_x, outer_y, res, c, palette, wall_h=55.0):
    """Coarse terrain ring around the playable rect: same height at the seam, then mountains rising outward,
    so the gnome never sees the tile edge. Faces inside the inner rect are skipped."""
    def Hb(x, y):
        h = route.H(x, y)
        dx = max(inner_x[0] - x, x - inner_x[1], 0.0)
        dy = max(inner_y[0] - y, y - inner_y[1], 0.0)
        d = math.sqrt(dx * dx + dy * dy)
        n = noise.noise(Vector((x * 0.02, y * 0.02, 7.0))) * 0.5 + 0.5
        return h + wall_h * smoothstep(0.0, 45.0, d) * (0.6 + 0.6 * n) + 6.0 * fbm(Vector((x, y, 0)) * 0.03, 3) * smoothstep(0, 20, d)
    nx, ny = int((outer_x[1] - outer_x[0]) / res), int((outer_y[1] - outer_y[0]) / res)
    bm = bmesh.new()
    rows = []
    for j in range(ny + 1):
        y = outer_y[0] + j * res
        rows.append([bm.verts.new((outer_x[0] + i * res, y, Hb(outer_x[0] + i * res, y))) for i in range(nx + 1)])
    for j in range(ny):
        for i in range(nx):
            x0, y0 = outer_x[0] + i * res, outer_y[0] + j * res
            if x0 >= inner_x[0] and x0 + res <= inner_x[1] and y0 >= inner_y[0] and y0 + res <= inner_y[1]:
                continue
            bm.faces.new((rows[j][i], rows[j][i + 1], rows[j + 1][i + 1], rows[j + 1][i]))
    loose = [v for v in bm.verts if not v.link_faces]
    bmesh.ops.delete(bm, geom=loose, context='VERTS')
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = new_obj(name, me, c)
    smooth(o, 70)
    vc = vcol_layer(me)
    for v in me.vertices:
        vc.data[v.index].color = (*palette(route, v.co.x, v.co.y, v.co.z, v.normal), 1)
    return o, Hb
