using System;
using System.Collections.Generic;
using SinkingShip.Core;
using SinkingShip.Core.Sinking;
using UnityEngine;

namespace SinkingShip.Game
{
    /// <summary>
    /// Her bower anchors and her keel bar, fitted to her drawn shell (HullShape) as the Godot
    /// game's SectionHull fits them, and never read for the match: an anchor housed in a hawse
    /// either side of her bow, HawseDown under her sheer there at her scale, lying against her
    /// plating (tools/models/anchors.py's, set down by Dress) where her bow is broad enough for
    /// the hawse and it stands over her waterline; a keel bar under her keel from where her
    /// run comes down to it to where her forefoot rises from it, in her bottom's paint (Draw).
    /// A piece torn at her fore end has no anchors, and one torn at either end no keel bar.
    /// </summary>
    public sealed class HullGear
    {
        public const string Anchor = "stowed_anchor";

        /// <summary>At the steamer's scale: how far under her sheer the hawse stands, its radius, and the keel bar's breadth and depth.</summary>
        public const double HawseDown = 1.6;
        public const double HawseRadius = 0.16;
        public const double BarBreadth = 0.16;
        public const double BarDepth = 0.12;

        /// <summary>How far either way along her and up her her plating's lie is read.</summary>
        private const double Step = 0.1;

        /// <summary>Two heights this close are one.</summary>
        private const double Level = 1e-3;

        private readonly HullShape _shape;
        private readonly ShipStructure _structure;
        private readonly double _scale;
        private readonly List<Vec2> _bottoms = new List<Vec2>();

        public HullGear(ShipStructure structure, HullShape shape)
        {
            _structure = structure;
            _shape = shape;
            _scale = Math.Max(1.0, (structure.WaterlineY - structure.KeelY) / SternGear.ScaleDraft);
            for (int station = 0; station < shape.Stations.Count; station++)
            {
                _bottoms.Add(new Vec2(shape.Stations[station], Math.Min(shape.Lines[0][station][0].Y, shape.Lines[1][station][0].Y)));
            }
        }

        /// <summary>Her gear, for a layout with sections to loft; null for one without.</summary>
        public static HullGear? Of(ShipLayout layout, HullShape? shape)
        {
            return layout.Structure == null || shape == null ? null : new HullGear(layout.Structure, shape);
        }

        /// <summary>The keel bar, a box of her bottom's paint under her keel, where she is whole at both ends.</summary>
        public void Draw(MeshBuilder mesh)
        {
            if (_shape.TornAft || _shape.TornFore)
            {
                return;
            }

            double keel = _structure.KeelY;
            double from = ClearTo(keel + Level, false);
            double to = ClearTo(keel + Level, true);
            if (to - from <= Level)
            {
                return;
            }

            double half = BarBreadth * _scale * 0.5;
            Vector3 a = Axes.Point(from, keel - (BarDepth * _scale), -half);
            Vector3 b = Axes.Point(to, keel + Level, half);
            mesh.Box((int)ShipPaint.HullBottom, Vector3.Min(a, b), Vector3.Max(a, b));
        }

        /// <summary>An anchor housed in a hawse either side of her bow, where her bow has room for one over her waterline.</summary>
        public void Dress(Fittings fittings)
        {
            if (_shape.TornFore || !fittings.Kit.Has(Anchor) || _structure.Sections.Count == 0)
            {
                return;
            }

            HullSection last = _structure.Sections[_structure.Sections.Count - 1];
            double x = last.X - (last.Length * 0.5);
            int station = _shape.Stations.Count - 2;
            for (int way = -1; way <= 1; way += 2)
            {
                Vec2[] line = _shape.Lines[way > 0 ? 0 : 1][Math.Max(0, station)];
                double y = line[line.Length - 1].Y - (HawseDown * _scale);
                double breadth = _shape.Breadth(x, y, way);
                if (double.IsNaN(breadth) || breadth < HawseRadius * _scale * 2.0 || y < _structure.WaterlineY)
                {
                    continue;
                }

                // The way her plating faces there, from how her breadth changes along her and up her.
                double along = Slope(_shape.Breadth(x + Step, y, way), _shape.Breadth(x - Step, y, way));
                double upward = Slope(_shape.Breadth(x, y + Step, way), _shape.Breadth(x, y - Step, way));
                Vector3 outward = Axes.Point(new Vec3(-along, -upward, way)).normalized;
                Vector3 up = (Vector3.up - (outward * Vector3.Dot(outward, Vector3.up))).normalized;
                Vector3 across = Vector3.Cross(outward, up);
                Vector3 at = Axes.Point(x, y, way * breadth);
                fittings.Add(Anchor, Fittings.Stand(at, across, outward, up, Vector3.one * (float)_scale), false);
            }
        }

        /// <summary>How fast her breadth grows over twice Step, from the breadth ahead of a point (or over it) and behind it (or under it); 0 where either is past her.</summary>
        private static double Slope(double ahead, double behind)
        {
            return double.IsNaN(ahead) || double.IsNaN(behind) ? 0.0 : (ahead - behind) / (2.0 * Step);
        }

        /// <summary>
        /// How far along her something under her standing up to top stays clear of her: walking
        /// forward from her transom — or aft from her stem, fromStem — to where her bottom first
        /// comes down to that height.
        /// </summary>
        private double ClearTo(double top, bool fromStem)
        {
            int count = _bottoms.Count;
            for (int step = 1; step < count; step++)
            {
                Vec2 near = _bottoms[fromStem ? count - step : step - 1];
                Vec2 far = _bottoms[fromStem ? count - 1 - step : step];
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

            return _bottoms[fromStem ? 0 : count - 1].X;
        }
    }
}
