using System.Collections.Generic;

namespace SinkingShip.Core.Net
{
    /// <summary>
    /// A dictionary walked in the order its keys went in, as Godot's is: what the server's
    /// connections and rooms are kept in, whose order reaches the wire — the order packets
    /// go out and connections close in. Keys() and Values() are copies, so a walk may change
    /// the map as Godot's walks over keys() and values() may.
    /// </summary>
    internal sealed class OrderedMap<TKey, TValue>
        where TKey : notnull
    {
        private readonly Dictionary<TKey, TValue> _values = new Dictionary<TKey, TValue>();
        private readonly List<TKey> _order = new List<TKey>();

        public int Count => _order.Count;

        public bool ContainsKey(TKey key)
        {
            return _values.ContainsKey(key);
        }

        public bool TryGetValue(TKey key, out TValue value)
        {
            return _values.TryGetValue(key, out value!);
        }

        /// <summary>A key's value, set where it is or put last where it is new.</summary>
        public void Set(TKey key, TValue value)
        {
            if (!_values.ContainsKey(key))
            {
                _order.Add(key);
            }

            _values[key] = value;
        }

        public bool Remove(TKey key)
        {
            if (!_values.Remove(key))
            {
                return false;
            }

            _order.Remove(key);
            return true;
        }

        public List<TKey> Keys()
        {
            return new List<TKey>(_order);
        }

        public List<TValue> Values()
        {
            List<TValue> values = new List<TValue>(_order.Count);
            foreach (TKey key in _order)
            {
                values.Add(_values[key]);
            }

            return values;
        }
    }
}
