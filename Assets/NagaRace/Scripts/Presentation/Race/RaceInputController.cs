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

        public event Action FurnacePressed;

        private void Awake()
        {
            _furnace = new InputAction("FurnaceToggle", InputActionType.Button);
            _furnace.AddBinding("<Keyboard>/space");
            _furnace.AddBinding("<Gamepad>/buttonSouth");
            _furnace.performed += _ => FurnacePressed?.Invoke();

            EnsureEventSystem();
        }

        private void OnEnable()
        {
            _furnace?.Enable();
        }

        private void OnDisable()
        {
            _furnace?.Disable();
        }

        private void OnDestroy()
        {
            _furnace?.Dispose();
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
