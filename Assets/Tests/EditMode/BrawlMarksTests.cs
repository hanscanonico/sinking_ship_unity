using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// A brace's scuffs (BrawlMarks, the Godot game's test_brawl_marks): soft to every edge —
    /// nothing of them a hard-edged sticker — over its brace's arc, reaching past the body
    /// where the floor runs on and shrinking back toward its own edge rather than through a
    /// wall or over a railing; drawn only on a flat floor out of the sea, never on a stair or
    /// under the water; one to a seat, shown while it braces, and gone as a replay is sought.
    /// </summary>
    public class BrawlMarksTests
    {
        private static MatchSim Sim()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            MatchRules rules = MatchRules.Load(Path.Combine(root, "Data"));
            return MatchSim.Create(new MatchChoices().WithSeed("1701").Config(rules)!);
        }

        /// <summary>A seat's entry of a snapshot, braced on the floor under its feet.</summary>
        private static Dictionary<string, object> Braced(MatchSim sim, Vec3 feet)
        {
            List<Dictionary<string, object>> seats = (List<Dictionary<string, object>>)sim.Snapshot()["seats"];
            Dictionary<string, object> entry = new Dictionary<string, object>(seats[0]);
            entry["bracing"] = true;
            entry["out"] = false;
            entry["state"] = (int)PlayerState.PlayerBody.Grounded;
            entry["surface"] = sim.Surfaces.Landing(feet);
            return entry;
        }

        [Test]
        public void TheScuffsFadeOutToEveryEdgeWithinTheirReachAndArc()
        {
            MatchSim sim = Sim();
            double halfArc = sim.Config.Rules.BraceArcDeg * Math.PI / 180.0;
            int size = BrawlMarks.PictureSize;
            Color32[] picture = BrawlMarks.Picture(size, halfArc);
            Assert.That(picture.Length, Is.EqualTo(size * size));
            byte darkest = 0;
            for (int row = 0; row < size; row++)
            {
                for (int column = 0; column < size; column++)
                {
                    byte alpha = picture[(row * size) + column].a;
                    darkest = Math.Max(darkest, alpha);
                    double across = ((2.0 * (column + 0.5)) / size) - 1.0;
                    double along = ((2.0 * (row + 0.5)) / size) - 1.0;
                    double reach = Math.Sqrt((along * along) + (across * across));
                    double angle = Math.Abs(Math.Atan2(across, along));
                    if (reach >= BrawlMarks.ScuffTo - 0.01 || angle >= halfArc - 0.01)
                    {
                        Assert.That(alpha, Is.LessThanOrEqualTo(8), $"its edges fade out: row {row}, column {column}");
                    }

                    if (row == 0 || column == 0 || row == size - 1 || column == size - 1 || along <= 0.0)
                    {
                        Assert.That(alpha, Is.EqualTo(0), "nothing behind the feet nor at the picture's edge");
                    }
                }
            }

            Assert.That(darkest / 255.0, Is.GreaterThan(0.3), "and it shows");
            Assert.That(BrawlMarks.At(0.94, 0.0, halfArc).r, Is.GreaterThan(BrawlMarks.At(0.45, 0.0, halfArc).r), "a pale crescent past the dark smudge");
        }

        [Test]
        public void ABraceScuffsAFlatDryFloorAlone()
        {
            MatchSim sim = Sim();
            Surfaces surfaces = sim.Surfaces;
            ShipPose pose = sim.Schedule.PoseAt(0);
            Vec3 feet = new Vec3(-9.0, 0.0, -4.2);
            Dictionary<string, object> entry = Braced(sim, feet);
            Assert.That(BrawlMarks.Scuffed(entry, feet, surfaces, pose), Is.True, "on the main deck");
            Dictionary<string, object> stair = new Dictionary<string, object>(entry) { ["surface"] = surfaces.RampSurface(0) };
            Assert.That(BrawlMarks.Scuffed(stair, feet, surfaces, pose), Is.False, "never on a stair");
            Dictionary<string, object> unbraced = new Dictionary<string, object>(entry) { ["bracing"] = false };
            Assert.That(BrawlMarks.Scuffed(unbraced, feet, surfaces, pose), Is.False);
            Dictionary<string, object> swimming = new Dictionary<string, object>(entry) { ["state"] = (int)PlayerState.PlayerBody.Swimming };
            Assert.That(BrawlMarks.Scuffed(swimming, feet, surfaces, pose), Is.False);
            Dictionary<string, object> gone = new Dictionary<string, object>(entry) { ["out"] = true };
            Assert.That(BrawlMarks.Scuffed(gone, feet, surfaces, pose), Is.False);

            // Her sinking puts that deck under the sea at last: never scuffed there, however shallow.
            int awash = -1;
            for (int tick = 0; tick <= sim.Schedule.EndTick(); tick += 30)
            {
                ShipPose late = sim.Schedule.PoseAt(tick);
                if (late.Pieces.Count <= 1 && surfaces.Wet(feet, late))
                {
                    awash = tick;
                    break;
                }
            }

            Assert.That(awash, Is.GreaterThan(0), "her main deck goes under");
            Assert.That(BrawlMarks.Scuffed(entry, feet, surfaces, sim.Schedule.PoseAt(awash)), Is.False, "never under the sea");
        }

        /// <summary>
        /// On open deck the scuffs reach their full length; braced facing the deckhouse's wall,
        /// the railing at the deck's edge or the drop off the poop deck, they stop short of it,
        /// never shorter than the body's own radius.
        /// </summary>
        [Test]
        public void TheScuffsStopShortOfAWallAndARailing()
        {
            MatchSim sim = Sim();
            BrawlRules rules = sim.Config.Rules;
            Surfaces surfaces = sim.Surfaces;
            Vec3 open = new Vec3(-9.0, 0.0, 1.2);
            Assert.That(BrawlMarks.Fitted(open, 0.0, surfaces.Landing(open), surfaces, rules), Is.EqualTo(1.0), "open deck");
            (string Wall, Vec3 Feet, double Facing, double Room)[] walls =
            {
                ("the deckhouse's aft wall", new Vec3(-7.35, 0.0, 1.2), 0.0, 0.45),
                ("the port railing", new Vec3(-9.0, 0.0, -4.55), -Math.PI * 0.5, 0.45),
                ("the poop deck's forward edge", new Vec3(-14.45, 1.2, 0.0), 0.0, 0.45),
            };
            foreach ((string wall, Vec3 feet, double facing, double room) in walls)
            {
                double fit = BrawlMarks.Fitted(feet, facing, surfaces.Landing(feet), surfaces, rules);
                Assert.That(fit * BrawlMarks.ScuffReach, Is.LessThan(room), "short of " + wall);
                Assert.That(fit * BrawlMarks.ScuffReach, Is.GreaterThanOrEqualTo(rules.BodyRadius - 0.0001), "never under the body's radius: " + wall);
            }
        }

        /// <summary>
        /// One mark to a seat and no more: shown while its body braces on her deck, never for
        /// the seat looked out of, nor on a piece of her once broken or another frame's face;
        /// fitted again as the body moves; and every one gone as a replay is sought.
        /// </summary>
        [Test]
        public void OneMarkToASeatShownWhileItBracesAndGoneOnASeek()
        {
            MatchSim sim = Sim();
            int seats = sim.Config.Seats;
            ShipPose pose = sim.Schedule.PoseAt(0);
            Shader? shader = Shader.Find("HDRP/Decal");
            GameObject ship = new GameObject("Ship");
            try
            {
                BrawlMarks marks = new BrawlMarks(seats, sim.Config.Rules, ship.transform, shader != null ? new Material(shader) : null);
                Assert.That(marks.Count, Is.EqualTo(seats), "one to a seat");
                Vec3 open = new Vec3(-9.0, 0.0, 1.2);
                Dictionary<string, object> entry = Braced(sim, open);
                int deck = (int)Faces.Up.Deck;
                for (int seat = 0; seat < seats; seat++)
                {
                    Assert.That(marks.Show(seat, entry, 0, deck, open, 0.0, false, sim.Surfaces, pose), Is.True, "every seat bracing has its own");
                }

                Assert.That(marks.Show(seats, entry, 0, deck, open, 0.0, false, sim.Surfaces, pose), Is.False, "and none past the seats");
                Assert.That(marks.Fit(0), Is.EqualTo(1.0));
                if (marks.Decal(0) is { } decal)
                {
                    Assert.That(decal.fadeFactor, Is.EqualTo(1f));
                    Assert.That(decal.transform.parent.parent, Is.SameAs(ship.transform), "under her node, so it follows her pose");
                    Assert.That(decal.size.x, Is.EqualTo((float)(2.0 * BrawlMarks.ScuffReach)).Within(1e-4f));
                    Assert.That(decal.transform.localPosition, Is.EqualTo(Axes.Point(open)));
                }

                Assert.That(marks.Show(1, entry, 0, deck, open, 0.0, true, sim.Surfaces, pose), Is.False, "never the eyes' own");
                Assert.That(marks.Show(2, entry, 1, deck, open, 0.0, false, sim.Surfaces, pose), Is.False, "never once she has broken");
                Assert.That(marks.Show(3, entry, 0, deck + 1, open, 0.0, false, sim.Surfaces, pose), Is.False, "never on another frame's face");
                Dictionary<string, object> unbraced = new Dictionary<string, object>(entry) { ["bracing"] = false };
                Assert.That(marks.Show(0, unbraced, 0, deck, open, 0.0, false, sim.Surfaces, pose), Is.False, "gone as the brace ends");
                Assert.That(marks.Decal(0)?.fadeFactor ?? 0f, Is.EqualTo(0f));

                // Planted against the deckhouse's wall, the mark is fitted short of it, at once.
                Vec3 wall = new Vec3(-7.35, 0.0, 1.2);
                Dictionary<string, object> atWall = Braced(sim, wall);
                Assert.That(marks.Show(4, atWall, 0, deck, wall, 0.0, false, sim.Surfaces, pose), Is.True);
                Assert.That(marks.Fit(4), Is.LessThan(1.0), "fitted again as the body is moved");

                marks.Clear();
                for (int seat = 0; seat < seats; seat++)
                {
                    Assert.That(marks.Shown(seat), Is.False, "every mark gone on a seek");
                    Assert.That(marks.Decal(seat)?.fadeFactor ?? 0f, Is.EqualTo(0f));
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(ship);
            }
        }
    }
}
