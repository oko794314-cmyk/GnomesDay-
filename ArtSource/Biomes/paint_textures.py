"""Gnomes Day — painted (hand-painted look) tileable textures, generated with numpy only.

  python paint_textures.py <out_dir>

Every texture is built like a painting: big tonal masses first (low-frequency colour fields), then thousands of
oriented brush strokes that sample those masses, then painted occlusion in the gaps and light on the edges.
Writes <name>_BaseColor.png (+ _Normal.png from the painted height, + alpha for cards). All original, no photo sources.
"""
import numpy as np, os, sys
from PIL import Image

OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(__file__), "textures")
os.makedirs(OUT, exist_ok=True)


def fnoise(n, m, scale, rng, aniso=(1.0, 1.0)):
    """Periodic (tileable) smooth noise: white noise filtered in Fourier space, 0..1."""
    w = rng.standard_normal((n, m))
    fy = np.fft.fftfreq(n)[:, None] * n / aniso[1]
    fx = np.fft.fftfreq(m)[None, :] * m / aniso[0]
    f = np.sqrt(fx ** 2 + fy ** 2)
    filt = np.exp(-(f / scale) ** 2)
    r = np.real(np.fft.ifft2(np.fft.fft2(w) * filt))
    r -= r.min(); r /= r.max() + 1e-9
    return r


def ramp(t, stops):
    """Colour ramp: stops = [(pos, (r,g,b)), ...]."""
    t = np.clip(t, 0, 1)
    out = np.zeros(t.shape + (3,))
    ps = [s[0] for s in stops]
    for c in range(3):
        out[..., c] = np.interp(t, ps, [s[1][c] for s in stops])
    return out


class Canvas:
    def __init__(self, h, w, wrap=True):
        self.h, self.w, self.wrap = h, w, wrap
        self.rgb = np.zeros((h, w, 3)); self.a = np.zeros((h, w)); self.hgt = np.zeros((h, w))

    def stroke(self, cx, cy, ang, L, W, col, alpha=1.0, hval=None, bristle=None, rng=None, taper=True):
        R = int(max(L, W)) + 2
        ys, xs = np.mgrid[-R:R + 1, -R:R + 1].astype(float)
        ca, sa = np.cos(ang), np.sin(ang)
        u = (xs * ca + ys * sa) / max(L, 1e-3)
        v = (-xs * sa + ys * ca) / max(W, 1e-3)
        if taper:  # brush is fatter at the start, thin at the end
            v = v / np.clip(1.0 - 0.45 * (u + 1) / 2, .3, 1)
        m = np.clip(1 - (u ** 2 + v ** 2), 0, 1) ** .6
        if bristle is not None:
            m *= 1 - bristle * (0.5 + 0.5 * np.sin(v * 9 + (rng.random() * 6 if rng is not None else 0)))
        m *= alpha
        iy = (np.arange(-R, R + 1) + int(cy)); ix = (np.arange(-R, R + 1) + int(cx))
        if self.wrap:
            iy %= self.h; ix %= self.w
            sl = np.ix_(iy, ix); mm = m
        else:
            oky = (iy >= 0) & (iy < self.h); okx = (ix >= 0) & (ix < self.w)
            if not oky.any() or not okx.any(): return
            sl = np.ix_(iy[oky], ix[okx]); mm = m[np.ix_(oky, okx)]
        self.rgb[sl] = self.rgb[sl] * (1 - mm[..., None]) + np.asarray(col) * mm[..., None]
        self.a[sl] = np.maximum(self.a[sl], mm)
        if hval is not None:
            self.hgt[sl] = self.hgt[sl] * (1 - mm) + hval * mm


def normal_from_height(h, strength=4.0):
    gx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * strength
    gy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * strength
    n = np.dstack([-gx, gy, np.ones_like(h)])  # OpenGL / Unity convention (green up)
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    return n * .5 + .5


def blur(a, k=2):
    for _ in range(k):
        a = (a + np.roll(a, 1, 0) + np.roll(a, -1, 0) + np.roll(a, 1, 1) + np.roll(a, -1, 1)) / 5
    return a


def save(name, rgb, alpha=None, height=None, nstrength=4.0):
    rgb = np.clip(rgb, 0, 1)
    srgb = (rgb ** (1 / 2.2) * 255).astype(np.uint8) if False else (rgb * 255).astype(np.uint8)
    if alpha is not None:
        img = Image.fromarray(np.dstack([srgb, (np.clip(alpha, 0, 1) * 255).astype(np.uint8)]), "RGBA")
    else:
        img = Image.fromarray(srgb, "RGB")
    img.save(os.path.join(OUT, f"{name}_BaseColor.png"))
    if height is not None:
        Image.fromarray((normal_from_height(height, nstrength) * 255).astype(np.uint8), "RGB").save(
            os.path.join(OUT, f"{name}_Normal.png"))
    print("saved", name)


# colours are authored in display (sRGB) space, like a painter's palette
def hexc(s): return tuple(int(s[i:i + 2], 16) / 255 for i in (0, 2, 4))


# ------------------------------------------------------------------ 1. spruce bark (tiles, vertical plates)
def bark(N=1024, seed=1):
    rng = np.random.default_rng(seed)
    big = fnoise(N, N, 6, rng, (1, 4))
    pal = [(0, hexc("2a1c15")), (.35, hexc("4a3326")), (.65, hexc("6b4e3a")), (1, hexc("8c7360"))]
    c = Canvas(N, N)
    c.rgb[:] = ramp(big * .6 + .2, pal); c.hgt[:] = .3
    # bark plates: long vertical strokes, light on the ridges
    for _ in range(2600):
        x, y = rng.random() * N, rng.random() * N
        t = big[int(y) % N, int(x) % N]
        L = rng.uniform(50, 140); W = rng.uniform(10, 24)
        col = np.array(ramp(np.array(t * .7 + rng.uniform(.1, .4)), pal)) * rng.uniform(.9, 1.1)
        c.stroke(x, y, np.pi / 2 + rng.normal(0, .08), L, W, col, .85, hval=rng.uniform(.5, .9), bristle=.25, rng=rng)
    # dark furrows between plates
    for _ in range(420):
        x, y = rng.random() * N, rng.random() * N
        c.stroke(x, y, np.pi / 2 + rng.normal(0, .05), rng.uniform(60, 160), rng.uniform(3, 6), hexc("1a110c"), .85, hval=0.0)
    # highlights on ridges + grey-green lichen dabs
    for _ in range(700):
        x, y = rng.random() * N, rng.random() * N
        c.stroke(x, y, np.pi / 2 + rng.normal(0, .1), rng.uniform(15, 45), rng.uniform(3, 6), hexc("a08a72"), .45, hval=1.0)
    lich = fnoise(N, N, 10, rng)
    for _ in range(700):
        x, y = rng.random() * N, rng.random() * N
        if lich[int(y), int(x)] > .62:
            c.stroke(x, y, rng.random() * np.pi, rng.uniform(7, 16), rng.uniform(5, 11),
                     hexc("8f9a72") if rng.random() < .6 else hexc("b5b597"), .8, hval=.95)
    save("T_Bark_Spruce", c.rgb, height=blur(c.hgt, 1), nstrength=6)


# ------------------------------------------------------------------ 2. limestone cliff (tiles, strata + rain streaks)
def limestone(N=1024, seed=2):
    rng = np.random.default_rng(seed)
    yy = np.arange(N)[:, None] / N
    warp = fnoise(N, N, 3, rng) * .08
    strata = (np.sin((yy + warp) * np.pi * 2 * 7) * .5 + .5)
    big = fnoise(N, N, 4, rng)
    pal = [(0, hexc("8a7f6e")), (.4, hexc("b8ab92")), (.75, hexc("d6cbb2")), (1, hexc("ece3cc"))]
    c = Canvas(N, N)
    c.rgb[:] = ramp(big * .55 + strata * .3 + .1, pal); c.hgt[:] = big * .5 + strata * .2
    # broad flat painted planes (facets)
    for _ in range(2600):
        x, y = rng.random() * N, rng.random() * N
        t = big[int(y), int(x)] * .6 + strata[int(y), 0] * .3 + rng.uniform(-.1, .25)
        c.stroke(x, y, rng.normal(0, .25), rng.uniform(25, 70), rng.uniform(10, 26), ramp(np.array(t), pal), .7,
                 hval=t, bristle=.2, rng=rng, taper=False)
    # strata ledges: dark under-line + light top-line
    for k in range(7):
        y0 = (k + .5) / 7 * N
        for _ in range(60):
            x = rng.random() * N; y = y0 + warp[int(y0) % N, int(x)] * N + rng.normal(0, 3)
            c.stroke(x, y + 5, rng.normal(0, .05), rng.uniform(30, 90), rng.uniform(2, 4), hexc("5b5246"), .8, hval=.0)
            c.stroke(x, y, rng.normal(0, .05), rng.uniform(30, 90), rng.uniform(1.5, 3), hexc("f3ecd8"), .7, hval=1.)
    # vertical cracks
    for _ in range(28):
        x, y = rng.random() * N, rng.random() * N
        for s in range(int(rng.integers(3, 8))):
            a = np.pi / 2 + rng.normal(0, .25); L = rng.uniform(14, 32)
            c.stroke(x + 3, y, a, L, rng.uniform(2, 3.5), hexc("efe6cf"), .6, hval=1.)
            c.stroke(x, y, a, L, rng.uniform(2.5, 4.5), hexc("4a4238"), .9, hval=0.)
            y += rng.uniform(15, 35); x += rng.normal(0, 6)
    # rain streaks: grey and rust drips (the look of the cliffs in the reference video)
    for _ in range(420):
        x, y = rng.random() * N, rng.random() * N
        col = hexc("6e6a63") if rng.random() < .65 else hexc("b07a4a")
        c.stroke(x, y, np.pi / 2, rng.uniform(60, 200), rng.uniform(2, 7), col, rng.uniform(.12, .3))
    save("T_Rock_Limestone", c.rgb, height=blur(c.hgt, 1), nstrength=5)


# ------------------------------------------------------------------ 3. moss (tiles, small round dabs)
def moss(N=512, seed=3):
    rng = np.random.default_rng(seed)
    big = fnoise(N, N, 5, rng)
    pal = [(0, hexc("1f3418")), (.45, hexc("3f5a26")), (.8, hexc("6f8a3a")), (1, hexc("a3b35a"))]
    c = Canvas(N, N); c.rgb[:] = ramp(big * .5 + .1, pal); c.hgt[:] = .3
    for _ in range(9000):
        x, y = rng.random() * N, rng.random() * N
        t = big[int(y), int(x)] * .7 + rng.uniform(0, .4)
        r = rng.uniform(2, 6)
        c.stroke(x, y, rng.random() * np.pi, r, r * rng.uniform(.6, 1), ramp(np.array(t), pal), .85, hval=t, taper=False)
    save("T_Moss", c.rgb, height=blur(c.hgt, 1), nstrength=5)


# ------------------------------------------------------------------ 4. meadow ground (tiles)
def meadow(N=1024, seed=4):
    rng = np.random.default_rng(seed)
    big = fnoise(N, N, 4, rng); dirt = fnoise(N, N, 7, rng)
    pal = [(0, hexc("2c4a1e")), (.5, hexc("4f7530")), (.85, hexc("7d9c45")), (1, hexc("b5bf6a"))]
    c = Canvas(N, N); c.rgb[:] = ramp(big * .6 + .15, pal); c.hgt[:] = .4
    for _ in range(26000):
        x, y = rng.random() * N, rng.random() * N
        t = big[int(y), int(x)] * .7 + rng.uniform(0, .35)
        col = ramp(np.array(t), pal)
        if dirt[int(y), int(x)] > .72: col = col * .4 + np.array(hexc("6b5338")) * .6
        c.stroke(x, y, -np.pi / 2 + rng.normal(0, .35), rng.uniform(5, 13), rng.uniform(1.2, 2.5), col, .9, hval=t)
    # small flowers: white, yellow, violet (functionally: food hints)
    for _ in range(500):
        x, y = rng.random() * N, rng.random() * N
        col = [hexc("f4efe0"), hexc("f2cf4a"), hexc("9b7fd0")][rng.integers(3)]
        c.stroke(x, y, 0, 2.2, 2.2, col, .95, hval=1., taper=False)
    save("T_Ground_Meadow", c.rgb, height=blur(c.hgt, 1), nstrength=3)


# ------------------------------------------------------------------ 5. spruce branch card (RGBA, not tiling)
def needles_card(H=1024, W=512, seed=5):
    """Feather-shaped spruce spray: main twig, side twigs that shorten towards the tip, needles as short dabs,
    clear gaps between side twigs so the silhouette reads as layered sprays, not as a filled rectangle."""
    rng = np.random.default_rng(seed)
    c = Canvas(H, W, wrap=False)
    dark, mid, light, tip = hexc("21412a"), hexc("3a6638"), hexc("5f8a48"), hexc("9fc062")

    def needled(x, y, ang, L, nl0, depth_col):
        n = max(2, int(L / 5))
        for i in range(n):
            t = i / max(n - 1, 1)
            px, py = x + np.cos(ang) * L * t, y + np.sin(ang) * L * t
            c.stroke(px, py, ang, 4, 1.3, hexc("4a3324"), 1, taper=False)
            for side in (-1, 1):
                a2 = ang + side * rng.uniform(.5, .9)
                nl = nl0 * (1 - .5 * t) * rng.uniform(.8, 1.2)
                col = np.array(depth_col) * (1 - t) + np.array(mid) * t
                if rng.random() < .3: col = np.array(light)
                c.stroke(px + np.cos(a2) * nl * .5, py + np.sin(a2) * nl * .5, a2, nl * .55, 4.2, col, 1)
            if t > .75:
                c.stroke(px + np.cos(ang) * 6, py + np.sin(ang) * 6, ang + rng.normal(0, .3), 6, 2.6, tip, .95)

    x0, y0 = W / 2, H - 16
    Lm = H - 60
    k = 0
    y = 0.0
    while True:
        t = 0.06 + k * 0.04
        if t > .95: break
        px, py = x0 + rng.normal(0, 2), y0 - Lm * t
        side = 1 if k % 2 else -1
        sl = (W * .40) * (1 - t) ** .6 * rng.uniform(.85, 1.1)
        ang = -np.pi / 2 + side * rng.uniform(.75, 1.0)
        needled(px, py, ang, sl, 30, dark if t < .5 else mid)
        k += 1
    needled(x0, y0, -np.pi / 2, Lm, 34, dark)
    a = c.a
    rgb = c.rgb.copy(); filled = a > .05
    for _ in range(8):
        acc = np.zeros_like(rgb); cnt = np.zeros(a.shape)
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            rs = np.roll(rgb, (dy, dx), (0, 1)); fs = np.roll(filled, (dy, dx), (0, 1))
            acc += rs * fs[..., None]; cnt += fs
        grow = (~filled) & (cnt > 0)
        rgb[grow] = acc[grow] / cnt[grow][:, None]; filled |= grow
    save("T_SpruceBranch_Card", rgb, alpha=(a > .35).astype(float) * np.clip(a * 1.5, 0, 1))


# ------------------------------------------------------------------ 6. fern frond card (RGBA)
def fern_card(H=1024, W=512, seed=6):
    rng = np.random.default_rng(seed)
    c = Canvas(H, W, wrap=False)
    base, mid, light = hexc("2a4a1f"), hexc("4b7a30"), hexc("8fb24f")
    n = 26
    for i in range(n):
        t = i / (n - 1)
        y = H - 30 - t * (H - 80); x = W / 2 + np.sin(t * 2.2) * 30 * t
        c.stroke(x, y, -np.pi / 2, 22, 3, hexc("3d5a25"), 1, taper=False)
        Lp = (W * .42) * np.sin(np.pi * (t * .85 + .1)) * (1 - t * .3)
        for side in (-1, 1):
            a = -np.pi / 2 + side * (1.25 - .35 * t)
            # each pinna = row of lobes
            m = max(3, int(Lp / 9))
            for k in range(m):
                s = k / m
                px, py = x + np.cos(a) * Lp * s, y + np.sin(a) * Lp * s
                lob = 7 * (1 - s * .7) + 2
                col = np.array(base) * (1 - s) + np.array(mid) * s
                if k == m - 1: col = np.array(light)
                c.stroke(px, py - 2, a + side * 1.4, lob, lob * .55, col, 1)
            c.stroke(x + np.cos(a) * Lp * .5, y + np.sin(a) * Lp * .5, a, Lp * .5, 1.2, hexc("6d8f3b"), .8, taper=False)
    save("T_Fern_Card", c.rgb, alpha=(c.a > .3).astype(float))


# ------------------------------------------------------------------ 7. giant mushroom cap + gills (Grybni Netri)
def mushroom(N=1024, seed=7):
    rng = np.random.default_rng(seed)
    # cap: u = around, v = centre(0) -> rim(1). Deep blue-violet top, warm cream rim (colour has a role: glows at night)
    yy = np.linspace(0, 1, N)[:, None] * np.ones((1, N))
    big = fnoise(N, N, 5, rng, (1, 1))
    pal = [(0, hexc("2e2552")), (.5, hexc("4b3a7a")), (.8, hexc("8a6aa8")), (.93, hexc("e8c79a")), (1, hexc("f6e3bd"))]
    c = Canvas(N, N); c.rgb[:] = ramp(yy * .95 + (big - .5) * .12, pal); c.hgt[:] = .5
    for _ in range(9000):
        x, y = rng.random() * N, rng.random() * N
        t = y / N * .95 + (big[int(y), int(x)] - .5) * .15 + rng.normal(0, .03)
        c.stroke(x, y, np.pi / 2 + rng.normal(0, .15), rng.uniform(10, 30), rng.uniform(3, 7), ramp(np.array(t), pal), .7, hval=t, bristle=.2, rng=rng)
    # pale warty spots
    for _ in range(60):
        x, y = rng.random() * N, rng.uniform(.1, .8) * N
        r = rng.uniform(6, 16) * (1 - y / N * .5)
        c.stroke(x, y, 0, r * 1.3, r, hexc("d9cfe6"), .9, hval=1., taper=False)
        c.stroke(x + r * .2, y - r * .2, 0, r * .6, r * .5, hexc("f5f0fa"), .8, hval=1., taper=False)
    save("T_GiantMushroom_Cap", c.rgb, height=blur(c.hgt, 1), nstrength=4)
    # gills: radial lines, warm emissive mask
    g = Canvas(N, N); g.rgb[:] = hexc("b9784a")
    xx = np.arange(N)[None, :] * np.ones((N, 1))
    lines = (np.sin(xx / N * np.pi * 2 * 96) * .5 + .5) ** 3
    g.rgb[:] = ramp(lines * .8 + yy * .2, [(0, hexc("5a3424")), (.5, hexc("c2804a")), (1, hexc("f2c27a"))])
    emis = np.clip(lines * (yy ** 1.5) * 1.2, 0, 1)
    save("T_GiantMushroom_Gills", g.rgb, height=lines, nstrength=3)
    Image.fromarray((emis * 255).astype(np.uint8), "L").save(os.path.join(OUT, "T_GiantMushroom_Gills_Emission.png"))


# ------------------------------------------------------------------ 8. carved ruin stone (Skhody Veletniv)
def ruin_stone(N=1024, seed=8):
    rng = np.random.default_rng(seed)
    big = fnoise(N, N, 4, rng)
    pal = [(0, hexc("6d5a42")), (.4, hexc("a98b63")), (.75, hexc("cdb48a")), (1, hexc("e6d4ae"))]
    c = Canvas(N, N); c.rgb[:] = ramp(big * .5 + .25, pal); c.hgt[:] = .6
    for _ in range(3800):
        x, y = rng.random() * N, rng.random() * N
        t = big[int(y), int(x)] * .5 + rng.uniform(.1, .45)
        c.stroke(x, y, rng.normal(0, .3), rng.uniform(15, 45), rng.uniform(6, 16), ramp(np.array(t), pal), .65, hval=.5 + t * .4, bristle=.2, rng=rng, taper=False)
    # block joints (4 rows of offset blocks per tile), chipped corners
    rows = 4
    for r in range(rows):
        y = r * N / rows
        for k in range(int(N / 4)):
            c.stroke(k * 4, y + rng.normal(0, 1.2), 0, 5, 2.5, hexc("3d3125"), .95, hval=0., taper=False)
        off = (r % 2) * N / 4
        for b in range(2):
            x = off + b * N / 2
            for k in range(int(N / rows / 4)):
                c.stroke(x + rng.normal(0, 1.2), y + k * 4, np.pi / 2, 5, 2.5, hexc("3d3125"), .95, hval=0., taper=False)
    # moss in the joints, worn light edges
    for _ in range(2200):
        r = rng.integers(rows); x = rng.random() * N; y = r * N / rows + rng.normal(0, 7)
        c.stroke(x, y, rng.random() * np.pi, rng.uniform(2, 6), rng.uniform(2, 4), [hexc("4c6a2a"), hexc("6f8c3a")][rng.integers(2)], .85, hval=.4, taper=False)
    for _ in range(600):
        r = rng.integers(rows); x = rng.random() * N; y = r * N / rows + 6
        c.stroke(x, y, 0, rng.uniform(6, 20), 1.5, hexc("efe3c5"), .6, hval=1.)
    save("T_RuinStone", c.rgb, height=blur(c.hgt, 1), nstrength=6)


# ------------------------------------------------------------------ 9. salt crystal (Solyani Pechery)
def salt(N=512, seed=9):
    rng = np.random.default_rng(seed)
    big = fnoise(N, N, 5, rng, (1, 3))
    pal = [(0, hexc("b07d8c")), (.5, hexc("e2b9c2")), (.85, hexc("f6e4e6")), (1, hexc("ffffff"))]
    c = Canvas(N, N); c.rgb[:] = ramp(big * .6 + .2, pal); c.hgt[:] = .5
    for _ in range(2500):
        x, y = rng.random() * N, rng.random() * N
        t = big[int(y), int(x)] * .6 + rng.uniform(.1, .4)
        c.stroke(x, y, np.pi / 2 + rng.normal(0, .06), rng.uniform(30, 90), rng.uniform(2, 6), ramp(np.array(t), pal), .5, hval=t)
    save("T_SaltCrystal", c.rgb, height=blur(c.hgt, 2), nstrength=2)


# ------------------------------------------------------------------ 10. giant mushroom stem (fibrous, creamy)
def mushroom_stem(N=1024, seed=10):
    rng = np.random.default_rng(seed)
    big = fnoise(N, N, 5, rng, (1, 5))
    yy = np.linspace(0, 1, N)[:, None] * np.ones((1, N))
    pal = [(0, hexc("6f5a6e")), (.4, hexc("b7a2a8")), (.75, hexc("e4d6cc")), (1, hexc("f7efe4"))]
    c = Canvas(N, N); c.rgb[:] = ramp(big * .5 + .3 - yy * .15, pal); c.hgt[:] = .5
    for _ in range(6000):
        x, y = rng.random() * N, rng.random() * N
        t = big[int(y), int(x)] * .5 + rng.uniform(.15, .5) - y / N * .15
        c.stroke(x, y, np.pi / 2 + rng.normal(0, .04), rng.uniform(30, 110), rng.uniform(2, 6), ramp(np.array(t), pal), .6, hval=t)
    for _ in range(300):  # violet bruises near the bottom (rows near the bottom of the image = base of the stem)
        x, y = rng.random() * N, rng.uniform(.6, 1) * N
        c.stroke(x, y, np.pi / 2, rng.uniform(10, 40), rng.uniform(4, 12), hexc("5b4870"), .35)
    save("T_GiantMushroom_Stem", c.rgb, height=blur(c.hgt, 1), nstrength=4)


# ------------------------------------------------------------------ 11. wooden shingles (roofs of Carpathian huts, weathered silver-brown)
def shingles(N=1024, seed=11):
    rng = np.random.default_rng(seed)
    big = fnoise(N, N, 4, rng)
    pal = [(0, hexc("2e2621")), (.35, hexc("5a4a3e")), (.7, hexc("857262")), (1, hexc("a89886"))]
    c = Canvas(N, N); c.rgb[:] = hexc("241c17"); c.hgt[:] = 0
    rows = 16; rh = N / rows
    for r_ in range(rows):
        y = (r_ + 1) * rh
        x = rng.uniform(0, 30) + (r_ % 2) * 20
        while x < N + 40:
            w = rng.uniform(26, 44)
            t = big[int(y) % N, int(x) % N] * .6 + rng.uniform(.1, .45)
            col = np.array(ramp(np.array(t), pal))
            if rng.random() < .12: col = col * .6 + np.array(hexc("5e6b45")) * .4  # moss on old shingles
            # each shingle: a tall soft stroke, darker at the bottom edge (shadow of the next row)
            c.stroke(x, y - rh * .62, np.pi / 2, rh * .62, w * .48, col, 1, hval=.4 + t * .5, taper=False, bristle=.25, rng=rng)
            c.stroke(x, y - 3, 0, w * .48, 2.5, hexc("1c1511"), .8, hval=0, taper=False)
            x += w + rng.uniform(1, 3)
    save("T_Shingles", c.rgb, height=blur(c.hgt, 1), nstrength=5)


# ------------------------------------------------------------------ 12. log wall (hutsul hut), logs run along U
def logs(N=1024, seed=12):
    rng = np.random.default_rng(seed)
    yy = np.linspace(0, 1, N)[:, None] * np.ones((1, N))
    big = fnoise(N, N, 5, rng, (5, 1))
    rows = 4
    ph = (yy * rows) % 1.0
    roundness = np.sin(ph * np.pi)  # log cross-section shading
    pal = [(0, hexc("2b1a10")), (.4, hexc("6a4128")), (.75, hexc("9c6a40")), (1, hexc("c89566"))]
    c = Canvas(N, N); c.rgb[:] = ramp(roundness * .75 + big * .25, pal); c.hgt[:] = roundness
    for _ in range(5000):
        x, y = rng.random() * N, rng.random() * N
        rr = np.sin(((y / N) * rows % 1) * np.pi)
        t = rr * .7 + rng.uniform(0, .3)
        c.stroke(x, y, rng.normal(0, .02), rng.uniform(30, 120), rng.uniform(1.5, 4), ramp(np.array(t), pal), .5, hval=rr)
    for k in range(rows + 1):  # dark gaps with moss/clay chinking between logs
        y = k * N / rows
        for _ in range(int(N / 6)):
            c.stroke(rng.random() * N, y + rng.normal(0, 2), 0, rng.uniform(8, 20), 3.5, hexc("4b3f30") if rng.random() < .7 else hexc("54643a"), .9, hval=0)
    save("T_Logs", c.rgb, height=blur(c.hgt, 1), nstrength=5)


if __name__ == "__main__":
    import time
    for f in (bark, limestone, moss, meadow, needles_card, fern_card, mushroom, ruin_stone, salt, mushroom_stem, shingles, logs):
        t = time.time(); f(); print(f.__name__, round(time.time() - t, 1), "s")
