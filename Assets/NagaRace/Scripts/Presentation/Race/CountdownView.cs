using NagaRace.Presentation.App;
using UnityEngine;
using UnityEngine.UI;

namespace NagaRace.Presentation.Race
{
    /// <summary>
    /// スタートのカウントダウン（3・2・1・GO!）。画面の真ん中に大きな数字を弾ませて出す。
    /// 3つの信号の丸が順に灯り、GO で全部が緑になる。
    /// </summary>
    public sealed class CountdownView
    {
        private static readonly Color Off = new Color(0.12f, 0.16f, 0.2f, 0.85f);
        private static readonly Color Red = new Color(1f, 0.3f, 0.22f);
        private static readonly Color GoGreen = new Color(0.35f, 1f, 0.45f);

        private readonly GameObject _root;
        private readonly Text _number;
        private readonly Image[] _lamps = new Image[3];
        private float _age = -1f;

        public CountdownView(RectTransform parent, Font font)
        {
            var center = new Vector2(0.5f, 0.5f);
            _root = UiFactory.Rect("Countdown", parent, center, center, new Vector2(0f, 90f), new Vector2(700f, 420f)).gameObject;
            var root = (RectTransform)_root.transform;

            // 信号の板
            var board = UiFactory.Panel("Board", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(330f, 110f), new Color(0.05f, 0.08f, 0.1f, 0.8f));
            UiFactory.AddGlassRim(board);
            for (int i = 0; i < 3; i++)
            {
                var lamp = UiFactory.Rect($"Lamp{i}", board.transform, center, center, new Vector2((i - 1) * 104f, 0f), new Vector2(80f, 80f)).gameObject.AddComponent<Image>();
                lamp.sprite = UiSprites.Circle;
                lamp.color = Off;
                lamp.raycastTarget = false;
                _lamps[i] = lamp;
            }

            _number = UiFactory.Label("Number", root, font, 230, TextAnchor.MiddleCenter, center, center, new Vector2(0f, -60f), new Vector2(700f, 300f), Color.white);
            foreach (var effect in _number.GetComponents<Shadow>()) Object.DestroyImmediate(effect);
            var outline = _number.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.1f, 0.2f, 0.4f);
            outline.effectDistance = new Vector2(6f, -6f);
            var outline2 = _number.gameObject.AddComponent<Outline>();
            outline2.effectColor = new Color(0.1f, 0.2f, 0.4f);
            outline2.effectDistance = new Vector2(-5f, 5f);
            _number.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(6f, -12f);
            _root.SetActive(false);
        }

        public bool IsVisible => _root.activeSelf;

        /// <summary>今出ている文字（テスト用）。</summary>
        public string Label => _number.text;

        /// <summary>count: 3, 2, 1 は数字、0 は GO!</summary>
        public void Show(int count)
        {
            _root.SetActive(true);
            _age = 0f;
            if (count > 0)
            {
                _number.text = $"<b>{count}</b>";
                _number.color = new Color(1f, 0.95f, 0.7f);
                for (int i = 0; i < 3; i++) _lamps[i].color = i < 4 - count ? Red : Off;
            }
            else
            {
                _number.text = "<b>GO!</b>";
                _number.color = new Color(1f, 0.85f, 0.2f);
                for (int i = 0; i < 3; i++) _lamps[i].color = GoGreen;
            }
        }

        public void Hide()
        {
            _root.SetActive(false);
            _age = -1f;
        }

        /// <summary>弾む動き（実時間）。</summary>
        public void Tick(float dt)
        {
            if (_age < 0f) return;
            _age += dt;
            float t = Mathf.Clamp01(_age / 0.35f);
            // 大きく出て、少し戻って落ち着く
            float scale = Mathf.Lerp(1.8f, 1f, 1f - (1f - t) * (1f - t) * (1f - t)) + Mathf.Sin(t * Mathf.PI) * 0.12f;
            _number.rectTransform.localScale = Vector3.one * scale;
            var c = _number.color;
            c.a = Mathf.Clamp01(1.25f - _age * 0.9f);
            _number.color = c;
        }
    }
}
