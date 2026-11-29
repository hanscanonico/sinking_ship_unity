namespace SinkingShip.Core.Net
{
    /// <summary>
    /// Where a server's numbers come from (SH12): its room codes' letters and its matches'
    /// seeds, each from Draws of their own. Every player is shown the seeds, so what draws
    /// the codes must give nothing of itself away through them: SeededDraws repeats for the
    /// tests and a seeded run; a server others play on draws its codes from the operating
    /// system's secure generator, which is the engine's and not the sim's (the Godot game's
    /// SecureDraws).
    /// </summary>
    public class Draws
    {
        /// <summary>A number in [0, count), each as likely as the others; -1 when nothing can be drawn.</summary>
        public virtual int Below(int count)
        {
            return 0;
        }

        /// <summary>A number in [0, 2^32); -1 when nothing can be drawn.</summary>
        public virtual long U32()
        {
            return 0;
        }
    }
}
