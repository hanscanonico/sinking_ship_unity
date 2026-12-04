using UnityEngine;
using UnityEngine.Rendering;

namespace SinkingShip.Game
{
    /// <summary>
    /// A node that draws a mesh, its renderer blending no light probes (NoProbes): every mesh of
    /// hers is drawn from one made here.
    /// </summary>
    public static class MeshNode
    {
        /// <summary>A node of a name with a mesh filter and a renderer that blends no light probes.</summary>
        public static GameObject Made(string name)
        {
            GameObject made = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            NoProbes(made.GetComponent<MeshRenderer>());
            return made;
        }

        /// <summary>
        /// Has a renderer blend no light probes. Her light probe system is HDRP's probe volumes,
        /// and with them on her lit shader reads the volumes — with none baked, the sky's ambient
        /// probe — and never a renderer's own probe (HDRP's SampleBakedGI); but the GPU Resident
        /// Drawer works one out for every renderer that blends them as it is drawn anew: the
        /// frames that drew the eye's room mirrored spent up to a quarter of a second of the job
        /// threads' time on probes nothing read (#312).
        /// </summary>
        public static void NoProbes(Renderer drawn)
        {
            drawn.lightProbeUsage = LightProbeUsage.Off;
        }
    }
}
