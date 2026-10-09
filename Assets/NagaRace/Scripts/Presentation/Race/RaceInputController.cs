using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;

namespace NagaRace.Presentation.Race
{
    /// <summary>
    /// レース中の入力（07 §12 Race Action Map）。スマホのタッチ（画面上のボタン）とキーボード・ゲームパッドを同じ操作へ束ねる。
    /// 直接ステアリングは扱わない（CLAUDE.md §1）。
    /// TODO(M8): InputActionAsset（Assets/NagaRace/Settings/InputSystem_Actions）へ移し、キー設定を可能にする。
    /// </summary>
    public sealed class RaceInputController : MonoBehaviour
    {
        private InputAction _furnace;
        private InputAction _pullOut;

        public event Action FurnacePressed;

        /// <summary>【Q-31】引き上げのキーを押している（長押しの秒数は RacePresenter が数える）。</summary>
        public bool IsPullOutHeld => _pullOut != null && _pullOut.IsPressed();

        private void Awake()
        {
            _furnace = new InputAction("FurnaceToggle", InputActionType.Button);
            _furnace.AddBinding("<Keyboard>/space");
            _furnace.AddBinding("<Gamepad>/buttonSouth");
            _furnace.performed += _ => FurnacePressed?.Invoke();
            _pullOut = new InputAction("PullOut", InputActionType.Button);
            _pullOut.AddBinding("<Keyboard>/r");
            _pullOut.AddBinding("<Gamepad>/buttonNorth");

            EnsureEventSystem();
        }

        private void OnEnable()
        {
            _furnace?.Enable();
            _pullOut?.Enable();
        }

        private void OnDisable()
        {
            _furnace?.Disable();
            _pullOut?.Disable();
        }

        private void OnDestroy()
        {
            _furnace?.Dispose();
            _pullOut?.Dispose();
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
