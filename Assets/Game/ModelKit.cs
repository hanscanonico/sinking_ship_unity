using System;
using System.Collections.Generic;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// The models the game dresses her with (Assets/Art/Models), as SceneAuthoring gathers
    /// them: every mesh of every .fbx, each named PART.FINISH, the material of each finish,
    /// and the sea's excluder. A part is the meshes of one name, one per finish, in the
    /// part's own space — its pivot where the game places it (tools/export_model.py). A model
    /// only dresses a form her data declares: nothing here is read for the match.
    /// </summary>
    public sealed class ModelKit : ScriptableObject
    {
        public static readonly int Finishes = Enum.GetValues(typeof(Finish)).Length;

        [SerializeField]
        [Tooltip("Every mesh of every model, named PART.FINISH.")]
        private Mesh[] meshes = Array.Empty<Mesh>();

        [SerializeField]
        [Tooltip("One material per Finish, in its order.")]
        private Material[] finishes = Array.Empty<Material>();

        [SerializeField]
        [Tooltip("HDRP's water exclusion material: the sea is not drawn over a face in it.")]
        private Material excluder = null!;

        [SerializeField]
        [Tooltip("The letters her door signs are lettered in (SignFont), baked by make scene.")]
        private SignFont? letters;

        /// <summary>The letters her door signs are lettered in, or null before make scene has baked them.</summary>
        public SignFont? Letters => letters;

        /// <summary>One mesh of a part: what it is drawn in, and its corners as the file has them.</summary>
        public sealed class Piece
        {
            public Finish Finish;
            public Mesh Mesh = null!;
            public Vector3[] Points = Array.Empty<Vector3>();
            public Vector3[] Normals = Array.Empty<Vector3>();
            public Vector4[] Tangents = Array.Empty<Vector4>();
            public Vector2[] Places = Array.Empty<Vector2>();
            public int[] Corners = Array.Empty<int>();
        }

        private Dictionary<string, List<Piece>>? _parts;

        public Material[] Materials => finishes;

        public Material Excluder => excluder;

        public Material Of(Finish finish)
        {
            return finishes[(int)finish];
        }

        /// <summary>The meshes of a part, one per finish; none for a part no model has.</summary>
        public IReadOnlyList<Piece> Part(string name)
        {
            _parts ??= Read();
            return _parts.TryGetValue(name, out List<Piece>? found) ? found : (IReadOnlyList<Piece>)Array.Empty<Piece>();
        }

        public bool Has(string name)
        {
            return Part(name).Count != 0;
        }

        /// <summary>
        /// Every part's corners read off its meshes, on the main thread, as Part reads them when
        /// first asked: so a worker may set parts down from them after (MatchView dresses a
        /// piece's fittings on one), touching no mesh.
        /// </summary>
        public void Load()
        {
            _parts ??= Read();
        }

        private Dictionary<string, List<Piece>> Read()
        {
            Dictionary<string, List<Piece>> parts = new Dictionary<string, List<Piece>>();
            foreach (Mesh mesh in meshes)
            {
                if (mesh == null)
                {
                    continue;
                }

                int dot = mesh.name.LastIndexOf('.');
                if (dot < 1 || !Enum.TryParse(mesh.name.Substring(dot + 1), out Finish finish))
                {
                    Debug.LogWarning("models: " + mesh.name + " is not named PART.FINISH");
                    continue;
                }

                string part = mesh.name.Substring(0, dot);
                if (!parts.TryGetValue(part, out List<Piece>? pieces))
                {
                    pieces = new List<Piece>();
                    parts[part] = pieces;
                }

                pieces.Add(new Piece
                {
                    Finish = finish,
                    Mesh = mesh,
                    Points = mesh.vertices,
                    Normals = mesh.normals,
                    Tangents = mesh.tangents,
                    Places = mesh.uv,
                    Corners = mesh.triangles,
                });
            }

            return parts;
        }
    }
}
