using System.IO;
using SinkingShip.Core.Data;

namespace SinkingShip.Core
{
    /// <summary>
    /// The spatial index's cells (SpatialIndex, SH18), in metres; the numbers live in
    /// Data/sim/index.json. They change how fast the sim answers, never what it answers:
    /// no match reads them, so a match's data hash leaves them out. A side of infinity makes
    /// a grid of one cell, and a band of infinity one band — every query a scan of
    /// everything, as before the index.
    /// </summary>
    public sealed class IndexRules
    {
        public const string RulesPath = "sim/index.json";

        /// <summary>The side of a cell of the grid each Surfaces keeps of its surfaces and railings.</summary>
        public double SurfaceCell;

        /// <summary>
        /// The height of a band of that grid: a query meets only the surfaces and railings
        /// whose heights reach the bands its own do.
        /// </summary>
        public double SurfaceBand;

        /// <summary>
        /// How many of that grid's cells a query may reach before it is handed every surface
        /// instead, a scan cheaper than gathering so many: a long sight line's.
        /// </summary>
        public double ScanOver;

        /// <summary>
        /// The side of a cell of the grid a piece's bodies are put on to find who touches whom
        /// and who a shove could reach.
        /// </summary>
        public double BodyCell;

        /// <summary>The rules in the Data folder at a path.</summary>
        public static IndexRules LoadDefault(string dataRoot)
        {
            string file = Path.Combine(dataRoot, RulesPath);
            return RulesLoaders.ReadIndexRules(Json.Parse(File.ReadAllText(file)), RulesPath);
        }
    }
}
