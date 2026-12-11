using System;
using System.Collections.Generic;
using NagaRace.Domain.Balance;
using NagaRace.Domain.Common;

namespace NagaRace.Domain.Race
{
    /// <summary>
    /// 8体オートレースの固定Tickシミュレーション（04）。
    ///
    /// 1 Tick の処理順:
    ///   0. 入力反映（プレイヤー入力を Tick 番号付きで記録）
    ///   A. 判断（葉力・葉脈炉の更新、Tick開始時点の位置・速度だけを見て目標速度・接触・横移動先を決める）
    ///   B. 移動（全員を同時に動かす。Segment の乗り換え・ゴール判定）
    ///   B2. 重なり解消（体が重なった組を押し離す。出走者番号の順に処理）
    ///   C. 進路計画（新しく分岐Segmentに入った出走者のルートを決める）
    ///   D. 順位更新
    /// A と C は他の出走者の「この Tick で更新された値」を見ないため、出走者の処理順で結果が変わらない。
    /// </summary>
    public sealed partial class RaceSimulator
    {
        private readonly BalanceConfig _balance;
        private readonly SpeedCalculator _speed;
        private readonly RouteSelector _routes;
        private readonly List<RacerState> _racers;
        private readonly List<RaceEvent> _events = new List<RaceEvent>();
        private readonly double[] _pendingSpeed;
        private readonly FlowSegment[] _plannedSnapshot;
        private readonly FlowSegment[] _newPlans;
        private readonly int[] _rankOrder;
        private readonly double _timeoutSeconds;

        /// <summary>体の長さに加えて、接触とみなす距離の余裕（m）。</summary>
        private const double ContactReachMeters = 0.3;

        public RaceSimulator(RaceCourse course, IReadOnlyList<RaceEntrant> entrants, RaceConditions conditions, BalanceConfig balance, ulong seed)
        {
            Course = course ?? throw new ArgumentNullException(nameof(course));
            _balance = balance ?? throw new ArgumentNullException(nameof(balance));
            Conditions = conditions ?? RaceConditions.Default;
            if (entrants == null || entrants.Count == 0) throw new ArgumentException("出走者がいません。", nameof(entrants));
            if (balance.Race.TickRate <= 0) throw new ArgumentException("race.tickRate は正の値にしてください。");

            Seed = seed;
            TickRate = balance.Race.TickRate;
            DeltaTime = 1.0 / TickRate;
            _timeoutSeconds = balance.Race.TimeoutSeconds;
            _speed = new SpeedCalculator(balance, Conditions, course);
            _routes = new RouteSelector(balance, course, _speed);
            _furnace = new FurnaceRules(balance);
            _courseHasPrime = HasPrimeZone(course);
            InitializeDurability();

            int count = entrants.Count;
            _racers = new List<RacerState>(count);
            _pendingSpeed = new double[count];
            _plannedSnapshot = new FlowSegment[count];
            _newPlans = new FlowSegment[count];
            _rankOrder = new int[count];

            for (int i = 0; i < count; i++)
            {
                var racer = new RacerState(i, entrants[i], seed)
                {
                    // 枠順に等間隔で横に並べる
                    Lateral = -1.0 + (2.0 * i + 1.0) / count,
                    Rank = i + 1,
                };
                racer.TargetLateral = racer.Lateral;
                // 位置取りの見直しは出走者ごとにずらす（全員が同じ Tick に動かない）
                racer.NextLanePlanTick = 1 + i * Math.Max(1, (int)Math.Round(balance.Flow.PlanIntervalSeconds * balance.Race.TickRate)) / count;
                racer.StaticSpeedFactor = _speed.StaticFactor(racer.Entrant);
                racer.DamageStage = DamageStages.Of(racer.CurrentDurability, balance.Durability);
                InitializeFurnace(racer);
                racer.IsObstructor = IsObstructorSpecies(racer.Entrant);
                EnterSegment(racer, course.StartSegment, 0);
                racer.CurrentSpeed = _speed.TargetSpeed(racer) * balance.Race.StartSpeedRatio;
                racer.Progress = 0;
                _racers.Add(racer);
                _rankOrder[i] = i;
            }

            PlanRoutes(0);
        }

        public RaceCourse Course { get; }
        public RaceConditions Conditions { get; }
        public ulong Seed { get; }
        public int TickRate { get; }
        public double DeltaTime { get; }
        public int Tick { get; private set; }
        public double ElapsedSeconds => Tick * DeltaTime;
        public bool IsFinished { get; private set; }
        public bool TimedOut { get; private set; }
        public IReadOnlyList<RacerState> Racers => _racers;
        public IReadOnlyList<RaceEvent> Events => _events;

        /// <summary>順位順の出走者（1位から）。</summary>
        public RacerState RacerAtRank(int rank)
        {
            return _racers[_rankOrder[rank - 1]];
        }

        public RaceResult RunToEnd()
        {
            while (!IsFinished)
            {
                Step();
            }

            return BuildResult();
        }

        public void Step()
        {
            if (IsFinished) return;

            int tick = Tick + 1;
            double dt = DeltaTime;

            // 0. 入力反映（最初の Tick で予熱を確定する）
            ApplyPendingInputs(tick);
            if (tick == 1) FinalizePreheat(tick);
            ExpireWhirlZones(tick);

            // A. 判断
            for (int i = 0; i < _racers.Count; i++)
            {
                var racer = _racers[i];
                _pendingSpeed[i] = racer.CurrentSpeed;
                if (racer.IsOut) continue;
                Decide(racer, tick, dt);
            }

            // B. 移動
            for (int i = 0; i < _racers.Count; i++)
            {
                var racer = _racers[i];
                if (racer.IsOut) continue;
                Move(racer, _pendingSpeed[i], tick, dt);
            }

            // B2. 重なり解消
            ResolveOverlaps();

            // C. 進路計画
            PlanRoutes(tick);

            // D. 順位
            UpdateRanks();

            Tick = tick;
            if (AllFinished())
            {
                IsFinished = true;
            }
            else if (ElapsedSeconds >= _timeoutSeconds)
            {
                IsFinished = true;
                TimedOut = true;
                _events.Add(new RaceEvent(tick, RaceEventType.Timeout, -1));
            }
        }

        public RaceResult BuildResult()
        {
            var placings = new List<RacePlacing>(_racers.Count);
            for (int rank = 1; rank <= _racers.Count; rank++)
            {
                var racer = RacerAtRank(rank);
                placings.Add(new RacePlacing(racer.Index, racer.Entrant.Id, rank, racer.IsFinished, racer.FinishTimeSeconds)
                {
                    Retired = racer.IsRetired,
                    PulledOut = racer.IsPulledOut,
                    Lost = racer.IsLost,
                    DurabilityDamage = racer.DurabilityDamage,
                    FurnaceSeconds = racer.FurnaceSecondsTotal,
                    OverflowSeconds = racer.OverflowSecondsTotal,
                    MaxFurnaceSeconds = racer.MaxFurnaceSeconds,
                    FurnaceDamaged = racer.FurnaceDamaged,
                    WorstFailure = racer.WorstFailure,
                    HadAccident = racer.HadAccident,
                });
            }

            return new RaceResult(Seed, Tick, TickRate, TimedOut, placings, _events.ToArray(), _inputLog.ToArray());
        }

        private void Decide(RacerState racer, int tick, double dt)
        {
            var stats = _balance.Stats;
            var lane = _balance.Lane;
            UpdateFurnaceAndAi(racer, tick, dt);
            if (racer.IsOut) return;
            UpdateObstructionTimers(racer, tick, dt);
            RunObstructionAi(racer, tick);
            if (racer.IsOut) return;
            UpdateFlowState(racer, tick, dt);
            if (racer.IsOut) return;
            UpdateDroppedItemHit(racer, tick);
            if (racer.IsOut) return;
            racer.TargetSpeed = _speed.TargetSpeed(racer) * FurnaceSpeedMultiplier(racer);
            // 水草の茂みの中は絡まって遅い（04 §5.2）
            if (racer.InWeed) racer.TargetSpeed *= 1.0 - _balance.Flow.WeedSlow;
            // 泥のにごりの中は少し遅い（2026-11-27）
            if (racer.InMud) racer.TargetSpeed *= 1.0 - _balance.Flow.MudSlow;
            // 引き波: 前の葉っぱのすぐ後ろ（同じ筋）につくと少し速い。前に出た葉っぱが一方的に有利にならないようにする（04 §5.2）
            racer.InWake = UpdateWake(racer, tick);
            if (racer.InWake) racer.TargetSpeed *= 1.0 + _balance.Flow.WakeBoost;
            if (racer.MudRemaining > 0) racer.TargetSpeed *= 1.0 - _balance.Obstruction.Mud.SpeedPenalty;
            // 加速の帯: 乗ってから少しの間だけ速い（04 §5.2）
            if (racer.BoostRemaining > 0) racer.TargetSpeed *= 1.0 + _balance.Flow.BoostPadSpeedBoost;
            // 進路を自分で操作中: 押している向きへ寄せ続ける（04 §5.3）
            if (racer.ManualSteer && racer.SteerDirection != 0) racer.TargetLateral = racer.SteerDirection;

            // 姿勢崩れ。乱数は毎Tick必ず1回引く（状況で消費数を変えず再現性を保つ）
            double stumbleRoll = racer.MovementRandom.NextDouble();
            var whirl = WhirlAt(racer);
            double extraRoughness = whirl != null ? _balance.Obstruction.Whirl.RoughnessAdd : 0;
            // 流れの地図: 流心は荒れ、岸は穏やか。渦の中も荒れる（04 §5.2）
            extraRoughness += Flow.RoughnessAdd(racer.Segment, racer.Offset, racer.Lateral);
            var pool = racer.Segment.Flow.WhirlpoolAt(racer.Lateral, racer.Offset / racer.Segment.Length);
            if (pool != null) extraRoughness += _balance.Flow.WhirlpoolRoughnessAdd * pool.Strength;
            double stumbleHazard = _speed.StumbleHazardPerSecond(racer.Entrant, racer.Segment, extraRoughness);
            // 悪所で炉を回すと姿勢を崩しやすい（04 §8.6）
            if (racer.IsFurnaceActive && racer.Segment.FurnaceZone == FurnaceZone.Poor) stumbleHazard *= _furnace.PoorZoneStumbleMultiplier;
            if (racer.StunRemaining <= 0 && stumbleRoll < stumbleHazard * dt)
            {
                _pendingSpeed[racer.Index] = Math.Min(_pendingSpeed[racer.Index], racer.CurrentSpeed * (1.0 - stats.StumbleSlowdown));
                racer.StunRemaining = MathUtil.LerpByStat(stats.StunSecondsByStability, racer.Entrant.Stats.Stability);
                _events.Add(new RaceEvent(tick, RaceEventType.Stumble, racer.Index, racer.Segment.Id, -1, racer.CurrentSpeed));
                // 渦（妨害）の中で崩した姿勢は妨害扱い: 重大事故・Lost にはつながらない（10 C-03）
                ApplyDamage(racer, _balance.Durability.StumbleDamage, whirl != null ? DamageCause.Obstruction : DamageCause.Stumble, tick, majorIncident: false);
                if (whirl == null) CheckAccident(racer, tick);
                if (racer.IsOut) return;
            }

            int blockerIndex = FindBlocker(racer, out double blockerGap);
            if (blockerIndex < 0)
            {
                racer.IsBlocked = false;
                racer.BlockedSeconds = 0;
                // 位置取り AI は一定間隔で前方の流れを読み直す（04 §5.2【Q-17】。旧: 枠のレーンへ戻る）。進路を自分で操作中は使わない
                if (!racer.ManualSteer && !racer.LanePlanningDisabled && tick >= racer.NextLanePlanTick && Math.Abs(racer.Lateral - racer.TargetLateral) < 0.05)
                {
                    racer.NextLanePlanTick = tick + Math.Max(1, (int)Math.Round(_balance.Flow.PlanIntervalSeconds * TickRate));
                    PlanLane(racer, tick);
                }

                return;
            }

            var blocker = _racers[blockerIndex];
            racer.IsBlocked = true;
            racer.BlockedSeconds += dt;

            double speedDiff = racer.CurrentSpeed - blocker.CurrentSpeed;
            // 接触は体が触れる距離まで詰めたときだけ（ブロックは手前から感じ取って速さを合わせる）
            if (racer.StunRemaining <= 0 && speedDiff > lane.ContactSpeedDiffThreshold && blockerGap <= lane.RacerLengthMeters + ContactReachMeters)
            {
                // 接触: 安定が高いほど減速・スタンが小さい（04 §6）
                double slowdown = MathUtil.LerpByStat(stats.ContactSlowdownByStability, racer.Entrant.Stats.Stability);
                if (racer.IsFurnaceActive) slowdown *= _furnace.ContactSlowdownMultiplier;
                double variance = 0.75 + 0.5 * racer.ContactRandom.NextDouble();
                _pendingSpeed[racer.Index] = Math.Min(_pendingSpeed[racer.Index], racer.CurrentSpeed * (1.0 - slowdown * variance));
                racer.StunRemaining = MathUtil.LerpByStat(stats.StunSecondsByStability, racer.Entrant.Stats.Stability);
                _events.Add(new RaceEvent(tick, RaceEventType.Contact, racer.Index, racer.Segment.Id, blocker.Index, speedDiff));
                ApplyDamage(racer, _balance.Race.CollisionBaseDurabilityDamage, DamageCause.Contact, tick, majorIncident: false);
                if (racer.IsOut) return;
            }

            racer.TargetSpeed = Math.Min(racer.TargetSpeed, blocker.CurrentSpeed);

            double reaction = MathUtil.LerpByStat(stats.BlockReactionSecondsByJudgement, racer.Entrant.Stats.Judgement);
            if (racer.MudRemaining > 0) reaction += _balance.Obstruction.Mud.ReactionAddSeconds;
            // 炉の稼働中は詰まりからすばやく抜けにかかる（04 §8「一部妨害耐性」）
            if (racer.IsFurnaceActive) reaction *= _furnace.BlockReactionMultiplier;
            // 進路を自分で操作中は、詰まっても勝手によけない（抜け出すのはプレイヤーの判断: 04 §5.3）
            if (!racer.ManualSteer && racer.BlockedSeconds >= reaction && Math.Abs(racer.Lateral - racer.TargetLateral) < 0.05)
            {
                TryDodge(racer, tick);
            }
        }

        private void Move(RacerState racer, double startSpeed, int tick, double dt)
        {
            var stats = _balance.Stats;
            var lane = _balance.Lane;
            var entrant = racer.Entrant;

            double rate = racer.TargetSpeed > startSpeed ? _speed.AccelRate(entrant) : stats.DecelRate;
            if (racer.IsFurnaceActive && racer.TargetSpeed > startSpeed) rate *= _furnace.AccelMultiplier;
            racer.CurrentSpeed = MathUtil.MoveTowards(startSpeed, racer.TargetSpeed, rate * dt);

            double agility = (entrant.Stats.Acceleration + entrant.Stats.Stability) / 2.0;
            double lateralSpeed = lane.LateralSpeedPerSecond * MathUtil.Lerp(lane.LateralSpeedMulByAgility[0], lane.LateralSpeedMulByAgility[1], agility / 100.0);
            // よどみの中は反流で横に戻されにくい。引っかかり中はほとんど動けない
            if (racer.InEddy) lateralSpeed *= _balance.Flow.EddyLateralSpeedMultiplier;
            if (racer.SnagRemaining > 0) lateralSpeed *= 0.3;
            if (racer.ManualSteer) lateralSpeed *= lane.ManualSteerSpeedMultiplier;
            racer.Lateral = MathUtil.MoveTowards(racer.Lateral, racer.TargetLateral, lateralSpeed * dt);

            double move = racer.CurrentSpeed * dt;
            racer.Offset += move;
            while (racer.Offset >= racer.Segment.Length)
            {
                if (racer.Segment.IsGoal)
                {
                    // ゴール線を跨いだ Tick 内で線形補間（04 §1.1）
                    double overshoot = racer.Offset - racer.Segment.Length;
                    double fraction = move > 0 ? (move - overshoot) / move : 1.0;
                    racer.FinishTimeSeconds = (tick - 1 + fraction) * dt;
                    racer.IsFinished = true;
                    // ゴールしたら炉も止める（稼働状態のまま残さない）
                    if (racer.IsFurnaceActive || racer.FurnacePhase == FurnacePhase.Ignition) racer.FurnacePhase = FurnacePhase.Cooldown;
                    racer.Offset = racer.Segment.Length;
                    racer.Progress = 1.0;
                    racer.PlannedNext = null;
                    _events.Add(new RaceEvent(tick, RaceEventType.Finish, racer.Index, racer.Segment.Id, -1, racer.FinishTimeSeconds));
                    return;
                }

                racer.Offset -= racer.Segment.Length;
                EnterSegment(racer, racer.PlannedNext ?? racer.Segment.Next[0], tick);
            }

            racer.Progress = racer.Segment.ProgressAt(racer.Offset);
            racer.StunRemaining = Math.Max(0, racer.StunRemaining - dt);
            racer.SnagRemaining = Math.Max(0, racer.SnagRemaining - dt);
            racer.BoostRemaining = Math.Max(0, racer.BoostRemaining - dt);
            racer.SinceLaneChangeSeconds += dt;
        }

        private void EnterSegment(RacerState racer, FlowSegment segment, int tick)
        {
            racer.Segment = segment;
            // 判断が高いほど良い流れを見つけやすい（一様乱数を指数で偏らせる）
            double jitter = _balance.Race.SegmentSpeedJitter * _speed.JitterMultiplier;
            double skew = MathUtil.LerpByStat(_balance.Stats.GoodFlowSkewByJudgement, racer.Entrant.Stats.Judgement);
            double roll = Math.Pow(racer.MovementRandom.NextDouble(), skew);
            racer.SegmentJitter = 1.0 + (roll * 2.0 - 1.0) * jitter;
            racer.PlannedNext = segment.Next.Count == 1 ? segment.Next[0] : null;
            racer.NeedsRoutePlan = segment.Next.Count > 1;
            _events.Add(new RaceEvent(tick, RaceEventType.EnterSegment, racer.Index, segment.Id));
            if (racer.SegmentJitter - 1.0 >= _balance.Race.GoodFlowEventThreshold)
            {
                _events.Add(new RaceEvent(tick, RaceEventType.GoodFlow, racer.Index, segment.Id, -1, racer.SegmentJitter));
            }
        }

        private void PlanRoutes(int tick)
        {
            bool any = false;
            for (int i = 0; i < _racers.Count; i++)
            {
                _plannedSnapshot[i] = _racers[i].PlannedNext;
                _newPlans[i] = null;
                any |= _racers[i].NeedsRoutePlan;
            }

            if (!any) return;

            for (int i = 0; i < _racers.Count; i++)
            {
                var racer = _racers[i];
                if (!racer.NeedsRoutePlan || racer.IsOut) continue;
                _newPlans[i] = _routes.Choose(racer, _racers, _plannedSnapshot);
            }

            for (int i = 0; i < _racers.Count; i++)
            {
                var racer = _racers[i];
                if (_newPlans[i] == null) continue;
                racer.PlannedNext = _newPlans[i];
                racer.NeedsRoutePlan = false;
                _events.Add(new RaceEvent(tick, RaceEventType.BranchChoice, racer.Index, _newPlans[i].Id, -1, racer.Segment.Next.Count));
            }
        }

        /// <summary>同じ Segment（または予定している次Segmentの入口）で、すぐ前を同じ横位置で流れている相手。</summary>
        private int FindBlocker(RacerState racer, out double blockerGap)
        {
            var lane = _balance.Lane;
            int blocker = -1;
            double nearestGap = double.PositiveInfinity;
            double myLateralMeters = LateralMeters(racer.Segment, racer.Lateral);

            for (int i = 0; i < _racers.Count; i++)
            {
                var other = _racers[i];
                if (other == racer || other.IsOut) continue;

                double gap;
                double otherLateralMeters;
                if (other.Segment == racer.Segment)
                {
                    gap = other.Offset - racer.Offset;
                    otherLateralMeters = LateralMeters(other.Segment, other.Lateral);
                }
                else if (other.Segment == racer.PlannedNext)
                {
                    gap = racer.Segment.Length - racer.Offset + other.Offset;
                    otherLateralMeters = LateralMeters(other.Segment, other.Lateral);
                }
                else
                {
                    continue;
                }

                if (gap <= 0 || gap > lane.BlockDistanceMeters) continue;
                if (Math.Abs(myLateralMeters - otherLateralMeters) >= lane.RacerWidthMeters) continue;

                // 同距離は index で決める（処理順に依存させない）
                if (gap < nearestGap || (gap == nearestGap && i < blocker))
                {
                    nearestGap = gap;
                    blocker = i;
                }
            }

            blockerGap = nearestGap;
            return blocker;
        }

        private void TryDodge(RacerState racer, int tick)
        {
            double step = LaneStep(racer.Segment);
            if (step <= 0) return;

            // 中央寄りを先に試す（端は逃げ場がないため）。中央にいる場合は枠番の偶奇で左右を決める
            double towardCenter = racer.Lateral > 0.001 ? -1.0 : (racer.Lateral < -0.001 ? 1.0 : (racer.Index % 2 == 0 ? 1.0 : -1.0));
            for (int k = 1; k <= 3; k++)
            {
                if (TrySetLateral(racer, racer.Lateral + towardCenter * k * step, tick)) return;
                if (TrySetLateral(racer, racer.Lateral - towardCenter * k * step, tick)) return;
            }
        }

        private bool TrySetLateral(RacerState racer, double candidate, int tick)
        {
            if (candidate < -1.0 || candidate > 1.0) return false;
            if (!IsLaneClear(racer, candidate)) return false;

            racer.TargetLateral = candidate;
            racer.SinceLaneChangeSeconds = 0;
            racer.BlockedSeconds = 0;
            _events.Add(new RaceEvent(tick, RaceEventType.LaneChange, racer.Index, racer.Segment.Id, -1, candidate));
            return true;
        }

        private bool IsLaneClear(RacerState racer, double lateral)
        {
            var lane = _balance.Lane;
            double candidateMeters = LateralMeters(racer.Segment, lateral);
            foreach (var other in _racers)
            {
                if (other == racer || other.IsOut || other.Segment != racer.Segment) continue;
                double gap = other.Offset - racer.Offset;
                // 後ろは体の長さぶんまで見る（真横〜斜め後ろの相手に寄せて重ならないように）
                if (gap <= -lane.RacerLengthMeters || gap >= lane.ClearLookAheadMeters) continue;
                if (Math.Abs(LateralMeters(other.Segment, other.Lateral) - candidateMeters) < lane.RacerWidthMeters) return false;
            }

            return true;
        }

        /// <summary>出走者1体分の横幅を、正規化横位置の刻みに換算する。狭すぎて動けない場合は 0。</summary>
        private double LaneStep(FlowSegment segment)
        {
            double halfFree = (segment.Width - _balance.Lane.RacerWidthMeters) / 2.0;
            if (halfFree <= 0.01) return 0;
            return _balance.Lane.RacerWidthMeters * 1.1 / halfFree;
        }

        private double LateralMeters(FlowSegment segment, double lateral)
        {
            double halfFree = Math.Max(0, (segment.Width - _balance.Lane.RacerWidthMeters) / 2.0);
            return lateral * halfFree;
        }

        private void UpdateRanks()
        {
            // 挿入ソート（8体なのでアロケーションなしで十分速い）
            for (int i = 1; i < _rankOrder.Length; i++)
            {
                int current = _rankOrder[i];
                int j = i - 1;
                while (j >= 0 && Compare(_racers[_rankOrder[j]], _racers[current]) > 0)
                {
                    _rankOrder[j + 1] = _rankOrder[j];
                    j--;
                }

                _rankOrder[j + 1] = current;
            }

            for (int rank = 0; rank < _rankOrder.Length; rank++)
            {
                _racers[_rankOrder[rank]].Rank = rank + 1;
            }
        }

        /// <summary>負なら a が上位。</summary>
        private static int Compare(RacerState a, RacerState b)
        {
            if (a.IsFinished != b.IsFinished) return a.IsFinished ? -1 : 1;
            // 引き上げはリタイアのさらに後ろ。後から引き上げた方が上（04 §11【Q-31】）
            if (a.IsPulledOut != b.IsPulledOut) return a.IsPulledOut ? 1 : -1;
            if (a.IsPulledOut && a.PulledOutAtTick != b.PulledOutAtTick) return a.PulledOutAtTick > b.PulledOutAtTick ? -1 : 1;
            // リタイアは最下位。後からリタイアした方が上（04 §11）
            if (a.IsRetired != b.IsRetired) return a.IsRetired ? 1 : -1;
            if (a.IsRetired && a.RetiredAtTick != b.RetiredAtTick) return a.RetiredAtTick > b.RetiredAtTick ? -1 : 1;
            if (a.IsFinished)
            {
                // ミリ秒まで同じなら枠番順（04 §11）
                long am = (long)Math.Round(a.FinishTimeSeconds * 1000.0);
                long bm = (long)Math.Round(b.FinishTimeSeconds * 1000.0);
                if (am != bm) return am < bm ? -1 : 1;
            }
            else if (a.Progress != b.Progress)
            {
                return a.Progress > b.Progress ? -1 : 1;
            }

            return a.Index.CompareTo(b.Index);
        }

        private static bool HasPrimeZone(RaceCourse course)
        {
            foreach (var segment in course.Segments)
            {
                if (segment.FurnaceZone == FurnaceZone.Prime) return true;
            }

            return false;
        }

        private bool AllFinished()
        {
            foreach (var racer in _racers)
            {
                if (!racer.IsOut) return false;
            }

            return true;
        }
    }
}
