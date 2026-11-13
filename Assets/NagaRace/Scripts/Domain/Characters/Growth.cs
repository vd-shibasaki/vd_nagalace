using System;
using System.Collections.Generic;
using NagaRace.Domain.Balance;
using NagaRace.Domain.Common;

namespace NagaRace.Domain.Characters
{
    /// <summary>成長タイプ（02 §6 v1.1）。接ぎ木で継承される。</summary>
    public enum GrowthType
    {
        Early,
        Normal,
        Late,
        Lasting,
    }

    /// <summary>成長フェーズ（02 §6）。</summary>
    public enum GrowthPhase
    {
        Young,
        Growing,
        Peak,
        Autumn,
        Withered,
    }

    /// <summary>
    /// 個体ごとの成長曲線。各フェーズの日数は誕生時に成長タイプのレンジから決まる（固定日数にしない）。
    /// </summary>
    public sealed class GrowthProfile
    {
        private static readonly GrowthPhase[] Timed = { GrowthPhase.Young, GrowthPhase.Growing, GrowthPhase.Peak, GrowthPhase.Autumn, GrowthPhase.Withered };

        /// <summary>枯葉期の日数を持たない古いセーブ・設定のときの枯葉期の日数（02 §6.3 普通 12〜16 の中央）。</summary>
        public const int DefaultWitheredDays = 14;

        private const int AutumnIndex = 3;
        private const int WitheredIndex = 4;

        public GrowthProfile(GrowthType type, int youngDays, int growingDays, int peakDays, int autumnDays, int witheredDays = DefaultWitheredDays)
        {
            Type = type;
            PhaseDays = new[] { youngDays, growingDays, peakDays, autumnDays, Math.Max(0, witheredDays) };
        }

        public GrowthType Type { get; }

        /// <summary>【v1.2】誕生時に決めた若葉・成長・最盛・紅葉・枯葉の日数（寿命の縮みを引く前）。合計が寿命（02 §6.3）。</summary>
        public IReadOnlyList<int> PhaseDays { get; }

        /// <summary>寿命（誕生時の日数の合計）。</summary>
        public int LifespanDays
        {
            get
            {
                int sum = 0;
                foreach (int d in PhaseDays) sum += d;
                return sum;
            }
        }

        /// <summary>紅葉期の日数だけを差し替えた複製（配合の寿命効果。Q-21）。</summary>
        public GrowthProfile WithAutumnDays(int autumnDays)
        {
            var d = PhaseDays;
            return new GrowthProfile(Type, d[0], d[1], d[2], autumnDays, d[WitheredIndex]);
        }

        public static GrowthProfile Roll(GrowthType type, BalanceConfig balance, IRandomProvider random)
        {
            var days = new[] { 10, 24, 28, 16, DefaultWitheredDays };
            if (balance.Growth.Types != null && balance.Growth.Types.TryGetValue(type.ToString(), out var t))
            {
                for (int i = 0; i < Timed.Length; i++)
                {
                    // 枯葉期のレンジがない設定でも動くようにする（引く乱数の数は設定の有無で変わる）
                    if (!t.PhaseDays.TryGetValue(Timed[i].ToString(), out var range)) continue;
                    days[i] = random.Range(range[0], range[1] + 1);
                }
            }

            return new GrowthProfile(type, days[0], days[1], days[2], days[3], days[4]);
        }

        /// <summary>
        /// 【v1.2】寿命の縮み（合計 <paramref name="lifespanLossDays"/> 日）を引いた後の各フェーズの日数。
        /// 枯葉期 → 紅葉期の順に削り、最盛期以前は削らない（02 §6.3）。紅葉期の最低日数は縮める側（<see cref="LifespanRules"/>）が守る。
        /// </summary>
        public int[] EffectiveDays(int lifespanLossDays)
        {
            var days = new int[Timed.Length];
            for (int i = 0; i < days.Length; i++) days[i] = PhaseDays[i];

            int loss = Math.Max(0, lifespanLossDays);
            int fromWithered = Math.Min(loss, days[WitheredIndex]);
            days[WitheredIndex] -= fromWithered;
            loss -= fromWithered;
            // 紅葉期は最低1日残す（0日にするとフェーズを飛ばしてしまう）
            days[AutumnIndex] -= Math.Min(loss, Math.Max(0, days[AutumnIndex] - 1));
            return days;
        }

        /// <summary>寿命の縮みを引いた後の寿命。</summary>
        public int EffectiveLifespan(int lifespanLossDays)
        {
            int sum = 0;
            foreach (int d in EffectiveDays(lifespanLossDays)) sum += d;
            return sum;
        }

        /// <summary>生まれてからの日数（0始まり）でのフェーズ。寿命を過ぎても枯葉を返す（散ったかは <see cref="IsLifespanOver"/>）。</summary>
        public GrowthPhase PhaseAt(int ageDays, int lifespanLossDays = 0)
        {
            var days = EffectiveDays(lifespanLossDays);
            int elapsed = 0;
            for (int i = 0; i < Timed.Length; i++)
            {
                elapsed += days[i];
                if (ageDays < elapsed) return Timed[i];
            }

            return GrowthPhase.Withered;
        }

        /// <summary>【v1.2】枯葉期の最終日を過ぎた（散る。02 §6.3, §11.1）。</summary>
        public bool IsLifespanOver(int ageDays, int lifespanLossDays = 0)
        {
            return ageDays >= EffectiveLifespan(lifespanLossDays);
        }

        /// <summary>
        /// 現在のフェーズが終わるまでの残り日数。枯葉は -1（寿命の残りは数値で出さない。Q-22）。
        /// </summary>
        public int DaysLeftInPhase(int ageDays, int lifespanLossDays = 0)
        {
            var days = EffectiveDays(lifespanLossDays);
            int elapsed = 0;
            for (int i = 0; i < WitheredIndex; i++)
            {
                elapsed += days[i];
                if (ageDays < elapsed) return elapsed - ageDays;
            }

            return -1;
        }

        public static string Label(GrowthPhase phase)
        {
            switch (phase)
            {
                case GrowthPhase.Young: return "若葉";
                case GrowthPhase.Growing: return "成長";
                case GrowthPhase.Peak: return "最盛";
                case GrowthPhase.Autumn: return "紅葉";
                default: return "枯葉";
            }
        }

        public static string Label(GrowthType type)
        {
            switch (type)
            {
                case GrowthType.Early: return "早熟";
                case GrowthType.Late: return "晩成";
                case GrowthType.Lasting: return "持続";
                default: return "普通";
            }
        }
    }

    /// <summary>
    /// 【v1.2/Q-7/Q-36】寿命の縮み（02 §6.3, 04 §9.3）。縮んだ寿命は戻らない。
    /// 枯葉期 → 紅葉期の順に削り、最盛期以前は削らない。紅葉期は最低 autumnMinDays 日残し、
    /// 縮んだ時点から最低 minRemainingDays 日は寿命を残す（寿命が突然尽きることはない）。
    /// </summary>
    public static class LifespanRules
    {
        /// <summary>レース1回の縮み量（RiskZone 合計秒・大怪我・高疲労での出走）。上限・最低日数はまだ当てない。</summary>
        public static int RaceLossDays(double overflowSeconds, bool majorInjury, int fatigueAtEntry, BalanceConfig balance)
        {
            var l = balance.Lifespan;
            int days = 0;
            if (overflowSeconds > 1e-9 && l.OverflowDaysPerSecond > 0)
            {
                // 端数切り上げ（0.05秒でも RiskZone に入れば1日）。浮動小数の誤差で1日多くならないよう少し引く
                int overflow = (int)Math.Ceiling(overflowSeconds * l.OverflowDaysPerSecond - 1e-6);
                days += Math.Min(Math.Max(0, overflow), l.OverflowMaxDays);
            }

            if (majorInjury) days += l.MajorInjury;
            if (fatigueAtEntry >= l.HighFatigueThreshold) days += l.HighFatigue;
            return days;
        }

        /// <summary>
        /// 寿命を縮める。実際に縮んだ日数を返す（最低日数の保証で、求めた日数より少なくなることがある）。
        /// </summary>
        public static int ApplyLoss(CharacterState character, int days, int today, BalanceConfig balance)
        {
            if (character == null) throw new ArgumentNullException(nameof(character));
            if (days <= 0) return 0;

            var l = balance.Lifespan;
            var g = character.Growth;
            int current = character.LifespanLossDays;

            // 削れるのは枯葉期の全部と、紅葉期のうち最低日数を超える分だけ
            int cuttable = g.PhaseDays[4] + Math.Max(0, g.PhaseDays[3] - Math.Max(1, l.AutumnMinDays));
            // 縮んだ時点から最低日数は残す
            int remaining = g.EffectiveLifespan(current) - character.AgeDays(today);
            int byRemaining = Math.Max(0, remaining - Math.Max(0, l.MinRemainingDays));

            int actual = Math.Min(days, Math.Min(Math.Max(0, cuttable - current), byRemaining));
            if (actual <= 0) return 0;
            character.LifespanLossDays = current + actual;
            return actual;
        }
    }

    /// <summary>成長フェーズがレース・育成に与える係数と、紅葉以降の衰え（09 M6）。</summary>
    public static class GrowthRules
    {
        public static double TrainingMultiplier(GrowthPhase phase, BalanceConfig balance)
        {
            return Lookup(balance.Growth.TrainingMultiplier, phase.ToString(), 1.0);
        }

        public static double RaceSpeedMultiplier(GrowthPhase phase, BalanceConfig balance)
        {
            return Lookup(balance.Growth.RaceSpeedMultiplier, phase.ToString(), 1.0);
        }

        /// <summary>1日経過したときの衰え。紅葉期は緩やかに、枯葉期ははっきりと能力が下がる（10 E）。</summary>
        public static StatType? DailyDecline(CharacterState character, GrowthPhase phase, BalanceConfig balance, IRandomProvider random)
        {
            double chance = Lookup(balance.Growth.DailyDeclineChance, phase.ToString(), 0);
            // 乱数は毎日2回引く（衰えるか・どの能力か）
            double roll = random.NextDouble();
            var stats = balance.Growth.DeclineStats;
            int pick = stats != null && stats.Length > 0 ? random.Range(0, stats.Length) : 0;
            if (roll >= chance || stats == null || stats.Length == 0) return null;
            if (!Enum.TryParse(stats[pick], out StatType type)) return null;

            character.Stats = character.Stats.With(type, character.Stats[type] - 1);
            return type;
        }

        private static double Lookup(Dictionary<string, double> table, string key, double fallback)
        {
            return table != null && table.TryGetValue(key, out double v) ? v : fallback;
        }
    }
}
