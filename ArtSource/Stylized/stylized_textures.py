"""Gnomes Day — "storybook" painted textures (style pass 1, 2026-12-06).

  python stylized_textures.py <out_dir>

Original, generated with numpy only (no game rips, no photos). The look we are after:
  * big readable colour masses first, brush strokes on top (you can see the brush),
  * light baked into the albedo softly (top/upper-left lighter), shadows are COLOURED (violet/teal), never grey-black,
  * saturated but not neon: warm sunny greens, warm browns, beige-grey stone with cool shadow.
Writes T_SB_<name>_BaseColor.png (+ _Normal.png from painted height; RGBA for cards).
"""
import os, sys
import numpy as np
from PIL import Image

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Biomes"))
import paint_textures as PT  # noqa: E402  (reuse Canvas / fnoise / ramp / normal_from_height)

OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(__file__), "textures")
os.makedirs(OUT, exist_ok=True)
PT.OUT = OUT
hexc = PT.hexc


def lerp(a, b, t): return np.asarray(a) * (1 - t) + np.asarray(b) * t


def save(name, rgb, alpha=None, height=None, nstrength=4.0):
    PT.save("T_SB_" + name, rgb, alpha, height, nstrength)


# ---------------------------------------------------------------- leaf clump card (oak/beech-like, chunky leaves)
def leaf_card(N=1024, seed=21):
    """A loose spray of leaves (NOT a rosette): irregular blob outline, light from the top, depth by draw order."""
    rng = np.random.default_rng(seed)
    c = PT.Canvas(N, N, wrap=False)
    deep, mid, light, hi = hexc("244f2c"), hexc("4a8a36"), hexc("8fc244"), hexc("dbe874")
    cool = hexc("2c5c58")  # teal shadow
    blobs = [(N * rng.uniform(.3, .7), N * rng.uniform(.3, .7), N * rng.uniform(.2, .3)) for _ in range(5)]

    def inside(x, y):
        return any((x - bx) ** 2 + (y - by) ** 2 < br ** 2 for bx, by, br in blobs)
    leaves = []
    while len(leaves) < 560:
        x, y = rng.uniform(.06, .94) * N, rng.uniform(.06, .94) * N
        if inside(x, y): leaves.append((rng.random(), x, y))
    leaves.sort(key=lambda t: t[0])  # depth: back first
    for d, x, y in leaves:
        up = 1 - y / N
        lit = np.clip(.12 + .5 * d + .55 * (up - .4) + rng.normal(0, .08), 0, 1)
        if lit < .3:
            col = lerp(cool, deep, lit / .3)
        elif lit < .65:
            col = lerp(deep, mid, (lit - .3) / .35)
        else:
            col = lerp(mid, light, (lit - .65) / .35)
        col = np.clip(np.asarray(col) * (1 + rng.normal(0, .05, 3)), 0, 1)
        ang = -np.pi / 2 + rng.normal(0, 1.1)  # leaves mostly hang/point outward-down, varied
        L = N * rng.uniform(.035, .055)
        W = L * rng.uniform(.48, .62)
        c.stroke(x, y, ang, L * 1.08, W * 1.16, lerp(col, hexc("16301f"), .55), 1.0, hval=.2 + .6 * d, taper=True)  # outline
        c.stroke(x, y, ang, L, W, col, 1.0, hval=.3 + .7 * d, taper=True)
        if lit > .5:  # sunlit upper edge of the leaf
            hl = lerp(col, hi, .5)
            c.stroke(x + np.sin(ang) * W * .3, y - abs(np.cos(ang)) * W * .3, ang, L * .65, W * .28, hl, .8, taper=True)
        c.stroke(x, y, ang, L * .75, max(1.2, W * .07), lerp(col, deep, .45), .45, taper=False)
    a = np.clip(c.a * 1.6, 0, 1)
    a = np.where(a > .5, 1.0, a * 2 * .999)
    save("LeafClump", c.rgb, a, c.hgt, 3.0)


# ---------------------------------------------------------------- bark (warm brown, violet grooves, vertical strokes)
def bark(N=1024, seed=22):
    rng = np.random.default_rng(seed)
    base = PT.fnoise(N, N, 6, rng, aniso=(1, 4))
    cols = [(0, hexc("3a2836")), (.35, hexc("5a3b2c")), (.7, hexc("7f553a")), (1, hexc("a8774c"))]
    c = PT.Canvas(N, N)
    c.rgb = PT.ramp(base * .8 + .1, cols)
    c.hgt = base * .3
    for _ in range(4200):
        x, y = rng.random() * N, rng.random() * N
        t = base[int(y) % N, int(x) % N]
        t = np.clip(t + rng.normal(0, .18), 0, 1)
        col = PT.ramp(np.array([t]), cols)[0]
        L = rng.uniform(30, 110); W = rng.uniform(4, 9)
        c.stroke(x, y, np.pi / 2 + rng.normal(0, .08), L, W, col, .9, hval=t, bristle=.25, rng=rng)
    # deep grooves
    for _ in range(140):
        x, y = rng.random() * N, rng.random() * N
        c.stroke(x, y, np.pi / 2 + rng.normal(0, .05), rng.uniform(80, 220), rng.uniform(2.5, 4.5),
                 hexc("2c1e2c"), .85, hval=0.0)
    # sunny highlights on ridges
    for _ in range(500):
        x, y = rng.random() * N, rng.random() * N
        if base[int(y) % N, int(x) % N] > .55:
            c.stroke(x, y, np.pi / 2, rng.uniform(15, 45), rng.uniform(1.5, 3), hexc("c99662"), .6, hval=1.0)
    save("Bark", c.rgb, None, PT.blur(c.hgt, 1), 6.0)


# ---------------------------------------------------------------- stone (beige-grey planes, cool shadow, warm light)
def stone(N=1024, seed=23):
    rng = np.random.default_rng(seed)
    big = PT.fnoise(N, N, 3, rng)
    midn = PT.fnoise(N, N, 10, rng)
    cols = [(0, hexc("5f6178")), (.3, hexc("8c8a92")), (.6, hexc("b3a78f")), (.85, hexc("d6c8a8")), (1, hexc("eadfc2"))]
    c = PT.Canvas(N, N)
    t0 = np.clip(big * .7 + midn * .3, 0, 1)
    # posterise a little: stone reads as flat painted planes
    t0 = np.round(t0 * 6) / 6 * .7 + t0 * .3
    # big flat "planes" (tileable voronoi cells), each with its own tone, like a painter blocking in facets
    pts = rng.random((40, 2)) * N; tones = rng.normal(0, .07, 40)
    yy, xx = np.mgrid[0:N, 0:N].astype(np.float32)
    best = np.full((N, N), 1e12, np.float32); cell = np.zeros((N, N), int)
    for i, (px, py) in enumerate(pts):
        dx = np.abs(xx - px); dx = np.minimum(dx, N - dx); dy = np.abs(yy - py); dy = np.minimum(dy, N - dy)
        dd = dx * dx + dy * dy; m = dd < best; best[m] = dd[m]; cell[m] = i
    t0 = np.clip(t0 + tones[cell], 0, 1)
    c.rgb = PT.ramp(t0, cols)
    c.hgt = t0 * .5
    for _ in range(5200):  # flat, wide brush (palette-knife) strokes
        x, y = rng.random() * N, rng.random() * N
        t = np.clip(t0[int(y) % N, int(x) % N] + rng.normal(0, .07), 0, 1)
        col = PT.ramp(np.array([t]), cols)[0]
        ang = rng.normal(.25, .5)
        c.stroke(x, y, ang, rng.uniform(18, 60), rng.uniform(8, 20), col, .8, hval=t * .6, taper=False)
    for _ in range(0):  # cracks (off: read as twigs; rock facets carry the structure): dark violet line + light lip above
        x, y = rng.random() * N, rng.random() * N
        ang = rng.uniform(0, np.pi)
        for k in range(int(rng.integers(3, 8))):
            L = rng.uniform(15, 40)
            c.stroke(x, y, ang, L, 3.5, hexc("4a3f5c"), .85, hval=0.0, taper=True)
            c.stroke(x, y - 5, ang, L * .9, 2.2, hexc("efe2c0"), .55, hval=.7, taper=True)
            x += np.cos(ang) * L * 1.6; y += np.sin(ang) * L * 1.6; ang += rng.normal(0, .5)
    save("Stone", c.rgb, None, PT.blur(c.hgt, 1), 5.0)


# ---------------------------------------------------------------- moss (soft cushion dabs)
def moss(N=512, seed=24):
    rng = np.random.default_rng(seed)
    b = PT.fnoise(N, N, 5, rng)
    cols = [(0, hexc("2e5a2c")), (.5, hexc("5c8f33")), (1, hexc("a8c94a"))]
    c = PT.Canvas(N, N)
    c.rgb = PT.ramp(b, cols)
    for _ in range(9000):
        x, y = rng.random() * N, rng.random() * N
        t = np.clip(b[int(y), int(x)] + rng.normal(0, .15), 0, 1)
        r = rng.uniform(2, 6)
        c.stroke(x, y, rng.random() * 3, r, r * .8, PT.ramp(np.array([t]), cols)[0], .8, hval=t, taper=False)
    save("Moss", c.rgb, None, c.hgt, 3.0)


# ---------------------------------------------------------------- grass blades card (dark root -> sunny tip)
def grass_card(H=512, W=512, seed=25):
    rng = np.random.default_rng(seed)
    c = PT.Canvas(H, W, wrap=False)
    root, mid, tip, warm = hexc("3a6a32"), hexc("5d9a3a"), hexc("bfdc5e"), hexc("e8de7e")
    blades = sorted([(rng.random(), rng.uniform(.1, .9)) for _ in range(64)])
    for depth, bx in blades:
        hgt = H * rng.uniform(.55, .97)
        lean = rng.normal(0, .25)
        n = 18
        x0, y0 = bx * W, H - 2
        for i in range(n):
            t = i / (n - 1)
            x = x0 + np.sin(t * 1.6) * lean * hgt * .45
            y = y0 - t * hgt
            w = (1 - t) ** .8 * W * .018 + 1.2
            col = lerp(lerp(root, mid, min(1, t * 1.8)), tip, max(0, t - .45) / .55)
            if rng.random() < .2: col = lerp(col, warm, .35 * t)
            col = lerp(col, root, (1 - depth) * .25)  # back blades darker
            c.stroke(x, y, np.pi / 2 + lean * .6 * t, hgt / n * 1.1, w, col, 1.0, hval=t, taper=False)
    a = np.where(c.a > .45, 1.0, 0.0)
    save("GrassBlades", c.rgb, a, c.hgt, 2.0)


# ---------------------------------------------------------------- painted meadow ground (for the preview + terrain)
def meadow(N=1024, seed=26):
    rng = np.random.default_rng(seed)
    b = PT.fnoise(N, N, 4, rng); m = PT.fnoise(N, N, 14, rng)
    cols = [(0, hexc("2f5a2a")), (.4, hexc("4f8a34")), (.75, hexc("7fae3e")), (1, hexc("b9cf58"))]
    c = PT.Canvas(N, N)
    t0 = np.clip(b * .65 + m * .35, 0, 1)
    c.rgb = PT.ramp(t0, cols)
    for _ in range(16000):
        x, y = rng.random() * N, rng.random() * N
        t = np.clip(t0[int(y), int(x)] + rng.normal(0, .12), 0, 1)
        c.stroke(x, y, -np.pi / 2 + rng.normal(0, .5), rng.uniform(6, 16), rng.uniform(1.5, 3),
                 PT.ramp(np.array([t]), cols)[0], .85, hval=t, taper=True)
    for _ in range(260):  # tiny flowers dabs
        x, y = rng.random() * N, rng.random() * N
        col = [hexc("f2e6a0"), hexc("c9a6e8"), hexc("ffffff")][rng.integers(3)]
        c.stroke(x, y, 0, 2.2, 2.2, col, .9, hval=1, taper=False)
    save("Meadow", c.rgb, None, c.hgt, 2.0)


if __name__ == "__main__":
    for f in (leaf_card, bark, stone, moss, grass_card, meadow):
        f()
