using System;
using System.Collections.Generic;
using System.Linq;
using NagaRace.Application.Race;
using NagaRace.Domain.Common;
using NagaRace.Domain.Lineage;
using NagaRace.Domain.Training;

namespace NagaRace.Application.Lineage
{
    /// <summary>因子・突然変異定義の取得元。</summary>
    public interface ILineageCatalogRepository
    {
        LineageCatalog Load();
    }

    /// <summary>【Q-18〜】葉統・祖先・名木・隠し配合の定義の取得元。</summary>
    public interface IPedigreeCatalogRepository
    {
        PedigreeCatalog Load();
    }

    /// <summary>
    /// 親木の登録と接ぎ木（07 §6 RetireCharacter / ExecuteGrafting）。
    /// </summary>
    public sealed class GraftingUseCase
    {
        private readonly IBalanceRepository _balance;
        private readonly ISpeciesRepository _species;
        private readonly ILineageCatalogRepository _catalog;
        private readonly IPedigreeCatalogRepository _pedigrees;

        /// <param name="pedigrees">系譜の定義。null なら名木・配合理論なし（旧来の接ぎ木）。</param>
        public GraftingUseCase(IBalanceRepository balance, ISpeciesRepository species, ILineageCatalogRepository catalog, IPedigreeCatalogRepository pedigrees = null)
        {
            _balance = balance ?? throw new ArgumentNullException(nameof(balance));
            _species = species ?? throw new ArgumentNullException(nameof(species));
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _pedigrees = pedigrees;
        }

        public PedigreeCatalog Pedigrees => _pedigrees?.Load();

        /// <summary>【Q-19】借りられる名木（解放済み）。</summary>
        public List<FamousTreeDefinition> UnlockedFamousTrees(GameSession session)
        {
            var catalog = Pedigrees;
            if (catalog == null) return new List<FamousTreeDefinition>();
            return catalog.FamousTrees.Where(f => session.UnlockedFamousTreeIds.Contains(f.Id)).ToList();
        }

        /// <summary>親木 id（自分の親木・解放済みの名木）から親木を得る。名木は借りる形の親木を作る。</summary>
        public ParentTree FindTree(GameSession session, string treeId)
        {
            var own = session.FindParentTree(treeId);
            if (own != null) return own;
            var famous = Pedigrees?.Famous(treeId);
            if (famous == null || !session.UnlockedFamousTreeIds.Contains(treeId)) return null;
            return Pedigrees.ToParentTree(famous, session.Day);
        }

        /// <summary>【Q-34】この組み合わせの借り賃（名木の分。自分の親木は無料）。</summary>
        public int RentFor(GameSession session, string treeAId, string treeBId)
        {
            int rent = 0;
            foreach (var id in new[] { treeAId, treeBId })
            {
                var famous = Pedigrees?.Famous(id);
                if (famous != null && session.FindParentTree(id) == null) rent += famous.Rent;
            }

            return rent;
        }

        /// <summary>通算の季節番号（0 始まり。1季節 = 3週）。野生の葉っぱの顔ぶれはこれで決まる。</summary>
        public int SeasonIndex(GameSession session)
        {
            var calendar = _balance.Load().Calendar;
            return (session.Day - 1) / Math.Max(1, calendar.DaysPerWeek * calendar.WeeksPerSeason);
        }

        /// <summary>【Q-19】この季節に川で出会う野生の葉っぱ（系譜の定義がなければ空）。</summary>
        public List<WildLeaf> WildLeaves(GameSession session)
        {
            if (Pedigrees == null) return new List<WildLeaf>();
            return WildEncounters.Generate(Pedigrees, _species.GetAll(), _balance.Load(), session.WorldSeed, SeasonIndex(session), session.Day);
        }

        /// <summary>この季節にまだ野生の葉っぱを迎えられるか（1季節に1体）。</summary>
        public bool CanAdoptWild(GameSession session) => !session.WildAdoptedSeasons.Contains(SeasonIndex(session));

        /// <summary>【Q-19・Q-34】野生の葉っぱを代金を払って迎える。迎えられなければ false。</summary>
        public bool AdoptWild(GameSession session, int index, string name)
        {
            var leaves = WildLeaves(session);
            if (index < 0 || index >= leaves.Count || !CanAdoptWild(session)) return false;
            var leaf = leaves[index];
            if (session.Roster.Find(leaf.Character.Id) != null) return false;
            if (!session.TrySpendCoins(leaf.Price)) return false;
            leaf.Character.Rename(name);
            session.Roster.Add(leaf.Character);
            session.MarkWildAdopted(SeasonIndex(session));
            return true;
        }

        /// <summary>【Q-20】配合理論の成立（接ぎ木の前に語り手が伝える）。系譜の定義がなければ null。</summary>
        public BreedingReport Report(GameSession session, string treeAId, string treeBId)
        {
            if (Pedigrees == null) return null;
            var (a, b) = Require(session, treeAId, treeBId);
            return BreedingTheories.Evaluate(a, b, Pedigrees);
        }

        /// <summary>引退・ロストした個体を親木として登録する。</summary>
        public ParentTree RegisterParentTree(GameSession session, string characterId)
        {
            var character = session.Roster.Find(characterId) ?? throw new InvalidOperationException($"個体 {characterId} がいません。");
            var tree = ParentTree.FromCharacter(character, _catalog.Load(), _balance.Load(), session.Day);
            session.AddParentTree(tree);
            return tree;
        }

        public GraftingPreview Preview(GameSession session, string treeAId, string treeBId)
        {
            var (a, b) = Require(session, treeAId, treeBId);
            return GraftingResolver.Preview(a, b, _species.GetAll(), _balance.Load());
        }

        /// <summary>若葉の候補を作る（同じ日・同じ組み合わせなら同じ候補）。</summary>
        public List<GraftCandidate> CreateCandidates(GameSession session, string treeAId, string treeBId)
        {
            var (a, b) = Require(session, treeAId, treeBId);
            ulong seed = session.WorldSeed
                ^ RandomStreams.SplitMix64((ulong)session.Day)
                ^ RandomStreams.SplitMix64(RandomStreams.StableHash(a.Id + "|" + b.Id));
            return GraftingResolver.CreateCandidates(a, b, _species.GetAll(), _catalog.Load(), _balance.Load(), seed, session.Day,
                $"leaf-{session.Day}-{session.Roster.Active.Count + session.Roster.Album.Count}", Pedigrees);
        }

        /// <summary>候補の1体を迎え入れる。接ぎ木は日を消費しない（02 §7 のアクションに含まれないため）。</summary>
        public void Adopt(GameSession session, GraftCandidate candidate, string name)
        {
            candidate.Character.Rename(name);
            session.Roster.Add(candidate.Character);
            // 【Q-20】成立した理論は配合の手帳に載る
            foreach (var theory in candidate.Character.Theories) session.Discover(theory.ToString());
            if (candidate.Report != null)
            {
                foreach (var pair in candidate.Report.HiddenPairs) session.Discover(pair.Id);
            }
        }

        /// <summary>
        /// 【Q-34】名木の借り賃を払って迎える。所持金が足りなければ迎えず false（お金がなくても自分の親木どうしなら無料: 10 H-09）。
        /// </summary>
        public bool Adopt(GameSession session, GraftCandidate candidate, string name, string treeAId, string treeBId)
        {
            int rent = RentFor(session, treeAId, treeBId);
            if (!session.TrySpendCoins(rent)) return false;
            Adopt(session, candidate, name);
            return true;
        }

        private (ParentTree a, ParentTree b) Require(GameSession session, string treeAId, string treeBId)
        {
            if (treeAId == treeBId) throw new InvalidOperationException("同じ親木どうしでは接ぎ木できません。");
            var a = FindTree(session, treeAId) ?? throw new InvalidOperationException($"親木 {treeAId} がありません。");
            var b = FindTree(session, treeBId) ?? throw new InvalidOperationException($"親木 {treeBId} がありません。");
            return (a, b);
        }
    }
}
