using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace SinkingShip.Game
{
    /// <summary>
    /// `make capture`: with --capture=FOLDER on the command line, the running game shoots
    /// itself at a few moments of the match and quits. Each shot stands the eyes where a seat
    /// spawns — a place her data says a body can stand —, steps the match straight to its
    /// moment, holds it there while the exposure and the sea settle, and writes NAME.png; and
    /// captures.txt says what the sim has at each shot — her trim, list and sinking, the water
    /// in each cell, where the eye is — to hold the picture to. The early shots are before her
    /// hit, two of them the observer's, from off her; then the match is played for a while as
    /// a player has it, out of a seat's eyes, and its frames timed (every one's time is in frames.txt); the later shots are at
    /// --late seconds of match time. Without --capture it does nothing.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class CaptureRun : MonoBehaviour
    {
        /// <summary>
        /// Seconds a shot is held before it is taken, for indoors' look to come in and the sea to
        /// settle (the exposure meters each frame: MeterEachFrame); frames the match is played before its frames are
        /// timed; and frames after a shot, for the file to be written.
        /// </summary>
        public const float SettleSeconds = 6f;

        public const int SettleFrames = 120;
        public const int WriteFrames = 5;

        /// <summary>
        /// Frames let go by after every lamp's kept shadow is asked to be drawn again, before a
        /// shot is taken (MatchView.RecacheLamps): HDRP draws a kept shadow in the frame after it
        /// is asked, and a few more let the picture's own history (TAA) forget the look before.
        /// </summary>
        public const int ShadowFrames = 12;

        /// <summary>Ticks stepped a frame on the way to a shot's moment.</summary>
        public const int TicksPerFrame = 90;

        public const double EarlySeconds = 2.0;
        public const double LateSeconds = 150.0;

        /// <summary>The shot taken with water on the lens (LensDrops), and how long after surfacing it is held.</summary>
        public const string WetLensShot = "110_";
        public const float WetLensSeconds = 0.5f;

        /// <summary>The shot out of a seat's own eyes, the match playing, and how many frames of it are timed.</summary>
        public const string SeatShot = "09_out_of_a_seat";
        public const int TimedFrames = 600;

        /// <summary>
        /// The shot of the results, asked for alone (--shots=1400): the match skipped to its end
        /// as the out plate's Skip to result skips it, then the results plate shown over it — what
        /// struck her and her fate among them (the Rust game's ADR 0146).
        /// </summary>
        public const string ResultsShot = "1400_the_results";

        /// <summary>The shot after which the people's copies in the sea's excluder are timed, every one on against none, paired (ExcluderCost).</summary>
        public const string ExcluderShot = "1064_";

        /// <summary>The women of shots 1067 and 1068: a fuller one walking, the woman and a slender one running, the woman crawling.</summary>
        private static readonly SeatFigures.Staged[] Women =
        {
            new SeatFigures.Staged(new Vec3(-10.4, 0.0, 1.2), 0.0, FigureMove.Walk, 0.22f, 8),
            new SeatFigures.Staged(new Vec3(-8.9, 0.0, 1.9), 0.0, FigureMove.Run, 0.30f, 1),
            new SeatFigures.Staged(new Vec3(-7.4, 0.0, 2.6), 0.0, FigureMove.Run, 0.78f, 4),
            new SeatFigures.Staged(new Vec3(-11.6, 0.0, 2.5), 0.0, FigureMove.Crawl, 0.4f, 17),
        };

        /// <summary>
        /// The seconds of the match each frame of the timed stretch plays, whatever the frame's own
        /// time: a frame at 60 a second. The stretch — settled, timed, settled again — is so many
        /// seconds of the match long (PlayedSeconds) on every machine, and is played up to the late
        /// time (LateSeconds) so it ends on it; a shot set inside it would be taken at its end, so
        /// none is (CaptureOrderTests). It was played in real time from the first shot marked late,
        /// however early that shot's own time, and its 600 frames carried the match past every shot
        /// set in the next 11 s at 18 ms a frame, 36 s at 60 ms: the strike's, set at 0:16 to 0:26,
        /// were taken at 0:35 on one run and 2:15 on another (#221).
        /// </summary>
        public const double PlayedFrameSeconds = 1.0 / 60.0;

        /// <summary>The seconds of the match the timed stretch plays.</summary>
        public const double PlayedSeconds = ((2 * SettleFrames) + TimedFrames) * PlayedFrameSeconds;

        /// <summary>
        /// The shots from the ghost (GhostWalk): it is stood at the shot's place, walked
        /// GhostTicks along the shot's yaw by the sim's Movement as the ghost's keys would walk
        /// it, and the picture drawn from its own eyes (MatchView), as a seat out sees it.
        /// </summary>
        public const string GhostShot = "103_the_ghost_on_her_deck";
        public const int GhostTicks = 45;

        /// <summary>A frame longer than this is counted as slow, and looked into: was it the sim's step?</summary>
        public const float SlowMs = 20f;

        /// <summary>How far ahead of a seat its line of sight is tried, in metres, nearest first.</summary>
        private static readonly double[] Reaches = { 2.0, 4.0, 7.0, 11.0, 16.0, 24.0, 40.0 };

        [SerializeField]
        private MatchLoop loop = null!;

        [SerializeField]
        private MatchView view = null!;

        private readonly struct Shot
        {
            public readonly string Name;
            public readonly bool Late;
            public readonly Vec3 Feet;
            public readonly int Spawn;
            public readonly double YawDeg;
            public readonly double PitchDeg;
            public readonly bool Aboard;

            /// <summary>The seconds of match time it is taken at, or 0 for the early shots' or the late ones' own.</summary>
            public readonly double Seconds;

            /// <summary>People stood for the picture (SeatFigures.Staged), or null; a swimmer's feet are put under the sea where it is.</summary>
            public readonly SeatFigures.Staged[]? People;

            /// <summary>The same shot from another station, looking another way, with its people stood elsewhere (CaptureStations).</summary>
            public Shot Moved(Vec3 feet, double yawDeg, double pitchDeg, SeatFigures.Staged[]? people, bool aboard)
            {
                return new Shot(this, feet, yawDeg, pitchDeg, people, aboard);
            }

            private Shot(Shot shot, Vec3 feet, double yawDeg, double pitchDeg, SeatFigures.Staged[]? people, bool aboard)
            {
                Name = shot.Name;
                Late = shot.Late;
                Feet = feet;
                Spawn = shot.Spawn;
                YawDeg = yawDeg;
                PitchDeg = pitchDeg;
                Aboard = aboard;
                Seconds = shot.Seconds;
                People = people;
            }

            /// <summary>
            /// A shot of people stood at places of hers, from feet at a point of ship space — or,
            /// not aboard, of the world off her —, at a time of its own if seconds is given.
            /// </summary>
            public Shot(string name, bool late, Vec3 feet, double yawDeg, double pitchDeg, SeatFigures.Staged[] people, double seconds = 0.0, bool aboard = true)
            {
                Seconds = seconds;
                Name = name;
                Late = late;
                Feet = feet;
                Spawn = -1;
                YawDeg = yawDeg;
                PitchDeg = pitchDeg;
                Aboard = aboard;
                People = people;
            }

            /// <summary>A shot from where a seat spawns.</summary>
            public Shot(string name, bool late, int spawn, double yawDeg, double pitchDeg)
            {
                Name = name;
                Late = late;
                Feet = Vec3.Zero;
                Spawn = spawn;
                YawDeg = yawDeg;
                PitchDeg = pitchDeg;
                Aboard = true;
                Seconds = 0.0;
                People = null;
            }

            /// <summary>A shot from feet at a point of ship space: a place aboard her no seat spawns at.</summary>
            public Shot(string name, bool late, Vec3 feet, double yawDeg, double pitchDeg, double seconds = 0.0)
            {
                Seconds = seconds;
                Name = name;
                Late = late;
                Feet = feet;
                Spawn = -1;
                YawDeg = yawDeg;
                PitchDeg = pitchDeg;
                Aboard = true;
                People = null;
            }

            /// <summary>
            /// A shot from feet at a point of the world off her, looking a way of its own, at a
            /// time of its own: where a piece of her stands once she has parted.
            /// </summary>
            public Shot(string name, Vec3 feet, double yawDeg, double pitchDeg, double seconds)
            {
                Name = name;
                Late = true;
                Feet = feet;
                Spawn = -1;
                YawDeg = yawDeg;
                PitchDeg = pitchDeg;
                Aboard = false;
                Seconds = seconds;
                People = null;
            }

            /// <summary>
            /// A shot from feet at a point of the world off her — x toward her bow, y over the
            /// sea, z to starboard —, looking at her middle: the observer's.
            /// </summary>
            public Shot(string name, bool late, Vec3 feet, double pitchDeg)
            {
                Name = name;
                Late = late;
                Feet = feet;
                Spawn = -1;
                YawDeg = SimMath.RadToDeg(System.Math.Atan2(-feet.Z, -feet.X));
                PitchDeg = pitchDeg;
                Aboard = false;
                Seconds = 0.0;
                People = null;
            }
        }

        /// <summary>
        /// The sweep, by the steamer's spawns — 7 her main deck forward to starboard, 5 her poop,
        /// 0 her forward hold, 1 her engine room, 3 her saloon — and by places of hers: a yard
        /// of planks at a rail, a cabin, her deckhouse from aft, her plating at the waterline.
        /// A yaw is from her bow toward starboard.
        /// </summary>
        private static readonly Shot[] Shots =
        {
            new Shot("01_on_deck", false, 7, 0.0, 0.0),
            new Shot("02_along_the_deck", false, 5, 0.0, -4.0),
            new Shot(BeamShot, false, new Vec3(0.0, 6.0, 80.0), -2.0),
            new Shot(DeckWeighed, false, 5, 0.0, -4.0),
            new Shot(RoomWeighed, false, new Vec3(-16.0, -3.1875, -1.0), 10.0, -8.0, 3.0),
            new Shot("03_over_the_side", false, 7, 90.0, -18.0),
            new Shot("04_below_decks", false, 0, 180.0, -5.0),
            new Shot("05_off_her_starboard_bow", false, new Vec3(36.0, 2.4, 24.0), -3.0),
            new Shot("06_off_her_port_quarter", false, new Vec3(-38.0, 2.4, -22.0), -3.0),
            new Shot("07_over_her_port_quarter", false, new Vec3(-34.0, 15.0, -18.0), -28.0),
            new Shot("08_over_her_starboard_side", false, new Vec3(2.0, 19.0, 26.0), -35.0),
            new Shot("83_white_water_at_the_strike", false, new Vec3(9.5, 0.0, 3.6), 80.0, -14.0, 16.9),
            new Shot("84_white_water_off_her_side", false, new Vec3(4.0, 2.5, 24.0), -100.0, -4.0, 17.3),
            new Shot("85_foam_after_the_strike", false, new Vec3(4.0, 2.5, 24.0), -100.0, -8.0, 20.5),

            // The rent the iceberg tore in her hold's lining, a moment after the strike, dry still:
            // from a metre in off her side, clear of the cargo rack along it over a head's height —
            // stood under it, its end was a bar ending in the air by the stair's head (#173).
            new Shot("112_the_rent_in_her_hold", false, new Vec3(7.0, -5.3125, -1.2), 0.0, 0.0, 21.0),
            new Shot("113_the_rent_in_her_hold_aft", false, new Vec3(7.0, -5.3125, -1.2), 30.0, 0.0, 21.0),

            // Two bots braced against each other on her bridge (seed 1701): their boots' scuffs (BrawlMarks).
            new Shot("96_scuffs_of_a_brace", false, new Vec3(-1.6, 6.3, 2.4), -90.0, -55.0, 22.0),

            // What breaks leaves (make capture SEED=2 SHOTS=300,301,302): a span of her forecastle's
            // rail broken at 3:18 (RailingRemains), and her bridge as the falling funnel stoves it in
            // at 5:19.8, coming apart halfway down and landing in shards on her boat deck (DeckWreck).
            new Shot("300_a_broken_railing", false, new Vec3(21.6, 1.8, 2.2), -125.0, -22.0, 205.0),
            new Shot("301_her_bridge_breaking_up", false, new Vec3(0.4, 5.4, 3.0), -135.0, -42.0, 320.2),
            new Shot("302_her_bridge_in_shards", false, new Vec3(0.4, 5.4, 3.0), -135.0, -42.0, 323.0),
            new Shot("303_her_bridge_before", false, new Vec3(-2.5, 8.0, 3.5), -90.0, -65.0, 319.0),
            new Shot("304_her_bridge_from_over", false, new Vec3(-2.5, 8.0, 3.5), -90.0, -65.0, 330.0),
            // Her lifeboats hung from their davits off her boat deck (HungBoats): level at first,
            // then as she lists to starboard her port boats lie in against her and her
            // starboard ones swing out clear (make capture SHOTS=310,311,312).
            new Shot("310_boats_hung_off_her_boat_deck", new Vec3(-1.5, 4.0, 12.0), -100.0, -6.0, 30.0),
            new Shot("311_her_port_boats_against_her", new Vec3(-1.5, 5.0, -12.0), 95.0, -10.0, 360.0),
            new Shot("312_her_starboard_boats_swung_out", new Vec3(-1.5, 5.0, 12.0), -95.0, -10.0, 361.0),
            // Round the eye (GashFx's Drift and Runnels): her bridge giving way behind the eye at
            // 5:19.8 blows its grit on past it (make capture SEED=2 SHOTS=320); and in her plunge
            // at 7:02.2 water streams down her poop's planks before it (SHOTS=321).
            new Shot("320_grit_blowing_past_from_behind", false, new Vec3(2.4, 2.5, 0.6), 0.0, 14.0, 321.5),
            new Shot("321_runnels_down_her_poop", false, new Vec3(-19.5, 1.2, -3.6), 80.0, -45.0, 423.5),
            // The plunge's spray raining before an eye out on her poop, looking level (GashFx's Rain).
            new Shot("1206_spray_raining_in_her_plunge", false, new Vec3(-19.5, 1.2, -3.6), 80.0, 2.0, 423.5),
            new Shot("87_her_bow_awash", true, new Vec3(36.0, 2.4, 24.0), -3.0),
            new Shot("78_under_the_water_in_her_hold", false, new Vec3(7.0, -5.3125, -2.2), 60.0, 10.0, 150.0),
            new Shot("79_her_decks_soaked", true, new Vec3(12.6, 1.8, 0.5), 0.0, -32.0),
            new Shot("111_spray_raining_over_her", true, new Vec3(-15.0, 1.8, 0.0), 0.0, 4.0),
            new Shot("97_steam_off_her_engine_room", false, new Vec3(12.0, 0.0, 2.0), 195.0, 8.0, 169.0),
            new Shot("98_soot_as_her_funnel_goes", true, new Vec3(-12.0, 3.0, 30.0), 6.0),
            new Shot("99_wreckage_on_the_sea", false, new Vec3(10.2, 0.0, 4.4), 95.0, -30.0, 186.0),
            new Shot("88_the_sea_jetting_into_her_hold", false, new Vec3(7.0, -5.3125, -2.2), 60.0, 4.0, 17.5),
            new Shot("89_the_sea_boiling_up_in_her_hold", false, new Vec3(7.0, -5.3125, -2.2), 60.0, 0.0, 60.0),
            new Shot("16_planks_and_a_rail", false, new Vec3(9.5, 0.0, 3.6), 35.0, -32.0),

            // The iceberg (seed 1701 strikes her starboard bow at 16.2 s): closing in, at the strike, astern.
            new Shot("80_the_iceberg_closing_in", false, new Vec3(9.5, 0.0, 3.6), 30.0, 2.0, 9.0),
            new Shot("81_the_iceberg_striking", false, new Vec3(9.5, 0.0, 3.6), 80.0, -14.0, 17.0),
            new Shot("82_the_iceberg_astern", false, new Vec3(-12.5, 0.0, 3.2), 125.0, 3.0, 90.0),
            new Shot("17_her_plating_at_the_waterline", false, new Vec3(3.0, 0.2, 13.0), 0.0),

            // Her plating wet above the sea where it meets her (HullWetness): close off her
            // starboard side early, off her bow as she goes down by the head, off her stern as
            // it lifts out and dries.
            new Shot("990_her_wet_band_close", new Vec3(-4.0, 1.2, 11.0), -105.0, -10.0, 3.0),
            new Shot("991_her_wet_band_down_by_the_head", new Vec3(30.0, 2.0, 18.0), -125.0, -6.0, 300.0),
            new Shot("992_her_stern_lifting_out_wet", new Vec3(-28.0, 2.0, 14.0), -60.0, -4.0, 420.0),
            new Shot("18_a_cabin", false, new Vec3(-12.6, -2.6, 1.1), 50.0, -6.0),
            new Shot("19_the_engine_room", false, 1, 60.0, -6.0),
            new Shot("20_the_saloon", false, 3, 80.0, -4.0),
            new Shot("21_her_deckhouse_from_aft", false, new Vec3(-12.5, 0.0, 3.2), -8.0, 9.0),
            new Shot("22_off_her_starboard_quarter", false, new Vec3(-34.0, 3.0, 20.0), 0.0),
            new Shot("25_her_port_side_in_the_sun", false, new Vec3(2.0, 0.4, -12.0), 2.0),
            new Shot("26_her_stern_close", false, new Vec3(-31.0, 1.0, -9.0), 0.0),
            new Shot("27_a_cabin_lamp", false, new Vec3(-11.5, -2.6, -2.75), 0.0, 40.0),
            new Shot("28_an_engine_room_lamp", false, new Vec3(0.7, -2.4, -3.0), 0.0, 25.0),
            new Shot("29_her_deckhouse_door", false, new Vec3(0.6, 0.0, -4.5), 143.0, 0.0),
            new Shot("30_her_deckhouse_door_from_inside", false, new Vec3(-1.9, 0.0, -1.4), -62.0, 0.0),
            new Shot("31_a_cabin_door", false, new Vec3(-7.4, -2.6, 0.3), -149.0, 0.0),
            new Shot("32_a_cabin_door_from_the_cabin", false, new Vec3(-10.3, -2.6, -2.6), 57.0, 0.0),
            new Shot("36_a_stair_from_its_foot", false, new Vec3(-8.2, -2.6, 0.0), 180.0, 12.0),
            new Shot("37_a_stair_from_its_head", false, new Vec3(-13.7, 0.0, 0.0), 0.0, -38.0),
            new Shot("38_an_engine_room_ladder", false, new Vec3(-1.2, -2.6, -2.0), 0.0, -20.0),
            new Shot("39_a_deck_stair", false, new Vec3(10.6, 0.0, -2.7), 180.0, 8.0),
            new Shot("40_a_porthole_in_a_cabin", false, new Vec3(-10.7, -2.6, -3.2), -90.0, 0.0),
            new Shot("41_her_deckhouse_windows", false, new Vec3(-4.6, 0.0, 4.7), -105.0, 0.0),
            new Shot("42_her_portholes_from_off_her", false, new Vec3(-8.0, 0.5, -11.0), 0.0),

            // Her panes from inside in the day (Finish.Daylight): her saloon's forward windows and
            // her deckhouse hall's, early.
            new Shot("950_her_saloon_windows_from_inside", false, new Vec3(0.8, 0.0, 0.5), 0.0, 0.0, 3.0),
            new Shot("951_her_deckhouse_hall_window", false, new Vec3(-1.9, 0.0, -1.4), 85.0, 0.0, 3.0),
            new Shot(
                "50_a_person_from_the_front", false, new Vec3(-11.0, 0.0, 2.6), 0.0, -4.0,
                new[] { new SeatFigures.Staged(new Vec3(-8.6, 0.0, 2.6), 180.0, FigureMove.Idle, 0.2f, 0) }),
            new Shot(
                "51_a_person_from_behind", false, new Vec3(-11.0, 0.0, 2.6), 0.0, -4.0,
                new[] { new SeatFigures.Staged(new Vec3(-8.6, 0.0, 2.6), 0.0, FigureMove.Idle, 0.2f, 0) }),
            new Shot(
                "52_a_face", false, new Vec3(-9.9, 0.0, 2.6), 0.0, 0.0,
                new[] { new SeatFigures.Staged(new Vec3(-8.6, 0.0, 2.6), 180.0, FigureMove.Idle, 0.2f, 1) }),
            new Shot(
                "53_eight_people", false, new Vec3(-13.8, 0.0, -0.2), 0.0, -3.0,
                new[]
                {
                    new SeatFigures.Staged(new Vec3(-9.0, 0.0, -3.1), 185.0, FigureMove.Idle, 0.0f, 0),
                    new SeatFigures.Staged(new Vec3(-8.2, 0.0, -2.2), 170.0, FigureMove.Idle, 0.3f, 1),
                    new SeatFigures.Staged(new Vec3(-8.8, 0.0, -1.3), 190.0, FigureMove.Idle, 0.6f, 2),
                    new SeatFigures.Staged(new Vec3(-8.0, 0.0, -0.4), 175.0, FigureMove.Idle, 0.8f, 3),
                    new SeatFigures.Staged(new Vec3(-8.7, 0.0, 0.5), 180.0, FigureMove.Idle, 0.1f, 4),
                    new SeatFigures.Staged(new Vec3(-7.9, 0.0, 1.4), 200.0, FigureMove.Idle, 0.4f, 5),
                    new SeatFigures.Staged(new Vec3(-8.6, 0.0, 2.3), 165.0, FigureMove.Idle, 0.7f, 6),
                    new SeatFigures.Staged(new Vec3(-8.1, 0.0, 3.2), 180.0, FigureMove.Idle, 0.9f, 7),
                }),
            // What a person's own shape in the sea's excluder costs (SeatFigure.KeepSeaOff, #218):
            // eight people stood as in 53, every copy skinned against none, paired in one run (ExcluderShot).
            new Shot(
                "1064_the_cost_of_their_shapes_kept_off_the_sea", false, new Vec3(-13.8, 0.0, -0.2), 0.0, -3.0,
                new[]
                {
                    new SeatFigures.Staged(new Vec3(-9.0, 0.0, -3.1), 185.0, FigureMove.Idle, 0.0f, 0),
                    new SeatFigures.Staged(new Vec3(-8.2, 0.0, -2.2), 170.0, FigureMove.Idle, 0.3f, 1),
                    new SeatFigures.Staged(new Vec3(-8.8, 0.0, -1.3), 190.0, FigureMove.Idle, 0.6f, 2),
                    new SeatFigures.Staged(new Vec3(-8.0, 0.0, -0.4), 175.0, FigureMove.Idle, 0.8f, 3),
                    new SeatFigures.Staged(new Vec3(-8.7, 0.0, 0.5), 180.0, FigureMove.Idle, 0.1f, 4),
                    new SeatFigures.Staged(new Vec3(-7.9, 0.0, 1.4), 200.0, FigureMove.Idle, 0.4f, 5),
                    new SeatFigures.Staged(new Vec3(-8.6, 0.0, 2.3), 165.0, FigureMove.Idle, 0.7f, 6),
                    new SeatFigures.Staged(new Vec3(-8.1, 0.0, 3.2), 180.0, FigureMove.Idle, 0.9f, 7),
                }),
            new Shot(
                "54_walking_and_running", false, new Vec3(-8.9, 0.0, -3.4), 90.0, -6.0,
                new[]
                {
                    new SeatFigures.Staged(new Vec3(-10.9, 0.0, 1.2), 0.0, FigureMove.Walk, 0.22f, 3),
                    new SeatFigures.Staged(new Vec3(-9.6, 0.0, 1.9), 0.0, FigureMove.Run, 0.30f, 1),
                    // Clear of the deckhouse's wall, a run's lean and all.
                    new SeatFigures.Staged(new Vec3(-8.3, 0.0, 2.6), 0.0, FigureMove.Run, 0.78f, 5),
                }),
            new Shot(
                "55_on_a_stair", false, new Vec3(-8.3, 0.0, 3.6), 180.0, 2.0,
                new[]
                {
                    new SeatFigures.Staged(new Vec3(-11.9, 0.36, 3.6), 180.0, FigureMove.Walk, 0.25f, 0),
                    new SeatFigures.Staged(new Vec3(-13.0, 0.8, 4.0), 0.0, FigureMove.Walk, 0.7f, 4),
                }),
            new Shot(
                "56_in_a_cabin", false, new Vec3(-12.6, -2.6, 1.1), 50.0, -4.0,
                new[]
                {
                    new SeatFigures.Staged(new Vec3(-10.2, -2.6, 3.9), 228.0, FigureMove.Idle, 0.3f, 2),
                    new SeatFigures.Staged(new Vec3(-9.1, -2.6, 2.6), 215.0, FigureMove.Idle, 0.7f, 6),
                }),
            new Shot(
                "57_swimming_beside_her", false, new Vec3(-9.0, 0.0, 4.45), 90.0, -52.0,
                new[]
                {
                    new SeatFigures.Staged(new Vec3(-9.6, 0.0, 7.4), 10.0, FigureMove.Swim, 0.3f, 3),
                    new SeatFigures.Staged(new Vec3(-8.2, 0.0, 8.3), 250.0, FigureMove.Tread, 0.3f, 1),
                }),
            new Shot(
                "58_a_shove", false, new Vec3(-8.7, 0.0, -2.0), 90.0, -5.0,
                new[]
                {
                    new SeatFigures.Staged(new Vec3(-9.3, 0.0, 1.6), 0.0, FigureMove.Shove, 0.0f, 6),
                    new SeatFigures.Staged(new Vec3(-8.35, 0.0, 1.6), 180.0, FigureMove.Stagger, 0.4f, 2),
                    new SeatFigures.Staged(new Vec3(-10.7, 0.0, 1.0), 20.0, FigureMove.Windup, 0.9f, 7),
                }),
            new Shot(
                "59_a_jump_and_a_crawl", false, new Vec3(-8.7, 0.0, -2.0), 90.0, -8.0,
                new[]
                {
                    new SeatFigures.Staged(new Vec3(-10.4, 0.5, 1.6), 0.0, FigureMove.Fall, 0.3f, 0),
                    new SeatFigures.Staged(new Vec3(-8.8, 0.0, 1.8), 0.0, FigureMove.Crawl, 0.3f, 4),
                    new SeatFigures.Staged(new Vec3(-7.6, 0.0, 1.5), 180.0, FigureMove.Climb, 0.3f, 5),
                }),
            // Her hands on her decks (the Rust game's ADR 0106): a body hanging off her port side by
            // its railing, where a catch puts it — its hands on the rail's top, a radius out from
            // it — and turned to face her, climbing; and late, her deck heeled past where a body
            // stands (36° at 7:15 on seed 1701; make capture SHOTS=1263,1264,1265), one scrambling
            // up her poop on all fours toward her starboard side, the high one, from an eye there.
            new Shot(
                "1263_hanging_off_her_railing", false, new Vec3(-6.0, 0.0, -8.5), 134.0, 8.0,
                new[]
                {
                    new SeatFigures.Staged(new Vec3(-9.0, -0.7, -5.401), 90.0, FigureMove.Climb, 0.3f, 3),
                },
                3.0,
                false),
            new Shot(
                "1264_scrambling_up_her_heeled_deck", false, new Vec3(-18.6, 1.2, 3.6), -90.0, -15.0,
                new[]
                {
                    new SeatFigures.Staged(new Vec3(-18.6, 1.2, 0.2), 90.0, FigureMove.Crawl, 0.3f, 4),
                },
                440.0),
            // A shove's lunge at her deckhouse's after wall, the body the sim's radius off it: the
            // figure stood back so its head stays this side of the wall (SeatFigures.StandBack),
            // a wind-up beside it upright and left where it stands.
            new Shot(
                "61_a_shove_at_a_wall", false, new Vec3(-10.5, 0.0, -0.5), 35.0, -4.0,
                new[]
                {
                    new SeatFigures.Staged(new Vec3(-7.4, 0.0, 2.3), 0.0, FigureMove.Shove, 0.0f, 6),
                    new SeatFigures.Staged(new Vec3(-7.6, 0.0, 1.0), 0.0, FigureMove.Windup, 0.9f, 2),
                }),
            // People of every build (FigureLook): seat 0 a man of middling build, 1 a woman in a
            // hat, 2 a heavy man, 3 a slight one, 4 a woman with her hair up; standing, from the
            // front and from behind, walking and running, crawling and climbing, in the sea and
            // in a shove (make capture SHOTS=900,901,902,903,904,905,906).
            new Shot(
                "900_people_of_every_build", false, new Vec3(-13.8, 0.0, -0.2), 0.0, -3.0,
                new[]
                {
                    new SeatFigures.Staged(new Vec3(-9.0, 0.0, -2.4), 185.0, FigureMove.Idle, 0.0f, 0),
                    new SeatFigures.Staged(new Vec3(-8.4, 0.0, -1.2), 170.0, FigureMove.Idle, 0.3f, 1),
                    new SeatFigures.Staged(new Vec3(-8.9, 0.0, 0.0), 190.0, FigureMove.Idle, 0.6f, 2),
                    new SeatFigures.Staged(new Vec3(-8.2, 0.0, 1.2), 175.0, FigureMove.Idle, 0.8f, 3),
                    new SeatFigures.Staged(new Vec3(-8.7, 0.0, 2.4), 200.0, FigureMove.Idle, 0.1f, 4),
                }),

            // Every build side by side, facing the eye, in a row along her deck: a man of
            // middling build (seat 0), a heavy man (2), a slight one (3), a broad one (5); a
            // woman of middling build (1), a slender one (4) and a fuller one (8).
            // Every man's face close, in a row along her deck: each seat's own jaw, nose, cheeks and
            // chin (FigureLook.Faces), its head of hair, a cap or a bowler as it wears one.
            new Shot(
                "1062_the_mens_faces_in_a_row", false, new Vec3(-13.6, 0.0, 0.0), 0.0, 0.0,
                new[]
                {
                    new SeatFigures.Staged(new Vec3(-10.6, 0.0, -2.5), 180.0, FigureMove.Idle, 0.0f, 0),
                    new SeatFigures.Staged(new Vec3(-10.6, 0.0, -2.0), 180.0, FigureMove.Idle, 0.1f, 2),
                    new SeatFigures.Staged(new Vec3(-10.6, 0.0, -1.5), 180.0, FigureMove.Idle, 0.2f, 3),
                    new SeatFigures.Staged(new Vec3(-10.6, 0.0, -1.0), 180.0, FigureMove.Idle, 0.3f, 5),
                    new SeatFigures.Staged(new Vec3(-10.6, 0.0, -0.5), 180.0, FigureMove.Idle, 0.4f, 6),
                    new SeatFigures.Staged(new Vec3(-10.6, 0.0, 0.0), 180.0, FigureMove.Idle, 0.0f, 7),
                    new SeatFigures.Staged(new Vec3(-10.6, 0.0, 0.5), 180.0, FigureMove.Idle, 0.1f, 9),
                    new SeatFigures.Staged(new Vec3(-10.6, 0.0, 1.0), 180.0, FigureMove.Idle, 0.2f, 10),
                    new SeatFigures.Staged(new Vec3(-10.6, 0.0, 1.5), 180.0, FigureMove.Idle, 0.3f, 12),
                    new SeatFigures.Staged(new Vec3(-10.6, 0.0, 2.0), 180.0, FigureMove.Idle, 0.4f, 13),
                    new SeatFigures.Staged(new Vec3(-10.6, 0.0, 2.5), 180.0, FigureMove.Idle, 0.0f, 15),
                }),
            // Three bare-headed men close: a heavy man's crop (seat 2), a broad man's side
            // parting (10), a heavy man gone bald (12), each with a face of its own.
            new Shot(
                "1063_three_faces_close", false, new Vec3(-12.0, 0.0, 0.0), 0.0, 0.0,
                new[]
                {
                    new SeatFigures.Staged(new Vec3(-10.6, 0.0, -0.55), 190.0, FigureMove.Idle, 0.0f, 2),
                    new SeatFigures.Staged(new Vec3(-10.6, 0.0, 0.0), 180.0, FigureMove.Idle, 0.3f, 10),
                    new SeatFigures.Staged(new Vec3(-10.6, 0.0, 0.55), 170.0, FigureMove.Idle, 0.6f, 12),
                }),
            new Shot(
                "1061_every_build_in_a_row", false, new Vec3(-13.2, 0.0, 0.0), 0.0, -2.0,
                new[]
                {
                    new SeatFigures.Staged(new Vec3(-9.4, 0.0, -3.0), 180.0, FigureMove.Idle, 0.0f, 0),
                    new SeatFigures.Staged(new Vec3(-9.4, 0.0, -2.0), 180.0, FigureMove.Idle, 0.2f, 2),
                    new SeatFigures.Staged(new Vec3(-9.4, 0.0, -1.0), 180.0, FigureMove.Idle, 0.4f, 3),
                    new SeatFigures.Staged(new Vec3(-9.4, 0.0, 0.0), 180.0, FigureMove.Idle, 0.6f, 5),
                    new SeatFigures.Staged(new Vec3(-9.4, 0.0, 1.0), 180.0, FigureMove.Idle, 0.8f, 1),
                    new SeatFigures.Staged(new Vec3(-9.4, 0.0, 2.0), 180.0, FigureMove.Idle, 0.1f, 4),
                    new SeatFigures.Staged(new Vec3(-9.4, 0.0, 3.0), 180.0, FigureMove.Idle, 0.3f, 8),
                }),
            new Shot(
                "901_two_women_from_the_front", false, new Vec3(-11.0, 0.0, 2.6), 0.0, -4.0,
                new[]
                {
                    new SeatFigures.Staged(new Vec3(-8.6, 0.0, 2.2), 180.0, FigureMove.Idle, 0.2f, 1),
                    new SeatFigures.Staged(new Vec3(-8.9, 0.0, 3.1), 165.0, FigureMove.Idle, 0.6f, 4),
                }),
            new Shot(
                "902_two_women_from_behind", false, new Vec3(-11.0, 0.0, 2.6), 0.0, -4.0,
                new[]
                {
                    new SeatFigures.Staged(new Vec3(-8.6, 0.0, 2.2), 0.0, FigureMove.Idle, 0.2f, 1),
                    new SeatFigures.Staged(new Vec3(-8.9, 0.0, 3.1), 30.0, FigureMove.Idle, 0.6f, 4),
                }),
            new Shot(
                "903_builds_walking_and_running", false, new Vec3(-8.9, 0.0, -3.4), 90.0, -6.0,
                new[]
                {
                    new SeatFigures.Staged(new Vec3(-10.4, 0.0, 1.2), 0.0, FigureMove.Walk, 0.22f, 1),
                    new SeatFigures.Staged(new Vec3(-8.9, 0.0, 1.9), 0.0, FigureMove.Run, 0.30f, 4),
                    new SeatFigures.Staged(new Vec3(-7.4, 0.0, 2.6), 0.0, FigureMove.Walk, 0.70f, 2),
                    new SeatFigures.Staged(new Vec3(-11.6, 0.0, 2.5), 0.0, FigureMove.Run, 0.78f, 3),
                }),
            // A woman's skirt hung from her hips (SkirtHang, #229): the three women's builds walking,
            // running at two points of a stride and crawling, from her side and from behind.
            new Shot(
                "1067_women_running_from_the_side", false, new Vec3(-8.9, 0.0, -3.4), 90.0, -6.0, Women),
            new Shot(
                "1068_women_running_from_behind", false, new Vec3(-14.6, 0.0, 1.9), 0.0, -8.0, Women),
            new Shot(
                "904_a_woman_crawling_and_climbing", false, new Vec3(-8.7, 0.0, -2.0), 90.0, -8.0,
                new[]
                {
                    new SeatFigures.Staged(new Vec3(-10.4, 0.5, 1.6), 0.0, FigureMove.Fall, 0.3f, 2),
                    new SeatFigures.Staged(new Vec3(-8.8, 0.0, 1.8), 0.0, FigureMove.Crawl, 0.3f, 4),
                    new SeatFigures.Staged(new Vec3(-7.6, 0.0, 1.5), 180.0, FigureMove.Climb, 0.3f, 1),
                }),
            new Shot(
                "905_women_in_the_sea", false, new Vec3(-9.0, 0.0, 4.45), 90.0, -52.0,
                new[]
                {
                    new SeatFigures.Staged(new Vec3(-9.6, 0.0, 7.4), 10.0, FigureMove.Swim, 0.3f, 4),
                    new SeatFigures.Staged(new Vec3(-8.2, 0.0, 8.3), 250.0, FigureMove.Tread, 0.3f, 1),
                }),
            new Shot(
                "906_a_heavy_man_shoves_a_woman", false, new Vec3(-8.7, 0.0, -2.0), 90.0, -5.0,
                new[]
                {
                    new SeatFigures.Staged(new Vec3(-9.3, 0.0, 1.6), 0.0, FigureMove.Shove, 0.0f, 2),
                    new SeatFigures.Staged(new Vec3(-8.35, 0.0, 1.6), 180.0, FigureMove.Stagger, 0.4f, 1),
                    new SeatFigures.Staged(new Vec3(-10.7, 0.0, 1.0), 20.0, FigureMove.Brace, 0.5f, 3),
                }),

            // A shove coming (SeatCharge): a charge held at a walk, wearing two bonuses' bands,
            // a wind-up wearing one, a charge half full standing; and the same in a cabin's lamplight.
            new Shot(
                "167_a_charge_and_a_windup", false, new Vec3(-8.7, 0.0, -2.0), 90.0, -5.0,
                new[]
                {
                    new SeatFigures.Staged(new Vec3(-9.4, 0.0, 1.6), 0.0, FigureMove.Windup, 0.9f, 6, 1f, 1f, new[] { 0, 3 }),
                    new SeatFigures.Staged(new Vec3(-8.0, 0.0, 1.4), 200.0, FigureMove.Windup, 0.9f, 2, -1f, 0f, new[] { 2 }),
                    new SeatFigures.Staged(new Vec3(-10.9, 0.0, 1.0), 20.0, FigureMove.Windup, 0.9f, 7, 0.4f),
                }),
            new Shot(
                "162_a_charge_in_a_cabin", false, new Vec3(-12.6, -2.6, 1.1), 50.0, -4.0,
                new[]
                {
                    new SeatFigures.Staged(new Vec3(-10.2, -2.6, 3.9), 228.0, FigureMove.Windup, 0.9f, 2, 1f, 0f, new[] { 1 }),
                    new SeatFigures.Staged(new Vec3(-9.1, -2.6, 2.6), 215.0, FigureMove.Windup, 0.9f, 6),
                }),
            // A band a kind held, every kind (the Rust game's ADR 0112), up close: one holding all
            // eleven, the bands closed up toward its hips and thinner so none touch; one holding
            // five Sprints, two Heavy hands and a Double life, the five-fold band three times as
            // deep; and one on hands and feet, its four bands square to its spine.
            new Shot(
                "1266_a_band_a_kind_every_kind", false, new Vec3(-9.4, 0.0, -0.6), 90.0, -8.0,
                new[]
                {
                    new SeatFigures.Staged(new Vec3(-10.3, 0.0, 1.4), 270.0, FigureMove.Idle, 0.0f, 2, -1f, 0f, new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 }),
                    new SeatFigures.Staged(new Vec3(-9.3, 0.0, 1.5), 260.0, FigureMove.Idle, 0.0f, 6, -1f, 0f, new[] { 5, 5, 5, 5, 5, 9, 9, 0 }),
                    new SeatFigures.Staged(new Vec3(-8.4, 0.0, 1.6), 180.0, FigureMove.Crawl, 0.3f, 4, -1f, 0f, new[] { 1, 6, 7, 8 }),
                }),

            // The Finder's marks (the Rust game's ADR 0112), the HUD over them: eyes holding four
            // finds (MatchHud.StagedFinds) on her deck aft pointed to the four bonuses nearest
            // them (FinderShots' LooseShots) — at their feet behind, on the deck ahead, in the
            // cabin under it and off to the bow —, and a row of badges over each body near
            // enough, the one in that cabin through her deck.
            new Shot(
                "1267_the_finders_arrows_and_rows", false, new Vec3(-12.4, 0.0, -3.8), 50.0, -6.0,
                new[]
                {
                    new SeatFigures.Staged(new Vec3(-9.3, 0.0, 1.6), 230.0, FigureMove.Idle, 0.0f, 2, -1f, 0f, new[] { 0, 0, 3 }),
                    new SeatFigures.Staged(new Vec3(-10.7, 0.0, 1.0), 250.0, FigureMove.Idle, 0.0f, 6, -1f, 0f, new[] { 2 }),
                    new SeatFigures.Staged(new Vec3(-8.0, 0.0, -0.4), 200.0, FigureMove.Idle, 0.0f, 3, -1f, 0f, new[] { 5, 9, 9, 10 }),
                    new SeatFigures.Staged(new Vec3(-10.2, -2.6, 3.9), 228.0, FigureMove.Idle, 0.0f, 7, -1f, 0f, new[] { 7, 8 }),
                }),

            // A bonus aboard, its badge over it (LooseView.Staged): Strong arms in the cabin aft to
            // starboard, Steady by the door of the one forward of it.
            new Shot("163_a_bonus_in_a_cabin", false, new Vec3(-12.6, -2.6, 1.1), 50.0, -4.0),

            // Bonuses loose (LooseView.StagedLoose; the Rust game's ADR 0105): two lying on her
            // open deck aft, where a shove knocked them, and two afloat off her starboard side
            // as a swimmer sees them, riding the swell.
            new Shot("164_bonuses_loose_on_her_deck", false, new Vec3(-8.7, 0.0, -2.0), 90.0, -14.0),
            new Shot("165_bonuses_afloat_alongside", false, new Vec3(-2.0, -4.7, 13.0), 0.0, -2.0),
            new Shot("90_own_arms_at_rest", false, 7, 0.0, 0.0),
            new Shot("91_own_arms_in_a_windup", false, 7, 0.0, 0.0),
            new Shot("92_own_arms_shoving", false, 7, 0.0, 0.0),
            new Shot("93_own_arms_braced_in_a_cabin", false, new Vec3(-12.6, -2.6, 1.1), 50.0, -4.0),
            new Shot("94_own_arms_spread", false, 5, 0.0, 6.0),
            new Shot("95_own_arms_swimming", false, new Vec3(3.0, -4.7, 13.0), 0.0, -4.0),
            new Shot("166_own_arms_charged", false, 7, 0.0, 0.0),
            // From the eye of a body hanging off her port railing: her freeboard (3.4 m) over the
            // sea, less a body's height under the rail's top (1263's).
            new Shot("1265_own_arms_hanging_off_her_railing", new Vec3(-9.0, 2.7, -5.401), 90.0, -5.0, 3.0),
            // The eye ducked under what is low over it (EyeDuck; the Rust game's ADR 0079), as a
            // seat standing still there has it (DuckShots): in her stokehold aft to port, where her
            // lower deck's edge stands just under a standing eye, looking forward along her; and in her
            // double bottom, a crawl space under the stokehold's floor, at a crawler's eye.
            new Shot("1270_the_eye_ducked_under_her_lower_deck", false, new Vec3(-2.40, -4.40, -2.19), 0.0, 5.0, 3.0),
            new Shot("1271_the_eye_crawling_her_double_bottom", false, new Vec3(1.37, -5.31, -2.63), 0.0, 0.0, 3.0),
            new Shot("907_a_womans_own_arms_at_rest", false, 7, 0.0, 0.0),
            new Shot("908_a_womans_own_arms_shoving", false, 7, 0.0, 0.0),
            new Shot("909_a_womans_own_arms_braced_in_a_cabin", false, new Vec3(-12.6, -2.6, 1.1), 50.0, -4.0),
            new Shot("910_a_womans_own_arms_swimming", false, new Vec3(3.0, -4.7, 13.0), 0.0, -4.0),

            // A swimmer's head well up out of a swell, so the eye is over the sea's face
            // whatever the wave, and the hands under it: a man's and a woman's.
            new Shot("1059_own_arms_swimming_over_a_swell", false, new Vec3(3.0, -4.4, 13.0), 0.0, -4.0),
            new Shot("1060_a_womans_own_arms_swimming_over_a_swell", false, new Vec3(3.0, -4.4, 13.0), 0.0, -4.0),
            new Shot(GhostShot, false, 7, 180.0, -6.0),

            // The men's 1912 cut (FigureLook, tools/figures/tailor.py): seat 0 a hand in his
            // waistcoat and cap, 3 a slight one in his collarless shirt and braces, 7 a heavy man
            // and 12 another in a Norfolk jacket over a waistcoat, collar and tie, 5 a man in a
            // dark three-piece suit and a bowler, 2 a heavy one bare-headed; from the front and
            // from behind, walking and running, crawling, climbing and in a shove, in the sea,
            // and out of the eyes of a man in a jacket and of one in a suit
            // (make capture SHOTS=1050,1051,1052,1053,1054,1055,1056,1057,1058).
            new Shot(
                "1050_men_of_every_class_from_the_front", false, new Vec3(-13.8, 0.0, -0.2), 0.0, -3.0,
                new[]
                {
                    new SeatFigures.Staged(new Vec3(-9.0, 0.0, -3.0), 185.0, FigureMove.Idle, 0.0f, 0),
                    new SeatFigures.Staged(new Vec3(-8.4, 0.0, -1.8), 170.0, FigureMove.Idle, 0.3f, 3),
                    new SeatFigures.Staged(new Vec3(-8.9, 0.0, -0.6), 190.0, FigureMove.Idle, 0.6f, 7),
                    new SeatFigures.Staged(new Vec3(-8.2, 0.0, 0.6), 175.0, FigureMove.Idle, 0.8f, 12),
                    new SeatFigures.Staged(new Vec3(-8.7, 0.0, 1.8), 200.0, FigureMove.Idle, 0.1f, 5),
                    new SeatFigures.Staged(new Vec3(-8.3, 0.0, 3.0), 180.0, FigureMove.Idle, 0.5f, 2),
                }),
            new Shot(
                "1051_men_of_every_class_from_behind", false, new Vec3(-13.8, 0.0, -0.2), 0.0, -3.0,
                new[]
                {
                    new SeatFigures.Staged(new Vec3(-9.0, 0.0, -3.0), 5.0, FigureMove.Idle, 0.0f, 0),
                    new SeatFigures.Staged(new Vec3(-8.4, 0.0, -1.8), 350.0, FigureMove.Idle, 0.3f, 3),
                    new SeatFigures.Staged(new Vec3(-8.9, 0.0, -0.6), 10.0, FigureMove.Idle, 0.6f, 7),
                    new SeatFigures.Staged(new Vec3(-8.2, 0.0, 0.6), 355.0, FigureMove.Idle, 0.8f, 12),
                    new SeatFigures.Staged(new Vec3(-8.7, 0.0, 1.8), 20.0, FigureMove.Idle, 0.1f, 5),
                    new SeatFigures.Staged(new Vec3(-8.3, 0.0, 3.0), 0.0, FigureMove.Idle, 0.5f, 2),
                }),
            new Shot(
                "1052_men_close_from_the_front", false, new Vec3(-10.6, 0.0, 0.6), 0.0, -4.0,
                new[]
                {
                    new SeatFigures.Staged(new Vec3(-8.6, 0.0, -0.3), 190.0, FigureMove.Idle, 0.2f, 0),
                    new SeatFigures.Staged(new Vec3(-8.7, 0.0, 0.6), 180.0, FigureMove.Idle, 0.5f, 15),
                    new SeatFigures.Staged(new Vec3(-8.6, 0.0, 1.5), 170.0, FigureMove.Idle, 0.7f, 5),
                }),
            new Shot(
                "1053_men_walking_and_running", false, new Vec3(-8.9, 0.0, -3.4), 90.0, -6.0,
                new[]
                {
                    new SeatFigures.Staged(new Vec3(-10.4, 0.0, 1.2), 0.0, FigureMove.Walk, 0.22f, 0),
                    new SeatFigures.Staged(new Vec3(-8.9, 0.0, 1.9), 0.0, FigureMove.Run, 0.30f, 5),
                    new SeatFigures.Staged(new Vec3(-7.4, 0.0, 2.6), 0.0, FigureMove.Walk, 0.70f, 9),
                    new SeatFigures.Staged(new Vec3(-11.6, 0.0, 2.5), 0.0, FigureMove.Run, 0.78f, 3),
                }),
            new Shot(
                "1054_men_crawling_climbing_and_shoving", false, new Vec3(-8.7, 0.0, -2.0), 90.0, -6.0,
                new[]
                {
                    new SeatFigures.Staged(new Vec3(-10.6, 0.0, 1.8), 0.0, FigureMove.Crawl, 0.3f, 6),
                    new SeatFigures.Staged(new Vec3(-7.4, 0.0, 1.5), 180.0, FigureMove.Climb, 0.3f, 13),
                    new SeatFigures.Staged(new Vec3(-9.3, 0.0, 3.0), 0.0, FigureMove.Shove, 0.0f, 7),
                    new SeatFigures.Staged(new Vec3(-8.35, 0.0, 3.0), 180.0, FigureMove.Stagger, 0.4f, 12),
                }),
            new Shot(
                "1055_men_in_the_sea", false, new Vec3(-9.0, 0.0, 4.45), 90.0, -52.0,
                new[]
                {
                    new SeatFigures.Staged(new Vec3(-9.6, 0.0, 7.4), 10.0, FigureMove.Swim, 0.3f, 5),
                    new SeatFigures.Staged(new Vec3(-8.2, 0.0, 8.3), 250.0, FigureMove.Tread, 0.3f, 15),
                }),
            new Shot("1056_a_jacketed_mans_own_arms_at_rest", false, 7, 0.0, 0.0),
            new Shot("1057_a_jacketed_mans_own_arms_shoving", false, 7, 0.0, 0.0),
            new Shot("1058_a_suited_mans_own_arms_braced_in_a_cabin", false, new Vec3(-12.6, -2.6, 1.1), 50.0, -4.0),

            new Shot("110_water_running_off_the_lens", false, 7, 0.0, 0.0),
            new Shot("62_first_water_in_her_lower_hold", true, new Vec3(7.0, -5.4, -1.5), 60.0, -25.0, 22.0),
            new Shot("33_a_watertight_door_closing", true, new Vec3(-5.6, -2.6, 0.0), 0.0, 0.0, 26.0),
            new Shot("34_a_watertight_door_closing_from_forward", true, new Vec3(-1.2, -2.6, 0.1), 180.0, 0.0, 27.0),
            new Shot("35_a_watertight_door_shut", true, new Vec3(-5.6, -2.6, 0.0), 0.0, 0.0, 60.0),
            new Shot("10_listing_along_the_deck", true, 5, 0.0, -4.0),
            new Shot("11_listing_on_deck", true, 7, 0.0, 0.0),
            new Shot("12_water_below_decks", true, 0, 40.0, -20.0),
            new Shot("13_listing_over_the_side", true, 7, 90.0, -18.0),
            new Shot("14_listing_off_her_starboard_bow", true, new Vec3(36.0, 2.4, 24.0), -3.0),
            new Shot("15_listing_over_her_starboard_side", true, new Vec3(2.0, 19.0, 26.0), -35.0),
            new Shot(
                "60_braced_on_the_listing_deck", true, new Vec3(-11.0, 0.0, 2.6), 0.0, -4.0,
                new[]
                {
                    new SeatFigures.Staged(new Vec3(-8.6, 0.0, 2.7), 180.0, FigureMove.Brace, 0.2f, 0),
                    new SeatFigures.Staged(new Vec3(-7.9, 0.0, 1.3), 240.0, FigureMove.Brace, 0.6f, 5),
                }),
            new Shot("23_water_in_her_hold", true, new Vec3(5.0, -2.6, -2.8), 25.0, -12.0),
            new Shot("24_listing_off_her_starboard_quarter", true, new Vec3(-34.0, 3.0, 20.0), 0.0),
            new Shot("104_the_ghost_on_her_listing_deck", true, 7, 180.0, -6.0),

            // The sea pouring in over the sills of the steamer's deckhouse doors into its hall as her
            // bow goes under (seed 1701): to starboard at 07:20, to port at 07:40 (InnerPours).
            new Shot("114_the_sea_pouring_in_at_her_deckhouse_door", true, new Vec3(-2.2, 0.0, -1.0), 73.0, -15.0, 440.0),
            new Shot("115_the_sea_pouring_in_to_port", true, new Vec3(-2.2, 0.0, 0.5), -71.0, -15.0, 460.0),

            // The steamer's bridge giving way on seed 42 (06:00.9): from her starboard walkway aft
            // of it, warned, then its planks thrown up and raining on her decks; and (last) down on them.
            new Shot("100_her_bridge_about_to_give_way", true, new Vec3(-12.0, 0.0, 3.0), 8.0, 14.0, 360.6),
            new Shot("101_her_bridge_giving_way", true, new Vec3(-12.0, 0.0, 3.0), 8.0, 14.0, 361.4),

            // Her glass broken (BrokenGlass): a cabin's porthole and her deckhouse windows, staged
            // early in the light (BrokenShots), as the sinking breaks glass only far under the sea.
            new Shot("124_a_broken_porthole_in_a_cabin", false, new Vec3(-10.7, -2.6, -3.2), -90.0, 0.0, 3.0),
            new Shot("125_her_deckhouse_windows_broken", false, new Vec3(-4.6, 0.0, 4.7), -105.0, 0.0, 3.0),

            // The sea jetting in at her engine room's starboard ports (seed 1701, from 04:00), each
            // jet hung off the lining 1.1 m inside her plating (ShellLining), seen from the platform.
            new Shot("126_the_sea_jetting_in_at_her_engine_room_ports", true, new Vec3(-0.6, -2.6, -3.0), 95.0, -12.0, 300.0),

            // Her pockets' air (PocketPlan), seed 1701: her forward hold's leaking up through the sea
            // over her sunk forecastle (06:02–07:01) and bursting out as it goes free (07:01.7), from
            // the top of her deckhouse; and from inside that pocket, in her forecastle on its high
            // side (06:58), its water lit from under.
            new Shot("127_air_leaking_from_her_forward_hold", true, new Vec3(2.5, 2.5, 0.0), 0.0, -14.0, 390.0),
            new Shot("128_air_bursting_from_her_forward_hold", true, new Vec3(2.5, 2.5, 0.0), 0.0, -14.0, 422.2),
            new Shot("129_air_trapped_in_her_forecastle", true, new Vec3(13.2, 0.0, -2.6), 70.0, -30.0, 418.0),

            // Late in the order, as they are the latest: the match only goes on.
            new Shot("63_first_water_in_her_saloon", true, new Vec3(0.5, 0.0, -2.5), 68.0, -35.0, 362.0),
            new Shot("102_its_planks_down_on_her_decks", true, new Vec3(-12.0, 0.0, 3.0), 8.0, -10.0, 363.2),

            // Inside her on seed 1701: her forward 'tween deck flooded over the eye while its lamps
            // still burn (the eye is under from 4:54, its lamps out at 5:24), looking up at its
            // water from under it; and a cabin of hers still dry, dark since her power went at 6:00.
            new Shot("120_under_the_water_in_a_lit_room", true, new Vec3(9.0, -2.6, 0.0), 0.0, 22.0, 316.0),
            new Shot("121_a_cabin_with_her_lamps_out", true, new Vec3(-12.6, -2.6, 1.1), 50.0, -6.0, 372.0),

            // Her deck lights at dusk (DeckLights, DuskShots), seed 1701 afloat: the lamps over her
            // deckhouse doors from her deck forward to starboard and to port, one of them close to,
            // her stern light from off her stern, and her helm's sidelights from off either bow.
            new Shot("134_deck_lights_at_dusk_to_starboard", false, new Vec3(6.0, 0.0, 4.0), 188.0, 10.0, 3.0),
            new Shot("135_deck_lights_at_dusk_to_port", false, new Vec3(6.0, 0.0, -4.0), 172.0, 10.0, 3.0),
            new Shot("136_her_stern_light_at_dusk", false, new Vec3(-34.0, 3.0, 3.0), -2.0),
            new Shot("137_her_green_sidelight_at_dusk", false, new Vec3(16.0, 6.0, 16.0), -6.0),
            new Shot("138_a_door_lamp_at_dusk", false, new Vec3(0.4, 0.0, 5.4), -90.0, 14.0, 3.0),
            new Shot("139_her_red_sidelight_at_dusk", false, new Vec3(16.0, 6.0, -16.0), -6.0),

            // A cabin's globe (LampSwing), seed 1701: held at the height of a lurch's swing early
            // (SwingShots), hanging still beside it, and hanging plumb as she lists late.
            new Shot("149_a_globe_mid_lurch", false, new Vec3(-12.6, -2.6, 1.1), 50.0, 28.0, 3.0),
            new Shot("150_a_globe_hanging_still", false, new Vec3(-12.6, -2.6, 1.1), 50.0, 28.0, 3.5),
            new Shot("151_a_globe_plumb_as_she_lists", true, new Vec3(-12.6, -2.6, 1.1), 50.0, 28.0, 190.0),

            // The freighter parted (make capture SHIP=freighter SEED=1656700529 FAST=1 SHOTS=130,131,132,133):
            // her hull parts at 3:18.6, her bow piece under at once, her stern piece afloat till
            // 3:52 — the sea's waterlines, spray and soaked decks on it as it stands (FxPieces).
            new Shot("130_her_stern_piece_from_off_her_starboard_quarter", new Vec3(-72.0, 5.0, 32.0), -95.0, -8.0, 200.0),
            new Shot("131_down_on_her_stern_piece", new Vec3(-55.0, 22.0, 28.0), -125.0, -32.0, 206.0),
            new Shot("132_her_stern_piece_settling", new Vec3(-40.0, 9.0, 55.0), -90.0, -10.0, 215.0),
            new Shot("133_her_stern_piece_going", new Vec3(-75.0, 12.0, 45.0), -60.0, -14.0, 228.0),

            // The Titanic's rooms in their linings (RoomLining), early and lit
            // (make capture SHIP=titanic SHOTS=140,141,142,143,144,145,146,147,148).
            new Shot("140_her_first_class_dining_saloon", false, new Vec3(-16.0, -3.1875, -1.0), 10.0, -8.0, 3.0),
            new Shot("141_a_first_class_stateroom", false, new Vec3(39.8, 5.5, -9.2), 45.0, -10.0, 3.0),
            new Shot("142_her_turkish_bath", false, new Vec3(27.1, -8.5625, 6.8), 50.0, -12.0, 3.0),
            new Shot("143_her_reciprocating_engine_room", false, new Vec3(-47.8, -17.9375, -11.2), 35.0, 6.0, 3.0),

            // Her boilers inside her shell, from under the sea off her starboard bilge
            // (make capture SHIP=titanic SHOTS=970,971): by her boiler rooms 5 and 6.
            new Shot("970_under_her_bilge_by_boiler_room_5", new Vec3(48.6, -8.0, 16.5), -95.0, -10.0, 3.0),
            new Shot("971_under_her_bilge_by_boiler_room_6", new Vec3(55.0, -8.0, 16.0), -95.0, -10.0, 3.0),
            new Shot("144_her_number_3_hold", false, new Vec3(71.5, -18.1875, -2.0), -60.0, 0.0, 3.0),
            new Shot("145_her_first_class_smoking_room", false, new Vec3(-65.0, 5.5, -9.2), 35.0, -6.0, 3.0),
            new Shot("146_her_galley", false, new Vec3(-48.7, -3.1875, -6.2), 40.0, -10.0, 3.0),
            new Shot("147_a_deck_corridor", false, new Vec3(-64.2, 0.0, -7.7), 0.0, -4.0, 3.0),
            new Shot("148_her_grand_staircase_on_d_deck", false, new Vec3(31.0, -3.1875, -5.0), 40.0, 0.0, 3.0),

            // Her great rooms lit by their electroliers (LampPlaces.Great), early
            // (make capture SHIP=titanic SHOTS=510,511): down her dining saloon, across her lounge.
            new Shot("510_down_her_dining_saloon", false, new Vec3(-15.5, -3.1875, -4.0), 5.0, -6.0, 3.0),
            new Shot("511_across_her_first_class_lounge", false, new Vec3(-13.5, 5.5, -7.8), 25.0, -6.0, 3.0),

            // Her A deck's promenade under her boat deck, open at its side to the sea (Eaves):
            // the house's side lit by the sky, not black (make capture SHIP=titanic SHOTS=1100).
            new Shot("1100_her_promenade_under_her_boat_deck", false, new Vec3(-12.0, 5.5, 12.6), -20.0, 2.0, 3.0),

            // Forward of it her house steps in to her A deck corridor, and the promenade before it,
            // which no room holds, is the open air too (RoomSpace; make capture SHIP=titanic SHOTS=1101).
            new Shot("1101_her_promenade_where_her_house_steps_in", false, new Vec3(1.0, 5.5, 12.4), -35.0, 0.0, 3.0),

            // Aft along her port promenade to the doors off it, their lamps over them (DeckLightPlaces.Covered;
            // make capture SHIP=titanic TIME=dusk SHOTS=1102).
            new Shot("1102_her_port_promenade_and_its_doors", false, new Vec3(-30.0, 5.5, -11.4), 180.0, 0.0, 3.0),

            // Her rooms' deckheads, beams and cornices, and their dado rails, early and lit
            // (DeckheadBeams, Cornices, MeshBuilder.DadoRail): the steamer's cabin, hold, saloon
            // and a cabin's side against her shell; the Titanic's stateroom, smoking room, hold,
            // firemen's quarters, dining saloon and deck corridor (make capture SHOTS=60).
            new Shot("600_a_cabins_deckhead", false, new Vec3(-12.6, -2.6, 1.1), 50.0, 22.0, 3.0),
            new Shot("601_a_cabins_side_against_her_shell", false, new Vec3(-10.7, -2.6, -2.2), -90.0, -12.0, 3.0),
            new Shot("602_her_forward_holds_deckhead", false, new Vec3(5.0, -2.6, -2.8), 25.0, 20.0, 3.0),
            new Shot("603_her_saloons_deckhead", false, new Vec3(0.5, 0.0, -2.5), 68.0, 16.0, 3.0),
            new Shot("604_a_first_class_staterooms_deckhead", false, new Vec3(39.8, 5.5, -9.2), 45.0, 14.0, 3.0),
            new Shot("605_her_first_class_smoking_rooms_deckhead", false, new Vec3(-65.0, 5.5, -9.2), 35.0, 12.0, 3.0),
            new Shot("606_her_number_3_holds_deckhead", false, new Vec3(71.5, -18.1875, -2.0), -60.0, 18.0, 3.0),
            new Shot("607_her_firemens_quarters", false, new Vec3(105.0, -1.25, -4.0), 20.0, 14.0, 3.0),
            new Shot("608_her_dining_saloons_deckhead", false, new Vec3(-16.0, -3.1875, -1.0), 10.0, 14.0, 3.0),
            new Shot("609_a_deck_corridors_rail_and_cornice", false, new Vec3(-64.2, 0.0, -7.7), 0.0, 6.0, 3.0),

            // A door plate over a B deck bathroom's doorway off her passage, from the passage and from
            // inside the bathroom: lettered toward the passage only, over the door's frame (#233;
            // make capture SHIP=titanic SHOTS=1065,1066).
            new Shot("1065_a_door_plate_from_the_passage", false, new Vec3(-6.05, 2.75, 0.06), 0.0, 30.0, 3.0),
            new Shot("1066_a_door_plate_from_behind", false, new Vec3(-3.4, 2.75, 0.06), 180.0, 10.0, 3.0),

            // The time of day (SkyClock), early and late, to hold the afternoon against the dusk
            // (make capture SHOTS=85 and make capture SHOTS=85 TIME=dusk): her deck forward, into
            // the sun off her port bow, down her deck aft, her saloon, off her starboard quarter
            // and under the sea off her side.
            new Shot("850_the_light_on_her_deck", false, 7, 0.0, 4.0),
            new Shot("851_into_the_sun_off_her_port_bow", false, 7, -40.0, 3.0),
            new Shot("852_the_light_down_her_deck_aft", false, 5, 0.0, -4.0),
            new Shot("853_the_light_in_her_saloon", false, 3, 0.0, 0.0),
            new Shot("854_the_light_off_her_starboard_quarter", false, new Vec3(-45.0, 6.0, 40.0), -4.0),
            new Shot("855_the_light_under_the_sea_off_her_side", false, new Vec3(0.0, -5.0, 22.0), 6.0),
            new Shot("856_the_light_on_her_deck_late", true, 7, 0.0, 4.0),
            new Shot("857_into_the_sun_late", true, 7, -40.0, 3.0),
            new Shot("858_the_light_in_her_saloon_late", true, 3, 0.0, 0.0),
            new Shot("859_the_light_off_her_starboard_quarter_late", true, new Vec3(-45.0, 6.0, 40.0), -4.0),

            // The Titanic's plain rooms furnished in her data, early and lit (the Rust game's ADRs
            // 0134, 0149 to 0151; make capture SHIP=titanic SHOTS=1300,1301,…): WCs in cubicles in a B deck
            // lavatory, a firemen's mess set with tables and benches, a third-class room's berth cut
            // short and its door, another's berths, the captain's bath, the baker's shop's ovens, and
            // her A-deck house roofed to its forward corners, from her boat deck.
            new Shot("1300_wcs_in_cubicles", false, new Vec3(-9.92, 2.75, -2.40), 56.0, -12.0, 3.0),
            new Shot("1301_a_mess_set_with_tables", false, new Vec3(96.14, 1.5625, 7.71), 154.0, -14.0, 3.0),
            new Shot("1302_a_berth_cut_short", false, new Vec3(-128.15, -2.1875, 0.59), -126.0, -14.0, 3.0),
            new Shot("1303_a_third_class_rooms_door", false, new Vec3(-128.15, -2.1875, 0.59), 54.0, -6.0, 3.0),
            new Shot("1304_a_two_berth_third_class_room", false, new Vec3(-103.89, -5.9375, -6.08), -6.0, -12.0, 3.0),
            new Shot("1305_the_captains_bath", false, new Vec3(53.17, 8.375, 4.75), 39.0, -18.0, 3.0),
            new Shot("1306_her_bakers_shop", false, new Vec3(-49.85, -3.1875, -8.99), -131.0, -10.0, 3.0),
            new Shot("1307_her_a_deck_house_roofed_to_its_corner", false, new Vec3(66.6, 8.375, -8.2), 0.0, -20.0, 3.0),

            // The reworked ships' ways through (the Rust game's ADR 0117), early: the steamer's
            // door and stair from her aft port cabin into her aft stores, her poop's stairs apart
            // at her sides; the trawler's door from her fish hold into her port wing passage, and
            // forward into her fore stores; the freighter's middle hold, a room down two long
            // stairs; the barque's doors from her hold into her engine room and her sail locker
            // (make capture SHIP=steamer SHOTS=1310,1311, and so on).
            new Shot("1310_the_door_from_her_cabin_to_her_aft_stores", false, new Vec3(-10.8, -2.6, -1.6), 180.0, -8.0, 3.0),
            new Shot("1311_her_poop_stairs_at_her_sides", false, new Vec3(-19.2, -1.0, -2.0), 20.0, 12.0, 3.0),
            new Shot("1312_her_fish_holds_door_to_her_wing_passage", false, new Vec3(-2.0, -2.2, 0.5), -90.0, 0.0, 3.0),
            new Shot("1313_her_fish_holds_door_to_her_fore_stores", false, new Vec3(4.5, -2.2, 0.0), 0.0, 0.0, 3.0),
            new Shot("1314_her_middle_hold", false, new Vec3(-20.0, -9.0, 0.0), 0.0, 10.0, 3.0),
            new Shot("1315_her_holds_door_to_her_engine_room", false, new Vec3(-9.5, -4.75, 1.1), 180.0, 0.0, 3.0),
            new Shot("1316_her_holds_door_to_her_sail_locker", false, new Vec3(7.5, -4.75, 1.0), 0.0, 0.0, 3.0),
        };

        /// <summary>
        /// The shots of her glass broken whatever the sinking has (MatchView.StagedGlass): a
        /// cabin's porthole and her deckhouse windows, early, in the light, as the sinking breaks
        /// them only far under the sea.
        /// </summary>
        private static readonly string[] BrokenShots = { "124_", "125_" };

        /// <summary>The shots whose eye ducks under what is low over it, as a seat standing still there would (MatchView.StationDucks); every other stands EyeHeight over its feet.</summary>
        private static readonly string[] DuckShots = { "1270_", "1271_" };

        /// <summary>The shots her globes are held swung for (MatchView.StagedSwing), and how far, in degrees athwart her.</summary>
        private static readonly string[] SwingShots = { "149_" };
        public const float SwungDeg = 14f;

        /// <summary>
        /// The shots taken at dusk: the sun set DuskDeg under the horizon for them alone, as the
        /// match has no evening of its own, so her deck lights are seen as they are meant to be,
        /// and DuskSettle seconds more for the eye's exposure to come down to it.
        /// </summary>
        private static readonly string[] DuskShots = { "134_", "135_", "136_", "137_", "138_", "139_" };
        public const float DuskDeg = -2f;
        public const float DuskSettle = 6f;

        /// <summary>
        /// The shots of the player's own arms (FirstPersonArms), each still in a move's pose
        /// from its station: at rest on deck, drawn up, shoving, braced in a cabin's lamplight,
        /// spread in a jump, swimming off her side, holding a full charge, and hanging off her
        /// railing, its hands on the rail.
        /// </summary>
        private static readonly (string Shot, ArmMove Move)[] ArmShots =
        {
            ("90_", ArmMove.AtRest), ("91_", ArmMove.Windup), ("92_", ArmMove.Shove),
            ("93_", ArmMove.Brace), ("94_", ArmMove.Spread), ("95_", ArmMove.Swim), ("166_", ArmMove.Charge),
            ("907_", ArmMove.AtRest), ("908_", ArmMove.Shove), ("909_", ArmMove.Brace), ("910_", ArmMove.Swim),
            ("1056_", ArmMove.AtRest), ("1057_", ArmMove.Shove), ("1058_", ArmMove.Brace),
            ("1059_", ArmMove.Swim), ("1060_", ArmMove.Swim), ("1265_", ArmMove.Climb),
        };

        /// <summary>
        /// The arm shots looked out of another seat's eyes, and whose: a woman's (seat 1), so her
        /// own sleeves and hands show; a man's in a Norfolk jacket (seat 15), its white cuffs
        /// past its sleeves; a man's in a suit (seat 5). The rest are the player's seat's.
        /// </summary>
        private static readonly (string Shot, int Seat)[] ArmSeats =
        {
            ("907_", 1), ("908_", 1), ("909_", 1), ("910_", 1), ("1056_", 15), ("1057_", 15), ("1058_", 5), ("1060_", 1),
        };

        /// <summary>The seat an arm shot is looked out of, or null for the player's own.</summary>
        private static int? ArmSeatOf(string shot)
        {
            foreach ((string begins, int seat) in ArmSeats)
            {
                if (shot.StartsWith(begins, StringComparison.Ordinal))
                {
                    return seat;
                }
            }

            return null;
        }

        /// <summary>The shot of bonuses staged aboard (LooseView.Staged), and them: a kind at a spot of the steamer's.</summary>
        private const string BonusShot = "163_";

        private static readonly (int Kind, int Spot)[] StagedBonuses = { (3, 6), (2, 7) };

        /// <summary>The shots of bonuses staged loose (LooseView.StagedLoose), and them: a kind at a point of the steamer's space, afloat or not.</summary>
        private static readonly (string Shot, (int Kind, Vec3 At, bool Afloat)[] Bonuses)[] LooseShots =
        {
            ("164_", new[] { (3, new Vec3(-9.2, 0.0, 0.6), false), (1, new Vec3(-7.6, 0.0, 1.5), false) }),
            ("165_", new[] { (0, new Vec3(2.5, -4.5, 12.2), true), (2, new Vec3(5.5, -4.5, 14.0), true) }),
            (
                FinderShot,
                new[]
                {
                    (6, new Vec3(-12.8, 0.0, -4.4), false), (4, new Vec3(-9.2, 0.0, 0.6), false),
                    (1, new Vec3(-10.2, -2.6, 3.0), false), (8, new Vec3(6.0, 0.0, -2.0), false),
                    (3, new Vec3(10.0, 1.8, 2.0), false),
                }),
        };

        /// <summary>The shot of the Finder's marks, and how many finds its eyes hold.</summary>
        public const string FinderShot = "1267_";
        public const int FinderFinds = 4;

        private static (int Kind, Vec3 At, bool Afloat)[]? LooseOf(string shot)
        {
            foreach ((string begins, (int Kind, Vec3 At, bool Afloat)[] bonuses) in LooseShots)
            {
                if (shot.StartsWith(begins, StringComparison.Ordinal))
                {
                    return bonuses;
                }
            }

            return null;
        }

        private static ArmMove? ArmsOf(string shot)
        {
            foreach ((string begins, ArmMove move) in ArmShots)
            {
                if (shot.StartsWith(begins, StringComparison.Ordinal))
                {
                    return move;
                }
            }

            return null;
        }

        /// <summary>
        /// Shots placed by her data, so any ship has them: a boat at its station from the
        /// deck forward of it and her boats from off her side, where she stows one (a box of
        /// her blockers at a Lifeboat fitting); her first mast from abaft it; her first
        /// funnel from abaft it, each from as far as it is tall; her first ventilator from
        /// forward of it; her rudder and propeller from abaft her quarter, under the sea. A yaw
        /// is from her bow toward starboard.
        /// </summary>
        /// <summary>
        /// Shots in the order of the times they are taken at — their own, else the early or the
        /// late time —, as they stand among shots of the same time. The match only goes on: a
        /// shot asked for earlier than one taken before it would be taken at the later time,
        /// which a shot added out of its place in the table did twice (#59, and #81's).
        /// </summary>
        private static List<Shot> Ordered(List<Shot> shots, double late)
        {
            List<Shot> ordered = new List<Shot>(shots);
            List<int> places = new List<int>();
            for (int index = 0; index < shots.Count; index++)
            {
                places.Add(index);
            }

            places.Sort((a, b) =>
            {
                int time = When(shots[a], late).CompareTo(When(shots[b], late));
                return time != 0 ? time : a.CompareTo(b);
            });
            for (int index = 0; index < places.Count; index++)
            {
                ordered[index] = shots[places[index]];
            }

            return ordered;
        }

        private static double When(Shot shot, double late)
        {
            return shot.Seconds > 0.0 ? shot.Seconds : (shot.Late ? late : EarlySeconds);
        }

        /// <summary>
        /// The shots as the sweep takes them, by name and time: the table's, and with a ship those
        /// her data places too, as Start takes them — for its tests.
        /// </summary>
        public static List<(string Name, double Seconds)> Sweep(double late = LateSeconds, ShipLayout? layout = null, SinkSchedule? schedule = null)
        {
            List<(string Name, double Seconds)> named = new List<(string Name, double Seconds)>();
            foreach (Shot shot in Swept(layout, late, schedule))
            {
                named.Add((shot.Name, When(shot, late)));
            }

            return named;
        }

        /// <summary>
        /// Every shot of a sweep, the early ones — those placed by a ship's data among them —,
        /// then the late ones, all in the order of their times: the match only goes on, so a
        /// shot is never taken after a later one.
        /// </summary>
        private static List<Shot> Swept(ShipLayout? layout, double late, SinkSchedule? schedule = null)
        {
            List<Shot> sweep = new List<Shot>(Shots);
            if (layout != null)
            {
                sweep = Restationed(sweep, layout);
                sweep.InsertRange(sweep.FindIndex(shot => shot.Late), Placed(layout, schedule));
            }

            return Ordered(sweep, late);
        }

        /// <summary>The shots of a sweep on a ship as they are stood: each one's name, station, whether that is of her space, and its people's feet and moves — for its tests.</summary>
        public static List<(string Name, Vec3 Station, bool Aboard, List<(Vec3 Feet, FigureMove Move)> People)> Stations(ShipLayout layout)
        {
            List<(string, Vec3, bool, List<(Vec3, FigureMove)>)> stations = new List<(string, Vec3, bool, List<(Vec3, FigureMove)>)>();
            foreach ((string name, Vec3 station, double _, bool aboard, List<(Vec3, FigureMove)> people) in Looks(layout))
            {
                stations.Add((name, station, aboard, people));
            }

            return stations;
        }

        /// <summary>The same with the yaw each shot looks along (0 her bow, 90 her starboard side): whom its eye sees.</summary>
        public static List<(string Name, Vec3 Station, double YawDeg, bool Aboard, List<(Vec3 Feet, FigureMove Move)> People)> Looks(ShipLayout layout)
        {
            List<(string, Vec3, double, bool, List<(Vec3, FigureMove)>)> stations = new List<(string, Vec3, double, bool, List<(Vec3, FigureMove)>)>();
            foreach (Shot shot in Swept(layout, LateSeconds))
            {
                List<(Vec3, FigureMove)> people = new List<(Vec3, FigureMove)>();
                foreach (SeatFigures.Staged one in shot.People ?? Array.Empty<SeatFigures.Staged>())
                {
                    people.Add((one.Feet, one.Move));
                }

                stations.Add((shot.Name, shot.Spawn >= 0 ? layout.Spawns[Math.Min(shot.Spawn, layout.Spawns.Count - 1)] : shot.Feet, shot.YawDeg, shot.Aboard, people));
            }

            return stations;
        }

        /// <summary>The first two shots of a sweep numbered alike, as "one and other", or null when every shot's number is its own: --shots= picks shots by it.</summary>
        public static string? Clash(List<(string Name, double Seconds)> sweep)
        {
            Dictionary<string, string> numbered = new Dictionary<string, string>();
            foreach ((string name, double _) in sweep)
            {
                string number = name.Substring(0, Math.Max(0, name.IndexOf('_')));
                if (numbered.TryGetValue(number, out string? first))
                {
                    return first + " and " + name;
                }

                numbered[number] = name;
            }

            return null;
        }

        /// <summary>The shots set on the Titanic, by her own rooms; every other station of the table is the steamer's.</summary>
        private static readonly string[] TitanicShots =
        {
            "140_", "141_", "142_", "143_", "144_", "145_", "146_", "147_", "148_", "970_", "971_", "510_", "511_", "1100_", "1101_", "1102_", "1065_", "1066_",
            "604_", "605_", "606_", "607_", "608_", "609_", "1210_", "1211_", "1212_",
            "1300_", "1301_", "1302_", "1303_", "1304_", "1305_", "1306_", "1307_",
        };

        /// <summary>The shots set on another ship of the fleet, each by her own spaces, by the ship.</summary>
        private static readonly (string Ship, string[] Shots)[] SetOn =
        {
            ("trawler", new[] { "1312_", "1313_" }),
            ("freighter", new[] { "1314_" }),
            ("barque", new[] { "1315_", "1316_" }),
        };

        /// <summary>The shots set on the freighter, as her hull parts.</summary>
        private static readonly string[] FreighterShots = { "130_", "131_", "132_", "133_" };

        /// <summary>How far off a deck light's glass the eye stands to see it with its deck, in metres: from her deck, close to, and off her.</summary>
        public const double LampFrom = 5.0;
        public const double LampClose = 1.6;
        public const double LightOff = 14.0;

        private static readonly Dictionary<string, ShipLayout?> Sources = new Dictionary<string, ShipLayout?>();

        /// <summary>A ship of the data by its name, read once.</summary>
        private static ShipLayout? Source(string name)
        {
            lock (Sources)
            {
                if (!Sources.TryGetValue(name, out ShipLayout? layout))
                {
                    layout = new Fleet(MatchLoop.DataRoot()).Layout(name);
                    Sources[name] = layout;
                }

                return layout;
            }
        }

        /// <summary>
        /// The table's shots on the ship shot, each from the station it was set at carried onto her
        /// from the ship it was set on (CaptureStations): her own room or deck of its kind, and the
        /// people with it, clear of what stands there; her deck lights' shots from her own lights.
        /// On the ship it was set on a shot is as it was. They were the steamer's on every ship,
        /// so on the others half of them looked at the sea or into a wall (#230).
        /// </summary>
        private static List<Shot> Restationed(List<Shot> shots, ShipLayout layout)
        {
            Dictionary<string, CaptureStations> movers = new Dictionary<string, CaptureStations>();
            List<DeckLightPlaces.Light>? lights = null;
            List<Shot> moved = new List<Shot>(shots.Count);
            foreach (Shot shot in shots)
            {
                string from = Array.Exists(TitanicShots, begins => shot.Name.StartsWith(begins, StringComparison.Ordinal))
                    ? "titanic"
                    : Array.Exists(FreighterShots, begins => shot.Name.StartsWith(begins, StringComparison.Ordinal)) ? "freighter" : "steamer";
                foreach ((string ship, string[] set) in SetOn)
                {
                    from = Array.Exists(set, begins => shot.Name.StartsWith(begins, StringComparison.Ordinal)) ? ship : from;
                }

                if (shot.Spawn >= 0 || layout.ResourceName == from || layout.ResourceName.Length == 0)
                {
                    moved.Add(shot);
                    continue;
                }

                if (Array.Exists(DuskShots, begins => shot.Name.StartsWith(begins, StringComparison.Ordinal)))
                {
                    lights ??= DeckLightPlaces.All(layout, 1.0);
                    moved.Add(Lit(shot, layout, lights) ?? shot);
                    continue;
                }

                if (!movers.TryGetValue(from, out CaptureStations? mover))
                {
                    ShipLayout? source = Source(from);
                    if (source == null)
                    {
                        moved.Add(shot);
                        continue;
                    }

                    mover = new CaptureStations(source, layout, Berths(layout).Keys);
                    movers[from] = mover;
                }

                if (!shot.Aboard)
                {
                    moved.Add(shot.Moved(mover.Off(shot.Feet), shot.YawDeg, shot.PitchDeg, shot.People, false));
                    continue;
                }

                CaptureStations.Moved station = mover.Aboard(shot.Feet);
                if (!station.Found)
                {
                    moved.Add(shot);
                    continue;
                }

                Vec3 eye = mover.Eye(station, shot.Feet, shot.YawDeg);
                SeatFigures.Staged[]? people = null;
                if (shot.People != null)
                {
                    people = new SeatFigures.Staged[shot.People.Length];
                    List<Vec3> stood = new List<Vec3>();
                    for (int at = 0; at < people.Length; at++)
                    {
                        SeatFigures.Staged one = shot.People[at];
                        Vec3 feet = mover.Person(one.Feet, shot.Feet, station, eye, shot.YawDeg, stood, one.Move == FigureMove.Fall || one.Move == FigureMove.Swim || one.Move == FigureMove.Tread);
                        stood.Add(feet);
                        people[at] = new SeatFigures.Staged(feet, one.FacingDeg, one.Move, one.Share, one.Look, one.Charge, one.Moving, one.Bonuses);
                    }
                }

                moved.Add(shot.Moved(eye, shot.YawDeg, shot.PitchDeg, people, true));
            }

            return moved;
        }

        /// <summary>
        /// A deck light's shot from a light of hers of its kind: the door lamps to starboard and to
        /// port from her deck before them, one close to, her stern light and her sidelights from
        /// off her; null where she has no such light.
        /// </summary>
        private static Shot? Lit(Shot shot, ShipLayout layout, List<DeckLightPlaces.Light> lights)
        {
            string number = shot.Name.Substring(0, shot.Name.IndexOf('_'));
            DeckLightPlaces.Kind kind = number == "136" ? DeckLightPlaces.Kind.Stern
                : number == "137" ? DeckLightPlaces.Kind.Starboard
                : number == "139" ? DeckLightPlaces.Kind.Port : DeckLightPlaces.Kind.Door;
            double side = number == "135" ? -1.0 : 1.0;
            DeckLightPlaces.Light? found = null;
            foreach (DeckLightPlaces.Light light in lights)
            {
                if (light.Kind != kind || (kind == DeckLightPlaces.Kind.Door && Math.Sign(light.Glass.Z) != (int)side && Math.Abs(light.Glass.Z) > 0.5))
                {
                    continue;
                }

                // Of her door lamps the one furthest to its side; of the rest, the first.
                if (found == null || (kind == DeckLightPlaces.Kind.Door && light.Glass.Z * side > found.Value.Glass.Z * side))
                {
                    found = light;
                }
            }

            if (found == null)
            {
                return null;
            }

            DeckLightPlaces.Light lamp = found.Value;
            Vec3 outward = new Vec3(lamp.Out.X, 0.0, lamp.Out.Z);
            outward = outward.Length() < 1e-6 ? new Vec3(0.0, 0.0, side) : outward.Normalized();
            if (kind == DeckLightPlaces.Kind.Door)
            {
                // From her deck before the door, looking back up at the lamp over it.
                double reach = number == "138" ? LampClose : LampFrom;
                Vec3 stand = lamp.Glass + (outward * reach);
                double deck = lamp.Glass.Y - 2.2;
                foreach (ShipPlatform platform in layout.Platforms)
                {
                    if (platform.Area.HasPoint(new Vec2(stand.X, stand.Z)) && platform.Height < lamp.Glass.Y && platform.Height > deck - 1.0)
                    {
                        deck = Math.Max(deck, platform.Height);
                    }
                }

                Vec3 feet = new Vec3(stand.X, deck, stand.Z);
                Vec3 look = lamp.Glass - (feet + new Vec3(0.0, MatchView.EyeHeight, 0.0));
                double pitch = SimMath.RadToDeg(Math.Atan2(look.Y, Math.Sqrt((look.X * look.X) + (look.Z * look.Z))));
                return shot.Moved(feet, Yaw(look), pitch, null, true);
            }

            // From off her, a little over the light, looking back at it with her beside it: a station
            // of her space, so it keeps to her as she rides.
            Vec3 off = lamp.Glass + (outward * LightOff) + new Vec3(0.0, 2.0, 0.0);
            Vec3 back = lamp.Glass - off;
            double down = SimMath.RadToDeg(Math.Atan2(back.Y, Math.Sqrt((back.X * back.X) + (back.Z * back.Z))));
            return shot.Moved(off, Yaw(back), down, null, true);
        }

        private static List<Shot> Placed(ShipLayout layout, SinkSchedule? schedule)
        {
            List<Shot> placed = new List<Shot>();
            if (layout.Structure != null)
            {
                foreach (ShipFitting fitting in layout.Structure.Fittings)
                {
                    if (fitting.Kind != ShipFitting.FittingKind.Lifeboat)
                    {
                        continue;
                    }

                    // The boat as BoatFittings dresses it: a box at the station whose outer side is
                    // the edge of the deck it stands on — not the first box as long there, which
                    // stood the shot in her hold against her plating.
                    ShipBlocker? boat = layout.Blockers.Find(blocker => BoatFittings.IsBoat(layout, blocker)
                        && blocker.Area.Position.X <= fitting.X && fitting.X <= blocker.Area.End.X
                        && Math.Sign(blocker.Area.GetCenter().Y) == fitting.Side);
                    if (boat == null)
                    {
                        continue;
                    }

                    Vec2 middle = boat.Area.GetCenter();
                    double side = fitting.Side;
                    Vec3 beside = new Vec3(boat.Area.End.X + 3.0, boat.Bottom, middle.Y - (side * 0.6));
                    placed.Add(new Shot("70_a_boat_at_her_station", false, beside, Yaw(new Vec3(middle.X, boat.Bottom + 1.0, middle.Y) - beside), 4.0));
                    Vec3 off = new Vec3(middle.X - 30.0, boat.Bottom + 3.0, middle.Y + (side * 34.0));
                    placed.Add(new Shot("71_her_boats_from_off_her", false, off, Yaw(new Vec3(middle.X, boat.Bottom, middle.Y) - off), -4.0));
                    break;
                }
            }

            ShipBlocker? mast = layout.Blockers.Find(blocker => blocker.Shape == ShipBlocker.BlockerShape.Cylinder
                && blocker.Radius < ShipDrawing.FunnelRadius && blocker.Top - blocker.Bottom > 5.0 && blocker.Name.Length == 0);
            if (mast != null)
            {
                double back = Math.Max(5.0, 0.6 * (mast.Top - mast.Bottom));
                placed.Add(new Shot("72_her_mast", false, new Vec3(mast.Centre.X - back, mast.Bottom, mast.Centre.Y + 1.5), -10.0, 42.0));
            }

            ShipBlocker? funnel = layout.Blockers.Find(blocker => blocker.Shape == ShipBlocker.BlockerShape.Cylinder
                && blocker.Radius >= ShipDrawing.FunnelRadius && blocker.Name.Length == 0);
            if (funnel != null)
            {
                double back = funnel.Radius + Math.Max(6.0, 0.8 * (funnel.Top - funnel.Bottom));
                Vec3 feet = new Vec3(funnel.Centre.X - back, funnel.Bottom, funnel.Centre.Y + 2.5);
                Vec3 at = new Vec3(funnel.Centre.X, funnel.Bottom, funnel.Centre.Y);
                placed.Add(new Shot("73_her_funnel", false, feet, Yaw(at - feet), 34.0));
            }

            ShipBlocker? vent = layout.Blockers.Find(blocker => blocker.Shape == ShipBlocker.BlockerShape.Cylinder
                && blocker.Radius < ShipDrawing.FunnelRadius && blocker.Top - blocker.Bottom <= 5.0 && blocker.Name.Length == 0);
            if (vent != null)
            {
                Vec3 feet = new Vec3(vent.Centre.X + 4.0, vent.Bottom, vent.Centre.Y + 2.0);
                Vec3 at = new Vec3(vent.Centre.X, vent.Bottom, vent.Centre.Y);
                placed.Add(new Shot("74_a_ventilator", false, feet, Yaw(at - feet), 4.0));
            }

            if (layout.Structure != null && layout.Structure.Sections.Count > 1)
            {
                SternGear? gear = SternGear.Of(layout, HullShape.Of(layout));
                if (gear != null)
                {
                    Vec3 hub = new Vec3(gear.HubAt.X, gear.HubAt.Y, 0.0);
                    double off = Math.Max(3.0, 1.6 * Math.Max(gear.Screw, 1.0));
                    Vec3 feet = new Vec3(hub.X - off, hub.Y - 1.6, off);
                    placed.Add(new Shot("75_her_stern_gear", false, feet, Yaw(hub - feet), 0.0));
                }

                HullSection last = layout.Structure.Sections[layout.Structure.Sections.Count - 1];
                double bow = last.X - (last.Length * 0.5);
                Vec3 ahead = new Vec3(bow + 14.0, layout.Structure.WaterlineY + 3.0, 16.0);
                Vec3 hawse = new Vec3(bow, layout.Structure.WaterlineY + 3.0, 0.0);
                placed.Add(new Shot("76_her_bow", false, ahead, Yaw(hawse - ahead), 2.0));
            }

            Rigged(layout, placed);
            Ended(layout, placed);
            Furnished(layout, placed);
            Dressed(layout, placed);
            Decked(layout, placed);
            Machined(layout, placed);
            Piped(layout, placed);
            Lowered(layout, placed);
            Cabined(layout, placed);
            Corridored(layout, placed);
            Propped(layout, placed);
            Saloons(layout, placed);
            Served(layout, placed);
            Fixed(layout, placed);
            if (schedule != null)
            {
                Fired(layout, schedule, placed);
            }

            return placed;
        }

        /// <summary>
        /// Her ends as drawn (HullShape: faired, her counter cut up under her decks): her stern
        /// off her starboard quarter and her stem off her starboard bow, low over the sea and
        /// as far off as her breadth asks; and her stern again late.
        /// </summary>
        private static void Ended(ShipLayout layout, List<Shot> placed)
        {
            if (layout.Structure == null || layout.Structure.Sections.Count < 2)
            {
                return;
            }

            HullShape shell = HullShape.Of(layout);
            double breadth = 0.0;
            foreach (HullSection section in layout.Structure.Sections)
            {
                foreach (Vec2 point in section.Outline)
                {
                    breadth = Math.Max(breadth, Math.Abs(point.X));
                }
            }

            double off = Math.Max(9.0, 2.5 * breadth);
            double low = layout.Structure.WaterlineY + 1.0;
            double stern = shell.Stations[0];
            double stem = shell.Stations[shell.Stations.Count - 1];
            Vec3 quarter = new Vec3(stern - off, low, off * 0.8);
            placed.Add(new Shot("1260_her_stern_off_her_quarter", false, quarter, Yaw(new Vec3(stern + 1.0, low, 0.0) - quarter), 3.0));
            Vec3 bow = new Vec3(stem + off, low, off * 0.8);
            placed.Add(new Shot("1261_her_stem_off_her_bow", false, bow, Yaw(new Vec3(stem - 1.0, low, 0.0) - bow), 3.0));

            // Her stern again late, as her cells aft flood: no water of theirs past her counter (InnerWater).
            placed.Add(new Shot("1262_her_stern_off_her_quarter_late", true, quarter, Yaw(new Vec3(stern + 1.0, low, 0.0) - quarter), 3.0));
        }

        /// <summary>
        /// Shots of a ship under sail's rig (SailRig): up her mainmast's yards and her
        /// foremast's from her deck, her shrouds and ratlines up from her rail, out along her
        /// bowsprit from her forecastle, her spanker from her poop, and the whole of her off her
        /// starboard beam and her port bow.
        /// </summary>
        private static void Rigged(ShipLayout layout, List<Shot> placed)
        {
            if (!SailRig.UnderSail(layout))
            {
                return;
            }

            List<ShipBlocker> masts = SailRig.Masts(layout);
            ShipBlocker main = masts[masts.Count > 2 ? masts.Count - 2 : masts.Count - 1];
            ShipBlocker fore = masts[masts.Count - 1];
            ShipBlocker mizzen = masts[0];
            double breadth = SailRig.HalfBreadth(layout, null, main.Centre.X);
            Vec3 deck = new Vec3(main.Centre.X - 3.0, main.Bottom, main.Centre.Y + 3.3);
            placed.Add(new Shot("1250_her_rig_from_her_deck", false, deck, Yaw(new Vec3(fore.Centre.X, 0.0, fore.Centre.Y) - deck), 38.0));
            double middle = (mizzen.Centre.X + fore.Centre.X) * 0.5;
            placed.Add(new Shot("1251_her_rig_off_her_beam", false, new Vec3(middle, 3.0, 75.0), Yaw(new Vec3(0.0, 0.0, -1.0)), 9.0));
            Vec3 rail = new Vec3(main.Centre.X - 4.0, main.Bottom, main.Centre.Y + breadth - 1.2);
            placed.Add(new Shot("1252_her_shrouds_and_ratlines", false, rail, Yaw(new Vec3(main.Centre.X, 0.0, main.Centre.Y + breadth) - rail), 32.0));
            ShipPlatform? forecastle = null;
            foreach (ShipPlatform platform in layout.Platforms)
            {
                if (forecastle == null || platform.Area.End.X > forecastle.Area.End.X)
                {
                    forecastle = platform;
                }
            }

            if (forecastle != null)
            {
                Vec3 bow = new Vec3(forecastle.Area.End.X - 3.0, forecastle.Height, forecastle.Area.GetCenter().Y + 0.6);
                placed.Add(new Shot("1253_out_along_her_bowsprit", false, bow, 0.0, 8.0));
            }

            ShipPlatform? poop = null;
            foreach (ShipPlatform platform in layout.Platforms)
            {
                if (platform.Area.Position.X < mizzen.Centre.X && platform.Area.HasPoint(new Vec2(mizzen.Centre.X - 4.0, mizzen.Centre.Y + 2.0)) && (poop == null || platform.Height > poop.Height))
                {
                    poop = platform;
                }
            }

            Vec3 aft = new Vec3(mizzen.Centre.X - 4.0, poop != null ? poop.Height : mizzen.Bottom, mizzen.Centre.Y + 2.0);
            placed.Add(new Shot("1254_her_spanker_from_her_poop", false, aft, Yaw(new Vec3(mizzen.Centre.X, 0.0, mizzen.Centre.Y) - aft), 30.0));
            placed.Add(new Shot("1255_her_rig_off_her_port_bow", false, new Vec3(fore.Centre.X + 45.0, 4.0, -45.0), 6.0));

            // Her lines (HullShape.Sail): her counter off her starboard quarter, her clipper
            // stem and head off her starboard bow, low over the sea, and the whole of her side.
            if (layout.Structure != null && layout.Structure.Sections.Count > 1)
            {
                HullShape shell = HullShape.Of(layout);
                double low = layout.Structure.WaterlineY + 1.0;
                double stern = shell.Stations[0];
                double stem = shell.Stations[shell.Stations.Count - 1];
                Vec3 quarter = new Vec3(stern - 9.0, low, 7.0);
                placed.Add(new Shot("1256_her_counter", false, quarter, Yaw(new Vec3(stern, 0.0, 0.0) - quarter), 4.0));
                Vec3 bowOff = new Vec3(stem + 9.0, low, 7.0);
                placed.Add(new Shot("1257_her_clipper_bow", false, bowOff, Yaw(new Vec3(stem, 0.0, 0.0) - bowOff), 4.0));
                placed.Add(new Shot("1258_her_lines_off_her_beam", false, new Vec3((stern + stem) * 0.5, low, 40.0), -90.0, 4.0));
            }
        }

        /// <summary>
        /// Shots of her passages and corridors (CorridorFittings): down the longest first-class
        /// corridor from one end, down the longest passage, and the first sign over a doorway
        /// out of a passage, from a couple of metres before it.
        /// </summary>
        private static void Corridored(ShipLayout layout, List<Shot> placed)
        {
            RoomWalls walls = new RoomWalls(layout);
            RoomKind[] kinds = walls.Kinds;
            foreach ((string name, RoomKind kind) in new[] { ("410_a_first_class_corridor", RoomKind.FirstCorridor), ("411_a_passage", RoomKind.Passage) })
            {
                ShipRoom? longest = null;
                for (int index = 0; index < kinds.Length; index++)
                {
                    ShipRoom room = layout.Rooms[index];
                    double length = Math.Max(room.Area.Size.X, room.Area.Size.Y);
                    if (kinds[index] == kind && (longest == null || length > Math.Max(longest.Area.Size.X, longest.Area.Size.Y)))
                    {
                        longest = room;
                    }
                }

                if (longest == null)
                {
                    continue;
                }

                Rect2 area = longest.Area;
                bool alongX = area.Size.X >= area.Size.Y;
                Vec2 middle = area.GetCenter();
                Vec2 way = alongX ? new Vec2(1.0, 0.0) : new Vec2(0.0, 1.0);
                double half = Math.Max(area.Size.X, area.Size.Y) * 0.5;
                for (double back = half - 0.6; back > 0.5; back -= 0.5)
                {
                    Vec2 spot = middle - (way * back);
                    if (walls.Clear(new Rect2(spot, Vec2.Zero).Grow(0.3), longest.FloorHeight + 0.05, longest.FloorHeight + 1.9))
                    {
                        Vec3 feet = new Vec3(spot.X, longest.FloorHeight, spot.Y);
                        placed.Add(new Shot(name, false, feet, Yaw(new Vec3(way.X, 0.0, way.Y)), 2.0));
                        break;
                    }
                }
            }

            ModelKit? kit = null;
            foreach (ModelKit found in Resources.FindObjectsOfTypeAll<ModelKit>())
            {
                kit = found;
            }

            SignFont? font = kit != null ? kit.Letters : null;
            if (font == null)
            {
                return;
            }

            foreach (CorridorFittings.Sign sign in CorridorFittings.Signs(walls, font, words => words))
            {
                Vec2 at = new Vec2(sign.Centre.X, sign.Centre.Z) + (sign.Normal * 2.2);
                if (sign.Room.Area.HasPoint(at) && walls.Clear(new Rect2(at, Vec2.Zero).Grow(0.3), sign.Room.FloorHeight + 0.05, sign.Room.FloorHeight + 1.9))
                {
                    Vec3 feet = new Vec3(at.X, sign.Room.FloorHeight, at.Y);
                    double rise = Math.Atan2(sign.Centre.Y - sign.Room.FloorHeight - 1.6, 2.2) * 180.0 / Math.PI;
                    placed.Add(new Shot("412_a_door_sign", false, feet, Yaw(new Vec3(-sign.Normal.X, 0.0, -sign.Normal.Y)), rise));
                    break;
                }
            }
        }

        /// <summary>How many berths each room of hers has slung, folded or stood (CabinFittings); a room with none is not in it.</summary>
        private static Dictionary<ShipRoom, int> Berths(ShipLayout layout)
        {
            Dictionary<ShipRoom, int> berths = new Dictionary<ShipRoom, int>();
            foreach (CabinFittings.Placed part in CabinFittings.Placements(layout, ShipDrawing.Indoors(layout)))
            {
                if (part.Part == FurnitureFittings.Berth || part.Part == CabinFittings.Folded)
                {
                    berths[part.Room] = (berths.TryGetValue(part.Room, out int count) ? count : 0) + 1;
                }
            }

            return berths;
        }

        /// <summary>
        /// Shots of the rooms people sleep in (CabinFittings), where she has any: the first cabin
        /// below her main deck, the first too narrow for furniture, a first-class stateroom, a
        /// third-class room with its upper berths and the block with the most berths; each from the
        /// clear spot of its floor furthest from its middle, looking across it.
        /// </summary>
        private static void Cabined(ShipLayout layout, List<Shot> placed)
        {
            RoomWalls walls = new RoomWalls(layout);
            RoomKind[] kinds = walls.Kinds;

            // A room that took no berth is no cabin to shoot.
            Dictionary<ShipRoom, int> berths = Berths(layout);

            int most = -1;
            for (int index = 0; index < kinds.Length; index++)
            {
                if (kinds[index] == RoomKind.Berths && berths.TryGetValue(layout.Rooms[index], out int count)
                    && (most == -1 || count > berths[layout.Rooms[most]]))
                {
                    most = index;
                }
            }

            (string Name, Func<int, bool> Wanted)[] wanted =
            {
                ("400_a_cabin", index => kinds[index] == RoomKind.Steerage && berths.ContainsKey(layout.Rooms[index])),
                ("401_a_deckhouse_cabin", index => kinds[index] == RoomKind.Cuddy && berths.ContainsKey(layout.Rooms[index])),
                ("402_a_first_class_stateroom", index => kinds[index] == RoomKind.Cabin && layout.Rooms[index].Name.StartsWith("three-berth first-class stateroom")
                    && CabinFittings.Berths(walls, layout.Rooms[index], CabinFittings.UpperBottom).Count > 0),
                ("403_a_third_class_room", index => kinds[index] == RoomKind.Cabin && layout.Rooms[index].Name.Contains("third-class room")
                    && CabinFittings.Berths(walls, layout.Rooms[index], CabinFittings.UpperBottom).Count > 1),
                ("404_a_block_of_berths", index => index == most),
            };
            foreach ((string name, Func<int, bool> want) in wanted)
            {
                for (int index = 0; index < layout.Rooms.Count; index++)
                {
                    if (want(index) && AcrossRoom(walls, layout.Rooms[index], name, placed))
                    {
                        break;
                    }
                }
            }
        }

        /// <summary>
        /// Shots of her props as their models (PropModels): the first crate of cargo and the
        /// first laid table with its chairs, each from a clear spot a couple of metres off it,
        /// looking down at it.
        /// </summary>
        private static void Propped(ShipLayout layout, List<Shot> placed)
        {
            RoomWalls walls = new RoomWalls(layout);
            foreach ((string name, string kind) in new[] { ("720_a_crate_of_cargo", "cargo"), ("721_a_laid_table_and_its_chairs", "dining_table") })
            {
                foreach (ShipProp prop in layout.Props)
                {
                    if (prop.Kind != kind || !Off(walls, prop, name, placed))
                    {
                        continue;
                    }

                    break;
                }
            }
        }

        /// <summary>A shot of a prop from the first clear spot round it a couple of metres off, looking down at it; false where there is none.</summary>
        private static bool Off(RoomWalls walls, ShipProp prop, string name, List<Shot> placed)
        {
            for (int turn = 0; turn < 8; turn++)
            {
                double angle = (Math.PI / 4.0 * turn) + (Math.PI / 8.0);
                Vec3 feet = prop.Pos + new Vec3(Math.Cos(angle) * 2.2, 0.0, Math.Sin(angle) * 2.2);
                if (walls.Clear(new Rect2(new Vec2(feet.X, feet.Z), Vec2.Zero).Grow(0.3), feet.Y + 0.05, feet.Y + 1.9)
                    && walls.Layout.Platforms.Exists(deck => Math.Abs(deck.Height - feet.Y) < 0.05 && deck.Contains(feet.X, feet.Z)))
                {
                    placed.Add(new Shot(name, false, feet, Yaw(prop.Pos - feet), -28.0));
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Shots of a liner's dining saloons, public rooms and landings (PublicFittings): across
        /// the largest of her first-class dining saloon, lounge, smoking room and café, and
        /// before the first bookcase of her reading room, the carved clock panel of a landing,
        /// a chandelier of a landing and the boat deck's dome from under it.
        /// </summary>
        private static void Saloons(ShipLayout layout, List<Shot> placed)
        {
            RoomWalls walls = new RoomWalls(layout);
            List<PublicFittings.Placed> parts = PublicFittings.Placements(layout, ShipDrawing.Indoors(layout));
            if (parts.Count == 0)
            {
                return;
            }

            foreach ((string name, string room) in new[]
            {
                ("701_her_first_class_lounge", "first-class lounge"),
                ("702_her_first_class_smoking_room", "first-class smoking room"), ("706_her_verandah_cafe", "verandah café"),
                ("707_a_second_class_dining_saloon", "second-class dining saloon"),
            })
            {
                List<ShipRoom> rooms = new List<ShipRoom>();
                foreach (ShipRoom each in layout.Rooms)
                {
                    if (each.Name.StartsWith(room, StringComparison.Ordinal))
                    {
                        rooms.Add(each);
                    }
                }

                rooms.Sort((a, b) => (b.Area.Size.X * b.Area.Size.Y).CompareTo(a.Area.Size.X * a.Area.Size.Y));
                foreach (ShipRoom each in rooms)
                {
                    if (AcrossRoom(walls, each, name, placed))
                    {
                        break;
                    }
                }
            }

            foreach ((string name, string part, string room, double height) in new[]
            {
                ("700_her_first_class_dining_saloons_pilasters", PublicFittings.Capital, "first-class dining saloon", 1.8),
                ("703_the_reading_rooms_bookcases", PublicFittings.Bookcase, "reading", 1.4),
                ("704_a_landings_clock_panel", PublicFittings.ClockPanel, "grand staircase", 1.6),
                ("705_a_landings_chandelier", PublicFittings.Chandelier, "grand staircase", double.NaN),
                ("708_the_dome_over_her_boat_deck_landing", PublicFittings.Dome, "boat deck", double.NaN),
            })
            {
                foreach (PublicFittings.Placed each in parts)
                {
                    if (each.Part == part && each.Room.Name.Contains(room) && Before(walls, each, name, height, placed))
                    {
                        break;
                    }
                }
            }
        }

        /// <summary>
        /// Shots of her baths, her squash court, her rooms of service and her wheelhouse
        /// (ServiceFittings): across her swimming bath, her
        /// squash court, her galley and her gymnasium, across her wheelhouse on any ship, and before her wheel and a niche of her Turkish bath.
        /// </summary>
        private static void Served(ShipLayout layout, List<Shot> placed)
        {
            RoomWalls walls = new RoomWalls(layout);

            // Across her wheelhouse, on every ship that has one: glazed all round, lit by the day (#176).
            RoomKind[] kinds = walls.Kinds;
            for (int index = 0; index < kinds.Length; index++)
            {
                if (kinds[index] == RoomKind.Helm && AcrossRoom(walls, layout.Rooms[index], "716_her_wheelhouse", placed))
                {
                    break;
                }
            }

            List<ServiceFittings.Placed> parts = ServiceFittings.Placements(layout, ShipDrawing.Indoors(layout));
            if (parts.Count == 0)
            {
                return;
            }

            foreach ((string name, string room) in new[]
            {
                ("711_her_swimming_bath", "swimming bath"),
                ("712_her_squash_court", "squash court"), ("713_her_galley", "galley"), ("715_her_gymnasium", "gymnasium"),
            })
            {
                List<ShipRoom> rooms = new List<ShipRoom>();
                foreach (ShipRoom each in layout.Rooms)
                {
                    if (each.Name == room)
                    {
                        rooms.Add(each);
                    }
                }

                rooms.Sort((a, b) => (b.Area.Size.X * b.Area.Size.Y).CompareTo(a.Area.Size.X * a.Area.Size.Y));
                foreach (ShipRoom each in rooms)
                {
                    if (AcrossRoom(walls, each, name, placed))
                    {
                        break;
                    }
                }
            }

            foreach (ServiceFittings.Placed each in parts)
            {
                if (each.Part == ServiceFittings.Wheel && Before(walls, each.Room, each.Place, "714_her_wheel", 1.1, placed))
                {
                    break;
                }
            }

            foreach (ServiceFittings.Placed each in parts)
            {
                if (each.Part == ServiceFittings.Niche && Before(walls, each.Room, each.Place, "710_her_turkish_baths_niches", 1.0, placed))
                {
                    break;
                }
            }
        }

        /// <summary>
        /// A shot of a part set down in a room: one on a wall from a few metres before it, looking
        /// at it so high over the floor; one hung overhead (height NaN) from a few metres off it,
        /// looking up at it — from a clear spot of the room's floor; false where it has none.
        /// </summary>
        private static bool Before(RoomWalls walls, PublicFittings.Placed part, string name, double height, List<Shot> placed)
        {
            return Before(walls, part.Room, part.Place, name, height, placed);
        }

        private static bool Before(RoomWalls walls, ShipRoom room, Matrix4x4 place, string name, double height, List<Shot> placed)
        {
            Vec3 at = Axes.ToSim((Vector3)place.GetColumn(3));
            Vec3 front = Axes.ToSim(-(Vector3)place.GetColumn(2)).Normalized();
            bool overhead = double.IsNaN(height);
            Vec2 ahead = overhead ? (room.Area.GetCenter() - new Vec2(at.X, at.Z)) : new Vec2(front.X, front.Z);
            ahead = ahead.Length() < 0.1 ? new Vec2(1.0, 0.0) : ahead * (1.0 / ahead.Length());
            for (double off = overhead ? 2.5 : 3.5; off >= 1.5; off -= 0.25)
            {
                Vec2 spot = new Vec2(at.X, at.Z) + (ahead * off);
                if (!room.Area.Grow(-0.3).HasPoint(spot) || !walls.Clear(new Rect2(spot, Vec2.Zero).Grow(0.3), room.FloorHeight + 0.05, room.FloorHeight + 1.9))
                {
                    continue;
                }

                // Nothing stands between the eye and the part at the eye's height: no wall of a casing, no stair up or down.
                bool seen = true;
                for (double along = 0.4; along < off - 0.2 && seen; along += 0.05)
                {
                    Vec2 between = new Vec2(at.X, at.Z) + (ahead * along);
                    seen = walls.Clear(new Rect2(between, Vec2.Zero).Grow(0.05), room.FloorHeight + 1.3, room.FloorHeight + 1.7)
                        && !walls.OverARamp(new Rect2(between, Vec2.Zero).Grow(0.05), room.FloorHeight + 0.3, room.FloorHeight + 2.5);
                }

                if (!seen)
                {
                    continue;
                }

                Vec3 feet = new Vec3(spot.X, room.FloorHeight, spot.Y);
                double target = overhead ? at.Y - 0.2 : room.FloorHeight + height;
                double pitch = SimMath.RadToDeg(Math.Atan2(target - (room.FloorHeight + 1.6), off));
                placed.Add(new Shot(name, false, feet, Yaw(new Vec3(at.X - spot.X, 0.0, at.Z - spot.Y)), pitch));
                return true;
            }

            return false;
        }

        /// <summary>A shot across a room from the clear spot of its floor furthest from its middle, looking a little past its middle; false where it has none.</summary>
        private static bool AcrossRoom(RoomWalls walls, ShipRoom room, string name, List<Shot> placed)
        {
            Rect2 area = room.Area;
            Vec2 middle = area.GetCenter();
            Vec2? best = null;
            for (double x = area.Position.X + 0.35; x <= area.End.X - 0.35; x += 0.1)
            {
                for (double z = area.Position.Y + 0.35; z <= area.End.Y - 0.35; z += 0.1)
                {
                    Vec2 spot = new Vec2(x, z);
                    if ((best == null || spot.DistanceTo(middle) > best.Value.DistanceTo(middle))
                        && walls.Clear(new Rect2(spot, Vec2.Zero).Grow(0.3), room.FloorHeight + 0.05, room.FloorHeight + 1.9))
                    {
                        best = spot;
                    }
                }
            }

            if (best == null || best.Value.DistanceTo(middle) < 0.4)
            {
                return false;
            }

            Vec3 feet = new Vec3(best.Value.X, room.FloorHeight, best.Value.Y);
            Vec3 at = new Vec3(middle.X, room.FloorHeight, middle.Y);
            placed.Add(new Shot(name, false, feet, Yaw(at - feet), 4.0));
            return true;
        }

        /// <summary>
        /// Shots of the first of her furnaces' fires the sea puts out (Furnaces), where she has
        /// any: from a couple of metres out in its stokehold, looking at its front — early and
        /// burning, as the water dims it, and just out, its steam puffing.
        /// </summary>
        private static void Fired(ShipLayout layout, SinkSchedule schedule, List<Shot> placed)
        {
            List<Furnaces.Fire> fires = Furnaces.Of(layout);
            HashSet<Furnaces.Fire> tried = new HashSet<Furnaces.Fire>();
            for (int tick = 0; tick <= schedule.EndTick() && fires.Count != 0; tick += Ticks.Rate / 2)
            {
                ShipPose pose = schedule.PoseAt(tick);
                if (!SinkingFx.Whole(pose))
                {
                    return;
                }

                foreach (Furnaces.Fire fire in fires)
                {
                    if (tried.Contains(fire) || Furnaces.Burning(pose, fire.Grate) > 0.0)
                    {
                        continue;
                    }

                    tried.Add(fire);

                    int dim = tick;
                    while (dim > 0 && Furnaces.Burning(schedule.PoseAt(dim - (Ticks.Rate / 2)), fire.Grate) < 0.6)
                    {
                        dim -= Ticks.Rate / 2;
                    }

                    // From the aisle a little to one side of it, looking down at the plates before
                    // it, where its light falls; else from straight out of it.
                    Vec2 side = new Vec2(-fire.Out.Z, fire.Out.X);
                    foreach ((double off, double aside) in new[] { (2.2, 1.3), (2.2, -1.3), (1.8, 1.0), (1.8, -1.0), (2.4, 0.0), (2.0, 0.0), (1.6, 0.0), (1.2, 0.0) })
                    {
                        Vec2 spot = new Vec2(fire.Mouth.X + (fire.Out.X * off), fire.Mouth.Z + (fire.Out.Z * off)) + (side * aside);
                        if (fire.Room.Area.Grow(-0.3).HasPoint(spot) && ClearIn(layout, fire.Room, spot))
                        {
                            Vec3 feet = new Vec3(spot.X, fire.Room.FloorHeight, spot.Y);
                            Vec3 at = new Vec3(fire.Mouth.X + (fire.Out.X * 0.6), fire.Room.FloorHeight + 0.6, fire.Mouth.Z + (fire.Out.Z * 0.6));
                            Vec3 way = at - (feet + new Vec3(0.0, 1.6, 0.0));
                            double yaw = Yaw(way);
                            double pitch = SimMath.RadToDeg(Math.Atan2(way.Y, Math.Sqrt((way.X * way.X) + (way.Z * way.Z))));
                            placed.Add(new Shot("500_a_stokehold_by_its_fires", false, feet, yaw, pitch, EarlySeconds));
                            placed.Add(new Shot("501_a_fire_the_water_dims", false, feet, yaw, pitch, Math.Max(EarlySeconds + 1.0, dim / (double)Ticks.Rate)));
                            placed.Add(new Shot("502_a_fire_out_in_its_steam", false, feet, yaw, pitch, Math.Max(EarlySeconds + 2.0, (tick / (double)Ticks.Rate) + 0.6)));
                            return;
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Shots of her shaft tunnel, her steering gear, her chain locker, her largest hold and a
        /// ferry's vehicle deck, where she has them: from the clear spot of the room nearest one
        /// end of its length, looking along it.
        /// </summary>
        private static void Lowered(ShipLayout layout, List<Shot> placed)
        {
            RoomKind[] kinds = RoomKinds.Of(layout);
            (RoomKind Kind, string Name)[] wanted =
            {
                (RoomKind.Shaft, "210_her_shaft_tunnel"), (RoomKind.Steering, "211_her_steering_gear"), (RoomKind.Locker, "212_her_chain_locker"),
                (RoomKind.Hold, "213_a_hold"), (RoomKind.Vehicle, "214_the_car_deck"),
            };
            HashSet<ShipBlocker> lower = new HashSet<ShipBlocker>();
            LowerFittings.Drawn(layout, lower);
            foreach ((RoomKind kind, string name) in wanted)
            {
                ShipRoom? room = null;
                for (int index = 0; index < kinds.Length; index++)
                {
                    ShipRoom each = layout.Rooms[index];
                    if (kinds[index] != kind)
                    {
                        continue;
                    }

                    bool holds = kind == RoomKind.Hold || kind == RoomKind.Vehicle;
                    foreach (ShipBlocker box in lower)
                    {
                        holds = holds || (each.Area.HasPoint(box.Area.GetCenter()) && Math.Abs(box.Bottom - each.FloorHeight) < 0.05);
                    }

                    if (holds && (room == null || (kind == RoomKind.Hold && each.Area.GetArea() > room.Area.GetArea())))
                    {
                        room = each;
                    }
                }

                if (room == null)
                {
                    continue;
                }

                Rect2 area = room.Area;
                bool alongX = area.Size.X >= area.Size.Y;
                Vec2 end = alongX ? new Vec2(area.End.X - 0.8, area.GetCenter().Y) : new Vec2(area.GetCenter().X, area.End.Y - 0.8);
                Vec2? best = null;
                double nearest = double.PositiveInfinity;
                for (double x = area.Position.X + 0.4; x < area.End.X - 0.3; x += 0.25)
                {
                    for (double z = area.Position.Y + 0.4; z < area.End.Y - 0.3; z += 0.25)
                    {
                        Vec2 spot = new Vec2(x, z);
                        if (spot.DistanceTo(end) < nearest && ClearIn(layout, room, spot))
                        {
                            nearest = spot.DistanceTo(end);
                            best = spot;
                        }
                    }
                }

                if (best != null)
                {
                    Vec3 feet = new Vec3(best.Value.X, room.FloorHeight, best.Value.Y);
                    Vec3 far = alongX ? new Vec3(area.Position.X, room.FloorHeight, area.GetCenter().Y) : new Vec3(area.GetCenter().X, room.FloorHeight, area.Position.Y);
                    placed.Add(new Shot(name, false, feet, Yaw(far - feet), kind == RoomKind.Vehicle ? -8.0 : 0.0));
                }
            }
        }

        /// <summary>Whether a body stands clear at a point of a room's floor: on her deck and clear of every box by a body's breadth.</summary>
        private static bool ClearIn(ShipLayout layout, ShipRoom room, Vec2 at)
        {
            foreach (ShipBlocker blocker in layout.Blockers)
            {
                bool over = blocker.Bottom < room.FloorHeight + 1.9 && blocker.Top > room.FloorHeight + 0.05;
                bool near = blocker.Shape == ShipBlocker.BlockerShape.Box
                    ? blocker.Area.Grow(0.35).HasPoint(at)
                    : at.DistanceTo(blocker.Centre) < blocker.Radius + 0.35;
                if (over && near)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Shots of her machinery spaces (Machinery), where she has any: her first engine, the
        /// largest, from a few metres off it on her floor; the first fired end of a boiler, from
        /// its aisle; the first boilers set in a bulkhead, from across the room.
        /// </summary>
        private static void Machined(ShipLayout layout, List<Shot> placed)
        {
            bool Clear(Machinery.Space space, Vec2 at)
            {
                if (!space.Room.Area.Grow(-0.4).HasPoint(at))
                {
                    return false;
                }

                foreach (ShipBlocker blocker in layout.Blockers)
                {
                    bool over = blocker.Bottom < space.Room.FloorHeight + 1.9 && blocker.Top > space.Room.FloorHeight + 0.05;
                    bool near = blocker.Shape == ShipBlocker.BlockerShape.Box
                        ? blocker.Area.Grow(0.35).HasPoint(at)
                        : at.DistanceTo(blocker.Centre) < blocker.Radius + 0.35;
                    if (over && near)
                    {
                        return false;
                    }
                }

                return true;
            }

            List<Machinery.Space> spaces = Machinery.Of(layout);
            Machinery.Found? engine = null;
            Machinery.Space? engineRoom = null;
            foreach (Machinery.Space space in spaces)
            {
                foreach (Machinery.Found found in space.Machines)
                {
                    if (found.Piece == Machinery.Piece.Engine && (engine == null || found.Blocker.Area.GetArea() > engine.Blocker.Area.GetArea()))
                    {
                        engine = found;
                        engineRoom = space;
                    }
                }
            }

            if (engine != null && engineRoom != null)
            {
                // From the clear spot of its room on a grid nearest as far off it as it is high, looking at its middle.
                Rect2 area = engine.Blocker.Area;
                Vec2 middle = area.GetCenter();
                double height = engine.Blocker.Top - engine.Blocker.Bottom;
                double wanted = Math.Max(2.5, 0.6 * height);
                Rect2 room = engineRoom.Room.Area;
                Vec2? best = null;
                double missed = double.PositiveInfinity;
                for (double x = room.Position.X + 0.5; x < room.End.X; x += 0.5)
                {
                    for (double z = room.Position.Y + 0.5; z < room.End.Y; z += 0.5)
                    {
                        Vec2 spot = new Vec2(x, z);
                        double off = Math.Max(Math.Max(area.Position.X - x, x - area.End.X), Math.Max(area.Position.Y - z, z - area.End.Y));
                        if (off > 0.0 && Math.Abs(off - wanted) < missed && Clear(engineRoom, spot))
                        {
                            missed = Math.Abs(off - wanted);
                            best = spot;
                        }
                    }
                }

                if (best != null)
                {
                    Vec3 feet = new Vec3(best.Value.X, engineRoom.Room.FloorHeight, best.Value.Y);
                    Vec3 at = new Vec3(middle.X, engineRoom.Room.FloorHeight, middle.Y);
                    double distance = best.Value.DistanceTo(middle);
                    double rise = Math.Min(30.0, Math.Atan2((0.55 * height) - 1.6, distance) * 180.0 / Math.PI);
                    placed.Add(new Shot("200_her_engine", false, feet, Yaw(at - feet), rise));
                }
            }

            foreach (Machinery.Space space in spaces)
            {
                Machinery.Found? boiler = space.Machines.Find(found => found.Piece == Machinery.Piece.Boiler && found.Fired.Count > 0);
                if (boiler == null)
                {
                    continue;
                }

                Rect2 area = boiler.Blocker.Area;
                Vec2 end = boiler.Fired[0];
                double half = Math.Abs(end.Dot(area.Size)) * 0.5;
                double breadth = Math.Abs(new Vec2(-end.Y, end.X).Dot(area.Size));
                foreach (double off in new[] { 2.6, 2.2, 1.6 })
                {
                    Vec2 spot = area.GetCenter() + (end * (half + off)) + (new Vec2(-end.Y, end.X) * (breadth * 0.5));
                    if (Clear(space, spot))
                    {
                        Vec3 feet = new Vec3(spot.X, space.Room.FloorHeight, spot.Y);
                        Vec3 at = new Vec3(area.GetCenter().X, space.Room.FloorHeight, area.GetCenter().Y);
                        placed.Add(new Shot("201_a_boiler_front", false, feet, Yaw(at - feet), 4.0));
                        break;
                    }
                }

                break;
            }

            foreach (Machinery.Space space in spaces)
            {
                if (space.Boilers.Count == 0)
                {
                    continue;
                }

                RoomSides.Side side = space.Boilers[0].Side;
                foreach (double off in new[] { 3.0, 2.2, 1.5, 4.0 })
                {
                    Vec3 at = side.At(side.Middle, 0.0);
                    Vec3 from = side.At(side.Middle - 0.6, 0.0, off);
                    if (Clear(space, new Vec2(from.X, from.Z)))
                    {
                        placed.Add(new Shot("202_boilers_in_a_bulkhead", false, from, Yaw(at - from), 6.0));
                        break;
                    }
                }

                break;
            }
        }

        /// <summary>
        /// Shots of her steam pipes, her turbine and her gratings (SteamLines, EngineGratings),
        /// where she has any: a liner's main overhead from a boiler room's floor beside it,
        /// looking aft along it; the first pipe up a bulkhead from across its room; her turbine
        /// from a few metres off it; a gallery's grating from on it, looking down.
        /// </summary>
        private static void Piped(ShipLayout layout, List<Shot> placed)
        {
            List<SteamLines.Route> routes = SteamLines.Routes(layout);
            List<Machinery.Space> spaces = Machinery.Of(layout);
            SteamLines.Route? main = routes.Find(route => route.Main);
            if (main != null)
            {
                // From the aisle before a fired boiler, beside the line, looking up across at it over the boilers' tops.
                Vec3 line = main.Points[0];
                bool shot = false;
                foreach (Machinery.Space space in spaces)
                {
                    foreach (Machinery.Found boiler in space.Machines)
                    {
                        Rect2 area = boiler.Blocker.Area;
                        if (shot || boiler.Fired.Count == 0 || line.Z < area.Position.Y || line.Z > area.End.Y)
                        {
                            continue;
                        }

                        Vec2 end = boiler.Fired[0];
                        double half = Math.Abs(end.Dot(area.Size)) * 0.5;
                        foreach (double off in new[] { 1.4, 1.0, 1.8 })
                        {
                            Vec2 spot = new Vec2(area.GetCenter().X + (end.X * (half + off)), line.Z - 2.5);
                            if (!shot && space.Room.Area.HasPoint(spot) && ClearIn(layout, space.Room, spot))
                            {
                                Vec3 feet = new Vec3(spot.X, space.Room.FloorHeight, spot.Y);
                                placed.Add(new Shot("1000_her_steam_mains", false, feet, Yaw(new Vec3(-0.3 * end.X, 0.0, 1.0)), 48.0));
                                shot = true;
                            }
                        }
                    }
                }
            }

            SteamLines.Route? up = routes.Find(route => !route.Main && route.Flanged);
            if (up != null)
            {
                Vec3 start = up.Points[0];
                Vec2 middle = up.Room.Area.GetCenter();
                Vec2 toward = middle - new Vec2(start.X, start.Z);
                toward = toward / Math.Max(toward.Length(), 1e-6);
                foreach (double off in new[] { 3.0, 2.2, 1.5, 4.0 })
                {
                    Vec2 spot = new Vec2(start.X, start.Z) + (toward * off);
                    if (ClearIn(layout, up.Room, spot))
                    {
                        Vec3 feet = new Vec3(spot.X, up.Room.FloorHeight, spot.Y);
                        double rise = Math.Atan2(up.Points[1].Y - up.Room.FloorHeight - 1.6, off) * 180.0 / Math.PI;
                        placed.Add(new Shot("1002_steam_up_her_bulkhead", false, feet, Yaw(start - feet), Math.Min(35.0, rise)));
                        break;
                    }
                }
            }

            foreach (Machinery.Space space in spaces)
            {
                Machinery.Found? turbine = space.Machines.Find(found => found.Piece == Machinery.Piece.Turbine);
                if (turbine == null)
                {
                    continue;
                }

                Rect2 area = turbine.Blocker.Area;
                Vec2 middle = area.GetCenter();
                double height = turbine.Blocker.Top - turbine.Blocker.Bottom;
                bool shot = false;
                foreach (double off in new[] { 2.8, 2.4, 3.5, 5.0 })
                {
                    foreach (Vec2 way in new[] { new Vec2(-1.0, 0.0), new Vec2(1.0, 0.0), new Vec2(-1.0, 0.6), new Vec2(1.0, 0.6), new Vec2(-1.0, -0.6), new Vec2(1.0, -0.6) })
                    {
                        Vec2 spot = new Vec2(way.X > 0.0 ? area.End.X + off : area.Position.X - off, middle.Y + (way.Y * area.Size.Y * 0.5));
                        if (!shot && space.Room.Area.HasPoint(spot) && ClearIn(layout, space.Room, spot))
                        {
                            Vec3 feet = new Vec3(spot.X, space.Room.FloorHeight, spot.Y);
                            Vec3 at = new Vec3(middle.X, space.Room.FloorHeight, middle.Y);
                            double rise = Math.Atan2((0.55 * height) - 1.6, spot.DistanceTo(middle)) * 180.0 / Math.PI;
                            placed.Add(new Shot("1003_her_turbine", false, feet, Yaw(at - feet), Math.Min(30.0, rise)));
                            shot = true;
                        }
                    }
                }

                break;
            }

            List<EngineGratings.Placed> gratings = EngineGratings.Placements(layout);
            foreach (EngineGratings.Placed panel in gratings)
            {
                Vec2 middle = panel.Area.GetCenter();
                if (ClearIn(layout, panel.Room, middle))
                {
                    placed.Add(new Shot("1004_her_gallery_grating", false, new Vec3(middle.X, panel.Height, middle.Y), Yaw(new Vec3(1.0, 0.0, 0.0)), -50.0));
                    break;
                }
            }
        }

        /// <summary>
        /// Shots of what stands on her open decks (DeckFurniture) and of her gear
        /// (GearFittings), where she has any: the first of each kind, from a few metres off its
        /// corner on the first side of it where the eye stands on her deck clear of every box,
        /// looking down at it.
        /// </summary>
        private static void Decked(ShipLayout layout, List<Shot> placed)
        {
            bool Clear(Vec2 at, double floor)
            {
                bool decked = false;
                foreach (ShipPlatform platform in layout.Platforms)
                {
                    decked = decked || (Math.Abs(platform.Height - floor) < 0.05 && platform.Area.HasPoint(at));
                }

                foreach (ShipBlocker blocker in layout.Blockers)
                {
                    bool over = blocker.Bottom < floor + 1.9 && blocker.Top > floor + 0.05;
                    bool near = blocker.Shape == ShipBlocker.BlockerShape.Box
                        ? blocker.Area.Grow(Math.Min(blocker.Area.Size.X, blocker.Area.Size.Y) <= 0.3 ? 0.9 : 0.4).HasPoint(at)
                        : at.DistanceTo(blocker.Centre) < blocker.Radius + 0.4;
                    if (over && near)
                    {
                        return false;
                    }
                }

                return decked;
            }

            void Look(string name, ShipBlocker blocker, double off)
            {
                Vec2 middle = blocker.Shape == ShipBlocker.BlockerShape.Box ? blocker.Area.GetCenter() : blocker.Centre;
                double inboard = middle.Y > 0.0 ? -1.0 : 1.0;
                Vec2[] ways = { new Vec2(-1.0, 0.8 * inboard), new Vec2(1.0, 0.8 * inboard), new Vec2(-1.0, 0.0), new Vec2(1.0, 0.0), new Vec2(0.0, inboard), new Vec2(-1.0, -0.8 * inboard), new Vec2(1.0, -0.8 * inboard), new Vec2(0.0, -inboard) };
                foreach (double reach in new[] { off, off * 1.5, off * 0.7, off * 2.0, off * 0.5 })
                {
                    foreach (Vec2 way in ways)
                    {
                        Vec2 spot = middle + (way * reach);
                        if (Clear(spot, blocker.Bottom))
                        {
                            Vec3 feet = new Vec3(spot.X, blocker.Bottom, spot.Y);
                            Vec3 at = new Vec3(middle.X, blocker.Bottom, middle.Y);
                            placed.Add(new Shot(name, false, feet, Yaw(at - feet), -22.0));
                            return;
                        }
                    }
                }
            }

            HashSet<DeckFurniture.Piece> seen = new HashSet<DeckFurniture.Piece>();
            foreach (DeckFurniture.Found found in DeckFurniture.Of(layout))
            {
                if (seen.Add(found.Piece))
                {
                    Vec2 size = found.Blocker.Area.Size;
                    Look("17" + (int)found.Piece + "_a_" + found.Piece.ToString().ToLowerInvariant() + "_on_deck", found.Blocker, 2.0 + (0.4 * Math.Max(size.X, size.Y)));
                }
            }

            // A raised skylight on its casing, and the tug's towing hook close to.
            DeckFurniture.Found? raised = DeckFurniture.Of(layout).Find(found => found.Piece == DeckFurniture.Piece.Skylight && found.Blocker.Top - found.Blocker.Bottom > DeckFittings.Raised);
            if (raised != null)
            {
                Vec2 size = raised.Blocker.Area.Size;
                Look("1005_a_raised_skylight", raised.Blocker, 3.0 + (0.3 * Math.Max(size.X, size.Y)));
            }

            DeckFurniture.Found? post = DeckFurniture.Of(layout).Find(found => found.Piece == DeckFurniture.Piece.Post);
            if (post != null)
            {
                Look("1006_her_towing_hook", post.Blocker, 1.4);
            }

            string[] kinds = { "capstan", "electric crane house", "steam windlass", "cable holder", "electric winch", "wheel stand", "steam winch" };
            for (int index = 0; index < kinds.Length; index++)
            {
                ShipBlocker? gear = layout.Blockers.Find(blocker => blocker.Name == kinds[index]);
                if (gear != null)
                {
                    Look("18" + index + "_her_" + kinds[index].Replace(' ', '_'), gear, kinds[index] == "electric crane house" ? 7.0 : 4.0);
                }
            }

            // Her mooring gear and her anchor cable (MooringFittings): the first pair of bitts, the first fathom.
            List<MooringFittings.Placed> moored = MooringFittings.Placements(layout);
            foreach ((string part, string name) in new[] { (MooringFittings.Bitts, "160_her_bitts"), (MooringFittings.Chain, "161_her_anchor_cable") })
            {
                MooringFittings.Placed? first = moored.Find(piece => piece.Part == part);
                if (first != null)
                {
                    Rect2 at = first.Footprint;
                    Look(name, new ShipBlocker { Shape = ShipBlocker.BlockerShape.Box, Area = at, Bottom = first.Height, Top = first.Height + first.Tall }, 2.5);
                }
            }
        }

        /// <summary>
        /// Shots of her rooms' furniture (RoomFurniture), where she has any: the room with the
        /// most pieces in it, her first dining saloon, her first room with upholstered seats,
        /// and a seat close; each from the clear spot of the room farthest from its middle,
        /// looking at its middle; and the first WC, bath, basin, linen shelves and baker's oven
        /// her data names, each from before it, and the first partition between WCs.
        /// </summary>
        private static void Furnished(ShipLayout layout, List<Shot> placed)
        {
            List<RoomFurniture.Piece> pieces = RoomFurniture.Of(layout);
            if (pieces.Count == 0)
            {
                return;
            }

            Dictionary<ShipRoom, int> counts = new Dictionary<ShipRoom, int>();
            ShipRoom? dining = null;
            ShipRoom? seated = null;
            RoomFurniture.Piece? seat = null;
            foreach (RoomFurniture.Piece piece in pieces)
            {
                counts[piece.Room] = (counts.TryGetValue(piece.Room, out int count) ? count : 0) + 1;
                dining ??= piece.Room.Name.ToLowerInvariant().Contains("dining") ? piece.Room : null;
                bool upholstered = piece.Kind == FurnitureKind.Settee || piece.Kind == FurnitureKind.Armchair;
                seated ??= upholstered ? piece.Room : null;
                seat ??= piece.Kind == FurnitureKind.Settee ? piece : null;
            }

            ShipRoom most = pieces[0].Room;
            foreach (KeyValuePair<ShipRoom, int> count in counts)
            {
                most = count.Value > counts[most] ? count.Key : most;
            }

            void Look(string name, ShipRoom? room)
            {
                if (room == null)
                {
                    return;
                }

                Vec2 middle = room.Area.GetCenter();
                Vec3 at = new Vec3(middle.X, room.FloorHeight, middle.Y);
                Vec3? feet = ClearSpot(layout, room, middle);
                if (feet != null)
                {
                    placed.Add(new Shot(name, false, feet.Value, Yaw(at - feet.Value), -14.0));
                }
            }

            Look("220_a_furnished_room", most);
            Look("221_her_dining_saloon", dining);
            Look("222_a_room_of_easy_chairs", seated);
            if (seat != null)
            {
                Vec2 middle = seat.Blocker.Area.GetCenter();
                Vec2 front = middle + (seat.Facing * 1.6) + (new Vec2(seat.Facing.Y, -seat.Facing.X) * 0.7);
                Vec3 feet = new Vec3(front.X, seat.Blocker.Bottom, front.Y);
                placed.Add(new Shot("223_a_settee", false, feet, Yaw(new Vec3(middle.X, feet.Y, middle.Y) - feet), -30.0));
            }

            // The first of each kind her data names a box for, from before it as far as its room
            // lets, and the first partition between two WCs from beside it.
            (FurnitureKind Kind, string Name)[] named =
            {
                (FurnitureKind.WaterCloset, "224_a_water_closet"), (FurnitureKind.Bathtub, "225_a_bathtub"),
                (FurnitureKind.WashBasin, "226_a_wash_basin"), (FurnitureKind.LinenShelves, "227_linen_shelves"),
                (FurnitureKind.BakeOven, "228_a_bake_oven"),
            };
            foreach ((FurnitureKind kind, string name) in named)
            {
                RoomFurniture.Piece? first = pieces.Find(piece => piece.Kind == kind);
                if (first != null)
                {
                    Before(name, first.Blocker, first.Room, first.Facing);
                }
            }

            FurnitureFittings.Partitioned? partition = FurnitureFittings.Partitions(layout).Find(_ => true);
            ShipRoom? lavatory = partition == null ? null : layout.Rooms.Find(room => room.Area.HasPoint(partition.Blocker.Area.GetCenter())
                && Math.Abs(room.FloorHeight - partition.Blocker.Bottom) < RoomFurniture.OnFloor);
            if (partition != null && lavatory != null)
            {
                Vec2 size = partition.Blocker.Area.Size;
                Vec2 across = size.X >= size.Y ? new Vec2(0.0, 1.0) : new Vec2(1.0, 0.0);
                Vec2 middle = partition.Blocker.Area.GetCenter();
                Vec2 roomMiddle = lavatory.Area.GetCenter();
                Before("229_wc_partitions", partition.Blocker, lavatory, across.Dot(roomMiddle - middle) >= 0.0 ? across : -across);
            }

            void Before(string name, ShipBlocker blocker, ShipRoom room, Vec2 facing)
            {
                Vec2 middle = blocker.Area.GetCenter();
                Rect2 sides = room.Area.Grow(-0.3);
                double back = (Math.Abs(facing.Dot(blocker.Area.Size)) * 0.5) + 0.3;
                while (back < 2.2 && sides.HasPoint(middle + (facing * (back + 0.1))))
                {
                    back += 0.1;
                }

                Vec2 front = middle + (facing * back) + (new Vec2(facing.Y, -facing.X) * 0.25);
                Vec3 feet = new Vec3(front.X, room.FloorHeight, front.Y);
                Vec3 at = new Vec3(middle.X, room.FloorHeight + ((blocker.Top - blocker.Bottom) * 0.5), middle.Y);
                placed.Add(new Shot(name, false, feet, Yaw(at - feet), -28.0));
            }
        }

        /// <summary>
        /// Shots of her tables, hatches, car deck notices and boilers set in a bulkhead, close
        /// to, where she has any: a laid table and a bare one from a couple of metres off, a
        /// hatch's coaming and tarpaulin from beside it, the car deck's notices from across the
        /// deck before them, and the first boiler set in a bulkhead from off its side.
        /// </summary>
        private static void Fixed(ShipLayout layout, List<Shot> placed)
        {
            bool Clear(ShipRoom? room, Vec2 at, double floor)
            {
                if (room != null && !room.Area.Grow(-0.4).HasPoint(at))
                {
                    return false;
                }

                return layout.Blockers.TrueForAll(blocker => blocker.Bottom >= floor + 1.9 || blocker.Top <= floor + 0.05
                    || (blocker.Shape == ShipBlocker.BlockerShape.Box ? !blocker.Area.Grow(0.4).HasPoint(at) : at.DistanceTo(blocker.Centre) >= blocker.Radius + 0.4));
            }

            bool Near(string name, ShipRoom? room, Vec2 middle, double floor, double reach, double pitch)
            {
                foreach (double far in new[] { reach, reach * 1.3, reach * 0.8, reach * 1.7 })
                {
                    for (int turn = 0; turn < 12; turn++)
                    {
                        double angle = (turn * 30.0 + 15.0) * Math.PI / 180.0;
                        Vec2 spot = middle + (new Vec2(Math.Cos(angle), Math.Sin(angle)) * far);
                        if (Clear(room, spot, floor))
                        {
                            Vec3 feet = new Vec3(spot.X, floor, spot.Y);
                            placed.Add(new Shot(name, false, feet, Yaw(new Vec3(middle.X, floor, middle.Y) - feet), pitch));
                            return true;
                        }
                    }
                }

                return false;
            }

            bool laid = false;
            bool mess = false;
            foreach (RoomFurniture.Piece piece in RoomFurniture.Of(layout))
            {
                if (piece.Kind != FurnitureKind.Table)
                {
                    continue;
                }

                bool bare = !FurnitureFittings.Laid(piece.Room);
                if (bare ? mess : laid)
                {
                    continue;
                }

                bool shot = Near(bare ? "1201_a_bare_table" : "1200_a_laid_table", piece.Room, piece.Blocker.Area.GetCenter(), piece.Room.FloorHeight, 2.6, -12.0);
                mess = mess || (bare && shot);
                laid = laid || (!bare && shot);
            }

            DeckFurniture.Found? hatch = DeckFurniture.Of(layout).Find(found => found.Piece == DeckFurniture.Piece.Hatch);
            if (hatch != null)
            {
                Rect2 area = hatch.Blocker.Area;
                Vec2 end = new Vec2(area.Position.X + Math.Min(2.0, area.Size.X * 0.25), area.GetCenter().Y);
                Near("1202_a_hatch_close", null, end, hatch.Blocker.Bottom, (area.Size.Y * 0.5) + 1.2, -26.0);
            }

            foreach ((string part, string name) in new[] { (VehicleFittings.AtSea, "1203_a_car_deck_notice"), (VehicleFittings.NoSmoking, "1205_a_no_smoking_notice") })
            {
                VehicleFittings.Placed? notice = VehicleFittings.Placements(layout).Find(placed => placed.Part == part);
                if (notice == null)
                {
                    continue;
                }

                Vec3 at = Axes.ToSim(notice.Place.GetColumn(3));
                Vec3 facing = Axes.ToSim(-(Vector3)notice.Place.GetColumn(2));
                foreach (double off in new[] { 3.5, 2.5, 5.0 })
                {
                    Vec2 spot = new Vec2(at.X + (facing.X * off), at.Z + (facing.Z * off));
                    if (Clear(notice.Room, spot, notice.Room.FloorHeight))
                    {
                        Vec3 feet = new Vec3(spot.X, notice.Room.FloorHeight, spot.Y);
                        placed.Add(new Shot(name, false, feet, Yaw(at - feet), 10.0));
                        break;
                    }
                }
            }

            foreach (Machinery.Space space in Machinery.Of(layout))
            {
                if (space.Boilers.Count == 0)
                {
                    continue;
                }

                Machinery.SetIn boiler = space.Boilers[0];
                Vec3 front = boiler.Side.At(boiler.Along, 0.0);
                foreach ((double side, double off) in new[] { (1.6, 2.6), (-1.6, 2.6), (1.0, 3.5), (-1.0, 3.5), (0.0, 2.2) })
                {
                    Vec3 from = boiler.Side.At(boiler.Along + side, 0.0, off);
                    if (Clear(space.Room, new Vec2(from.X, from.Z), space.Room.FloorHeight))
                    {
                        placed.Add(new Shot("1204_a_boiler_in_a_bulkhead", false, from, Yaw(front - from), -8.0));
                        break;
                    }
                }

                break;
            }
        }

        /// <summary>
        /// Shots of her plain rooms' walls dressed (RoomDressing), on a ship whose looks ask for
        /// it: the first mess's notices, the biggest washroom's mirror (a small one's may stand
        /// behind its door's leaf, which these placements are not given) and the first store's
        /// shelf, each from the clear spot of its room farthest from it, looking at it.
        /// </summary>
        private static void Dressed(ShipLayout layout, List<Shot> placed)
        {
            if (!RoomDressing.Dresses(layout))
            {
                return;
            }

            List<RoomDressing.Placed> dressed = RoomDressing.Placements(layout);
            foreach ((string part, string name) in new[] { (PublicFittings.Notices, "230_a_mess_dressed"), (PublicFittings.Mirror, "231_a_washroom_dressed"), (RoomDressing.WallShelf, "232_a_store_dressed") })
            {
                RoomDressing.Placed? first = null;
                foreach (RoomDressing.Placed one in dressed)
                {
                    if (one.Part == part && (first == null || (part == PublicFittings.Mirror && Area(one.Room) > Area(first.Room))))
                    {
                        first = one;
                    }
                }

                if (first == null)
                {
                    continue;
                }

                Vec3 pivot = Axes.ToSim(first.Place.GetColumn(3));
                Vec3? feet = ClearSpot(layout, first.Room, new Vec2(pivot.X, pivot.Z));
                if (feet != null)
                {
                    Vec3 way = pivot - feet.Value;
                    double level = new Vec2(way.X, way.Z).Length();
                    double pitch = Math.Atan2(pivot.Y - (feet.Value.Y + 1.6), Math.Max(level, 0.1)) * 180.0 / Math.PI;
                    placed.Add(new Shot(name, false, feet.Value, Yaw(way), pitch));
                }
            }
        }

        private static double Area(ShipRoom room)
        {
            return room.Area.Size.X * room.Area.Size.Y;
        }

        /// <summary>The spot of a room, on a grid half a metre in from its sides, clear of every box by a body's width, farthest from a point.</summary>
        private static Vec3? ClearSpot(ShipLayout layout, ShipRoom room, Vec2 from)
        {
            Vec3? best = null;
            double far = -1.0;
            Rect2 inner = room.Area.Grow(-0.5);
            for (double x = inner.Position.X; x <= inner.End.X; x += 0.25)
            {
                for (double z = inner.Position.Y; z <= inner.End.Y; z += 0.25)
                {
                    Vec2 spot = new Vec2(x, z);
                    bool clear = layout.Blockers.TrueForAll(blocker => blocker.Shape != ShipBlocker.BlockerShape.Box
                        || blocker.Top <= room.FloorHeight + 0.05 || blocker.Bottom >= room.FloorHeight + 1.8
                        || !blocker.Area.Grow(0.4).HasPoint(spot));
                    double off = (spot - from).Length();
                    if (clear && off > far)
                    {
                        far = off;
                        best = new Vec3(x, room.FloorHeight, z);
                    }
                }
            }

            return best;
        }

        /// <summary>The yaw, from her bow toward starboard, that looks along a way.</summary>
        private static double Yaw(Vec3 way)
        {
            return SimMath.RadToDeg(Math.Atan2(way.Z, way.X));
        }

        private IEnumerator Start()
        {
            string folder = loop.Arguments.Capture;
            if (folder.Length == 0 || loop.Runner == null)
            {
                if (folder.Length != 0)
                {
                    Application.Quit(1);
                }

                yield break;
            }

            Application.runInBackground = true;
            loop.Hold = true;

            // Nothing is shot, stepped or timed before all of her is made (MatchView.Ready).
            while (!view.Ready)
            {
                yield return null;
            }

            Directory.CreateDirectory(folder);
            MatchRunner runner = loop.Runner;
            ShipLayout layout = runner.Sim.Config.Ship;
            double late = loop.Arguments.Late > 0.0 ? loop.Arguments.Late : LateSeconds;
            StringBuilder told = new StringBuilder();
            bool played = false;
            string[] only = loop.Arguments.Shots.Length != 0 ? loop.Arguments.Shots.Split(',') : Array.Empty<string>();
            int taken = 0;
            MeterEachFrame();
            List<Shot> sweep = Swept(layout, late, runner.Sim.Schedule);
            string? clash = Clash(sweep.ConvertAll(shot => (shot.Name, When(shot, late))));
            if (clash != null)
            {
                // Two shots numbered alike write over each other's picture and are picked together.
                Debug.LogError("capture: two shots numbered alike: " + clash);
                Application.Quit(1);
                yield break;
            }

            foreach (Shot shot in sweep)
            {
                // --shots=50,51 takes only the shots whose names begin so, and times no frames.
                if (only.Length != 0 && !Array.Exists(only, begins => shot.Name.StartsWith(begins, StringComparison.Ordinal)))
                {
                    continue;
                }

                taken++;
                if (When(shot, late) >= late && !played && only.Length == 0)
                {
                    // The timed stretch is played up to the late time, and ends on it.
                    played = true;
                    int from = Ticks.FromSeconds(late - PlayedSeconds);
                    while (runner.Tick() < from && !runner.IsOver())
                    {
                        loop.Advance(Mathf.Min(TicksPerFrame, from - runner.Tick()));
                        yield return null;
                    }

                    List<float> frames = new List<float>();
                    List<float> steps = new List<float>();
                    List<bool> collected = new List<bool>();
                    yield return Played(folder, frames, steps, collected);
                    told.Append(Timed(frames, steps, collected));
                    float[] split = new float[4];
                    for (int part = 0; part < _spent.Length; part++)
                    {
                        _spent[part].Sort();
                        split[part + 1] = _spent[part].Count == 0 ? 0f : _spent[part][_spent[part].Count / 2];
                    }

                    told.Append("    each the median of its own: " + Split(split) + (char)10);
                    yield return Costs(told);
                    StringBuilder series = new StringBuilder(
                        "frame ms · of it stepping the sim · a garbage collection about it · of it drawing the match" + (char)10);
                    for (int frame = 0; frame < frames.Count; frame++)
                    {
                        series.Append(frames[frame].ToString("F1", CultureInfo.InvariantCulture)).Append(' ');
                        series.Append(steps[frame].ToString("F1", CultureInfo.InvariantCulture)).Append(' ');
                        series.Append(collected[frame] ? '1' : '0').Append(' ');
                        series.Append(_drawn[frame].ToString("F1", CultureInfo.InvariantCulture)).Append((char)10);
                    }

                    File.WriteAllText(Path.Combine(folder, "frames.txt"), series.ToString(), new UTF8Encoding(false));
                    told.Append(Told(SeatShot, runner));
                    loop.Hold = true;
                }

                // The eyes stand where the shot is taken while the match is played up to it: what
                // the sinking shows is shown to the eyes it is seen from (SinkingFx).
                view.Station = shot.Spawn < 0 ? shot.Feet : layout.Spawns[Mathf.Min(shot.Spawn, layout.Spawns.Count - 1)];
                view.StationYaw = SimMath.DegToRad(shot.YawDeg);
                view.StationPitch = SimMath.DegToRad(shot.PitchDeg);
                view.StationInWorld = !shot.Aboard;
                int tick = Ticks.FromSeconds(shot.Seconds > 0.0 ? shot.Seconds : (shot.Late ? late : EarlySeconds));
                while (runner.Tick() < tick && !runner.IsOver())
                {
                    loop.Advance(Mathf.Min(TicksPerFrame, tick - runner.Tick()));
                    yield return null;
                }

                bool ghost = shot.Name.StartsWith("103_", StringComparison.Ordinal) || shot.Name.StartsWith("104_", StringComparison.Ordinal);
                if (ghost)
                {
                    Walked(shot, view.Station!.Value, told);
                }

                view.Staged = shot.People != null ? Stood(shot.People, runner) : null;
                view.StagedArms = ArmsOf(shot.Name);
                view.StagedArmsSeat = ArmSeatOf(shot.Name);
                view.StagedGlass = Array.Exists(BrokenShots, begins => shot.Name.StartsWith(begins, StringComparison.Ordinal));
                view.StationDucks = Array.Exists(DuckShots, begins => shot.Name.StartsWith(begins, StringComparison.Ordinal));
                view.StagedSwing = Array.Exists(SwingShots, begins => shot.Name.StartsWith(begins, StringComparison.Ordinal)) ? SwungDeg : (float?)null;
                LooseView? loose = view.GetComponent<LooseView>();
                if (loose != null)
                {
                    loose.Staged = shot.Name.StartsWith(BonusShot, StringComparison.Ordinal) ? StagedBonuses : null;
                    loose.StagedLoose = LooseOf(shot.Name);
                }

                MatchHud? hud = FindFirstObjectByType<MatchHud>();
                if (hud != null)
                {
                    hud.StagedFinds = shot.Name.StartsWith(FinderShot, StringComparison.Ordinal) ? FinderFinds : 0;
                }
                if (shot.Name.StartsWith(WetLensShot, StringComparison.Ordinal))
                {
                    // A still shot has no surfacing: the lens is held as it is a moment after one.
                    view.Lens?.HoldWet(WetLensSeconds);
                }

                Light? sun = null;
                Quaternion day = Quaternion.identity;
                if (Array.Exists(DuskShots, begins => shot.Name.StartsWith(begins, StringComparison.Ordinal)))
                {
                    foreach (Light light in FindObjectsByType<Light>(FindObjectsSortMode.None))
                    {
                        if (light.type == LightType.Directional)
                        {
                            sun = light;
                        }
                    }

                    if (sun != null)
                    {
                        day = sun.transform.rotation;
                        sun.transform.rotation = Quaternion.Euler(DuskDeg, day.eulerAngles.y, 0f);
                        yield return new WaitForSecondsRealtime(DuskSettle);
                    }
                }

                Unshortened();
                yield return new WaitForSecondsRealtime(SettleSeconds);

                // Her lamps' kept shadows drawn again as she stands now, so no shot shows one kept
                // while something else stood or was undrawn (the saloon's far wall, #271).
                view.RecacheLamps();
                for (int frame = 0; frame < ShadowFrames; frame++)
                {
                    yield return null;
                }

                ScreenCapture.CaptureScreenshot(Path.Combine(folder, shot.Name + ".png"));
                for (int frame = 0; frame < WriteFrames; frame++)
                {
                    yield return null;
                }

                told.Append(Told(shot.Name, runner));
                if (hud != null && hud.StagedFinds > 0 && hud.Finder != null)
                {
                    told.Append(shot.Name + ": the Finder's marks · " + hud.Finder.Arrows.Count + " arrows ("
                        + hud.Finder.Arrows.FindAll(arrow => arrow.Toward.HasValue).Count + " at the edge) · "
                        + hud.Finder.Rows.Count + " rows").Append((char)10);
                    hud.StagedFinds = 0;
                }

                // --tell-lamps: her lamps near the eye and their kept shadows, under each shot's line.
                if (Array.Exists(Environment.GetCommandLineArgs(), arg => arg == "--tell-lamps"))
                {
                    view.TellLamps(told);
                }

                if (shot.Name.StartsWith(ExcluderShot, StringComparison.Ordinal))
                {
                    yield return ExcluderCost(told);
                }
                // --unweighed (or any --unshorten=, which is for pictures) takes the shots without the breakdown.
                bool weighed = !Array.Exists(Environment.GetCommandLineArgs(), arg => arg == "--unweighed" || arg.StartsWith("--unshorten=", StringComparison.Ordinal));
                if (weighed && (shot.Name == BeamShot || shot.Name == DeckWeighed || shot.Name == RoomWeighed))
                {
                    yield return Breakdown(told);
                }

                if (sun != null)
                {
                    sun.transform.rotation = day;
                }

                view.Staged = null;
                view.StagedArms = null;
                view.StagedArmsSeat = null;
                view.StagedGlass = false;
                view.StationDucks = false;
                view.StagedSwing = null;
                if (loose != null)
                {
                    loose.Staged = null;
                    loose.StagedLoose = null;
                }
                view.Cameras?.Ghost.Leave();

                if (shot.Name.StartsWith(WetLensShot, StringComparison.Ordinal))
                {
                    view.Lens?.Release();
                }
            }

            if (Array.Exists(only, begins => ResultsShot.StartsWith(begins, StringComparison.Ordinal)))
            {
                taken++;
                yield return Results(folder, runner, told);
            }

            File.WriteAllText(Path.Combine(folder, "captures.txt"), told.ToString(), new UTF8Encoding(false));
            Debug.Log("capture: " + (taken + (played ? 1 : 0)) + " shots in " + folder);
            Application.Quit(0);
        }

        /// <summary>
        /// The results shot (ResultsShot): the match skipped to its end out of the watched seat's
        /// eyes, the results plate let show over the capture, and shot once it has settled.
        /// </summary>
        private IEnumerator Results(string folder, MatchRunner runner, StringBuilder told)
        {
            view.Station = null;
            loop.Hold = false;
            loop.Skip(true);
            while (!loop.Over)
            {
                loop.Advance(1);
                yield return null;
            }

            MatchResults? results = FindAnyObjectByType<MatchResults>();
            if (results != null)
            {
                results.OverCapture = true;
            }

            yield return new WaitForSecondsRealtime(SettleSeconds + 1.0f);
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, ResultsShot + ".png"));
            for (int frame = 0; frame < WriteFrames; frame++)
            {
                yield return null;
            }

            told.Append(Told(ResultsShot, runner));
            told.Append(ResultsShot + ": " + ResultsText.Wounds(runner.Sim.Schedule)).Append((char)10);
        }

        /// <summary>
        /// The eye meters every frame on its own light (AdaptationMode.Fixed) in every volume's
        /// exposure, so no shot inherits the last one's: a lit room after a dark one came out
        /// bleached in a sweep and right alone. A capture's own: the game adapts as an eye does.
        /// </summary>
        private static void MeterEachFrame()
        {
            foreach (Volume volume in FindObjectsByType<Volume>(FindObjectsSortMode.None))
            {
                VolumeProfile? profile = volume.sharedProfile != null ? volume.profile : null;
                if (profile != null && profile.TryGet(out Exposure exposure))
                {
                    exposure.adaptationMode.overrideState = true;
                    exposure.adaptationMode.value = AdaptationMode.Fixed;
                }
            }
        }

        /// <summary>
        /// The ghost stood at a shot's feet on her, walked GhostTicks along its yaw on the
        /// snapshot drawn, and turned to its yaw and pitch: the view is its own until the shot is
        /// taken (MatchView). Where it got to is told; a ghost that could not stand leaves the
        /// station's view.
        /// </summary>
        private void Walked(Shot shot, Vec3 feet, StringBuilder told)
        {
            if (view.Cameras == null)
            {
                return;
            }

            GhostWalk walk = view.Cameras.Ghost;
            Dictionary<string, object> snapshot = loop.Current;
            double yaw = SimMath.DegToRad(shot.YawDeg);
            Vec3 ahead = Axes.Ahead(yaw);
            if (!walk.Start(snapshot, feet, 0, ahead))
            {
                told.Append(shot.Name + ": the ghost found nothing of her to stand on").Append((char)10);
                return;
            }

            int look = InputFrame.QuantizeYaw(yaw);
            for (int tick = 0; tick < GhostTicks; tick++)
            {
                if (!walk.Walk(snapshot, new InputFrame(0, tick, InputFrame.Quantize(new Vec2(ahead.X, ahead.Z)), 0, look)))
                {
                    told.Append(shot.Name + ": the ghost walked off her").Append((char)10);
                    return;
                }
            }

            walk.Look.Yaw = yaw;
            walk.Look.Pitch = SimMath.DegToRad(shot.PitchDeg);
            Vec3 at = walk.Body!.Pos;
            told.Append(string.Format(
                CultureInfo.InvariantCulture,
                "{0}: the ghost walked {1} ticks to ({2:F2}, {3:F2}, {4:F2}) piece {5} surface {6}, {7}",
                shot.Name, GhostTicks, at.X, at.Y, at.Z, walk.Piece, walk.Body.Surface, walk.Body.Body)).Append((char)10);
            view.Station = null;
        }

        /// <summary>
        /// The people of a shot as they are stood: a swimmer's or a treader's feet as far under
        /// the sea, where it is at that place of hers now, as the sim has a swimmer's.
        /// </summary>
        private static SeatFigures.Staged[] Stood(SeatFigures.Staged[] people, MatchRunner runner)
        {
            ShipPose pose = runner.Sim.Pose();
            double depth = runner.Sim.Config.Rules.SwimDepth;
            SeatFigures.Staged[] stood = new SeatFigures.Staged[people.Length];
            for (int at = 0; at < people.Length; at++)
            {
                SeatFigures.Staged one = people[at];
                Vec3 feet = one.Feet;
                if (one.Move == FigureMove.Swim || one.Move == FigureMove.Tread)
                {
                    for (int pass = 0; pass < 4; pass++)
                    {
                        feet = new Vec3(feet.X, feet.Y - pose.WorldHeight(feet) - depth, feet.Z);
                    }
                }

                stood[at] = new SeatFigures.Staged(feet, one.FacingDeg, one.Move, one.Share, one.Look, one.Charge, one.Moving, one.Bonuses);
            }

            return stood;
        }

        /// <summary>
        /// The match played as a player has it — stepped at 30 Hz, looked at out of a seat's
        /// eyes — with the frame cap off: every frame's time, and at the end a shot.
        /// </summary>
        private readonly List<float> _drawn = new List<float>();

        /// <summary>The frames played's main thread, render thread and graphics card times (Spent).</summary>
        private readonly List<float>[] _spent = { new List<float>(), new List<float>(), new List<float>() };

        private IEnumerator Played(string folder, List<float> frames, List<float> steps, List<bool> collected)
        {
            int vSync = QualitySettings.vSyncCount;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            view.Station = null;
            view.Watched = Clearest();
            loop.FrameSeconds = PlayedFrameSeconds;
            loop.Hold = false;
            for (int frame = 0; frame < SettleFrames; frame++)
            {
                yield return null;
            }

            // A frame's time is known a frame on: what the loop and the view say now is of the
            // frame being timed, so each is kept to stand beside its own frame's time.
            int collections = System.GC.CollectionCount(0);
            float stepped = loop.SteppedMs;
            float drawn = view.DrawnMs;
            for (int frame = 0; frame < TimedFrames; frame++)
            {
                yield return null;
                frames.Add(Time.unscaledDeltaTime * 1000f);
                steps.Add(stepped);
                _drawn.Add(drawn);
                stepped = loop.SteppedMs;
                drawn = view.DrawnMs;
                collected.Add(System.GC.CollectionCount(0) != collections);
                collections = System.GC.CollectionCount(0);
                Spent(_spent);
            }

            // The shot is out of the eyes of whoever sees furthest by now, not of a seat at a wall.
            view.Watched = Clearest();
            for (int frame = 0; frame < SettleFrames; frame++)
            {
                yield return null;
            }

            loop.Hold = true;
            loop.FrameSeconds = 0.0;
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, SeatShot + ".png"));
            for (int frame = 0; frame < WriteFrames; frame++)
            {
                yield return null;
            }

            QualitySettings.vSyncCount = vSync;
            view.Watched = -1;
        }

        /// <summary>How near the line a seat looks along another's body is in its way, in metres.</summary>
        public const double BodyInTheWay = 1.2;

        /// <summary>
        /// The seat still in that sees furthest the way it faces, by the sim's own line of
        /// sight (Surfaces.LineOfSight) from its eyes and no further than another seat's body
        /// standing in its way: the one whose view is worth a shot.
        /// </summary>
        private int Clearest()
        {
            MatchRunner runner = loop.Runner!;
            ShipPose pose = runner.Sim.Pose();
            List<Dictionary<string, object>> seats = (List<Dictionary<string, object>>)runner.Snapshot["seats"];
            int clearest = -1;
            double furthest = -1.0;
            for (int seat = 0; seat < seats.Count; seat++)
            {
                if ((bool)seats[seat]["out"])
                {
                    continue;
                }

                Vec3 eye = (Vec3)seats[seat]["pos"] + new Vec3(0.0, MatchView.EyeHeight, 0.0);
                Vec3 ahead = Axes.Ahead((double)seats[seat]["facing"]);
                double seen = 0.0;
                foreach (double reach in Reaches)
                {
                    if (!runner.Sim.Surfaces.LineOfSight(eye, eye + (ahead * reach), pose))
                    {
                        break;
                    }

                    seen = reach;
                }

                for (int other = 0; other < seats.Count; other++)
                {
                    if (other == seat || (bool)seats[other]["out"])
                    {
                        continue;
                    }

                    Vec3 to = (Vec3)seats[other]["pos"] - (Vec3)seats[seat]["pos"];
                    double along = to.Dot(ahead);
                    if (along > 0.0 && (to - (ahead * along)).Length() < BodyInTheWay)
                    {
                        seen = Math.Min(seen, along);
                    }
                }

                if (seen > furthest)
                {
                    furthest = seen;
                    clearest = seat;
                }
            }

            return clearest;
        }

        /// <summary>What of the look is turned off in turn, to say what a frame pays for it.</summary>
        private static readonly (string Named, FrameSettingsField Field)[] Costly =
        {
            ("screen-space global illumination", FrameSettingsField.SSGI),
            ("screen-space reflections", FrameSettingsField.SSR),
            ("volumetric clouds", FrameSettingsField.VolumetricClouds),
            ("volumetric fog", FrameSettingsField.Volumetrics),
            ("contact shadows", FrameSettingsField.ContactShadows),
            ("ambient occlusion", FrameSettingsField.SSAO),
            ("shadow maps", FrameSettingsField.ShadowMaps),
            ("the sea", FrameSettingsField.Water),
            ("decals", FrameSettingsField.Decals),
            ("temporal anti-aliasing", FrameSettingsField.Antialiasing),
            ("bloom", FrameSettingsField.Bloom),
        };

        /// <summary>What the costs put back to time against this build: the sun's shadow reach it was shortened from (SceneAuthoring.SunShadowMetres).</summary>
        private static class Shortened
        {
            public const float ShadowMetres = 160f;
            public const float DecalMetres = 1000f;
        }

        /// <summary>Frames let go by after a part of the look is turned off or on, and frames then timed.</summary>
        public const int CostSettleFrames = 40;
        public const int CostFrames = 120;

        /// <summary>
        /// What each costly part of the look takes of a frame: the match held, out of a seat's
        /// eyes, the cap off, the median frame with everything on and with each part off in
        /// turn — all inside the one run, so nothing else differs.
        /// </summary>
        private IEnumerator Costs(StringBuilder told)
        {
            Camera? eyes = Camera.main;
            HDAdditionalCameraData? data = eyes != null ? eyes.GetComponent<HDAdditionalCameraData>() : null;
            if (data == null)
            {
                yield break;
            }

            CultureInfo plain = CultureInfo.InvariantCulture;
            int vSync = QualitySettings.vSyncCount;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            loop.Hold = true;
            view.Station = null;
            view.Watched = Clearest();
            float[] median = new float[4];
            yield return Median(median);
            float whole = median[0];
            told.Append("costs · the match held, out of seat " + view.Watched.ToString(plain) + "'s eyes · everything on "
                + whole.ToString("F1", plain) + " ms a frame (" + Split(median) + "); with one part off:" + (char)10);
            foreach ((string named, FrameSettingsField field) in Costly)
            {
                bool was = data.renderingPathCustomFrameSettings.IsEnabled(field);
                bool masked = data.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)field];
                data.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)field] = true;
                data.renderingPathCustomFrameSettings.SetEnabled(field, false);
                yield return Median(median);
                data.renderingPathCustomFrameSettings.SetEnabled(field, was);
                data.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)field] = masked;
                told.Append("    no " + named + " " + median[0].ToString("F1", plain) + " ms (it costs "
                    + (whole - median[0]).ToString("F1", plain) + "; " + Split(median) + ")" + (char)10);
            }

            // The lamps' shadows apart from the sun's: the match is held, so no tick sets them again.
            List<Light> shadowing = new List<Light>();
            foreach (Light light in FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (light.type != LightType.Directional && light.shadows != LightShadows.None)
                {
                    shadowing.Add(light);
                }
            }

            shadowing.ForEach(light => light.shadows = LightShadows.None);
            yield return Median(median);
            shadowing.ForEach(light => light.shadows = LightShadows.Soft);
            told.Append("    no lamps' shadows (" + shadowing.Count.ToString(plain) + " lamps) " + median[0].ToString("F1", plain)
                + " ms (they cost " + (whole - median[0]).ToString("F1", plain) + "; " + Split(median) + ")" + (char)10);

            // What this build saves, put back as it was before it, inside the same run: each
            // timed against this build Paired times in turn, so a machine busy with something
            // else for a stretch weighs on both alike.
            float[] now = new float[4 + Weighed.Length];
            float[] then = new float[4 + Weighed.Length];
            List<(HDShadowSettings Shadows, float Distance, float[] Splits)> sunned = new List<(HDShadowSettings, float, float[])>();
            foreach (Volume volume in FindObjectsByType<Volume>(FindObjectsSortMode.None))
            {
                if (volume.sharedProfile != null && volume.profile.TryGet(out HDShadowSettings sun) && sun.maxShadowDistance.overrideState)
                {
                    sunned.Add((sun, sun.maxShadowDistance.value, new[] { sun.cascadeShadowSplit0.value, sun.cascadeShadowSplit1.value, sun.cascadeShadowSplit2.value }));
                }
            }

            void Reach(bool before)
            {
                foreach ((HDShadowSettings sun, float distance, float[] splits) in sunned)
                {
                    float metres = before ? Shortened.ShadowMetres : distance;
                    sun.maxShadowDistance.value = metres;
                    sun.cascadeShadowSplit0.value = before ? 4.8f / metres : splits[0];
                    sun.cascadeShadowSplit1.value = before ? 12.8f / metres : splits[1];
                    sun.cascadeShadowSplit2.value = before ? 40f / metres : splits[2];
                }
            }

            yield return Paired(() => Reach(true), () => Reach(false), now, then);
            told.Append("    the sun's shadows to " + (sunned.Count > 0 ? sunned[0].Distance : 0f).ToString("F0", plain) + " m " + Weighing(now) + (char)10
                + "      to " + Shortened.ShadowMetres.ToString("F0", plain) + " m " + Weighing(then) + (char)10);

            yield return Paired(() => view.FarCulling = false, () => view.FarCulling = true, now, then);
            told.Append("    her rooms' far fittings and lamps culled (FarCull) " + Weighing(now) + (char)10 + "      all drawn " + Weighing(then) + (char)10);
            yield return Paired(() => view.KeepingStill = false, () => view.KeepingStill = true, now, then);
            told.Append("    her props and rails inside her kept in her lamps' shadows " + Weighing(now) + (char)10 + "      drawn into them every frame " + Weighing(then) + (char)10);

            List<(DecalProjector Decal, float Reach)> decals = new List<(DecalProjector, float)>();
            foreach (DecalProjector decal in FindObjectsByType<DecalProjector>(FindObjectsSortMode.None))
            {
                decals.Add((decal, decal.drawDistance));
            }

            yield return Paired(() => decals.ForEach(held => held.Decal.drawDistance = Shortened.DecalMetres), () => decals.ForEach(held => held.Decal.drawDistance = held.Reach), now, then);
            told.Append("    her decals drawn to their reach (" + decals.Count.ToString(plain) + " decals) " + Weighing(now) + (char)10
                + "      to " + Shortened.DecalMetres.ToString("F0", plain) + " m " + Weighing(then) + (char)10);

            List<(string Named, ProfilerRecorder Recorder)> counted = new List<(string Named, ProfilerRecorder Recorder)>();
            foreach ((string named, ProfilerCategory category, string counter) in Counters)
            {
                counted.Add((named, ProfilerRecorder.StartNew(category, counter, CostFrames)));
            }

            yield return Median(median);
            told.Append("    everything on again " + median[0].ToString("F1", plain) + " ms (" + Split(median) + ")" + (char)10);
            told.Append(Counted(counted));
            QualitySettings.vSyncCount = vSync;
            loop.Hold = false;
            view.Watched = -1;
        }

        /// <summary>
        /// A look this build shortened put back as it was for the shots, to hold the two side by
        /// side: --unshorten=sun (the sun's shadows to Shortened.ShadowMetres), decals (every
        /// decal to Shortened.DecalMetres), far (her rooms' far fittings and lamps drawn,
        /// FarCull), still (her props and rails inside her drawn into her lamps' shadows every
        /// frame, MatchView.KeepingStill), comma-separated.
        /// </summary>
        private void Unshortened()
        {
            string given = Array.Find(Environment.GetCommandLineArgs(), arg => arg.StartsWith("--unshorten=", StringComparison.Ordinal)) ?? string.Empty;
            if (given.Length == 0)
            {
                return;
            }

            string[] parts = given.Substring("--unshorten=".Length).Split(',');
            if (Array.IndexOf(parts, "far") >= 0)
            {
                view.FarCulling = false;
            }

            if (Array.IndexOf(parts, "still") >= 0)
            {
                view.KeepingStill = false;
            }

            if (Array.IndexOf(parts, "sun") >= 0)
            {
                foreach (Volume volume in FindObjectsByType<Volume>(FindObjectsSortMode.None))
                {
                    if (volume.sharedProfile != null && volume.profile.TryGet(out HDShadowSettings sun) && sun.maxShadowDistance.overrideState)
                    {
                        sun.maxShadowDistance.value = Shortened.ShadowMetres;
                        sun.cascadeShadowSplit0.value = 4.8f / Shortened.ShadowMetres;
                        sun.cascadeShadowSplit1.value = 12.8f / Shortened.ShadowMetres;
                        sun.cascadeShadowSplit2.value = 40f / Shortened.ShadowMetres;
                    }
                }
            }

            if (Array.IndexOf(parts, "decals") >= 0)
            {
                foreach (DecalProjector decal in FindObjectsByType<DecalProjector>(FindObjectsSortMode.None))
                {
                    decal.drawDistance = Shortened.DecalMetres;
                }
            }
        }

        /// <summary>
        /// The shots what a frame draws is broken down at (Breakdown): off her starboard beam,
        /// 80 m out, where every room of hers is drawn behind her plating; along her deck; and
        /// in her first-class dining saloon.
        /// </summary>
        public const string BeamShot = "1210_off_her_beam";
        public const string DeckWeighed = "1211_along_her_deck_weighed";
        public const string RoomWeighed = "1212_her_dining_saloon_weighed";

        /// <summary>Frames a counter is read over once a change has settled: the counters are the same frame after frame while the match is held.</summary>
        public const int CountedFrames = 12;

        /// <summary>
        /// What a frame draws at this eye, by family: each family's renderers, its triangles and
        /// those that cast shadows, and what the frame's draw calls, shadow casters and triangles
        /// fall by with the family hidden; then the same for the sun's shadows, the lamps'
        /// shadows, everything inside her casting none, and the sea's excluders.
        /// </summary>
        private IEnumerator Breakdown(StringBuilder told)
        {
            CultureInfo plain = CultureInfo.InvariantCulture;
            int vSync = QualitySettings.vSyncCount;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Dictionary<string, List<Renderer>> families = new Dictionary<string, List<Renderer>>();
            foreach (Renderer renderer in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!renderer.enabled || !renderer.gameObject.activeInHierarchy)
                {
                    continue;
                }

                string family = Family(renderer);
                if (!families.TryGetValue(family, out List<Renderer>? held))
                {
                    families[family] = held = new List<Renderer>();
                }

                held.Add(renderer);
            }

            float[] whole = new float[3];
            yield return Counted(whole);
            told.Append("    drawn here: " + Counts(whole) + (char)10);
            List<(string Family, long Triangles, long Casting)> sized = new List<(string, long, long)>();
            foreach (KeyValuePair<string, List<Renderer>> family in families)
            {
                long triangles = 0;
                long casting = 0;
                foreach (Renderer renderer in family.Value)
                {
                    long own = Triangles(renderer);
                    triangles += own;
                    casting += renderer.shadowCastingMode != ShadowCastingMode.Off ? own : 0;
                }

                sized.Add((family.Key, triangles, casting));
            }

            sized.Sort((a, b) => b.Triangles.CompareTo(a.Triangles));
            float[] without = new float[3];
            foreach ((string family, long triangles, long casting) in sized)
            {
                List<Renderer> held = families[family];
                held.ForEach(renderer => renderer.enabled = false);
                yield return Counted(without);
                held.ForEach(renderer => renderer.enabled = true);
                told.Append("      " + family + ": " + held.Count.ToString(plain) + " renderers, " + triangles.ToString("N0", plain) + " triangles ("
                    + casting.ToString("N0", plain) + " casting) · hidden saves " + Saved(whole, without) + (char)10);
            }

            List<Light> lights = new List<Light>(FindObjectsByType<Light>(FindObjectsSortMode.None));
            List<Light> sunlit = lights.FindAll(light => light.enabled && light.type == LightType.Directional && light.shadows != LightShadows.None);
            List<Light> lamps = lights.FindAll(light => light.enabled && light.type != LightType.Directional && light.shadows != LightShadows.None);
            List<Renderer> inside = new List<Renderer>();
            List<Renderer> excluders = new List<Renderer>();
            foreach (List<Renderer> held in families.Values)
            {
                foreach (Renderer renderer in held)
                {
                    if ((renderer.renderingLayerMask & MatchView.Inside) != 0 && renderer.shadowCastingMode != ShadowCastingMode.Off)
                    {
                        inside.Add(renderer);
                    }

                    if (Excluding(renderer))
                    {
                        excluders.Add(renderer);
                    }
                }
            }

            Dictionary<Light, LightShadows> shadowed = new Dictionary<Light, LightShadows>();
            sunlit.ForEach(light => shadowed[light] = light.shadows);
            lamps.ForEach(light => shadowed[light] = light.shadows);
            Dictionary<Renderer, ShadowCastingMode> cast = new Dictionary<Renderer, ShadowCastingMode>();
            inside.ForEach(renderer => cast[renderer] = renderer.shadowCastingMode);
            List<(string Named, Action Off, Action On)> toggles = new List<(string, Action, Action)>
            {
                ("the sun's shadows", () => sunlit.ForEach(light => light.shadows = LightShadows.None), () => sunlit.ForEach(light => light.shadows = shadowed[light])),
                ("the lamps' shadows (" + lamps.Count.ToString(plain) + ")", () => lamps.ForEach(light => light.shadows = LightShadows.None), () => lamps.ForEach(light => light.shadows = shadowed[light])),
                ("everything inside her casting (" + inside.Count.ToString(plain) + ")", () => inside.ForEach(renderer => renderer.shadowCastingMode = ShadowCastingMode.Off), () => inside.ForEach(renderer => renderer.shadowCastingMode = cast[renderer])),
                ("the sea's excluders (" + excluders.Count.ToString(plain) + ")", () => excluders.ForEach(renderer => renderer.enabled = false), () => excluders.ForEach(renderer => renderer.enabled = true)),
            };
            foreach ((string named, Action off, Action on) in toggles)
            {
                off();
                yield return Counted(without);
                on();
                told.Append("      without " + named + " saves " + Saved(whole, without) + (char)10);
            }

            (int groups, int farCulled) = view.FarCulled();
            told.Append("      far culling leaves " + farCulled.ToString(plain) + " of " + groups.ToString(plain) + " groups undrawn here (FarCull.Metres "
                + FarCull.Metres.ToString("F0", plain) + ")" + (char)10);
            float[] now = new float[4 + Weighed.Length];
            float[] then = new float[4 + Weighed.Length];
            yield return Paired(() => view.FarCulling = false, () => view.FarCulling = true, now, then);
            told.Append("      far culled " + Weighing(now) + (char)10 + "        all drawn " + Weighing(then) + (char)10);
            yield return Paired(() => view.KeepingStill = false, () => view.KeepingStill = true, now, then);
            told.Append("      props and rails kept in the lamps' shadows " + Weighing(now) + (char)10 + "        drawn into them every frame " + Weighing(then) + (char)10);
            yield return Paired(() => inside.ForEach(renderer => renderer.shadowCastingMode = ShadowCastingMode.Off), () => inside.ForEach(renderer => renderer.shadowCastingMode = cast[renderer]), now, then);
            told.Append("      everything inside her casting " + Weighing(now) + (char)10 + "        nothing inside her casting " + Weighing(then) + (char)10);
            QualitySettings.vSyncCount = vSync;
        }

        /// <summary>Whether a renderer draws only into the sea's excluder (its material HDRP's water exclusion).</summary>
        private static bool Excluding(Renderer renderer)
        {
            Material? first = renderer.sharedMaterial;
            return first != null && first.name.IndexOf("WaterExclusion", StringComparison.Ordinal) >= 0;
        }

        /// <summary>The family a renderer is counted in: the node under her piece it hangs from, a fitting's indoors or out, a figure, the sea's excluders apart.</summary>
        private static string Family(Renderer renderer)
        {
            if (renderer is SkinnedMeshRenderer)
            {
                return "figures";
            }

            if (renderer is ParticleSystemRenderer)
            {
                return "particles";
            }

            Transform at = renderer.transform;
            bool apart = false;
            while (at.parent != null && at.parent.name != "Ship" && !at.parent.name.StartsWith("Piece ", StringComparison.Ordinal))
            {
                apart |= at.name.StartsWith("Apart ", StringComparison.Ordinal);
                at = at.parent;
            }

            string family = at.name;
            if (family.StartsWith("Lamp · ", StringComparison.Ordinal))
            {
                family = "lamps";
            }

            if (family == "Fittings")
            {
                family += (apart ? " apart" : string.Empty) + (renderer.name.Contains("' glass") ? "' glass" : string.Empty)
                    + (renderer.name.Contains(" indoors") ? " indoors" : " outdoors");
            }

            if (at.parent == null)
            {
                family = "(not hers) " + family;
            }

            return family + (Excluding(renderer) ? " · sea excluder" : string.Empty);
        }

        /// <summary>A renderer's triangles, read off its mesh's index counts (which a mesh let go of in memory still has).</summary>
        private static long Triangles(Renderer renderer)
        {
            Mesh? mesh = renderer is SkinnedMeshRenderer skinned ? skinned.sharedMesh : renderer.GetComponent<MeshFilter>()?.sharedMesh;
            if (mesh == null)
            {
                return 0;
            }

            long triangles = 0;
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                triangles += (long)mesh.GetIndexCount(sub) / 3;
            }

            return triangles;
        }

        /// <summary>Each of Weighed's counters, the median of CountedFrames frames after CostSettleFrames.</summary>
        private static IEnumerator Counted(float[] into)
        {
            for (int frame = 0; frame < 8; frame++)
            {
                yield return null;
            }

            ProfilerRecorder[] recorders = new ProfilerRecorder[Weighed.Length];
            for (int at = 0; at < Weighed.Length; at++)
            {
                recorders[at] = ProfilerRecorder.StartNew(Weighed[at].Category, Weighed[at].Counter, CountedFrames);
            }

            for (int frame = 0; frame < CountedFrames; frame++)
            {
                yield return null;
            }

            for (int at = 0; at < Weighed.Length; at++)
            {
                List<long> values = new List<long>();
                for (int sample = 0; recorders[at].Valid && sample < recorders[at].Count; sample++)
                {
                    values.Add(recorders[at].GetSample(sample).Value);
                }

                values.Sort();
                into[at] = values.Count == 0 ? 0f : values[values.Count / 2];
                recorders[at].Dispose();
            }
        }

        private static string Counts(float[] counted)
        {
            CultureInfo plain = CultureInfo.InvariantCulture;
            List<string> parts = new List<string>();
            for (int at = 0; at < Weighed.Length; at++)
            {
                parts.Add(Weighed[at].Named + " " + counted[at].ToString("N0", plain));
            }

            return string.Join(" · ", parts);
        }

        private static string Saved(float[] whole, float[] without)
        {
            float[] saved = new float[whole.Length];
            for (int at = 0; at < whole.Length; at++)
            {
                saved[at] = whole[at] - without[at];
            }

            return Counts(saved);
        }

        /// <summary>How many times each of a pair is timed, in turn.</summary>
        public const int PairedTurns = 3;

        /// <summary>
        /// A pair timed in turn, PairedTurns times each, beginning with the first as things
        /// stand: the median of each one's medians into its own — the frame, the main thread,
        /// the render thread, the graphics card (Median), then each of Weighed's counters, which
        /// no other load on the machine moves. Leaves the first.
        /// </summary>
        /// <summary>
        /// What the people's copies in the sea's excluder cost a frame: every person's copy of
        /// every mesh it wears skinned and drawn (as down in her, under the sea's face), against
        /// none (as on her open decks), paired in turn inside the one run; each copy put back as
        /// it was after.
        /// </summary>
        private IEnumerator ExcluderCost(StringBuilder told)
        {
            List<(SkinnedMeshRenderer Copy, bool Was)> copies = new List<(SkinnedMeshRenderer, bool)>();
            foreach (SkinnedMeshRenderer mesh in FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None))
            {
                if (mesh.name.EndsWith(" sea excluder", StringComparison.Ordinal) && mesh.transform.root == view.transform.root)
                {
                    copies.Add((mesh, mesh.enabled));
                }
            }

            int vSync = QualitySettings.vSyncCount;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            float[] none = new float[4 + Weighed.Length];
            float[] all = new float[4 + Weighed.Length];
            yield return Paired(
                () => copies.ForEach(held => held.Copy.enabled = true), () => copies.ForEach(held => held.Copy.enabled = false), none, all);
            copies.ForEach(held => held.Copy.enabled = held.Was);
            QualitySettings.vSyncCount = vSync;
            CultureInfo plain = CultureInfo.InvariantCulture;
            told.Append("    the people's shapes in the sea's excluder (" + copies.Count.ToString(plain) + " copies) none " + Weighing(none) + (char)10
                + "      every one " + Weighing(all) + (char)10);
        }

        private static IEnumerator Paired(Action second, Action first, float[] firstInto, float[] secondInto)
        {
            int parts = firstInto.Length;
            List<float>[] firsts = new List<float>[parts];
            List<float>[] seconds = new List<float>[parts];
            for (int part = 0; part < parts; part++)
            {
                firsts[part] = new List<float>();
                seconds[part] = new List<float>();
            }

            float[] timed = new float[parts];
            for (int turn = 0; turn < PairedTurns; turn++)
            {
                first();
                yield return Weigh(timed);
                for (int part = 0; part < parts; part++)
                {
                    firsts[part].Add(timed[part]);
                }

                second();
                yield return Weigh(timed);
                for (int part = 0; part < parts; part++)
                {
                    seconds[part].Add(timed[part]);
                }
            }

            first();
            for (int part = 0; part < parts; part++)
            {
                firsts[part].Sort();
                seconds[part].Sort();
                firstInto[part] = firsts[part][firsts[part].Count / 2];
                secondInto[part] = seconds[part][seconds[part].Count / 2];
            }
        }

        /// <summary>The counters a pair is weighed by besides its time (Paired).</summary>
        private static readonly (string Named, ProfilerCategory Category, string Counter)[] Weighed =
        {
            ("draw calls", ProfilerCategory.Render, "Draw Calls Count"),
            ("shadow casters", ProfilerCategory.Render, "Shadow Casters Count"),
            ("triangles", ProfilerCategory.Render, "Triangles Count"),
        };

        /// <summary>A stretch's Median into into[0] to into[3], and the median of each of Weighed's counters over it after.</summary>
        private static IEnumerator Weigh(float[] into)
        {
            ProfilerRecorder[] recorders = new ProfilerRecorder[Weighed.Length];
            for (int at = 0; at < Weighed.Length; at++)
            {
                recorders[at] = ProfilerRecorder.StartNew(Weighed[at].Category, Weighed[at].Counter, CostFrames);
            }

            yield return Median(into);
            for (int at = 0; at < Weighed.Length; at++)
            {
                List<long> values = new List<long>();
                for (int sample = 0; recorders[at].Valid && sample < recorders[at].Count; sample++)
                {
                    values.Add(recorders[at].GetSample(sample).Value);
                }

                values.Sort();
                into[4 + at] = values.Count == 0 ? 0f : values[values.Count / 2];
                recorders[at].Dispose();
            }
        }

        /// <summary>A pair's line in captures.txt: its time, each part's, and each of Weighed's counters.</summary>
        private static string Weighing(float[] median)
        {
            CultureInfo plain = CultureInfo.InvariantCulture;
            StringBuilder line = new StringBuilder(median[0].ToString("F1", plain) + " ms (" + Split(median));
            for (int at = 0; at < Weighed.Length; at++)
            {
                line.Append(" · " + Weighed[at].Named + " " + median[4 + at].ToString("F0", plain));
            }

            return line.Append(")").ToString();
        }

        /// <summary>
        /// The median frame of a stretch, after frames for a change to settle, and of it the
        /// median of the main thread's, the render thread's and the graphics card's own time
        /// (FrameTimingManager; 0 where the player keeps none): into[0] to into[3].
        /// </summary>
        private static IEnumerator Median(float[] into)
        {
            for (int frame = 0; frame < CostSettleFrames; frame++)
            {
                yield return null;
            }

            List<float> frames = new List<float>();
            List<float>[] parts = { new List<float>(), new List<float>(), new List<float>() };
            for (int frame = 0; frame < CostFrames; frame++)
            {
                yield return null;
                frames.Add(Time.unscaledDeltaTime * 1000f);
                Spent(parts);
            }

            frames.Sort();
            into[0] = frames[frames.Count / 2];
            for (int part = 0; part < parts.Length && into.Length > part + 1; part++)
            {
                parts[part].Sort();
                into[part + 1] = parts[part].Count == 0 ? 0f : parts[part][parts[part].Count / 2];
            }
        }

        private static readonly FrameTiming[] Timing = new FrameTiming[1];

        /// <summary>The last frame's main thread, render thread and graphics card times, each added to its list, where the player keeps them.</summary>
        private static void Spent(List<float>[] parts)
        {
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, Timing) == 0)
            {
                return;
            }

            parts[0].Add((float)Timing[0].cpuMainThreadFrameTime);
            parts[1].Add((float)Timing[0].cpuRenderThreadFrameTime);
            parts[2].Add((float)Timing[0].gpuFrameTime);
        }

        /// <summary>The engine's counters of a frame kept beside the costs, where the player keeps them.</summary>
        private static readonly (string Named, ProfilerCategory Category, string Counter)[] Counters =
        {
            ("batches", ProfilerCategory.Render, "Batches Count"),
            ("set-pass calls", ProfilerCategory.Render, "SetPass Calls Count"),
            ("draw calls", ProfilerCategory.Render, "Draw Calls Count"),
            ("shadow casters", ProfilerCategory.Render, "Shadow Casters Count"),
            ("triangles", ProfilerCategory.Render, "Triangles Count"),
            ("bytes allocated", ProfilerCategory.Memory, "GC Allocated In Frame"),
        };

        /// <summary>
        /// What a frame has to draw: the renderers and lights the scene holds and how many are
        /// on, cast shadows or were seen, and the engine's counters (Counters), each the median
        /// of the frames they were kept over — what the costs are paid for.
        /// </summary>
        private static string Counted(List<(string Named, ProfilerRecorder Recorder)> counted)
        {
            CultureInfo plain = CultureInfo.InvariantCulture;
            int renderers = 0;
            int on = 0;
            int casting = 0;
            int seen = 0;
            foreach (Renderer renderer in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                renderers++;
                if (!renderer.enabled || !renderer.gameObject.activeInHierarchy)
                {
                    continue;
                }

                on++;
                casting += renderer.shadowCastingMode != ShadowCastingMode.Off ? 1 : 0;
                seen += renderer.isVisible ? 1 : 0;
            }

            int lights = 0;
            int lit = 0;
            int shadowing = 0;
            foreach (Light light in FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                lights++;
                lit += light.enabled && light.gameObject.activeInHierarchy ? 1 : 0;
                shadowing += light.enabled && light.shadows != LightShadows.None ? 1 : 0;
            }

            StringBuilder line = new StringBuilder("    drawn: " + renderers.ToString(plain) + " renderers, "
                + on.ToString(plain) + " on, " + casting.ToString(plain) + " of them casting shadows, "
                + seen.ToString(plain) + " seen · " + lights.ToString(plain) + " lights, " + lit.ToString(plain)
                + " on, " + shadowing.ToString(plain) + " shadowed");
            foreach ((string named, ProfilerRecorder recorder) in counted)
            {
                if (recorder.Valid && recorder.Count > 0)
                {
                    List<long> values = new List<long>();
                    for (int at = 0; at < recorder.Count; at++)
                    {
                        values.Add(recorder.GetSample(at).Value);
                    }

                    values.Sort();
                    line.Append(" · " + named + " " + values[values.Count / 2].ToString(plain));
                }

                recorder.Dispose();
            }

            return line.Append((char)10).ToString();
        }

        /// <summary>A median frame's split: main thread, render thread, graphics card.</summary>
        private static string Split(float[] median)
        {
            CultureInfo plain = CultureInfo.InvariantCulture;
            return "main " + median[1].ToString("F1", plain) + " · render " + median[2].ToString("F1", plain)
                + " · gpu " + median[3].ToString("F1", plain);
        }

        /// <summary>The line of captures.txt for the frames timed: the median, the hundredth worst and the worst.</summary>
        private static string Timed(List<float> frames, List<float> steps, List<bool> collected)
        {
            List<float> sorted = new List<float>(frames);
            sorted.Sort();
            CultureInfo plain = CultureInfo.InvariantCulture;
            int slow = 0;
            int slowOnStep = 0;
            int slowOnGarbage = 0;
            int collections = 0;
            float worstStep = 0f;
            for (int frame = 0; frame < frames.Count; frame++)
            {
                worstStep = Mathf.Max(worstStep, steps[frame]);
                collections += collected[frame] ? 1 : 0;
                if (frames[frame] > SlowMs)
                {
                    slow++;
                    slowOnStep += steps[frame] > frames[frame] * 0.5f ? 1 : 0;
                    slowOnGarbage += collected[frame] ? 1 : 0;
                }
            }

            return "frames · " + sorted.Count.ToString(plain) + " played with the cap off at "
                + Screen.width.ToString(plain) + "×" + Screen.height.ToString(plain) + " · median "
                + sorted[sorted.Count / 2].ToString("F1", plain) + " ms · 99th "
                + sorted[sorted.Count * 99 / 100].ToString("F1", plain) + " ms · worst "
                + sorted[sorted.Count - 1].ToString("F1", plain) + " ms · "
                + SystemInfo.graphicsDeviceName + (char)10
                + "    " + slow.ToString(plain) + " frames over " + SlowMs.ToString("F0", plain) + " ms, "
                + slowOnStep.ToString(plain) + " of them more than half spent stepping the sim, "
                + slowOnGarbage.ToString(plain) + " with a garbage collection in them · worst step "
                + worstStep.ToString("F1", plain) + " ms · " + collections.ToString(plain) + " frames with a collection"
                + (char)10;
        }

        /// <summary>What the sim has at a shot: the lines of captures.txt for it.</summary>
        private string Told(string shot, MatchRunner runner)
        {
            CultureInfo plain = CultureInfo.InvariantCulture;
            ShipPose pose = runner.Sim.Pose();
            ShipStructure? structure = runner.Sim.Config.Ship.Structure;
            StringBuilder line = new StringBuilder();
            line.Append(shot).Append(" · ").Append(MatchTranscript.Clock(runner.Tick()));
            line.Append(" · trim ").Append(pose.TrimDeg.ToString("+0.0;-0.0", plain)).Append("°");
            line.Append(" · list ").Append(pose.HeelDeg.ToString("+0.0;-0.0", plain)).Append("°");
            line.Append(" · sunk ").Append(pose.Sink.ToString("F2", plain)).Append(" m");
            line.Append(" · ").Append(runner.Sim.State.Remaining().ToString(plain)).Append(" seats in");
            Vec3 eye = view.EyeInShip;
            line.Append(" · eye x ").Append(eye.X.ToString("F1", plain));
            line.Append(" y ").Append(eye.Y.ToString("F1", plain));
            line.Append(" z ").Append(eye.Z.ToString("F1", plain));
            line.Append(" (").Append(pose.WorldHeight(eye).ToString("F1", plain)).Append(" m over the sea)");
            if (view.EyeDucked < MatchView.EyeHeight - 1e-6)
            {
                line.Append(" · ducked to ").Append(view.EyeDucked.ToString("F2", plain)).Append(" m over its feet");
            }
            line.Append((char)10);
            List<string> wet = new List<string>();
            for (int cell = 0; structure != null && cell < pose.Levels.Length; cell++)
            {
                FloodCell held = structure.Cells[cell];
                Vec3 floor = new Vec3((held.Low.X + held.High.X) * 0.5, held.Low.Y, (held.Low.Z + held.High.Z) * 0.5);
                double depth = pose.Levels[cell] - pose.WorldHeight(floor);
                if (depth > CellMap.Dry)
                {
                    wet.Add(held.Name + " " + depth.ToString("F2", plain) + " m");
                }
            }

            line.Append("    water over the middle of the floor of: ");
            line.Append(wet.Count != 0 ? string.Join(", ", wet) : "no cell").Append((char)10);
            line.Append("    sheets of water pouring through her openings, with their froth: ").Append(view.PoursShown().ToString(plain)).Append((char)10);
            line.Append("    glass and pockets: ").Append(view.GlassAndPockets()).Append((char)10);
            line.Append("    the eye: ").Append(view.EyeUnderCellWater ? "under its cell's water" : "not under a cell's water");
            line.Append(", lit by ").Append(((ShipPower.Power)pose.LitAt(eye)).ToString().ToLowerInvariant());
            line.Append(", its fill at ").Append(view.EyeFillShare.ToString("F2", plain)).Append((char)10);
            List<string> doors = new List<string>();
            foreach (KeyValuePair<string, double> door in pose.DoorsShut)
            {
                doors.Add(door.Key + " " + (DoorLeaves.ShutIn(pose, door.Key) * 100.0).ToString("F0", plain) + "%");
            }

            if (doors.Count != 0)
            {
                line.Append("    watertight doors shut: ").Append(string.Join(", ", doors)).Append((char)10);
            }

            return line.ToString();
        }
    }
}
