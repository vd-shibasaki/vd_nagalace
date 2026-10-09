using UnityEngine;
using UnityEngine.EventSystems;

namespace NagaRace.Presentation.Race
{
    /// <summary>
    /// 引き上げボタン（Q-31）。押している間だけ IsHeld が true。長押しの秒数の計測と送信は RacePresenter が行う
    /// （1秒の長押しで棄権。誤操作防止）。
    /// </summary>
    public sealed class PullOutButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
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
