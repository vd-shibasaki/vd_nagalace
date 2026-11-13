using UnityEngine;
using UnityEngine.UI;

namespace NagaRace.Presentation.App
{
    /// <summary>
    /// 全体が &lt;b&gt;…&lt;/b&gt; の文字を、太字のフォント（M PLUS Rounded 1c Bold）で描く Text。
    /// uGUI の &lt;b&gt; は細いフォントを機械的に太らせるため、小さな文字ほど線がつぶれてにじむ（ボタン・タグ・HUD）。
    /// 一部だけ太字の文（「&lt;b&gt;アカネ&lt;/b&gt; 若葉期」など）は従来どおり &lt;b&gt; のまま描く。
    /// </summary>
    public sealed class NagaText : Text
    {
        private const string Open = "<b>";
        private const string Close = "</b>";

        private Font _regular;

        /// <summary>太字のフォントで描いているか（text は &lt;b&gt; を外した文字になる）。</summary>
        public bool IsBold { get; private set; }

        public override string text
        {
            get => base.text;
            set
            {
                string body = value;
                bool bold = UiKit.BoldFont != null && TryStripBold(value, out body);
                if (bold != IsBold)
                {
                    if (bold)
                    {
                        if (font != UiKit.BoldFont) _regular = font;
                        font = UiKit.BoldFont;
                    }
                    else if (_regular != null)
                    {
                        font = _regular;
                    }

                    IsBold = bold;
                }

                // Bold の TTF は書体の種類が「Bold」なので、Normal で頼むと見つからず OS の別フォントで描かれる
                fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;

                base.text = body;
            }
        }

        /// <summary>ほかの NagaText の文字と太さを写す（通知の行を詰めるときなど）。</summary>
        public void CopyFrom(Text other)
        {
            text = other is NagaText naga && naga.IsBold ? Open + other.text + Close : other.text;
        }

        private static bool TryStripBold(string value, out string body)
        {
            body = value;
            if (string.IsNullOrEmpty(value) || !value.StartsWith(Open) || !value.EndsWith(Close)) return false;
            string inner = value.Substring(Open.Length, value.Length - Open.Length - Close.Length);
            // 中にもう一組の <b> がある（「<b>A</b> と <b>B</b>」）なら全体が太字とは限らない
            if (inner.Contains(Open) || inner.Contains(Close)) return false;
            body = inner;
            return true;
        }
    }
}
