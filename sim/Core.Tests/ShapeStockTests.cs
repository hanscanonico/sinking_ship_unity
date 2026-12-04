using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using NUnit.Framework;
using SinkingShip.Core.Ai;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_shape_stock.gd. ShapeStock (#563): what
    /// every reader of a match builds of her alike — a piece's cut layout, its decks'
    /// Surfaces, a frame she turns onto — built once and shared, each reader still standing
    /// on a Surfaces of its own; and what a ShapeWarmer foresees her by
    /// (SinkSchedule.PlacedAt) is where PoseAt has her.
    /// The Godot suite takes a match of the weak hull (SimFixtures.breaking) for its
    /// schedule, its faces and its config's stock and never steps it; here they are built as
    /// MatchSim builds them: her schedule (TestData.BreakingSchedule), a stock, her decks'
    /// Surfaces out of it and her Faces over them.
    /// test_bots_take_the_floors_a_warmer_built_ahead plays a match of her (Sims.Breaking).
    /// </summary>
    public class ShapeStockTests
    {
        /// <summary>What the Godot suite reads of a match of the weak hull: her layout, schedule, faces and stock.</summary>
        private sealed class Match
        {
            public readonly ShipLayout Ship;
            public readonly BrawlRules Rules;
            public readonly SinkSchedule Schedule;
            public readonly ShapeStock Shapes;
            public readonly Faces Faces;

            public Match()
            {
                Ship = TestData.Fleet().Layout("steamer_weak")!;
                Rules = TestData.Rules();
                Schedule = TestData.BreakingSchedule(Ship);
                Shapes = new ShapeStock();
                Surfaces surfaces = ShapeStock.DeckOf(Shapes, Ship, TestData.Grid());
                bool turns = TestData.Sea().CapsizedMovement;
                Faces = new Faces(Ship, surfaces, Rules.BraceHoldsTo, turns, Shapes);
            }
        }

        private static Pieces PiecesOf(Match match)
        {
            return new Pieces(
                match.Ship, match.Schedule, match.Faces, match.Rules.BraceHoldsTo, true, TestData.Sea(), match.Shapes);
        }

        /// <summary>The heights under a grid of points over a ship's Surfaces' piece, as a body would ask.</summary>
        private static List<double> Heights(Surfaces surfaces, ShipLayout layout)
        {
            Rect2 bounds = SpatialIndex.BoundsOf(layout);
            List<double> found = new List<double>();
            for (int i = 0; i < 12; i++)
            {
                for (int j = 0; j < 6; j++)
                {
                    Vec2 share = new Vec2((i + 0.5) / 12.0, (j + 0.5) / 6.0).Held();
                    Vec2 at = (bounds.Position + new Vec2(bounds.Size.X * share.X, bounds.Size.Y * share.Y).Held()).Held();
                    foreach (double y in new[] { -6.0, -2.0, 0.0, 2.0, 6.0 })
                    {
                        Vec3 point = new Vec3(at.X, y, at.Y);
                        int surface = surfaces.Under(point, 0.5);
                        found.Add(surface);
                        if (surface != Surfaces.None)
                        {
                            found.Add(surfaces.HeightAt(surface, point));
                        }
                    }
                }
            }

            return found;
        }

        private static T Field<T>(Surfaces surfaces, string name)
        {
            FieldInfo field = typeof(Surfaces).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!;
            return (T)field.GetValue(surfaces)!;
        }

        [Test]
        public void ASecondReaderOfAPieceSharesTheFirstsShapeAndStandsApart()
        {
            Match match = new Match();
            Assert.That(match.Schedule.PieceCount(), Is.GreaterThan(1), "the fixture breaks");
            Faces first = PiecesOf(match).Faces(1);
            Faces second = PiecesOf(match).Faces(1);
            Assert.That(first.Layout((int)Faces.Up.Deck), Is.SameAs(second.Layout((int)Faces.Up.Deck)), "one cut layout");
            Surfaces a = first.Surfaces((int)Faces.Up.Deck);
            Surfaces b = second.Surfaces((int)Faces.Up.Deck);
            Assert.That(a, Is.Not.SameAs(b), "each reader stands on its own Surfaces");
            Surfaces fresh = TestData.Surfaces(first.Layout((int)Faces.Up.Deck));
            ShipLayout layout = first.Layout((int)Faces.Up.Deck);
            Assert.That(Heights(b, layout), Is.EqualTo(Heights(fresh, layout)), "answers as one built afresh");
            Field<byte[]>(a, "Gone")[0] = 1;
            Field<List<double>>(a, "Tops")[Field<int>(a, "FirstTop")] = -99.0;
            Assert.That(Field<byte[]>(b, "Gone")[0], Is.EqualTo(0), "what a pose takes away from one stays on the other");
            Assert.That(Field<List<double>>(b, "Tops")[Field<int>(b, "FirstTop")], Is.Not.EqualTo(-99.0));
        }

        [Test]
        public void AFrameSheTurnsOntoIsBuiltOnceForEveryReader()
        {
            Match match = new Match();
            Faces first = PiecesOf(match).Faces(1);
            Faces second = PiecesOf(match).Faces(1);
            int up = (int)Faces.Up.Starboard;
            Surfaces a = first.Surfaces(up);
            Surfaces b = second.Surfaces(up);
            Assert.That(first.Layout(up), Is.SameAs(second.Layout(up)), "one framed layout");
            Assert.That(a, Is.Not.SameAs(b));
            Surfaces fresh = TestData.Surfaces(first.Layout(up));
            Assert.That(Heights(b, first.Layout(up)), Is.EqualTo(Heights(fresh, first.Layout(up))));
            Assert.That(match.Shapes.Has(ShapeStock.Key("frame", 1, up, first.ShutOf(null))), Is.True);
        }

        [Test]
        public void ASlidingDoorKeepsNoFrame()
        {
            Match match = new Match();
            Faces faces = PiecesOf(match).Faces(1);
            double[] shut = faces.ShutOf(null);
            if (shut.Length == 0)
            {
                Assert.Pass("no watertight door on the fixture");
                return;
            }

            shut[0] = 0.5;
            faces.StockFrame((int)Faces.Up.Port, shut);
            Assert.That(match.Shapes.Has(ShapeStock.Key("frame", 1, (int)Faces.Up.Port, shut)), Is.False);
        }

        [Test]
        public void PlacedAtPlacesHerAndHerPiecesAsPoseAtDoes()
        {
            SinkSchedule schedule = new Match().Schedule;
            int parted = TestData.AfterParting(schedule, 0.0);
            foreach (int tick in new[] { 0, schedule.HitTick(), parted - 1, parted, parted + 300, schedule.EndTick() })
            {
                ShipPose placed = schedule.PlacedAt(tick)!;
                ShipPose pose = schedule.PoseAt(tick);
                Assert.That(placed.Standing, Is.EqualTo(pose.Standing), "tick " + tick);
                Assert.That(placed.DoorsShut, Is.EqualTo(pose.DoorsShut));
                Assert.That(placed.Opened, Is.EqualTo(pose.Opened));
                foreach (int piece in pose.Standing)
                {
                    Assert.That(placed.OfPiece(piece).Transform, Is.EqualTo(pose.OfPiece(piece).Transform));
                }
            }
        }

        /// <summary>A match whose shapes a ShapeWarmer built ahead is the match played without: digest for digest past her parting, with her pieces' shapes and the bots' floors waiting in the stock before she parts.</summary>
        [Test]
        [Category("Matches")]
        public void AWarmedMatchPlaysAsAColdOne()
        {
            MatchRunner Runner(bool warm)
            {
                MatchConfig config = Sims.Breaking(4, null);
                MatchSim sim = MatchSim.Create(config);
                if (warm)
                {
                    Assert.That(ShapeWarmer.Warm(sim), Is.GreaterThan(0), "shapes built ahead");
                    Assert.That(config.Shapes().Has(ShapeStock.Key("walk", 1, (int)Faces.Up.Deck, new double[0])), Is.True, "the bots' floors of her second piece, waiting");
                }

                BotProfile profile = BotProfile.ForTier(config.DataRoot, config.BotTier)!;
                return new MatchRunner(sim, BotInputSource.Fill(config, profile));
            }

            MatchRunner cold = Runner(false);
            MatchRunner warmed = Runner(true);
            int until = TestData.AfterParting(cold.Sim.Schedule, 5.0);
            while (cold.Tick() < until && !cold.Sim.IsOver())
            {
                cold.Step();
                warmed.Step();
                Assert.That(warmed.Digest.Hex(), Is.EqualTo(cold.Digest.Hex()), "tick " + cold.Tick());
            }

            Assert.That(cold.Tick(), Is.GreaterThanOrEqualTo(until), "played past her parting");
        }

        /// <summary>
        /// The sim's own (#312): a match warmed in two parts (ShapeWarmer.Ahead, then its Rest)
        /// plays as a cold one and as one warmed whole, digest for digest past her parting — made
        /// ahead with its first part on another thread, as a Play from the menu makes it
        /// (NextMatch), its rest warmed on another thread while she is played, as the game warms
        /// it, and taken in between her steps before Rest.By; or taken in only once she has
        /// parted, her readers having built what they asked for meanwhile.
        /// </summary>
        [Test]
        [Category("Matches")]
        public void AMatchWarmedInTwoPartsPlaysAsAColdOneAndAWholeOne()
        {
            MatchRunner Runner(MatchSim sim)
            {
                MatchConfig config = sim.Config;
                BotProfile profile = BotProfile.ForTier(config.DataRoot, config.BotTier)!;
                return new MatchRunner(sim, BotInputSource.Fill(config, profile));
            }

            MatchRunner cold = Runner(MatchSim.Create(Sims.Breaking(4, null)));
            MatchSim wholeSim = MatchSim.Create(Sims.Breaking(4, null));
            ShapeWarmer.Warm(wholeSim);
            MatchRunner whole = Runner(wholeSim);
            int parted = TestData.AfterParting(cold.Sim.Schedule, 0.0);

            (MatchSim earlySim, ShapeWarmer.Rest? early) = Task.Run(() =>
            {
                MatchSim made = MatchSim.Create(Sims.Breaking(4, null));
                return (made, ShapeWarmer.Ahead(made, false, parted / 2));
            }).Result;
            MatchRunner earlyRunner = Runner(earlySim);
            Task<int> warming = Task.Run(() => early!.Warm());

            MatchSim lateSim = MatchSim.Create(Sims.Breaking(4, null));
            ShapeWarmer.Rest? late = ShapeWarmer.Ahead(lateSim, false, 1);
            MatchRunner lateRunner = Runner(lateSim);
            Assert.That(late!.Warm(), Is.GreaterThan(0), "her parting's shapes left to the rest");

            int until = TestData.AfterParting(cold.Sim.Schedule, 5.0);
            while (cold.Tick() < until && !cold.Sim.IsOver())
            {
                if (early != null && (warming.IsCompleted || earlyRunner.Tick() >= early.By))
                {
                    Assert.That(warming.Result, Is.GreaterThan(0), "her parting's shapes left to the rest");
                    Assert.That(early.TakeIn(), Is.GreaterThan(0));
                    Assert.That(earlyRunner.Tick(), Is.LessThan(parted), "taken in before she parts");
                    early = null;
                }

                if (late != null && lateRunner.Tick() >= TestData.AfterParting(cold.Sim.Schedule, 2.0))
                {
                    late.TakeIn();
                    late = null;
                }

                cold.Step();
                whole.Step();
                earlyRunner.Step();
                lateRunner.Step();
                Assert.That(whole.Digest.Hex(), Is.EqualTo(cold.Digest.Hex()), "warmed whole, tick " + cold.Tick());
                Assert.That(earlyRunner.Digest.Hex(), Is.EqualTo(cold.Digest.Hex()), "rest taken in early, tick " + cold.Tick());
                Assert.That(lateRunner.Digest.Hex(), Is.EqualTo(cold.Digest.Hex()), "rest taken in late, tick " + cold.Tick());
            }

            Assert.That(cold.Tick(), Is.GreaterThanOrEqualTo(until), "played past her parting");
            Assert.That(early, Is.Null, "the early rest taken in");
            Assert.That(late, Is.Null, "the late rest taken in");
        }

        /// <summary>The kinds of shape kept under a key: its own, or each of an offered kit's.</summary>
        private static string KindOf(ShapeStock stock, string key)
        {
            object kept = stock.Take<object>(key, () => throw new AssertionException("nothing kept under " + key));
            if (kept is object[] kit)
            {
                List<string> kinds = new List<string>();
                foreach (object part in kit)
                {
                    kinds.Add(part.GetType().Name);
                }

                return string.Join(", ", kinds);
            }

            return kept.GetType().Name;
        }

        /// <summary>
        /// The sim's own (#312): her shapes warmed in two parts — what her making and her first
        /// ticks of play ask for (ShapeWarmer.Ahead), then the rest built in a stock set aside,
        /// which hers takes in (ShapeWarmer.Rest) — leave her stock as a whole warm does: the
        /// same keys, each the same kind of shape, wherever the first part ends — before she
        /// parts, as she parts, past her end. The rest builds nothing into her stock itself.
        /// </summary>
        [Test]
        [Category("Bots")]
        public void AWarmInTwoPartsLeavesTheStockAsAWholeWarmDoes()
        {
            MatchConfig wholeConfig = Sims.Breaking(4, null);
            ShapeWarmer.Warm(MatchSim.Create(wholeConfig));
            List<string> keys = wholeConfig.Shapes().Keys();
            Assert.That(keys.Exists(key => key.StartsWith("frame/", StringComparison.Ordinal)), Is.True, "a frame she turns onto");
            Assert.That(keys.Exists(key => key.StartsWith("walk/1/", StringComparison.Ordinal)), Is.True, "the bots' floors of her second piece");
            int parted = TestData.AfterParting(wholeConfig.Schedule(), 0.0);
            foreach (int ticks in new[] { 1, parted / 2, parted + 1, int.MaxValue })
            {
                MatchConfig config = Sims.Breaking(4, null);
                ShapeWarmer.Rest rest = ShapeWarmer.Ahead(MatchSim.Create(config), false, ticks)!;
                List<string> ahead = config.Shapes().Keys();
                int built = rest.Warm();
                Assert.That(config.Shapes().Keys(), Is.EqualTo(ahead), "the rest builds into a stock of its own, first part to tick " + ticks);
                rest.TakeIn();
                Assert.That(config.Shapes().Keys(), Is.EqualTo(keys), "first part to tick " + ticks);
                foreach (string key in keys)
                {
                    Assert.That(KindOf(config.Shapes(), key), Is.EqualTo(KindOf(wholeConfig.Shapes(), key)), key);
                }

                if (ticks < parted)
                {
                    Assert.That(built, Is.GreaterThan(0), "her parting's shapes left to the rest, first part to tick " + ticks);
                    Assert.That(ahead.Contains(ShapeStock.Key("walk", 1, (int)Faces.Up.Deck, new double[0])), Is.False, "first part to tick " + ticks);

                    // The bots' faces of her second piece, built aside: taken in, what they build is
                    // kept in her stock, as a whole warm's are.
                    object[] kit = config.Shapes().Take<object[]>(
                        ShapeStock.Key("walk", 1, (int)Faces.Up.Deck, new double[0]), () => throw new AssertionException("no floors"));
                    Faces faces = (Faces)kit[0];
                    double[] open = faces.ShutOf(null);
                    int up = (int)Faces.Up.Deck + 1;
                    while (up < Faces.UpCount && config.Shapes().Has(ShapeStock.Key("frame", 1, up, open)))
                    {
                        up++;
                    }

                    Assert.That(up, Is.LessThan(Faces.UpCount), "a frame of hers left unbuilt");
                    faces.StockFrame(up, open);
                    Assert.That(config.Shapes().Has(ShapeStock.Key("frame", 1, up, open)), Is.True, "kept in her stock");
                }
            }
        }

        /// <summary>
        /// The sim's own (#312): a match jumped past her parting (MatchJump) is warmed for it
        /// ahead — the bots' floors of her pieces waiting before a step — and the rest of her
        /// shapes is not asked for before her first minutes from there.
        /// </summary>
        [Test]
        [Category("Bots")]
        public void AMatchJumpedPastHerPartingIsWarmedForItAhead()
        {
            MatchConfig config = Sims.Breaking(4, null);
            int jumped = TestData.AfterParting(config.Schedule(), 2.0);
            MatchSim sim = MatchSim.FromSnapshot(MatchJump.Snapshot(config, jumped), config);
            ShapeWarmer.Rest rest = ShapeWarmer.Ahead(sim)!;
            Assert.That(config.Shapes().Has(ShapeStock.Key("walk", 1, (int)Faces.Up.Deck, new double[0])), Is.True, "her pieces' floors, ahead");
            Assert.That(rest.By, Is.GreaterThan(jumped + ShapeWarmer.AheadTicks - (3 * ShapeWarmer.Stride)));
        }

        /// <summary>
        /// The sim's own (#312): a stock takes in what a stock set aside from it (Aside) built
        /// since — but no shape a reader built in it first, and no shape it held when set aside,
        /// which a reader may have claimed meanwhile; and the stock set aside, taken in, asks it
        /// whatever it is asked from then on, as what was built over it does (BotFloors).
        /// </summary>
        [Test]
        public void AStockTakesInWhatAStockSetAsideBuiltAndNothingElse()
        {
            ShapeStock stock = new ShapeStock();
            object held = new object();
            object claimed = new object();
            object built = new object();
            object readers = new object();
            stock.Offer("held", held);
            stock.Offer("claimed", claimed);
            ShapeStock aside = stock.Aside();
            Assert.That(aside.Keys(), Is.EqualTo(new[] { "claimed", "held" }), "set aside holding what it held");
            Assert.That(stock.Claim("claimed"), Is.SameAs(claimed));
            aside.Offer("built", built);
            stock.Offer("both", readers);
            aside.Offer("both", new object());
            Assert.That(stock.Keys(), Is.EqualTo(new[] { "both", "held" }), "nothing built aside is kept until taken in");
            Assert.That(stock.TakeIn(aside), Is.EqualTo(1));
            Assert.That(stock.Keys(), Is.EqualTo(new[] { "both", "built", "held" }));
            Assert.That(stock.Take<object>("built", () => new object()), Is.SameAs(built));
            Assert.That(stock.Take<object>("both", () => new object()), Is.SameAs(readers), "a reader's first stays");
            Assert.That(stock.Has("claimed"), Is.False, "claimed, never kept again");
            Assert.That(aside.Take<object>("both", () => new object()), Is.SameAs(readers), "taken in, it asks the stock that took it in");
            object later = new object();
            aside.Offer("later", later);
            Assert.That(stock.Claim("later"), Is.SameAs(later));
            Assert.That(aside.Has("later"), Is.False);
            Assert.That(stock.TakeIn(aside), Is.EqualTo(0), "taken in once");
        }

        /// <summary>Asked to stop, a warmer stops before its next shape.</summary>
        [Test]
        public void AWarmerStopsWhenAsked()
        {
            MatchSim sim = MatchSim.Create(Sims.Breaking(1, null));
            Assert.That(ShapeWarmer.Warm(sim, () => true), Is.EqualTo(0));
        }

        /// <summary>
        /// The sim's own (#312): a warmer keeps her data's hash for the runner her match is made
        /// with (MatchConfig.KeepDataHash), which takes it rather than walk her again.
        /// </summary>
        [Test]
        public void AWarmerKeepsHerDataHash()
        {
            MatchConfig config = Sims.Breaking(4, TestData.BonusRulesOf());
            string hash = config.DataHash();
            ShapeWarmer.Warm(MatchSim.Create(config));
            config.BonusRules!.Interval += 1.0;
            Assert.That(config.KeptDataHash(), Is.EqualTo(hash), "kept as warmed");
            Assert.That(config.DataHash(), Is.Not.EqualTo(hash), "walked again");
        }

        [Test]
        [Category("Bots")]
        public void BotsTakeTheFloorsAWarmerBuiltAhead()
        {
            MatchConfig config = Sims.Breaking(1, null);
            MatchSim sim = MatchSim.Create(config);
            Pieces pieces = new Pieces(
                config.Ship, sim.Schedule, sim.Faces, config.Rules.BraceHoldsTo, true, TestData.Sea(), config.Shapes());
            Faces built = pieces.Faces(1);
            WalkGraph graph = new WalkGraph(
                built.Layout((int)Faces.Up.Deck), built.Surfaces((int)Faces.Up.Deck), config.Rules);
            string key = ShapeStock.Key("walk", 1, (int)Faces.Up.Deck, new double[0]);
            config.Shapes().Offer(key, new object[] { built, graph });
            BotFloors floors = BotInputSource.FloorsOf(config);
            Assert.That(floors.Surfaces(1), Is.SameAs(built.Surfaces((int)Faces.Up.Deck)));
            Assert.That(floors.Graph(Faces.UpCount), Is.SameAs(graph));
            Assert.That(config.Shapes().Has(key), Is.False, "claimed by one reader");
        }

        /// <summary>
        /// The sim's own (#312): a warmer builds ahead her decks' walk graph, the floors the bots
        /// stand on from the first tick. The first to ask for floors takes that very graph, claimed
        /// by one reader, and the next builds its own; and a match never warmed builds the same
        /// graph: its zones, the deck of each platform and every portal, to the bit.
        /// </summary>
        [Test]
        [Category("Bots")]
        public void BotsTakeHerDecksFloorsAWarmerBuiltAhead()
        {
            WalkGraph cold = BotInputSource.FloorsOf(Sims.Breaking(4, null)).Graph((int)Faces.Up.Deck);
            MatchConfig config = Sims.Breaking(4, null);
            ShapeWarmer.Warm(MatchSim.Create(config));
            string key = ShapeStock.Key("walk", 0, (int)Faces.Up.Deck, new double[0]);
            Assert.That(config.Shapes().Has(key), Is.True, "her decks' walk graph, waiting");
            WalkGraph waiting = config.Shapes().Take<WalkGraph>(key, () => throw new AssertionException("none waiting"));
            Assert.That(BotInputSource.FloorsOf(config).Graph((int)Faces.Up.Deck), Is.SameAs(waiting));
            Assert.That(config.Shapes().Has(key), Is.False, "claimed by one reader");
            Assert.That(BotInputSource.FloorsOf(config).Graph((int)Faces.Up.Deck), Is.Not.SameAs(waiting), "the next builds its own");
            Assert.That(waiting.ZoneCount(), Is.EqualTo(cold.ZoneCount()), "zones");
            for (int platform = 0; platform < config.Ship.Platforms.Count; platform++)
            {
                Assert.That(waiting.DeckOf(platform), Is.EqualTo(cold.DeckOf(platform)), "platform " + platform);
            }

            Assert.That(waiting.Portals().Count, Is.GreaterThan(0));
            Assert.That(MatchConfig.Describe(waiting.Portals()), Is.EqualTo(MatchConfig.Describe(cold.Portals())), "portals");
        }
    }
}
