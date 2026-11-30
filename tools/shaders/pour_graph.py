"""Writes Assets/Game/Shaders/Pour.shadergraph: the water pouring through an opening inside her
and the froth on her water (InnerPours), an HDRP lit graph — see-through, two-sided, no
reflections of its own, its specular fading with it — whose surface is Pour.hlsl's two custom
functions and whose properties are what InnerPours sets on each sheet's material.

The graph is written here rather than in Shader Graph's window so it is read as code and made
again the same: every object's id is a hash of its name. Run it with any Python 3:
    python tools/shaders/pour_graph.py
"""

import hashlib
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
OUT = os.path.join(ROOT, "Assets", "Game", "Shaders", "Pour.shadergraph")
SOURCE = "Assets/Game/Shaders/Pour.hlsl"

# The properties, by reference name: what kind (float, vector or colour) and its default.
FLOATS = [("_Kind", 0.0), ("_Strength", 1.0), ("_Burst", -1.0)]
VECTORS = [
    ("_Extent", (1.0, 1.0, 0.0, 0.0)),
    ("_Thrown", (0.0, 0.0, 0.0, 0.0)),
    ("_RoomLow", (-1e9, -1e9, -1e9, 0.0)),
    ("_RoomHigh", (1e9, 1e9, 1e9, 0.0)),
    ("_ToShip0", (1.0, 0.0, 0.0, 0.0)),
    ("_ToShip1", (0.0, 1.0, 0.0, 0.0)),
    ("_ToShip2", (0.0, 0.0, 1.0, 0.0)),
]
COLOURS = [("_WaterColour", (0.12, 0.3, 0.31, 1.0)), ("_FoamColour", (0.85, 0.88, 0.88, 1.0))]


def ident(name):
    return hashlib.md5(("pour/" + name).encode("utf-8")).hexdigest()


def guid(name):
    h = ident("guid/" + name)
    return "%s-%s-%s-%s-%s" % (h[0:8], h[8:12], h[12:16], h[16:20], h[20:32])


objects = []


def add(obj):
    objects.append(obj)
    return obj


def ref(name):
    return {"m_Id": ident(name)}


def xyz(values):
    return {"x": values[0], "y": values[1], "z": values[2]}


def draw(x, y, width=200.0, height=120.0):
    return {
        "m_Expanded": True,
        "m_Position": {"serializedVersion": "2", "x": x, "y": y, "width": width, "height": height},
    }


def node_common(name, kind, display, slots, x, y, sg_version=0):
    return {
        "m_SGVersion": sg_version,
        "m_Type": kind,
        "m_ObjectId": ident(name),
        "m_Group": {"m_Id": ""},
        "m_Name": display,
        "m_DrawState": draw(x, y),
        "m_Slots": [ref(slot) for slot in slots],
        "synonyms": [],
        "m_Precision": 0,
        "m_PreviewExpanded": False,
        "m_DismissedVersion": 0,
        "m_PreviewMode": 0,
        "m_CustomColors": {"m_SerializableColors": []},
    }


def slot(name, kind, slot_id, display, output, stage, extra):
    made = {
        "m_SGVersion": 0,
        "m_Type": "UnityEditor.ShaderGraph." + kind,
        "m_ObjectId": ident(name),
        "m_Id": slot_id,
        "m_DisplayName": display,
        "m_SlotType": 1 if output else 0,
        "m_Hidden": False,
        "m_ShaderOutputName": display,
        "m_StageCapability": stage,
    }
    made.update(extra)
    return add(made)


def vector_slot(name, size, slot_id, display, output, stage=3):
    zero = {1: 0.0, 2: {"x": 0.0, "y": 0.0}, 3: xyz((0.0, 0.0, 0.0)), 4: {"x": 0.0, "y": 0.0, "z": 0.0, "w": 0.0}}[size]
    kind = {1: "Vector1MaterialSlot", 2: "Vector2MaterialSlot", 3: "Vector3MaterialSlot", 4: "Vector4MaterialSlot"}[size]
    return slot(name, kind, slot_id, display, output, stage, {"m_Value": zero, "m_DefaultValue": zero, "m_Labels": []})


# The master blocks: the vertex's position, normal and tangent, and the lit surface's.
BLOCKS_VERTEX = [
    ("VertexDescription.Position", "PositionMaterialSlot", "Position", {"m_Space": 0}),
    ("VertexDescription.Normal", "NormalMaterialSlot", "Normal", {"m_Space": 0}),
    ("VertexDescription.Tangent", "TangentMaterialSlot", "Tangent", {"m_Space": 0}),
]
BLOCKS_FRAGMENT = [
    ("SurfaceDescription.BaseColor", "ColorRGBMaterialSlot", "BaseColor",
     {"m_ColorMode": 0, "m_DefaultColor": {"r": 0.5, "g": 0.5, "b": 0.5, "a": 1.0}}),
    ("SurfaceDescription.NormalTS", "NormalMaterialSlot", "NormalTS", {"m_Space": 3}),
    ("SurfaceDescription.BentNormal", "NormalMaterialSlot", "BentNormal", {"m_Space": 3}),
    ("SurfaceDescription.Metallic", "Vector1MaterialSlot", "Metallic", None),
    ("SurfaceDescription.Emission", "ColorRGBMaterialSlot", "Emission",
     {"m_ColorMode": 1, "m_DefaultColor": {"r": 0.0, "g": 0.0, "b": 0.0, "a": 1.0}}),
    ("SurfaceDescription.Smoothness", "Vector1MaterialSlot", "Smoothness", None),
    ("SurfaceDescription.Occlusion", "Vector1MaterialSlot", "Occlusion", None),
    ("SurfaceDescription.Alpha", "Vector1MaterialSlot", "Alpha", None),
]
BLOCK_DEFAULTS = {"Metallic": 0.0, "Smoothness": 0.5, "Occlusion": 1.0, "Alpha": 1.0}


def block(descriptor, kind, output, extra, stage):
    slot_name = "slot/" + descriptor
    if kind == "Vector1MaterialSlot":
        value = BLOCK_DEFAULTS[output]
        values = {"m_Value": value, "m_DefaultValue": value, "m_Labels": []}
    else:
        values = {"m_Value": xyz((0.0, 0.0, 0.0)), "m_DefaultValue": xyz((0.0, 0.0, 0.0)), "m_Labels": []}
        values.update(extra)
    made = {
        "m_SGVersion": 0,
        "m_Type": "UnityEditor.ShaderGraph." + kind,
        "m_ObjectId": ident(slot_name),
        "m_Id": 0,
        "m_DisplayName": output,
        "m_SlotType": 0,
        "m_Hidden": False,
        "m_ShaderOutputName": output,
        "m_StageCapability": stage,
    }
    made.update(values)
    add(made)
    node = node_common("block/" + descriptor, "UnityEditor.ShaderGraph.BlockNode", descriptor, [slot_name], 0.0, 0.0)
    node["m_SerializedDescriptor"] = descriptor
    add(node)


for descriptor, kind, output, extra in BLOCKS_VERTEX:
    block(descriptor, kind, output, extra, 1)
for descriptor, kind, output, extra in BLOCKS_FRAGMENT:
    block(descriptor, kind, output, extra, 2)

# The properties.
properties = []
for name, value in FLOATS:
    properties.append(add({
        "m_SGVersion": 1,
        "m_Type": "UnityEditor.ShaderGraph.Internal.Vector1ShaderProperty",
        "m_ObjectId": ident("property/" + name),
        "m_Guid": {"m_GuidSerialized": guid(name)},
        "m_Name": name,
        "m_DefaultRefNameVersion": 1,
        "m_RefNameGeneratedByDisplayName": name,
        "m_DefaultReferenceName": name,
        "m_OverrideReferenceName": "",
        "m_GeneratePropertyBlock": True,
        "m_UseCustomSlotLabel": False,
        "m_CustomSlotLabel": "",
        "m_DismissedVersion": 0,
        "m_Precision": 0,
        "overrideHLSLDeclaration": False,
        "hlslDeclarationOverride": 0,
        "m_Hidden": False,
        "m_Value": value,
        "m_FloatType": 0,
        "m_RangeValues": {"x": 0.0, "y": 1.0},
    }))
for name, value in VECTORS:
    properties.append(add({
        "m_SGVersion": 1,
        "m_Type": "UnityEditor.ShaderGraph.Internal.Vector4ShaderProperty",
        "m_ObjectId": ident("property/" + name),
        "m_Guid": {"m_GuidSerialized": guid(name)},
        "m_Name": name,
        "m_DefaultRefNameVersion": 1,
        "m_RefNameGeneratedByDisplayName": name,
        "m_DefaultReferenceName": name,
        "m_OverrideReferenceName": "",
        "m_GeneratePropertyBlock": True,
        "m_UseCustomSlotLabel": False,
        "m_CustomSlotLabel": "",
        "m_DismissedVersion": 0,
        "m_Precision": 0,
        "overrideHLSLDeclaration": False,
        "hlslDeclarationOverride": 0,
        "m_Hidden": False,
        "m_PerRendererData": False,
        "m_customAttributes": [],
        "m_Value": {"x": value[0], "y": value[1], "z": value[2], "w": value[3]},
    }))
for name, value in COLOURS:
    properties.append(add({
        "m_SGVersion": 3,
        "m_Type": "UnityEditor.ShaderGraph.Internal.ColorShaderProperty",
        "m_ObjectId": ident("property/" + name),
        "m_Guid": {"m_GuidSerialized": guid(name)},
        "m_Name": name,
        "m_DefaultRefNameVersion": 1,
        "m_RefNameGeneratedByDisplayName": name,
        "m_DefaultReferenceName": name,
        "m_OverrideReferenceName": "",
        "m_GeneratePropertyBlock": True,
        "m_UseCustomSlotLabel": False,
        "m_CustomSlotLabel": "",
        "m_DismissedVersion": 0,
        "m_Precision": 0,
        "overrideHLSLDeclaration": False,
        "hlslDeclarationOverride": 0,
        "m_Hidden": False,
        "m_Value": {"r": value[0], "g": value[1], "b": value[2], "a": value[3]},
        "isMainColor": False,
        "m_ColorMode": 0,
    }))
add({
    "m_SGVersion": 0,
    "m_Type": "UnityEditor.ShaderGraph.CategoryData",
    "m_ObjectId": ident("category"),
    "m_Name": "",
    "m_ChildObjectList": [{"m_Id": p["m_ObjectId"]} for p in properties],
})


def position_node(name, x, y):
    vector_slot(name + "/out", 3, 0, "Out", True)
    node = node_common(name, "UnityEditor.ShaderGraph.PositionNode", "Position", [name + "/out"], x, y, 1)
    node["synonyms"] = ["location"]
    node["m_Space"] = 0
    node["m_PositionSource"] = 0
    add(node)


def uv_node(name, x, y):
    vector_slot(name + "/out", 4, 0, "Out", True)
    node = node_common(name, "UnityEditor.ShaderGraph.UVNode", "UV", [name + "/out"], x, y)
    node["synonyms"] = ["texcoords", "coords", "coordinates"]
    node["m_OutputChannel"] = 0
    add(node)


def function_node(name, function, inputs, outputs, x, y):
    slots = []
    slot_id = 0
    for display, size in inputs:
        vector_slot(name + "/in/" + display, size, slot_id, display, False)
        slots.append(name + "/in/" + display)
        slot_id += 1
    for display, size in outputs:
        vector_slot(name + "/out/" + display, size, slot_id, display, True)
        slots.append(name + "/out/" + display)
        slot_id += 1
    node = node_common(name, "UnityEditor.ShaderGraph.CustomFunctionNode", function + " (Custom Function)", slots, x, y, 1)
    node["synonyms"] = ["code", "HLSL"]
    node["m_SourceType"] = 0
    node["m_FunctionName"] = function
    node["m_FunctionSource"] = SOURCE
    node["m_FunctionSourceUsePragmas"] = True
    node["m_FunctionBody"] = "Enter function body here..."
    add(node)


position_node("vertex/position", -700.0, -300.0)
uv_node("vertex/uv", -700.0, -180.0)
function_node("vertex/pour", "PourVertex", [("Position", 3), ("UV", 4)], [("Out", 3)], -400.0, -250.0)
position_node("fragment/position", -700.0, 120.0)
uv_node("fragment/uv", -700.0, 0.0)
function_node(
    "fragment/pour",
    "PourSurface",
    [("UV", 4), ("Position", 3)],
    [("BaseColor", 3), ("Alpha", 1), ("Smoothness", 1), ("NormalTS", 3)],
    -400.0,
    50.0,
)

slot_ids = {}
for obj in objects:
    if obj["m_Type"].endswith("MaterialSlot"):
        slot_ids[obj["m_ObjectId"]] = obj["m_Id"]


def edge(from_node, from_slot, to_node, to_slot):
    return {
        "m_OutputSlot": {"m_Node": ref(from_node), "m_SlotId": slot_ids[ident(from_slot)]},
        "m_InputSlot": {"m_Node": ref(to_node), "m_SlotId": slot_ids[ident(to_slot)]},
    }


edges = [
    edge("vertex/position", "vertex/position/out", "vertex/pour", "vertex/pour/in/Position"),
    edge("vertex/uv", "vertex/uv/out", "vertex/pour", "vertex/pour/in/UV"),
    edge("vertex/pour", "vertex/pour/out/Out", "block/VertexDescription.Position", "slot/VertexDescription.Position"),
    edge("fragment/uv", "fragment/uv/out", "fragment/pour", "fragment/pour/in/UV"),
    edge("fragment/position", "fragment/position/out", "fragment/pour", "fragment/pour/in/Position"),
    edge("fragment/pour", "fragment/pour/out/BaseColor", "block/SurfaceDescription.BaseColor", "slot/SurfaceDescription.BaseColor"),
    edge("fragment/pour", "fragment/pour/out/Alpha", "block/SurfaceDescription.Alpha", "slot/SurfaceDescription.Alpha"),
    edge("fragment/pour", "fragment/pour/out/Smoothness", "block/SurfaceDescription.Smoothness", "slot/SurfaceDescription.Smoothness"),
    edge("fragment/pour", "fragment/pour/out/NormalTS", "block/SurfaceDescription.NormalTS", "slot/SurfaceDescription.NormalTS"),
]

# HDRP's lit target: see-through, sorted after the water it pours into, two-sided with its
# normals flipped behind, fogged; no shadows (the renderer casts none), no decals, no
# reflections of the screen's, its specular fading as it does.
add({
    "m_SGVersion": 0,
    "m_Type": "UnityEditor.Rendering.HighDefinition.ShaderGraph.HDLitData",
    "m_ObjectId": ident("lit"),
    "m_RayTracing": False,
    "m_MaterialType": 0,
    "m_MaterialTypeMask": 2,
    "m_RefractionModel": 0,
    "m_SSSTransmission": True,
    "m_EnergyConservingSpecular": True,
    "m_ClearCoat": False,
})
add({
    "m_SGVersion": 0,
    "m_Type": "UnityEditor.Rendering.HighDefinition.ShaderGraph.BuiltinData",
    "m_ObjectId": ident("builtin"),
    "m_Distortion": False,
    "m_DistortionMode": 0,
    "m_DistortionDepthTest": True,
    "m_AddPrecomputedVelocity": False,
    "m_TransparentWritesMotionVec": False,
    "m_DepthOffset": False,
    "m_ConservativeDepthOffset": False,
    "m_TransparencyFog": True,
    "m_AlphaTestShadow": False,
    "m_BackThenFrontRendering": False,
    "m_TransparentDepthPrepass": False,
    "m_TransparentDepthPostpass": False,
    "m_TransparentPerPixelSorting": False,
    "m_SupportLodCrossFade": False,
})
add({
    "m_SGVersion": 0,
    "m_Type": "UnityEditor.Rendering.HighDefinition.ShaderGraph.LightingData",
    "m_ObjectId": ident("lighting"),
    "m_NormalDropOffSpace": 0,
    "m_BlendPreserveSpecular": False,
    "m_ReceiveDecals": False,
    "m_ReceiveSSR": False,
    "m_ReceiveSSRTransparent": False,
    "m_SpecularAA": False,
    "m_SpecularOcclusionMode": 0,
    "m_OverrideBakedGI": False,
})
add({
    "m_SGVersion": 0,
    "m_Type": "UnityEditor.Rendering.HighDefinition.ShaderGraph.SystemData",
    "m_ObjectId": ident("system"),
    "m_MaterialNeedsUpdateHash": 0,
    "m_SurfaceType": 1,
    "m_RenderingPass": 4,
    "m_BlendMode": 0,
    "m_ZTest": 4,
    "m_ZWrite": False,
    "m_TransparentCullMode": 2,
    "m_OpaqueCullMode": 2,
    "m_SortPriority": 1,
    "m_AlphaTest": False,
    "m_ExcludeFromTUAndAA": False,
    "m_TransparentDepthPrepass": False,
    "m_TransparentDepthPostpass": False,
    "m_SupportLodCrossFade": False,
    "m_DoubleSidedMode": 2,
    "m_DOTSInstancing": False,
    "m_CustomVelocity": False,
    "m_Tessellation": False,
    "m_TessellationMode": 0,
    "m_TessellationFactorMinDistance": 20.0,
    "m_TessellationFactorMaxDistance": 50.0,
    "m_TessellationFactorTriangleSize": 100.0,
    "m_TessellationShapeFactor": 0.75,
    "m_TessellationBackFaceCullEpsilon": -0.25,
    "m_TessellationMaxDisplacement": 0.01,
    "m_DebugSymbols": False,
    "m_Version": 2,
    "inspectorFoldoutMask": 0,
})
add({"m_SGVersion": 0, "m_Type": "UnityEditor.Rendering.HighDefinition.ShaderGraph.HDLitSubTarget", "m_ObjectId": ident("subtarget")})
add({
    "m_SGVersion": 0,
    "m_Type": "UnityEditor.Rendering.HighDefinition.ShaderGraph.HDTarget",
    "m_ObjectId": ident("target"),
    "m_ActiveSubTarget": ref("subtarget"),
    "m_Datas": [ref("lit"), ref("builtin"), ref("lighting"), ref("system")],
    "m_CustomEditorGUI": "",
    "m_SupportVFX": False,
    "m_SupportLineRendering": False,
})

nodes = [o for o in objects if o["m_Type"].endswith(("Node",))]
graph = {
    "m_SGVersion": 3,
    "m_Type": "UnityEditor.ShaderGraph.GraphData",
    "m_ObjectId": ident("graph"),
    "m_Properties": [{"m_Id": p["m_ObjectId"]} for p in properties],
    "m_Keywords": [],
    "m_Dropdowns": [],
    "m_CategoryData": [ref("category")],
    "m_Nodes": [{"m_Id": n["m_ObjectId"]} for n in nodes],
    "m_GroupDatas": [],
    "m_StickyNoteDatas": [],
    "m_Edges": edges,
    "m_VertexContext": {
        "m_Position": {"x": 0.0, "y": -300.0},
        "m_Blocks": [ref("block/" + b[0]) for b in BLOCKS_VERTEX],
    },
    "m_FragmentContext": {
        "m_Position": {"x": 0.0, "y": 0.0},
        "m_Blocks": [ref("block/" + b[0]) for b in BLOCKS_FRAGMENT],
    },
    "m_PreviewData": {
        "serializedMesh": {"m_SerializedMesh": "{\"mesh\":{\"instanceID\":0}}", "m_Guid": ""},
        "preventRotation": False,
    },
    "m_Path": "SinkingShip",
    "m_GraphPrecision": 0,
    "m_PreviewMode": 2,
    "m_OutputNode": {"m_Id": ""},
    "m_ActiveTargets": [ref("target")],
}

text = "\n\n".join(json.dumps(o, indent=4) for o in [graph] + sorted(objects, key=lambda o: o["m_ObjectId"]))
with open(OUT, "w", encoding="utf-8", newline="\n") as made:
    made.write(text + "\n")
print("wrote " + os.path.relpath(OUT, ROOT))
sys.exit(0)
