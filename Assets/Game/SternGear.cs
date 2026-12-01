using System;
using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// Her rudder and her propeller, fitted under her run as the Godot game's SectionHull fits
    /// them (_fit_gear): her rudder hung from her keel up past her waterline, its head up under
    /// her bottom wherever it hangs under her; her propeller just forward of it, as large as her
    /// draft has it and no larger than her run leaves room for over her keel — or aft of her
    /// sternpost under her counter, where that leaves it twice the room —, its shaft forward to
    /// her shell. Unlike the Godot game's, they hang on a stern frame: her deadwood down from
    /// her bottom to her keel line, from where her run comes down to it aft to her sternpost
    /// just forward of the screw, and her sole piece aft from its foot under the screw to the
    /// rudder's heel, so lifted clear of the sea they read as part of her. Drawn from her drawn
    /// shell (HullShape), never read for the match: the rudder, deadwood and sole piece slabs
    /// of her bottom's paint (Draw), the propeller tools/models/propeller.py's bronze screw
    /// (Dress). A piece torn at her aft end has none.
    /// </summary>
    public sealed class SternGear
    {
        public const string Propeller = "propeller";

        /// <summary>The draft the gear is drawn for; a deeper ship's is drawn to her draft over it.</summary>
        public const double ScaleDraft = 2.0;

        /// <summary>At the steamer's scale: the rudder's chord, its gap to her stern, its thickness, how far its head stands over her waterline and how far aft of her shell it hangs.</summary>
        public const double RudderChord = 1.1;
        public const double RudderGap = 0.75;
        public const double RudderThickness = 0.12;
        public const double CounterLift = 0.15;
        public const double Hang = 0.05;

        /// <summary>At the steamer's scale: how far a blade reaches past the boss, the boss's radius and a blade's chord.</summary>
        public const double BladeReach = 0.75;
        public const double Hub = 0.13;
        public const double BladeChord = 0.34;

        /// <summary>A propeller her run leaves room for at less than this scale is not drawn.</summary>
        public const double ScrewLeast = 0.25;

        /// <summary>How many times larger a propeller her counter leaves room for aft of her sternpost must be than her run's for it to turn there.</summary>
        public const double RunShort = 2.0;

        private const int FitSteps = 24;

        /// <summary>Her drawn fittings' scale: her draft over ScaleDraft, never under 1.</summary>
        public readonly double Scale;

        /// <summary>The height of the rudder's foot, and its head aft to fore (x, y).</summary>
        public readonly double RudderFoot;
        public readonly List<Vec2> RudderHead = new List<Vec2>();

        /// <summary>The propeller's hub (x, y on her centreline), its scale — 0 for none — and how far forward its shaft runs to her shell.</summary>
        public readonly Vec2 HubAt;
        public readonly double Screw;
        public readonly double ShaftTo;

        private readonly List<Vec2> _bottoms = new List<Vec2>();
        private readonly double _keel;
        private readonly double _waterline;

        public SternGear(ShipStructure structure, HullShape shape, bool screwed = true)
        {
            _keel = structure.KeelY;
            _waterline = structure.WaterlineY;
            Scale = Math.Max(1.0, (_waterline - _keel) / ScaleDraft);
            for (int station = 0; station < shape.Stations.Count; station++)
            {
                _bottoms.Add(new Vec2(shape.Stations[station], Math.Min(shape.Lines[0][station][0].Y, shape.Lines[1][station][0].Y)));
            }

            double stern = _bottoms[0].X;
            double chord = RudderChord * Scale;
            double gap = RudderGap * Scale * 0.3;
            double head = _waterline + (CounterLift * Scale);
            double fore = Math.Min(stern + ((RudderGap + RudderChord) * Scale) - gap, ClearTo(head) - (Hang * Scale));
            RudderFoot = _keel + (0.1 * Scale);
            double post = fore + gap;
            Screw = screwed ? Largest(screw => Turns(post, screw)) : 0.0;
            HubAt = new Vec2(post + (Hub * Screw * 2.0), _keel + ((0.1 + BladeReach + Hub) * Screw));
            double aft = screwed ? Largest(UnderCounter) : 0.0;
            if (aft > Screw * RunShort)
            {
                Screw = aft;
                HubAt = AftOfPost(Screw);
                fore = HubAt.X - (Hub * Screw * 2.0) - gap;
            }

            HangRudder(fore, chord, head);
            ShaftTo = ClearTo(HubAt.Y + (Hub * Screw * 0.5));

            // Her deadwood, from her keel aft to her sternpost just forward of the screw (or of
            // the rudder, with none), and her sole piece aft from its foot under the screw to
            // the rudder's heel: the stern frame the rudder hangs on and the shaft runs out of.
            SkegFore = ClearTo(RudderFoot);
            SkegAft = Screw > 0.0 ? HubAt.X + (Hub * 1.5 * Screw) : fore;
            if (SkegFore > SkegAft + 1e-3)
            {
                double into = Into * Scale;
                Skeg.Add(new Vec2(SkegAft, BottomAt(SkegAft) + into));
                foreach (Vec2 point in _bottoms)
                {
                    if (point.X > SkegAft && point.X < SkegFore)
                    {
                        Skeg.Add(new Vec2(point.X, point.Y + into));
                    }
                }

                Skeg.Add(new Vec2(SkegFore, BottomAt(SkegFore) + into));
            }

            SoleFrom = fore - (chord * SoleUnder);
        }

        /// <summary>At the steamer's scale: how far her deadwood stands up into her past her bottom, how thick it is, and how deep her sole piece is.</summary>
        public const double Into = 0.1;
        public const double SkegThickness = 0.2;
        public const double SoleDepth = 0.12;

        /// <summary>How much of the rudder's chord, from its fore edge, stands on her sole piece.</summary>
        public const double SoleUnder = 0.3;

        /// <summary>Her deadwood's after edge — her sternpost — and where forward it meets her keel; its head aft to fore (x, y), up into her bottom, empty for none.</summary>
        public readonly double SkegAft;
        public readonly double SkegFore;
        public readonly List<Vec2> Skeg = new List<Vec2>();

        /// <summary>Where her sole piece starts aft, under the rudder's heel; it runs forward to her sternpost, its top at the rudder's foot.</summary>
        public readonly double SoleFrom;

        /// <summary>
        /// Her gear where her shell is drawn whole at her stern; null for a piece torn there, or a
        /// ship with no sections to loft. A ship under sail (SailRig.UnderSail) turns no screw:
        /// her rudder hangs on her sternpost, her deadwood run aft to it.
        /// </summary>
        public static SternGear? Of(ShipLayout layout, HullShape? shape)
        {
            return layout.Structure == null || shape == null || shape.TornAft ? null : new SternGear(layout.Structure, shape, !SailRig.UnderSail(layout));
        }

        /// <summary>The rudder, a slab of her bottom's paint between its foot and its head, and the propeller's shaft.</summary>
        public void Draw(MeshBuilder mesh)
        {
            int paint = (int)ShipPaint.HullBottom;
            Slab(mesh, paint, RudderFoot, RudderHead, (float)(RudderThickness * Scale * 0.5));
            if (Skeg.Count > 1)
            {
                float thick = (float)(SkegThickness * Scale * 0.5);
                Slab(mesh, paint, RudderFoot, Skeg, thick);
                mesh.Box(
                    paint,
                    Axes.Point(SoleFrom, RudderFoot - (SoleDepth * Scale), -thick),
                    Axes.Point(SkegAft + (Hub * Scale), RudderFoot, thick));
            }

            if (Screw > 0.0)
            {
                Vector3 hub = Axes.Point(HubAt.X, HubAt.Y, 0.0);
                Vector3 shell = Axes.Point(ShaftTo, HubAt.Y, 0.0);
                mesh.Rod((int)ShipPaint.Steel, hub, shell, (float)(Hub * Screw), 12);
            }
        }

        /// <summary>A plate on her centreline so thick either side, from a foot up to its head aft to fore (x, y): its two sides and round its outline.</summary>
        private static void Slab(MeshBuilder mesh, int paint, double foot, List<Vec2> head, float half)
        {
            Vector3 side = Axes.Point(new Vec3(0.0, 0.0, half));
            for (int index = 0; index + 1 < head.Count; index++)
            {
                Vec2 a = head[index];
                Vec2 b = head[index + 1];
                if (b.X - a.X <= 1e-4)
                {
                    continue;
                }

                Vector3 lowA = Axes.Point(a.X, foot, 0.0);
                Vector3 lowB = Axes.Point(b.X, foot, 0.0);
                Vector3 highA = Axes.Point(a.X, a.Y, 0.0);
                Vector3 highB = Axes.Point(b.X, b.Y, 0.0);
                foreach (Vector3 way in new[] { side, -side })
                {
                    mesh.Quad(paint, lowA + way, lowB + way, highB + way, highA + way, way.normalized);
                }
            }

            // Round its outline from its foot's after end, up its fore edge and back along its head.
            List<Vec2> ring = new List<Vec2> { new Vec2(head[0].X, foot), new Vec2(head[head.Count - 1].X, foot) };
            for (int index = head.Count - 1; index >= 0; index--)
            {
                ring.Add(head[index]);
            }

            for (int index = 0; index < ring.Count; index++)
            {
                Vec2 p = ring[index];
                Vec2 q = ring[(index + 1) % ring.Count];
                if ((q - p).Length() <= 1e-4)
                {
                    continue;
                }

                Vector3 a = Axes.Point(p.X, p.Y, 0.0);
                Vector3 b = Axes.Point(q.X, q.Y, 0.0);
                Vector3 outward = Axes.Point(new Vec3(q.Y - p.Y, p.X - q.X, 0.0)).normalized;
                mesh.Quad(paint, a - side, b - side, b + side, a + side, outward);
            }
        }

        /// <summary>The propeller on its hub, its boss tapering aft, at its scale.</summary>
        public void Dress(Fittings fittings)
        {
            if (Screw <= 0.0 || !fittings.Kit.Has(Propeller))
            {
                return;
            }

            Vector3 aft = Axes.Point(new Vec3(-1.0, 0.0, 0.0));
            Vector3 starboard = Axes.Point(new Vec3(0.0, 0.0, 1.0));
            Vector3 hub = Axes.Point(HubAt.X, HubAt.Y, 0.0);
            fittings.Add(Propeller, Fittings.Stand(hub, starboard, aft, Vector3.up, Vector3.one * (float)Screw), false);
        }

        /// <summary>Her rudder's head from fore aft over chord, at head or up under her bottom wherever that stands higher; level with her transom's foot aft of her.</summary>
        private void HangRudder(double fore, double chord, double head)
        {
            List<Vec2> under = new List<Vec2> { new Vec2(fore - chord, BottomAt(fore - chord)) };
            foreach (Vec2 point in _bottoms)
            {
                if (point.X > fore - chord && point.X < fore)
                {
                    under.Add(point);
                }
            }

            under.Add(new Vec2(fore, BottomAt(fore)));
            RudderHead.Clear();
            foreach (Vec2 point in under)
            {
                RudderHead.Add(new Vec2(point.X, Math.Max(point.Y, head)));
            }
        }

        /// <summary>The largest scale up to Scale that fits, found in FitSteps halvings; 0 for none of ScrewLeast or more.</summary>
        private double Largest(Func<double, bool> fits)
        {
            if (fits(Scale))
            {
                return Scale;
            }

            double low = 0.0;
            double high = Scale;
            for (int step = 0; step < FitSteps; step++)
            {
                double middle = (low + high) * 0.5;
                if (fits(middle))
                {
                    low = middle;
                }
                else
                {
                    high = middle;
                }
            }

            return low >= ScrewLeast ? low : 0.0;
        }

        /// <summary>Whether a propeller at screw times the steamer's, turning just forward of post, sweeps clear under her run over its boss's length.</summary>
        private bool Turns(double post, double screw)
        {
            return ClearTo(Sweep(screw)) >= post + (Hub * 3.5 * screw);
        }

        /// <summary>The hub of a propeller at screw times the steamer's turning aft of her sternpost, under her counter.</summary>
        private Vec2 AftOfPost(double screw)
        {
            return new Vec2(ClearTo(Sweep(screw)) - (Hub * 3.5 * screw), _keel + ((0.1 + BladeReach + Hub) * screw));
        }

        /// <summary>Whether a propeller aft of her sternpost turns clear of her: its blades forward of her transom.</summary>
        private bool UnderCounter(double screw)
        {
            return AftOfPost(screw).X - (BladeChord * screw) > _bottoms[0].X;
        }

        /// <summary>The top of the sweep of a propeller's blades at screw times the steamer's.</summary>
        private double Sweep(double screw)
        {
            return _keel + ((0.1 + (2.0 * (BladeReach + Hub))) * screw);
        }

        /// <summary>How far forward from her transom something under her standing up to top stays clear of her: where her bottom first comes down to that height.</summary>
        private double ClearTo(double top)
        {
            int count = _bottoms.Count;
            for (int step = 1; step < count; step++)
            {
                Vec2 near = _bottoms[step - 1];
                Vec2 far = _bottoms[step];
                if (far.Y >= top)
                {
                    continue;
                }

                if (near.Y <= top)
                {
                    return near.X;
                }

                return near.X + ((far.X - near.X) * (near.Y - top) / (near.Y - far.Y));
            }

            return _bottoms[count - 1].X;
        }

        /// <summary>Her bottom at x; aft of her transom, her transom's foot.</summary>
        private double BottomAt(double x)
        {
            for (int index = 1; index < _bottoms.Count; index++)
            {
                Vec2 aft = _bottoms[index - 1];
                Vec2 fore = _bottoms[index];
                if (x <= fore.X && fore.X > aft.X)
                {
                    return aft.Y + ((fore.Y - aft.Y) * Math.Clamp((x - aft.X) / (fore.X - aft.X), 0.0, 1.0));
                }
            }

            return _bottoms[_bottoms.Count - 1].Y;
        }
    }
}
