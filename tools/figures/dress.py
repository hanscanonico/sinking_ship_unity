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
    "Boots": dict(parts=("Leather",), rule=lambda low, high, colour: "Leather", tinted={"Leather": 0.8}, kept={}, smooth=0.45, relief=5.0),
    "Shoes": dict(parts=("Leather",), rule=lambda low, high, colour: "Leather", tinted={"Leather": 0.8}, kept={}, smooth=0.5, relief=0.0),
}

# What the stand-in materials show a part in, in Blender: one of the looks the game gives.
SHOWN = {
    "Suit.Coat": (0.07, 0.07, 0.08), "Suit.Trousers": (0.07, 0.07, 0.08), "Suit.Shirt": (1.6, 1.6, 1.6),
    "Hand.Shirt": (0.45, 0.14, 0.10), "Hand.Trousers": (0.10, 0.09, 0.08),
    "Jacket.Coat": (0.10, 0.16, 0.30), "Jacket.Trousers": (0.16, 0.13, 0.10), "Jacket.Shirt": (1.45, 1.38, 1.2),
    "Boots.Leather": (0.03, 0.025, 0.02), "Shoes.Leather": (0.10, 0.05, 0.025),
}

SKINS = {
    "skin_young": "skins/young_caucasian_male/young_lightskinned_male_diffuse.png",
    "skin_middle": "skins/middleage_caucasian_male/middleage_lightskinned_male_diffuse.png",
    "skin_old": "skins/old_caucasian_male/old_lightskinned_male_diffuse.png",
}


def clothes(tex, folder, name):
    """Sorts one set's faces into its parts and writes its base, normal and mask maps."""
    obj = bpy.data.objects[name]
    table = CLOTHES[name]
    parts = table["parts"]
    diffuse = tex.read(tex.source_image(obj, "diffuse"))
    part_of = tex.sorted_faces(obj, diffuse, table["rule"])
    colours = tex.shrink(diffuse, SIZE)
    size = colours.shape[0]
    ids = tex.raster(obj, part_of, parts, size)
    lower = name.lower()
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


def head(tex, folder, pack):
    """The skins, the eyes, the hair and the brows' maps, and the head's meshes joined into the body."""
    body = bpy.data.objects["Body"]
    eyes = bpy.data.objects["Eyes"]
    hair = bpy.data.objects["Hair"]
    brows = bpy.data.objects["Brows"]
    lashes = bpy.data.objects["Lashes"]

    skins = {}
    for name, path in SKINS.items():
        skins[name] = tex.write(folder, tex.shrink(tex.load(os.path.join(pack, *path.split("/"))), SIZE)[:, :, :3], name + "_base", jpeg=True)
    eye = tex.write(folder, tex.shrink(tex.read(tex.source_image(eyes, "eye")), 256)[:, :, :3], "eyes_base")

    # Hair and brows take the game's tint: their own shading about the grey, their alpha kept.
    strands = tex.shrink(tex.read(tex.source_image(hair, "diffuse")), 1024)
    shown = strands[:, :, 3] > 0.5
    mean = float(tex.luminance(strands)[shown].mean())
    grey = tex.encoded(tex.GREY * (tex.luminance(strands) / mean) ** 0.8)
    head_of_hair = tex.write(folder, np.dstack((grey, grey, grey, strands[:, :, 3])), "hair_base", alpha=True)

    # Brows and lashes share one map, side by side: the brows as the hair is, the lashes dark.
    brow = tex.shrink(tex.read(tex.source_image(brows, "eyebrow")), 512)
    lash = tex.shrink(tex.read(tex.source_image(lashes, "eyelashes")), 512)
    shown = brow[:, :, 3] > 0.3
    mean = float(tex.luminance(brow)[shown].mean()) if shown.any() else 0.1
    grey = tex.encoded(tex.GREY * np.clip(tex.luminance(brow) / mean, 0.0, 2.0))
    left = np.dstack((grey, grey, grey, brow[:, :, 3]))
    right = np.dstack((lash[:, :, 0] * 0.3, lash[:, :, 1] * 0.3, lash[:, :, 2] * 0.3, lash[:, :, 3]))
    both = tex.write(folder, np.hstack((left, right)), "brows_base", alpha=True)
    for obj, shift in ((brows, 0.0), (lashes, 0.5)):
        for corner in obj.data.uv_layers.active.data:
            corner.uv.x = corner.uv.x * 0.5 + shift

    # Nothing of the legs shows between a trouser's hem and a shoe.
    mesh = bmesh.new()
    mesh.from_mesh(body.data)
    bmesh.ops.delete(mesh, geom=[vert for vert in mesh.verts if vert.co.z < 0.6], context="VERTS")
    mesh.to_mesh(body.data)
    mesh.free()

    looks = (
        (body, tex.material("Skin", skins["skin_middle"], None, (1.0, 1.0, 1.0), 0.55)),
        (eyes, tex.material("Eyes", eye, None, (1.0, 1.0, 1.0), 0.15)),
        (brows, tex.material("Brows", both, None, (0.12, 0.08, 0.05), 0.7, clip=True)),
        (lashes, bpy.data.materials["Brows"]),
        (hair, tex.material("Hair", head_of_hair, None, (0.12, 0.08, 0.05), 0.6, clip=True)),
    )
    for obj, look in looks:
        obj.data.materials.clear()
        obj.data.materials.append(look)
        obj.data.uv_layers.active.name = "UVMap"
    join(body, (eyes, brows, lashes))

    # Under a cap the hair is only what shows below its band: the same hair, cut along it.
    capped = hair.copy()
    capped.data = hair.data.copy()
    capped.name = "HairCapped"
    capped.data.name = "HairCapped"
    bpy.context.scene.collection.objects.link(capped)
    mesh = bmesh.new()
    mesh.from_mesh(capped.data)
    over = [vert for vert in mesh.verts if vert.co.z > CAP_CENTRE.z + 0.006 + CAP_SLOPE * (vert.co.y - CAP_CENTRE.y)]
    bmesh.ops.delete(mesh, geom=over, context="VERTS")
    mesh.to_mesh(capped.data)
    mesh.free()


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


def braces(tex, rig):
    """A pair of braces over the hand's shirt: two straps up his front, over his shoulders
    and down his back, where they come together. Each lies on the shirt it is cast onto,
    and moves with it — every corner takes the weights of the shirt's nearest."""
    shirt = bpy.data.objects["Hand"]
    graph = bpy.context.evaluated_depsgraph_get()
    tree = BVHTree.FromObject(shirt, graph)
    near = KDTree(len(shirt.data.vertices))
    for vert in shirt.data.vertices:
        near.insert(vert.co, vert.index)
    near.balance()

    waist, chest = 1.045, 1.30
    width, lift = 0.034, 0.005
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


# What a figure seen from further off is drawn as: each mesh again at this share of its
# faces, named NAME_LOD1 — its weights, its unwrap and its material slots kept.
FAR = {"Body": 0.30, "Hair": 0.45, "HairCapped": 0.45, "Suit": 0.33, "Hand": 0.30, "Jacket": 0.60, "Boots": 0.40, "Shoes": 0.45}


def far(rig):
    """The meshes of FAR again, thinned, for a figure a few metres off."""
    counts = {}
    for name, share in FAR.items():
        near = bpy.data.objects[name]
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
