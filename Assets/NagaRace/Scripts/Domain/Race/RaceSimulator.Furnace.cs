using System;
using System.Collections.Generic;
using NagaRace.Domain.Balance;
using NagaRace.Domain.Common;

namespace NagaRace.Domain.Race
{
    /// <summary>
    /// 葉脈炉（04 §8・§8.6【Q-15】）とプレイヤー入力の処理。
    /// 資源は「炉の予算（1レースで安全に回せる秒数）」。スタート前の予熱で予算が決まり、
    /// 予算の範囲で何回でも始動・解除できる。予算を使い切った後も回すと OVER FLOW。
    /// </summary>
    public sealed partial class RaceSimulator
    {
        private readonly FurnaceRules _furnace;
        private readonly bool _courseHasPrime;
        private readonly List<(int EntrantIndex, int Order, RaceInputType Type, int Value)> _pendingInputs = new List<(int, int, RaceInputType, int)>();
        private readonly List<RaceInput> _inputLog = new List<RaceInput>();

        public FurnaceRules FurnaceRules => _furnace;

        /// <summary>反映済みのプレイヤー入力。</summary>
        public IReadOnlyList<RaceInput> Inputs => _inputLog;

        /// <summary>
        /// 入力を受け付ける。次の <see cref="Step"/> の最初に反映され、その Tick 番号で記録される。
        /// 予熱（<see cref="RaceInputType.PreheatStop"/>）は最初の Step の前に入れたものだけが有効。
        /// </summary>
        public void SubmitInput(int entrantIndex, RaceInputType type, int value = 0)
        {
            if (entrantIndex < 0 || entrantIndex >= _racers.Count) throw new ArgumentOutOfRangeException(nameof(entrantIndex));
            _pendingInputs.Add((entrantIndex, _pendingInputs.Count, type, value));
        }

        /// <summary>予熱ゲージを止める（スタート前・1回だけ）。position は 0〜1。</summary>
        public void SubmitPreheat(int entrantIndex, double position)
        {
            int value = (int)Math.Round(MathUtil.Clamp01(position) * RaceInput.PreheatScale);
            SubmitInput(entrantIndex, RaceInputType.PreheatStop, value);
        }

        /// <summary>葉脈炉を始動できる状態か（UI の表示用）。予算0でも始動はできる（その瞬間から OVER FLOW）。</summary>
        public bool CanActivateFurnace(int entrantIndex)
        {
            var racer = _racers[entrantIndex];
            return !racer.IsOut && racer.FurnacePhase == FurnacePhase.Ready;
        }

        /// <summary>この Tick に始動するとぴったり始動になるか（UI の脈の表示用）。</summary>
        public bool IsPerfectIgnitionTick(int tick) => _furnace.IsPerfectIgnition(tick, DeltaTime);

        private void InitializeFurnace(RacerState racer)
        {
            racer.PreheatSafeLine = _furnace.SafeLine(racer.Entrant);
            // 予熱が決まるまでは土台の値を見せておく（最初の Tick で確定する）
            racer.FurnaceBudgetSeconds = _furnace.BaseBudget(racer.Entrant);
            racer.BudgetRemainingSeconds = racer.FurnaceBudgetSeconds;
        }

        private void ApplyPendingInputs(int tick)
        {
            if (_pendingInputs.Count == 0) return;

            // 同じ Tick 内の複数入力は出走者番号順 → 受付順で処理する
            _pendingInputs.Sort((a, b) => a.EntrantIndex != b.EntrantIndex ? a.EntrantIndex.CompareTo(b.EntrantIndex) : a.Order.CompareTo(b.Order));
            foreach (var (index, _, type, value) in _pendingInputs)
            {
                var racer = _racers[index];
                if (racer.IsOut) continue;
                switch (type)
                {
                    case RaceInputType.PreheatStop:
                        // 予熱はスタート前の1回だけ（連打・押し直しは無効: 10 B-06）
                        if (racer.PreheatDecided || racer.PreheatStop != null) continue;
                        racer.PreheatStop = MathUtil.Clamp01(value / (double)RaceInput.PreheatScale);
                        _inputLog.Add(new RaceInput(tick, index, type, value));
                        break;
                    case RaceInputType.FurnaceActivate:
                        _inputLog.Add(new RaceInput(tick, index, type));
                        racer.AutoControl = false;
                        TryActivateFurnace(racer, tick, reportRejection: true);
                        break;
                    case RaceInputType.FurnaceRelease:
                        _inputLog.Add(new RaceInput(tick, index, type));
                        racer.AutoControl = false;
                        ReleaseFurnace(racer, tick);
                        break;
                    case RaceInputType.PullOut:
                        _inputLog.Add(new RaceInput(tick, index, type));
                        PullOut(racer, tick);
                        break;
                    case RaceInputType.Steer:
                        // 進路が「おまかせ」の出走者には効かない（記録もしない）
                        if (!racer.ManualSteer) continue;
                        int direction = Math.Sign(value);
                        if (direction == racer.SteerDirection) continue;
                        _inputLog.Add(new RaceInput(tick, index, type, direction));
                        SetSteer(racer, direction);
                        break;
                }
            }

            _pendingInputs.Clear();
        }

        /// <summary>最初の Tick で予熱を確定し、予算を決める。AI（NPC・おまかせ炉）は作戦に応じて止める。</summary>
        private void FinalizePreheat(int tick)
        {
            foreach (var racer in _racers)
            {
                if (racer.PreheatDecided) continue;
                if (racer.PreheatStop == null && racer.AutoControl)
                {
                    var style = Style(racer);
                    // 乱数は必ず1回引く（予熱は Event 系列。炉の故障抽選の系列は消費しない）
                    double noise = (racer.EventRandom.NextDouble() * 2.0 - 1.0) * _furnace.NpcPreheatNoise;
                    racer.PreheatStop = MathUtil.Clamp01(racer.PreheatSafeLine + (style?.PreheatOffsetFromLine ?? -0.02) + noise);
                }

                var (multiplier, hot) = _furnace.Preheat(racer.PreheatStop, racer.PreheatSafeLine);
                racer.FurnaceBudgetSeconds = _furnace.BaseBudget(racer.Entrant) * multiplier;
                racer.BudgetRemainingSeconds = racer.FurnaceBudgetSeconds;
                racer.HotStartOverrunSeconds = hot;
                racer.PreheatDecided = true;
                _events.Add(new RaceEvent(tick, RaceEventType.PreheatDecided, racer.Index, null, -1, racer.FurnaceBudgetSeconds));
                if (hot > 0) _events.Add(new RaceEvent(tick, RaceEventType.HotStart, racer.Index, null, -1, hot));
            }
        }

        private void UpdateFurnaceAndAi(RacerState racer, int tick, double dt)
        {
            if (racer.AutoControl) RunFurnaceAi(racer, tick);
            UpdateFurnace(racer, tick, dt);
        }

        // ---------------- 葉脈炉 ----------------

        private bool TryActivateFurnace(RacerState racer, int tick, bool reportRejection)
        {
            if (racer.FurnacePhase != FurnacePhase.Ready)
            {
                if (reportRejection) _events.Add(new RaceEvent(tick, RaceEventType.FurnaceRejected, racer.Index, null, -1, (int)racer.FurnacePhase));
                return false;
            }

            racer.FurnacePhase = FurnacePhase.Ignition;
            racer.FurnacePhaseSeconds = 0;
            racer.FurnaceActiveSeconds = 0;
            racer.RiskSecondsThisActivation = 0;
            // ぴったり始動はプレイヤーの入力だけ（AI の上振れを作らない: 04 §8.6）
            racer.PerfectIgnition = !racer.AutoControl && _furnace.IsPerfectIgnition(tick, DeltaTime);
            _events.Add(new RaceEvent(tick, RaceEventType.FurnaceIgnite, racer.Index, null, -1, racer.PerfectIgnition ? 1 : 0));
            if (racer.PerfectIgnition) _events.Add(new RaceEvent(tick, RaceEventType.PerfectIgnition, racer.Index));
            return true;
        }

        private void ReleaseFurnace(RacerState racer, int tick)
        {
            if (racer.FurnacePhase != FurnacePhase.Ignition && !racer.IsFurnaceActive) return;

            _events.Add(new RaceEvent(tick, RaceEventType.FurnaceRelease, racer.Index, null, -1, racer.FurnaceActiveSeconds));
            racer.FurnacePhase = FurnacePhase.Cooldown;
            // 冷却は今回の稼働で使った秒数で決まる（小出しなら短い: 04 §8.1）
            racer.FurnaceCooldownRemaining = _furnace.Cooldown(racer.Entrant, racer.FurnaceActiveSeconds);
            racer.FurnaceCooldownTotal = racer.FurnaceCooldownRemaining;
            racer.FurnacePhaseSeconds = 0;
        }

        private void UpdateFurnace(RacerState racer, int tick, double dt)
        {
            racer.FurnacePhaseSeconds += dt;
            switch (racer.FurnacePhase)
            {
                case FurnacePhase.Ignition:
                    double lag = racer.PerfectIgnition ? 0 : _furnace.IgnitionLag(racer.Entrant);
                    if (racer.FurnacePhaseSeconds >= lag)
                    {
                        racer.FurnaceActiveSeconds = 0;
                        _events.Add(new RaceEvent(tick, RaceEventType.FurnaceStart, racer.Index));
                        if (racer.BudgetRemainingSeconds > 0)
                        {
                            racer.FurnacePhase = FurnacePhase.ActiveSafe;
                        }
                        else
                        {
                            // 予算0で始動すると、その瞬間から OVER FLOW（10 B-01）
                            racer.FurnacePhase = FurnacePhase.ActiveRisk;
                            _events.Add(new RaceEvent(tick, RaceEventType.FurnaceOverflow, racer.Index));
                        }
                    }

                    break;

                case FurnacePhase.ActiveSafe:
                    racer.FurnaceActiveSeconds += dt;
                    racer.FurnaceSecondsTotal += dt;
                    racer.MaxFurnaceSeconds = Math.Max(racer.MaxFurnaceSeconds, racer.FurnaceActiveSeconds);
                    racer.BudgetRemainingSeconds = Math.Max(0, racer.BudgetRemainingSeconds - dt);

                    // 熱いままスタートした個体だけ、予算内でも故障抽選がある（04 §8.6）。それ以外は乱数を消費しない（10 B-02）
                    if (racer.HotStartOverrunSeconds > 0)
                    {
                        RollFailure(racer, tick, dt, racer.HotStartOverrunSeconds);
                        if (racer.FurnacePhase != FurnacePhase.ActiveSafe) break;
                    }

                    if (racer.BudgetRemainingSeconds <= 0)
                    {
                        racer.FurnacePhase = FurnacePhase.ActiveRisk;
                        _events.Add(new RaceEvent(tick, RaceEventType.FurnaceOverflow, racer.Index));
                    }

                    break;

                case FurnacePhase.ActiveRisk:
                    racer.FurnaceActiveSeconds += dt;
                    racer.FurnaceSecondsTotal += dt;
                    racer.MaxFurnaceSeconds = Math.Max(racer.MaxFurnaceSeconds, racer.FurnaceActiveSeconds);
                    // OVER FLOW の時間はレースを通して積み上げる（解除してもリセットしない: Q-36）
                    racer.OverrunSeconds += dt;
                    racer.RiskSecondsThisActivation += dt;
                    racer.OverflowSecondsTotal += dt;
                    RollFailure(racer, tick, dt, racer.OverrunSeconds + racer.HotStartOverrunSeconds);
                    break;

                case FurnacePhase.Cooldown:
                    racer.FurnaceCooldownRemaining -= dt;
                    if (racer.FurnaceCooldownRemaining <= 0)
                    {
                        racer.FurnaceCooldownRemaining = 0;
                        racer.FurnacePhase = FurnacePhase.Ready;
                    }

                    break;
            }
        }

        private void RollFailure(RacerState racer, int tick, double dt, double overrun)
        {
            double chance = _furnace.HazardPerSecond(racer.Entrant, overrun) * dt;
            if (racer.FurnaceRandom.NextDouble() < chance)
            {
                ApplyFailure(racer, _furnace.RollSeverity(racer.FurnaceRandom, overrun), tick);
            }
        }

        private void ApplyFailure(RacerState racer, FurnaceFailure failure, int tick)
        {
            racer.LastFailure = failure;
            if (failure > racer.WorstFailure) racer.WorstFailure = failure;
            if (failure >= FurnaceFailure.FurnaceDamage) racer.FurnaceDamaged = true;
            _events.Add(new RaceEvent(tick, RaceEventType.FurnaceFailureOccurred, racer.Index, racer.Segment.Id, -1, (int)failure));

            double slowdown;
            double stun;
            switch (failure)
            {
                case FurnaceFailure.MinorDamage:
                    slowdown = _furnace.MinorSlowdown;
                    stun = _furnace.MinorStunSeconds;
                    racer.FurnacePhase = FurnacePhase.Cooldown;
                    racer.FurnaceCooldownRemaining = _furnace.Cooldown(racer.Entrant, racer.FurnaceActiveSeconds);
                    racer.FurnaceCooldownTotal = racer.FurnaceCooldownRemaining;
                    break;
                case FurnaceFailure.FurnaceDamage:
                    slowdown = _furnace.MinorSlowdown;
                    stun = _furnace.MinorStunSeconds;
                    racer.FurnacePhase = FurnacePhase.Broken;
                    break;
                default:
                    slowdown = _furnace.BlowSlowdown;
                    stun = _furnace.BlowStunSeconds;
                    racer.FurnacePhase = FurnacePhase.Broken;
                    break;
            }

            _pendingSpeed[racer.Index] = Math.Min(_pendingSpeed[racer.Index], racer.CurrentSpeed * (1.0 - slowdown));
            racer.StunRemaining = Math.Max(racer.StunRemaining, stun);

            // Blow は耐久0で Lost 判定（耐久0での大事故）、Critical は耐久に関係なく Lost 判定（葉脈炉重大破損）
            bool major = failure >= FurnaceFailure.Blow;
            ApplyDamage(racer, FailureDamage(failure), DamageCause.Furnace, tick, major);
            if (failure == FurnaceFailure.Critical && !racer.IsOut)
            {
                TryLost(racer, DamageCause.Furnace, tick);
            }

            // 炉停止（FurnaceDamage）以上の故障は競走中止。故障そのもののダメージ・Lost 判定までは反映し、以後は引き上げと同じく何も起きない
            if (failure >= FurnaceFailure.FurnaceDamage && !racer.IsOut)
            {
                Retire(racer, tick);
            }
        }

        private double FurnaceSpeedMultiplier(RacerState racer)
        {
            if (!racer.IsFurnaceActive) return 1.0;
            double cool = racer.FurnaceCoolRemaining > 0 ? _balance.Obstruction.FurnaceCool.BoostMultiplier : 1.0;
            return _furnace.SpeedMultiplier(racer.Entrant, racer.FurnaceActiveSeconds, racer.RiskSecondsThisActivation, racer.Segment.FurnaceZone, cool);
        }

        private AiStyleBalance Style(RacerState racer)
        {
            return _balance.AiStyle.TryGetValue(racer.Entrant.AiStyle.ToString(), out var style) ? style : null;
        }

        /// <summary>
        /// 炉AI（NPC と「おまかせ炉」。04 §13【Q-15】）。勝負所（Prime）に入ったら始動し、
        /// 最終区間の勝負所のために作戦ごとの割合だけ予算を残す。勝負所を出たら解除する。
        /// 勝負所の無いコースでは、最終区間に入ってから使う。
        /// </summary>
        private void RunFurnaceAi(RacerState racer, int tick)
        {
            var style = Style(racer);
            double reserveRatio = style?.FinalReserveRatio ?? 0.33;
            double finalOverflow = style?.FinalOverflowSeconds ?? 0;
            bool final = racer.Progress >= _furnace.NpcFinalStretchProgress;
            bool prime = racer.Segment.FurnaceZone == FurnaceZone.Prime || (!_courseHasPrime && final);
            double reserve = final ? 0 : racer.FurnaceBudgetSeconds * reserveRatio;

            if (racer.FurnacePhase == FurnacePhase.Ready)
            {
                // 予算が残っていて、勝負所にいて、使える分があるときだけ始動する
                if (prime && racer.BudgetRemainingSeconds - reserve > DeltaTime * 4) TryActivateFurnace(racer, tick, reportRejection: false);
                return;
            }

            if (!racer.IsFurnaceActive) return;

            if (!prime)
            {
                // 勝負所を出た（悪所に入った）ら止める
                ReleaseFurnace(racer, tick);
            }
            else if (racer.FurnacePhase == FurnacePhase.ActiveSafe)
            {
                // 次の Tick で残しておく分を割り込むなら止める。最終区間で踏み込まない作戦は、予算切れの直前で止める
                bool keepGoingIntoRisk = final && finalOverflow > 0;
                if (!keepGoingIntoRisk && racer.BudgetRemainingSeconds - DeltaTime <= reserve + 1e-9) ReleaseFurnace(racer, tick);
            }
            else if (racer.RiskSecondsThisActivation >= finalOverflow)
            {
                ReleaseFurnace(racer, tick);
            }
        }
    }
}
