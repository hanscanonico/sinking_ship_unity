using System.Collections.Generic;
using SinkingShip.Core;

namespace SinkingShip.Game
{
    /// <summary>
    /// Her railings in bins along her (the Rust game's railings of its PR #1), each bin its own
    /// meshes, so a span the match breaks, one her sinking fails, or a deck that collapses has only
    /// its bin built again — some tens of spans, not all of a Titanic's 1225 in one mesh, as
    /// every span that went built them before. How each span is drawn: standing, as what it leaves once gone
    /// (RailingRemains, with the ends still held on a post), or not at all on a deck that has
    /// collapsed — the deck falls (StructureView), and its railing went with it. A bin also lets
    /// a camera or a shadow draw only the stretch of her railings it sees. Drawn only, in her
    /// ship space, the sim's axes until ShipDrawing turns each point.
    /// </summary>
    public sealed class RailingBins
    {
        /// <summary>How long a bin of her railings is along her, in metres: four of her fittings' stretches (Fittings.Along).</summary>
        public const double Length = 4.0 * Fittings.Along;

        /// <summary>How a span is drawn: standing, gone with nothing left (its deck collapsed), or never drawn yet; a span gone otherwise draws its remains, its code the ends held (RailingRemains.Held, 0 to 3).</summary>
        public const int Standing = -1;
        public const int Off = -2;
        public const int Undrawn = int.MinValue;

        private readonly ShipLayout _layout;
        private readonly List<List<int>> _spans = new List<List<int>>();
        private readonly int[] _binOf;
        private readonly int[] _drawn;

        public RailingBins(ShipLayout layout)
        {
            _layout = layout;
            _binOf = new int[layout.Railings.Count];
            _drawn = new int[layout.Railings.Count];
            SortedDictionary<long, List<int>> binned = new SortedDictionary<long, List<int>>();
            for (int index = 0; index < layout.Railings.Count; index++)
            {
                ShipRailing railing = layout.Railings[index];
                long key = (long)System.Math.Floor((railing.From.X + railing.To.X) * 0.5 / Length);
                if (!binned.TryGetValue(key, out List<int>? spans))
                {
                    binned[key] = spans = new List<int>();
                }

                spans.Add(index);
                _drawn[index] = Undrawn;
            }

            foreach (List<int> spans in binned.Values)
            {
                foreach (int span in spans)
                {
                    _binOf[span] = _spans.Count;
                }

                _spans.Add(spans);
            }
        }

        /// <summary>How many bins it has.</summary>
        public int Count => _spans.Count;

        /// <summary>The spans of a bin, by their index in her layout, in its order.</summary>
        public IReadOnlyList<int> Spans(int bin) => _spans[bin];

        /// <summary>The bin a span is in.</summary>
        public int BinOf(int span) => _binOf[span];

        /// <summary>How a span is drawn now: Standing, Off, Undrawn, or its remains' ends held.</summary>
        public int Drawn(int span) => _drawn[span];

        /// <summary>
        /// How each of her spans is to be drawn, those gone (by her layout's numbers) and the
        /// platforms collapsed (by their index there) given: Off on a collapsed deck, else its
        /// remains' ends held where it is gone, else Standing.
        /// </summary>
        public int[] Wanted(ICollection<int> gone, ICollection<int> collapsed)
        {
            int[] wanted = new int[_layout.Railings.Count];
            for (int index = 0; index < wanted.Length; index++)
            {
                if (collapsed.Contains(_layout.Railings[index].Platform))
                {
                    wanted[index] = Off;
                }
                else if (gone.Contains(index))
                {
                    wanted[index] = RailingRemains.Held(_layout, index, gone);
                }
                else
                {
                    wanted[index] = Standing;
                }
            }

            return wanted;
        }

        /// <summary>The bins where a span is to be drawn otherwise than it is, in order, taken as drawn so from now: the bins to build again.</summary>
        public List<int> Due(int[] wanted)
        {
            SortedSet<int> due = new SortedSet<int>();
            for (int index = 0; index < wanted.Length; index++)
            {
                if (_drawn[index] != wanted[index])
                {
                    _drawn[index] = wanted[index];
                    due.Add(_binOf[index]);
                }
            }

            return new List<int>(due);
        }

        /// <summary>A bin's spans into a mesh, each as it is now drawn (Due), as high as the rules have a railing stand.</summary>
        public void Draw(MeshBuilder mesh, int bin, double railingHeight)
        {
            foreach (int index in _spans[bin])
            {
                int drawn = _drawn[index];
                if (drawn == Standing)
                {
                    ShipDrawing.Railing(mesh, _layout, index, railingHeight);
                }
                else if (drawn >= 0)
                {
                    RailingRemains.Draw(mesh, _layout, index, drawn, railingHeight);
                }
            }
        }

        /// <summary>The platforms of a layout collapsed under a pose, by their index there: their names the pose's.</summary>
        public static HashSet<int> CollapsedIn(ShipLayout layout, ShipPose pose)
        {
            HashSet<int> collapsed = new HashSet<int>();
            if (pose.Collapsed.Count == 0)
            {
                return collapsed;
            }

            for (int index = 0; index < layout.Platforms.Count; index++)
            {
                if (pose.Collapsed.Contains(layout.Platforms[index].Name))
                {
                    collapsed.Add(index);
                }
            }

            return collapsed;
        }
    }
}
