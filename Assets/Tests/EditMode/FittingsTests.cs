using System;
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
    /// The models she is dressed with (ModelKit, Fittings), held to what places them: a part
    /// lies along the axes its place is given in — a model exported or imported another way
    /// round would stand a door in its doorway —, every finish has its material, and what
    /// is set down on the steamer comes from her data and stays within it.
    /// </summary>
    public class FittingsTests
    {
        private static ModelKit Kit()
        {
            ModelKit? kit = AssetDatabase.LoadAssetAtPath<ModelKit>("Assets/Art/Models/ModelKit.asset");
            Assert.That(kit, Is.Not.Null, "no ModelKit.asset: make scene");
            return kit!;
        }

        private static ShipLayout Steamer()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            return MatchRules.Load(Path.Combine(root, "Data")).Ship!;
        }

        /// <summary>
        /// A piece's fittings are dressed on workers from the start of her drawing, each family on
        /// one of its own beside the others and appended in turn (ShipFittings.OnAWorker), and
        /// appended after her lamps' (MatchView.Make, #312): what every family and her rigging set
        /// down there, appended after what was set down first, is what they set down here in turn,
        /// to the bit, touching no Unity object the kit's corners were not read off first
        /// (ModelKit.Load) — the Titanic, every family of hers at work, and the barque's rig;
        /// and the Titanic's as dressed ahead, so many families at once (AheadAtOnce).
        /// </summary>
        [TestCase("titanic", int.MaxValue)]
        [TestCase("titanic", ShipFittings.AheadAtOnce)]
        [TestCase("barque", int.MaxValue)]
        public void HerFittingsDressedOnAWorkerAreThoseDressedHere(string name, int atOnce)
        {
            ModelKit kit = Kit();
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            BrawlRules rules = MatchRules.Load(Path.Combine(root, "Data")).Rules!;
            ShipLayout layout = new Fleet(Path.Combine(root, "Data")).Layout(name)!;

            // Something set down first, as her lamps are hung before her families dress her.
            void Lamps(Fittings into)
            {
                for (int at = 0; at < 5; at++)
                {
                    into.Add(LampFittings.Caged, Matrix4x4.TRS(new Vector3(0f, 3f, at * 4f), Quaternion.identity, Vector3.one), at % 2 == 0);
                }
            }

            Fittings here = new Fittings(kit, layout);
            Lamps(here);
            ShipFittings.Dress(here);
            RigFittings.Dress(here, rules);
            kit.Load();
            (Fittings dressed, LoadClock.Parts took) = ShipFittings.OnAWorker(kit, layout, rules, atOnce).GetAwaiter().GetResult();
            Assert.That(took.ToString(), Does.Contain(nameof(DoorFittings)).And.Contain(nameof(RigFittings)), name + ": what each family took is said");
            Fittings appended = new Fittings(kit, layout);
            Lamps(appended);
            appended.Append(dressed);
            Assert.That(here.Triangles, Is.GreaterThan(1000), name + " dressed");
            Assert.That(appended.Digest(), Is.EqualTo(here.Digest()), name + "'s fittings");
            Assert.That(appended.Told(), Is.EqualTo(here.Told()), name + "'s models told");
        }

        /// <summary>
        /// Her fittings begun ahead, as her match is made (MatchLoop), are taken by her drawing
        /// for that very layout only, once, and are what she is dressed with here; begun again
        /// for it, the dressing under way is kept; let go, none is taken.
        /// </summary>
        [Test]
        public void HerFittingsBegunAheadAreTakenOnceForHerLayoutAlone()
        {
            ModelKit kit = Kit();
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            BrawlRules rules = MatchRules.Load(Path.Combine(root, "Data")).Rules!;
            ShipLayout layout = new Fleet(Path.Combine(root, "Data")).Layout("barque")!;
            ShipLayout alike = new Fleet(Path.Combine(root, "Data")).Layout("barque")!;
            try
            {
                System.Threading.Tasks.Task<(Fittings Dressed, LoadClock.Parts Took)> begun = FittingsAhead.Begin(kit, layout, rules);
                Assert.That(FittingsAhead.Begin(kit, layout, rules), Is.SameAs(begun), "begun again for her layout, the dressing under way is kept");
                Assert.That(FittingsAhead.Take(alike), Is.Null, "a layout alike but another takes none");
                Assert.That(FittingsAhead.Take(layout), Is.SameAs(begun), "her layout takes it");
                Assert.That(FittingsAhead.Take(layout), Is.Null, "taken once");
                Fittings here = new Fittings(kit, layout);
                ShipFittings.Dress(here);
                RigFittings.Dress(here, rules);
                Assert.That(begun.GetAwaiter().GetResult().Dressed.Digest(), Is.EqualTo(here.Digest()), "what she is dressed with here");
                FittingsAhead.Begin(kit, layout, rules);
                FittingsAhead.Drop();
                Assert.That(FittingsAhead.Take(layout), Is.Null, "let go, none is taken");
            }
            finally
            {
                FittingsAhead.Drop();
            }
        }

        /// <summary>
        /// The keys her meshes are shared between her pieces by, worked out ahead on workers
        /// (Fittings.KeyAhead), are those worked out as each is drawn: a dressing drawn again
        /// over the same share draws every mesh of the first, and makes none of its own.
        /// </summary>
        [Test]
        public void HerMeshesKeyedAheadAreSharedAsThoseKeyedWhenDrawn()
        {
            ModelKit kit = Kit();
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            ShipLayout layout = new Fleet(Path.Combine(root, "Data")).Layout("titanic")!;
            MeshShare share = new MeshShare();
            Fittings first = new Fittings(kit, layout, share);
            ShipFittings.Dress(first);
            Fittings again = new Fittings(kit, layout, share);
            ShipFittings.Dress(again);
            again.KeyAhead();
            GameObject one = new GameObject("First");
            GameObject two = new GameObject("Again");
            HashSet<Mesh> made = new HashSet<Mesh>();
            try
            {
                first.Into(one.transform);
                again.Into(two.transform);
                foreach (MeshFilter drawn in one.GetComponentsInChildren<MeshFilter>(true))
                {
                    made.Add(drawn.sharedMesh);
                }

                MeshFilter[] drawnAgain = two.GetComponentsInChildren<MeshFilter>(true);
                Assert.That(drawnAgain.Length, Is.EqualTo(one.GetComponentsInChildren<MeshFilter>(true).Length).And.GreaterThan(10), "as many meshes drawn again");
                foreach (MeshFilter drawn in drawnAgain)
                {
                    Assert.That(made.Contains(drawn.sharedMesh), Is.True, drawn.name + " drawn with the first's mesh");
                }
            }
            finally
            {
                foreach (Mesh mesh in made)
                {
                    UnityEngine.Object.DestroyImmediate(mesh);
                }

                UnityEngine.Object.DestroyImmediate(one);
                UnityEngine.Object.DestroyImmediate(two);
            }
        }

        private static Bounds Of(ModelKit kit, string part)
        {
            IReadOnlyList<ModelKit.Piece> pieces = kit.Part(part);
            Assert.That(pieces.Count, Is.GreaterThan(0), "no part " + part);
            Bounds bounds = pieces[0].Mesh.bounds;
            foreach (ModelKit.Piece piece in pieces)
            {
                bounds.Encapsulate(piece.Mesh.bounds);
            }

            return bounds;
        }

        [Test]
        public void APortholeRowIsSoManyPortsAlongIt()
        {
            // The Titanic's data makes one opening of a row of four ports over 10.6 m.
            ShipOpening row = new ShipOpening
            {
                Kind = ShipOpening.OpeningKind.Porthole,
                Centre = new Vec3(20.0, 4.0, 13.0),
                Size = new Vec3(10.6225, 0.32, 0.0),
                Area = 0.3217,
            };
            List<ShipOpening> ports = PortFittings.Ports(row);
            Assert.That(ports.Count, Is.EqualTo(4));
            Assert.That(ports[0].Centre.X, Is.EqualTo(20.0 - (10.6225 * 0.375)).Within(1e-9), "the first a half-gap in from the row's end");
            Assert.That(ports[3].Centre.X, Is.EqualTo(20.0 + (10.6225 * 0.375)).Within(1e-9));
            foreach (ShipOpening port in ports)
            {
                Assert.That(Math.Max(port.Size.X, port.Size.Y), Is.EqualTo(0.32).Within(1e-9), "each a port's size, not the row's");
                Assert.That(port.Centre.Z, Is.EqualTo(13.0));
                Assert.That(port.Facing(), Is.EqualTo(2));
            }

            // A port of its own stays a port's size.
            ShipOpening one = new ShipOpening { Kind = ShipOpening.OpeningKind.Porthole, Size = new Vec3(0.32, 0.32, 0.0), Area = 0.0804 };
            Assert.That(PortFittings.Ports(one).Count, Is.EqualTo(1));
            Assert.That(PortFittings.Ports(one)[0].Size.X, Is.EqualTo(0.32).Within(1e-9));

            // One port in a long opening (the Titanic's port_hold_1_aft_tween_s): a port at its middle, not a ring 3.6 m across.
            ShipOpening lone = new ShipOpening
            {
                Kind = ShipOpening.OpeningKind.Porthole,
                Centre = new Vec3(101.875, -7.1125, 7.6629),
                Size = new Vec3(3.625, 0.32, 0.0),
                Area = 0.0804,
            };
            List<ShipOpening> single = PortFittings.Ports(lone);
            Assert.That(single.Count, Is.EqualTo(1));
            Assert.That(single[0].Size.X, Is.EqualTo(0.32).Within(1e-9), "a port's size, not the opening's length");
            Assert.That(single[0].Centre.X, Is.EqualTo(101.875).Within(1e-9));
        }

        [Test]
        public void APartLiesAlongTheAxesItIsPlacedBy()
        {
            ModelKit kit = Kit();

            // A leaf runs from its hinge pin toward Blender's +X, which is this mesh's +x, and up.
            Bounds leaf = Of(kit, "steel_leaf");
            Assert.That(leaf.max.x, Is.EqualTo(1.17f).Within(0.02f), "a leaf's far edge");
            Assert.That(leaf.min.x, Is.GreaterThan(-0.03f), "a leaf's hinge edge");
            Assert.That(leaf.max.y, Is.EqualTo(2.125f).Within(0.02f), "a leaf's head: a metre a unit");
            Assert.That(leaf.size.z, Is.LessThan(0.15f), "a leaf's thickness");

            // What stands on a wall stands out of it toward -z; what hangs from a deckhead hangs toward -y.
            Bounds caged = Of(kit, LampFittings.Caged);
            Assert.That(caged.max.z, Is.EqualTo(0f).Within(0.002f), "a caged lamp's mounting face");
            Assert.That(caged.min.z, Is.EqualTo(-0.225f).Within(0.01f), "a caged lamp's guard");
            Bounds globe = Of(kit, LampFittings.Globe);
            Assert.That(globe.max.y, Is.EqualTo(0f).Within(0.002f), "a globe's base on the deckhead");
            Assert.That(globe.min.y, Is.EqualTo(-0.244f).Within(0.01f), "a globe's foot");
            Assert.That(globe.center.y, Is.LessThan(0f));
        }

        /// <summary>
        /// A loose part cloned from the copy built once (Fittings.Loose, #312) is what was built
        /// a node at a time (Fittings.Built): the same nodes in the same order, named and placed
        /// alike, each with the same mesh, materials, layers and switches — a lamp's globe and
        /// its caged fitting's glow, a sliding door's leaf, a boat's hull.
        /// </summary>
        [TestCase(LampFittings.Globe, null)]
        [TestCase(LampFittings.Caged, Finish.Glow)]
        [TestCase(DoorFittings.Sliding, null)]
        [TestCase(LampFittings.Globe, Finish.Opal)]
        public void ALooseFittingClonedIsWhatIsBuilt(string part, Finish? only)
        {
            ModelKit kit = Kit();
            Assume.That(kit.Has(part), part + " is not in the kit");
            GameObject holder = new GameObject("loose");
            try
            {
                GameObject built = Fittings.Built(kit, part, holder.transform, "Built", only);
                GameObject first = Fittings.Loose(kit, part, holder.transform, "Built", only);
                GameObject again = Fittings.Loose(kit, part, holder.transform, "Built", only);
                Assert.That(built.transform.childCount, Is.GreaterThan(0), "a part with meshes");
                Same(built.transform, first.transform, part);
                Same(built.transform, again.transform, part);
                Assert.That(first.transform.parent, Is.SameAs(holder.transform));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(holder);
            }
        }

        private static void Same(Transform built, Transform cloned, string path)
        {
            Assert.That(cloned.name, Is.EqualTo(built.name), path);
            Assert.That(cloned.gameObject.activeSelf, Is.EqualTo(built.gameObject.activeSelf), path);
            Assert.That(cloned.localPosition, Is.EqualTo(built.localPosition), path);
            Assert.That(cloned.localRotation, Is.EqualTo(built.localRotation), path);
            Assert.That(cloned.localScale, Is.EqualTo(built.localScale), path);
            Component[] builtParts = built.GetComponents<Component>();
            Component[] clonedParts = cloned.GetComponents<Component>();
            Assert.That(Array.ConvertAll(clonedParts, part => part.GetType()), Is.EqualTo(Array.ConvertAll(builtParts, part => part.GetType())), path);
            MeshFilter? filter = built.GetComponent<MeshFilter>();
            if (filter != null)
            {
                Assert.That(cloned.GetComponent<MeshFilter>().sharedMesh, Is.SameAs(filter.sharedMesh), path);
            }

            MeshRenderer? drawn = built.GetComponent<MeshRenderer>();
            if (drawn != null)
            {
                MeshRenderer clone = cloned.GetComponent<MeshRenderer>();
                Assert.That(clone.sharedMaterials, Is.EqualTo(drawn.sharedMaterials), path);
                Assert.That(clone.enabled, Is.EqualTo(drawn.enabled), path);
                Assert.That(clone.renderingLayerMask, Is.EqualTo(drawn.renderingLayerMask), path);
                Assert.That(clone.lightProbeUsage, Is.EqualTo(drawn.lightProbeUsage), path);
                Assert.That(clone.reflectionProbeUsage, Is.EqualTo(drawn.reflectionProbeUsage), path);
                Assert.That(clone.shadowCastingMode, Is.EqualTo(drawn.shadowCastingMode), path);
                Assert.That(clone.receiveShadows, Is.EqualTo(drawn.receiveShadows), path);
                Assert.That(clone.motionVectorGenerationMode, Is.EqualTo(drawn.motionVectorGenerationMode), path);
            }

            Assert.That(cloned.childCount, Is.EqualTo(built.childCount), path);
            for (int at = 0; at < built.childCount; at++)
            {
                Same(built.GetChild(at), cloned.GetChild(at), path + "/" + built.GetChild(at).name);
            }
        }

        [Test]
        public void EveryFinishHasItsMaterial()
        {
            ModelKit kit = Kit();
            Assert.That(kit.Materials.Length, Is.EqualTo(ModelKit.Finishes));
            foreach (Finish finish in Enum.GetValues(typeof(Finish)))
            {
                Assert.That(kit.Of(finish), Is.Not.Null, finish + " has no material");
            }

            Assert.That(kit.Excluder, Is.Not.Null);
        }

        /// <summary>
        /// Bare metal's tarnish is fine and faint: a tile of it a fraction of a porthole's glass
        /// across, so no blotch is the size of a rim, and too faint in its colour and its polish
        /// to mottle brass like camouflage (#168).
        /// </summary>
        [TestCase(Finish.Brass)]
        [TestCase(Finish.Bright)]
        public void BareMetalIsTarnishedFinelyNotBlotched(Finish finish)
        {
            Material metal = Kit().Of(finish);
            Assert.That(metal.GetTexture("_DetailMap"), Is.Not.Null, finish + " has no tarnish");
            float tile = 1f / metal.GetTextureScale("_DetailMap").x;
            Assert.That(tile, Is.LessThanOrEqualTo(PortFittings.Glass / 4f), finish + ": a tile of its tarnish, in metres");
            Assert.That(metal.GetFloat("_DetailAlbedoScale"), Is.LessThanOrEqualTo(0.2f), finish + ": its tarnish's colour");
            Assert.That(metal.GetFloat("_DetailSmoothnessScale"), Is.LessThanOrEqualTo(0.15f), finish + ": its tarnish's polish");
        }

        /// <summary>
        /// The Titanic's wooden doors with no wall to fold a leaf back on (the Rust game's ADR
        /// 0149): most of them have a leaf now, stood square against a wall beside the jamb or
        /// hung as a pair, each of a pair's two no narrower than NarrowLeaf and lying where it was
        /// laid; and a steel door never opens square.
        /// </summary>
        [Test]
        public void HerCabinDoorsHangSquareOrPaired()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            ShipLayout layout = new Fleet(Path.Combine(root, "Data")).Layout("titanic")!;
            DoorFittings.Laid laid = DoorFittings.Lay(new Fittings(Kit(), layout))!;
            Assert.That(laid, Is.Not.Null);
            Dictionary<DoorFittings.Open, int> opens = new Dictionary<DoorFittings.Open, int>
            {
                { DoorFittings.Open.Back, 0 }, { DoorFittings.Open.Square, 0 }, { DoorFittings.Open.Pair, 0 },
            };
            int bare = 0;
            int leaves = 0;
            for (int at = 0; at < laid.Doorways.Count; at++)
            {
                DoorFittings.Doorway doorway = laid.Doorways[at];
                if (laid.Faces[at] < 0)
                {
                    bare += doorway.Kind == DoorFittings.Kind.Wood ? 1 : 0;
                    continue;
                }

                DoorFittings.Open open = laid.Opens[at];
                opens[open]++;
                leaves += open == DoorFittings.Open.Pair ? 2 : 1;
                if (open != DoorFittings.Open.Back)
                {
                    Assert.That(doorway.Kind, Is.EqualTo(DoorFittings.Kind.Wood), "a square or paired leaf is a wooden door's");
                }

                if (open == DoorFittings.Open.Pair)
                {
                    double first = DoorFittings.Split(doorway)!.Value;
                    Assert.That(first, Is.GreaterThanOrEqualTo(DoorFittings.NarrowLeaf - 1e-9));
                    Assert.That(doorway.Width - first, Is.GreaterThanOrEqualTo(DoorFittings.NarrowLeaf - 1e-9));
                }
            }

            Debug.Log("titanic: leaves " + opens[DoorFittings.Open.Back] + " back, " + opens[DoorFittings.Open.Square] + " square, "
                + opens[DoorFittings.Open.Pair] + " paired; " + bare + " wooden doorways bare");
            Assert.That(leaves, Is.EqualTo(laid.Leaves.Count), "every leaf lies where it was laid");
            Assert.That(opens[DoorFittings.Open.Square], Is.GreaterThan(100));
            Assert.That(opens[DoorFittings.Open.Pair], Is.GreaterThan(10));
            Assert.That(bare, Is.LessThan(opens[DoorFittings.Open.Square] + opens[DoorFittings.Open.Pair]), "most of her bare doorways hung");
        }

        /// <summary>A wall along x at z 0, long metres from x from, standing from bottom to top.</summary>
        private static ShipBlocker Wall(double from, double length, double bottom, double top)
        {
            return new ShipBlocker { Shape = ShipBlocker.BlockerShape.Box, Area = new Rect2(from, 0.0, length, 0.06), Bottom = bottom, Top = top };
        }

        /// <summary>Two walls 2.75 m high either side of a 1.1 m gap, on a deck from z -3 to 3.</summary>
        private static ShipLayout GapWith(ShipBlocker over)
        {
            ShipLayout layout = new ShipLayout();
            layout.Platforms.Add(new ShipPlatform { Area = new Rect2(-1.0, -3.0, 6.0, 6.0) });
            layout.Blockers.Add(Wall(0.0, 2.0, 0.0, 2.75));
            layout.Blockers.Add(Wall(3.1, 2.0, 0.0, 2.75));
            layout.Blockers.Add(over);
            return layout;
        }

        /// <summary>
        /// A wall over a gap between two jambs is its doorway's head; a wall in line on a deck
        /// above is none, and the gap open to its deckhead a passage (the Rust game's #163: her
        /// halls drew a door panel from a wall a deck up).
        /// </summary>
        [Test]
        public void AHeadOverTheGapMakesItADoorwayAndAWallADeckAboveDoesNot()
        {
            List<DoorFittings.Doorway> found = DoorFittings.Doorways(GapWith(Wall(2.0, 1.1, 2.1, 2.75)));
            Assert.That(found.Count, Is.EqualTo(1), "a doorway under its lintel");
            Assert.That(found[0].Head, Is.EqualTo(2.1).Within(1e-9));
            Assert.That(DoorFittings.Doorways(GapWith(Wall(0.0, 5.1, 5.5, 8.25))), Is.Empty, "a gap open to its deckhead is a passage, whatever stands in line over the deck");
        }

        [Test]
        public void TheSteamersDoorwaysAreHerDatas()
        {
            ShipLayout layout = Steamer();
            List<DoorFittings.Doorway> doorways = DoorFittings.Doorways(layout);
            int watertight = 0;
            foreach (DoorFittings.Doorway doorway in doorways)
            {
                Assert.That(doorway.Width, Is.InRange(DoorFittings.Narrowest, DoorFittings.Widest));
                Assert.That(doorway.Head - doorway.Sill, Is.GreaterThanOrEqualTo(DoorFittings.Lowest));
                watertight += doorway.Kind == DoorFittings.Kind.Watertight ? 1 : 0;
            }

            // Each of her watertight doors stands in a doorway found as watertight: those that shut
            // at the hit, and the one her aft port cabin and her aft stores share, shut to the sea
            // and walked through (the Rust game's ADR 0117), whose leaf StructureView never slides.
            int watertightDoors = 0;
            foreach (ShipOpening opening in layout.Structure!.Openings)
            {
                watertightDoors += opening.Kind == ShipOpening.OpeningKind.WatertightDoor ? 1 : 0;
            }

            Assert.That(watertight, Is.EqualTo(watertightDoors));

            // And every door of her structure that is a way through a wall is one of them.
            foreach (ShipOpening opening in layout.Structure.Openings)
            {
                if (opening.Kind != ShipOpening.OpeningKind.Door || opening.Starts == ShipOpening.OpeningStart.Shut)
                {
                    continue;
                }

                bool found = false;
                foreach (DoorFittings.Doorway doorway in doorways)
                {
                    Vec3 middle = doorway.Point((doorway.From + doorway.To) * 0.5, (doorway.Low + doorway.High) * 0.5, opening.Centre.Y);
                    found |= middle.DistanceTo(opening.Centre) < 0.35;
                }

                Assert.That(found, Is.True, opening.Name + " has no doorway");
            }
        }

        [Test]
        public void TheSteamersFittingsStayWithinHerData()
        {
            ShipLayout layout = Steamer();
            Fittings fittings = new Fittings(Kit(), layout);
            GameObject holder = new GameObject("fittings under test");
            try
            {
                CellMap cells = new CellMap(layout.Structure!);
                int lamps = 0;
                foreach (ShipRoom room in layout.Rooms)
                {
                    if (!room.CrawlSpace)
                    {
                        lamps++;
                        LampPlaces.Hung hung = LampPlaces.Of(layout, room, cells);
                        Assert.That(hung.Fitted, Is.True, "the lamp of " + room.Name + " has nothing to hang from");
                        Assert.That(hung.Light.Y, Is.GreaterThan(room.FloorHeight + 1.5), "the lamp of " + room.Name + " is in a body's way");
                    }
                }

                ShipFittings.Dress(fittings);
                fittings.Into(holder.transform);
                Assert.That(fittings.Triangles, Is.GreaterThan(0));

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
                        beam = Math.Max(beam, Math.Abs(point.X));
                    }
                }

                foreach (ShipBlocker blocker in layout.Blockers)
                {
                    top = Math.Max(top, blocker.Top);
                }

                const float Slack = 0.3f;
                foreach (MeshFilter drawn in holder.GetComponentsInChildren<MeshFilter>())
                {
                    Bounds bounds = drawn.sharedMesh.bounds;
                    Assert.That(bounds.min.z, Is.GreaterThan(aft - Slack), drawn.name + " aft of her stern");
                    Assert.That(bounds.max.z, Is.LessThan(fore + Slack), drawn.name + " ahead of her stem");
                    Assert.That(bounds.min.x, Is.GreaterThan(-beam - Slack), drawn.name + " outboard to port");
                    Assert.That(bounds.max.x, Is.LessThan(beam + Slack), drawn.name + " outboard to starboard");
                    Assert.That(bounds.min.y, Is.GreaterThan(structure.KeelY - Slack), drawn.name + " under her keel");
                    Assert.That(bounds.max.y, Is.LessThan(top + 1.5f), drawn.name + " over her top");
                }

                Debug.Log(fittings.Told() + " · " + lamps + " lamps");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(holder);
            }
        }

        /// <summary>
        /// A smooth face inside her — a lounge's mirror, a pane — mirrors next to none of the sky
        /// (#189): under an eye opened for her lamps, the sky at IndoorSky's share was brighter
        /// than the room it hung in.
        /// </summary>
        [Test]
        public void AMirrorInsideHerShowsNoSky()
        {
            UnityEngine.Rendering.VolumeProfile? sky = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.VolumeProfile>("Assets/Settings/MatchSky.asset");
            Assert.That(sky, Is.Not.Null, "no MatchSky.asset: make scene");
            Assert.That(sky!.TryGet(out UnityEngine.Rendering.HighDefinition.IndirectLightingController indirect), Is.True);
            Assert.That(indirect.reflectionLightingMultiplier.overrideState, Is.True);
            Assert.That(indirect.reflectionLightingMultiplier.value, Is.LessThanOrEqualTo(0.001f), "the sky's share in what a face inside her mirrors");
            Assert.That(((uint)indirect.reflectionLightingLayers.GetValue<UnityEngine.Rendering.HighDefinition.RenderingLayerMask>() & MatchView.Inside) != 0, Is.True, "it is the faces inside her that mirror none");
        }

        /// <summary>
        /// What draws her fittings blends no light probes (MeshNode, #312): her lit shader reads
        /// HDRP's probe volumes and never a renderer's own probe, which the GPU Resident Drawer
        /// still works out for every renderer that blends them as it is drawn anew.
        /// </summary>
        [Test]
        public void HerFittingsBlendNoLightProbes()
        {
            ShipLayout layout = Steamer();
            Fittings fittings = new Fittings(Kit(), layout);
            GameObject holder = new GameObject("fittings under test");
            GameObject node = MeshNode.Made("a node");
            try
            {
                Assert.That(node.GetComponent<MeshRenderer>().lightProbeUsage, Is.EqualTo(UnityEngine.Rendering.LightProbeUsage.Off));
                ShipFittings.Dress(fittings);
                fittings.Into(holder.transform);
                MeshRenderer[] drawn = holder.GetComponentsInChildren<MeshRenderer>(true);
                Assert.That(drawn.Length, Is.GreaterThan(1), "her fittings drawn, and those hung apart");
                foreach (MeshRenderer each in drawn)
                {
                    Assert.That(each.lightProbeUsage, Is.EqualTo(UnityEngine.Rendering.LightProbeUsage.Off), each.name);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(holder);
                UnityEngine.Object.DestroyImmediate(node);
            }
        }

        /// <summary>
        /// A pane of hers seen from the open air with a room behind it glows as that room is lit
        /// (#195): set down apart by the cell behind it, only its glass, glowing, and shown
        /// while the pose has the cell lit and dry to it, hidden once it is dark or flooded.
        /// </summary>
        [Test]
        public void HerLitRoomsGlowThroughHerPanesFromOutside()
        {
            ShipLayout layout = Steamer();
            Fittings fittings = new Fittings(Kit(), layout);
            GameObject holder = new GameObject("lit panes under test");
            try
            {
                PortFittings.Dress(fittings);
                fittings.Into(holder.transform);
                Material lamplit = Kit().Of(Finish.Lamplit);
                int groups = 0;
                foreach (KeyValuePair<string, GameObject> apart in fittings.Aparts)
                {
                    if (!LitPanes.Is(apart.Key))
                    {
                        continue;
                    }

                    groups++;
                    foreach (MeshRenderer drawn in apart.Value.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        foreach (Material material in drawn.sharedMaterials)
                        {
                            Assert.That(material, Is.EqualTo(lamplit), apart.Key + ": a lit pane is its glass alone");
                        }

                        Assert.That(drawn.name.Contains("indoors"), Is.False, apart.Key + " is seen from the open air");
                    }
                }

                Assert.That(groups, Is.GreaterThan(3), "no room of hers glows through her panes");
                Assert.That(LitPanes.Others(fittings.Aparts).Count + groups, Is.EqualTo(fittings.Aparts.Count));
                foreach (string name in LitPanes.Others(fittings.Aparts).Keys)
                {
                    Assert.That(LitPanes.Is(name), Is.False);
                }

                LitPanes lit = new LitPanes(fittings.Aparts, holder.transform);
                Assert.That(lit.Count, Is.EqualTo(groups));
                int cells = layout.Structure!.Cells.Count;
                // Held well out of the sea, which puts out a pane under it.
                ShipPose pose = new ShipPose(0.0, 0.0, 0.0, new Transform3D(Basis.Identity, new Vec3(0.0, 50.0, 0.0))) { Levels = new double[cells], Lit = new byte[cells] };
                for (int cell = 0; cell < cells; cell++)
                {
                    pose.Levels[cell] = -100.0;
                    pose.Lit[cell] = (byte)ShipPower.Power.Main;
                }

                lit.Show(pose, WindowDaylight.Nits(WindowDaylight.HighSun));
                Assert.That(lit.Shown, Is.Zero, "in the afternoon's day her panes are dark glass");

                lit.Show(pose, 0f);
                Assert.That(lit.Shown, Is.EqualTo(groups), "after sunset every lit room's panes glow");

                pose.Lit[0] = (byte)ShipPower.Power.Dark;
                for (int cell = 1; cell < cells; cell++)
                {
                    pose.Levels[cell] = 100.0;
                }

                lit.Show(pose, 0f);
                Assert.That(lit.Shown, Is.Zero, "a dark room's panes and a flooded one's glow no more");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(holder);
            }
        }

        [Test]
        public void HerPanesShowTheDayFromInsideHerOnly()
        {
            ShipLayout layout = Steamer();
            Fittings fittings = new Fittings(Kit(), layout);
            GameObject holder = new GameObject("panes under test");
            try
            {
                PortFittings.Dress(fittings);
                fittings.Into(holder.transform);
                int daylight = 0;
                int dark = 0;
                ModelKit kit = Kit();
                Material daylit = kit.Materials[(int)Finish.Daylight];
                Material unlit = kit.Materials[(int)Finish.Dark];
                foreach (MeshRenderer drawn in holder.GetComponentsInChildren<MeshRenderer>(true))
                {
                    // A gathered mesh has a submesh to each finish it has, in the order of
                    // its renderer's materials, so a finish's triangles are found by its material.
                    Mesh mesh = drawn.GetComponent<MeshFilter>().sharedMesh;
                    Material[] materials = drawn.sharedMaterials;
                    int day = 0;
                    int pane = 0;
                    for (int at = 0; at < materials.Length; at++)
                    {
                        if (materials[at] == daylit)
                        {
                            day += mesh.GetIndices(at).Length;
                        }
                        else if (materials[at] == unlit)
                        {
                            pane += mesh.GetIndices(at).Length;
                        }
                    }

                    daylight += day;
                    dark += pane;
                    if (!drawn.name.Contains("indoors"))
                    {
                        Assert.That(day, Is.Zero, drawn.name + ": a pane seen from the open air shows the day");
                    }
                }

                Assert.That(daylight, Is.GreaterThan(0), "no pane of hers shows the day from inside");
                Assert.That(dark, Is.GreaterThan(0), "no pane of hers is dark from outside");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(holder);
            }
        }
    }
}
