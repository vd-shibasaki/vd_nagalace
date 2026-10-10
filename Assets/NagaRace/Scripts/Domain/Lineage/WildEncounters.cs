using System;
using System.Collections.Generic;
using System.Linq;
using NagaRace.Domain.Balance;
using NagaRace.Domain.Characters;
using NagaRace.Domain.Common;
using NagaRace.Domain.Race;

namespace NagaRace.Domain.Lineage
{
    /// <summary>川で出会う野生の葉っぱ（05 §11.1・12 Wild Encounter。ダビスタのセリ）。</summary>
    public sealed class WildLeaf
    {
        public WildLeaf(CharacterState character, int price, string sireName)
        {
            Character = character;
            Price = price;
            SireName = sireName;
        }

        public CharacterState Character { get; }
        /// <summary>迎える代金（コイシ。系譜と強さ帯で変わる）。</summary>
        public int Price { get; }
        /// <summary>父（名木）の名前。</summary>
        public string SireName { get; }
    }

    /// <summary>
    /// 野生の葉っぱとの出会い。季節ごとに2〜3体。系譜は名木（まだ解放していない名木を含む）から作り、
    /// 珍しい葉統（黒葉・松風）の血をまれに持つ。迎えて育てて引退すると、その葉統が自分の家系に入る。
    /// 同じ季節・同じ世界なら同じ顔ぶれ（Seed で決まる）。
    /// </summary>
    public static class WildEncounters
    {
        public static List<WildLeaf> Generate(PedigreeCatalog pedigrees, IReadOnlyList<SpeciesDefinition> species, BalanceConfig balance, ulong worldSeed, int seasonIndex, int day)
        {
            var random = RandomStreams.Create(worldSeed ^ RandomStreams.StableHash($"wild:{seasonIndex}"), RandomStreams.SharedIndex, RandomStreamId.Generation);
            int count = random.Range(2, 4);
            var list = new List<WildLeaf>();
            for (int i = 0; i < count; i++)
            {
                list.Add(CreateOne(pedigrees, species, balance, random, worldSeed, seasonIndex, day, i));
            }

            return list;
        }

        private static WildLeaf CreateOne(PedigreeCatalog pedigrees, IReadOnlyList<SpeciesDefinition> species, BalanceConfig balance, IRandomProvider random, ulong worldSeed, int season, int day, int index)
        {
            // 父は名木（解放前を含む）、母は系譜の昔の葉っぱから
            var sire = pedigrees.FamousTrees[random.Range(0, pedigrees.FamousTrees.Count)];
            var mothers = pedigrees.Ancestors.Where(a => !a.Daiso).ToList();
            var dam = mothers[random.Range(0, mothers.Count)];
            var speciesDef = species.FirstOrDefault(s => s.Id == sire.SpeciesId) ?? species[random.Range(0, species.Count)];

            // 強さ帯: 0 = ふつう / 1 = よい / 2 = とてもよい（まれ）
            double bandRoll = random.NextDouble();
            int band = bandRoll < 0.12 ? 2 : bandRoll < 0.45 ? 1 : 0;
            ulong seed = worldSeed ^ RandomStreams.StableHash($"wild:{season}:{index}");
            var generated = NpcFactory.Generate(new NpcSpec(new[] { speciesDef }, statOffset: -12 + band * 4), seed, 1, "wild")[0];
            string id = $"wild-{season}-{index}-{worldSeed % 100000}";
            var c = new CharacterState(id, $"野生の{sire.Name}の子", speciesDef.Id, generated.Stats, generated.Furnace, generated.Affinities, generated.Personality,
                100, day, sire.LineageId, 1);
            c.Growth = GrowthProfile.Roll((GrowthType)random.Range(0, 4), balance, random);
            c.Appearance = AppearanceInheritance.RollWild(AppearanceInheritance.StreamFor(id));
            c.Pedigree = new Pedigree(
                Pedigree.Lift(pedigrees.Entry(sire.Id), pedigrees.PedigreeOf(sire.Id)),
                Pedigree.Lift(pedigrees.Entry(dam.Id), pedigrees.PedigreeOf(dam.Id)));

            // 伸びしろ: 父の得意な能力ほど高い
            var strong = pedigrees.StrongStats(sire.Id);
            var potential = new int[6];
            for (int i = 0; i < 6; i++)
            {
                var type = (StatType)i;
                int top = speciesDef.BaseRanges.TryGetValue(type, out var range) ? range.Max : 70;
                potential[i] = MathUtil.Clamp(top + random.Range(2, 10) + band * 3 + (strong.Contains(type) ? 5 : 0), c.Stats[type] + 5, 100);
            }

            c.Potential = new CharacterStats(potential[0], potential[1], potential[2], potential[3], potential[4], potential[5]);

            // 代金: 300〜5,000（12「大会・値段」）。強さ帯と父の格（借り賃）で変わる
            int price = MathUtil.Clamp(300 + band * 900 + sire.Rent / 5 + random.Range(0, 200), 300, 5000);
            price = (int)(Math.Round(price / 50.0) * 50);
            return new WildLeaf(c, price, sire.Name);
        }
    }
}
