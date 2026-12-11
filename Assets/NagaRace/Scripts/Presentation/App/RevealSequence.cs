using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace NagaRace.Presentation.App
{
    /// <summary>
    /// 【16 U-10】画面の部品を順番に出す演出（ふわっと出る・数字のカウントアップ）。
    /// 表示だけで、ゲームの状態は変えない。Time.timeScale に左右されないよう unscaled 時間で動く。
    /// </summary>
    public sealed class RevealSequence : MonoBehaviour
    {
        private const float FadeSeconds = 0.28f;
        private const float CountSeconds = 0.9f;

        private sealed class Step
        {
            public CanvasGroup Group;
            public RectTransform Rect;
            public float Delay;
            public float FromScale;
            public Text CountText;
            public int CountTo;
            public string CountFormat;
        }

        private readonly List<Step> _steps = new List<Step>();
        private float _time;
        private bool _playing;

        /// <summary>登録した部品をすべて消して、最初からやり直す準備をする。</summary>
        public void Clear()
        {
            _steps.Clear();
            _playing = false;
        }

        /// <summary>delay 秒後に、少し大きい所から縮みながら出す（fromScale = 1 なら大きさは変えない）。</summary>
        public void Add(Component target, float delay, float fromScale = 0.92f)
        {
            if (target == null) return;
            var go = target.gameObject;
            // Unity のオブジェクトは ?? で null 判定できない（破棄済み・未取得でも C# の null にならない）
            var group = go.GetComponent<CanvasGroup>();
            if (group == null) group = go.AddComponent<CanvasGroup>();
            _steps.Add(new Step { Group = group, Rect = go.transform as RectTransform, Delay = delay, FromScale = fromScale });
        }

        /// <summary>delay 秒後から、0 → value まで数字を数え上げる。format の {0} に数字（3桁区切り）が入る。</summary>
        public void AddCount(Text text, int value, string format, float delay)
        {
            if (text == null) return;
            _steps.Add(new Step { CountText = text, CountTo = value, CountFormat = format, Delay = delay });
        }

        public void Play()
        {
            _time = 0f;
            _playing = true;
            Apply();
        }

        /// <summary>演出を飛ばして最後の状態にする（タップで飛ばすとき）。</summary>
        public void Finish()
        {
            _time = float.MaxValue / 4f;
            Apply();
            _playing = false;
        }

        private void Update()
        {
            if (!_playing) return;
            _time += Time.unscaledDeltaTime;
            bool done = Apply();
            if (done) _playing = false;
        }

        /// <summary>今の時刻の見た目にする。すべて出きったら true。</summary>
        private bool Apply()
        {
            bool done = true;
            foreach (var s in _steps)
            {
                if (s.CountText != null)
                {
                    float t = Mathf.Clamp01((_time - s.Delay) / CountSeconds);
                    // 終わりに向かってゆっくりになる
                    float eased = 1f - (1f - t) * (1f - t) * (1f - t);
                    s.CountText.text = string.Format(s.CountFormat, Mathf.RoundToInt(s.CountTo * eased).ToString("N0"));
                    done &= t >= 1f;
                    continue;
                }

                float u = Mathf.Clamp01((_time - s.Delay) / FadeSeconds);
                s.Group.alpha = u;
                if (s.Rect != null && s.FromScale != 1f)
                {
                    // 少し行き過ぎて戻る（ぽんと置かれる感じ）
                    float back = 1f + 2.2f * Mathf.Pow(u - 1f, 3f) + 1.2f * Mathf.Pow(u - 1f, 2f);
                    float scale = Mathf.LerpUnclamped(s.FromScale, 1f, back);
                    s.Rect.localScale = new Vector3(scale, scale, 1f);
                }

                done &= u >= 1f;
            }

            return done;
        }
    }
}
