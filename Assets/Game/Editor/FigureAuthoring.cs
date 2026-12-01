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

        /// <summary>A figure's file by its folder's name (FigureLook.Figures).</summary>
        public static string PathOf(string figure)
        {
            return Folder + "/" + figure + "/" + figure + ".fbx";
        }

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
                ("HairUp", Flat("FigureHairUp", "hair_up", Color.white, 0.32f, true)),
                ("HairCrop", Flat("FigureHairCrop", "hair_crop", Color.white, 0.32f, true)),
                ("HairSlick", Flat("FigureHairSlick", "hair_slick", Color.white, 0.45f, true)),
                // Whiskers cut from the face's skin: a fine nap of wool for the hair's texture, tinted as the hair is.
                ("Moustache", Tweed("FigureMoustache", 0.015f)),
                ("Beard", Tweed("FigureBeard", 0.02f)),
                ("Blouse", Cloth("FigureBlouse", "blouse")),
                ("Skirt", Tweed("FigureSkirt", 0.22f, true)),
                ("Hat", Tweed("FigureHat", 0.04f)),
                ("Ribbon", Plain("FigureRibbon", 0.62f)),
                ("Stockings", Plain("FigureStockings", 0.38f)),
                // The men's 1912 cut (tools/figures/tailor.py): a hand's waistcoat of wool, a
                // bowler's hard felt and its grosgrain band, starched linen, a tie's silk, buttons.
                ("Waistcoat", Tweed("FigureWaistcoat", 0.08f)),
                ("Bowler", Tweed("FigureBowler", 0.04f)),
                ("Hatband", Plain("FigureHatband", 0.55f)),
                ("Collar", Plain("FigureCollar", 0.45f, true)),
                ("Tie", Plain("FigureTie", 0.6f)),
                ("Buttons", Plain("FigureButtons", 0.5f)),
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

            Texture2D hands = HandsGlow(person);
            // A man's skins, then a woman's: the base mesh's unwrap is one for every body, so the hands glow alike on all.
            Material[] skins =
            {
                Skin("FigureSkinYoung", "skin_young", hands), Skin("FigureSkin", "skin_middle", hands), Skin("FigureSkinOld", "skin_old", hands),
                Skin("FigureSkinWomanYoung", "skin_woman_young", hands), Skin("FigureSkinWoman", "skin_woman_middle", hands),
                Skin("FigureSkinWomanOld", "skin_woman_old", hands),
            };
            SerializedProperty list = fields.FindProperty("skins");
            list.arraySize = skins.Length;
            for (int index = 0; index < skins.Length; index++)
            {
                list.GetArrayElementAtIndex(index).objectReferenceValue = skins[index];
            }

            fields.FindProperty("charge").objectReferenceValue = Charge();
            fields.FindProperty("band").objectReferenceValue = Band();
            float theirHips = Hips(library);
            float ownHips = Hips(person);

            // Every figure, the person first, and how tall the library's stands against each: by
            // their humanoids' own scales, which a clip's strides are carried over by.
            float theirScale = HumanScale(library);
            SerializedProperty people = fields.FindProperty("people");
            SerializedProperty scales = fields.FindProperty("libraryScales");
            people.arraySize = FigureLook.Figures.Length;
            scales.arraySize = FigureLook.Figures.Length;
            for (int index = 0; index < FigureLook.Figures.Length; index++)
            {
                GameObject? figure = AssetDatabase.LoadAssetAtPath<GameObject>(PathOf(FigureLook.Figures[index]));
                float ownScale = figure != null ? HumanScale(figure) : 0f;
                float scale = ownScale > 0.01f ? theirScale / ownScale : 1f;
                people.GetArrayElementAtIndex(index).objectReferenceValue = figure;
                scales.GetArrayElementAtIndex(index).floatValue = scale;
                if (index == 0)
                {
                    fields.FindProperty("libraryScale").floatValue = scale;
                }

                Debug.Log("scene: figures — " + FigureLook.Figures[index] + (figure != null ? ", human scale " + ownScale.ToString("F3") + ", the library's " + theirScale.ToString("F3") : " missing"));
            }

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

        /// <summary>A humanoid's own scale (Animator.humanScale): how tall it stands against Unity's, from its avatar's T-pose.</summary>
        private static float HumanScale(GameObject figure)
        {
            GameObject made = Object.Instantiate(figure);
            try
            {
                Animator animator = made.GetComponent<Animator>();
                return animator != null && animator.avatar != null && animator.avatar.isHuman ? animator.humanScale : 0f;
            }
            finally
            {
                Object.DestroyImmediate(made);
            }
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

        /// <summary>A map of a set, from whichever figure's Textures has it: the person's, or the one whose own it is.</summary>
        private static Texture2D? Map(string set, string map)
        {
            foreach (string figure in FigureLook.Figures)
            {
                foreach (string extension in new[] { ".jpg", ".png" })
                {
                    Texture2D? texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "/" + figure + "/Textures/" + set + "_" + map + extension);
                    if (texture != null)
                    {
                        return texture;
                    }
                }
            }

            if (map == "base")
            {
                throw new FileNotFoundException("no base map of " + set + " in " + Textures + ": tools/figures/person.py writes it");
            }

            return null;
        }

        /// <summary>
        /// Skin: the pack's own colour, light scattered under it by HDRP's skin profile, a little
        /// sheen; and where its hands are on its map, a glow none at rest, which a shove coming
        /// lights (SeatCharge) the same on the screen whatever the exposure.
        /// </summary>
        private static Material Skin(string named, string set, Texture2D hands)
        {
            Material material = Lit(named);
            material.SetTexture("_EmissiveColorMap", hands);
            material.SetColor("_EmissiveColor", Color.black);
            material.SetColor("_EmissiveColorLDR", Color.black);
            material.SetFloat("_UseEmissiveIntensity", 0f);
            material.SetFloat("_EmissiveExposureWeight", 0f);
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

        /// <summary>Where a person's hands are on its skin's map, white, and nothing elsewhere: written by HandsGlow.</summary>
        public const string HandsGlowPath = Folder + "/HandsGlow.png";

        /// <summary>The side of HandsGlow's square, in pixels, and how many pixels its hands are grown by past their seams.</summary>
        private const int HandsSide = 512;
        private const int HandsGrown = 4;

        /// <summary>
        /// The map of where a person's hands are on its skin: each face of the skin rasterized
        /// where it lies on the map, as white as its corners are moved by the bones of a hand and
        /// its fingers, interpolated across it, and grown a few pixels past the seams; written
        /// again only when it would change.
        /// </summary>
        private static Texture2D HandsGlow(GameObject person)
        {
            GameObject made = Object.Instantiate(person);
            try
            {
                Animator animator = made.GetComponent<Animator>();
                HashSet<string> hand = new HashSet<string>();
                foreach (HumanBodyBones wrist in new[] { HumanBodyBones.LeftHand, HumanBodyBones.RightHand })
                {
                    Transform? bone = animator.GetBoneTransform(wrist);
                    if (bone != null)
                    {
                        foreach (Transform under in bone.GetComponentsInChildren<Transform>(true))
                        {
                            hand.Add(under.name);
                        }
                    }
                }

                float[] glow = new float[HandsSide * HandsSide];
                int faces = 0;
                foreach (SkinnedMeshRenderer skin in made.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (skin.name != "Body")
                    {
                        continue;
                    }

                    Mesh mesh = skin.sharedMesh;
                    Vector2[] uv = mesh.uv;
                    BoneWeight[] weights = mesh.boneWeights;
                    float[] ofHand = new float[weights.Length];
                    for (int vertex = 0; vertex < weights.Length; vertex++)
                    {
                        BoneWeight weight = weights[vertex];
                        ofHand[vertex] = Of(skin, hand, weight.boneIndex0, weight.weight0) + Of(skin, hand, weight.boneIndex1, weight.weight1)
                            + Of(skin, hand, weight.boneIndex2, weight.weight2) + Of(skin, hand, weight.boneIndex3, weight.weight3);
                    }

                    Material[] slots = skin.sharedMaterials;
                    for (int sub = 0; sub < mesh.subMeshCount && sub < slots.Length; sub++)
                    {
                        if (slots[sub] == null || FigureLook.SetOf(slots[sub].name) != FigureLook.SkinSlot)
                        {
                            continue;
                        }

                        int[] corners = mesh.GetTriangles(sub);
                        for (int at = 0; at + 2 < corners.Length; at += 3)
                        {
                            faces += Raster(glow, uv, ofHand, corners[at], corners[at + 1], corners[at + 2]) ? 1 : 0;
                        }
                    }
                }

                for (int pass = 0; pass < HandsGrown; pass++)
                {
                    glow = Grown(glow);
                }

                Debug.Log("scene: figures — " + hand.Count + " bones of the hands, " + faces + " faces of the skin they move");
                Texture2D map = new Texture2D(HandsSide, HandsSide, TextureFormat.RGBA32, false);
                Color32[] pixels = new Color32[glow.Length];
                for (int at = 0; at < glow.Length; at++)
                {
                    byte grey = (byte)Mathf.RoundToInt(Mathf.Clamp01(glow[at]) * 255f);
                    pixels[at] = new Color32(grey, grey, grey, 255);
                }

                map.SetPixels32(pixels);
                byte[] png = map.EncodeToPNG();
                Object.DestroyImmediate(map);
                string file = Path.Combine(Path.GetDirectoryName(Application.dataPath)!, HandsGlowPath);
                if (!File.Exists(file) || !System.Linq.Enumerable.SequenceEqual(File.ReadAllBytes(file), png))
                {
                    File.WriteAllBytes(file, png);
                    AssetDatabase.ImportAsset(HandsGlowPath, ImportAssetOptions.ForceSynchronousImport);
                }

                return AssetDatabase.LoadAssetAtPath<Texture2D>(HandsGlowPath);
            }
            finally
            {
                Object.DestroyImmediate(made);
            }
        }

        /// <summary>A corner's weight by one of its bones, if that bone is of a hand.</summary>
        private static float Of(SkinnedMeshRenderer skin, HashSet<string> hand, int bone, float weight)
        {
            return weight > 0f && bone >= 0 && bone < skin.bones.Length && skin.bones[bone] != null && hand.Contains(skin.bones[bone].name) ? weight : 0f;
        }

        /// <summary>A face laid on the map where its corners lie on it, each pixel as white as its corners interpolated, keeping the whiter; whether any of it is of a hand.</summary>
        private static bool Raster(float[] glow, Vector2[] uv, float[] ofHand, int a, int b, int c)
        {
            if (ofHand[a] <= 0f && ofHand[b] <= 0f && ofHand[c] <= 0f)
            {
                return false;
            }

            Vector2 pa = uv[a] * HandsSide;
            Vector2 pb = uv[b] * HandsSide;
            Vector2 pc = uv[c] * HandsSide;
            float area = ((pb.x - pa.x) * (pc.y - pa.y)) - ((pc.x - pa.x) * (pb.y - pa.y));
            if (Mathf.Abs(area) < 1e-6f)
            {
                return true;
            }

            int left = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(pa.x, Mathf.Min(pb.x, pc.x))));
            int right = Mathf.Min(HandsSide - 1, Mathf.CeilToInt(Mathf.Max(pa.x, Mathf.Max(pb.x, pc.x))));
            int bottom = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(pa.y, Mathf.Min(pb.y, pc.y))));
            int top = Mathf.Min(HandsSide - 1, Mathf.CeilToInt(Mathf.Max(pa.y, Mathf.Max(pb.y, pc.y))));
            for (int y = bottom; y <= top; y++)
            {
                for (int x = left; x <= right; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                    float wa = (((pb.x - p.x) * (pc.y - p.y)) - ((pc.x - p.x) * (pb.y - p.y))) / area;
                    float wb = (((pc.x - p.x) * (pa.y - p.y)) - ((pa.x - p.x) * (pc.y - p.y))) / area;
                    float wc = 1f - wa - wb;
                    if (wa < -0.01f || wb < -0.01f || wc < -0.01f)
                    {
                        continue;
                    }

                    float value = (wa * ofHand[a]) + (wb * ofHand[b]) + (wc * ofHand[c]);
                    int at = (y * HandsSide) + x;
                    glow[at] = Mathf.Max(glow[at], value);
                }
            }

            return true;
        }

        /// <summary>The map grown by a pixel: each empty pixel takes the whitest of its four neighbours.</summary>
        private static float[] Grown(float[] glow)
        {
            float[] grown = (float[])glow.Clone();
            for (int y = 0; y < HandsSide; y++)
            {
                for (int x = 0; x < HandsSide; x++)
                {
                    int at = (y * HandsSide) + x;
                    if (glow[at] > 0f)
                    {
                        continue;
                    }

                    float most = 0f;
                    most = x > 0 ? Mathf.Max(most, glow[at - 1]) : most;
                    most = x < HandsSide - 1 ? Mathf.Max(most, glow[at + 1]) : most;
                    most = y > 0 ? Mathf.Max(most, glow[at - HandsSide]) : most;
                    most = y < HandsSide - 1 ? Mathf.Max(most, glow[at + HandsSide]) : most;
                    grown[at] = most;
                }
            }

            return grown;
        }

        /// <summary>
        /// A charge's sparks and speed lines (SeatCharge): a soft dot added to what is behind it,
        /// no colour of its own but the glow each is told, the same on the screen whatever the
        /// exposure; its dot is SeatCharge's, worked out in code.
        /// </summary>
        private static Material Charge()
        {
            Material material = Lit("FigureCharge");
            material.SetColor("_BaseColor", new Color(0f, 0f, 0f, 1f));
            material.SetTexture("_NormalMap", null);
            material.SetTexture("_MaskMap", null);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", 0f);
            material.SetFloat("_UseEmissiveIntensity", 0f);
            material.SetColor("_EmissiveColor", Color.white);
            material.SetColor("_EmissiveColorLDR", Color.white);
            material.SetFloat("_EmissiveExposureWeight", 0f);
            material.SetFloat("_ReceivesSSRTransparent", 0f);
            material.SetFloat("_TransparentWritingMotionVec", 0f);
            material.SetFloat("_EnableBlendModePreserveSpecularLighting", 0f);
            material.SetFloat("_EnableFogOnTransparent", 1f);
            material.SetFloat("_DoubleSidedEnable", 1f);
            HDMaterial.SetSurfaceType(material, true);
            // Added to what is behind it: HDRP's BlendingMode.Additive, an enum it keeps to itself.
            material.SetFloat("_BlendMode", 1f);
            HDMaterial.ValidateMaterial(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>A bonus's band round a chest (SeatCharge): its kind's colour, lit and given off as a bonus aboard is (LooseView), each band told its own.</summary>
        private static Material Band()
        {
            Material material = Lit("FigureBand");
            material.SetColor("_BaseColor", Color.white);
            material.SetTexture("_BaseColorMap", null);
            material.SetTexture("_NormalMap", null);
            material.SetTexture("_MaskMap", null);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", 0.5f);
            material.SetFloat("_UseEmissiveIntensity", 0f);
            material.SetColor("_EmissiveColor", Color.black);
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

        /// <summary>
        /// A cloth with no weave to show: a hat's ribbon of silk, a woman's stockings of lisle,
        /// a man's starched collar — seen from both sides, as its thin wings and cuffs are —;
        /// its colour all the figure's tint.
        /// </summary>
        private static Material Plain(string named, float smoothness, bool twoSided = false)
        {
            Material material = Lit(named);
            material.SetFloat("_DoubleSidedEnable", twoSided ? 1f : 0f);
            material.SetColor("_BaseColor", new Color(0.5f, 0.5f, 0.5f));
            material.SetTexture("_BaseColorMap", null);
            material.SetTexture("_NormalMap", null);
            material.SetTexture("_MaskMap", null);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", smoothness);
            HDMaterial.ValidateMaterial(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>
        /// A wool made here from the scanned herringbone (Assets/Art/Textures/tweed), a tile so
        /// many metres wide: the cap's and the braces', a long skirt's — seen from both sides,
        /// as a skirt is under its hem —, and a hat's felt, its weave too fine to tell.
        /// </summary>
        private static Material Tweed(string named, float metres, bool twoSided = false)
        {
            Material material = Lit(named);
            material.SetFloat("_DoubleSidedEnable", twoSided ? 1f : 0f);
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
