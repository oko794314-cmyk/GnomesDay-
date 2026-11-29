from mathutils import Vector, noise
def palette(r, x, y, z, n):
    p = Vector((x, y, 0))
    a = clamp(noise.noise(p * 0.08) * 0.7 + 0.5)
    b = clamp(noise.noise(p * 0.45) * 0.8 + 0.5)
    col = lerp((0.05, 0.11, 0.015), (0.15, 0.23, 0.03), a)
    col = lerp(col, (0.23, 0.21, 0.05), 0.25 * b)
    steep = smoothstep(0.75, 0.55, n.z)
    col = lerp(col, lerp((0.12, 0.09, 0.07), (0.24, 0.18, 0.14), b), steep)            # bare sandstone on cliffs
    ds = r.stream_dist(x, y)
    col = lerp(col, (0.06, 0.045, 0.03), (1 - smoothstep(1.5, 3.5, ds)) * 0.85)
    dp = r.path_dist(x, y)
    camp_k = 1 - smoothstep(4.0, 7.0, (Vector((x, y)) - Vector((0, 0))).length)
    dirt = max(1 - smoothstep(1.0, 2.0, dp), camp_k)
    col = lerp(col, lerp((0.12, 0.075, 0.04), (0.21, 0.14, 0.075), b), dirt * 0.9)
    return col


