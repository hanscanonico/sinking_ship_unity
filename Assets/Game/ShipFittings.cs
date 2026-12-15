using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Threading.Tasks;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Game
{
    /// <summary>
    /// Everything a layout of hers is dressed with that never moves, but her lamps (ShipLamps
    /// hangs those as it makes them): each family set down from the layout the Fittings were
    /// made for — the whole ship's, or a piece's —, in turn (Dress), or side by side on workers
    /// and appended in the same turn (OnAWorker).
    /// </summary>
    public static class ShipFittings
    {
        /// <summary>
        /// A family of her fittings: its name, how it is set down, and whether it keeps clear of
        /// her doors' leaves (Fittings.Leaves) — dressed side by side, it is then begun once they
        /// are laid out (DoorFittings.Lay), and the rest at once.
        /// </summary>
        private sealed class Family
        {
            public readonly string Name;
            public readonly Action<Fittings> Dress;
            public readonly bool KeepsClearOfLeaves;

            public Family(string name, Action<Fittings> dress, bool keepsClearOfLeaves)
            {
                Name = name;
                Dress = dress;
                KeepsClearOfLeaves = keepsClearOfLeaves;
            }
        }

        /// <summary>Her families after her doors (DoorFittings), in the order they are set down.</summary>
        private static readonly Family[] Families =
        {
            new Family(nameof(StairFittings), StairFittings.Dress, false),
            new Family(nameof(PortFittings), PortFittings.Dress, true),
            new Family(nameof(HullGear), HullGears, false),
            new Family(nameof(MastFittings), MastFittings.Dress, false),
            new Family(nameof(BoatFittings), BoatFittings.Dress, false),
            new Family(nameof(VentFittings), VentFittings.Dress, false),
            new Family(nameof(FurnitureFittings), FurnitureFittings.Dress, false),
            new Family(nameof(CabinFittings), CabinFittings.Dress, true),
            new Family(nameof(CorridorFittings), CorridorFittings.Dress, true),
            new Family(nameof(PublicFittings), PublicFittings.Dress, true),
            new Family(nameof(ServiceFittings), ServiceFittings.Dress, true),
            new Family(nameof(RoomDressing), RoomDressing.Dress, true),
            new Family(nameof(GearFittings), GearFittings.Dress, false),
            new Family(nameof(DeckFittings), DeckFittings.Dress, false),
            new Family(nameof(MooringFittings), MooringFittings.Dress, false),
            new Family(nameof(MachineryFittings), MachineryFittings.Dress, false),
            new Family(nameof(SteamLines), SteamLines.Dress, false),
            new Family(nameof(EngineGratings), EngineGratings.Dress, false),
            new Family(nameof(HoldFittings), HoldFittings.Dress, false),
            new Family(nameof(LowerFittings), LowerFittings.Dress, false),
            new Family(nameof(VehicleFittings), VehicleFittings.Dress, false),
        };

        /// <summary>
        /// How many doorways at the least her doors are set down a run of at a time, each run on a
        /// worker of its own, and in how many runs at the most: a Titanic's doors were the dearest
        /// family of hers, two seconds and more on one worker (#312).
        /// </summary>
        public const int DoorwaysARun = 96;
        public const int DoorRuns = 12;

        /// <summary>
        /// How many of her families are dressed at once at the most where her fittings are dressed
        /// ahead (FittingsAhead): her sinking is baked on the main thread meanwhile, and every
        /// family of a Titanic dressed at once slowed it by a quarter of a second and more, where
        /// so many dressed her in five seconds, long before her drawing begins (#312).
        /// </summary>
        public const int AheadAtOnce = 4;

        /// <summary>Every family of hers set down in turn, her doors first: her rigging is RigFittings'.</summary>
        public static void Dress(Fittings fittings)
        {
            DoorFittings.Dress(fittings);
            foreach (Family family in Families)
            {
                family.Dress(fittings);
            }
        }

        /// <summary>Her stern's gear and her hull's (SternGear, HullGear), on a ship of more than one section.</summary>
        private static void HullGears(Fittings fittings)
        {
            ShipStructure? structure = fittings.Layout.Structure;
            if (structure != null && structure.Sections.Count > 1)
            {
                HullShape shell = HullShape.Of(fittings.Layout);
                SternGear.Of(fittings.Layout, shell)?.Dress(fittings);
                HullGear.Of(fittings.Layout, shell)?.Dress(fittings);
            }
        }

        /// <summary>
        /// A layout's fittings and her rigging dressed on workers, into fittings of their own: what
        /// Dress and RigFittings set down in turn, to the bit, and how long each part took. Only
        /// arithmetic over the layout and the kit's corners, read off its meshes on the main thread
        /// first (ModelKit.Load): appended after her lamps' as if set down there in turn
        /// (MatchView.Make, #312).
        ///
        /// Each family is dressed on a worker of its own, side by side, into fittings of its own
        /// sorting indoors or out over one frame of hers (Fittings.Beside), and appended in turn as
        /// each is done, what it gathered taken and not copied (Fittings.Append): her doors in runs
        /// of doorways once their leaves are laid out (DoorFittings.Lay), the families that keep
        /// clear of those leaves given them then, the rest begun at once. On one worker a Titanic's
        /// took twelve seconds, and her making waited on them (#312). At most so many of them are
        /// dressed at once where given (AheadAtOnce), the rest waiting their turn without a worker.
        /// </summary>
        public static Task<(Fittings Dressed, LoadClock.Parts Took)> OnAWorker(ModelKit kit, ShipLayout layout, BrawlRules rules, int atOnce = int.MaxValue)
        {
            return Task.Run(() =>
            {
                LoadClock.Parts took = new LoadClock.Parts();
                System.Threading.SemaphoreSlim? gate = atOnce < int.MaxValue ? new System.Threading.SemaphoreSlim(Math.Max(1, atOnce)) : null;
                ShipDrawing.BodyFrame? frame = ShipDrawing.BodyFrame.Bare(layout);
                Fittings dressed = new Fittings(kit, layout, frame);
                took.Took("her cells");

                // What keeps clear of no leaf begun at once, her rigging last.
                Task<(Fittings Into, double Ms)>?[] families = new Task<(Fittings Into, double Ms)>?[Families.Length + 1];
                for (int at = 0; at < Families.Length; at++)
                {
                    if (!Families[at].KeepsClearOfLeaves)
                    {
                        Action<Fittings> dress = Families[at].Dress;
                        families[at] = Begun(dressed.BesideUnlaid(ShipDrawing.Indoors(layout, frame)), dress, gate);
                    }
                }

                families[Families.Length] = Begun(dressed.BesideUnlaid(ShipDrawing.Indoors(layout, frame)), into => RigFittings.Dress(into, rules), gate);

                // Her doors' leaves laid out, where she keeps them as her doors set them down in turn;
                // then her doors a run of doorways at a time, and what keeps clear of her leaves.
                DoorFittings.Laid? laid = DoorFittings.Lay(dressed);
                List<Task<(Fittings Into, double Ms)>> doors = new List<Task<(Fittings Into, double Ms)>>();
                if (laid != null)
                {
                    dressed.Leaves.AddRange(laid.Leaves);
                    dressed.LeavesAt.AddRange(laid.LeavesAt);
                    int count = laid.Doorways.Count;
                    int runs = Math.Max(1, Math.Min(DoorRuns, count / DoorwaysARun));
                    for (int run = 0; run < runs; run++)
                    {
                        int from = count * run / runs;
                        int to = count * (run + 1) / runs;
                        doors.Add(Begun(dressed.Beside(ShipDrawing.Indoors(layout, frame)), into => DoorFittings.Dress(into, laid, from, to), gate));
                    }
                }

                for (int at = 0; at < Families.Length; at++)
                {
                    if (Families[at].KeepsClearOfLeaves)
                    {
                        families[at] = Begun(dressed.Beside(ShipDrawing.Indoors(layout, frame)), Families[at].Dress, gate);
                    }
                }

                took.Took("her doors' leaves laid out");

                // Each appended in turn as it is done, what it gathered taken whole.
                CultureInfo plain = CultureInfo.InvariantCulture;
                StringBuilder each = new StringBuilder();
                double doorsMs = 0.0;
                foreach (Task<(Fittings Into, double Ms)> door in doors)
                {
                    (Fittings into, double ms) = door.GetAwaiter().GetResult();
                    dressed.Append(into);
                    doorsMs += ms;
                }

                each.Append(nameof(DoorFittings)).Append(" in ").Append(doors.Count).Append(doors.Count == 1 ? " run " : " runs ")
                    .Append(doorsMs.ToString("F0", plain)).Append(" ms");
                for (int at = 0; at < families.Length; at++)
                {
                    (Fittings into, double ms) = families[at]!.GetAwaiter().GetResult();
                    dressed.Append(into);
                    each.Append(", ").Append(at < Families.Length ? Families[at].Name : nameof(RigFittings)).Append(' ').Append(ms.ToString("F0", plain)).Append(" ms");
                }

                took.Took("her families side by side, appended in turn (" + each + ")");
                return (dressed, took);
            });
        }

        /// <summary>
        /// A layout's fittings and her rigging dressed in turn on the thread asking, into fittings
        /// of their own, and how long that took: what OnAWorker sets down side by side, to the bit,
        /// on one thread. Her drawing worked out ahead while the menu shows dresses each of her
        /// pieces so, on a thread of its own below the frames' priority (DrawingWork.Ahead): the
        /// menu has time, and her families side by side at the frames' would take its cores.
        /// </summary>
        public static (Fittings Dressed, LoadClock.Parts Took) Dressed(ModelKit kit, ShipLayout layout, BrawlRules rules)
        {
            LoadClock.Parts took = new LoadClock.Parts();
            Fittings dressed = new Fittings(kit, layout);
            took.Took("her cells");
            Dress(dressed);
            RigFittings.Dress(dressed, rules);
            took.Took("her families in turn");
            return (dressed, took);
        }

        /// <summary>
        /// A family set down on a worker of its own into fittings of its own, and how long it took
        /// there: once the gate lets it through where there is one, waiting without a worker.
        /// </summary>
        private static Task<(Fittings Into, double Ms)> Begun(Fittings into, Action<Fittings> dress, System.Threading.SemaphoreSlim? gate)
        {
            if (gate == null)
            {
                return Task.Run(() =>
                {
                    Stopwatch watch = Stopwatch.StartNew();
                    dress(into);
                    return (into, watch.Elapsed.TotalMilliseconds);
                });
            }

            return Task.Run(async () =>
            {
                await gate.WaitAsync().ConfigureAwait(false);
                try
                {
                    Stopwatch watch = Stopwatch.StartNew();
                    dress(into);
                    return (into, watch.Elapsed.TotalMilliseconds);
                }
                finally
                {
                    gate.Release();
                }
            });
        }
    }
}
