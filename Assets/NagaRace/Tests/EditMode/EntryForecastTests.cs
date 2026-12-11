using System.Linq;
using NagaRace.Application.Game;
using NagaRace.Application.Race;
using NagaRace.Domain.Characters;
using NagaRace.Domain.Race;
using NUnit.Framework;

namespace NagaRace.Tests.EditMode
{
    /// <summary>【16 U-06】出走表の予想（印・得意・苦手）。見えている値だけで決まり、再現できること。</summary>
    public class EntryForecastTests
    {
        private static string CourseId => TestData.CourseIds.First();

        private static RaceRequest Request(System.Collections.Generic.List<RaceEntrant> entrants)
        {
            return new RaceRequest(TestData.Course(CourseId), entrants, RaceConditions.Default, 1);
        }

        [Test]
        public void 能力の高い葉っぱに本命の印が付き_印は1つずつ()
        {
            var entrants = TestData.UniformEntrants(60);
            entrants[5] = new RaceEntrant("strong", "strong", "test", CharacterStats.Uniform(80));
            entrants[2] = new RaceEntrant("second", "second", "test", CharacterStats.Uniform(70));
            var forecasts = EntryForecast.Evaluate(Request(entrants), TestData.Balance);

            Assert.AreEqual(8, forecasts.Count);
            Assert.AreEqual(ForecastMark.Favorite, forecasts[5].Mark);
            Assert.AreEqual(ForecastMark.Rival, forecasts[2].Mark);
            Assert.AreEqual(1, forecasts.Count(f => f.Mark == ForecastMark.Favorite));
            Assert.AreEqual(1, forecasts.Count(f => f.Mark == ForecastMark.Rival));
            Assert.AreEqual(1, forecasts.Count(f => f.Mark == ForecastMark.Outsider));
            Assert.AreEqual(2, forecasts.Count(f => f.Mark == ForecastMark.Contender));
            CollectionAssert.AreEquivalent(Enumerable.Range(1, 8), forecasts.Select(f => f.ForecastRank));
        }

        [Test]
        public void 調子と疲れは予想に使わない()
        {
            var a = TestData.UniformEntrants(60);
            var b = TestData.UniformEntrants(60);
            b[0] = new RaceEntrant("e0", "e0", "test", CharacterStats.Uniform(60), condition: Condition.Excellent);
            b[1] = new RaceEntrant("e1", "e1", "test", CharacterStats.Uniform(60), condition: Condition.Terrible, fatigue: 90);
            var fa = EntryForecast.Evaluate(Request(a), TestData.Balance);
            var fb = EntryForecast.Evaluate(Request(b), TestData.Balance);
            for (int i = 0; i < fa.Count; i++)
            {
                Assert.AreEqual(fa[i].EstimatedSeconds, fb[i].EstimatedSeconds, 1e-9);
                Assert.AreEqual(fa[i].Mark, fb[i].Mark);
            }
        }

        [Test]
        public void 同じ相手なら枠順で決まり_何度でも同じ()
        {
            var first = EntryForecast.Evaluate(Request(TestData.UniformEntrants(60)), TestData.Balance);
            var second = EntryForecast.Evaluate(Request(TestData.UniformEntrants(60)), TestData.Balance);
            Assert.AreEqual(ForecastMark.Favorite, first[0].Mark);
            CollectionAssert.AreEqual(first.Select(f => f.Mark), second.Select(f => f.Mark));
        }

        [Test]
        public void 得意と苦手はこの川で効く適性から選ぶ()
        {
            var course = TestData.Course(CourseId);
            var relevant = EntryForecast.RelevantAffinities(course, TestData.Balance, new SpeedCalculator(TestData.Balance, RaceConditions.Default, course).DistanceAffinity);
            var entrants = TestData.UniformEntrants(60);
            var good = Affinities.NeutralAll.With(relevant[0], 95);
            var bad = Affinities.NeutralAll.With(relevant[0], 5);
            entrants[3] = new RaceEntrant("good", "good", "test", CharacterStats.Uniform(60), good);
            entrants[4] = new RaceEntrant("bad", "bad", "test", CharacterStats.Uniform(60), bad);
            var forecasts = EntryForecast.Evaluate(Request(entrants), TestData.Balance);

            Assert.AreEqual(relevant[0], forecasts[3].Strength);
            Assert.AreEqual(relevant[0], forecasts[4].Weakness);
            Assert.IsNull(forecasts[0].Strength);
            Assert.IsNull(forecasts[0].Weakness);
            // 距離の適性が高いほど速いと見積もる
            Assert.Less(forecasts[3].EstimatedSeconds, forecasts[0].EstimatedSeconds);
            Assert.Greater(forecasts[4].EstimatedSeconds, forecasts[0].EstimatedSeconds);
        }

        [Test]
        public void リザルトのひとことは着順と予想で決まる()
        {
            Assert.AreEqual("本命の重圧に、きっちり応えた！", EntryForecast.ResultComment(1, true, 1, 1.0));
            StringAssert.Contains("大金星", EntryForecast.ResultComment(1, true, 6, 1.0));
            StringAssert.Contains("紙一重", EntryForecast.ResultComment(2, true, 2, 0.1));
            StringAssert.Contains("上回る", EntryForecast.ResultComment(4, true, 7, 2.0));
            Assert.IsNull(EntryForecast.ResultComment(0, false, 3, 0));
        }
    }
}
