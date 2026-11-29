using System.IO;
using NUnit.Framework;
using SinkingShip.Game;

namespace SinkingShip.Tests
{
    /// <summary>The player's settings (GameSettings): the Godot game's defaults, kept to their ranges, saved and read back.</summary>
    public class GameSettingsTests
    {
        private string _path = "";

        [SetUp]
        public void MakePath()
        {
            _path = Path.Combine(Path.GetTempPath(), "sinking_ship_settings_" + System.Guid.NewGuid().ToString("N") + ".json");
        }

        [TearDown]
        public void RemovePath()
        {
            if (File.Exists(_path))
            {
                File.Delete(_path);
            }
        }

        [Test]
        public void NoneSavedIsTheGodotGamesDefaults()
        {
            GameSettings settings = GameSettings.Read(_path);
            Assert.That(settings.master, Is.EqualTo(0.8f));
            Assert.That(settings.music, Is.EqualTo(0.6f));
            Assert.That(settings.effects, Is.EqualTo(1f));
            Assert.That(settings.mouseDegPerPixel, Is.EqualTo(0.12f));
            Assert.That(settings.fovDeg, Is.EqualTo(90f));
            Assert.That(settings.invertY, Is.False);
            Assert.That(settings.vsync, Is.True);
        }

        [Test]
        public void SavedSettingsReadBack()
        {
            GameSettings settings = new GameSettings { music = 0.25f, invertY = true, fovDeg = 100f, window = GameSettings.Window.Windowed };
            settings.Save(_path);
            GameSettings read = GameSettings.Read(_path);
            Assert.That(read.music, Is.EqualTo(0.25f));
            Assert.That(read.invertY, Is.True);
            Assert.That(read.fovDeg, Is.EqualTo(100f));
            Assert.That(read.window, Is.EqualTo(GameSettings.Window.Windowed));
        }

        [Test]
        public void ASettingOutOfItsRangeIsKeptToIt()
        {
            File.WriteAllText(_path, "{\"master\": 4, \"fovDeg\": 10, \"mouseDegPerPixel\": -1, \"window\": 9}");
            GameSettings read = GameSettings.Read(_path);
            Assert.That(read.master, Is.EqualTo(1f));
            Assert.That(read.fovDeg, Is.EqualTo(GameSettings.FovMin));
            Assert.That(read.mouseDegPerPixel, Is.EqualTo(GameSettings.MouseMin));
            Assert.That(read.window, Is.EqualTo(GameSettings.Window.Borderless));
        }

        [Test]
        public void AFileThatIsNotSettingsIsTheDefaults()
        {
            File.WriteAllText(_path, "not json at all");
            Assert.That(GameSettings.Read(_path).music, Is.EqualTo(0.6f));
        }
    }
}
