using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;

namespace NagaRace.Presentation.Race
{
    /// <summary>
    /// レース中の入力（07 §12 Race Action Map）。スマホのタッチ（画面上のボタン）とキーボード・ゲームパッドを同じ操作へ束ねる。
    /// 進路は「自分で」を選んだときだけ左右の寄せを受け付ける（Q-16 改: 04 §5.3）。
    /// TODO(M8): InputActionAsset（Assets/NagaRace/Settings/InputSystem_Actions）へ移し、キー設定を可能にする。
    /// </summary>
    public sealed class RaceInputController : MonoBehaviour
    {
        private InputAction _furnace;
        private InputAction _pullOut;
        private InputAction _steer;

        public event Action FurnacePressed;

        /// <summary>【Q-31】引き上げのキーを押している（長押しの秒数は RacePresenter が数える）。</summary>
        public bool IsPullOutHeld => _pullOut != null && _pullOut.IsPressed();

        /// <summary>【Q-16 改】押している左右の寄せ（-1 左 / 0 なし / +1 右）。</summary>
        public int SteerDirection
        {
            get
            {
                if (_steer == null) return 0;
                float v = _steer.ReadValue<float>();
                return v <= -0.4f ? -1 : v >= 0.4f ? 1 : 0;
            }
        }

        private void Awake()
        {
            _furnace = new InputAction("FurnaceToggle", InputActionType.Button);
            _furnace.AddBinding("<Keyboard>/space");
            _furnace.AddBinding("<Gamepad>/buttonSouth");
            _furnace.performed += _ => FurnacePressed?.Invoke();
            _pullOut = new InputAction("PullOut", InputActionType.Button);
            _pullOut.AddBinding("<Keyboard>/r");
            _pullOut.AddBinding("<Gamepad>/buttonNorth");
            _steer = new InputAction("Steer", InputActionType.Value);
            _steer.AddCompositeBinding("1DAxis").With("Negative", "<Keyboard>/leftArrow").With("Positive", "<Keyboard>/rightArrow");
            _steer.AddCompositeBinding("1DAxis").With("Negative", "<Keyboard>/a").With("Positive", "<Keyboard>/d");
            _steer.AddCompositeBinding("1DAxis").With("Negative", "<Gamepad>/dpad/left").With("Positive", "<Gamepad>/dpad/right");
            _steer.AddBinding("<Gamepad>/leftStick/x");

            EnsureEventSystem();
        }

        private void OnEnable()
        {
            _furnace?.Enable();
            _pullOut?.Enable();
            _steer?.Enable();
        }

        private void OnDisable()
        {
            _furnace?.Disable();
            _pullOut?.Disable();
            _steer?.Disable();
        }

        private void OnDestroy()
        {
            _furnace?.Dispose();
            _pullOut?.Dispose();
            _steer?.Dispose();
        }

        /// <summary>uGUI ボタンを Input System で押せるようにする。</summary>
        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null || FindFirstObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            DontDestroyOnLoad(go);
        }
    }
}
