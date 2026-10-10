using System.Linq;
using NagaRace.Domain.Characters;
using NagaRace.Domain.Race;
using NagaRace.Domain.Tournament;
using NUnit.Framework;

namespace NagaRace.Tests.EditMode
{
    /// <summary>【Q-33・Q-34】賞金と獲得賞金による格付け（02 §2.2・§17、10 C-07・H-09）。</summary>
    public class PrizeTests
    {
        private static readonly TournamentDefinition Local = new TournamentDefinition("local", "地方", Grades.Local, "c", 0, 1000);

        private static CharacterState NewLeaf() =>
            new CharacterState("leaf", "leaf", "maple", CharacterStats.Uniform(60), FurnaceStats.Uniform(50), null, Personality.Normal);

        private static RacePlacing PlacingFor(int rank, bool pulledOut = false, bool lost = false)
        {
            // 実際のレースから、指定の着順の結果を1つ取り出す（内部の set を使わないため）
            for (ulong seed = 1; seed < 200; seed++)
            {
                var entrants = TestData.UniformEntrants();
                var sim = new RaceSimulator(TestData.Course("test_straight"), entrants, RaceConditions.Default, TestData.Balance, seed);
                if (pulledOut) sim.SubmitInput(0, RaceInputType.PullOut);
                if (pulledOut) sim.Step();
                var result = sim.RunToEnd();
                var placing = pulledOut ? result.PlacingOf(0) : result.Placings.First(p => p.Rank == rank);
                if (placing.Lost == lost) return placing;
            }

            Assert.Inconclusive("条件に合う結果が見つからない");
            return null;
        }

        [Test]
        public void 賞金は着順と格で決まり2着3着は1着の40と25パーセント()
        {
            var g = TestData.Balance.Grades;
            Assert.AreEqual(1000, PrizeRules.PrizeFor(Local, PlacingFor(1), g));
            Assert.AreEqual(400, PrizeRules.PrizeFor(Local, PlacingFor(2), g));
            Assert.AreEqual(250, PrizeRules.PrizeFor(Local, PlacingFor(3), g));
            Assert.AreEqual(0, PrizeRules.PrizeFor(Local, PlacingFor(4), g));
        }

        [Test]
        public void C07_引き上げたレースは賞金なし()
        {
            var placing = PlacingFor(0, pulledOut: true);
            Assert.IsTrue(placing.PulledOut);
            Assert.AreEqual(0, PrizeRules.PrizeFor(Local, placing, TestData.Balance.Grades));
        }

        [Test]
        public void 出走できる格は葉っぱごとの獲得賞金と勝利で決まる()
        {
            var g = TestData.Balance.Grades;
            var leaf = NewLeaf();
            TournamentDefinition Of(int grade) => new TournamentDefinition($"g{grade}", "t", grade, "c", 0, 100);
            bool Can(int grade) => TournamentSchedule.IsEligible(Of(grade), leaf, g, out _);

            // 生まれたばかり: 新葉戦と地方だけ
            Assert.IsTrue(Can(Grades.Debut));
            Assert.IsTrue(Can(Grades.Local));
            Assert.IsFalse(Can(Grades.Graded));
            Assert.IsFalse(Can(Grades.G1));
            Assert.IsFalse(Can(Grades.MostHigherRiver));

            leaf.AddEarnedPrize(g.GradedMinPrize);
            Assert.IsTrue(Can(Grades.Graded), "獲得賞金で重賞へ");
            Assert.IsFalse(Can(Grades.G1));

            leaf.RecordGradeWin(Grades.Graded);
            Assert.IsTrue(Can(Grades.G1), "重賞で1勝すると G1 へ");
            Assert.IsFalse(Can(Grades.MostHigherRiver));

            leaf.RecordGradeWin(Grades.G1);
            Assert.IsTrue(Can(Grades.MostHigherRiver), "G1 で1勝すると最高峰へ");
        }

        [Test]
        public void 新葉戦は勝つと出られなくなり次の世代はまた新葉戦から()
        {
            var g = TestData.Balance.Grades;
            var debut = new TournamentDefinition("debut", "新葉戦", Grades.Debut, "c", 0, 500);
            var winner = NewLeaf();
            winner.Record.Add(new RaceHistoryEntry(1, "c", 1, 60000, false, false), 0);
            Assert.IsFalse(TournamentSchedule.IsEligible(debut, winner, g, out string reason));
            StringAssert.Contains("まだ勝っていない", reason);
            Assert.IsTrue(TournamentSchedule.IsEligible(debut, NewLeaf(), g, out _), "獲得賞金・勝利は個体ごと");
        }

        [Test]
        public void H09_所持金0でも地方大会に出られる()
        {
            var session = new NagaRace.Domain.Training.GameSession(1);
            Assert.AreEqual(0, session.Coins);
            Assert.IsTrue(TournamentSchedule.IsEligible(Local, NewLeaf(), TestData.Balance.Grades, out _));
            Assert.IsFalse(session.TrySpendCoins(1), "足りないときは使えない（減らない）");
            Assert.AreEqual(0, session.Coins);
        }
    }
}
