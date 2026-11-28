"""Saves the open Blender file as a figure's source and writes the .fbx the game imports.

Run inside Blender (4.5), on the file that holds the figure (tools/figures/person.py builds it):

    FIGURE = "person"; exec(open("tools/export_figure.py").read())          # from the live Blender
    blender -b Assets/Art/Figures/person/Source~/person.blend --python tools/export_figure.py   # make figures

From the live Blender it saves the file as Assets/Art/Figures/FIGURE/Source~/FIGURE.blend
(Unity does not look into a folder whose name ends on ~); either way it writes
Assets/Art/Figures/FIGURE/FIGURE.fbx beside it: the rig named Rig, every mesh that hangs
under it with its weights and its material slots by name — the game gives each slot its
material by that name (Assets/Game/Editor/FigureAuthoring.cs) —, and every action of the
file as a take, a move keyed here (tools/figures/moves.py). Metres stay metres, the figure
looks along -Y in Blender, and its rest pose is the T-pose Unity's humanoid rig is made
from (Assets/Game/Editor/FigureImport.cs). At rest the file looks along -Z in Unity; a
humanoid clip turns the body by its own hips and shoulders, so every move, the library's or
one keyed here, looks along +Z, the way its seat does, and the figure is never drawn at rest.
"""

import os

import bpy

REPO = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")) if "__file__" in globals() else REPO


def export_figure(figure, save):
    folder = os.path.join(REPO, "Assets", "Art", "Figures", figure)
    os.makedirs(os.path.join(folder, "Source~"), exist_ok=True)
    source = os.path.join(folder, "Source~", figure + ".blend")
    if bpy.context.object and bpy.context.object.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")
    rig = bpy.data.objects["Rig"]
    # The exporter writes the actions of a rig that has animation data, and none is playing as the file is saved.
    if rig.animation_data is None:
        rig.animation_data_create()
    rig.animation_data.action = None
    for bone in rig.pose.bones:
        bone.location = (0.0, 0.0, 0.0)
        bone.rotation_quaternion = (1.0, 0.0, 0.0, 0.0)
        bone.rotation_euler = (0.0, 0.0, 0.0)
        bone.scale = (1.0, 1.0, 1.0)
    if save:
        bpy.ops.wm.save_as_mainfile(filepath=source, compress=True, relative_remap=True)

    meshes = [obj for obj in rig.children if obj.type == "MESH"]
    hidden = [(obj, obj.hide_viewport, obj.hide_get()) for obj in meshes]
    bpy.ops.object.select_all(action="DESELECT")
    for obj in meshes:
        obj.hide_viewport = False
        obj.hide_set(False)
        obj.select_set(True)
    rig.hide_set(False)
    rig.select_set(True)
    bpy.context.view_layer.objects.active = rig
    target = os.path.join(folder, figure + ".fbx")
    try:
        bpy.ops.export_scene.fbx(
            filepath=target,
            use_selection=True,
            object_types={"ARMATURE", "MESH"},
            global_scale=1.0,
            apply_unit_scale=True,
            apply_scale_options="FBX_SCALE_UNITS",
            axis_forward="-Z",
            axis_up="Y",
            bake_space_transform=False,
            use_mesh_modifiers=True,
            mesh_smooth_type="FACE",
            use_triangles=True,
            use_tspace=True,
            use_custom_props=False,
            add_leaf_bones=False,
            use_armature_deform_only=True,
            primary_bone_axis="Y",
            secondary_bone_axis="X",
            bake_anim=len(bpy.data.actions) > 0,
            bake_anim_use_all_bones=True,
            bake_anim_use_nla_strips=False,
            bake_anim_use_all_actions=True,
            bake_anim_force_startend_keying=True,
            bake_anim_step=1.0,
            bake_anim_simplify_factor=0.0,
            path_mode="STRIP",
            embed_textures=False,
        )
    finally:
        for obj, viewport, eye in hidden:
            obj.hide_viewport = viewport
            obj.hide_set(eye)
    triangles = {obj.name: sum(len(polygon.vertices) - 2 for polygon in obj.data.polygons) for obj in meshes}
    print("export: %s — %d meshes, %d triangles, %d takes — %s" % (figure, len(meshes), sum(triangles.values()), len(bpy.data.actions), target))
    print("export: " + ", ".join("%s %d" % item for item in sorted(triangles.items())))


if "FIGURE" in globals():
    export_figure(FIGURE, True)
else:
    export_figure(os.path.splitext(os.path.basename(bpy.data.filepath))[0], False)
