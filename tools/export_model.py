"""Saves the open Blender file as a model's source and writes the .fbx the game imports.

Run inside Blender (4.5), on the file that holds the model:

    MODEL = "lamps"; exec(open("tools/export_model.py").read())          # from the live Blender
    blender -b Assets/Art/Models/lamps/Source~/lamps.blend --python tools/export_model.py   # make models

From the live Blender it saves the file as Assets/Art/Models/MODEL/Source~/MODEL.blend (the
source; Unity does not look into a folder whose name ends on ~, so it never starts a
Blender to import it); either way it writes Assets/Art/Models/MODEL/MODEL.fbx beside it.

Every export is the same: each mesh that hangs under a part's Empty (tools/models/kit.py)
is written in its part's space — the Empty is the pivot, wherever it stands in the file —,
its modifiers applied, triangulated, with normals and tangents, under its own name
PART.FINISH; metres stay metres and Blender's Z up becomes Unity's Y up in the vertices
themselves (no scale and no turn is left on a node), so with the import settings of
Assets/Game/Editor/ModelImport.cs a point (x, y, z) of a part in Blender is (x, z, y) in
the mesh the game reads (Assets/Tests/EditMode/FittingsTests.cs holds it to that).
"""

import os
import sys

import bpy

REPO = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")) if "__file__" in globals() else REPO


def export_model(model, save):
    folder = os.path.join(REPO, "Assets", "Art", "Models", model)
    os.makedirs(os.path.join(folder, "Source~"), exist_ok=True)
    source = os.path.join(folder, "Source~", model + ".blend")
    if save:
        bpy.ops.wm.save_as_mainfile(filepath=source, compress=True, relative_remap=True)

    if bpy.context.object and bpy.context.object.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")
    graph = bpy.context.evaluated_depsgraph_get()
    kept = []
    made = []
    for obj in list(bpy.data.objects):
        if obj.type != "MESH" or obj.parent is None or obj.parent.type != "EMPTY":
            continue
        if obj.parent.name.startswith("preview"):
            # A part shown again in an assembly (kit.preview): the part itself is written once.
            continue
        name = obj.name
        if name.count(".") != 1 or not name.startswith(obj.parent.name + "."):
            raise RuntimeError("a part's mesh is named PART.FINISH: " + name)
        data = bpy.data.meshes.new_from_object(obj.evaluated_get(graph))
        data.transform(obj.parent.matrix_world.inverted() @ obj.matrix_world)
        obj.name = "source of " + name
        copy = bpy.data.objects.new(name, data)
        data.name = name
        bpy.context.scene.collection.objects.link(copy)
        kept.append((obj, name))
        made.append(copy)

    bpy.ops.object.select_all(action="DESELECT")
    for copy in made:
        copy.select_set(True)
    bpy.context.view_layer.objects.active = made[0]
    target = os.path.join(folder, model + ".fbx")
    try:
        bpy.ops.export_scene.fbx(
            filepath=target,
            use_selection=True,
            object_types={"MESH"},
            global_scale=1.0,
            apply_unit_scale=True,
            apply_scale_options="FBX_SCALE_UNITS",
            axis_forward="-Z",
            axis_up="Y",
            bake_space_transform=True,
            use_mesh_modifiers=True,
            mesh_smooth_type="OFF",
            use_triangles=True,
            use_tspace=True,
            use_custom_props=False,
            add_leaf_bones=False,
            bake_anim=False,
            path_mode="STRIP",
            embed_textures=False,
        )
    finally:
        for copy in made:
            data = copy.data
            bpy.data.objects.remove(copy, do_unlink=True)
            bpy.data.meshes.remove(data)
        for obj, name in kept:
            obj.name = name
    triangles = sum(sum(len(polygon.vertices) - 2 for polygon in obj.data.polygons) for obj, _ in kept)
    print("export: %s — %d meshes, %d triangles — %s" % (model, len(kept), triangles, target))


if "MODEL" in globals():
    export_model(MODEL, True)
else:
    # make models: the file as it is saved, written out again and left alone.
    export_model(os.path.splitext(os.path.basename(bpy.data.filepath))[0], False)
