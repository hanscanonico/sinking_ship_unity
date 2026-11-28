"""What tools/figures/person.py reads and writes of textures: run inside Blender, never on its own.

The pack's own maps in, HDRP's out, into Assets/Art/Figures/person/Textures: NAME_base
(colour), NAME_normal (tangent space, OpenGL, Y up), NAME_mask (R metallic, G occlusion,
B detail mask, A smoothness). Pixels are rows bottom-up of RGBA as stored: sRGB-encoded
for colour.
"""

import math
import os

import bpy
import numpy as np

# A tinted part's weave is written about this linear grey, so the game's tint is the
# colour it wants over this: Assets/Game/FigureLooks.cs.
GREY = 0.5


def read(image):
    width, height = image.size
    out = np.empty(width * height * 4, dtype=np.float32)
    image.pixels.foreach_get(out)
    return out.reshape(height, width, 4)


def load(path):
    return read(bpy.data.images.load(path, check_existing=True))


def shrink(pixels, size):
    while pixels.shape[0] > size:
        pixels = (pixels[0::2, 0::2] + pixels[1::2, 0::2] + pixels[0::2, 1::2] + pixels[1::2, 1::2]) * 0.25
    return pixels


def write(folder, pixels, name, alpha=False, jpeg=False):
    """Writes Textures/NAME.png (or .jpg) and gives back the image, for the stand-in materials."""
    height, width = pixels.shape[:2]
    full = np.ones((height, width, 4), dtype=np.float32)
    full[:, :, : pixels.shape[2]] = pixels
    old = bpy.data.images.get(name)
    if old is not None:
        bpy.data.images.remove(old)
    image = bpy.data.images.new(name, width, height, alpha=alpha)
    image.pixels.foreach_set(np.clip(full, 0.0, 1.0).ravel())
    os.makedirs(os.path.join(folder, "Textures"), exist_ok=True)
    image.filepath_raw = os.path.join(folder, "Textures", name + (".jpg" if jpeg else ".png"))
    image.file_format = "JPEG" if jpeg else "PNG"
    if jpeg:
        image.save(quality=92)
    else:
        image.save()
    return image


def linear(stored):
    return np.where(stored <= 0.04045, stored / 12.92, ((stored + 0.055) / 1.055) ** 2.4)


def encoded(lin):
    lin = np.clip(lin, 0.0, 1.0)
    return np.where(lin <= 0.0031308, lin * 12.92, 1.055 * lin ** (1.0 / 2.4) - 0.055)


def luminance(pixels):
    lin = linear(pixels[:, :, :3])
    return lin[:, :, 0] * 0.2126 + lin[:, :, 1] * 0.7152 + lin[:, :, 2] * 0.0722


def blurred(field, times):
    for _ in range(times):
        field = (field + np.roll(field, 1, 0) + np.roll(field, -1, 0) + np.roll(field, 1, 1) + np.roll(field, -1, 1)) * 0.2
    return field


def smoothed(field, where, step=4, times=40):
    """A field's mean about each corner over the corners where says, softened far enough
    that what is left is the slow shading of a cloth with its pattern — a stripe, a
    check — gone: worked at a step'th of the size, and only where says counted."""
    rows, cols = field.shape
    shape = (rows // step, step, cols // step, step)
    weight = where.astype(np.float32)
    total = blurred((field * weight).reshape(shape).sum(axis=(1, 3)), times)
    count = blurred(weight.reshape(shape).sum(axis=(1, 3)), times)
    mean = total / np.maximum(count, 1e-6)
    return blurred(np.kron(mean, np.ones((step, step), dtype=np.float32)), step)


def relief(height, strength):
    """A normal map of a height field: a cloth's folds from its shading, where the pack has no map."""
    slope_x = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * strength
    slope_y = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * strength
    length = np.sqrt(slope_x * slope_x + slope_y * slope_y + 1.0)
    return np.stack((-slope_x / length * 0.5 + 0.5, -slope_y / length * 0.5 + 0.5, 1.0 / length * 0.5 + 0.5), axis=2)


def mask(occlusion, smoothness, size):
    """HDRP's mask map: no metal, the pack's occlusion (or none), no detail, one smoothness."""
    out = np.zeros((size, size, 4), dtype=np.float32)
    out[:, :, 1] = 1.0 if occlusion is None else shrink(occlusion, size)[:, :, 0]
    out[:, :, 3] = smoothness
    return out


def source_image(obj, which):
    for material in obj.data.materials:
        for node in material.node_tree.nodes:
            if node.type == "TEX_IMAGE" and node.image is not None and which in node.image.name:
                return node.image
    return None


def uv_islands(mesh):
    """Each face's island on the unwrap: faces that share a corner at the same place on it."""
    layer = mesh.uv_layers.active.data
    parent = list(range(len(mesh.polygons)))

    def find(at):
        while parent[at] != at:
            parent[at] = parent[parent[at]]
            at = parent[at]
        return at

    seen = {}
    for polygon in mesh.polygons:
        for loop in polygon.loop_indices:
            uv = layer[loop].uv
            key = (mesh.loops[loop].vertex_index, round(uv.x, 5), round(uv.y, 5))
            if key in seen:
                a, b = find(seen[key]), find(polygon.index)
                if a != b:
                    parent[a] = b
            else:
                seen[key] = polygon.index
    return [find(polygon.index) for polygon in mesh.polygons]


def sorted_faces(obj, colours, rule):
    """Each face's part, by its island on the unwrap: rule(lowest, highest, mean colour) names it."""
    mesh = obj.data
    layer = mesh.uv_layers.active.data
    height, width = colours.shape[:2]
    island = uv_islands(mesh)
    stats = {}
    for polygon in mesh.polygons:
        u = sum(layer[loop].uv.x for loop in polygon.loop_indices) / polygon.loop_total
        v = sum(layer[loop].uv.y for loop in polygon.loop_indices) / polygon.loop_total
        colour = colours[min(height - 1, int((v % 1.0) * height)), min(width - 1, int((u % 1.0) * width)), :3]
        entry = stats.setdefault(island[polygon.index], [1e9, -1e9, np.zeros(3), 0])
        entry[0] = min(entry[0], polygon.center.z)
        entry[1] = max(entry[1], polygon.center.z)
        entry[2] = entry[2] + colour
        entry[3] += 1
    named = {key: rule(low, high, total / count) for key, (low, high, total, count) in stats.items()}
    return [named[island[polygon.index]] for polygon in mesh.polygons]


def raster(obj, part_of, parts, size):
    """Which part each texel of the unwrap belongs to (-1: none), grown a few texels past each seam."""
    mesh = obj.data
    mesh.calc_loop_triangles()
    layer = mesh.uv_layers.active.data
    ids = np.full((size, size), -1, dtype=np.int16)
    for triangle in mesh.loop_triangles:
        part = parts.index(part_of[triangle.polygon_index])
        corners = np.array([layer[loop].uv[:] for loop in triangle.loops], dtype=np.float64) * size
        x0 = max(int(math.floor(corners[:, 0].min())) - 1, 0)
        x1 = min(int(math.ceil(corners[:, 0].max())) + 1, size - 1)
        y0 = max(int(math.floor(corners[:, 1].min())) - 1, 0)
        y1 = min(int(math.ceil(corners[:, 1].max())) + 1, size - 1)
        if x1 < x0 or y1 < y0:
            continue
        xs, ys = np.meshgrid(np.arange(x0, x1 + 1) + 0.5, np.arange(y0, y1 + 1) + 0.5)
        (ax, ay), (bx, by), (cx, cy) = corners
        area = (bx - ax) * (cy - ay) - (cx - ax) * (by - ay)
        if abs(area) < 1e-9:
            continue
        w0 = ((bx - xs) * (cy - ys) - (cx - xs) * (by - ys)) / area
        w1 = ((cx - xs) * (ay - ys) - (ax - xs) * (cy - ys)) / area
        w2 = 1.0 - w0 - w1
        inside = (w0 >= -0.02) & (w1 >= -0.02) & (w2 >= -0.02)
        block = ids[y0 : y1 + 1, x0 : x1 + 1]
        block[inside] = part
    for _ in range(6):
        for shift, axis in ((1, 0), (-1, 0), (1, 1), (-1, 1)):
            moved = np.roll(ids, shift, axis)
            ids = np.where(ids < 0, moved, ids)
    return ids


def woven(pixels, ids, parts, tinted, kept, plain=()):
    """The base colour of a set of clothes: a tinted part as its own shading about GREY —
    its contrast eased by the power the table gives, and for a plain part only its slow
    shading, its printed pattern gone —, a kept part as it was, eased toward grey by the
    share the table gives."""
    light = luminance(pixels)
    out = np.empty(pixels.shape[:2] + (3,), dtype=np.float32)
    out[:, :, :] = float(encoded(np.array(GREY)))
    for index, part in enumerate(parts):
        where = ids == index
        if not where.any():
            continue
        if part in tinted:
            shade = smoothed(light, where) if part in plain else light
            mean = max(float(shade[where].mean()), 1e-4)
            out[where] = encoded(GREY * (shade[where] / mean) ** tinted[part])[:, None]
        else:
            colour = pixels[:, :, :3][where]
            grey = encoded(light[where])[:, None]
            out[where] = grey + (colour - grey) * kept[part]
    return out


def material(name, base=None, normal=None, tint=(1.0, 1.0, 1.0), roughness=0.8, clip=False):
    """A stand-in for the game's material of that name, to judge the figure by in Blender."""
    made = bpy.data.materials.get(name)
    if made is not None:
        bpy.data.materials.remove(made)
    made = bpy.data.materials.new(name)
    made.use_nodes = True
    tree = made.node_tree
    shader = next(node for node in tree.nodes if node.type == "BSDF_PRINCIPLED")
    shader.inputs["Roughness"].default_value = roughness
    shader.inputs["Base Color"].default_value = (*tint, 1.0)
    if base is not None:
        picture = tree.nodes.new("ShaderNodeTexImage")
        picture.image = base
        mix = tree.nodes.new("ShaderNodeMix")
        mix.data_type = "RGBA"
        mix.blend_type = "MULTIPLY"
        mix.inputs[0].default_value = 1.0
        tree.links.new(picture.outputs["Color"], mix.inputs[6])
        mix.inputs[7].default_value = (*tint, 1.0)
        tree.links.new(mix.outputs[2], shader.inputs["Base Color"])
        if clip:
            tree.links.new(picture.outputs["Alpha"], shader.inputs["Alpha"])
            made.blend_method = "HASHED"
    if normal is not None:
        picture = tree.nodes.new("ShaderNodeTexImage")
        picture.image = normal
        normal.colorspace_settings.name = "Non-Color"
        bump = tree.nodes.new("ShaderNodeNormalMap")
        tree.links.new(picture.outputs["Color"], bump.inputs["Color"])
        tree.links.new(bump.outputs["Normal"], shader.inputs["Normal"])
    return made
