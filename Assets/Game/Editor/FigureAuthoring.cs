using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace SinkingShip.Game.Editor
{
    /// <summary>
    /// Writes what her seats are drawn as (make scene, from SceneAuthoring): the materials of
    /// the person's skin, eyes, hair and clothes over the maps tools/figures/person.py packed,
    /// and FigureKit, which holds them with the person and the clip of every FigureMove — a
    /// move keyed for this game where the person's own file has one of that name, else the
    /// animation library's.
    /// </summary>
    public static class FigureAuthoring
    {
        public const string Folder = "Assets/Art/Figures";
        public const string PersonPath = Folder + "/person/person.fbx";
        public const string LibraryPath = Folder + "/moves/UAL1_Standard.fbx";
        public const string KitPath = Folder + "/FigureKit.asset";
        public const string Textures = Folder + "/person/Textures/";

        private const string SkinProfile =
            "Packages/com.unity.render-pipelines.high-definition/Runtime/RenderPipelineResources/SkinDiffusionProfile.asset";

        /// <summary>The clip of each FigureMove, in its order: the person's own take of that name first, then the library's.</summary>
        private static readonly string[][] Clips =
        {
            new[] { "Idle", "Idle_Loop" },
            new[] { "Walk", "Walk_Loop" },
            new[] { "Run", "Jog_Fwd_Loop" },
            new[] { "Jump", "Jump_Start" },
            new[] { "Fall", "Jump_Loop" },
            new[] { "Land", "Jump_Land" },
            new[] { "Stagger", "Hit_Chest" },
            new[] { "Windup" },
            new[] { "Shove", "Push_Loop" },
            new[] { "Brace", "Push_Loop" },
            new[] { "Crawl", "Crouch_Fwd_Loop" },
            new[] { "Climb" },
            new[] { "Tread", "Swim_Idle_Loop" },
            new[] { "Swim", "Swim_Fwd_Loop" },
        };

        /// <summary>The diffusion profile skin scatters light by: the volume profile lists it, or HDRP draws skin green.</summary>
        public static DiffusionProfileSettings Scatter()
        {
            return AssetDatabase.LoadAssetAtPath<DiffusionProfileSettings>(SkinProfile);
        }

        public static FigureKit Kit()
        {
            FigureKit? kit = AssetDatabase.LoadAssetAtPath<FigureKit>(KitPath);
            if (kit == null)
            {
                kit = ScriptableObject.CreateInstance<FigureKit>();
                AssetDatabase.CreateAsset(kit, KitPath);
            }

            GameObject person = AssetDatabase.LoadAssetAtPath<GameObject>(PersonPath);
            GameObject library = AssetDatabase.LoadAssetAtPath<GameObject>(LibraryPath);
            Dictionary<string, AnimationClip> own = TakesOf(PersonPath);
            Dictionary<string, AnimationClip> theirs = TakesOf(LibraryPath);

            SerializedObject fields = new SerializedObject(kit);
            fields.FindProperty("person").objectReferenceValue = person;
            SerializedProperty moves = fields.FindProperty("moves");
            moves.arraySize = Clips.Length;
            for (int move = 0; move < Clips.Length; move++)
            {
                AnimationClip? clip = null;
                if (!own.TryGetValue(Clips[move][0], out clip) && Clips[move].Length > 1)
                {
                    theirs.TryGetValue(Clips[move][1], out clip);
                }

                moves.GetArrayElementAtIndex(move).objectReferenceValue = clip;
            }

            (string Slot, Material Material)[] sets =
            {
                ("Eyes", Flat("FigureEyes", "eyes", Color.white, 0.85f, false)),
                ("Brows", Flat("FigureBrows", "brows", Color.white, 0.2f, true)),
                ("Hair", Flat("FigureHair", "hair", Color.white, 0.32f, true)),
                ("Suit", Cloth("FigureSuit", "suit")),
                ("Hand", Cloth("FigureHand", "hand")),
                ("Jacket", Cloth("FigureJacket", "jacket")),
                ("Boots", Cloth("FigureBoots", "boots")),
                ("Shoes", Cloth("FigureShoes", "shoes")),
                ("Cap", Tweed("FigureCap", 0.16f)),
                ("Braces", Tweed("FigureBraces", 0.05f)),
            };
            SerializedProperty slots = fields.FindProperty("slots");
            SerializedProperty materials = fields.FindProperty("materials");
            slots.arraySize = sets.Length;
            materials.arraySize = sets.Length;
            for (int index = 0; index < sets.Length; index++)
            {
                slots.GetArrayElementAtIndex(index).stringValue = sets[index].Slot;
                materials.GetArrayElementAtIndex(index).objectReferenceValue = sets[index].Material;
            }

            Material[] skins = { Skin("FigureSkinYoung", "skin_young"), Skin("FigureSkin", "skin_middle"), Skin("FigureSkinOld", "skin_old") };
            SerializedProperty list = fields.FindProperty("skins");
            list.arraySize = skins.Length;
            for (int index = 0; index < skins.Length; index++)
            {
                list.GetArrayElementAtIndex(index).objectReferenceValue = skins[index];
            }

            float theirHips = Hips(library);
            float ownHips = Hips(person);
            fields.FindProperty("libraryScale").floatValue = ownHips > 0.01f ? theirHips / ownHips : 1f;
            fields.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(kit);
            Animator animator = person.GetComponent<Animator>();
            Debug.Log("scene: figures — the person a humanoid " + (animator != null && animator.avatar != null && animator.avatar.isHuman && animator.avatar.isValid)
                + ", hips " + ownHips.ToString("F3") + " m, the library's " + theirHips.ToString("F3") + " m, takes of its own "
                + string.Join(" ", own.Keys));
            return kit;
        }

        private static Dictionary<string, AnimationClip> TakesOf(string path)
        {
            Dictionary<string, AnimationClip> takes = new Dictionary<string, AnimationClip>();
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                {
                    takes[clip.name] = clip;
                }
            }

            return takes;
        }

        /// <summary>How high a figure's hips stand over its feet, as its file has it at rest.</summary>
        private static float Hips(GameObject figure)
        {
            foreach (Transform bone in figure.GetComponentsInChildren<Transform>(true))
            {
                if (bone.name == "pelvis")
                {
                    return bone.position.y - figure.transform.position.y;
                }
            }

            return 0f;
        }

        private static Material Lit(string named)
        {
            string path = SceneAuthoring.MaterialFolder + "/" + named + ".mat";
            Material? material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("HDRP/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }

            return material;
        }

        private static Texture2D? Map(string set, string map)
        {
            foreach (string extension in new[] { ".jpg", ".png" })
            {
                Texture2D? texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Textures + set + "_" + map + extension);
                if (texture != null)
                {
                    return texture;
                }
            }

            if (map == "base")
            {
                throw new FileNotFoundException("no base map of " + set + " in " + Textures + ": tools/figures/person.py writes it");
            }

            return null;
        }

        /// <summary>Skin: the pack's own colour, light scattered under it by HDRP's skin profile, a little sheen.</summary>
        private static Material Skin(string named, string set)
        {
            Material material = Lit(named);
            material.SetColor("_BaseColor", Color.white);
            material.SetTexture("_BaseColorMap", Map(set, "base"));
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", 0.36f);
            material.SetFloat("_MaterialID", 0f);
            material.SetFloat("_SubsurfaceMask", 0.6f);
            material.SetFloat("_Thickness", 1f);
            material.SetFloat("_TransmissionEnable", 0f);
            HDMaterial.SetDiffusionProfile(material, Scatter());
            HDMaterial.ValidateMaterial(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>A set of clothes or a pair of shoes: its weave, its folds and its mask, tinted by the figure that wears it.</summary>
        private static Material Cloth(string named, string set)
        {
            Material material = Lit(named);
            material.SetColor("_BaseColor", Color.white);
            material.SetTexture("_BaseColorMap", Map(set, "base"));
            material.SetTexture("_NormalMap", Map(set, "normal"));
            material.SetFloat("_NormalScale", 1f);
            material.SetTexture("_MaskMap", Map(set, "mask"));
            material.SetFloat("_Metallic", 1f);
            material.SetFloat("_Smoothness", 1f);
            HDMaterial.ValidateMaterial(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>An eye, or hair cut out of its map by its alpha and seen from both sides.</summary>
        private static Material Flat(string named, string set, Color colour, float smoothness, bool cut)
        {
            Material material = Lit(named);
            material.SetColor("_BaseColor", colour);
            material.SetTexture("_BaseColorMap", Map(set, "base"));
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", smoothness);
            if (cut)
            {
                HDMaterial.SetAlphaClipping(material, true);
                HDMaterial.SetAlphaCutoff(material, 0.4f);
                material.SetFloat("_DoubleSidedEnable", 1f);
                material.SetFloat("_DoubleSidedNormalMode", 1f);
            }

            HDMaterial.ValidateMaterial(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>The cap's cloth, a herringbone wool scanned (Assets/Art/Textures/tweed), a tile so many metres wide.</summary>
        private static Material Tweed(string named, float metres)
        {
            Material material = Lit(named);
            string set = SceneAuthoring.TextureFolder + "/tweed/tweed_";
            material.SetColor("_BaseColor", Color.white);
            material.SetTexture("_BaseColorMap", AssetDatabase.LoadAssetAtPath<Texture2D>(set + "base.jpg"));
            material.SetTextureScale("_BaseColorMap", Vector2.one / metres);
            material.SetTexture("_NormalMap", AssetDatabase.LoadAssetAtPath<Texture2D>(set + "normal.jpg"));
            material.SetFloat("_NormalScale", 1f);
            material.SetTexture("_MaskMap", AssetDatabase.LoadAssetAtPath<Texture2D>(set + "mask.png"));
            material.SetFloat("_Metallic", 1f);
            material.SetFloat("_Smoothness", 1f);
            HDMaterial.ValidateMaterial(material);
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
