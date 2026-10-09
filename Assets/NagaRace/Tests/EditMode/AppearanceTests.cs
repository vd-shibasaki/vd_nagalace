using System.Collections.Generic;
using System.Linq;
using NagaRace.Domain.Characters;
using NagaRace.Domain.Common;
using NagaRace.Domain.Lineage;
using NagaRace.Domain.Race;
using NUnit.Framework;

namespace NagaRace.Tests.EditMode
{
    /// <summary>【Q-41】見た目の遺伝（10 I-01〜I-05）。見た目は能力に効かず、色は両親の間・模様は隔世遺伝する。</summary>
    public class AppearanceTests
    {
        private static LeafAppearance Look(double hue, LeafPattern pattern = LeafPattern.None, LeafPattern carried = LeafPattern.None, double strength = 0.6)
        {
            return new LeafAppearance(hue, 0, 0, pattern, strength, carried, 1.0);
        }

        private static List<LeafAppearance> Children(LeafAppearance a, LeafAppearance b, int count, string mutationId = null)
        {
            return Enumerable.Range(0, count)
                .Select(i => AppearanceInheritance.Inherit(a, b, mutationId, AppearanceInheritance.StreamFor($"child-{i}")))
                .ToList();
        }

        [Test]
        public void I01_色は両親の間に収まりやすい()
        {
            var children = Children(Look(-0.06), Look(0.06), 400);
            double inside = children.Count(c => c.HueShift > -0.07 && c.HueShift < 0.07) / (double)children.Count;
            double mean = children.Average(c => c.HueShift);
            Assert.That(inside, Is.GreaterThan(0.9), $"両親の間に収まる割合 {inside:P0}");
            Assert.That(mean, Is.EqualTo(0).Within(0.01), $"平均 {mean:0.###}");
        }

        [Test]
        public void I02_両親が同じ模様なら子にも出やすい()
        {
            var children = Children(Look(0, LeafPattern.Autumn), Look(0, LeafPattern.Autumn), 400);
            double shown = children.Count(c => c.Pattern == LeafPattern.Autumn) / (double)children.Count;
            var none = Children(Look(0), Look(0), 400);
            double noneShown = none.Count(c => c.Pattern != LeafPattern.None) / (double)none.Count;
            TestContext.WriteLine($"同じ模様の両親: {shown:P0} / 模様なしの両親: {noneShown:P0}");
            Assert.That(shown, Is.GreaterThan(0.3));
            Assert.That(noneShown, Is.EqualTo(0), "模様なしの両親から、突然変異なしで模様が表に出ることはない");
        }

        [Test]
        public void I03_隠れた模様は孫の代で表に出ることがある()
        {
            // 親はどちらも模様が表に出ていないが、斑入りを隠し持っている
            var children = Children(Look(0, carried: LeafPattern.Variegated), Look(0, carried: LeafPattern.Variegated), 400);
            double shown = children.Count(c => c.Pattern == LeafPattern.Variegated) / (double)children.Count;
            TestContext.WriteLine($"隠れた斑入りが表に出た割合: {shown:P0}");
            // 必ずではなく「ときどき」出る（おばあちゃんの斑が出た、という驚きにする）
            Assert.That(shown, Is.InRange(0.15, 0.45));
        }

        [Test]
        public void I04_斑入り二重葉脈の突然変異は模様として必ず出る()
        {
            Assert.That(Children(Look(0), Look(0), 20, "variegated").All(c => c.Pattern == LeafPattern.Variegated));
            Assert.That(Children(Look(0, LeafPattern.Margin), Look(0), 20, "double_vein").All(c => c.Pattern == LeafPattern.VeinGlow));
        }

        [Test]
        public void I05_同じ個体idなら同じ見た目で能力の抽選は変わらない()
        {
            var a = AppearanceInheritance.Inherit(Look(0.03, LeafPattern.Stripe), Look(-0.02), null, AppearanceInheritance.StreamFor("same"));
            var b = AppearanceInheritance.Inherit(Look(0.03, LeafPattern.Stripe), Look(-0.02), null, AppearanceInheritance.StreamFor("same"));
            Assert.That(a, Is.EqualTo(b));

            // NPC の見た目は別の乱数系列で引くので、能力は見た目を足す前と同じ（04 §1.2）
            var npcs = NpcFactory.Generate(new NpcSpec(TestData.Species), 12345, 7);
            var again = NpcFactory.Generate(new NpcSpec(TestData.Species), 12345, 7);
            for (int i = 0; i < npcs.Count; i++)
            {
                Assert.That(npcs[i].Stats.FlowSpeed, Is.EqualTo(again[i].Stats.FlowSpeed));
                Assert.That(npcs[i].Appearance, Is.EqualTo(again[i].Appearance));
            }
        }

        [Test]
        public void I06_見た目は範囲内に収まる()
        {
            var random = new Pcg32Random(99);
            for (int i = 0; i < 300; i++)
            {
                var wild = AppearanceInheritance.RollWild(random);
                Assert.That(wild.HueShift, Is.InRange(-LeafAppearance.MaxHueShift, LeafAppearance.MaxHueShift));
                Assert.That(wild.Size, Is.InRange(LeafAppearance.MinSize, LeafAppearance.MaxSize));
                Assert.That(wild.Pattern == LeafPattern.None ? wild.PatternStrength : 1, Is.EqualTo(wild.Pattern == LeafPattern.None ? 0 : 1));
            }
        }
    }
}
