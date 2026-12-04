using System;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Net
{
    /// <summary>
    /// A player's side of a server's rooms (SH12), engine-free, so the menu, a headless
    /// autoplayer and the tests drive the same one. It says HELLO with the display name as the
    /// connection opens; then, on the caller's word, it creates a room, joins one by its code,
    /// asks for a quick game with whoever else is asking, starts the match as the room's host,
    /// watches its matches rather than plays them, or leaves. What the server says comes back
    /// as events and in State and Roster. As a match begins, Began gives its config — at the
    /// pace and with the bonuses BEGIN said, the server's, never this end's own — and this
    /// client's seat, and Play() the RemoteMatch a scene steps, the server's snapshots routed
    /// to it from here. Poll() reads the wire: call it every frame, a match on or not.
    ///
    /// A match the physics sinks begins only once the server's timeline has come as far as
    /// its first page, its header checked against the digest BEGIN carried and each page
    /// against the digest its header claims: this end plays the server's sinking and never
    /// bakes one (D11). A timeline that does not check out, or whose hit this end cannot draw
    /// again, is refused — TIMELINE — and the connection let go.
    ///
    /// A packet of another protocol version or another match's data is the server's refusal
    /// of this client, and closes it with VERSION or DATA; so is any refusal before the
    /// server's WELCOME.
    /// </summary>
    public sealed class RoomClient
    {
        /// <summary>The server took the HELLO: rooms may be created and joined.</summary>
        public event Action? Welcomed;

        /// <summary>
        /// The server refused what was asked — a RoomCodec.Refusal — and the client stays where
        /// it was; one that ends the connection comes as Closed instead.
        /// </summary>
        public event Action<int>? Refused;

        /// <summary>The room changed, or was left or closed: Roster is null then.</summary>
        public event Action<RoomRoster?>? RosterChanged;

        /// <summary>The room's match began: its config, and this client's seat — -1 when it only watches.</summary>
        public event Action<MatchConfig, int>? Began;

        /// <summary>The connection is over: a RoomCodec.Refusal, or -1 when it was lost or never made.</summary>
        public event Action<int>? Closed;

        public enum ClientState
        {
            Connecting,
            Lobby,
            Room,
            Playing,
            Closed,
        }

        public ClientState State = ClientState.Connecting;

        /// <summary>The room this client is in, as last sent; null in none.</summary>
        public RoomRoster? Roster;

        /// <summary>Why the connection is over, as Closed said.</summary>
        public int CloseReason = -1;

        private readonly Transport _wire;
        private readonly RoomCodec _codec;
        private readonly MatchRules _matchRules;
        private readonly NetRules _net;
        private readonly string _name;
        private int _server = -1;

        /// <summary>The match begun, until Play() takes it.</summary>
        private MatchConfig? _config;
        private int _seat = -1;

        /// <summary>The playing match's share of the wire; null while none is played.</summary>
        private SharedTransport? _share;

        /// <summary>
        /// The digest BEGIN gave the match's timeline, "" for none; the timeline as far as it has
        /// come; and whether Began has gone out.
        /// </summary>
        private string _digest = "";
        private SinkTimeline? _timeline;
        private bool _begun;

        /// <summary>
        /// Whether this client left its room and has asked for no other since: what the room
        /// sent before the server read the leave is no longer this client's.
        /// </summary>
        private bool _left;

        /// <summary>The code of the room joined, until its first roster comes; "" when none is awaited.</summary>
        private string _joiningCode = "";

        /// <summary>
        /// A client over a wire of a match rules' matches, played to the net rules — the data
        /// the server must have too — known by a display name.
        /// </summary>
        public RoomClient(Transport wire, MatchRules matchRules, NetRules netRules, string displayName)
        {
            _wire = wire;
            _matchRules = matchRules;
            _net = netRules;
            _name = displayName;
            _codec = new RoomCodec(RoomServer.DataHash(matchRules, netRules));
        }

        public void CreateRoom()
        {
            _left = false;
            _joiningCode = "";
            Send(_codec.EncodeBare(WireCodec.Kind.Create));
        }

        /// <summary>Asks for a quick game: a room with every other player asking for one, whose match starts on its own.</summary>
        public void QuickGame()
        {
            _left = false;
            _joiningCode = "";
            Send(_codec.EncodeBare(WireCodec.Kind.Quick));
        }

        /// <summary>Joins the room a code names, however it is cased.</summary>
        public void JoinRoom(string code)
        {
            _left = false;
            _joiningCode = RoomCodec.NormalizeCode(code);
            Send(_codec.EncodeJoin(code));
        }

        /// <summary>Starts the room's match: the host's alone to do.</summary>
        public void StartMatch()
        {
            Send(_codec.EncodeBare(WireCodec.Kind.Start));
        }

        /// <summary>Watches the room's matches without a seat when on, else plays them: while the room waits.</summary>
        public void Watch(bool on)
        {
            Send(_codec.EncodeWatch(on));
        }

        public void LeaveRoom()
        {
            if (State != ClientState.Room && State != ClientState.Playing)
            {
                return;
            }

            Send(_codec.EncodeBare(WireCodec.Kind.Leave));
            _left = true;
            _joiningCode = "";
            _share = null;
            State = ClientState.Lobby;
            Roster = null;
            RosterChanged?.Invoke(Roster);
        }

        /// <summary>Ends the connection.</summary>
        public void HangUp()
        {
            if (_server >= 0)
            {
                _wire.Close(_server);
            }

            Close(-1);
        }

        /// <summary>
        /// The match Began announced, played with a source's frames for this client's seat — or
        /// only watched, with no seat and no source: the RemoteMatch to step.
        /// </summary>
        public RemoteMatch Play(InputSource? source)
        {
            _share = new SharedTransport(_wire);
            return new RemoteMatch(new MatchClient(_config!, _net, _share, _server, _seat, source, null, _codec.Wire));
        }

        /// <summary>
        /// Reads what has come: the connection opening or closing, the server's answers, its
        /// pings — answered at once — and the playing match's snapshots, handed on to it.
        /// </summary>
        public void Poll()
        {
            if (State == ClientState.Closed)
            {
                return;
            }

            foreach (int peer in _wire.Opened())
            {
                if (_server < 0)
                {
                    _server = peer;
                    Send(_codec.EncodeHello(_name));
                }
            }

            foreach (int peer in _wire.Closed())
            {
                if (peer == _server || _server < 0)
                {
                    Close(-1);
                    return;
                }
            }

            foreach (Transport.Packet packet in _wire.Receive())
            {
                if (packet.Peer != _server)
                {
                    continue;
                }

                switch (_codec.Wire.MismatchOf(packet.Bytes))
                {
                    case WireCodec.Mismatch.Version:
                        OnRefused((int)RoomCodec.Refusal.Version);
                        break;
                    case WireCodec.Mismatch.Data:
                        OnRefused((int)RoomCodec.Refusal.Data);
                        break;
                    case WireCodec.Mismatch.None:
                        Read(packet);
                        break;
                }

                if (State == ClientState.Closed)
                {
                    return;
                }
            }
        }

        private void Read(Transport.Packet packet)
        {
            RoomCodec.Message? message = _codec.Decode(packet.Bytes);
            if (message == null)
            {
                return;
            }

            switch (message.Kind)
            {
                case WireCodec.Kind.Welcome:
                    State = ClientState.Lobby;
                    Welcomed?.Invoke();
                    break;
                case WireCodec.Kind.Refused:
                    OnRefused((int)message.Value);
                    break;
                case WireCodec.Kind.Roster:
                    if (_left || (_joiningCode.Length != 0 && message.Roster!.Code != _joiningCode))
                    {
                        return;
                    }

                    _joiningCode = "";
                    Roster = message.Roster;
                    if (!Roster!.Playing)
                    {
                        _share = null;
                        State = ClientState.Room;
                    }
                    else if (State != ClientState.Playing)
                    {
                        State = ClientState.Room;
                    }

                    RosterChanged?.Invoke(Roster);
                    break;
                case WireCodec.Kind.Begin:
                    if (Roster != null && !_left && _joiningCode.Length == 0)
                    {
                        Begin(message);
                    }

                    break;
                case WireCodec.Kind.Timeline:
                    if (!_left && _joiningCode.Length == 0)
                    {
                        TakeTimeline(message);
                    }

                    break;
                case WireCodec.Kind.Snapshot:
                    _share?.Deliver(packet);
                    break;
                case WireCodec.Kind.Ping:
                    Send(_codec.EncodeStamp(WireCodec.Kind.Pong, message.Value));
                    break;
            }
        }

        private void OnRefused(int reason)
        {
            if (RoomCodec.EndsConnection(reason) || State == ClientState.Connecting)
            {
                _wire.Close(_server);
                Close(reason);
                return;
            }

            // A join refused is a join no longer awaited.
            _joiningCode = "";
            if (reason == (int)RoomCodec.Refusal.RoomClosed)
            {
                _share = null;
                State = ClientState.Lobby;
                Roster = null;
                RosterChanged?.Invoke(Roster);
            }

            Refused?.Invoke(reason);
        }

        /// <summary>
        /// Takes up the match BEGIN announces, when it is one this client's data can play; one
        /// it cannot is refused — DATA — and the connection let go, so the server waits on no
        /// load that will never come.
        /// </summary>
        private void Begin(RoomCodec.Message message)
        {
            int seats = message.Seats;
            if (seats < _matchRules.Ship!.MinSeats || seats > _matchRules.Ship.MaxSeats)
            {
                OnRefused((int)RoomCodec.Refusal.Data);
                return;
            }

            _config = RoomServer.ConfigFor(_matchRules, message.Value, message.Fast, message.Bonuses, seats);

            // No seat is a bot here: the server plays its bots (D11). Counted so, the client's
            // match has none of their shapes built ahead (ShapeWarmer) that nothing here claims.
            _config.Humans = seats;
            _seat = message.Seat;
            State = ClientState.Playing;
            _digest = message.Text;
            _timeline = null;
            _begun = _digest.Length == 0;
            if (_begun)
            {
                Began?.Invoke(_config, _seat);
            }
        }

        /// <summary>
        /// Takes a section of the match's timeline: its header, checked against BEGIN's digest,
        /// or its next page, checked against the header's claim; the match begins once the first
        /// page is in and its hit drawn again here. Anything else is refused.
        /// </summary>
        private void TakeTimeline(RoomCodec.Message message)
        {
            if (State != ClientState.Playing || _digest.Length == 0)
            {
                return;
            }

            if (_timeline == null)
            {
                byte[] header = message.Bytes;
                SinkTimeline? opened = message.Value == 0 && SinkTimeline.DigestClaimed(header) == _digest
                    ? SinkTimeline.Opened(header)
                    : null;
                if (opened == null)
                {
                    OnRefused((int)RoomCodec.Refusal.Timeline);
                    return;
                }

                _timeline = opened;
            }
            else if (message.Value != _timeline.Sections().Count || !_timeline.AddPage(message.Bytes))
            {
                OnRefused((int)RoomCodec.Refusal.Timeline);
                return;
            }

            if (_begun || (_timeline.Count() == 0 && _timeline.Total() > 0))
            {
                return;
            }

            if (!_config!.ReceiveSinking(_timeline))
            {
                OnRefused((int)RoomCodec.Refusal.Timeline);
                return;
            }

            _begun = true;
            Began?.Invoke(_config, _seat);
        }

        private void Send(byte[] bytes)
        {
            if (_server >= 0 && State != ClientState.Closed)
            {
                _wire.Send(_server, bytes);
            }
        }

        private void Close(int reason)
        {
            if (State == ClientState.Closed)
            {
                return;
            }

            State = ClientState.Closed;
            CloseReason = reason;
            _share = null;
            Closed?.Invoke(reason);
        }
    }
}
