# fill planks that older bridge builds skipped on purpose (a gap the gnome capsule can fall through)
import re
from mathutils import Vector
groups = {}
for o in bpy.context.scene.objects:
    m = re.match(r"(.+_plank)(\d+)$", o.name)
    if m:
        groups.setdefault(m.group(1), {})[int(m.group(2))] = o
added = 0
for pre, d in groups.items():
    ks = sorted(d)
    for k in range(ks[0], ks[-1]):
        if k in d or (k - 1) not in d or (k + 1) not in d:
            continue
        a, b = d[k - 1], d[k + 1]
        o = bpy.data.objects.new(f"{pre}{k:02d}", a.data)
        o.location = (a.location + b.location) / 2
        o.rotation_euler = a.rotation_euler.copy()
        for c in a.users_collection:
            c.objects.link(o)
        added += 1
print("planks added", added)
