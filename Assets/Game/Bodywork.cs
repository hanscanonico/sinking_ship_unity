using System.Collections.Generic;
using System.Threading.Tasks;
using SinkingShip.Core;

namespace SinkingShip.Game
{
    /// <summary>
    /// A piece of her body worked out and not yet made a mesh (ShipDrawing.Body): its faces
    /// out of doors, indoors and for the sea's excluder. Pure arithmetic over its layout — no
    /// Unity object is touched —, so MatchView works each piece's out on a worker of its own
    /// while it makes the rest; only the meshes are made on the main thread. A large ship's
    /// body is shared out further, run by run (BodyRun), each run on a worker of its own and
    /// appended in turn, as one builder would have drawn them.
    /// </summary>
    public sealed class Bodywork
    {
        public readonly MeshBuilder Open = new MeshBuilder(ShipDrawing.Paints);
        public readonly MeshBuilder Indoor = new MeshBuilder(ShipDrawing.Paints);
        public readonly MeshBuilder Unsea = new MeshBuilder(1);

        /// <summary>What each step of working it out took on its workers, all its runs' together (LoadClock): the load's log says it.</summary>
        public readonly LoadClock.Parts Took = new LoadClock.Parts();

        /// <summary>How many runs it was shared out in (BodyRun.Of).</summary>
        public int Runs = 1;

        /// <summary>Each run's milliseconds on its worker, in Body's order (the load's log says them).</summary>
        public readonly List<double> RunMs = new List<double>();

        /// <summary>
        /// Her shell, cells, rooms and seams it was worked out over (ShipDrawing.BodyFrame), or
        /// null for a ship with no cells: what is drawn apart of her is made over it too
        /// (StructureView.Make).
        /// </summary>
        public ShipDrawing.BodyFrame? Frame;

        /// <summary>A piece's body worked out, in the runs given or those BodyRun.Of shares it out in.</summary>
        public static Bodywork Of(ShipLayout layout, DrawnApart? apart, bool stairs, bool boats, bool vents, HashSet<ShipBlocker>? furnished = null, List<BodyRun>? runs = null)
        {
            runs ??= BodyRun.Of(layout);
            Bodywork made = new Bodywork { Runs = runs.Count };
            System.Diagnostics.Stopwatch framing = System.Diagnostics.Stopwatch.StartNew();
            ShipDrawing.BodyFrame? frame = ShipDrawing.BodyFrame.Of(layout);
            made.Frame = frame;
            made.Took.Add("her shell, cells, rooms and seams, once", framing.Elapsed.TotalMilliseconds);
            if (runs.Count == 1)
            {
                ShipDrawing.Body(layout, made.Open, made.Indoor, made.Unsea, apart, stairs, boats, vents, furnished, made.Took.Took, null, frame);
                return made;
            }

            // Each run read off the same layout and frame, which nothing changes, into builders of its own.
            List<Task<Bodywork>> drawing = new List<Task<Bodywork>>();
            foreach (BodyRun run in runs)
            {
                drawing.Add(Task.Run(() =>
                {
                    System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
                    Bodywork part = new Bodywork();
                    ShipDrawing.Body(layout, part.Open, part.Indoor, part.Unsea, apart, stairs, boats, vents, furnished, part.Took.Took, run, frame);
                    part.RunMs.Add(watch.Elapsed.TotalMilliseconds);
                    return part;
                }));
            }

            // Each run's builders let go as soon as they are appended, the joined ones given their
            // room at once: a Titanic's body is most of a gigabyte, and the managed heap never
            // gives back what it grew to.
            List<Bodywork> drawn = new List<Bodywork>(drawing.Count);
            foreach (Task<Bodywork> part in drawing)
            {
                drawn.Add(part.Result);
            }

            drawing.Clear();
            made.Open.Reserve(drawn.ConvertAll(part => part.Open));
            made.Indoor.Reserve(drawn.ConvertAll(part => part.Indoor));
            made.Unsea.Reserve(drawn.ConvertAll(part => part.Unsea));
            for (int at = 0; at < drawn.Count; at++)
            {
                made.Open.Append(drawn[at].Open);
                made.Indoor.Append(drawn[at].Indoor);
                made.Unsea.Append(drawn[at].Unsea);
                made.Took.Add(drawn[at].Took);
                made.RunMs.AddRange(drawn[at].RunMs);
                drawn[at] = null!;
            }

            return made;
        }
    }
}
