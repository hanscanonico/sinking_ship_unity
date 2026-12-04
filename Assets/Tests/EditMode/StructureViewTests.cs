using System;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// The parts of her drawn apart (DrawnApart, StructureView), held to the Godot game's
    /// rules for them: a collapsing deck's way down to its wreck (ShipArt.wrecked), the floor
    /// it lands on, a funnel's turn as it falls (FunnelArt.turned), and her body leaving out
    /// what is drawn apart.
    /// </summary>
    public class StructureViewTests
    {
        private const double Close = 1e-9;

        private static ShipLayout Steamer()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            return MatchRules.Load(Path.Combine(root, "Data")).Ship!;
        }

        private static ShipPlatform Highest(ShipLayout layout)
        {
            ShipPlatform highest = layout.Platforms[0];
            foreach (ShipPlatform platform in layout.Platforms)
            {
                if (platform.Height > highest.Height)
                {
                    highest = platform;
                }
            }

            return highest;
        }

        [Test]
        public void ADeckStandsWhereItIsUntilItFalls()
        {
            ShipPlatform deck = Highest(Steamer());
            Transform3D wrecked = StructureView.Wrecked(deck, deck.Height - 3.0, 0.0);
            Assert.That(wrecked.Origin.Length(), Is.LessThan(Close));
            Assert.That((wrecked.Basis * Vec3.Up - Vec3.Up).Length(), Is.LessThan(Close));
        }

        [Test]
        public void AFallenDeckLiesLevelAPlankAndABeamOverTheFloorBeneath()
        {
            ShipPlatform deck = Highest(Steamer());
            double floor = deck.Height - 3.0;
            Transform3D wrecked = StructureView.Wrecked(deck, floor, 1.0);
            Assert.That((wrecked.Basis * Vec3.Up - Vec3.Up).Length(), Is.LessThan(1e-6), "level once down");
            Vec2 middle = deck.Area.GetCenter();
            Vec3 lands = (wrecked.Basis * new Vec3(middle.X, deck.Height, middle.Y)) + wrecked.Origin;
            Assert.That(lands.Y, Is.EqualTo(floor + StructureView.WreckLift).Within(1e-6));
        }

        [Test]
        public void AFallingDeckTipsOnTheWay()
        {
            ShipPlatform deck = Highest(Steamer());
            Transform3D halfway = StructureView.Wrecked(deck, deck.Height - 3.0, 0.5);
            double tipped = Math.Acos(Math.Min(1.0, (halfway.Basis * Vec3.Up).Dot(Vec3.Up)));
            Assert.That(tipped, Is.EqualTo(StructureView.WreckTilt).Within(1e-6));
        }

        [Test]
        public void ADeckLandsOnTheHighestDeckUnderItsMiddle()
        {
            ShipLayout layout = Steamer();
            ShipPlatform deck = Highest(layout);
            double floor = StructureView.FloorBeneath(layout, deck);
            Vec2 middle = deck.Area.GetCenter();
            foreach (ShipPlatform other in layout.Platforms)
            {
                if (other.Height < deck.Height && other.Contains(middle.X, middle.Y))
                {
                    Assert.That(other.Height, Is.LessThanOrEqualTo(floor), other.Name + " is higher under it");
                }
            }

            Assert.That(floor, Is.LessThanOrEqualTo(deck.Height));
        }

        [Test]
        public void AFunnelStandsUntilItCreaksThenFallsTheWayItsFallGoes()
        {
            ShipLayout layout = Steamer();
            ShipFitting funnel = layout.Structure!.Fittings.Find(each => each.Kind == ShipFitting.FittingKind.Funnel)!;
            Vec2 along = new Vec2(0.6, 0.8);
            FunnelFall fall = new FunnelFall(funnel, along, 100, 160, 200);
            double foot = FunnelRest.BreaksAt(layout, funnel);
            Vec3 top = funnel.Base + new Vec3(0.0, 6.0, 0.0);

            Transform3D before = StructureView.Turned(fall, 99.0, 90.0, foot);
            Assert.That(((before.Basis * top) + before.Origin - top).Length(), Is.LessThan(Close), "still before its creak");

            Transform3D down = StructureView.Turned(fall, 230.0, 90.0, foot);
            Vec3 moved = (down.Basis * top) + down.Origin - top;
            Assert.That((moved.X * along.X) + (moved.Z * along.Y), Is.GreaterThan(1.0), "over the way it falls");
            double over = Math.Acos(Math.Min(1.0, (down.Basis * Vec3.Up).Dot(Vec3.Up))) * 180.0 / Math.PI;
            Assert.That(over, Is.EqualTo(90.0).Within(1e-6), "lying flat with nothing in its way");
        }

        [Test]
        public void HerBodyLeavesOutWhatIsDrawnApart()
        {
            ShipLayout layout = Steamer();
            DrawnApart apart = DrawnApart.Of(layout, null);
            Assert.That(apart.Funnels.Count, Is.EqualTo(1), "the steamer's one funnel");

            MeshBuilder whole = new MeshBuilder(ShipDrawing.Paints);
            ShipDrawing.Body(layout, whole, new MeshBuilder(ShipDrawing.Paints), new MeshBuilder(1));
            MeshBuilder without = new MeshBuilder(ShipDrawing.Paints);
            ShipDrawing.Body(layout, without, new MeshBuilder(ShipDrawing.Paints), new MeshBuilder(1), apart);
            Assert.That(
                without.ToMesh("without").vertexCount,
                Is.LessThan(whole.ToMesh("whole").vertexCount),
                "her funnel is not in her body");
        }

        /// <summary>
        /// What is drawn apart of her is made under the node it is given, before her view has a
        /// ship to hang it from — MatchView makes it as her load's last step, under her ship still
        /// hidden —, once only, and over the frame it is given just as over one worked out for it
        /// (#312): made on her first frame shown, a frame worked out anew for every part of each
        /// funnel held that frame for two seconds. The steamer's funnels and doors, part by part.
        /// </summary>
        [Test]
        public void WhatIsDrawnApartIsMadeUnderTheNodeGivenOverTheFrameGiven()
        {
            ShipLayout layout = Steamer();
            Assert.That(DrawnApart.Of(layout, null).Funnels.Count, Is.GreaterThan(0), "the steamer's funnels are drawn apart");
            GameObject over = new GameObject("structure over a frame given");
            GameObject own = new GameObject("structure over its own frame");
            try
            {
                Transform overShip = new GameObject("Ship").transform;
                overShip.SetParent(over.transform, false);
                Transform ownShip = new GameObject("Ship").transform;
                ownShip.SetParent(own.transform, false);
                StructureView given = over.AddComponent<StructureView>();
                given.Make(layout, null, overShip, null, ShipDrawing.BodyFrame.Of(layout));
                own.AddComponent<StructureView>().Make(layout, null, ownShip, null, null);

                MeshFilter[] made = overShip.GetComponentsInChildren<MeshFilter>(true);
                MeshFilter[] alone = ownShip.GetComponentsInChildren<MeshFilter>(true);
                Assert.That(made.Length, Is.GreaterThan(2), "her funnels and doors made under the node given");
                Assert.That(made.Length, Is.EqualTo(alone.Length));
                for (int at = 0; at < made.Length; at++)
                {
                    Assert.That(made[at].name, Is.EqualTo(alone[at].name));
                    Assert.That(made[at].sharedMesh.vertices, Is.EqualTo(alone[at].sharedMesh.vertices), made[at].name + ": the same over the frame given");
                    Assert.That(made[at].sharedMesh.triangles, Is.EqualTo(alone[at].sharedMesh.triangles), made[at].name);
                }

                int nodes = overShip.childCount;
                given.Make(layout, null, overShip, null, null);
                Assert.That(overShip.childCount, Is.EqualTo(nodes), "made once only");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(over);
                UnityEngine.Object.DestroyImmediate(own);
            }
        }
    }
}
