using System;
using NagaRace.Domain.Balance;
using NagaRace.Domain.Characters;
using NagaRace.Domain.Common;

namespace NagaRace.Domain.Race
{
    /// <summary>
    /// 04 §4.1 の targetSpeed と加速追従を計算する。
    /// </summary>
    public sealed class SpeedCalculator
    {
        private readonly BalanceConfig _balance;
        private readonly RaceConditions _conditions;
        private readonly double _waterLevelModifier;
        private readonly double _roughnessAdd;
        private readonly double _stumbleMultiplier;
        private readonly AffinityType _distanceAffinity;

        public SpeedCalculator(BalanceConfig balance, RaceConditions conditions, RaceCourse course)
        {
            _balance = balance;
            _conditions = conditions;
            // 水量と大会の格（格が上ほど流れが速い: 04 §2.2）
            _waterLevelModifier = Lookup(balance.Conditions.WaterLevelFlowModifier, conditions.WaterLevel.ToString(), 1.0) * conditions.FlowSpeedMultiplier;
            _roughnessAdd = conditions.WaterLevel == WaterLevel.High ? balance.Conditions.HighWaterRoughnessAdd : 0.0;
            // 【16 B-01】天候: 雨で水面が荒れ（浮力・安定が効く）、風であおられて姿勢を崩しやすい（安定が効く）
            string weather = conditions.Weather.ToString();
            _roughnessAdd += Lookup(balance.Conditions.WeatherRoughnessAdd, weather, 0.0);
            _stumbleMultiplier = Lookup(balance.Conditions.WeatherStumbleMultiplier, weather, 1.0);
            JitterMultiplier = Lookup(balance.Conditions.WeatherJitterMultiplier, weather, 1.0);
            _distanceAffinity = DistanceAffinityOf(course.Distance, balance.Affinity.DistanceBands);
            Flow = new FlowField(balance, conditions);
        }

        public AffinityType DistanceAffinity => _distanceAffinity;

        /// <summary>【16 B-01】天候による、区間ごとの速さのゆらぎの倍率。</summary>
        public double JitterMultiplier { get; }

        /// <summary>【Q-17】流れの地図の計算。</summary>
        public FlowField Flow { get; }

        /// <summary>天候補正込みの Segment 危険度（1〜4）。</summary>
        public int EffectiveDanger(FlowSegment segment)
        {
            int add = WeatherDangerAdd(_balance, _conditions.Weather);
            return MathUtil.Clamp(segment.Danger + add, 1, 4);
        }

        /// <summary>天候による危険度の上乗せ（大雨 +1、台風 +2 など。2026-11-27）。</summary>
        public static int WeatherDangerAdd(BalanceConfig balance, Weather weather)
        {
            var table = balance.Conditions.WeatherDangerAdd;
            if (table != null && table.TryGetValue(weather.ToString(), out int add)) return add;
            return weather == Weather.HeavyRain ? balance.Conditions.HeavyRainDangerAdd : 0;
        }

        /// <summary>レース中に変化しない倍率（流速・調子・疲労・距離適性）。</summary>
        public double StaticFactor(RaceEntrant entrant)
        {
            double flowRate = MathUtil.LerpByStat(_balance.Stats.FlowRateRange, entrant.Stats.FlowSpeed);
            double condition = Lookup(_balance.Condition.SpeedModifier, entrant.Condition.ToString(), 1.0);
            return flowRate * condition * FatigueModifier(entrant.Fatigue) * AffinityModifier(entrant.Affinities[_distanceAffinity]) * entrant.SpeedMultiplier;
        }

        /// <summary>
        /// 出走表の予想に使う倍率（流速・距離適性・成長フェーズ）。
        /// 調子・疲労は見えない値なので含めない（12 画面に数値で出さないもの。16 U-06）。
        /// </summary>
        public double PublicStaticFactor(RaceEntrant entrant)
        {
            double flowRate = MathUtil.LerpByStat(_balance.Stats.FlowRateRange, entrant.Stats.FlowSpeed);
            return flowRate * AffinityModifier(entrant.Affinities[_distanceAffinity]) * entrant.SpeedMultiplier;
        }

        /// <summary>
        /// 横位置・ゆらぎ・スタンを除いた「その Segment での期待速度」。進路選択の見積もりに使う。
        /// </summary>
        public double ExpectedSpeed(RaceEntrant entrant, double staticFactor, FlowSegment segment)
        {
            return segment.BaseFlowSpeed
                * _waterLevelModifier
                * staticFactor
                * TerrainAffinityModifier(entrant.Affinities, segment)
                * RoughnessModifier(entrant.Stats.Buoyancy, segment);
        }

        public double TargetSpeed(RacerState racer)
        {
            var segment = racer.Segment;
            double t = racer.Offset / segment.Length;
            double speed = ExpectedSpeed(racer.Entrant, racer.StaticSpeedFactor, segment)
                * Flow.Multiplier(segment, racer.Offset, racer.Lateral)
                * Flow.WhirlpoolSpeedFactor(segment.Flow.WhirlpoolAt(racer.Lateral, t), racer.Entrant.Stats.Buoyancy)
                * racer.SegmentJitter;
            if (racer.StunRemaining > 0)
            {
                speed *= _balance.Stats.StunSpeedFactor;
            }

            // 岩に引っかかっている間はほとんど進まない（04 §5.2）
            if (racer.SnagRemaining > 0)
            {
                speed *= _balance.Flow.RockSnagSpeedFactor;
            }

            return speed;
        }

        /// <summary>荒れた水面で姿勢を崩す確率（1秒あたり）。安定が高いほど低い。</summary>
        public double StumbleHazardPerSecond(RaceEntrant entrant, FlowSegment segment, double extraRoughness = 0)
        {
            double roughness = MathUtil.Clamp01(segment.Roughness + _roughnessAdd + extraRoughness);
            return roughness * _balance.Stats.StumbleRatePerSecond * _stumbleMultiplier
                * MathUtil.LerpByStat(_balance.Stats.StumbleHazardByStability, entrant.Stats.Stability);
        }

        /// <summary>加速度（m/s²）。</summary>
        public double AccelRate(RaceEntrant entrant)
        {
            return MathUtil.LerpByStat(_balance.Stats.AccelRateRange, entrant.Stats.Acceleration);
        }

        private double FatigueModifier(int fatigue)
        {
            var f = _balance.Fatigue;
            if (fatigue <= f.SpeedPenaltyStart) return 1.0;
            double t = (fatigue - f.SpeedPenaltyStart) / (100.0 - f.SpeedPenaltyStart);
            return 1.0 - f.SpeedPenaltyAtMax * MathUtil.Clamp01(t);
        }

        private double RoughnessModifier(int buoyancy, FlowSegment segment)
        {
            double roughness = MathUtil.Clamp01(segment.Roughness + _roughnessAdd);
            return 1.0 - roughness * MathUtil.LerpByStat(_balance.Stats.RoughnessPenaltyByBuoyancy, buoyancy);
        }

        private double TerrainAffinityModifier(Affinities affinities, FlowSegment segment)
        {
            double modifier = 1.0;
            if (segment.HasTag(SegmentTags.Rapid)) modifier *= AffinityModifier(affinities[AffinityType.Rapid]);
            if (segment.HasTag(SegmentTags.Whirlpool)) modifier *= AffinityModifier(affinities[AffinityType.Whirlpool]);
            if (segment.HasTag(SegmentTags.Narrow)) modifier *= AffinityModifier(affinities[AffinityType.Narrow]);
            if (segment.WaterDepth >= _balance.Affinity.DeepWaterDepthMin) modifier *= AffinityModifier(affinities[AffinityType.Deep]);
            return modifier;
        }

        private double AffinityModifier(int value)
        {
            return MathUtil.LerpByStat(_balance.Affinity.ModifierRange, value);
        }

        private static AffinityType DistanceAffinityOf(double distance, DistanceBands bands)
        {
            if (distance <= bands.SprintMax) return AffinityType.Sprint;
            if (distance >= bands.LongMin) return AffinityType.Long;
            return AffinityType.Middle;
        }

        private static double Lookup(System.Collections.Generic.Dictionary<string, double> table, string key, double fallback)
        {
            return table != null && table.TryGetValue(key, out double value) ? value : fallback;
        }
    }
}
