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
(clothes as their own weave under a tint the game gives), the men's clothes cut to 1912
(tailor.py: a collarless shirt, waistcoats, starched collars and ties, cuffs, a bowler),
and the moves the animation library does not have (moves()).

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

# The sim's body: BrawlRules.body_height, the crown of the bare head. Every figure is made to
# it, whatever its build: the game stands a figure a little shorter where its look says so.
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
    # Two more of the pack's heads of hair a man of 1912 wore (each CC0, its .mhclo says so):
    # a crop short at the back and sides, and a side parting slicked down flat.
    "HairCrop": ("Hair", "hair/short01/short01.mhclo"),
    "HairSlick": ("Hair", "hair/short04/short04.mhclo"),
    "Suit": ("Clothes", "clothes/male_elegantsuit01/male_elegantsuit01.mhclo"),
    "Hand": ("Clothes", "clothes/male_casualsuit01/male_casualsuit01.mhclo"),
    "Jacket": ("Clothes", "clothes/male_casualsuit05/male_casualsuit05.mhclo"),
    "Boots": ("Clothes", "clothes/shoes03/shoes03.mhclo"),
    "Shoes": ("Clothes", "clothes/shoes04/shoes04.mhclo"),
}
SKIN = "skins/middleage_caucasian_male/middleage_caucasian_male.mhmat"

# The three outfits, each with what is on its feet: the body keeps only what none of them hides.
OUTFITS = (("Suit", "Shoes"), ("Hand", "Boots"), ("Jacket", "Boots"))

# A woman: what is put on her, the pack's elegant suit giving its blouse (its pencil skirt is
# taken off for a long one made here) over a man's boots, her hair pulled back and put up.
WORN_WOMAN = {
    "Eyes": ("Eyes", "eyes/low-poly/low-poly.mhclo"),
    "Brows": ("Eyebrows", "eyebrows/eyebrow001/eyebrow001.mhclo"),
    "Lashes": ("Eyelashes", "eyelashes/eyelashes01/eyelashes01.mhclo"),
    "Hair": ("Hair", "hair/ponytail01/ponytail01.mhclo"),
    "Blouse": ("Clothes", "clothes/female_elegantsuit01/female_elegantsuit01.mhclo"),
    "Boots": ("Clothes", "clothes/shoes03/shoes03.mhclo"),
}

# The faces a seat's figure may take, each a blend shape on its body (Faces, FigureLook): the
# sum of some of MakeHuman's own face targets (CC0, MPFB's data/targets), by their paths
# there. Only the jaw, the chin, the nose and the cheeks: nothing that moves the brows, the
# eyes or the scalp, which carry meshes of their own.
FACES = {
    "JawWide": ("chin/chin-width-incr", "chin/chin-bones-incr"),
    "JawNarrow": ("chin/chin-width-decr", "chin/chin-bones-decr"),
    "ChinOut": ("chin/chin-prominent-incr", "chin/chin-height-incr"),
    "NoseLong": ("nose/nose-scale-vert-incr", "nose/nose-hump-incr"),
    "NoseBroad": ("nose/nose-scale-horiz-incr", "nose/nose-flaring-incr"),
    "NoseSmall": ("nose/nose-scale-vert-decr", "nose/nose-point-up"),
    "CheekBones": ("cheek/l-cheek-bones-incr", "cheek/r-cheek-bones-incr"),
    "Gaunt": ("cheek/l-cheek-volume-decr", "cheek/r-cheek-volume-decr"),
    "Jowls": ("cheek/l-cheek-volume-incr", "cheek/r-cheek-volume-incr", "mouth/mouth-laugh-lines-out"),
}

# What each face moves of the base mesh, by its vertex's index there (the "mh" attribute
# keeps it through what the build cuts away), in the world as the human was made; and how
# much bigger that world was made after (body()).
MOVES = {}
GROWN = [1.0]
# The base mesh's lips, by their vertices' indices: what a moustache and a beard are cut round.
LIPS = set()

# Every figure of Assets/Art/Figures, by its folder's name: its build (MakeHuman's macro
# targets over MACRO's), what it wears, and whether the maps of what it wears are its own —
# the person writes those of the men's clothes, skins and hair, which the other men wear too,
# and the woman those of her blouse, skins and hair, which the other women wear. Every one is
# made to HEIGHT; the game stands each a little shorter as its look has it.
WOMAN_SKIN = "skins/middleage_caucasian_female/middleage_caucasian_female.mhmat"

FIGURES = {
    "person": dict(macro={}, worn=WORN, skin=SKIN, outfits=OUTFITS, own=True),
    # A heavy man of fifty, broad in the middle.
    "stout": dict(macro=dict(age=0.75, weight=1.0, muscle=0.35, proportions=0.35), worn=WORN, skin=SKIN, outfits=OUTFITS, own=False),
    # A thin youth, narrow in the shoulder.
    "slight": dict(macro=dict(age=0.42, weight=0.15, muscle=0.35, proportions=0.6), worn=WORN, skin=SKIN, outfits=OUTFITS, own=False),
    # A broad working man, a stoker or a docker: heavy in the shoulder and arm, not the belly.
    "broad": dict(macro=dict(age=0.5, weight=0.7, muscle=0.95, proportions=0.45), worn=WORN, skin=SKIN, outfits=OUTFITS, own=False),
    # A woman in her thirties.
    "woman": dict(
        macro=dict(gender=0.0, age=0.52, muscle=0.45, weight=0.48),
        worn=WORN_WOMAN, skin=WOMAN_SKIN, outfits=(("Blouse", "Boots"),), own=True, woman=True,
    ),
    # A fuller woman past fifty.
    "fuller": dict(
        macro=dict(gender=0.0, age=0.75, muscle=0.35, weight=1.0, proportions=0.35),
        worn=WORN_WOMAN, skin=WOMAN_SKIN, outfits=(("Blouse", "Boots"),), own=False, woman=True,
    ),
    # A slender young woman.
    "slender": dict(
        macro=dict(gender=0.0, age=0.38, muscle=0.4, weight=0.1, proportions=0.65),
        worn=WORN_WOMAN, skin=WOMAN_SKIN, outfits=(("Blouse", "Boots"),), own=False, woman=True,
    ),
}


def repo():
    return globals().get("REPO") or os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))


def folder(figure=None):
    return os.path.join(repo(), "Assets", "Art", "Figures", figure or FIGURE)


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


def body(figure="person"):
    """The MakeHuman body of a figure of FIGURES, rigged, dressed in everything it wears, in a T-pose at HEIGHT."""
    from bl_ext.user_default.mpfb.services.humanservice import HumanService
    from bl_ext.user_default.mpfb.services.locationservice import LocationService
    from bl_ext.user_default.mpfb.services.rigservice import RigService

    told = FIGURES[figure]
    pack = LocationService.get_user_data()
    macro = dict(MACRO)
    macro.update(told["macro"])
    macro["race"] = dict(RACE)
    base = HumanService.create_human(
        mask_helpers=True, detailed_helpers=True, extra_vertex_groups=True, feet_on_ground=True, scale=0.1, macro_detail_dict=macro
    )
    base.name = "Body"
    faces_of(base)
    rig = HumanService.add_builtin_rig(base, "game_engine", import_weights=True)
    rig.name = "Rig"
    rig.data.name = "Rig"
    HumanService.set_character_skin(os.path.join(pack, *told["skin"].split("/")), base, skin_type="MAKESKIN", material_instances=False)
    for name, (kind, path) in told["worn"].items():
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
    hides = [{index["Delete." + name] for name in outfit if "Delete." + name in index} for outfit in told["outfits"]]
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
    GROWN[0] = scale
    bpy.ops.object.select_all(action="DESELECT")
    rig.scale = (scale, scale, scale)
    rig.select_set(True)
    for obj in rig.children:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return rig


def faces_of(base):
    """Marks each vertex of the base mesh with its index, and reads what each of FACES moves
    of it, at full weight, before any of the build's own cutting and baking."""
    from bl_ext.user_default.mpfb.services.locationservice import LocationService
    from bl_ext.user_default.mpfb.services.targetservice import TargetService

    count = len(base.data.vertices)
    marks = base.data.attributes.new("mh", "INT", "POINT")
    marks.data.foreach_set("value", list(range(1, count + 1)))
    turn = base.matrix_world.to_3x3()
    targets = LocationService.get_mpfb_data("targets")
    lips = base.vertex_groups["lips"].index
    LIPS.clear()
    LIPS.update(vert.index for vert in base.data.vertices if any(group.group == lips and group.weight > 0.5 for group in vert.groups))
    MOVES.clear()
    for face, paths in FACES.items():
        moved = {}
        for path in paths:
            key = TargetService.load_target(base, os.path.join(targets, *path.split("/")) + ".target.gz", weight=1.0, name="face_" + face)
            rest = key.relative_key
            for index in range(count):
                delta = key.data[index].co - rest.data[index].co
                if delta.length_squared > 1e-12:
                    moved[index] = moved.get(index, Vector()) + turn @ delta
            base.shape_key_remove(key)
        MOVES[face] = moved
        print("faces:", face, len(moved), "vertices")


def faced(rig):
    """Gives each mesh made of the base mesh — the body, and what is cut from its face — a
    blend shape for each of FACES, from its vertices' marks."""
    for obj in rig.children:
        if obj.type != "MESH" or "mh" not in obj.data.attributes:
            continue
        if obj.name.endswith("_LOD1"):
            obj.data.attributes.remove(obj.data.attributes["mh"])
            continue
        marks = [0] * len(obj.data.vertices)
        obj.data.attributes["mh"].data.foreach_get("value", marks)
        if not any(marks):
            continue
        back = obj.matrix_world.inverted().to_3x3()
        if obj.data.shape_keys is None:
            obj.shape_key_add(name="Basis", from_mix=False)
        for face, moved in MOVES.items():
            key = obj.shape_key_add(name=face, from_mix=False)
            for index, mark in enumerate(marks):
                delta = moved.get(mark - 1) if mark else None
                if delta is not None:
                    key.data[index].co = key.data[index].co + back @ (delta * GROWN[0])
        obj.data.attributes.remove(obj.data.attributes["mh"])


def sibling(name):
    """One of the files beside this one, read afresh."""
    import importlib.util

    spec = importlib.util.spec_from_file_location("figures_" + name, os.path.join(repo(), "tools", "figures", name + ".py"))
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def dress(rig, figure="person"):
    """The clothes sorted into their parts and their textures written, the head's meshes
    joined into the body, and what is made here made: for a man the cap and the braces, for
    a woman her long skirt, her hair put up and her hat."""
    from bl_ext.user_default.mpfb.services.locationservice import LocationService

    tex = sibling("textures")
    made = sibling("dress")
    pack = LocationService.get_user_data()
    own = folder(figure)
    person = folder("person")
    if FIGURES[figure].get("woman"):
        mine = FIGURES[figure]["own"]
        hers = own if mine else folder("woman")
        print("dress: Blouse", made.clothes(tex, hers, "Blouse", write=mine))
        print("dress: Boots", made.clothes(tex, person, "Boots", write=False))
        made.head(
            tex, own, pack, shared=person, skins_of=made.SKINS_WOMAN if mine else {}, hair_set="HairUp", legs_from=0.0,
            hair_from=None if mine else hers,
        )
        made.stockings()
        made.hair_up(rig)
        made.skirt(tex, rig, "Blouse")
        made.hat(tex, rig)
        made.capped(made.HAT_CENTRE, made.HAT_SLOPE)
    else:
        mine = FIGURES[figure]["own"]
        for name in ("Suit", "Hand", "Jacket", "Boots", "Shoes"):
            print("dress:", name, made.clothes(tex, own if mine else person, name, write=mine))
        made.head(tex, own, pack, shared=None if mine else person, skins_of=None if mine else {})
        made.capped()
        made.more_hair(tex, own if mine else person, write=mine)
        made.balding()
        print("dress: whiskers", made.whiskers(tex, LIPS))
        for name in made.MORE_HAIR + ("HairBald",):
            made.capped(source=name)
        made.cap(tex, rig)
        # The cut of 1912 (tailor.py): every man buttoned to the throat, whatever his class.
        cut = sibling("tailor")
        print("tailor: Hand", cut.collarless(tex, rig))
        made.braces(tex, rig, over=(bpy.data.objects["HandFront"], bpy.data.objects["HandBand"]))
        print("tailor: HandWaistcoat", len(cut.waistcoat(tex, rig).data.polygons))
        for coated in ("Suit", "Jacket"):
            print("tailor:", coated, cut.coated(tex, rig, coated))
        print("tailor: JacketCuffs", len(cut.cuffs(tex, rig).data.polygons))
        print("tailor: Bowler", len(cut.bowler(tex, rig, made.CAP_CENTRE + Vector((0.0, 0.0, -0.008)), -0.05).data.polygons))
    print("dress: far", made.far(rig))
    faced(rig)
    for image in list(bpy.data.images):
        if image.users == 0:
            bpy.data.images.remove(image)


def build(figure="person"):
    """Makes a figure of FIGURES from nothing; only the person carries the moves keyed here,
    which the game plays on every figure through its humanoid."""
    global FIGURE
    FIGURE = figure
    clear()
    rig = body(figure)
    dress(rig, figure)
    if figure == "person":
        print("moves:", " ".join(sibling("moves").moves(rig)))
    return rig
