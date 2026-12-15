using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using SinkingShip.Core.Net;

namespace SinkingShip.Socket
{
    /// <summary>
    /// The wire between processes (SH12, Q8), the Godot game's WebSocketTransport: a server
    /// listening for clients, or a client whose one peer is the server, ServerPeer. Each
    /// packet is one binary message, its bytes exactly a WireCodec packet. It is reliable and
    /// ordered (TCP), so a lost segment holds up what follows it (R8): input redundancy and
    /// full snapshots make that cost latency, never a desync.
    ///
    /// The sockets are worked on the thread pool, and nothing they hear reaches the caller
    /// until Poll, which whoever owns this calls every frame on its own thread: what has
    /// opened, come and closed since is taken in then, in the order it happened, and Opened,
    /// Closed and Receive answer from what was taken in — as the engine's peer answers after
    /// its poll(). Every other call is the owner's thread's too.
    ///
    /// Where Godot's WebSocketMultiplayerPeer is copied: a server's peers are numbered from 2
    /// in the order they connect (the engine draws them at random; nothing above reads the
    /// number but as a key), and its own handshake is no more than the WebSocket one, since no
    /// packet crosses between the two games (docs/porting.md). Its buffers are held as the
    /// engine holds them: a peer is read no further while a buffer's worth of what it sent is
    /// unread (TCP then holds the sender back), a message larger than that buffer ends its
    /// connection, and a packet that would put more than the outbound buffer, or more packets
    /// than it may queue, in a peer's way out is not sent.
    /// </summary>
    public sealed class WebSocketTransport : Transport
    {
        /// <summary>Who the server is to a client.</summary>
        public const int ServerPeer = 1;

        /// <summary>
        /// A client's buffers and handshake when none are given: the engine's defaults, which
        /// the Godot game's client keeps.
        /// </summary>
        public const int DefaultBufferBytes = 65535;
        public const int DefaultQueuedPackets = 4096;
        public const double DefaultHandshakeTimeout = 3.0;

        /// <summary>The longest HTTP request a client's handshake may send.</summary>
        public const int RequestBytes = 8192;

        /// <summary>How long a closing connection waits for what it still has to send, and its close to be heard.</summary>
        public const double CloseTimeout = 1.0;

        /// <summary>
        /// The sockets a server holds open for each of max_connections, those still shaking
        /// hands counted: a connection's own, and one more for a client reconnecting before
        /// its last is let go (the Rust port's).
        /// </summary>
        public const int SocketsPerConnection = 2;

        private const string AcceptGuid = "258EAFA5-E914-47DA-95CA-C5AB0DC85B11";

        private enum Happening
        {
            Opened,
            Came,
            Closed,

            /// <summary>A client's connection that could not be made: the server closed, never opened.</summary>
            Failed,
        }

        /// <summary>What a socket heard, waiting for the next Poll.</summary>
        private readonly struct Heard
        {
            public readonly Happening What;
            public readonly Link Link;
            public readonly byte[] Bytes;

            public Heard(Happening what, Link link, byte[] bytes)
            {
                What = what;
                Link = link;
                Bytes = bytes;
            }
        }

        /// <summary>One connection: its socket, its way out and what of its way in is unread.</summary>
        private sealed class Link
        {
            public readonly int Peer;

            /// <summary>The Listen or Dial it came of: one from before the last Shut is let go.</summary>
            public readonly int Epoch;
            public readonly WebSocket Socket;
            public readonly TcpClient? Tcp;

            /// <summary>The server's count it is held in, and the address it came from; null for a client's.</summary>
            public Admission? CountedIn;
            public IPAddress? From;
            public readonly CancellationTokenSource Stop = new CancellationTokenSource();
            public readonly ConcurrentQueue<byte[]> Out = new ConcurrentQueue<byte[]>();
            public readonly SemaphoreSlim Sendable = new SemaphoreSlim(0);
            public readonly SemaphoreSlim Readable = new SemaphoreSlim(0);

            /// <summary>Bytes and packets queued to go out and not yet gone.</summary>
            public long Held;
            public int Queued;

            /// <summary>Bytes heard from the peer and not yet handed out by Receive.</summary>
            public long Unread;

            /// <summary>Set once the owner has asked to close: the way out empties, then the socket closes.</summary>
            public int Closing;

            /// <summary>Set once the closing has been told, so it is told once.</summary>
            public int Told;

            public Link(int peer, int epoch, WebSocket socket, TcpClient? tcp)
            {
                Peer = peer;
                Epoch = epoch;
                Socket = socket;
                Tcp = tcp;
            }
        }

        private readonly ConcurrentQueue<Heard> _heard = new ConcurrentQueue<Heard>();
        private readonly ConcurrentDictionary<int, Link> _links = new ConcurrentDictionary<int, Link>();

        /// <summary>The peers whose connection is open, as the owner knows it.</summary>
        private readonly HashSet<int> _live = new HashSet<int>();

        private List<int> _opened = new List<int>();
        private List<int> _closed = new List<int>();
        private List<Packet> _inbox = new List<Packet>();
        private readonly List<Link> _inboxLinks = new List<Link>();

        private TcpListener? _listener;
        private int _nextPeer = ServerPeer;

        /// <summary>Counts the Shuts: a connection still being made when one came is let go.</summary>
        private int _epoch;

        private int _inboundBytes = DefaultBufferBytes;
        private int _outboundBytes = DefaultBufferBytes;
        private int _queuedPackets = DefaultQueuedPackets;
        private double _handshakeTimeout = DefaultHandshakeTimeout;

        /// <summary>The sockets the last Listen holds open, counted; null before one.</summary>
        public Admission? Admitted { get; private set; }

        /// <summary>The port a server listens on, the one the system gave when it was asked for port 0.</summary>
        public int Port { get; private set; }

        /// <summary>Packets taken in by Poll and not yet handed out by Receive.</summary>
        public int Pending => _inbox.Count;

        /// <summary>Why the last Listen or Dial could not start, or "" when it did.</summary>
        public string LastError { get; private set; } = "";

        /// <summary>
        /// Listens on a bind address and port for clients ("" or "*" for every address, port 0
        /// for one the system picks, Port), each held to the rules: a second's packets at most
        /// unread, a message no bigger, and handshake_timeout to finish its handshake; at most
        /// SocketsPerConnection times max_connections sockets open, and players_per_room from
        /// one address but loopback (Admission: a household's or a LAN party's room), the next
        /// closed as it is accepted. A
        /// client's way out holds twice outbound_backlog, so RoomServer drops a client that has
        /// stopped reading before it is full — and as many packets as that holds of the
        /// smallest, so it is the bytes that run out first. False, with LastError, when the
        /// port cannot be had.
        /// </summary>
        public bool Listen(int port, string bindAddress, ServerRules rules)
        {
            _inboundBytes = rules.PacketBytes * rules.PacketsPerSecond;
            _outboundBytes = rules.OutboundBacklog * 2;
            _queuedPackets = _outboundBytes / (2 + WireCodec.HashBytes);
            _handshakeTimeout = rules.HandshakeTimeout;
            IPAddress address;
            if (bindAddress.Length == 0 || bindAddress == "*")
            {
                address = IPAddress.Any;
            }
            else if (!IPAddress.TryParse(bindAddress, out address!))
            {
                LastError = "not an address: " + bindAddress;
                return false;
            }

            try
            {
                TcpListener listener = new TcpListener(address, port);
                listener.Start();
                _listener = listener;
                Port = ((IPEndPoint)listener.LocalEndpoint).Port;
            }
            catch (SocketException error)
            {
                LastError = error.Message;
                return false;
            }

            LastError = "";
            TcpListener listening = _listener;
            int epoch = _epoch;
            Admission admission = new Admission(SocketsPerConnection * Math.Max(0, rules.MaxConnections), Math.Max(0, rules.PlayersPerRoom));
            Admitted = admission;
            Task.Run(() => AcceptAll(listening, epoch, admission));
            return true;
        }

        /// <summary>
        /// Connects to the server at a URL (ws://host:port/path or wss://), within a handshake
        /// timeout, with buffers of so many bytes and packets each way. A connection that
        /// cannot be made is told at a later Poll as the server closed, never opened. False,
        /// with LastError, when the URL is not one.
        /// </summary>
        public bool Dial(
            string url,
            double handshakeTimeout = DefaultHandshakeTimeout,
            int bufferBytes = DefaultBufferBytes,
            int queuedPackets = DefaultQueuedPackets)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) || (uri.Scheme != "ws" && uri.Scheme != "wss"))
            {
                LastError = "not a ws:// or wss:// address: " + url;
                return false;
            }

            _inboundBytes = bufferBytes;
            _outboundBytes = bufferBytes;
            _queuedPackets = queuedPackets;
            _handshakeTimeout = handshakeTimeout;
            LastError = "";
            int epoch = _epoch;
            Task.Run(() => Connect(uri, epoch));
            return true;
        }

        /// <summary>
        /// Takes in what has opened, come and closed since the last Poll, in the order it
        /// happened: what Opened, Closed and Receive answer from until the next.
        /// </summary>
        public void Poll()
        {
            while (_heard.TryDequeue(out Heard heard))
            {
                int peer = heard.Link.Peer;
                bool current = heard.Link.Epoch == _epoch;
                switch (heard.What)
                {
                    case Happening.Opened:
                        if (!current)
                        {
                            Hang(heard.Link);
                            break;
                        }

                        _live.Add(peer);
                        _opened.Add(peer);
                        break;
                    case Happening.Came:
                        if (_live.Contains(peer))
                        {
                            _inbox.Add(new Packet(peer, heard.Bytes));
                            _inboxLinks.Add(heard.Link);
                        }
                        else
                        {
                            Read(heard.Link, heard.Bytes.Length);
                        }

                        break;
                    case Happening.Closed:
                        if (_live.Remove(peer))
                        {
                            _closed.Add(peer);
                        }

                        break;
                    case Happening.Failed:
                        if (current)
                        {
                            _closed.Add(peer);
                        }

                        break;
                }
            }
        }

        /// <summary>Stops listening, or hangs up, and lets every connection go; each open one is told closed.</summary>
        public void Shut()
        {
            _epoch += 1;
            _listener?.Stop();
            _listener = null;
            foreach (Link link in _links.Values)
            {
                Hang(link);
            }

            List<int> peers = new List<int>(_live);
            peers.Sort();
            _closed.AddRange(peers);
            _live.Clear();
        }

        public override void Send(int peer, byte[] bytes)
        {
            if (!_live.Contains(peer) || !_links.TryGetValue(peer, out Link? link))
            {
                return;
            }

            // Past the peer's own way out the engine would refuse it loudly; RoomServer has
            // dropped the client by then.
            if (Interlocked.Read(ref link.Held) + bytes.Length > _outboundBytes || Volatile.Read(ref link.Queued) >= _queuedPackets)
            {
                return;
            }

            Interlocked.Add(ref link.Held, bytes.Length);
            Interlocked.Increment(ref link.Queued);
            link.Out.Enqueue((byte[])bytes.Clone());
            link.Sendable.Release();
        }

        public override List<Packet> Receive()
        {
            List<Packet> packets = _inbox;
            _inbox = new List<Packet>();
            for (int index = 0; index < packets.Count; index++)
            {
                Read(_inboxLinks[index], packets[index].Bytes.Length);
            }

            _inboxLinks.Clear();
            return packets;
        }

        public override List<int> Opened()
        {
            List<int> peers = _opened;
            _opened = new List<int>();
            return peers;
        }

        public override List<int> Closed()
        {
            List<int> peers = _closed;
            _closed = new List<int>();
            return peers;
        }

        public override void Close(int peer)
        {
            if (!_live.Remove(peer))
            {
                return;
            }

            _closed.Add(peer);
            if (_links.TryGetValue(peer, out Link? link))
            {
                Hang(link);
            }
        }

        public override int Backlog(int peer)
        {
            if (!_live.Contains(peer) || !_links.TryGetValue(peer, out Link? link))
            {
                return 0;
            }

            return (int)Interlocked.Read(ref link.Held);
        }

        /// <summary>So many bytes of a link's way in handed out: it may be read again.</summary>
        private static void Read(Link link, int bytes)
        {
            Interlocked.Add(ref link.Unread, -bytes);
            link.Readable.Release();
        }

        /// <summary>Asks a link to close once what it has to send is gone.</summary>
        private static void Hang(Link link)
        {
            if (Interlocked.Exchange(ref link.Closing, 1) == 0)
            {
                link.Sendable.Release();
            }
        }

        private async Task AcceptAll(TcpListener listener, int epoch, Admission admission)
        {
            while (true)
            {
                TcpClient tcp;
                try
                {
                    tcp = await listener.AcceptTcpClientAsync().ConfigureAwait(false);
                }
                catch (Exception error) when (error is ObjectDisposedException || error is SocketException || error is InvalidOperationException)
                {
                    return;
                }

                IPAddress? from = (tcp.Client.RemoteEndPoint as IPEndPoint)?.Address;
                if (!admission.Admit(from))
                {
                    // Past a cap: closed at once, its client's handshake failing.
                    tcp.Close();
                    continue;
                }

                _ = Task.Run(() => Serve(tcp, epoch, admission, from));
            }
        }

        /// <summary>
        /// Takes a client through its handshake within the timeout, then keeps its connection;
        /// one that does not finish it in time, or asks for anything but a WebSocket, is let
        /// go without ever having opened.
        /// </summary>
        private async Task Serve(TcpClient tcp, int epoch, Admission admission, IPAddress? from)
        {
            bool kept = false;
            try
            {
                kept = await Shake(tcp, epoch, admission, from).ConfigureAwait(false);
            }
            finally
            {
                if (!kept)
                {
                    admission.Release(from);
                }
            }
        }

        /// <summary>The handshake of Serve: true once the link is kept, Gone then counting it out.</summary>
        private async Task<bool> Shake(TcpClient tcp, int epoch, Admission admission, IPAddress? from)
        {
            tcp.NoDelay = true;
            NetworkStream stream = tcp.GetStream();
            WebSocket socket;
            using (CancellationTokenSource timeout = new CancellationTokenSource(TimeSpan.FromSeconds(_handshakeTimeout)))
            using (timeout.Token.Register(() => tcp.Close()))
            {
                try
                {
                    string? request = await ReadRequest(stream, timeout.Token).ConfigureAwait(false);
                    string? key = request == null ? null : KeyOf(request);
                    if (key == null)
                    {
                        byte[] refusal = Encoding.ASCII.GetBytes("HTTP/1.1 400 Bad Request\r\nConnection: close\r\nContent-Length: 0\r\n\r\n");
                        await stream.WriteAsync(refusal, 0, refusal.Length, timeout.Token).ConfigureAwait(false);
                        tcp.Close();
                        return false;
                    }

                    byte[] answer = Encoding.ASCII.GetBytes(
                        "HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: "
                        + AcceptOf(key) + "\r\n\r\n");
                    await stream.WriteAsync(answer, 0, answer.Length, timeout.Token).ConfigureAwait(false);
                }
                catch (Exception error) when (IsHangUp(error))
                {
                    tcp.Close();
                    return false;
                }

                if (timeout.IsCancellationRequested)
                {
                    tcp.Close();
                    return false;
                }

                socket = WebSocket.CreateFromStream(stream, true, null, TimeSpan.Zero);
            }

            Link link = new Link(Interlocked.Increment(ref _nextPeer), epoch, socket, tcp);
            link.CountedIn = admission;
            link.From = from;
            Keep(link);
            return true;
        }

        private async Task Connect(Uri uri, int epoch)
        {
            ClientWebSocket socket = new ClientWebSocket();
            socket.Options.KeepAliveInterval = TimeSpan.Zero;
            using (CancellationTokenSource timeout = new CancellationTokenSource(TimeSpan.FromSeconds(_handshakeTimeout)))
            {
                try
                {
                    await socket.ConnectAsync(uri, timeout.Token).ConfigureAwait(false);
                }
                catch (Exception error) when (IsHangUp(error))
                {
                    socket.Dispose();
                    Link failed = new Link(ServerPeer, epoch, socket, null);
                    _heard.Enqueue(new Heard(Happening.Failed, failed, Array.Empty<byte>()));
                    return;
                }
            }

            Keep(new Link(ServerPeer, epoch, socket, null));
        }

        /// <summary>A connection made: told opened, then sent to and heard from until it closes.</summary>
        private void Keep(Link link)
        {
            _links[link.Peer] = link;
            _heard.Enqueue(new Heard(Happening.Opened, link, Array.Empty<byte>()));
            _ = Task.Run(() => SendAll(link));
            _ = Task.Run(() => HearAll(link));
        }

        private async Task HearAll(Link link)
        {
            byte[] buffer = new byte[_inboundBytes + 1];
            CancellationToken stop = link.Stop.Token;
            try
            {
                while (true)
                {
                    while (Interlocked.Read(ref link.Unread) >= _inboundBytes)
                    {
                        await link.Readable.WaitAsync(stop).ConfigureAwait(false);
                    }

                    int length = 0;
                    WebSocketReceiveResult result;
                    do
                    {
                        result = await link.Socket.ReceiveAsync(new ArraySegment<byte>(buffer, length, buffer.Length - length), stop).ConfigureAwait(false);
                        length += result.Count;
                    }
                    while (!result.EndOfMessage && length < buffer.Length && result.MessageType != WebSocketMessageType.Close);

                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        // The other end closed first: answered, as the protocol asks.
                        await Shut(link, WebSocketCloseStatus.NormalClosure).ConfigureAwait(false);
                        break;
                    }

                    if (length > _inboundBytes)
                    {
                        await Shut(link, WebSocketCloseStatus.MessageTooBig).ConfigureAwait(false);
                        break;
                    }

                    if (result.MessageType != WebSocketMessageType.Binary)
                    {
                        continue;
                    }

                    byte[] bytes = new byte[length];
                    Buffer.BlockCopy(buffer, 0, bytes, 0, length);
                    Interlocked.Add(ref link.Unread, length);
                    _heard.Enqueue(new Heard(Happening.Came, link, bytes));
                }
            }
            catch (Exception error) when (IsHangUp(error))
            {
            }

            Gone(link);
        }

        private async Task SendAll(Link link)
        {
            CancellationToken stop = link.Stop.Token;
            try
            {
                while (true)
                {
                    await link.Sendable.WaitAsync(stop).ConfigureAwait(false);
                    if (link.Out.TryDequeue(out byte[]? bytes))
                    {
                        await link.Socket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Binary, true, stop).ConfigureAwait(false);
                        Interlocked.Add(ref link.Held, -bytes.Length);
                        Interlocked.Decrement(ref link.Queued);
                        continue;
                    }

                    if (Volatile.Read(ref link.Closing) == 1)
                    {
                        // Closed from this end: what was sent has gone, and the close goes
                        // after it. The other end's answer ends HearAll, or CloseTimeout
                        // does; letting the socket go before then could reset it under
                        // what it has not read yet.
                        await Shut(link, WebSocketCloseStatus.NormalClosure).ConfigureAwait(false);
                        link.Stop.CancelAfter(TimeSpan.FromSeconds(CloseTimeout));
                        return;
                    }
                }
            }
            catch (Exception error) when (IsHangUp(error))
            {
            }

            Gone(link);
        }

        /// <summary>Closes a link's socket, waiting CloseTimeout at most for the other end to hear it.</summary>
        private static async Task Shut(Link link, WebSocketCloseStatus status)
        {
            using (CancellationTokenSource timeout = new CancellationTokenSource(TimeSpan.FromSeconds(CloseTimeout)))
            {
                try
                {
                    await link.Socket.CloseOutputAsync(status, null, timeout.Token).ConfigureAwait(false);
                }
                catch (Exception error) when (IsHangUp(error))
                {
                }
            }
        }

        /// <summary>A link done with, by either end or by a fault: told closed once, its socket let go.</summary>
        private void Gone(Link link)
        {
            if (Interlocked.Exchange(ref link.Told, 1) == 1)
            {
                return;
            }

            link.Stop.Cancel();
            link.Socket.Abort();
            link.Socket.Dispose();
            link.Tcp?.Close();
            link.CountedIn?.Release(link.From);
            // Only this link: a peer number is never handed out twice, but a client's is
            // always ServerPeer, and a Dial after a Shut may hold it already.
            ((ICollection<KeyValuePair<int, Link>>)_links).Remove(new KeyValuePair<int, Link>(link.Peer, link));
            _heard.Enqueue(new Heard(Happening.Closed, link, Array.Empty<byte>()));
        }

        private static bool IsHangUp(Exception error)
        {
            return error is WebSocketException
                || error is OperationCanceledException
                || error is ObjectDisposedException
                || error is SocketException
                || error is System.IO.IOException
                || error is InvalidOperationException;
        }

        /// <summary>A handshake's request, up to its blank line, or null when it is longer than RequestBytes or the stream ends first.</summary>
        private static async Task<string?> ReadRequest(NetworkStream stream, CancellationToken stop)
        {
            byte[] request = new byte[RequestBytes];
            int length = 0;
            while (length < request.Length)
            {
                int read = await stream.ReadAsync(request, length, 1, stop).ConfigureAwait(false);
                if (read == 0)
                {
                    return null;
                }

                length += 1;
                if (length >= 4 && request[length - 4] == '\r' && request[length - 3] == '\n' && request[length - 2] == '\r' && request[length - 1] == '\n')
                {
                    return Encoding.ASCII.GetString(request, 0, length);
                }
            }

            return null;
        }

        /// <summary>
        /// The Sec-WebSocket-Key of a request that asks to become a WebSocket of version 13 —
        /// a GET, its Upgrade websocket and its Connection naming upgrade —, or null.
        /// </summary>
        public static string? KeyOf(string request)
        {
            string[] lines = request.Split(new[] { "\r\n" }, StringSplitOptions.None);
            if (lines.Length == 0 || !lines[0].StartsWith("GET ", StringComparison.Ordinal))
            {
                return null;
            }

            Dictionary<string, string> headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int index = 1; index < lines.Length; index++)
            {
                int colon = lines[index].IndexOf(':');
                if (colon > 0)
                {
                    headers[lines[index].Substring(0, colon).Trim()] = lines[index].Substring(colon + 1).Trim();
                }
            }

            if (!headers.TryGetValue("Upgrade", out string? upgrade) || upgrade.IndexOf("websocket", StringComparison.OrdinalIgnoreCase) < 0)
            {
                return null;
            }

            if (!headers.TryGetValue("Connection", out string? connection) || connection.IndexOf("upgrade", StringComparison.OrdinalIgnoreCase) < 0)
            {
                return null;
            }

            if (!headers.TryGetValue("Sec-WebSocket-Version", out string? version) || version != "13")
            {
                return null;
            }

            if (!headers.TryGetValue("Sec-WebSocket-Key", out string? key) || key.Length == 0)
            {
                return null;
            }

            return key;
        }

        /// <summary>The Sec-WebSocket-Accept a server answers a key with (RFC 6455, 4.2.2).</summary>
        public static string AcceptOf(string key)
        {
            using (SHA1 sha = SHA1.Create())
            {
                return Convert.ToBase64String(sha.ComputeHash(Encoding.ASCII.GetBytes(key + AcceptGuid)));
            }
        }
    }
}
