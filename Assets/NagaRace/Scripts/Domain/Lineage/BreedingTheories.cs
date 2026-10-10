using System;
using System.Collections.Generic;
using System.Linq;
using NagaRace.Domain.Balance;
using NagaRace.Domain.Characters;
using NagaRace.Domain.Common;

namespace NagaRace.Domain.Lineage
{
    /// <summary>配合理論（05 §11.3）。値は 08 の inheritanceTheories のキー。</summary>
    public enum BreedingTheory
    {
        /// <summary>葉脈の共鳴（クロス）。</summary>
        Resonance,
        /// <summary>濃すぎる共鳴（危険な配合）。</summary>
        OverResonance,
        /// <summary>多彩な流れ（面白い配合）。</summary>
        VariedFlow,
        /// <summary>流れの合流（見事な配合）。</summary>
        Confluence,
        /// <summary>澄んだ流れ（完璧な配合）。</summary>
        ClearFlow,
        /// <summary>隠し配合（凝った配合）。</summary>
        HiddenPair,
        ResemblesA,
        ResemblesB,
        /// <summary>名葉の記憶（ニトロ）。</summary>
        FamedMemory,
    }

    /// <summary>接ぎ木の前に分かる、配合理論の成立（語り手のコメント・配合の手帳に使う）。</summary>
    public sealed class BreedingReport
    {
        /// <summary>A側・B側の両方にいる祖先（共鳴）。</summary>
        public List<PedigreeEntry> Resonances { get; } = new List<PedigreeEntry>();
        public bool OverResonance { get; set; }
        /// <summary>濃すぎる共鳴の理由（語り手が必ず伝える）。</summary>
        public string OverReason { get; set; }
        public bool VariedFlow { get; set; }
        public bool Confluence { get; set; }
        public bool ClearFlow => VariedFlow && Confluence;
        public List<HiddenPairDefinition> HiddenPairs { get; } = new List<HiddenPairDefinition>();
        /// <summary>系譜にいる名葉（重複なし）。</summary>
        public List<PedigreeEntry> Famed { get; } = new List<PedigreeEntry>();
        /// <summary>子の系譜（4代前まで）。</summary>
        public Pedigree ChildPedigree { get; set; }

        /// <summary>この組み合わせで成立する理論（A似・B似は誕生時に決まるので含めない）。</summary>
        public IEnumerable<BreedingTheory> Theories
        {
            get
            {
                if (Resonances.Count > 0) yield return BreedingTheory.Resonance;
                if (OverResonance) yield return BreedingTheory.OverResonance;
                if (VariedFlow) yield return BreedingTheory.VariedFlow;
                if (Confluence) yield return BreedingTheory.Confluence;
                if (ClearFlow) yield return BreedingTheory.ClearFlow;
                if (HiddenPairs.Count > 0) yield return BreedingTheory.HiddenPair;
                if (Famed.Count > 0) yield return BreedingTheory.FamedMemory;
            }
        }
    }

    /// <summary>
    /// 配合理論の判定と、誕生時の効果（05 §11.3・§11.4）。
    /// 抽選は能力の抽選とは別の乱数系列で行う（配合理論を足しても、能力の結果が変わらないように）。
    /// </summary>
    public static class BreedingTheories
    {
        /// <summary>共鳴の効果が出る確率（必ず効くわけではない）。</summary>
        public const double ResonanceChance = 0.75;
        /// <summary>濃すぎる共鳴になる共鳴の本数。</summary>
        public const int OverResonanceCount = 7;
        /// <summary>多彩な流れになる、曾祖父母8本の葉統の種類数。</summary>
        public const int VariedFlowLineages = 7;
        /// <summary>名葉1本あたりの伸びしろ +（その名葉の得意能力）。1能力あたり上限 +10。</summary>
        public const int FamedPotentialPerAncestor = 2;
        public const int FamedPotentialCap = 10;

        public static PedigreeEntry SelfEntry(ParentTree tree)
        {
            string id = tree.FamousTreeId ?? tree.SourceCharacterId ?? tree.Id;
            string name = tree.FamousTreeId != null ? tree.Name : StripTreeSuffix(tree.Name);
            return new PedigreeEntry(id, name, tree.LineageId, tree.Famed);
        }

        public static BreedingReport Evaluate(ParentTree a, ParentTree b, PedigreeCatalog catalog)
        {
            var report = new BreedingReport();
            var selfA = SelfEntry(a);
            var selfB = SelfEntry(b);
            var child = Pedigree.ForChild(selfA, a.Pedigree, selfB, b.Pedigree);
            report.ChildPedigree = child;

            var idsA = new HashSet<string>(child.SideA.Where(e => e != null).Select(e => e.Id));
            var idsB = new HashSet<string>(child.SideB.Where(e => e != null).Select(e => e.Id));

            // 共鳴: 両側にいる祖先（1祖先 = 1本）
            foreach (var e in child.SideA.Where(e => e != null))
            {
                if (idsB.Contains(e.Id) && report.Resonances.All(r => r.Id != e.Id)) report.Resonances.Add(e);
            }

            // 濃すぎる共鳴: 7本以上 / 親木そのものが相手側にいる（1×N）/ 両親が同じ親を持つ（2×2）
            var parentsA = new[] { child.SideA[1], child.SideA[2] }.Where(e => e != null).Select(e => e.Id);
            var parentsB = new HashSet<string>(new[] { child.SideB[1], child.SideB[2] }.Where(e => e != null).Select(e => e.Id));
            if (report.Resonances.Count >= OverResonanceCount)
            {
                report.OverResonance = true;
                report.OverReason = $"同じ祖先が{report.Resonances.Count}本も重なっている";
            }
            else if (idsB.Contains(selfA.Id) || idsA.Contains(selfB.Id))
            {
                report.OverResonance = true;
                report.OverReason = "親木そのものが相手の系譜にいる";
            }
            else if (parentsA.Any(parentsB.Contains))
            {
                report.OverResonance = true;
                report.OverReason = "両方の親木が同じ親を持っている";
            }

            // 多彩な流れ: 曾祖父母8本の葉統が7種類以上
            var greatGrandparents = Pedigree.Generation(2).Select(i => child.SideA[i]).Concat(Pedigree.Generation(2).Select(i => child.SideB[i]));
            report.VariedFlow = greatGrandparents.Where(e => e?.LineageId != null).Select(e => e.LineageId).Distinct().Count() >= VariedFlowLineages;

            // 流れの合流: 親木A の葉統の合流先が、B側3代内（B・Bの親・Bの祖父母）の葉統に含まれる
            var confluence = catalog.Lineage(a.LineageId)?.Confluence ?? Array.Empty<string>();
            var lineagesB = new[] { 0, 1, 2, 3, 4, 5, 6 }.Select(i => child.SideB[i]?.LineageId).Where(id => id != null);
            report.Confluence = lineagesB.Any(id => confluence.Contains(id));

            // 隠し配合: 4代内に組がそろう（濃すぎる共鳴では無効）
            if (!report.OverResonance)
            {
                var all = new HashSet<string>(idsA.Concat(idsB));
                report.HiddenPairs.AddRange(catalog.HiddenPairs.Where(p => all.Contains(p.A) && all.Contains(p.B)));
            }

            // 名葉の記憶
            foreach (var e in child.All.Where(e => e.Famed))
            {
                if (report.Famed.All(f => f.Id != e.Id)) report.Famed.Add(e);
            }

            return report;
        }

        /// <summary>
        /// 誕生時の効果を子に反映する（共鳴・濃すぎる共鳴・多彩な流れ・流れの合流・隠し配合・A似B似・名葉の記憶・伸びしろ）。
        /// </summary>
        public static void ApplyAtBirth(CharacterState child, ParentTree a, ParentTree b, BreedingReport report, PedigreeCatalog catalog, BalanceConfig balance, IRandomProvider random)
        {
            child.Pedigree = report.ChildPedigree;
            var theories = new List<BreedingTheory>(report.Theories);

            // A似・B似: 性格・葉統は似た側から継ぐ
            bool resemblesA = random.NextDouble() < 0.5;
            var like = resemblesA ? a : b;
            theories.Add(resemblesA ? BreedingTheory.ResemblesA : BreedingTheory.ResemblesB);
            child.LineageId = like.LineageId;
            child.Personality = like.Personality;

            double strength = report.Confluence ? 1.5 : 1.0;
            var potential = InitialPotential(child, a, b, random);

            // 共鳴: 祖ごとの効果（抽選）。共鳴がないときは、似た側の4代内から1祖先の効果が共鳴と同じように出る
            var resonant = report.Resonances.Select(e => catalog.Ancestor(e.Id)).Where(x => x != null && x.Resonance.Count > 0).ToList();
            if (report.Resonances.Count == 0)
            {
                var side = resemblesA ? report.ChildPedigree.SideA : report.ChildPedigree.SideB;
                var candidates = side.Where(e => e != null).Select(e => catalog.Ancestor(e.Id)).Where(x => x != null && x.Resonance.Count > 0).ToList();
                if (candidates.Count > 0) resonant.Add(candidates[random.Range(0, candidates.Count)]);
            }

            foreach (var ancestor in resonant)
            {
                if (random.NextDouble() >= ResonanceChance) continue;
                ApplyEffect(child, potential, ancestor.Resonance, strength, random);
            }

            // 濃すぎる共鳴: からだが弱く、寿命が短い（流れの合流があれば悪い効果は半分）
            if (report.OverResonance)
            {
                double penalty = report.Confluence ? 0.5 : 1.0;
                child.ReduceMaxDurability((int)Math.Round(child.MaxDurability * 0.10 * penalty));
                ScaleLateLife(child, 1.0 - 0.20 * penalty);
            }

            // 多彩な流れ: 寿命が長め
            if (report.VariedFlow) ScaleLateLife(child, 1.15);

            // 隠し配合
            foreach (var pair in report.HiddenPairs) ApplyEffect(child, potential, pair.Effect, 1.0, random);

            // 名葉の記憶: 名葉1本ごとに、その名葉の得意能力の伸びしろ +2（1能力あたり上限 +10）
            var famedBonus = new int[6];
            foreach (var famed in report.Famed)
            {
                var strong = catalog.StrongStats(famed.Id);
                if (strong.Count == 0)
                {
                    // 名葉の葉っぱ（自分の家系の勝ち馬）は得意能力が分からないので、全体を少し
                    for (int i = 0; i < 6; i++) famedBonus[i] += 1;
                }

                foreach (var t in strong) famedBonus[(int)t] += FamedPotentialPerAncestor;
            }

            for (int i = 0; i < 6; i++) potential[i] += Math.Min(FamedPotentialCap, famedBonus[i]);

            // 伸びしろは今の能力より下にはならない
            var stats = child.Stats;
            for (int i = 0; i < 6; i++) potential[i] = MathUtil.Clamp(potential[i], stats[(StatType)i] + 3, 100);
            child.Potential = new CharacterStats(potential[0], potential[1], potential[2], potential[3], potential[4], potential[5]);
            child.SetTheories(theories);
        }

        /// <summary>伸びしろの土台: 両親の伸びしろ（なければ能力 + 12）の間 + ばらつき。</summary>
        private static int[] InitialPotential(CharacterState child, ParentTree a, ParentTree b, IRandomProvider random)
        {
            var result = new int[6];
            double w = random.Range(0.3, 0.7);
            for (int i = 0; i < 6; i++)
            {
                var type = (StatType)i;
                double pa = a.Potential != null ? a.Potential[type] : a.Stats[type] + 12;
                double pb = b.Potential != null ? b.Potential[type] : b.Stats[type] + 12;
                result[i] = (int)Math.Round(pa * w + pb * (1 - w) + MathUtil.ApproxGaussian(random) * 4);
            }

            return result;
        }

        private static void ApplyEffect(CharacterState child, int[] potential, IReadOnlyDictionary<string, double> effect, double strength, IRandomProvider random)
        {
            foreach (var pair in effect)
            {
                string key = pair.Key;
                double value = pair.Value * (pair.Value > 0 ? strength : 1.0);
                if (key == "maxDurability")
                {
                    child.IncreaseMaxDurability((int)Math.Round(value));
                }
                else if (key == "lifespan")
                {
                    ScaleLateLife(child, 1.0 + value);
                }
                else if (key == "potential.all")
                {
                    for (int i = 0; i < 6; i++) potential[i] += (int)Math.Round(value);
                }
                else if (key.StartsWith("potential.", StringComparison.Ordinal))
                {
                    if (Enum.TryParse(key.Substring(10), true, out StatType t)) potential[(int)t] += (int)Math.Round(value);
                }
                else if (key.StartsWith("mutation.", StringComparison.Ordinal))
                {
                    if (child.MutationId == null && random.NextDouble() < pair.Value) child.MutationId = key.Substring(9);
                }
                else
                {
                    CharacterParameter.Parse(key).Add(child, (int)Math.Round(value));
                }
            }
        }

        /// <summary>紅葉期の日数を変える（寿命は誕生時に決まる。Q-7）。</summary>
        private static void ScaleLateLife(CharacterState child, double factor)
        {
            var g = child.Growth;
            var d = g.PhaseDays;
            child.Growth = new GrowthProfile(g.Type, d[0], d[1], d[2], Math.Max(1, (int)Math.Round(d[3] * factor)));
        }

        private static string StripTreeSuffix(string name)
        {
            return name != null && name.EndsWith("の親木", StringComparison.Ordinal) ? name.Substring(0, name.Length - 3) : name;
        }
    }
}
