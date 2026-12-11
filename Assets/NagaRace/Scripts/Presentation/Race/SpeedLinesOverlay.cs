using UnityEngine;
using UnityEngine.UI;

namespace NagaRace.Presentation.Race
{
    /// <summary>
    /// 【2026-11-27】自キャラが加速したときの、画面のふちの集中線（中央のキャラにはかからない）。
    /// Flash で出して、少しの間ちらつきながら消える。見た目だけの演出。
    /// </summary>
    public sealed class SpeedLinesOverlay : MonoBehaviour
    {
        private const int Count = 44;
        private Image[] _lines;
        private float _remaining;
        private float _duration = 1f;
        private Color _color = Color.white;

        public static SpeedLinesOverlay Create(RectTransform parent)
        {
            var root = UiFactory.Rect("SpeedLines", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = Vector2.zero;
            root.offsetMax = Vector2.zero;
            root.SetAsFirstSibling();
            var overlay = root.gameObject.AddComponent<SpeedLinesOverlay>();
            overlay._lines = new Image[Count];
            var random = new System.Random(7);
            for (int i = 0; i < Count; i++)
            {
                var line = UiFactory.Rect("Line", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(2f + (float)random.NextDouble() * 5f, 1100f));
                float angle = i * 360f / Count + (float)random.NextDouble() * 5f;
                line.localRotation = Quaternion.Euler(0f, 0f, angle);
                float inner = 520f + (float)random.NextDouble() * 220f;
                line.anchoredPosition = (Vector2)(line.localRotation * Vector3.up) * inner;
                var image = line.gameObject.AddComponent<Image>();
                image.raycastTarget = false;
                image.color = Color.clear;
                overlay._lines[i] = image;
            }

            return overlay;
        }

        /// <summary>集中線を出す（seconds 秒で消える）。</summary>
        public void Flash(float seconds, Color color)
        {
            _duration = Mathf.Max(0.1f, seconds);
            _remaining = _duration;
            _color = color;
        }

        private void Update()
        {
            if (_lines == null) return;
            if (_remaining <= 0f)
            {
                if (_lines[0].color.a > 0f)
                {
                    foreach (var line in _lines) line.color = Color.clear;
                }

                return;
            }

            _remaining -= Time.deltaTime;
            float fade = Mathf.Clamp01(_remaining / _duration);
            for (int i = 0; i < _lines.Length; i++)
            {
                float flicker = 0.5f + 0.5f * Mathf.Sin(Time.time * 31f + i * 2.3f);
                _lines[i].color = new Color(_color.r, _color.g, _color.b, 0.38f * fade * flicker);
            }
        }
    }
}
