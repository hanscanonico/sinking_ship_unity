"""Builds the person every seat is drawn as: run inside Blender (4.5), never on its own.

    REPO = r"C:/…/sinking_ship_unity"; exec(open(REPO + "/tools/figures/person.py").read()); build()

It needs MPFB (MakeHuman Plugin For Blender, 2.0.18, extensions.blender.org) enabled and
MakeHuman's system assets (makehuman_system_assets_cc0.zip) unpacked into MPFB's user data
folder: tools/fetch_figures.py fetches both and says where they go. Everything it takes
from them is CC0 (Assets/Art/SOURCES.md): the base mesh shaped by MakeHuman's targets, the
game-engine rig and its weights, three skins, the eyes, eyebrows, eyelashes and a head of
hair, three sets of clothes and two pairs of shoes. What is made here: the body brought to
a T-pose at the sim's height and cut down to what shows, the clothes sorted into the parts
a seat's colours go on, a flat cap and a pair of braces, every texture packed for HDRP
(clothes as their own weave under a tint the game gives), and the moves the animation
library does not have (moves()).

build() makes the file from nothing; tools/export_figure.py writes the .fbx the game reads.
"""

import json
import math
import os

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

FIGURE = "person"

# The sim's body: BrawlRules.body_height, the crown of the bare head.
HEIGHT = 1.70

# MakeHuman's macro targets: a man in his thirties of middling build.
MACRO = dict(gender=1.0, age=0.56, muscle=0.55, weight=0.5, height=0.5, proportions=0.5, cupsize=0.5, firmness=0.5)
RACE = dict(asian=0.0, caucasian=1.0, african=0.0)

# What is put on him, by the name its object takes here: (kind, the asset's path in the pack).
WORN = {
    "Eyes": ("Eyes", "eyes/low-poly/low-poly.mhclo"),
    "Brows": ("Eyebrows", "eyebrows/eyebrow001/eyebrow001.mhclo"),
    "Lashes": ("Eyelashes", "eyelashes/eyelashes01/eyelashes01.mhclo"),
    "Hair": ("Hair", "hair/short02/short02.mhclo"),
    "Suit": ("Clothes", "clothes/male_elegantsuit01/male_elegantsuit01.mhclo"),
    "Hand": ("Clothes", "clothes/male_casualsuit01/male_casualsuit01.mhclo"),
    "Jacket": ("Clothes", "clothes/male_casualsuit05/male_casualsuit05.mhclo"),
    "Boots": ("Clothes", "clothes/shoes03/shoes03.mhclo"),
    "Shoes": ("Clothes", "clothes/shoes04/shoes04.mhclo"),
}
SKIN = "skins/middleage_caucasian_male/middleage_caucasian_male.mhmat"

# The three outfits, each with what is on its feet: the body keeps only what none of them hides.
OUTFITS = (("Suit", "Shoes"), ("Hand", "Boots"), ("Jacket", "Boots"))


def repo():
    return globals().get("REPO") or os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))


def folder():
    return os.path.join(repo(), "Assets", "Art", "Figures", FIGURE)


def clear():
    """An empty file without unloading the add-ons (never read_factory_settings)."""
    if bpy.context.object and bpy.context.object.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")
    for obj in list(bpy.data.objects):
        bpy.data.objects.remove(obj, do_unlink=True)
    for block in (bpy.data.meshes, bpy.data.materials, bpy.data.armatures, bpy.data.actions, bpy.data.images):
        for item in list(block):
            block.remove(item)


def only(obj):
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj


def body():
    """The MakeHuman body, rigged, dressed in everything of WORN, in a T-pose at HEIGHT."""
    from bl_ext.user_default.mpfb.services.humanservice import HumanService
    from bl_ext.user_default.mpfb.services.locationservice import LocationService
    from bl_ext.user_default.mpfb.services.rigservice import RigService

    pack = LocationService.get_user_data()
    macro = dict(MACRO)
    macro["race"] = dict(RACE)
    base = HumanService.create_human(
        mask_helpers=True, detailed_helpers=True, extra_vertex_groups=True, feet_on_ground=True, scale=0.1, macro_detail_dict=macro
    )
    base.name = "Body"
    rig = HumanService.add_builtin_rig(base, "game_engine", import_weights=True)
    rig.name = "Rig"
    rig.data.name = "Rig"
    HumanService.set_character_skin(os.path.join(pack, *SKIN.split("/")), base, skin_type="MAKESKIN", material_instances=False)
    for name, (kind, path) in WORN.items():
        worn = HumanService.add_mhclo_asset(
            os.path.join(pack, *path.split("/")), base, asset_type=kind, subdiv_levels=0, material_type="MAKESKIN"
        )
        worn.name = name
        worn.data.name = name
        group = base.vertex_groups.get("Delete." + os.path.basename(path)[: -len(".mhclo")])
        if group is not None:
            group.name = "Delete." + name

    # Unity's humanoid reads the rest pose as its T-pose: MPFB's own T-pose for this rig,
    # made the rest pose with every mesh carried along (and the body's targets baked).
    with open(os.path.join(LocationService.get_mpfb_data("poses"), "game_engine_fk", "t-pose.json")) as file:
        pose = json.load(file)
    only(rig)
    bpy.ops.object.mode_set(mode="POSE")
    RigService.set_pose_from_dict(rig, pose, from_rest_pose=True)
    bpy.ops.object.mode_set(mode="OBJECT")
    RigService.apply_pose_as_rest_pose(rig)

    # The body is cut down to what shows: no helper geometry, and nothing every outfit hides.
    for modifier in list(base.modifiers):
        if modifier.type == "MASK":
            base.modifiers.remove(modifier)
    index = {group.name: group.index for group in base.vertex_groups}
    helpers = {index["HelperGeometry"], index["JointCubes"]}
    hides = [{index["Delete." + name] for name in outfit if "Delete." + name in index} for outfit in OUTFITS]
    mesh = bmesh.new()
    mesh.from_mesh(base.data)
    layer = mesh.verts.layers.deform.verify()
    gone = []
    for vert in mesh.verts:
        groups = {group for group, weight in vert[layer].items() if weight > 0.0}
        if groups & helpers or all(groups & hidden for hidden in hides):
            gone.append(vert)
    bmesh.ops.delete(mesh, geom=gone, context="VERTS")
    mesh.to_mesh(base.data)
    mesh.free()
    bones = {bone.name for bone in rig.data.bones}
    for obj in rig.children:
        for group in list(obj.vertex_groups):
            if group.name not in bones:
                obj.vertex_groups.remove(group)

    # The sim's height, to the crown of the bare head.
    crown = max((base.matrix_world @ vert.co).z for vert in base.data.vertices)
    scale = HEIGHT / crown
    bpy.ops.object.select_all(action="DESELECT")
    rig.scale = (scale, scale, scale)
    rig.select_set(True)
    for obj in rig.children:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return rig


def sibling(name):
    """One of the files beside this one, read afresh."""
    import importlib.util

    spec = importlib.util.spec_from_file_location("figures_" + name, os.path.join(repo(), "tools", "figures", name + ".py"))
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def dress(rig):
    """The clothes sorted into their parts and their textures written, the head's meshes
    joined into the body, and the cap and the braces made."""
    from bl_ext.user_default.mpfb.services.locationservice import LocationService

    tex = sibling("textures")
    made = sibling("dress")
    for name in made.CLOTHES:
        print("dress:", name, made.clothes(tex, folder(), name))
    made.head(tex, folder(), LocationService.get_user_data())
    made.cap(tex, rig)
    made.braces(tex, rig)
    print("dress: far", made.far(rig))
    for image in list(bpy.data.images):
        if image.users == 0:
            bpy.data.images.remove(image)


def build():
    clear()
    rig = body()
    dress(rig)
    print("moves:", " ".join(sibling("moves").moves(rig)))
    return rig
