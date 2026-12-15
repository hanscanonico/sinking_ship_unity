using System.Collections.Generic;
using SinkingShip.Core;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// The poses of a seat's own arms, framed for its eye (the Godot game's
    /// FirstPersonArms.POSES), and the move each stands for, read off the seat's snapshot entry
    /// (D5) — what it does on its feet, never the crawl others see it make. Every hand stays
    /// clear of the crosshair and the prompt under it, and of the readouts at the bottom left;
    /// a pose's elbows hang straight down from shoulders under the eye, so its sleeves rise
    /// steeply from the bottom edge rather than slanting in across the readouts.
    ///
    /// A point is in metres from the eye, x to the right of the view, y up it, z ahead, for a
    /// person of the sim's height; FirstPersonArms draws it squashed toward the eye (Squash).
    /// </summary>
    public static class ArmPoses
    {
        /// <summary>
        /// The share of its size the arms are drawn at, about the eye: a picture the same as at
        /// full size, but no part of them further from the eye than a body's radius, so no wall
        /// a body stands against comes between the eye and its hands.
        /// </summary>
        public const float Squash = 0.55f;

        /// <summary>How far under the sea's face a swimmer's hands reach forward, in metres: deep enough for the water over them to show.</summary>
        public const float UnderFace = 0.22f;

        /// <summary>The most the arms are ever drawn at, a share of their size.</summary>
        public const float Largest = 5f;

        /// <summary>
        /// The share of their size the arms are drawn at in a move, inside her or out, with the
        /// eye so high over the sea's face: Squash, but a stroke in the open sea as large as
        /// brings its hands reaching forward under the face. Drawn about the eye the
        /// picture is the same at any size; only its depth changes — and nothing stands within
        /// reach of a swimmer there, while at Squash the hands would lie on top of the sea.
        /// </summary>
        public static float SizeOf(ArmMove move, bool inside, float overSea)
        {
            if (move != ArmMove.Swim || inside || overSea <= 0f)
            {
                return Squash;
            }

            return Mathf.Clamp((overSea + UnderFace) / -StrokeOut.LeftHand.y, Squash, Largest);
        }

        /// <summary>Where the middle of the shoulders is held: under the eye and a little ahead of it, out of view.</summary>
        public static readonly Vector3 Shoulders = new Vector3(0f, -0.26f, 0.05f);

        /// <summary>How far either shoulder is from their middle, and an arm's two bones, as most people of 1912 have them: what the clear zones are tried with.</summary>
        public const float ShoulderHalf = 0.19f;
        public const float UpperArm = 0.29f;
        public const float Forearm = 0.26f;

        /// <summary>The way the left elbow hangs from its shoulder: straight down, a little out; the right's is its mirror.</summary>
        public static readonly Vector3 LeftElbow = new Vector3(-0.08f, -1f, -0.05f);

        /// <summary>Seconds a breaststroke takes, and a tread.</summary>
        public const float StrokeSeconds = 1.3f;
        public const float TreadSeconds = 2.2f;

        /// <summary>
        /// How far a hand pumps fore and aft with a stride at a run's pace, metres as the pose
        /// has them, and the speed that is: a body's walk, which is a jog.
        /// </summary>
        public const float SwingAtRun = 0.07f;
        public const float RunPace = 5f;

        /// <summary>Metres a whole stride covers at a run's pace, a step of each foot.</summary>
        public const float StrideLength = 3.4f;

        /// <summary>
        /// How the arms ride a run, metres from the eye and degrees: dipping at each footfall,
        /// swaying toward the foot that lands, and rolled a little with it.
        /// </summary>
        public const float BobAtRun = 0.012f;
        public const float SwayAtRun = 0.007f;
        public const float RollAtRun = 1.6f;

        /// <summary>How far the arms rise and fall with a breath standing still, metres, and the seconds a breath takes.</summary>
        public const float Breath = 0.0035f;
        public const float BreathSeconds = 4.2f;

        /// <summary>Seconds the arms take to catch up with the eye that turns, and the most degrees they trail it by.</summary>
        public const float LookLag = 0.07f;
        public const float MostLag = 5f;

        /// <summary>Seconds the arms take to fall into a new pace, starting or stopping.</summary>
        public const float PaceEase = 0.18f;

        /// <summary>
        /// What the arms never cover, in pixels of the HUD's canvas — 1080 high, as wide as the
        /// window has it, which scales with the window as the arms do —: a box about the
        /// crosshair and the prompt under it, its half size; and the readouts at the bottom
        /// left, from the room's name down to the meters, as a box off the canvas' bottom-left
        /// corner (x right of its left edge, y up from its bottom one, negative).
        /// </summary>
        public const float CanvasHeight = 1080f;

        public static readonly Vector2 CrosshairClear = new Vector2(160f, 110f);
        public static readonly Rect ReadoutsClear = new Rect(16f, -232f, 290f, 216f);

        private static readonly ArmPose Rest = ArmPose.Mirrored(
            new Vector3(-0.16f, -0.21f, 0.40f), new Vector3(0.3f, 0.8f, 0.8f), new Vector3(0.8f, -0.5f, -0.2f), 0.8f, 0f);

        private static readonly ArmPose Spreading = ArmPose.Mirrored(
            new Vector3(-0.15f, 0.01f, 0.42f), new Vector3(-0.3f, 1f, 0.5f), new Vector3(0f, -0.4f, 1f), 0f, 1f);

        private static readonly ArmPose Drawn = ArmPose.Mirrored(
            new Vector3(-0.12f, -0.08f, 0.28f), new Vector3(0.2f, 1f, -0.15f), new Vector3(0.8f, 0f, 1f), 1f, 0f);

        private static readonly ArmPose Charged = ArmPose.Mirrored(
            new Vector3(-0.11f, -0.10f, 0.25f), new Vector3(0.3f, 1f, -0.4f), new Vector3(0.8f, 0f, 1f), 1f, 0f);

        private static readonly ArmPose Thrust = ArmPose.Mirrored(
            new Vector3(-0.15f, -0.14f, 0.49f), new Vector3(0.05f, 1f, 0.15f), new Vector3(0f, 0f, 1f), 0f, 0.15f);

        private static readonly ArmPose Guard = ArmPose.Mirrored(
            new Vector3(-0.12f, -0.05f, 0.30f), new Vector3(0f, 1f, -0.15f), new Vector3(0.8f, 0f, 1f), 1f, 0f);

        private static readonly ArmPose Knocked = new ArmPose(
            new Vector3(-0.36f, -0.50f, 0.02f),
            new Vector3(0.30f, -0.12f, 0.36f),
            new Vector3(-0.6f, -0.2f, -0.3f),
            new Vector3(1f, 0.6f, 0.4f),
            new Vector3(1f, 0f, 0f),
            new Vector3(-0.3f, -1f, 0f),
            1f,
            1f,
            0f);

        private static readonly ArmPose StrokeOut = ArmPose.Mirrored(
            new Vector3(-0.07f, -0.19f, 0.49f), new Vector3(0f, 0.1f, 1f), new Vector3(0.4f, -1f, 0f), 0f, 0f);

        private static readonly ArmPose StrokeApart = ArmPose.Mirrored(
            new Vector3(-0.21f, -0.27f, 0.40f), new Vector3(-0.2f, 0f, 1f), new Vector3(-0.6f, -1f, 0f), 0f, 0.2f);

        private static readonly ArmPose Hauling = new ArmPose(
            new Vector3(-0.13f, -0.20f, 0.33f),
            new Vector3(0.16f, 0.06f, 0.39f),
            new Vector3(0f, 1f, 0.4f),
            new Vector3(0f, 1f, 0.2f),
            new Vector3(0.2f, 0f, 1f),
            new Vector3(-0.2f, 0f, 1f),
            1f,
            1f,
            0f);

        /// <summary>Every move, for what tries them all.</summary>
        public static readonly ArmMove[] Moves = (ArmMove[])System.Enum.GetValues(typeof(ArmMove));

        /// <summary>
        /// The move of a seat's arms for its snapshot entry: hanging by a railing or a deck edge,
        /// or pulling itself up it, a climb, a hand up on the hold (the Rust game's ADR 0106); in
        /// the air spread, in the sea a stroke or, hauled out of it, a climb; knocked aside in a
        /// stagger whatever its hands were doing; a wind-up, a charge or a shove by its action; a
        /// guard while it braces; a climb again scrambling up a face too steep to stand on.
        /// </summary>
        public static ArmMove Of(Dictionary<string, object> entry)
        {
            if ((int)entry["hang"] != 0)
            {
                return ArmMove.Climb;
            }

            PlayerState.PlayerBody body = (PlayerState.PlayerBody)(int)entry["state"];
            if (body == PlayerState.PlayerBody.Airborne)
            {
                return ArmMove.Spread;
            }

            if (body == PlayerState.PlayerBody.Swimming)
            {
                return (int)entry["climb"] > 0 ? ArmMove.Climb : ArmMove.Swim;
            }

            if ((int)entry["stagger"] > 0)
            {
                return ArmMove.Stagger;
            }

            switch ((PlayerState.PlayerAction)(int)entry["action"])
            {
                case PlayerState.PlayerAction.Windup:
                    return ArmMove.Windup;
                case PlayerState.PlayerAction.Charge:
                    return ArmMove.Charge;
                case PlayerState.PlayerAction.Active:
                    return ArmMove.Shove;
            }

            if ((bool)entry["bracing"])
            {
                return ArmMove.Brace;
            }

            return (bool)entry["scrambling"] ? ArmMove.Climb : ArmMove.AtRest;
        }

        /// <summary>The pose of a move; a stroke's at a share of the way round it (0 the hands out together, a half apart).</summary>
        public static ArmPose Pose(ArmMove move, float stroke = 0f)
        {
            switch (move)
            {
                case ArmMove.Spread:
                    return Spreading;
                case ArmMove.Windup:
                    return Drawn;
                case ArmMove.Charge:
                    return Charged;
                case ArmMove.Shove:
                    return Thrust;
                case ArmMove.Brace:
                    return Guard;
                case ArmMove.Stagger:
                    return Knocked;
                case ArmMove.Swim:
                    return ArmPose.Lerp(StrokeOut, StrokeApart, 0.5f - (0.5f * Mathf.Cos(stroke * 2f * Mathf.PI)));
                case ArmMove.Climb:
                    return Hauling;
                default:
                    return Rest;
            }
        }

        /// <summary>
        /// Seconds a move's pose takes to come in over the one before, as the body's do
        /// (FigureMoves.Blend): a shove snaps out so its telegraph lands on its tick, a
        /// stagger's recoil comes the moment the shove lands.
        /// </summary>
        public static float Blend(ArmMove move)
        {
            switch (move)
            {
                case ArmMove.Shove:
                case ArmMove.Stagger:
                    return 0.04f;
                case ArmMove.Windup:
                case ArmMove.Charge:
                case ArmMove.Spread:
                    return 0.07f;
                case ArmMove.Brace:
                    return 0.09f;
                default:
                    return 0.15f;
            }
        }

        /// <summary>How much of a run's pace a speed across the deck is, 0 to 1.</summary>
        public static float Pace(float speed)
        {
            return Mathf.Clamp01(speed / RunPace);
        }

        /// <summary>
        /// A pose with its hands pumping at a share of the way through a stride, at a share of a
        /// run's pace: the left forward as the right goes back, each hand rising and coming in
        /// toward the middle as it comes forward, as a runner's fists do. A hand goes back half as
        /// far as it comes forward, and straight back: further it would sink out of view, and
        /// through the readouts on its way.
        /// </summary>
        public static ArmPose Swung(ArmPose pose, float stride, float pace)
        {
            float swing = Mathf.Cos(stride * 2f * Mathf.PI);
            return pose.Swung(Pumped(swing * pace), ArmPose.Mirror(Pumped(-swing * pace)));
        }

        /// <summary>Where a left hand pumps to, a share of its whole reach forward (1) or back (-1); a right hand is its mirror.</summary>
        private static Vector3 Pumped(float share)
        {
            float reach = SwingAtRun * (share > 0f ? share : 0.5f * share);
            return new Vector3(0.3f * Mathf.Max(reach, 0f), 0.45f * reach, reach);
        }

        /// <summary>
        /// Where the arms ride from their place about the eye at a share of the way through a
        /// stride, at a share of a run's pace, so many seconds into their breathing: dipped at
        /// each footfall — twice a stride —, swayed toward the foot down and rolled with it; and
        /// standing still, rising and falling with a breath. The roll is in degrees.
        /// </summary>
        public static (Vector3 Offset, float Roll) Ride(float stride, float pace, float breathing)
        {
            float turn = stride * 2f * Mathf.PI;
            float dip = 0.5f - (0.5f * Mathf.Cos(2f * turn));
            float breath = Breath * (1f - pace) * Mathf.Sin(breathing * 2f * Mathf.PI / BreathSeconds);
            Vector3 offset = new Vector3(SwayAtRun * pace * Mathf.Sin(turn), (-BobAtRun * pace * dip) + breath, 0f);
            return (offset, RollAtRun * pace * Mathf.Sin(turn));
        }

        /// <summary>Whether the arms walk in a move: on the deck, not in the air, the sea or a climb.</summary>
        public static bool Walks(ArmMove move)
        {
            return move != ArmMove.Spread && move != ArmMove.Swim && move != ArmMove.Climb;
        }

        /// <summary>A shoulder: the left's or the right's, for a person of the sim's height.</summary>
        public static Vector3 Shoulder(bool left)
        {
            return Shoulders + new Vector3(left ? -ShoulderHalf : ShoulderHalf, 0f, 0f);
        }

        /// <summary>
        /// Where an elbow comes, of an arm of two bones reaching from a shoulder to a wrist and
        /// bending toward a way: the wrist pulled in to its reach if it is further.
        /// </summary>
        public static Vector3 Elbow(Vector3 shoulder, Vector3 wrist, Vector3 bend, float upper, float fore)
        {
            Vector3 toward = wrist - shoulder;
            float reach = Mathf.Clamp(toward.magnitude, Mathf.Abs(upper - fore) + 1e-4f, upper + fore - 1e-4f);
            Vector3 along = toward.normalized;
            Vector3 aside = Vector3.ProjectOnPlane(bend, along).normalized;
            float cos = ((upper * upper) + (reach * reach) - (fore * fore)) / (2f * upper * reach);
            float sin = Mathf.Sqrt(Mathf.Max(0f, 1f - (cos * cos)));
            return shoulder + (along * (upper * cos)) + (aside * (upper * sin));
        }

        /// <summary>
        /// Where a point ahead of the eye is drawn on the HUD's canvas, in its pixels from its
        /// top-left corner, through a horizontal field of view and a window's width over its
        /// height; null for a point not ahead of the eye.
        /// </summary>
        public static Vector2? OnCanvas(Vector3 point, float horizontalFovDeg, float aspect)
        {
            if (point.z <= 1e-3f)
            {
                return null;
            }

            float across = Mathf.Tan(horizontalFovDeg * 0.5f * Mathf.Deg2Rad);
            float up = across / aspect;
            float width = CanvasHeight * aspect;
            return new Vector2(
                width * 0.5f * (1f + (point.x / point.z / across)),
                CanvasHeight * 0.5f * (1f - (point.y / point.z / up)));
        }

        /// <summary>Whether a spot of the canvas, as wide about as given, is clear of the crosshair's box and the readouts'.</summary>
        public static bool Clear(Vector2 spot, float aspect, float about)
        {
            Vector2 middle = new Vector2(CanvasHeight * aspect * 0.5f, CanvasHeight * 0.5f);
            bool crosshair = Mathf.Abs(spot.x - middle.x) < CrosshairClear.x + about
                && Mathf.Abs(spot.y - middle.y) < CrosshairClear.y + about;
            Rect readouts = new Rect(ReadoutsClear.x, CanvasHeight + ReadoutsClear.y, ReadoutsClear.width, ReadoutsClear.height);
            bool readout = spot.x > readouts.xMin - about && spot.x < readouts.xMax + about
                && spot.y > readouts.yMin - about && spot.y < readouts.yMax + about;
            return !crosshair && !readout;
        }
    }
}
