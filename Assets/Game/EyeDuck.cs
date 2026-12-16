using System;
using System.Collections.Generic;
using SinkingShip.Core;

namespace SinkingShip.Game
{
    /// <summary>
    /// The height of a seat's eye over its feet as it is drawn (the Rust game's ADR 0079): eased
    /// in time toward where it wants to stand — DuckTime going down, RiseTime coming up, the
    /// same at any frame rate — and never over the room it has, so it goes under a deck's edge
    /// ducked already and rises smoothly once clear. How high it may stand and how high it wants
    /// to are the sim's rule (EyeRoom), asked for the seat looked through at its feet as drawn
    /// (Wanted). Only a seat on its feet and not climbing or hanging ducks: one aloft, afloat or
    /// on a ladder stands its EyeHeight, and the ease carries it across the change.
    /// </summary>
    public sealed class EyeDuck
    {
        /// <summary>How long the eye takes to go most of the way down to where it ducks, and most of the way back up, in seconds: its ease's time constants.</summary>
        public const double DuckTime = 0.07;
        public const double RiseTime = 0.15;

        private readonly EyeRooms _rooms = new EyeRooms();

        /// <summary>The seat it was last drawn for, -1 for none, and how high.</summary>
        private int _seat = -1;
        private double _height;

        /// <summary>
        /// The height to draw a seat's eye at, so many seconds after the last frame: where it
        /// wants to stand at once in a seat's first frame (or a cut to another seat's eyes), else
        /// eased there, and at most room.
        /// </summary>
        public double Step(int seat, double room, double wanted, double dt)
        {
            double goal = Math.Min(wanted, room);
            double height = goal;
            if (_seat == seat && seat >= 0)
            {
                double time = goal < _height ? DuckTime : RiseTime;
                height = goal + ((_height - goal) * Math.Exp(-Math.Max(dt, 0.0) / time));
            }

            height = Math.Min(height, room);
            _seat = seat;
            _height = height;
            return height;
        }

        /// <summary>Forgets the seat it drew: the next frame starts where its seat wants to stand.</summary>
        public void Forget()
        {
            _seat = -1;
        }

        /// <summary>
        /// How high over its feet the eye of a seat with its entry so may stand, and how high it
        /// wants to: EyeRoom's height at its feet in the frame of the surfaces it stands on (its
        /// blockers as they stand under the pose those honour, a fallen funnel's only to where it
        /// broke off), lower yet for what it walks under along its going, and a crawler's at
        /// CrawlEye. A seat off its feet, climbing or hanging stands its whole height.
        /// </summary>
        public (double Room, double Wanted) Wanted(Dictionary<string, object> entry, int piece, int up, Vec3 feet, Surfaces here, BrawlRules rules)
        {
            if ((bool)entry["out"]
                || (int)entry["state"] != (int)PlayerState.PlayerBody.Grounded
                || (int)entry["climb"] > 0
                || (int)entry["hang"] != 0)
            {
                return (EyeClearance.EyeHeight, EyeClearance.EyeHeight);
            }

            return Wanted(piece, up, feet, (Vec3)entry["vel"], here, rules);
        }

        /// <summary>The same for a seat on its feet at feet going at so many metres a second, in ship space: a station's eye (MatchView.StationDucks) stands still.</summary>
        public (double Room, double Wanted) Wanted(int piece, int up, Vec3 feet, Vec3 velocity, Surfaces here, BrawlRules rules)
        {
            Basis toFrame = Faces.ToFrame(up);
            Vec3 inFrame = toFrame * feet;
            Vec3 going = toFrame * velocity;
            EyeRoom room = _rooms.Of(piece, up, here.MadeOf);
            Func<int, double, double> topOf = (blocker, _) => here.BlockerTop(blocker);
            double may = room.EyeHeightAt(inFrame, rules.StepHeight, topOf);
            double ahead = room.EyeHeightAhead(inFrame, going, rules.StepHeight, topOf);
            bool crawling = rules.HeightAt(here, inFrame) < rules.BodyHeight;
            return (may, EyeClearance.Settled(ahead, crawling));
        }
    }
}
