"""
Builds Rivet, the wind-up rabbit: low-poly model, rig, clips, FBX and preview renders.

Run (no window):
    blender -b --factory-startup -P Assets/_Project/Art/Blender~/build_rivet.py

Writes:
    Art/Palette/ToyPalette.png                 shared palette of all toys
    Art/Characters/Rivet/Rivet.fbx             mesh, armature, one take per clip
    Art/Characters/Rivet/Source~/Rivet.blend   editable source
    Art/Characters/Rivet/Source~/Preview_*.png

Shape after the concept art, chibi build: big faceted helmet head with mustard plates and rivets, angry glowing
cyan eyes under brow plates, smirk and carved whiskers; jointed ears with bolt discs and big angular plates whose
rocket bays open at the tip; bell-shaped body with rivet seams, belt and steel plate; short spring legs with big
three-toed paws; flat brass wind-up key; a chunky nail gun with vent slats and a magazine full of nails.

Clips (30 fps): Idle (with a blink), Run (loops), Shoot, EarRockets, MegaNailCharge (loop), MegaNailFire, Hit,
Death and Wound (key only, loop). Upper-body clips also key the legs at rest; Unity masks them.
"""

import math
import os
import sys

import bpy
from mathutils.bvhtree import BVHTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import toykit  # noqa: E402
from toykit import PITCH, SIDE, YAW, Palette, ToyModel, Vector, rotation, surface_rotation  # noqa: E402

ART = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PALETTE_PATH = os.path.join(ART, "Palette", "ToyPalette.png")
RIVET_DIR = os.path.join(ART, "Characters", "Rivet")
SOURCE_DIR = os.path.join(RIVET_DIR, "Source~")
FPS = 30

# Shared palette: indices are fixed once used, new toys append. (sRGB, glow)
PALETTE = Palette(8, 8, {
    "mustard": (0, (0.91, 0.63, 0.15), False),
    "sand": (1, (0.86, 0.75, 0.61), False),
    "iron": (2, (0.25, 0.23, 0.24), False),
    "steel": (3, (0.62, 0.62, 0.65), False),
    "brass": (4, (0.80, 0.56, 0.29), False),
    "rocket": (5, (0.90, 0.28, 0.14), False),
    "ink": (6, (0.09, 0.07, 0.07), False),
    "eye": (7, (0.22, 0.95, 1.00), True),
    "mustard_dark": (8, (0.68, 0.44, 0.09), False),
    "brass_dark": (9, (0.56, 0.37, 0.17), False),
})

# -- proportions after the concept (meters; Z up, the toy looks along -Y, its left is +X) ------------------------
# Chibi build: the head is as tall as the body and wider, short spring legs, big paws, big ears.

FOOT_Z = 0.14            # ankle joint
HIP_Z = 0.34             # where the springs meet the body
LEG_X = 0.15

BELT_Z = 0.42
BELL_BOTTOM = 0.42
BELL_TOP = 0.76
BELL_RADII = (0.27, 0.21)
BODY_DEPTH = 0.85        # the body is a little flatter front to back

HEAD_CENTER = Vector((0.0, 0.0, 1.07))


def _mirrored(points):
    result = []
    for x, y, z in points:
        result.append((x, y, z))
        if x != 0.0:
            result.append((-x, y, z))
    return result


# Faceted helmet head (relative to HEAD_CENTER): flat face plate, wide cheeks, a domed top, round back.
HEAD_POINTS = _mirrored([
    (0.27, -0.3, 0.1), (0.27, -0.3, -0.1),                       # face plate
    (0.16, -0.26, 0.24), (0.33, -0.2, 0.18),                     # forehead, brow corners
    (0.41, -0.16, 0.0), (0.39, -0.17, -0.12), (0.42, 0.02, 0.04),  # cheeks, widest at eye height
    (0.25, -0.24, -0.24), (0.12, -0.25, -0.28),                  # jaw
    (0.3, 0.06, -0.22), (0.12, 0.12, -0.28),                     # underside
    (0.18, -0.07, 0.31), (0.0, 0.02, 0.33), (0.2, 0.14, 0.28), (0.33, 0.02, 0.2),  # dome
    (0.35, 0.2, 0.06), (0.2, 0.3, 0.12), (0.25, 0.27, -0.1), (0.0, 0.32, 0.0),   # back of the head
])
HEAD_TOP = HEAD_CENTER.z + 0.33
HEAD_BOTTOM = HEAD_CENTER.z - 0.28
HEAD_HALF_WIDTH = 0.42
_HEAD_TREE = BVHTree.FromBMesh(toykit.hull_bmesh(HEAD_POINTS))


def on_head(x, y, z, direction, out=0.0):
    """Point on the head surface: a ray from (x, y, z) (head space) outward along direction. World point, normal."""
    hit, normal, _, _ = _HEAD_TREE.ray_cast(Vector((x, y, z)), Vector(direction).normalized())
    if hit is None:
        raise ValueError(f"no head surface from {(x, y, z)} along {direction}")
    return HEAD_CENTER + hit + normal * out, normal


EYE_X = 0.14
EYE_Z = 0.02             # head space

EAR_X = 0.2
EAR_LOWER_LENGTH = 0.28
# Lower segments lean outward; the left upper segment (+X) bends far out and down, the right one stands.
EAR_LOWER_TILT = {+1: 30.0, -1: 8.0}
EAR_UPPER_TILT = {+1: 112.0, -1: 12.0}
EAR_PLATE = Vector((0.34, 0.1, 0.56))

GUN_X = -0.02
GUN_Z = 0.62
GUN_Y = -0.44
GUN_LENGTH = 0.44

SHOULDER = Vector((0.245, -0.02, 0.7))
KEY_Z = 0.6


def bell_radius(z):
    t = (z - BELL_BOTTOM) / (BELL_TOP - BELL_BOTTOM)
    return BELL_RADII[0] + (BELL_RADII[1] - BELL_RADII[0]) * min(1.0, max(0.0, t))


def bell_front(z, x=0.0):
    """Point on the front flat side of the ten-sided bell."""
    distance = bell_radius(z) * math.cos(math.pi / 10.0) * BODY_DEPTH
    return Vector((x, -distance, z))


def ear_base(side):
    top, _ = on_head(side * EAR_X, 0.03, 0.0, (0, 0, 1))
    return top - Vector((0, 0, 0.01))


def ear_lower_rot(side):
    return rotation((SIDE, side * EAR_LOWER_TILT[side]), (PITCH, -8.0))


def ear_hinge(side):
    return ear_base(side) + ear_lower_rot(side) @ Vector((0.0, 0.0, EAR_LOWER_LENGTH))


def ear_upper_rot(side):
    return rotation((SIDE, side * EAR_UPPER_TILT[side]), (PITCH, -14.0 if side < 0 else 4.0))


def bone_list():
    head_bottom = HEAD_BOTTOM
    muzzle_y = GUN_Y - GUN_LENGTH * 0.5 - 0.11
    bones = [
        ("root", (0, 0, 0), (0, 0, 0.25), None),
        ("hips", (0, 0, HIP_Z + 0.02), (0, 0, BELL_BOTTOM + 0.08), "root"),
        ("spine", (0, 0, BELL_BOTTOM + 0.08), (0, 0, head_bottom), "hips"),
        ("head", (0, 0, head_bottom + 0.02), (0, 0, HEAD_CENTER.z + 0.1), "spine"),
        ("eyes", (0, -0.3, HEAD_CENTER.z + EYE_Z), (0, -0.3, HEAD_CENTER.z + EYE_Z + 0.1), "head"),
        ("gun", (GUN_X, GUN_Y + 0.12, GUN_Z), (GUN_X, GUN_Y + 0.12, GUN_Z + 0.14), "spine"),
        ("muzzle", (GUN_X, muzzle_y, GUN_Z), (GUN_X, muzzle_y, GUN_Z + 0.1), "gun"),
        ("key", (0, 0.25, KEY_Z), (0, 0.25, KEY_Z + 0.14), "spine"),
        ("tail", (0, 0.24, 0.44), (0, 0.24, 0.54), "hips"),
    ]
    for side, suffix in ((+1, "L"), (-1, "R")):
        base = tuple(ear_base(side))
        hinge = tuple(ear_hinge(side))
        bones.append((f"ear_{suffix}1", base, (base[0], base[1], base[2] + 0.2), "head"))
        bones.append((f"ear_{suffix}2", hinge, (hinge[0], hinge[1], hinge[2] + 0.2), f"ear_{suffix}1"))
        bones.append((f"spring_{suffix}", (side * LEG_X, 0, HIP_Z), (side * LEG_X, 0, FOOT_Z), "hips"))
        bones.append((f"foot_{suffix}", (side * LEG_X, 0, FOOT_Z), (side * LEG_X, 0, FOOT_Z + 0.12), "root"))
    return bones


def rivet(m, bone, position, size=0.016):
    m.gem(bone, "iron", size, position, 1)


# --------------------------------------------------------------------------------------------------------------
# Model
# --------------------------------------------------------------------------------------------------------------

def build_body(m):
    # Bell-shaped body: mustard armor, sand shoulder cap and belt, steel plate, rows of rivets.
    height = BELL_TOP - BELL_BOTTOM
    m.cylinder("spine", "mustard", BELL_RADII[0], height, (0, 0, BELL_BOTTOM + height * 0.5),
               radius_top=BELL_RADII[1], segments=10, bevel=0.03, scale=(1, BODY_DEPTH, 1), face_front=True)
    m.cylinder("spine", "sand", BELL_RADII[1] + 0.01, 0.1, (0, 0, BELL_TOP + 0.03), radius_top=0.14, segments=10,
               bevel=0.035, scale=(1, BODY_DEPTH, 1), face_front=True)
    m.cylinder("hips", "sand", BELL_RADII[0] + 0.025, 0.08, (0, 0, BELT_Z), segments=10, bevel=0.02,
               scale=(1, BODY_DEPTH + 0.02, 1), face_front=True)

    belt = BELL_RADII[0] + 0.03
    for i in range(10):
        angle = math.pi * 2.0 * i / 10.0 + math.pi / 10.0
        rivet(m, "hips", (belt * math.cos(angle), belt * math.sin(angle) * (BODY_DEPTH + 0.02), BELT_Z))

    plate = bell_front(0.53, 0.05) + Vector((0, -0.012, 0))
    m.box("spine", "steel", (0.14, 0.03, 0.1), plate, bevel=0.008)
    for dx in (-0.055, 0.055):
        for dz in (-0.035, 0.035):
            rivet(m, "spine", plate + Vector((dx, -0.017, dz)), 0.011)

    # Armor seams: vertical rivet rows on the front corners.
    for side in (+1, -1):
        for z in (0.5, 0.6, 0.7):
            point = bell_front(z, side * bell_radius(z) * 0.55)
            rivet(m, "spine", point + Vector((0, 0.03, 0)))

    # Joints: hips and shoulders (iron discs with a bolt).
    for side in (+1, -1):
        m.cylinder("hips", "iron", 0.065, 0.1, (side * LEG_X, 0, HIP_Z + 0.02), axis=(1, 0, 0), bevel=0.015, segments=10)
        m.cylinder("spine", "iron", 0.065, 0.07, (side * SHOULDER.x, SHOULDER.y, SHOULDER.z), axis=(1, 0, 0),
                   bevel=0.015, segments=10)
        m.cylinder("spine", "steel", 0.025, 0.08, (side * (SHOULDER.x + 0.005), SHOULDER.y, SHOULDER.z), axis=(1, 0, 0),
                   segments=6)

    # Faceted pom-pom tail.
    m.gem("tail", "sand", 0.11, (0, 0.24, 0.44), 1)


def head_color(face):
    n = face.normal
    c = face.calc_center_median() - HEAD_CENTER
    # Mustard helmet on top, back and temples; sand face, cheeks and jaw.
    if n.z > 0.45 or n.y > 0.3 or (abs(n.x) > 0.6 and c.z > -0.02):
        return "mustard"
    return "sand"


def build_head(m):
    m.hull("head", None, HEAD_POINTS, HEAD_CENTER, face_color=head_color)

    # Short snout under the eyes with the nose on top.
    snout, _ = on_head(0.0, 0.0, -0.13, (0, -1, 0))
    m.hull("head", "sand", _mirrored([(0.1, 0.0, 0.05), (0.13, 0.0, -0.06), (0.06, -0.05, 0.03), (0.08, -0.05, -0.05),
                                      (0.0, -0.06, 0.0)]), snout)
    nose = snout + Vector((0, -0.06, 0.035))
    m.cone("head", "ink", 0.035, 0.04, nose, axis=(0, -0.4, -1), segments=3)
    # Smirk: a lopsided W under the nose.
    m.box("head", "ink", (0.012, 0.012, 0.04), nose + Vector((0, 0.005, -0.04)))
    m.box("head", "ink", (0.1, 0.012, 0.013), snout + Vector((0.035, -0.052, -0.04)), rotation((SIDE, -18.0)))
    m.box("head", "ink", (0.055, 0.012, 0.013), snout + Vector((-0.035, -0.05, -0.035)), rotation((SIDE, 12.0)))

    # Forehead plate: a mustard wedge pointing down between the eyes, with a rivet.
    plate, plate_normal = on_head(0.0, 0.0, 0.16, (0, -1, 0.35), 0.005)
    m.box("head", "mustard", (0.13, 0.04, 0.19), plate, surface_rotation(plate_normal), bevel=0.01, taper=-1.2)
    m.gem("head", "iron", 0.016, plate + plate_normal * 0.02 + Vector((0, 0, 0.05)), 1)

    for side in (+1, -1):
        # Big angry eyes: dark almond socket, glowing iris, pupil towards the nose, a brow plate on top.
        center, normal = on_head(side * EYE_X, 0.0, EYE_Z, (0, -1, 0), 0.004)
        tilt = surface_rotation(normal, -side * 12.0)
        m.box("eyes", "ink", (0.22, 0.03, 0.15), center, tilt, bevel=0.035)
        m.box("eyes", "eye", (0.17, 0.03, 0.115), center, tilt, bevel=0.03, offset=(side * 0.008, -0.008, -0.006))
        m.box("eyes", "ink", (0.055, 0.03, 0.085), center, tilt, bevel=0.012, offset=(-side * 0.03, -0.014, -0.008))
        brow = surface_rotation(normal, -side * 26.0)
        m.box("head", "mustard", (0.27, 0.08, 0.07), center, brow, bevel=0.018, offset=(side * 0.015, -0.02, 0.075))
        m.gem("head", "iron", 0.015, center + brow @ Vector((side * 0.1, -0.062, 0.08)), 1)

        # Carved whiskers on the cheek.
        for i, spin in enumerate((-8.0, 0.0, 8.0)):
            point, cheek = on_head(side * 0.33, -0.1, -0.06 - 0.035 * i, (side * 0.4, -1, 0), 0.002)
            m.box("head", "ink", (0.09, 0.012, 0.012), point, surface_rotation(cheek, side * spin))

        # Rivets along the helmet plates.
        for start, direction in (((0, -0.05, 0.08), (side, 0, 0)), ((0, 0.12, 0.02), (side, 0, 0)),
                                 ((side * 0.14, -0.12, 0), (0, 0, 1)), ((side * 0.14, 0.12, 0), (0, 0, 1)),
                                 ((side * 0.3, -0.05, 0.0), (side, -1, 0.6)), ((side * 0.12, 0, 0.05), (0, 1, 0))):
            point, _ = on_head(*start, direction)
            m.gem("head", "iron", 0.016, point, 1)


def build_ears(m):
    for side, suffix in ((+1, "L"), (-1, "R")):
        lower = f"ear_{suffix}1"
        upper = f"ear_{suffix}2"
        base = ear_base(side)
        lower_rot = ear_lower_rot(side)

        # Big joint disc with a bolt where the ear meets the helmet.
        m.cylinder("head", "iron", 0.085, 0.07, base, axis=(1, 0, 0), bevel=0.018, segments=12)
        m.cylinder("head", "steel", 0.035, 0.08, base + Vector((side * 0.003, 0, 0)), axis=(1, 0, 0), segments=6)

        # Lower segment: a narrow mustard strut with a dark inner rail.
        m.box(lower, "mustard", (0.11, 0.08, EAR_LOWER_LENGTH), base, lower_rot, bevel=0.02,
              offset=(0, 0, EAR_LOWER_LENGTH * 0.5))
        m.box(lower, "iron", (0.035, 0.08, EAR_LOWER_LENGTH - 0.06), base, lower_rot,
              offset=(-side * 0.035, 0, EAR_LOWER_LENGTH * 0.5))

        # Upper segment: a big angular plate, sand faces, mustard rim, rocket bay open at the tip.
        hinge = ear_hinge(side)
        upper_rot = ear_upper_rot(side)
        w, d, h = EAR_PLATE
        m.cylinder(upper, "iron", 0.055, 0.11, hinge, axis=upper_rot @ Vector((1, 0, 0)), bevel=0.012, segments=10)
        m.box(upper, "sand", (w, d, h), hinge, upper_rot, bevel=0.06, offset=(0, 0, h * 0.5 + 0.02), taper=0.3)
        rim = upper_rot @ rotation((SIDE, side * -8.0))
        m.box(upper, "mustard", (0.055, d + 0.006, h * 0.9), hinge, rim, bevel=0.018,
              offset=(side * (w * 0.5 - 0.06), 0, h * 0.47))
        m.box(upper, "mustard", (0.05, d + 0.006, h * 0.55), hinge, upper_rot, bevel=0.018,
              offset=(-side * (w * 0.5 - 0.04), 0, h * 0.3))
        for dz in (0.12, 0.3):
            m.gem(upper, "iron", 0.014, hinge + upper_rot @ Vector((side * (w * 0.5 - 0.06), -d * 0.55, dz)), 1)

        # Rocket bay near the tip, two rockets with red noses poking out.
        bay_z = h * 0.72
        m.box(upper, "ink", (0.17, 0.035, 0.2), hinge, upper_rot, bevel=0.01, offset=(0, -d * 0.45, bay_z))
        tip_axis = upper_rot @ Vector((0, 0, 1))
        for dx in (-0.038, 0.038):
            body = hinge + upper_rot @ Vector((dx, -d * 0.6, bay_z))
            nose = hinge + upper_rot @ Vector((dx, -d * 0.6, bay_z + 0.1))
            m.cylinder(upper, "steel", 0.03, 0.13, body, axis=tip_axis, segments=6)
            m.cylinder(upper, "iron", 0.033, 0.02, body + tip_axis * 0.045, axis=tip_axis, segments=6)
            m.cone(upper, "rocket", 0.031, 0.075, nose, axis=tip_axis, segments=6)


def build_gun(m):
    gx, gy, gz = GUN_X, GUN_Y, GUN_Z
    half = GUN_LENGTH * 0.5
    m.box("gun", "mustard", (0.16, GUN_LENGTH, 0.17), (gx, gy, gz), bevel=0.025)
    m.box("gun", "iron", (0.1, GUN_LENGTH - 0.08, 0.025), (gx, gy, gz + 0.095), bevel=0.006)
    m.box("gun", "iron", (0.19, 0.12, 0.19), (gx, gy - half - 0.05, gz), bevel=0.02)
    m.box("gun", "ink", (0.09, 0.02, 0.09), (gx, gy - half - 0.115, gz))
    m.box("gun", "iron", (0.14, 0.06, 0.16), (gx, gy + half + 0.01, gz), bevel=0.015)
    # Vent slats on both sides.
    for side in (+1, -1):
        for dz in (-0.04, -0.005, 0.03):
            m.box("gun", "ink", (0.012, 0.16, 0.014), (gx + side * 0.081, gy - 0.07, gz + dz))

    # Grip frame with a window full of nails, mustard foot.
    grip = Vector((gx, gy + 0.12, gz - 0.21))
    grip_rot = rotation((PITCH, -6.0))
    m.box("gun", "iron", (0.12, 0.16, 0.3), grip, grip_rot, bevel=0.015)
    m.box("gun", "mustard", (0.135, 0.18, 0.045), grip + grip_rot @ Vector((0, 0, -0.165)), grip_rot, bevel=0.012)
    for side in (+1, -1):
        m.box("gun", "ink", (0.012, 0.1, 0.22), grip, grip_rot, offset=(side * 0.056, 0, 0))
        for i in range(5):
            nail = grip + grip_rot @ Vector((side * 0.064, 0.0, -0.085 + i * 0.042))
            m.cylinder("gun", "steel", 0.012, 0.08, nail, axis=(0, -1, 0), segments=5)
            m.cone("gun", "steel", 0.012, 0.02, nail + Vector((0, -0.05, 0)), axis=(0, -1, 0), segments=5)


def build_arms(m):
    # Blocky arms: sand upper arm, mustard cuff, chunky fist. Left hand on the gun body, right hand on the grip.
    hands = {+1: Vector((0.1, GUN_Y - 0.02, GUN_Z + 0.01)), -1: Vector((GUN_X - 0.005, GUN_Y + 0.12, GUN_Z - 0.13))}
    elbows = {+1: Vector((0.31, -0.17, 0.55)), -1: Vector((-0.29, -0.14, 0.5))}
    for side in (+1, -1):
        shoulder = Vector((side * SHOULDER.x, SHOULDER.y, SHOULDER.z))
        hand = hands[side]
        elbow = elbows[side]
        m.box_between("gun", "sand", shoulder, elbow, 0.1, 0.1, bevel=0.025)
        m.gem("gun", "iron", 0.05, elbow, 1)
        m.box_between("gun", "mustard", elbow, hand, 0.115, 0.115, bevel=0.025)
        m.box("gun", "sand", (0.13, 0.14, 0.12), hand, bevel=0.03)
        for dz in (-0.035, 0.0, 0.035):
            m.box("gun", "sand", (0.03, 0.05, 0.028), hand + Vector((-side * 0.065, -0.03, dz)), bevel=0.008)


def build_key(m):
    # Big brass wind-up key: collar, stem and a flat figure-eight bow facing sideways.
    back = 0.21
    m.cylinder("key", "brass_dark", 0.07, 0.05, (0, back, KEY_Z), axis=(0, 1, 0), segments=10, bevel=0.012)
    m.cylinder("key", "brass", 0.038, 0.22, (0, back + 0.13, KEY_Z), axis=(0, 1, 0), segments=8)
    bow_y = back + 0.33
    m.box("key", "brass", (0.06, 0.09, 0.1), (0, bow_y - 0.05, KEY_Z), bevel=0.015)
    for dz in (0.115, -0.115):
        m.ring("key", "brass", 0.13, 0.055, 0.055, (0, bow_y, KEY_Z + dz), axis=(1, 0, 0), segments=14)


def build_legs(m):
    for side, suffix in ((+1, "L"), (-1, "R")):
        x = side * LEG_X
        m.spring(f"spring_{suffix}", "iron", (x, 0, HIP_Z), (x, 0, FOOT_Z), 0.06, 0.02, 3.5)
        foot = f"foot_{suffix}"
        m.cylinder(foot, "iron", 0.055, 0.1, (x, 0, FOOT_Z), axis=(1, 0, 0), bevel=0.012, segments=10)
        # Big paw: chamfered heel block, mustard strap, three chunky toes.
        m.box(foot, "sand", (0.2, 0.24, 0.11), (x, 0.0, 0.065), bevel=0.035, taper=0.15)
        m.box(foot, "mustard", (0.21, 0.07, 0.04), (x, -0.04, 0.125), bevel=0.012)
        for i, dx in enumerate((-0.068, 0.0, 0.068)):
            spread = (i - 1) * 9.0
            m.box(foot, "sand", (0.065, 0.14, 0.085), (x + dx, -0.17, 0.045), rotation((YAW, -spread)),
                  bevel=0.022, taper=0.2)


# --------------------------------------------------------------------------------------------------------------
# Clips
# --------------------------------------------------------------------------------------------------------------

UPPER = ["spine", "head", "eyes", "gun", "muzzle", "ear_L1", "ear_L2", "ear_R1", "ear_R2"]


def ears(c, frame, lower_pitch, upper_pitch, flop=0.0):
    for side, suffix in ((+1, "L"), (-1, "R")):
        c.pose(frame, f"ear_{suffix}1", rot=[(PITCH, lower_pitch)])
        c.pose(frame, f"ear_{suffix}2", rot=[(PITCH, upper_pitch), ((0, side, 0), flop)])


def spin_key(c, length, turn):
    # 180° looks the same as 0° (two loops); keyed every frame so the spin stays even.
    for f in range(length + 1):
        c.pose(f, "key", rot=[((0, 1, 0), turn * f / length)])


def clip_idle(c):
    length = 48
    c.begin("Idle", length)
    for f in range(0, length + 1, 4):
        p = 2.0 * math.pi * f / 24.0
        c.pose(f, "hips", move=(0, 0, -0.012 - 0.012 * math.cos(p)))
        c.pose(f, "spine", rot=[(PITCH, 1.5 * (0.5 - 0.5 * math.cos(p)))])
        c.pose(f, "head", rot=[(PITCH, -1.5 * (0.5 - 0.5 * math.cos(p))), ((0, 1, 0), 3.0 * math.sin(p * 0.5))])
        c.pose(f, "tail", rot=[(PITCH, 6.0 * math.sin(p))])
        ears(c, f, -3.0 * math.sin(p - 0.6), -6.0 * math.sin(p - 1.2), 5.0 * math.sin(p - 1.5))
    # A blink once per loop.
    for f, squash in ((30, 1.0), (32, 0.1), (33, 0.1), (35, 1.0)):
        c.pose(f, "eyes", scale=(1.0, squash, 1.0))
    spin_key(c, length, 180.0)
    c.finish()


def clip_run(c):
    length = 16
    c.begin("Run", length)
    for f in range(0, length + 1, 2):
        p = 2.0 * math.pi * f / length
        c.pose(f, "hips", move=(0, 0, 0.05 * abs(math.sin(p)) - 0.025), rot=[(YAW, 4.0 * math.sin(p))])
        c.pose(f, "spine", rot=[(PITCH, 8.0 + 2.0 * math.sin(2 * p))])
        c.pose(f, "head", rot=[(PITCH, -4.0 + 2.5 * math.sin(2 * p - 0.5))])
        c.pose(f, "gun", rot=[(PITCH, 2.0 * math.sin(2 * p))])
        c.pose(f, "tail", rot=[(PITCH, 12.0 * math.sin(2 * p))])
        ears(c, f, -14.0 - 6.0 * math.sin(2 * p - 1.0), -10.0 - 12.0 * math.sin(2 * p - 2.0),
             8.0 * math.sin(2 * p - 1.5))
        for suffix, phase in (("L", 0.0), ("R", math.pi)):
            q = p + phase
            stride = 0.12 * math.cos(q)
            lift = 0.07 * max(0.0, -math.sin(q))
            c.pose(f, f"foot_{suffix}", move=(0, -stride, lift), rot=[(PITCH, -15.0 * max(0.0, -math.sin(q)))])
    spin_key(c, length, 180.0)
    c.finish()


def clip_shoot(c):
    length = 8
    c.begin("Shoot", length)
    c.pose(1, "gun", move=(0, 0.06, 0.01), rot=[(PITCH, -8.0)])
    c.pose(3, "gun", move=(0, 0.025, 0.0), rot=[(PITCH, -3.0)])
    c.pose(1, "spine", rot=[(PITCH, -2.0)])
    ears(c, 2, -2.0, -6.0)
    c.rest(length, UPPER)
    c.finish()


def clip_ear_rockets(c):
    length = 24
    c.begin("EarRockets", length)
    # Ears swing forward so the bays point ahead; the bent left ear straightens.
    for f, lower, upper, flop in ((5, 70.0, 10.0, -55.0), (8, 55.0, 0.0, -45.0), (10, 70.0, 10.0, -55.0),
                                  (16, 70.0, 10.0, -55.0)):
        c.pose(f, "ear_L1", rot=[(PITCH, lower)])
        c.pose(f, "ear_R1", rot=[(PITCH, lower)])
        c.pose(f, "ear_L2", rot=[(PITCH, upper), ((0, 1, 0), flop)])
        c.pose(f, "ear_R2", rot=[(PITCH, upper)])
    c.pose(5, "head", rot=[(PITCH, -5.0)])
    c.pose(8, "spine", rot=[(PITCH, -4.0)])
    c.pose(8, "eyes", scale=(1.0, 0.6, 1.0))
    c.pose(12, "eyes")
    c.pose(16, "head", rot=[(PITCH, -5.0)])
    c.rest(length, UPPER)
    c.finish()


def charge_pose(c, frame, jitter):
    c.pose(frame, "gun", move=(0, 0.05, 0.06), rot=[(PITCH, -12.0 + jitter)])
    c.pose(frame, "spine", rot=[(PITCH, -8.0), ((0, 1, 0), jitter * 0.6)])
    c.pose(frame, "head", rot=[(PITCH, 6.0)])
    c.pose(frame, "eyes", scale=(1.0, 0.7, 1.0))
    c.pose(frame, "hips", move=(0, 0, -0.035))
    ears(c, frame, -25.0, -15.0)


def clip_mega_nail_charge(c):
    length = 12
    c.begin("MegaNailCharge", length)
    for f in range(0, length + 1, 2):
        # Trembling gun; the loop starts and ends calm.
        jitter = 0.0 if f in (0, length) else (1.5 if (f // 2) % 2 else -1.5)
        charge_pose(c, f, jitter)
    c.finish()


def clip_mega_nail_fire(c):
    length = 20
    c.begin("MegaNailFire", length)
    charge_pose(c, 0, 0.0)
    c.pose(2, "gun", move=(0, 0.18, 0.09), rot=[(PITCH, -30.0)])
    c.pose(2, "spine", rot=[(PITCH, -16.0)])
    c.pose(2, "hips", move=(0, 0.1, -0.03))
    c.pose(2, "head", rot=[(PITCH, -8.0)])
    c.pose(2, "eyes", scale=(1.0, 0.15, 1.0))
    ears(c, 2, -40.0, -30.0)
    c.pose(8, "gun", move=(0, 0.07, 0.03), rot=[(PITCH, -10.0)])
    c.pose(8, "spine", rot=[(PITCH, -6.0)])
    c.pose(8, "hips", move=(0, 0.04, -0.01))
    c.pose(8, "eyes", scale=(1.0, 1.0, 1.0))
    c.rest(length, UPPER + ["hips"])
    c.finish()


def clip_hit(c):
    length = 10
    c.begin("Hit", length)
    c.pose(2, "hips", move=(0, 0, -0.03), scale=(1.1, 0.84, 1.1))
    c.pose(2, "spine", rot=[(PITCH, -10.0)])
    c.pose(2, "eyes", scale=(1.0, 0.15, 1.0))
    ears(c, 2, -20.0, -15.0)
    c.pose(5, "hips", scale=(0.96, 1.06, 0.96))
    c.pose(5, "spine", rot=[(PITCH, 3.0)])
    c.pose(5, "eyes", scale=(1.0, 1.0, 1.0))
    ears(c, 5, 6.0, 8.0)
    c.rest(length, UPPER + ["hips"])
    c.finish()


def clip_death(c):
    length = 30
    c.begin("Death", length)
    # Tips over to its right side (the standing ear lies flat), bounces once, eyes close, the key stops.
    lie = HEAD_HALF_WIDTH
    for f, angle, lift in ((6, -25.0, 0.05), (12, -95.0, lie + 0.03), (16, -86.0, lie + 0.01), (20, -90.0, lie),
                           (length, -90.0, lie)):
        c.pose(f, "root", move=(0, 0, lift), rot=[((0, 1, 0), angle)])
    ears(c, 12, 25.0, 30.0, -20.0)
    ears(c, 18, 10.0, 15.0, -10.0)
    ears(c, length, 12.0, 18.0, -12.0)
    c.pose(10, "eyes")
    c.pose(14, "eyes", scale=(1.0, 0.1, 1.0))
    c.pose(length, "eyes", scale=(1.0, 0.1, 1.0))
    c.pose(12, "foot_L", rot=[(PITCH, -30.0)])
    c.pose(length, "foot_L", rot=[(PITCH, -20.0)])
    c.pose(10, "gun", rot=[(PITCH, 15.0)])
    c.pose(length, "gun", rot=[(PITCH, 10.0)])
    c.finish()


def clip_wound(c):
    length = 8
    c.begin("Wound", length)
    spin_key(c, length, 180.0)
    c.finish()


# --------------------------------------------------------------------------------------------------------------
# Main
# --------------------------------------------------------------------------------------------------------------

def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.fps = FPS
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0
    collection = bpy.data.collections.new("Rivet")
    scene.collection.children.link(collection)

    image = PALETTE.create_image(PALETTE_PATH)
    materials = toykit.toy_materials(image, 3.0)

    model = ToyModel("Rivet", PALETTE, materials, collection)
    build_body(model)
    build_head(model)
    build_ears(model)
    build_gun(model)
    build_arms(model)
    build_key(model)
    build_legs(model)
    mesh = model.join()

    armature = toykit.build_armature("RivetRig", bone_list(), collection)
    toykit.bind(mesh, armature)
    for suffix in ("L", "R"):
        toykit.stretch_to(armature, f"spring_{suffix}", f"foot_{suffix}")

    clips = toykit.Clips(armature, FPS)
    clip_idle(clips)
    clip_run(clips)
    clip_shoot(clips)
    clip_ear_rockets(clips)
    clip_mega_nail_charge(clips)
    clip_mega_nail_fire(clips)
    clip_hit(clips)
    clip_death(clips)
    clip_wound(clips)

    triangles = sum(len(p.vertices) - 2 for p in mesh.data.polygons)
    print(f"RIVET: {len(mesh.data.vertices)} vertices, {triangles} triangles, {len(armature.data.bones)} bones, "
          f"{len(bpy.data.actions)} clips, height {mesh.dimensions.z:.3f} m")

    os.makedirs(SOURCE_DIR, exist_ok=True)
    toykit.export_fbx(os.path.join(RIVET_DIR, "Rivet.fbx"), armature, mesh)

    camera = toykit.setup_preview(scene, (0.13, 0.13, 0.15))
    target = (0.0, 0.0, 0.95)
    actions = bpy.data.actions
    shots = [
        ("Preview_Reference", (-3.3, -3.1, 1.5), target, None, 0),
        ("Preview_Front34", (2.5, -3.7, 1.9), target, None, 0),
        ("Preview_Front", (0.0, -4.4, 1.2), target, None, 0),
        ("Preview_Side", (-4.5, -0.3, 1.2), target, None, 0),
        ("Preview_Back", (1.7, 4.1, 1.9), target, None, 0),
        ("Preview_Game", (0.0, -3.8, 5.6), (0.0, 0.0, 0.7), None, 0),
        ("Preview_Blink", (0.0, -4.4, 1.2), target, "Idle", 32),
        ("Preview_Run", (2.5, -3.7, 1.9), target, "Run", 4),
        ("Preview_EarRockets", (2.5, -3.7, 1.9), target, "EarRockets", 10),
        ("Preview_MegaNailFire", (3.1, -3.1, 1.9), target, "MegaNailFire", 2),
        ("Preview_Death", (-0.7, -5.6, 2.8), (-0.7, 0.0, 0.4), "Death", 30),
    ]
    for name, location, look_at, action, frame in shots:
        toykit.render_preview(scene, camera, os.path.join(SOURCE_DIR, name + ".png"), location, look_at, armature,
                              actions.get(action) if action else None, frame)

    armature.animation_data.action = actions.get("Idle")
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(SOURCE_DIR, "Rivet.blend"))
    print("RIVET: done")


main()
