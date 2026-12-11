using System.Linq;
using NagaRace.Application.Race;
using NagaRace.Application.Training;
using NagaRace.Domain.Balance;
using NagaRace.Domain.Characters;
using NagaRace.Domain.Race;
using NagaRace.Domain.Training;
using NUnit.Framework;

namespace NagaRace.Tests.EditMode
{
    /// <summary>【Q-27/16 U-01】週の予定（05 §12, 03 §4）。</summary>
    public class WeekPlanTests
    {
        private static BalanceConfig B => TestData.Balance;

        private static (GameSession session, WeekPlanUseCase useCase) Create(ulong seed, int raceDay, int fatigue = 0)
        {
            var session = new GameSession(seed);
            var c = new CharacterState("c", "アカネ", "maple", CharacterStats.Uniform(45), FurnaceStats.Uniform(45), null, Personality.Normal);
            c.Growth = new GrowthProfile(GrowthType.Normal, 10, 24, 28, 16, 14);
            c.SetFatigue(fatigue);
            session.Roster.Add(c);
            var balance = new FixedBalance(B);
            var catalog = new FixedCatalog(TestData.Trainings);
            var training = new TrainingUseCase(balance, catalog);
            return (session, new WeekPlanUseCase(balance, catalog, training, s => raceDay));
        }

        [Test]
        public void 予定は今日から大会の前日まで()
        {
            var (session, useCase) = Create(1, raceDay: 4);
            var plan = useCase.Empty(session);
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, plan.Days.Select(d => d.Day).ToArray());
            Assert.AreEqual(4, plan.RaceDay);

            var (raceDaySession, raceDayUseCase) = Create(1, raceDay: 1);
            Assert.AreEqual(0, raceDayUseCase.Empty(raceDaySession).Days.Count, "大会の日は予定を組まない");
        }

        [Test]
        public void 当日は本当の天気で_予報は外れることがあり_同じSeedなら同じ()
        {
            int missed = 0;
            for (ulong seed = 1; seed <= 300; seed++)
            {
                var (session, useCase) = Create(seed, raceDay: 5);
                var date = session.Date(B);
                Assert.AreEqual(WeatherForecast.For(seed, date, B).Weather, useCase.ForecastOn(session, session.Day), "当日は本当の天気");

                var tomorrow = new GameDate(session.Day + 1, B.Calendar);
                var forecast = WeatherForecast.Predict(seed, tomorrow, B);
                Assert.AreEqual(forecast, WeatherForecast.Predict(seed, tomorrow, B));
                if (forecast != WeatherForecast.For(seed, tomorrow, B).Weather) missed++;
            }

            // 春の外れやすさは 10%（300回で 5〜60回程度）
            Assert.That(missed, Is.InRange(5, 60), $"予報の外れ {missed}/300");
        }

        [Test]
        public void おまかせは空いた日を埋め_危険なならしは入れない()
        {
            var (session, useCase) = Create(3, raceDay: 4);
            var plan = useCase.Empty(session);
            useCase.AutoFill(session, "c", plan);
            var c = session.Roster.Find("c");
            foreach (var day in plan.Days)
            {
                Assert.IsNotNull(day.TrainingId);
                var def = TestData.Trainings.Get(day.TrainingId);
                var preview = TrainingResolver.Preview(c, def, day.Forecast, c.PhaseOn(day.Day), B);
                Assert.Less(preview.Risk, RiskLevel.Danger, $"{day.TrainingId} は危険");
            }

            Assert.IsTrue(plan.Days.Any(d => d.TrainingId != WeekPlanUseCase.RestId), "疲れていないのに全部休み");
        }

        [Test]
        public void おまかせは疲れていれば休ませる()
        {
            var (session, useCase) = Create(3, raceDay: 4, fatigue: 80);
            var plan = useCase.Empty(session);
            useCase.AutoFill(session, "c", plan);
            Assert.AreEqual(WeekPlanUseCase.RestId, plan.Days[0].TrainingId);
        }

        [Test]
        public void 予定どおりなら大会の日まで進み_予報が外れたらその日の前で止まる()
        {
            int completed = 0;
            int stoppedByForecast = 0;
            for (ulong seed = 1; seed <= 60; seed++)
            {
                var (session, useCase) = Create(seed, raceDay: 4);
                var plan = useCase.Empty(session);
                useCase.AutoFill(session, "c", plan);
                var run = useCase.Run(session, "c", plan);
                Assert.AreEqual(run.Days.Count + 1, session.Day, "進めた日数と日付が合わない");
                if (run.Stop == WeekStopReason.Completed)
                {
                    completed++;
                    Assert.AreEqual(4, session.Day, "予定を終えたら大会の日");
                }
                else if (run.Stop == WeekStopReason.ForecastMissed)
                {
                    stoppedByForecast++;
                    Assert.AreEqual(session.Day, run.StopDay, "止まった日はまだ進めていない");
                    var stopped = plan.Days.Single(d => d.Day == run.StopDay);
                    Assert.AreEqual(WeatherForecast.For(seed, session.Date(B), B).Weather, stopped.Forecast, "止まった日は本当の天気に直す");
                    Assert.IsNotNull(run.Line, "語り手が理由を伝える");
                }
            }

            Assert.Greater(completed, 0);
            Assert.Greater(stoppedByForecast, 0, "60週で一度も予報が外れない");
        }

        private sealed class FixedBalance : IBalanceRepository
        {
            private readonly BalanceConfig _b;
            public FixedBalance(BalanceConfig b) { _b = b; }
            public BalanceConfig Load() => _b;
        }

        private sealed class FixedCatalog : ITrainingCatalogRepository
        {
            private readonly TrainingCatalog _c;
            public FixedCatalog(TrainingCatalog c) { _c = c; }
            public TrainingCatalog Load() => _c;
        }
    }
}
