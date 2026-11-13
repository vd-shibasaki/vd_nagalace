using System.Collections.Generic;
using NagaRace.Application.Game;
using NagaRace.Application.Save;
using NagaRace.Domain.Balance;
using NagaRace.Domain.Characters;
using NagaRace.Domain.Common;
using NagaRace.Domain.Lineage;
using NagaRace.Domain.Race;
using NagaRace.Domain.Training;
using NagaRace.Infrastructure.Save;
using NUnit.Framework;

namespace NagaRace.Tests.EditMode
{
    /// <summary>
    /// 【v1.2/Q-7/Q-36】寿命と寿命の縮み（02 §6.3, 04 §9.3, 10 E）。
    /// OVER FLOW の代償を寿命に持たせ、「最盛期の勝ちを取るか、晩年の長さを取るか」の取引にする。
    /// </summary>
    public class LifespanTests
    {
        private static BalanceConfig B => TestData.Balance;

        // 若葉10・成長20・最盛20・紅葉10・枯葉12 = 寿命72日
        private static CharacterState NewCharacter(int bornDay = 1)
        {
            var c = new CharacterState("c", "c", "maple", CharacterStats.Uniform(50), FurnaceStats.Uniform(50), null, Personality.Normal, bornDay: bornDay);
            c.Growth = new GrowthProfile(GrowthType.Normal, 10, 20, 20, 10, 12);
            return c;
        }

        private static RacePlacing Placing(double overflowSeconds, double damage = 0, bool lost = false)
        {
            return new RacePlacing(0, "c", 1, !lost, 60)
            {
                OverflowSeconds = overflowSeconds,
                DurabilityDamage = damage,
                Lost = lost,
                Retired = lost,
            };
        }

        [Test]
        public void 枯葉期にも日数があり成長タイプのレンジから決まる()
        {
            foreach (var type in new[] { GrowthType.Early, GrowthType.Normal, GrowthType.Late, GrowthType.Lasting })
            {
                var range = B.Growth.Types[type.ToString()].PhaseDays["Withered"];
                for (ulong seed = 1; seed <= 50; seed++)
                {
                    var g = GrowthProfile.Roll(type, B, new Pcg32Random(seed));
                    Assert.That(g.PhaseDays[4], Is.InRange(range[0], range[1]), type.ToString());
                }
            }
        }

        [Test]
        public void 縮みは枯葉期から削り最盛期以前は削らない()
        {
            var g = new GrowthProfile(GrowthType.Normal, 10, 20, 20, 10, 12);
            var days = g.EffectiveDays(15);
            Assert.AreEqual(new[] { 10, 20, 20, 7, 0 }, days);
            Assert.AreEqual(GrowthPhase.Peak, g.PhaseAt(49, 15));
            Assert.AreEqual(GrowthPhase.Autumn, g.PhaseAt(50, 15));
            Assert.AreEqual(GrowthPhase.Withered, g.PhaseAt(57, 15));
            Assert.IsTrue(g.IsLifespanOver(57, 15));
            Assert.IsFalse(g.IsLifespanOver(56, 15));
        }

        [Test]
        public void OVER_FLOWは合計秒数で縮み端数切り上げ上限3日()
        {
            Assert.AreEqual(0, LifespanRules.RaceLossDays(0, false, 0, B));
            Assert.AreEqual(1, LifespanRules.RaceLossDays(0.05, false, 0, B));
            Assert.AreEqual(1, LifespanRules.RaceLossDays(1.0, false, 0, B));
            Assert.AreEqual(2, LifespanRules.RaceLossDays(1.2, false, 0, B));
            Assert.AreEqual(3, LifespanRules.RaceLossDays(9.0, false, 0, B), "1レースの上限");
            Assert.AreEqual(3 + 4 + 1, LifespanRules.RaceLossDays(9.0, true, 75, B), "大怪我と高疲労は上限の外で足す");
        }

        [Test]
        public void 紅葉期は最低4日残す()
        {
            var c = NewCharacter();
            int lost = LifespanRules.ApplyLoss(c, 100, 2, B);
            // 枯葉12日＋紅葉(10-4)日 = 18日まで
            Assert.AreEqual(18, lost);
            Assert.AreEqual(4, c.Growth.EffectiveDays(c.LifespanLossDays)[3]);
            Assert.AreEqual(0, LifespanRules.ApplyLoss(c, 1, 2, B), "縮んだ寿命は戻らず、それ以上は削れない");
        }

        [Test]
        public void 縮んだ時点から最低4日は寿命を残す()
        {
            var c = NewCharacter(bornDay: 1);
            // 寿命72日。生まれて66日目（残り6日）に大きく縮めても、残り4日で止まる
            int today = 1 + 66;
            int lost = LifespanRules.ApplyLoss(c, 10, today, B);
            Assert.AreEqual(2, lost);
            Assert.AreEqual(4, c.Growth.EffectiveLifespan(c.LifespanLossDays) - c.AgeDays(today));
        }

        [Test]
        public void OVER_FLOWしたレースの後は寿命が縮みレポートに残る()
        {
            var c = NewCharacter();
            var report = RaceAftermath.Apply(c, Placing(1.6), "course", 30, B);
            Assert.AreEqual(2, report.LifespanLostDays);
            Assert.IsTrue(report.LifespanLostByOverflow);
            Assert.AreEqual(2, c.LifespanLossDays);
        }

        [Test]
        public void OVER_FLOWしなければ寿命は縮まない()
        {
            var c = NewCharacter();
            var report = RaceAftermath.Apply(c, Placing(0), "course", 30, B);
            Assert.AreEqual(0, report.LifespanLostDays);
            Assert.AreEqual(0, c.LifespanLossDays);
        }

        [Test]
        public void 高疲労で出走すると寿命が縮む()
        {
            var c = NewCharacter();
            c.SetFatigue(B.Lifespan.HighFatigueThreshold);
            var report = RaceAftermath.Apply(c, Placing(0), "course", 30, B);
            Assert.AreEqual(B.Lifespan.HighFatigue, report.LifespanLostDays);
            Assert.IsFalse(report.LifespanLostByOverflow);
        }

        [Test]
        public void 予熱オーバーだけでは寿命は縮まない()
        {
            // 予熱オーバー（熱いままスタート）は HotStartOverrunSeconds に入り、OverflowSecondsTotal には入らない（Q-36）
            var entrants = TestData.UniformEntrants();
            // 自キャラは手動の炉（始動しない）。予熱だけ振り切る
            entrants[0] = new RaceEntrant("p", "p", "test", CharacterStats.Uniform(60), isPlayer: true, autoFurnace: false);
            var sim = new RaceSimulator(TestData.Course(TestData.StandardCourse), entrants, RaceConditions.Default, B, 7);
            sim.SubmitPreheat(0, 1.0);
            sim.Step();
            Assert.IsTrue(sim.Racers[0].IsHotStart, "予熱オーバーになっていない");
            while (!sim.IsFinished) sim.Step();
            var placing = sim.BuildResult().PlacingOf(0);
            Assert.AreEqual(0, LifespanRules.RaceLossDays(placing.OverflowSeconds, false, 0, B));
        }

        [Test]
        public void 寿命が尽きると散ってアルバムに残る()
        {
            var session = new GameSession(5, day: 1);
            var c = NewCharacter(bornDay: 1);
            session.Roster.Add(c);
            List<DailyChange> last = null;
            for (int i = 0; i < 72 && c.IsActive; i++) last = session.AdvanceDay(B);

            Assert.IsFalse(c.IsActive);
            Assert.AreEqual(CharacterStatus.Fallen, c.Status);
            Assert.AreEqual("Fallen", c.EndReason);
            Assert.AreEqual(1 + 72, c.EndedDay);
            Assert.IsTrue(last[0].Fallen);
            Assert.AreEqual(CharacterStatus.Fallen, session.Roster.Album[0].Status);
        }

        [Test]
        public void 散った個体は後天因子を残したまま親木になる()
        {
            var session = new GameSession(5, day: 1);
            var c = NewCharacter(bornDay: 1);
            session.Roster.Add(c);
            Dictionary<string, ParentTree> trees = null;
            for (int i = 0; i < 72 && c.IsActive; i++)
            {
                trees = LifespanEnd.RegisterFallen(session, session.AdvanceDay(B), TestData.Lineage, B);
            }

            Assert.IsTrue(trees.ContainsKey("c"));
            Assert.AreEqual(1, session.ParentTrees.Count);
        }

        [Test]
        public void 縮んだ寿命はセーブして読み直しても残る()
        {
            var c = NewCharacter();
            LifespanRules.ApplyLoss(c, 3, 10, B);
            var session = new GameSession(9, day: 10);
            session.Roster.Add(c);
            var serializer = new SaveSerializer();
            var dto = serializer.Deserialize(serializer.Serialize(SaveMapper.ToDto(session, new GameSettings())));
            var restored = SaveMapper.FromDto(dto).session.Roster.Find("c");
            Assert.AreEqual(3, restored.LifespanLossDays);
            Assert.AreEqual(12, restored.Growth.PhaseDays[4]);
        }
    }
}
