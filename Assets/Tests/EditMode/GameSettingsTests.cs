using System.IO;
using NUnit.Framework;
using SinkingShip.Game;
using UnityEngine.Rendering.HighDefinition;

namespace SinkingShip.Tests
{
    /// <summary>The player's settings (GameSettings): the Godot game's defaults, kept to their ranges, saved and read back; and the graphics presets they pick (GraphicsQuality).</summary>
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

        [Test]
        public void TheGraphicsAreTheGamesOwnUntilPicked()
        {
            GameSettings settings = GameSettings.Read(_path);
            Assert.That(settings.quality, Is.EqualTo(GameSettings.Automatic));
            Assert.That(settings.renderScale, Is.EqualTo(GameSettings.Automatic));
            Assert.That(settings.Preset(), Is.EqualTo(GraphicsQuality.Preset.High), "the look as tuned, on a desktop");
            Assert.That(settings.RenderScale(), Is.EqualTo(1f));
            Assert.That(settings.maxFps, Is.EqualTo(0), "no cap");
            Assert.That(settings.showFps, Is.True, "the Godot game's default");
        }

        [Test]
        public void APresetBringsItsRenderScaleUntilOneIsPicked()
        {
            GameSettings settings = new GameSettings { quality = (int)GraphicsQuality.Preset.Low };
            Assert.That(settings.RenderScale(), Is.EqualTo(0.5f));
            settings.renderScale = 0.8f;
            Assert.That(settings.RenderScale(), Is.EqualTo(0.8f), "the player's over the preset's");
            settings.quality = (int)GraphicsQuality.Preset.High;
            Assert.That(settings.RenderScale(), Is.EqualTo(0.8f));
        }

        [Test]
        public void GraphicsOutOfTheirRangeAreKeptToThem()
        {
            File.WriteAllText(_path, "{\"quality\": 9, \"renderScale\": 0.1, \"maxFps\": 75}");
            GameSettings read = GameSettings.Read(_path);
            Assert.That(read.Preset(), Is.EqualTo(GraphicsQuality.Preset.High));
            Assert.That(read.renderScale, Is.EqualTo(GraphicsQuality.ScaleMin));
            Assert.That(read.maxFps, Is.EqualTo(0), "a cap not on offer is none");
            File.WriteAllText(_path, "{\"quality\": -7, \"renderScale\": 0.73, \"maxFps\": 144}");
            read = GameSettings.Read(_path);
            Assert.That(read.quality, Is.EqualTo(GameSettings.Automatic));
            Assert.That(read.renderScale, Is.EqualTo(0.75f), "to the nearest 5 %");
            Assert.That(read.maxFps, Is.EqualTo(144));
        }

        [Test]
        public void SavedGraphicsReadBack()
        {
            new GameSettings { quality = 1, renderScale = 0.6f, maxFps = 60, showFps = false }.Save(_path);
            GameSettings read = GameSettings.Read(_path);
            Assert.That(read.Preset(), Is.EqualTo(GraphicsQuality.Preset.Medium));
            Assert.That(read.RenderScale(), Is.EqualTo(0.6f));
            Assert.That(read.maxFps, Is.EqualTo(60));
            Assert.That(read.showFps, Is.False);
        }

        [Test]
        public void HighTurnsNothingOffAndEachLowerPresetTurnsOffWhatTheOneAboveDoes()
        {
            Assert.That(GraphicsQuality.Of(GraphicsQuality.Preset.High).Off, Is.Empty, "the look as tuned");
            foreach (FrameSettingsField field in GraphicsQuality.Of(GraphicsQuality.Preset.Medium).Off)
            {
                Assert.That(GraphicsQuality.TurnsOff(GraphicsQuality.Preset.Low, field), Is.True, field.ToString());
            }

            Assert.That(GraphicsQuality.Governed(), Is.EquivalentTo(GraphicsQuality.Of(GraphicsQuality.Preset.Low).Off));
            Assert.That(GraphicsQuality.TurnsOff(GraphicsQuality.Preset.Low, FrameSettingsField.Water), Is.False, "the sea is always drawn");
            Assert.That(GraphicsQuality.TurnsOff(GraphicsQuality.Preset.Low, FrameSettingsField.Antialiasing), Is.False, "the upscale needs its TAA");
            Assert.That(GraphicsQuality.Of(GraphicsQuality.Preset.Low).RenderScale, Is.EqualTo(GraphicsQuality.ScaleMin));
            Assert.That(GraphicsQuality.Of(99), Is.EqualTo(GraphicsQuality.Preset.High));
        }

        [Test]
        public void TheReadoutSaysTheFrameRateWhole()
        {
            Assert.That(GraphicsLook.FpsText(59.6f), Is.EqualTo("60 FPS"));
        }
    }
}
