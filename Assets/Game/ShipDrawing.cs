using System;
using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// A ship's meshes, generated from her ShipLayout and nothing else (D6): a plank top on
    /// every platform over a painted underside, treads up every ramp, a box or a cylinder for
    /// every blocker — her walls among them, the gaps between them her doorways —, a ladder
    /// down her side from every boarding ladder, and her shell (HullDrawing); each face in
    /// the paint of what it is (ShipPaint), and inside her in the lining of the room it looks into (Line). In her own
    /// space, in Unity's axes (Axes). Drawn only: the sim never reads a mesh, and no collider
    /// is made of one.
    /// </summary>
    public static class ShipDrawing
    {
        public const int Paints = 24;

        /// <summary>A deck's planks and the plating under them, together.</summary>
        public const float DeckThickness = 0.1f;

        /// <summary>A blocker with a deck standing on it stops this far short of its top, so the deck shows (Decked).</summary>
        public const float BlockerShort = 0.06f;

        /// <summary>A blocker's box lower than this is deck gear — a hatch, a coaming, a bench — not a wall.</summary>
        public const float GearHeight = 1.2f;

        /// <summary>A prop's box is this share of its radius to a side: a square within its circle.</summary>
        public const double CrateSide = 0.85;
        public const string Lifebuoy = "lifebuoy";

        /// <summary>How far inside her shell a corner that stood past it is drawn.</summary>
        public const float ShellInset = 0.08f;

        public const float StepRise = 0.2f;
        public const float TreadThickness = 0.04f;
        public const float StringerDepth = 0.25f;
        public const float RailThickness = 0.045f;
        public const float PostSpacing = 1.5f;

        /// <summary>The share of a funnel's height, from its top, that is black.</summary>
        public const float FunnelTop = 0.2f;

        /// <summary>A face looks this far up or down at the least to be a floor or a deckhead.</summary>
        public const float Level = 0.7f;
        public const float LadderThickness = 0.05f;
        public const float RungSpacing = 0.35f;

        /// <summary>How far a ladder hangs under its deck when her freeboard does not say.</summary>
        public const float LadderDraft = 2.0f;

        /// <summary>A funnel is a cylinder at least this wide; a narrower one is a mast or a post.</summary>
        public const float FunnelRadius = 0.5f;

        /// <summary>
        /// Her body — everything but her railings — into three builders: open, the faces that
        /// look at the open air; indoor, those that look into one of her cells, which the sky
        /// does not light; and excluder, a copy of the indoor ones, which the sea is not drawn
        /// over. A ship with no structure has no cells, and is all open. What is drawn apart —
        /// a deck that collapses, a funnel — is left out (StructureView draws it), and her
        /// stairs — and their flights' stepped side rails, which the stairs' handrails stand
        /// for —, her boats and her ventilators too where their models are drawn for them
        /// (StairFittings, BoatFittings, VentFittings), and the boxes furnished given (FurnitureFittings).
        /// Given a run, only that run of her body is drawn (BodyRun, Bodywork), sorted as the
        /// sorting given sorts or as one made for it; given took, each step's name is told it as
        /// the step is done (LoadClock).
        /// </summary>
        public static void Body(
            ShipLayout layout,
            MeshBuilder open,
            MeshBuilder indoor,
            MeshBuilder excluder,
            DrawnApart? apart = null,
            bool stairs = true,
            bool boats = false,
            bool vents = false,
            ISet<ShipBlocker>? furnished = null,
            Action<string>? took = null,
            BodyRun? run = null,
            BodyFrame? frame = null,
            Sorting? sorting = null)
        {
            run ??= BodyRun.Whole;
            MeshBuilder mesh = open;
            frame ??= BodyFrame.Of(layout);
            took?.Invoke("shell, cells and seams");
            sorting ??= Sorting.Of(layout, frame);
            sorting?.Set(mesh, indoor, excluder);

            // Her decks, deckheads and walls cut where a house's wall parts a room from the open air (Seams).
            mesh.Seams = frame?.Seams;
            took?.Invoke("rooms' linings");
            for (int index = run.PlatformsFrom; index < Math.Min(run.PlatformsTo, layout.Platforms.Count); index++)
            {
                ShipPlatform platform = layout.Platforms[index];
                if (apart == null || !apart.Platforms.Contains(platform))
                {
                    Platform(mesh, platform);
                }
            }

            took?.Invoke("decks");
            if (sorting != null && run.BeamsFrom < Math.Min(run.BeamsTo, layout.Rooms.Count))
            {
                DeckheadBeams.Draw(mesh, DeckheadBeams.Of(layout, sorting.Linings, sorting.Cells, apart, run.BeamsFrom, run.BeamsTo, sorting.Neighbourhood));
                took?.Invoke("beams");
            }

            if (sorting != null && run.CornicesFrom < Math.Min(run.CornicesTo, layout.Rooms.Count))
            {
                Cornices.Draw(mesh, Cornices.Of(layout, sorting.Linings, sorting.Cells, mesh.Indoors, apart, run.CornicesFrom, run.CornicesTo, sorting.Neighbourhood));
                took?.Invoke("cornices");
            }

            foreach (ShipRamp ramp in layout.Ramps)
            {
                if (stairs && run.Stairs)
                {
                    Stair(mesh, ramp);
                }
            }

            took?.Invoke("stairs");

            for (int index = run.BlockersFrom; index < Math.Min(run.BlockersTo, layout.Blockers.Count); index++)
            {
                ShipBlocker blocker = layout.Blockers[index];
                if ((apart == null || !apart.Blockers.Contains(blocker)) && !(boats && BoatFittings.IsBoat(layout, blocker)) && !(vents && VentFittings.IsVent(blocker))
                    && (furnished == null || !furnished.Contains(blocker)) && (stairs || !StairFittings.IsSideRail(layout, blocker)))
                {
                    Blocker(mesh, layout, blocker);
                    HouseTrim.Trim(mesh, layout, blocker, (int)ShipPaint.Steel, (int)ShipPaint.Tread, (int)ShipPaint.House, frame?.Lights);
                }
            }

            took?.Invoke("walls and blocks");
            if (!run.Ladders && run.LoftsFrom >= run.LoftsTo && !run.Stern)
            {
                return;
            }

            // Her ladders hang outside her shell, and her shell is where it is.
            mesh.Seams = null;
            mesh.Fit = null;
            mesh.Outdoors = true;
            for (int index = 0; run.Ladders && index < layout.Ladders.Count; index++)
            {
                Ladder(mesh, layout, layout.Ladders[index]);
            }

            took?.Invoke("ladders");
            mesh.Outdoors = false;
            if (frame != null)
            {
                HullShape shape = frame.Shell;
                HullDrawing.Into(mesh, layout, shape, run.LoftsFrom, run.LoftsTo, BodyRun.LoftShares, run.Stern);
                if (run.Stern)
                {
                    mesh.Outdoors = true;
                    SternGear.Of(layout, shape)?.Draw(mesh);
                    HullGear.Of(layout, shape)?.Draw(mesh);
                    HeadKnee.Draw(mesh, shape, layout.Structure!.WaterlineY);
                    mesh.Outdoors = false;
                }

                took?.Invoke("hull");
            }
        }

        /// <summary>A deck: a plank top over a painted underside, DeckThickness deep under its height.</summary>
        public static void Platform(MeshBuilder mesh, ShipPlatform platform)
        {
            Rect2 area = platform.Area;
            mesh.Box(
                (int)ShipPaint.Ceiling,
                (int)ShipPaint.Deck,
                Axes.Point(area.Position.X, platform.Height - DeckThickness, area.Position.Y),
                Axes.Point(area.End.X, platform.Height, area.End.Y));
        }

        /// <summary>
        /// Sets a builder of a part of her drawn apart to sort its faces as Body sorts hers —
        /// into those looking into a cell, and a copy of those for the sea's excluder — and to
        /// bring its corners in onto her shell, over her frame (BodyFrame.Of, once for all her
        /// parts: it is most of a second of a Titanic's). Nothing for a ship with no cells.
        /// </summary>
        public static void Inside(ShipLayout layout, MeshBuilder open, MeshBuilder indoor, MeshBuilder excluder, BodyFrame? frame)
        {
            if (frame == null || layout.Structure == null || layout.Structure.Sections.Count < 2)
            {
                return;
            }

            Sorting.Of(layout, frame)!.Set(open, indoor, excluder);
            open.Seams = frame.Seams;
        }

        /// <summary>
        /// What every run of one piece's body shares (Body, BodyRun): her drawn shell, her cells,
        /// her rooms' space and the seams her walls cut her faces at (Seams), worked out once —
        /// none of it changed once made, so read by the runs' workers at once, where each worker
        /// keeps its own sorting and linings (Sorting), which remember what they were asked. Null
        /// for a ship with no cells.
        /// </summary>
        public sealed class BodyFrame
        {
            public HullShape Shell = null!;
            public CellMap Cells = null!;
            public RoomSpace Rooms = null!;
            public Action<Vector3, Vector3, Vector3, List<float>, List<float>>? Seams;

            /// <summary>Her port lights and windows, as the trim of her houses' walls keeps clear of them (HouseTrim.PortLights): worked out once, where every face of those walls split her portholes afresh (#312).</summary>
            public HouseTrim.PortLights? Lights;

            /// <summary>How many runs of her blockers her seams are found in, on workers at once.</summary>
            public const int SeamRuns = 64;

            /// <summary>
            /// Her drawn shell, her cells and her rooms' space, and no seams: what her fittings'
            /// families share, each sorting indoors or out over it with eaves of its own (Indoors,
            /// ShipFittings). Null for a ship with no cells.
            /// </summary>
            public static BodyFrame? Bare(ShipLayout layout)
            {
                if (layout.Structure == null || layout.Structure.Sections.Count < 2)
                {
                    return null;
                }

                return new BodyFrame { Shell = HullShape.Of(layout), Cells = new CellMap(layout.Structure, true), Rooms = new RoomSpace(layout) };
            }

            public static BodyFrame? Of(ShipLayout layout)
            {
                if (layout.Structure == null || layout.Structure.Sections.Count < 2)
                {
                    return null;
                }

                BodyFrame frame = new BodyFrame { Shell = HullShape.Of(layout), Cells = new CellMap(layout.Structure, true), Rooms = new RoomSpace(layout) };

                // Her walls asked of in runs on workers at once, each worker sorting with eaves of
                // its own, and the seams gathered in her layout's order, as one sorting finds them
                // (#312): most of a second of a Titanic's on one.
                int blockers = layout.Blockers.Count;
                int runs = Math.Max(1, Math.Min(SeamRuns, blockers / 64));
                List<Seam>[] found = new List<Seam>[runs];
                Shared(runs, () => Indoors(layout, null, frame)!, (indoors, run) =>
                {
                    List<Seam> seams = new List<Seam>();
                    SeamsOf(layout, indoors, blockers * run / runs, blockers * (run + 1) / runs, seams);
                    found[run] = seams;
                });

                List<Seam> all = new List<Seam>();
                foreach (List<Seam> seams in found)
                {
                    all.AddRange(seams);
                }

                frame.Seams = Cutting(all);
                frame.Lights = new HouseTrim.PortLights(layout.Structure);
                return frame;
            }
        }

        /// <summary>
        /// How a worker's builders sort her faces indoors or out and coat those inside her, over
        /// her frame (Indoors, Line), set on each builder it draws into (Set) as Body sets one: a
        /// worker's own, since what it remembers of what it is asked — the walls round a cell
        /// under her eaves, each room's lining and deckhead, the cell of the last point it found
        /// indoors — it keeps as it goes, so each run a worker draws after its first finds it set
        /// up (Bodywork, #312). Null for a ship with no cells.
        /// </summary>
        public sealed class Sorting
        {
            /// <summary>Her rooms' linings and her cells, as her beams and cornices are worked out over them.</summary>
            public readonly RoomLining Linings;
            public readonly CellMap Cells;

            /// <summary>A builder that draws nothing, set as Body sets the builders it draws into.</summary>
            private readonly MeshBuilder _set = new MeshBuilder(0);

            private readonly ShipLayout _layout;
            private Neighbourhood? _neighbourhood;

            /// <summary>What stands near each of her rooms, as her beams and cornices find it: this worker's, made when first asked for and kept for every run it draws (Neighbourhood, #312).</summary>
            public Neighbourhood Neighbourhood => _neighbourhood ??= new Neighbourhood(_layout);

            private Sorting(ShipLayout layout, BodyFrame frame)
            {
                _layout = layout;
                HullShape shell = frame.Shell;
                LastDrawn last = new LastDrawn();
                _set.Indoors = Indoors(layout, last, frame);
                (Linings, Cells) = Line(layout, _set, last, frame)!.Value;
                _set.Fit = point => Fitted(shell, point);
            }

            public static Sorting? Of(ShipLayout layout, BodyFrame? frame)
            {
                return frame == null || layout.Structure == null || layout.Structure.Sections.Count < 2 ? null : new Sorting(layout, frame);
            }

            /// <summary>Sets a builder to sort its faces into indoor and a copy of those into excluder, coated by the rooms they look into, its corners brought in onto her shell.</summary>
            public void Set(MeshBuilder open, MeshBuilder indoor, MeshBuilder excluder)
            {
                open.Indoors = _set.Indoors;
                open.Coat = _set.Coat;
                open.Dado = _set.Dado;
                open.DadoRail = _set.DadoRail;
                open.Indoor = indoor;
                open.Excluder = excluder;
                open.Fit = _set.Fit;
            }
        }

        /// <summary>
        /// How many of the machine's threads at the most, by the share of them, a body's runs are
        /// shared out between below the frames' priority, as her drawing worked out ahead while
        /// the menu shows (DrawingWork.Below): on every one of them, a Titanic's three bodies
        /// worked out at once held the menu to stutters (#312).
        /// </summary>
        public const int BelowShare = 4;

        /// <summary>
        /// Work of count runs shared out between as many workers at once as the machine has
        /// threads, each taking the next run to be done as it is free and each set up once
        /// (setUp): this thread one of them, so it goes on however busy the rest of the machine
        /// is, and a helper the pool starts late finds nothing left and is not waited for. The
        /// helpers work at this thread's priority: below the frames' where it is, as her drawing
        /// worked out ahead while the menu shows (DrawingWork.Below), and then a share of the
        /// machine's threads only (BelowShare). Returns once every run is done; a run that failed
        /// is thrown again then.
        /// </summary>
        public static void Shared<T>(int count, Func<T> setUp, Action<T, int> work)
        {
            System.Threading.ThreadPriority priority = System.Threading.Thread.CurrentThread.Priority;
            int next = -1;
            int done = 0;
            Exception? failed = null;
            object gate = new object();
            void Work()
            {
                T state = default!;
                bool set = false;
                for (int run = System.Threading.Interlocked.Increment(ref next); run < count; run = System.Threading.Interlocked.Increment(ref next))
                {
                    try
                    {
                        if (!set)
                        {
                            state = setUp();
                            set = true;
                        }

                        work(state, run);
                    }
                    catch (Exception thrown)
                    {
                        System.Threading.Interlocked.CompareExchange(ref failed, thrown, null);
                    }

                    lock (gate)
                    {
                        if (++done == count)
                        {
                            System.Threading.Monitor.PulseAll(gate);
                        }
                    }
                }
            }

            int width = priority < System.Threading.ThreadPriority.Normal ? Math.Max(1, Environment.ProcessorCount / BelowShare) : Environment.ProcessorCount;
            int helpers = Math.Min(count, width) - 1;
            for (int helper = 0; helper < helpers; helper++)
            {
                System.Threading.Tasks.Task.Run(() => AtPriority(priority, Work));
            }

            Work();
            lock (gate)
            {
                while (done < count)
                {
                    System.Threading.Monitor.Wait(gate);
                }
            }

            if (failed != null)
            {
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failed).Throw();
            }
        }

        /// <summary>Work done on a pool's thread at a priority, the thread handed back to the pool at its own; at its own where it cannot be set.</summary>
        private static void AtPriority(System.Threading.ThreadPriority priority, Action work)
        {
            System.Threading.Thread thread = System.Threading.Thread.CurrentThread;
            System.Threading.ThreadPriority own = thread.Priority;
            bool set = false;
            if (own != priority)
            {
                try
                {
                    thread.Priority = priority;
                    set = true;
                }
                catch (System.Threading.ThreadStateException)
                {
                }
            }

            try
            {
                work();
            }
            finally
            {
                if (set)
                {
                    thread.Priority = own;
                }
            }
        }

        /// <summary>A wall is a box at least this high — a house's plating, or a block of hers as the casing aft of her verandah café —; a face of it parts indoors from out where points this far either side of it are sorted apart, asked at most every SeamEvery along it.</summary>
        public const double SeamHigh = 1.0;
        public const double SeamProbe = 0.05;
        public const double SeamEvery = 2.0;

        /// <summary>How far over or under a wall's top or foot a face is cut at the wall's seam: a deck on it, the deckhead over it.</summary>
        public const float SeamReach = DeckThickness + 0.05f;

        /// <summary>A face of a wall of hers that parts what is indoors from the open air: its plane, where it runs, and how high.</summary>
        private readonly struct Seam
        {
            /// <summary>The Unity axis the plane stands across (0 x, 2 z), and where on it.</summary>
            public readonly int Axis;
            public readonly float At;

            /// <summary>Its span along the other level axis, and its foot and top.</summary>
            public readonly float From;
            public readonly float To;
            public readonly float Low;
            public readonly float High;

            public Seam(int axis, float at, float from, float to, float low, float high)
            {
                Axis = axis;
                At = at;
                From = from;
                To = to;
                Low = low;
                High = high;
            }
        }

        /// <summary>
        /// Where her faces are cut (MeshBuilder.Seams): along each face of a wall of hers that
        /// parts a cell's inside from the open air — what lies a hair inside the wall is sorted
        /// with the room it walls, so it is the wall's outside face —, on the decks it stands on,
        /// under the deckheads over it and across the walls it meets. Null where nothing is sorted.
        /// </summary>
        public static Action<Vector3, Vector3, Vector3, List<float>, List<float>>? Seams(ShipLayout layout, Func<Vector3, bool>? indoors)
        {
            if (indoors == null)
            {
                return null;
            }

            List<Seam> seams = new List<Seam>();
            SeamsOf(layout, indoors, 0, layout.Blockers.Count, seams);
            return Cutting(seams);
        }

        /// <summary>The seams of her blockers from and short of two numbers in her layout (Seams), added to seams in its order.</summary>
        private static void SeamsOf(ShipLayout layout, Func<Vector3, bool> indoors, int from, int to, List<Seam> seams)
        {
            for (int index = from; index < to; index++)
            {
                ShipBlocker wall = layout.Blockers[index];
                Rect2 area = wall.Area;
                double high = wall.Top - wall.Bottom;
                if (wall.Shape != ShipBlocker.BlockerShape.Box || high < SeamHigh)
                {
                    continue;
                }

                // Each of its four faces: two across her (constant x), two along her (constant z).
                double y = wall.Bottom + (high * 0.5);
                foreach (bool acrossHer in new[] { true, false })
                {
                    double thick = acrossHer ? area.Size.X : area.Size.Y;
                    double length = acrossHer ? area.Size.Y : area.Size.X;
                    double start = acrossHer ? area.Position.Y : area.Position.X;
                    double inner = Math.Min(SeamProbe, thick * 0.5);
                    int samples = Math.Max(1, (int)Math.Ceiling(length / SeamEvery));
                    foreach (double outward in new[] { -1.0, 1.0 })
                    {
                        double face = outward < 0.0 ? (acrossHer ? area.Position.X : area.Position.Y) : (acrossHer ? area.End.X : area.End.Y);
                        bool parts = false;
                        for (int sample = 0; sample < samples && !parts; sample++)
                        {
                            double along = start + (length * (sample + 0.5) / samples);
                            Vec3 within = acrossHer ? new Vec3(face - (outward * inner), y, along) : new Vec3(along, y, face - (outward * inner));
                            Vec3 past = acrossHer ? new Vec3(face + (outward * SeamProbe), y, along) : new Vec3(along, y, face + (outward * SeamProbe));
                            parts = indoors(Axes.Point(within)) != indoors(Axes.Point(past));
                        }

                        if (!parts)
                        {
                            continue;
                        }

                        Vector3 one = Axes.Point(acrossHer ? new Vec3(face, wall.Bottom, area.Position.Y) : new Vec3(area.Position.X, wall.Bottom, face));
                        Vector3 two = Axes.Point(acrossHer ? new Vec3(face, wall.Top, area.End.Y) : new Vec3(area.End.X, wall.Top, face));
                        int axis = Mathf.Abs(one.x - two.x) < 1e-4f ? 0 : 2;
                        int other = 2 - axis;
                        seams.Add(new Seam(axis, one[axis], Mathf.Min(one[other], two[other]), Mathf.Max(one[other], two[other]), Mathf.Min(one.y, two.y), Mathf.Max(one.y, two.y)));
                    }
                }
            }
        }

        /// <summary>Faces cut at seams found (Seams), in her layout's order; null for none.</summary>
        private static Action<Vector3, Vector3, Vector3, List<float>, List<float>>? Cutting(List<Seam> seams)
        {
            if (seams.Count == 0)
            {
                return null;
            }

            // Each Unity axis's seams in order along it, for the few an edge crosses to be found at once.
            Seam[][] byAxis = new Seam[3][];
            foreach (int axis in new[] { 0, 2 })
            {
                List<Seam> mine = seams.FindAll(seam => seam.Axis == axis);
                mine.Sort((one, two) => one.At.CompareTo(two.At));
                byAxis[axis] = mine.ToArray();
            }

            return (corner, across, up, columns, rows) =>
            {
                Cuts(byAxis, corner, across, up, columns);
                Cuts(byAxis, corner, up, across, rows);
            };
        }

        /// <summary>How far past the end of a face a seam's run may stop and still cut it: a wall meeting another at its corner.</summary>
        public const float SeamTouch = 0.01f;

        /// <summary>The shares of the way along a level edge from a corner the seams cross it at, added to cuts, where the face the edge and its other edge span lies across a seam's run.</summary>
        private static void Cuts(Seam[][] byAxis, Vector3 corner, Vector3 edge, Vector3 side, List<float> cuts)
        {
            int axis = Mathf.Abs(edge.x) >= Mathf.Abs(edge.z) ? 0 : 2;
            float run = edge[axis];
            if (Mathf.Abs(run) < 1e-4f || Mathf.Abs(edge.y) > Mathf.Abs(run) * 0.01f)
            {
                return;
            }

            Seam[] seams = byAxis[axis];
            float low = Mathf.Min(corner[axis], corner[axis] + run);
            float high = Mathf.Max(corner[axis], corner[axis] + run);
            int other = 2 - axis;
            float from = Mathf.Min(corner[other], corner[other] + side[other]);
            float to = Mathf.Max(corner[other], corner[other] + side[other]);
            float bottom = Mathf.Min(corner.y, corner.y + side.y);
            float top = Mathf.Max(corner.y, corner.y + side.y);

            // The first seam at or past the edge's low end, then on along it.
            int first = 0;
            int last = seams.Length;
            while (first < last)
            {
                int middle = (first + last) / 2;
                if (seams[middle].At <= low)
                {
                    first = middle + 1;
                }
                else
                {
                    last = middle;
                }
            }

            for (int index = first; index < seams.Length && seams[index].At < high; index++)
            {
                Seam seam = seams[index];
                if (top < seam.Low - SeamReach || bottom > seam.High + SeamReach
                    || seam.From > to + SeamTouch || seam.To < from - SeamTouch)
                {
                    continue;
                }

                cuts.Add((seam.At - corner[axis]) / run);
            }
        }

        /// <summary>
        /// Whether a point of her space, in Unity's axes, is inside her drawn shell by an inset:
        /// between her ends, over her keel, and no further out than her side — or over her
        /// sheer, where she has no side.
        /// </summary>
        public static bool Within(HullShape shell, Vector3 point, float inset)
        {
            double keel = shell.Keel(point.z);
            if (double.IsNaN(keel) || point.y < keel + inset)
            {
                return false;
            }

            double breadth = shell.Breadth(point.z, point.y, point.x >= 0f ? 1 : -1);
            return double.IsNaN(breadth) || Math.Abs(point.x) <= breadth - inset;
        }

        /// <summary>
        /// A corner brought in onto her shell, a plate's thickness inside it, where it stands
        /// past it: up onto her keel, and in onto her side. A corner past her ends stays.
        /// </summary>
        public static Vector3 Fitted(HullShape shell, Vector3 point)
        {
            double keel = shell.Keel(point.z);
            if (double.IsNaN(keel))
            {
                return point;
            }

            point.y = Mathf.Max(point.y, (float)keel + ShellInset);
            double breadth = shell.Breadth(point.z, point.y, point.x >= 0f ? 1 : -1);
            if (!double.IsNaN(breadth) && Math.Abs(point.x) > breadth - ShellInset)
            {
                point.x = Mathf.Sign(point.x) * Mathf.Max(0f, (float)breadth - ShellInset);
            }

            return point;
        }

        /// <summary>
        /// The sorting of a builder's faces into those that look into a cell of hers, inside her
        /// shell, and the rest — the rest taking in the strip of a cell's box under its roof's
        /// eaves, outside its walls (Eaves), which a wall's outside face looks at. A point
        /// inside her drawn shell is in a cell whose box holds it even where the sim's own hull
        /// (ShipStructure.HalfBreadth, which CellMap holds a cell to) stands inside the drawn
        /// one, as at a tug's bow: else the inside of her plating there was sorted into the
        /// open air plate by plate, a fan of sky-lit white and unlit black (#177).
        /// </summary>
        public static Func<Vector3, bool>? Indoors(ShipLayout layout)
        {
            return Indoors(layout, null, null);
        }

        /// <summary>
        /// The same sorting over a frame of hers worked out once (BodyFrame.Bare), its eaves its
        /// own: one worker's, since its eaves remember what they are asked, where the frame is read
        /// by every worker at once — her fittings' families, each dressed on a worker of its own
        /// (ShipFittings, #312). Null for a ship with no cells.
        /// </summary>
        public static Func<Vector3, bool>? Indoors(ShipLayout layout, BodyFrame? frame)
        {
            return frame == null ? null : Indoors(layout, null, frame);
        }

        /// <summary>
        /// The drawn cell (DrawnCellAt) of the last point a body's sorting found indoors, for
        /// its coat (Line), which asks of the same point next (MeshBuilder.Sorted): one
        /// builder's, on one thread.
        /// </summary>
        private sealed class LastDrawn
        {
            public bool Known;
            public Vector3 Point;
            public int Cell;

            /// <summary>The drawn cell of a point: the one kept, where it is the point kept, else worked out.</summary>
            public int Of(ShipLayout layout, CellMap cells, HullShape shell, Vector3 point, Vec3 at)
            {
                if (Known && point.x == Point.x && point.y == Point.y && point.z == Point.z)
                {
                    return Cell;
                }

                return DrawnCellAt(layout, cells, shell, at);
            }
        }

        private static Func<Vector3, bool>? Indoors(ShipLayout layout, LastDrawn? last, BodyFrame? frame)
        {
            if (layout.Structure == null || layout.Structure.Sections.Count < 2)
            {
                return null;
            }

            ShipStructure structure = layout.Structure;
            CellMap cells = frame?.Cells ?? new CellMap(structure, true);
            HullShape shell = frame?.Shell ?? HullShape.Of(layout);
            Eaves eaves = new Eaves(layout, cells, shell, frame?.Rooms);
            return point =>
            {
                if (!Within(shell, point, 0f))
                {
                    return false;
                }

                // The cell it is in asked once, for the eaves and for the cell it is drawn in.
                Vec3 at = Axes.ToSim(point);
                int found = cells.CellAt(at);
                if (eaves.Under(at, found))
                {
                    return false;
                }

                int cell = DrawnCellAt(layout, cells, shell, at, found);
                if (last != null)
                {
                    last.Known = true;
                    last.Point = point;
                    last.Cell = cell;
                }

                return cell != CellMap.None && structure.Cells[cell].Kind != FloodCell.CellKind.OpenWell;
            };
        }

        /// <summary>How far under a deck a point must lie to be under it: a hand, so a well's bulwark is not.</summary>
        public const double DeckOver = 0.1;

        /// <summary>
        /// The cell a point of her drawn inside lies in: the sim's (CellMap), else, under her
        /// sheer, inside her drawn side and under a deck, the first of her hull-shaped cells
        /// whose box holds it — a point her drawn shell holds that the sim's hull does not; None
        /// for none.
        /// </summary>
        public static int DrawnCellAt(ShipLayout layout, CellMap cells, HullShape shell, Vec3 at)
        {
            return DrawnCellAt(layout, cells, shell, at, cells.CellAt(at));
        }

        /// <summary>The cell a point of her drawn inside lies in (DrawnCellAt), the sim's (CellMap.CellAt) given.</summary>
        private static int DrawnCellAt(ShipLayout layout, CellMap cells, HullShape shell, Vec3 at, int found)
        {
            ShipStructure structure = layout.Structure!;
            if (found != CellMap.None)
            {
                return found;
            }

            double breadth = shell.Breadth(at.X, at.Y, at.Z >= 0.0 ? 1 : -1);
            double keel = shell.Keel(at.X);
            if (double.IsNaN(keel) || at.Y < keel || !(at.Y < shell.Sheer(at.X)) || Math.Abs(at.Z) > breadth)
            {
                return CellMap.None;
            }

            // Only under a deck of hers across her there: over an open deck, a well's, is the open air.
            bool decked = false;
            foreach (ShipPlatform platform in layout.Platforms)
            {
                decked |= platform.Height > at.Y + DeckOver
                    && at.X >= platform.Area.Position.X && at.X <= platform.Area.End.X;
            }

            if (!decked)
            {
                return CellMap.None;
            }

            for (int index = 0; index < structure.Cells.Count; index++)
            {
                FloodCell cell = structure.Cells[index];
                if (cell.Shape < 1.0
                    && at.X >= cell.Low.X && at.X < cell.High.X
                    && at.Y >= cell.Low.Y && at.Y < cell.High.Y
                    && at.Z >= cell.Low.Z && at.Z < cell.High.Z)
                {
                    return index;
                }
            }

            return CellMap.None;
        }

        /// <summary>
        /// Sets a builder to paint each face inside her in the lining of the room it looks into
        /// (RoomLining) — a deck's planks, a wall's or a deckhead's white become that room's floor,
        /// walls and deckhead —, a wall under its room's dado rail in its dado and cut along the
        /// rail, with the rail along the cut in the dado's paint; in no room, the lining of the
        /// cell it looks into. Her iron and her stairs keep their own. Returns the rooms'
        /// linings and her cells, or null for a ship with no cells to line.
        /// </summary>
        public static (RoomLining Linings, CellMap Cells)? Line(ShipLayout layout, MeshBuilder mesh)
        {
            return Line(layout, mesh, null, null);
        }

        private static (RoomLining Linings, CellMap Cells)? Line(ShipLayout layout, MeshBuilder mesh, LastDrawn? last, BodyFrame? frame)
        {
            if (layout.Structure == null || layout.Structure.Sections.Count < 2)
            {
                return null;
            }

            ShipStructure structure = layout.Structure;
            CellMap cells = frame?.Cells ?? new CellMap(structure, true);
            HullShape shell = frame?.Shell ?? HullShape.Of(layout);
            RoomLining linings = new RoomLining(layout);
            mesh.Coat = (point, normal, paint, top) =>
            {
                if (paint != (int)ShipPaint.Deck && paint != (int)ShipPaint.Ceiling && paint != (int)ShipPaint.House)
                {
                    return paint;
                }

                Vec3 at = Axes.ToSim(point);
                int cell = last != null ? last.Of(layout, cells, shell, point, at) : DrawnCellAt(layout, cells, shell, at);
                if (cell == CellMap.None || structure.Cells[cell].Kind == FloodCell.CellKind.OpenWell)
                {
                    return paint;
                }

                // The room it looks into found once, for its lining and its dado.
                FloodCell.CellKind kind = structure.Cells[cell].Kind;
                int room = linings.RoomAt(at);
                bool floor = normal.y > Level;
                bool overhead = normal.y < -Level;
                bool under = false;
                if (!floor && !overhead)
                {
                    double rail = linings.DadoIn(room, kind);
                    under = !double.IsNaN(rail) && top <= rail + 0.005;
                }

                return (int)linings.In(room, kind).Of(floor, overhead, under);
            };
            mesh.Dado = point =>
            {
                Vec3 at = Axes.ToSim(point);
                int cell = DrawnCellAt(layout, cells, shell, at);
                if (cell == CellMap.None || structure.Cells[cell].Kind == FloodCell.CellKind.OpenWell)
                {
                    return float.NaN;
                }

                return (float)linings.DadoAt(at, structure.Cells[cell].Kind);
            };
            mesh.DadoRail = (point, paint) =>
            {
                if (paint != (int)ShipPaint.Deck && paint != (int)ShipPaint.Ceiling && paint != (int)ShipPaint.House)
                {
                    return -1;
                }

                Vec3 at = Axes.ToSim(point);
                int cell = DrawnCellAt(layout, cells, shell, at);
                if (cell == CellMap.None || structure.Cells[cell].Kind == FloodCell.CellKind.OpenWell)
                {
                    return -1;
                }

                ShipPaint? dado = linings.At(at, structure.Cells[cell].Kind).Dado;
                return dado == null ? -1 : (int)dado.Value;
            };
            return (linings, cells);
        }

        /// <summary>
        /// Her railings but those gone: a top rail and two under it on stanchions along every
        /// span, as high as the rules have a railing stand; of a span gone, what it leaves
        /// (RailingRemains).
        /// </summary>
        public static void Railings(MeshBuilder mesh, ShipLayout layout, double railingHeight, ICollection<int> gone)
        {
            for (int index = 0; index < layout.Railings.Count; index++)
            {
                if (gone.Contains(index))
                {
                    RailingRemains.Draw(mesh, layout, index, RailingRemains.Held(layout, index, gone), railingHeight);
                    continue;
                }

                Railing(mesh, layout, index, railingHeight);
            }
        }

        /// <summary>One span of her railings standing: a top rail and two under it on stanchions, as high as the rules have a railing stand.</summary>
        public static void Railing(MeshBuilder mesh, ShipLayout layout, int index, double railingHeight)
        {
            int paint = (int)ShipPaint.Rail;
            ShipRailing railing = layout.Railings[index];
            double deck = layout.Platforms[railing.Platform].Height;
            Vector3 from = Axes.Point(railing.From.X, deck, railing.From.Y);
            Vector3 to = Axes.Point(railing.To.X, deck, railing.To.Y);
            Vector3 top = Vector3.up * ((float)railingHeight - (RailThickness * 0.5f));
            mesh.Rod(paint, from + top, to + top, RailThickness);
            mesh.Rod(paint, from + (top * 0.66f), to + (top * 0.66f), RailThickness * 0.5f);
            mesh.Rod(paint, from + (top * 0.33f), to + (top * 0.33f), RailThickness * 0.5f);
            int posts = Mathf.Max(1, Mathf.CeilToInt((to - from).magnitude / PostSpacing));
            for (int post = 0; post <= posts; post++)
            {
                Vector3 at = Vector3.Lerp(from, to, (float)post / posts);
                mesh.Rod(paint, at, at + top, RailThickness * 0.8f);
            }
        }

        /// <summary>
        /// Her loose props where two snapshots' entries have them, each that is aboard and in
        /// nobody's hands: given a kit, a crate of cargo and a piece of furniture as its model
        /// (PropModels), gathered into models or, standing inside her, modelsIndoors — its box
        /// then in the sea's excluder —; any other, or with no kit, a box, unturned. Her
        /// lifebuoys are LooseView's. Given on, only those where it is true of: a piece's own
        /// crates, once she is in pieces.
        /// </summary>
        public static void Props(
            MeshBuilder mesh,
            ShipLayout layout,
            List<Dictionary<string, object>> then,
            List<Dictionary<string, object>> now,
            float alpha,
            Func<Vec3, bool>? on = null,
            int from = 0,
            int to = int.MaxValue,
            ModelKit? kit = null,
            PropModels.Gathered? models = null,
            PropModels.Gathered? modelsIndoors = null)
        {
            for (int index = from; index < to && index < now.Count && index < layout.Props.Count; index++)
            {
                ShipProp prop = layout.Props[index];
                PropState.PropBody state = (PropState.PropBody)(int)now[index]["state"];
                if (prop.Kind == Lifebuoy
                    || state == PropState.PropBody.Lost
                    || state == PropState.PropBody.Hung
                    || state == PropState.PropBody.Held)
                {
                    continue;
                }

                Vec3 pos = ((Vec3)then[index]["pos"]).Lerp((Vec3)now[index]["pos"], alpha);
                if (on != null && !on(pos))
                {
                    continue;
                }
                double half = prop.Radius * CrateSide;
                if (models != null && modelsIndoors != null && PropModels.Modelled(kit, prop))
                {
                    Vector3 low = Axes.Point(pos.X - half, pos.Y, pos.Z - half);
                    Vector3 high = Axes.Point(pos.X + half, pos.Y + prop.Height, pos.Z + half);
                    bool inside = mesh.Indoors != null && mesh.Indoors(Axes.Point(pos.X, pos.Y + (prop.Height * 0.5), pos.Z));
                    (inside ? modelsIndoors : models).Add(kit!, PropModels.PartOf(prop.Kind)!, PropModels.Place(kit!, prop, pos, index));
                    if (inside)
                    {
                        mesh.Excluder?.Box(0, Vector3.Min(low, high), Vector3.Max(low, high));
                    }

                    continue;
                }

                mesh.Box(
                    (int)ShipPaint.Tread,
                    Axes.Point(pos.X - half, pos.Y, pos.Z - half),
                    Axes.Point(pos.X + half, pos.Y + prop.Height, pos.Z + half));
            }
        }

        /// <summary>
        /// Whether her props are drawn anywhere else than they were last (Props): each one's
        /// state and its place between two snapshots, kept in seen for the next asking. The
        /// same places draw the same boxes, so a mesh of them that has not moved need not be
        /// made again — most of a large ship's props stand still most of a match.
        /// </summary>
        public static bool PropsMoved(
            List<Dictionary<string, object>> then,
            List<Dictionary<string, object>> now,
            float alpha,
            List<(int State, Vec3 At)> seen,
            int from = 0,
            int to = int.MaxValue)
        {
            to = Math.Min(to, now.Count);
            int count = Math.Max(0, to - from);
            bool afresh = seen.Count != count;
            bool moved = afresh;
            if (afresh)
            {
                seen.Clear();
            }

            for (int index = from; index < to; index++)
            {
                int state = (int)now[index]["state"];
                Vec3 at = ((Vec3)then[index]["pos"]).Lerp((Vec3)now[index]["pos"], alpha);
                if (afresh)
                {
                    seen.Add((state, at));
                }
                else if (seen[index - from].State != state || seen[index - from].At != at)
                {
                    seen[index - from] = (state, at);
                    moved = true;
                }
            }

            return moved;
        }

        /// <summary>A stair up a ramp: treads at the heights the ramp has under their middles, between two stringers.</summary>
        private static void Stair(MeshBuilder mesh, ShipRamp ramp)
        {
            bool alongX = ramp.Axis == ShipRamp.RampAxis.X;
            Rect2 area = ramp.Area;
            double run = alongX ? area.Size.X : area.Size.Y;
            double rise = Math.Abs(ramp.EndHeight - ramp.StartHeight);
            int steps = Mathf.Max(2, Mathf.CeilToInt((float)rise / StepRise));
            int paint = (int)ShipPaint.Tread;
            for (int step = 0; step < steps; step++)
            {
                double from = run * step / steps;
                double to = run * (step + 1) / steps;
                double height = SimMath.Lerp(ramp.StartHeight, ramp.EndHeight, (step + 0.5) / steps);
                Vector3 low = alongX
                    ? Axes.Point(area.Position.X + from, height - TreadThickness, area.Position.Y)
                    : Axes.Point(area.Position.X, height - TreadThickness, area.Position.Y + from);
                Vector3 high = alongX
                    ? Axes.Point(area.Position.X + to, height, area.End.Y)
                    : Axes.Point(area.End.X, height, area.Position.Y + to);
                mesh.Box(paint, Vector3.Min(low, high), Vector3.Max(low, high));
            }

            for (int side = 0; side < 2; side++)
            {
                double across = side == 0
                    ? (alongX ? area.Position.Y : area.Position.X)
                    : (alongX ? area.End.Y : area.End.X);
                Vector3 foot = alongX
                    ? Axes.Point(area.Position.X, ramp.StartHeight, across)
                    : Axes.Point(across, ramp.StartHeight, area.Position.Y);
                Vector3 head = alongX
                    ? Axes.Point(area.End.X, ramp.EndHeight, across)
                    : Axes.Point(across, ramp.EndHeight, area.End.Y);
                Vector3 drop = Vector3.down * StringerDepth;
                Vector3 facing = Vector3.Cross(head - foot, Vector3.up);
                mesh.Sheet((int)ShipPaint.Steel, (int)ShipPaint.Steel, foot, head, head + drop, foot + drop, facing);
            }
        }

        /// <summary>
        /// Whether a deck of hers stands on a blocker: one at its top over some of its footprint,
        /// whose planks would fight its top for the same plane. Only then is it drawn BlockerShort
        /// short; a roof of hers that is a blocker, with no deck on it, keeps its whole thickness,
        /// and its top, over her cell's box, is out of doors (#176, #182).
        /// </summary>
        public static bool Decked(ShipLayout layout, ShipBlocker blocker)
        {
            Rect2 area = blocker.Area;
            foreach (ShipPlatform platform in layout.Platforms)
            {
                if (Math.Abs(platform.Height - blocker.Top) < 0.01 && platform.Area.Intersects(area))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Whether a blocker lies wholly within a larger roof's rim (Rim) that rises to its own top: a
        /// doorway's head under a deckhouse's roof slab. Each a rim (RimBox), both their tops stood
        /// RimProud proud in one plane, and the head's white fought the roof's planks in a torn
        /// patch over the door (#282). Drawn BlockerShort short, as under a deck (Decked), its top
        /// is the roof's to show.
        /// </summary>
        public static bool Roofed(ShipLayout layout, ShipBlocker blocker)
        {
            if (blocker.Shape != ShipBlocker.BlockerShape.Box)
            {
                return false;
            }

            Rect2 area = blocker.Area;
            foreach (ShipBlocker roof in layout.Blockers)
            {
                if (Math.Abs(roof.Top - blocker.Top) < 0.01 && roof != blocker && roof.Shape == ShipBlocker.BlockerShape.Box
                    && roof.Top - roof.Bottom <= RoomWalls.WallMax && roof.Area.GetArea() > area.GetArea()
                    && roof.Area.Grow(0.01).Encloses(area) && Rim(layout, roof))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>How far a roof's rim stands proud of the walls under it, in metres: past their faces and over their tops, so the two never share a plane.</summary>
        public const float RimProud = 0.005f;

        /// <summary>
        /// Whether a blocker is the rim of a roof borne on walls (#188): a box no thicker than a
        /// slab (RoomWalls.WallMax), standing on no deck of hers but on walls that rise to it,
        /// their faces flush with its sides. Drawn RimProud wider and higher (RimBox), so its
        /// sides stand clear of the walls' faces under it — sharing the plane, the two fought
        /// for it, and the rim's dark steel showed through the white walls in teeth along a
        /// deckhouse's roof edge.
        /// </summary>
        public static bool Rim(ShipLayout layout, ShipBlocker blocker)
        {
            if (blocker.Shape != ShipBlocker.BlockerShape.Box || blocker.Top - blocker.Bottom > RoomWalls.WallMax)
            {
                return false;
            }

            Rect2 area = blocker.Area;
            foreach (ShipPlatform platform in layout.Platforms)
            {
                if (Math.Abs(platform.Height - blocker.Bottom) < 0.01 && platform.Area.Intersects(area))
                {
                    return false;
                }
            }

            foreach (ShipBlocker wall in layout.Blockers)
            {
                if (wall != blocker && wall.Shape == ShipBlocker.BlockerShape.Box && wall.Bottom < blocker.Bottom - 0.01
                    && wall.Top > blocker.Bottom + 0.01 && wall.Area.Intersects(area))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// A roof's rim (Rim), RimProud proud of its walls every way: out past their faces, and
        /// up over their tops, which rise to its own — sharing its top's plane, their white
        /// fought its steel in ragged patches over a deckhouse's roof (#219). Its underside is
        /// cut where the outermost wall under it stands, so the lip it overhangs its walls by is
        /// sorted as the open air it looks down into, not with the rest of it into the house's
        /// cell: one face, it was on the indoor layer, a black stripe under the rim (#219).
        /// Painted as the Godot game paints a slab over a room (ShipArt._blocker): its sides and
        /// underside the house's white of the walls it stands on, a roof's top planked as a
        /// deck, a doorway's head white all over — not the dark steel of gear on a deck, a black
        /// band round a deckhouse's top at dusk.
        /// </summary>
        private static void RimBox(MeshBuilder mesh, ShipLayout layout, ShipBlocker blocker, float bottom, float top)
        {
            int paint = (int)ShipPaint.House;
            int topPaint = RoomWalls.IsWall(blocker) ? paint : (int)ShipPaint.Deck;
            Rect2 area = blocker.Area.Grow(RimProud);
            top += RimProud;
            List<float> alongX = RimCuts(layout, blocker, area.Position.X, area.End.X, true);
            List<float> alongZ = RimCuts(layout, blocker, area.Position.Y, area.End.Y, false);
            float x0 = (float)area.Position.X;
            float x1 = (float)area.End.X;
            float z0 = (float)area.Position.Y;
            float z1 = (float)area.End.Y;
            Vector3 up = Vector3.up;
            Vector3 bow = Axes.Point(1.0, 0.0, 0.0);
            Vector3 starboard = Axes.Point(0.0, 0.0, 1.0);
            mesh.Quad(topPaint, Axes.Point(x0, top, z0), Axes.Point(x1, top, z0), Axes.Point(x1, top, z1), Axes.Point(x0, top, z1), up);
            mesh.Quad(paint, Axes.Point(x0, bottom, z0), Axes.Point(x0, top, z0), Axes.Point(x0, top, z1), Axes.Point(x0, bottom, z1), -bow);
            mesh.Quad(paint, Axes.Point(x1, bottom, z0), Axes.Point(x1, bottom, z1), Axes.Point(x1, top, z1), Axes.Point(x1, top, z0), bow);
            mesh.Quad(paint, Axes.Point(x0, bottom, z0), Axes.Point(x1, bottom, z0), Axes.Point(x1, top, z0), Axes.Point(x0, top, z0), -starboard);
            mesh.Quad(paint, Axes.Point(x0, bottom, z1), Axes.Point(x0, top, z1), Axes.Point(x1, top, z1), Axes.Point(x1, bottom, z1), starboard);
            for (int i = 1; i < alongX.Count; i++)
            {
                for (int j = 1; j < alongZ.Count; j++)
                {
                    float xa = alongX[i - 1];
                    float xb = alongX[i];
                    float za = alongZ[j - 1];
                    float zb = alongZ[j];
                    mesh.Quad(paint, Axes.Point(xa, bottom, za), Axes.Point(xa, bottom, zb), Axes.Point(xb, bottom, zb), Axes.Point(xb, bottom, za), -up);
                }
            }
        }

        /// <summary>
        /// Where a rim's underside is cut along one of her axes (x, or z): at its own ends and at
        /// the outermost face of the walls under it toward each, where that stands in from it.
        /// </summary>
        private static List<float> RimCuts(ShipLayout layout, ShipBlocker rim, double from, double to, bool alongX)
        {
            double first = to;
            double last = from;
            foreach (ShipBlocker wall in layout.Blockers)
            {
                if (wall != rim && wall.Shape == ShipBlocker.BlockerShape.Box && wall.Bottom < rim.Bottom - 0.01
                    && wall.Top > rim.Bottom + 0.01 && wall.Area.Intersects(rim.Area))
                {
                    first = Math.Min(first, alongX ? wall.Area.Position.X : wall.Area.Position.Y);
                    last = Math.Max(last, alongX ? wall.Area.End.X : wall.Area.End.Y);
                }
            }

            List<float> cuts = new List<float> { (float)from };
            if (first > from + RimProud && first < to)
            {
                cuts.Add((float)first);
            }

            if (last < to - RimProud && last > cuts[cuts.Count - 1])
            {
                cuts.Add((float)last);
            }

            cuts.Add((float)to);
            return cuts;
        }

        /// <summary>
        /// Whether a box of hers is gear on a deck, painted her dark steel: lower than GearHeight
        /// and standing on a deck of hers. One that hangs — the wall over a doorway, from its
        /// head to the deckhead — is a wall, the house's white and lined as its room is: drawn as
        /// gear, it was a dark unlined panel over every door, inside her and out (#223). Nor is
        /// one a deck rests on (DeckFurniture.DeckOn): a raised roof's casing, the side of a
        /// house, which stood along the Titanic's boat deck as a near-black band a metre high.
        /// </summary>
        public static bool Gear(ShipLayout layout, ShipBlocker blocker, float bottom, float top)
        {
            if (top - bottom >= GearHeight || bottom <= -0.01f)
            {
                return false;
            }

            foreach (ShipPlatform platform in layout.Platforms)
            {
                if (Math.Abs(platform.Height - bottom) < DeckOver && platform.Area.Intersects(blocker.Area))
                {
                    return !DeckFurniture.DeckOn(layout, blocker);
                }
            }

            return false;
        }

        /// <summary>A blocker of hers as a box or a cylinder (a funnel in her colours), in the builder given.</summary>
        public static void Blocker(MeshBuilder mesh, ShipLayout layout, ShipBlocker blocker)
        {
            float top = (float)blocker.Top - (Decked(layout, blocker) || Roofed(layout, blocker) ? BlockerShort : 0f);
            float bottom = (float)blocker.Bottom;
            if (top <= bottom)
            {
                return;
            }

            if (blocker.Shape == ShipBlocker.BlockerShape.Box)
            {
                if (Rim(layout, blocker))
                {
                    RimBox(mesh, layout, blocker, bottom, top);
                    return;
                }

                int paint = Gear(layout, blocker, bottom, top) ? (int)ShipPaint.Steel : (int)ShipPaint.House;
                Rect2 area = blocker.Area;
                Vector3 low = Axes.Point(area.Position.X, bottom, area.Position.Y);
                Vector3 high = Axes.Point(area.End.X, top, area.End.Y);
                mesh.Box(paint, Vector3.Min(low, high), Vector3.Max(low, high));
                return;
            }

            Vector3 foot = Axes.Point(blocker.Centre.X, bottom, blocker.Centre.Y);
            if (!MastFittings.IsFunnel(layout, blocker))
            {
                mesh.Cylinder((int)ShipPaint.Steel, foot, (float)blocker.Radius, top - bottom, 16);
                return;
            }

            // A funnel: buff, and black from its top down a fifth of it.
            float buff = (top - bottom) * (1f - FunnelTop);
            mesh.Cylinder((int)ShipPaint.Funnel, foot, (float)blocker.Radius, buff, 48, true);
            mesh.Cylinder((int)ShipPaint.FunnelTop, foot + (Vector3.up * buff), (float)blocker.Radius, top - bottom - buff, 48);
        }

        /// <summary>
        /// Two stiles and their rungs just outboard of where a ladder hangs at each height
        /// (ShipLayout.LadderAt): down her side, on her shell, from its deck to under her waterline.
        /// </summary>
        private static void Ladder(MeshBuilder mesh, ShipLayout layout, ShipLadder ladder)
        {
            double top = layout.Platforms[ladder.Platform].Height;
            double bottom = top - layout.Freeboard - LadderDraft;
            Vec2 off = layout.LadderOutward(ladder) * LadderThickness;
            int paint = (int)ShipPaint.Steel;
            List<Vector3[]> lines = new List<Vector3[]>();
            for (double height = top; height > bottom; height -= RungSpacing)
            {
                Vec2[] hangs = layout.LadderAt(ladder, height);
                lines.Add(new[]
                {
                    Axes.Point(hangs[0].X + off.X, height, hangs[0].Y + off.Y),
                    Axes.Point(hangs[1].X + off.X, height, hangs[1].Y + off.Y),
                });
            }

            for (int index = 1; index < lines.Count; index++)
            {
                mesh.Bar(paint, lines[index - 1][0], lines[index][0], LadderThickness);
                mesh.Bar(paint, lines[index - 1][1], lines[index][1], LadderThickness);
                mesh.Rod(paint, lines[index][0], lines[index][1], LadderThickness * 0.6f);
            }
        }
    }
}
