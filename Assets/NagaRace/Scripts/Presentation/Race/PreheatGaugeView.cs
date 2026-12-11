using NagaRace.Presentation.App;
using UnityEngine;
using UnityEngine.UI;

namespace NagaRace.Presentation.Race
{
    /// <summary>
    /// 【Q-15】スタート前の予熱ゲージ（03 §7「予熱と勝負所」, 04 §8.6）。
    /// ゲージが上がっていき、炉ボタンを1回押して止める。その子の安全ラインに印を出し、
    /// ラインを超えたら「熱いまま」の演出（赤く脈打つ）と語り手のひとことを出す。
    /// 表示だけを受け持ち、止めた位置の判定は Domain（FurnaceRules.Preheat）が行う。
    /// </summary>
    public sealed class PreheatGaugeView
    {
        private const float Width = 760f;
        private const float Height = 46f;
        private static readonly Color Glass = new Color(0.04f, 0.1f, 0.13f, 0.82f);
        private static readonly Color CoolColor = new Color(1f, 0.62f, 0.18f);
        private static readonly Color NearColor = new Color(1f, 0.85f, 0.3f);
        private static readonly Color HotColor = new Color(0.95f, 0.16f, 0.1f);

        private readonly RectTransform _root;
        private readonly Image _fill;
        private readonly RectTransform _line;
        private readonly Text _title;
        private readonly Text _message;
        private float _safeLine;

        public PreheatGaugeView(Transform safeRoot, Font font)
        {
            var bottom = new Vector2(0.5f, 0f);
            var center = new Vector2(0.5f, 0.5f);
            _root = UiFactory.Rect("Preheat", safeRoot, bottom, bottom, new Vector2(0f, 182f), new Vector2(Width + 40f, 210f));

            UiFactory.Panel("Back", _root, center, center, Vector2.zero, new Vector2(Width + 40f, 210f), Glass);
            _title = UiFactory.Label("Title", _root, font, 34, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(Width, 48f), Color.white);

            var track = UiFactory.Panel("Track", _root, center, center, new Vector2(0f, 8f), new Vector2(Width, Height), new Color(1f, 1f, 1f, 0.16f));
            _fill = UiFactory.Rect("Fill", track.transform, center, center, Vector2.zero, new Vector2(Width, Height)).gameObject.AddComponent<Image>();
            _fill.sprite = UiSprites.RoundedSmall;
            _fill.type = Image.Type.Filled;
            _fill.fillMethod = Image.FillMethod.Horizontal;
            _fill.raycastTarget = false;
            _fill.color = CoolColor;

            // 安全ラインの印（数値は出さない。ここを超えると熱いまま）
            _line = UiFactory.Rect("SafeLine", track.transform, new Vector2(0f, 0.5f), center, Vector2.zero, new Vector2(6f, Height + 26f));
            var lineImage = _line.gameObject.AddComponent<Image>();
            lineImage.color = Color.white;
            lineImage.raycastTarget = false;
            var mark = UiFactory.Label("Mark", _line, font, 20, TextAnchor.UpperCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, -2f), new Vector2(160f, 26f), Color.white);
            mark.text = "<b>ここまで</b>";

            _message = UiFactory.Label("Message", _root, font, 28, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(Width, 44f), Color.white);
            Hide();
        }

        public bool IsVisible => _root.gameObject.activeSelf;

        public void Show(float safeLine, string playerName)
        {
            _safeLine = Mathf.Clamp01(safeLine);
            _line.anchoredPosition = new Vector2(Width * _safeLine, 0f);
            _title.text = $"<b>予熱</b>　<size=26>{playerName} の葉脈を温める… 炉ボタンで止める</size>";
            _message.text = "<color=#cfe6ee>「白い印の手前で止めると、炉の光がいちばん多くなる」</color>";
            _root.gameObject.SetActive(true);
            SetLevel(0f);
        }

        /// <summary>上がっている途中のゲージ（0〜1）。</summary>
        public void SetLevel(float level)
        {
            level = Mathf.Clamp01(level);
            _fill.fillAmount = level;
            if (level > _safeLine)
            {
                // ラインを超えたら赤く脈打つ
                float beat = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 8f);
                _fill.color = Color.Lerp(HotColor, new Color(1f, 0.45f, 0.3f), beat);
            }
            else
            {
                float near = Mathf.InverseLerp(_safeLine - 0.12f, _safeLine, level);
                _fill.color = Color.Lerp(CoolColor, NearColor, near);
            }
        }

        /// <summary>止めた結果を出す（hot = 安全ラインを超えた / pressed = 押して止めた）。</summary>
        public void ShowResult(float level, bool pressed)
        {
            SetLevel(level);
            if (!pressed)
            {
                _message.text = "<color=#cfe6ee>「止めなかったね。炉は少しぬるいまま走ろう」</color>";
            }
            else if (level > _safeLine)
            {
                // 【Q-15/Q-36】熱いままスタート。故障しやすいが、予熱オーバーだけでは寿命は縮まない
                _message.text = "<color=#ff8a70><b>熱いまま！</b>「光は多いけど、炉が壊れやすい。気をつけて」</color>";
            }
            else if (level >= _safeLine - 0.04f)
            {
                _message.text = "<color=#ffe08a><b>ぴったり！</b>「いい温まり方だ」</color>";
            }
            else
            {
                _message.text = "<color=#cfe6ee>「少し早かったかな。光はちょっと少なめ」</color>";
            }
        }

        public void Hide()
        {
            _root.gameObject.SetActive(false);
        }
    }
}
