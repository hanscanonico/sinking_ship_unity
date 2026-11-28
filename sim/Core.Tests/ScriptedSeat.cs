using System.Collections.Generic;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// A seat played by a seeded script, where the Godot tests fill a match with bots: until
    /// the bots are ported it is what makes a match's seats walk, shove, brace, jump and
    /// grab. Every few ticks it picks another seat still in and makes for it — or wanders —
    /// and presses what its draws say, a shove held long enough, now and then, to charge. It
    /// reads the snapshot it is shown and nothing else, and draws from a stream of its own
    /// (SeedStreams, by seat), so the same seed plays the same match.
    /// </summary>
    public sealed class ScriptedSeat : InputSource
    {
        private readonly int _seat;
        private readonly SimRng _rng;
        private Dictionary<string, object>? _snapshot;
        private Vec2i _move;
        private int _look;
        private int _held;
        private int _pressUntil;
        private int _until;

        public ScriptedSeat(long seed, int seat)
        {
            _seat = seat;
            _rng = SeedStreams.Derive(seed, seat);
        }

        /// <summary>One scripted seat per seat of a match, drawn from its seed.</summary>
        public static List<InputSource> Fill(MatchConfig config)
        {
            List<InputSource> sources = new List<InputSource>();
            for (int seat = 0; seat < config.Seats; seat++)
            {
                sources.Add(new ScriptedSeat(config.MatchSeed, seat));
            }

            return sources;
        }

        public override InputFrame? NextFrame(int tick)
        {
            if (tick >= _until)
            {
                Choose(tick);
            }

            return new InputFrame(_seat, tick, _move, tick < _pressUntil ? _held : 0, _look);
        }

        public override void Observe(Dictionary<string, object> snapshot, ShipPose pose)
        {
            _snapshot = snapshot;
        }

        private void Choose(int tick)
        {
            _until = tick + _rng.RandiRange(6, 20);
            Vec2 way = Vec2.FromAngle(_rng.RandiRange(0, 255) / 256.0 * SimMath.Tau);
            if (_snapshot != null && _rng.RandiRange(0, 9) < 7)
            {
                List<Dictionary<string, object>> seats = Snapshots.Seats(_snapshot);
                Dictionary<string, object> other = seats[_rng.RandiRange(0, seats.Count - 1)];
                Vec3 mine = (Vec3)seats[_seat]["pos"];
                Vec3 theirs = (Vec3)other["pos"];
                Vec2 toward = new Vec2(theirs.X - mine.X, theirs.Z - mine.Z);
                if (!(bool)other["out"] && toward.Length() > 0.01)
                {
                    way = toward.Normalized();
                }
            }

            _look = InputFrame.QuantizeYaw(way.Angle());
            _move = _rng.RandiRange(0, 3) == 0 ? new Vec2i(0, 0) : InputFrame.Quantize(way);
            _held = 0;
            int press = _rng.RandiRange(0, 9);
            if (press < 4)
            {
                _held = InputFrame.Shove;
            }
            else if (press == 4)
            {
                _held = InputFrame.Brace;
            }
            else if (press == 5)
            {
                _held = InputFrame.Jump;
            }
            else if (press == 6)
            {
                _held = InputFrame.Grab;
            }

            _pressUntil = tick + _rng.RandiRange(1, 30);
        }
    }
}
