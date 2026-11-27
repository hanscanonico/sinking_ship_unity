using System;
using System.Collections.Generic;
using NUnit.Framework;
using SinkingShip.Core.Sinking;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Ported from the Godot tests/unit/core/test_outcome_classifier.gd, test for test.
    /// Outcomes are labels read off a finished timeline (§5b.4): every label from a timeline
    /// made by hand — her leans at a few seconds, how it ends, the events it carries — so
    /// each is the classifier's reading alone, no physics behind it.
    /// </summary>
    public class OutcomeClassifierTests
    {
        [Test]
        public void LeansAreReadAsTheScheduleReadsThem()
        {
            SinkTimeline timeline = Timeline(new[] { new[] { 0.0, 12.0, -7.0 } }, SinkTimeline.TimelineEnd.Afloat);
            double[] leans = OutcomeClassifier.LeansAt(timeline, 0);
            Assert.That(leans[0], Is.EqualTo(12.0).Within(1e-4), "trim, bow down");
            Assert.That(leans[1], Is.EqualTo(-7.0).Within(1e-4), "heel, port down");
        }

        [Test]
        public void AHullStillAfloatSurvives()
        {
            SinkTimeline still = Timeline(
                new[] { new[] { 0.0, 0.0, 0.0 }, new[] { 900.0, 1.0, 4.0 } }, SinkTimeline.TimelineEnd.Afloat);
            Assert.That(OutcomeClassifier.Labels(still), Is.EqualTo(new[] { OutcomeClassifier.Outcome.Afloat }));
            SinkTimeline capped = Timeline(
                new[] { new[] { 0.0, 0.0, 0.0 }, new[] { 19800.0, 3.0, 2.0 } }, SinkTimeline.TimelineEnd.Capped);
            Assert.That(
                OutcomeClassifier.Labels(capped), Is.EqualTo(new[] { OutcomeClassifier.Outcome.Afloat }), "afloat at the cap");
        }

        [Test]
        public void SheFoundersByTheEndSheGoesWith()
        {
            SinkTimeline head = Timeline(
                new[] { new[] { 0.0, 0.0, 0.0 }, new[] { 900.0, 31.0, 5.0 } }, SinkTimeline.TimelineEnd.Gone);
            Assert.That(
                OutcomeClassifier.Labels(head),
                Is.EqualTo(new[] { OutcomeClassifier.Outcome.ByTheHead, OutcomeClassifier.Outcome.Fast }));
            SinkTimeline stern = Timeline(
                new[] { new[] { 0.0, 0.0, 0.0 }, new[] { 5000.0, -42.0, -3.0 } }, SinkTimeline.TimelineEnd.Gone);
            Assert.That(
                OutcomeClassifier.Labels(stern), Is.EqualTo(new[] { OutcomeClassifier.Outcome.ByTheStern }), "and slow");
            SinkTimeline side = Timeline(
                new[] { new[] { 0.0, 0.0, 0.0 }, new[] { 2950.0, 2.0, 5.0 }, new[] { 3000.0, 8.0, 64.0 } },
                SinkTimeline.TimelineEnd.Gone);
            Assert.That(OutcomeClassifier.Labels(side), Is.EqualTo(new[] { OutcomeClassifier.Outcome.OntoHerSide }));
        }

        [Test]
        public void AFastSinkingIsGoneWithinTwentyMinutes()
        {
            SinkTimeline onTheMark = Timeline(
                new[] { new[] { 0.0, 0.0, 0.0 }, new[] { 1200.0, 20.0, 0.0 } }, SinkTimeline.TimelineEnd.Gone);
            Assert.That(OutcomeClassifier.Labels(onTheMark), Does.Contain(OutcomeClassifier.Outcome.Fast), "at 20 min");
            SinkTimeline past = Timeline(
                new[] { new[] { 0.0, 0.0, 0.0 }, new[] { 1201.0, 20.0, 0.0 } }, SinkTimeline.TimelineEnd.Gone);
            Assert.That(
                OutcomeClassifier.Labels(past), Does.Not.Contain(OutcomeClassifier.Outcome.Fast), "a second past it");
        }

        [Test]
        public void RollingPastHerBeamEndsCapsizesHer()
        {
            double[][] rows =
            {
                new[] { 0.0, 0.0, 0.0 }, new[] { 290.0, 0.0, 2.0 }, new[] { 300.0, 2.0, 60.0 },
                new[] { 330.0, 4.0, 130.0 }, new[] { 400.0, 5.0, 170.0 },
            };
            List<OutcomeClassifier.Outcome> labels = OutcomeClassifier.Labels(Timeline(rows, SinkTimeline.TimelineEnd.Gone));
            Assert.That(
                labels,
                Is.EqualTo(
                    new[]
                    {
                        OutcomeClassifier.Outcome.OntoHerSide, OutcomeClassifier.Outcome.Capsized,
                        OutcomeClassifier.Outcome.Fast,
                    }));

            // Capped floating bottom up: held up by the air she trapped, still leaking (§5b.1) —
            // not a survival a match keeps, but its own label.
            SinkTimeline afloat = Timeline(
                new[] { new[] { 0.0, 0.0, 0.0 }, new[] { 300.0, 0.0, -150.0 } }, SinkTimeline.TimelineEnd.Capped);
            Assert.That(
                OutcomeClassifier.Labels(afloat),
                Is.EqualTo(new[] { OutcomeClassifier.Outcome.Capsized, OutcomeClassifier.Outcome.AfloatUpsideDown }),
                "upside down");
        }

        [Test]
        public void AHeavyListLastsFiveMinutesAfloat()
        {
            // 0 → 20° over 100 s, held, back to 0 over 100 s: listed 15° or more from 75 s to 525 s.
            double[][] longer =
            {
                new[] { 0.0, 0.0, 0.0 }, new[] { 100.0, 0.0, -20.0 }, new[] { 500.0, 0.0, -20.0 },
                new[] { 600.0, 0.0, 0.0 }, new[] { 5000.0, 25.0, 0.0 },
            };
            Assert.That(
                OutcomeClassifier.Labels(Timeline(longer, SinkTimeline.TimelineEnd.Gone)),
                Is.EqualTo(new[] { OutcomeClassifier.Outcome.ByTheHead, OutcomeClassifier.Outcome.HeavyList }));
            double[][] shorter =
            {
                new[] { 0.0, 0.0, 0.0 }, new[] { 100.0, 0.0, 20.0 }, new[] { 300.0, 0.0, 20.0 },
                new[] { 400.0, 0.0, 0.0 }, new[] { 5000.0, 25.0, 0.0 },
            };
            Assert.That(
                OutcomeClassifier.Labels(Timeline(shorter, SinkTimeline.TimelineEnd.Gone)),
                Is.EqualTo(new[] { OutcomeClassifier.Outcome.ByTheHead }),
                "250 s listed is no heavy list");

            // Listed only as she goes: not afloat.
            double[][] going = { new[] { 0.0, 0.0, 0.0 }, new[] { 1000.0, 0.0, 2.0 }, new[] { 1400.0, 10.0, 20.0 } };
            Assert.That(
                OutcomeClassifier.Labels(Timeline(going, SinkTimeline.TimelineEnd.Gone)),
                Does.Not.Contain(OutcomeClassifier.Outcome.HeavyList),
                "a list she goes with is no heavy list afloat");
        }

        [Test]
        public void ASidesBoatsAreUselessAsTheTimelineSays()
        {
            List<SinkTimeline.Event> events = new List<SinkTimeline.Event>
            {
                new SinkTimeline.Event(400.0, SinkTimeline.EventKind.BoatsUseless, "port"),
                new SinkTimeline.Event(900.0, SinkTimeline.EventKind.BoatsUseless, "starboard"),
            };
            double[][] rows = { new[] { 0.0, 0.0, 0.0 }, new[] { 900.0, 0.0, 18.0 }, new[] { 1500.0, 30.0, 18.0 } };
            List<OutcomeClassifier.Outcome> labels = OutcomeClassifier.Labels(
                Timeline(rows, SinkTimeline.TimelineEnd.Gone, events));
            Assert.That(
                labels,
                Is.EqualTo(
                    new[]
                    {
                        OutcomeClassifier.Outcome.ByTheHead, OutcomeClassifier.Outcome.HeavyList,
                        OutcomeClassifier.Outcome.PortBoatsUseless, OutcomeClassifier.Outcome.StarboardBoatsUseless,
                    }));
            Assert.That(
                OutcomeClassifier.Told(labels),
                Is.EqualTo("founders by the head · heavy list · port boats useless · starboard boats useless"));
        }

        [Test]
        public void AHullStoodOnEndHasNoList()
        {
            // On end by the head, she turns about her length as she goes: no capsize, no list.
            double[][] rows =
            {
                new[] { 0.0, 0.0, 0.0 }, new[] { 3000.0, 30.0, 4.0 }, new[] { 3060.0, 70.0, 60.0 },
                new[] { 3100.0, 85.0, 140.0 }, new[] { 3400.0, 89.0, -170.0 },
            };
            Assert.That(
                OutcomeClassifier.Labels(Timeline(rows, SinkTimeline.TimelineEnd.Gone)),
                Is.EqualTo(new[] { OutcomeClassifier.Outcome.ByTheHead }));
        }

        /// <summary>
        /// A timeline by hand: rows of [seconds, trim_deg, heel_deg], ending as end — gone at
        /// the last row's second, when Gone — carrying events. Her turn at a row is the Godot
        /// test's Basis(BACK, -trim) * Basis(RIGHT, heel), written out row by row.
        /// </summary>
        private static SinkTimeline Timeline(
            double[][] rows, SinkTimeline.TimelineEnd end, List<SinkTimeline.Event>? events = null)
        {
            SinkTimeline made = new SinkTimeline();
            foreach (double[] row in rows)
            {
                made.Times.Add(row[0]);
                made.Seas.Add(0.0);
                double trim = -row[1] * Math.PI / 180.0;
                double heel = row[2] * Math.PI / 180.0;
                double ct = Math.Cos(trim);
                double st = Math.Sin(trim);
                double ch = Math.Cos(heel);
                double sh = Math.Sin(heel);

                // About z by trim: rows (ct, -st, 0), (st, ct, 0), (0, 0, 1); about x by heel:
                // rows (1, 0, 0), (0, ch, -sh), (0, sh, ch). Their product, row-major.
                made.Rotations.AddRange(new[] { ct, -st * ch, st * sh, st, ct * ch, -ct * sh, 0.0, sh, ch });
            }

            made.End = end;
            made.Events = events ?? new List<SinkTimeline.Event>();
            if (end == SinkTimeline.TimelineEnd.Gone)
            {
                made.GoneAt = rows[rows.Length - 1][0];
            }

            return made;
        }
    }
}
