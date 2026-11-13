using System;
using NagaRace.Application.Game;
using NagaRace.Application.Lineage;
using NagaRace.Application.Race;
using NagaRace.Domain.Characters;
using NagaRace.Domain.Training;

namespace NagaRace.Application.Training
{
    /// <summary>ならし定義の取得元。</summary>
    public interface ITrainingCatalogRepository
    {
        TrainingCatalog Load();
    }

    /// <summary>
    /// ならしの予測と実行（07 §6 ExecuteTraining）。実行すると1日進む（02 §7）。
    /// </summary>
    public sealed class TrainingUseCase
    {
        private readonly IBalanceRepository _balance;
        private readonly ITrainingCatalogRepository _catalog;
        private readonly ILineageCatalogRepository _lineage;

        /// <param name="lineage">寿命で散った個体を親木に登録するのに使う。null なら登録しない（テスト用）。</param>
        public TrainingUseCase(IBalanceRepository balance, ITrainingCatalogRepository catalog, ILineageCatalogRepository lineage = null)
        {
            _balance = balance ?? throw new ArgumentNullException(nameof(balance));
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _lineage = lineage;
        }

        public TrainingPreview Preview(GameSession session, string characterId, string trainingId)
        {
            var balance = _balance.Load();
            var character = RequireActive(session, characterId);
            var weather = session.TodayConditions(balance).Weather;
            return TrainingResolver.Preview(character, _catalog.Load().Get(trainingId), weather, character.PhaseOn(session.Day), balance);
        }

        /// <summary>
        /// ならしを実行し、1日進める。極端な条件のならしは confirmedExtreme が必要。Lost した場合はアルバムへ移す。
        /// </summary>
        public TrainingResult Execute(GameSession session, string characterId, string trainingId, bool confirmedExtreme = false)
        {
            var balance = _balance.Load();
            var catalog = _catalog.Load();
            var character = RequireActive(session, characterId);
            var weather = session.TodayConditions(balance).Weather;
            var definition = catalog.Get(trainingId);
            var result = TrainingResolver.Apply(
                character,
                definition,
                weather,
                character.PhaseOn(session.Day),
                catalog,
                balance,
                session.RandomFor("training", characterId),
                confirmedExtreme);

            if (result.Lost)
            {
                session.Roster.MarkLost(characterId, session.Day, "LostTraining");
            }
            else if (definition.Fatigue > 0 && result.FatigueBefore >= balance.Lifespan.HighFatigueThreshold)
            {
                // 【v1.2】高疲労（70以上）での調教は寿命を縮める（02 §6.3）。休養など疲れが減るメニューは対象外
                result.LifespanLostDays = LifespanRules.ApplyLoss(character, balance.Lifespan.HighFatigue, session.Day, balance);
            }

            var changes = session.AdvanceDay(balance);
            var fallen = LifespanEnd.RegisterFallen(session, changes, _lineage?.Load(), balance);
            foreach (var change in changes)
            {
                if (change.CharacterId != characterId || !change.Fallen) continue;
                result.Fallen = true;
                result.FallenTree = fallen.TryGetValue(characterId, out var tree) ? tree : null;
            }

            return result;
        }

        private static CharacterState RequireActive(GameSession session, string characterId)
        {
            var character = session.Roster.Find(characterId);
            if (character == null || !character.IsActive) throw new InvalidOperationException($"現役の個体 {characterId} がいません。");
            return character;
        }
    }
}
