using System.Collections.Generic;

namespace SinkingShip.Core.Ai
{
    /// <summary>
    /// A bot seat behind the same door as every other seat (D10): it watches the
    /// snapshots through a delayed BotView and answers its brain's frame. The view and the
    /// brain ask Surfaces of the bots' own, never the sim's — her decks', and those of the
    /// faces she turns up (BotFloors).
    /// </summary>
    public sealed class BotInputSource : InputSource
    {
        public BotBrain Brain;
        public BotView View;

        /// <summary>
        /// The floors — the walk graphs and the Surfaces they were built over — may be
        /// shared by the bots of one match: they only ever answer for the pose they are handed,
        /// so sharing them shares what each tick costs to work out, never a decision. Without
        /// them, the bot builds its own. On a big ship it thinks as its profile says for one
        /// (BotProfile.ForShip).
        /// </summary>
        public BotInputSource(int seat, BotProfile profile, MatchConfig config, BotFloors? floors = null)
        {
            if (floors == null)
            {
                floors = FloorsOf(config);
            }

            profile = profile.ForShip(floors.Graph((int)Faces.Up.Deck).ZoneCount());
            View = new BotView(seat, profile, floors);
            Brain = new BotBrain(
                seat,
                profile,
                config.Rules,
                config.Ship,
                floors,
                SeedStreams.Derive(config.MatchSeed, seat),
                config.Goal,
                config.BonusRules);
        }

        /// <summary>
        /// The key of her decks' walk graph in a match's ShapeStock, which a ShapeWarmer builds
        /// the bots ahead (DecksGraph) and the first floors made claim (FloorsOf).
        /// </summary>
        public static readonly string DecksWalk = ShapeStock.Key("walk", 0, (int)Faces.Up.Deck, new double[0]);

        /// <summary>
        /// The floors a config's bots find their way on, her decks' walk graph first: the one a
        /// ShapeWarmer built ahead (ShapeStock), claimed by the first floors made, else built here.
        /// Built from the same data either way, it is the same graph (D4).
        /// </summary>
        public static BotFloors FloorsOf(MatchConfig config)
        {
            WalkGraph deck = config.Shapes().Claim(DecksWalk) as WalkGraph ?? DecksGraph(config);
            return new BotFloors(deck, config);
        }

        /// <summary>
        /// Her decks' walk graph for a config's bots, over a Surfaces of their own that shares
        /// her decks' in the stock (ShapeStock.DeckOf): on a liner, every square of her rooms
        /// asked of it, a second and more.
        /// </summary>
        public static WalkGraph DecksGraph(MatchConfig config)
        {
            Surfaces surfaces = new Surfaces(
                config.Ship, null, ShapeStock.DeckOf(config.Shapes(), config.Ship, config.Grid()));
            return new WalkGraph(config.Ship, surfaces, config.Rules);
        }

        /// <summary>One bot source per seat from a first seat to the match's last; none, and no floors made, past it.</summary>
        public static List<InputSource> Fill(MatchConfig config, BotProfile profile, int firstSeat = 0)
        {
            List<InputSource> sources = new List<InputSource>();
            if (firstSeat >= config.Seats)
            {
                return sources;
            }

            BotFloors floors = FloorsOf(config);
            for (int seat = firstSeat; seat < config.Seats; seat++)
            {
                sources.Add(new BotInputSource(seat, profile, config, floors));
            }

            return sources;
        }

        public override InputFrame? NextFrame(int tick)
        {
            return Brain.Decide(View, tick);
        }

        public override void Observe(Dictionary<string, object> snapshot, ShipPose pose)
        {
            View.Push(snapshot, pose);
        }

        /// <summary>How many times its brain has searched the walk graph afresh (BotBrain.Replans).</summary>
        public int Replans()
        {
            return Brain.Replans();
        }
    }
}
