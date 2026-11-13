using NagaRace.Domain.Race;
using UnityEngine;

namespace NagaRace.Presentation.Race
{
    /// <summary>
    /// ショットごとのカメラの位置・注視点を作る（見た目だけ）。どのショットも注視点を自キャラの近くに置き、
    /// 自キャラが画面から外れないようにする。川べりに置くカメラは川幅の内側（岸から少し出るまで）にとどめ、土手や木に埋まらないようにする。
    /// </summary>
    public static class RaceShotComposer
    {
        /// <summary>カーブの先読み・自キャラの横位置など、ショットを選ぶ・作るための値を求める。</summary>
        public static void Analyze(RaceCameraContext ctx, RaceShotSettings s)
        {
            ctx.Forward = Flat(ctx.PlayerForward, Vector3.forward);
            var geo = ctx.Geometry;
            if (geo == null || ctx.CourseLength <= 0f)
            {
                ctx.RiverRight = Vector3.Cross(Vector3.up, ctx.Forward).normalized;
                ctx.TurnAheadDegrees = 0f;
                ctx.TurnNowDegrees = 0f;
                ctx.PlayerLateral = 0f;
                ctx.CenterLineLateral = 0f;
                return;
            }

            float p = Mathf.Clamp01(ctx.Progress);
            float length = ctx.CourseLength;
            // 速いほど先まで読む（曲がり始める前に外へ振っておく）
            float ahead = Mathf.Max(s.CornerLookAheadMeters, ctx.PlayerSpeed * 2.5f);
            var t0 = Flat(geo.Tangent(p), ctx.Forward);
            var t1 = Flat(geo.Tangent(Mathf.Min(1f, p + ahead / length)), t0);
            ctx.TurnAheadDegrees = Vector3.SignedAngle(t0, t1, Vector3.up);
            var tb = Flat(geo.Tangent(Mathf.Max(0f, p - 8f / length)), t0);
            var tf = Flat(geo.Tangent(Mathf.Min(1f, p + 14f / length)), t0);
            ctx.TurnNowDegrees = Vector3.SignedAngle(tb, tf, Vector3.up);
            ctx.RiverRight = geo.Right(p);
            ctx.CenterLineLateral = Vector3.Dot(ctx.PlayerPosition - geo.Center(p), ctx.RiverRight);
            if (ctx.Segment != null)
            {
                var center = geo.Point(ctx.Segment, ctx.SegmentOffset, 0f);
                ctx.PlayerLateral = Vector3.Dot(ctx.PlayerPosition - center, ctx.RiverRight);
                ctx.HalfWidth = geo.WidthAt(ctx.Segment, ctx.SegmentOffset) * 0.5f;
            }
            else
            {
                ctx.PlayerLateral = ctx.CenterLineLateral;
            }
        }

        public static CameraPose Compose(RaceShotKind kind, RaceCameraContext ctx, RaceShotSettings s, ShotAnchor anchor, float shotSeconds, float baseFov)
        {
            switch (kind)
            {
                case RaceShotKind.StartAerial: return Aerial(ctx, s);
                case RaceShotKind.FinalFollow: return Chase(ctx, s, s.FinalDistance, s.FinalHeight, s.FinalLookAhead, baseFov + s.FinalFovAdd);
                case RaceShotKind.CornerSide: return CornerSide(ctx, s, anchor, shotSeconds);
                case RaceShotKind.Trackside:
                case RaceShotKind.GoalSide:
                    return Telephoto(ctx, s, anchor.Position);
                case RaceShotKind.FrontChase: return FrontChase(ctx, s, anchor, shotSeconds, baseFov);
                case RaceShotKind.Duel:
                    return ctx.HasRival ? Duel(ctx, s, baseFov) : Chase(ctx, s, s.FinalDistance, s.FinalHeight, s.FinalLookAhead, baseFov + s.FinalFovAdd);
                case RaceShotKind.WidePack: return Wide(ctx, baseFov);
                case RaceShotKind.Finish: return Finish(ctx, baseFov);
                case RaceShotKind.Result: return Result(ctx, baseFov);
                default: return Chase(ctx, s, s.FollowDistance, s.FollowHeight, s.LookAhead, baseFov);
            }
        }

        /// <summary>カメラの追従の遅れ（秒、レース時間）。0 なら目標へそのまま置く（川べりに固定するショット）。</summary>
        public static float SmoothTime(RaceShotKind kind, RaceCameraContext ctx, RaceShotSettings s)
        {
            switch (kind)
            {
                case RaceShotKind.Follow:
                    // 直線は緩く、カーブはきびきび
                    return Mathf.Lerp(s.FollowSmoothTime, s.CornerSmoothTime, CornerAmount(ctx, s));
                case RaceShotKind.FinalFollow: return s.CornerSmoothTime * 0.8f;
                case RaceShotKind.Duel: return 0.25f;
                case RaceShotKind.CornerSide: return 0.18f;
                case RaceShotKind.StartAerial: return 0.4f;
                case RaceShotKind.WidePack: return 0.25f;
                case RaceShotKind.Finish: return 0.35f;
                case RaceShotKind.Result: return 0.3f;
                default: return 0f;
            }
        }

        public static bool IsShowPiece(FlowSegment segment)
        {
            if (segment == null) return false;
            if (segment.HasTag(SegmentTags.Rapid) || segment.HasTag(SegmentTags.Waterfall)
                || segment.HasTag(SegmentTags.Whirlpool) || segment.HasTag(SegmentTags.Narrow)) return true;
            var flow = segment.Flow;
            // 岩場・渦のある区間
            return flow != null && (flow.Rocks.Count >= 3 || flow.Whirlpools.Count > 0);
        }

        /// <summary>自キャラから見て広い方（川の中心側）。+1 なら右。</summary>
        public static float RoomSide(RaceCameraContext ctx) => ctx.PlayerLateral >= 0f ? -1f : 1f;

        /// <summary>カーブで横から撮る側。基本は外側。外側の岸が近すぎるときは内側。</summary>
        public static float CornerSideOf(RaceCameraContext ctx, RaceShotSettings s)
        {
            float outward = ctx.TurnAheadDegrees >= 0f ? -1f : 1f;
            float limit = ctx.HalfWidth + s.BankMargin;
            float roomOut = limit - outward * ctx.PlayerLateral;
            float roomIn = limit + outward * ctx.PlayerLateral;
            return roomOut >= s.CornerSideDistance * 0.6f || roomOut >= roomIn ? outward : -outward;
        }

        /// <summary>見せ場のカメラ: 自キャラが数秒後に通る所の川べり。</summary>
        public static ShotAnchor TracksideAnchor(RaceCameraContext ctx, RaceShotSettings s)
        {
            var geo = ctx.Geometry;
            float realSpeed = Mathf.Max(3f, ctx.PlayerSpeed) * Mathf.Max(1f, ctx.PlaybackSpeed);
            float ahead = Mathf.Clamp(s.TracksideLeadSeconds * realSpeed, s.TracksideMinMeters, s.TracksideMaxMeters);
            float pa = Mathf.Min(1f, ctx.Progress + ahead / Mathf.Max(1f, ctx.CourseLength));
            float side = RoomSide(ctx);
            float camLat = ClampToRiver(ctx, s, ctx.PlayerLateral + side * s.TracksideSide);
            // 分岐で流れが中心線からずれている分
            float branch = ctx.CenterLineLateral - ctx.PlayerLateral;
            var position = geo.Center(pa) + geo.Right(pa) * (branch + camLat) + Vector3.up * s.TracksideHeight;
            return new ShotAnchor(position, side);
        }

        /// <summary>ゴールのカメラ: ゴール線の少し先の、自キャラと反対側の川べり。</summary>
        public static ShotAnchor GoalAnchor(RaceCameraContext ctx, RaceShotSettings s)
        {
            var geo = ctx.Geometry;
            var goal = geo.Course.GoalSegment;
            var tangent = Flat(geo.Tangent(1.0), ctx.Forward);
            var right = geo.Right(1.0);
            float half = geo.WidthAt(goal, goal.Length) * 0.5f;
            float side = RoomSide(ctx);
            // ゴール線の先・川の中の岸寄りに低く置き、ゴールの門の開口部越しに迫ってくる葉っぱを撮る。
            // 門の板と同じ高さに置くと板が画面を塞ぎ、岸の上に置くと石垣や岩に遮られる（スクショで確認済み）
            float lateral = side * Mathf.Max(1.5f, half - 1.5f);
            var position = ctx.GoalPosition + tangent * s.GoalPastLine + right * lateral + Vector3.up * s.GoalHeight;
            return new ShotAnchor(position, side);
        }

        /// <summary>自キャラが川べりのカメラの手前 margin m まで来た（通り過ぎる）。</summary>
        public static bool HasPassed(RaceCameraContext ctx, Vector3 anchor, float margin)
        {
            return Vector3.Dot(ctx.PlayerPosition - anchor, ctx.Forward) > -margin;
        }

        private static CameraPose Chase(RaceCameraContext ctx, RaceShotSettings s, float distance, float height, float lookAhead, float fov)
        {
            var player = ctx.PlayerPosition;
            var forward = ctx.Forward;
            float corner = CornerAmount(ctx, s);
            // 右カーブなら左（外）へ振って、曲がった先が見えるようにする
            var outward = -Mathf.Sign(ctx.TurnAheadDegrees) * ctx.RiverRight;
            float dist = distance * (1f + s.StraightLoosen * (1f - corner));
            var position = player - forward * dist + Vector3.up * height + outward * (s.CornerOutsideShift * corner);

            // 注視点は川の曲がる先へ寄せる
            var ahead = forward;
            if (ctx.Geometry != null && ctx.CourseLength > 0f)
            {
                ahead = Flat(ctx.Geometry.Tangent(Mathf.Min(1f, ctx.Progress + lookAhead * 1.5f / ctx.CourseLength)), forward);
            }

            var lookDirection = Vector3.Lerp(forward, ahead, 0.7f).normalized;
            var lookAt = player + lookDirection * lookAhead;
            // 曲がる方へ少し傾ける（右カーブで右に傾く）
            float roll = -Mathf.Clamp(ctx.TurnNowDegrees / 30f, -1f, 1f) * s.CornerRollMax * RollScale(ctx);
            return new CameraPose(position, lookAt, fov, roll);
        }

        private static CameraPose CornerSide(RaceCameraContext ctx, RaceShotSettings s, ShotAnchor anchor, float shotSeconds)
        {
            var player = ctx.PlayerPosition;
            float camLat = ClampToRiver(ctx, s, ctx.PlayerLateral + anchor.Side * s.CornerSideDistance);
            float actual = Mathf.Abs(camLat - ctx.PlayerLateral);
            // 岸が近くて横に離れられない分は、少し後ろ・上へ逃がす
            float lack = Mathf.Max(0f, s.CornerSideDistance - actual);
            // 斜め後ろから真横・やや前へ、ゆっくり回り込む
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(shotSeconds / s.CornerSideMaxSeconds));
            float along = Mathf.Lerp(-s.CornerSideBehind, s.CornerSideAhead, t) - lack * 0.8f;
            var position = player + ctx.RiverRight * (camLat - ctx.PlayerLateral) + ctx.Forward * along
                + Vector3.up * (s.CornerSideHeight + lack * 0.4f);
            var lookAt = player + ctx.Forward * s.CornerSideLead + Vector3.up * 0.4f;
            return new CameraPose(position, lookAt, s.CornerSideFov, 0f);
        }

        /// <summary>川べりに置いたカメラから自キャラを望遠で追う（遠いほど狭く切り取って、自キャラの大きさをそろえる）。</summary>
        private static CameraPose Telephoto(RaceCameraContext ctx, RaceShotSettings s, Vector3 position)
        {
            var focus = ctx.PlayerPosition + Vector3.up * 0.6f;
            float distance = Mathf.Max(0.5f, Vector3.Distance(position, focus));
            float fov = Mathf.Clamp(2f * Mathf.Atan(s.TeleFrameMeters / distance) * Mathf.Rad2Deg, s.TeleMinFov, s.TeleMaxFov);
            return new CameraPose(position, focus + ctx.Forward * 1.5f, fov, 0f);
        }

        private static CameraPose FrontChase(RaceCameraContext ctx, RaceShotSettings s, ShotAnchor anchor, float shotSeconds, float baseFov)
        {
            var player = ctx.PlayerPosition;
            // 前で待つカメラに、葉っぱがじわじわ迫ってくる
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(shotSeconds / s.FrontChaseSeconds));
            float ahead = Mathf.Lerp(s.FrontAheadStart, s.FrontAheadEnd, t);
            float camLat = ClampToRiver(ctx, s, ctx.PlayerLateral + anchor.Side * s.FrontSide);
            Vector3 position;
            if (ctx.Geometry != null && ctx.CourseLength > 0f)
            {
                // 川が曲がっていても岸に入らないよう、川の中心線に沿って前へ置く
                float pa = Mathf.Min(1f, ctx.Progress + ahead / ctx.CourseLength);
                float branch = ctx.CenterLineLateral - ctx.PlayerLateral;
                var center = ctx.Geometry.Center(pa);
                position = new Vector3(center.x, player.y, center.z) + ctx.Geometry.Right(pa) * (branch + camLat) + Vector3.up * s.FrontHeight;
            }
            else
            {
                position = player + ctx.Forward * ahead + ctx.RiverRight * (camLat - ctx.PlayerLateral) + Vector3.up * s.FrontHeight;
            }

            // 自キャラの少し後ろを見て、追ってくる相手も入れる
            var lookAt = player + Vector3.up * 0.7f - ctx.Forward * 2.5f;
            return new CameraPose(position, lookAt, baseFov + 2f, 0f);
        }

        private static CameraPose Duel(RaceCameraContext ctx, RaceShotSettings s, float baseFov)
        {
            var player = ctx.PlayerPosition;
            var rival = ctx.RivalPosition;
            var mid = (player + rival) * 0.5f;
            // 自キャラの側から撮って、自キャラを手前に置く
            float side = Vector3.Dot(player - rival, ctx.RiverRight) >= 0f ? 1f : -1f;
            float spread = Vector3.Distance(player, rival);
            float back = s.DuelDistance + spread * 0.5f;
            var position = mid - ctx.Forward * back + ctx.RiverRight * (side * s.DuelSide) + Vector3.up * s.DuelHeight;
            var lookAt = Vector3.Lerp(mid, player, 0.3f) + ctx.Forward * 4f;
            float roll = -Mathf.Clamp(ctx.TurnNowDegrees / 30f, -1f, 1f) * s.CornerRollMax * 0.5f * RollScale(ctx);
            return new CameraPose(position, lookAt, baseFov + 4f, roll);
        }

        private static CameraPose Aerial(RaceCameraContext ctx, RaceShotSettings s)
        {
            var center = PackCenter(ctx, 60f);
            var lookAt = Vector3.Lerp(center, ctx.PlayerPosition, 0.5f) + ctx.Forward * 6f;
            var position = lookAt - ctx.Forward * s.AerialBack + Vector3.up * s.AerialHeight + ctx.RiverRight * s.AerialSide;
            return new CameraPose(position, lookAt, s.AerialFov, 0f);
        }

        private static CameraPose Wide(RaceCameraContext ctx, float baseFov)
        {
            // 隊列が長く伸びても自キャラを見失わないよう、自キャラの周りの集団だけを入れる（H-01）
            var player = ctx.PlayerPosition;
            var bounds = new Bounds(player, Vector3.one);
            if (ctx.PackPositions != null)
            {
                foreach (var p in ctx.PackPositions)
                {
                    if ((p - player).sqrMagnitude <= 60f * 60f) bounds.Encapsulate(p);
                }
            }

            float spread = Mathf.Max(bounds.size.x, bounds.size.z);
            float distance = Mathf.Clamp(spread * 0.6f + 14f, 20f, 60f);
            // 注視点は自キャラ寄りにする（カメラの追従が遅れても自キャラが画面から外れないように）
            var lookAt = Vector3.Lerp(bounds.center, player, 0.45f);
            var position = lookAt - ctx.Forward * distance * 0.85f + Vector3.up * distance * 0.55f;
            return new CameraPose(position, lookAt, baseFov, 0f);
        }

        private static CameraPose Finish(RaceCameraContext ctx, float baseFov)
        {
            var forward = ctx.Forward;
            var position = ctx.GoalPosition + Vector3.up * 14f - forward * 6f + Vector3.Cross(Vector3.up, forward) * 10f;
            var lookAt = Vector3.Lerp(ctx.GoalPosition, ctx.PlayerPosition, 0.5f);
            return new CameraPose(position, lookAt, baseFov, 0f);
        }

        private static CameraPose Result(RaceCameraContext ctx, float baseFov)
        {
            var flat = ctx.Forward;
            // キャラの前から振り返って見るので、キャラの左（-右）が画面の右になる
            var side = -Vector3.Cross(Vector3.up, flat);
            // キャラの正面やや右から見る。キャラは画面の中央やや左（左の着順バッジと右の順位表の間）に置く
            var position = ctx.PlayerPosition + flat * 5.2f + side * 1.6f + Vector3.up * 1.9f;
            var lookAt = ctx.PlayerPosition + Vector3.up * 0.9f + side * 0.35f;
            return new CameraPose(position, lookAt, baseFov, 0f);
        }

        private static Vector3 PackCenter(RaceCameraContext ctx, float radius)
        {
            var player = ctx.PlayerPosition;
            var sum = player;
            int count = 1;
            if (ctx.PackPositions != null)
            {
                foreach (var p in ctx.PackPositions)
                {
                    if ((p - player).sqrMagnitude > radius * radius) continue;
                    sum += p;
                    count++;
                }
            }

            return sum / count;
        }

        /// <summary>カーブの強さ（0: 直線〜1: 急カーブ）。</summary>
        private static float CornerAmount(RaceCameraContext ctx, RaceShotSettings s) => Mathf.Clamp01(Mathf.Abs(ctx.TurnAheadDegrees) / s.CornerFullAngle);

        /// <summary>倍速ほどロールを弱める（酔わないように）。</summary>
        private static float RollScale(RaceCameraContext ctx) => 1f / Mathf.Max(1f, ctx.PlaybackSpeed);

        /// <summary>流れの中心からの横位置を、川幅（＋岸から少し）の内側にとどめる。</summary>
        private static float ClampToRiver(RaceCameraContext ctx, RaceShotSettings s, float lateral)
        {
            float limit = Mathf.Max(1f, ctx.HalfWidth + s.BankMargin);
            return Mathf.Clamp(lateral, -limit, limit);
        }

        private static Vector3 Flat(Vector3 v, Vector3 fallback)
        {
            var flat = new Vector3(v.x, 0f, v.z);
            return flat.sqrMagnitude > 1e-6f ? flat.normalized : fallback;
        }
    }
}
