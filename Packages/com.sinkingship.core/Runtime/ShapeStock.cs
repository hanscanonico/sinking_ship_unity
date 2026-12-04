using System;
using System.Collections.Generic;
using System.Text;

namespace SinkingShip.Core
{
    /// <summary>
    /// What every reader of one match's ship builds of her the same way, built once and
    /// handed to every later asker (#563): each piece's layout cut from hers (Pieces), the
    /// solids its Faces frame (Faces), and per piece and frame the Surfaces built over its
    /// layout — a prototype no one honours, which each asker's own Surfaces shares
    /// (Surfaces' like). The match's sim, its HUD and its bots each stand on a Surfaces of
    /// their own; without the stock each builds the same piece's, or the same frame's, in
    /// the one frame she breaks or turns onto her side — seconds of tens of thousands of
    /// plates, three times over. Whoever asks first builds it, so a stocked shape is the
    /// very one a reader would have built itself (D4).
    ///
    /// The Godot game's stock is safe across threads, behind a Mutex: a ShapeWarmer fills it
    /// ahead of the match on a worker thread. The sim takes no locks and starts no threads,
    /// so this one is asked from one thread at a time; what warms it ahead comes with what
    /// first reads it from another. What warms it while the match is played warms a stock
    /// set aside (Aside), which the match's takes in between its steps (TakeIn). A key there
    /// is an array — a name, a piece, a frame, how far each door is shut — and here the text
    /// Key() makes of the same parts.
    /// </summary>
    public sealed class ShapeStock
    {
        private readonly Dictionary<string, object> _made = new Dictionary<string, object>();

        /// <summary>
        /// Set aside (Aside), the keys it held then: a shape a reader may have claimed since,
        /// never kept again (TakeIn). Null for a match's own stock.
        /// </summary>
        private readonly HashSet<string>? _held;

        /// <summary>
        /// Taken in (TakeIn), the stock that took it in, which every later ask of this one is
        /// asked of: what was built over it — the faces the bots take as theirs (BotFloors) —
        /// asks for the frames it stands on there, as if built over that one.
        /// </summary>
        private ShapeStock? _into;

        public ShapeStock()
        {
        }

        private ShapeStock(HashSet<string> held)
        {
            _held = held;
        }

        /// <summary>The key of a name's shape of a piece.</summary>
        public static string Key(string name, int piece)
        {
            return name + "/" + piece;
        }

        /// <summary>The key of a name's shape of a piece's frame with each door so far shut.</summary>
        public static string Key(string name, int piece, int up, double[] shut)
        {
            StringBuilder key = new StringBuilder(name).Append('/').Append(piece).Append('/').Append(up);
            foreach (double share in shut)
            {
                key.Append('/').Append(BitConverter.DoubleToInt64Bits(share).ToString("x16"));
            }

            return key.ToString();
        }

        /// <summary>
        /// The shape kept under a key, made by make and kept the first time it is asked for.
        /// </summary>
        public T Take<T>(string key, Func<T> make)
            where T : class
        {
            if (_into != null)
            {
                return _into.Take(key, make);
            }

            if (_made.TryGetValue(key, out object? kept))
            {
                return (T)kept;
            }

            T made = make();
            if (!_made.ContainsKey(key))
            {
                _made[key] = made;
            }

            return (T)_made[key];
        }

        /// <summary>
        /// Builds a Surfaces as another, built over a layout and never honoured since, builds
        /// itself: sharing what nothing changes once it is built — its numbering, areas, grids
        /// and floors — and with its own of what a pose or a crate does (Surfaces.Honour) as
        /// the other's stood when it was built.
        /// </summary>
        public static void Share(Surfaces into, Surfaces like, ShipLayout layout)
        {
            into.Platforms = like.Platforms;
            into.Ramps = like.Ramps;
            into.Blockers = like.Blockers;
            into.Railings = like.Railings;
            into.RailNormals = like.RailNormals;
            into.PlatformRails = like.PlatformRails;
            into.Layout = layout;
            into.LadderNormals = like.LadderNormals;
            into.FirstRamp = like.FirstRamp;
            into.FirstTop = like.FirstTop;
            into.FirstLid = like.FirstLid;
            into.Areas = like.Areas;
            into.Bottoms = like.Bottoms;
            into.Tops = new List<double>(like.Tops);
            into.LevelRects = like.LevelRects;
            into.Grid = like.Grid.Sharing();
            into.RailGrid = like.RailGrid.Sharing();
            into.Floors = like.Floors;
            into.FloorClearances = like.FloorClearances;
            into.Gone = (byte[])like.Gone.Clone();
            into.RailGone = (byte[])like.RailGone.Clone();
            into.Stands = new PropStands(layout, SpatialIndex.BoundsOf(layout));
            into.Doors = new DoorLeaves(layout.Structure);
            into.Fallen = new FallenFunnels(layout);
        }

        /// <summary>
        /// The Surfaces of a ship's decks kept in a stock for the whole ship, piece 0, to share
        /// (Surfaces' like), built on a grid's rules.
        /// </summary>
        public static Surfaces DeckOf(ShapeStock stock, ShipLayout ship, IndexRules grid)
        {
            return stock.Take(Key("deck", 0), () => new Surfaces(ship, grid));
        }

        /// <summary>
        /// Keeps shapes under a key for one reader to claim, unless something is kept there:
        /// what a ShapeWarmer builds a reader of its own (BotFloors) ahead.
        /// </summary>
        public void Offer(string key, object shapes)
        {
            if (_into != null)
            {
                _into.Offer(key, shapes);
                return;
            }

            if (!_made.ContainsKey(key))
            {
                _made[key] = shapes;
            }
        }

        /// <summary>What was offered under a key, no longer kept; null when nothing was.</summary>
        public object? Claim(string key)
        {
            if (_into != null)
            {
                return _into.Claim(key);
            }

            _made.TryGetValue(key, out object? kept);
            _made.Remove(key);
            return kept;
        }

        /// <summary>Whether a shape is kept under a key.</summary>
        public bool Has(string key)
        {
            if (_into != null)
            {
                return _into.Has(key);
            }

            return _made.ContainsKey(key);
        }

        /// <summary>
        /// A stock of its own holding every shape this one holds, for a warmer to build into on
        /// another thread while this one is asked on its own (ShapeWarmer.Rest): this one takes
        /// in what it builds there afterwards (TakeIn). Set aside on the thread asking this one.
        /// </summary>
        public ShapeStock Aside()
        {
            if (_into != null)
            {
                return _into.Aside();
            }

            ShapeStock aside = new ShapeStock(new HashSet<string>(_made.Keys));
            foreach (KeyValuePair<string, object> kept in _made)
            {
                aside._made[kept.Key] = kept.Value;
            }

            return aside;
        }

        /// <summary>
        /// Keeps each shape a stock set aside (Aside) built that this one lacks: the very one a
        /// reader would have built (D4) — a shape a reader built here first stays, and a shape
        /// it held when set aside is never kept again, as a reader may have claimed it since.
        /// From then on that stock asks this one whatever it is asked. Asked on the thread
        /// asking this one, with nothing building in the other. Returns how many it kept.
        /// </summary>
        public int TakeIn(ShapeStock aside)
        {
            if (_into != null)
            {
                return _into.TakeIn(aside);
            }

            if (aside._into != null)
            {
                return 0;
            }

            int kept = 0;
            foreach (KeyValuePair<string, object> made in aside._made)
            {
                if ((aside._held == null || !aside._held.Contains(made.Key)) && !_made.ContainsKey(made.Key))
                {
                    _made[made.Key] = made.Value;
                    kept++;
                }
            }

            aside._made.Clear();
            aside._into = this;
            return kept;
        }

        /// <summary>Every key a shape is kept under, in ordinal order: what a test holds two stocks to.</summary>
        public List<string> Keys()
        {
            if (_into != null)
            {
                return _into.Keys();
            }

            List<string> keys = new List<string>(_made.Keys);
            keys.Sort(string.CompareOrdinal);
            return keys;
        }
    }
}
