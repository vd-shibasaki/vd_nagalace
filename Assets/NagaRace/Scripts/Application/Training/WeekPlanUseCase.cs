using System;
using System.Collections.Generic;
using System.Linq;
using NagaRace.Application.Game;
using NagaRace.Application.Race;
using NagaRace.Domain.Characters;
using NagaRace.Domain.Race;
using NagaRace.Domain.Training;

namespace NagaRace.Application.Training
{
    /// <summary>週の予定の1日。</summary>
    public sealed class PlannedDay
    {
        public PlannedDay(int day, Weather forecast, string trainingId)
        {
            Day = day;
            Forecast = forecast;
            TrainingId = trainingId;
        }

        /// <summary>通算日。</summary>
        public int Day { get; }
        /// <summary>その日の予報（当日は本当の天気）。</summary>
        public Weather Forecast { get; internal set; }
        /// <summary>入れたならし（休養は "rest"）。</summary>
        public string TrainingId { get; set; }
    }

    /// <summary>【Q-27】週の予定（05 §12）。今日から次の大会の前日まで。</summary>
    public sealed class WeekPlan
    {
        public WeekPlan(IReadOnlyList<PlannedDay> days, int raceDay)
        {
            Days = days ?? Array.Empty<PlannedDay>();
            RaceDay = raceDay;
        }

        public IReadOnlyList<PlannedDay> Days { get; }
        /// <summary>この予定の後の大会の日（通算日）。</summary>
        public int RaceDay { get; }
    }

    /// <summary>予定が止まった理由（05 §12「止まる」）。</summary>
    public enum WeekStopReason
    {
        /// <summary>予定をすべて終えた（大会の日になった）。</summary>
        Completed,
        /// <summary>予報が外れた。その日の前で止まり、組み替えられる。</summary>
        ForecastMissed,
        /// <summary>怪我・傷みの段階が下がった。</summary>
        Wounded,
        /// <summary>寿命の段階が変わった・寿命が縮んだ。</summary>
        LifespanChanged,
        /// <summary>ならしでロストした。</summary>
        Lost,
        /// <summary>寿命で散った。</summary>
        Fallen,
    }

    /// <summary>予定で進めた1日の結果。</summary>
    public sealed class WeekDayOutcome
    {
        public int Day { get; set; }
        public string TrainingId { get; set; }
        public Weather Weather { get; set; }
        public TrainingResult Result { get; set; }
    }

    /// <summary>予定を進めた結果。</summary>
    public sealed class WeekRunResult
    {
        public List<WeekDayOutcome> Days { get; } = new List<WeekDayOutcome>();
        public WeekStopReason Stop { get; set; }
        /// <summary>止まった日（その日はまだ進めていない。Completed のときは大会の日）。</summary>
        public int StopDay { get; set; }
        /// <summary>止まった理由の語り手のひとこと。</summary>
        public NarratorLine Line { get; set; }
    }

    /// <summary>
    /// 【Q-27/16 U-01】週の予定（05 §12, 03 §4）。予定を組む（おまかせ: 語り手が組む）・1日ずつ進めて、
    /// 予報が外れた・傷みが進んだ・寿命の段階が変わったときは、その日の前で止める。
    /// ならしの計算は <see cref="TrainingUseCase"/>（Domain の TrainingResolver）に任せ、ここは段取りだけを持つ。
    /// </summary>
    public sealed class WeekPlanUseCase
    {
        public const string RestId = "rest";

        private readonly IBalanceRepository _balance;
        private readonly ITrainingCatalogRepository _catalog;
        private readonly TrainingUseCase _training;
        private readonly Func<GameSession, int> _nextRaceDay;

        /// <param name="nextRaceDay">次の大会の日（今日が大会の日なら今日）。</param>
        public WeekPlanUseCase(IBalanceRepository balance, ITrainingCatalogRepository catalog, TrainingUseCase training, Func<GameSession, int> nextRaceDay)
        {
            _balance = balance ?? throw new ArgumentNullException(nameof(balance));
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _training = training ?? throw new ArgumentNullException(nameof(training));
            _nextRaceDay = nextRaceDay ?? throw new ArgumentNullException(nameof(nextRaceDay));
        }

        /// <summary>今日から次の大会の前日までの空の予定（今日が大会の日なら空）。</summary>
        public WeekPlan Empty(GameSession session)
        {
            var balance = _balance.Load();
            int race = _nextRaceDay(session);
            var days = new List<PlannedDay>();
            for (int d = session.Day; d < race; d++)
            {
                days.Add(new PlannedDay(d, ForecastOn(session, d), null));
            }

            return new WeekPlan(days, race);
        }

        /// <summary>予報（当日は本当の天気）。</summary>
        public Weather ForecastOn(GameSession session, int day)
        {
            var balance = _balance.Load();
            var date = new GameDate(day, balance.Calendar);
            return day <= session.Day ? WeatherForecast.For(session.WorldSeed, date, balance).Weather : WeatherForecast.Predict(session.WorldSeed, date, balance);
        }

        /// <summary>
        /// おまかせ: 語り手が予定を組む（05 §5・§12）。危険度が「危険」以上のならしは入れない。
        /// 疲れがたまりそうな日・大会の前日に疲れが残りそうなら休ませる。同じならしの続けすぎは避ける。
        /// 空いている日（TrainingId が null）だけを埋める。
        /// </summary>
        public void AutoFill(GameSession session, string characterId, WeekPlan plan)
        {
            var balance = _balance.Load();
            var catalog = _catalog.Load();
            var c = session.Roster.Find(characterId);
            if (c == null || !c.IsActive || plan == null) return;

            int fatigue = c.Fatigue;
            string previous = c.LastTrainingId;
            for (int i = 0; i < plan.Days.Count; i++)
            {
                var day = plan.Days[i];
                bool lastBeforeRace = day.Day == plan.RaceDay - 1;
                if (day.TrainingId == null)
                {
                    day.TrainingId = Choose(c, catalog, balance, day, fatigue, previous, lastBeforeRace, session);
                }

                var def = day.TrainingId != null ? catalog.Get(day.TrainingId) : null;
                int cost = def != null ? def.Fatigue : 0;
                fatigue = Math.Max(0, Math.Min(100, fatigue + cost - balance.Training.DailyFatigueRecovery));
                previous = day.TrainingId;
            }
        }

        private string Choose(CharacterState c, TrainingCatalog catalog, NagaRace.Domain.Balance.BalanceConfig balance, PlannedDay day, int fatigue, string previous, bool lastBeforeRace, GameSession session)
        {
            // 疲れがたまっていたら休む。大会の前日は疲れを残さない
            if (fatigue >= NarratorLines.TiredFatigue || (lastBeforeRace && fatigue >= 35)) return RestId;

            var phase = c.PhaseOn(day.Day);
            string best = RestId;
            double bestScore = 0.5;
            foreach (var def in catalog.Trainings)
            {
                if (def.Growth.Count == 0) continue;
                var preview = TrainingResolver.Preview(c, def, day.Forecast, phase, balance);
                if (preview.Risk >= RiskLevel.Danger || preview.LostPossible) continue;
                // 疲れが高疲労に届くならしは選ばない（寿命を縮めうる: 02 §6.3）
                if (fatigue + def.Fatigue >= balance.Lifespan.HighFatigueThreshold) continue;
                double score = preview.ExpectedGains.Values.Sum();
                if (def.Id == previous) score *= 0.7;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = def.Id;
                }
            }

            return best;
        }

        /// <summary>
        /// 予定を進める。止まる理由があればその日の前で止まる（05 §12）。予定にない日（TrainingId が null）は休養にする。
        /// 危険なならしは予定を確定するときに確認済みとして扱う（03 §4）。
        /// </summary>
        public WeekRunResult Run(GameSession session, string characterId, WeekPlan plan)
        {
            var balance = _balance.Load();
            var result = new WeekRunResult { Stop = WeekStopReason.Completed, StopDay = plan.RaceDay };
            foreach (var day in plan.Days)
            {
                if (day.Day < session.Day) continue;
                if (day.Day > session.Day) break;

                var c = session.Roster.Find(characterId);
                if (c == null || !c.IsActive) break;

                // 予報が外れた: その日の前で止め、本当の天気を見せて組み替えてもらう
                var actual = WeatherForecast.For(session.WorldSeed, session.Date(balance), balance).Weather;
                if (actual != day.Forecast)
                {
                    var forecast = day.Forecast;
                    day.Forecast = actual;
                    result.Stop = WeekStopReason.ForecastMissed;
                    result.StopDay = day.Day;
                    result.Line = new NarratorLine(
                        $"予報は{WeatherForecast.WeatherLabel(forecast)}だったけど、今日は{WeatherForecast.WeatherLabel(actual)}だ。予定を見直そうか。",
                        NarratorTone.Notice);
                    return result;
                }

                var woundBefore = DamageStages.Of(c.Durability, balance.Durability);
                var stageBefore = NarratorLines.StageOf(c, session.Day);
                string trainingId = day.TrainingId ?? RestId;
                var training = _training.Execute(session, characterId, trainingId, confirmedExtreme: true);
                result.Days.Add(new WeekDayOutcome { Day = day.Day, TrainingId = trainingId, Weather = actual, Result = training });

                if (training.Lost)
                {
                    result.Stop = WeekStopReason.Lost;
                    result.StopDay = session.Day;
                    return result;
                }

                if (training.Fallen)
                {
                    result.Stop = WeekStopReason.Fallen;
                    result.StopDay = session.Day;
                    return result;
                }

                if (session.Day >= plan.RaceDay) break;

                if (DamageStages.Of(c.Durability, balance.Durability) > woundBefore)
                {
                    result.Stop = WeekStopReason.Wounded;
                    result.StopDay = session.Day;
                    result.Line = NarratorLines.Wound(c.Durability, balance.Durability, c.Name)
                        ?? new NarratorLine($"{c.Name}、葉に傷がついちゃった。予定を見直そう。", NarratorTone.Notice);
                    return result;
                }

                var stageAfter = NarratorLines.StageOf(c, session.Day);
                if (training.LifespanLostDays > 0 || stageAfter != stageBefore)
                {
                    result.Stop = WeekStopReason.LifespanChanged;
                    result.StopDay = session.Day;
                    result.Line = NarratorLines.Lifespan(stageAfter, c.Name)
                        ?? new NarratorLine($"{c.Name}に無理をさせてしまった。晩年がほんの少し短くなった。", NarratorTone.Warning);
                    return result;
                }
            }

            result.StopDay = session.Day;
            return result;
        }
    }
}
