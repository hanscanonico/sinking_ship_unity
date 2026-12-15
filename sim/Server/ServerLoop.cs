using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using SinkingShip.Core;
using SinkingShip.Core.Net;
using SinkingShip.Socket;

namespace SinkingShip.Server
{
    /// <summary>
    /// The Godot game's `--server` (ServerLoop, SH12): RoomServer's rooms over a
    /// WebSocketTransport, headless. The socket is read every frame and the rooms stepped a
    /// beat at a time at 30 Hz — each room's match made ready on a thread of its own
    /// (ThreadWork), so no room waits on another's bake —, every line of the server's log written with the time of day
    /// and flushed as it is, since a container's stdout is a pipe. Room codes are drawn from
    /// the system's CSPRNG (SecureDraws) whatever the flags, match seeds too unless --seed
    /// asks for a run that repeats; the server is served once --matches matches have
    /// finished. Not ported: --crew, the Godot game's tool for holding a server and its
    /// played sessions to one clock.
    /// </summary>
    public sealed class ServerLoop
    {
        /// <summary>A hitch is caught up this many beats at most: past it the matches run late rather than fast-forward.</summary>
        public const int MaxBeatsPerFrame = 5;

        private readonly WebSocketTransport _socket;
        private readonly RoomServer _rooms;
        private readonly TextWriter _log;
        private readonly Func<string> _timeOfDay;
        private readonly int _matches;
        private double _accumulator;
        private int _finished;
        private bool _stopped;

        /// <summary>The rules served by.</summary>
        public readonly ServerRules Rules;

        private ServerLoop(
            WebSocketTransport socket,
            ServerRules rules,
            NetRules netRules,
            MatchRules matchRules,
            Draws[] draws,
            int matches,
            TextWriter log,
            Func<string> timeOfDay)
        {
            _socket = socket;
            Rules = rules;
            _log = log;
            _timeOfDay = timeOfDay;
            _matches = matches;
            Stopwatch clock = Stopwatch.StartNew();
            _rooms = new RoomServer(socket, rules, netRules, matchRules, draws[0], draws[1], () => clock.ElapsedTicks * 1_000_000L / Stopwatch.Frequency, new ThreadWork());
            _rooms.Logged += Say;
            _rooms.MatchFinished += _ => _finished += 1;
        }

        /// <summary>The port listened on: the system's choice when the rules or --port asked for 0.</summary>
        public int Port => _socket.Port;

        /// <summary>The rooms served.</summary>
        public RoomServer Rooms => _rooms;

        /// <summary>Whether the matches asked for have all finished, or Stop was called.</summary>
        public bool Served => _stopped || (_matches > 0 && _finished >= _matches);

        /// <summary>
        /// What a server draws its match seeds from and its room codes from, in that order:
        /// codes from the system's CSPRNG whatever the seed says, seeds too unless it is a
        /// seed (0 or more) asking for runs that repeat.
        /// </summary>
        public static Draws[] DrawsFor(long seed)
        {
            SecureDraws secure = new SecureDraws();
            if (seed < 0)
            {
                return new Draws[] { secure, secure };
            }

            SimRng seeded = new SimRng { Seed = seed };
            return new Draws[] { new SeededDraws(seeded), secure };
        }

        /// <summary>
        /// A server of the args' data listening as they and its rules say, its log written to
        /// log; null, every problem written to errors, when the args, the data or the port
        /// will not serve. A test adjusts the rules once they have passed (a port of 0, which
        /// the rules refuse, for one the system picks).
        /// </summary>
        public static ServerLoop? Start(ServerArgs args, TextWriter log, TextWriter errors, Func<ServerRules, ServerRules>? adjust = null)
        {
            List<string> problems = new List<string>(args.Problems);
            ServerRules? rules = null;
            NetRules? netRules = null;
            MatchRules? matchRules = null;
            if (problems.Count == 0)
            {
                try
                {
                    rules = ServerRules.LoadDefault(args.Data);
                    netRules = NetRules.LoadDefault(args.Data);
                    matchRules = MatchRules.Load(args.Data);
                }
                catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is FormatException || error is InvalidDataException)
                {
                    problems.Add("data: " + error.Message);
                }
            }

            if (problems.Count == 0)
            {
                problems.AddRange(RoomServer.Problems(rules!, netRules!, matchRules!));
            }

            if (problems.Count > 0)
            {
                Fail(errors, problems);
                return null;
            }

            if (adjust != null)
            {
                rules = adjust(rules!);
            }

            return Start(rules!, netRules!, matchRules!, args, log, errors, () => DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture));
        }

        /// <summary>A server of the rules given, listening as the args and the rules say; null, the reason written to errors, when the port will not serve.</summary>
        public static ServerLoop? Start(
            ServerRules rules,
            NetRules netRules,
            MatchRules matchRules,
            ServerArgs args,
            TextWriter log,
            TextWriter errors,
            Func<string> timeOfDay)
        {
            int port = args.Port > 0 ? args.Port : rules.Port;
            string address = args.BindAddress.Length > 0 ? args.BindAddress : rules.BindAddress;
            WebSocketTransport socket = new WebSocketTransport();
            if (!socket.Listen(port, address, rules))
            {
                Fail(errors, new List<string> { "server: cannot listen on " + address + ":" + port + " — " + socket.LastError });
                return null;
            }

            long seed = args.Choices.SeedNumber();
            ServerLoop loop = new ServerLoop(socket, rules, netRules, matchRules, DrawsFor(seed), args.Matches, log, timeOfDay);
            if (seed >= 0)
            {
                loop.Say("warning: --seed makes every match's seed predictable: never on a public server");
            }

            loop.Say(
                "listening on ws://" + address + ":" + loop.Port.ToString(CultureInfo.InvariantCulture)
                + " · protocol " + WireCodec.ProtocolVersion.ToString(CultureInfo.InvariantCulture)
                + " · data " + RoomServer.DataHash(matchRules, netRules).Substring(0, WireCodec.HashBytes * 2));
            return loop;
        }

        /// <summary>
        /// One frame of so many seconds: what has come is taken in, and the rooms stepped a
        /// beat for every thirtieth of a second the frames have run, MaxBeatsPerFrame at most.
        /// </summary>
        public void Frame(double seconds)
        {
            if (Served)
            {
                return;
            }

            _socket.Poll();
            _rooms.TakeIn();
            _accumulator += seconds;
            int beats = 0;
            while (_accumulator >= Ticks.SecondsPerTick && beats < MaxBeatsPerFrame)
            {
                _accumulator -= Ticks.SecondsPerTick;
                beats += 1;
                _rooms.Step();
                _socket.Poll();
            }

            if (beats == MaxBeatsPerFrame)
            {
                _accumulator = SimMath.Min(_accumulator, Ticks.SecondsPerTick);
            }

            if (_matches > 0 && _finished >= _matches)
            {
                Say("served " + _finished.ToString(CultureInfo.InvariantCulture) + " match(es): quitting");
                Stop();
            }
        }

        /// <summary>Stops listening and lets every connection go.</summary>
        public void Stop()
        {
            if (_stopped)
            {
                return;
            }

            _stopped = true;
            _socket.Shut();
            _socket.Poll();
        }

        private void Say(string line)
        {
            _log.WriteLine(_timeOfDay() + " " + line);
            _log.Flush();
        }

        private static void Fail(TextWriter errors, List<string> problems)
        {
            errors.WriteLine(string.Join("\n", problems));
            errors.Flush();
        }
    }
}
