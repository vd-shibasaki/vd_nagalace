using UnityEngine;
using UnityEngine.EventSystems;

namespace NagaRace.Presentation.Race
{
    /// <summary>
    /// 押している間だけ IsHeld が true になる画面上のボタン（進路の左右の寄せ: 04 §5.3）。
    /// 何を送るかは RacePresenter が決める。
    /// </summary>
    public sealed class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public bool IsHeld { get; private set; }

        public void OnPointerDown(PointerEventData eventData) => IsHeld = true;

        public void OnPointerUp(PointerEventData eventData) => IsHeld = false;

        public void OnPointerExit(PointerEventData eventData) => IsHeld = false;

        private void OnDisable()
        {
            IsHeld = false;
        }
    }
}
