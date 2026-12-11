using UnityEngine;

namespace NagaRace.Presentation.Environment
{
    /// <summary>観客のまとまりを、それぞれの拍子でぴょんぴょん跳ねさせる（見た目だけ）。</summary>
    public sealed class CrowdBounce : MonoBehaviour
    {
        private float _phase;
        private float _speed;
        private Vector3 _base;
        private bool _ready;

        public void Configure(float phase, float speed)
        {
            _phase = phase;
            _speed = speed;
        }

        private void Update()
        {
            if (!_ready)
            {
                _base = transform.position;
                _ready = true;
            }

            float s = Mathf.Abs(Mathf.Sin(Time.time * _speed * Mathf.PI + _phase));
            transform.position = _base + Vector3.up * s * 0.22f;
        }
    }
}
