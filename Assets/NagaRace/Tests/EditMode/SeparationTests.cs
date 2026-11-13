using System;
using System.Collections.Generic;
using NagaRace.Domain.Characters;
using NagaRace.Domain.Race;
using NUnit.Framework;

namespace NagaRace.Tests.EditMode
{
    /// <summary>葉っぱ同士の当たり判定（04 §6）。体（横幅×長さ）が重なったまま流れないこと。</summary>
    public sealed class SeparationTests
    {
        /// <summary>押し離しきれない端数として許す重なり（m）。</summary>
        private const double Tolerance = 0.05;

        [Test]
        public void 全コースでレース中に葉っぱ同士が重ならない()
        {
            var lane = TestData.Balance.Lane;
            var failures = new List<string>();
            foreach (var courseId in TestData.CourseIds)
            {
                for (ulong seed = 1; seed <= 3; seed++)
                {
                    var sim = new RaceSimulator(TestData.Course(courseId), MixedEntrants(), RaceConditions.Default, TestData.Balance, seed);
                    int overlaps = 0;
                    string first = null;
                    while (!sim.IsFinished)
                    {
                        sim.Step();
                        var racers = sim.Racers;
                        for (int i = 0; i < racers.Count; i++)
                        {
                            for (int j = i + 1; j < racers.Count; j++)
                            {
                                var a = racers[i];
                                var b = racers[j];
                                if (a.IsOut || b.IsOut || a.Segment != b.Segment) continue;
                                // Segment の入口で下げきれない場合（前の Segment へは戻さない）は除く
                                if (Math.Min(a.Offset, b.Offset) <= 0) continue;
                                double dz = Math.Abs(a.Offset - b.Offset);
                                double half = Math.Max(0, (a.Segment.Width - lane.RacerWidthMeters) / 2.0);
                                double dx = Math.Abs(a.Lateral - b.Lateral) * half;
                                if (dz < lane.RacerLengthMeters - Tolerance && dx < lane.RacerWidthMeters - Tolerance)
                                {
                                    overlaps++;
                                    first = first ?? $"tick {sim.Tick} #{i}-#{j} dz={dz:0.00} dx={dx:0.00}";
                                }
                            }
                        }
                    }

                    if (overlaps > 0) failures.Add($"{courseId} seed {seed}: {overlaps} 回（最初: {first}）");
                }
            }

            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

        [Test]
        public void 当たり判定を入れても同Seedなら同じ結果になる()
        {
            var a = TestData.Run(TestData.StandardCourse, MixedEntrants(), 42);
            var b = TestData.Run(TestData.StandardCourse, MixedEntrants(), 42);
            Assert.AreEqual(a.TotalTicks, b.TotalTicks);
            for (int i = 0; i < a.Placings.Count; i++)
            {
                Assert.AreEqual(a.Placings[i].EntrantId, b.Placings[i].EntrantId);
                Assert.AreEqual(a.Placings[i].FinishTimeSeconds, b.Placings[i].FinishTimeSeconds);
            }
        }

        /// <summary>能力に差をつけて、追い抜き・詰まりが起きるようにした8体。</summary>
        private static List<RaceEntrant> MixedEntrants()
        {
            var list = new List<RaceEntrant>(8);
            for (int i = 0; i < 8; i++)
            {
                list.Add(new RaceEntrant($"e{i}", $"e{i}", "test", CharacterStats.Uniform(40 + i * 7)));
            }

            return list;
        }
    }
}
