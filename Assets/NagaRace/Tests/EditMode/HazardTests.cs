using System.Collections.Generic;
using System.IO;
using System.Linq;
using NagaRace.Domain.Characters;
using NagaRace.Domain.Race;
using NagaRace.Infrastructure.Config;
using NagaRace.Infrastructure.Data;
using NUnit.Framework;

namespace NagaRace.Tests.EditMode
{
    /// <summary>
    /// 2026-11-18 の仕様追加: コースの邪魔物（流木・水草）と、悪葉っぱの「いが落とし」（04 §5.2, §10）。
    /// </summary>
    public class HazardTests
    {
        /// <summary>まっすぐな川（コースの検証のため rapid。荒れは 0）。hazards に邪魔物の JSON を入れる。</summary>
        private static RaceCourse Course(string hazards)
        {
            string json = @"{
  ""id"": ""t_hazard"", ""name"": ""邪魔物の試験"",
  ""segments"": [
    {""id"": ""s1"", ""length"": 600, ""baseFlowSpeed"": 25, ""waterDepth"": 0.4, ""roughness"": 0.0, ""danger"": 1, ""width"": 20, ""tags"": [""rapid""],
     ""flow"": {""core"": [0, 0], ""coreWidth"": 0.5, ""coreBoost"": 0.0, ""bankWidth"": 0.3, ""bankSlow"": 0.0, ""hazards"": [" + hazards + @"]},
     ""next"": []}
  ]
}";
            return JsonCourseParser.Parse(json);
        }

        /// <summary>1体だけ（進路は自分で。何も押さないのでまっすぐ進む）で流す。</summary>
        private static RaceSimulator Solo(RaceCourse course)
        {
            var player = new RaceEntrant("p", "p", "test", CharacterStats.Uniform(60)).AsPlayer().WithManualSteer(true);
            var sim = new RaceSimulator(course, new List<RaceEntrant> { player }, RaceConditions.Default, TestData.Balance, 1);
            sim.RunToEnd();
            return sim;
        }

        [Test]
        public void 流木にぶつかると遅くなる()
        {
            var clear = Solo(Course(@"{""kind"": ""weed"", ""lateral"": 0.9, ""width"": 0.5, ""at"": 590, ""length"": 2}")).Racers[0];
            var hit = Solo(Course(@"{""kind"": ""log"", ""lateral"": 0, ""width"": 30, ""at"": 300, ""length"": 1.2}"));
            var me = hit.Racers[0];
            TestContext.WriteLine($"流木なし {clear.FinishTimeSeconds:0.00}秒 / 流木あり {me.FinishTimeSeconds:0.00}秒");
            Assert.That(me.HazardHits, Is.EqualTo(1));
            Assert.Greater(me.FinishTimeSeconds, clear.FinishTimeSeconds + 0.2);
            var e = hit.Events.Single(x => x.Type == RaceEventType.HazardHit);
            Assert.That((HazardKind)(int)e.Value, Is.EqualTo(HazardKind.Log));
            // 流木そのものは傷をつけない（当たった Tick に耐久が減っていない）
            Assert.That(hit.Events.Any(x => x.Type == RaceEventType.DamageStageDown && x.Tick == e.Tick), Is.False, "流木で傷がついている");
        }

        [Test]
        public void 水草の茂みの中は遅い()
        {
            var clear = Solo(Course(@"{""kind"": ""weed"", ""lateral"": 0.9, ""width"": 0.5, ""at"": 590, ""length"": 2}")).Racers[0];
            var weed = Solo(Course(@"{""kind"": ""weed"", ""lateral"": 0, ""width"": 30, ""at"": 200, ""length"": 60}")).Racers[0];
            TestContext.WriteLine($"水草なし {clear.FinishTimeSeconds:0.00}秒 / 水草あり {weed.FinishTimeSeconds:0.00}秒");
            Assert.That(weed.HazardHits, Is.EqualTo(1));
            Assert.Greater(weed.FinishTimeSeconds, clear.FinishTimeSeconds + 0.3);
        }

        [Test]
        public void 位置取りAIは流木を避ける()
        {
            var course = Course(@"{""kind"": ""log"", ""lateral"": 0, ""width"": 3, ""at"": 200, ""length"": 1.2}, {""kind"": ""log"", ""lateral"": 0.5, ""width"": 3, ""at"": 400, ""length"": 1.2}");
            var careless = JsonBalanceParser.Parse(File.ReadAllText("Assets/NagaRace/Config/game_balance_defaults.json"));
            careless.Flow.HazardPenalty = 0;
            int Hits(NagaRace.Domain.Balance.BalanceConfig balance)
            {
                int hits = 0;
                for (ulong seed = 1; seed <= 20; seed++)
                {
                    var sim = new RaceSimulator(course, TestData.UniformEntrants(), RaceConditions.Default, balance, seed);
                    sim.RunToEnd();
                    hits += sim.Racers.Sum(r => r.HazardHits);
                }

                return hits;
            }

            int avoid = Hits(TestData.Balance);
            int ignore = Hits(careless);
            TestContext.WriteLine($"20レース・8体で流木に当たった回数: 避ける {avoid} / 避けない {ignore}");
            Assert.Less(avoid, ignore);
        }

        // ---------------- 川に浮かぶ物（2026-11-27） ----------------

        [Test]
        public void 花いかだに触れると速くなる()
        {
            var clear = Solo(Course(@"{""kind"": ""weed"", ""lateral"": 0.9, ""width"": 0.5, ""at"": 590, ""length"": 2}")).Racers[0];
            var sim = Solo(Course(@"{""kind"": ""blossom"", ""lateral"": 0, ""width"": 30, ""at"": 200, ""length"": 1.8}"));
            var me = sim.Racers[0];
            TestContext.WriteLine($"花いかだなし {clear.FinishTimeSeconds:0.00}秒 / あり {me.FinishTimeSeconds:0.00}秒");
            Assert.That(me.BlossomHits, Is.EqualTo(1));
            Assert.Less(me.FinishTimeSeconds, clear.FinishTimeSeconds);
            var e = sim.Events.Single(x => x.Type == RaceEventType.HazardHit);
            Assert.That((HazardKind)(int)e.Value, Is.EqualTo(HazardKind.Blossom));
        }

        [Test]
        public void 泥のにごりの中は少し遅い_水草よりは軽い()
        {
            var clear = Solo(Course(@"{""kind"": ""weed"", ""lateral"": 0.9, ""width"": 0.5, ""at"": 590, ""length"": 2}")).Racers[0];
            var mud = Solo(Course(@"{""kind"": ""mud"", ""lateral"": 0, ""width"": 30, ""at"": 200, ""length"": 60}")).Racers[0];
            var weed = Solo(Course(@"{""kind"": ""weed"", ""lateral"": 0, ""width"": 30, ""at"": 200, ""length"": 60}")).Racers[0];
            TestContext.WriteLine($"なし {clear.FinishTimeSeconds:0.00}秒 / 泥 {mud.FinishTimeSeconds:0.00}秒 / 水草 {weed.FinishTimeSeconds:0.00}秒");
            Assert.Greater(mud.FinishTimeSeconds, clear.FinishTimeSeconds + 0.1);
            Assert.Less(mud.FinishTimeSeconds, weed.FinishTimeSeconds);
        }

        [Test]
        public void 位置取りAIは花いかだを狙う()
        {
            var course = Course(@"{""kind"": ""blossom"", ""lateral"": 0.5, ""width"": 1.8, ""at"": 200, ""length"": 1.8}, {""kind"": ""blossom"", ""lateral"": -0.5, ""width"": 1.8, ""at"": 400, ""length"": 1.8}");
            var indifferent = JsonBalanceParser.Parse(File.ReadAllText("Assets/NagaRace/Config/game_balance_defaults.json"));
            indifferent.Flow.BlossomAttraction = 0;
            int Hits(NagaRace.Domain.Balance.BalanceConfig balance)
            {
                int hits = 0;
                for (ulong seed = 1; seed <= 20; seed++)
                {
                    var sim = new RaceSimulator(course, TestData.UniformEntrants(), RaceConditions.Default, balance, seed);
                    sim.RunToEnd();
                    hits += sim.Racers.Sum(r => r.BlossomHits);
                }

                return hits;
            }

            int seek = Hits(TestData.Balance);
            int ignore = Hits(indifferent);
            TestContext.WriteLine($"20レース・8体で花いかだに触れた回数: 狙う {seek} / 狙わない {ignore}");
            Assert.Greater(seek, ignore);
        }

        [Test]
        public void すぐ前の相手の後ろにつくとスリップストリームの出来事が出る()
        {
            int events = 0;
            for (ulong seed = 1; seed <= 10; seed++)
            {
                var result = TestData.Run("test_straight", TestData.UniformEntrants(), seed);
                foreach (var e in result.Events.Where(x => x.Type == RaceEventType.Slipstream))
                {
                    events++;
                    Assert.That(e.OtherIndex, Is.GreaterThanOrEqualTo(0), "前の相手が入っていない");
                    Assert.AreNotEqual(e.EntrantIndex, e.OtherIndex);
                }
            }

            TestContext.WriteLine($"10レースでスリップストリーム {events} 回");
            Assert.Greater(events, 0);
        }

        [Test]
        public void 本番コースには花いかだと泥のにごりがある()
        {
            foreach (var id in new[] { "togeshita", "kotogawa", "minatooka", "nakatsumiyako", "otomiyako", "most_higher_river" })
            {
                var all = TestData.Course(id).Segments.SelectMany(s => s.Flow.Hazards).ToList();
                Assert.That(all.Any(h => h.Kind == HazardKind.Blossom), $"{id} に花いかだがない");
                Assert.That(all.Any(h => h.Kind == HazardKind.Mud), $"{id} に泥のにごりがない");
            }
        }

        // ---------------- いが落とし ----------------

        private static List<RaceEntrant> WithObstructor()
        {
            var entrants = TestData.UniformEntrants();
            // 前を行く悪葉っぱ（能力を高くして前に出す）
            entrants[1] = new RaceEntrant("bad", "わるば", "bad_leaf", CharacterStats.Uniform(80));
            return entrants;
        }

        [Test]
        public void 悪葉っぱはいがを落とし_後ろの葉っぱが当たると遅くなる()
        {
            int drops = 0, hits = 0;
            for (ulong seed = 1; seed <= 15; seed++)
            {
                var result = TestData.Run("test_straight", WithObstructor(), seed);
                drops += result.Events.Count(e => e.Type == RaceEventType.SkillUsed && (ObstructionSkill)(int)e.Value == ObstructionSkill.Drop);
                foreach (var e in result.Events.Where(e => e.Type == RaceEventType.ItemHit))
                {
                    hits++;
                    Assert.AreNotEqual(e.EntrantIndex, e.OtherIndex, "落とした本人が当たっている");
                }

                Assert.That(result.Placings.Any(p => p.Lost), Is.False, "妨害でロストしている");
            }

            TestContext.WriteLine($"15レースで いが {drops} 個 / 当たった {hits} 回");
            Assert.Greater(drops, 0);
            Assert.Greater(hits, 0);
        }

        [Test]
        public void いが落としがあっても同じSeedなら同じレースになる()
        {
            var a = TestData.Run("test_straight", WithObstructor(), 4);
            var b = TestData.Run("test_straight", WithObstructor(), 4);
            CollectionAssert.AreEqual(a.Events, b.Events);
        }

        [Test]
        public void 本番コースのJSONで邪魔物が読める()
        {
            var course = TestData.Course("kotogawa");
            var all = course.Segments.SelectMany(s => s.Flow.Hazards).ToList();
            Assert.That(all.Any(h => h.Kind == HazardKind.Log));
            Assert.That(all.Any(h => h.Kind == HazardKind.Weed));
        }
    }
}
