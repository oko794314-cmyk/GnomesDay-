# Rowan motion library: every clip is a function of normalized time t (0..1).
# Coordinates are Blender rig coordinates in Rowan root-local units:
#   +X = Rowan's "left" channel side (Unity +x), +Y = forward (Unity +z), +Z = up (Unity +y).
# Rotations are Euler degrees (XYZ) in Blender convention.
#   arm  +X rot  = swing forward/up,   left arm -Y rot = out to the side (right arm +Y)
#   body -X rot  = lean forward,        +Y rot = tilt toward +X,  +Z rot = left side forward
#   foot +X rot  = toe up
import math

TAU = math.tau
CHANNELS = ["body", "footL", "footR", "armL", "armR", "beard", "hood", "pack"]


def s(x):
    return math.sin(TAU * x)


def c(x):
    return math.cos(TAU * x)


def smooth(x):
    x = min(1.0, max(0.0, x))
    return x * x * x * (x * (x * 6 - 15) + 10)


def ease_out(x):
    x = min(1.0, max(0.0, x))
    return 1 - (1 - x) ** 3


def lerp(a, b, t):
    return a + (b - a) * t


def blank():
    p = {}
    for ch in CHANNELS:
        p[ch] = {"loc": [0.0, 0.0, 0.0], "rot": [0.0, 0.0, 0.0]}
    p["body"]["scale"] = [1.0, 1.0, 1.0]
    return p


def squash(p, sz):
    k = 1.0 / math.sqrt(max(.5, sz))
    p["body"]["scale"] = [k, k, sz]


# ---------------------------------------------------------------- feet
def foot_cycle(ph, A, H, stance_frac, toe_off=18.0, heel=12.0):
    """Planted-foot gait. Contact (front) at ph=.25, matching the runtime phase convention.
    Stance: foot slides back linearly (constant ground speed => no skating). Swing: fast, arced."""
    ph = ph % 1.0
    start = .25
    u = (ph - start) % 1.0
    if u < stance_frac:
        k = u / stance_frac
        y = A * (1 - 2 * k)
        heel_lift = smooth((k - .72) / .28)
        z = .018 * heel_lift
        pitch = heel * (1 - smooth(k / .16)) - toe_off * heel_lift
        return y, z, pitch
    k = (u - stance_frac) / (1 - stance_frac)
    y = -A + 2 * A * smooth(k * 1.04)
    arc = math.sin(math.pi * min(1, k) ** .82)
    z = .018 * (1 - smooth(k / .25)) + H * arc
    pitch = lerp(-toe_off, heel, smooth((k - .35) / .65)) - 8 * arc * (1 - k)
    return y, z, pitch


# ---------------------------------------------------------------- clips
def idle(t):
    p = blank()
    b = s(2 * t)  # two breaths per 4 s loop
    shift = s(t)
    squash(p, 1 + .014 * b)
    p["body"]["loc"] = [.014 * shift, 0, .006 * b]
    p["body"]["rot"] = [-1.5 - .8 * b, -1.0 * shift, 1.4 * s(t - .2)]
    for side, ch in ((1, "armL"), (-1, "armR")):
        p[ch]["rot"] = [3 + 2.5 * s(2 * t - .12 + (.05 if side < 0 else 0)), -side * (5 + 1.6 * b), side * 2 * s(t)]
    # weight shift: the unloaded foot rolls slightly onto its toe
    p["footL"]["rot"] = [-4 * max(0, -shift), 0, 3]
    p["footR"]["rot"] = [-4 * max(0, shift), 0, -3]
    p["footL"]["loc"] = [0, .01, .006 * max(0, -shift)]
    p["footR"]["loc"] = [0, -.01, .006 * max(0, shift)]
    p["beard"]["rot"] = [1.5 * s(2 * t - .2), 0, 1.2 * s(t - .3)]
    p["hood"]["rot"] = [-1.2 * s(2 * t - .26), 1.5 * s(t - .35), 0]
    p["pack"]["rot"] = [1.4 * s(2 * t - .18), 0, -1.0 * s(t - .3)]
    # a small shrug to settle the pack straps
    shrug = math.sin(math.pi * smooth((t - .58) / .22)) if .58 < t < .80 else 0
    p["body"]["loc"][2] += .02 * shrug
    p["pack"]["rot"][0] -= 4 * shrug
    p["armL"]["rot"][1] -= 3 * shrug
    p["armR"]["rot"][1] += 3 * shrug
    return p


def gait(t, run):
    p = blank()
    A = .265 if run else .2
    H = .17 if run else .105
    stance = .40 if run else .52
    for ch, ph, side in (("footL", t, 1), ("footR", t + .5, -1)):
        y, z, pitch = foot_cycle(ph, A, H, stance, 22 if run else 16, 10 if run else 12)
        p[ch]["loc"] = [-side * (.012 if run else .006) * math.sin(math.pi * max(0, z) / H if H else 0), y, z]
        p[ch]["rot"] = [pitch, 0, side * 4]
    two = c(2 * (t - .25))  # 1 at each contact
    if run:
        squash(p, 1 - .055 * c(2 * (t - .27)) + .01)
        p["body"]["loc"] = [.018 * s(t - .25), .01, -.045 * c(2 * (t - .30)) - .015]
        p["body"]["rot"] = [-11 - 2.5 * c(2 * (t - .28)), -1.0 * s(t - .25), 7 * s(t - .02)]
        pump, lag, bias, out = 46, .035, 9, 11
    else:
        squash(p, 1 - .028 * c(2 * (t - .27)))
        p["body"]["loc"] = [.03 * s(t - .25), 0, -.022 * c(2 * (t - .30))]
        p["body"]["rot"] = [-4 - 1.6 * c(2 * (t - .28)), -1.2 * s(t - .25), 5 * s(t - .02)]
        pump, lag, bias, out = 23, .045, 2, 6
    # arms counter-swing with a little drag behind the hips
    p["armL"]["rot"] = [bias + pump * s(t - .5 - lag), -out - 2 * max(0, s(t - .5 - lag)), 3 * s(t - .5)]
    p["armR"]["rot"] = [bias + pump * s(t - lag), out + 2 * max(0, s(t - lag)), 3 * s(t)]
    # follow-through on soft parts, phase-delayed against the body bounce
    amp = 1.9 if run else 1.0
    p["pack"]["rot"] = [amp * 3.2 * c(2 * (t - .36)), amp * 1.6 * s(t - .3), -amp * 2.4 * s(t - .1)]
    p["beard"]["rot"] = [-amp * 3.4 * c(2 * (t - .39)) + (6 if run else 0), 0, -amp * 3.0 * s(t - .12)]
    p["hood"]["rot"] = [amp * 2.4 * c(2 * (t - .42)) + (5 if run else 0), amp * 2.2 * s(t - .35), 0]
    return p


def walk(t):
    return gait(t, False)


def run(t):
    return gait(t, True)


def air_rise(t):
    p = blank()
    w = s(t)
    squash(p, 1.06)
    p["body"]["rot"] = [-3 + 1.5 * w, 0, 1.5 * s(t + .2)]
    p["armL"]["rot"] = [55 + 6 * w, -24, -4]
    p["armR"]["rot"] = [48 + 6 * s(t + .1), 22, 4]
    p["footL"]["loc"] = [.01, .07, .085 + .01 * w]
    p["footL"]["rot"] = [18, 0, 4]
    p["footR"]["loc"] = [-.01, -.07, .035]
    p["footR"]["rot"] = [-22, 0, -4]
    p["beard"]["rot"] = [9, 0, 0]
    p["hood"]["rot"] = [6, 0, 0]
    p["pack"]["rot"] = [5, 0, 0]
    return p


def air_fall(t):
    p = blank()
    squash(p, .97)
    p["body"]["rot"] = [5 + 2 * s(t), 2 * s(t + .3), 3 * s(t - .1)]
    p["body"]["loc"] = [0, 0, .02]
    p["armL"]["rot"] = [118 + 16 * s(t), -42 - 10 * s(t + .25), -8 * s(t)]
    p["armR"]["rot"] = [112 + 16 * s(t + .5), 40 + 10 * s(t + .75), 8 * s(t + .5)]
    p["footL"]["loc"] = [.05, .05 * s(t), .07 + .025 * c(t)]
    p["footL"]["rot"] = [10 + 14 * s(t), 0, 14]
    p["footR"]["loc"] = [-.05, -.05 * s(t), .07 - .025 * c(t)]
    p["footR"]["rot"] = [10 - 14 * s(t), 0, -14]
    p["beard"]["rot"] = [-16 + 3 * s(2 * t), 0, 2 * s(t)]
    p["hood"]["rot"] = [-10 + 2 * s(2 * t + .2), 2 * s(t), 0]
    p["pack"]["rot"] = [-7 + 2 * s(2 * t + .1), 0, 2 * s(t + .2)]
    return p


def land(t):
    """Additive one-shot (0.42 s). Zero at both ends."""
    p = blank()
    env = smooth(t / .12) * (1 - smooth((t - .12) / .88))
    late = math.sin(math.pi * smooth((t - .15) / .7))
    squash(p, 1 - .16 * env)
    p["body"]["loc"] = [0, .02 * env, -.13 * env]
    p["body"]["rot"] = [-14 * env, 0, 0]
    p["armL"]["rot"] = [32 * env, -18 * env, 0]
    p["armR"]["rot"] = [28 * env, 18 * env, 0]
    p["footL"]["loc"] = [.035 * env, 0, 0]
    p["footR"]["loc"] = [-.035 * env, 0, 0]
    p["beard"]["rot"] = [14 * late, 0, 0]
    p["hood"]["rot"] = [8 * late, 0, 0]
    p["pack"]["rot"] = [9 * late, 0, 0]
    return p


def climb(t):
    """Body layer for wall climbing (hands/feet stay on procedural holds in game)."""
    p = blank()
    p["body"]["loc"] = [.035 * s(t), 0, .04 * s(2 * t - .1)]
    p["body"]["rot"] = [0, 5 * s(t), 4 * s(t + .25)]
    squash(p, 1 + .03 * s(2 * t))
    p["pack"]["rot"] = [3 * s(2 * t - .3), 0, -4 * s(t - .15)]
    p["beard"]["rot"] = [0, 0, -4 * s(t - .2)]
    p["hood"]["rot"] = [0, -3 * s(t - .25), 0]
    # used only in the Blender preview: hands/feet reaching
    p["armL"]["rot"] = [150 + 18 * s(t), -14, -6 * s(t)]
    p["armR"]["rot"] = [150 - 18 * s(t), 14, -6 * s(t)]
    p["footL"]["loc"] = [.02, .1, .1 + .09 * s(t + .5)]
    p["footL"]["rot"] = [-25, 0, 8]
    p["footR"]["loc"] = [-.02, .1, .1 - .09 * s(t + .5)]
    p["footR"]["rot"] = [-25, 0, -8]
    return p


def mantle(t):
    """One-shot vault onto a ledge, driven by the runtime mantle timer (0..1)."""
    p = blank()
    pull = smooth(t / .48)
    press = smooth((t - .40) / .30)
    stand = smooth((t - .72) / .28)
    arm = lerp(lerp(152, 70, pull), -12, press)
    arm = lerp(arm, 6, stand)
    p["armL"]["rot"] = [arm, lerp(-14, -22, press) * (1 - stand) - 5 * stand, 0]
    p["armR"]["rot"] = [arm - 4, lerp(14, 22, press) * (1 - stand) + 5 * stand, 0]
    lean = lerp(lerp(4, -18, pull), -38, press)
    p["body"]["rot"] = [lerp(lean, -3, stand), 0, 0]
    p["body"]["loc"] = [0, .04 * press * (1 - stand), -.10 * press * (1 - stand)]
    squash(p, lerp(lerp(1.05, .92, press), 1.0, stand))
    knee = math.sin(math.pi * smooth((t - .45) / .45))
    p["footR"]["loc"] = [0, .14 * knee, .16 * knee + .05 * (1 - press)]
    p["footR"]["rot"] = [20 * knee, 0, 0]
    trail = math.sin(math.pi * smooth((t - .62) / .38))
    p["footL"]["loc"] = [0, -.08 * (1 - stand) + .06 * trail, .06 * (1 - stand) + .1 * trail]
    p["footL"]["rot"] = [-25 * (1 - stand), 0, 0]
    p["beard"]["rot"] = [lerp(-6, 12, press) * (1 - stand), 0, 0]
    p["pack"]["rot"] = [lerp(-5, 9, press) * (1 - stand), 0, 0]
    p["hood"]["rot"] = [lerp(-4, 7, press) * (1 - stand), 0, 0]
    return p


# name, function, frames (at 30 fps), loop, how the runtime drives it
CLIPS = [
    ("idle", idle, 120, True, "time"),
    ("walk", walk, 24, True, "phase"),
    ("run", run, 24, True, "phase"),
    ("air_rise", air_rise, 30, True, "time"),
    ("air_fall", air_fall, 24, True, "time"),
    ("land", land, 13, False, "time"),
    ("climb", climb, 24, True, "phase"),
    ("mantle", mantle, 30, False, "progress"),
]
