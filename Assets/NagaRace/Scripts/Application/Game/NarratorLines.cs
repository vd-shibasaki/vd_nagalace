using System;
using NagaRace.Domain.Balance;
using NagaRace.Domain.Characters;
using NagaRace.Domain.Race;

namespace NagaRace.Application.Game
{
    /// <summary>【v1.2】寿命の段階（02 §15）。残り日数は画面に出さず、この段階で語り手が伝える。</summary>
    public enum LifespanStage
    {
        /// <summary>紅葉期より前（寿命には触れない）。</summary>
        Plenty,
        /// <summary>紅葉期。</summary>
        AutumnSigns,
        /// <summary>残り12日（1季）以下。</summary>
        LastSeason,
        /// <summary>残り4日（1週）以下。</summary>
        Soon,
    }

    /// <summary>語り手のひとことの重さ（画面での目立たせ方に使う）。</summary>
    public enum NarratorTone
    {
        Calm,
        Notice,
        Warning,
    }

    /// <summary>語り手のひとこと。</summary>
    public sealed class NarratorLine
    {
        public NarratorLine(string text, NarratorTone tone)
        {
            Text = text ?? string.Empty;
            Tone = tone;
        }

        public string Text { get; }
        public NarratorTone Tone { get; }
    }

    /// <summary>
    /// 【v1.2/U-02】語り手のひとこと（02 §15, 16 U-02）。
    /// 数値で出さない情報（寿命・調子・疲労・耐久の傷み）を、内部の段階と<b>固定で対応する</b>言葉で伝える（嘘をつかない）。
    /// 3人の語り手の言い回しの違いは未決（13）なので、いまは1つの言い回しだけを持つ。
    /// TODO(Q-6/13): 語り手ごとの言い回しと得意・不得意を入れるときは、このクラスを語り手の定義データから引く形にする
    /// </summary>
    public static class NarratorLines
    {
        /// <summary>最後の季節（残り12日以下）のしきい値（02 §15 暫定）。</summary>
        public const int LastSeasonDays = 12;
        /// <summary>間もなく（残り4日以下）のしきい値（02 §15 暫定）。</summary>
        public const int SoonDays = 4;
        /// <summary>疲れの段階の境目（ホームの表情と同じ）。</summary>
        public const int TiredFatigue = 55;
        public const int ExhaustedFatigue = 75;

        public static LifespanStage StageOf(CharacterState c, int today)
        {
            if (c == null) throw new ArgumentNullException(nameof(c));
            var phase = c.PhaseOn(today);
            if (phase < GrowthPhase.Autumn) return LifespanStage.Plenty;
            int remaining = c.Growth.EffectiveLifespan(c.LifespanLossDays) - c.AgeDays(today);
            if (remaining <= SoonDays) return LifespanStage.Soon;
            if (remaining <= LastSeasonDays) return LifespanStage.LastSeason;
            return LifespanStage.AutumnSigns;
        }

        public static NarratorLine Lifespan(LifespanStage stage, string name)
        {
            switch (stage)
            {
                case LifespanStage.Soon: return new NarratorLine($"{name}と走れるのは、あと少しだ。", NarratorTone.Warning);
                case LifespanStage.LastSeason: return new NarratorLine($"次の季節は越せないかもしれない。{name}との時間を大事にしよう。", NarratorTone.Notice);
                case LifespanStage.AutumnSigns: return new NarratorLine($"{name}の葉の色が変わってきたね。", NarratorTone.Calm);
                default: return null;
            }
        }

        /// <summary>調子（Q-22: 段階名は出さない）。</summary>
        public static NarratorLine Condition(NagaRace.Domain.Characters.Condition condition, string name)
        {
            switch (condition)
            {
                case NagaRace.Domain.Characters.Condition.Excellent: return new NarratorLine($"{name}、今日は葉脈がきらきらしてる。走りたくてうずうずしてるよ。", NarratorTone.Calm);
                case NagaRace.Domain.Characters.Condition.Good: return new NarratorLine($"{name}は機嫌がいいみたい。", NarratorTone.Calm);
                case NagaRace.Domain.Characters.Condition.Poor: return new NarratorLine($"{name}、なんだか元気がないね。", NarratorTone.Notice);
                case NagaRace.Domain.Characters.Condition.Terrible: return new NarratorLine($"{name}がしょんぼりしてる。今は無理をさせたくないな。", NarratorTone.Warning);
                default: return new NarratorLine($"{name}はいつもどおりだね。", NarratorTone.Calm);
            }
        }

        /// <summary>疲れ（Q-22: 数値・段階名は出さない）。疲れていなければ null。</summary>
        public static NarratorLine Fatigue(int fatigue, string name)
        {
            if (fatigue >= ExhaustedFatigue) return new NarratorLine($"{name}はくたくただ。このまま無理をさせると、晩年が短くなってしまう。", NarratorTone.Warning);
            if (fatigue >= TiredFatigue) return new NarratorLine($"{name}、だいぶ疲れがたまってるね。そろそろ休ませよう。", NarratorTone.Notice);
            return null;
        }

        /// <summary>傷み（Q-10）。傷んでいなければ null。</summary>
        public static NarratorLine Wound(int durability, DurabilityBalance balance, string name)
        {
            switch (DamageStages.Of(durability, balance))
            {
                case DamageStage.Critical: return new NarratorLine($"{name}はぼろぼろだ…。この状態で川に出すのは危ない。", NarratorTone.Warning);
                case DamageStage.Battered: return new NarratorLine($"{name}の葉があちこち傷んでる。しっかり休ませてあげて。", NarratorTone.Warning);
                case DamageStage.Damaged: return new NarratorLine($"{name}、葉に傷が目立ってきたね。", NarratorTone.Notice);
                default: return null;
            }
        }

        /// <summary>
        /// ホームで出すひとこと。いちばん気をつけてほしいことを1つ選ぶ（02 §15, 03 §3）。
        /// 優先: 寿命が間もなく → 傷みが重い → くたくた → 寿命が最後の季節 → 疲れ・不調 → 紅葉 → 調子。
        /// </summary>
        public static NarratorLine Home(CharacterState c, int today, BalanceConfig balance)
        {
            if (c == null) return new NarratorLine("新しい若葉を迎えに行こう。親木園で待ってるよ。", NarratorTone.Calm);
            string name = c.Name;
            var stage = StageOf(c, today);
            var wound = Wound(c.Durability, balance.Durability, name);
            var fatigue = Fatigue(c.Fatigue, name);

            if (stage == LifespanStage.Soon) return Lifespan(stage, name);
            if (wound != null && wound.Tone == NarratorTone.Warning) return wound;
            if (fatigue != null && fatigue.Tone == NarratorTone.Warning) return fatigue;
            if (stage == LifespanStage.LastSeason) return Lifespan(stage, name);
            if (fatigue != null) return fatigue;
            if (wound != null) return wound;
            var condition = Condition(c.Condition, name);
            if (condition.Tone != NarratorTone.Calm) return condition;
            if (stage == LifespanStage.AutumnSigns) return Lifespan(stage, name);
            return condition;
        }

        /// <summary>調子が変わったときのひとこと（ならしの結果など）。変わっていなければ null。</summary>
        public static NarratorLine ConditionChanged(NagaRace.Domain.Characters.Condition before, NagaRace.Domain.Characters.Condition after, string name)
        {
            if (before == after) return null;
            // Condition は Excellent が 0。値が小さくなったら上向き
            return after < before
                ? new NarratorLine($"{name}、表情が明るくなったね。", NarratorTone.Calm)
                : new NarratorLine($"{name}、ちょっと元気をなくしたみたい。", NarratorTone.Notice);
        }

        /// <summary>疲れの変化（休養・ならしの結果）。</summary>
        public static NarratorLine FatigueChanged(int before, int after, string name)
        {
            if (after < before)
            {
                return after < TiredFatigue
                    ? new NarratorLine($"{name}はすっきりした顔をしてる。", NarratorTone.Calm)
                    : new NarratorLine($"{name}、少し疲れが抜けたけど、まだ休みが要りそうだ。", NarratorTone.Notice);
            }

            var tired = Fatigue(after, name);
            if (tired != null) return tired;
            return after > before ? new NarratorLine($"{name}、いい汗をかいたね。", NarratorTone.Calm) : null;
        }
    }
}
