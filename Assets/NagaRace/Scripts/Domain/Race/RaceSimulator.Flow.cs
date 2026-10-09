using System;
using NagaRace.Domain.Characters;
using NagaRace.Domain.Common;

namespace NagaRace.Domain.Race
{
    /// <summary>
    /// 川の横断面（04 §5.2【Q-17】）: 流心・よどみ・渦の状態、岩との衝突と引っかかり、位置取り AI。
    /// プレイヤーは進路を操作しない。葉っぱの AI が流れを読んで横位置を選ぶ（Q-16: 関われるのはレース前の AI作戦だけ）。
    /// </summary>
    public sealed partial class RaceSimulator
    {
        /// <summary>流心に乗った実況を同じ出走者で続けて出さない間隔（秒）。</summary>
        private const double CoreEventIntervalSeconds = 4.0;

        private FlowField Flow => _speed.Flow;

        // 位置取りの計算用の作業領域（毎回の確保を避ける）
        private readonly FlowSegment[] _planSegments = new FlowSegment[4];
        private readonly double[] _planOffsets = new double[4];
        private readonly FlowSegment[] _rockSegments = new FlowSegment[64];
        private readonly double[] _rockOffsets = new double[64];

        /// <summary>この Tick の流れの状態を更新し、岩に当たったら処理する。</summary>
        private void UpdateFlowState(RacerState racer, int tick, double dt)
        {
            var segment = racer.Segment;
            var flow = segment.Flow;
            racer.FlowMultiplierSum += Flow.Multiplier(segment, racer.Offset, racer.Lateral) * dt;
            racer.FlowSampleSeconds += dt;
            if (flow.IsFlat)
            {
                racer.InCore = racer.InEddy = racer.InWhirlpool = false;
                racer.LastRockHit = null;
                return;
            }

            double t = racer.Offset / segment.Length;
            bool inCore = flow.CoreBoost > 0 && flow.CoreProximity(racer.Lateral, t) >= 0.5;
            if (inCore)
            {
                racer.CoreSeconds += dt;
                if (!racer.InCore && tick - racer.LastCoreEventTick >= CoreEventIntervalSeconds * TickRate)
                {
                    racer.LastCoreEventTick = tick;
                    _events.Add(new RaceEvent(tick, RaceEventType.FlowCoreEntered, racer.Index, segment.Id));
                }
            }

            racer.InCore = inCore;

            bool inEddy = Flow.InEddy(segment, racer.Offset, racer.Lateral);
            if (inEddy && !racer.InEddy) _events.Add(new RaceEvent(tick, RaceEventType.EddyTrapped, racer.Index, segment.Id));
            racer.InEddy = inEddy;

            bool inWhirl = flow.WhirlpoolAt(racer.Lateral, t) != null;
            if (inWhirl && !racer.InWhirlpool) _events.Add(new RaceEvent(tick, RaceEventType.WhirlpoolCaught, racer.Index, segment.Id));
            racer.InWhirlpool = inWhirl;

            var rock = Flow.RockAt(segment, racer.Offset, racer.Lateral);
            if (rock == null)
            {
                racer.LastRockHit = null;
            }
            else if (rock != racer.LastRockHit && racer.SnagRemaining <= 0)
            {
                HitRock(racer, rock, tick);
            }
        }

        /// <summary>
        /// 岩に正面から当たった。減速＋姿勢崩れ、まれに引っかかって止まる。通常の事故なので Critical / Lost にはつながらない。
        /// </summary>
        private void HitRock(RacerState racer, Rock rock, int tick)
        {
            var f = _balance.Flow;
            var stats = racer.Entrant.Stats;
            racer.LastRockHit = rock;
            racer.RockHits++;

            double slowdown = MathUtil.LerpByStat(f.RockSlowdownByStability, stats.Stability);
            _pendingSpeed[racer.Index] = Math.Min(_pendingSpeed[racer.Index], racer.CurrentSpeed * (1.0 - slowdown));
            racer.StunRemaining = Math.Max(racer.StunRemaining, MathUtil.LerpByStat(_balance.Stats.StunSecondsByStability, stats.Stability));
            _events.Add(new RaceEvent(tick, RaceEventType.RockHit, racer.Index, racer.Segment.Id, -1, slowdown));
            ApplyDamage(racer, f.RockDamage, DamageCause.Contact, tick, majorIncident: false);
            if (racer.IsOut) return;

            // 引っかかり: 判断と浮力が高いほど起きにくい。乱数は必ず1回引く
            double snagRoll = racer.ContactRandom.NextDouble();
            double snagChance = MathUtil.LerpByStat(f.RockSnagChanceBySkill, (stats.Judgement + stats.Buoyancy) / 2) * Flow.RockSnagScale;
            if (snagRoll < snagChance)
            {
                racer.SnagRemaining = MathUtil.Lerp(f.RockSnagSeconds[0], f.RockSnagSeconds[1], racer.ContactRandom.NextDouble());
                racer.RockSnags++;
                _events.Add(new RaceEvent(tick, RaceEventType.RockSnag, racer.Index, racer.Segment.Id, -1, racer.SnagRemaining));
            }

            // 岩の脇へ逃げる（今いる側へ）
            double rockX = Flow.LateralMeters(racer.Segment, rock.Lateral);
            double myX = Flow.LateralMeters(racer.Segment, racer.Lateral);
            double side = myX >= rockX ? 1.0 : -1.0;
            double halfFree = Math.Max(0.01, (racer.Segment.Width - _balance.Lane.RacerWidthMeters) / 2.0);
            double escape = (rockX + side * (Flow.RockHalfWidth(rock) + _balance.Lane.RacerWidthMeters * 0.6)) / halfFree;
            if (escape < -1.0 || escape > 1.0) escape = (rockX - side * (Flow.RockHalfWidth(rock) + _balance.Lane.RacerWidthMeters * 0.6)) / halfFree;
            racer.TargetLateral = Math.Max(-1.0, Math.Min(1.0, escape));
            racer.SinceLaneChangeSeconds = 0;
        }

        /// <summary>
        /// 位置取り AI（04 §5.2）。前方の流れの地図を読み、「速さ − 危険 − 混雑 − 移動の手間」が高い横位置を選ぶ。
        /// 判断が高いほど先まで正確に読む。性格と AI作戦で危険の避け方が変わる。
        /// </summary>
        private void PlanLane(RacerState racer, int tick)
        {
            var f = _balance.Flow;
            var entrant = racer.Entrant;
            var stats = entrant.Stats;
            if (f.CandidateCount < 2) return;

            double look = MathUtil.LerpByStat(f.LookAheadMetersByJudgement, stats.Judgement);
            double noise = MathUtil.LerpByStat(f.NoiseByJudgement, stats.Judgement);
            if (racer.MudRemaining > 0)
            {
                look *= 0.5;
                noise *= _balance.Obstruction.Mud.RouteNoiseMultiplier;
            }

            var personality = _balance.Personality.TryGetValue(entrant.Personality.ToConfigKey(), out var p) ? p : null;
            var style = Style(racer);
            double aversion = (personality?.DangerAversion ?? 1.0) * (style?.DangerAversionMul ?? 1.0);
            double roughSensitivity = 1.0 - (stats.Stability + stats.Buoyancy) / 200.0;
            double relief = MathUtil.LerpByStat(f.WhirlpoolReliefByBuoyancy, stats.Buoyancy);

            // 先の地点は候補によらないので1回だけ求める（候補ごとに繰り返すと重い）
            int samples = 0;
            for (int k = 1; k <= 4; k++)
            {
                var (seg, off) = Ahead(racer, look * k / 4.0);
                _planSegments[samples] = seg;
                _planOffsets[samples] = off;
                samples++;
            }

            // 岩の判定点（2m刻み）。岩のない区間の点は飛ばす
            int rockPoints = 0;
            for (double d = 0; d <= look && rockPoints < _rockSegments.Length; d += 2.0)
            {
                var (seg, off) = Ahead(racer, d);
                if (seg.Flow.Rocks.Count == 0) continue;
                _rockSegments[rockPoints] = seg;
                _rockOffsets[rockPoints] = off;
                rockPoints++;
            }

            double best = double.NegativeInfinity;
            double bestLateral = racer.TargetLateral;
            for (int i = 0; i < f.CandidateCount; i++)
            {
                double c = -0.9 + 1.8 * i / (f.CandidateCount - 1);
                double score = 0;

                // 先の流れ（4点の平均）と、渦・よどみ・流心の荒れ
                for (int k = 0; k < samples; k++)
                {
                    var seg = _planSegments[k];
                    double off = _planOffsets[k];
                    double t = off / seg.Length;
                    score += Flow.Multiplier(seg, off, c) / 4.0;
                    if (seg.Flow.IsFlat) continue;
                    var whirl = seg.Flow.WhirlpoolAt(c, t);
                    if (whirl != null) score -= f.WhirlpoolPenalty * whirl.Strength * (1.0 - relief) * aversion / 4.0;
                    if (seg.Flow.Rocks.Count > 0 && Flow.InEddy(seg, off, c)) score -= f.EddyPenalty * aversion / 4.0;
                    score -= f.CoreRoughPenalty * seg.Flow.CoreProximity(c, t) * (seg.Roughness + f.CoreRoughnessAdd) * roughSensitivity * aversion / 4.0;
                }

                // 岩: まっすぐ進んだときに当たるか
                for (int k = 0; k < rockPoints; k++)
                {
                    if (Flow.RockAt(_rockSegments[k], _rockOffsets[k], c) != null)
                    {
                        score -= f.RockPenalty * aversion;
                        break;
                    }
                }

                score -= f.CongestionPenalty * CountAheadNear(racer, c);
                score -= f.MoveCost * Math.Abs(c - racer.Lateral);
                score += (racer.RouteRandom.NextDouble() * 2.0 - 1.0) * noise;

                if (score > best)
                {
                    best = score;
                    bestLateral = c;
                }
            }

            if (Math.Abs(bestLateral - racer.TargetLateral) < 0.04) return;
            if (!IsLaneClear(racer, bestLateral)) return;

            racer.TargetLateral = bestLateral;
            racer.SinceLaneChangeSeconds = 0;
            _events.Add(new RaceEvent(tick, RaceEventType.LaneChange, racer.Index, racer.Segment.Id, -1, bestLateral));
        }

        /// <summary>今の位置から distance m 先の Segment と、その中の距離（分岐は予定している先を使う）。</summary>
        private (FlowSegment segment, double offset) Ahead(RacerState racer, double distance)
        {
            var segment = racer.Segment;
            double offset = racer.Offset + distance;
            bool first = true;
            while (offset > segment.Length && !segment.IsGoal)
            {
                offset -= segment.Length;
                segment = first && racer.PlannedNext != null ? racer.PlannedNext : segment.Next[0];
                first = false;
            }

            return (segment, Math.Min(offset, segment.Length));
        }

        /// <summary>前の葉っぱの引き波に入っているか（同じ Segment、前方 min〜max m、横は出走者の幅×倍率以内）。</summary>
        private bool InWake(RacerState racer)
        {
            var f = _balance.Flow;
            if (f.WakeBoost <= 0) return false;
            double x = Flow.LateralMeters(racer.Segment, racer.Lateral);
            double width = _balance.Lane.RacerWidthMeters * f.WakeWidthRatio;
            foreach (var other in _racers)
            {
                if (other == racer || other.IsOut || other.Segment != racer.Segment) continue;
                double gap = other.Offset - racer.Offset;
                if (gap < f.WakeMinGapMeters || gap > f.WakeMaxGapMeters) continue;
                if (Math.Abs(Flow.LateralMeters(other.Segment, other.Lateral) - x) <= width) return true;
            }

            return false;
        }

        /// <summary>候補の横位置の前方にいる出走者の数（混雑）。</summary>
        private int CountAheadNear(RacerState racer, double lateral)
        {
            var f = _balance.Flow;
            double x = Flow.LateralMeters(racer.Segment, lateral);
            int count = 0;
            foreach (var other in _racers)
            {
                if (other == racer || other.IsOut) continue;
                double gap;
                if (other.Segment == racer.Segment) gap = other.Offset - racer.Offset;
                else if (other.Segment == racer.PlannedNext) gap = racer.Segment.Length - racer.Offset + other.Offset;
                else continue;
                if (gap <= 0 || gap > f.CongestionLookMeters) continue;
                if (Math.Abs(Flow.LateralMeters(other.Segment, other.Lateral) - x) < _balance.Lane.RacerWidthMeters * 1.2) count++;
            }

            return count;
        }
    }
}
