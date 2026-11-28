# Builds Rowan_Anim_v01.blend: Rowan rigged with the same pivots RowanTraversal uses in Unity,
# one editable Action per clip, a showcase timeline, and RowanMotion.json for the game.
# Run: blender -b --python build.py -- [render]
import bpy, sys, os, math, json, mathutils
sys.path.insert(0, os.path.dirname(__file__))
import importlib, motion
importlib.reload(motion)
from motion import CLIPS, CHANNELS, blank

ROOT = r"C:\Users\182ze\Downloads\GnomesDay_Anim"
FBX = r"C:\Users\182ze\Downloads\GnomesDay-repo\Assets\Characters\Rowan.fbx"
RENDER = "render" in sys.argv
FPS = 30

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.fps = FPS
bpy.ops.import_scene.fbx(filepath=FBX)
meshes = [o for o in bpy.data.objects if o.type == 'MESH']

# Match the Unity build: model height 1.88 root units, nose toward +Y (Unity +z).
lo = min((o.matrix_world @ mathutils.Vector(c)).z for o in meshes for c in o.bound_box)
hi = max((o.matrix_world @ mathutils.Vector(c)).z for o in meshes for c in o.bound_box)
k = 1.88 / (hi - lo)
fix = mathutils.Matrix.Rotation(math.pi, 4, 'Z') @ mathutils.Matrix.Scale(k, 4)
for o in meshes:
    o.matrix_world = fix @ o.matrix_world

# Unity pivot (x, y, z) -> Blender (x, z, y)
PIVOTS = {
    "body": ((0, .44, 0), None), "footL": ((.19, .23, -.02), None), "footR": ((-.19, .23, -.02), None),
    "armL": ((.32, .75, 0), "body"), "armR": ((-.32, .75, 0), "body"), "head": ((0, 1.105, .012), "body"),
    "beard": ((0, .98, .23), "head"), "hood": ((0, 1.17, 0), "head"), "pack": ((0, .73, -.25), "body"),
}
NAMES = {"body": "Torso spring", "footL": "Left foot", "footR": "Right foot", "armL": "Left shoulder",
         "armR": "Right shoulder", "head": "View - head", "beard": "Beard spring", "hood": "Hood spring",
         "pack": "Pack spring"}

root = bpy.data.objects.new("Rowan", None)
scene.collection.objects.link(root)
root.empty_display_size = .3
E, REST = {}, {}
for key in ["body", "footL", "footR", "armL", "armR", "head", "beard", "hood", "pack"]:
    (ux, uy, uz), parent = PIVOTS[key]
    e = bpy.data.objects.new(NAMES[key], None)
    scene.collection.objects.link(e)
    e.empty_display_type = 'SPHERE' if key in ("body", "head") else 'PLAIN_AXES'
    e.empty_display_size = .07
    e.parent = E[parent] if parent else root
    world = mathutils.Vector((ux, uz, uy))
    e.location = world - (mathutils.Vector(PIVOTS[parent][0]).xzy if parent else mathutils.Vector())
    e.rotation_mode = 'XYZ'
    E[key] = e
    REST[key] = e.location.copy()

bpy.context.view_layer.update()
for o in meshes:
    n = o.name
    cen = sum((o.matrix_world @ mathutils.Vector(c) for c in o.bound_box), mathutils.Vector()) / 8
    left = cen.x > 0
    key = "body"
    if n.startswith("Boot"): key = "footL" if left else "footR"
    if n.startswith("Sleeve") or n.startswith("Hand"): key = "armL" if left else "armR"
    if n.startswith("Beard"): key = "beard"
    if n.startswith("Hood"): key = "hood"
    if n.split(" ")[0] in ("Head", "Nose", "Eye", "Moustache"): key = "head"
    if n.startswith("Pack") and "shoulder strap" not in n: key = "pack"
    mw = o.matrix_world.copy()
    o.parent = E[key]
    o.matrix_world = mw
bpy.context.view_layer.update()

for m in bpy.data.materials:  # clay look: matte, soft
    if m.use_nodes:
        b = m.node_tree.nodes.get("Principled BSDF")
        if b:
            b.inputs["Roughness"].default_value = .62 if "brass" not in m.name.lower() else .35
            if "Specular IOR Level" in b.inputs: b.inputs["Specular IOR Level"].default_value = .3


def apply_pose(p):
    for ch in CHANNELS:
        e = E[ch]
        e.location = REST[ch] + mathutils.Vector(p[ch]["loc"])
        e.rotation_euler = [math.radians(a) for a in p[ch]["rot"]]
    E["body"].scale = p["body"]["scale"]


def key_pose(frame):
    for ch in CHANNELS:
        E[ch].keyframe_insert("location", frame=frame)
        E[ch].keyframe_insert("rotation_euler", frame=frame)
    E["body"].keyframe_insert("scale", frame=frame)


def blend(pairs):
    out = blank()
    for ch in CHANNELS:
        for f in ("loc", "rot"):
            out[ch][f] = [sum(w * p[ch][f][i] for p, w in pairs) for i in range(3)]
    out["body"]["scale"] = [sum(w * p["body"]["scale"][i] for p, w in pairs) for i in range(3)]
    return out


def add(base, extra, w=1.0):
    for ch in CHANNELS:
        for f in ("loc", "rot"):
            base[ch][f] = [a + w * b for a, b in zip(base[ch][f], extra[ch][f])]
    base["body"]["scale"] = [a * (1 + w * (b - 1)) for a, b in zip(base["body"]["scale"], extra["body"]["scale"])]
    return base


# ------------------------------------------------ editable actions (one per clip) + game data
export = {"fps": FPS, "channels": CHANNELS, "clips": []}
for name, fn, frames, loop, drive in CLIPS:
    act = bpy.data.actions.new("Rowan_" + name)
    act.use_fake_user = True
    data = []
    n = frames if loop else frames + 1
    for f in range(n):
        t = f / frames
        p = fn(t)
        for ch in CHANNELS:
            lx, ly, lz = p[ch]["loc"]
            q = mathutils.Euler([math.radians(a) for a in p[ch]["rot"]], 'XYZ').to_quaternion()
            data += [round(v, 5) for v in (lx, lz, ly)]                    # Unity local offset
            data += [round(v, 5) for v in (-q.x, -q.z, -q.y, q.w)]        # Unity quaternion x,y,z,w
            if ch == "body":
                sx, sy, sz = p[ch]["scale"]
                data += [round(v, 5) for v in (sx, sz, sy)]
    export["clips"].append({"name": name, "frames": n, "loop": loop, "drive": drive, "data": data})
    # editable keys in the .blend (every 2nd frame, Bezier between them)
    for ch in CHANNELS + ["body"]:
        pass
    for e in E.values():
        if e.animation_data is None: e.animation_data_create()
    step = 2 if frames >= 20 else 1
    for f in list(range(0, frames, step)) + [frames]:
        apply_pose(fn(f / frames))
        for ch in CHANNELS:
            E[ch].animation_data.action = bpy.data.actions.get("Rowan_%s_%s" % (name, ch)) or bpy.data.actions.new("Rowan_%s_%s" % (name, ch))
            E[ch].animation_data.action.use_fake_user = True
        key_pose(f + 1)
    for ch in CHANNELS:
        E[ch].animation_data.action = None

os.makedirs(os.path.join(ROOT, "export"), exist_ok=True)
with open(os.path.join(ROOT, "export", "RowanMotion.json"), "w") as fh:
    json.dump(export, fh, separators=(",", ":"))
print("EXPORTED", [c["name"] for c in export["clips"]])

# ------------------------------------------------ showcase timeline
mat = lambda n, col: (lambda m: (setattr(m, "diffuse_color", col), m)[1])(bpy.data.materials.new(n))
def matc(n, col, rough=.8):
    m = bpy.data.materials.new(n); m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]; b.inputs["Base Color"].default_value = col; b.inputs["Roughness"].default_value = rough
    return m

bpy.ops.mesh.primitive_plane_add(size=60, location=(0, 10, 0))
ground = bpy.context.object; ground.name = "Ground"; ground.data.materials.append(matc("moss", (.24, .36, .16, 1)))
WALL_TOP = 2.2

timeline = []  # (frame, root(x,y,z), pose, label)
f = 0
def seg_label(txt, n): pass

y = 0.0
# 1 idle 3 s
for i in range(90):
    timeline.append(((0, y, 0), motion.idle((i / 30 / 4) % 1), "Idle — дихання, перенос ваги"))
# 2 walk: game cadence 2.45 cycles/s; root speed = no-skate speed of the clip
T = 1 / 2.45; v = .4 / (.52 * T)
for i in range(84):
    t = i / 30; w = min(1, i / 8)
    p = blend([(motion.walk((t / T) % 1), w), (motion.idle(0), 1 - w)])
    y += v / 30 * w
    timeline.append(((0, y, 0), p, "Ходьба"))
# 3 run
T = 1 / 3.74; vr = .53 / (.40 * T)
for i in range(66):
    t = i / 30; w = min(1, i / 6)
    p = blend([(motion.run((t / T) % 1), w), (motion.walk((t / (1 / 2.45)) % 1), 1 - w)])
    y += lerp_v if False else (v + (vr - v) * w) / 30
    timeline.append(((0, y, 0), p, "Біг (Shift)"))
# 4 decelerate into a standing jump (game physics: v0 6.6 m/s, g 21, root scale .88)
for i in range(10):
    w = i / 10
    p = blend([(motion.run(((66 + i) / 30 / (1 / 3.74)) % 1), 1 - w), (motion.idle(0), w)])
    y += vr * (1 - w) ** 2 / 30
    timeline.append(((0, y, 0), p, "Стрибок"))
vz, z = 6.6 / .88, 0.0
air = 0
while True:
    vz -= 21 / .88 / 30; z += vz / 30; air += 1
    y += 1.2 / 30
    if z <= 0: z = 0; break
    rise = max(0, min(1, (vz + 1.5) / 3))
    p = blend([(motion.air_rise(air / 30 % 1), rise), (motion.air_fall(air / 30 / .8 % 1), 1 - rise)])
    timeline.append(((0, y, z), p, "Стрибок"))
for i in range(13):
    p = add(motion.idle(i / 120), motion.land(i / 12))
    timeline.append(((0, y, 0), p, "Стрибок — приземлення"))
for i in range(14):
    timeline.append(((0, y, 0), motion.idle((13 + i) / 120), "Стрибок — приземлення"))
# 5 walk up to the wall
WALL_Y = y + 2.2
bpy.ops.mesh.primitive_cube_add(location=(0, WALL_Y + 1.5, WALL_TOP / 2))
wall = bpy.context.object; wall.name = "Climb wall"; wall.scale = (1.6, 1.5, WALL_TOP / 2)
wall.data.materials.append(matc("stone", (.45, .42, .38, 1)))
bpy.ops.object.modifier_add(type='BEVEL'); wall.modifiers[-1].width = .12; wall.modifiers[-1].segments = 3
y_wall = WALL_Y - .45
start_y = y
for i in range(30):
    t = i / 30
    yy = start_y + (y_wall - start_y) * smooth if False else start_y + (y_wall - start_y) * (t * t * (3 - 2 * t))
    p = blend([(motion.walk((t / (1 / 2.45)) % 1), math.sin(math.pi * t)), (motion.idle(0), 1 - math.sin(math.pi * t))])
    timeline.append(((0, yy, 0), p, "Лазіння (E)"))
y = y_wall
# 6 climb: travel 1.55 m/s, climbPhase rate 8 * travel
z = 0.0
cp = 0.0
top_root = WALL_TOP - 1.52
while z < top_root:
    z += 1.55 / .88 / 30; cp += 1.55 * 8 / 30
    timeline.append(((0, y, min(z, top_root)), motion.climb((cp / math.tau) % 1), "Лазіння (E)"))
# 7 mantle: timer rate 2.25/s
mt = 0.0
m_start = (0, y, top_root); m_end = (0, WALL_Y + .21, WALL_TOP + .05)
def sm(x): x = max(0, min(1, x)); return x * x * (3 - 2 * x)
while mt < 1:
    mt = min(1, mt + 2.25 / 30)
    t = sm(mt)
    yy = m_start[1] + (m_end[1] - m_start[1]) * sm((t - .48) / .44)
    raised = m_end[2] + .16
    zz = m_start[2] + (raised - m_start[2]) * sm(t / .48) if t < .48 else raised + (m_end[2] - raised) * sm((t - .9) / .1)
    timeline.append(((0, yy, zz), blend([(motion.mantle(mt), 1)]), "Вилазка на уступ"))
for i in range(40):
    w = min(1, i / 8)
    timeline.append(((0, m_end[1], m_end[2]), blend([(motion.mantle(1), 1 - w), (motion.idle(i / 120), w)]), "Вилазка на уступ"))

show = {}
for ch in CHANNELS:
    show[ch] = bpy.data.actions.new("Showcase_" + ch)
    E[ch].animation_data.action = show[ch]
root.animation_data_create(); root.animation_data.action = bpy.data.actions.new("Showcase_root")
for i, (pos, p, label) in enumerate(timeline):
    apply_pose(p); key_pose(i + 1)
    root.location = pos; root.keyframe_insert("location", frame=i + 1)
scene.frame_start, scene.frame_end = 1, len(timeline)
print("SHOWCASE FRAMES", len(timeline))

# camera following the root, 3/4 view
cam_target = bpy.data.objects.new("Cam target", None); scene.collection.objects.link(cam_target)
cam = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera")); scene.collection.objects.link(cam)
cam.data.lens = 50
scene.camera = cam
tc = cam.constraints.new('TRACK_TO'); tc.target = cam_target; tc.track_axis = 'TRACK_NEGATIVE_Z'; tc.up_axis = 'UP_Y'
sy = sz = None
labels = []
for i, (pos, p, label) in enumerate(timeline):
    sy = pos[1] if sy is None else sy + (pos[1] - sy) * .6
    sz = pos[2] if sz is None else sz + (pos[2] - sz) * .2
    climbing = "Лаз" in label or "уступ" in label
    cam_target.location = (0, sy, .95 + sz)
    off = mathutils.Vector((4.3, 3.3, 1.0)) if not climbing else mathutils.Vector((5.4, -1.6, 1.3))
    cam.location = cam_target.location + off
    cam_target.keyframe_insert("location", frame=i + 1); cam.keyframe_insert("location", frame=i + 1)
    if not labels or labels[-1][1] != label: labels.append((i + 1, label))

font = bpy.data.fonts.load(r"C:\Windows\Fonts\arialbd.ttf")
tm = bpy.data.materials.new("label"); tm.use_nodes = True
nt = tm.node_tree; nt.nodes.clear()
em = nt.nodes.new("ShaderNodeEmission"); em.inputs[0].default_value = (1, .95, .85, 1); em.inputs[1].default_value = 1.2
out = nt.nodes.new("ShaderNodeOutputMaterial"); nt.links.new(em.outputs[0], out.inputs[0])
for idx, (start, label) in enumerate(labels):
    end = labels[idx + 1][0] if idx + 1 < len(labels) else len(timeline) + 1
    cu = bpy.data.curves.new("label_%d" % idx, 'FONT'); cu.body = label; cu.font = font; cu.size = .055
    ob = bpy.data.objects.new("Label %d" % idx, cu); scene.collection.objects.link(ob)
    ob.data.materials.append(tm); ob.parent = cam; ob.location = (-.33, -.165, -1)
    for fr, hide in ((1, True), (start, False), (end, True)):
        ob.hide_render = hide; ob.keyframe_insert("hide_render", frame=fr)
        ob.hide_viewport = hide; ob.keyframe_insert("hide_viewport", frame=fr)

# light / world / render
sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", 'SUN')); scene.collection.objects.link(sun)
sun.data.energy = 3.2; sun.data.color = (1, .93, .82); sun.rotation_euler = (math.radians(48), math.radians(12), math.radians(150))
sun.data.angle = math.radians(8)
w = bpy.data.worlds.new("World"); scene.world = w; w.use_nodes = True
w.node_tree.nodes["Background"].inputs[0].default_value = (.55, .68, .8, 1); w.node_tree.nodes["Background"].inputs[1].default_value = .9
for eng in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT"):
    try: scene.render.engine = eng; break
    except Exception: pass
scene.render.resolution_x, scene.render.resolution_y = 1280, 720
try: scene.eevee.taa_render_samples = 24
except Exception: pass
scene.view_settings.view_transform = 'AgX' if 'AgX' in [i.identifier for i in scene.view_settings.bl_rna.properties['view_transform'].enum_items] else 'Filmic'
try: scene.view_settings.look = 'AgX - Medium High Contrast'
except Exception: pass

bpy.ops.wm.save_as_mainfile(filepath=os.path.join(ROOT, "Rowan_Anim_v01.blend"))
print("SAVED")

# stills of key poses for a contact sheet
os.makedirs(os.path.join(ROOT, "renders"), exist_ok=True)
if RENDER:
    scene.render.image_settings.file_format = 'FFMPEG'
    scene.render.ffmpeg.format = 'MPEG4'; scene.render.ffmpeg.codec = 'H264'
    scene.render.ffmpeg.constant_rate_factor = 'HIGH'
    scene.render.filepath = os.path.join(ROOT, "renders", "Rowan_anim_showcase_")
    bpy.ops.render.render(animation=True)
    print("RENDERED")
