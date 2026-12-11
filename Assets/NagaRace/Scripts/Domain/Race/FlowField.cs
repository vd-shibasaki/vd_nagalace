using System;
using NagaRace.Domain.Balance;
using NagaRace.Domain.Common;

namespace NagaRace.Domain.Race
{
    /// <summary>
    /// 流れの地図（<see cref="FlowProfile"/>）から、横位置ごとの流速の倍率・岩・よどみを求める（04 §5.2【Q-17】）。状態は持たない。
    /// </summary>
    public sealed class FlowField
    {
        private readonly FlowBalance _f;
        private readonly double _racerWidth;
        private readonly double _rockWidthScale;

        public FlowField(BalanceConfig balance, RaceConditions conditions)
        {
            _f = balance.Flow;
            _racerWidth = balance.Lane.RacerWidthMeters;
            // 水が少ないと岩が水面に出て効きが上がる（04 §5.2）
            _rockWidthScale = Lookup(_f.RockWidthScaleByWaterLevel, conditions.WaterLevel.ToString(), 1.0);
            RockSnagScale = Lookup(_f.RockSnagScaleByWaterLevel, conditions.WaterLevel.ToString(), 1.0);
        }

        public double RockSnagScale { get; }

        /// <summary>横位置（-1〜+1）を Segment 中央からの距離（m）に換算する。</summary>
        public double LateralMeters(FlowSegment segment, double lateral)
        {
            double halfFree = Math.Max(0, (segment.Width - _racerWidth) / 2.0);
            return lateral * halfFree;
        }

        /// <summary>Segment 中央からの距離（m）を横位置（-1〜+1。範囲外もそのまま）に換算する。見た目（水面の流れ）を内部と一致させるのに使う。</summary>
        public double LateralFromMeters(FlowSegment segment, double meters)
        {
            double halfFree = Math.Max(0.01, (segment.Width - _racerWidth) / 2.0);
            return meters / halfFree;
        }

        /// <summary>
        /// 流速の倍率。流心で上がり、岸で下がる。岩の脇の速い筋で上がり、岩の裏のよどみで下がる。渦は含めない（浮力で変わるため）。
        /// </summary>
        public double Multiplier(FlowSegment segment, double offset, double lateral)
        {
            var flow = segment.Flow;
            if (flow.IsFlat) return 1.0;

            double t = offset / segment.Length;
            double m = 1.0 + flow.CoreBoost * flow.CoreProximity(lateral, t) - flow.BankSlow * flow.BankProximity(lateral);
            if (flow.Rocks.Count == 0) return m;

            double x = LateralMeters(segment, lateral);
            foreach (var rock in flow.Rocks)
            {
                double half = RockHalfWidth(rock);
                double dx = Math.Abs(x - LateralMeters(segment, rock.Lateral));
                if (offset >= rock.Offset - _f.SideLaneLeadMeters && offset <= rock.End && dx > half && dx <= half + _f.SideLaneWidthMeters)
                {
                    m += _f.SideLaneBoost;
                }
                else if (offset > rock.End && offset <= rock.End + EddyLength(rock) && dx <= half)
                {
                    m -= _f.EddySlow;
                }
            }

            return m;
        }

        /// <summary>この位置で当たる岩（出走者の幅を含めて重なる岩）。無ければ null。</summary>
        public Rock RockAt(FlowSegment segment, double offset, double lateral)
        {
            var rocks = segment.Flow.Rocks;
            if (rocks.Count == 0) return null;
            double x = LateralMeters(segment, lateral);
            foreach (var rock in rocks)
            {
                if (offset < rock.Offset || offset > rock.End) continue;
                if (Math.Abs(x - LateralMeters(segment, rock.Lateral)) < RockHalfWidth(rock) + _racerWidth / 2.0) return rock;
            }

            return null;
        }

        /// <summary>この位置で乗る加速の帯（葉っぱの中心が帯の幅＋出走者の幅の半分以内）。無ければ null。</summary>
        public BoostPad BoostAt(FlowSegment segment, double offset, double lateral)
        {
            var boosts = segment.Flow.Boosts;
            if (boosts.Count == 0) return null;
            double x = LateralMeters(segment, lateral);
            foreach (var boost in boosts)
            {
                if (offset < boost.Offset || offset > boost.End) continue;
                if (Math.Abs(x - LateralMeters(segment, boost.Lateral)) < (boost.WidthMeters + _racerWidth) / 2.0) return boost;
            }

            return null;
        }

        /// <summary>この位置で当たる邪魔物（流木・水草。出走者の幅を含めて重なるもの）。無ければ null。</summary>
        public Hazard HazardAt(FlowSegment segment, double offset, double lateral)
        {
            var hazards = segment.Flow.Hazards;
            if (hazards.Count == 0) return null;
            double x = LateralMeters(segment, lateral);
            foreach (var hazard in hazards)
            {
                if (offset < hazard.Offset || offset > hazard.End) continue;
                if (Math.Abs(x - LateralMeters(segment, hazard.Lateral)) < (hazard.WidthMeters + _racerWidth) / 2.0) return hazard;
            }

            return null;
        }

        /// <summary>流れが遅い度合い 0〜1（岸の遅い帯・岩の裏のよどみ。見た目で「遅い所」を示すのに使う）。</summary>
        public double Slowness(FlowSegment segment, double offset, double lateral)
        {
            double m = Multiplier(segment, offset, lateral);
            return Math.Max(0, Math.Min(1, (1.0 - m) / 0.15));
        }

        /// <summary>岩の裏のよどみにいるか。</summary>
        public bool InEddy(FlowSegment segment, double offset, double lateral)
        {
            var rocks = segment.Flow.Rocks;
            if (rocks.Count == 0) return false;
            double x = LateralMeters(segment, lateral);
            foreach (var rock in rocks)
            {
                if (offset > rock.End && offset <= rock.End + EddyLength(rock) && Math.Abs(x - LateralMeters(segment, rock.Lateral)) <= RockHalfWidth(rock)) return true;
            }

            return false;
        }

        /// <summary>この位置に足される荒れ（流心で高く、岸で低い。姿勢崩れに使う）。</summary>
        public double RoughnessAdd(FlowSegment segment, double offset, double lateral)
        {
            var flow = segment.Flow;
            if (flow.IsFlat) return 0;
            double t = offset / segment.Length;
            return _f.CoreRoughnessAdd * flow.CoreProximity(lateral, t) - _f.BankRoughnessRelief * flow.BankProximity(lateral);
        }

        /// <summary>渦の中での速度倍率。浮力が高いほど抜けやすい。</summary>
        public double WhirlpoolSpeedFactor(Whirlpool whirlpool, int buoyancy)
        {
            if (whirlpool == null) return 1.0;
            double relief = MathUtil.LerpByStat(_f.WhirlpoolReliefByBuoyancy, buoyancy);
            return 1.0 - whirlpool.Strength * _f.WhirlpoolSlow * (1.0 - relief);
        }

        public double RockHalfWidth(Rock rock) => rock.WidthMeters * _rockWidthScale / 2.0;

        public double EddyLength(Rock rock) => rock.WidthMeters * _rockWidthScale * _f.EddyLengthPerWidth;

        private static double Lookup(System.Collections.Generic.Dictionary<string, double> table, string key, double fallback)
        {
            return table != null && table.TryGetValue(key, out double value) ? value : fallback;
        }
    }
}
