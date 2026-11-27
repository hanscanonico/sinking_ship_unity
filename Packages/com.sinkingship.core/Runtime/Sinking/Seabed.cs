namespace SinkingShip.Core.Sinking
{
    /// <summary>
    /// The bottom under her (§5b.1, SH32): a plane the scenario's depth under the still sea,
    /// level with the world. Where the lowest points of her hull — the corners of her
    /// sections' outlines: her keel, her bilges, her deck edges, the tops of her deckhouses
    /// — reach into it, it pushes each back like a stiff spring, seabed_contacts of them
    /// holding her whole weight sunk seabed_sink into it, critically damped so she settles on
    /// it rather than bouncing; and it drags on each as it slides across it, up to
    /// seabed_friction of that push — Coulomb's friction, eased to nothing at a standstill
    /// below Eased so a step of any length settles it. The push takes weight off her lift
    /// at her lowest points, which is why a hull aground is the less stable and rolls onto
    /// her side until a side or a deck edge rests on the bottom. ShipMotion adds it to the
    /// push on her, her stiffness and her damping in its one implicit step. Only +, −, ×, ÷
    /// and square roots on 64-bit floats run here (D4, R21). Ship-local metres, seconds;
    /// forces as volumes of sea, moments as volumes times metres, as ShipMotion's.
    /// </summary>
    public sealed class Seabed
    {
        /// <summary>
        /// Below this a contact point's speed across the bottom, in m/s, its friction eases off
        /// in proportion (est.: a centimetre a second).
        /// </summary>
        public const double Eased = 0.01;

        /// <summary>The share of critical damping on the contacts' springs (est.).</summary>
        public const double Damping = 1.0;

        /// <summary>
        /// What Press() gives, by place: the push — heave, pitch, roll — then her stiffness and
        /// the friction's damping, each three by three, row by row.
        /// </summary>
        public enum Pressed
        {
            Push = 0,
            Stiffness = 3,
            Damping = 12,
            Size = 21,
        }

        /// <summary>
        /// How far under the still sea the bottom lies, in metres; each contact's push for a
        /// metre sunk into it, and the share of it friction can take.
        /// </summary>
        private readonly double _depth;
        private readonly double _spring;
        private readonly double _friction;

        /// <summary>
        /// Her contact points from her centre of mass, x, y, z each, and how far the farthest
        /// of them stands from it.
        /// </summary>
        private readonly double[] _points;
        private readonly double _reach = 0.0;

        /// <summary>
        /// The bottom a depth under the still sea, under the sea's constants, for a
        /// hull of own m³ of sea's weight whose contact points (x, y, z
        /// each, ship space) stand about her centre of mass.
        /// </summary>
        public Seabed(double depth, double own, SeaPhysics sea, double[] points, double[] centre)
        {
            _depth = depth;
            _spring = own / (sea.SeabedContacts * sea.SeabedSink);
            _friction = sea.SeabedFriction;
            _points = new double[points.Length / 3 * 3];
            for (int index = 0; index < points.Length / 3; index++)
            {
                double x = points[index * 3] - centre[0];
                double y = points[(index * 3) + 1] - centre[1];
                double z = points[(index * 3) + 2] - centre[2];
                _points[index * 3] = x;
                _points[(index * 3) + 1] = y;
                _points[(index * 3) + 2] = z;
                _reach = SimMath.Max(_reach, SimMath.Sqrt((x * x) + (y * y) + (z * z)));
            }
        }

        /// <summary>
        /// Whether any of her points reaches into the bottom under a rotation, her centre
        /// of mass rise over the still sea.
        /// </summary>
        public bool Touches(double[] rotation, double rise)
        {
            if (rise - _reach > -_depth)
            {
                return false;
            }

            for (int index = 0; index < _points.Length / 3; index++)
            {
                if (Sunk(rotation, rise, index) > 0.0)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// The bottom's part of the step (Pressed's places) under a rotation, her centre of
        /// mass rise over the still sea and moving at rates — heave, pitch,
        /// roll — with gravity g: its push, as ShipMotion pushes; its stiffness, times g
        /// and negated as ShipMotion's is; and its friction's damping, times g, at the speed each
        /// point slides at now.
        /// </summary>
        public double[] Press(double[] rotation, double rise, double[] rates, double g)
        {
            const int Push = (int)Pressed.Push;
            const int Stiffness = (int)Pressed.Stiffness;
            const int Damped = (int)Pressed.Damping;
            double[] made = new double[(int)Pressed.Size];
            if (rise - _reach > -_depth)
            {
                return made;
            }

            double aX = rotation[0];
            double aY = rotation[3];
            double aZ = rotation[6];
            double[] lifts = new double[3];
            double[] forward = new double[3];
            double[] across = new double[3];
            for (int index = 0; index < _points.Length / 3; index++)
            {
                double sunk = Sunk(rotation, rise, index);
                if (sunk <= 0.0)
                {
                    continue;
                }

                double x = _points[index * 3];
                double y = _points[(index * 3) + 1];
                double z = _points[(index * 3) + 2];

                // Where it stands from her centre along the world's axes: ahead, up, abeam.
                double qX = Attitude.Ahead(rotation, x, y, z);
                double qY = (rotation[3] * x) + (rotation[4] * y) + (rotation[5] * z);
                double qZ = Attitude.Abeam(rotation, x, y, z);
                double push = _spring * sunk;

                // How the point rises as she heaves, pitches bow up and rolls starboard down.
                lifts[0] = 1.0;
                lifts[1] = qX;
                lifts[2] = (aZ * qX) - (aX * qZ);
                for (int row = 0; row < 3; row++)
                {
                    made[Push + row] += push * lifts[row];
                    for (int column = 0; column < 3; column++)
                    {
                        made[Stiffness + (row * 3) + column] += g * _spring * lifts[row] * lifts[column];
                    }
                }

                // How it slides across the bottom, forward and athwartships, as she pitches and
                // rolls; the friction against it is a damping, eased below Eased.
                forward[0] = 0.0;
                forward[1] = -qY;
                forward[2] = (aY * qZ) - (aZ * qY);
                across[0] = 0.0;
                across[1] = 0.0;
                across[2] = (aX * qY) - (aY * qX);
                double vX = (forward[1] * rates[1]) + (forward[2] * rates[2]);
                double vZ = across[2] * rates[2];
                double speed = SimMath.Sqrt((vX * vX) + (vZ * vZ));
                double drag = g * _friction * push / SimMath.Max(speed, Eased);
                for (int row = 0; row < 3; row++)
                {
                    for (int column = 0; column < 3; column++)
                    {
                        made[Damped + (row * 3) + column] +=
                            drag * ((forward[row] * forward[column]) + (across[row] * across[column]));
                    }
                }
            }

            return made;
        }

        /// <summary>
        /// How far point index has sunk into the bottom under a rotation, her
        /// centre of mass rise over the still sea: under 0, clear of it.
        /// </summary>
        private double Sunk(double[] rotation, double rise, int index)
        {
            double height =
                rise
                + (rotation[3] * _points[index * 3])
                + (rotation[4] * _points[(index * 3) + 1])
                + (rotation[5] * _points[(index * 3) + 2]);
            return -_depth - height;
        }
    }
}
