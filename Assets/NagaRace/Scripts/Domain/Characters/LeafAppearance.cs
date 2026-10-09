using System;
using NagaRace.Domain.Common;

namespace NagaRace.Domain.Characters
{
    /// <summary>葉の模様（Q-41）。見た目だけで、能力には効かない。</summary>
    public enum LeafPattern
    {
        None = 0,
        /// <summary>斑入り（白っぽいまだら）。</summary>
        Variegated = 1,
        /// <summary>覆輪（ふちだけ色が違う）。</summary>
        Margin = 2,
        /// <summary>縞（葉脈に沿った筋）。</summary>
        Stripe = 3,
        /// <summary>紅葉（ふちへ向かって赤く染まる）。</summary>
        Autumn = 4,
        /// <summary>葉脈の光（葉脈が明るく光る）。</summary>
        VeinGlow = 5,
    }

    /// <summary>
    /// 個体の見た目の遺伝情報（Q-41）。種族の基本の色・形に対する「ずれ」として持つ。
    /// 能力・レースには影響しない（強さを見た目で買わせない。愛着と系譜の楽しみのためのもの）。
    /// 色の数値は Presentation が種族の色に足して描く。
    /// </summary>
    public sealed class LeafAppearance : IEquatable<LeafAppearance>
    {
        public const double MaxHueShift = 0.08;
        public const double MaxSaturationShift = 0.25;
        public const double MaxBrightnessShift = 0.2;
        public const double MinSize = 0.9;
        public const double MaxSize = 1.1;

        public static readonly LeafAppearance Default = new LeafAppearance(0, 0, 0, LeafPattern.None, 0, LeafPattern.None, 1);

        public LeafAppearance(double hueShift, double saturationShift, double brightnessShift, LeafPattern pattern, double patternStrength, LeafPattern carriedPattern, double size)
        {
            HueShift = MathUtil.Clamp(hueShift, -MaxHueShift, MaxHueShift);
            SaturationShift = MathUtil.Clamp(saturationShift, -MaxSaturationShift, MaxSaturationShift);
            BrightnessShift = MathUtil.Clamp(brightnessShift, -MaxBrightnessShift, MaxBrightnessShift);
            Pattern = pattern;
            PatternStrength = pattern == LeafPattern.None ? 0 : MathUtil.Clamp(patternStrength, 0.2, 1);
            CarriedPattern = carriedPattern;
            Size = MathUtil.Clamp(size, MinSize, MaxSize);
        }

        /// <summary>色相のずれ（-0.08〜0.08。1 で色相環一周）。</summary>
        public double HueShift { get; }
        /// <summary>鮮やかさのずれ（-0.25〜0.25）。</summary>
        public double SaturationShift { get; }
        /// <summary>明るさのずれ（-0.2〜0.2）。</summary>
        public double BrightnessShift { get; }
        /// <summary>表に出ている模様。</summary>
        public LeafPattern Pattern { get; }
        /// <summary>模様の濃さ（0.2〜1。模様なしは 0）。</summary>
        public double PatternStrength { get; }
        /// <summary>表には出ていないが子へ伝わりうる模様（隔世遺伝。画面には出さない）。</summary>
        public LeafPattern CarriedPattern { get; }
        /// <summary>大きさ（0.9〜1.1）。</summary>
        public double Size { get; }

        public bool Equals(LeafAppearance other)
        {
            return other != null
                && HueShift.Equals(other.HueShift)
                && SaturationShift.Equals(other.SaturationShift)
                && BrightnessShift.Equals(other.BrightnessShift)
                && Pattern == other.Pattern
                && PatternStrength.Equals(other.PatternStrength)
                && CarriedPattern == other.CarriedPattern
                && Size.Equals(other.Size);
        }

        public override bool Equals(object obj) => obj is LeafAppearance other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = HueShift.GetHashCode();
                hash = hash * 31 + SaturationShift.GetHashCode();
                hash = hash * 31 + BrightnessShift.GetHashCode();
                hash = hash * 31 + (int)Pattern;
                hash = hash * 31 + PatternStrength.GetHashCode();
                hash = hash * 31 + (int)CarriedPattern;
                hash = hash * 31 + Size.GetHashCode();
                return hash;
            }
        }
    }
}
