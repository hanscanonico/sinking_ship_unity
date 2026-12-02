"""Sorts what the person wears into the parts the game colours, packs their textures and
makes what MakeHuman's pack has not: run by tools/figures/person.py inside Blender.

A set of clothes of the pack is one mesh under one texture. Here its faces are sorted, by
their islands on the unwrap, into parts — a coat, a pair of trousers, a shirt —, each a
material slot named SET.PART, and its texture is written again: a part the game tints
(Assets/Game/FigureLooks.cs) as its own shading about a grey, a part it leaves alone as it
was. The flat cap and the braces are modelled here, on the head and over the shirt.
"""

import math
import os

import bmesh
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree

SIZE = 2048

# Where the cap's band sits: its middle over the head, and how much lower it lies at the
# back of the head than over the brow (metres down a metre back).
CAP_CENTRE = Vector((0.0, -0.058, 1.645))
CAP_SLOPE = -0.17


def light(colour):
    return float(colour[0] * 0.2126 + colour[1] * 0.7152 + colour[2] * 0.0722)


def legs(low, high):
    return high < 1.12 and low < 0.6


def suit_rule(low, high, colour):
    if light(colour) > 0.35:
        return "Shirt"
    return "Trousers" if legs(low, high) else "Coat"


def hand_rule(low, high, colour):
    return "Trousers" if legs(low, high) else "Shirt"


def blouse_rule(low, high, colour):
    # The pack's set is a striped blouse over a grey-green pencil skirt.
    return "Skirt" if colour[1] > colour[0] else "Bodice"


def jacket_rule(low, high, colour):
    if colour[0] > colour[1] * 1.15:
        return "Shirt"
    return "Trousers" if legs(low, high) else "Coat"


# A set of clothes: its parts in the order of its material slots, the rule that names an
# island's part, the parts the game tints (and the power that eases their contrast), the
# parts kept in their own colours (and how much of their colour is kept), the tinted parts
# whose printed pattern is taken out (a striped shirt of today made a plain one), how smooth the
# cloth is, and how strong the relief worked out of its shading where the pack has no
# normal map.
CLOTHES = {
    "Suit": dict(parts=("Coat", "Trousers", "Shirt"), rule=suit_rule, tinted={"Coat": 0.75, "Trousers": 0.75}, kept={"Shirt": 1.0}, smooth=0.22, relief=6.0),
    "Hand": dict(parts=("Shirt", "Trousers"), rule=hand_rule, tinted={"Shirt": 0.8, "Trousers": 0.45}, kept={}, smooth=0.15, relief=0.0),
    "Jacket": dict(parts=("Coat", "Trousers", "Shirt"), rule=jacket_rule, tinted={"Coat": 0.8, "Trousers": 0.45, "Shirt": 0.6}, kept={}, plain=("Shirt",), smooth=0.15, relief=0.0),
    # A woman's blouse, its stripes taken out; its pencil skirt is taken off and a long one made (skirt()).
    "Blouse": dict(parts=("Bodice", "Skirt"), rule=blouse_rule, tinted={"Bodice": 0.6, "Skirt": 0.6}, kept={}, plain=("Bodice", "Skirt"), smooth=0.2, relief=0.0),
    "Boots": dict(parts=("Leather",), rule=lambda low, high, colour: "Leather", tinted={"Leather": 0.8}, kept={}, smooth=0.45, relief=5.0),
    "Shoes": dict(parts=("Leather",), rule=lambda low, high, colour: "Leather", tinted={"Leather": 0.8}, kept={}, smooth=0.5, relief=0.0),
}

# What the stand-in materials show a part in, in Blender: one of the looks the game gives.
SHOWN = {
    "Suit.Coat": (0.07, 0.07, 0.08), "Suit.Trousers": (0.07, 0.07, 0.08), "Suit.Shirt": (1.6, 1.6, 1.6),
    "Hand.Shirt": (0.45, 0.14, 0.10), "Hand.Trousers": (0.10, 0.09, 0.08),
    "Jacket.Coat": (0.10, 0.16, 0.30), "Jacket.Trousers": (0.16, 0.13, 0.10), "Jacket.Shirt": (1.45, 1.38, 1.2),
    "Boots.Leather": (0.03, 0.025, 0.02), "Shoes.Leather": (0.10, 0.05, 0.025),
    "Blouse.Bodice": (0.55, 0.20, 0.16), "Blouse.Skirt": (0.12, 0.12, 0.12),
}

SKINS = {
    "skin_young": "skins/young_caucasian_male/young_lightskinned_male_diffuse.png",
    "skin_middle": "skins/middleage_caucasian_male/middleage_lightskinned_male_diffuse.png",
    "skin_old": "skins/old_caucasian_male/old_lightskinned_male_diffuse.png",
}

# A woman's, in the same order: the base mesh's unwrap is one for every body.
SKINS_WOMAN = {
    "skin_woman_young": "skins/young_caucasian_female/young_lightskinned_female_diffuse.png",
    "skin_woman_middle": "skins/middleage_caucasian_female/middleage_lightskinned_female_diffuse.png",
    "skin_woman_old": "skins/old_caucasian_female/old_lightskinned_female_diffuse.png",
}


def written(folder, name):
    """A map an earlier figure wrote, for the stand-in materials of one that wears the same."""
    for extension in (".jpg", ".png"):
        path = os.path.join(folder, "Textures", name + extension)
        if os.path.exists(path):
            return bpy.data.images.load(path, check_existing=True)
    return None


def clothes(tex, folder, name, write=True):
    """Sorts one set's faces into its parts and writes its base, normal and mask maps into
    folder — or, for a figure that wears a set another figure's file already wrote the maps
    of, reads them from there: the set's unwrap is the pack's, whoever wears it."""
    obj = bpy.data.objects[name]
    table = CLOTHES[name]
    parts = table["parts"]
    diffuse = tex.read(tex.source_image(obj, "diffuse"))
    part_of = tex.sorted_faces(obj, diffuse, table["rule"])
    lower = name.lower()
    if not write:
        base = written(folder, lower + "_base")
        normal = written(folder, lower + "_normal")
    else:
        colours = tex.shrink(diffuse, SIZE)
        size = colours.shape[0]
        ids = tex.raster(obj, part_of, parts, size)
        base = tex.write(folder, tex.woven(colours, ids, parts, table["tinted"], table["kept"], table.get("plain", ())), lower + "_base", jpeg=True)
        bumps = tex.source_image(obj, "normal")
        if bumps is not None:
            normal = tex.write(folder, tex.shrink(tex.read(bumps), size)[:, :, :3], lower + "_normal")
        elif table["relief"] > 0.0:
            normal = tex.write(folder, tex.relief(tex.blurred(tex.luminance(colours) ** 0.5, 2), table["relief"]), lower + "_normal")
        else:
            normal = None
        shade = tex.source_image(obj, "_ao")
        tex.write(folder, tex.mask(None if shade is None else tex.read(shade), table["smooth"], size), lower + "_mask", alpha=True)

    obj.data.materials.clear()
    for part in parts:
        slot = name + "." + part
        obj.data.materials.append(tex.material(slot, base, normal, SHOWN[slot], 1.0 - table["smooth"]))
    for polygon in obj.data.polygons:
        polygon.material_index = parts.index(part_of[polygon.index])
    return {part: part_of.count(part) for part in parts}


def head(tex, folder, pack, shared=None, skins_of=None, hair_set="Hair", legs_from=0.6, hair_from=None):
    """The skins, the eyes, the hair and the brows' maps, and the head's meshes joined into
    the body. A figure whose skins or hair are the person's own reads their maps from the
    person's folder, shared, and writes only what is its own: skins_of, its skins by name,
    and the hair of its own set (hair_set, its slot's name) when that is not the person's,
    unless another figure's folder already has it (hair_from).
    Nothing of the body is kept under legs_from, where the clothes always cover it."""
    body = bpy.data.objects["Body"]
    eyes = bpy.data.objects["Eyes"]
    hair = bpy.data.objects["Hair"]
    brows = bpy.data.objects["Brows"]
    lashes = bpy.data.objects["Lashes"]
    shared = shared or folder
    skins_of = SKINS if skins_of is None else skins_of

    skins = {}
    for name, path in skins_of.items():
        skins[name] = tex.write(folder, tex.shrink(tex.load(os.path.join(pack, *path.split("/"))), SIZE)[:, :, :3], name + "_base", jpeg=True)
    if not skins:
        skins = {"skin_middle": written(shared, "skin_middle_base")}
    if shared == folder:
        eye = tex.write(folder, tex.shrink(tex.read(tex.source_image(eyes, "eye")), 256)[:, :, :3], "eyes_base")
    else:
        eye = written(shared, "eyes_base")

    # Hair and brows take the game's tint: their own shading about the grey, their alpha kept.
    hair_name = hair_set.lower() if hair_set == "Hair" else "hair_" + hair_set[len("Hair"):].lower()
    if hair_from is not None:
        head_of_hair = written(hair_from, hair_name + "_base")
    elif shared == folder or hair_set != "Hair":
        strands = tex.shrink(tex.read(tex.source_image(hair, "diffuse")), 1024)
        shown = strands[:, :, 3] > 0.5
        mean = float(tex.luminance(strands)[shown].mean())
        grey = tex.encoded(tex.GREY * (tex.luminance(strands) / mean) ** 0.8)
        head_of_hair = tex.write(folder, np.dstack((grey, grey, grey, strands[:, :, 3])), hair_name + "_base", alpha=True)
    else:
        head_of_hair = written(shared, "hair_base")

    # Brows and lashes share one map, side by side: the brows as the hair is, the lashes dark.
    if shared == folder:
        brow = tex.shrink(tex.read(tex.source_image(brows, "eyebrow")), 512)
        lash = tex.shrink(tex.read(tex.source_image(lashes, "eyelashes")), 512)
        shown = brow[:, :, 3] > 0.3
        mean = float(tex.luminance(brow)[shown].mean()) if shown.any() else 0.1
        grey = tex.encoded(tex.GREY * np.clip(tex.luminance(brow) / mean, 0.0, 2.0))
        left = np.dstack((grey, grey, grey, brow[:, :, 3]))
        right = np.dstack((lash[:, :, 0] * 0.3, lash[:, :, 1] * 0.3, lash[:, :, 2] * 0.3, lash[:, :, 3]))
        both = tex.write(folder, np.hstack((left, right)), "brows_base", alpha=True)
    else:
        both = written(shared, "brows_base")
    for obj, shift in ((brows, 0.0), (lashes, 0.5)):
        for corner in obj.data.uv_layers.active.data:
            corner.uv.x = corner.uv.x * 0.5 + shift

    # Nothing of the legs shows between a trouser's hem and a shoe, nor under a skirt.
    mesh = bmesh.new()
    mesh.from_mesh(body.data)
    bmesh.ops.delete(mesh, geom=[vert for vert in mesh.verts if vert.co.z < legs_from], context="VERTS")
    mesh.to_mesh(body.data)
    mesh.free()

    looks = (
        (body, tex.material("Skin", skins.get("skin_middle") or next(iter(skins.values())), None, (1.0, 1.0, 1.0), 0.55)),
        (eyes, tex.material("Eyes", eye, None, (1.0, 1.0, 1.0), 0.15)),
        (brows, tex.material("Brows", both, None, (0.12, 0.08, 0.05), 0.7, clip=True)),
        (lashes, bpy.data.materials["Brows"]),
        (hair, tex.material(hair_set, head_of_hair, None, (0.12, 0.08, 0.05), 0.6, clip=True)),
    )
    for obj, look in looks:
        obj.data.materials.clear()
        obj.data.materials.append(look)
        obj.data.uv_layers.active.name = "UVMap"
    join(body, (eyes, brows, lashes))


def capped(centre=CAP_CENTRE, slope=CAP_SLOPE, source="Hair"):
    """Under a cap or a hat the hair is only what shows below its band: the same hair, cut along it."""
    hair = bpy.data.objects[source]
    capped = hair.copy()
    capped.data = hair.data.copy()
    capped.name = source + "Capped"
    capped.data.name = source + "Capped"
    bpy.context.scene.collection.objects.link(capped)
    mesh = bmesh.new()
    mesh.from_mesh(capped.data)
    over = [vert for vert in mesh.verts if vert.co.z > centre.z + 0.006 + slope * (vert.co.y - centre.y)]
    bmesh.ops.delete(mesh, geom=over, context="VERTS")
    mesh.to_mesh(capped.data)
    mesh.free()


# A man's other heads of hair (person.py's WORN), each in a material of its own name over a map
# of its own, written as head() writes the person's: its strands' shading about the grey.
MORE_HAIR = ("HairCrop", "HairSlick")


def more_hair(tex, folder, write=True):
    """The maps and materials of MORE_HAIR: written into folder, or read from it."""
    for name in MORE_HAIR:
        hair = bpy.data.objects[name]
        file = "hair_" + name[len("Hair"):].lower() + "_base"
        if write:
            strands = tex.shrink(tex.read(tex.source_image(hair, "diffuse")), 1024)
            shown = strands[:, :, 3] > 0.5
            mean = float(tex.luminance(strands)[shown].mean())
            grey = tex.encoded(tex.GREY * (tex.luminance(strands) / mean) ** 0.8)
            made = tex.write(folder, np.dstack((grey, grey, grey, strands[:, :, 3])), file, alpha=True)
        else:
            made = written(folder, file)
        hair.data.materials.clear()
        hair.data.materials.append(tex.material(name, made, None, (0.12, 0.08, 0.05), 0.6, clip=True))
        hair.data.uv_layers.active.name = "UVMap"


# A moustache, as most men of 1912 wore one: hair cards — narrow strips, each a few hairs
# of his own head's texture, their free ends in its wisps — laid over his upper lip from under
# his nose, combed out and down to either side and drooping past the corners of his mouth,
# two layers deep. Its cards, how far over the lip each is rooted, how far past its top each
# hangs, how far out at the corners it droops, how wide a card is, how far either side of
# the middle it is parted, how much lower its root is at the corners (its top arched) and how
# much narrower a card is there (its ends pointed), and how far off the skin
# its root and its tip stand, in metres; and where on the hair's texture a card is cut from
# (u across, v from the root to the tip): the strands of the sideburn's tip, thinning to wisps.
MOUSTACHE_CARDS = 9
MOUSTACHE_ROOT = 0.011
MOUSTACHE_HANG = 0.003
MOUSTACHE_DROOP = 0.009
MOUSTACHE_WIDE = 0.013
MOUSTACHE_PART = 0.0015
MOUSTACHE_ARCH = 0.65
MOUSTACHE_TAPER = 0.45
MOUSTACHE_OFF = (0.0012, 0.0035)
MOUSTACHE_U = (0.49, 0.52)
MOUSTACHE_CUT = 0.022
MOUSTACHE_V = (0.63, 0.53)


def moustache(tex, rig, folder, lips):
    """Moustache: hair cards over the upper lip (MOUSTACHE_*), on the head's bone, its
    corners marked as the skin under them so the face's blend shapes carry it."""
    body = bpy.data.objects["Body"]
    count = len(body.data.vertices)
    marks = [0] * count
    body.data.attributes["mh"].data.foreach_get("value", marks)
    lip = [vert for vert in body.data.vertices if marks[vert.index] - 1 in lips]
    top = max(vert.co.z for vert in lip)
    half = max(abs(vert.co.x) for vert in lip)
    skin = BVHTree.FromObject(body, bpy.context.evaluated_depsgraph_get())
    near = KDTree(count)
    for vert in body.data.vertices:
        near.insert(vert.co, vert.index)
    near.balance()

    def on(x, z, off):
        hit = skin.ray_cast(Vector((x, -0.5, z)), Vector((0.0, 1.0, 0.0)))
        return hit[0] + hit[1] * off, hit[1]

    mesh = bmesh.new()
    layer = mesh.loops.layers.uv.new("UVMap")
    for depth, short in enumerate((1.0, 0.75)):
        cards = MOUSTACHE_CARDS - depth
        for card in range(cards):
            share = (card + 0.5) / cards * 2.0 - 1.0
            x = share * (half + 0.004)
            out = abs(share)
            rows = []
            for row, along in enumerate((0.0, 0.5, 1.0)):
                # Parted at the middle, combed out from it, and down past the lip toward the corners.
                rx = x * (1.0 + 0.25 * along) + math.copysign(MOUSTACHE_PART, x)
                # Rooted high under the nose and lower toward the corners, so its top arches.
                root = top + MOUSTACHE_ROOT * (1.0 - MOUSTACHE_ARCH * out * out)
                tip = top - MOUSTACHE_HANG * short - MOUSTACHE_DROOP * out * out
                rz = root + (tip - root) * along
                off = MOUSTACHE_OFF[0] + (MOUSTACHE_OFF[1] - MOUSTACHE_OFF[0]) * along + 0.001 * depth
                point, normal = on(rx, rz, off)
                across = Vector((1.0, 0.0, 0.0))
                # Narrow at its root, full over the lip, thinning to its ends.
                # Its roots overlapping, fullest over the lip, thinning to its ends, and narrower toward the corners.
                wide = MOUSTACHE_WIDE * (1.0 - MOUSTACHE_TAPER * out)
                across = (across - normal * across.dot(normal)).normalized() * (wide * (0.85 + 0.6 * along - 0.7 * along * along) * 0.5)
                rows.append([mesh.verts.new(point - across), mesh.verts.new(point + across)])
            u = MOUSTACHE_U[0] + ((card * 7 + depth * 3) % 5) / 4.0 * (MOUSTACHE_U[1] - MOUSTACHE_U[0])
            for row in range(2):
                face = mesh.faces.new((rows[row][0], rows[row + 1][0], rows[row + 1][1], rows[row][1]))
                face.smooth = True
                v = (MOUSTACHE_V[0] + (MOUSTACHE_V[1] - MOUSTACHE_V[0]) * row * 0.5, MOUSTACHE_V[0] + (MOUSTACHE_V[1] - MOUSTACHE_V[0]) * (row + 1) * 0.5)
                for loop, uv in zip(face.loops, ((u, v[0]), (u, v[1]), (u + MOUSTACHE_CUT, v[1]), (u + MOUSTACHE_CUT, v[0]))):
                    loop[layer].uv = uv
    mesh.normal_update()
    data = bpy.data.meshes.new("Moustache")
    mesh.to_mesh(data)
    mesh.free()
    obj = bpy.data.objects.new("Moustache", data)
    bpy.context.scene.collection.objects.link(obj)
    data.materials.append(tex.material("Moustache", bpy.data.images.load(os.path.join(folder, "Textures", "hair_base.png"), check_existing=True), None, (0.12, 0.08, 0.05), 0.7, clip=True))
    # Each corner moved by the face as the skin nearest it is (person.py's faced()).
    mh = data.attributes.new("mh", "INT", "POINT")
    mh.data.foreach_set("value", [marks[near.find(vert.co)[1]] for vert in data.vertices])
    rigged(obj, rig, "head")
    return len(data.polygons)


def join(into, others):
    bpy.ops.object.select_all(action="DESELECT")
    for obj in others:
        obj.select_set(True)
    into.select_set(True)
    bpy.context.view_layer.objects.active = into
    bpy.ops.object.join()


def rigged(obj, rig, bone=None):
    """Hangs a mesh made here under the rig; all of it on one bone when one is named."""
    obj.parent = rig
    modifier = obj.modifiers.new("Armature", "ARMATURE")
    modifier.object = rig
    if bone is not None:
        group = obj.vertex_groups.new(name=bone)
        group.add(list(range(len(obj.data.vertices))), 1.0, "REPLACE")


def cap(tex, rig):
    """A flat cap: a full crown over a narrow band, sewn down onto a short stiff peak, worn
    level over the hair. Laid out in metres on its cloth, so the game's tweed tiles on it."""
    centre = CAP_CENTRE
    slope = CAP_SLOPE
    around = 28
    # height over the band's foot, half width, half length, how far forward its middle is,
    # and how far its front is drawn down: the crown is highest behind and comes down onto the peak
    rings = (
        (0.000, 0.093, 0.114, 0.000, 0.00),
        (0.012, 0.096, 0.117, 0.000, 0.00),
        (0.030, 0.116, 0.140, -0.010, 0.08),
        (0.048, 0.119, 0.146, -0.012, 0.20),
        (0.066, 0.102, 0.126, -0.012, 0.28),
        (0.077, 0.060, 0.076, -0.010, 0.30),
    )
    mesh = bmesh.new()
    layer = mesh.loops.layers.uv.new("UVMap")
    made = []
    for rise, half_x, half_y, forward, drawn in rings:
        ring = []
        for step in range(around):
            angle = 2.0 * math.pi * step / around
            x = math.sin(angle) * half_x
            y = -math.cos(angle) * half_y + forward
            ring.append(mesh.verts.new((centre.x + x, centre.y + y, centre.z + rise + slope * y + drawn * min(y, 0.04))))
        made.append(ring)
    top = mesh.verts.new((centre.x, centre.y - 0.012, centre.z + 0.080 + (slope + 0.34) * -0.012))
    for lower, upper in zip(made, made[1:]):
        for step in range(around):
            after = (step + 1) % around
            mesh.faces.new((lower[step], lower[after], upper[after], upper[step]))
    for step in range(around):
        mesh.faces.new((made[-1][step], made[-1][(step + 1) % around], top))

    # The peak: a crescent out of the band's foot at the front, a few millimetres thick.
    reach = 9
    foot = made[0]
    inner_top, outer_top, inner_under, outer_under = [], [], [], []
    for step in range(-reach // 2 - 2, reach // 2 + 3):
        angle = 2.0 * math.pi * step / around
        share = max(0.0, math.cos(angle * 1.45))
        x_in = math.sin(angle) * (rings[0][1] - 0.004)
        y_in = -math.cos(angle) * (rings[0][2] - 0.004)
        x_out = math.sin(angle) * (rings[0][1] - 0.006)
        y_out = y_in - 0.006 - 0.068 * share
        z_in = centre.z + 0.004 + slope * y_in
        z_out = z_in - 0.012 * share
        inner_top.append(mesh.verts.new((x_in, centre.y + y_in, z_in + 0.004)))
        outer_top.append(mesh.verts.new((x_out, centre.y + y_out, z_out + 0.004)))
        inner_under.append(mesh.verts.new((x_in, centre.y + y_in, z_in)))
        outer_under.append(mesh.verts.new((x_out, centre.y + y_out, z_out)))
    for at in range(len(inner_top) - 1):
        mesh.faces.new((inner_top[at], outer_top[at], outer_top[at + 1], inner_top[at + 1]))
        mesh.faces.new((inner_under[at], inner_under[at + 1], outer_under[at + 1], outer_under[at]))
        mesh.faces.new((outer_top[at], outer_under[at], outer_under[at + 1], outer_top[at + 1]))
    mesh.normal_update()
    bmesh.ops.recalc_face_normals(mesh, faces=mesh.faces)
    for face in mesh.faces:
        flat = abs(face.normal.z) > 0.6
        for loop in face.loops:
            at = loop.vert.co
            if flat:
                loop[layer].uv = (at.x, at.y)
            else:
                loop[layer].uv = (math.atan2(at.x, -(at.y - centre.y)) * 0.12, at.z)
        face.smooth = True
    data = bpy.data.meshes.new("Cap")
    mesh.to_mesh(data)
    mesh.free()
    obj = bpy.data.objects.new("Cap", data)
    bpy.context.scene.collection.objects.link(obj)
    data.materials.append(tex.material("Cap", None, None, (0.09, 0.08, 0.07), 0.9))
    smooth = obj.modifiers.new("Subdivision", "SUBSURF")
    smooth.levels = 1
    rigged(obj, rig, "head")
    obj.modifiers.move(len(obj.modifiers) - 1, 0)
    return obj


def braces(tex, rig, over=()):
    """A pair of braces over the hand's shirt: two straps up his front, over his shoulders
    and down his back, where they come together. Each lies on the shirt it is cast onto —
    and on what is over it (over: the placket closing its neck) —, and moves with it: every
    corner takes the weights of the shirt's nearest."""
    shirt = bpy.data.objects["Hand"]
    graph = bpy.context.evaluated_depsgraph_get()
    tree = BVHTree.FromObject(shirt, graph)
    if over:
        corners, faces = [], []
        for obj in (shirt,) + tuple(over):
            base = len(corners)
            corners.extend(vert.co.copy() for vert in obj.data.vertices)
            faces.extend(tuple(base + index for index in polygon.vertices) for polygon in obj.data.polygons)
        tree = BVHTree.FromPolygons(corners, faces)
    near = KDTree(len(shirt.data.vertices))
    for vert in shirt.data.vertices:
        near.insert(vert.co, vert.index)
    near.balance()

    waist, chest = 1.045, 1.30
    # Over a placket they stand further off, clear of the folds it is laid over.
    width, lift = 0.034, 0.009 if over else 0.005
    mesh = bmesh.new()
    layer = mesh.loops.layers.uv.new("UVMap")
    weights = []
    for side in (-1.0, 1.0):
        path = []
        for step in range(9):
            share = step / 8.0
            z = waist + (chest - waist) * share
            x = side * (0.070 + 0.022 * share)
            path.append(tree.ray_cast(Vector((x, -1.0, z)), Vector((0.0, 1.0, 0.0))))
        for step in range(1, 18):
            angle = math.pi * step / 18.0
            away = Vector((0.0, -math.cos(angle), math.sin(angle)))
            x = side * (0.092 + 0.004 * math.sin(angle))
            pivot = Vector((x, 0.0, chest))
            path.append(tree.ray_cast(pivot + away, -away))
        for step in range(9):
            share = step / 8.0
            z = chest + (waist - chest) * share
            x = side * (0.092 - 0.062 * share)
            path.append(tree.ray_cast(Vector((x, 1.0, z)), Vector((0.0, -1.0, 0.0))))
        points = [(hit[0], hit[1]) for hit in path if hit[0] is not None]
        rows = []
        along = 0.0
        for at, (point, normal) in enumerate(points):
            before = points[max(at - 1, 0)][0]
            after = points[min(at + 1, len(points) - 1)][0]
            across = (after - before).cross(normal).normalized()
            if at > 0:
                along += (point - points[at - 1][0]).length
            left = mesh.verts.new(point + normal * lift - across * width * 0.5)
            right = mesh.verts.new(point + normal * lift + across * width * 0.5)
            weights.append(near.find(point)[1])
            weights.append(near.find(point)[1])
            rows.append((left, right, along, normal))
        for (left, right, start, out), (next_left, next_right, end, _) in zip(rows, rows[1:]):
            corners = [(left, (0.0, start)), (right, (width, start)), (next_right, (width, end)), (next_left, (0.0, end))]
            if (right.co - left.co).cross(next_left.co - left.co).dot(out) < 0.0:
                corners.reverse()
            face = mesh.faces.new([corner for corner, _ in corners])
            face.smooth = True
            for loop, (_, uv) in zip(face.loops, corners):
                loop[layer].uv = uv
    mesh.verts.ensure_lookup_table()
    data = bpy.data.meshes.new("Braces")
    mesh.to_mesh(data)
    mesh.free()
    obj = bpy.data.objects.new("Braces", data)
    bpy.context.scene.collection.objects.link(obj)
    data.materials.append(tex.material("Braces", None, None, (0.05, 0.035, 0.025), 0.7))
    rigged(obj, rig)
    for at, source in enumerate(weights):
        for entry in shirt.data.vertices[source].groups:
            name = shirt.vertex_groups[entry.group].name
            group = obj.vertex_groups.get(name) or obj.vertex_groups.new(name=name)
            group.add([at], entry.weight, "REPLACE")
    return obj


# A woman's hair put up: the pack's ponytail is cut off behind her head where it hangs, and a
# bun is pinned at the back of her crown — its middle, its half width, height and depth.
TAIL_OFF = 0.022
BUN_CENTRE = Vector((0.0, 0.066, 1.655))
BUN_SIZE = Vector((0.052, 0.034, 0.042))


def hair_up(rig):
    """Puts a woman's hair up: the ponytail's tail — whatever of the hair stands further off
    her head than the hair lying on it — cut off, and in its place a bun, wound of the same
    strands — its unwrap laid over the strands on her crown — and carried by her head."""
    hair = bpy.data.objects["Hair"]
    body = bpy.data.objects["Body"]
    scalp = BVHTree.FromObject(body, bpy.context.evaluated_depsgraph_get())
    layer = hair.data.uv_layers.active.data
    tail = set()
    for vert in hair.data.vertices:
        hit = scalp.find_nearest(vert.co)
        if hit[0] is None or hit[3] > TAIL_OFF:
            tail.add(vert.index)
    us, vs = [], []
    for polygon in hair.data.polygons:
        if polygon.center.z > 1.64 and abs(polygon.center.x) < 0.03 and not any(index in tail for index in polygon.vertices):
            for loop in polygon.loop_indices:
                us.append(layer[loop].uv.x)
                vs.append(layer[loop].uv.y)
    box = (min(us), max(us), min(vs), max(vs))
    mesh = bmesh.new()
    mesh.from_mesh(hair.data)
    bmesh.ops.delete(mesh, geom=[vert for vert in mesh.verts if vert.index in tail], context="VERTS")
    mesh.to_mesh(hair.data)
    mesh.free()

    # The bun: a squat ball of strands, each ring of it a turn of the hair wound round.
    around, rows = 20, 9
    mesh = bmesh.new()
    uv = mesh.loops.layers.uv.new("UVMap")
    rings = []
    for row in range(rows + 1):
        pitch = math.pi * (row / rows - 0.5)
        rings.append([])
        for step in range(around + 1):
            angle = 2.0 * math.pi * step / around
            # Its face toward the back of the head; flattened against it.
            out = Vector((math.cos(pitch) * math.sin(angle), math.sin(pitch), math.cos(pitch) * math.cos(angle)))
            rings[-1].append(mesh.verts.new(BUN_CENTRE + Vector((out.x * BUN_SIZE.x, out.y * BUN_SIZE.y, out.z * BUN_SIZE.z))))
    for row in range(rows):
        for step in range(around):
            corners = (rings[row][step], rings[row][step + 1], rings[row + 1][step + 1], rings[row + 1][step])
            face = mesh.faces.new(corners)
            face.smooth = True
            for loop, (column, line) in zip(face.loops, ((step, row), (step + 1, row), (step + 1, row + 1), (step, row + 1))):
                loop[uv].uv = (box[0] + (box[1] - box[0]) * (line / rows), box[2] + (box[3] - box[2]) * (column / around))
    bmesh.ops.remove_doubles(mesh, verts=mesh.verts, dist=1e-5)
    mesh.normal_update()
    bmesh.ops.recalc_face_normals(mesh, faces=mesh.faces)
    data = bpy.data.meshes.new("Bun")
    mesh.to_mesh(data)
    mesh.free()
    bun = bpy.data.objects.new("Bun", data)
    bpy.context.scene.collection.objects.link(bun)
    data.materials.append(hair.data.materials[0])
    rigged(bun, rig, "head")
    bun.modifiers.clear()
    join(hair, (bun,))
    return box


# Her hat: where its band's foot sits — its middle over her hair, how much lower it lies in
# front than behind (metres down a metre forward: her hat is tipped forward over her brow and
# up off the bun behind) — and the brim's reach past the band.
HAT_CENTRE = Vector((0.0, -0.018, 1.655))
HAT_SLOPE = 0.13
HAT_BRIM = 0.085
# How far the woman's own head stands out to the hat's band, against the crown less a few
# millimetres (hat()): the hat is made to her, and let out only for a head that stands further.
HAT_HEAD = 1.054


def hat(tex, rig):
    """A woman's hat of 1912: a wide brim, a little drooped at its edge, round a deep crown
    with a ribbon band — felt, the game's wool on it as tiny as a nap. Laid out in metres on
    its cloth, and carried by her head."""
    centre = HAT_CENTRE
    slope = HAT_SLOPE
    around = 32
    # height over the band's foot, half width, half length: the crown, up from the band
    crown = ((0.000, 0.104, 0.130), (0.030, 0.107, 0.132), (0.062, 0.101, 0.120), (0.082, 0.089, 0.106), (0.094, 0.064, 0.076))
    # Made for the woman's head: a fuller or older one is a little larger, and the hat is let
    # out round it, whatever of her head stands at its band or over it staying inside it.
    body = bpy.data.objects["Body"]
    reach_most = 0.0
    for vert in body.data.vertices:
        at = vert.co
        band = centre.z + slope * (at.y - centre.y)
        if at.z > band - 0.012 and at.z > centre.z - 0.12:
            reach = math.hypot(at.x / (crown[0][1] - 0.006), (at.y - centre.y) / (crown[0][2] - 0.006))
            reach_most = max(reach_most, reach)
    fit = max(1.0, reach_most / HAT_HEAD)
    print("dress: Hat let out", round(fit, 3), "for a head of", round(reach_most, 3))
    mesh = bmesh.new()
    layer = mesh.loops.layers.uv.new("UVMap")
    rings = []

    def ring(rise, half_x, half_y, drop=0.0):
        made = []
        for step in range(around):
            angle = 2.0 * math.pi * step / around
            x = math.sin(angle) * half_x * fit
            y = -math.cos(angle) * half_y * fit
            made.append(mesh.verts.new((centre.x + x, centre.y + y, centre.z + rise + slope * y - drop)))
        return made

    # The brim, from its drooped edge in to the band, then the crown up to its top.
    rings.append(ring(-0.004, crown[0][1] + HAT_BRIM, crown[0][2] + HAT_BRIM, 0.018))
    rings.append(ring(0.002, crown[0][1] + HAT_BRIM * 0.6, crown[0][2] + HAT_BRIM * 0.6))
    for rise, half_x, half_y in crown:
        rings.append(ring(rise, half_x, half_y))
    top = mesh.verts.new((centre.x, centre.y, centre.z + 0.097))
    for lower, upper in zip(rings, rings[1:]):
        for step in range(around):
            after = (step + 1) % around
            mesh.faces.new((lower[step], lower[after], upper[after], upper[step]))
    for step in range(around):
        mesh.faces.new((rings[-1][step], rings[-1][(step + 1) % around], top))
    # Under the brim, back in to the band, so it has a thickness at its edge and an underside.
    under = [ring(-0.010, crown[0][1] + HAT_BRIM, crown[0][2] + HAT_BRIM, 0.018), ring(-0.006, crown[0][1] + 0.004, crown[0][2] + 0.004)]
    for step in range(around):
        after = (step + 1) % around
        mesh.faces.new((rings[0][after], rings[0][step], under[0][step], under[0][after]))
        mesh.faces.new((under[0][after], under[0][step], under[1][step], under[1][after]))
    mesh.normal_update()
    bmesh.ops.recalc_face_normals(mesh, faces=mesh.faces)
    for face in mesh.faces:
        flat = abs(face.normal.z) > 0.6
        for loop in face.loops:
            at = loop.vert.co
            loop[layer].uv = (at.x, at.y) if flat else (math.atan2(at.x, -(at.y - centre.y)) * 0.1, at.z)
        face.smooth = True
    data = bpy.data.meshes.new("Hat")
    mesh.to_mesh(data)
    mesh.free()
    obj = bpy.data.objects.new("Hat", data)
    bpy.context.scene.collection.objects.link(obj)
    data.materials.append(tex.material("Hat", None, None, (0.06, 0.05, 0.05), 0.9))
    # The band: the crown's foot again, a ribbon's width, its own slot.
    data.materials.append(tex.material("Ribbon", None, None, (0.25, 0.08, 0.08), 0.5))
    for polygon in data.polygons:
        z = sum(data.vertices[index].co.z - (centre.z + slope * (data.vertices[index].co.y - centre.y)) for index in polygon.vertices) / len(polygon.vertices)
        if 0.004 < z < 0.030 and abs(polygon.normal.z) < 0.6:
            polygon.material_index = 1
    smooth = obj.modifiers.new("Subdivision", "SUBSURF")
    smooth.levels = 1
    rigged(obj, rig, "head")
    obj.modifiers.move(len(obj.modifiers) - 1, 0)
    return obj


def smoothstep(low, high, value):
    share = min(max((value - low) / (high - low), 0.0), 1.0)
    return share * share * (3.0 - 2.0 * share)


# Under her skirt a woman's shins are kept — a crawl or a stride shows them — in stockings:
# the faces of the body under this height take a slot of their own, which the game darkens.
STOCKINGS_UNDER = 0.62


def stockings():
    """A woman's shins in stockings: the faces of her body under STOCKINGS_UNDER go into a
    slot of their own, Stockings, drawn in a plain dark knit (the game's)."""
    body = bpy.data.objects["Body"]
    body.data.materials.append(bpy.data.materials.get("Stockings") or material_plain("Stockings", (0.05, 0.045, 0.045), 0.7))
    slot = len(body.data.materials) - 1
    count = 0
    for polygon in body.data.polygons:
        if polygon.center.z < STOCKINGS_UNDER:
            polygon.material_index = slot
            count += 1
    return count


def material_plain(name, tint, roughness):
    made = bpy.data.materials.new(name)
    made.use_nodes = True
    shader = next(node for node in made.node_tree.nodes if node.type == "BSDF_PRINCIPLED")
    shader.inputs["Base Color"].default_value = (*tint, 1.0)
    shader.inputs["Roughness"].default_value = roughness
    return made


# A walking skirt of 1912: from the waist to the ankle, narrow, a little flared to the hem —
# the heights of its rings, and how much wider than the pack's pencil skirt it is at the hem.
SKIRT_RINGS = (1.0, 0.97, 0.93, 0.88, 0.82, 0.76, 0.70, 0.64, 0.58, 0.52, 0.46, 0.40, 0.34, 0.28, 0.23, 0.18, 0.13)
SKIRT_FLARE = 0.045
SKIRT_AROUND = 32
# Below the hips it is carried by bones of its own, not the legs (SkirtHang in the game):
# SKIRT_BONES of them round her, each hung from the middle of her hips at the height of
# their joints and reaching to its hem, a bone SKIRT_HEM at its end. The game swings each
# to hang plumb and to clear the knee and the heel that stand out its way, so the skirt
# hangs from her hips as she leans and covers a leg thrown back. Over the hips the pelvis
# carries it, under them the bones, the two shared between SKIRT_TOP over the joints and
# SKIRT_FREE under them; round her each corner shared by the two bones either side of it.
SKIRT_BONES = 8
SKIRT_HEM = "_hem"
SKIRT_TOP = 0.07
SKIRT_FREE = 0.16


def skirt_bone(index):
    """The name of one of the bones a skirt hangs from, round her from her front toward her left."""
    return "skirt_%02d" % index


def skirt(tex, rig, source):
    """A long skirt, made here round the pencil skirt of a set of the pack — cast from its
    shape at the hips, carried down to the ankle and flared, its hem turned in and clear of
    the deck — and taken off that set. It falls from the hips, the legs taking it over only
    from the thighs down, each half with its own leg and a seam down the front and back
    between the two, so a stride swings and parts it and a crawl kneels in it; under the knee
    the shins carry half of it, so it lies along them on all fours but hangs, rather than
    lifts, behind a heel kicked up. Laid out in metres on its cloth, so the game's wool tiles
    on it."""
    worn = bpy.data.objects[source]
    slot = [index for index, material in enumerate(worn.data.materials) if material.name.endswith(".Skirt")][0]
    faces = [polygon for polygon in worn.data.polygons if polygon.material_index == slot]
    tree = BVHTree.FromPolygons([vert.co.copy() for vert in worn.data.vertices], [tuple(polygon.vertices) for polygon in faces])
    ys = [worn.data.vertices[index].co.y for polygon in faces for index in polygon.vertices]
    centre = Vector((0.0, (min(ys) + max(ys)) * 0.5, 0.0))

    def radius(z, angle):
        out = Vector((math.sin(angle), -math.cos(angle), 0.0))
        for probe in (max(z, 0.6), max(z, 0.6) - 0.02, max(z, 0.6) - 0.04, 0.9):
            hit = tree.ray_cast(Vector((centre.x, centre.y, probe)), out)
            if hit[0] is not None:
                break
        # Its waistband stands proud of the blouse tucked in under it, and it hangs a little
        # fuller than the pencil skirt over the thighs, so a knee coming up stays under it.
        reach = hit[3] + 0.006 + 0.014 * smoothstep(0.85, 0.97, z) + 0.012 * smoothstep(0.92, 0.78, z)
        return reach + max(0.6 - z, 0.0) / 0.5 * SKIRT_FLARE

    mesh = bmesh.new()
    layer = mesh.loops.layers.uv.new("UVMap")
    rings = []
    for z in SKIRT_RINGS:
        rings.append([])
        for step in range(SKIRT_AROUND):
            angle = 2.0 * math.pi * step / SKIRT_AROUND
            reach = radius(z, angle)
            rings[-1].append(mesh.verts.new((centre.x + math.sin(angle) * reach, centre.y - math.cos(angle) * reach, z)))
    # The hem turned in: a band inside it, a few centimetres up.
    rings.append([])
    for vert in rings[-2]:
        out = Vector((vert.co.x - centre.x, vert.co.y - centre.y, 0.0))
        rings[-1].append(mesh.verts.new(vert.co - out.normalized() * 0.006 + Vector((0.0, 0.0, 0.03))))
    for upper, lower in zip(rings, rings[1:]):
        for step in range(SKIRT_AROUND):
            after = (step + 1) % SKIRT_AROUND
            face = mesh.faces.new((upper[step], lower[step], lower[after], upper[after]))
            face.smooth = True
    mesh.normal_update()
    for face in mesh.faces:
        first = None
        for loop in face.loops:
            at = loop.vert.co
            angle = math.atan2(at.x - centre.x, -(at.y - centre.y))
            # One face's corners on one side of the seam behind.
            if first is not None and angle - first > math.pi:
                angle -= 2.0 * math.pi
            elif first is not None and first - angle > math.pi:
                angle += 2.0 * math.pi
            first = angle if first is None else first
            loop[layer].uv = (angle * 0.15, at.z)
    data = bpy.data.meshes.new("Skirt")
    mesh.to_mesh(data)
    mesh.free()
    obj = bpy.data.objects.new("Skirt", data)
    bpy.context.scene.collection.objects.link(obj)
    data.materials.append(tex.material("Skirt", None, None, (0.10, 0.09, 0.08), 0.9))
    rigged(obj, rig)

    knee = rig.data.bones["calf_l"].head_local.z
    hips = (rig.data.bones["thigh_l"].head_local.z + rig.data.bones["thigh_r"].head_local.z) * 0.5
    hem = SKIRT_RINGS[-1]
    bpy.ops.object.select_all(action="DESELECT")
    rig.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    pelvis = rig.data.edit_bones["pelvis"]
    origin = Vector((centre.x, centre.y, hips))
    for index in range(SKIRT_BONES):
        angle = 2.0 * math.pi * index / SKIRT_BONES
        out = Vector((math.sin(angle), -math.cos(angle), 0.0))
        end = Vector((centre.x, centre.y, hem)) + out * radius(hem, angle)
        bone = rig.data.edit_bones.new(skirt_bone(index))
        bone.head = origin
        bone.tail = end
        bone.parent = pelvis
        bone.use_deform = True
        tip = rig.data.edit_bones.new(skirt_bone(index) + SKIRT_HEM)
        tip.head = end
        tip.tail = end + (end - origin).normalized() * 0.05
        tip.parent = bone
        tip.use_connect = True
        # Kept by the export, which writes only the bones that deform: it is where the game reads the bone's rest from.
        tip.use_deform = True
    bpy.ops.object.mode_set(mode="OBJECT")

    groups = {name: obj.vertex_groups.new(name=name) for name in ["pelvis"] + [skirt_bone(index) for index in range(SKIRT_BONES)]}
    for vert in obj.data.vertices:
        hung = smoothstep(hips + SKIRT_TOP, hips - SKIRT_FREE, vert.co.z)
        angle = math.atan2(vert.co.x - centre.x, -(vert.co.y - centre.y)) % (2.0 * math.pi)
        between = angle / (2.0 * math.pi) * SKIRT_BONES
        first = int(math.floor(between)) % SKIRT_BONES
        share = between - math.floor(between)
        weights = {"pelvis": 1.0 - hung, skirt_bone(first): hung * (1.0 - share)}
        after = skirt_bone((first + 1) % SKIRT_BONES)
        weights[after] = weights.get(after, 0.0) + hung * share
        for name, weight in weights.items():
            if weight > 1e-4:
                groups[name].add([vert.index], weight, "REPLACE")

    # Her legs under it from the top of the shin to the hips are never seen, and a knee bent
    # on all fours or in a climb would come through it: they go. Her shins stay, for a stride
    # or a crawl to show them.
    body = bpy.data.objects["Body"]
    names = {group.index: group.name for group in body.vertex_groups}
    legs = ("pelvis", "thigh_l", "thigh_r", "thigh_twist_01_l", "thigh_twist_01_r", "calf_l", "calf_r")

    def under(vert):
        weights = [(entry.weight, names[entry.group]) for entry in body.data.vertices[vert.index].groups]
        return knee - 0.18 < vert.co.z < SKIRT_RINGS[1] and bool(weights) and max(weights)[1] in legs

    mesh = bmesh.new()
    mesh.from_mesh(body.data)
    bmesh.ops.delete(mesh, geom=[face for face in mesh.faces if all(under(vert) for vert in face.verts)], context="FACES")
    mesh.to_mesh(body.data)
    mesh.free()

    # The pack's pencil skirt comes off the set it was part of, and the blouse is tucked in under the waistband.
    mesh = bmesh.new()
    mesh.from_mesh(worn.data)
    tucked = SKIRT_RINGS[1] + 0.005
    bmesh.ops.delete(mesh, geom=[face for face in mesh.faces if face.material_index == slot or face.calc_center_median().z < tucked], context="FACES")
    bmesh.ops.delete(mesh, geom=[vert for vert in mesh.verts if not vert.link_faces], context="VERTS")
    mesh.to_mesh(worn.data)
    mesh.free()
    worn.data.materials.pop(index=slot)
    return obj


# What a figure seen from further off is drawn as: each mesh again at this share of its
# faces, named NAME_LOD1 — its weights, its unwrap and its material slots kept.
FAR = {
    "Body": 0.30, "Hair": 0.45, "HairCapped": 0.45, "HairCrop": 0.45, "HairCropCapped": 0.45, "HairSlick": 0.45,
    "HairSlickCapped": 0.45, "Suit": 0.33, "Hand": 0.30, "Jacket": 0.60, "Boots": 0.40, "Shoes": 0.45,
    "Blouse": 0.40, "Skirt": 0.50, "HandWaistcoat": 0.40, "HandVested": 0.30, "SuitWaistcoat": 0.50, "JacketWaistcoat": 0.50,
}


def far(rig):
    """The meshes of FAR again, thinned, for a figure a few metres off."""
    counts = {}
    for name, share in FAR.items():
        near = bpy.data.objects.get(name)
        if near is None:
            continue
        obj = near.copy()
        obj.data = near.data.copy()
        obj.name = name + "_LOD1"
        obj.data.name = name + "_LOD1"
        bpy.context.scene.collection.objects.link(obj)
        thin = obj.modifiers.new("Decimate", "DECIMATE")
        thin.ratio = share
        thin.use_collapse_triangulate = True
        obj.modifiers.move(len(obj.modifiers) - 1, 0)
        bpy.ops.object.select_all(action="DESELECT")
        obj.hide_viewport = False
        obj.hide_set(False)
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.modifier_apply(modifier=thin.name)
        counts[name] = len(obj.data.polygons)
    return counts
