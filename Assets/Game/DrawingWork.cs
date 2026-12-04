using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// What her drawing works out of her on workers, apart from Unity's objects (#312): each
    /// piece's layout as it is drawn — the whole of her first, then each piece she parts into
    /// (Pieces.Drawn) —, its fittings dressed (ShipFittings), its body (Bodywork), the bulk of a
    /// large ship's load, and where its deck lights and lamps hang and the tiles its open decks
    /// are lidded in. Begun by her view for the match it draws (Begin, MatchView.BeginWorkers),
    /// or ahead, for the next match, as soon as its sinking is baked and its match made while
    /// the menu shows (Ahead, DrawingAhead). Reads only her layout, her sinking's schedule, her
    /// rules, the kit's corners, read off its meshes on the main thread first (ModelKit.Load),
    /// and what the kit has (Says).
    /// </summary>
    public sealed class DrawingWork
    {
        /// <summary>What her body leaves to the kit's models, read off the kit on the main thread: whether there is a kit, and its treads, boats, vents, furniture, gear, decks' fittings and machinery.</summary>
        public sealed class Says
        {
            public readonly bool Kit;
            public readonly bool Stairs;
            public readonly bool Boats;
            public readonly bool Vents;
            public readonly bool Furniture;
            public readonly bool Gear;
            public readonly bool Decks;
            public readonly bool Machinery;

            private Says(ModelKit? kit)
            {
                Kit = kit != null;
                Stairs = kit == null || !kit.Has(StairFittings.Tread);
                Boats = kit != null && kit.Has(BoatFittings.Boat) && kit.Has(BoatFittings.Davit);
                Vents = VentFittings.Has(kit);
                Furniture = FurnitureFittings.Has(kit);
                Gear = GearFittings.Has(kit);
                Decks = DeckFittings.Has(kit);
                Machinery = MachineryFittings.Has(kit) && LowerFittings.Has(kit);
            }

            /// <summary>What a kit has, read here, on the main thread.</summary>
            public static Says Of(ModelKit? kit)
            {
                return new Says(kit);
            }
        }

        /// <summary>Each piece's layout as it is drawn, the whole of her first.</summary>
        public readonly List<ShipLayout> Layouts;

        public readonly List<Task<Bodywork>?> Bodies = new List<Task<Bodywork>?>();
        public readonly List<Task<(Fittings Dressed, LoadClock.Parts Took)>?> Dressings = new List<Task<(Fittings Dressed, LoadClock.Parts Took)>?>();
        public readonly List<Task<List<DeckLightPlaces.Light>>?> DeckPlaces = new List<Task<List<DeckLightPlaces.Light>>?>();
        public readonly List<Task<List<Vector3[]>>?> LidTiles = new List<Task<List<Vector3[]>>?>();
        public readonly List<Task<ShipLamps.Planned>?> LampPlans = new List<Task<ShipLamps.Planned>?>();

        /// <summary>How long each piece's body took to work out, in milliseconds.</summary>
        public readonly double[] WorkedMs;

        /// <summary>Whether its work is done on threads below the frames' priority (Below), as it is ahead.</summary>
        private readonly bool _below;

        private DrawingWork(List<ShipLayout> layouts, bool below)
        {
            Layouts = layouts;
            _below = below;
            WorkedMs = new double[layouts.Count];
            foreach (ShipLayout _ in layouts)
            {
                Dressings.Add(null);
            }
        }

        /// <summary>Done once every body is worked out, every piece dressed and its deck lights, lids' tiles and lamps found.</summary>
        public Task All { get; private set; } = Task.CompletedTask;

        /// <summary>
        /// Begun for the match her view draws, on the main thread: her layouts, the pieces' cut
        /// anew for her drawing (Pieces.Drawn); each piece's fittings first, its families side by
        /// side on workers (Dress); then each piece's body, and where its deck lights and lamps
        /// hang and its lids' tiles, each on a worker (Work).
        /// </summary>
        public static DrawingWork Begin(ModelKit? kit, MatchSim sim)
        {
            int count = sim.Schedule.PieceCount();
            List<ShipLayout> layouts = new List<ShipLayout>();
            for (int index = 0; index < count; index++)
            {
                layouts.Add(index == 0 ? sim.Config.Ship : sim.Pieces.Drawn(index));
            }

            DrawingWork work = new DrawingWork(layouts, false);
            kit?.Load();
            work.Dress(kit, sim.Config.Rules);
            work.Work(Says.Of(kit), sim.Schedule, sim.Config.Rules.RailingHeight);
            return work;
        }

        /// <summary>
        /// Begun ahead for the match a baked config makes, on this thread, one below the frames'
        /// priority (DrawingAhead): her sinking's schedule made here of her config
        /// (MatchConfig.Schedule) — the match's own is made of the very same sinking, so it is
        /// the same —, her pieces cut of it as her drawing cuts them (Drawn); each piece's
        /// fittings, its families in turn (ShipFittings.Dressed), but the whole of her's, dressed
        /// ahead already (FittingsAhead) and taken as her drawing begins (Dress); each piece's
        /// body, its deck lights' and lamps' places and its lids' tiles; each on a thread of its
        /// own below the frames' priority, the bodies' runs shared out at it too
        /// (ShipDrawing.Shared). The kit's corners are read and what it has said on the main thread
        /// first.
        /// </summary>
        public static DrawingWork Ahead(ModelKit? kit, Says says, MatchConfig config)
        {
            SinkSchedule schedule = config.Schedule();
            int count = schedule.PieceCount();
            double tear = config.Sea().Tear;
            List<ShipLayout> layouts = new List<ShipLayout>();
            for (int index = 0; index < count; index++)
            {
                layouts.Add(index == 0 ? config.Ship : Drawn(config.Ship, schedule, tear, index));
            }

            DrawingWork work = new DrawingWork(layouts, true);
            BrawlRules rules = config.Rules;
            if (kit is ModelKit models)
            {
                for (int index = 1; index < count; index++)
                {
                    ShipLayout part = layouts[index];
                    work.Dressings[index] = work.Run(() => ShipFittings.Dressed(models, part, rules));
                }
            }

            work.Work(says, schedule, rules.RailingHeight);
            return work;
        }

        /// <summary>
        /// A piece of her as her drawing cuts it, before her match is made: what her match's
        /// pieces give (Pieces.Drawn) of her layout, her sinking's schedule and the sea's tear —
        /// her layout cut exactly to the piece's stretch, its decks torn back from its cuts.
        /// </summary>
        public static ShipLayout Drawn(ShipLayout ship, SinkSchedule schedule, double tear, int piece)
        {
            Vec2 ends = ship.Structure != null && schedule.PieceCount() > 1 ? PieceStructure.SpanOf(ship.Structure) : default;
            return Pieces.Cut(ship, schedule.StructureOf(piece), schedule.SpanOf(piece), ends, tear, new List<int>(), true);
        }

        /// <summary>
        /// Each piece not yet dressed dressed on workers, each family of it beside the others, into
        /// fittings of its own (ShipFittings.OnAWorker): arithmetic over its layout and the kit's
        /// corners, read off its meshes first (ModelKit.Load); appended after its lamps' when it is
        /// made, as if dressed there in turn (MatchView.Make). The whole of her taken as dressed
        /// ahead where she was, as her match was made, before her sinking was baked
        /// (FittingsAhead), which lets go of the rest. Main thread only, as her drawing begins.
        /// </summary>
        public void Dress(ModelKit? kit, BrawlRules rules)
        {
            if (kit is ModelKit models)
            {
                for (int index = 0; index < Layouts.Count; index++)
                {
                    if (Dressings[index] != null)
                    {
                        continue;
                    }

                    ShipLayout part = Layouts[index];
                    Task<(Fittings Dressed, LoadClock.Parts Took)>? ahead = FittingsAhead.Take(part);
                    if (ahead != null)
                    {
                        LoadClock.Mark("piece " + index + "'s fittings taken as dressed ahead, " + (ahead.IsCompleted ? "dressed" : "still dressing"));
                    }

                    Dressings[index] = ahead ?? ShipFittings.OnAWorker(models, part, rules);
                }
            }

            FittingsAhead.Drop();
            Gather();
        }

        /// <summary>
        /// Each piece's body begun, and where its deck lights and lamps hang and the tiles its open
        /// decks are lidded in, each on a worker: every doorway of a Titanic looked along her decks
        /// for the sky, every room looked over for where its lamps hang (ShipLamps.Plan), and
        /// every tile of her decks asked whether a room covers it, up to near half a second of the
        /// main thread a piece where it made them (#312). Arithmetic over its layout alone, asked
        /// indoors of its own (ShipDrawing.Indoors) on the worker; her lamps where her fittings'
        /// lights are where there is a kit to fit her with.
        /// </summary>
        private void Work(Says says, SinkSchedule schedule, double railing)
        {
            double[] workedMs = WorkedMs;
            for (int index = 0; index < Layouts.Count; index++)
            {
                ShipLayout part = Layouts[index];
                DrawnApart? apart = DrawnApart.Of(part, schedule);
                int at = index;
                Bodies.Add(Run(() =>
                {
                    System.Diagnostics.Stopwatch working = System.Diagnostics.Stopwatch.StartNew();
                    Bodywork made = Bodywork.Of(part, apart, says.Stairs, says.Boats, says.Vents, Furnished(part, says));
                    workedMs[at] = working.Elapsed.TotalMilliseconds;
                    return made;
                }));
            }

            bool fitted = says.Kit;
            foreach (ShipLayout part in Layouts)
            {
                DeckPlaces.Add(says.Kit ? Run(() => DeckLightPlaces.All(part, railing)) : null);
                LidTiles.Add(part.Structure == null ? null : Run(() => DeckLids.Tiles(part, ShipDrawing.Indoors(part))));
                LampPlans.Add(Run(() => ShipLamps.Plan(part, fitted)));
            }

            Gather();
        }

        /// <summary>How far on it is, for the load's log: its bodies worked out and its pieces dressed.</summary>
        public string Said()
        {
            int Done<T>(List<Task<T>?> tasks) => tasks.FindAll(task => task != null && task.IsCompleted).Count;
            int Begun<T>(List<Task<T>?> tasks) => tasks.FindAll(task => task != null).Count;
            return Layouts.Count + (Layouts.Count == 1 ? " piece" : " pieces") + ": bodies " + Done(Bodies) + " of " + Begun(Bodies)
                + " worked out, fittings " + Done(Dressings) + " of " + Begun(Dressings) + " dressed";
        }

        /// <summary>Whether any of it is still being worked out.</summary>
        public bool Working => !All.IsCompleted;

        /// <summary>All of it, once every part begun is done.</summary>
        private void Gather()
        {
            List<Task> all = new List<Task>();
            all.AddRange(Bodies.FindAll(body => body != null)!);
            all.AddRange(Dressings.FindAll(dressing => dressing != null)!);
            all.AddRange(DeckPlaces.FindAll(places => places != null)!);
            all.AddRange(LidTiles.FindAll(tiles => tiles != null)!);
            all.AddRange(LampPlans.FindAll(plan => plan != null)!);
            All = Task.WhenAll(all);
        }

        /// <summary>Work on a worker: a thread of its own below the frames' priority where it is worked out ahead (Below), else the pool's.</summary>
        private Task<T> Run<T>(Func<T> work)
        {
            return _below ? Below(work) : Task.Run(work);
        }

        /// <summary>
        /// Work on a thread of its own below the frames' priority, the bodies' runs shared out at
        /// it too (ShipDrawing.Shared): while the menu shows, its frames go first, and the work
        /// takes what the machine has left over.
        /// </summary>
        public static Task<T> Below<T>(Func<T> work)
        {
            TaskCompletionSource<T> done = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            Thread thread = new Thread(() =>
            {
                try
                {
                    done.SetResult(work());
                }
                catch (Exception failed)
                {
                    done.SetException(failed);
                }
            })
            {
                IsBackground = true,
                Name = "her drawing ahead",
                Priority = System.Threading.ThreadPriority.BelowNormal,
            };
            thread.Start();
            return done.Task;
        }

        /// <summary>The boxes of a layout its models draw, which her body leaves out: her rooms' furniture, her gear, what stands on her open decks, her machinery and her lower spaces' boxes.</summary>
        private static HashSet<ShipBlocker>? Furnished(ShipLayout layout, Says says)
        {
            if (!says.Furniture && !says.Gear && !says.Decks && !says.Machinery)
            {
                return null;
            }

            HashSet<ShipBlocker> found = says.Furniture ? FurnitureFittings.Furnished(layout) : new HashSet<ShipBlocker>();
            if (says.Furniture)
            {
                CabinFittings.Drawn(layout, found);
                ServiceFittings.Drawn(layout, found);
            }

            if (says.Gear)
            {
                GearFittings.Drawn(layout, found);
            }

            if (says.Decks)
            {
                DeckFittings.Drawn(layout, found);
            }

            if (says.Machinery)
            {
                Machinery.Drawn(layout, found);
                LowerFittings.Drawn(layout, found);
            }

            return found;
        }
    }
}
