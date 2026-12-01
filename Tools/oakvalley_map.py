"""Review map of «Долина Сплячого Дуба»: Unity top render x hillshade, contours, routes, zones, events, legend.
Inputs (written by TrailBuilder.BuildOakValley): Screenshots/oakvalley/map_topdown_raw.png, heights_1024.f32,
map_overlay.txt.  Output: Screenshots/oakvalley/map_review.png
"""
import os
import sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont

root = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(__file__), "..", "Screenshots", "oakvalley")
PX = 2048
SIZE = 1536.0

h = np.fromfile(os.path.join(root, "heights_1024.f32"), dtype=np.float32).reshape(1024, 1024)[::-1]  # north up
cell = SIZE / 1024
gy, gx = np.gradient(h, cell)
# light from the north-west
lx, ly, lz = -0.6, -0.6, 0.55
n = np.sqrt(gx * gx + gy * gy + 1)
shade = np.clip((-gx * lx + gy * ly + lz) / n / np.sqrt(lx * lx + ly * ly + lz * lz), 0, 1)
shade = 0.45 + 0.75 * shade
shade_img = Image.fromarray((np.clip(shade, 0, 1.2) / 1.2 * 255).astype(np.uint8)).resize((PX, PX), Image.BILINEAR)

base = Image.open(os.path.join(root, "map_topdown_raw.png")).convert("RGB").resize((PX, PX))
b = np.asarray(base).astype(np.float32) / 255
s = np.asarray(shade_img).astype(np.float32)[..., None] / 255 * 1.2
# elevation tint so the climb reads at a glance (low green-gold -> high cool grey)
hh = np.asarray(Image.fromarray(h).resize((PX, PX), Image.BILINEAR))
t = np.clip((hh - 80) / 420, 0, 1)[..., None]
tint = (1 - t) * np.array([1.05, 1.02, 0.9]) + t * np.array([0.9, 0.95, 1.08])
img = np.clip(b * s * tint, 0, 1)
# contours every 20 m (bold every 100 m)
c20 = np.floor(hh / 20)
edge = (np.diff(c20, axis=0, prepend=c20[:1]) != 0) | (np.diff(c20, axis=1, prepend=c20[:, :1]) != 0)
c100 = np.floor(hh / 100)
edge100 = (np.diff(c100, axis=0, prepend=c100[:1]) != 0) | (np.diff(c100, axis=1, prepend=c100[:, :1]) != 0)
img[edge] = img[edge] * 0.72
img[edge100] = img[edge100] * 0.45
im = Image.fromarray((img * 255).astype(np.uint8)).convert("RGBA")
over = Image.new("RGBA", im.size, (0, 0, 0, 0))
d = ImageDraw.Draw(over)

def font(sz, bold=False):
    return ImageFont.truetype("C:/Windows/Fonts/arialbd.ttf" if bold else "C:/Windows/Fonts/arial.ttf", sz)

def xy(s):
    a = [float(v) for v in s.split(",")]
    return a[0], a[1]

routes, zones, events, caves, points = [], [], [], [], []
for line in open(os.path.join(root, "map_overlay.txt"), encoding="utf-8"):
    p = line.rstrip("\n").split("|")
    if p[0] == "route":
        col = tuple(int(v) for v in p[3].split(","))
        nodes = []
        for q in p[4].split(";"):
            a = q.split(",")
            nodes.append((float(a[0]), float(a[1]), int(a[2])))
        routes.append((p[1], p[2], col, nodes))
    elif p[0] == "zone":
        zones.append((p[1], p[2], xy(p[3]), p[4]))
    elif p[0] == "event":
        events.append((p[1], p[2], xy(p[3]), p[4], p[5]))
    elif p[0] == "cave":
        caves.append([xy(q) for q in p[2].split(";")])
    elif p[0] == "point":
        points.append((p[1], xy(p[2])))

for c in caves:
    d.line(c, fill=(40, 30, 60, 255), width=13)
    d.line(c, fill=(150, 120, 220, 255), width=7)
for rid, name, col, nodes in routes:
    pts = [(x, y) for x, y, k in nodes]
    d.line(pts, fill=(255, 255, 255, 200), width=12, joint="curve")
    d.line(pts, fill=col + (255,), width=7, joint="curve")
    for x, y, k in nodes:
        if k == 2:   # climb
            d.regular_polygon((x, y, 13), 3, fill=col + (255,), outline=(0, 0, 0, 255))
        elif k == 3:  # bridge
            d.rectangle((x - 10, y - 5, x + 10, y + 5), fill=(120, 80, 40, 255), outline=(0, 0, 0, 255))

ecol = {"threat": (220, 60, 50), "reward": (70, 180, 80), "choice": (60, 110, 230), "obstacle": (240, 150, 40)}
for kind, ua, (x, y), r, cat in events:
    rr = 9
    d.ellipse((x - rr, y - rr, x + rr, y + rr), fill=ecol[cat] + (255,), outline=(20, 20, 20, 255), width=2)

fz = font(30, True)
for zid, name, (x, y), height in zones:
    label = f"{zid}. {name} · {height} м"
    w = d.textlength(label, font=fz)
    d.rounded_rectangle((x - w / 2 - 10, y - 22, x + w / 2 + 10, y + 22), 10, fill=(255, 250, 235, 215), outline=(60, 50, 40, 255), width=2)
    d.text((x - w / 2, y - 18), label, font=fz, fill=(40, 30, 20, 255))
fp = font(26, True)
for name, (x, y) in points:
    d.ellipse((x - 14, y - 14, x + 14, y + 14), fill=(255, 210, 80, 255), outline=(60, 40, 10, 255), width=3)
    d.text((x + 18, y - 14), name, font=fp, fill=(30, 20, 10, 255), stroke_width=3, stroke_fill=(255, 250, 230, 255))

# legend
lg = font(26)
lx0, ly0 = 30, 30
d.rounded_rectangle((lx0, ly0, lx0 + 640, ly0 + 330), 14, fill=(255, 252, 242, 230), outline=(60, 50, 40, 255), width=2)
d.text((lx0 + 20, ly0 + 14), "Долина Сплячого Дуба — сіра карта", font=font(30, True), fill=(30, 20, 10, 255))
yy = ly0 + 62
for rid, name, col, nodes in routes:
    d.line((lx0 + 20, yy + 14, lx0 + 80, yy + 14), fill=col + (255,), width=8)
    d.text((lx0 + 95, yy), f"{rid}: {name}", font=lg, fill=(30, 20, 10, 255))
    yy += 36
d.line((lx0 + 20, yy + 14, lx0 + 80, yy + 14), fill=(150, 120, 220, 255), width=8)
d.text((lx0 + 95, yy), "печери (3 виходи)", font=lg, fill=(30, 20, 10, 255)); yy += 36
for cat, label in (("obstacle", "перешкода"), ("threat", "загроза / моби"), ("reward", "відпочинок / нагорода"), ("choice", "розвилка")):
    d.ellipse((lx0 + 40, yy + 4, lx0 + 60, yy + 24), fill=ecol[cat] + (255,), outline=(20, 20, 20, 255))
    d.text((lx0 + 95, yy), label, font=lg, fill=(30, 20, 10, 255))
    yy += 32
d.text((lx0 + 20, yy + 2), "▲ стіна для лазіння   ▬ міст   лінії: кожні 20 м", font=font(22), fill=(60, 50, 40, 255))

out = Image.alpha_composite(im, over).convert("RGB")
out.save(os.path.join(root, "map_review.png"))
out.resize((1024, 1024), Image.LANCZOS).save(os.path.join(root, "map_review_small.png"))
print("saved", os.path.join(root, "map_review.png"))
