using System.Collections.Generic;
using NagaRace.Domain.Characters;

namespace NagaRace.Presentation.Characters
{
    /// <summary>
    /// 見た目の遺伝（Q-41）を言葉にする。数値は出さず、葉っぱの見た目の言葉と語り手のひとことで伝える（Q-20 の見せ方）。
    /// 隠れた模様（carriedPattern）は名前を出さない。
    /// </summary>
    public static class AppearanceText
    {
        public static string PatternName(LeafPattern pattern)
        {
            switch (pattern)
            {
                case LeafPattern.Variegated: return "斑入り";
                case LeafPattern.Margin: return "覆輪";
                case LeafPattern.Stripe: return "縞";
                case LeafPattern.Autumn: return "紅葉";
                case LeafPattern.VeinGlow: return "葉脈の光";
                default: return "なし";
            }
        }

        /// <summary>見た目の短い説明（例: 「紅葉の模様・鮮やか・大きめ」）。特徴がなければ「ふつうの見た目」。</summary>
        public static string Describe(LeafAppearance a, string mutationId = null)
        {
            a = a ?? LeafAppearance.Default;
            var words = new List<string>();
            if (mutationId == "golden") words.Add("黄金の葉");
            else if (mutationId == "black_leaf") words.Add("黒い葉");
            if (a.Pattern != LeafPattern.None) words.Add($"{PatternName(a.Pattern)}の模様{(a.PatternStrength >= 0.75 ? "（くっきり）" : a.PatternStrength < 0.4 ? "（うっすら）" : string.Empty)}");
            if (a.SaturationShift > 0.1) words.Add("鮮やか");
            else if (a.SaturationShift < -0.1) words.Add("淡い色");
            if (a.BrightnessShift > 0.08) words.Add("明るい色");
            else if (a.BrightnessShift < -0.08) words.Add("深い色");
            if (System.Math.Abs(a.HueShift) > 0.03) words.Add("めずらしい色合い");
            if (a.Size > 1.05) words.Add("大きめ");
            else if (a.Size < 0.95) words.Add("小さめ");
            return words.Count > 0 ? string.Join("・", words) : "ふつうの見た目";
        }

        /// <summary>
        /// 接ぎ木の前の語り手のひとこと（どんな模様が出そうか）。確率は出さない。隠れた模様は名前を伏せてにおわせるだけ。
        /// </summary>
        public static string GraftHint(LeafAppearance a, LeafAppearance b)
        {
            a = a ?? LeafAppearance.Default;
            b = b ?? LeafAppearance.Default;
            if (a.Pattern != LeafPattern.None && a.Pattern == b.Pattern)
            {
                return $"「どっちも{PatternName(a.Pattern)}だね。子にもはっきり出そうだ」";
            }

            if (a.Pattern != LeafPattern.None && b.Pattern != LeafPattern.None)
            {
                return $"「{PatternName(a.Pattern)}と{PatternName(b.Pattern)}……どっちが出るかな」";
            }

            var shown = a.Pattern != LeafPattern.None ? a.Pattern : b.Pattern;
            if (shown != LeafPattern.None) return $"「{PatternName(shown)}が受け継がれるかもしれないね」";
            if (a.CarriedPattern != LeafPattern.None && a.CarriedPattern == b.CarriedPattern)
            {
                return "「この2本、何か同じものを隠し持っている気がする……」";
            }

            return "「どんな色の子になるかな」";
        }
    }
}
