using NUnit.Framework;
using SinkingShip.Core.Sinking;
using SinkingShip.Game;

namespace SinkingShip.Tests
{
    /// <summary>A lamp whose power drops flickers a moment between the two (ShipLamps.Glow; the Godot game's ShipLamp.glow).</summary>
    public class ShipLampsTests
    {
        private const ShipPower.Power Full = ShipPower.Power.Main;
        private const ShipPower.Power Dim = ShipPower.Power.Emergency;
        private const ShipPower.Power Out = ShipPower.Power.Dark;

        [Test]
        public void ALampFlickersAMomentAsItsPowerDrops()
        {
            int old = 0;
            int fresh = 0;
            for (double since = 0.0; since < ShipLamps.Failing; since += 1.0 / 30.0)
            {
                ShipPower.Power shown = ShipLamps.Glow(Dim, Full, since, 100.0 + since);
                Assert.That(shown, Is.EqualTo(Dim).Or.EqualTo(Full), "between the two");
                old += shown == Full ? 1 : 0;
                fresh += shown == Dim ? 1 : 0;
            }

            Assert.That(old, Is.GreaterThan(0), "holding the old a while");
            Assert.That(fresh, Is.GreaterThan(0), "and the new");
            Assert.That(ShipLamps.Glow(Out, Full, ShipLamps.Failing, 200.0), Is.EqualTo(Out), "settled once Failing has passed");
            Assert.That(ShipLamps.Glow(Out, Dim, -1.0, 200.0), Is.EqualTo(Out), "a drop yet to come, after a seek back, is none");
        }

        [Test]
        public void ALampComingUpComesUpAtOnce()
        {
            for (double since = 0.0; since < ShipLamps.Failing; since += 0.05)
            {
                Assert.That(ShipLamps.Glow(Full, Dim, since, 50.0 + since), Is.EqualTo(Full));
                Assert.That(ShipLamps.Glow(Dim, Out, since, 50.0 + since), Is.EqualTo(Dim));
            }
        }

        [Test]
        public void TheSameMomentFlickersTheSameWay()
        {
            for (double since = 0.0; since < ShipLamps.Failing; since += 0.1)
            {
                Assert.That(ShipLamps.Glow(Dim, Full, since, 7.0 + since), Is.EqualTo(ShipLamps.Glow(Dim, Full, since, 7.0 + since)));
            }
        }

        /// <summary>A lamp is written to only when what it shows changes: a large ship has thousands, and rewriting each every tick cost milliseconds.</summary>
        [Test]
        public void ALampIsWrittenOnlyWhenItChanges()
        {
            string root = System.IO.Path.GetFullPath(System.IO.Path.Combine(UnityEngine.Application.dataPath, ".."));
            SinkingShip.Core.MatchRules rules = SinkingShip.Core.MatchRules.Load(System.IO.Path.Combine(root, "Data"));
            SinkingShip.Core.MatchSim sim = SinkingShip.Core.MatchSim.Create(new SinkingShip.Core.MatchChoices().WithSeed("1701").Config(rules)!);
            UnityEngine.GameObject holder = new UnityEngine.GameObject("lamps");
            try
            {
                ShipLamps lamps = new ShipLamps(sim.Config.Ship, holder.transform, null!, null!, null);
                SinkingShip.Core.ShipPose pose = sim.Schedule.PoseAt(1);
                lamps.Show(pose, 1.0);
                Assert.That(lamps.Written, Is.GreaterThan(0), "the first showing sets every lamp");
                lamps.Show(pose, 1.0 + (1.0 / 30.0));
                Assert.That(lamps.Written, Is.EqualTo(0), "nothing changed, nothing written");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(holder);
            }
        }

        /// <summary>
        /// Every lamp's room gives back some of its light (#181): a box of light thrown up from
        /// its floor, casting no shadow, lighting only what is inside her, as bright as its share
        /// of what the lamp sends out, and dark once its room's power is gone.
        /// </summary>
        /// <summary>
        /// Every HDRP asset lets a frame draw or keep the shadow maps of all the lamps shadowed near
        /// the eye — six faces and a downlight each — and the sun's cascades besides (ShipLamps.ShadowRequests).
        /// At HDRP's 128 the faces past it were dropped, in whatever order HDRP listed its lights.
        /// </summary>
        [Test]
        public void EveryHdrpAssetHoldsTheShadowsOfTheLampsNearTheEye()
        {
            int assets = 0;
            foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:HDRenderPipelineAsset", new[] { "Assets/Settings" }))
            {
                UnityEngine.Rendering.HighDefinition.HDRenderPipelineAsset asset = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.HighDefinition.HDRenderPipelineAsset>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
                int requests = asset.currentPlatformRenderPipelineSettings.hdShadowInitParams.maxShadowRequests;
                Assert.That(requests, Is.EqualTo(ShipLamps.ShadowRequests), asset.name);
                assets++;
            }

            Assert.That(assets, Is.GreaterThanOrEqualTo(3));
            Assert.That(ShipLamps.ShadowRequests, Is.GreaterThanOrEqualTo((ShipLamps.Shadowed * 7) + 4));
        }

        /// <summary>
        /// The lamps shadowed near the eye are just those HDRP keeps a cached shadow for (ShipLamps.Shadow):
        /// one turned on is registered for a place in its atlas at once, and one turned off gives its
        /// place up. HDRP did neither as a light's shadows were turned on or off, so a lamp cast its
        /// shadow or lit through her walls by whatever had last asked for a shadow to be drawn again,
        /// and the first-class dining saloon came out lit one of a few ways from run to run.
        /// </summary>
        [Test]
        public void TheLampsShadowedNearTheEyeAreTheLampsKeptInTheShadowAtlas()
        {
            string root = System.IO.Path.GetFullPath(System.IO.Path.Combine(UnityEngine.Application.dataPath, ".."));
            SinkingShip.Core.MatchRules rules = SinkingShip.Core.MatchRules.Load(System.IO.Path.Combine(root, "Data"));
            SinkingShip.Core.MatchSim sim = SinkingShip.Core.MatchSim.Create(new SinkingShip.Core.MatchChoices().WithSeed("1701").Config(rules)!);
            System.Reflection.PropertyInfo kept = typeof(UnityEngine.Rendering.HighDefinition.HDAdditionalLightData).GetProperty(
                "lightIdxForCachedShadows", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)!;
            Assert.That(kept, Is.Not.Null, "HDRP's index of a light in its cached shadows");
            UnityEngine.GameObject holder = new UnityEngine.GameObject("lamps");
            try
            {
                ShipLamps lamps = new ShipLamps(sim.Config.Ship, holder.transform, null!, null!, null);
                lamps.Show(sim.Schedule.PoseAt(1), 1.0);
                SinkingShip.Core.Vec3[] eyes = { new SinkingShip.Core.Vec3(-12.6, -1.0, 1.1), new SinkingShip.Core.Vec3(8.0, 1.6, 0.0), new SinkingShip.Core.Vec3(-12.6, -1.0, 1.1) };
                foreach (SinkingShip.Core.Vec3 eye in eyes)
                {
                    lamps.Shade(eye);
                    int shadowed = 0;
                    foreach (UnityEngine.Light light in holder.GetComponentsInChildren<UnityEngine.Light>(true))
                    {
                        if (light.type != UnityEngine.LightType.Point && light.type != UnityEngine.LightType.Spot)
                        {
                            continue;
                        }

                        bool casts = light.shadows != UnityEngine.LightShadows.None;
                        shadowed += casts && light.type == UnityEngine.LightType.Point ? 1 : 0;
                        int index = (int)kept.GetValue(light.GetComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalLightData>());
                        Assert.That(index >= 0, Is.EqualTo(casts), light.name + (casts ? " casts its shadow, which HDRP keeps no place for" : " casts no shadow, but keeps its place in HDRP's atlas") + " with the eye at " + eye);
                    }

                    Assert.That(shadowed, Is.GreaterThan(0).And.LessThanOrEqualTo(ShipLamps.Shadowed), "with the eye at " + eye);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(holder);
            }
        }

        /// <summary>
        /// A lamp casting its shadow draws its kept shadow again for what changed within its
        /// reach — a run of props moving or come to rest, a group drawn anew — and keeps it for
        /// what changed out of it (ShipLamps.Recache, #312).
        /// </summary>
        [Test]
        public void ALampDrawsItsKeptShadowAgainOnlyForWhatItReaches()
        {
            SinkingShip.Core.ShipLayout titanic = Titanic();
            UnityEngine.GameObject holder = new UnityEngine.GameObject("lamps");
            try
            {
                ShipLamps lamps = new ShipLamps(titanic, holder.transform, null!, null!, null);
                lamps.Show(Afloat(), 1.0);
                // In her first-class dining saloon, its electroliers and the cabins round it.
                SinkingShip.Core.ShipRoom saloon = titanic.Rooms.Find(room => room.Name == "first-class dining saloon") ?? titanic.Rooms[titanic.Rooms.Count / 2];
                SinkingShip.Core.Vec2 inSaloon = saloon.Area.Position + (saloon.Area.Size * 0.5);
                lamps.Shade(new SinkingShip.Core.Vec3(inSaloon.X, saloon.FloorHeight + 1.6, inSaloon.Y));
                System.Collections.Generic.List<UnityEngine.Light> shadowed = new System.Collections.Generic.List<UnityEngine.Light>();
                foreach (UnityEngine.Light light in holder.GetComponentsInChildren<UnityEngine.Light>(true))
                {
                    if (light.shadows != UnityEngine.LightShadows.None)
                    {
                        shadowed.Add(light);
                    }
                }

                Assert.That(shadowed.Count, Is.GreaterThan(1), "lamps casting their shadows near the eye");
                System.Collections.Generic.List<UnityEngine.Bounds> near = new System.Collections.Generic.List<UnityEngine.Bounds>();
                Assert.That(lamps.Recache(near), Is.EqualTo(0), "nothing changed");
                near.Add(new UnityEngine.Bounds(new UnityEngine.Vector3(0f, 0f, 1e4f), UnityEngine.Vector3.one));
                Assert.That(lamps.Recache(near), Is.EqualTo(0), "a change far off her");
                near.Add(new UnityEngine.Bounds(UnityEngine.Vector3.zero, UnityEngine.Vector3.one * 1e5f));
                Assert.That(lamps.Recache(near), Is.EqualTo(shadowed.Count), "a change round all of her: every lamp casting its shadow");

                // A change by one lamp: it and those whose light reaches as far, no others.
                near.Clear();
                near.Add(new UnityEngine.Bounds(shadowed[0].transform.position, UnityEngine.Vector3.one * 0.1f));
                int reaching = shadowed.FindAll(light => near[0].SqrDistance(light.transform.position) <= light.range * light.range).Count;
                Assert.That(lamps.Recache(near), Is.EqualTo(reaching));
                Assert.That(reaching, Is.GreaterThanOrEqualTo(1).And.LessThan(shadowed.Count), "the lamp, not all of them");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(holder);
            }
        }

        /// <summary>
        /// Every lamp casting its shadow reaches no further from the eye than well short of
        /// FarCull.Metres, wherever the eye is in her: a group the far culling draws anew, as an
        /// eye that moves brings it within FarCull.Metres, is out of reach of all of them, and no
        /// lamp draws its kept shadow again for it (ShipLamps.Recache). All of them did, nearly
        /// every frame (#312).
        /// </summary>
        [Test]
        public void NoGroupTheFarCullingDrawsAnewIsInReachOfALampCastingItsShadow()
        {
            SinkingShip.Core.ShipLayout titanic = Titanic();
            UnityEngine.GameObject holder = new UnityEngine.GameObject("lamps");
            try
            {
                ShipLamps lamps = new ShipLamps(titanic, holder.transform, null!, null!, null);
                lamps.Show(Afloat(), 1.0);
                UnityEngine.Light[] lights = holder.GetComponentsInChildren<UnityEngine.Light>(true);
                double furthest = 0.0;
                int eyes = 0;
                System.Collections.Generic.List<SinkingShip.Core.ShipRoom> rooms = titanic.Rooms;
                for (int index = 0; index < rooms.Count; index += 7)
                {
                    SinkingShip.Core.ShipRoom room = rooms[index];
                    SinkingShip.Core.Vec2 middle = room.Area.Position + (room.Area.Size * 0.5);
                    SinkingShip.Core.Vec3 eye = new SinkingShip.Core.Vec3(middle.X, room.FloorHeight + 1.6, middle.Y);
                    lamps.Shade(eye);
                    eyes++;
                    UnityEngine.Vector3 at = Axes.Point(eye);
                    foreach (UnityEngine.Light light in lights)
                    {
                        if (light.shadows != UnityEngine.LightShadows.None)
                        {
                            furthest = System.Math.Max(furthest, (light.transform.position - at).magnitude + light.range);
                        }
                    }
                }

                UnityEngine.Debug.Log("lamps casting their shadows reach at most " + furthest.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + " m from the eye, over " + eyes + " eyes");
                Assert.That(eyes, Is.GreaterThan(100), "eyes all over her");
                Assert.That(furthest, Is.GreaterThan(0.0), "lamps casting their shadows");
                Assert.That(furthest, Is.LessThan(FarCull.Metres * 0.75), "short of where the far culling draws a group anew, by more than an eye moves in a frame");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(holder);
            }
        }

        /// <summary>
        /// Of the Titanic's thousands of lights, HDRP holds only those on or casting a shadow,
        /// wherever the eye is in her, and lets go of those it held as the eye goes on: each
        /// light's HDRP data is on exactly while it is on or casts its shadow (LightSwitch, #312).
        /// </summary>
        [Test]
        public void HdrpHoldsOnlyHerLightsOnOrCastingAShadow()
        {
            SinkingShip.Core.ShipLayout titanic = Titanic();
            UnityEngine.GameObject holder = new UnityEngine.GameObject("lamps");
            try
            {
                ShipLamps lamps = new ShipLamps(titanic, holder.transform, null!, null!, null);
                lamps.Show(Afloat(), 1.0);
                for (int index = 0; index < titanic.Rooms.Count; index += titanic.Rooms.Count / 6)
                {
                    SinkingShip.Core.ShipRoom room = titanic.Rooms[index];
                    SinkingShip.Core.Vec2 middle = room.Area.Position + (room.Area.Size * 0.5);
                    lamps.Shade(new SinkingShip.Core.Vec3(middle.X, room.FloorHeight + 1.6, middle.Y));
                    UnityEngine.Light[] lights = holder.GetComponentsInChildren<UnityEngine.Light>(true);
                    int held = 0;
                    foreach (UnityEngine.Light light in lights)
                    {
                        bool holds = light.enabled || light.shadows != UnityEngine.LightShadows.None;
                        UnityEngine.Rendering.HighDefinition.HDAdditionalLightData data = light.GetComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalLightData>();
                        Assert.That(data.enabled, Is.EqualTo(holds), light.name + (holds ? " is on or casts a shadow, but HDRP lets it go" : " is off and casts none, but HDRP holds it") + " in " + room.Name);
                        held += holds ? 1 : 0;
                    }

                    Assert.That(held, Is.GreaterThan(0).And.LessThan(lights.Length / 20), "a few of her " + lights.Length + " lights held, in " + room.Name);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(holder);
            }
        }

        [Test]
        public void ALampsRoomGivesBackItsLightAndGoesDarkWithIt()
        {
            string root = System.IO.Path.GetFullPath(System.IO.Path.Combine(UnityEngine.Application.dataPath, ".."));
            SinkingShip.Core.MatchRules rules = SinkingShip.Core.MatchRules.Load(System.IO.Path.Combine(root, "Data"));
            SinkingShip.Core.MatchSim sim = SinkingShip.Core.MatchSim.Create(new SinkingShip.Core.MatchChoices().WithSeed("1701").Config(rules)!);
            UnityEngine.GameObject holder = new UnityEngine.GameObject("lamps");
            try
            {
                ShipLamps lamps = new ShipLamps(sim.Config.Ship, holder.transform, null!, null!, null);
                SinkingShip.Core.ShipPose pose = sim.Schedule.PoseAt(1);
                lamps.Show(pose, 1.0);
                Assert.That(System.Array.FindAll(holder.GetComponentsInChildren<UnityEngine.Light>(true), light => light.name == "Bounce"), Is.Empty,
                    "no room's boxes of light made before the eye is known");

                // The eye under her first lamp: the rooms nearest it have their boxes of light made (#312).
                UnityEngine.Light first = System.Array.Find(holder.GetComponentsInChildren<UnityEngine.Light>(true), light => light.type == UnityEngine.LightType.Point);
                lamps.Shade(Axes.ToSim(first.transform.localPosition));
                int bounces = 0;
                int lit = 0;
                int walls = 0;
                foreach (UnityEngine.Light light in holder.GetComponentsInChildren<UnityEngine.Light>(true))
                {
                    if (light.name == "Wall")
                    {
                        // Its floor's light thrown across onto a wall (#225): level, as its Bounce is lit, a share of it.
                        walls++;
                        UnityEngine.Light up = light.transform.parent.Find("Bounce").GetComponent<UnityEngine.Light>();
                        Assert.That(!light.enabled || up.enabled, Is.True, "a room's walls are given its light only as its floor gives it back");
                        Assert.That(light.type, Is.EqualTo(UnityEngine.LightType.Box));
                        Assert.That(light.shadows, Is.EqualTo(UnityEngine.LightShadows.None));
                        Assert.That((uint)light.GetComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalLightData>().lightlayersMask, Is.EqualTo(MatchView.Inside));
                        Assert.That(UnityEngine.Mathf.Abs(holder.transform.InverseTransformDirection(light.transform.forward).y), Is.LessThan(1e-3f), "thrown level across the room");
                        Assert.That(light.intensity, Is.EqualTo(up.intensity * ShipLamps.Walls).Within(1e-3f));
                        continue;
                    }

                    if (light.name != "Bounce")
                    {
                        continue;
                    }

                    bounces++;
                    UnityEngine.Rendering.HighDefinition.HDAdditionalLightData data = light.GetComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalLightData>();
                    Assert.That(light.enabled, Is.True, "a room's boxes are made as it is near the eye and lit, and are on");
                    lit += light.enabled ? 1 : 0;
                    Assert.That(light.shadows, Is.EqualTo(UnityEngine.LightShadows.None));
                    Assert.That(data.affectSpecular, Is.False, "bounced light leaves no highlight");
                    Assert.That((uint)data.lightlayersMask, Is.EqualTo(MatchView.Inside), "it lights only what is inside her");
                    Assert.That(light.type, Is.EqualTo(UnityEngine.LightType.Box), "a box of light the size of its room's floor");
                    Assert.That(light.lightUnit, Is.EqualTo(UnityEngine.Rendering.LightUnit.Lux));
                    Assert.That(light.intensity, light.enabled ? Is.GreaterThan(0f) : Is.EqualTo(0f), "a dark room's lamps give back nothing");
                    Assert.That(UnityEngine.Vector3.Dot(holder.transform.InverseTransformDirection(light.transform.forward), UnityEngine.Vector3.up), Is.GreaterThan(0.999f), "thrown straight up from the floor");
                    Assert.That(light.areaSize.x * light.areaSize.y, Is.GreaterThan(1f));
                    Assert.That(light.transform.localPosition.y, Is.LessThan(-1.0f), "on its room's floor, under its lamp");
                }

                Assert.That(bounces, Is.InRange(11, ShipLamps.MostRooms), "a bounced light under the first lamp of each of the rooms nearest the eye, and no more");
                Assert.That(lit, Is.GreaterThan(10), "her lit rooms give back their light");
                Assert.That(walls, Is.EqualTo(bounces * 4), "four walls to each room that gives back its light");

                SinkingShip.Core.Sinking.ShipStructure structure = sim.Config.Ship.Structure!;
                int cells = structure.Cells.Count;
                SinkingShip.Core.ShipPose dark = new SinkingShip.Core.ShipPose(0.0, 0.0, 0.0, SinkingShip.Core.Transform3D.Identity)
                {
                    Levels = new double[cells],
                    Lit = new byte[cells],
                    Cells = new SinkingShip.Core.Sinking.CellMap(structure),
                };
                for (int cell = 0; cell < cells; cell++)
                {
                    dark.Levels[cell] = -100.0;
                }

                lamps.Show(dark);
                foreach (UnityEngine.Light light in holder.GetComponentsInChildren<UnityEngine.Light>(true))
                {
                    if (light.name == "Bounce" || light.name == "Wall")
                    {
                        Assert.That(light.enabled, Is.False, "a dark room gives back nothing");
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(holder);
            }
        }

        /// <summary>
        /// A windowed room's floor gives back the day let in through its panes as it gives back
        /// its lamps' (#225, the gymnasium): on the same box of light, no light more, brighter by
        /// the day's share while the day is up and back to its lamps' once it is down.
        /// </summary>
        [Test]
        public void AWindowedRoomGivesBackTheDayOnItsOwnLight()
        {
            ModelKit? kit = UnityEditor.AssetDatabase.LoadAssetAtPath<ModelKit>("Assets/Art/Models/ModelKit.asset");
            Assume.That(kit, Is.Not.Null, "no ModelKit.asset: make scene");
            string root = System.IO.Path.GetFullPath(System.IO.Path.Combine(UnityEngine.Application.dataPath, ".."));
            SinkingShip.Core.ShipLayout layout = SinkingShip.Core.MatchRules.Load(System.IO.Path.Combine(root, "Data")).Ship!;
            UnityEngine.GameObject holder = new UnityEngine.GameObject("lamps");
            try
            {
                Fittings fittings = new Fittings(kit!, layout);
                PortFittings.Dress(fittings);
                ShipLamps lamps = new ShipLamps(layout, holder.transform, null!, null!, null);
                lamps.Glaze(fittings.Daylit);
                Assert.That(lamps.Glazed, Is.GreaterThan(0), "the steamer's panes let the day into rooms with lamps");

                // Afloat high over the sea, so every pane is dry.
                SinkingShip.Core.Sinking.ShipStructure structure = layout.Structure!;
                SinkingShip.Core.ShipPose pose = new SinkingShip.Core.ShipPose(0.0, 0.0, 0.0, new SinkingShip.Core.Transform3D(SinkingShip.Core.Basis.Identity, new SinkingShip.Core.Vec3(0.0, 50.0, 0.0)))
                {
                    Levels = new double[structure.Cells.Count],
                    Lit = new byte[structure.Cells.Count],
                    Cells = new CellMap(structure),
                };
                for (int cell = 0; cell < structure.Cells.Count; cell++)
                {
                    pose.Levels[cell] = -100.0;
                }

                lamps.Show(pose);

                // The eye a metre in from her first pane that lets the day in.
                WindowDaylight.Pane pane = fittings.Daylit[0];
                lamps.Shade(Axes.ToSim(pane.At + pane.Inward));
                int lights = holder.GetComponentsInChildren<UnityEngine.Light>(true).Length;
                int boxed = ShipLamps.RoomsBoxed;
                foreach (UnityEngine.Light light in holder.GetComponentsInChildren<UnityEngine.Light>(true))
                {
                    Assert.That(light.name, Is.Not.EqualTo("Bounce"), "no power and no day: nothing given back, no room's boxes made");
                }

                float nits = WindowDaylight.Nits(WindowDaylight.HighSun);
                lamps.Day(pose, nits);
                int daylit = 0;
                System.Collections.Generic.List<UnityEngine.Light> given = new System.Collections.Generic.List<UnityEngine.Light>();
                foreach (UnityEngine.Light light in holder.GetComponentsInChildren<UnityEngine.Light>(true))
                {
                    if (light.name == "Bounce" && light.enabled)
                    {
                        given.Add(light);
                        daylit++;
                        Assert.That(light.intensity, Is.GreaterThan(0f));
                        Assert.That(light.color.b, Is.GreaterThan(light.color.r * 0.8f), "in the day's colour, not a filament's");
                    }
                }

                Assert.That(daylit, Is.GreaterThan(0), "a room with no power gives back the day");
                Assert.That(holder.GetComponentsInChildren<UnityEngine.Light>(true).Length - lights, Is.EqualTo(5 * (ShipLamps.RoomsBoxed - boxed)),
                    "no light more than its rooms' own boxes of light");

                lamps.Day(pose, 0f);
                foreach (UnityEngine.Light light in given)
                {
                    Assert.That(light.enabled, Is.False, "the day down, a dark room gives back nothing");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(holder);
            }
        }

        /// <summary>
        /// Few enough of her lights are lit near the eye for the screen's tiles to list them all
        /// (#273): in the Titanic's first-class smoking room, the nearest of her lamps, her rooms'
        /// bounced light and their walls', within their budgets — every deck's rooms within Reach
        /// came to some fifteen hundred —, the room the eye stands in among them.
        /// </summary>
        [Test]
        public void ALitShipKeepsHerLightsNearTheEyeWithinTheScreensLists()
        {
            string root = System.IO.Path.GetFullPath(System.IO.Path.Combine(UnityEngine.Application.dataPath, ".."));
            SinkingShip.Core.ShipLayout layout = new SinkingShip.Core.Fleet(System.IO.Path.Combine(root, "Data")).Layout("titanic")!;
            UnityEngine.GameObject holder = new UnityEngine.GameObject("lamps");
            try
            {
                ShipLamps lamps = new ShipLamps(layout, holder.transform, null!, null!, null);
                SinkingShip.Core.Sinking.ShipStructure structure = layout.Structure!;
                SinkingShip.Core.ShipPose pose = new SinkingShip.Core.ShipPose(0.0, 0.0, 0.0, SinkingShip.Core.Transform3D.Identity)
                {
                    Levels = new double[structure.Cells.Count],
                    Lit = new byte[structure.Cells.Count],
                    Cells = new CellMap(structure),
                };
                for (int cell = 0; cell < structure.Cells.Count; cell++)
                {
                    pose.Levels[cell] = -100.0;
                    pose.Lit[cell] = (byte)SinkingShip.Core.Sinking.ShipPower.Power.Main;
                }

                // The eye of capture 702, in her first-class smoking room.
                SinkingShip.Core.Vec3 eye = new SinkingShip.Core.Vec3(-65.3, 7.1, -3.5);
                lamps.Show(pose, 1.0);
                lamps.Shade(eye);
                int on = 0;
                int bounces = 0;
                int walls = 0;
                bool own = false;
                foreach (UnityEngine.Light light in holder.GetComponentsInChildren<UnityEngine.Light>(true))
                {
                    if (!light.enabled)
                    {
                        continue;
                    }

                    if (light.name == "Bounce")
                    {
                        bounces++;
                    }
                    else if (light.name == "Wall")
                    {
                        walls++;
                    }
                    else if (light.name.StartsWith("Lamp"))
                    {
                        on++;
                        own |= light.name.Contains("first-class smoking room");
                    }
                }

                Assert.That(on, Is.InRange(10, ShipLamps.MostLamps), "her nearest lamps, and no more");
                Assert.That(bounces, Is.InRange(1, ShipLamps.MostRooms));
                Assert.That(walls, Is.InRange(4, 4 * ShipLamps.MostWalled));
                Assert.That(own, Is.True, "the room the eye stands in is lit");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(holder);
            }
        }

        /// <summary>
        /// Her lamps are made off, and HDRP holds none of them (#312); shaded for an eye before
        /// she is first shown lit, only the lamps nearest it come on, and no room's boxes of light
        /// are made but those near it.
        /// </summary>
        [Test]
        public void HerLampsAreMadeOffAndOnlyThoseNearTheEyeComeOn()
        {
            string root = System.IO.Path.GetFullPath(System.IO.Path.Combine(UnityEngine.Application.dataPath, ".."));
            SinkingShip.Core.ShipLayout layout = new SinkingShip.Core.Fleet(System.IO.Path.Combine(root, "Data")).Layout("titanic")!;
            UnityEngine.GameObject holder = new UnityEngine.GameObject("lamps");
            try
            {
                ShipLamps lamps = new ShipLamps(layout, holder.transform, null!, null!, null);
                UnityEngine.Light[] made = holder.GetComponentsInChildren<UnityEngine.Light>(true);
                Assert.That(made.Length, Is.GreaterThan(1000), "a Titanic's lamps");
                foreach (UnityEngine.Light light in made)
                {
                    Assert.That(light.enabled, Is.False, light.name + " made on");
                    Assert.That(light.GetComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalLightData>().enabled, Is.False, light.name + " held by HDRP as made");
                }

                SinkingShip.Core.Sinking.ShipStructure structure = layout.Structure!;
                SinkingShip.Core.ShipPose pose = new SinkingShip.Core.ShipPose(0.0, 0.0, 0.0, SinkingShip.Core.Transform3D.Identity)
                {
                    Levels = new double[structure.Cells.Count],
                    Lit = new byte[structure.Cells.Count],
                    Cells = new CellMap(structure),
                };
                for (int cell = 0; cell < structure.Cells.Count; cell++)
                {
                    pose.Levels[cell] = -100.0;
                    pose.Lit[cell] = (byte)SinkingShip.Core.Sinking.ShipPower.Power.Main;
                }

                // The eye of capture 702, in her first-class smoking room, shaded before she is first shown lit, as MatchView does.
                SinkingShip.Core.Vec3 eye = new SinkingShip.Core.Vec3(-65.3, 7.1, -3.5);
                Assert.That(lamps.Shaded, Is.False);
                lamps.Shade(eye);
                Assert.That(lamps.Shaded, Is.True);
                lamps.Show(pose, 1.0);
                int on = 0;
                int boxes = 0;
                foreach (UnityEngine.Light light in holder.GetComponentsInChildren<UnityEngine.Light>(true))
                {
                    on += light.name.StartsWith("Lamp") && light.enabled ? 1 : 0;
                    boxes += light.name == "Bounce" ? 1 : 0;
                }

                Assert.That(on, Is.InRange(1, ShipLamps.MostLamps), "only the lamps nearest the eye on");
                Assert.That(boxes, Is.InRange(1, ShipLamps.MostRooms), "only the rooms nearest the eye boxed");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(holder);
            }
        }

        /// <summary>
        /// Her shadowed lamps draw their kept shadows again as she turns a few a frame
        /// (ShipLamps.TurnShadows, #312): none while she stands as they were drawn; turned past
        /// ShadowTurn, TurnedAFrame of them a frame until every one has, and then none again
        /// until she turns further. Left to HDRP, all of them drew their six faces again in the
        /// one frame she passed the turn.
        /// </summary>
        [Test]
        public void HerShadowedLampsAreDrawnAgainAsSheTurnsAFewAFrame()
        {
            string root = System.IO.Path.GetFullPath(System.IO.Path.Combine(UnityEngine.Application.dataPath, ".."));
            SinkingShip.Core.ShipLayout layout = new SinkingShip.Core.Fleet(System.IO.Path.Combine(root, "Data")).Layout("titanic")!;
            UnityEngine.GameObject holder = new UnityEngine.GameObject("lamps");
            try
            {
                ShipLamps lamps = new ShipLamps(layout, holder.transform, null!, null!, null);
                SinkingShip.Core.Sinking.ShipStructure structure = layout.Structure!;
                SinkingShip.Core.ShipPose pose = new SinkingShip.Core.ShipPose(0.0, 0.0, 0.0, SinkingShip.Core.Transform3D.Identity)
                {
                    Levels = new double[structure.Cells.Count],
                    Lit = new byte[structure.Cells.Count],
                    Cells = new CellMap(structure),
                };
                for (int cell = 0; cell < structure.Cells.Count; cell++)
                {
                    pose.Levels[cell] = -100.0;
                    pose.Lit[cell] = (byte)SinkingShip.Core.Sinking.ShipPower.Power.Main;
                }

                // The eye of capture 702, in her first-class smoking room.
                SinkingShip.Core.Vec3 eye = new SinkingShip.Core.Vec3(-65.3, 7.1, -3.5);
                lamps.Show(pose, 1.0);
                lamps.Shade(eye);
                int shadowed = 0;
                foreach (UnityEngine.Light light in holder.GetComponentsInChildren<UnityEngine.Light>(true))
                {
                    shadowed += light.name.StartsWith("Lamp") && light.shadows != UnityEngine.LightShadows.None ? 1 : 0;
                }

                Assert.That(shadowed, Is.GreaterThan(ShipLamps.TurnedAFrame), "more lamps shadowed near the eye than are drawn again a frame");
                int before = ShipLamps.TurnedRedraws;
                lamps.Shade(eye);
                Assert.That(ShipLamps.TurnedRedraws, Is.EqualTo(before), "standing as they were drawn, none drawn again");

                holder.transform.rotation = UnityEngine.Quaternion.Euler(0f, 0f, ShipLamps.ShadowTurn * 2f);
                int frames = 0;
                while (ShipLamps.TurnedRedraws - before < shadowed && frames < 100)
                {
                    int was = ShipLamps.TurnedRedraws;
                    lamps.Shade(eye);
                    Assert.That(ShipLamps.TurnedRedraws - was, Is.InRange(1, ShipLamps.TurnedAFrame), "a few a frame, frame " + frames);
                    frames++;
                }

                Assert.That(ShipLamps.TurnedRedraws - before, Is.EqualTo(shadowed), "every shadowed lamp drawn again once");
                Assert.That(frames, Is.EqualTo((shadowed + ShipLamps.TurnedAFrame - 1) / ShipLamps.TurnedAFrame));
                int done = ShipLamps.TurnedRedraws;
                lamps.Shade(eye);
                Assert.That(ShipLamps.TurnedRedraws, Is.EqualTo(done), "none again until she turns further");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(holder);
            }
        }

        /// <summary>
        /// Her lamps newly take their kept shadows a few a frame, the nearest first
        /// (ShipLamps.PlacedAFrame, #312): with the eye where it was, PlacedAFrame a frame until
        /// every one of the nearest is placed; and all at once where the eye has jumped.
        /// </summary>
        [Test]
        public void HerLampsTakeTheirShadowsAFewAFrameUnlessTheEyeJumps()
        {
            string root = System.IO.Path.GetFullPath(System.IO.Path.Combine(UnityEngine.Application.dataPath, ".."));
            SinkingShip.Core.ShipLayout layout = new SinkingShip.Core.Fleet(System.IO.Path.Combine(root, "Data")).Layout("titanic")!;
            UnityEngine.GameObject holder = new UnityEngine.GameObject("lamps");
            int shadowedNow = ShipLamps.ShadowedNow;
            try
            {
                ShipLamps lamps = new ShipLamps(layout, holder.transform, null!, null!, null);
                SinkingShip.Core.Sinking.ShipStructure structure = layout.Structure!;
                SinkingShip.Core.ShipPose pose = new SinkingShip.Core.ShipPose(0.0, 0.0, 0.0, SinkingShip.Core.Transform3D.Identity)
                {
                    Levels = new double[structure.Cells.Count],
                    Lit = new byte[structure.Cells.Count],
                    Cells = new CellMap(structure),
                };
                for (int cell = 0; cell < structure.Cells.Count; cell++)
                {
                    pose.Levels[cell] = -100.0;
                    pose.Lit[cell] = (byte)SinkingShip.Core.Sinking.ShipPower.Power.Main;
                }

                int Shadowed()
                {
                    int count = 0;
                    foreach (UnityEngine.Light light in holder.GetComponentsInChildren<UnityEngine.Light>(true))
                    {
                        count += light.name.StartsWith("Lamp") && light.shadows != UnityEngine.LightShadows.None ? 1 : 0;
                    }

                    return count;
                }

                // The eye of capture 702, in her first-class smoking room: none shadowed, then all
                // of the nearest wanted with the eye where it was.
                SinkingShip.Core.Vec3 eye = new SinkingShip.Core.Vec3(-65.3, 7.1, -3.5);
                lamps.Show(pose, 1.0);
                ShipLamps.ShadowedNow = 0;
                lamps.Shade(eye);
                Assert.That(Shadowed(), Is.Zero);
                ShipLamps.ShadowedNow = shadowedNow;
                int frames = 0;
                int was = 0;
                while (frames < 100)
                {
                    lamps.Shade(eye);
                    int now = Shadowed();
                    Assert.That(now - was, Is.InRange(0, ShipLamps.PlacedAFrame), "a few a frame, frame " + frames);
                    frames++;
                    if (now == was)
                    {
                        break;
                    }

                    was = now;
                }

                Assert.That(was, Is.GreaterThan(ShipLamps.PlacedAFrame), "more than a frame's worth near the eye");
                Assert.That(frames, Is.GreaterThan(2), "placed over several frames");

                // Jumped: every one of the nearest placed at once.
                ShipLamps.ShadowedNow = 0;
                lamps.Shade(eye + new SinkingShip.Core.Vec3(0.0, 0.0, 0.5));
                ShipLamps.ShadowedNow = shadowedNow;
                lamps.Shade(eye + new SinkingShip.Core.Vec3(0.0, 0.0, 0.5 + ShipLamps.JumpMetres + 0.5));
                lamps.Shade(eye + new SinkingShip.Core.Vec3(0.0, 0.0, 0.5 + ShipLamps.JumpMetres + 0.5));
                int jumped = Shadowed();
                ShipLamps.ShadowedNow = 0;
                lamps.Shade(eye + new SinkingShip.Core.Vec3(0.0, 0.0, -10.0));
                ShipLamps.ShadowedNow = shadowedNow;
                lamps.Shade(eye + new SinkingShip.Core.Vec3(0.0, 0.0, 0.5 + ShipLamps.JumpMetres + 0.5));
                Assert.That(Shadowed(), Is.EqualTo(jumped), "a jump places every one of the nearest in its first frame");
            }
            finally
            {
                ShipLamps.ShadowedNow = shadowedNow;
                UnityEngine.Object.DestroyImmediate(holder);
            }
        }

        /// <summary>
        /// Her lamps hang where they were planned (ShipLamps.Plan, #312): planned on another
        /// thread, as her drawing's workers plan them, every lamp and every light of hers hangs
        /// where it hangs planned as they are hung; and a plan made for fittings, given none, is
        /// made again for none.
        /// </summary>
        [Test]
        public void HerLampsHangWhereTheyWerePlannedOnAWorker()
        {
            string root = System.IO.Path.GetFullPath(System.IO.Path.Combine(UnityEngine.Application.dataPath, ".."));
            SinkingShip.Core.ShipLayout layout = SinkingShip.Core.MatchRules.Load(System.IO.Path.Combine(root, "Data")).Ship!;
            UnityEngine.GameObject inline = new UnityEngine.GameObject("inline");
            UnityEngine.GameObject planned = new UnityEngine.GameObject("planned");
            UnityEngine.GameObject replanned = new UnityEngine.GameObject("replanned");
            try
            {
                ShipLamps.Planned plan = System.Threading.Tasks.Task.Run(() => ShipLamps.Plan(layout, false)).Result;
                _ = new ShipLamps(layout, inline.transform, null!, null!, null);
                _ = new ShipLamps(layout, plan, planned.transform, null!, null!, null);
                _ = new ShipLamps(layout, ShipLamps.Plan(layout, true), replanned.transform, null!, null!, null);
                UnityEngine.Light[] lights = inline.GetComponentsInChildren<UnityEngine.Light>(true);
                Assert.That(lights.Length, Is.GreaterThan(10), "her lamps and what her rooms give back");
                foreach (UnityEngine.GameObject other in new[] { planned, replanned })
                {
                    UnityEngine.Light[] hung = other.GetComponentsInChildren<UnityEngine.Light>(true);
                    Assert.That(hung.Length, Is.EqualTo(lights.Length), other.name);
                    for (int at = 0; at < lights.Length; at++)
                    {
                        Assert.That(hung[at].name, Is.EqualTo(lights[at].name), other.name);
                        Assert.That(hung[at].type, Is.EqualTo(lights[at].type), other.name);
                        Assert.That(hung[at].transform.localPosition, Is.EqualTo(lights[at].transform.localPosition), other.name + ": " + lights[at].name);
                        Assert.That(hung[at].range, Is.EqualTo(lights[at].range), other.name + ": " + lights[at].name);
                        Assert.That(hung[at].areaSize, Is.EqualTo(lights[at].areaSize), other.name + ": " + lights[at].name);
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(inline);
                UnityEngine.Object.DestroyImmediate(planned);
                UnityEngine.Object.DestroyImmediate(replanned);
            }
        }

        /// <summary>A room a deck over or under the eye is as far as Storey times the height between them, and one along its deck as far as Away has it.</summary>
        [Test]
        public void ARoomOnAnotherDeckIsFartherThanItsHeight()
        {
            (SinkingShip.Core.Rect2, double, double) room = (new SinkingShip.Core.Rect2(new SinkingShip.Core.Vec2(0.0, 0.0), new SinkingShip.Core.Vec2(4.0, 4.0)), 0.0, 2.5);
            Assert.That(ShipLamps.Seen(room, new SinkingShip.Core.Vec3(7.0, 1.6, 2.0)), Is.EqualTo(3.0).Within(1e-9), "along its deck");
            Assert.That(ShipLamps.Seen(room, new SinkingShip.Core.Vec3(2.0, 5.5, 2.0)), Is.EqualTo(3.0 * ShipLamps.Storey).Within(1e-9), "a deck over it");
            Assert.That(ShipLamps.Seen(room, new SinkingShip.Core.Vec3(2.0, 1.6, 2.0)), Is.Zero, "in it");
        }

        /// <summary>The day through a pane, given back by a room's floor: the glass's luminance times pi over its area, over the floor, at the floor's Bounce.</summary>
        [Test]
        public void AFloorGivesBackTheDayThroughItsGlass()
        {
            Assert.That(ShipLamps.DayLux(1000f, 2f, 20f), Is.EqualTo(ShipLamps.Bounce * UnityEngine.Mathf.PI * 1000f * 2f / 20f).Within(1e-3f));
            Assert.That(ShipLamps.DayLux(0f, 2f, 20f), Is.EqualTo(0f));
        }

        /// <summary>A room's floor throws back up its share of its lamp's lumens over its area, in lux: a cabin's more than a saloon's.</summary>
        [Test]
        public void AFloorGivesBackItsShareOfTheLampOverItsArea()
        {
            Assert.That(ShipLamps.BounceLux(ShipLamps.Lumens, 9f), Is.EqualTo(ShipLamps.Bounce * ShipLamps.Lumens / 9f).Within(1e-4f));
            Assert.That(ShipLamps.BounceLux(ShipLamps.Lumens, 9f), Is.GreaterThan(ShipLamps.BounceLux(ShipLamps.Lumens, 90f)));
            Assert.That(ShipLamps.BounceLux(ShipLamps.EmergencyLumens, 9f), Is.LessThan(ShipLamps.BounceLux(ShipLamps.Lumens, 9f)), "dim on her emergency power");
        }

        /// <summary>A room is as near the eye as the nearest point of its box, floor to deckhead: no way at all from inside it.</summary>
        [Test]
        public void ARoomIsAsNearAsItsBox()
        {
            var room = (new SinkingShip.Core.Rect2(new SinkingShip.Core.Vec2(0.0, 0.0), new SinkingShip.Core.Vec2(30.0, 20.0)), 1.0, 4.0);
            Assert.That(ShipLamps.Away(room, new SinkingShip.Core.Vec3(25.0, 2.6, 18.0)), Is.EqualTo(0.0));
            Assert.That(ShipLamps.Away(room, new SinkingShip.Core.Vec3(33.0, 8.0, 10.0)), Is.EqualTo(5.0).Within(1e-9));
            Assert.That(ShipLamps.Away(room, new SinkingShip.Core.Vec3(-6.0, 2.0, 28.0)), Is.EqualTo(10.0).Within(1e-9));
        }

        /// <summary>A point or a room is before the eye by how far along the way it looks; a room is behind it only if all of its floor is (#273).</summary>
        [Test]
        public void ARoomIsBehindTheEyeOnlyIfAllOfItIs()
        {
            var eye = new SinkingShip.Core.Vec3(10.0, 2.0, 5.0);
            var ahead = new SinkingShip.Core.Vec3(1.0, 0.0, 0.0);
            Assert.That(ShipLamps.Ahead(new SinkingShip.Core.Vec3(25.0, 2.0, 0.0), eye, ahead), Is.EqualTo(15.0).Within(1e-9));
            Assert.That(ShipLamps.Ahead(new SinkingShip.Core.Vec3(2.0, 2.0, 9.0), eye, ahead), Is.EqualTo(-8.0).Within(1e-9));
            var round = (new SinkingShip.Core.Rect2(new SinkingShip.Core.Vec2(0.0, 0.0), new SinkingShip.Core.Vec2(30.0, 20.0)), 1.0, 4.0);
            Assert.That(ShipLamps.Ahead(round, eye, ahead), Is.EqualTo(20.0).Within(1e-9), "the room the eye stands in reaches before it");
            var aft = (new SinkingShip.Core.Rect2(new SinkingShip.Core.Vec2(-20.0, 0.0), new SinkingShip.Core.Vec2(12.0, 10.0)), 1.0, 4.0);
            Assert.That(ShipLamps.Ahead(aft, eye, ahead), Is.EqualTo(-18.0).Within(1e-9), "a room wholly aft of an eye looking forward");
            Assert.That(ShipLamps.Ahead(aft, eye, default), Is.EqualTo(0.0), "no way looked: nothing is behind");
        }

        /// <summary>A lamp further than Reach from the eye, which HDRP would fade to nothing, is off; one within it is on again.</summary>
        [Test]
        public void ALampOutOfReachOfTheEyeIsOff()
        {
            string root = System.IO.Path.GetFullPath(System.IO.Path.Combine(UnityEngine.Application.dataPath, ".."));
            SinkingShip.Core.MatchRules rules = SinkingShip.Core.MatchRules.Load(System.IO.Path.Combine(root, "Data"));
            SinkingShip.Core.MatchSim sim = SinkingShip.Core.MatchSim.Create(new SinkingShip.Core.MatchChoices().WithSeed("1701").Config(rules)!);
            UnityEngine.GameObject holder = new UnityEngine.GameObject("lamps");
            try
            {
                ShipLamps lamps = new ShipLamps(sim.Config.Ship, holder.transform, null!, null!, null);
                lamps.Show(sim.Schedule.PoseAt(1), 1.0);
                UnityEngine.Light[] lights = holder.GetComponentsInChildren<UnityEngine.Light>(true);
                int lit = System.Array.FindAll(lights, light => light.enabled).Length;
                Assert.That(lit, Is.GreaterThan(0), "her lamps burn on her generator");

                lamps.Shade(new SinkingShip.Core.Vec3(1e4, 0.0, 0.0));
                Assert.That(System.Array.FindAll(lights, light => light.enabled), Is.Empty, "none is within reach of an eye far off her");

                UnityEngine.Light first = System.Array.Find(lights, light => light.type == UnityEngine.LightType.Point);
                SinkingShip.Core.Vec3 at = Axes.ToSim(first.transform.localPosition);
                lamps.Shade(at);
                Assert.That(first.enabled, Is.True, "the lamp the eye stands under is on again");
                foreach (UnityEngine.Light light in lights)
                {
                    if (light.type == UnityEngine.LightType.Point && light.enabled)
                    {
                        Assert.That((Axes.ToSim(holder.transform.InverseTransformPoint(light.transform.position)) - at).Length(), Is.LessThan(ShipLamps.Reach + 3.0), "a lamp, or the light its room gives back under it");
                    }
                }

                // Shown again on the next tick, a lamp within reach stays on.
                lamps.Show(sim.Schedule.PoseAt(1), 1.0 + (1.0 / 30.0));
                Assert.That(first.enabled, Is.True);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(holder);
            }
        }

        /// <summary>An electrolier's globes carry a third of its bulbs, lighting its deckhead and walls; the rest are shaded down onto its floor; a cabin's lamp is its one globe.</summary>
        [Test]
        public void AnElectroliersBulbsAreSharedBetweenItsGlobesAndItsShades()
        {
            Assert.That(ShipLamps.Upward(1), Is.EqualTo(1), "a cabin's lamp, all globe");
            for (int bulbs = 2; bulbs <= LampPlaces.MostBulbs; bulbs++)
            {
                int up = ShipLamps.Upward(bulbs);
                Assert.That(up, Is.GreaterThanOrEqualTo(1), bulbs + " bulbs");
                Assert.That(up, Is.LessThanOrEqualTo((bulbs + 1) / 2), bulbs + " bulbs: most shaded down");
                Assert.That(up, Is.GreaterThanOrEqualTo(bulbs / 4), bulbs + " bulbs: its deckhead not left dark");
            }
        }

        /// <summary>The Titanic as her data lays her out.</summary>
        private static SinkingShip.Core.ShipLayout Titanic()
        {
            string root = System.IO.Path.GetFullPath(System.IO.Path.Combine(UnityEngine.Application.dataPath, ".."));
            SinkingShip.Core.ShipLayout? titanic = new SinkingShip.Core.Fleet(System.IO.Path.Combine(root, "Data")).Layout("titanic");
            Assert.That(titanic, Is.Not.Null, "no Titanic");
            return titanic!;
        }

        /// <summary>A pose of no water and no power lost: every lamp of hers on her main power, with no sinking baked.</summary>
        private static SinkingShip.Core.ShipPose Afloat()
        {
            return new SinkingShip.Core.ShipPose(0.0, 0.0, 0.0, SinkingShip.Core.Transform3D.Identity);
        }
    }
}
