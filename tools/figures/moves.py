"""The moves keyed for this game, which the animation library has not: run by
tools/figures/person.py inside Blender, on the person's rig.

A move is an action of the file, named for its FigureMove (Assets/Game/FigureMove.cs), and
tools/export_figure.py writes each as a take. A pose is told bone by bone the way a person
would say it — where a limb points, as (to his left, ahead of him, up), how far his trunk
turns to his left, how far his hips are shifted — and worked into the rig from its T-pose
by the shortest turn that takes each bone there, parents first. Three kinds: a still, which
the game holds (a wind-up, a shove, a brace), a few poses gone through once and eased
between (a stagger), and a round of poses gone through again and again (standing easy, a
crawl, a climb).
"""

import math

import bpy
from mathutils import Matrix, Quaternion, Vector

FPS = 30

# How a man stands with his arms at his sides, which every pose starts from: the rig's rest is a T.
STANDING = (
    ("aim", "upperarm_l", (0.16, 0.02, -1.0)), ("aim", "lowerarm_l", (0.10, 0.16, -1.0)),
    ("aim", "upperarm_r", (-0.16, 0.02, -1.0)), ("aim", "lowerarm_r", (-0.10, 0.16, -1.0)),
)

# A shove coming: coiled to his right, both hands drawn back to that hip, his weight on the back foot.
WINDUP = STANDING + (
    ("hips", (0.0, -0.07, -0.10)),
    ("turn", "pelvis", -14.0), ("turn", "spine_01", -12.0), ("turn", "spine_02", -12.0), ("turn", "spine_03", -12.0),
    ("lean", "spine_01", 10.0),
    ("turn", "neck_01", 22.0), ("turn", "head", 22.0),
    ("aim", "thigh_l", (0.10, 0.50, -1.0)), ("aim", "calf_l", (0.04, -0.12, -1.0)), ("aim", "foot_l", (0.05, 1.0, -0.42)),
    ("aim", "thigh_r", (-0.22, -0.10, -1.0)), ("aim", "calf_r", (-0.06, -0.55, -1.0)), ("aim", "foot_r", (-0.5, 0.8, -0.42)),
    ("aim", "upperarm_r", (-0.30, -0.70, -0.85)), ("aim", "lowerarm_r", (0.05, 0.75, -0.25)),
    ("aim", "upperarm_l", (-0.20, 0.55, -0.85)), ("aim", "lowerarm_l", (-0.85, 0.30, -0.10)),
)

# The shove: a lunge off the back leg, both arms straight out at the chest, palms ahead.
SHOVE = STANDING + (
    ("hips", (0.0, 0.16, -0.13)),
    ("lean", "pelvis", 10.0), ("lean", "spine_01", 10.0), ("lean", "spine_02", 8.0), ("lean", "spine_03", 6.0),
    ("lean", "neck_01", -14.0), ("lean", "head", -12.0),
    ("aim", "thigh_l", (0.08, 0.95, -1.0)), ("aim", "calf_l", (0.02, -0.10, -1.0)), ("aim", "foot_l", (0.03, 1.0, -0.42)),
    ("aim", "thigh_r", (-0.10, -0.62, -1.0)), ("aim", "calf_r", (-0.04, -0.72, -1.0)), ("aim", "foot_r", (-0.25, 0.75, -0.75)),
    ("aim", "upperarm_l", (0.06, 1.0, -0.06)), ("aim", "lowerarm_l", (-0.04, 1.0, 0.04)), ("aim", "hand_l", (-0.1, 0.55, 1.0)),
    ("aim", "upperarm_r", (-0.06, 1.0, -0.06)), ("aim", "lowerarm_r", (0.04, 1.0, 0.04)), ("aim", "hand_r", (0.1, 0.55, 1.0)),
)

# Braced: dug in low and wide, his weight forward, behind raised forearms.
BRACE = STANDING + (
    ("hips", (0.0, 0.02, -0.17)),
    ("lean", "pelvis", 8.0), ("lean", "spine_01", 8.0), ("lean", "spine_02", 6.0), ("lean", "spine_03", 6.0),
    ("lean", "neck_01", -8.0), ("lean", "head", -4.0),
    ("aim", "thigh_l", (0.42, 0.55, -1.0)), ("aim", "calf_l", (0.10, -0.25, -1.0)), ("aim", "foot_l", (0.35, 1.0, -0.42)),
    ("aim", "thigh_r", (-0.42, -0.05, -1.0)), ("aim", "calf_r", (-0.10, -0.62, -1.0)), ("aim", "foot_r", (-0.55, 0.8, -0.42)),
    ("aim", "upperarm_l", (0.38, 0.62, -0.72)), ("aim", "lowerarm_l", (-0.42, 0.50, 0.75)),
    ("aim", "upperarm_r", (-0.38, 0.62, -0.72)), ("aim", "lowerarm_r", (0.42, 0.50, 0.75)),
)

# Staggered: thrown back off his feet's line, head and arms flung, a foot gone back to catch him.
STAGGER = STANDING + (
    ("hips", (0.0, -0.10, -0.06)),
    ("lean", "pelvis", -6.0), ("lean", "spine_01", -10.0), ("lean", "spine_02", -10.0), ("lean", "spine_03", -8.0),
    ("turn", "spine_02", 8.0),
    ("lean", "neck_01", -8.0), ("lean", "head", -12.0),
    ("aim", "thigh_l", (0.10, 0.42, -1.0)), ("aim", "calf_l", (0.03, 0.05, -1.0)), ("aim", "foot_l", (0.05, 1.0, -0.20)),
    ("aim", "thigh_r", (-0.14, -0.38, -1.0)), ("aim", "calf_r", (-0.04, -0.50, -1.0)), ("aim", "foot_r", (-0.3, 0.9, -0.55)),
    ("aim", "upperarm_l", (0.85, 0.20, -0.25)), ("aim", "lowerarm_l", (0.55, 0.70, 0.35)),
    ("aim", "upperarm_r", (-0.70, -0.15, -0.60)), ("aim", "lowerarm_r", (-0.60, 0.55, 0.10)),
)

# The moment the shove lands: thrown further back than he can stay, before the foot behind catches him.
THROWN = STANDING + (
    ("hips", (0.0, -0.06, -0.03)),
    ("lean", "pelvis", -8.0), ("lean", "spine_01", -14.0), ("lean", "spine_02", -13.0), ("lean", "spine_03", -10.0),
    ("turn", "spine_02", 10.0),
    ("lean", "neck_01", -12.0), ("lean", "head", -16.0),
    ("aim", "thigh_l", (0.08, 0.22, -1.0)), ("aim", "calf_l", (0.02, 0.0, -1.0)), ("aim", "foot_l", (0.05, 1.0, -0.20)),
    ("aim", "thigh_r", (-0.10, -0.12, -1.0)), ("aim", "calf_r", (-0.03, -0.25, -1.0)), ("aim", "foot_r", (-0.2, 0.9, -0.55)),
    ("aim", "upperarm_l", (0.90, 0.30, -0.10)), ("aim", "lowerarm_l", (0.60, 0.75, 0.10)),
    ("aim", "upperarm_r", (-0.80, 0.05, -0.35)), ("aim", "lowerarm_r", (-0.60, 0.60, 0.15)),
)

# Getting his feet under him again, on the way back to standing.
STEADYING = STANDING + (
    ("hips", (0.0, -0.05, -0.05)),
    ("lean", "spine_01", -4.0), ("lean", "spine_02", -4.0),
    ("lean", "neck_01", -2.0), ("lean", "head", -4.0),
    ("aim", "thigh_l", (0.08, 0.25, -1.0)), ("aim", "calf_l", (0.03, -0.05, -1.0)), ("aim", "foot_l", (0.05, 1.0, -0.30)),
    ("aim", "thigh_r", (-0.10, -0.25, -1.0)), ("aim", "calf_r", (-0.04, -0.30, -1.0)), ("aim", "foot_r", (-0.2, 0.9, -0.45)),
    ("aim", "upperarm_l", (0.45, 0.20, -0.85)), ("aim", "lowerarm_l", (0.25, 0.60, -0.45)),
    ("aim", "upperarm_r", (-0.40, 0.10, -0.90)), ("aim", "lowerarm_r", (-0.25, 0.55, -0.50)),
)

STILLS = {"Windup": WINDUP, "Shove": SHOVE, "Brace": BRACE}

# Moves played once through poses at their seconds, eased between: a stagger is thrown at once,
# caught by the foot behind at 0.45 s — where the game holds it while the sim staggers the
# body (SeatFigure.Hold) — and steadied after.
SEQUENCES = {"Stagger": ((0.0, STANDING), (0.10, THROWN), (0.45, STAGGER), (1.0, STEADYING))}


def crawl(share):
    """On hands and knees under a deckhead 0.8 m up: a hand goes forward with the knee across
    from it. A limb going forward is lifted clear of the floor, and the one planted pushes
    back along it; the hips roll and the trunk turns toward the knee that comes."""
    swing = math.sin(2.0 * math.pi * share)
    going = math.cos(2.0 * math.pi * share)
    # How far each limb is off the floor: the left knee and the right hand go forward together.
    lift_l = max(going, 0.0) ** 1.5
    lift_r = max(-going, 0.0) ** 1.5
    return (
        ("hips", (0.012 * swing, -0.30, -0.52 + 0.012 * abs(going))),
        ("lean", "pelvis", 76.0), ("lean", "spine_01", 4.0), ("lean", "spine_02", 4.0 + 1.5 * abs(going)), ("lean", "spine_03", 2.0),
        ("turn", "pelvis", 4.0 * swing), ("turn", "spine_02", 6.0 * swing), ("turn", "spine_03", -3.0 * swing),
        ("lean", "neck_01", -36.0), ("lean", "head", -34.0), ("turn", "head", -4.0 * swing),
        ("aim", "thigh_l", (0.05, 0.12 + 0.34 * swing, -1.0 + 0.22 * lift_l)), ("aim", "calf_l", (0.0, -1.0, -0.10 + 0.16 * lift_l)),
        ("aim", "foot_l", (0.0, -1.0, 0.05 + 0.10 * lift_l)),
        ("aim", "thigh_r", (-0.05, 0.12 - 0.34 * swing, -1.0 + 0.22 * lift_r)), ("aim", "calf_r", (0.0, -1.0, -0.10 + 0.16 * lift_r)),
        ("aim", "foot_r", (0.0, -1.0, 0.05 + 0.10 * lift_r)),
        ("aim", "upperarm_l", (0.10, 0.10 - 0.36 * swing, -1.0 + 0.20 * lift_r)), ("aim", "lowerarm_l", (0.02, 0.24 - 0.30 * swing + 0.25 * lift_r, -1.0)),
        ("aim", "hand_l", (0.0, 1.0, -0.10 - 0.35 * lift_r)),
        ("aim", "upperarm_r", (-0.10, 0.10 + 0.36 * swing, -1.0 + 0.20 * lift_l)), ("aim", "lowerarm_r", (-0.02, 0.24 + 0.30 * swing + 0.25 * lift_l, -1.0)),
        ("aim", "hand_r", (0.0, 1.0, -0.10 - 0.35 * lift_l)),
    )


def idle(share):
    """Standing easy on a moving deck: feet a little apart, arms hanging loose, a slow breath
    and a look about. Nothing below the hips moves, so the feet stay where they stand."""
    breath = math.sin(2.0 * math.pi * share)
    look = math.sin(2.0 * math.pi * share + 1.1)
    hang = 0.03 * math.sin(2.0 * math.pi * share + 0.6)
    return (
        ("aim", "thigh_l", (0.07, 0.0, -1.0)), ("aim", "calf_l", (0.05, -0.02, -1.0)), ("aim", "foot_l", (0.18, 1.0, -0.42)),
        ("aim", "thigh_r", (-0.07, 0.0, -1.0)), ("aim", "calf_r", (-0.05, -0.02, -1.0)), ("aim", "foot_r", (-0.18, 1.0, -0.42)),
        ("lean", "spine_01", 1.0 - 0.8 * breath), ("lean", "spine_02", 0.5 - 0.6 * breath), ("lean", "spine_03", -0.5 * breath),
        ("turn", "spine_03", 1.5 * look),
        ("lean", "neck_01", 2.0), ("lean", "head", 1.0 + 0.8 * breath),
        ("turn", "neck_01", 4.0 * look), ("turn", "head", 5.0 * look),
        ("aim", "upperarm_l", (0.12, 0.03 + hang, -1.0)), ("aim", "lowerarm_l", (0.06, 0.20 + hang, -1.0)),
        ("aim", "hand_l", (0.02, 0.10, -1.0)),
        ("aim", "upperarm_r", (-0.12, 0.03 - hang, -1.0)), ("aim", "lowerarm_r", (-0.06, 0.20 - hang, -1.0)),
        ("aim", "hand_r", (-0.02, 0.10, -1.0)),
    )


def climb(share):
    """Up a ladder or over a coaming: hand over hand — one reaching high for the next rung
    while the other pulls down at the chest —, the knee across from the reaching hand coming
    up to the next step; the trunk hangs in toward the rungs and swings a little to the hand
    that pulls."""
    swing = math.sin(2.0 * math.pi * share)
    # Eased: each hand stays high or low a while, and passes the other quickly.
    high_l = 0.5 + 0.5 * math.copysign(abs(swing) ** 0.6, swing)
    high_r = 1.0 - high_l
    return (
        ("hips", (0.015 * swing, 0.04, -0.06 + 0.035 * math.cos(4.0 * math.pi * share))),
        ("lean", "pelvis", 4.0), ("lean", "spine_01", 6.0), ("lean", "spine_02", 5.0),
        ("turn", "spine_02", -5.0 * swing), ("turn", "spine_03", -4.0 * swing),
        ("lean", "neck_01", -16.0), ("lean", "head", -14.0), ("turn", "head", 6.0 * swing),
        ("aim", "upperarm_l", (0.18, 0.35 + 0.20 * high_l, -0.55 + 1.55 * high_l)),
        ("aim", "lowerarm_l", (-0.05, 0.70 - 0.30 * high_l, 0.25 + 0.75 * high_l)),
        ("aim", "hand_l", (0.0, 0.5, 1.0)),
        ("aim", "upperarm_r", (-0.18, 0.35 + 0.20 * high_r, -0.55 + 1.55 * high_r)),
        ("aim", "lowerarm_r", (0.05, 0.70 - 0.30 * high_r, 0.25 + 0.75 * high_r)),
        ("aim", "hand_r", (0.0, 0.5, 1.0)),
        ("aim", "thigh_l", (0.10, 0.10 + 1.10 * high_r, -1.0 + 0.15 * high_r)), ("aim", "calf_l", (0.03, -0.15 - 0.30 * high_r, -1.0)),
        ("aim", "foot_l", (0.05, 1.0, -0.30)),
        ("aim", "thigh_r", (-0.10, 0.10 + 1.10 * high_l, -1.0 + 0.15 * high_l)), ("aim", "calf_r", (-0.03, -0.15 - 0.30 * high_l, -1.0)),
        ("aim", "foot_r", (-0.05, 1.0, -0.30)),
    )


# name: (the pose at a share of the way round, how many poses are keyed, seconds a round takes)
ROUNDS = {"Idle": (idle, 16, 4.8), "Crawl": (crawl, 16, 1.0), "Climb": (climb, 16, 1.2)}


def world(direction):
    """(to his left, ahead of him, up) as the file has it: he looks along -Y, his left is +X."""
    return Vector((direction[0], -direction[1], direction[2]))


def order(rig):
    """The rig's bones, a parent before its children."""
    out = []

    def walk(bone):
        out.append(bone.name)
        for child in bone.children:
            walk(child)

    for bone in rig.data.bones:
        if bone.parent is None:
            walk(bone)
    return out


def rest(rig):
    for bone in rig.pose.bones:
        bone.rotation_mode = "QUATERNION"
        bone.location = (0.0, 0.0, 0.0)
        bone.rotation_quaternion = (1.0, 0.0, 0.0, 0.0)
        bone.scale = (1.0, 1.0, 1.0)
    bpy.context.view_layer.update()


def turned(rig, name, turn):
    """Turns a bone about its head by a turn of the rig's space, its children with it."""
    bone = rig.pose.bones[name]
    matrix = bone.matrix.copy()
    head = matrix.translation.copy()
    spun = turn.to_matrix().to_4x4() @ matrix
    spun.translation = head
    bone.matrix = spun
    bpy.context.view_layer.update()


def pose(rig, told):
    """Works a pose into the rig from its rest, each thing told in turn."""
    rest(rig)
    for step in told:
        kind = step[0]
        if kind == "hips":
            bone = rig.pose.bones["pelvis"]
            matrix = bone.matrix.copy()
            matrix.translation = matrix.translation + world(step[1])
            bone.matrix = matrix
            bpy.context.view_layer.update()
        elif kind == "aim":
            bone = rig.pose.bones[step[1]]
            along = (bone.tail - bone.head).normalized()
            turned(rig, step[1], along.rotation_difference(world(step[2]).normalized()))
        elif kind == "turn":
            turned(rig, step[1], Quaternion((0.0, 0.0, 1.0), math.radians(step[2])))
        elif kind == "lean":
            # Forward is down his front: a turn about the line through his shoulders.
            turned(rig, step[1], Quaternion((1.0, 0.0, 0.0), math.radians(step[2])))
        else:
            raise ValueError(kind)


def key(rig, frame):
    for bone in rig.pose.bones:
        bone.keyframe_insert("rotation_quaternion", frame=frame)
    rig.pose.bones["pelvis"].keyframe_insert("location", frame=frame)


def action(rig, name):
    old = bpy.data.actions.get(name)
    if old is not None:
        bpy.data.actions.remove(old)
    made = bpy.data.actions.new(name)
    made.use_fake_user = True
    if rig.animation_data is None:
        rig.animation_data_create()
    rig.animation_data.action = made
    return made


def keep_whole(made, eased=False):
    """A quaternion and its negative are one turn: keep each bone's keys on one side, so nothing
    spins between two. Keys are joined straight, or eased in and out of each when told."""
    by_bone = {}
    for curve in made.fcurves:
        if curve.data_path.endswith("rotation_quaternion"):
            by_bone.setdefault(curve.data_path, [None] * 4)[curve.array_index] = curve
    for curves in by_bone.values():
        before = None
        for at in range(len(curves[0].keyframe_points)):
            now = Quaternion([curve.keyframe_points[at].co[1] for curve in curves])
            if before is not None and before.dot(now) < 0.0:
                now.negate()
                for index, curve in enumerate(curves):
                    curve.keyframe_points[at].co[1] = now[index]
                    curve.keyframe_points[at].handle_left[1] = now[index]
                    curve.keyframe_points[at].handle_right[1] = now[index]
            before = now
    for curve in made.fcurves:
        for point in curve.keyframe_points:
            point.interpolation = "BEZIER" if eased else "LINEAR"
            if eased:
                point.handle_left_type = "AUTO_CLAMPED"
                point.handle_right_type = "AUTO_CLAMPED"
        curve.update()


def moves(rig):
    """Every move keyed here, as an action of the file each."""
    bpy.context.scene.render.fps = FPS
    made = []
    for name, told in STILLS.items():
        one = action(rig, name)
        pose(rig, told)
        key(rig, 0)
        key(rig, FPS)
        keep_whole(one)
        made.append(name)
    for name, keys in SEQUENCES.items():
        one = action(rig, name)
        for seconds, told in keys:
            pose(rig, told)
            key(rig, round(seconds * FPS))
        keep_whole(one, eased=True)
        made.append(name)
    for name, (told, count, seconds) in ROUNDS.items():
        one = action(rig, name)
        for at in range(count + 1):
            pose(rig, told((at % count) / count))
            key(rig, round(at * seconds * FPS / count))
        keep_whole(one)
        made.append(name)
    rig.animation_data.action = None
    rest(rig)
    return made


def show(rig, name, share=0.0):
    """Stands the rig in a move, a share of the way through it: to look at."""
    if name in STILLS:
        pose(rig, STILLS[name])
    elif name in SEQUENCES:
        keys = SEQUENCES[name]
        seconds = share * keys[-1][0]
        pose(rig, min(keys, key=lambda one: abs(one[0] - seconds))[1])
    else:
        pose(rig, ROUNDS[name][0](share))
