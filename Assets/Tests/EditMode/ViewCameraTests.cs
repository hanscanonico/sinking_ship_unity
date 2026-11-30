using System;
using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using SinkingShip.Game;

namespace SinkingShip.Tests
{
    /// <summary>
    /// The views detached from a seat's eyes (ObserverCamera, FreeCamera, ViewCameras) and
    /// what the HUD says of them, held to the Godot game's observer and free cameras and its
    /// tests of them, on the sim's axes: x to her bow, y up, z to starboard.
    /// </summary>
    public class ViewCameraTests
    {
        private const double Close = 1e-9;

        private static readonly Rect2 Deck = new Rect2(-20.0, -5.0, 40.0, 10.0);

        [Test]
        public void TheObserverLooksAcrossHerBeamFromTheSideItWatches()
        {
            ObserverCamera starboard = new ObserverCamera();
            starboard.Reset(new Vec3(3.0, 1.0, 2.0), Deck);
            Assert.That(starboard.Yaw, Is.EqualTo(-Math.PI * 0.5), "from starboard it looks to port");
            Assert.That(starboard.Pitch, Is.EqualTo(-50.0 * Math.PI / 180.0).Within(Close), "down at her deck");
            Vec3 eye = starboard.Eye - starboard.Target;
            Assert.That(eye.X, Is.EqualTo(0.0).Within(Close));
            Assert.That(eye.Y, Is.EqualTo(24.0 * Math.Sin(50.0 * Math.PI / 180.0)).Within(Close));
            Assert.That(eye.Z, Is.EqualTo(24.0 * Math.Cos(50.0 * Math.PI / 180.0)).Within(Close), "off her starboard side");

            // The look reaches the target: the eye's offset is back along it.
            Vec3 ahead = Axes.Ahead(starboard.Yaw);
            Vec3 look = new Vec3(ahead.X * Math.Cos(starboard.Pitch), Math.Sin(starboard.Pitch), ahead.Z * Math.Cos(starboard.Pitch));
            Assert.That((eye.Normalized() + look).Length(), Is.LessThan(1e-6));

            ObserverCamera port = new ObserverCamera { Side = ObserverCamera.Beam.Port };
            port.Reset(Vec3.Zero, Deck);
            Assert.That(port.Yaw, Is.EqualTo(Math.PI * 0.5), "from port it looks to starboard");
            Assert.That(port.Eye.Z, Is.LessThan(0.0), "off her port side");
        }

        [Test]
        public void TheObserverKeepsItsTargetOnHerDecksAndClosesOnIt()
        {
            ObserverCamera observer = new ObserverCamera();
            observer.Reset(new Vec3(100.0, -3.0, -40.0), Deck);
            Assert.That(observer.Target, Is.EqualTo(new Vec3(20.0, 0.0, -5.0)), "held in her box, never under the sea");
            observer.Follow(new Vec3(0.0, 2.0, 0.0), 0.125);
            Assert.That(observer.Target.X, Is.EqualTo(10.0).Within(Close), "half way at four a second over an eighth");
            observer.Follow(new Vec3(0.0, 2.0, 0.0), 1.0);
            Assert.That(observer.Target, Is.EqualTo(new Vec3(0.0, 2.0, 0.0)));
        }

        [Test]
        public void TheWheelBringsTheObserverInNoNearerThanTwoMetresAndNoFartherThanItOpened()
        {
            ObserverCamera observer = new ObserverCamera();
            observer.Reset(Vec3.Zero, Deck);
            observer.Zoom(1.0);
            Assert.That(observer.Off, Is.EqualTo(24.0 * ObserverCamera.ZoomStep).Within(Close));
            observer.Zoom(-5.0);
            Assert.That(observer.Off, Is.EqualTo(24.0), "no farther than it opened");
            observer.Zoom(100.0);
            Assert.That(observer.Off, Is.EqualTo(ObserverCamera.Nearest));
        }

        [Test]
        public void ALongHullIsFramedWholeAndTheWheelBringsItToTheSeat()
        {
            Rect2 liner = new Rect2(-130.0, -14.0, 260.0, 28.0);
            ObserverCamera observer = new ObserverCamera();
            observer.Reset(new Vec3(60.0, 0.0, 5.0), liner);
            Assert.That(observer.WholeShip, Is.True);
            Assert.That(observer.Off, Is.EqualTo(260.0 * ObserverCamera.LongHullDistance).Within(Close));
            Assert.That(observer.Target, Is.EqualTo(new Vec3(0.0, 0.0, 0.0)), "her middle while it is as far off as it opened");
            observer.Zoom(1000.0);
            observer.Follow(new Vec3(60.0, 0.0, 5.0), 1.0);
            Assert.That(observer.Target, Is.EqualTo(new Vec3(60.0, 0.0, 5.0)), "on the seat at its nearest");
        }

        [Test]
        public void TheObserversSideIsNamedStarboardOrPort()
        {
            Assert.That(ObserverCamera.SideNamed("port"), Is.EqualTo(ObserverCamera.Beam.Port));
            Assert.That(ObserverCamera.SideNamed("STARBOARD"), Is.EqualTo(ObserverCamera.Beam.Starboard));
            Assert.That(ObserverCamera.SideNamed("aft"), Is.Null);
            MatchArguments parsed = MatchArguments.Parse(new[] { "game.exe", "--observer", "--observer-side=port" });
            Assert.That(parsed.Observer, Is.True);
            Assert.That(parsed.ObserverSide, Is.EqualTo(ObserverCamera.Beam.Port));
            Assert.That(MatchLoop.NamesAMatch(parsed), Is.False, "the observer is a way to look, not a match");
            Assert.That(MatchArguments.Parse(new[] { "game.exe" }).Observer, Is.False);
        }

        [Test]
        public void TheFreeCameraFliesLevelAlongItsLookAndClimbsByTheRise()
        {
            // Looking at her bow: forward is +x, right is starboard, +z.
            Vec3 ahead = FreeCamera.Step(0.0, new Vec2(0.0, -1.0), 0.0, 0.5);
            Assert.That(ahead.X, Is.EqualTo(FreeCamera.Speed * 0.5).Within(Close));
            Assert.That(ahead.Z, Is.EqualTo(0.0).Within(Close));
            Vec3 right = FreeCamera.Step(0.0, new Vec2(1.0, 0.0), 0.0, 1.0);
            Assert.That(right.Z, Is.EqualTo(FreeCamera.Speed).Within(Close), "right is to starboard");

            // Looking to starboard, back is toward port; a diagonal is no faster than straight.
            Vec3 back = FreeCamera.Step(Math.PI * 0.5, new Vec2(1.0, 1.0), 0.0, 1.0);
            Assert.That(new Vec3(back.X, 0.0, back.Z).Length(), Is.EqualTo(FreeCamera.Speed).Within(1e-9));
            Assert.That(back.Z, Is.LessThan(0.0));
            Vec3 up = FreeCamera.Step(0.0, new Vec2(0.0, 0.0), 3.0, 1.0);
            Assert.That(up, Is.EqualTo(new Vec3(0.0, FreeCamera.ClimbSpeed, 0.0)), "the rise held to one");
        }

        [Test]
        public void TheFreeCameraKeepsInsideItsBoxRoundHerDecks()
        {
            FreeCamera free = new FreeCamera();
            free.SetBounds(Deck, -30.0);
            Assert.That(free.Low, Is.EqualTo(new Vec3(-40.0, -30.0, -25.0)));
            Assert.That(free.High, Is.EqualTo(new Vec3(40.0, FreeCamera.Ceiling, 25.0)));
            free.Position = new Vec3(0.0, 0.0, 0.0);
            free.Fly(new Vec2(0.0, 0.0), -1.0, 100.0);
            Assert.That(free.Position.Y, Is.EqualTo(-30.0), "down to its floor and no lower");
        }

        [Test]
        public void TheFreeCameraTurnsAndHoldsItsPitchShortOfStraight()
        {
            FreeCamera free = new FreeCamera();
            free.Turn(0.25, 0.1);
            Assert.That(free.Yaw, Is.EqualTo(0.25).Within(Close));
            Assert.That(free.Pitch, Is.EqualTo(0.1).Within(Close));
            free.Turn(Math.PI * 2.0, 10.0);
            Assert.That(free.Yaw, Is.EqualTo(0.25).Within(1e-9), "wrapped round");
            Assert.That(free.Pitch, Is.EqualTo(FreeCamera.PitchLimitDeg * Math.PI / 180.0).Within(Close));
        }

        [Test]
        public void TheFreeCameraStartsBehindAndOverTheSeatLookingAtIt()
        {
            FreeCamera free = new FreeCamera();
            Vec3 head = new Vec3(5.0, 3.0, 1.0);
            free.Start(head, new Vec3(1.0, -0.4, 0.0));
            Assert.That(free.Position.X, Is.EqualTo(5.0 - FreeCamera.StartBack).Within(Close), "behind it along where it looked");
            Assert.That(free.Position.Y, Is.EqualTo(3.0 + FreeCamera.StartRise).Within(Close));
            Assert.That(free.Yaw, Is.EqualTo(0.0).Within(Close), "looking the way it looked");
            Assert.That(free.Pitch, Is.LessThan(0.0), "down at it");

            free.Start(new Vec3(0.0, -10.0, 0.0), new Vec3(0.0, 0.0, 1.0));
            Assert.That(free.Position.Y, Is.EqualTo(FreeCamera.SeaClearance), "over the sea whatever the seat");
        }

        [Test]
        public void TheFreeCameraTogglesOnlyWhileItMayFlyAndFollowsUntilFlown()
        {
            FreeCamera free = new FreeCamera();
            free.Toggle(false);
            Assert.That(free.Active, Is.False, "never while the local seat plays");
            free.Toggle(true);
            Assert.That(free.Active, Is.True);
            free.Position = new Vec3(0.0, 5.0, 0.0);
            free.ToggleFollow(new Vec3(0.0, 2.0, 3.0));
            Assert.That(free.Following, Is.True);
            free.Trail(new Vec3(10.0, 2.0, 3.0), 1.0);
            Assert.That(free.Position, Is.EqualTo(new Vec3(10.0, 5.0, 0.0)), "kept at its offset from the seat");
            free.Turn(0.3, 0.0);
            Assert.That(free.Following, Is.True, "turning never lets go");
            free.Leave();
            Assert.That(free.Active, Is.True, "following, it goes on to the seat cycled to");
            free.Fly(new Vec2(1.0, 0.0), 0.0, 0.1);
            Assert.That(free.Following, Is.False, "flown, it lets go");
            free.Leave();
            Assert.That(free.Active, Is.False, "not following, a switch of seat is back to the eyes");
            free.Toggle(true);
            free.Keep(false);
            Assert.That(free.Active, Is.False, "the match over, back to the eyes");
        }

        [Test]
        public void AWatchersFreeCameraOpensFramingTheWholeShipFromHerStarboardSide()
        {
            FreeCamera free = new FreeCamera();
            free.FrameShip(Deck);
            double down = FreeCamera.FramePitchDeg * Math.PI / 180.0;
            Assert.That(free.Position.X, Is.EqualTo(0.0).Within(Close));
            Assert.That(free.Position.Y, Is.EqualTo(Math.Sin(down) * FreeCamera.FrameDistance).Within(Close));
            Assert.That(free.Position.Z, Is.EqualTo(Math.Cos(down) * FreeCamera.FrameDistance).Within(Close));
            Assert.That(free.Yaw, Is.EqualTo(-Math.PI * 0.5), "looking to port");
            Assert.That(free.Pitch, Is.EqualTo(-down).Within(Close));
        }

        [Test]
        public void TheFreeCamerasFloorIsUnderHerDeepestOrOverTheBottom()
        {
            Assert.That(FreeCamera.FloorUnder(50.0, 0.0), Is.EqualTo(-70.0), "no bottom: her reach and the margin under it");
            Assert.That(FreeCamera.FloorUnder(50.0, 30.0), Is.EqualTo(-29.0), "a metre over a shallower bottom");
            Assert.That(FreeCamera.FloorUnder(50.0, 4000.0), Is.EqualTo(-70.0));
            Assert.That(FreeCamera.FloorUnder(0.0, 0.5), Is.EqualTo(0.0), "never over the surface");
            Assert.That(FreeCamera.ReachOf(null, 10.0), Is.EqualTo(0.0));

            ShipStructure box = new ShipStructure();
            box.Sections.Add(new HullSection { X = 0.0, Length = 30.0, Outline = new[] { new Vec2(-4.0, -6.0), new Vec2(4.0, 6.0) } });
            Assert.That(FreeCamera.ReachOf(box, 10.0), Is.EqualTo(10.0 + Math.Sqrt((30.0 * 30.0) + (12.0 * 12.0) + (8.0 * 8.0))).Within(Close));
        }

        [Test]
        public void TheFreeCameraMayFlyOnlyOnceTheLocalSeatIsOutOrForAWatcher()
        {
            Dictionary<string, object> Snapshot(bool localOut, MatchState.MatchPhase phase) => new Dictionary<string, object>
            {
                { "phase", (int)phase },
                {
                    "seats", new List<Dictionary<string, object>>
                    {
                        new Dictionary<string, object> { { "out", localOut } },
                        new Dictionary<string, object> { { "out", false } },
                    }
                },
            };

            Assert.That(ViewCameras.MayFly(Snapshot(false, MatchState.MatchPhase.Live), 0, false), Is.False);
            Assert.That(ViewCameras.MayFly(Snapshot(true, MatchState.MatchPhase.Live), 0, false), Is.True);
            Assert.That(ViewCameras.MayFly(Snapshot(true, MatchState.MatchPhase.Live), 0, true), Is.False, "never from the observer's");
            Assert.That(ViewCameras.MayFly(Snapshot(false, MatchState.MatchPhase.Live), -1, false), Is.True, "a watcher's all match long");
            Assert.That(ViewCameras.MayFly(Snapshot(true, MatchState.MatchPhase.Ended), 0, false), Is.False, "never once it has ended");
        }

        [Test]
        public void TheSpectatingLineSaysTheFreeCamerasKeys()
        {
            Assert.That(
                HudText.Spectating(PlayerState.Cause.Cold, 5, 8, 3, false, false, false, false),
                Is.EqualTo("Overboard — 5th of 8   ·   through Bot 3's eyes\nQ / E to switch   ·   C free camera\nB ghost"));
            Assert.That(
                HudText.Spectating(PlayerState.Cause.Cold, 5, 8, 3, false, false, true, false),
                Is.EqualTo("Overboard — 5th of 8   ·   free camera\nQ / E to switch   ·   C eyes\nV follow   ·   B ghost"));
            Assert.That(
                HudText.Spectating(PlayerState.Cause.WithHer, 5, 8, 3, false, false, true, true),
                Does.EndWith("\nV let go   ·   B ghost"));
            Assert.That(
                HudText.Spectating(PlayerState.Cause.Cold, 5, 8, 0, false, true, false, false),
                Is.EqualTo("Overboard — 5th of 8   ·   watching you\nQ / E to switch"), "no free camera from the observer's");
            Assert.That(HudText.Observing(2), Is.EqualTo("watching Bot 2"));
        }

        [Test]
        public void TheWatchersLineNamesTheViewAndItsKeys()
        {
            Assert.That(
                HudText.Watching(1, false, false, true),
                Is.EqualTo("Watching   ·   watching Bot 2\nQ / E to switch"),
                "no free camera from the observer's");
            Assert.That(
                HudText.Watching(0, false, false),
                Is.EqualTo("Watching   ·   through Bot 1's eyes\nQ / E to switch   ·   C free camera\nB ghost"));
            Assert.That(
                HudText.Watching(2, true, false),
                Is.EqualTo("Watching   ·   free camera\nQ / E to switch   ·   C eyes\nV follow   ·   B ghost"));
            Assert.That(HudText.Watching(2, true, true), Does.StartWith("Watching   ·   following Bot 3\n"));
        }

        /// <summary>The ghost's key ends the line, into it or back to the eyes from it, which the line then names (the Godot game's test_hud).</summary>
        [Test]
        public void TheLineSaysHowIntoTheGhostAndBack()
        {
            Assert.That(
                HudText.Spectating(PlayerState.Cause.Cold, 3, 8, 3, false, false, false, false, true),
                Is.EqualTo("Overboard — 3rd of 8   ·   ghost\nQ / E to switch   ·   C free camera\nB eyes"));
            Assert.That(
                HudText.Watching(2, false, false, false, true),
                Is.EqualTo("Watching   ·   ghost\nQ / E to switch   ·   C free camera\nB eyes"));
            Assert.That(HudText.Watching(1, false, false, true, true), Does.Not.Contain("B "), "no ghost from the observer's");
        }

        /// <summary>The ghost is offered whenever the free camera is, and opens the free camera where nothing of her is under the seat watched.</summary>
        [Test]
        public void TheGhostStandsAtTheSeatWatchedOrTheFreeCameraOpens()
        {
            string root = System.IO.Path.GetFullPath(System.IO.Path.Combine(UnityEngine.Application.dataPath, "..", "Data"));
            MatchConfig config = new MatchChoices { Ship = "trawler" }.WithSeed("7").Config(MatchRules.Load(root))!;
            MatchSim sim = MatchSim.Create(config);
            ViewCameras cameras = new ViewCameras(config, false, ObserverCamera.Beam.Starboard, true);
            Dictionary<string, object> snapshot = sim.Snapshot();
            Vec3 ahead = new Vec3(1.0, 0.0, 0.0);
            cameras.ToggleGhost(snapshot, -1, 2, Vec3.Zero, ahead);
            Assert.That(cameras.Walking, Is.True, "on her deck where seat 2 stands");
            Assert.That(cameras.Free.Active, Is.False);
            Vec3 seat = sim.State.Seats[2].Pos;
            Assert.That(cameras.Ghost.Body!.Pos.X, Is.EqualTo(seat.X).Within(1e-9));
            Assert.That(cameras.Ghost.Body.Pos.Z, Is.EqualTo(seat.Z).Within(1e-9));
            cameras.ToggleGhost(snapshot, -1, 2, Vec3.Zero, ahead);
            Assert.That(cameras.Walking, Is.False, "and back to the eyes");

            sim.State.Seats[2].Pos = new Vec3(0.0, 0.0, 200.0);
            cameras.ToggleGhost(sim.Snapshot(), -1, 2, Vec3.Zero, ahead);
            Assert.That(cameras.Walking, Is.False, "nothing of her under a seat far out in the sea");
            Assert.That(cameras.Free.Active, Is.True, "so the free camera");
        }
    }
}
