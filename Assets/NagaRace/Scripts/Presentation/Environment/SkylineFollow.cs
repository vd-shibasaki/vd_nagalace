using UnityEngine;

namespace NagaRace.Presentation.Environment
{
    /// <summary>
    /// 遠景（地平の連山・舞う花びら）をカメラの水平位置について行かせる（見た目だけ。勝敗には関係しない）。
    /// 連山はとても遠くにあるように、どこまで進んでも同じ大きさで地平に見える。花びらはカメラのまわりで舞い続ける。
    /// カメラは MainCamera（レースのカメラ）を使う。
    /// </summary>
    public sealed class SkylineFollow : MonoBehaviour
    {
        [SerializeField] private bool _followHeight;
        [SerializeField] private float _heightOffset;

        private Camera _camera;

        /// <summary>followHeight = true ならカメラの高さ + heightOffset にも合わせる（花びら用）。false なら高さは置いたまま。</summary>
        public void Configure(bool followHeight, float heightOffset)
        {
            _followHeight = followHeight;
            _heightOffset = heightOffset;
        }

        private void LateUpdate()
        {
            if (_camera == null || !_camera.isActiveAndEnabled) _camera = Camera.main;
            if (_camera == null) return;
            var c = _camera.transform.position;
            var p = transform.position;
            transform.position = new Vector3(c.x, _followHeight ? c.y + _heightOffset : p.y, c.z);
        }
    }
}
