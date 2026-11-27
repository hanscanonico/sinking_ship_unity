using System;

namespace SinkingShip.Core.Data
{
    /// <summary>A data file that cannot be read: not JSON, or not the fields its class has.</summary>
    public sealed class DataException : Exception
    {
        public DataException(string message)
            : base(message)
        {
        }
    }
}
