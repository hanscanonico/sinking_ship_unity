using System.Collections.Generic;
using System.Net;

namespace SinkingShip.Socket
{
    /// <summary>
    /// The sockets a server holds open, counted from accept to close, those still shaking hands
    /// among them (the Rust port's ADR 0129): at most so many in all, and so many from one
    /// address — past either, a socket is closed as it is accepted, its client's handshake
    /// failing, before a task is started for it. RoomServer's own cap (max_connections, a
    /// SERVER_FULL told) counts only those that opened; this one holds what a flood of
    /// half-open sockets could cost below it. A loopback address is held to the cap in all
    /// alone, so a crowd of this machine's players can be served (`make crowd`). Safe across
    /// threads: the accept loop admits, and a socket's own task lets it go.
    /// </summary>
    public sealed class Admission
    {
        private readonly object _lock = new object();
        private readonly Dictionary<IPAddress, int> _from = new Dictionary<IPAddress, int>();
        private int _open;

        /// <summary>The sockets held open at most, all addresses together.</summary>
        public readonly int Most;

        /// <summary>The sockets one address may hold open at most, but loopback; 0 for no such cap.</summary>
        public readonly int PerAddress;

        public Admission(int most, int perAddress)
        {
            Most = most;
            PerAddress = perAddress;
        }

        /// <summary>The sockets open now.</summary>
        public int Open
        {
            get
            {
                lock (_lock)
                {
                    return _open;
                }
            }
        }

        /// <summary>Counts a socket from an address in, true; or false, counting nothing, when it is one too many.</summary>
        public bool Admit(IPAddress? address)
        {
            lock (_lock)
            {
                if (_open >= Most)
                {
                    return false;
                }

                if (address != null && !IPAddress.IsLoopback(address))
                {
                    _from.TryGetValue(address, out int held);
                    if (PerAddress > 0 && held >= PerAddress)
                    {
                        return false;
                    }

                    _from[address] = held + 1;
                }

                _open += 1;
                return true;
            }
        }

        /// <summary>Counts an admitted socket out.</summary>
        public void Release(IPAddress? address)
        {
            lock (_lock)
            {
                _open -= 1;
                if (address != null && _from.TryGetValue(address, out int held))
                {
                    if (held <= 1)
                    {
                        _from.Remove(address);
                    }
                    else
                    {
                        _from[address] = held - 1;
                    }
                }
            }
        }
    }
}
