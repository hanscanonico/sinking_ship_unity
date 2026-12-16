using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using NUnit.Framework;
using SinkingShip.Core.Net;
using SinkingShip.Socket;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// The wire between processes (WebSocketTransport) over this machine's loopback: a server
    /// and its clients open to each other, packets go each way whole and in order, either end
    /// closes and both are told, and a hostile client — one that never shakes hands, asks for
    /// something else, or sends more than its buffer — is let go. And RoomServer's rooms over
    /// it, as `--server` serves them. The Godot game tests its socket only through its online
    /// scenes; these are this port's own.
    /// </summary>
    [TestFixture]
    public class WebSocketTransportTests
    {
        private const double Patience = 5.0;

        private readonly List<WebSocketTransport> _ends = new List<WebSocketTransport>();

        [TearDown]
        public void ShutAll()
        {
            foreach (WebSocketTransport end in _ends)
            {
                end.Shut();
            }

            _ends.Clear();
        }

        private static ServerRules Rules(Action<ServerRules>? change = null)
        {
            return ServerRulesTests.RulesWith(change ?? (_ => { }));
        }

        private WebSocketTransport Server(ServerRules? rules = null)
        {
            WebSocketTransport server = new WebSocketTransport();
            _ends.Add(server);
            Assert.That(server.Listen(0, "127.0.0.1", rules ?? Rules()), Is.True, server.LastError);
            Assert.That(server.Port, Is.GreaterThan(0), "the system gave a port");
            return server;
        }

        private WebSocketTransport Client(WebSocketTransport server)
        {
            WebSocketTransport client = new WebSocketTransport();
            _ends.Add(client);
            Assert.That(client.Dial("ws://127.0.0.1:" + server.Port + "/ws"), Is.True, client.LastError);
            return client;
        }

        /// <summary>Polls every end until a test holds, failing past Patience.</summary>
        private static void Until(Func<bool> test, string what, params WebSocketTransport[] ends)
        {
            Stopwatch watch = Stopwatch.StartNew();
            while (true)
            {
                foreach (WebSocketTransport end in ends)
                {
                    end.Poll();
                }

                if (test())
                {
                    return;
                }

                if (watch.Elapsed.TotalSeconds > Patience)
                {
                    Assert.Fail("never: " + what);
                }

                Thread.Sleep(2);
            }
        }

        /// <summary>Polls every end for so many seconds.</summary>
        private static void Wait(double seconds, params WebSocketTransport[] ends)
        {
            Stopwatch watch = Stopwatch.StartNew();
            while (watch.Elapsed.TotalSeconds < seconds)
            {
                foreach (WebSocketTransport end in ends)
                {
                    end.Poll();
                }

                Thread.Sleep(2);
            }
        }

        /// <summary>A server and a client open to each other; the client's peer number on the server.</summary>
        private (WebSocketTransport Server, WebSocketTransport Client, int Peer) Pair(ServerRules? rules = null)
        {
            WebSocketTransport server = Server(rules);
            WebSocketTransport client = Client(server);
            List<int> opened = new List<int>();
            List<int> reached = new List<int>();
            Until(() => { opened.AddRange(server.Opened()); reached.AddRange(client.Opened()); return opened.Count == 1 && reached.Count == 1; }, "both ends opened", server, client);
            Assert.That(reached, Is.EqualTo(new[] { WebSocketTransport.ServerPeer }), "a client's one peer is the server");
            Assert.That(opened[0], Is.Not.EqualTo(WebSocketTransport.ServerPeer));
            return (server, client, opened[0]);
        }

        private static List<Transport.Packet> Gather(WebSocketTransport end, int count, params WebSocketTransport[] ends)
        {
            List<Transport.Packet> packets = new List<Transport.Packet>();
            Until(() => { packets.AddRange(end.Receive()); return packets.Count >= count; }, count + " packets", ends);
            return packets;
        }

        [Test]
        public void PacketsGoEachWayWholeAndInOrder()
        {
            (WebSocketTransport server, WebSocketTransport client, int peer) = Pair();
            List<byte[]> sent = new List<byte[]>();
            for (int index = 0; index < 50; index++)
            {
                byte[] bytes = new byte[index * 7];
                for (int at = 0; at < bytes.Length; at++)
                {
                    bytes[at] = (byte)(index + at * 31);
                }

                sent.Add(bytes);
                client.Send(WebSocketTransport.ServerPeer, bytes);
                server.Send(peer, bytes);
            }

            List<Transport.Packet> atServer = Gather(server, sent.Count, server, client);
            List<Transport.Packet> atClient = Gather(client, sent.Count, server, client);
            for (int index = 0; index < sent.Count; index++)
            {
                Assert.That(atServer[index].Peer, Is.EqualTo(peer));
                Assert.That(atServer[index].Bytes, Is.EqualTo(sent[index]), "packet " + index + " at the server");
                Assert.That(atClient[index].Peer, Is.EqualTo(WebSocketTransport.ServerPeer));
                Assert.That(atClient[index].Bytes, Is.EqualTo(sent[index]), "packet " + index + " at the client");
            }
        }

        [Test]
        public void ServersPeersAreNumberedInTheOrderTheyConnect()
        {
            WebSocketTransport server = Server();
            List<int> opened = new List<int>();
            List<WebSocketTransport> clients = new List<WebSocketTransport>();
            for (int index = 0; index < 3; index++)
            {
                WebSocketTransport client = Client(server);
                clients.Add(client);
                Until(() => { opened.AddRange(server.Opened()); return opened.Count == index + 1; }, "client " + index + " opened", server);
            }

            Assert.That(opened, Is.EqualTo(new[] { 2, 3, 4 }));
        }

        [Test]
        public void DialingNothingTellsTheServerClosedNeverOpened()
        {
            WebSocketTransport gone = Server();
            int port = gone.Port;
            gone.Shut();
            WebSocketTransport client = new WebSocketTransport();
            _ends.Add(client);
            Assert.That(client.Dial("ws://127.0.0.1:" + port), Is.True);
            List<int> closed = new List<int>();
            Until(() => { closed.AddRange(client.Closed()); return closed.Count > 0; }, "the dial gave up", client);
            Assert.That(closed, Is.EqualTo(new[] { WebSocketTransport.ServerPeer }));
            Assert.That(client.Opened(), Is.Empty);
        }

        [Test]
        public void AnAddressThatIsNoWebSocketIsRefusedAtOnce()
        {
            WebSocketTransport client = new WebSocketTransport();
            Assert.That(client.Dial("http://127.0.0.1:1"), Is.False);
            Assert.That(client.LastError, Does.Contain("ws://"));
            Assert.That(client.Listen(0, "not an address", Rules()), Is.False);
        }

        [Test]
        public void ClosingAPeerSendsWhatWasSentFirstAndTellsBothEnds()
        {
            (WebSocketTransport server, WebSocketTransport client, int peer) = Pair();
            server.Send(peer, new byte[] { 1, 2, 3 });
            server.Close(peer);
            Assert.That(server.Closed(), Is.EqualTo(new[] { peer }), "closing is told at once on the end that closed");
            Assert.That(server.Backlog(peer), Is.Zero, "a closed peer holds nothing");
            List<Transport.Packet> packets = new List<Transport.Packet>();
            List<int> closed = new List<int>();
            Until(() => { packets.AddRange(client.Receive()); closed.AddRange(client.Closed()); return closed.Count > 0; }, "the client told closed", server, client);
            Assert.That(packets.Count, Is.EqualTo(1), "what was sent before the close arrived");
            Assert.That(packets[0].Bytes, Is.EqualTo(new byte[] { 1, 2, 3 }));
            Assert.That(closed, Is.EqualTo(new[] { WebSocketTransport.ServerPeer }));
            Wait(0.1, server, client);
            Assert.That(server.Closed(), Is.Empty, "told once");
        }

        [Test]
        public void AClientHangingUpIsToldClosedOnTheServer()
        {
            (WebSocketTransport server, WebSocketTransport client, int peer) = Pair();
            client.Close(WebSocketTransport.ServerPeer);
            Assert.That(client.Closed(), Is.EqualTo(new[] { WebSocketTransport.ServerPeer }));
            List<int> closed = new List<int>();
            Until(() => { closed.AddRange(server.Closed()); return closed.Count > 0; }, "the server told", server, client);
            Assert.That(closed, Is.EqualTo(new[] { peer }));
            server.Send(peer, new byte[] { 9 });
            client.Send(WebSocketTransport.ServerPeer, new byte[] { 9 });
            Wait(0.1, server, client);
            Assert.That(server.Receive(), Is.Empty, "nothing goes to or comes from a closed peer");
            Assert.That(client.Receive(), Is.Empty);
        }

        [Test]
        public void ShuttingTellsEveryOpenPeerClosed()
        {
            (WebSocketTransport server, WebSocketTransport client, int peer) = Pair();
            server.Shut();
            Assert.That(server.Closed(), Is.EqualTo(new[] { peer }));
            List<int> closed = new List<int>();
            Until(() => { closed.AddRange(client.Closed()); return closed.Count > 0; }, "the client told", server, client);
            WebSocketTransport late = new WebSocketTransport();
            _ends.Add(late);
            late.Dial("ws://127.0.0.1:" + server.Port);
            List<int> refused = new List<int>();
            Until(() => { refused.AddRange(late.Closed()); return refused.Count > 0; }, "a shut server listens no more", late);
            Assert.That(server.Opened(), Is.Empty);
        }

        [Test]
        public void AMessageLargerThanTheServersBufferEndsItsConnection()
        {
            ServerRules rules = Rules(r =>
            {
                r.PacketBytes = 16;
                r.PacketsPerSecond = 4;
            });
            (WebSocketTransport server, WebSocketTransport client, int peer) = Pair(rules);
            client.Send(WebSocketTransport.ServerPeer, new byte[64]);
            List<Transport.Packet> packets = Gather(server, 1, server, client);
            Assert.That(packets[0].Bytes.Length, Is.EqualTo(64), "a buffer's worth comes");
            client.Send(WebSocketTransport.ServerPeer, new byte[65]);
            List<int> closed = new List<int>();
            Until(() => { closed.AddRange(server.Closed()); return closed.Count > 0; }, "the server let it go", server, client);
            Assert.That(closed, Is.EqualTo(new[] { peer }));
            Assert.That(server.Receive(), Is.Empty);
        }

        [Test]
        public void APeerIsReadNoFurtherWhileABuffersWorthIsUnread()
        {
            ServerRules rules = Rules(r =>
            {
                r.PacketBytes = 10;
                r.PacketsPerSecond = 10;
            });
            (WebSocketTransport server, WebSocketTransport client, _) = Pair(rules);
            for (int index = 0; index < 25; index++)
            {
                client.Send(WebSocketTransport.ServerPeer, new byte[] { (byte)index, 0, 0, 0, 0, 0, 0, 0, 0, 0 });
            }

            Until(() => server.Pending >= 10, "a buffer's worth taken in", server, client);
            Wait(0.2, server, client);
            List<Transport.Packet> first = server.Receive();
            Assert.That(first.Count, Is.EqualTo(10), "a hundred bytes unread, then no more read");
            List<Transport.Packet> all = new List<Transport.Packet>(first);
            Until(() => { all.AddRange(server.Receive()); return all.Count >= 25; }, "the rest, once read", server, client);
            for (int index = 0; index < all.Count; index++)
            {
                Assert.That(all[index].Bytes[0], Is.EqualTo((byte)index), "nothing lost, nothing out of order");
            }
        }

        [Test]
        public void ASocketThatNeverShakesHandsIsLetGoUnopened()
        {
            WebSocketTransport server = Server(Rules(r => r.HandshakeTimeout = 0.2));
            using (TcpClient silent = new TcpClient("127.0.0.1", server.Port))
            {
                silent.ReceiveTimeout = (int)(Patience * 1000);
                Stopwatch watch = Stopwatch.StartNew();
                int read;
                try
                {
                    read = silent.GetStream().Read(new byte[16], 0, 16);
                }
                catch (System.IO.IOException)
                {
                    read = 0;
                }

                Assert.That(read, Is.Zero, "the server hung up");
                Assert.That(watch.Elapsed.TotalSeconds, Is.LessThan(Patience - 1.0), "at its handshake timeout");
            }

            server.Poll();
            Assert.That(server.Opened(), Is.Empty);
            Assert.That(server.Closed(), Is.Empty, "never opened, never closed");
        }

        /// <summary>
        /// The server holds SocketsPerConnection sockets for each of max_connections, those
        /// shaking hands among them; the next is closed as it is accepted, and one gone makes
        /// room for one (the Rust port's ADR 0129).
        /// </summary>
        [Test]
        public void SocketsPastTheServersMostAreClosedAsTheyCome()
        {
            WebSocketTransport server = Server(Rules(r => r.MaxConnections = 1));
            Assert.That(server.Admitted!.Most, Is.EqualTo(WebSocketTransport.SocketsPerConnection));
            List<TcpClient> silent = new List<TcpClient>();
            try
            {
                for (int each = 0; each < WebSocketTransport.SocketsPerConnection; each++)
                {
                    silent.Add(new TcpClient("127.0.0.1", server.Port));
                }

                Until(() => server.Admitted.Open == WebSocketTransport.SocketsPerConnection, "both held while they shake hands");
                using (TcpClient past = new TcpClient("127.0.0.1", server.Port))
                {
                    past.ReceiveTimeout = (int)(Patience * 1000);
                    Stopwatch watch = Stopwatch.StartNew();
                    int read;
                    try
                    {
                        read = past.GetStream().Read(new byte[16], 0, 16);
                    }
                    catch (System.IO.IOException)
                    {
                        read = 0;
                    }

                    Assert.That(read, Is.Zero, "the server hung up");
                    Assert.That(watch.Elapsed.TotalSeconds, Is.LessThan(1.0), "at once, not at its handshake timeout");
                }

                silent[0].Close();
                silent.RemoveAt(0);
                Until(() => server.Admitted.Open < WebSocketTransport.SocketsPerConnection, "a socket gone is counted out", server);
                WebSocketTransport client = Client(server);
                List<int> opened = new List<int>();
                Until(() => { opened.AddRange(client.Opened()); return opened.Count == 1; }, "one more opens", server, client);
            }
            finally
            {
                foreach (TcpClient each in silent)
                {
                    each.Close();
                }
            }
        }

        [Test]
        public void ARequestForSomethingElseIsAnsweredBadRequest()
        {
            WebSocketTransport server = Server();
            using (TcpClient asker = new TcpClient("127.0.0.1", server.Port))
            {
                asker.ReceiveTimeout = (int)(Patience * 1000);
                byte[] request = Encoding.ASCII.GetBytes("GET / HTTP/1.1\r\nHost: here\r\n\r\n");
                asker.GetStream().Write(request, 0, request.Length);
                byte[] answer = new byte[64];
                int read = asker.GetStream().Read(answer, 0, answer.Length);
                Assert.That(Encoding.ASCII.GetString(answer, 0, read), Does.StartWith("HTTP/1.1 400"));
            }

            server.Poll();
            Assert.That(server.Opened(), Is.Empty);
        }

        [Test]
        public void AHandshakesKeyIsReadAndAnsweredAsTheProtocolSays()
        {
            // RFC 6455's own example, section 1.3.
            string request = "GET /chat HTTP/1.1\r\nHost: server.example.com\r\nUpgrade: websocket\r\nConnection: keep-alive, Upgrade\r\n"
                + "Sec-WebSocket-Key: dGhlIHNhbXBsZSBub25jZQ==\r\nsec-websocket-version: 13\r\n\r\n";
            Assert.That(WebSocketTransport.KeyOf(request), Is.EqualTo("dGhlIHNhbXBsZSBub25jZQ=="));
            Assert.That(WebSocketTransport.AcceptOf("dGhlIHNhbXBsZSBub25jZQ=="), Is.EqualTo("s3pPLMBiTxaQ9kYGzzhZRbK+xOo="));
            Assert.That(WebSocketTransport.KeyOf(request.Replace("GET", "POST")), Is.Null);
            Assert.That(WebSocketTransport.KeyOf(request.Replace("version: 13", "version: 8")), Is.Null);
            Assert.That(WebSocketTransport.KeyOf(request.Replace("Upgrade: websocket", "Upgrade: h2c")), Is.Null);
        }

        [Test]
        public void SendingToAPeerNotOpenIsNothing()
        {
            WebSocketTransport server = Server();
            server.Send(7, new byte[] { 1 });
            Assert.That(server.Backlog(7), Is.Zero);
            server.Close(7);
            Assert.That(server.Closed(), Is.Empty, "a peer never open is not told closed");
        }

        /// <summary>RoomServer's rooms over the socket, as `--server` serves them: a client is welcomed and makes a room another joins.</summary>
        [Test]
        public void RoomsAreServedOverTheSocket()
        {
            ServerRules rules = Rules();
            WebSocketTransport serverEnd = Server(rules);
            SimRng seeds = new SimRng { Seed = RoomFixtures.Seed };
            SimRng letters = new SimRng { Seed = RoomFixtures.LettersSeed };
            MatchRules matchRules = TestData.MatchRules();
            NetRules net = RoomFixtures.Net();
            RoomServer server = new RoomServer(serverEnd, rules, net, matchRules, new SeededDraws(seeds), new SeededDraws(letters));
            WebSocketTransport hostEnd = Client(serverEnd);
            WebSocketTransport guestEnd = Client(serverEnd);
            RoomClient host = new RoomClient(hostEnd, matchRules, net, "Host");
            RoomClient guest = new RoomClient(guestEnd, matchRules, net, "Guest");
            WebSocketTransport[] ends = { serverEnd, hostEnd, guestEnd };

            void Beat()
            {
                foreach (WebSocketTransport end in ends)
                {
                    end.Poll();
                }

                host.Poll();
                guest.Poll();
                server.Step();
                host.Poll();
                guest.Poll();
            }

            bool Beats(Func<bool> test)
            {
                Stopwatch watch = Stopwatch.StartNew();
                while (watch.Elapsed.TotalSeconds < Patience)
                {
                    Beat();
                    if (test())
                    {
                        return true;
                    }

                    Thread.Sleep(2);
                }

                return false;
            }

            Assert.That(Beats(() => host.State == RoomClient.ClientState.Lobby && guest.State == RoomClient.ClientState.Lobby), Is.True, "both welcomed");
            host.CreateRoom();
            Assert.That(Beats(() => host.State == RoomClient.ClientState.Room), Is.True, "the room made");
            guest.JoinRoom(host.Roster!.Code);
            Assert.That(Beats(() => guest.State == RoomClient.ClientState.Room && server.RoomOf(host.Roster!.Code)!.Members.Count == 2), Is.True, "the guest in the room");
            Assert.That(guest.Roster!.Code, Is.EqualTo(host.Roster!.Code));
            Assert.That(server.RoomOf(host.Roster.Code)!.Members.Count, Is.EqualTo(2));
        }
    }
}
