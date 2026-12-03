"""Preview renders for the biome kit (Cycles, AgX). Run after biome_kit.py.

  python preview.py <repo_root> [--samples N] [--only assets|dioramas]

Writes docs/team/shots/biomes/<asset>.png, kit_sheet.png and diorama_*.png.
"""
import bpy, math, os, sys, random
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
ROOT = os.path.abspath(argv[0])
SAMPLES = int(argv[argv.index("--samples") + 1]) if "--samples" in argv else 48
ONLY = argv[argv.index("--only") + 1] if "--only" in argv else "all"
SHOTS = os.path.join(ROOT, "docs/team/shots/biomes"); os.makedirs(SHOTS, exist_ok=True)
TEX = os.path.join(ROOT, "Assets/World/Biomes/Textures")
bpy.ops.wm.open_mainfile(filepath=os.path.join(ROOT, "ArtSource/Biomes/BiomeKit_Batch1.blend"))
scene = bpy.context.scene
scene.render.engine = 'CYCLES'; scene.cycles.device = 'CPU'; scene.cycles.samples = SAMPLES
scene.cycles.use_denoising = True
scene.cycles.max_bounces = 6; scene.cycles.transparent_max_bounces = 16
scene.view_settings.view_transform = 'AgX'
try:
    scene.view_settings.look = 'AgX - Medium High Contrast'
except Exception:
    pass
scene.view_settings.exposure = .3
scene.render.film_transparent = False


def sky(elev=28, rot=200, strength=.25):
    w = scene.world; nt = w.node_tree
    sk = [n for n in nt.nodes if n.type == 'TEX_SKY'][0]
    sk.sun_elevation = math.radians(elev); sk.sun_rotation = math.radians(rot)
    [n for n in nt.nodes if n.type == 'BACKGROUND'][0].inputs["Strength"].default_value = strength


def sun(elev=28, rot=200, energy=4.0, color=(1, .93, .82)):
    s = bpy.data.objects.get("Sun")
    if not s:
        s = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", 'SUN')); scene.collection.objects.link(s)
    s.data.energy = energy; s.data.color = color; s.data.angle = math.radians(2.5)
    # sky sun_rotation is measured from +Y? align the lamp with the sky sun approximately
    s.rotation_euler = (math.radians(90 - elev), 0, math.radians(rot + 180))
    return s


def ground_mat():
    m = bpy.data.materials.get("Ground") or bpy.data.materials.new("Ground"); m.use_nodes = True
    nt = m.node_tree; N = nt.nodes
    ti = N.new("ShaderNodeTexImage"); ti.image = bpy.data.images.load(os.path.join(TEX, "T_Ground_Meadow_BaseColor.png"), check_existing=True)
    tc = N.new("ShaderNodeTexCoord"); mp = N.new("ShaderNodeMapping"); mp.inputs["Scale"].default_value = (1 / 6, 1 / 6, 1)
    nt.links.new(tc.outputs["Object"], mp.inputs["Vector"]); nt.links.new(mp.outputs["Vector"], ti.inputs["Vector"])
    nt.links.new(ti.outputs["Color"], N["Principled BSDF"].inputs["Base Color"])
    N["Principled BSDF"].inputs["Roughness"].default_value = .95
    return m


def ground(size=400, z=0.0, mat=None):
    me = bpy.data.meshes.new("ground")
    me.from_pydata([(-size, -size, z), (size, -size, z), (size, size, z), (-size, size, z)], [], [(0, 1, 2, 3)])
    g = bpy.data.objects.new("ground", me); scene.collection.objects.link(g)
    g.data.materials.append(mat or ground_mat())
    return g


def cam(loc, look, lens=35):
    c = bpy.data.objects.get("Cam")
    if not c:
        c = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam")); scene.collection.objects.link(c)
    c.location = loc
    d = Vector(look) - Vector(loc)
    c.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
    c.data.lens = lens; c.data.clip_end = 5000
    scene.camera = c
    return c


def render(path, w=1280, h=720):
    scene.render.resolution_x, scene.render.resolution_y = w, h
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    print("RENDERED", path)


LOD0 = [o for o in bpy.data.objects if o.type == 'MESH' and not o.name.endswith("_LOD1") and o.name.startswith("BM_")]


def isolate(keep):
    for o in bpy.data.objects:
        if o.type == 'MESH' and o.name.startswith("BM_"):
            o.hide_render = o not in keep


# ------------------------------------------------------------------ per-asset previews
if ONLY in ("all", "assets"):
    g = ground()
    sky(30, 200); sun(30, 200, 4.0)
    for ob in LOD0:
        isolate([ob])
        ob.location = (0, 0, 0)
        dx, dy, dz = ob.dimensions
        size = max(dz, max(dx, dy) * .8)
        dist = size * 1.35 + 1.0
        tgt = Vector((0, 0, dz * .45))
        loc = tgt + Vector((math.cos(math.radians(-60)) * dist, math.sin(math.radians(-60)) * dist, -dz * .2 + size * .25))
        loc.z = max(loc.z, .3)
        cam(loc, tgt, 35)
        render(os.path.join(SHOTS, ob.name.replace("_LOD0", "") + ".png"), 900, 900)
    bpy.data.objects.remove(g)

# ------------------------------------------------------------------ dioramas
def inst(src, loc, rot=0.0, scale=1.0):
    o = bpy.data.objects.new(src.name + "_i", src.data)
    scene.collection.objects.link(o)
    o.location = loc; o.rotation_euler = (0, 0, rot); o.scale = (scale,) * 3
    return o


def valley_diorama():
    """Biome 1 at gnome eye level: limestone wall + pinnacle behind, spruce stands, boulders, ferns."""
    r = random.Random(4)
    isolate([])
    gm = ground_mat()
    g = ground(900, 0, gm)
    O = {o.name.replace("_LOD0", ""): o for o in LOD0}
    made = []
    # back wall of cliffs (several rotated copies, scaled up: the gnome valley wall)
    for i in range(9):
        made.append(inst(O["BM_Cliff_Limestone"], (-160 + i * 42 + r.uniform(-8, 8), 230 + r.uniform(-20, 20), -4),
                         r.uniform(0, 6.28), r.uniform(2.6, 3.6)))
    made.append(inst(O["BM_Pinnacle_Limestone"], (40, 120, -2), .5, 2.2))
    # spruce stands: clumps, not a grid
    for cx, cy, n in ((-60, 60, 14), (70, 70, 12), (-20, 150, 18), (110, 160, 14), (-120, 140, 12), (25, 30, 4)):
        for k in range(n):
            src = O["BM_Spruce_Carpathian_A"] if r.random() < .55 else O["BM_Spruce_Carpathian_B"]
            made.append(inst(src, (cx + r.gauss(0, 14), cy + r.gauss(0, 12), 0), r.uniform(0, 6.28), r.uniform(.8, 1.2)))
    for k in range(14):
        made.append(inst(O["BM_Boulder_A"] if k % 2 else O["BM_Boulder_B"], (r.uniform(-30, 30), r.uniform(4, 40), 0), r.uniform(0, 6.28), r.uniform(.6, 1.6)))
    for k in range(40):
        made.append(inst(O["BM_Fern_A"], (r.uniform(-14, 14), r.uniform(1.5, 22), 0), r.uniform(0, 6.28), r.uniform(.7, 1.4)))
    sky(24, 160, .3); sun(24, 160, 4.2)
    # aerial perspective: thin volume over the valley
    vol = bpy.data.materials.new("Haze"); vol.use_nodes = True
    nt = vol.node_tree; nt.nodes.remove(nt.nodes["Principled BSDF"])
    vs = nt.nodes.new("ShaderNodeVolumePrincipled"); vs.inputs["Density"].default_value = .0007
    vs.inputs["Color"].default_value = (.75, .85, 1, 1)
    nt.links.new(vs.outputs[0], nt.nodes["Material Output"].inputs["Volume"])
    bpy.ops.mesh.primitive_cube_add(size=1, location=(0, 150, 60)); box = bpy.context.active_object
    box.scale = (900, 600, 130); box.data.materials.append(vol); made.append(box)
    cam((6, -14, 1.6), (10, 100, 22), 26)
    render(os.path.join(SHOTS, "diorama_valley_gnome_eye.png"), 1600, 900)
    cam((-40, -60, 40), (20, 140, 20), 30)
    render(os.path.join(SHOTS, "diorama_valley_wide.png"), 1600, 900)
    for o in made: bpy.data.objects.remove(o)
    bpy.data.objects.remove(g)


def mushroom_diorama():
    r = random.Random(7)
    isolate([])
    gmat = bpy.data.materials.new("ForestFloor"); gmat.use_nodes = True
    gmat.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (.035, .03, .045, 1)
    g = ground(600, 0, gmat)
    O = {o.name.replace("_LOD0", ""): o for o in LOD0}
    made = []
    for k in range(16):
        made.append(inst(O["BM_GiantMushroom_A"], (r.uniform(-60, 60), r.uniform(10, 140), 0), r.uniform(0, 6.28), r.uniform(.6, 2.4)))
    for k in range(30):
        made.append(inst(O["BM_Fern_A"], (r.uniform(-12, 12), r.uniform(2, 25), 0), r.uniform(0, 6.28), r.uniform(.8, 2)))
    for k in range(8):
        made.append(inst(O["BM_Boulder_B"], (r.uniform(-20, 20), r.uniform(4, 40), 0), r.uniform(0, 6.28), r.uniform(.6, 1.4)))
    # dusk under the mist: low cold sky, faint warm sun
    sky(4, 120, .06); s = sun(10, 120, 1.0, (1, .6, .35))
    vol = bpy.data.materials.new("Spores"); vol.use_nodes = True
    nt = vol.node_tree; nt.nodes.remove(nt.nodes["Principled BSDF"])
    vs = nt.nodes.new("ShaderNodeVolumePrincipled"); vs.inputs["Density"].default_value = .012
    vs.inputs["Color"].default_value = (.55, .6, 1, 1)
    nt.links.new(vs.outputs[0], nt.nodes["Material Output"].inputs["Volume"])
    bpy.ops.mesh.primitive_cube_add(size=1, location=(0, 80, 20)); box = bpy.context.active_object
    box.scale = (400, 400, 60); box.data.materials.append(vol); made.append(box)
    cam((2, -10, 1.2), (0, 60, 12), 24)
    render(os.path.join(SHOTS, "diorama_mushroom_netri.png"), 1600, 900)
    for o in made: bpy.data.objects.remove(o)
    bpy.data.objects.remove(g); s.data.color = (1, .93, .82)


def ruins_diorama():
    r = random.Random(9)
    isolate([])
    g = ground(600, 0)
    O = {o.name.replace("_LOD0", ""): o for o in LOD0}
    made = [inst(O["BM_RuinArch"], (0, 30, 0), .1, 1.4)]
    for k in range(7):
        src = O["BM_RuinColumn_Whole"] if k % 3 else O["BM_RuinColumn_Broken"]
        made.append(inst(src, (-18 + k * 6, 45 + (k % 2) * 3, 0), r.uniform(0, 6.28), 1.2))
    for k in range(10):
        made.append(inst(O["BM_Boulder_B"], (r.uniform(-15, 15), r.uniform(5, 40), 0), r.uniform(0, 6.28), r.uniform(.4, 1.0)))
    for k in range(25):
        made.append(inst(O["BM_Fern_A"], (r.uniform(-12, 12), r.uniform(2, 28), 0), r.uniform(0, 6.28), r.uniform(.6, 1.2)))
    for k in range(6):
        made.append(inst(O["BM_Spruce_Carpathian_B"], (r.uniform(-60, 60), r.uniform(70, 120), 0), r.uniform(0, 6.28), 1))
    sky(5, 250, .45); sun(7, 250, 3.2, (1, .62, .36))
    cam((3, -8, 1.4), (0, 40, 9), 24)
    render(os.path.join(SHOTS, "diorama_ruins_sunset.png"), 1600, 900)
    for o in made: bpy.data.objects.remove(o)
    bpy.data.objects.remove(g)


if ONLY in ("all", "dioramas"):
    valley_diorama()
    mushroom_diorama()
    ruins_diorama()
