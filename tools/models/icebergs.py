"""The iceberg she strikes and the growlers it sheds, built in the live Blender: exec this file
there (it reads kit.py beside it).

icebergs — the Godot game's three bergs and three growlers (its assets/models/iceberg_tabular,
iceberg_drydock, iceberg_wedge, growler_a, growler_b, growler_c: modelled in Blender for that
game, read here from its .blend files, GODOT_MODELS below), each a part of its own in the
Ice finish. A berg is modelled BERG_HEIGHT = 10 m over the sea and 21 m under it, its spur's
blade the corners furthest toward -Y — the way it faces her —; a growler is 2.4 m across
at most, 0.6 m over the sea and 1.6 m under. The sea is Z = 0 and every pivot sits on it
at the middle. From a worktree, give GODOT_MODELS as an absolute path. The game scales a berg to her, draws its blade out to her gash and drifts it
(IcebergPlanner), so nothing here is to her size. The game lays the ice out in metres again
once it is scaled; the layout here only judges the form by.
"""

import os

import bmesh
import bpy

HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else KIT_DIR
exec(open(os.path.join(HERE, "kit.py"), encoding="utf-8").read())

GODOT_MODELS = os.environ.get(
    "GODOT_MODELS", os.path.join(HERE, "..", "..", "..", "sinking_ship", "assets", "models"))
BERGS = ("tabular", "drydock", "wedge")
GROWLERS = ("a", "b", "c")

# The least angle between two faces of the ice, in degrees, that is drawn as a ledge.
LEDGE = 80.0


def read(name):
    """The mesh of the Godot game's model NAME, as a bmesh in its own frame."""
    path = os.path.join(GODOT_MODELS, name, name + ".blend")
    with bpy.data.libraries.load(path) as (source, into):
        into.meshes = [mesh for mesh in source.meshes if mesh == name]
    data = into.meshes[0]
    bm = bmesh.new()
    bm.from_mesh(data)
    bpy.data.meshes.remove(data)
    return bm


def ice(part_name, model, at):
    owner = part(part_name, at)
    # Sharp only at a real ledge: the ice is smooth across its facets. At 50 degrees the
    # folds of a face were split too, a hard seam with a step across the berg (#281).
    mesh(owner, "Ice", read(model), LEDGE)
    return owner


clear()
stage()
for index, berg in enumerate(BERGS):
    ice("berg_" + berg, "iceberg_" + berg, (index * 25.0, 0.0, 0.0))
for index, growler in enumerate(GROWLERS):
    ice("growler_" + growler, "growler_" + growler, (index * 4.0, 20.0, 0.0))
print(triangles())
