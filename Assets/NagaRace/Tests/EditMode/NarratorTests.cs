using NagaRace.Application.Game;
using NagaRace.Domain.Balance;
using NagaRace.Domain.Characters;
using NUnit.Framework;

namespace NagaRace.Tests.EditMode
{
    /// <summary>
    /// 【v1.2/16 U-02】語り手のひとこと（02 §15）。内部の段階と固定で対応し、嘘をつかないこと。
    /// </summary>
    public class NarratorTests
    {
        private static BalanceConfig B => TestData.Balance;

        // 若葉10・成長20・最盛20・紅葉10・枯葉12 = 寿命72日。紅葉は 50日目から
        private static CharacterState NewCharacter()
        {
            var c = new CharacterState("c", "アカネ", "maple", CharacterStats.Uniform(50), FurnaceStats.Uniform(50), null, Personality.Normal, bornDay: 1);
            c.Growth = new GrowthProfile(GrowthType.Normal, 10, 20, 20, 10, 12);
            return c;
        }

        [Test]
        public void 寿命の段階は紅葉前は触れず_残り日数で強くなる()
        {
            var c = NewCharacter();
            Assert.AreEqual(LifespanStage.Plenty, NarratorLines.StageOf(c, 1 + 49));
            Assert.AreEqual(LifespanStage.AutumnSigns, NarratorLines.StageOf(c, 1 + 50));
            Assert.AreEqual(LifespanStage.LastSeason, NarratorLines.StageOf(c, 1 + 60)); // 残り12日
            Assert.AreEqual(LifespanStage.Soon, NarratorLines.StageOf(c, 1 + 68));       // 残り4日
            Assert.IsNull(NarratorLines.Lifespan(LifespanStage.Plenty, c.Name));
        }

        [Test]
        public void 寿命が縮むと語り手の段階も早く進む()
        {
            var c = NewCharacter();
            int day = 1 + 52;
            Assert.AreEqual(LifespanStage.AutumnSigns, NarratorLines.StageOf(c, day));
            LifespanRules.ApplyLoss(c, 12, day, B);
            Assert.AreNotEqual(LifespanStage.AutumnSigns, NarratorLines.StageOf(c, day), "縮んだのに語り手の見立てが変わらない");
        }

        [Test]
        public void 調子と疲れの言葉は段階ごとに固定で_重さも段階に合う()
        {
            Assert.AreEqual(NarratorTone.Warning, NarratorLines.Condition(Condition.Terrible, "a").Tone);
            Assert.AreEqual(NarratorTone.Notice, NarratorLines.Condition(Condition.Poor, "a").Tone);
            Assert.AreEqual(NarratorTone.Calm, NarratorLines.Condition(Condition.Excellent, "a").Tone);
            Assert.AreEqual(NarratorLines.Condition(Condition.Good, "a").Text, NarratorLines.Condition(Condition.Good, "a").Text);

            Assert.IsNull(NarratorLines.Fatigue(NarratorLines.TiredFatigue - 1, "a"));
            Assert.AreEqual(NarratorTone.Notice, NarratorLines.Fatigue(NarratorLines.TiredFatigue, "a").Tone);
            Assert.AreEqual(NarratorTone.Warning, NarratorLines.Fatigue(NarratorLines.ExhaustedFatigue, "a").Tone);
        }

        [Test]
        public void ホームでは一番気をつけることを言う()
        {
            var c = NewCharacter();
            int day = 1 + 20;
            c.SetFatigue(90);
            c.Condition = Condition.Excellent;
            StringAssert.Contains("くたくた", NarratorLines.Home(c, day, B).Text, "絶好調でも、くたくたなら疲れを先に言う");

            c.SetFatigue(0);
            c.SetDurability(5);
            Assert.AreEqual(NarratorTone.Warning, NarratorLines.Home(c, day, B).Tone, "ぼろぼろなら警告");

            c.SetDurability(100);
            Assert.AreEqual(NarratorTone.Calm, NarratorLines.Home(c, day, B).Tone);

            // 寿命が間もないことは、何よりも先に伝える
            c.SetFatigue(90);
            StringAssert.Contains("あと少し", NarratorLines.Home(c, 1 + 69, B).Text);
        }

        [Test]
        public void 段階名は使わない()
        {
            foreach (Condition cond in System.Enum.GetValues(typeof(Condition)))
            {
                string text = NarratorLines.Condition(cond, "a").Text;
                foreach (string label in new[] { "絶好調", "好調", "不調", "絶不調", "普通" })
                {
                    StringAssert.DoesNotContain(label, text, $"{cond} のひとことに段階名「{label}」が入っている");
                }
            }
        }
    }
}
