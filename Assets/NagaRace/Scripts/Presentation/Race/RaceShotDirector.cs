using NagaRace.Domain.Race;
using UnityEngine;

namespace NagaRace.Presentation.Race
{
    /// <summary>
    /// レースのショットを選ぶ（07 §13）。見た目だけの判断で、シミュレーションには触れない（同じレースなら同じ結果）。
    ///
    /// - スタート: 俯瞰 → 後方追従へゆっくり降りる
    /// - 直線: 緩い後方追従。急カーブでは外側から横に流す。見せ場の区間では川べりの先から望遠で迎える
    /// - ラストスパート（既定 85%〜）: 前から迫る絵 → 低く近い追従。近くに相手がいれば並べて撮る
    /// - ゴール直前: ゴール線の横へカット。接戦ならスロー
    ///
    /// 守ること: ショットは最低保持時間を守る（頻繁に切り替えない）。葉脈炉の判断中は後方の絵だけにする。
    /// x4 では横・前・ゴールのショットを出さない（酔わないように）。保持・切替の時間は実時間で数える。
    /// </summary>
    public sealed class RaceShotDirector
    {
        private readonly RaceShotSettings _s;
        private FlowSegment _lastSegment;
        private float _tracksideRequest;
        private float _tracksideCooldown;
        private float _cornerCooldown;
        private bool _frontChaseUsed;
        private float _slowSeconds;

        public RaceShotDirector(RaceShotSettings settings)
        {
            _s = settings ?? new RaceShotSettings();
            Reset();
        }

        public RaceShotKind Current { get; private set; }
        public ShotAnchor Anchor { get; private set; }
        /// <summary>今のショットになってからの実時間（秒）。</summary>
        public float ShotSeconds { get; private set; }
        /// <summary>このフレームでショットが変わった。</summary>
        public bool Switched { get; private set; }
        /// <summary>このフレームの切替がカット（瞬時）。</summary>
        public bool Cut { get; private set; }
        /// <summary>なめらかにつなぐ秒数（実時間）。カットなら 0。</summary>
        public float BlendDuration { get; private set; }
        /// <summary>接戦のゴール前でスローにしたい。</summary>
        public bool WantsSlowMotion { get; private set; }

        public void Reset()
        {
            Current = RaceShotKind.StartAerial;
            Anchor = default;
            ShotSeconds = 0f;
            Switched = false;
            Cut = true;
            BlendDuration = 0f;
            WantsSlowMotion = false;
            _lastSegment = null;
            _tracksideRequest = 0f;
            _tracksideCooldown = 0f;
            _cornerCooldown = 0f;
            _frontChaseUsed = false;
            _slowSeconds = 0f;
        }

        public void Update(RaceCameraContext ctx, RaceCameraMode mode, float realDelta)
        {
            Switched = false;
            Cut = false;
            ShotSeconds += realDelta;
            _tracksideRequest -= realDelta;
            _tracksideCooldown -= realDelta;
            _cornerCooldown -= realDelta;

            // 見せ場の区間に入ったら、川べりのカメラを出す候補にする（少しの間だけ有効）
            if (ctx.Segment != _lastSegment)
            {
                if (_lastSegment != null && ctx.HasStarted && RaceShotComposer.IsShowPiece(ctx.Segment)) _tracksideRequest = _s.TracksideRequestSeconds;
                _lastSegment = ctx.Segment;
            }

            var next = Choose(ctx, mode, out var anchor);
            if (next != Current) Switch(next, anchor);
            UpdateSlowMotion(ctx, mode, realDelta);
        }

        private RaceShotKind Choose(RaceCameraContext ctx, RaceCameraMode mode, out ShotAnchor anchor)
        {
            anchor = Anchor;
            switch (mode)
            {
                case RaceCameraMode.WidePack:
                    return RaceShotKind.WidePack;
                case RaceCameraMode.Result:
                    return RaceShotKind.Result;
                case RaceCameraMode.Finish:
                    // ゴールの瞬間を横から撮っていたら、少しだけ見送ってから引く
                    return Current == RaceShotKind.GoalSide && ShotSeconds < _s.GoalLingerSeconds ? RaceShotKind.GoalSide : RaceShotKind.Finish;
            }

            if (!ctx.HasStarted || ctx.RaceSeconds < _s.StartHoldSeconds) return RaceShotKind.StartAerial;
            if (ctx.PlayerOut) return Current == RaceShotKind.GoalSide ? RaceShotKind.GoalSide : RaceShotKind.Follow;

            bool special = ctx.PlaybackSpeed <= _s.MaxSpeedForSpecialShots;
            bool attention = ctx.FurnaceAttention;
            bool final = ctx.Progress >= _s.FinalSpurtProgress;
            float realSpeed = Mathf.Max(1f, ctx.PlayerSpeed) * Mathf.Max(1f, ctx.PlaybackSpeed);
            float secondsToGoal = ctx.RemainingMeters / realSpeed;

            // ゴール直前: ゴール線の横へ（保持時間より優先。炉の判断中でも自キャラは正面に映る）
            if (Current == RaceShotKind.GoalSide) return RaceShotKind.GoalSide;
            if (special && ctx.Geometry != null && secondsToGoal <= _s.GoalTriggerSeconds && ctx.RemainingMeters <= _s.GoalMaxMeters)
            {
                anchor = RaceShotComposer.GoalAnchor(ctx, _s);
                return RaceShotKind.GoalSide;
            }

            // 葉脈炉の判断中（ぴったり始動を狙う・止めどきを見る）は、横・前からの絵をやめて後ろからに戻す
            if (attention && RaceShotKinds.IsDramatic(Current)) return final ? RaceShotKind.FinalFollow : RaceShotKind.Follow;

            // 続いているショット
            switch (Current)
            {
                case RaceShotKind.Trackside:
                    if (ShotSeconds < _s.TracksideMaxSeconds && !RaceShotComposer.HasPassed(ctx, Anchor.Position, _s.TracksidePassMargin)) return Current;
                    break;
                case RaceShotKind.FrontChase:
                    if (ShotSeconds < _s.FrontChaseSeconds) return Current;
                    break;
                case RaceShotKind.CornerSide:
                    if (ShotSeconds < _s.CornerSideMinSeconds
                        || (ShotSeconds < _s.CornerSideMaxSeconds && Mathf.Abs(ctx.TurnAheadDegrees) >= _s.CornerSideAngle * 0.6f)) return Current;
                    break;
                case RaceShotKind.Duel:
                    if (final && (ShotSeconds < _s.DuelMinSeconds || IsDuel(ctx, 1.5f))) return Current;
                    break;
            }

            // 横・前からのショットが終わったら、いったん後方追従に戻す（演出ショットを続けて出さない）
            if (!final && RaceShotKinds.IsDramatic(Current)) return RaceShotKind.Follow;

            if (final)
            {
                // ラストスパートの入り: 一度だけ前から迫る絵
                if (!_frontChaseUsed && special && !attention && secondsToGoal > _s.FrontChaseSeconds + _s.GoalTriggerSeconds + 0.5f)
                {
                    _frontChaseUsed = true;
                    anchor = new ShotAnchor(Vector3.zero, RaceShotComposer.RoomSide(ctx));
                    return RaceShotKind.FrontChase;
                }

                if (IsDuel(ctx, 1f) && (Current != RaceShotKind.FinalFollow || ShotSeconds >= _s.MinHoldSeconds * 0.5f)) return RaceShotKind.Duel;
                return RaceShotKind.FinalFollow;
            }

            // 後方追従に戻ったばかりなら保持する（切替が続かないように）
            if (Current == RaceShotKind.Follow && ShotSeconds < _s.MinHoldSeconds) return RaceShotKind.Follow;

            if (special && !attention && ctx.Geometry != null)
            {
                if (_tracksideRequest > 0f && _tracksideCooldown <= 0f)
                {
                    _tracksideRequest = 0f;
                    anchor = RaceShotComposer.TracksideAnchor(ctx, _s);
                    return RaceShotKind.Trackside;
                }

                if (_cornerCooldown <= 0f && Mathf.Abs(ctx.TurnAheadDegrees) >= _s.CornerSideAngle)
                {
                    anchor = new ShotAnchor(Vector3.zero, RaceShotComposer.CornerSideOf(ctx, _s));
                    return RaceShotKind.CornerSide;
                }
            }

            return RaceShotKind.Follow;
        }

        private bool IsDuel(RaceCameraContext ctx, float rangeScale)
        {
            return ctx.HasRival && Mathf.Abs(ctx.RivalGapMeters) <= _s.DuelRange * rangeScale;
        }

        private void Switch(RaceShotKind next, ShotAnchor anchor)
        {
            if (Current == RaceShotKind.CornerSide) _cornerCooldown = _s.CornerSideCooldown;
            if (Current == RaceShotKind.Trackside) _tracksideCooldown = _s.TracksideCooldown;
            Cut = RaceShotKinds.NeedsCut(Current, next);
            BlendDuration = Cut ? 0f : BlendFor(Current, next);
            Current = next;
            Anchor = anchor;
            ShotSeconds = 0f;
            Switched = true;
        }

        private float BlendFor(RaceShotKind from, RaceShotKind to)
        {
            if (from == RaceShotKind.StartAerial) return _s.StartBlendSeconds;
            if (to == RaceShotKind.Result) return 1.2f;
            if (to == RaceShotKind.CornerSide || from == RaceShotKind.CornerSide) return _s.BlendSeconds * 1.2f;
            return _s.BlendSeconds;
        }

        private void UpdateSlowMotion(RaceCameraContext ctx, RaceCameraMode mode, float realDelta)
        {
            bool wants = mode == RaceCameraMode.PlayerFollow && Current == RaceShotKind.GoalSide && !ctx.PlayerOut
                && ctx.HasRival && Mathf.Abs(ctx.RivalGapMeters) <= _s.SlowRivalRange && _slowSeconds < _s.SlowMaxSeconds;
            if (wants) _slowSeconds += realDelta;
            WantsSlowMotion = wants;
        }
    }
}
