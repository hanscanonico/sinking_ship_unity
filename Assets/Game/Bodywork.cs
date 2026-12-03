using System.Collections.Generic;
using SinkingShip.Core;

namespace SinkingShip.Game
{
    /// <summary>
    /// A piece of her body worked out and not yet made a mesh (ShipDrawing.Body): its faces
    /// out of doors, indoors and for the sea's excluder. Pure arithmetic over its layout — no
    /// Unity object is touched —, so MatchView works each piece's out on a worker of its own
    /// while it makes the rest; only the meshes are made on the main thread.
    /// </summary>
    public sealed class Bodywork
    {
        public readonly MeshBuilder Open = new MeshBuilder(ShipDrawing.Paints);
        public readonly MeshBuilder Indoor = new MeshBuilder(ShipDrawing.Paints);
        public readonly MeshBuilder Unsea = new MeshBuilder(1);

        /// <summary>What each step of working it out took on its worker (LoadClock): the load's log says it.</summary>
        public readonly LoadClock.Parts Took = new LoadClock.Parts();

        public static Bodywork Of(ShipLayout layout, DrawnApart? apart, bool stairs, bool boats, bool vents, HashSet<ShipBlocker>? furnished = null)
        {
            Bodywork made = new Bodywork();
            ShipDrawing.Body(layout, made.Open, made.Indoor, made.Unsea, apart, stairs, boats, vents, furnished, made.Took.Took);
            return made;
        }
    }
}
