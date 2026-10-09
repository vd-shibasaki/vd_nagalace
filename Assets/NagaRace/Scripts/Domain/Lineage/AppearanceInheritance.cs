using NagaRace.Domain.Characters;
using NagaRace.Domain.Common;

namespace NagaRace.Domain.Lineage
{
    /// <summary>
    /// 見た目の遺伝（Q-41）。色は両親の間を取って少しゆらぐ。模様は「表に出る模様」と「隠れて伝わる模様」を持ち、
    /// 隠れていた模様が孫の代で表に出ることがある（隔世遺伝）。能力には一切効かない。
    ///
    /// 乱数は能力の抽選とは別のストリームを使う（見た目の抽選を足しても、能力の結果が変わらないように）。
    /// </summary>
    public static class AppearanceInheritance
    {
        /// <summary>同じ模様が両親から来たとき、表に出る。片方だけのとき表に出る確率。</summary>
        private const double SingleAlleleExpressChance = 0.45;
        /// <summary>親が表に出ている模様を子に渡す確率（残りは隠れている方を渡す）。</summary>
        private const double PassExpressedChance = 0.6;
        /// <summary>どちらの親にもない模様が、隠れた形で新しく生まれる確率。</summary>
        private const double NewCarriedChance = 0.03;

        private static readonly LeafPattern[] Patterns =
        {
            LeafPattern.Variegated, LeafPattern.Margin, LeafPattern.Stripe, LeafPattern.Autumn, LeafPattern.VeinGlow,
        };

        /// <summary>見た目の抽選用の乱数（個体 id から決まる。能力の乱数とは別）。</summary>
        public static IRandomProvider StreamFor(string characterId)
        {
            return RandomStreams.Create(RandomStreams.StableHash("appearance:" + characterId), RandomStreams.SharedIndex, RandomStreamId.Generation);
        }

        /// <summary>接ぎ木の子の見た目。</summary>
        /// <param name="mutationId">子の突然変異（05 §9）。斑入り・二重葉脈は模様として表に出す。</param>
        public static LeafAppearance Inherit(LeafAppearance a, LeafAppearance b, string mutationId, IRandomProvider random)
        {
            a = a ?? LeafAppearance.Default;
            b = b ?? LeafAppearance.Default;
            double w = random.Range(0.3, 0.7);
            double hue = Mix(a.HueShift, b.HueShift, w) + MathUtil.ApproxGaussian(random) * 0.012;
            double saturation = Mix(a.SaturationShift, b.SaturationShift, w) + MathUtil.ApproxGaussian(random) * 0.04;
            double brightness = Mix(a.BrightnessShift, b.BrightnessShift, w) + MathUtil.ApproxGaussian(random) * 0.03;
            double size = Mix(a.Size, b.Size, w) + MathUtil.ApproxGaussian(random) * 0.015;

            var (fromA, shownA) = PassAllele(a, random);
            var (fromB, shownB) = PassAllele(b, random);
            double expressRoll = random.NextDouble();
            double pickRoll = random.NextDouble();
            double strengthNoise = MathUtil.ApproxGaussian(random) * 0.08;
            double newRoll = random.NextDouble();
            var newPattern = Patterns[random.Range(0, Patterns.Length)];

            LeafPattern pattern = LeafPattern.None;
            LeafPattern carried = LeafPattern.None;
            double strength = 0;
            if (fromA != LeafPattern.None && fromA == fromB)
            {
                // 両親から同じ模様: はっきり出る
                pattern = fromA;
                strength = (StrengthOf(a, fromA) + StrengthOf(b, fromB)) / 2 + 0.15 + strengthNoise;
            }
            else if (fromA != LeafPattern.None && fromB != LeafPattern.None)
            {
                // 違う模様どうし: 片方が出て、もう片方は隠れて伝わる
                pattern = pickRoll < 0.5 ? fromA : fromB;
                carried = pattern == fromA ? fromB : fromA;
                strength = StrengthOf(pattern == fromA ? a : b, pattern) + strengthNoise;
            }
            else if (fromA != LeafPattern.None || fromB != LeafPattern.None)
            {
                var only = fromA != LeafPattern.None ? fromA : fromB;
                var parent = fromA != LeafPattern.None ? a : b;
                bool shown = fromA != LeafPattern.None ? shownA : shownB;
                // 片方の親だけから来た模様は、その親で表に出ていたときだけ、子でも出ることがある（隠れていた模様は隠れたまま伝わる）
                if (shown && expressRoll < SingleAlleleExpressChance)
                {
                    pattern = only;
                    strength = StrengthOf(parent, only) * 0.8 + strengthNoise;
                }
                else
                {
                    carried = only;
                }
            }

            if (carried == LeafPattern.None && pattern == LeafPattern.None && newRoll < NewCarriedChance)
            {
                carried = newPattern;
            }

            // 突然変異は模様として必ず表に出す（元の模様は隠れて残る）
            if (mutationId == "variegated" || mutationId == "double_vein")
            {
                if (pattern != LeafPattern.None) carried = pattern;
                pattern = mutationId == "variegated" ? LeafPattern.Variegated : LeafPattern.VeinGlow;
                strength = 0.9;
            }

            return new LeafAppearance(hue, saturation, brightness, pattern, strength, carried, size);
        }

        /// <summary>野生の葉っぱ・始まりの葉っぱの見た目（種族の基本から少しずれる。まれに模様あり）。</summary>
        public static LeafAppearance RollWild(IRandomProvider random)
        {
            double hue = MathUtil.ApproxGaussian(random) * 0.025;
            double saturation = MathUtil.ApproxGaussian(random) * 0.07;
            double brightness = MathUtil.ApproxGaussian(random) * 0.05;
            double size = random.Range(0.95, 1.05);
            double roll = random.NextDouble();
            var pick = Patterns[random.Range(0, Patterns.Length)];
            double strength = random.Range(0.3, 0.75);
            if (roll < 0.1) return new LeafAppearance(hue, saturation, brightness, pick, strength, LeafPattern.None, size);
            if (roll < 0.2) return new LeafAppearance(hue, saturation, brightness, LeafPattern.None, 0, pick, size);
            return new LeafAppearance(hue, saturation, brightness, LeafPattern.None, 0, LeafPattern.None, size);
        }

        /// <summary>親が子へ渡す模様と、それが親で表に出ていた模様か。</summary>
        private static (LeafPattern pattern, bool shown) PassAllele(LeafAppearance parent, IRandomProvider random)
        {
            double roll = random.NextDouble();
            // 隠れている模様は半分の確率で渡る（両親とも隠し持っていれば、およそ4分の1で表に出る）
            if (parent.Pattern == LeafPattern.None) return (roll < 0.5 ? parent.CarriedPattern : LeafPattern.None, false);
            if (parent.CarriedPattern == LeafPattern.None) return roll < PassExpressedChance ? (parent.Pattern, true) : (LeafPattern.None, false);
            return roll < PassExpressedChance ? (parent.Pattern, true) : (parent.CarriedPattern, false);
        }

        private static double StrengthOf(LeafAppearance parent, LeafPattern pattern)
        {
            // 隠れていた模様は、表に出たとき控えめな濃さから始まる
            return parent.Pattern == pattern ? parent.PatternStrength : 0.4;
        }

        private static double Mix(double a, double b, double w) => a * w + b * (1 - w);
    }
}
