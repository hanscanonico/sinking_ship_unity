using System.Collections.Generic;

namespace SinkingShip.Core.Net
{
    /// <summary>
    /// A client's seat on the server (D10, D11): its frames as they come off the wire while
    /// the client is there, and a bot's once it has gone (SH12). The bot watches every
    /// snapshot from the first, so it takes over with the view it would have had.
    /// </summary>
    public sealed class ClientSeat : InputSource
    {
        public readonly SeatBuffer Buffer;

        /// <summary>Whether the client has gone and the bot plays the seat.</summary>
        public bool HandedOver;

        private readonly InputSource _bot;

        public ClientSeat(SeatBuffer seatBuffer, InputSource bot)
        {
            Buffer = seatBuffer;
            _bot = bot;
        }

        public void HandToBot()
        {
            HandedOver = true;
        }

        public override InputFrame? NextFrame(int tick)
        {
            return HandedOver ? _bot.NextFrame(tick) : Buffer.NextFrame(tick);
        }

        public override void Observe(Dictionary<string, object> snapshot, ShipPose pose)
        {
            _bot.Observe(snapshot, pose);
        }
    }
}
