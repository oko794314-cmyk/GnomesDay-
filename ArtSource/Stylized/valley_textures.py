"""Gnomes Day — painted textures for the biome-1 stylized kit (plants + decorations). Original, numpy only.

  python valley_textures.py <out_dir>
"""
import os, sys
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Biomes"))
import paint_textures as PT  # noqa: E402
import stylized_textures as ST  # noqa: E402

OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(__file__), "textures")
os.makedirs(OUT, exist_ok=True)
PT.OUT = OUT
hexc, lerp = PT.hexc, ST.lerp
from PIL import Image  # noqa: E402


def save(name, rgb, alpha=None, height=None, ns=3.0):
    PT.save("T_SB_" + name, rgb, alpha, height, ns)


def save_mask(name, m):
    Image.fromarray((np.clip(m, 0, 1) * 255).astype(np.uint8), "L").save(os.path.join(OUT, f"T_SB_{name}.png"))


def crisp(a): return np.where(a > .5, 1.0, 0.0)


# ---------------------------------------------------------------- spruce bough card (teal needles, warm tips)
def spruce_spray(H=1024, W=1024, seed=31):
    rng = np.random.default_rng(seed)
    c = PT.Canvas(H, W, wrap=False)
    dark, mid, light, tip = hexc("1d4a3c"), hexc("357050"), hexc("5f9e55"), hexc("b5d46e")
    # main twig from left-centre to right, drooping
    x0, y0 = W * .04, H * .42
    pts = [(x0 + t * W * .9, y0 + (t ** 1.6) * H * .22) for t in np.linspace(0, 1, 40)]
    # side twigs
    for i in range(0, 38, 1):
        px, py = pts[i]
        t = i / 39
        for side in (-1, 1):
            ang = side * (0.9 - .3 * t) + .35
            L = W * (.3 - .2 * t) * rng.uniform(.8, 1.1)
            for k in range(18):  # needles along side twig
                u = k / 17
                nx, ny = px + np.cos(ang) * L * u, py + np.sin(ang) * L * u + u * u * H * .05
                lit = np.clip(.25 + .5 * (1 - (ny / H)) + .25 * u + rng.normal(0, .08), 0, 1)
                col = lerp(lerp(dark, mid, min(1, lit * 1.5)), light, max(0, lit - .5) * 2)
                if u > .8 and rng.random() < .5: col = lerp(col, tip, .6)
                for s in (-1, 1):
                    a2 = ang + s * .9 + rng.normal(0, .15)
                    nl = W * .04 * (1 - .4 * u)
                    c.stroke(nx + np.cos(a2) * nl * .6, ny + np.sin(a2) * nl * .6 + nl * .25, a2 + .25 * s, nl, 5.5, col, 1.0,
                             hval=lit, taper=True)
    for i in range(len(pts) - 1):  # twig on top
        c.stroke(pts[i][0], pts[i][1], np.arctan2(pts[i + 1][1] - pts[i][1], pts[i + 1][0] - pts[i][0]), W * .014, 3.2,
                 hexc("4a3326"), 1.0, taper=False)
    save("SpruceSpray", c.rgb, crisp(c.a), c.hgt, 2.0)


# ---------------------------------------------------------------- fern frond (bright, curled tip)
def fern(H=1024, W=512, seed=32):
    """Frond: central rachis, paired pinnae angled up, each pinna = row of rounded leaflets, lit from the top."""
    rng = np.random.default_rng(seed)
    c = PT.Canvas(H, W, wrap=False)
    base, mid, light = hexc("2d5a2a"), hexc("5a9a3c"), hexc("b7d96a")
    n = 22
    for i in range(n):
        t = i / (n - 1)
        x = W * .5 + np.sin(t * 2.0) * W * .05; y = H * .96 - t * H * .9
        Lp = W * .44 * np.sin(np.pi * min(1, .12 + t * .95)) ** .9  # pinna length (widest in the middle)
        col = lerp(lerp(base, mid, min(1, t * 2)), light, max(0, t - .45) * 1.5)
        for s_ in (-1, 1):
            ang = -np.pi / 2 + s_ * (1.15 - .25 * t)  # pinnae sweep up
            m = max(3, int(Lp / (W * .045)))
            for k in range(m):
                u = (k + .5) / m
                lx = x + np.cos(ang) * Lp * u; ly = y + np.sin(ang) * Lp * u + u * u * H * .02
                cc = lerp(col, light, .35 * (1 - u)) if rng.random() < .7 else lerp(col, base, .3)
                sz = W * .03 * (1 - .55 * u) + 3
                c.stroke(lx, ly, ang + s_ * 1.2, sz * 1.5, sz * .8, lerp(cc, base, .5), 1.0, hval=.3, taper=True)
                c.stroke(lx, ly - 1, ang + s_ * 1.2, sz * 1.3, sz * .62, cc, 1.0, hval=.5 + .5 * u, taper=True)
        c.stroke(x, y, -np.pi / 2, H * .03, 3.0, hexc("3b5f26"), 1.0, taper=False)
    save("Fern", c.rgb, crisp(c.a), c.hgt, 2.0)


# ---------------------------------------------------------------- flowers: bellflowers / glow flowers / daisies
def stem(c, x0, y0, h, lean, col, w=3.0):
    pts = []
    for i in range(24):
        t = i / 23
        x = x0 + np.sin(t * 1.4) * lean * h; y = y0 - t * h
        c.stroke(x, y, np.pi / 2 + lean * .8 * t, h / 22, w * (1 - .4 * t) + .8, col, 1.0, taper=False)
        pts.append((x, y))
    return pts


def bellflowers(H=1024, W=1024, seed=33):
    rng = np.random.default_rng(seed)
    c = PT.Canvas(H, W, wrap=False)
    sg, lf = hexc("3e6b32"), hexc("5d9440")
    petal_d, petal_m, petal_l = hexc("4a2f8a"), hexc("7a55c8"), hexc("b79af0")
    for k in range(6):
        x0 = W * rng.uniform(.15, .85); h = H * rng.uniform(.55, .9); lean = rng.normal(0, .12)
        pts = stem(c, x0, H - 4, h, lean, sg)
        for j in range(4):  # leaves at the base
            px, py = pts[2 + j]
            s = 1 if j % 2 else -1
            c.stroke(px + s * W * .03, py, -s * .5 - np.pi / 2 * 0, W * .05, W * .016, lf, 1.0, taper=True)
        for j in range(rng.integers(3, 6)):  # bells hang along the upper stem
            px, py = pts[12 + j * 2]
            s = 1 if j % 2 else -1
            bx, by = px + s * W * .05, py + H * .035
            c.stroke(px + s * W * .015, py + 4, s * .7 + np.pi / 2, W * .02, 2.0, sg, 1.0, taper=False)
            for r, col in ((W * .055, petal_d), (W * .045, petal_m)):
                c.stroke(bx, by, np.pi / 2, r * 1.1, r * .8, col, 1.0, taper=True)
            c.stroke(bx - W * .014, by - H * .01, np.pi / 2, W * .02, W * .009, petal_l, .9, taper=True)
            for q in (-1, 0, 1):  # frilled rim
                c.stroke(bx + q * W * .026, by + H * .048, np.pi / 2, W * .012, W * .012, petal_m, 1.0, taper=False)
    save("Bellflowers", c.rgb, crisp(c.a), c.hgt, 2.0)


def glowflowers(H=1024, W=1024, seed=34):
    rng = np.random.default_rng(seed)
    c = PT.Canvas(H, W, wrap=False)
    em = PT.Canvas(H, W, wrap=False)
    sg, lf = hexc("2f5a3e"), hexc("3f7a52")
    pd, pm, pl, core = hexc("5a2fb0"), hexc("8f63ff"), hexc("cdb8ff"), hexc("fff2c0")
    for k in range(5):
        x0 = W * rng.uniform(.18, .82); h = H * rng.uniform(.45, .8); lean = rng.normal(0, .1)
        pts = stem(c, x0, H - 4, h, lean, sg, 3.5)
        for j in range(3):  # long blade leaves
            s = 1 if j % 2 else -1
            c.stroke(x0 + s * W * .06, H - H * .12 - j * H * .05, np.pi / 2 - s * .6, H * .13, W * .018, lf, 1.0, taper=True)
        fx, fy = pts[-1]
        for p in range(6):  # star petals
            a = p * np.pi / 3 + rng.normal(0, .1) - np.pi / 2
            for r, col, eh in ((W * .07, pd, .5), (W * .055, pm, .8), (W * .03, pl, 1.0)):
                cx, cy = fx + np.cos(a) * r * .9, fy + np.sin(a) * r * .9 * .7
                c.stroke(cx, cy, a, r, r * .32, col, 1.0, taper=True)
                em.stroke(cx, cy, a, r, r * .32, (eh, eh, eh), 1.0, taper=True)
        c.stroke(fx, fy, 0, W * .014, W * .014, core, 1.0, taper=False)
        em.stroke(fx, fy, 0, W * .02, W * .02, (1, 1, 1), 1.0, taper=False)
    save("GlowFlowers", c.rgb, crisp(c.a), c.hgt, 2.0)
    save_mask("GlowFlowers_Emission", em.rgb[..., 0] * crisp(c.a))


def daisies(H=512, W=1024, seed=35):
    rng = np.random.default_rng(seed)
    c = PT.Canvas(H, W, wrap=False)
    lf, lf2 = hexc("3f7a35"), hexc("6aa344")
    for k in range(70):  # low leaves
        x, y = rng.uniform(.04, .96) * W, H * rng.uniform(.75, .98)
        c.stroke(x, y, -np.pi / 2 + rng.normal(0, .6), H * .1, H * .03, lerp(lf, lf2, rng.random()), 1.0, taper=True)
    for k in range(16):
        x0 = W * rng.uniform(.06, .94); h = H * rng.uniform(.35, .8)
        pts = stem(c, x0, H - 4, h, rng.normal(0, .1), hexc("4a7d35"), 2.2)
        fx, fy = pts[-1]
        white = rng.random() < .65
        pc = hexc("fbf6e8") if white else hexc("f2cf4a")
        for p in range(10):
            a = p * 2 * np.pi / 10
            c.stroke(fx + np.cos(a) * H * .035, fy + np.sin(a) * H * .022, a, H * .035, H * .011, pc, 1.0, taper=True)
        c.stroke(fx, fy, 0, H * .016, H * .014, hexc("f0a632") if white else hexc("c96a28"), 1.0, taper=False)
    save("Daisies", c.rgb, crisp(c.a), c.hgt, 2.0)


# ---------------------------------------------------------------- wood planks / logs (warm, painted grain)
def planks(N=1024, seed=36):
    rng = np.random.default_rng(seed)
    c = PT.Canvas(N, N)
    cols = [(0, hexc("4a2e20")), (.4, hexc("7a4f33")), (.75, hexc("a87348")), (1, hexc("cf9f6a"))]
    nb = 6
    for b in range(nb):  # boards run along X (u)
        y0, y1 = b * N / nb, (b + 1) * N / nb
        tone = rng.uniform(.35, .75)
        for _ in range(900):
            x = rng.random() * N; y = rng.uniform(y0 + 6, y1 - 6)
            t = np.clip(tone + rng.normal(0, .12), 0, 1)
            c.stroke(x, y, rng.normal(0, .03), rng.uniform(30, 90), rng.uniform(2, 5), PT.ramp(np.array([t]), cols)[0], .9,
                     hval=t, taper=False)
        for _ in range(int(rng.integers(0, 3))):  # knots
            kx, ky = rng.random() * N, rng.uniform(y0 + 20, y1 - 20)
            for r in (14, 9, 5):
                c.stroke(kx, ky, 0, r * 1.6, r, hexc("3a2318") if r != 9 else hexc("6b4229"), 1.0, hval=.1, taper=False)
        c.stroke(N / 2, y0 + 1, 0, N * .6, 3.5, hexc("24150f"), 1.0, hval=0.0, taper=False)  # seam
        c.stroke(N / 2, y0 + 5, 0, N * .6, 1.5, hexc("d8ad78"), .6, hval=.9, taper=False)  # lit edge
    save("Planks", c.rgb, None, PT.blur(c.hgt, 1), 5.0)


# ---------------------------------------------------------------- mossy roof shingles
def shingles(N=1024, seed=37):
    """Wooden shingles: staggered rows of rounded tiles, each with its own tone, grain, dark bottom lip and moss."""
    rng = np.random.default_rng(seed)
    rows, ncol = 10, 7
    rh, cw = N / rows, N / ncol
    yy, xx = np.mgrid[0:N, 0:N].astype(np.float32)
    grain = PT.fnoise(N, N, 60, rng, aniso=(1, 10))
    rgb = np.zeros((N, N, 3)); hgt = np.zeros((N, N))
    wood = [(0, hexc("3a2a24")), (.5, hexc("6e4a35")), (1, hexc("a57a55"))]
    for r in range(rows):
        off = (r % 2) * .5
        y0 = r * rh
        v = (yy - y0) / rh  # 0 top .. 1 bottom of this row (tile visible part)
        inrow = (v >= 0) & (v < 1)
        u = ((xx / cw - off) % 1.0)
        k = np.floor(xx / cw - off).astype(int) % (ncol)
        tone = rng.uniform(.3, .85, ncol)
        t = tone[k] + (grain - .5) * .35 - .25 * v  # darker toward the bottom lip
        # rounded bottom corners: cut a quarter circle
        edge = np.minimum(u, 1 - u) * cw
        cut = (v > .75) & (edge < (v - .75) * rh * 1.4)
        col = PT.ramp(np.clip(t, 0, 1), wood)
        col[cut] = hexc("20160f")
        gap = edge < 2.2
        col[gap] = hexc("1c130e")
        lip = (v > .9) & ~cut
        col[lip] = col[lip] * .55
        rgb[inrow] = col[inrow]
        hgt[inrow] = (1 - v[inrow]) * .6 + (grain[inrow] - .5) * .2
    moss = PT.fnoise(N, N, 5, rng)
    mm = np.clip((moss - .6) * 4, 0, 1) * np.clip(PT.fnoise(N, N, 40, rng) * 1.6, 0, 1)
    mcol = PT.ramp(PT.fnoise(N, N, 25, rng), [(0, hexc("3f6b2a")), (1, hexc("a3c64c"))])
    rgb = rgb * (1 - mm[..., None]) + mcol * mm[..., None]
    save("Shingles", rgb, None, hgt + mm * .3, 5.0)


# ---------------------------------------------------------------- banner cloth with an original acorn emblem
def banner(H=1024, W=512, seed=38):
    rng = np.random.default_rng(seed)
    c = PT.Canvas(H, W, wrap=False)
    red, red_d, red_l, gold = hexc("9a2a24"), hexc("5c1717"), hexc("c4473a"), hexc("e3b45a")
    c.rgb[:int(H * .84)] = red; c.a[:int(H * .84)] = 1.0
    for _ in range(2200):
        x, y = rng.random() * W, rng.random() * H * .86
        t = np.clip(.5 + .35 * np.sin(x / W * 7) + rng.normal(0, .12), 0, 1)  # folds
        c.stroke(x, y, np.pi / 2, rng.uniform(15, 40), rng.uniform(4, 9), lerp(lerp(red_d, red, min(1, t * 2)), red_l, max(0, t - .5) * 2),
                 1.0, hval=t, taper=False)
    # tattered bottom: 3 tongues
    for k in range(3):
        x = W * (.18 + .32 * k)
        for i in range(20):
            y = H * .82 + i * H * .008
            c.stroke(x + rng.normal(0, 2), y, np.pi / 2, H * .02, W * (.13 - i * .005), red if i < 14 else red_d, 1.0, hval=.5,
                     taper=False)
    # acorn emblem (our own symbol): pointed nut + scaly cap + stem
    cx, cy = W * .5, H * .42
    for r, col in ((1.0, hexc("6b4a1e")), (.9, gold)):
        c.stroke(cx, cy + H * .07, np.pi / 2, H * .11 * r, W * .17 * r, col, 1.0, taper=True)
    c.stroke(cx - W * .05, cy + H * .05, np.pi / 2, H * .05, W * .03, hexc("f6dc95"), .9, taper=True)  # shine
    c.stroke(cx, cy - H * .02, 0, W * .23, H * .055, hexc("6b4a1e"), 1.0, taper=False)
    c.stroke(cx, cy - H * .022, 0, W * .21, H * .047, hexc("c9953f"), 1.0, taper=False)
    for k in range(-3, 4):
        for j in (-1, 0, 1):
            c.stroke(cx + k * W * .05 + j * W * .02, cy - H * .022 + j * H * .014, 0, W * .014, H * .007, hexc("8a6326"), 1.0, taper=False)
    c.stroke(cx + W * .02, cy - H * .08, -np.pi / 2 + .35, H * .03, W * .016, hexc("6b4a1e"), 1.0, taper=False)
    # gold border stitch
    for y in np.linspace(H * .03, H * .8, 60):
        for x in (W * .07, W * .93):
            c.stroke(x, y, np.pi / 2, H * .005, 2.2, gold, .9, taper=False)
    save("Banner", c.rgb, crisp(c.a), c.hgt, 2.0)


# ---------------------------------------------------------------- path dirt with pebbles
def path_dirt(N=1024, seed=39):
    rng = np.random.default_rng(seed)
    b = PT.fnoise(N, N, 5, rng)
    cols = [(0, hexc("5b4233")), (.5, hexc("8c6a4c")), (1, hexc("b99a72"))]
    c = PT.Canvas(N, N); c.rgb = PT.ramp(b, cols); c.hgt = b * .3
    for _ in range(9000):
        x, y = rng.random() * N, rng.random() * N
        t = np.clip(b[int(y), int(x)] + rng.normal(0, .15), 0, 1)
        c.stroke(x, y, rng.normal(0, .4), rng.uniform(6, 18), rng.uniform(2, 5), PT.ramp(np.array([t]), cols)[0], .7, hval=t * .4,
                 taper=True)
    for _ in range(900):  # pebbles: shadow, body, highlight
        x, y = rng.random() * N, rng.random() * N; r = rng.uniform(3, 9)
        g = rng.uniform(.55, .85)
        c.stroke(x + 1.5, y + 2, 0, r, r * .7, hexc("4a372c"), .8, hval=0, taper=False)
        c.stroke(x, y, rng.random() * 3, r, r * .7, (g * .95, g * .9, g * .85), 1.0, hval=.9, taper=False)
        c.stroke(x - r * .3, y - r * .25, 0, r * .35, r * .25, (1, .97, .9), .7, hval=1, taper=False)
    save("PathDirt", c.rgb, None, c.hgt, 4.0)


# ---------------------------------------------------------------- mushroom caps (UV: u = around, v = centre -> rim)
def amanita_cap(N=512, seed=40):
    rng = np.random.default_rng(seed)
    c = PT.Canvas(N, N)
    yy = np.linspace(0, 1, N)[:, None] * np.ones((1, N))
    c.rgb = PT.ramp(yy, [(0, hexc("e0452e")), (.6, hexc("b8281e")), (1, hexc("7a1616"))])
    for _ in range(1500):
        x, y = rng.random() * N, rng.random() * N
        t = np.clip(y / N + rng.normal(0, .1), 0, 1)
        c.stroke(x, y, 0, rng.uniform(8, 20), rng.uniform(3, 6), PT.ramp(np.array([t]), [(0, hexc("ef6040")), (1, hexc("8a1a18"))])[0], .5,
                 taper=False)
    for _ in range(26):  # white warts
        x, y = rng.random() * N, rng.uniform(.05, .8) * N; r = rng.uniform(10, 22)
        c.stroke(x, y, 0, r, r * .75, hexc("e9ddc8"), 1.0, taper=False)
        c.stroke(x - r * .2, y - r * .2, 0, r * .5, r * .35, hexc("fffaf0"), 1.0, taper=False)
    save("AmanitaCap", c.rgb, None, None)


def glow_cap(N=512, seed=41):
    rng = np.random.default_rng(seed)
    c = PT.Canvas(N, N)
    yy = np.linspace(0, 1, N)[:, None] * np.ones((1, N))
    c.rgb = PT.ramp(yy, [(0, hexc("bff4ff")), (.5, hexc("4fb6e8")), (1, hexc("2a5fb0"))])
    for _ in range(1200):
        x, y = rng.random() * N, rng.random() * N
        c.stroke(x, y, np.pi / 2, rng.uniform(10, 26), 3, PT.ramp(np.array([y / N]), [(0, hexc("e0fbff")), (1, hexc("3a7ad0"))])[0], .45,
                 taper=False)
    save("GlowCap", c.rgb, None, None)


if __name__ == "__main__":
    for f in (spruce_spray, fern, bellflowers, glowflowers, daisies, planks, shingles, banner, path_dirt, amanita_cap, glow_cap):
        f()
