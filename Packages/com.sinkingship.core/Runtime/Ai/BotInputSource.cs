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

        /// <summary>The floors a config's bots find their way on, her decks' walk graph first.</summary>
        public static BotFloors FloorsOf(MatchConfig config)
        {
            Surfaces surfaces = new Surfaces(
                config.Ship, null, ShapeStock.DeckOf(config.Shapes(), config.Ship, config.Grid()));
            WalkGraph deck = new WalkGraph(config.Ship, surfaces, config.Rules);
            return new BotFloors(deck, config);
        }

        /// <summary>One bot source per seat from a first seat to the match's last.</summary>
        public static List<InputSource> Fill(MatchConfig config, BotProfile profile, int firstSeat = 0)
        {
            List<InputSource> sources = new List<InputSource>();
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
