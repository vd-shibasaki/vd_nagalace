using System.Collections.Generic;
using System.Linq;
using NagaRace.Domain.Characters;
using NagaRace.Domain.Race;
using NUnit.Framework;

namespace NagaRace.Tests.EditMode
{
    /// <summary>【Q-31】引き上げ（10 C-06・C-07）と【Q-10】傷みの段階。</summary>
    public class PullOutTests
    {
        private const int Player = 0;
        private const string DangerousCourse = "test_rapid";

        private static RaceEntrant PlayerWith(int durability)
        {
            return new RaceEntrant("player", "player", "test", CharacterStats.Uniform(60), isPlayer: true).WithCondition(durability, 100, 60);
        }

        /// <summary>炉を酷使しながら走り、pullOutTick で引き上げる（-1 なら引き上げない）。</summary>
        private static RaceSimulator Run(ulong seed, int pullOutTick, int durability = 45, IReadOnlyList<RaceInput> replay = null)
        {
            var entrants = TestData.UniformEntrants();
            entrants[Player] = PlayerWith(durability);
            var sim = new RaceSimulator(TestData.Course(DangerousCourse), entrants, RaceConditions.Default, TestData.Balance, seed);
            var me = sim.Racers[Player];
            while (!sim.IsFinished)
            {
                int next = sim.Tick + 1;
                if (replay != null)
                {
                    foreach (var input in replay.Where(i => i.Tick == next)) sim.SubmitInput(input.EntrantIndex, input.Type, input.Value);
                }
                else if (!me.IsOut)
                {
                    if (next == pullOutTick) sim.SubmitInput(Player, RaceInputType.PullOut);
                    else if (sim.CanActivateFurnace(Player) && me.Progress > 0.05) sim.SubmitInput(Player, RaceInputType.FurnaceActivate);
                }

                sim.Step();
            }

            return sim;
        }

        [Test]
        public void C06_引き上げた次のTickから競走中止になり以後のダメージとLostは起きない()
        {
            int checkedRaces = 0;
            // 炉が止まる故障は競走中止になるため（04 §8.4）、引き上げる前に中止するレースもある。多めに走らせる
            for (ulong seed = 1; seed <= 80; seed++)
            {
                const int pullTick = 300;
                var sim = Run(seed, pullTick);
                var me = sim.Racers[Player];
                // 引き上げる前にリタイア・ロストしたレースは対象外
                var pulled = sim.Events.FirstOrDefault(e => e.Type == RaceEventType.PulledOut && e.EntrantIndex == Player);
                if (!me.IsPulledOut) continue;
                checkedRaces++;
                Assert.AreEqual(pullTick, pulled.Tick, "長押しが完了した次の Tick（入力を送った Tick）で競走中止になる");
                Assert.IsFalse(sim.Events.Any(e => e.EntrantIndex == Player && e.Tick > pullTick &&
                    (e.Type == RaceEventType.DurabilityDamaged || e.Type == RaceEventType.Lost || e.Type == RaceEventType.FurnaceFailureOccurred || e.Type == RaceEventType.Retire)),
                    $"seed {seed}: 引き上げた後にダメージ・故障・Lost が起きた");
                var placing = sim.BuildResult().PlacingOf(Player);
                Assert.IsTrue(placing.PulledOut);
                Assert.IsFalse(placing.Finished);
                Assert.IsFalse(placing.Lost);
                Assert.AreEqual(8, placing.Rank, "引き上げはリタイアのさらに後ろ");
                Assert.AreEqual("競走中止", placing.FormatTime());
            }

            Assert.Greater(checkedRaces, 20);
        }

        [Test]
        public void C06_同じSeedと同じ入力なら引き上げを含めて結果が同じ()
        {
            // 引き上げる前に故障で競走中止にならなかった Seed を使う
            ulong seed = 7;
            var first = Run(seed, 250);
            while (!first.Racers[Player].IsPulledOut && seed < 40) first = Run(++seed, 250);
            var result = first.BuildResult();
            Assert.IsTrue(result.Inputs.Any(i => i.Type == RaceInputType.PullOut && i.Tick == 250), "引き上げの Tick が入力に記録される");

            // 記録した入力だけでもう一度走らせる（リプレイ）
            var replay = Run(seed, -1, replay: result.Inputs);
            Assert.AreEqual(first.Events.Count, replay.Events.Count);
            Assert.IsTrue(first.Events.SequenceEqual(replay.Events));
            Assert.IsTrue(result.Placings.Select(p => p.EntrantId).SequenceEqual(replay.BuildResult().Placings.Select(p => p.EntrantId)));
        }

        [Test]
        public void C07_NPCとおまかせ炉は引き上げない()
        {
            for (ulong seed = 1; seed <= 30; seed++)
            {
                var entrants = TestData.UniformEntrants();
                entrants[Player] = new RaceEntrant("player", "player", "test", CharacterStats.Uniform(60), isPlayer: true, autoFurnace: true).WithCondition(20, 100, 90);
                var result = new RaceSimulator(TestData.Course(DangerousCourse), entrants, RaceConditions.Default, TestData.Balance, seed).RunToEnd();
                Assert.IsFalse(result.Placings.Any(p => p.PulledOut), $"seed {seed}");
            }
        }

        [Test]
        public void C07_引き上げの代償は着順なしと調子1段階ダウンで戦績に競走中止が残る()
        {
            var sim = Run(3, 200);
            var placing = sim.BuildResult().PlacingOf(Player);
            Assume.That(placing.PulledOut, "引き上げる前に事故が起きた");

            var character = new CharacterState("player", "player", "maple", CharacterStats.Uniform(60), FurnaceStats.Uniform(50), null, Personality.Normal)
            {
                Condition = Condition.Good,
            };
            var report = RaceAftermath.Apply(character, placing, DangerousCourse, 10, TestData.Balance);
            Assert.IsTrue(report.PulledOut);
            Assert.AreEqual(Condition.Good, report.ConditionBefore);
            Assert.AreEqual(Condition.Normal, character.Condition, "調子が1段階下がる");
            Assert.AreEqual(1, character.Record.PulledOuts);
            Assert.AreEqual(0, character.Record.Wins);
            Assert.AreEqual(0, character.Record.Retirements, "リタイアとは別に数える");
            Assert.IsTrue(character.Record.History.Single().PulledOut);
        }

        [Test]
        public void Q10_傷みの段階は耐久の帯70_40_20_10で決まる()
        {
            var d = TestData.Balance.Durability;
            Assert.AreEqual(DamageStage.Healthy, DamageStages.Of(70, d));
            Assert.AreEqual(DamageStage.Scratched, DamageStages.Of(69.9, d));
            Assert.AreEqual(DamageStage.Scratched, DamageStages.Of(40, d));
            Assert.AreEqual(DamageStage.Damaged, DamageStages.Of(39, d));
            Assert.AreEqual(DamageStage.Damaged, DamageStages.Of(20, d));
            Assert.AreEqual(DamageStage.Battered, DamageStages.Of(19, d));
            Assert.AreEqual(DamageStage.Battered, DamageStages.Of(10, d));
            Assert.AreEqual(DamageStage.Critical, DamageStages.Of(9.9, d));
        }

        [Test]
        public void Q10_傷みの段階が下がった瞬間にイベントが出る()
        {
            int seen = 0;
            for (ulong seed = 1; seed <= 40; seed++)
            {
                var sim = Run(seed, -1, durability: 72);
                var me = sim.Racers[Player];
                var downs = sim.Events.Where(e => e.Type == RaceEventType.DamageStageDown && e.EntrantIndex == Player).ToList();
                seen += downs.Count;
                int previous = (int)DamageStage.Healthy;
                foreach (var e in downs)
                {
                    Assert.AreEqual(previous, e.OtherIndex, "前の段階");
                    Assert.Greater((int)e.Value, previous, "段階は下がる向きにだけ進む");
                    previous = (int)e.Value;
                }

                Assert.AreEqual(DamageStages.Of(me.CurrentDurability, TestData.Balance.Durability), me.DamageStage, $"seed {seed}");
            }

            Assert.Greater(seen, 0, "危険なコースで炉を酷使すれば、どこかで段階が下がる");
        }
    }
}
