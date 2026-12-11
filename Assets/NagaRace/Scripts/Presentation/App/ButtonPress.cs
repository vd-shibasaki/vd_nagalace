using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NagaRace.Presentation.App
{
    /// <summary>
    /// 【2026-11 テーマ】押すと少し沈み、離すとぽんと戻るボタンの手触り。
    /// 沈んでいる間は下の厚み（影）を薄くし、ボタンが押し込まれたように見せる。見た目だけでゲームの状態は変えない。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ButtonPress : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        private const float PressedScale = 0.95f;
        private const float Speed = 18f;

        private Selectable _selectable;
        private bool _pressed;
        private float _scale = 1f;
        private float _velocity;

        private void Awake()
        {
            _selectable = GetComponent<Selectable>();
        }

        private void OnDisable()
        {
            _pressed = false;
            _scale = 1f;
            _velocity = 0f;
            transform.localScale = Vector3.one;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_selectable != null && !_selectable.IsInteractable()) return;
            _pressed = true;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _pressed = false;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _pressed = false;
        }

        private void Update()
        {
            float target = _pressed ? PressedScale : 1f;
            if (Mathf.Abs(_scale - target) < 0.0005f && Mathf.Abs(_velocity) < 0.0005f)
            {
                if (_scale != target)
                {
                    _scale = target;
                    transform.localScale = new Vector3(_scale, _scale, 1f);
                }

                return;
            }

            // ばね（離したときに少し行き過ぎて戻る）
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            _velocity += (target - _scale) * Speed * Speed * dt;
            _velocity *= Mathf.Exp(-Speed * 0.9f * dt);
            _scale += _velocity * dt;
            transform.localScale = new Vector3(_scale, _scale, 1f);
        }
    }
}
