using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using SinkingShip.Game;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace SinkingShip.Tests
{
    /// <summary>
    /// What the eye's room mirrors (EyeReflection, #224): a probe laid over the room the eye
    /// stands in, lighting only what is inside her, as bright as the sky's share there was cut.
    /// </summary>
    public class EyeReflectionTests
    {
        [Test]
        public void TheProbeLiesOverTheEyesRoomAndIsOffOutOfIt()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            ShipLayout layout = MatchRules.Load(Path.Combine(root, "Data")).Ship!;
            CellMap cells = new CellMap(layout.Structure!);
            GameObject holder = new GameObject("reflection under test");
            try
            {
                EyeReflection reflection = new EyeReflection(layout, cells, holder.transform);
                HDAdditionalReflectionData probe = holder.GetComponentInChildren<HDAdditionalReflectionData>(true);
                Assert.That(probe, Is.Not.Null);
                Assert.That((uint)probe.lightLayers, Is.EqualTo(MatchView.Inside), "it lights only what is inside her");
                Assert.That(probe.multiplier * EyeReflection.Sky, Is.EqualTo(EyeReflection.Seen).Within(1e-4f), "as bright as the sky's share inside her was cut");
                Assert.That(probe.realtimeMode, Is.EqualTo(ProbeSettings.RealtimeMode.OnDemand), "rendered as the eye comes in, not every frame");
                Assert.That(probe.timeSlicing, Is.True, "a face of its cube a frame: all six in one held the frame the eye came in for half a second (#312)");

                int tried = 0;
                for (int index = 0; index < layout.Rooms.Count && tried < 6; index++)
                {
                    ShipRoom room = layout.Rooms[index];
                    if (room.CrawlSpace || room.Area.Size.X < 2.0 || room.Area.Size.Y < 2.0)
                    {
                        continue;
                    }

                    Vec2 middle = room.Area.GetCenter();
                    Vec3 eye = new Vec3(middle.X, room.FloorHeight + 1.6, middle.Y);
                    int renders = EyeReflection.Renders;
                    reflection.Show(eye, tried * 10f);
                    if (reflection.Room < 0)
                    {
                        continue;
                    }

                    tried++;
                    Assert.That(EyeReflection.Renders, Is.EqualTo(renders + 1), room.Name + ": one render asked as the eye comes in");
                    Bounds box = EyeReflection.Box(layout.Rooms[reflection.Room], cells);
                    Assert.That(probe.gameObject.activeSelf, Is.True, room.Name);
                    Assert.That(probe.multiplier * EyeReflection.Sky, Is.EqualTo(EyeReflection.Seen).Within(1e-4f), room.Name + ": still as bright once woken, which HDRP took over from Unity's probe at one");
                    Assert.That((uint)probe.lightLayers, Is.EqualTo(MatchView.Inside), room.Name + ": once woken");
                    Assert.That(probe.timeSlicing, Is.True, room.Name + ": still a face a frame once woken");
                    Assert.That(box.Contains(Axes.Point(eye)), Is.True, room.Name + " found " + layout.Rooms[reflection.Room].Name + " box " + box + " eye " + Axes.Point(eye) + ": the eye stands in the box the probe mirrors");
                    Assert.That(probe.influenceVolume.boxSize.y, Is.GreaterThan(1.8f), room.Name + ": floor to deckhead");
                    Vector3 past = (probe.influenceVolume.boxSize - box.size) * 0.5f;
                    Assert.That(Mathf.Min(past.x, Mathf.Min(past.y, past.z)), Is.GreaterThan(EyeReflection.Blend), room.Name + ": its fade outside the room, so a mirror on its wall has the whole of it");
                    Assert.That((probe.transform.localPosition - box.center).magnitude, Is.LessThan(1e-3f));
                }

                Assert.That(tried, Is.GreaterThan(2), "the steamer's rooms are mirrored");
                reflection.Show(new Vec3(0.0, 60.0, 0.0), 100f);
                Assert.That(reflection.Room, Is.EqualTo(-1));
                Assert.That(probe.gameObject.activeSelf, Is.False, "out of every room, no probe");
            }
            finally
            {
                Object.DestroyImmediate(holder);
            }
        }
    }
}
