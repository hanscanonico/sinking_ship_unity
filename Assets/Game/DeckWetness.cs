using System;
using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Game
{
    /// <summary>
    /// How wet each patch of her open decks is (the Godot game's DeckWetness): a patch the sea
    /// comes within Reach of — its lap, its wash, a lurch dipping a deck's edge under — is
    /// soaked, and dries over DrySeconds once the sea has drawn back off it. A deck in her
    /// rooms is not tracked: a dry room below the waterline stays dry, and a flooding room's
    /// water is its own (InnerWater). Read off the schedule's pose, by the match's ticks, so a
    /// replay and a live match soak alike. Once her hull has parted, each patch as the piece
    /// of her it lies on stands (FxPieces). Presentation only: nothing it
    /// does reaches the sim.
    /// </summary>
    public sealed class DeckWetness
    {
        /// <summary>The side of a patch, in metres.</summary>
        public const double Cell = 0.5;

        /// <summary>How far over the sea the sea still wets a patch, in metres.</summary>
        public const double Reach = 0.3;

        public const double DrySeconds = 30.0;

        /// <summary>The steps wetness is told in, so a drying deck changes its picture seldom.</summary>
        public const int Levels = 15;

        /// <summary>How many of her decks are looked at a tick, at least: a big ship's decks are looked at in turn.</summary>
        public const int DecksPerTick = 8;

        /// <summary>One deck tracked: its platform, its grid across and along, and per patch the tick it was last wet (-1 never).</summary>
        public sealed class Deck
        {
            public ShipPlatform Platform = null!;
            public int Across;
            public int Along;
            public int[] WetAt = Array.Empty<int>();
            public byte[] Shown = Array.Empty<byte>();
            public bool Changed;
        }

        private readonly SinkSchedule _schedule;
        private readonly List<Deck> _decks = new List<Deck>();
        private int _next;

        public DeckWetness(ShipLayout layout, SinkSchedule schedule)
        {
            _schedule = schedule;
            CellMap? cells = layout.Structure != null ? new CellMap(layout.Structure) : null;
            foreach (ShipPlatform platform in layout.Platforms)
            {
                Rect2 area = platform.Area;
                int along = Math.Max(1, (int)Math.Ceiling(area.Size.X / Cell));
                int across = Math.Max(1, (int)Math.Ceiling(area.Size.Y / Cell));
                bool open = false;
                for (int i = 0; i < along && !open; i++)
                {
                    for (int j = 0; j < across && !open; j++)
                    {
                        Vec3 over = Patch(platform, along, across, i, j) + new Vec3(0.0, 0.5, 0.0);
                        open = !cells.Covered(over);
                    }
                }

                if (!open)
                {
                    continue;
                }

                Deck deck = new Deck { Platform = platform, Across = across, Along = along, WetAt = new int[along * across], Shown = new byte[along * across] };
                for (int index = 0; index < deck.WetAt.Length; index++)
                {
                    deck.WetAt[index] = -1;
                }

                _decks.Add(deck);
            }
        }

        public IReadOnlyList<Deck> Decks => _decks;

        /// <summary>The middle of a patch of a deck, ship space: along her by i, across her by j.</summary>
        public static Vec3 Patch(ShipPlatform platform, int along, int across, int i, int j)
        {
            Rect2 area = platform.Area;
            return new Vec3(
                area.Position.X + (area.Size.X * (i + 0.5) / along),
                platform.Height,
                area.Position.Y + (area.Size.Y * (j + 0.5) / across));
        }

        /// <summary>How wet a patch last wet at one tick is at another, in Levels steps: Levels soaked, 0 dry.</summary>
        public static byte Level(int wetAt, int tick)
        {
            if (wetAt < 0)
            {
                return 0;
            }

            double dried = (tick - wetAt) / (DrySeconds * Ticks.Rate);
            return (byte)Math.Max(0, Math.Min(Levels, (int)Math.Ceiling((1.0 - dried) * Levels)));
        }

        /// <summary>The match at a tick: some of her decks looked at again, a patch the sea is within Reach of soaked; every deck's picture brought to the tick.</summary>
        public void Step(int tick)
        {
            ShipPose pose = _schedule.PoseAt(tick);
            if (_decks.Count == 0)
            {
                return;
            }

            int looked = Math.Max(DecksPerTick, (_decks.Count + 9) / 10);
            for (int count = 0; count < looked && count < _decks.Count; count++)
            {
                Deck deck = _decks[_next];
                _next = (_next + 1) % _decks.Count;
                if (pose.Collapsed.Contains(deck.Platform.Name))
                {
                    continue;
                }

                for (int i = 0; i < deck.Along; i++)
                {
                    // A row of patches lies across her, all on the piece its x is along.
                    // Its height over the sea is its piece's WorldHeight, to the bit, with the
                    // row of her pose's basis that gives it read once for the row.
                    ShipPose on = FxPieces.At(_schedule, pose, Patch(deck.Platform, deck.Along, deck.Across, i, 0));
                    Vec3 up = on.Transform.Basis.Row1;
                    double origin = on.Transform.Origin.Y;
                    for (int j = 0; j < deck.Across; j++)
                    {
                        if (up.Dot(Patch(deck.Platform, deck.Along, deck.Across, i, j)) + origin <= Reach)
                        {
                            deck.WetAt[(i * deck.Across) + j] = tick;
                        }
                    }
                }
            }

            foreach (Deck deck in _decks)
            {
                for (int index = 0; index < deck.WetAt.Length; index++)
                {
                    // A patch wet this very tick is soaked: most of a sunk deck, every tick.
                    int wetAt = deck.WetAt[index];
                    byte level = wetAt == tick ? (byte)Levels : Level(wetAt, tick);
                    if (level != deck.Shown[index])
                    {
                        deck.Shown[index] = level;
                        deck.Changed = true;
                    }
                }
            }
        }

        /// <summary>Every deck dry again: a replay sought.</summary>
        public void Clear()
        {
            foreach (Deck deck in _decks)
            {
                for (int index = 0; index < deck.WetAt.Length; index++)
                {
                    deck.WetAt[index] = -1;
                    deck.Shown[index] = 0;
                }

                deck.Changed = true;
            }
        }
    }
}
