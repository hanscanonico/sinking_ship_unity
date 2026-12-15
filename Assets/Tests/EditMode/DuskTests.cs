using System.IO;
using NUnit.Framework;
using SinkingShip.Game;

namespace SinkingShip.Tests
{
    /// <summary>
    /// The time of day (Dusk, TimeOfDay): which one a run is seen in, from the command line, a
    /// capture and the settings; the gloom the Godot game's dusk takes from the sinking's
    /// progress, and the sun it sets here; and the haze by her length.
    /// </summary>
    public class DuskTests
    {
        [Test]
        public void ATimeIsReadByItsCodeAnyCase()
        {
            Assert.That(Dusk.Parse("dusk"), Is.EqualTo(TimeOfDay.Dusk));
            Assert.That(Dusk.Parse(" Dusk "), Is.EqualTo(TimeOfDay.Dusk));
            Assert.That(Dusk.Parse("AFTERNOON"), Is.EqualTo(TimeOfDay.Afternoon));
            Assert.That(Dusk.Parse("night"), Is.Null);
            Assert.That(Dusk.Parse(""), Is.Null);
            Assert.That(Dusk.Parse(null), Is.Null);
            foreach (TimeOfDay time in new[] { TimeOfDay.Afternoon, TimeOfDay.Dusk })
            {
                Assert.That(Dusk.Parse(Dusk.Code(time)), Is.EqualTo(time));
            }

            Assert.That(Dusk.Names.Length, Is.EqualTo(Dusk.Codes.Length));
        }

        /// <summary>The times of day a room may be drawn in (the sim's RoomChoices.Times) are the drawing's, by the same codes.</summary>
        [Test]
        public void TheTimesOfDayARoomChoosesAreTheDrawings()
        {
            Assert.That(SinkingShip.Core.Net.RoomChoices.Times, Is.EqualTo(Dusk.Codes));
        }

        [Test]
        public void TheCommandLineRulesThenACaptureThenTheSettings()
        {
            Assert.That(Dusk.Chosen("dusk", true, "afternoon"), Is.EqualTo(TimeOfDay.Dusk), "--time= over all");
            Assert.That(Dusk.Chosen("afternoon", false, "dusk"), Is.EqualTo(TimeOfDay.Afternoon));
            Assert.That(Dusk.Chosen("", true, "dusk"), Is.EqualTo(TimeOfDay.Afternoon), "a capture is the afternoon's unless told");
            Assert.That(Dusk.Chosen("", false, "dusk"), Is.EqualTo(TimeOfDay.Dusk), "the settings'");
            Assert.That(Dusk.Chosen("noon", false, "dusk"), Is.EqualTo(TimeOfDay.Dusk), "a time it has no name for is none");
            Assert.That(Dusk.Chosen("", false, "nonsense"), Is.EqualTo(TimeOfDay.Afternoon), "the game's own");
        }

        [Test]
        public void TheArgumentIsKeptAsGiven()
        {
            MatchArguments parsed = MatchArguments.Parse(new[] { "game.exe", "--time=dusk", "--seed=7" });
            Assert.That(parsed.Time, Is.EqualTo("dusk"));
            Assert.That(MatchArguments.Parse(new[] { "game.exe" }).Time, Is.Empty);
        }

        [Test]
        public void TheSettingsKeepTheAfternoonUntilTheDuskIsPicked()
        {
            string path = Path.Combine(Path.GetTempPath(), "sinking_ship_dusk_" + System.Guid.NewGuid().ToString("N") + ".json");
            try
            {
                Assert.That(GameSettings.Read(path).timeOfDay, Is.EqualTo("afternoon"));
                new GameSettings { timeOfDay = "dusk" }.Save(path);
                Assert.That(GameSettings.Read(path).timeOfDay, Is.EqualTo("dusk"));
                File.WriteAllText(path, "{\"timeOfDay\": \"midnight\"}");
                Assert.That(GameSettings.Read(path).timeOfDay, Is.EqualTo("afternoon"), "a time it has no name for is kept to the afternoon");
                File.WriteAllText(path, "{\"timeOfDay\": \"Dusk\"}");
                Assert.That(GameSettings.Read(path).timeOfDay, Is.EqualTo("dusk"));
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Test]
        public void TheGloomIsTheGodotGamesFromTheSinkingsProgress()
        {
            Assert.That(Dusk.GloomAt(0, 9000), Is.EqualTo(0.0));
            double whole = 34.0 * Dusk.GloomStep;
            Assert.That(Dusk.GloomAt(9000, 9000), Is.EqualTo(whole).Within(1e-12), "0.7 is 33.6 steps of 1/48, and Godot snaps it to 34");
            Assert.That(Dusk.GloomAt(20000, 9000), Is.EqualTo(whole).Within(1e-12), "held once she is gone");
            Assert.That(Dusk.GloomAt(-5, 9000), Is.EqualTo(0.0));
            Assert.That(Dusk.GloomAt(4500, 9000), Is.EqualTo(Dusk.GloomStep * 8.0).Within(1e-12), "0.7 by the square of a half, 0.175, is eight steps of 1/48");
            Assert.That(Dusk.GloomAt(500, 0), Is.EqualTo(0.0), "a sinking with no end has none");
            Assert.That(Dusk.GloomAt(500, -1), Is.EqualTo(0.0));
            double last = 0.0;
            for (int tick = 0; tick <= 9000; tick += 30)
            {
                double gloom = Dusk.GloomAt(tick, 9000);
                Assert.That(gloom, Is.GreaterThanOrEqualTo(last), "it only deepens");
                double steps = gloom / Dusk.GloomStep;
                Assert.That(steps, Is.EqualTo(System.Math.Round(steps)).Within(1e-9), "in whole steps");
                last = gloom;
            }
        }

        [Test]
        public void TheSunGoesDownWithTheGloom()
        {
            Assert.That(Dusk.SunDeg(0.0), Is.EqualTo(Dusk.HighDeg));
            Assert.That(Dusk.SunDeg(Dusk.Gloom), Is.EqualTo(Dusk.LowDeg).Within(1e-5f));
            Assert.That(Dusk.SunDeg(5.0), Is.EqualTo(Dusk.LowDeg).Within(1e-5f));
            Assert.That(Dusk.SunDeg(Dusk.Gloom * 0.5), Is.EqualTo((Dusk.HighDeg + Dusk.LowDeg) * 0.5f).Within(1e-5f));
            Assert.That(Dusk.HighDeg, Is.GreaterThan(0f), "she is struck in the sunset, not after it");
            Assert.That(Dusk.LowDeg, Is.LessThan(0f).And.GreaterThan(-6f), "and goes down in its twilight, not the night");
        }

        [Test]
        public void TheHazeReachesAsFarAsHerLengthAsks()
        {
            Assert.That(Dusk.HazeFor(40.0), Is.EqualTo(Dusk.HazeMetres));
            Assert.That(Dusk.HazeFor(Dusk.HazeLength), Is.EqualTo(Dusk.HazeMetres));
            Assert.That(Dusk.HazeFor(269.0), Is.EqualTo(Dusk.HazeMetres * 269.0 / Dusk.HazeSpan).Within(1e-9));
        }
    }
}
