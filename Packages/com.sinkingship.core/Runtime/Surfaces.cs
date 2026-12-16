using System;
using System.Collections.Generic;

namespace SinkingShip.Core
{
    /// <summary>
    /// The only door to spatial questions about the ship (D6, D13): what a body stands
    /// on within a step, how high a surface is under a point, where a falling body
    /// lands, what holds a body back in the deck plane, whether a shove's line is
    /// blocked, whether one body's eyes see another's, whether a walk ends in a drop,
    /// whether a point or a floor is wet, and where a swimmer climbs out of the sea.
    /// Surfaces are numbered platforms first, then ramps, then blocker tops, each in layout
    /// order. A blocker's top is stood on and landed on like a platform's; a wall is a
    /// blocker and its doorways are the gaps between walls. Nothing here assumes a size or a
    /// deck count, and nothing reads the layout's rooms. What still stands is the pose's to say
    /// (D7): a collapsed platform, its ladders and a failed railing are gone from every
    /// answer once Honour() has been handed a pose that says so. The match's own state
    /// comes in the same way (SH10): the railings it has broken are gone like failed
    /// ones, and its crates stand where it says — each an upright circle that holds a
    /// body back as a round blocker does, and whose lid, surface Count() + its index, is
    /// stood on and landed on like a blocker's top. Every query looks only at the surfaces
    /// whose areas and heights reach the cells and bands of its grid (SpatialIndex, SH18)
    /// that its own do.
    ///
    /// The Godot game's Surfaces asks the game's extension where it is loaded (its `native`
    /// mirror); the GDScript it is held to is the one path here. What ObstacleContacts,
    /// RailContacts and ShapeStock read of it — its own lists, private there by their
    /// underscore — is internal here.
    /// </summary>
    public sealed class Surfaces
    {
        public const int None = -1;

        /// <summary>
        /// How much of a floor's clearance Under() leaves unused: a ramp's height between
        /// its ends may round past them.
        /// </summary>
        public const double ClearanceSlack = 0.000001;

        /// <summary>ObstacleContacts' stair under the feet before it has been looked for.</summary>
        public const int Unasked = -2;

        /// <summary>A body's circle overlapping something that holds it back.</summary>
        public sealed class Contact
        {
            /// <summary>Unit vector in the ship plane (x, z), from what was touched toward the body.</summary>
            public Vec2 Normal;

            /// <summary>How far the circle reaches into it.</summary>
            public double Depth;

            /// <summary>The layout's railing it is, by index, or -1 for anything else.</summary>
            public int Railing;

            /// <summary>The layout's crate it is, by index — one moves when met hard (Hazards) — or -1.</summary>
            public int Prop = -1;

            public Contact(Vec2 outward, double overlap, int span = -1)
            {
                Normal = outward;
                Depth = overlap;
                Railing = span;
            }
        }

        /// <summary>
        /// A way out of the sea: where the climb puts a swimmer's feet, standing, on which
        /// surface, and where a swimmer swims for to take it — past its hold on a ladder in
        /// under a deck that flares out over it, else where it stands (ClimbOut()).
        /// </summary>
        public sealed class Climb
        {
            public Vec3 Stand;
            public int Surface;
            public Vec3 Aim;

            public Climb(Vec3 feet, int onto)
            {
                Stand = feet;
                Surface = onto;
                Aim = feet;
            }
        }

        internal List<ShipPlatform> Platforms = new List<ShipPlatform>();
        internal List<ShipRamp> Ramps = new List<ShipRamp>();
        internal List<ShipBlocker> Blockers = new List<ShipBlocker>();
        internal List<ShipRailing> Railings = new List<ShipRailing>();

        /// <summary>Per railing, the unit normal pointing onto its platform.</summary>
        internal List<Vec2> RailNormals = new List<Vec2>();

        /// <summary>Per platform, its railings in layout order: a body on a deck meets no other.</summary>
        internal List<List<int>> PlatformRails = new List<List<int>>();

        /// <summary>The layout: her ladders, and where they hang (ShipLayout.LadderAt).</summary>
        internal ShipLayout Layout;

        /// <summary>The grid's cells this was built on: what a frame built from it is built on too (Faces).</summary>
        internal IndexRules Rules;

        /// <summary>
        /// Where her solid props stand as Honour() was last told (PropKind, #273), on their own
        /// grid: Hazards tells it of each crate as it moves.
        /// </summary>
        public PropStands Stands;

        /// <summary>
        /// How many times a pose honoured has changed her for what stands on her: a funnel come
        /// down, a deck or a railing gone. A crate at rest is still at rest only while this does
        /// not change (Hazards) — and while no door's leaf has slid by it (Doors).
        /// </summary>
        public int Shapes;

        /// <summary>The watertight doors, as far shut as the last pose honoured has them.</summary>
        public DoorLeaves Doors;

        /// <summary>
        /// The numbers of the first ramp, the first blocker top and the first crate's lid:
        /// every surface before the lids is the ship's own.
        /// </summary>
        internal int FirstRamp;
        internal int FirstTop;
        internal int FirstLid;

        /// <summary>Per ladder, the unit normal pointing onto its platform.</summary>
        internal List<Vec2> LadderNormals = new List<Vec2>();

        /// <summary>The grid of the surfaces, by number, over the layout's bounds; and of the rails, by index.</summary>
        internal SpatialIndex Grid;
        internal SpatialIndex RailGrid;

        /// <summary>
        /// Per surface, 1 while it is gone: a collapsed platform, and the tops of the blockers
        /// standing flush under it — the roof's edge goes with the roof. A crate's lid is gone
        /// while its stand is (PropStands.Gone).
        /// </summary>
        internal byte[] Gone = Array.Empty<byte>();

        /// <summary>Per railing, 1 while it has failed, or its platform is gone.</summary>
        internal byte[] RailGone = Array.Empty<byte>();

        /// <summary>What the last pose honoured said, so an unchanged one costs nothing.</summary>
        private List<string> _honouredCollapsed = new List<string>();
        private List<int> _honouredBroken = new List<int>();

        /// <summary>The last pose Honour() was handed, and the railings the match had broken with it.</summary>
        private ShipPose? _honouredPose;
        private List<int> _honouredByMatch = new List<int>();

        /// <summary>
        /// Lists the questions a bot asks at every step it probes work in, made once and emptied
        /// as each is asked, so asking makes nothing: the crates over a point (Under), what
        /// ObstacleContacts.Any gathers, and what a long line passes over (SpatialIndex.AlongInto)
        /// for Railed, Blocked and LineOfSight. No question asked while one of these is read uses it.
        /// </summary>
        private readonly List<int> _underProps = new List<int>();
        internal readonly List<int> AnyProps = new List<int>();
        internal readonly List<Rect2> AnyFlats = new List<Rect2>();
        internal readonly List<Vec2> AnyCorners = new List<Vec2>();
        internal readonly List<int> AnyCornersOf = new List<int>();
        private readonly List<int> _railedAlong = new List<int>();
        private readonly List<int> _blockedAlong = new List<int>();
        private readonly List<int> _sightAlong = new List<int>();

        /// <summary>
        /// Per surface, its area, and how low its sides reach and how high it stands — what
        /// holds a body back and hides what is behind it: a blocker from its bottom to its top,
        /// a ramp from its base to its high end, a deck at its height — a deck over a lower one
        /// is a slab, and a deck over none the top of the hull, solid all the way down.
        /// </summary>
        internal List<Rect2> Areas = new List<Rect2>();
        internal List<double> Bottoms = new List<double>();
        internal List<double> Tops = new List<double>();

        /// <summary>
        /// 1 for a level rectangle — a platform, a box's top — whose area and top are all there
        /// is to standing on it.
        /// </summary>
        internal List<byte> LevelRects = new List<byte>();

        /// <summary>
        /// Per cell of the index: its platforms, and for each the nearest the height of any
        /// other surface of the cell comes to it — a body on it with a step short of that
        /// stands on it and nothing else there, but for a crate.
        /// </summary>
        internal List<int[]> Floors = new List<int[]>();
        internal List<double[]> FloorClearances = new List<double[]>();

        /// <summary>Her funnels, lying where the last pose honoured has them fallen.</summary>
        internal FallenFunnels Fallen;

        /// <summary>
        /// A layout's surfaces, on a grid of the rules' cells — or, given another Surfaces built
        /// over that layout, its built shape shared (ShapeStock). The Godot game reads the
        /// data's grid where none is given; here whoever makes one gives it, or the one to share.
        /// </summary>
        public Surfaces(ShipLayout layout, IndexRules? grid, Surfaces? like = null)
        {
            if (like != null)
            {
                Layout = layout;
                Rules = like.Rules;
                Grid = like.Grid;
                RailGrid = like.RailGrid;
                Stands = null!;
                Doors = null!;
                Fallen = null!;
                ShapeStock.Share(this, like, layout);
                return;
            }

            if (grid == null)
            {
                throw new ArgumentNullException(nameof(grid), "a Surfaces is built on a grid's rules, or shares another's shape");
            }

            Rules = grid;
            Platforms = new List<ShipPlatform>(layout.Platforms);
            Ramps = new List<ShipRamp>(layout.Ramps);
            Blockers = new List<ShipBlocker>(layout.Blockers);
            Railings = new List<ShipRailing>(layout.Railings);
            Layout = layout;
            for (int platform = 0; platform < Platforms.Count; platform++)
            {
                PlatformRails.Add(new List<int>());
            }

            for (int index = 0; index < Railings.Count; index++)
            {
                ShipRailing railing = Railings[index];
                RailNormals.Add(Onto(railing.Platform, railing.From, railing.To));
                PlatformRails[railing.Platform].Add(index);
            }

            foreach (ShipLadder ladder in Layout.Ladders)
            {
                LadderNormals.Add(Onto(ladder.Platform, ladder.From, ladder.To));
            }

            FirstRamp = Platforms.Count;
            FirstTop = FirstRamp + Ramps.Count;
            FirstLid = Count();
            Gone = new byte[FirstLid];
            RailGone = new byte[Railings.Count];
            for (int surface = 0; surface < Count(); surface++)
            {
                Areas.Add(Area(surface));
                if (IsRamp(surface))
                {
                    ShipRamp ramp = Ramps[surface - FirstRamp];
                    Bottoms.Add(ramp.Base());
                    Tops.Add(SimMath.Max(ramp.StartHeight, ramp.EndHeight));
                }
                else if (IsBlockerTop(surface))
                {
                    Bottoms.Add(BlockerOf(surface).Bottom);
                    Tops.Add(BlockerOf(surface).Top);
                }
                else
                {
                    Bottoms.Add(PlatformBottom(surface));
                    Tops.Add(Platforms[surface].Height);
                }

                LevelRects.Add((byte)(IsRamp(surface) || IsRoundTop(surface) ? 0 : 1));
            }

            // A fallen funnel's top comes down to its foot, never under the blocker's bottom: its
            // bands from the bottom to the top it stands to here hold it.
            Rect2 bounds = SpatialIndex.BoundsOf(layout);
            Vec2 heights = SpatialIndex.HeightsOf(layout);
            double cell = grid.SurfaceCell;
            Grid = new SpatialIndex(bounds, cell, heights, grid.SurfaceBand, grid.ScanOver);
            RailGrid = new SpatialIndex(bounds, cell, heights, grid.SurfaceBand, grid.ScanOver);
            for (int surface = 0; surface < Count(); surface++)
            {
                Grid.Insert(surface, Areas[surface], Bottoms[surface], Tops[surface]);
            }

            for (int index = 0; index < Railings.Count; index++)
            {
                ShipRailing span = Railings[index];
                double deck = Platforms[span.Platform].Height;
                RailGrid.Insert(index, new Rect2(span.From, Vec2.Zero).Expand(span.To), deck, deck);
            }

            // Each cell's platforms and their clearances: the distance from a platform's height to
            // the heights every other surface of the cell stands at, less ClearanceSlack.
            FloorClearances floors = new FloorClearances(Grid, Tops, Bottoms, FirstRamp, FirstTop, ClearanceSlack);
            Floors = floors.Floors;
            FloorClearances = floors.Clearances;
            Stands = new PropStands(layout, bounds);
            Doors = new DoorLeaves(layout.Structure);
            Fallen = new FallenFunnels(layout);
        }

        /// <summary>
        /// Takes a pose's collapsed platforms, failed railings and shut watertight doors as
        /// the ship's until the next pose, with the railings broken by the match and its crates
        /// where the props have them: whoever asks about a tick hands its pose here first.
        /// Holds nothing it is not handed, so a match resumed from a snapshot stands on the
        /// same ship. Stood: the props are only the crates changed since it last stood them
        /// all, each stood alone; the rest stand as they stood.
        /// </summary>
        public void Honour(ShipPose pose, List<int>? broken = null, List<PropState>? props = null, bool stood = false)
        {
            broken ??= new List<int>();
            props ??= new List<PropState>();

            // A pose is a value, never changed once handed in: the same one with the same
            // broken spans masks what it last masked. The cargo honours many times a tick. A
            // copy, so a caller's list edited in place is not the one compared.
            if (!ReferenceEquals(pose, _honouredPose) || !SameInts(broken, _honouredByMatch))
            {
                _honouredPose = pose;
                Doors.Honour(pose);
                bool fell = Fallen.Honour(pose);
                if (fell)
                {
                    Shapes += 1;
                    for (int surface = FirstTop; surface < FirstLid; surface++)
                    {
                        Tops[surface] = Fallen.TopOf(surface - FirstTop, BlockerOf(surface).Top);
                    }
                }

                _honouredByMatch = new List<int>(broken);
                List<int> failed = new List<int>(pose.BrokenRailings);
                failed.AddRange(broken);
                bool masked = Mask(pose.Collapsed, failed);
                if (masked)
                {
                    Shapes += 1;
                }
            }

            if (!stood)
            {
                Stands.StandAll(props);
                return;
            }

            foreach (PropState crate in props)
            {
                Stands.Stand(crate);
            }
        }

        /// <summary>
        /// Takes the platforms collapsed and the railings failed as gone, and the railings of
        /// a platform gone with it; whether they differ from those it had.
        /// </summary>
        private bool Mask(List<string> collapsed, List<int> failed)
        {
            if (SameNames(collapsed, _honouredCollapsed) && SameInts(failed, _honouredBroken))
            {
                return false;
            }

            _honouredCollapsed = new List<string>(collapsed);
            _honouredBroken = failed;
            for (int surface = 0; surface < Count(); surface++)
            {
                Gone[surface] = 0;
            }

            Array.Clear(RailGone, 0, RailGone.Length);
            int firstTop = Platforms.Count + Ramps.Count;
            for (int platform = 0; platform < Platforms.Count; platform++)
            {
                if (!collapsed.Contains(Platforms[platform].Name))
                {
                    continue;
                }

                Gone[platform] = 1;
                Rect2 underIt = Platforms[platform].Area.Grow(ShipPlatform.Edge);
                for (int surface = firstTop; surface < Count(); surface++)
                {
                    if (SimMath.IsEqualApprox(BlockerOf(surface).Top, Platforms[platform].Height)
                        && underIt.Encloses(Area(surface)))
                    {
                        Gone[surface] = 1;
                    }
                }
            }

            for (int index = 0; index < Railings.Count; index++)
            {
                if (failed.Contains(index) || Gone[Railings[index].Platform] == 1)
                {
                    RailGone[index] = 1;
                }
            }

            return true;
        }

        /// <summary>
        /// How many surfaces there are, platforms, ramps and blocker tops together; the
        /// crates' lids are numbered after them.
        /// </summary>
        public int Count()
        {
            return Platforms.Count + Ramps.Count + Blockers.Count;
        }

        public int PlatformCount()
        {
            return Platforms.Count;
        }

        public bool IsRamp(int surface)
        {
            return surface >= FirstRamp && surface < FirstTop;
        }

        internal bool IsBlockerTop(int surface)
        {
            return surface >= FirstTop && surface < FirstLid;
        }

        /// <summary>The surface number of the layout's ramp at an index.</summary>
        public int RampSurface(int ramp)
        {
            return Platforms.Count + ramp;
        }

        /// <summary>How high a surface stands under a point's x/z.</summary>
        public double HeightAt(int surface, Vec3 shipPoint)
        {
            if (surface >= FirstLid)
            {
                return Stands.Top(surface - FirstLid);
            }

            if (surface >= FirstTop)
            {
                return Tops[surface];
            }

            if (surface >= FirstRamp)
            {
                return Ramps[surface - FirstRamp].HeightAt(shipPoint.X, shipPoint.Z);
            }

            // Asked of no surface (None, -1) — a body stood by hand over nothing and still
            // called grounded, in water — the Godot game reads its array from the end, her
            // last platform: so does this, where a List would throw (WetMatchGoldenTests).
            return Platforms[surface < 0 ? Platforms.Count + surface : surface].Height;
        }

        /// <summary>
        /// The surface a body with its feet at a point stands on: the highest one under it
        /// whose height there is within a step of the feet, up or down — never the lid of the
        /// crate excepted. None when every surface under it is farther below than that — it
        /// falls — or there is none at all.
        /// </summary>
        public int Under(Vec3 shipPoint, double step, int exceptProp = None)
        {
            int best = None;
            double bestHeight = double.NegativeInfinity;
            double x = shipPoint.X;
            double z = shipPoint.Z;

            // Contains and HeightAt written out for a level rectangle, and the crates' lids
            // after the cell's surfaces as WithLids has them: the bots ask this at every step
            // they probe. Feet level with a floor clear of the rest of its cell stand on it.
            int cell = Grid.CellAt(new Vec2(x, z));
            List<int>? near = null;
            int[] floors = Floors[cell];
            for (int index = 0; index < floors.Length; index++)
            {
                int floorSurface = floors[index];
                Rect2 area = Areas[floorSurface];
                if (Tops[floorSurface] == shipPoint.Y
                    && step < FloorClearances[cell][index]
                    && Gone[floorSurface] == 0
                    && x >= area.Position.X
                    && x <= area.End.X
                    && z >= area.Position.Y
                    && z <= area.End.Y)
                {
                    best = floorSurface;
                    bestHeight = shipPoint.Y;
                    break;
                }
            }

            if (best == None)
            {
                near = Grid.Near(new Rect2(x, z, 0.0, 0.0), shipPoint.Y - step, shipPoint.Y + step);
            }

            if (near != null)
            {
                foreach (int surface in near)
                {
                    if (Gone[surface] == 1)
                    {
                        continue;
                    }

                    double height;
                    if (LevelRects[surface] == 1)
                    {
                        Rect2 area = Areas[surface];
                        if (!(x >= area.Position.X && x <= area.End.X && z >= area.Position.Y && z <= area.End.Y))
                        {
                            continue;
                        }

                        height = Tops[surface];
                    }
                    else if (Contains(surface, shipPoint))
                    {
                        height = HeightAt(surface, shipPoint);
                    }
                    else
                    {
                        continue;
                    }

                    if (SimMath.Abs(height - shipPoint.Y) <= step && height > bestHeight)
                    {
                        best = surface;
                        bestHeight = height;
                    }
                }
            }

            Stands.NearInto(_underProps, x, z, 0.0, exceptProp);
            foreach (int prop in _underProps)
            {
                if (Stands.Lids[prop] == 0 || !Stands.Covers(prop, x, z))
                {
                    continue;
                }

                double height = Stands.Top(prop);
                if (SimMath.Abs(height - shipPoint.Y) <= step && height > bestHeight)
                {
                    best = FirstLid + prop;
                    bestHeight = height;
                }
            }

            return best;
        }

        /// <summary>
        /// Where a body falling straight down from a point lands: the highest surface under it
        /// at or below its height — never the lid of the crate excepted — or None when nothing
        /// is: the sea.
        /// </summary>
        public int Landing(Vec3 shipPoint, int exceptProp = None)
        {
            return HighestAtOrBelow(shipPoint, FirstLid + Stands.Count(), exceptProp);
        }

        /// <summary>
        /// How high a head rising from a point may go: the lowest underside over it — a
        /// deck's, a ramp's, a blocker's, one still standing — more than a clearance above the
        /// feet, or infinity when nothing is. Anything nearer the feet than that is underfoot.
        /// </summary>
        public double Ceiling(Vec3 shipPoint, double clearance)
        {
            double lowest = double.PositiveInfinity;
            foreach (int surface in At(shipPoint, shipPoint.Y + clearance, double.PositiveInfinity))
            {
                if (Gone[surface] == 1 || !Contains(surface, shipPoint))
                {
                    continue;
                }

                double underside = Underside(surface);
                if (underside > shipPoint.Y + clearance)
                {
                    lowest = SimMath.Min(lowest, underside);
                }
            }

            return lowest;
        }

        /// <summary>
        /// The platform or ramp a body on a surface walks on: a blocker top's is the highest
        /// of them under its middle at or below that top, past every blocker top — the deck a
        /// wall's top stands flush with, over it across its width there, which a body steps
        /// onto it from and walks on as that deck (#558), but not a floor whose edge a step's
        /// riser stands half under; else where a body stepping off its middle comes down — or
        /// None when that is the sea; any other surface is its own. Its top is read as the
        /// layout has it, never as a point's float32: a floor at a height that rounds under it
        /// is not passed.
        /// </summary>
        public int Footing(int surface)
        {
            if (surface >= FirstLid)
            {
                if (Stands.Gone[surface - FirstLid] == 1)
                {
                    return None;
                }

                return HighestAtOrBelow(Stands.Feet[surface - FirstLid], Platforms.Count + Ramps.Count);
            }

            if (!IsBlockerTop(surface))
            {
                return surface;
            }

            Rect2 area = Area(surface);
            Vec2 middle = area.GetCenter();
            Vec3 at = new Vec3(middle.X, 0.0, middle.Y);
            double half = SimMath.Min(area.Size.X, area.Size.Y) * 0.5;
            Vec3 across = new Vec3(half, 0.0, half);
            double top = BlockerOf(surface).Top;
            int best = None;
            double bestHeight = double.NegativeInfinity;
            foreach (int below in Grid.Near(new Rect2(middle, Vec2.Zero), double.NegativeInfinity, top))
            {
                if (below >= FirstTop)
                {
                    break;
                }

                if (Gone[below] == 1 || !Contains(below, at))
                {
                    continue;
                }

                double height = HeightAt(below, at);
                if (height > top || height <= bestHeight)
                {
                    continue;
                }

                if (height == top && !(Contains(below, (at - across).Held()) && Contains(below, (at + across).Held())))
                {
                    continue;
                }

                best = below;
                bestHeight = height;
            }

            return best;
        }

        /// <summary>
        /// The platforms a ramp joins: at its start end, then at its end end — the platform
        /// at that end's height under the middle of that end's edge, or None, and None too
        /// when either corner of the edge stands over no platform at that height. A deck may
        /// be several platforms that touch, so an edge may run from one onto the next.
        /// </summary>
        public int[] Joins(int rampSurfaceId)
        {
            ShipRamp ramp = Ramps[rampSurfaceId - Platforms.Count];
            int[] joined = new int[2];
            for (int end = 0; end < 2; end++)
            {
                Vec2[] edge = ramp.EndEdge(end);
                double height = end == 0 ? ramp.StartHeight : ramp.EndHeight;
                int found = PlatformAt(edge[0].Lerp(edge[1], 0.5), height);
                if (PlatformAt(edge[0], height) == None || PlatformAt(edge[1], height) == None)
                {
                    found = None;
                }

                joined[end] = found;
            }

            return joined;
        }

        /// <summary>
        /// What holds back a body so tall with its feet at a point, a circle of a radius:
        /// every blocker and crate — but the crate excepted — its height overlaps, and every
        /// surface's edge too high above its feet to step onto but not clear overhead — a deck
        /// over another is a slab, a deck over none the top of a solid hull, a ramp a solid
        /// wedge. A body that can crawl crawlHeight tall ducks under any of those whose
        /// underside is that high over its feet or higher where it has a floor to crawl on
        /// under it, its middle crawlReach in under the edge — the circle's radius when that is
        /// negative (ObstacleContacts): a deck edge over a stair, with none, still holds it. On
        /// a stair, each is measured from the stair carried on to it, not from the feet: the
        /// deck at its head and a wall's top flush with that deck are where it goes, not a step
        /// too high, and the stair going on down under a deck edge is a floor to crawl on. The
        /// flat pieces that hold it — decks and box blockers — hold it as one: where one piece's
        /// corner lies on another's face, carried on toward the body, or inside it, that corner
        /// is a seam and holds nothing back (#566). Asked of a body that is there already, to
        /// move it out of what it is in, rather than of a place it might stand: a deck over
        /// another, a slab, is all edge, and holds a body there only while its circle is over an
        /// edge of it — wholly in under its area the body is through the deck, under it or sunk
        /// into it, and at no edge of it however far off the nearest one is. One contact per
        /// direction, the deepest; a crate's names it (Contact.Prop). ObstacleContacts works it.
        /// Made in into when it is given — a list of the asker's, emptied first, what an asker
        /// at every step of every crate hands in — else in a list of its own.
        /// </summary>
        public List<Contact> ObstacleContacts(
            Vec3 shipPoint,
            double radius,
            double bodyHeight,
            double step,
            int exceptProp = None,
            double crawlHeight = double.PositiveInfinity,
            double crawlReach = -1.0,
            bool there = false,
            List<Contact>? into = null)
        {
            return Core.ObstacleContacts.Contacts(
                this, shipPoint, radius, bodyHeight, step, exceptProp, crawlHeight, crawlReach, there, into);
        }

        /// <summary>
        /// Whether anything holds that body back at all: ObstacleContacts(...).Count != 0, to
        /// the last case, asked with nothing made — what a bot probing the floor asks.
        /// </summary>
        public bool AnyObstacle(
            Vec3 shipPoint,
            double radius,
            double bodyHeight,
            double step,
            int exceptProp = None,
            double crawlHeight = double.PositiveInfinity,
            double crawlReach = -1.0,
            bool there = false)
        {
            return Core.ObstacleContacts.Any(
                this, shipPoint, radius, bodyHeight, step, exceptProp, crawlHeight, crawlReach, there);
        }

        /// <summary>
        /// Whether any railing holds back a circle of a radius standing on a surface at a
        /// point: RailContacts(...).Count != 0 with no cameFrom, asked with nothing made.
        /// </summary>
        public bool AnyRail(Vec3 shipPoint, double radius, int surface, double step, double railingHeight)
        {
            return Core.RailContacts.AnyStanding(this, surface, shipPoint, radius, step, railingHeight);
        }

        /// <summary>
        /// Every railing that holds back a circle of a radius on its feet on a surface,
        /// centred on a point, one per direction. On a platform, the platform's own railings,
        /// which keep it on its deck. On a stair, every railing whose deck the feet could step
        /// up onto, or whose top stands over them — the floor's railing along the stair's side
        /// near its head or foot, across the way off it there (#552) — each held to from the
        /// stair's side of its line. A railing holds only along its span: a centre level with a
        /// gap is touching nothing. A body that has walked there this tick from cameFrom (x/z)
        /// meets those of the surface it stands over too, and any railing it crossed, on the
        /// side it came from (RailContacts.Walked, #592). No cameFrom is a Vec2.Inf. Made in into
        /// when it is given, as ObstacleContacts is.
        /// </summary>
        public List<Contact> RailContacts(
            Vec3 shipPoint,
            double radius,
            int surface,
            double step,
            double railingHeight,
            Vec2? cameFrom = null,
            List<Contact>? into = null)
        {
            if (cameFrom.HasValue && cameFrom.Value != Vec2.Inf)
            {
                return Core.RailContacts.Walked(this, shipPoint, cameFrom.Value, radius, surface, step, railingHeight, into);
            }

            List<Contact> contacts = into ?? new List<Contact>();
            contacts.Clear();
            Core.RailContacts.Standing(this, surface, shipPoint, radius, step, railingHeight, contacts);
            return PlaneShapes.DeepestPerDirection(contacts);
        }

        /// <summary>
        /// Every railing that holds back a body in the air so tall with its feet at a point, a
        /// circle of a radius whose centre stood at cameFrom (x/z) before it moved: one standing
        /// railingHeight on a deck the body overlaps in height — feet below the rail's top,
        /// head above its deck — whose span the circle overlaps, met from its platform's side,
        /// where the body came from. One per direction. Made in into when it is given, as
        /// ObstacleContacts is.
        /// </summary>
        public List<Contact> AirborneRailContacts(
            Vec3 shipPoint,
            Vec2 cameFrom,
            double radius,
            double bodyHeight,
            double railingHeight,
            List<Contact>? into = null)
        {
            List<Contact> contacts = into ?? new List<Contact>();
            contacts.Clear();
            Vec2 point = new Vec2(shipPoint.X, shipPoint.Z);
            Rect2 box = new Rect2(point - new Vec2(radius, radius), new Vec2(radius, radius) * 2.0);
            double low = shipPoint.Y - railingHeight;
            foreach (int index in RailGrid.Near(box, low, shipPoint.Y + bodyHeight))
            {
                if (RailGone[index] == 1)
                {
                    continue;
                }

                ShipRailing railing = Railings[index];
                double deck = Platforms[railing.Platform].Height;
                if (shipPoint.Y >= deck + railingHeight || shipPoint.Y + bodyHeight <= deck)
                {
                    continue;
                }

                if ((cameFrom - railing.From).Dot(RailNormals[index]) < 0.0)
                {
                    continue;
                }

                Contact? contact = RailContact(index, point, radius);
                if (contact != null)
                {
                    contacts.Add(contact);
                }
            }

            return PlaneShapes.DeepestPerDirection(contacts);
        }

        /// <summary>
        /// Whether a railing holds back a body on its feet walking the straight path from a
        /// point, on a surface, to another (x/z), its feet from the one's height to the other's:
        /// a span of the surface's own it crosses; on a stair, one along its side that holds a
        /// body there (RailContacts), crossed going away from the stair; and one along the edge
        /// of a floor the walk crosses onto at its feet's height, crossed going off that floor
        /// (#553) — a railing holds a body on its own floor.
        /// </summary>
        public bool Railed(Vec3 fromPoint, Vec3 toPoint, int surface, BrawlRules rules)
        {
            Vec2 start = new Vec2(fromPoint.X, fromPoint.Z);
            Vec2 end = new Vec2(toPoint.X, toPoint.Z);
            if (surface >= 0 && surface < Platforms.Count)
            {
                foreach (int index in PlatformRails[surface])
                {
                    ShipRailing railing = Railings[index];
                    if (RailGone[index] == 1)
                    {
                        continue;
                    }

                    if (Geometry2D.SegmentIntersectsSegment(start, end, railing.From, railing.To))
                    {
                        return true;
                    }
                }
            }

            Vec2 way = end - start;
            double low = SimMath.Min(fromPoint.Y, toPoint.Y);
            double high = SimMath.Max(fromPoint.Y, toPoint.Y) + rules.StepHeight;
            bool stair = IsRamp(surface);
            Vec2 middle = stair ? Areas[surface].GetCenter() : Vec2.Zero;
            double bottom = low - (stair ? rules.RailingHeight : rules.StepHeight);
            foreach (int index in RailGrid.AlongInto(start, end, bottom, high, _railedAlong))
            {
                ShipRailing railing = Railings[index];
                if (RailGone[index] == 1 || railing.Platform == surface)
                {
                    continue;
                }

                double deck = Platforms[railing.Platform].Height;
                if (deck < bottom || deck > high)
                {
                    continue;
                }

                if (!Geometry2D.SegmentIntersectsSegment(start, end, railing.From, railing.To))
                {
                    continue;
                }

                double across = way.Dot(RailNormals[index]);
                if (across < 0.0 && deck >= low - rules.StepHeight)
                {
                    return true;
                }

                if (stair && across * (middle - railing.From).Dot(RailNormals[index]) < 0.0)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Whether a blocker stands across the straight line from a point to another (x/z) at
        /// the height of bodies so tall with their feet at either end — what a shove cannot pass
        /// through. A blocker stands between them only where it rises into both, so one a body
        /// stands on top of never shields it.
        /// </summary>
        public bool Blocked(Vec3 fromPoint, Vec3 toPoint, double bodyHeight, double step)
        {
            int hint = None;
            return Blocked(fromPoint, toPoint, bodyHeight, step, ref hint);
        }

        /// <summary>
        /// Blocked, trying first a blocker that stood across another line asked of (hint): one
        /// that stands across this one is among those it would find along it, and it answers the
        /// same, no sooner. The blocker it finds across the line, if any, is the next hint.
        /// </summary>
        private bool Blocked(Vec3 fromPoint, Vec3 toPoint, double bodyHeight, double step, ref int hint)
        {
            Vec2 start = new Vec2(fromPoint.X, fromPoint.Z);
            Vec2 end = new Vec2(toPoint.X, toPoint.Z);
            if (hint != None && Across(hint, start, end, fromPoint, toPoint, bodyHeight, step))
            {
                return true;
            }

            double feet = SimMath.Min(fromPoint.Y, toPoint.Y) + step;
            double head = SimMath.Max(fromPoint.Y, toPoint.Y) + bodyHeight;
            if (Doors.Crossed(start, end, feet, head) || Fallen.Crossed(start, end, feet, head))
            {
                return true;
            }

            foreach (int surface in Grid.AlongInto(start, end, feet, head, _blockedAlong))
            {
                if (Across(surface, start, end, fromPoint, toPoint, bodyHeight, step))
                {
                    hint = surface;
                    return true;
                }
            }

            return false;
        }

        /// <summary>Whether a surface is a blocker standing across a line (Blocked) at a body's height from both its ends.</summary>
        private bool Across(int surface, Vec2 start, Vec2 end, Vec3 fromPoint, Vec3 toPoint, double bodyHeight, double step)
        {
            if (!IsBlockerTop(surface))
            {
                return false;
            }

            ShipBlocker blocker = BlockerOf(surface);
            if (!PlaneShapes.Overlaps(fromPoint.Y, bodyHeight, step, blocker.Bottom, blocker.Top))
            {
                return false;
            }

            if (!PlaneShapes.Overlaps(toPoint.Y, bodyHeight, step, blocker.Bottom, blocker.Top))
            {
                return false;
            }

            if (blocker.Shape == ShipBlocker.BlockerShape.Cylinder)
            {
                Vec2 nearest = Geometry2D.GetClosestPointToSegment(blocker.Centre, start, end);
                return nearest.DistanceTo(blocker.Centre) < blocker.Radius;
            }

            return PlaneShapes.SegmentMeetsRect(start, end, blocker.Area);
        }

        /// <summary>
        /// The stretches of the straight line from a point to another (x/z) that no blocker
        /// stands across at the height of a body so tall with its feet at the first's height —
        /// the gaps between walls: each a (start, end) in metres from the first point, in order.
        /// </summary>
        public List<Vec2> ClearStretches(Vec3 fromPoint, Vec3 toPoint, double bodyHeight, double step)
        {
            Vec2 start = new Vec2(fromPoint.X, fromPoint.Z);
            Vec2 end = new Vec2(toPoint.X, toPoint.Z);
            // The stretches are Godot's 32-bit vectors: two walls that meet leave no gap between
            // them only as those round (Vec2.Held).
            double length = SimMath.RoundToSingle(start.DistanceTo(end));
            List<Vec2> covered = new List<Vec2>();

            // A blocker the line meets twice covers the same stretch twice: no gap more or less.
            foreach (int surface in Grid.Along(start, end))
            {
                if (!IsBlockerTop(surface))
                {
                    continue;
                }

                ShipBlocker blocker = BlockerOf(surface);
                if (!PlaneShapes.Overlaps(fromPoint.Y, bodyHeight, step, blocker.Bottom, blocker.Top))
                {
                    continue;
                }

                Vec2 span = blocker.Shape == ShipBlocker.BlockerShape.Cylinder
                    ? PlaneShapes.SegmentInCircle(start, end, blocker.Centre, blocker.Radius)
                    : PlaneShapes.SegmentInRect(start, end, blocker.Area);
                if (span.X <= span.Y)
                {
                    covered.Add((span * length).Held());
                }
            }

            covered.Sort(Vec2.Compare);
            List<Vec2> clear = new List<Vec2>();
            double reached = 0.0;
            foreach (Vec2 span in covered)
            {
                if (span.X > reached)
                {
                    clear.Add(new Vec2(reached, span.X));
                }

                reached = SimMath.Max(reached, span.Y);
            }

            if (reached < length)
            {
                clear.Add(new Vec2(reached, length));
            }

            return clear;
        }

        /// <summary>
        /// Whether nothing stands between the eyes at a point and another (ship space) to hide
        /// one from the other under a pose: no blocker — a wall, a funnel — no deck or stair
        /// still standing, and not the hull, a deck over none being solid all the way down. The
        /// gaps between walls and the openings a deck leaves over a stair hide nothing, so
        /// doorways and companionways are seen through; nor does a crate or a railing, as
        /// neither stops a shove's line. The one answer to who sees whom (D13): the bots' view
        /// and the first-person HUD's marks both ask it.
        /// </summary>
        public bool LineOfSight(Vec3 fromPoint, Vec3 toPoint, ShipPose pose)
        {
            Vec2 start = new Vec2(fromPoint.X, fromPoint.Z);
            Vec2 end = new Vec2(toPoint.X, toPoint.Z);
            double low = SimMath.Min(fromPoint.Y, toPoint.Y);
            double high = SimMath.Max(fromPoint.Y, toPoint.Y);
            if (Doors.Crossed(start, end, low, high) || Fallen.Crossed(start, end, low, high))
            {
                return false;
            }

            Rect2 reach = new Rect2(start, Vec2.Zero).Expand(end);
            foreach (int surface in Grid.AlongInto(start, end, low, high, _sightAlong))
            {
                if (Tops[surface] <= low || Bottoms[surface] >= high)
                {
                    continue;
                }

                Rect2 area = Areas[surface];
                if (!area.Intersects(reach, true))
                {
                    continue;
                }

                if (surface < Platforms.Count)
                {
                    if (pose.Collapsed.Contains(Platforms[surface].Name))
                    {
                        continue;
                    }

                    if (Bottoms[surface] == Tops[surface])
                    {
                        // A deck over another is a slab: the line is hidden where it crosses it.
                        double share = (Tops[surface] - fromPoint.Y) / (toPoint.Y - fromPoint.Y);
                        if (area.HasPoint(start.Lerp(end, share)))
                        {
                            return false;
                        }

                        continue;
                    }
                }

                Vec2 span = IsRoundTop(surface)
                    ? PlaneShapes.SegmentInCircle(start, end, BlockerOf(surface).Centre, BlockerOf(surface).Radius)
                    : PlaneShapes.SegmentInRect(start, end, area);
                if (span.X > span.Y)
                {
                    continue;
                }

                Vec3 first = fromPoint.Lerp(toPoint, span.X);
                Vec3 last = fromPoint.Lerp(toPoint, span.Y);
                if (IsRamp(surface))
                {
                    // A stair is a solid wedge: hidden where the line runs under its slope — at the
                    // first point, then the last.
                    for (int point = 0; point < 2; point++)
                    {
                        Vec3 at = point == 0 ? first : last;
                        if (at.Y < HeightAt(surface, at) && at.Y > Bottoms[surface])
                        {
                            return false;
                        }
                    }
                }
                else if (SimMath.Min(first.Y, last.Y) < Tops[surface] && SimMath.Max(first.Y, last.Y) > Bottoms[surface])
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Whether walking straight from a point (the feet) toward another's x/z, stepping up
        /// or down at most a step at a time, walks off an edge before a wall stops it.
        /// </summary>
        public bool Drops(Vec3 fromPoint, Vec3 toPoint, double step)
        {
            Vec2 start = new Vec2(fromPoint.X, fromPoint.Z);
            Vec2 end = new Vec2(toPoint.X, toPoint.Z);
            int samples = SimMath.Max(1, SimMath.CeilToInt(start.DistanceTo(end) / step));
            double feet = fromPoint.Y;
            for (int index = 1; index <= samples; index++)
            {
                Vec2 at = start.Lerp(end, (double)index / samples);
                Vec3 point = new Vec3(at.X, feet, at.Y);
                int surface = Under(point, step);
                if (surface == None)
                {
                    int highest = Landing(new Vec3(at.X, double.PositiveInfinity, at.Y));
                    return highest == None || HeightAt(highest, point) < feet;
                }

                feet = HeightAt(surface, point);
            }

            return false;
        }

        /// <summary>
        /// Flooded is geometry (D7): below the water a point is in under the schedule's pose —
        /// its cell's, found by the pose's CellMap, or the sea's outside her. A cell holding no
        /// more than CellMap.Dry over its floor there is dry: a dry cell's water stands at its
        /// floor, and a point on it is not wet by its height's last bit.
        /// </summary>
        public bool Wet(Vec3 shipPoint, ShipPose pose)
        {
            double height = pose.WorldHeight(shipPoint);

            // Over every water there is, no cell to look for (ShipPose.WetAt).
            if (height >= pose.HighestWater())
            {
                return false;
            }

            return pose.WetAt(shipPoint, height, pose.CellAt(shipPoint));
        }

        /// <summary>Whether a surface is under the water at its middle.</summary>
        public bool Flooded(int surface, ShipPose pose)
        {
            return Wet(Centre(surface), pose);
        }

        /// <summary>
        /// Whether water stands anywhere on the floor over an area (x/z) at a height under a
        /// pose: on its lowest corner in the world, its first to go under, by the water of the
        /// cell its middle lies in — or the sea's, outside her. A room's floor lies in one cell
        /// of hers (FloodCell), its area drawn out to its walls' middles, where the cells past
        /// them begin: its corners are read in its middle's cell, never in those.
        /// </summary>
        public bool FloorWet(Rect2 area, double height, ShipPose pose)
        {
            Vec3 lowest = new Vec3(area.Position.X, height, area.Position.Y);
            double lowestWorld = pose.WorldHeight(lowest);
            Vec2[] corners =
            {
                new Vec2(area.End.X, area.Position.Y), area.End, new Vec2(area.Position.X, area.End.Y),
            };
            foreach (Vec2 corner in corners)
            {
                Vec3 at = new Vec3(corner.X, height, corner.Y);
                double world = pose.WorldHeight(at);
                if (world < lowestWorld)
                {
                    lowest = at;
                    lowestWorld = world;
                }
            }

            Vec2 middle = area.GetCenter();

            // Held as Godot's Vector3 holds it: a floor at its cell's own floor lies in that cell, not the one under it.
            return pose.WetAt(lowest, lowestWorld, pose.CellAt(new Vec3(middle.X, height, middle.Y).Held()));
        }

        /// <summary>How high the middle of a surface stands in the world under a pose.</summary>
        public double WorldHeight(int surface, ShipPose pose)
        {
            return pose.WorldHeight(Centre(surface));
        }

        /// <summary>
        /// The platform still standing whose middle stands highest in the world under a pose;
        /// ties go to the lower number.
        /// </summary>
        public int HighestPlatform(ShipPose pose)
        {
            int best = None;
            double bestHeight = double.NegativeInfinity;
            for (int platform = 0; platform < Platforms.Count; platform++)
            {
                if (pose.Collapsed.Contains(Platforms[platform].Name))
                {
                    continue;
                }

                double height = WorldHeight(platform, pose);
                if (height > bestHeight)
                {
                    best = platform;
                    bestHeight = height;
                }
            }

            return best;
        }

        /// <summary>
        /// Whether every surface still standing is more than a depth under the sea under a
        /// pose, all over: the ship is gone.
        /// </summary>
        public bool Sunk(ShipPose pose, double depth)
        {
            for (int surface = 0; surface < Count(); surface++)
            {
                if (Gone[surface] == 1)
                {
                    continue;
                }

                Rect2 area = Area(surface);
                Vec2[] corners =
                {
                    area.Position,
                    new Vec2(area.End.X, area.Position.Y),
                    area.End,
                    new Vec2(area.Position.X, area.End.Y),
                };
                foreach (Vec2 corner in corners)
                {
                    Vec3 at = new Vec3(corner.X, 0.0, corner.Y);
                    at = at.WithY(HeightAt(surface, at));
                    if (pose.WorldHeight(at) > -depth)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        /// <summary>
        /// Where a swimmer with its feet at a point gets out of the sea under a pose pressing
        /// along toward (a unit vector, x/z), a body as the rules size it, climbing as high as
        /// climbReach over the water — its own (SeatRules): up a standing ladder it is at that
        /// reach of (ShipLayout.LadderAt), however high; else onto the surface past an edge
        /// within a radius of its circle that holds it back and stands no more than that above
        /// the water it swims in — a railing never stops it, a deck over its head too low to
        /// stand up under does: in a pocket it climbs onto a dry face inside it (Q22), never up
        /// through the ceiling or out over a wall under it. Either way the climb ends with the
        /// circle on a surface a radius past that edge — a deck, a stair or a box's top, never a
        /// round blocker's — under less than stand_depth of the sea, clear of everything that
        /// would hold it back, with no wall across the way at that height. Null when there is no
        /// way out there.
        /// </summary>
        public Climb? ClimbOut(Vec3 feet, Vec2 toward, ShipPose pose, BrawlRules rules, double climbReach)
        {
            double radius = rules.BodyRadius;
            double step = rules.StepHeight;
            Vec2 point = new Vec2(feet.X, feet.Z);
            for (int index = 0; index < Layout.Ladders.Count; index++)
            {
                Vec2 normal = LadderNormals[index];
                ShipLadder ladder = Layout.Ladders[index];
                if (Gone[ladder.Platform] == 1 || toward.Dot(normal) <= 0.0)
                {
                    continue;
                }

                Vec2 at = Layout.LadderHold(ladder, point, pose.WaterHeight(feet) + climbReach);
                if ((at - point).Dot(normal) <= 0.0 || point.DistanceTo(at) > radius * 2.0)
                {
                    continue;
                }

                double ladderTop = Platforms[ladder.Platform].Height;
                if (ladderTop <= feet.Y + step)
                {
                    continue;
                }

                Vec2 edge = Geometry2D.GetClosestPointToSegment(point, ladder.From, ladder.To);
                Climb? climb = Standing(feet, edge + (normal * radius * 2.0), ladderTop, pose, rules);
                if (climb != null)
                {
                    climb.Aim = Layout.LadderAim(ladder, at, climb.Stand, radius * 2.0);
                    return climb;
                }
            }

            Vec2 probe = point + (toward * radius * 2.0);
            double limit = pose.WaterHeight(feet) + climbReach;
            int ledge = Landing(new Vec3(probe.X, limit, probe.Y));
            if (ledge == None || Contains(ledge, feet))
            {
                return null;
            }

            double top = HeightAt(ledge, new Vec3(probe.X, 0.0, probe.Y));
            if (top <= feet.Y + step || top + rules.BodyHeight > Ceiling(feet, step))
            {
                return null;
            }

            return Standing(feet, point + (toward * radius * 3.0), top, pose, rules);
        }

        /// <summary>
        /// The way out of the sea nearest a swimmer with its feet at a point, within a distance
        /// across the water and with no wall across the swim, climbing as high as climbReach
        /// over the water (ClimbOut): a ladder where ClimbOut takes hold of it, or the point of
        /// a surface nearest the swimmer — a ramp's, moved along it to the waterline — when that
        /// point stands within that reach above the sea and no deeper than stand_depth under it,
        /// and ClimbOut finds a way up there. A surface whose nearest point is out of reach is
        /// passed over, even where another part of it is not. Null when there is none. Tried,
        /// a distance this question was asked within before, from these feet and under this
        /// pose, and came to nothing: every way out nearer than that is known to fail, and is
        /// not looked at again (BotSwim asks again further out).
        /// </summary>
        public Climb? NearestClimb(Vec3 feet, ShipPose pose, BrawlRules rules, double within, double climbReach, double tried = 0.0)
        {
            if (tried >= within)
            {
                return null;
            }

            Vec2 point = new Vec2(feet.X, feet.Z);
            List<Vec2> edges = new List<Vec2>();
            List<Vec2> towards = new List<Vec2>();
            double water = pose.WaterHeight(feet);
            for (int index = 0; index < Layout.Ladders.Count; index++)
            {
                ShipLadder ladder = Layout.Ladders[index];
                if (Gone[ladder.Platform] == 1)
                {
                    continue;
                }

                Vec2 at = Layout.LadderHold(ladder, point, water + climbReach);
                if ((at - point).Dot(LadderNormals[index]) > 0.0)
                {
                    edges.Add(at);
                    towards.Add(LadderNormals[index]);
                }
            }

            Rect2 box = new Rect2(point - new Vec2(within, within), new Vec2(within, within) * 2.0);
            foreach (int surface in Grid.Near(box))
            {
                // A level rectangle stands at its top wherever its nearest point lies: out of reach,
                // it is passed over before that point is looked for — most of hers are.
                double top = Tops[surface] - water;
                if (Gone[surface] == 1
                    || (LevelRects[surface] == 1 && (top < -rules.StandDepth || top > climbReach))
                    || IsRoundTop(surface))
                {
                    continue;
                }

                Vec2 at = WaterlinePoint(surface, point, water);
                double above = HeightAt(surface, new Vec3(at.X, 0.0, at.Y)) - water;
                if (above < -rules.StandDepth || above > climbReach || at.IsEqualApprox(point))
                {
                    continue;
                }

                edges.Add(at);
                towards.Add((at - point).Normalized());
            }

            // Nearest first, ties to the first found, so the first a climb takes is the one: in a
            // ship awash, most of her decks are edges.
            List<Vec2> order = new List<Vec2>();
            for (int index = 0; index < edges.Count; index++)
            {
                double distance = point.DistanceTo(edges[index]);
                if (distance < within && !(distance < tried))
                {
                    order.Add(new Vec2(distance, index));
                }
            }

            order.Sort(Vec2.Compare);

            // Most of the ways out of a swimmer in her flooded rooms lie behind the same wall.
            int across = None;
            List<int> indices = new List<int>(order.Count);
            foreach (Vec2 nearest in order)
            {
                indices.Add((int)nearest.Y);
            }

            Vec3 From(int index)
            {
                Vec2 touching = edges[index] - (towards[index] * rules.BodyRadius);
                return new Vec3(touching.X, feet.Y, touching.Y);
            }

            return FirstWayOut(
                indices,
                index => ClimbOut(From(index), towards[index], pose, rules, climbReach),
                index => Blocked(feet, From(index), rules.BodyHeight, rules.StepHeight, ref across));
        }

        /// <summary>
        /// The first of some edges, in order, that is a way out with no wall before it. The way
        /// out is asked first: over her sunken decks hundreds of edges are none, and the wall
        /// across the swim to each is the dearer to look for. An edge needs both, so either order
        /// finds the same (the Rust game's ADR 0080).
        /// </summary>
        public static TWay? FirstWayOut<TWay>(IEnumerable<int> edges, Func<int, TWay?> wayOut, Func<int, bool> walled)
            where TWay : class
        {
            foreach (int edge in edges)
            {
                TWay? way = wayOut(edge);
                if (way != null && !walled(edge))
                {
                    return way;
                }
            }

            return null;
        }

        /// <summary>
        /// The highest of the first so many surfaces — crates' lids last, but the one
        /// excepted's — under a point at or below its height; ties go to the lower number. The
        /// lids are numbered after every other surface and come after them: a question stopping
        /// short of them looks for none.
        /// </summary>
        internal int HighestAtOrBelow(Vec3 shipPoint, int surfaces, int exceptProp = None)
        {
            int best = None;
            double bestHeight = double.NegativeInfinity;
            List<int> near = At(shipPoint, double.NegativeInfinity, shipPoint.Y);
            if (surfaces > FirstLid)
            {
                near = WithLids(near, shipPoint, exceptProp);
            }

            foreach (int surface in near)
            {
                if (surface >= surfaces)
                {
                    break;
                }

                if ((surface < FirstLid && Gone[surface] == 1) || !Contains(surface, shipPoint))
                {
                    continue;
                }

                double height = HeightAt(surface, shipPoint);
                if (height <= shipPoint.Y && height > bestHeight)
                {
                    best = surface;
                    bestHeight = height;
                }
            }

            return best;
        }

        /// <summary>
        /// The unit normal of the segment from a point to another along a platform's edge that
        /// points onto the platform.
        /// </summary>
        private Vec2 Onto(int platform, Vec2 from, Vec2 to)
        {
            Vec2 normal = (to - from).Normalized().Orthogonal();
            if ((Platforms[platform].Area.GetCenter() - from).Dot(normal) < 0.0)
            {
                normal = -normal;
            }

            return normal;
        }

        /// <summary>
        /// A swimmer at a point climbing up onto a top to stand at a place (x/z): on the
        /// surface there within a step, in water there shallower than stand_depth under a pose
        /// — where a swimmer finds its feet, short of wade_depth, so the next rise does not swim
        /// it again (#777) — with nothing holding it back and no wall across the way at that
        /// height; null when it cannot. Off any railing first, where it holds the body (#790):
        /// never stood in a slot narrower than itself, by a railing beside a stair, wedged there.
        /// </summary>
        internal Climb? Standing(Vec3 feet, Vec2 stand, double top, ShipPose pose, BrawlRules rules)
        {
            double step = rules.StepHeight;
            Vec3 at = OffRailings(new Vec3(stand.X, top, stand.Y), rules);
            int surface = at == Vec3.Inf ? None : Under(at, step);
            if (surface == None || IsRoundTop(surface))
            {
                return null;
            }

            at = at.WithY(HeightAt(surface, at));
            if (pose.WaterHeight(at) - at.Y >= rules.StandDepth)
            {
                return null;
            }

            if (AnyObstacle(at, rules.BodyRadius, rules.BodyHeight, step))
            {
                return null;
            }

            if (Blocked(new Vec3(feet.X, at.Y, feet.Z), at, rules.BodyHeight, step))
            {
                return null;
            }

            return new Climb(at, surface);
        }

        /// <summary>
        /// A point (x/z, at a climb's top) moved off the railings holding a body that stands
        /// there (RailContacts), as they would the tick it stands; Vec3.Inf where one still
        /// holds it there by more than body_give.
        /// </summary>
        private Vec3 OffRailings(Vec3 at, BrawlRules rules)
        {
            double step = rules.StepHeight;
            for (int moved = 0; moved < 2; moved++)
            {
                int surface = Under(at, step);
                Vec3 feet = new Vec3(at.X, surface == None ? at.Y : HeightAt(surface, at), at.Z);
                foreach (Contact contact in RailContacts(feet, rules.BodyRadius, surface, step, rules.RailingHeight))
                {
                    if (moved == 1 && contact.Depth > rules.BodyGive)
                    {
                        return Vec3.Inf;
                    }

                    // Held as Godot's Vector3 holds it: moved off a railing, it stands clear of it, not a last digit in.
                    at = new Vec3(
                        at.X + (contact.Normal.X * contact.Depth), at.Y, at.Z + (contact.Normal.Y * contact.Depth)).Held();
                }
            }

            return at;
        }

        /// <summary>
        /// The point of a surface nearest a point (x/z) — on a ramp, moved along it to where
        /// it meets the water, when it can.
        /// </summary>
        private Vec2 WaterlinePoint(int surface, Vec2 point, double water)
        {
            Rect2 area = Area(surface);
            Vec2 at = point.Clamp(area.Position, area.End);
            if (!IsRamp(surface))
            {
                return at;
            }

            ShipRamp ramp = Ramps[surface - Platforms.Count];
            int axis = ramp.Axis == ShipRamp.RampAxis.X ? 0 : 1;
            double share = (water - ramp.StartHeight) / (ramp.EndHeight - ramp.StartHeight);
            return at.With(axis, area.Position[axis] + (area.Size[axis] * SimMath.Clamp(share, 0.0, 1.0)));
        }

        /// <summary>The first platform at a height whose area holds a point (x/z), or None.</summary>
        private int PlatformAt(Vec2 point, double height)
        {
            for (int index = 0; index < Platforms.Count; index++)
            {
                ShipPlatform platform = Platforms[index];
                if (SimMath.IsEqualApprox(platform.Height, height) && platform.Contains(point.X, point.Y))
                {
                    return index;
                }
            }

            return None;
        }

        /// <summary>
        /// The layout's railing at an index holding back a circle of a radius at a point onto
        /// its platform's side, or off it when off, or null when the circle is clear of it or
        /// level with no part of its span.
        /// </summary>
        internal Contact? RailContact(int index, Vec2 point, double radius, bool off = false)
        {
            ShipRailing railing = Railings[index];
            Vec2 offset = point - railing.From;
            Vec2 normal = off ? -RailNormals[index] : RailNormals[index];

            // Clear of its line first: most railings a body is asked about are.
            double inside = offset.Dot(normal);
            if (SimMath.Abs(inside) >= radius)
            {
                return null;
            }

            Vec2 span = railing.To - railing.From;
            double along = offset.Dot(span) / span.LengthSquared();
            if (along < 0.0 || along > 1.0)
            {
                return null;
            }

            return new Contact(normal, radius - inside, index);
        }

        /// <summary>
        /// The surfaces whose areas reach the cell under a point's x/z, in the bands from a
        /// bottom up to a top.
        /// </summary>
        private List<int> At(Vec3 shipPoint, double bottom, double top)
        {
            return Grid.Near(new Rect2(shipPoint.X, shipPoint.Z, 0.0, 0.0), bottom, top);
        }

        /// <summary>
        /// The surfaces given and after them, in number order, the lid of every crate standing
        /// over a point's x/z but the one excepted; the list itself when there is none, as
        /// there mostly is not.
        /// </summary>
        private List<int> WithLids(List<int> near, Vec3 shipPoint, int exceptProp)
        {
            List<int> found = near;
            bool copied = false;
            foreach (int prop in Stands.Near(shipPoint.X, shipPoint.Z, 0.0, exceptProp))
            {
                if (Stands.Lids[prop] == 0 || !Stands.Covers(prop, shipPoint.X, shipPoint.Z))
                {
                    continue;
                }

                if (!copied)
                {
                    // near may be a cell of the index itself: never add to it.
                    found = new List<int>(near);
                    copied = true;
                }

                found.Add(FirstLid + prop);
            }

            return found;
        }

        /// <summary>The layout these surfaces were made of.</summary>
        public ShipLayout MadeOf => Layout;

        /// <summary>
        /// The top a blocker of its layout, by its index among the blockers, stands to as the
        /// last pose honoured has it: a fallen funnel's where it broke off (FallenFunnels.TopOf),
        /// any other's its own. What the eye ducks under (EyeRoom).
        /// </summary>
        public double BlockerTop(int blocker)
        {
            return Tops[FirstTop + blocker];
        }

        /// <summary>
        /// Whether a surface is the top of a round blocker — a funnel, a mast: nothing a
        /// swimmer climbs onto.
        /// </summary>
        internal bool IsRoundTop(int surface)
        {
            return IsBlockerTop(surface) && BlockerOf(surface).Shape != ShipBlocker.BlockerShape.Box;
        }

        internal ShipBlocker BlockerOf(int surface)
        {
            return Blockers[surface - FirstTop];
        }

        private Rect2 Area(int surface)
        {
            if (IsRamp(surface))
            {
                return Ramps[surface - Platforms.Count].Area;
            }

            if (IsBlockerTop(surface))
            {
                ShipBlocker blocker = BlockerOf(surface);
                if (blocker.Shape == ShipBlocker.BlockerShape.Box)
                {
                    return blocker.Area;
                }

                Vec2 corner = blocker.Centre - new Vec2(blocker.Radius, blocker.Radius);
                return new Rect2(corner, new Vec2(blocker.Radius, blocker.Radius) * 2.0);
            }

            return Platforms[surface].Area;
        }

        private bool Contains(int surface, Vec3 shipPoint)
        {
            if (surface >= FirstLid)
            {
                return Stands.Covers(surface - FirstLid, shipPoint.X, shipPoint.Z);
            }

            if (surface >= FirstTop && BlockerOf(surface).Shape == ShipBlocker.BlockerShape.Cylinder)
            {
                ShipBlocker blocker = BlockerOf(surface);
                return new Vec2(shipPoint.X, shipPoint.Z).DistanceTo(blocker.Centre) <= blocker.Radius;
            }

            Rect2 area = Areas[surface];
            return shipPoint.X >= area.Position.X
                && shipPoint.X <= area.End.X
                && shipPoint.Z >= area.Position.Y
                && shipPoint.Z <= area.End.Y;
        }

        /// <summary>
        /// How low a surface reaches: a deck is a slab at its height, a ramp a solid wedge
        /// down to its base, a blocker stands on its bottom.
        /// </summary>
        private double Underside(int surface)
        {
            if (surface >= FirstRamp)
            {
                return Bottoms[surface];
            }

            return Platforms[surface].Height;
        }

        /// <summary>
        /// How low a platform's sides reach: a deck over a lower one is a slab at its height,
        /// and a deck over none is the top of the hull, solid all the way down.
        /// </summary>
        private double PlatformBottom(int platform)
        {
            ShipPlatform deck = Platforms[platform];
            if (deck.Slab)
            {
                return deck.Height;
            }

            foreach (ShipPlatform other in Platforms)
            {
                if (other.Height < deck.Height && other.Area.Intersects(deck.Area))
                {
                    return deck.Height;
                }
            }

            return double.NegativeInfinity;
        }

        /// <summary>The middle of a surface, at its height there.</summary>
        private Vec3 Centre(int surface)
        {
            Vec2 middle = Area(surface).GetCenter();
            Vec3 point = new Vec3(middle.X, 0.0, middle.Y);

            // As Godot's Vector3 holds it: a top's height rounds to the 32-bit float nearest it,
            // which decides the cell a middle lying on a cell's floor is in (Vec3.Held).
            return point.WithY(HeightAt(surface, point)).Held();
        }

        /// <summary>Whether two lists hold the same numbers in the same order: Godot's == of two packed arrays.</summary>
        private static bool SameInts(List<int> a, List<int> b)
        {
            if (a.Count != b.Count)
            {
                return false;
            }

            for (int index = 0; index < a.Count; index++)
            {
                if (a[index] != b[index])
                {
                    return false;
                }
            }

            return true;
        }

        private static bool SameNames(List<string> a, List<string> b)
        {
            if (a.Count != b.Count)
            {
                return false;
            }

            for (int index = 0; index < a.Count; index++)
            {
                if (a[index] != b[index])
                {
                    return false;
                }
            }

            return true;
        }
    }
}
