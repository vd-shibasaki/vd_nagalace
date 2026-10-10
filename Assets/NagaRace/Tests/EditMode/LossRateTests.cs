using System.Diagnostics;
using System.Linq;
using NUnit.Framework;

namespace NagaRace.Tests.EditMode
{
    /// <summary>【Q-30】遊び方とロストの割合（10 C-05）。</summary>
    public class LossRateTests
    {
        /// <summary>方針ごとに 1世代を Seed 1〜seeds で回し、ロストした割合を返す。</summary>
        private static (double rate, string summary) Measure(PlayPolicy policy, int seeds)
        {
            var bot = new GenerationBot();
            var outcomes = Enumerable.Range(1, seeds).Select(s => bot.Run((ulong)s * 7919UL, policy)).ToList();
            double rate = outcomes.Count(o => o.Lost) / (double)seeds;
            string summary = $"{policy}: ロスト {rate:P1}（レース中 {outcomes.Count(o => o.LostInRace)}）/ 平均 {outcomes.Average(o => o.Races):0.0}戦 {outcomes.Average(o => o.Wins):0.0}勝 / 獲得賞金 {outcomes.Average(o => o.EarnedPrize):N0} / {outcomes.Average(o => o.Days):0}日"
                + $" / 危険なレース {outcomes.Average(o => o.RiskyRaces):0.0} 事故 {outcomes.Average(o => o.Accidents):0.00} 重大破損 {outcomes.Average(o => o.CriticalFailures):0.00} Blow {outcomes.Average(o => o.Blows):0.00} リタイア {outcomes.Average(o => o.Retires):0.00}";
            return (rate, summary);
        }

        // 500シード×3方針で約20分かかる。普段の全件実行では -testCategory "!Long" で外し、調整したときに回す
        [Test]
        [Category("Long")]
        [Timeout(3600000)]
        public void C05_遊び方でロストする割合が目標に入る()
        {
            var watch = Stopwatch.StartNew();
            // 調整中は環境変数 NAGARACE_LOSS_SEEDS で数を減らして回す（既定は 10 C-05 の 500）
            int seeds = int.TryParse(System.Environment.GetEnvironmentVariable("NAGARACE_LOSS_SEEDS"), out int n) ? n : 500;
            var cautious = Measure(PlayPolicy.Cautious, seeds);
            var normal = Measure(PlayPolicy.Normal, seeds);
            var aggressive = Measure(PlayPolicy.Aggressive, seeds);
            TestContext.WriteLine($"{cautious.summary}\n{normal.summary}\n{aggressive.summary}\n{watch.Elapsed.TotalSeconds:0}秒");

            Assert.AreEqual(0.0, cautious.rate, "慎重: ほぼ 0%（ハードガードで保証）");
            Assert.That(normal.rate, Is.InRange(0.05, 0.15), "ふつう: 5〜15%");
            Assert.That(aggressive.rate, Is.InRange(0.25, 0.40), "攻める: 25〜40%");
        }
    }
}
