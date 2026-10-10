using System;
using System.Collections.Generic;
using System.Linq;

namespace NagaRace.Domain.Lineage
{
    /// <summary>系譜の1マス（葉っぱ・名木・大祖）。親木が消えても系譜を表示できるよう、名前と葉統を写して持つ（08 §1 pedigree）。</summary>
    public sealed class PedigreeEntry : IEquatable<PedigreeEntry>
    {
        public PedigreeEntry(string id, string name, string lineageId, bool famed)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Name = name ?? id;
            LineageId = lineageId;
            Famed = famed;
        }

        public string Id { get; }
        public string Name { get; }
        public string LineageId { get; }
        /// <summary>名葉（大会で勝った葉っぱ・名木・大祖）。名葉の記憶に数える（05 §11.3）。</summary>
        public bool Famed { get; }

        public bool Equals(PedigreeEntry other) => other != null && Id == other.Id && Name == other.Name && LineageId == other.LineageId && Famed == other.Famed;

        public override bool Equals(object obj) => obj is PedigreeEntry other && Equals(other);

        public override int GetHashCode() => Id.GetHashCode();

        public override string ToString() => Name;
    }

    /// <summary>
    /// 系譜（4代前まで。05 §11.3・08 §1）。親木A側（sideA）・親木B側（sideB）それぞれ15マス。
    /// 各側の並びは世代順・左から: [0] 親、[1..2] 祖父母、[3..6] 曾祖父母、[7..14] 高祖父母。不明は null。
    /// </summary>
    public sealed class Pedigree
    {
        public const int PerSide = 15;

        public static readonly Pedigree Empty = new Pedigree(new PedigreeEntry[PerSide], new PedigreeEntry[PerSide]);

        public Pedigree(IReadOnlyList<PedigreeEntry> sideA, IReadOnlyList<PedigreeEntry> sideB)
        {
            SideA = Normalize(sideA);
            SideB = Normalize(sideB);
        }

        public IReadOnlyList<PedigreeEntry> SideA { get; }
        public IReadOnlyList<PedigreeEntry> SideB { get; }

        /// <summary>両側の祖先（null を除く）。</summary>
        public IEnumerable<PedigreeEntry> All => SideA.Concat(SideB).Where(e => e != null);

        /// <summary>
        /// 子の系譜を作る。親A（とその系譜）・親B（とその系譜）を1世代ずつ下にずらし、5代前は落とす。
        /// </summary>
        public static Pedigree ForChild(PedigreeEntry parentA, Pedigree pedigreeA, PedigreeEntry parentB, Pedigree pedigreeB)
        {
            return new Pedigree(Lift(parentA, pedigreeA ?? Empty), Lift(parentB, pedigreeB ?? Empty));
        }

        /// <summary>ある親木をこの系譜の片側にしたときの15マス（親自身＋親の系譜の4代目まで）。</summary>
        public static PedigreeEntry[] Lift(PedigreeEntry self, Pedigree own)
        {
            var side = new PedigreeEntry[PerSide];
            side[0] = self;
            own = own ?? Empty;
            // 親の系譜の第 g 世代（2^g 本: 父方の g 世代目 → 母方の g 世代目の順）を、子の g+1 世代目に置く
            int target = 1;
            for (int generation = 0; generation < 3; generation++)
            {
                int count = 1 << generation;
                int start = count - 1;
                for (int i = 0; i < count; i++) side[target++] = own.SideA[start + i];
                for (int i = 0; i < count; i++) side[target++] = own.SideB[start + i];
            }

            return side;
        }

        /// <summary>世代（0 = 親、1 = 祖父母 …）ごとのマスの位置。</summary>
        public static IEnumerable<int> Generation(int generation)
        {
            int count = 1 << generation;
            return Enumerable.Range(count - 1, count);
        }

        private static PedigreeEntry[] Normalize(IReadOnlyList<PedigreeEntry> side)
        {
            var result = new PedigreeEntry[PerSide];
            if (side == null) return result;
            for (int i = 0; i < PerSide && i < side.Count; i++) result[i] = side[i];
            return result;
        }
    }
}
