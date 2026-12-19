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

        /// <summary>
        /// The wall over a doorway hangs from the deck over it: it is a wall, in the house's
        /// white and lined as its room is, never her dark steel of gear on a deck (#223), while a
        /// hatch on a deck still is.
        /// </summary>
        [TestCase("steamer")]
        [TestCase("ferry")]
        [TestCase("titanic")]
        public void TheWallOverADoorIsAWallNotGear(string ship)
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            ShipLayout layout = new Fleet(Path.Combine(root, "Data")).Layout(ship)!;
            int heads = 0;
            foreach (DoorFittings.Doorway doorway in DoorFittings.Doorways(layout))
            {
                Vec3 over = doorway.Point((doorway.From + doorway.To) * 0.5, (doorway.Low + doorway.High) * 0.5, doorway.Head + 0.05);
                foreach (ShipBlocker blocker in layout.Blockers)
                {
                    if (blocker.Shape != ShipBlocker.BlockerShape.Box || System.Math.Abs(blocker.Bottom - doorway.Head) > 0.01
                        || !blocker.Area.HasPoint(new Vec2(over.X, over.Z)))
                    {
                        continue;
                    }

                    heads++;
                    Assert.That(ShipDrawing.Gear(layout, blocker, (float)blocker.Bottom, (float)blocker.Top), Is.False, ship + ": the wall over a doorway at " + over);
                }
            }

            Assert.That(heads, Is.GreaterThan(0), ship + " has walls over her doorways");
            int gear = 0;
            foreach (ShipBlocker blocker in layout.Blockers)
            {
                gear += blocker.Shape == ShipBlocker.BlockerShape.Box && ShipDrawing.Gear(layout, blocker, (float)blocker.Bottom, (float)blocker.Top) ? 1 : 0;
            }

            Assert.That(gear, Is.GreaterThan(0), ship + "'s gear on her decks is still gear");
        }

        /// <summary>
        /// The rim over the Titanic's deckhouse forward of her second funnel (a 0.2 m slab at
        /// 10.8 m on walls up to 11 m, flush with their faces) stands proud of them, so it no
        /// longer fights them for their plane in teeth along her roof edge (#188); a hatch on a
        /// deck and a wall are no rims.
        /// </summary>
        [Test]
        public void ARoofsRimStandsProudOfTheWallsUnderIt()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            ShipLayout titanic = new Fleet(Path.Combine(root, "Data")).Layout("titanic")!;
            ShipBlocker? rim = null;
            ShipBlocker? wall = null;
            foreach (ShipBlocker blocker in titanic.Blockers)
            {
                bool here = blocker.Shape == ShipBlocker.BlockerShape.Box && System.Math.Abs(blocker.Area.Position.X + 36.6) < 0.001
                    && System.Math.Abs(blocker.Area.Position.Y + 6.7875) < 0.001;
                if (here && System.Math.Abs(blocker.Bottom - 10.8) < 0.001)
                {
                    rim = blocker;
                }
                else if (here && System.Math.Abs(blocker.Bottom - 8.375) < 0.001)
                {
                    wall = blocker;
                }
            }

            Assert.That(rim, Is.Not.Null);
            Assert.That(wall, Is.Not.Null);
            Assert.That(ShipDrawing.Rim(titanic, rim!), Is.True, "the deckhouse's rim");
            Assert.That(ShipDrawing.Rim(titanic, wall!), Is.False, "a wall");
            ShipLayout steamer = Steamer();
            int gear = 0;
            foreach (ShipBlocker blocker in steamer.Blockers)
            {
                foreach (ShipPlatform platform in steamer.Platforms)
                {
                    if (blocker.Shape == ShipBlocker.BlockerShape.Box && System.Math.Abs(platform.Height - blocker.Bottom) < 0.01 && platform.Area.Intersects(blocker.Area))
                    {
                        gear++;
                        Assert.That(ShipDrawing.Rim(steamer, blocker), Is.False, "what stands on a deck is no rim");
                        break;
                    }
                }
            }

            Assert.That(gear, Is.GreaterThan(10));
        }

        /// <summary>
        /// A roof's rim stands over the tops of the walls under it, which rise to its own: in
        /// one plane, their white fought its steel in ragged patches over a deckhouse's roof (#219).
        /// </summary>
        [TestCase("trawler")]
        [TestCase("tug")]
        [TestCase("barque")]
        [TestCase("ferry")]
        public void ARoofsRimStandsOverTheTopsOfItsWalls(string ship)
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            ShipLayout layout = new Fleet(Path.Combine(root, "Data")).Layout(ship)!;
            MeshBuilder open = new MeshBuilder(ShipDrawing.Paints);
            MeshBuilder indoor = new MeshBuilder(ShipDrawing.Paints);
            ShipDrawing.Body(layout, open, indoor, new MeshBuilder(1));
            Dictionary<Vector2Int, List<Vector3[]>>[] meshes = { Flats(open.ToMesh("open")), Flats(indoor.ToMesh("indoor")) };
            int tops = 0;
            foreach (ShipBlocker rim in layout.Blockers)
            {
                // Under a deck (Decked) a rim's top is the deck's to show, not its own.
                if (!ShipDrawing.Rim(layout, rim) || ShipDrawing.Decked(layout, rim))
                {
                    continue;
                }

                foreach (ShipBlocker wall in WallsUnder(layout, rim))
                {
                    double x = (System.Math.Max(wall.Area.Position.X, rim.Area.Position.X) + System.Math.Min(wall.Area.End.X, rim.Area.End.X)) * 0.5;
                    double z = (System.Math.Max(wall.Area.Position.Y, rim.Area.Position.Y) + System.Math.Min(wall.Area.End.Y, rim.Area.End.Y)) * 0.5;
                    Vector3 at = Axes.Point(x, rim.Top, z);
                    List<float> heights = new List<float>();
                    foreach (Dictionary<Vector2Int, List<Vector3[]>> mesh in meshes)
                    {
                        heights.AddRange(Facing(mesh, at, 1f, 0.05f));
                    }

                    heights.Sort();
                    Assert.That(heights.Count, Is.GreaterThan(0), "a top over the wall under the rim at " + at);
                    Assert.That(heights[heights.Count - 1], Is.GreaterThan((float)wall.Top + 0.002f), "the rim's top over its wall's at " + at + ", faces at " + string.Join(", ", heights));
                    tops++;
                }
            }

            Assert.That(tops, Is.GreaterThan(0), "no wall under a rim");
        }

        /// <summary>
        /// A doorway's head within a deckhouse's roof, rising to its top: both rims, both their
        /// tops stood proud in one plane, and the head's white fought the roof's planks in a torn
        /// patch over the barque's charthouse door (#282). Over every head, one face looks up
        /// within a hand of its top: the roof's.
        /// </summary>
        [TestCase("barque")]
        [TestCase("trawler")]
        [TestCase("tug")]
        public void ADoorwaysHeadUnderARoofLeavesItsTopToTheRoof(string ship)
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            ShipLayout layout = new Fleet(Path.Combine(root, "Data")).Layout(ship)!;
            MeshBuilder open = new MeshBuilder(ShipDrawing.Paints);
            MeshBuilder indoor = new MeshBuilder(ShipDrawing.Paints);
            ShipDrawing.Body(layout, open, indoor, new MeshBuilder(1));
            Dictionary<Vector2Int, List<Vector3[]>>[] meshes = { Flats(open.ToMesh("open")), Flats(indoor.ToMesh("indoor")) };
            int heads = 0;
            foreach (ShipBlocker head in layout.Blockers)
            {
                if (!ShipDrawing.Roofed(layout, head) || head.Top - head.Bottom > RoomWalls.WallMax)
                {
                    continue;
                }

                Vector2 middle = new Vector2((float)head.Area.GetCenter().X, (float)head.Area.GetCenter().Y);
                Vector3 at = Axes.Point(middle.x, head.Top, middle.y);
                List<float> heights = new List<float>();
                foreach (Dictionary<Vector2Int, List<Vector3[]>> mesh in meshes)
                {
                    heights.AddRange(Facing(mesh, at, 1f, 0.03f));
                }

                Assert.That(heights.Count, Is.EqualTo(1), ship + ": over the head at " + at + ", faces at " + string.Join(", ", heights));
                heads++;
            }

            if (ship == "barque")
            {
                Assert.That(heads, Is.GreaterThanOrEqualTo(2), "the charthouse's two doorways' heads");
            }
        }

        /// <summary>
        /// The lip a roof's rim overhangs its walls by is drawn as what it looks down into, as the
        /// Titanic's aft deckhouse's, a tenth of a metre past its aft wall, in the open air:
        /// drawn as one face with the rest of its underside, whose middle is in the house, it was
        /// on the indoor layer and a black stripe under the rim (#219). Her rims alone are
        /// drawn, her whole body taking minutes.
        /// </summary>
        [Test]
        public void ARoofsLipLooksDownIntoTheOpenAir()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            ShipLayout layout = new Fleet(Path.Combine(root, "Data")).Layout("titanic")!;
            MeshBuilder open = new MeshBuilder(ShipDrawing.Paints);
            MeshBuilder indoor = new MeshBuilder(ShipDrawing.Paints);
            open.Indoors = ShipDrawing.Indoors(layout);
            open.Indoor = indoor;
            // A roof's rim, not a header over a doorway or an opening: a metre and more each way.
            List<ShipBlocker> roofs = layout.Blockers.FindAll(rim => ShipDrawing.Rim(layout, rim) && rim.Area.Size.X > 1.0 && rim.Area.Size.Y > 1.0);
            foreach (ShipBlocker rim in roofs)
            {
                ShipDrawing.Blocker(open, layout, rim);
            }

            Dictionary<Vector2Int, List<Vector3[]>> outside = Flats(open.ToMesh("open"));
            Dictionary<Vector2Int, List<Vector3[]>> inside = Flats(indoor.ToMesh("indoor"));
            int lips = 0;
            int outward = 0;
            foreach (ShipBlocker rim in roofs)
            {
                // A hair in from each of its edges, where the walls under it all stand further in.
                List<ShipBlocker> walls = WallsUnder(layout, rim);
                Rect2 area = rim.Area;
                Vec2 middle = area.GetCenter();
                (Vec2 Edge, bool Lip)[] edges =
                {
                    (new Vec2(area.Position.X + 0.02, middle.Y), walls.TrueForAll(wall => wall.Area.Position.X > area.Position.X + 0.03)),
                    (new Vec2(area.End.X - 0.02, middle.Y), walls.TrueForAll(wall => wall.Area.End.X < area.End.X - 0.03)),
                    (new Vec2(middle.X, area.Position.Y + 0.02), walls.TrueForAll(wall => wall.Area.Position.Y > area.Position.Y + 0.03)),
                    (new Vec2(middle.X, area.End.Y - 0.02), walls.TrueForAll(wall => wall.Area.End.Y < area.End.Y - 0.03)),
                };
                foreach ((Vec2 edge, bool lip) in edges)
                {
                    if (!lip)
                    {
                        continue;
                    }

                    // On the layer of what it looks down into, not of the middle of its underside.
                    Vector3 under = Axes.Point(edge.X, rim.Bottom, edge.Y);
                    bool looksIn = open.Indoors!(under + (Vector3.down * MeshBuilder.Probe));
                    Assert.That(Facing(looksIn ? inside : outside, under, -1f, 0.01f), Is.Not.Empty, "the rim's lip at " + under + (looksIn ? " indoors" : " in the open air"));
                    Assert.That(Facing(looksIn ? outside : inside, under, -1f, 0.01f), Is.Empty, "the rim's lip at " + under + (looksIn ? " in the open air" : " indoors"));
                    lips++;
                    outward += looksIn ? 0 : 1;
                }
            }

            Assert.That(outward, Is.GreaterThan(0), "no roof of hers overhangs its walls in the open air");
            TestContext.WriteLine(lips + " lips of " + roofs.Count + " roofs, " + outward + " in the open air");
        }

        /// <summary>The walls a rim stands on (ShipDrawing.Rim): boxes rising from under it into it.</summary>
        private static List<ShipBlocker> WallsUnder(ShipLayout layout, ShipBlocker rim)
        {
            return layout.Blockers.FindAll(wall => wall != rim && wall.Shape == ShipBlocker.BlockerShape.Box
                && wall.Bottom < rim.Bottom - 0.01 && wall.Top > rim.Bottom + 0.01 && wall.Area.Intersects(rim.Area));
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

        /// <summary>
        /// A roof that is a blocker with no deck on it — the freighter's officers' cabins' — is
        /// drawn its whole thickness, its top out of doors: drawn BlockerShort short as if a deck
        /// stood on it, it was a sliver four centimetres thick that the sun's shadow leaked
        /// round onto the tops of the walls under it (#182), and its top, inside her cell's box,
        /// was on the indoor layer, black from above in the sky's light (#176).
        /// </summary>
        [Test]
        public void ARoofWithNoDeckOnItIsWholeAndItsTopOutOfDoors()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            ShipLayout layout = new Fleet(Path.Combine(root, "Data")).Layout("freighter")!;
            ShipBlocker roof = layout.Blockers.Find(each => each.Bottom == 5.3 && each.Top == 5.4 && each.Area.Size.X > 10.0)!;
            Assert.That(roof, Is.Not.Null, "the officers' cabins' roof");
            Assert.That(ShipDrawing.Decked(layout, roof), Is.False);
            MeshBuilder open = new MeshBuilder(ShipDrawing.Paints);
            MeshBuilder indoor = new MeshBuilder(ShipDrawing.Paints);
            ShipDrawing.Body(layout, open, indoor, new MeshBuilder(1));
            Vector3 over = Axes.Point(roof.Area.GetCenter().X, roof.Top, roof.Area.GetCenter().Y);
            Assert.That(Topped(open.ToMesh("open"), over), Is.True, "its top at its height, out of doors");
            Assert.That(Topped(indoor.ToMesh("indoor"), over), Is.False, "no top of it indoors");

            // A wall a deck stands on still stops short of it.
            ShipBlocker under = layout.Blockers.Find(each => ShipDrawing.Decked(layout, each))!;
            Assert.That(under, Is.Not.Null, "a blocker a deck stands on");
        }

        /// <summary>
        /// The sun's shadow is fine where an eye inside her sees a deckhead: its first cascades
        /// end within a few metres and a room's width, so the shadow a deck casts on the walls
        /// and beams under it does not leak a band under its edge (#182).
        /// </summary>
        [Test]
        public void TheSunsNearCascadesTakeInARoom()
        {
            UnityEngine.Rendering.VolumeProfile? sky = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.VolumeProfile>("Assets/Settings/MatchSky.asset");
            Assert.That(sky, Is.Not.Null, "no MatchSky.asset: make scene");
            Assert.That(sky!.TryGet(out UnityEngine.Rendering.HighDefinition.HDShadowSettings shadows), Is.True);
            float far = shadows.maxShadowDistance.value;
            Assert.That(shadows.cascadeShadowSplit0.value * far, Is.LessThanOrEqualTo(5f), "the first cascade's end, in metres");
            Assert.That(shadows.cascadeShadowSplit1.value * far, Is.LessThanOrEqualTo(13f), "the second's, a room's width off");
        }

        /// <summary>Whether a mesh has a face looking up over a point at its height, as a roof's top.</summary>
        private static bool Topped(Mesh mesh, Vector3 over)
        {
            Vector3[] points = mesh.vertices;
            Vector3[] normals = mesh.normals;
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                int[] corners = mesh.GetTriangles(sub);
                for (int index = 0; index < corners.Length; index += 3)
                {
                    Vector3 a = points[corners[index]];
                    Vector3 b = points[corners[index + 1]];
                    Vector3 c = points[corners[index + 2]];
                    if (normals[corners[index]].y < 0.99f || Mathf.Abs(a.y - over.y) > 0.01f || Mathf.Abs(b.y - over.y) > 0.01f)
                    {
                        continue;
                    }

                    Vector2 p = new Vector2(over.x, over.z);
                    float d1 = Side(p, new Vector2(a.x, a.z), new Vector2(b.x, b.z));
                    float d2 = Side(p, new Vector2(b.x, b.z), new Vector2(c.x, c.z));
                    float d3 = Side(p, new Vector2(c.x, c.z), new Vector2(a.x, a.z));
                    bool negative = d1 < 0f || d2 < 0f || d3 < 0f;
                    bool positive = d1 > 0f || d2 > 0f || d3 > 0f;
                    if (!(negative && positive))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// A mesh's flat faces looking straight up or down, as triangles of three corners and
        /// their way (Vector3.up or down), filed by every metre square of her plan they cross.
        /// </summary>
        private static Dictionary<Vector2Int, List<Vector3[]>> Flats(Mesh mesh)
        {
            Dictionary<Vector2Int, List<Vector3[]>> flats = new Dictionary<Vector2Int, List<Vector3[]>>();
            Vector3[] points = mesh.vertices;
            Vector3[] normals = mesh.normals;
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                int[] corners = mesh.GetTriangles(sub);
                for (int index = 0; index < corners.Length; index += 3)
                {
                    float y = normals[corners[index]].y;
                    if (y < 0.99f && y > -0.99f)
                    {
                        continue;
                    }

                    Vector3 a = points[corners[index]];
                    Vector3 b = points[corners[index + 1]];
                    Vector3 c = points[corners[index + 2]];
                    Vector3[] flat = { a, b, c, new Vector3(0f, Mathf.Sign(y), 0f) };
                    Vector3 low = Vector3.Min(Vector3.Min(a, b), c);
                    Vector3 high = Vector3.Max(Vector3.Max(a, b), c);
                    for (int x = Mathf.FloorToInt(low.x); x <= Mathf.FloorToInt(high.x); x++)
                    {
                        for (int z = Mathf.FloorToInt(low.z); z <= Mathf.FloorToInt(high.z); z++)
                        {
                            Vector2Int square = new Vector2Int(x, z);
                            if (!flats.TryGetValue(square, out List<Vector3[]>? filed))
                            {
                                filed = new List<Vector3[]>();
                                flats[square] = filed;
                            }

                            filed.Add(flat);
                        }
                    }
                }
            }

            return flats;
        }

        /// <summary>The heights of flat faces (Flats) looking up (way 1) or down (-1) over a point, within a reach of its height.</summary>
        private static List<float> Facing(Dictionary<Vector2Int, List<Vector3[]>> flats, Vector3 over, float way, float reach)
        {
            List<float> heights = new List<float>();
            if (!flats.TryGetValue(new Vector2Int(Mathf.FloorToInt(over.x), Mathf.FloorToInt(over.z)), out List<Vector3[]>? filed))
            {
                return heights;
            }

            Vector2 p = new Vector2(over.x, over.z);
            foreach (Vector3[] flat in filed)
            {
                Vector3 a = flat[0];
                Vector3 b = flat[1];
                Vector3 c = flat[2];
                if (flat[3].y != way || Mathf.Abs(a.y - over.y) > reach)
                {
                    continue;
                }

                float d1 = Side(p, new Vector2(a.x, a.z), new Vector2(b.x, b.z));
                float d2 = Side(p, new Vector2(b.x, b.z), new Vector2(c.x, c.z));
                float d3 = Side(p, new Vector2(c.x, c.z), new Vector2(a.x, a.z));
                bool negative = d1 < 0f || d2 < 0f || d3 < 0f;
                bool positive = d1 > 0f || d2 > 0f || d3 > 0f;
                if (!(negative && positive))
                {
                    heights.Add(a.y);
                }
            }

            return heights;
        }

        private static float Side(Vector2 p, Vector2 a, Vector2 b)
        {
            return ((p.x - b.x) * (a.y - b.y)) - ((a.x - b.x) * (p.y - b.y));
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
            // A fifth of the way round her counter's quarter circle in plan (HullShape.RoundSteps).
            Vec2[] counter = shape.Lines[0][2];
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

        /// <summary>
        /// A side rail hung under a deck's edge is raised to that deck as a screen (the Godot
        /// game's SCREEN_REACH): one too, not drawn — it hung from the deckhead beside her hold's
        /// stairs and her bilge's, ending in nothing (#173). A thin wall standing from deck to
        /// deck beside a stair, or one under a stair's treads, is none.
        /// </summary>
        [Test]
        public void ASideRailRaisedToTheDeckOverItIsOneToo()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            Fleet fleet = new Fleet(Path.Combine(root, "Data"));
            ShipLayout steamer = fleet.Layout("steamer")!;
            ShipBlocker[] screens =
            {
                Box(steamer, 10.8, -1.5),
                Box(steamer, 6.9682, 1.4),
                Box(steamer, -5.6, -1.9578),
                Box(steamer, -4.4, 1.75),
            };
            foreach (ShipBlocker screen in screens)
            {
                Assert.That(screen.Top - screen.Bottom, Is.EqualTo(1.0025).Within(1e-6), "a body's height over her lower hold, up to the deck at " + screen.Area);
                Assert.That(StairFittings.IsSideRail(steamer, screen), Is.True, "the screen at " + screen.Area);
            }

            ShipLayout titanic = fleet.Layout("titanic")!;
            Assert.That(StairFittings.IsSideRail(titanic, Box(titanic, -87.9675, -6.0725)), Is.False, "a wall's end beside a stair, deck to deck");
            Assert.That(StairFittings.IsSideRail(titanic, Box(titanic, -89.4875, -2.78)), Is.False, "a board under a stair's treads");
        }

        /// <summary>The box of hers whose plan starts at a point, to the 32-bit floats her data was exported in.</summary>
        private static ShipBlocker Box(ShipLayout layout, double x, double z)
        {
            foreach (ShipBlocker blocker in layout.Blockers)
            {
                if (blocker.Shape == ShipBlocker.BlockerShape.Box
                    && System.Math.Abs(blocker.Area.Position.X - x) < 1e-4 && System.Math.Abs(blocker.Area.Position.Y - z) < 1e-4)
                {
                    return blocker;
                }
            }

            Assert.Fail("no box of hers at " + x + ", " + z);
            return null!;
        }
    }
}
