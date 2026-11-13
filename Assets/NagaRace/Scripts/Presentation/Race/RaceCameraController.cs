using UnityEngine;

namespace NagaRace.Presentation.Race
{
    public enum RaceCameraMode
    {
        /// <summary>自キャラを中心にした演出カメラ（既定）。後方追従を基本に、カーブ・見せ場・ラストスパート・ゴールでショットを切り替える。</summary>
        PlayerFollow,
        /// <summary>集団全体が入るように引く（プレイヤーが選ぶ固定カメラ。演出ショットは出さない）。</summary>
        WidePack,
        /// <summary>自キャラのゴール後。ゴール付近を見下ろす。</summary>
        Finish,
        /// <summary>リザルト。自キャラの斜め前から寄って、画面の左側にキャラを映す（art_reference のリザルト画面）。</summary>
        Result,
    }

    /// <summary>
    /// レースカメラ（07 §13）。ショットの選択は <see cref="RaceShotDirector"/>、絵作りは <see cref="RaceShotComposer"/> に任せ、
    /// ここではショット間のつなぎ（カット / なめらかなブレンド）・追従の遅れ・葉脈炉の寄りと視野角・自キャラを画面に収める保険を受け持つ。
    /// 演出過多で順位が見えなくならないよう、どのショットでも自キャラを画面内に収めることを優先する。
    /// </summary>
    public sealed class RaceCameraController : MonoBehaviour
    {
        [SerializeField] private Camera _camera;
        [SerializeField] private RaceShotSettings _shots = new RaceShotSettings();

        private RaceShotDirector _director;
        private float _baseFov = -1f;
        private float _boostSmoothed;
        private float _punchRemaining;
        private float _punchDuration;
        private float _playbackScale = 1f;

        private Vector3 _position;
        private Vector3 _lookAt;
        private Vector3 _positionVelocity;
        private Vector3 _lookVelocity;
        private float _roll;
        private float _poseFov;
        private bool _hasPose;
        /// <summary>ブレンド元の絵（自キャラからの相対）。自キャラが動いても置いていかれないように相対で持つ。</summary>
        private CameraPose _blendFrom;
        private float _blendElapsed;
        private float _blendDuration;

        public RaceCameraMode Mode { get; set; } = RaceCameraMode.PlayerFollow;
        public Camera Camera => _camera;
        public RaceShotSettings Shots => _shots;

        /// <summary>今のショット（デバッグ・スクショ確認用）。</summary>
        public RaceShotKind Shot => Director.Current;

        /// <summary>自キャラの加速の強さ（0: なし、1: 葉脈炉、1.2: OVER FLOW）。後方からのショットの視野角に反映する。</summary>
        public float Boost { get; set; }

        /// <summary>
        /// 見た目の再生倍率（接戦のゴール前のスローで 1 未満になる）。RacePresenter が再生速度に掛ける。
        /// シミュレーションは固定 Tick のままなので、結果は変わらない。
        /// </summary>
        public float PlaybackScale => _playbackScale;

        private RaceShotDirector Director => _director ?? (_director = new RaceShotDirector(_shots));

        /// <summary>葉脈炉始動時などの短いカメラ寄り（03 §7）。後方からのショットだけに効かせる。</summary>
        public void Punch(float duration)
        {
            _punchDuration = duration;
            _punchRemaining = duration;
        }

        public void SetCamera(Camera camera)
        {
            _camera = camera;
        }

        /// <summary>レース開始時: 演出をはじめからにして、カメラをスタートの俯瞰へ即座に置く。</summary>
        public void Snap(RaceCameraContext context)
        {
            Director.Reset();
            _playbackScale = 1f;
            _boostSmoothed = 0f;
            _punchRemaining = 0f;
            _blendDuration = 0f;
            _hasPose = false;
            if (_camera == null || context == null) return;
            UpdateCamera(context, 0f, 0f);
        }

        /// <param name="raceDelta">レース時間の経過（倍速再生でも自キャラを見失わないよう、追従はレース時間で行う）。</param>
        /// <param name="realDelta">実時間の経過（ショットの保持・切替・ロールは実時間。倍速でも切替が慌ただしくならないように）。</param>
        public void UpdateCamera(RaceCameraContext context, float raceDelta, float realDelta)
        {
            if (_camera == null || context == null) return;
            if (_baseFov < 0f) _baseFov = Mathf.Max(_camera.fieldOfView, _shots.MinFov);
            _punchRemaining = Mathf.Max(0f, _punchRemaining - raceDelta);

            RaceShotComposer.Analyze(context, _shots);
            var director = Director;
            director.Update(context, Mode, realDelta);
            var player = context.PlayerPosition;
            bool cut = !_hasPose || director.Cut;
            if (director.Switched && !director.Cut && _hasPose)
            {
                // 今映っている絵からなめらかに移る
                _blendFrom = new CameraPose(_position, _lookAt, _poseFov, _roll).Offset(-player);
                _blendElapsed = 0f;
                _blendDuration = director.BlendDuration;
            }
            else if (cut)
            {
                _blendDuration = 0f;
            }

            _blendElapsed += realDelta;
            var kind = director.Current;
            var pose = RaceShotComposer.Compose(kind, context, _shots, director.Anchor, director.ShotSeconds, _baseFov);
            float blend = 1f;
            if (_blendDuration > 0f && _blendElapsed < _blendDuration)
            {
                blend = Mathf.SmoothStep(0f, 1f, _blendElapsed / _blendDuration);
                pose = CameraPose.Lerp(_blendFrom.Offset(player), pose, blend);
            }

            bool rear = RaceShotKinds.IsRear(kind) && Mode == RaceCameraMode.PlayerFollow;
            if (rear) pose = ApplyPunch(pose, player);

            ApplyPose(pose, kind, context, cut, raceDelta, realDelta);

            _boostSmoothed = Mathf.Lerp(_boostSmoothed, rear ? Boost : 0f, 1f - Mathf.Exp(-3f * raceDelta));
            _camera.fieldOfView = _poseFov + _shots.BoostFovAdd * _boostSmoothed;
            KeepPlayerInView(context);
            UpdatePlaybackScale(realDelta);
        }

        private CameraPose ApplyPunch(CameraPose pose, Vector3 player)
        {
            if (_punchDuration <= 0f) return pose;
            // 寄りは最大 30%。キャラを見失わないよう距離を詰めるだけにする
            float punch = Mathf.Sin(Mathf.Clamp01(_punchRemaining / _punchDuration) * Mathf.PI) * 0.3f;
            var offset = pose.Position - player;
            var closer = new Vector3(offset.x * (1f - punch), offset.y * (1f - punch * 0.5f), offset.z * (1f - punch));
            return new CameraPose(player + closer, pose.LookAt, pose.Fov, pose.Roll);
        }

        private void ApplyPose(CameraPose pose, RaceShotKind kind, RaceCameraContext context, bool cut, float raceDelta, float realDelta)
        {
            if (cut)
            {
                _position = pose.Position;
                _lookAt = pose.LookAt;
                _positionVelocity = Vector3.zero;
                _lookVelocity = Vector3.zero;
                _roll = pose.Roll;
            }
            else
            {
                float smoothTime = RaceShotComposer.SmoothTime(kind, context, _shots);
                if (smoothTime > 0f && raceDelta > 0f)
                {
                    _position = Vector3.SmoothDamp(_position, pose.Position, ref _positionVelocity, smoothTime, Mathf.Infinity, raceDelta);
                    _lookAt = Vector3.SmoothDamp(_lookAt, pose.LookAt, ref _lookVelocity, smoothTime * 0.6f, Mathf.Infinity, raceDelta);
                }
                else if (smoothTime <= 0f)
                {
                    _position = pose.Position;
                    _lookAt = pose.LookAt;
                    _positionVelocity = Vector3.zero;
                    _lookVelocity = Vector3.zero;
                }

                _roll = Mathf.Lerp(_roll, pose.Roll, 1f - Mathf.Exp(-3f * realDelta));
            }

            _poseFov = pose.Fov;
            _hasPose = true;

            // 近すぎると画面が葉っぱで埋まるので離す
            var focus = context.PlayerPosition + Vector3.up * 0.6f;
            var away = _position - focus;
            float min = _shots.MinCameraDistance;
            if (away.sqrMagnitude < min * min)
            {
                var direction = away.sqrMagnitude > 1e-4f ? away.normalized : (-context.Forward + Vector3.up * 0.5f).normalized;
                _position = focus + direction * min;
            }

            var look = _lookAt - _position;
            if (look.sqrMagnitude < 1e-4f) look = context.Forward;
            _camera.transform.position = _position;
            _camera.transform.rotation = Quaternion.LookRotation(look, Vector3.up) * Quaternion.Euler(0f, 0f, _roll);
        }

        /// <summary>保険: どのショット・つなぎの途中でも、自キャラが画面の端から外れそうなら自キャラへ向け直す（H-01）。</summary>
        private void KeepPlayerInView(RaceCameraContext context)
        {
            var focus = context.PlayerPosition + Vector3.up * 0.6f;
            var viewport = _camera.WorldToViewportPoint(focus);
            float m = _shots.ViewMargin;
            if (viewport.z > 0.5f && viewport.x >= m && viewport.x <= 1f - m && viewport.y >= m && viewport.y <= 1f - m) return;

            var look = focus - _camera.transform.position;
            if (look.sqrMagnitude < 1e-4f) return;
            _camera.transform.rotation = Quaternion.LookRotation(look, Vector3.up) * Quaternion.Euler(0f, 0f, _roll);
            // 次のフレームから注視点を自キャラ寄りにして、向け直しが続かないようにする
            _lookAt = Vector3.Lerp(_lookAt, focus, 0.5f);
            _lookVelocity = Vector3.zero;
        }

        private void UpdatePlaybackScale(float realDelta)
        {
            float target = Mode == RaceCameraMode.PlayerFollow && Director.WantsSlowMotion ? _shots.SlowScale : 1f;
            // 0.25 秒ほどで落とし、0.35 秒ほどで戻す（急に止まった・急に飛んだように見せない）
            float rate = target < _playbackScale ? 2.4f : 1.8f;
            _playbackScale = realDelta > 0f ? Mathf.MoveTowards(_playbackScale, target, rate * realDelta) : target;
        }
    }
}
