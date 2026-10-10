using System.Collections.Generic;
using System.Linq;
using NagaRace.Domain.Lineage;

namespace NagaRace.Presentation.Characters
{
    /// <summary>
    /// 配合理論（05 §11）の見せ方。接ぎ木の前は語り手のひとことで伝え、理論の正式名は配合の手帳に載るまで出さない（Q-20）。
    /// 濃すぎる共鳴は危険の伝達なので、必ず伝える。
    /// </summary>
    public static class TheoryText
    {
        public static string Name(BreedingTheory theory)
        {
            switch (theory)
            {
                case BreedingTheory.Resonance: return "葉脈の共鳴";
                case BreedingTheory.OverResonance: return "濃すぎる共鳴";
                case BreedingTheory.VariedFlow: return "多彩な流れ";
                case BreedingTheory.Confluence: return "流れの合流";
                case BreedingTheory.ClearFlow: return "澄んだ流れ";
                case BreedingTheory.HiddenPair: return "隠し配合";
                case BreedingTheory.ResemblesA: return "A似";
                case BreedingTheory.ResemblesB: return "B似";
                default: return "名葉の記憶";
            }
        }

        /// <summary>配合の手帳の説明（成立させた理論だけ読める）。</summary>
        public static string Description(BreedingTheory theory)
        {
            switch (theory)
            {
                case BreedingTheory.Resonance: return "両方の系譜に同じ祖先がいる。祖ごとに決まった効果が出ることがある";
                case BreedingTheory.OverResonance: return "同じ祖先が重なりすぎた。からだが弱く、寿命が短くなる";
                case BreedingTheory.VariedFlow: return "曾祖父母8本の葉統が7種類以上。寿命が長め";
                case BreedingTheory.Confluence: return "親木Aの葉統と、親木B側の葉統が合流する。共鳴の効果が強まり、濃すぎる共鳴の悪い効果が和らぐ";
                case BreedingTheory.ClearFlow: return "多彩な流れと流れの合流が同時に成立。めったにない勲章";
                case BreedingTheory.HiddenPair: return "4代内に決まった組がそろうと、組ごとの効果が出る";
                case BreedingTheory.ResemblesA: return "親木Aに似た。性格・葉統はA側から継ぐ";
                case BreedingTheory.ResemblesB: return "親木Bに似た。性格・葉統はB側から継ぐ";
                default: return "系譜にいる名葉の数だけ、その名葉の得意な能力の伸びしろが上がる";
            }
        }

        /// <summary>接ぎ木の前の語り手のひとこと（成立する理論ごと）。</summary>
        public static List<string> Comments(BreedingReport report, ICollection<string> discovered)
        {
            var lines = new List<string>();
            if (report == null) return lines;
            bool Known(BreedingTheory t) => discovered.Contains(t.ToString());
            string Tag(BreedingTheory t) => Known(t) ? $"【{Name(t)}】" : string.Empty;

            if (report.OverResonance)
            {
                // 危険は必ず、はっきり伝える
                lines.Add($"<color=#d9442b>{Tag(BreedingTheory.OverResonance)}「{report.OverReason}。血が濃すぎるかもしれない。体が弱く、寿命も短くなりそうだ」</color>");
            }

            if (report.Resonances.Count > 0)
            {
                string names = string.Join("・", report.Resonances.Take(3).Select(e => e.Name));
                lines.Add($"{Tag(BreedingTheory.Resonance)}「{names}{(report.Resonances.Count > 3 ? " など" : string.Empty)}の血が、両方に流れてる。何か起きそうだね」");
            }

            if (report.ClearFlow) lines.Add($"{Tag(BreedingTheory.ClearFlow)}「これは……めったにない、澄んだ流れだ」");
            else
            {
                if (report.VariedFlow) lines.Add($"{Tag(BreedingTheory.VariedFlow)}「いろんな流れが混ざってる。長生きしそうだ」");
                if (report.Confluence) lines.Add($"{Tag(BreedingTheory.Confluence)}「この2本の流れ、いい合わさり方をしてる」");
            }

            foreach (var pair in report.HiddenPairs)
            {
                bool known = discovered.Contains(pair.Id);
                lines.Add(known ? $"【隠し配合: {pair.Name}】「あの組み合わせだね」" : "「この組み合わせ、どこかで聞いたことがあるような……」");
            }

            if (report.Famed.Count > 0) lines.Add($"{Tag(BreedingTheory.FamedMemory)}「名葉の血が{report.Famed.Count}本。伸びしろが楽しみだね」");
            if (lines.Count == 0) lines.Add("「素直な組み合わせだね。どんな子になるかな」");
            return lines;
        }

        /// <summary>系譜の短い説明（親と祖父母）。</summary>
        public static string Summary(Pedigree pedigree)
        {
            if (pedigree == null) return string.Empty;
            string N(PedigreeEntry e) => e?.Name ?? "？";
            return $"父 {N(pedigree.SideA[0])}（{N(pedigree.SideA[1])} × {N(pedigree.SideA[2])}）／ 母 {N(pedigree.SideB[0])}（{N(pedigree.SideB[1])} × {N(pedigree.SideB[2])}）";
        }
    }
}
