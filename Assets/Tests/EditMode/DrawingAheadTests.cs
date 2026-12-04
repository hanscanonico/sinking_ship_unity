using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Game;
using UnityEditor;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// Her drawing worked out ahead for the next match while the menu shows
    /// (DrawingAhead, DrawingWork.Ahead, #312): her pieces cut before her match is made as her
    /// match cuts them, the very work her view would begin, and taken only by a match on her
    /// very layout and sinking; and a body's runs shared out at the asking thread's priority.
    /// </summary>
    public class DrawingAheadTests
    {
        private static readonly string Data = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Data"));

        [TearDown]
        public void LetGo()
        {
            DrawingAhead.Drop();
            FittingsAhead.Drop();
        }

        /// <summary>A sinking baked as the next match's is (NextMatch), here: a freighter's on seed 1 breaks her in three.</summary>
        private static NextMatch.Sinking Baked(string ship, string seed)
        {
            NextMatch.Sinking sinking = new NextMatch.Sinking(new MatchChoices { Ship = ship }.WithSeed(seed), Data);
            Assert.That(sinking.Bake(), Is.True, ship + "'s sinking baked");
            return sinking;
        }

        private static ModelKit Kit()
        {
            ModelKit? kit = AssetDatabase.LoadAssetAtPath<ModelKit>("Assets/Art/Models/ModelKit.asset");
            Assert.That(kit, Is.Not.Null, "no ModelKit.asset: make scene");
            return kit!;
        }

        /// <summary>A layout told by what her drawing reads of it: her decks, their stretches and heights, and how many ramps, blockers, railings, ladders, rooms and cells she has.</summary>
        private static string Told(ShipLayout layout)
        {
            StringBuilder told = new StringBuilder();
            foreach (ShipPlatform platform in layout.Platforms)
            {
                told.Append(platform.Name).Append(' ').Append(platform.Area.Position.X).Append(' ').Append(platform.Area.Position.Y).Append(' ')
                    .Append(platform.Area.Size.X).Append(' ').Append(platform.Area.Size.Y).Append(' ').Append(platform.Height).Append('\n');
            }

            return told.Append(layout.Ramps.Count).Append(' ').Append(layout.Blockers.Count).Append(' ').Append(layout.Railings.Count).Append(' ')
                .Append(layout.Ladders.Count).Append(' ').Append(layout.Rooms.Count).Append(' ').Append(layout.Structure?.Cells.Count ?? -1).ToString();
        }

        /// <summary>Where a piece's lamps hang (ShipLamps.Plan): whether for fittings, each room lit with its lamps and bulbs, and each lamp's place and deckhead.</summary>
        private static string Told(ShipLamps.Planned plan)
        {
            StringBuilder told = new StringBuilder().Append(plan.Fitted).Append('\n');
            foreach ((int room, List<LampPlaces.Hung> hung, int bulbs) in plan.Lit)
            {
                told.Append(room).Append(' ').Append(hung.Count).Append(' ').Append(bulbs).Append('\n');
            }

            foreach ((Vec3 place, double deckhead) in plan.Lamps)
            {
                told.Append(place.X).Append(' ').Append(place.Y).Append(' ').Append(place.Z).Append(' ').Append(deckhead).Append('\n');
            }

            return told.ToString();
        }

        /// <summary>A body told by its meshes: their vertices and the indices of each paint.</summary>
        private static string Told(Bodywork body)
        {
            StringBuilder told = new StringBuilder();
            foreach (MeshBuilder built in new[] { body.Open, body.Indoor, body.Unsea })
            {
                Mesh mesh = built.ToMesh("told");
                told.Append(mesh.vertexCount);
                for (int paint = 0; paint < mesh.subMeshCount; paint++)
                {
                    told.Append(' ').Append(mesh.GetIndexCount(paint));
                }

                told.Append('\n');
                UnityEngine.Object.DestroyImmediate(mesh);
            }

            return told.ToString();
        }

        /// <summary>
        /// A piece of her cut before her match is made, of her sinking's own schedule made of her
        /// baked config as the menu makes it (DrawingWork.Drawn), is the piece her match cuts for
        /// her drawing (Pieces.Drawn).
        /// </summary>
        [Test]
        public void HerPiecesAreCutAheadAsHerMatchCutsThem()
        {
            NextMatch.Sinking sinking = Baked("freighter", "1");
            (MatchConfig _, MatchSim sim, ShapeWarmer.Rest? _) = sinking.Made(sinking.Own!);
            MatchConfig baked = sinking.Config!;
            SinkSchedule schedule = baked.Schedule();
            Assert.That(schedule, Is.Not.SameAs(sim.Schedule), "her match's schedule is its own");
            Assert.That(schedule.PieceCount(), Is.EqualTo(sim.Schedule.PieceCount()));
            Assert.That(schedule.PieceCount(), Is.GreaterThan(1), "she breaks");
            for (int piece = 1; piece < schedule.PieceCount(); piece++)
            {
                Assert.That(Told(DrawingWork.Drawn(baked.Ship, schedule, baked.Sea().Tear, piece)), Is.EqualTo(Told(sim.Pieces.Drawn(piece))), "piece " + piece);
            }
        }

        /// <summary>
        /// Her drawing worked out ahead as her sinking is baked, the whole of her dressed ahead
        /// already (FittingsAhead), and taken by the match a Play makes of her, is what her view
        /// works out of that match: each piece's layout, body, fittings, deck lights, lids and lamps.
        /// </summary>
        [Test]
        public void HerDrawingWorkedOutAheadIsTheOneHerViewWorksOut()
        {
            ModelKit kit = Kit();
            NextMatch.Sinking sinking = Baked("freighter", "1");
            MatchConfig baked = sinking.Config!;
            FittingsAhead.Begin(kit, baked.Ship, baked.Rules);
            DrawingAhead.Begin(kit, baked);
            (MatchConfig config, MatchSim sim, ShapeWarmer.Rest? _) = sinking.Made(sinking.Own!);
            DrawingWork? ahead = DrawingAhead.Take(config);
            Assert.That(ahead, Is.Not.Null, "the match made of her sinking takes it");
            ahead!.Dress(kit, config.Rules);
            DrawingWork here = DrawingWork.Begin(kit, sim);
            Assert.That(Task.WhenAll(ahead.All, here.All).Wait(TimeSpan.FromMinutes(3)), Is.True, "both worked out");
            Assert.That(ahead.Layouts.Count, Is.EqualTo(here.Layouts.Count));
            Assert.That(ahead.Layouts[0], Is.SameAs(config.Ship), "the whole of her is her very layout");
            for (int piece = 0; piece < here.Layouts.Count; piece++)
            {
                string named = "piece " + piece;
                Assert.That(Told(ahead.Layouts[piece]), Is.EqualTo(Told(here.Layouts[piece])), named + "'s layout");
                Assert.That(Told(ahead.Bodies[piece]!.Result), Is.EqualTo(Told(here.Bodies[piece]!.Result)), named + "'s body");
                Assert.That(ahead.Dressings[piece]!.Result.Dressed.Digest(), Is.EqualTo(here.Dressings[piece]!.Result.Dressed.Digest()), named + "'s fittings");
                Assert.That(ahead.DeckPlaces[piece]!.Result.Count, Is.EqualTo(here.DeckPlaces[piece]!.Result.Count), named + "'s deck lights");
                Assert.That(ahead.LidTiles[piece]?.Result.Count, Is.EqualTo(here.LidTiles[piece]?.Result.Count), named + "'s lids' tiles");
                Assert.That(Told(ahead.LampPlans[piece]!.Result), Is.EqualTo(Told(here.LampPlans[piece]!.Result)), named + "'s lamps");
            }
        }

        /// <summary>
        /// Her drawing begun ahead is taken by a match on her very layout and sinking alone,
        /// whatever else its choices — never by a sinking baked anew, as a typed seed's is, even
        /// of the same choices, nor by another ship —, and once; let go, none is taken.
        /// </summary>
        [Test]
        public void ADrawingAheadIsTakenOnlyByAMatchOnHerVeryLayoutAndSinking()
        {
            NextMatch.Sinking sinking = Baked("trawler", "7");
            MatchConfig baked = sinking.Config!;
            DrawingAhead.Begin(null, baked);
            Assert.That(DrawingAhead.Held, Is.True, "begun as her sinking is baked");

            NextMatch.Sinking anew = Baked("trawler", "7");
            (MatchConfig typed, MatchSim _, ShapeWarmer.Rest? _) = anew.Made(anew.Own!);
            Assert.That(DrawingAhead.Take(typed), Is.Null, "a sinking baked anew takes none, even of the same choices");
            MatchConfig other = new MatchChoices { Ship = "tug" }.WithSeed("7").Config(MatchRules.Load(Data))!;
            Assert.That(DrawingAhead.Take(other), Is.Null, "nor another ship");
            Assert.That(DrawingAhead.Held, Is.True, "which leave it held");

            MatchChoices played = sinking.Own!.WithSeed(sinking.Own.SeedText);
            played.Goal = played.Goal == MatchChoices.Survival ? MatchChoices.LastStanding : MatchChoices.Survival;
            (MatchConfig config, MatchSim _, ShapeWarmer.Rest? _) = sinking.Made(played);
            DrawingWork? taken = DrawingAhead.Take(config);
            Assert.That(taken, Is.Not.Null, "a Play on her sinking takes it, whatever its goal");
            Assert.That(DrawingAhead.Take(config), Is.Null, "taken once");
            Assert.That(taken!.All.Wait(TimeSpan.FromMinutes(2)), Is.True, "her drawing worked out");

            DrawingAhead.Begin(null, baked);
            DrawingAhead.Drop();
            Assert.That(DrawingAhead.Take(config), Is.Null, "let go, none is taken");
        }

        /// <summary>
        /// A body's runs are shared out at the priority of the thread asking for it
        /// (ShipDrawing.Shared): below the frames' where her drawing is worked out ahead
        /// (DrawingWork.Below), and there between a share of the machine's threads only
        /// (ShipDrawing.BelowShare); and the pool's threads are handed back at their own after.
        /// </summary>
        [Test]
        public void ABodysRunsAreSharedOutAtThePriorityOfTheThreadAskingForIt()
        {
            // How many threads at once worked its runs: each run held long enough for every helper to join.
            int Width()
            {
                System.Collections.Concurrent.ConcurrentDictionary<int, bool> threads = new System.Collections.Concurrent.ConcurrentDictionary<int, bool>();
                ShipDrawing.Shared(Environment.ProcessorCount * 4, () => 0, (_, run) =>
                {
                    threads[System.Threading.Thread.CurrentThread.ManagedThreadId] = true;
                    System.Threading.Thread.Sleep(5);
                });
                return threads.Count;
            }

            System.Threading.ThreadPriority[] Seen()
            {
                System.Threading.ThreadPriority[] seen = new System.Threading.ThreadPriority[64];
                ShipDrawing.Shared(seen.Length, () => 0, (_, run) =>
                {
                    seen[run] = System.Threading.Thread.CurrentThread.Priority;
                    System.Threading.Thread.Sleep(1);
                });
                return seen;
            }

            System.Threading.ThreadPriority own = System.Threading.Thread.CurrentThread.Priority;
            Assert.That(Seen(), Is.All.EqualTo(own), "asked at this thread's priority, at it");
            Assert.That(DrawingWork.Below(Seen).Result, Is.All.EqualTo(System.Threading.ThreadPriority.BelowNormal), "asked below the frames', below them");
            Assert.That(DrawingWork.Below(Width).Result, Is.LessThanOrEqualTo(Math.Max(1, Environment.ProcessorCount / ShipDrawing.BelowShare)), "and on a share of the machine's threads");
            System.Threading.ThreadPriority[] after = Task.WhenAll(Enumerable.Range(0, 64).Select(_ => Task.Run(() =>
            {
                System.Threading.Thread.Sleep(1);
                return System.Threading.Thread.CurrentThread.Priority;
            }))).Result;
            Assert.That(after, Is.All.EqualTo(System.Threading.ThreadPriority.Normal), "the pool's threads handed back at their own");
        }
    }
}
