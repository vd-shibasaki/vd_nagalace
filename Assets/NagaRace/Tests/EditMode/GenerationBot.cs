using System.IO;
using System.Linq;
using NagaRace.Application.Game;
using NagaRace.Application.Race;
using NagaRace.Application.Training;
using NagaRace.Domain.Characters;
using NagaRace.Domain.Race;
using NagaRace.Infrastructure.Config;
using NagaRace.Infrastructure.Data;

namespace NagaRace.Tests.EditMode
{
    /// <summary>【Q-30】遊び方の方針（02 §11）。</summary>
    public enum PlayPolicy
    {
        /// <summary>危険度「安全」「注意」のレースだけ。OVER FLOW・予熱オーバーをしない。極端な激流ならしをしない。</summary>
        Cautious,
        /// <summary>「危険」まで出る。OVER FLOW は短く（0.5秒程度）。疲れたら休む。</summary>
        Normal,
        /// <summary>「極危険」にも出る。OVER FLOW を長く引っ張り、予熱オーバーもする。高疲労でも出走。</summary>
        Aggressive,
    }

    /// <summary>1世代の結果。</summary>
    public struct GenerationOutcome
    {
        public bool Lost;
        public bool LostInRace;
        public int Races;
        public int Wins;
        public int EarnedPrize;
        public int Days;
        /// <summary>Lost の可能性があったレースの数（危険度「危険」以上）。</summary>
        public int RiskyRaces;
        public int Accidents;
        public int CriticalFailures;
        public int Blows;
        public int Retires;
    }

    /// <summary>
    /// 【Q-30】1世代（迎えてから紅葉期の終わり・ロストまで）を、方針どおりに自動で育成・出走させる（10 C-05）。
    /// 本番の Application のユースケースをそのまま使う（ゲームの手順を通す）。
    /// </summary>
    public sealed class GenerationBot
    {
        private readonly NewGameUseCase _newGame;
        private readonly TrainingUseCase _training;
        private readonly RaceDayUseCase _raceDay;
        private readonly NagaRace.Domain.Balance.BalanceConfig _balance;

        public GenerationBot()
        {
            string root = Path.Combine(UnityEngine.Application.dataPath, "NagaRace");
            var balance = new JsonBalanceRepository(File.ReadAllText(Path.Combine(root, "Config/game_balance_defaults.json")));
            var species = new JsonSpeciesRepository(File.ReadAllText(Path.Combine(root, "Data/Species/species.json")));
            var trainings = new JsonTrainingCatalogRepository(File.ReadAllText(Path.Combine(root, "Data/Trainings/trainings.json")));
            var tournaments = new JsonTournamentCatalogRepository(File.ReadAllText(Path.Combine(root, "Data/Tournaments/tournaments.json")));
            var lineage = new JsonLineageCatalogRepository(File.ReadAllText(Path.Combine(root, "Data/Factors/factors.json")));
            var courses = new JsonCourseRepository(Directory.GetFiles(Path.Combine(root, "Data/Courses"), "*.json").Select(File.ReadAllText));
            _balance = balance.Load();
            _newGame = new NewGameUseCase(balance, species);
            _training = new TrainingUseCase(balance, trainings);
            _raceDay = new RaceDayUseCase(balance, courses, species, tournaments, lineage);
        }

        public GenerationOutcome Run(ulong worldSeed, PlayPolicy policy)
        {
            var session = _newGame.Start(worldSeed);
            var character = session.Roster.Active[0];
            var outcome = new GenerationOutcome();
            int startDay = session.Day;
            // 迎えてから紅葉期の終わりまで（枯葉の続投はしない）
            while (character.IsActive && character.PhaseOn(session.Day) != GrowthPhase.Withered)
            {
                if (_raceDay.IsRaceDay(session) && WantsToRace(character, policy) && TryRace(session, character, policy, ref outcome)) continue;
                Train(session, character, policy);
            }

            outcome.Lost = character.Status == CharacterStatus.Lost;
            outcome.EarnedPrize = character.EarnedPrize;
            outcome.Days = session.Day - startDay;
            return outcome;
        }

        private bool WantsToRace(CharacterState c, PlayPolicy policy)
        {
            switch (policy)
            {
                case PlayPolicy.Cautious: return c.Fatigue < 50 && c.Durability >= _balance.Durability.GoodMin;
                case PlayPolicy.Normal: return c.Fatigue < 65 && c.Durability >= _balance.Durability.LightDamageMin;
                default: return true;
            }
        }

        private bool TryRace(NagaRace.Domain.Training.GameSession session, CharacterState c, PlayPolicy policy, ref GenerationOutcome outcome)
        {
            // 出られる大会のうち、方針の危険度まで許すもので一番上の格
            PreparedRace best = null;
            foreach (var offering in _raceDay.Offerings(session, session.Day, c.Id).Where(o => o.Eligible).OrderByDescending(o => o.Tournament.Grade))
            {
                var prepared = _raceDay.Prepare(session, offering.Tournament.Id, c.Id, AiStyleFor(policy), autoFurnace: false);
                if (Allowed(prepared.Risk.Level, policy))
                {
                    best = prepared;
                    break;
                }
            }

            if (best == null) return false;
            var result = Drive(best, c, policy);
            if (best.Risk.LostPossible) outcome.RiskyRaces++;
            foreach (var e in result.Events.Where(e => e.EntrantIndex == best.PlayerIndex))
            {
                if (e.Type == RaceEventType.CourseAccident) outcome.Accidents++;
                if (e.Type == RaceEventType.Retire) outcome.Retires++;
                if (e.Type == RaceEventType.FurnaceFailureOccurred && (FurnaceFailure)(int)e.Value == FurnaceFailure.Critical) outcome.CriticalFailures++;
                if (e.Type == RaceEventType.FurnaceFailureOccurred && (FurnaceFailure)(int)e.Value == FurnaceFailure.Blow) outcome.Blows++;
            }

            var dayOutcome = _raceDay.Complete(session, best, result);
            outcome.Races++;
            if (dayOutcome.Won) outcome.Wins++;
            if (dayOutcome.Lost) outcome.LostInRace = true;
            return true;
        }

        /// <summary>方針どおりに炉を操作してレースを走らせる。</summary>
        private RaceResult Drive(PreparedRace prepared, CharacterState c, PlayPolicy policy)
        {
            var request = prepared.Request;
            var sim = new RaceSimulator(request.Course, request.Entrants, request.Conditions, _balance, request.Seed);
            var me = sim.Racers[prepared.PlayerIndex];
            double line = me.PreheatSafeLine;
            double preheat = policy == PlayPolicy.Cautious ? line * 0.85 : policy == PlayPolicy.Normal ? line * 0.97 : line + 0.08;
            sim.SubmitPreheat(prepared.PlayerIndex, preheat);
            double overrunLimit = policy == PlayPolicy.Cautious ? 0.0 : policy == PlayPolicy.Normal ? 0.5 : 2.5;
            while (!sim.IsFinished)
            {
                if (!me.IsOut)
                {
                    bool prime = me.Segment.FurnaceZone == FurnaceZone.Prime;
                    if (sim.CanActivateFurnace(prepared.PlayerIndex) && (prime || me.Progress > 0.7) && (me.BudgetRemainingSeconds > 0.3 || policy == PlayPolicy.Aggressive))
                    {
                        sim.SubmitInput(prepared.PlayerIndex, RaceInputType.FurnaceActivate);
                    }
                    else if (me.IsFurnaceActive && (me.BudgetRemainingSeconds <= 0 && me.OverrunSeconds >= overrunLimit || !prime && me.Progress < 0.7 && me.BudgetRemainingSeconds < me.FurnaceBudgetSeconds * 0.5))
                    {
                        sim.SubmitInput(prepared.PlayerIndex, RaceInputType.FurnaceRelease);
                    }
                }

                sim.Step();
            }

            return sim.BuildResult();
        }

        private void Train(NagaRace.Domain.Training.GameSession session, CharacterState c, PlayPolicy policy)
        {
            int restFatigue = policy == PlayPolicy.Cautious ? 40 : policy == PlayPolicy.Normal ? 60 : 85;
            int restDurability = policy == PlayPolicy.Cautious ? _balance.Durability.GoodMin : policy == PlayPolicy.Normal ? _balance.Durability.LightDamageMin : _balance.Durability.DamagedMin;
            string id;
            if (c.Fatigue >= restFatigue || c.Durability < restDurability) id = "rest";
            else if (policy == PlayPolicy.Aggressive) id = session.Day % 2 == 0 ? "rapid" : "sparring";
            else if (policy == PlayPolicy.Normal) id = new[] { "stream", "wind", "rocks", "sun", "furnace_sync" }[session.Day % 5];
            else id = new[] { "stream", "dew_bath", "wind", "sun" }[session.Day % 4];
            _training.Execute(session, c.Id, id, confirmedExtreme: policy == PlayPolicy.Aggressive);
        }

        private static bool Allowed(RiskLevel level, PlayPolicy policy)
        {
            switch (policy)
            {
                case PlayPolicy.Cautious: return level <= RiskLevel.Caution;
                case PlayPolicy.Normal: return level <= RiskLevel.Danger;
                default: return true;
            }
        }

        private static AiStyle AiStyleFor(PlayPolicy policy)
        {
            switch (policy)
            {
                case PlayPolicy.Cautious: return AiStyle.Safe;
                case PlayPolicy.Aggressive: return AiStyle.Aggressive;
                default: return AiStyle.Standard;
            }
        }
    }
}
