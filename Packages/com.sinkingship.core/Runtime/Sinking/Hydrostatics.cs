using System.Collections.Generic;

namespace SinkingShip.Core.Sinking
{
    /// <summary>
    /// How a hull floats when nothing moves (§5b.1): a section or a box cut by the sea's
    /// plane at any attitude — the volume under it, its centre and its waterplane — the
    /// height of the sea at which she displaces a given volume, and the attitude at which
    /// her lift stands straight over her weight. The sea is a plane in ship space, so a
    /// hull on her side or upside down is cut as one upright. A section stands for its
    /// whole length at its middle (the strip method). Only +, −, ×, ÷ and square roots
    /// on 64-bit floats run here — no Vec3, no sine or cosine (D4, R21).
    /// </summary>
    public static class Hydrostatics
    {
        /// <summary>
        /// How near a solved height comes to the volume asked of it, in m³; how near a rest
        /// brings her lift over her weight, in metres; and the most steps either takes.
        /// </summary>
        public const double VolumeTolerance = 1e-9;
        public const double LeverTolerance = 1e-9;
        public const int SolveSteps = 60;

        /// <summary>
        /// The slope a rest's slopes are nudged by to learn how her lever turns with them,
        /// and the extra list her stability is measured at.
        /// </summary>
        public const double Nudge = 1e-6;
        public const double Heel = 0.01;

        /// <summary>Below this a length or an area is nothing.</summary>
        public const double Epsilon = 1e-12;

        /// <summary>
        /// The sea in ship space: a ship point p is under it where up · p &lt; Height,
        /// up being the world's up in the ship's axes, a unit vector.
        /// </summary>
        public sealed class Sea
        {
            public double UpX;
            public double UpY;
            public double UpZ;
            public double Height;

            /// <summary>
            /// The world's up along (x, y, z) in the ship's axes — any length — and the sea
            /// so far up it from her origin.
            /// </summary>
            public Sea(double x, double y, double z, double at)
            {
                double length = SimMath.Sqrt((x * x) + (y * y) + (z * z));
                UpX = x / length;
                UpY = y / length;
                UpZ = z / length;
                Height = at;
            }

            /// <summary>How far under the sea ship point (x, y, z) stands; negative above it.</summary>
            public double Depth(double x, double y, double z)
            {
                return Height - ((UpX * x) + (UpY * y) + (UpZ * z));
            }

            /// <summary>Her trim: the slope her length makes with the sea, positive bow down.</summary>
            public double Trim()
            {
                return -UpX / UpY;
            }

            /// <summary>Her list: the slope her beam makes with the sea, positive starboard down.</summary>
            public double List()
            {
                return -UpZ / UpY;
            }

            /// <summary>The same attitude with the sea so far up from her origin.</summary>
            public Sea AtHeight(double at)
            {
                return new Sea(UpX, UpY, UpZ, at);
            }
        }

        /// <summary>
        /// What lies under the sea: its volume and centre, and the waterplane — its area,
        /// which the volume grows by per metre the sea rises, and its centre. Ship space.
        /// </summary>
        public sealed class Cut
        {
            public double Volume = 0.0;
            public double X = 0.0;
            public double Y = 0.0;
            public double Z = 0.0;
            public double Waterplane = 0.0;
            public double PlaneX = 0.0;
            public double PlaneY = 0.0;
            public double PlaneZ = 0.0;

            /// <summary>Takes another in with this: volumes and areas added, centres weighed.</summary>
            public void Add(Cut other)
            {
                double volumeSum = Volume + other.Volume;
                if (volumeSum > Epsilon)
                {
                    X = ((X * Volume) + (other.X * other.Volume)) / volumeSum;
                    Y = ((Y * Volume) + (other.Y * other.Volume)) / volumeSum;
                    Z = ((Z * Volume) + (other.Z * other.Volume)) / volumeSum;
                }

                Volume = volumeSum;
                double areaSum = Waterplane + other.Waterplane;
                if (areaSum > Epsilon)
                {
                    PlaneX = ((PlaneX * Waterplane) + (other.PlaneX * other.Waterplane)) / areaSum;
                    PlaneY = ((PlaneY * Waterplane) + (other.PlaneY * other.Waterplane)) / areaSum;
                    PlaneZ = ((PlaneZ * Waterplane) + (other.PlaneZ * other.Waterplane)) / areaSum;
                }

                Waterplane = areaSum;
            }
        }

        /// <summary>The level sea standing at a height in ship space.</summary>
        public static Sea Level(double at)
        {
            return new Sea(0.0, 1.0, 0.0, at);
        }

        /// <summary>
        /// The sea over a ship trimmed and listed — each a slope, positive bow down and
        /// starboard down — standing so far up from her origin.
        /// </summary>
        public static Sea Inclined(double trim, double list, double at)
        {
            return new Sea(-trim, 1.0, -list, at);
        }

        /// <summary>
        /// A section under the sea: its outline cut by the sea's line at its x, times its
        /// length.
        /// </summary>
        public static Cut CutSection(HullSection section, Sea sea)
        {
            Cut cut = new Cut();
            Vec2[] outline = section.Outline;
            int count = outline.Length;

            // In the section's plane the sea is the line up_z·z + up_y·y = level.
            double levelHere = sea.Height - (sea.UpX * section.X);
            List<double> zs = new List<double>();
            List<double> ys = new List<double>();
            List<double> crossings = new List<double>();
            double across = SimMath.Sqrt((sea.UpY * sea.UpY) + (sea.UpZ * sea.UpZ));
            for (int index = 0; index < count; index++)
            {
                double z0 = outline[index].X;
                double y0 = outline[index].Y;
                double z1 = outline[(index + 1) % count].X;
                double y1 = outline[(index + 1) % count].Y;
                double f0 = (sea.UpZ * z0) + (sea.UpY * y0) - levelHere;
                double f1 = (sea.UpZ * z1) + (sea.UpY * y1) - levelHere;
                if (f0 <= 0.0)
                {
                    zs.Add(z0);
                    ys.Add(y0);
                }

                if ((f0 <= 0.0) != (f1 <= 0.0))
                {
                    double t = f0 / (f0 - f1);
                    double z = z0 + ((z1 - z0) * t);
                    double y = y0 + ((y1 - y0) * t);
                    zs.Add(z);
                    ys.Add(y);
                    if (across > Epsilon)
                    {
                        crossings.Add(((sea.UpZ * y) - (sea.UpY * z)) / across);
                    }
                }
            }

            double twice = 0.0;
            double momentZ = 0.0;
            double momentY = 0.0;
            for (int index = 0; index < zs.Count; index++)
            {
                int next = (index + 1) % zs.Count;
                double cross = (zs[index] * ys[next]) - (zs[next] * ys[index]);
                twice += cross;
                momentZ += (zs[index] + zs[next]) * cross;
                momentY += (ys[index] + ys[next]) * cross;
            }

            if (twice > Epsilon)
            {
                cut.Volume = twice * 0.5 * section.Length;
                cut.X = section.X;
                cut.Z = momentZ / (3.0 * twice);
                cut.Y = momentY / (3.0 * twice);
            }

            Waterline(cut, section, sea, crossings, levelHere, across);
            return cut;
        }

        /// <summary>
        /// Into a cut, a section's strip of waterplane: the stretches of the sea's
        /// line inside its outline, paired off from the crossings — where its edges cross
        /// the line, measured along it — as the sea at levelHere stands across up the
        /// section's plane.
        /// </summary>
        private static void Waterline(
            Cut cut, HullSection section, Sea sea, List<double> crossings, double levelHere, double across)
        {
            if (crossings.Count < 2)
            {
                return;
            }

            crossings.Sort();
            double chord = 0.0;
            double middle = 0.0;
            for (int pair = 0; pair < crossings.Count / 2; pair++)
            {
                double from = crossings[pair * 2];
                double to = crossings[(pair * 2) + 1];
                chord += to - from;
                middle += (to - from) * (from + to) * 0.5;
            }

            if (chord <= Epsilon)
            {
                return;
            }

            middle /= chord;

            // The line's nearest point to the section's origin, then along it.
            double @base = levelHere / (across * across);
            cut.Waterplane = chord * section.Length / across;
            cut.PlaneX = section.X;
            cut.PlaneZ = (sea.UpZ * @base) - (sea.UpY * middle / across);
            cut.PlaneY = (sea.UpY * @base) + (sea.UpZ * middle / across);
        }

        /// <summary>Every section of some under the sea, together.</summary>
        public static Cut CutHull(List<HullSection> sections, Sea sea)
        {
            Cut cut = new Cut();
            foreach (HullSection section in sections)
            {
                cut.Add(CutSection(section, sea));
            }

            return cut;
        }

        /// <summary>
        /// The box from (x0, y0, z0) to (x1, y1, z1) under the sea: each face clipped to the
        /// sea, the volume summed in tetrahedra from a point on the sea's plane, so the cut
        /// face adds nothing to it.
        /// </summary>
        public static Cut CutBox(double x0, double x1, double y0, double y1, double z0, double z1, Sea sea)
        {
            double[][] faces =
            {
                new[] { x0, y0, z0, x0, y0, z1, x0, y1, z1, x0, y1, z0 },
                new[] { x1, y0, z0, x1, y1, z0, x1, y1, z1, x1, y0, z1 },
                new[] { x0, y0, z0, x1, y0, z0, x1, y0, z1, x0, y0, z1 },
                new[] { x0, y1, z0, x0, y1, z1, x1, y1, z1, x1, y1, z0 },
                new[] { x0, y0, z0, x0, y1, z0, x1, y1, z0, x1, y0, z0 },
                new[] { x0, y0, z1, x1, y0, z1, x1, y1, z1, x0, y1, z1 },
            };

            // The box's middle dropped onto the sea's plane.
            double off = sea.Depth((x0 + x1) * 0.5, (y0 + y1) * 0.5, (z0 + z1) * 0.5);
            double[] apex =
            {
                ((x0 + x1) * 0.5) + (sea.UpX * off),
                ((y0 + y1) * 0.5) + (sea.UpY * off),
                ((z0 + z1) * 0.5) + (sea.UpZ * off),
            };
            Cut cut = new Cut();
            double[] moment = { 0.0, 0.0, 0.0 };
            double[] planeMoment = { 0.0, 0.0, 0.0 };
            double planeArea = 0.0;
            List<double> kept = new List<double>();
            foreach (double[] face in faces)
            {
                kept.Clear();

                // Where the face leaves the sea, then where it comes back under it.
                double[] edge = new double[6];
                int crossed = 0;
                for (int corner = 0; corner < 4; corner++)
                {
                    int at = corner * 3;
                    int next = (corner + 1) % 4 * 3;
                    double f0 = -sea.Depth(face[at], face[at + 1], face[at + 2]);
                    double f1 = -sea.Depth(face[next], face[next + 1], face[next + 2]);
                    if (f0 <= 0.0)
                    {
                        kept.Add(face[at]);
                        kept.Add(face[at + 1]);
                        kept.Add(face[at + 2]);
                    }

                    if ((f0 <= 0.0) != (f1 <= 0.0))
                    {
                        double t = f0 / (f0 - f1);
                        int slot = f0 <= 0.0 ? 0 : 3;
                        for (int axis = 0; axis < 3; axis++)
                        {
                            edge[slot + axis] = face[at + axis] + ((face[next + axis] - face[at + axis]) * t);
                        }

                        kept.Add(edge[slot]);
                        kept.Add(edge[slot + 1]);
                        kept.Add(edge[slot + 2]);
                        crossed += 1;
                    }
                }

                for (int corner = 1; corner < (kept.Count / 3) - 1; corner++)
                {
                    double volume = Tetrahedron(apex, kept, 0, corner * 3, (corner * 3) + 3);
                    cut.Volume += volume;
                    for (int axis = 0; axis < 3; axis++)
                    {
                        moment[axis] += volume
                            * (apex[axis] + kept[axis] + kept[(corner * 3) + axis] + kept[(corner * 3) + 3 + axis])
                            * 0.25;
                    }
                }

                if (crossed == 2)
                {
                    // The cut face shares this edge, running the other way along it.
                    double area = FacingArea(apex, edge, 3, 0, sea);
                    planeArea += area;
                    for (int axis = 0; axis < 3; axis++)
                    {
                        planeMoment[axis] += area * (apex[axis] + edge[axis] + edge[3 + axis]) / 3.0;
                    }
                }
            }

            if (cut.Volume > Epsilon)
            {
                cut.X = moment[0] / cut.Volume;
                cut.Y = moment[1] / cut.Volume;
                cut.Z = moment[2] / cut.Volume;
            }

            if (SimMath.Abs(planeArea) > Epsilon)
            {
                cut.Waterplane = SimMath.Abs(planeArea);
                cut.PlaneX = planeMoment[0] / planeArea;
                cut.PlaneY = planeMoment[1] / planeArea;
                cut.PlaneZ = planeMoment[2] / planeArea;
            }

            return cut;
        }

        /// <summary>
        /// The signed volume of the tetrahedron from an apex to the points at a, b and c of
        /// some points (x, y, z each).
        /// </summary>
        private static double Tetrahedron(double[] apex, List<double> points, int a, int b, int c)
        {
            double ax = points[a] - apex[0];
            double ay = points[a + 1] - apex[1];
            double az = points[a + 2] - apex[2];
            double bx = points[b] - apex[0];
            double by = points[b + 1] - apex[1];
            double bz = points[b + 2] - apex[2];
            double cx = points[c] - apex[0];
            double cy = points[c + 1] - apex[1];
            double cz = points[c + 2] - apex[2];
            return ((ax * ((by * cz) - (bz * cy))) - (ay * ((bx * cz) - (bz * cx))) + (az * ((bx * cy) - (by * cx))))
                / 6.0;
        }

        /// <summary>
        /// The area of the triangle from an apex to the points at a and b of some points,
        /// signed by whether it turns about the sea's up.
        /// </summary>
        private static double FacingArea(double[] apex, double[] points, int a, int b, Sea sea)
        {
            double ax = points[a] - apex[0];
            double ay = points[a + 1] - apex[1];
            double az = points[a + 2] - apex[2];
            double bx = points[b] - apex[0];
            double by = points[b + 1] - apex[1];
            double bz = points[b + 2] - apex[2];
            double nx = (ay * bz) - (az * by);
            double ny = (az * bx) - (ax * bz);
            double nz = (ax * by) - (ay * bx);
            return ((nx * sea.UpX) + (ny * sea.UpY) + (nz * sea.UpZ)) * 0.5;
        }

        /// <summary>
        /// The sea at a sea's attitude, at the height where some sections displace a volume:
        /// the draught at which her lift is her weight. A volume more than the hull holds
        /// leaves the sea over all of her.
        /// </summary>
        public static Sea FloatAt(List<HullSection> sections, Sea sea, double volume)
        {
            double low = double.PositiveInfinity;
            double high = double.NegativeInfinity;
            foreach (HullSection section in sections)
            {
                foreach (Vec2 point in section.Outline)
                {
                    double up = (sea.UpX * section.X) + (sea.UpY * point.Y) + (sea.UpZ * point.X);
                    low = SimMath.Min(low, up);
                    high = SimMath.Max(high, up);
                }
            }

            double at = (low + high) * 0.5;
            for (int step = 0; step < SolveSteps; step++)
            {
                Cut cut = CutHull(sections, sea.AtHeight(at));
                double off = cut.Volume - volume;
                if (SimMath.Abs(off) <= VolumeTolerance)
                {
                    break;
                }

                if (off > 0.0)
                {
                    high = at;
                }
                else
                {
                    low = at;
                }

                double next = cut.Waterplane > Epsilon ? at - (off / cut.Waterplane) : double.NaN;
                at = next > low && next < high ? next : (low + high) * 0.5;
            }

            return sea.AtHeight(at);
        }

        /// <summary>
        /// How far her lift under the sea — a cut's centre — stands from the vertical
        /// through her weight's centre (x, y, z), resolved along her length and across
        /// her beam, level: 0, 0 at rest. Across, positive is to starboard, so on a list to
        /// starboard a positive lever rights her.
        /// </summary>
        public static double[] Lever(Cut cut, double[] centre, Sea sea)
        {
            double dx = cut.X - centre[0];
            double dy = cut.Y - centre[1];
            double dz = cut.Z - centre[2];
            double up = (dx * sea.UpX) + (dy * sea.UpY) + (dz * sea.UpZ);
            return new[]
            {
                (dx - (up * sea.UpX)) / SimMath.Sqrt(1.0 - (sea.UpX * sea.UpX)),
                (dz - (up * sea.UpZ)) / SimMath.Sqrt(1.0 - (sea.UpZ * sea.UpZ)),
            };
        }

        /// <summary>
        /// Where some sections rest displacing a volume with their weight's centre
        /// (x, y, z): the trim and list at which her lift stands straight over her weight,
        /// near upright, and the sea's height there.
        /// </summary>
        public static Sea Rest(List<HullSection> sections, double volume, double[] centre)
        {
            double trim = 0.0;
            double list = 0.0;
            Sea sea = FloatAt(sections, Inclined(trim, list, 0.0), volume);
            for (int step = 0; step < SolveSteps; step++)
            {
                double[] off = Lever(CutHull(sections, sea), centre, sea);
                if (SimMath.Abs(off[0]) <= LeverTolerance && SimMath.Abs(off[1]) <= LeverTolerance)
                {
                    break;
                }

                double[] byTrim = LeverAt(sections, volume, centre, trim + Nudge, list);
                double[] byList = LeverAt(sections, volume, centre, trim, list + Nudge);
                double a = (byTrim[0] - off[0]) / Nudge;
                double b = (byList[0] - off[0]) / Nudge;
                double c = (byTrim[1] - off[1]) / Nudge;
                double d = (byList[1] - off[1]) / Nudge;
                double determinant = (a * d) - (b * c);
                if (SimMath.Abs(determinant) <= Epsilon)
                {
                    break;
                }

                trim -= ((d * off[0]) - (b * off[1])) / determinant;
                list -= ((a * off[1]) - (c * off[0])) / determinant;
                sea = FloatAt(sections, Inclined(trim, list, sea.Height), volume);
            }

            return sea;
        }

        private static double[] LeverAt(
            List<HullSection> sections, double volume, double[] centre, double trim, double list)
        {
            Sea sea = FloatAt(sections, Inclined(trim, list, 0.0), volume);
            return Lever(CutHull(sections, sea), centre, sea);
        }

        /// <summary>
        /// Her metacentric height (GM) at a rest, in metres: how far her lift's lever
        /// grows per unit of list, listed a little further to starboard — positive when a list
        /// rights itself.
        /// </summary>
        public static double MetacentricHeight(List<HullSection> sections, double volume, double[] centre, Sea restAt)
        {
            double list = restAt.List() + Heel;
            Sea sea = FloatAt(sections, Inclined(restAt.Trim(), list, restAt.Height), volume);
            double[] atRest = Lever(CutHull(sections, restAt), centre, restAt);
            double[] listed = Lever(CutHull(sections, sea), centre, sea);

            // From upright, a list of slope HEEL has the sine HEEL / √(1 + HEEL²).
            return (listed[1] - atRest[1]) * SimMath.Sqrt(1.0 + (Heel * Heel)) / Heel;
        }
    }
}
