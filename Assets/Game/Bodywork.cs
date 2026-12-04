using System;
using System.Collections.Generic;
using SinkingShip.Core;

namespace SinkingShip.Game
{
    /// <summary>
    /// A piece of her body worked out and not yet made a mesh (ShipDrawing.Body): its faces
    /// out of doors, indoors and for the sea's excluder. Pure arithmetic over its layout — no
    /// Unity object is touched —, so MatchView works each piece's out on a worker of its own
    /// while it makes the rest; only the meshes are made on the main thread. A large ship's
    /// body is shared out further, in runs (BodyRun) that workers take one after another, the
    /// dearest first, each drawn into builders of its own and appended in turn, as one builder
    /// would have drawn them.
    /// </summary>
    public sealed class Bodywork
    {
        public readonly MeshBuilder Open = new MeshBuilder(ShipDrawing.Paints);
        public readonly MeshBuilder Indoor = new MeshBuilder(ShipDrawing.Paints);
        public readonly MeshBuilder Unsea = new MeshBuilder(1);

        /// <summary>What each step of working it out took on its workers, all its runs' together (LoadClock): the load's log says it.</summary>
        public readonly LoadClock.Parts Took = new LoadClock.Parts();

        /// <summary>How many workers drew it: one for a body drawn whole.</summary>
        public int Runs = 1;

        /// <summary>Each worker's milliseconds drawing its runs, in the order they joined (the load's log says them): how evenly her body was shared out.</summary>
        public readonly List<double> RunMs = new List<double>();

        /// <summary>
        /// Her shell, cells, rooms and seams it was worked out over (ShipDrawing.BodyFrame), or
        /// null for a ship with no cells: what is drawn apart of her is made over it too
        /// (StructureView.Make).
        /// </summary>
        public ShipDrawing.BodyFrame? Frame;

        /// <summary>
        /// A piece's body worked out, in the runs given or those BodyRun.Of shares it out in:
        /// each worker, this thread among them, takes the dearest run left (BodyRun.Weight) as it
        /// is free, so the last to finish is short whatever else the machine is doing, and draws
        /// it sorted as it set itself up once (ShipDrawing.Sorting).
        /// </summary>
        public static Bodywork Of(ShipLayout layout, DrawnApart? apart, bool stairs, bool boats, bool vents, HashSet<ShipBlocker>? furnished = null, List<BodyRun>? runs = null)
        {
            runs ??= BodyRun.Of(layout);
            Bodywork made = new Bodywork();
            System.Diagnostics.Stopwatch framing = System.Diagnostics.Stopwatch.StartNew();
            ShipDrawing.BodyFrame? frame = ShipDrawing.BodyFrame.Of(layout);
            made.Frame = frame;
            made.Took.Add("her shell, cells, rooms and seams, once", framing.Elapsed.TotalMilliseconds);
            if (runs.Count == 1)
            {
                ShipDrawing.Body(layout, made.Open, made.Indoor, made.Unsea, apart, stairs, boats, vents, furnished, made.Took.Took, runs[0], frame);
                made.ChunkAhead();
                return made;
            }

            // The dearest first; of two as dear, the earlier in Body's order.
            int[] order = new int[runs.Count];
            for (int at = 0; at < order.Length; at++)
            {
                order[at] = at;
            }

            Array.Sort(order, (one, other) => runs[other].Weight != runs[one].Weight ? runs[other].Weight.CompareTo(runs[one].Weight) : one.CompareTo(other));

            // Each run read off the same layout and frame, which nothing changes, into builders of its own.
            Bodywork?[] drawn = new Bodywork?[runs.Count];
            int workers = Math.Min(runs.Count, Math.Max(1, Environment.ProcessorCount));
            double[] busy = new double[workers];
            int joined = -1;
            ShipDrawing.Shared(order.Length, () =>
            {
                int worker = System.Threading.Interlocked.Increment(ref joined);
                return new Worker { Index = worker, Watch = new System.Diagnostics.Stopwatch() };
            }, (worker, at) =>
            {
                worker.Watch.Start();
                double setUp = 0.0;
                if (worker.Sorting == null && frame != null)
                {
                    long from = System.Diagnostics.Stopwatch.GetTimestamp();
                    worker.Sorting = ShipDrawing.Sorting.Of(layout, frame);
                    setUp = (System.Diagnostics.Stopwatch.GetTimestamp() - from) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                }

                Bodywork part = new Bodywork();
                ShipDrawing.Body(layout, part.Open, part.Indoor, part.Unsea, apart, stairs, boats, vents, furnished, part.Took.Took, runs[order[at]], frame, worker.Sorting);
                part.Took.Add("rooms' linings", setUp);
                drawn[order[at]] = part;
                worker.Watch.Stop();
                if (worker.Index < busy.Length)
                {
                    busy[worker.Index] = worker.Watch.Elapsed.TotalMilliseconds;
                }
            });

            // Each run's builders let go as soon as they are appended, the joined ones given their
            // room at once: a Titanic's body is most of a gigabyte, and the managed heap never
            // gives back what it grew to.
            made.Open.Reserve(Array.ConvertAll(drawn, part => part!.Open));
            made.Indoor.Reserve(Array.ConvertAll(drawn, part => part!.Indoor));
            made.Unsea.Reserve(Array.ConvertAll(drawn, part => part!.Unsea));
            for (int at = 0; at < drawn.Length; at++)
            {
                made.Open.Append(drawn[at]!.Open);
                made.Indoor.Append(drawn[at]!.Indoor);
                made.Unsea.Append(drawn[at]!.Unsea);
                made.Took.Add(drawn[at]!.Took);
                drawn[at] = null;
            }

            made.Runs = Math.Min(workers, joined + 1);
            for (int worker = 0; worker < made.Runs; worker++)
            {
                made.RunMs.Add(busy[worker]);
            }

            made.ChunkAhead();
            return made;
        }

        /// <summary>
        /// The stretches her meshes are cut into (MeshBuilder.ChunkAhead), worked out here, each
        /// builder's on a worker of its own, for MatchView only to make the meshes (#312): her
        /// stretches are her fittings' (Fittings.Along, Fittings.Deck).
        /// </summary>
        private void ChunkAhead()
        {
            System.Diagnostics.Stopwatch chunking = System.Diagnostics.Stopwatch.StartNew();
            System.Threading.Tasks.Parallel.Invoke(
                () => Open.ChunkAhead(Fittings.Along, Fittings.Deck),
                () => Indoor.ChunkAhead(Fittings.Along, Fittings.Deck),
                () => Unsea.ChunkAhead(Fittings.Along, Fittings.Deck));
            Took.Add("her meshes' stretches", chunking.Elapsed.TotalMilliseconds);
        }

        /// <summary>One worker drawing runs of a body: its own sorting, set up at its first run, and the time it has spent drawing.</summary>
        private sealed class Worker
        {
            public int Index;
            public ShipDrawing.Sorting? Sorting;
            public System.Diagnostics.Stopwatch Watch = null!;
        }
    }
}
