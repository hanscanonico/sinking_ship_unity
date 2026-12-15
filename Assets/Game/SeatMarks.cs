using System;
using System.Collections.Generic;
using SinkingShip.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace SinkingShip.Game
{
    /// <summary>
    /// What of the first-person HUD moves with the eye frame by frame (the Godot game's
    /// FirstPersonHud._draw_live): over every brawler in sight within ChevronRange a chevron
    /// in its colour, a ring of its stamina — its warmth in the sea — and its name, smaller
    /// and fading toward the range's end; a wedge at the screen's edge for each shove winding
    /// up beside or behind close enough to land, on its side's edge, or the bottom's as it
    /// comes round behind; and under the crosshair, from the player's own eyes, what a Grab
    /// press would do on deck or that pressing on would climb out in the sea. Sight is the
    /// sim's own answer (Surfaces.LineOfSight), so no mark shows through a wall.
    /// </summary>
    public sealed class SeatMarks
    {
        /// <summary>How far away a brawler still gets its chevron, and how far over its head it floats, in metres.</summary>
        public const double ChevronRange = 15.0;
        public const float ChevronLift = 0.5f;

        /// <summary>A chevron at the range's end is drawn this much of its size, fading out past FadeFrom of the range.</summary>
        public const float FarScale = 0.65f;
        public const float FadeFrom = 0.8f;

        /// <summary>The highest a chevron is drawn, in panel pixels from the top: its name clears the clock.</summary>
        public const float ChevronTop = 90f;

        public const float RingRadius = 13f;
        public const float RingWidth = 3f;

        /// <summary>A wedge's length into the screen and its width along the edge, in panel pixels.</summary>
        public const float WedgeDeep = 90f;
        public const float WedgeWide = 120f;

        private static readonly Color Ink = new Color(0.06f, 0.09f, 0.13f, 0.9f);
        private static readonly Color Stamina = new Color(0.55f, 0.9f, 0.45f);
        private static readonly Color Exhausted = new Color(0.95f, 0.3f, 0.25f);
        private static readonly Color Warm = new Color(1f, 0.77f, 0.48f);
        private static readonly Color Freezing = new Color(0.62f, 0.85f, 1f);

        private readonly VisualElement _marks;
        private readonly Label _prompt;
        private readonly List<Label> _names = new List<Label>();
        private readonly List<Mark> _shown = new List<Mark>();
        private readonly List<Wedge> _wedges = new List<Wedge>();
        private GrabReach? _reach;

        public SeatMarks(VisualElement marks, Label prompt)
        {
            _marks = marks;
            _prompt = prompt;
            _marks.generateVisualContent += Draw;
        }

        /// <summary>The marks of this frame, from the eyes the view is in; none from no seat's.</summary>
        public void Show(MatchLoop loop, MatchView view, MatchSim sim, Camera? camera)
        {
            _shown.Clear();
            _wedges.Clear();
            string prompt = string.Empty;
            Dictionary<string, object> snapshot = loop.Current;
            List<Dictionary<string, object>> seats = (List<Dictionary<string, object>>)snapshot["seats"];
            int eyes = view.EyeSeatShown;
            if (camera != null && eyes >= 0 && eyes < seats.Count && !(bool)seats[eyes]["out"] && _marks.panel != null)
            {
                Dictionary<string, object> me = seats[eyes];
                ShipPose pose = sim.Schedule.PoseAt(loop.Tick());
                double yaw = eyes == loop.LocalSeat && loop.Local != null ? loop.Local.Yaw : (double)me["facing"];
                Chevrons(sim, view, camera, seats, eyes, pose, loop.LocalSeat < 0);
                Wedges(sim.Config.Rules, seats, eyes, yaw);
                if (eyes == loop.LocalSeat)
                {
                    prompt = Prompt(sim, snapshot, me, pose, yaw);
                }
            }

            _prompt.text = prompt;
            _prompt.EnableInClassList("hidden", prompt.Length == 0);
            for (int index = 0; index < _names.Count || index < _shown.Count; index++)
            {
                if (index >= _names.Count)
                {
                    Label made = new Label { pickingMode = PickingMode.Ignore };
                    made.AddToClassList("mark-name");
                    _marks.Add(made);
                    _names.Add(made);
                }

                Label name = _names[index];
                bool used = index < _shown.Count;
                name.EnableInClassList("hidden", !used);
                if (used)
                {
                    Mark mark = _shown[index];
                    name.text = mark.Name;
                    name.style.left = mark.At.x - 100f;
                    name.style.top = mark.At.y - (RingRadius * mark.Shrink) - 30f;
                    name.style.color = new Color(mark.Colour.r, mark.Colour.g, mark.Colour.b, mark.Alpha);
                    name.style.fontSize = 18f * mark.Shrink;
                }
            }

            _marks.MarkDirtyRepaint();
        }

        /// <summary>A chevron, a ring and a name over every other brawler in sight within range, nearest last so it draws over.</summary>
        private void Chevrons(
            MatchSim sim, MatchView view, Camera camera, List<Dictionary<string, object>> seats, int eyes, ShipPose pose, bool watched)
        {
            BrawlRules rules = sim.Config.Rules;
            Dictionary<string, object> me = seats[eyes];
            Vec3 mine = (Vec3)me["pos"];
            Vec3 eye = new Vec3(0.0, MatchView.EyeHeight, 0.0);
            bool whole = PoseParts.Whole(pose);
            foreach (Dictionary<string, object> entry in seats)
            {
                int seat = (int)entry["seat"];
                if (seat == eyes || (bool)entry["out"])
                {
                    continue;
                }

                Vec3 theirs = (Vec3)entry["pos"];
                double distance = mine.DistanceTo(theirs);
                if (distance > ChevronRange || (whole && !sim.Surfaces.LineOfSight(mine + eye, theirs + eye, pose)))
                {
                    continue;
                }

                Vector3 over = Axes.Point(pose.OfPiece((int)entry["piece"]).Transform * (theirs + new Vec3(0.0, rules.BodyHeight, 0.0)))
                    + (Vector3.up * ChevronLift);
                if (camera.WorldToViewportPoint(over).z <= 0f)
                {
                    continue;
                }

                Vector2 at = RuntimePanelUtils.CameraTransformWorldToPanel(_marks.panel, over, camera);
                Rect screen = _marks.layout;
                if (at.x < -40f || at.x > screen.width + 40f || at.y > screen.height)
                {
                    continue;
                }

                float far = (float)(distance / ChevronRange);
                bool swimming = (PlayerState.PlayerBody)(int)entry["state"] == PlayerState.PlayerBody.Swimming;
                double share = swimming
                    ? (double)entry["cold"] / rules.ColdMeter
                    : (double)entry["stamina"] / rules.StaminaMax;
                Color fill = swimming
                    ? (share < MatchHud.ColdLow ? Freezing : Warm)
                    : ((bool)entry["exhausted"] ? Exhausted : Stamina);
                _shown.Add(new Mark
                {
                    At = new Vector2(at.x, Mathf.Max(ChevronTop, at.y)),
                    Shrink = Mathf.Lerp(1f, FarScale, far),
                    Alpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(FadeFrom, 1f, far)),
                    Colour = FigureLook.Colours[((seat % FigureLook.Colours.Length) + FigureLook.Colours.Length) % FigureLook.Colours.Length],
                    Share = (float)Math.Max(0.0, Math.Min(1.0, share)),
                    Fill = fill,
                    Name = ResultsText.SeatName(seat, watched),
                    Distance = distance,
                });
            }

            _shown.Sort((a, b) => b.Distance.CompareTo(a.Distance));
        }

        /// <summary>
        /// A wedge for each shove winding up, charging or thrown outside the view and close
        /// enough to land before its active window ends: its reach and a walk through windup
        /// and active, on the same level.
        /// </summary>
        private void Wedges(BrawlRules rules, List<Dictionary<string, object>> seats, int eyes, double yaw)
        {
            double reach = rules.ShoveReach + (rules.WalkSpeed * (rules.ShoveWindup + rules.ShoveActive));
            double halfView = GameSettings.Current.fovDeg * 0.5 * Math.PI / 180.0;
            Vec3 mine = (Vec3)seats[eyes]["pos"];
            foreach (Dictionary<string, object> entry in seats)
            {
                int seat = (int)entry["seat"];
                PlayerState.PlayerAction action = (PlayerState.PlayerAction)(int)entry["action"];
                if (seat == eyes || (bool)entry["out"] || action == PlayerState.PlayerAction.Idle || action == PlayerState.PlayerAction.Recovery)
                {
                    continue;
                }

                Vec3 theirs = (Vec3)entry["pos"];
                double dx = theirs.X - mine.X;
                double dz = theirs.Z - mine.Z;
                if (Math.Sqrt((dx * dx) + (dz * dz)) - (rules.BodyRadius * 2.0) > reach || Math.Abs(theirs.Y - mine.Y) >= rules.BodyHeight)
                {
                    continue;
                }

                double bearing = SimMath.AngleDifference(yaw, Math.Atan2(dz, dx));
                if (Math.Abs(bearing) <= halfView)
                {
                    continue;
                }

                _wedges.Add(new Wedge
                {
                    Bearing = (float)bearing,
                    Colour = FigureLook.Colours[((seat % FigureLook.Colours.Length) + FigureLook.Colours.Length) % FigureLook.Colours.Length],
                });
            }
        }

        /// <summary>
        /// What a Grab press would do on deck — let go of a hold, catch one, scramble with it held
        /// (Hands), else what GrabReach says — or that pressing on would climb out in the sea.
        /// </summary>
        private string Prompt(MatchSim sim, Dictionary<string, object> snapshot, Dictionary<string, object> me, ShipPose pose, double yaw)
        {
            MatchConfig config = sim.Config;
            if (!PoseParts.Whole(pose) || (int)me["piece"] != 0 || (int)me["stagger"] > 0)
            {
                return string.Empty;
            }

            if ((PlayerState.PlayerBody)(int)me["state"] == PlayerState.PlayerBody.Swimming)
            {
                if ((int)me["climb"] > 0)
                {
                    return string.Empty;
                }

                double climbReach = SeatRules.InSnapshot(snapshot, (int)me["seat"], config.Ship, config.Rules, config.BonusRules).ClimbReach;
                Vec2 toward = new Vec2(Math.Cos(yaw), Math.Sin(yaw));
                return sim.Surfaces.ClimbOut((Vec3)me["pos"], toward, pose, config.Rules, climbReach) != null ? HudText.Climb() : string.Empty;
            }

            string hands = Hands(sim, snapshot, me, pose);
            if (hands.Length != 0)
            {
                return hands;
            }

            _reach ??= new GrabReach(config.Ship, config.Rules, config.BonusRules);
            return HudText.Grab(_reach.WouldPress(snapshot, (int)me["seat"], sim.Surfaces), snapshot, config.Ship, config.BonusRules);
        }

        /// <summary>
        /// What the local seat's hands do on her decks (the Rust game's ADR 0106), as the sim has
        /// it: let go of the hold it hangs by; catch one in reach, falling or sliding; scramble on a
        /// face past its stand limit and within the brace's hold, both as wet as its floor. Empty
        /// for none of them, and where the rules play none.
        /// </summary>
        private static string Hands(MatchSim sim, Dictionary<string, object> snapshot, Dictionary<string, object> me, ShipPose pose)
        {
            MatchConfig config = sim.Config;
            BrawlRules rules = config.Rules;
            if (!rules.ScrambleAndHang || MatchState.UpOf(snapshot, me) != (int)Faces.Up.Deck)
            {
                return string.Empty;
            }

            if ((int)me["hang"] != 0)
            {
                return HudText.LetGoHold();
            }

            if ((bool)me["exhausted"])
            {
                return string.Empty;
            }

            SeatRules mine = SeatRules.InSnapshot(snapshot, (int)me["seat"], config.Ship, rules, config.BonusRules);
            Vec3 pos = (Vec3)me["pos"];
            Vec3 vel = (Vec3)me["vel"];
            PlayerState.PlayerBody body = (PlayerState.PlayerBody)(int)me["state"];
            int surface = (int)me["surface"];
            Surfaces surfaces = sim.Surfaces;
            double depth = surface != Surfaces.None && surfaces.Wet(pos, pose) ? pose.WaterHeight(pos) - surfaces.HeightAt(surface, pos) : 0.0;
            double slope = pose.SlopeDeg();
            bool band = body == PlayerState.PlayerBody.Grounded
                && slope > rules.WetAngle(mine.StandLimitDeg, depth)
                && slope <= rules.WetAngle(rules.BraceHoldsTo, depth);
            bool aloft = body == PlayerState.PlayerBody.Airborne && !((bool)me["jumped"] && vel.Y > 0.0);
            bool sliding = band && new Vec2(vel.X, vel.Z).Length() >= rules.HangSlide;
            if ((aloft || sliding) && HangHolds.Find(surfaces, rules, pos, rules.HeightAt(surfaces, pos), aloft) != 0)
            {
                return HudText.CatchHold();
            }

            return band ? HudText.Scramble() : string.Empty;
        }

        private void Draw(MeshGenerationContext context)
        {
            Painter2D paint = context.painter2D;
            Rect screen = _marks.contentRect;
            foreach (Wedge wedge in _wedges)
            {
                DrawWedge(paint, screen, wedge);
            }

            foreach (Mark mark in _shown)
            {
                float radius = RingRadius * mark.Shrink;
                paint.lineWidth = RingWidth;
                paint.strokeColor = new Color(Ink.r, Ink.g, Ink.b, Ink.a * mark.Alpha);
                paint.BeginPath();
                paint.Arc(mark.At, radius, Angle.Degrees(0f), Angle.Degrees(360f));
                paint.Stroke();
                if (mark.Share > 0f)
                {
                    paint.strokeColor = new Color(mark.Fill.r, mark.Fill.g, mark.Fill.b, mark.Alpha);
                    paint.BeginPath();
                    paint.Arc(mark.At, radius, Angle.Degrees(-90f), Angle.Degrees(-90f + (360f * mark.Share)));
                    paint.Stroke();
                }

                paint.fillColor = new Color(mark.Colour.r, mark.Colour.g, mark.Colour.b, mark.Alpha);
                paint.strokeColor = new Color(Ink.r, Ink.g, Ink.b, Ink.a * mark.Alpha);
                paint.lineWidth = 1.5f;
                paint.BeginPath();
                paint.MoveTo(mark.At + (new Vector2(-9f, -6f) * mark.Shrink));
                paint.LineTo(mark.At + (new Vector2(9f, -6f) * mark.Shrink));
                paint.LineTo(mark.At + (new Vector2(0f, 5f) * mark.Shrink));
                paint.ClosePath();
                paint.Fill();
                paint.Stroke();
            }
        }

        /// <summary>A wedge in a seat's colour on the edge its shove comes from — a side while it is beside, the bottom as it comes round behind — its point toward it.</summary>
        private static void DrawWedge(Painter2D paint, Rect screen, Wedge wedge)
        {
            float side = Mathf.Abs(wedge.Bearing);
            Vector2 root;
            Vector2 outward;
            if (side < Mathf.PI * 0.75f)
            {
                // Beside: on the right edge for a shove to starboard of the look, the left for one to port.
                bool right = wedge.Bearing > 0f;
                float along = Mathf.InverseLerp(Mathf.PI * 0.25f, Mathf.PI * 0.75f, side);
                root = new Vector2(right ? screen.xMax : screen.xMin, Mathf.Lerp(screen.center.y, screen.yMax - (WedgeWide * 0.5f), along));
                outward = right ? Vector2.right : Vector2.left;
            }
            else
            {
                // Behind: along the bottom, toward the side it stands on.
                float behind = Mathf.InverseLerp(Mathf.PI * 0.75f, Mathf.PI, side);
                float x = screen.center.x + (Mathf.Sign(wedge.Bearing) * (1f - behind) * screen.width * 0.3f);
                root = new Vector2(x, screen.yMax);
                outward = new Vector2(0f, 1f);
            }

            Vector2 inward = -outward;
            Vector2 across = new Vector2(-outward.y, outward.x);
            paint.fillColor = new Color(wedge.Colour.r, wedge.Colour.g, wedge.Colour.b, 0.55f);
            paint.BeginPath();
            paint.MoveTo(root + (across * WedgeWide * 0.5f));
            paint.LineTo(root - (across * WedgeWide * 0.5f));
            paint.LineTo(root + (inward * WedgeDeep));
            paint.ClosePath();
            paint.Fill();
            paint.strokeColor = new Color(wedge.Colour.r, wedge.Colour.g, wedge.Colour.b, 1f);
            paint.lineWidth = 4f;
            paint.BeginPath();
            paint.MoveTo(root + (across * WedgeWide * 0.5f));
            paint.LineTo(root - (across * WedgeWide * 0.5f));
            paint.Stroke();
        }

        private struct Mark
        {
            public Vector2 At;
            public float Shrink;
            public float Alpha;
            public Color Colour;
            public float Share;
            public Color Fill;
            public string Name;
            public double Distance;
        }

        private struct Wedge
        {
            public float Bearing;
            public Color Colour;
        }
    }
}
