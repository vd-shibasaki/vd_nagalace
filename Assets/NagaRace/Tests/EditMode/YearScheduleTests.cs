using System.IO;
using System.Linq;
using NagaRace.Domain.Characters;
using NagaRace.Domain.Tournament;
using NagaRace.Domain.Training;
using NagaRace.Infrastructure.Data;
using NUnit.Framework;

namespace NagaRace.Tests.EditMode
{
    /// <summary>【Q-35】年間日程（02 §2.1）と若葉三冠の条件。</summary>
    public class YearScheduleTests
    {
        private static TournamentCatalog Catalog =>
            JsonTournamentParser.Parse(File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath, "NagaRace/Data/Tournaments/tournaments.json")));

        [Test]
        public void 一年12週の毎週に新葉戦と地方戦が開かれ大一番は決まった週に一度()
        {
            var catalog = Catalog;
            var calendar = TestData.Balance.Calendar;
            Assert.AreEqual(12, catalog.Weekly.Count, "1年は12週");
            for (int week = 0; week < 12; week++)
            {
                int day = week * calendar.DaysPerWeek + catalog.RaceDayOfWeek;
                var offerings = TournamentSchedule.Offerings(new GameDate(day, calendar), calendar.DaysPerWeek, catalog);
                Assert.IsTrue(offerings.Any(t => t.Grade == Grades.Debut), $"{week + 1}週目に新葉戦がない");
                Assert.IsTrue(offerings.Any(t => t.Grade == Grades.Local), $"{week + 1}週目に地方戦がない");
            }

            // 大一番（G1・最高峰）は年に1回
            foreach (var t in catalog.Tournaments.Where(t => t.Grade >= Grades.G1))
            {
                Assert.AreEqual(1, catalog.Weekly.Count(w => w.Contains(t.Id)), $"{t.Name} は年に1回");
            }

            // MOST HIGHER RIVER は冬1（10週目）
            Assert.IsTrue(catalog.Weekly[9].Contains("most_higher_river"));
        }

        [Test]
        public void 若葉三冠は決まった成長期だけで一生に一度()
        {
            var catalog = Catalog;
            var derby = catalog.Get("wakaba_derby");
            var momiji = catalog.Get("momiji_cup");
            Assert.IsTrue(derby.OncePerLife);
            var g = TestData.Balance.Grades;
            var leaf = new CharacterState("leaf", "leaf", "maple", CharacterStats.Uniform(60), FurnaceStats.Uniform(50), null, Personality.Normal);
            leaf.Growth = new GrowthProfile(GrowthType.Normal, 10, 20, 20, 10);
            leaf.AddEarnedPrize(g.G1MinPrize);

            // 生まれた日（若葉期）: ダービーは出られる、紅葉の杯（成長期だけ）は出られない
            Assert.IsTrue(TournamentSchedule.IsEligible(derby, leaf, g, out _, day: 1));
            Assert.IsFalse(TournamentSchedule.IsEligible(momiji, leaf, g, out string reason, day: 1));
            StringAssert.Contains("成長期", reason);
            // 成長期（11日目〜）: 紅葉の杯に出られる
            Assert.IsTrue(TournamentSchedule.IsEligible(momiji, leaf, g, out _, day: 15));
            // 最盛期（31日目〜）: ダービーには出られない
            Assert.IsFalse(TournamentSchedule.IsEligible(derby, leaf, g, out _, day: 35));

            // 一度出たら二度と挑めない
            leaf.RecordEntry(derby.Id);
            Assert.IsFalse(TournamentSchedule.IsEligible(derby, leaf, g, out reason, day: 1));
            StringAssert.Contains("一生に一度", reason);
        }
    }
}
