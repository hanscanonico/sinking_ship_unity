using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using SinkingShip.Game;
using UnityEngine;

namespace SinkingShip.Tests
{
    /// <summary>
    /// The meshes a ship is drawn with (ShipDrawing), held to her data: nothing of her is
    /// drawn outside the box her layout and her sections span, and the axes are not mirrored
    /// on the way (Axes) — what is to starboard in the sim is on Unity's +x, her bow on +z.
    /// </summary>
    public class ShipDrawingTests
    {
        private static ShipLayout Steamer()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            return MatchRules.Load(Path.Combine(root, "Data")).Ship!;
        }

        [Test]
        public void TheSteamerIsDrawnWithinHerData()
        {
            ShipLayout layout = Steamer();
            MeshBuilder open = new MeshBuilder(ShipDrawing.Paints);
            MeshBuilder indoor = new MeshBuilder(ShipDrawing.Paints);
            MeshBuilder excluder = new MeshBuilder(1);
            ShipDrawing.Body(layout, open, indoor, excluder);
            ShipDrawing.Railings(open, layout, 1.0, new HashSet<int>());

            ShipStructure structure = layout.Structure!;
            double aft = structure.Sections[0].X - (structure.Sections[0].Length * 0.5);
            HullSection last = structure.Sections[structure.Sections.Count - 1];
            double fore = last.X + (last.Length * 0.5);
            double beam = 0.0;
            double top = 0.0;
            foreach (HullSection section in structure.Sections)
            {
                foreach (Vec2 point in section.Outline)
                {
                    beam = System.Math.Max(beam, System.Math.Abs(point.X));
                }
            }

            foreach (ShipBlocker blocker in layout.Blockers)
            {
                top = System.Math.Max(top, blocker.Top);
            }

            const float Slack = 0.2f;
            foreach (MeshBuilder builder in new[] { open, indoor, excluder })
            {
                Bounds bounds = builder.ToMesh("drawn").bounds;
                Assert.That(bounds.min.z, Is.GreaterThan(aft - Slack), "aft of her stern");
                Assert.That(bounds.max.z, Is.LessThan(fore + Slack), "ahead of her stem");
                Assert.That(bounds.min.x, Is.GreaterThan(-beam - Slack), "outboard to port");
                Assert.That(bounds.max.x, Is.LessThan(beam + Slack), "outboard to starboard");
                Assert.That(bounds.min.y, Is.GreaterThan(structure.KeelY - (2f * ShipDrawing.LadderDraft)), "under her keel");
                Assert.That(bounds.max.y, Is.LessThan(top + Slack), "over her tallest blocker");
            }

            Assert.That(indoor.IsEmpty(), Is.False, "the faces that look into her cells");
            Assert.That(excluder.IsEmpty(), Is.False, "the sea's excluder");
        }

        [Test]
        public void StarboardIsUnitysRightOfAnEyeLookingAtHerBow()
        {
            Vector3 bow = Axes.Point(new Vec3(1.0, 0.0, 0.0));
            Vector3 starboard = Axes.Point(new Vec3(0.0, 0.0, 1.0));
            Quaternion atBow = Quaternion.LookRotation(bow, Vector3.up);
            Assert.That(Vector3.Dot(atBow * Vector3.right, starboard), Is.EqualTo(1f).Within(1e-6f));

            // A list to starboard — the sim turns her about her bow's axis — takes her
            // starboard side down in Unity too, and a look yaw of a quarter turn looks there.
            Basis listed = new Basis(new Vec3(1.0, 0.0, 0.0), SimMath.DegToRad(10.0));
            Vector3 side = Axes.Rotation(listed) * starboard;
            Vector3 simSide = Axes.Point(listed * new Vec3(0.0, 0.0, 1.0));
            Assert.That(Vector3.Distance(side, simSide), Is.LessThan(1e-5f));
            Assert.That(Vector3.Distance(Axes.Point(Axes.Ahead(System.Math.PI * 0.5)), starboard), Is.LessThan(1e-6f));
            Assert.That(Axes.ToSim(Axes.Point(new Vec3(1.0, 2.0, 3.0))), Is.EqualTo(new Vec3(1.0, 2.0, 3.0)));
        }

        [Test]
        public void EveryCornerHasItsPlaceOnItsPaintInMetres()
        {
            ShipLayout layout = Steamer();
            MeshBuilder open = new MeshBuilder(ShipDrawing.Paints);
            MeshBuilder indoor = new MeshBuilder(ShipDrawing.Paints);
            ShipDrawing.Body(layout, open, indoor, new MeshBuilder(1));
            foreach (MeshBuilder builder in new[] { open, indoor })
            {
                Mesh mesh = builder.ToMesh("drawn");
                Assert.That(mesh.uv.Length, Is.EqualTo(mesh.vertexCount), "a place for every corner");
                Assert.That(mesh.tangents.Length, Is.EqualTo(mesh.vertexCount), "a tangent for every corner");
                foreach (Vector4 tangent in mesh.tangents)
                {
                    Assert.That(((Vector3)tangent).magnitude, Is.EqualTo(1f).Within(1e-3f));
                    Assert.That(Mathf.Abs(tangent.w), Is.EqualTo(1f));
                }
            }

            // A deck's planks run fore and aft: on a face that looks up, a metre along her is a
            // metre along its paint, and a metre across her a metre across it.
            Mesh drawn = open.ToMesh("drawn");
            Vector3[] points = drawn.vertices;
            Vector3[] normals = drawn.normals;
            Vector2[] places = drawn.uv;
            int planked = 0;
            foreach (int corner in drawn.GetTriangles((int)ShipPaint.Deck))
            {
                if (normals[corner].y > 0.99f)
                {
                    Assert.That(places[corner].x, Is.EqualTo(points[corner].z).Within(1e-4f));
                    Assert.That(places[corner].y, Is.EqualTo(points[corner].x).Within(1e-4f));
                    planked++;
                }
            }

            Assert.That(planked, Is.GreaterThan(0), "a deck in the open air");
        }

        [Test]
        public void AFaceInsideHerTakesTheCoatOfItsRoom()
        {
            ShipLayout layout = Steamer();
            MeshBuilder open = new MeshBuilder(ShipDrawing.Paints);
            MeshBuilder indoor = new MeshBuilder(ShipDrawing.Paints);
            ShipDrawing.Body(layout, open, indoor, new MeshBuilder(1));
            Mesh inside = indoor.ToMesh("drawn");
            foreach (ShipPaint paint in new[]
                {
                    ShipPaint.CabinWall, ShipPaint.CabinFloor, ShipPaint.HoldWall, ShipPaint.HoldFloor, ShipPaint.EngineFloor,
                })
            {
                Assert.That(inside.GetTriangles((int)paint), Is.Not.Empty, paint + " inside her");
                Assert.That(open.ToMesh("drawn").GetTriangles((int)paint), Is.Empty, paint + " in the open air");
            }

            // No weather deck's planks and no deckhouse's paint indoors: each became its room's.
            Assert.That(inside.GetTriangles((int)ShipPaint.Deck), Is.Empty);
            Assert.That(inside.GetTriangles((int)ShipPaint.House), Is.Empty);
        }

        [Test]
        public void HerEndsCloseOnHerCentrelineUpToHerSheer()
        {
            ShipStructure structure = Steamer().Structure!;
            HullShape shape = new HullShape(structure);
            int last = shape.Stations.Count - 1;
            foreach (int station in new[] { 0, last })
            {
                foreach (Vec2 point in shape.Lines[0][station])
                {
                    Assert.That(point.X, Is.EqualTo(0.0).Within(1e-9), "her end is a line on her centreline");
                }
            }

            // Her counter and her bow stand as high as the whole section inboard of them: a
            // poop and a forecastle over them, not a pod past a cut-off hull.
            Vec2[] counter = shape.Lines[0][1];
            Vec2[] bow = shape.Lines[0][last - 1];
            Assert.That(counter[counter.Length - 1].Y, Is.EqualTo(1.2).Within(1e-6));
            Assert.That(bow[bow.Length - 1].Y, Is.EqualTo(1.8).Within(1e-6));
            Assert.That(counter[counter.Length - 1].X, Is.GreaterThan(1.0), "her counter has breadth at her sheer");
        }

        [Test]
        public void APieceIsOpenWhereHerHullParted()
        {
            ShipStructure whole = Steamer().Structure!;
            Vec2 ends = PieceStructure.SpanOf(whole);
            double cut = (ends.X + ends.Y) * 0.5;
            HullShape aft = new HullShape(PieceStructure.Cut(whole, ends.X, cut));
            HullShape fore = new HullShape(PieceStructure.Cut(whole, cut, ends.Y));
            HullShape her = new HullShape(whole);
            Assert.That(her.TornAft || her.TornFore, Is.False, "her own ends are no cut");
            Assert.That((aft.TornAft, aft.TornFore), Is.EqualTo((false, true)));
            Assert.That((fore.TornAft, fore.TornFore), Is.EqualTo((true, false)));

            // At the cut her side stands as wide as the section there: no stem, no counter.
            Vec2[] aftCut = aft.Lines[0][aft.Stations.Count - 1];
            Vec2[] foreCut = fore.Lines[0][0];
            Assert.That(aft.Stations[aft.Stations.Count - 1], Is.EqualTo(cut).Within(1e-9));
            Assert.That(fore.Stations[0], Is.EqualTo(cut).Within(1e-9));
            Assert.That(aftCut[aftCut.Length - 1].X, Is.GreaterThan(1.0), "the aft piece's cut end has breadth");
            Assert.That(foreCut[foreCut.Length - 1].X, Is.GreaterThan(1.0), "the fore piece's cut end has breadth");

            // Her own ends are as they were: closed on her centreline.
            Assert.That(aft.Lines[0][0][0].X, Is.EqualTo(0.0).Within(1e-9));
            Vec2[] bow = fore.Lines[0][fore.Stations.Count - 1];
            Assert.That(bow[bow.Length - 1].X, Is.EqualTo(0.0).Within(1e-9));
        }

        /// <summary>
        /// The stepped boxes beside a stair that hold a body on it are its flight's side rails
        /// (StairFittings.IsSideRail), not drawn where her stairs' models are — they had stood
        /// as a saw of black and white steps over every deck stair — and no wall of hers is one.
        /// </summary>
        [Test]
        public void AFlightsSteppedSideRailsAreNotDrawnWithHerStairs()
        {
            ShipLayout layout = Steamer();
            int stepped = 0;
            foreach (ShipBlocker blocker in layout.Blockers)
            {
                Rect2 area = blocker.Area;

                // Her boat deck's two flights down to her main deck, six steps of 0.86 m a side.
                bool beside = area.Size.Y < 0.11 && area.Position.X >= 2.99 && area.End.X <= 8.17
                    && (System.Math.Abs(area.Position.Y + 3.5) < 1e-6 || System.Math.Abs(area.Position.Y + 2.0) < 1e-6
                        || System.Math.Abs(area.Position.Y - 1.9) < 1e-6 || System.Math.Abs(area.Position.Y - 3.4) < 1e-6);
                if (beside)
                {
                    stepped++;
                    Assert.That(StairFittings.IsSideRail(layout, blocker), Is.True, "the step at " + area + " off " + blocker.Bottom);
                }

                if (blocker.Shape == ShipBlocker.BlockerShape.Box && System.Math.Min(area.Size.X, area.Size.Y) >= 0.2)
                {
                    Assert.That(StairFittings.IsSideRail(layout, blocker), Is.False, "her wall at " + area + " off " + blocker.Bottom);
                }
            }

            Assert.That(stepped, Is.EqualTo(24), "six steps a side of two flights");
        }
    }
}
