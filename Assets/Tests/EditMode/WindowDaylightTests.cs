using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using SinkingShip.Game;
using UnityEditor;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// The day let in through her panes (WindowDaylight, #176): each pane that shows the day from
    /// inside her is a light into her room, as bright as the sky with the sun as high as it is,
    /// laid on the panes nearest the eye, none under the sea or her room's water.
    /// </summary>
    public class WindowDaylightTests
    {
        [Test]
        public void TheDayThroughAPaneDimsAsTheSunGoesDown()
        {
            Assert.That(WindowDaylight.Nits(WindowDaylight.HighSun), Is.EqualTo(WindowDaylight.DayNits * WindowDaylight.Through).Within(0.01f));
            Assert.That(WindowDaylight.Nits(60f), Is.EqualTo(WindowDaylight.Nits(WindowDaylight.HighSun)), "no brighter than the afternoon's");
            Assert.That(WindowDaylight.Nits(5f), Is.LessThan(WindowDaylight.Nits(20f)));
            Assert.That(WindowDaylight.Nits(-3f), Is.Zero, "none once the sun is down");
            Assert.That(WindowDaylight.SunDegrees(Quaternion.Euler(38f, 35f, 0f) * Vector3.forward), Is.EqualTo(38f).Within(0.01f));
        }

        [Test]
        public void TheSteamersPanesLetTheDayIntoHerRooms()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            ShipLayout layout = MatchRules.Load(Path.Combine(root, "Data")).Ship!;
            ModelKit? kit = AssetDatabase.LoadAssetAtPath<ModelKit>("Assets/Art/Models/ModelKit.asset");
            Assert.That(kit, Is.Not.Null, "no ModelKit.asset: make scene");
            Fittings fittings = new Fittings(kit!, layout);
            PortFittings.Dress(fittings);
            List<WindowDaylight.Pane> panes = fittings.Daylit;
            Assert.That(panes.Count, Is.GreaterThan(10), "her ports and windows let the day in");
            foreach (WindowDaylight.Pane pane in panes)
            {
                Assert.That(fittings.Inside(pane.At + (pane.Inward * 0.2f)), Is.True, "a pane's light goes into her room");
                Assert.That(pane.Wide, Is.GreaterThan(0.1f));
                Assert.That(pane.High, Is.GreaterThan(0.1f));
            }

            GameObject holder = new GameObject("daylight under test");
            try
            {
                WindowDaylight day = new WindowDaylight(panes, holder.transform);
                int cells = layout.Structure!.Cells.Count;
                ShipPose pose = new ShipPose(0.0, 0.0, 0.0, Transform3D.Identity)
                {
                    Levels = new double[cells],
                    Lit = new byte[cells],
                    Cells = new CellMap(layout.Structure),
                };
                for (int cell = 0; cell < cells; cell++)
                {
                    pose.Levels[cell] = -100.0;
                }

                Vec3 eye = Axes.ToSim(panes[0].At + (panes[0].Inward * 1.0f));
                day.Show(pose, eye, WindowDaylight.Nits(WindowDaylight.HighSun));
                Assert.That(day.Lit, Is.GreaterThan(0), "the panes near the eye let the day in");
                Assert.That(day.Lit, Is.LessThanOrEqualTo(WindowDaylight.Most));
                foreach (Light light in holder.GetComponentsInChildren<Light>())
                {
                    Assert.That(light.type, Is.EqualTo(LightType.Rectangle));
                    Assert.That(light.shadows, Is.EqualTo(LightShadows.None));
                    Assert.That((Axes.ToSim(light.transform.localPosition) - eye).Length(), Is.LessThan(WindowDaylight.Reach));
                }

                day.Show(pose, eye, 0f);
                Assert.That(day.Lit, Is.Zero, "no day at night");

                for (int cell = 0; cell < cells; cell++)
                {
                    pose.Levels[cell] = 100.0;
                }

                day.Show(pose, eye, WindowDaylight.Nits(WindowDaylight.HighSun));
                Assert.That(day.Lit, Is.Zero, "a flooded room lets no day in");
            }
            finally
            {
                Object.DestroyImmediate(holder);
            }
        }
    }
}
