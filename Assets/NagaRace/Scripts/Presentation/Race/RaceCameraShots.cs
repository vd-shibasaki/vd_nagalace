using System;
using System.Collections.Generic;
using NagaRace.Domain.Race;
using UnityEngine;

namespace NagaRace.Presentation.Race
{
    /// <summary>
    /// レースカメラのショットの種類（07 §13「Player follow / Wide pack / Event cut / Finish」を細かくしたもの）。
    /// どのショットも自キャラを画面内に収める。選ぶのは <see cref="RaceShotDirector"/>、絵を作るのは <see cref="RaceShotComposer"/>。
    /// </summary>
    public enum RaceShotKind
    {
        /// <summary>スタート前後の俯瞰。集団全体と川の先を見せてから追従へ降りる。</summary>
        StartAerial,
        /// <summary>後方追従（基本）。直線では緩く、カーブでは外へ振ってバンクする。</summary>
        Follow,
        /// <summary>コーナーの外側から横に並走して流す。</summary>
        CornerSide,
        /// <summary>見せ場の区間（早瀬・滝・渦・狭所・岩場）で、川べりの先に置いたカメラから迫ってくる葉っぱを望遠で撮る。</summary>
        Trackside,
        /// <summary>ラストスパートの入り。前から振り返って、迫ってくる葉っぱを撮る。</summary>
        FrontChase,
        /// <summary>ラストスパートの後方追従。低く近く、視野角を広げる。</summary>
        FinalFollow,
        /// <summary>ラストスパートで競り合う相手と並べて、斜め後ろから撮る。</summary>
        Duel,
        /// <summary>ゴール線の横から、ゴールの瞬間を撮る（接戦ならスロー）。</summary>
        GoalSide,
        /// <summary>集団全体（プレイヤーが選ぶ固定カメラ・引き上げ後）。</summary>
        WidePack,
        /// <summary>自キャラのゴール後。ゴール付近を見下ろす。</summary>
        Finish,
        /// <summary>リザルト。自キャラの斜め前から寄る。</summary>
        Result,
    }

    /// <summary>ショットの向きのまとまり。違うまとまりの間はカット、同じ（または俯瞰⇔後方）はなめらかにつなぐ。</summary>
    public enum RaceShotGroup
    {
        Overview,
        Rear,
        Front,
        Result,
    }

    public static class RaceShotKinds
    {
        public static RaceShotGroup GroupOf(RaceShotKind kind)
        {
            switch (kind)
            {
                case RaceShotKind.Follow:
                case RaceShotKind.FinalFollow:
                case RaceShotKind.Duel:
                case RaceShotKind.CornerSide:
                    return RaceShotGroup.Rear;
                case RaceShotKind.Trackside:
                case RaceShotKind.FrontChase:
                case RaceShotKind.GoalSide:
                    return RaceShotGroup.Front;
                case RaceShotKind.Result:
                    return RaceShotGroup.Result;
                default:
                    return RaceShotGroup.Overview;
            }
        }

        /// <summary>後ろから見るショット（葉脈炉の加速で視野角を広げる・寄りを効かせる対象）。</summary>
        public static bool IsRear(RaceShotKind kind) => GroupOf(kind) == RaceShotGroup.Rear;

        /// <summary>葉脈炉の判断中には出さないショット（横・前から撮るもの）。</summary>
        public static bool IsDramatic(RaceShotKind kind) =>
            kind == RaceShotKind.CornerSide || kind == RaceShotKind.Trackside || kind == RaceShotKind.FrontChase;

        /// <summary>切替をカット（瞬時）にするか。向きが大きく変わる切替は、途中の絵で自キャラを見失わないようカットにする。</summary>
        public static bool NeedsCut(RaceShotKind from, RaceShotKind to)
        {
            if (from == to) return false;
            var a = GroupOf(from);
            var b = GroupOf(to);
            if (a == RaceShotGroup.Front || b == RaceShotGroup.Front) return true;
            return false;
        }
    }

    /// <summary>カメラの位置・注視点・視野角・ロール（度）。</summary>
    public readonly struct CameraPose
    {
        public CameraPose(Vector3 position, Vector3 lookAt, float fov, float roll)
        {
            Position = position;
            LookAt = lookAt;
            Fov = fov;
            Roll = roll;
        }

        public Vector3 Position { get; }
        public Vector3 LookAt { get; }
        public float Fov { get; }
        public float Roll { get; }

        public CameraPose Offset(Vector3 delta) => new CameraPose(Position + delta, LookAt + delta, Fov, Roll);

        public static CameraPose Lerp(CameraPose a, CameraPose b, float t)
        {
            return new CameraPose(Vector3.Lerp(a.Position, b.Position, t), Vector3.Lerp(a.LookAt, b.LookAt, t),
                Mathf.Lerp(a.Fov, b.Fov, t), Mathf.Lerp(a.Roll, b.Roll, t));
        }
    }

    /// <summary>ショットごとに決める固定の値（川べりのカメラの位置・どちら側から撮るか）。</summary>
    public readonly struct ShotAnchor
    {
        public ShotAnchor(Vector3 position, float side)
        {
            Position = position;
            Side = side;
        }

        public Vector3 Position { get; }
        /// <summary>川の右（+1）か左（-1）か。</summary>
        public float Side { get; }
    }

    /// <summary>
    /// カメラの演出を決めるための、その瞬間のレースの様子（RacePresenter が毎フレーム詰める）。
    /// 見た目だけに使い、シミュレーションの結果には一切影響させない。
    /// </summary>
    public sealed class RaceCameraContext
    {
        public RaceCourseGeometry Geometry { get; set; }
        public FlowSegment Segment { get; set; }
        public float SegmentOffset { get; set; }
        /// <summary>自キャラの進行度（0〜1）。</summary>
        public float Progress { get; set; }
        public float CourseLength { get; set; }
        public Vector3 PlayerPosition { get; set; }
        public Vector3 PlayerForward { get; set; }
        /// <summary>自キャラの速さ（m/s、レース時間）。</summary>
        public float PlayerSpeed { get; set; }
        /// <summary>スタートした（出走前の確認・予熱が終わって Tick が進んだ）。</summary>
        public bool HasStarted { get; set; }
        public float RaceSeconds { get; set; }
        /// <summary>自キャラがゴール・リタイア・引き上げでレースから外れた。</summary>
        public bool PlayerOut { get; set; }
        /// <summary>葉脈炉の判断中（勝負所で始動できる・立ち上がり中・稼働中）。横・前からのショットを出さない。</summary>
        public bool FurnaceAttention { get; set; }
        public bool HasRival { get; set; }
        public Vector3 RivalPosition { get; set; }
        /// <summary>一番近い相手との差（m）。+ なら相手が前。</summary>
        public float RivalGapMeters { get; set; }
        public IReadOnlyList<Vector3> PackPositions { get; set; }
        public Vector3 GoalPosition { get; set; }
        public float PlaybackSpeed { get; set; } = 1f;

        // ---- RaceShotComposer.Analyze が求める値 ----

        /// <summary>水平にした進行方向。</summary>
        public Vector3 Forward { get; internal set; } = Vector3.forward;
        /// <summary>流れに対して右向き（水平）。</summary>
        public Vector3 RiverRight { get; internal set; } = Vector3.right;
        /// <summary>この先（先読み距離）で川が曲がる角度（度）。+ なら右カーブ。</summary>
        public float TurnAheadDegrees { get; internal set; }
        /// <summary>今いる所の曲がり具合（度）。+ なら右カーブ。ロールに使う。</summary>
        public float TurnNowDegrees { get; internal set; }
        /// <summary>今いる流れ（分岐なら分かれた方の流れ）の中心からの横位置（m）。+ なら右。</summary>
        public float PlayerLateral { get; internal set; }
        /// <summary>コースの中心線からの横位置（m。分岐のずらしを含む）。</summary>
        public float CenterLineLateral { get; internal set; }
        public float HalfWidth { get; internal set; } = 6f;

        public float RemainingMeters => Mathf.Max(0f, (1f - Progress) * CourseLength);
    }

    /// <summary>カメラ演出の調整値。RaceCameraController の Inspector から触れる。</summary>
    [Serializable]
    public sealed class RaceShotSettings
    {
        [Header("後方追従")]
        // 低く近いほど、岸の草木が後ろへ流れていく速さを感じやすい（スピード感）
        [SerializeField] private float _followDistance = 8.8f;
        [SerializeField] private float _followHeight = 4.6f;
        [SerializeField] private float _lookAhead = 9f;
        /// <summary>追従カメラの最低視野角（度）。広いほど速く感じる。</summary>
        [SerializeField] private float _minFov = 64f;
        /// <summary>直線での追従の遅れ（秒）。大きいほど緩い。</summary>
        [SerializeField] private float _followSmoothTime = 0.32f;
        /// <summary>カーブでの追従の遅れ（秒）。</summary>
        [SerializeField] private float _cornerSmoothTime = 0.2f;
        /// <summary>直線で少し引く割合（カーブとのメリハリ）。</summary>
        [SerializeField] private float _straightLoosen = 0.1f;
        /// <summary>葉脈炉で加速している間に広げる視野角（度）。</summary>
        [SerializeField] private float _boostFovAdd = 13f;

        [Header("コーナー")]
        [SerializeField] private float _cornerLookAheadMeters = 40f;
        /// <summary>この角度（度）の先読みカーブで、外への振り・ロールが最大になる。</summary>
        [SerializeField] private float _cornerFullAngle = 40f;
        [SerializeField] private float _cornerOutsideShift = 3.2f;
        /// <summary>カーブでのロール（度）。倍速では小さくする。</summary>
        [SerializeField] private float _cornerRollMax = 5f;
        /// <summary>この角度（度）以上曲がるカーブで、横から流すショットに切り替える。</summary>
        [SerializeField] private float _cornerSideAngle = 22f;
        [SerializeField] private float _cornerSideDistance = 8.5f;
        [SerializeField] private float _cornerSideHeight = 3f;
        [SerializeField] private float _cornerSideBehind = 3f;
        [SerializeField] private float _cornerSideAhead = 2f;
        [SerializeField] private float _cornerSideLead = 3f;
        [SerializeField] private float _cornerSideFov = 56f;
        [SerializeField] private float _cornerSideMinSeconds = 2.4f;
        [SerializeField] private float _cornerSideMaxSeconds = 4.2f;
        [SerializeField] private float _cornerSideCooldown = 6f;

        [Header("見せ場（川べりの望遠）")]
        /// <summary>何秒先（実時間）の地点にカメラを置くか。</summary>
        [SerializeField] private float _tracksideLeadSeconds = 2.4f;
        [SerializeField] private float _tracksideMinMeters = 16f;
        [SerializeField] private float _tracksideMaxMeters = 70f;
        [SerializeField] private float _tracksideSide = 6f;
        [SerializeField] private float _tracksideHeight = 2.8f;
        [SerializeField] private float _tracksideMaxSeconds = 4f;
        /// <summary>カメラの何 m 手前まで来たら追従へ戻すか。</summary>
        [SerializeField] private float _tracksidePassMargin = 5f;
        [SerializeField] private float _tracksideCooldown = 8f;
        /// <summary>区間に入ってから何秒の間なら、保持時間を待ってショットを出すか。</summary>
        [SerializeField] private float _tracksideRequestSeconds = 1.5f;
        /// <summary>望遠のとき、自キャラのまわりを何 m の幅で切り取るか。</summary>
        [SerializeField] private float _teleFrameMeters = 4.5f;
        [SerializeField] private float _teleMinFov = 24f;
        [SerializeField] private float _teleMaxFov = 58f;

        [Header("スタート")]
        /// <summary>スタート後も俯瞰を続ける秒数（レース時間）。</summary>
        [SerializeField] private float _startHoldSeconds = 1.8f;
        [SerializeField] private float _startBlendSeconds = 2.4f;
        [SerializeField] private float _aerialBack = 24f;
        [SerializeField] private float _aerialHeight = 17f;
        [SerializeField] private float _aerialSide = 5f;
        [SerializeField] private float _aerialFov = 55f;

        [Header("ラストスパート")]
        [SerializeField] private float _finalSpurtProgress = 0.85f;
        [SerializeField] private float _finalDistance = 6.4f;
        [SerializeField] private float _finalHeight = 2.5f;
        [SerializeField] private float _finalLookAhead = 7.5f;
        [SerializeField] private float _finalFovAdd = 7f;
        [SerializeField] private float _frontChaseSeconds = 2.8f;
        [SerializeField] private float _frontAheadStart = 12f;
        [SerializeField] private float _frontAheadEnd = 6.5f;
        [SerializeField] private float _frontHeight = 2f;
        [SerializeField] private float _frontSide = 2.5f;
        /// <summary>この差（m）以内の相手がいれば競り合いのショットにする。</summary>
        [SerializeField] private float _duelRange = 7f;
        [SerializeField] private float _duelMinSeconds = 2.5f;
        [SerializeField] private float _duelDistance = 6.5f;
        [SerializeField] private float _duelSide = 2.8f;
        [SerializeField] private float _duelHeight = 2.6f;

        [Header("ゴール")]
        /// <summary>ゴールまで何秒（実時間）でゴール横のカメラに切り替えるか。</summary>
        [SerializeField] private float _goalTriggerSeconds = 1.5f;
        [SerializeField] private float _goalMaxMeters = 80f;
        /// <summary>ゴール横のカメラを、ゴール線の何 m 先に置くか。</summary>
        [SerializeField] private float _goalPastLine = 12f;
        /// <summary>水面からの高さ。ゴールの門の板より十分低くする。</summary>
        [SerializeField] private float _goalHeight = 1.6f;
        /// <summary>ゴール後もゴール横のカメラで見送る秒数（実時間）。</summary>
        [SerializeField] private float _goalLingerSeconds = 1f;
        /// <summary>接戦のゴール前のスローの再生倍率（見た目の再生だけ。結果は変わらない）。</summary>
        [SerializeField] private float _slowScale = 0.4f;
        [SerializeField] private float _slowRivalRange = 4f;
        [SerializeField] private float _slowMaxSeconds = 1.4f;

        [Header("共通")]
        /// <summary>後方追従に戻ってから次の演出ショットまでの最低保持（実時間・秒）。</summary>
        [SerializeField] private float _minHoldSeconds = 2.2f;
        [SerializeField] private float _blendSeconds = 0.9f;
        /// <summary>この再生倍率以下でだけ横・前・ゴールのショットを出す（x4 では後方だけにして酔わないように）。</summary>
        [SerializeField] private float _maxSpeedForSpecialShots = 2f;
        /// <summary>川べりのカメラを岸から何 m まで出してよいか。</summary>
        [SerializeField] private float _bankMargin = 0.8f;
        /// <summary>自キャラが画面の端からこの割合より外に出そうなら向け直す。</summary>
        [SerializeField] private float _viewMargin = 0.07f;
        [SerializeField] private float _minCameraDistance = 2.6f;

        public float FollowDistance => _followDistance;
        public float FollowHeight => _followHeight;
        public float LookAhead => _lookAhead;
        public float MinFov => _minFov;
        public float FollowSmoothTime => _followSmoothTime;
        public float CornerSmoothTime => _cornerSmoothTime;
        public float StraightLoosen => _straightLoosen;
        public float BoostFovAdd => _boostFovAdd;

        public float CornerLookAheadMeters => _cornerLookAheadMeters;
        public float CornerFullAngle => Mathf.Max(1f, _cornerFullAngle);
        public float CornerOutsideShift => _cornerOutsideShift;
        public float CornerRollMax => _cornerRollMax;
        public float CornerSideAngle => _cornerSideAngle;
        public float CornerSideDistance => _cornerSideDistance;
        public float CornerSideHeight => _cornerSideHeight;
        public float CornerSideBehind => _cornerSideBehind;
        public float CornerSideAhead => _cornerSideAhead;
        public float CornerSideLead => _cornerSideLead;
        public float CornerSideFov => _cornerSideFov;
        public float CornerSideMinSeconds => _cornerSideMinSeconds;
        public float CornerSideMaxSeconds => Mathf.Max(0.1f, _cornerSideMaxSeconds);
        public float CornerSideCooldown => _cornerSideCooldown;

        public float TracksideLeadSeconds => _tracksideLeadSeconds;
        public float TracksideMinMeters => _tracksideMinMeters;
        public float TracksideMaxMeters => _tracksideMaxMeters;
        public float TracksideSide => _tracksideSide;
        public float TracksideHeight => _tracksideHeight;
        public float TracksideMaxSeconds => _tracksideMaxSeconds;
        public float TracksidePassMargin => _tracksidePassMargin;
        public float TracksideCooldown => _tracksideCooldown;
        public float TracksideRequestSeconds => _tracksideRequestSeconds;
        public float TeleFrameMeters => _teleFrameMeters;
        public float TeleMinFov => _teleMinFov;
        public float TeleMaxFov => _teleMaxFov;

        public float StartHoldSeconds => _startHoldSeconds;
        public float StartBlendSeconds => _startBlendSeconds;
        public float AerialBack => _aerialBack;
        public float AerialHeight => _aerialHeight;
        public float AerialSide => _aerialSide;
        public float AerialFov => _aerialFov;

        public float FinalSpurtProgress => _finalSpurtProgress;
        public float FinalDistance => _finalDistance;
        public float FinalHeight => _finalHeight;
        public float FinalLookAhead => _finalLookAhead;
        public float FinalFovAdd => _finalFovAdd;
        public float FrontChaseSeconds => Mathf.Max(0.1f, _frontChaseSeconds);
        public float FrontAheadStart => _frontAheadStart;
        public float FrontAheadEnd => _frontAheadEnd;
        public float FrontHeight => _frontHeight;
        public float FrontSide => _frontSide;
        public float DuelRange => _duelRange;
        public float DuelMinSeconds => _duelMinSeconds;
        public float DuelDistance => _duelDistance;
        public float DuelSide => _duelSide;
        public float DuelHeight => _duelHeight;

        public float GoalTriggerSeconds => _goalTriggerSeconds;
        public float GoalMaxMeters => _goalMaxMeters;
        public float GoalPastLine => _goalPastLine;
        public float GoalHeight => _goalHeight;
        public float GoalLingerSeconds => _goalLingerSeconds;
        public float SlowScale => Mathf.Clamp(_slowScale, 0.1f, 1f);
        public float SlowRivalRange => _slowRivalRange;
        public float SlowMaxSeconds => _slowMaxSeconds;

        public float MinHoldSeconds => _minHoldSeconds;
        public float BlendSeconds => _blendSeconds;
        public float MaxSpeedForSpecialShots => _maxSpeedForSpecialShots;
        public float BankMargin => _bankMargin;
        public float ViewMargin => _viewMargin;
        public float MinCameraDistance => _minCameraDistance;
    }
}
