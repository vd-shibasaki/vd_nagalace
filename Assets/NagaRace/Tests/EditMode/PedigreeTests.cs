using System.IO;
using System.Linq;
using NagaRace.Application.Game;
using NagaRace.Application.Lineage;
using NagaRace.Application.Save;
using NagaRace.Domain.Characters;
using NagaRace.Domain.Lineage;
using NagaRace.Domain.Race;
using NagaRace.Domain.Training;
using NagaRace.Infrastructure.Config;
using NagaRace.Infrastructure.Data;
using NagaRace.Infrastructure.Save;
using NUnit.Framework;

namespace NagaRace.Tests.EditMode
{
    /// <summary>【Q-18〜Q-24】系譜・配合理論・名木・伸びしろ（10 F）。</summary>
    public class PedigreeTests
    {
        private static string Root => Path.Combine(UnityEngine.Application.dataPath, "NagaRace");
        private static string PedigreeJson => File.ReadAllText(Path.Combine(Root, "Data/Lineage/pedigree.json"));
        private static PedigreeCatalog Catalog => JsonPedigreeParser.Parse(PedigreeJson);

        private static ParentTree Famous(string id) => Catalog.ToParentTree(Catalog.Famous(id), 1);

        [Test]
        public void 系譜の定義が読めて参照がすべてつながっている()
        {
            var c = Catalog;
            Assert.AreEqual(8, c.Lineages.Count, "葉統8種類");
            Assert.AreEqual(12, c.FamousTrees.Count, "名木12本");
            Assert.AreEqual(7, c.Ancestors.Count(a => a.Daiso), "大祖7");
            Assert.AreEqual(7, c.HiddenPairs.Count, "隠し配合7組");
        }

        [Test]
        public void 名木の系譜は父をA側母をB側に4代前まで持つ()
        {
            var p = Catalog.PedigreeOf("famous-kaedenoumigami");
            Assert.AreEqual("node-kaedenoou", p.SideA[0].Id, "父");
            Assert.AreEqual("daiso-kawanoyamashi", p.SideA[1].Id, "父の父");
            Assert.AreEqual("node-akagari", p.SideA[2].Id, "父の母");
            Assert.AreEqual("daiso-aranaminoha", p.SideA[5].Id, "父の母の父（曾祖父）");
            Assert.AreEqual("node-umibenohana", p.SideB[0].Id, "母");
            Assert.AreEqual("daiso-muhainokoke", p.SideB[1].Id, "母の父");
        }

        [Test]
        public void 子の系譜は親を一世代ずつ下にずらす()
        {
            var a = Famous("famous-kaedenoumigami");
            var b = Famous("famous-shimanohasuou");
            var child = Pedigree.ForChild(BreedingTheories.SelfEntry(a), a.Pedigree, BreedingTheories.SelfEntry(b), b.Pedigree);
            Assert.AreEqual("famous-kaedenoumigami", child.SideA[0].Id);
            Assert.AreEqual("node-kaedenoou", child.SideA[1].Id, "祖父");
            Assert.AreEqual("node-umibenohana", child.SideA[2].Id, "祖母");
            Assert.AreEqual("daiso-kawanoyamashi", child.SideA[3].Id, "曾祖父");
            Assert.AreEqual("famous-shimanohasuou", child.SideB[0].Id);
        }

        [Test]
        public void 共鳴_流れの合流_隠し配合が判定される()
        {
            var c = Catalog;
            // カエデノウミガミ（紅炎）× シマノハスオウ（水鏡）: カワノヤマシが両側にいる。紅炎の合流先は水鏡
            var report = BreedingTheories.Evaluate(Famous("famous-kaedenoumigami"), Famous("famous-shimanohasuou"), c);
            Assert.IsTrue(report.Resonances.Any(e => e.Id == "daiso-kawanoyamashi"), "カワノヤマシの共鳴");
            Assert.IsTrue(report.Confluence, "紅炎 → 水鏡の合流");
            Assert.IsFalse(report.OverResonance);

            // カエデノウミガミ × ハナビラハヤテ: 隠し配合「紅葉狩り」
            var pair = BreedingTheories.Evaluate(Famous("famous-kaedenoumigami"), Famous("famous-hanabirahayate"), c);
            Assert.IsTrue(pair.HiddenPairs.Any(p => p.Id == "pair-momijigari"));
            Assert.IsTrue(pair.Famed.Count >= 2, "名葉の記憶");
        }

        [Test]
        public void 両親が同じ親を持つと濃すぎる共鳴になり隠し配合は無効()
        {
            // ハッパナキとフカキナガレはどちらも父がスイレンワンデー（2×2）
            var report = BreedingTheories.Evaluate(Famous("famous-happanaki"), Famous("famous-fukakinagare"), Catalog);
            Assert.IsTrue(report.OverResonance);
            StringAssert.Contains("同じ親", report.OverReason);
            Assert.IsEmpty(report.HiddenPairs);
        }

        [Test]
        public void 誕生時に理論の効果と伸びしろが入り能力は伸びしろを超えない()
        {
            var a = Famous("famous-kaedenoumigami");
            var b = Famous("famous-shimanohasuou");
            var candidates = GraftingResolver.CreateCandidates(a, b, TestData.Species, TestData.Lineage, TestData.Balance, 42, 10, "c", Catalog);
            foreach (var child in candidates.Select(x => x.Character))
            {
                Assert.IsNotNull(child.Potential);
                Assert.AreEqual("famous-kaedenoumigami", child.Pedigree.SideA[0].Id);
                Assert.IsTrue(child.Theories.Contains(BreedingTheory.ResemblesA) ^ child.Theories.Contains(BreedingTheory.ResemblesB));
                Assert.AreEqual(child.Theories.Contains(BreedingTheory.ResemblesA) ? a.LineageId : b.LineageId, child.LineageId, "葉統は似た側から継ぐ");
                Assert.IsTrue(child.Theories.Contains(BreedingTheory.Confluence));
                foreach (StatType t in System.Enum.GetValues(typeof(StatType)))
                {
                    Assert.GreaterOrEqual(child.Potential[t], child.Stats[t], $"{t}: 伸びしろは今の能力以上");
                }
            }

            // 同じ入力なら同じ子
            var again = GraftingResolver.CreateCandidates(a, b, TestData.Species, TestData.Lineage, TestData.Balance, 42, 10, "c", Catalog);
            Assert.AreEqual(candidates[0].Character.Potential[StatType.FlowSpeed], again[0].Character.Potential[StatType.FlowSpeed]);
        }

        [Test]
        public void 伸びしろに届いた能力は育成で伸びない()
        {
            var c = new CharacterState("leaf", "leaf", "maple", CharacterStats.Uniform(50), FurnaceStats.Uniform(50), null, Personality.Normal)
            {
                Potential = CharacterStats.Uniform(50),
            };
            var session = new GameSession(1);
            for (int i = 0; i < 6; i++)
            {
                TrainingResolver.Apply(c, TestData.Trainings.Get("stream"), Weather.Sunny, GrowthPhase.Growing, TestData.Trainings, TestData.Balance, session.RandomFor("t" + i, "leaf"));
                c.SetFatigue(0);
            }

            Assert.AreEqual(CharacterStats.Uniform(50)[StatType.FlowSpeed], c.Stats[StatType.FlowSpeed], "伸びしろを超えない");
        }

        [Test]
        public void 名木は借り賃を払って借りられお金がないと迎えられない()
        {
            var balance = new JsonBalanceRepository(File.ReadAllText(Path.Combine(Root, "Config/game_balance_defaults.json")));
            var species = new JsonSpeciesRepository(File.ReadAllText(Path.Combine(Root, "Data/Species/species.json")));
            var lineage = new JsonLineageCatalogRepository(File.ReadAllText(Path.Combine(Root, "Data/Factors/factors.json")));
            var pedigrees = new JsonPedigreeCatalogRepository(PedigreeJson);
            var session = new NewGameUseCase(balance, species, pedigrees).Start(77);
            var grafting = new GraftingUseCase(balance, species, lineage, pedigrees);

            // 始まりの葉っぱは系譜と葉統と伸びしろを持ち、最初から借りられる名木がある
            var starter = session.Roster.Active[0];
            Assert.AreEqual("line-kouen", starter.LineageId);
            Assert.AreEqual("daiso-aranaminoha", starter.Pedigree.SideA[0].Id);
            Assert.IsNotNull(starter.Potential);
            Assert.AreEqual(3, grafting.UnlockedFamousTrees(session).Count, "最初から借りられる名木は3本");

            // 自分の親木（引退）× 名木
            session.Roster.Retire(starter.Id, session.Day);
            var own = grafting.RegisterParentTree(session, starter.Id);
            const string famous = "famous-shimanohasuou";
            int rent = grafting.RentFor(session, own.Id, famous);
            Assert.AreEqual(800, rent);
            var candidates = grafting.CreateCandidates(session, own.Id, famous);
            Assert.IsFalse(grafting.Adopt(session, candidates[0], "コノハ", own.Id, famous), "所持金0では借りられない");
            session.AddCoins(1000);
            Assert.IsTrue(grafting.Adopt(session, candidates[0], "コノハ", own.Id, famous));
            Assert.AreEqual(200, session.Coins, "借り賃を払う");
            Assert.IsTrue(session.Discoveries.Count > 0, "成立した理論が配合の手帳に載る");
        }

        [Test]
        public void 系譜と伸びしろと名木の解放は保存される()
        {
            var balance = new JsonBalanceRepository(File.ReadAllText(Path.Combine(Root, "Config/game_balance_defaults.json")));
            var species = new JsonSpeciesRepository(File.ReadAllText(Path.Combine(Root, "Data/Species/species.json")));
            var session = new NewGameUseCase(balance, species, new JsonPedigreeCatalogRepository(PedigreeJson)).Start(5);
            session.Discover("Resonance");
            var settings = new GameSettings();
            var serializer = new SaveSerializer();
            string json = serializer.Serialize(SaveMapper.ToDto(session, settings));
            var (loaded, _) = SaveMapper.FromDto(serializer.Deserialize(json));
            var before = session.Roster.Active[0];
            var after = loaded.Roster.Find(before.Id);
            Assert.AreEqual(before.Pedigree.SideA[0].Id, after.Pedigree.SideA[0].Id);
            Assert.AreEqual(before.Potential[StatType.Judgement], after.Potential[StatType.Judgement]);
            CollectionAssert.AreEquivalent(session.UnlockedFamousTreeIds, loaded.UnlockedFamousTreeIds);
            CollectionAssert.Contains(loaded.Discoveries.ToList(), "Resonance");
        }

        [Test]
        public void 野生の葉っぱは季節ごとに決まり名木の系譜を持ち1季節に1体だけ代金で迎えられる()
        {
            var balance = new JsonBalanceRepository(File.ReadAllText(Path.Combine(Root, "Config/game_balance_defaults.json")));
            var species = new JsonSpeciesRepository(File.ReadAllText(Path.Combine(Root, "Data/Species/species.json")));
            var lineage = new JsonLineageCatalogRepository(File.ReadAllText(Path.Combine(Root, "Data/Factors/factors.json")));
            var pedigrees = new JsonPedigreeCatalogRepository(PedigreeJson);
            var session = new NewGameUseCase(balance, species, pedigrees).Start(31);
            var grafting = new GraftingUseCase(balance, species, lineage, pedigrees);

            var leaves = grafting.WildLeaves(session);
            Assert.That(leaves.Count, Is.InRange(2, 3));
            foreach (var leaf in leaves)
            {
                Assert.That(leaf.Price, Is.InRange(300, 5000));
                Assert.IsNotNull(pedigrees.Load().Famous(leaf.Character.Pedigree.SideA[0].Id), "父は名木（解放前を含む）");
                Assert.IsNotNull(leaf.Character.Potential);
            }

            Assert.AreEqual(leaves[0].Character.Id, grafting.WildLeaves(session).First().Character.Id, "同じ季節なら同じ顔ぶれ");

            Assert.IsFalse(grafting.AdoptWild(session, 0, "ヤセイ"), "所持金0では迎えられない");
            session.AddCoins(10000);
            Assert.IsTrue(grafting.AdoptWild(session, 0, "ヤセイ"));
            Assert.AreEqual(10000 - leaves[0].Price, session.Coins);
            Assert.IsFalse(grafting.AdoptWild(session, 1, "ヤセイ2"), "1季節に1体まで");
        }
    }
}
