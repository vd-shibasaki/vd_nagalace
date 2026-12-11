using System;
using System.Collections.Generic;
using NagaRace.Domain.Balance;
using NagaRace.Domain.Common;

namespace NagaRace.Domain.Race
{
    /// <summary>葉脈炉の状態（04 §8.1・§8.6）。</summary>
    public enum FurnacePhase
    {
        /// <summary>待機中。クールダウン外なら始動できる。</summary>
        Ready,
        /// <summary>始動入力後の立ち上がり（起動ラグ）。</summary>
        Ignition,
        /// <summary>稼働中・予算の範囲内。</summary>
        ActiveSafe,
        /// <summary>稼働中・予算を使い切った後（UI 表示は「OVER FLOW」）。</summary>
        ActiveRisk,
        /// <summary>解除後の冷却中。</summary>
        Cooldown,
        /// <summary>故障。このレース中は再始動できない。</summary>
        Broken,
    }

    /// <summary>故障の重さ（04 §8.4）。</summary>
    public enum FurnaceFailure
    {
        None,
        MinorDamage,
        FurnaceDamage,
        Blow,
        Critical,
    }

    /// <summary>
    /// 炉能力と状態から、秒数・倍率・故障率を求める（04 §8.2〜8.6）。状態は持たない。
    /// </summary>
    public sealed class FurnaceRules
    {
        private static readonly FurnaceFailure[] Severities =
        {
            FurnaceFailure.MinorDamage, FurnaceFailure.FurnaceDamage, FurnaceFailure.Blow, FurnaceFailure.Critical,
        };

        private readonly FurnaceBalance _f;

        public FurnaceRules(BalanceConfig balance)
        {
            _f = balance.Furnace;
        }

        public double AccelMultiplier => _f.AccelMultiplier;
        public double ContactSlowdownMultiplier => _f.ContactSlowdownMultiplier;
        public double BlockReactionMultiplier => _f.BlockReactionMultiplier;
        public double PoorZoneStumbleMultiplier => _f.PoorZoneStumbleMultiplier;

        public double IgnitionLag(RaceEntrant e) => MathUtil.LerpByStat(_f.IgnitionLagSecondsByStartup, e.Furnace.Startup);
        /// <summary>
        /// 解除後の冷却秒数（04 §8.1）。1回の稼働で使った秒数を表で引き、炉能力「冷却」の倍率を掛ける。
        /// 小出しに使えば冷却は短く、長く回すほど急に長くなる。
        /// </summary>
        public double Cooldown(RaceEntrant e, double activeSeconds)
        {
            double seconds = Interpolate(_f.CooldownByActiveSeconds, Math.Max(0, activeSeconds));
            double multiplier = _f.CooldownMultiplierByCooling != null ? MathUtil.LerpByStat(_f.CooldownMultiplierByCooling, e.Furnace.Cooling) : 1.0;
            return Math.Max(0, seconds * multiplier);
        }
        public double Fragility(RaceEntrant e) => MathUtil.LerpByStat(_f.FragilityByFurnaceDurability, e.Furnace.Durability);
        public double OutputBoost(RaceEntrant e) => MathUtil.LerpByStat(_f.OutputBoostRange, e.Furnace.Output);

        // ---------------- 予算と予熱（04 §8.6） ----------------

        /// <summary>予算の土台（秒）= 炉能力「臨界」× 調子の倍率。予熱の結果を掛ける前の値。</summary>
        public double BaseBudget(RaceEntrant e)
        {
            double baseSeconds = MathUtil.LerpByStat(_f.BudgetSecondsByCritical, e.Furnace.CriticalDuration);
            return baseSeconds * Lookup(_f.BudgetConditionMultiplier, e.Condition.ToString(), 1.0);
        }

        /// <summary>予熱ゲージ上の安全ライン（0〜1）。炉耐久・調子が良いほど高い。</summary>
        public double SafeLine(RaceEntrant e)
        {
            var p = _f.Preheat;
            double line = MathUtil.LerpByStat(p.SafeLineByFurnaceDurability, e.Furnace.Durability)
                + Lookup(p.SafeLineConditionShift, e.Condition.ToString(), 0.0);
            return Math.Max(0.05, Math.Min(0.95, line));
        }

        /// <summary>予熱で止めた位置から、予算の倍率と「熱いまま」の大きさを求める。stop が null なら押さなかった。</summary>
        public (double multiplier, double hotStartOverrunSeconds) Preheat(double? stop, double safeLine)
        {
            var p = _f.Preheat;
            if (stop == null) return (p.NoInputMultiplier, 0);

            double s = MathUtil.Clamp01(stop.Value);
            if (s <= safeLine)
            {
                // ラインから NearWindow 以上手前なら FarMultiplier、ライン直前に向けて 1.0 まで上がる
                double t = p.NearWindow > 0 ? MathUtil.Clamp01((s - (safeLine - p.NearWindow)) / p.NearWindow) : 1.0;
                return (MathUtil.Lerp(p.FarMultiplier, 1.0, t), 0);
            }

            double over = MathUtil.Clamp01((s - safeLine) / Math.Max(0.01, 1.0 - safeLine));
            return (MathUtil.Lerp(p.OverMultiplierRange[0], p.OverMultiplierRange[1], over), over * p.HotStartMaxOverrunSeconds);
        }

        // ---------------- 稼働中 ----------------

        /// <summary>
        /// 稼働時間に応じたブースト倍率（04 §8.3【Q-36】）。始動からの秒数で rampStart → rampAtFull、
        /// RiskZone に入ってからは rampMax へ近づく。
        /// </summary>
        public double Ramp(double activeSeconds, double riskSeconds)
        {
            double t = _f.RampFullSeconds > 0 ? Math.Min(1.0, activeSeconds / _f.RampFullSeconds) : 1.0;
            double value = MathUtil.Lerp(_f.RampStart, _f.RampAtFull, t);
            if (riskSeconds <= 0) return value;

            double k = 1.0 - Math.Exp(-riskSeconds / Math.Max(0.01, _f.RiskRampTimeConstantSeconds));
            return value + (Math.Max(value, _f.RampMax) - value) * k;
        }

        /// <summary>勝負所の区分ごとのブースト倍率。</summary>
        public double ZoneMultiplier(FurnaceZone zone) => Lookup(_f.ZoneBoostMultiplier, zone.ToString(), 1.0);

        /// <summary>速度倍率（1 + ブースト × 伸び × 勝負所 × 炉冷まし）。</summary>
        public double SpeedMultiplier(RaceEntrant e, double activeSeconds, double riskSeconds, FurnaceZone zone, double coolMultiplier)
        {
            return 1.0 + OutputBoost(e) * Ramp(activeSeconds, riskSeconds) * ZoneMultiplier(zone) * coolMultiplier;
        }

        /// <summary>この Tick の始動がぴったり始動か。炉ボタンの脈の頂点（周期の倍数）から ± 判定幅以内。</summary>
        public bool IsPerfectIgnition(int tick, double deltaTime)
        {
            if (_f.PulsePeriodSeconds <= 0 || _f.PerfectIgnitionWindowSeconds <= 0) return false;
            double phase = tick * deltaTime % _f.PulsePeriodSeconds;
            double fromPeak = Math.Min(phase, _f.PulsePeriodSeconds - phase);
            return fromPeak <= _f.PerfectIgnitionWindowSeconds + 1e-9;
        }

        /// <summary>
        /// 1秒あたり故障率。overrunSeconds は予算0以降の累積秒＋「熱いまま」の分。耐久が低く疲労が高いほど上がる（10 B-04）。
        /// </summary>
        public double HazardPerSecond(RaceEntrant e, double overrunSeconds)
        {
            if (overrunSeconds <= 0) return 0;
            double durabilityRatio = e.MaxDurability > 0 ? (double)e.Durability / e.MaxDurability : 0;
            double damageModifier = 1.0 + (1.0 - MathUtil.Clamp01(durabilityRatio)) * (_f.DamageModifierAtZeroDurability - 1.0);
            double fatigueModifier = 1.0 + Math.Max(0, e.Fatigue - 50) / 50.0 * (_f.FatigueModifierAtMax - 1.0);
            return _f.RiskRampPerSecond * overrunSeconds * Fragility(e) * damageModifier * fatigueModifier;
        }

        /// <summary>故障の重さを抽選する。引っ張った時間が長いほど重い側へ寄る。</summary>
        public FurnaceFailure RollSeverity(IRandomProvider random, double overrunSeconds)
        {
            var w = _f.FailureSeverityWeights;
            double t = MathUtil.Clamp01(overrunSeconds / Math.Max(0.01, w.LongOverrunSeconds));
            var weights = new double[Severities.Length];
            double total = 0;
            for (int i = 0; i < Severities.Length; i++)
            {
                string key = Severities[i].ToString();
                weights[i] = MathUtil.Lerp(Lookup(w.Short, key, 0), Lookup(w.Long, key, 0), t);
                total += weights[i];
            }

            double roll = random.NextDouble() * total;
            for (int i = 0; i < Severities.Length; i++)
            {
                roll -= weights[i];
                if (roll < 0) return Severities[i];
            }

            return Severities[Severities.Length - 1];
        }

        public double MinorSlowdown => _f.MinorSlowdown;
        public double MinorStunSeconds => _f.MinorStunSeconds;
        public double BlowSlowdown => _f.BlowSlowdown;
        public double BlowStunSeconds => _f.BlowStunSeconds;
        public double NpcFinalStretchProgress => _f.NpcFinalStretchProgress;
        public double NpcPreheatNoise => _f.NpcPreheatNoise;

        /// <summary>[[x, y], ...]（x の昇順）を線形補間する。範囲の外は端の値。表が無ければ 0。</summary>
        private static double Interpolate(double[][] table, double x)
        {
            if (table == null || table.Length == 0) return 0;
            if (x <= table[0][0]) return table[0][1];
            for (int i = 1; i < table.Length; i++)
            {
                if (x > table[i][0]) continue;
                double x0 = table[i - 1][0], x1 = table[i][0];
                double t = x1 > x0 ? (x - x0) / (x1 - x0) : 1.0;
                return MathUtil.Lerp(table[i - 1][1], table[i][1], t);
            }

            return table[table.Length - 1][1];
        }

        private static double Lookup(Dictionary<string, double> table, string key, double fallback)
        {
            return table != null && table.TryGetValue(key, out double v) ? v : fallback;
        }
    }
}
