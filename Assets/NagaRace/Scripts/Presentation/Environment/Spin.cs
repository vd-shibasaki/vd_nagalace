using UnityEngine;

namespace NagaRace.Presentation.Environment
{
    /// <summary>見た目だけの回転（水車など）。勝敗には関係しない。</summary>
    public sealed class Spin : MonoBehaviour
    {
        [SerializeField] private Vector3 _axis = Vector3.right;
        [SerializeField] private float _degreesPerSecond = 30f;

        public void Configure(Vector3 localAxis, float degreesPerSecond)
        {
            _axis = localAxis;
            _degreesPerSecond = degreesPerSecond;
        }

        private void Update()
        {
            transform.Rotate(_axis, _degreesPerSecond * Time.deltaTime, Space.Self);
        }
    }
}
