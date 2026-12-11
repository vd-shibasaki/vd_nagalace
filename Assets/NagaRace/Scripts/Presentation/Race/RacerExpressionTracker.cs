using NagaRace.Domain.Race;
using NagaRace.Presentation.Characters;

namespace NagaRace.Presentation.Race
{
    /// <summary>
    /// レースの状況と出来事から、出走者ごとの表情を決める（演出だけ。ゲームルールには影響しない）。
    /// 耐久・疲れは数値で出さないので（Q-10, Q-22）、傷みが進んだときの顔でも伝える。
    /// </summary>
    public sealed class RacerExpressionTracker
    {
        /// <summary>一時的な表情（出来事に反応したもの）。優先度の高いものほど、炉の表情より前に出る。</summary>
        private struct Reaction
        {
            public FaceExpression Expression;
            public float Remaining;
            public int Priority;
        }

        private readonly Reaction[] _reactions;
        private readonly int[] _lastRanks;

        public RacerExpressionTracker(int count)
        {
            _reactions = new Reaction[count];
            _lastRanks = new int[count];
        }

        /// <summary>見た目の時間を進める（倍速再生ならその分速く）。</summary>
        public void Tick(float seconds)
        {
            for (int i = 0; i < _reactions.Length; i++)
            {
                if (_reactions[i].Remaining > 0f) _reactions[i].Remaining -= seconds;
            }
        }

        public void OnEvent(RaceEvent e)
        {
            switch (e.Type)
            {
                case RaceEventType.RockHit:
                case RaceEventType.Stumble:
                    React(e.EntrantIndex, FaceExpression.Surprised, 0.9f, 2);
                    break;
                case RaceEventType.WhirlpoolCaught:
                    React(e.EntrantIndex, FaceExpression.Surprised, 1.3f, 2);
                    break;
                case RaceEventType.RockSnag:
                case RaceEventType.DurabilityDamaged:
                case RaceEventType.CourseAccident:
                    React(e.EntrantIndex, FaceExpression.Hurt, 1.2f, 3);
                    break;
                case RaceEventType.FurnaceFailureOccurred:
                    React(e.EntrantIndex, FaceExpression.Battered, 1.8f, 4);
                    break;
                case RaceEventType.DamageStageDown:
                    React(e.EntrantIndex, e.Value >= (int)DamageStage.Battered ? FaceExpression.Battered : FaceExpression.Hurt, 2.0f, 4);
                    break;
                case RaceEventType.EddyTrapped:
                    React(e.EntrantIndex, FaceExpression.Angry, 1.0f, 1);
                    break;
                case RaceEventType.Contact:
                    // ぶつかった側はびっくり、ぶつけられた側はむっ
                    React(e.EntrantIndex, FaceExpression.Surprised, 0.8f, 1);
                    React(e.OtherIndex, FaceExpression.Angry, 0.9f, 1);
                    break;
                case RaceEventType.GoodFlow:
                case RaceEventType.FlowCoreEntered:
                case RaceEventType.BoostPad:
                case RaceEventType.Slipstream:
                    React(e.EntrantIndex, FaceExpression.Excited, 1.0f, 1);
                    break;
                case RaceEventType.PerfectIgnition:
                    React(e.EntrantIndex, FaceExpression.Smug, 1.0f, 2);
                    break;
            }
        }

        /// <param name="elapsedSeconds">レース開始からの秒数（0 以下ならスタート前）。</param>
        public FaceExpression Evaluate(RacerState racer, double elapsedSeconds)
        {
            int index = racer.Index;
            if (racer.IsLost) return FaceExpression.Battered;
            // 引き上げられた: ぐったりしているが、ほっとしている
            if (racer.IsPulledOut) return FaceExpression.Tired;
            if (racer.IsRetired) return FaceExpression.Cry;
            if (racer.IsFinished) return FinishFace(racer.Rank);
            if (elapsedSeconds <= 0) return FaceExpression.Excited;

            TrackRank(racer, elapsedSeconds);
            var reaction = _reactions[index];
            bool reacting = reaction.Remaining > 0f;
            if (reacting && reaction.Priority >= 3) return reaction.Expression;

            switch (racer.FurnacePhase)
            {
                case FurnacePhase.ActiveRisk:
                    return FaceExpression.Desperate;
                case FurnacePhase.Ignition:
                case FurnacePhase.ActiveSafe:
                    return reacting && reaction.Priority >= 2 ? reaction.Expression : FaceExpression.Determined;
            }

            if (reacting) return reaction.Expression;

            // 傷みが進んだら、普段の顔にも出す（Q-10: 数値の代わりに顔で伝える）
            if (racer.DamageStage >= DamageStage.Battered) return FaceExpression.Battered;
            if (racer.DamageStage >= DamageStage.Damaged) return FaceExpression.Tired;
            return racer.Rank == 1 ? FaceExpression.Excited : FaceExpression.Normal;
        }

        private static FaceExpression FinishFace(int rank)
        {
            if (rank == 1) return FaceExpression.Joy;
            if (rank <= 3) return FaceExpression.Smug;
            if (rank <= 5) return FaceExpression.Normal;
            return FaceExpression.Sad;
        }

        /// <summary>順位が上がったら「どや」、下がったら「むっ」。スタート直後の入れ替わりには反応しない。</summary>
        private void TrackRank(RacerState racer, double elapsedSeconds)
        {
            int index = racer.Index;
            int last = _lastRanks[index];
            _lastRanks[index] = racer.Rank;
            if (last == 0 || elapsedSeconds < 4 || last == racer.Rank) return;
            if (racer.Rank < last) React(index, FaceExpression.Smug, 0.9f, 1);
            else React(index, FaceExpression.Angry, 0.7f, 0);
        }

        private void React(int index, FaceExpression expression, float seconds, int priority)
        {
            if (index < 0 || index >= _reactions.Length) return;
            var current = _reactions[index];
            if (current.Remaining > 0f && current.Priority > priority) return;
            _reactions[index] = new Reaction { Expression = expression, Remaining = seconds, Priority = priority };
        }
    }
}
