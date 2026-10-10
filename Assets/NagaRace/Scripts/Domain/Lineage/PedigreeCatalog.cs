using System;
using System.Collections.Generic;
using System.Linq;
using NagaRace.Domain.Characters;

namespace NagaRace.Domain.Lineage
{
    /// <summary>葉統（05 §11.3・12）。合流先は「流れの合流」の相手。</summary>
    public sealed class LineageDefinition
    {
        public LineageDefinition(string id, string name, IReadOnlyList<string> confluence)
        {
            Id = id;
            Name = name;
            Confluence = confluence ?? Array.Empty<string>();
        }

        public string Id { get; }
        public string Name { get; }
        public IReadOnlyList<string> Confluence { get; }
    }

    /// <summary>系譜の上の方に出てくる祖先（大祖・昔の名葉）。resonance は共鳴したときの効果（12「大祖」）。</summary>
    public sealed class AncestorDefinition
    {
        public AncestorDefinition(string id, string name, string lineageId, bool famed, bool daiso, string sire, string dam, IReadOnlyDictionary<string, double> resonance)
        {
            Id = id;
            Name = name;
            LineageId = lineageId;
            Famed = famed;
            Daiso = daiso;
            Sire = sire;
            Dam = dam;
            Resonance = resonance ?? new Dictionary<string, double>();
        }

        public string Id { get; }
        public string Name { get; }
        public string LineageId { get; }
        public bool Famed { get; }
        public bool Daiso { get; }
        public string Sire { get; }
        public string Dam { get; }
        public IReadOnlyDictionary<string, double> Resonance { get; }
    }

    /// <summary>名木の解放条件（12 Famous Tree unlockCondition）。</summary>
    public enum FamousUnlockType
    {
        Initial,
        WinTournament,
        EnterTournament,
        WinGrade,
    }

    /// <summary>名木（05 §11.1。ダビスタの種牡馬）。借り賃を払うと接ぎ木の相手にできる。</summary>
    public sealed class FamousTreeDefinition
    {
        public FamousTreeDefinition(string id, string name, string speciesId, string lineageId, string sire, string dam,
            CharacterStats stats, FurnaceStats furnace, GrowthType growthType, Personality personality, IReadOnlyList<GeneFactor> factors,
            int rent, FamousUnlockType unlockType, string unlockTournamentId, int unlockGrade)
        {
            Id = id;
            Name = name;
            SpeciesId = speciesId;
            LineageId = lineageId;
            Sire = sire;
            Dam = dam;
            Stats = stats;
            Furnace = furnace;
            GrowthType = growthType;
            Personality = personality;
            Factors = factors ?? Array.Empty<GeneFactor>();
            Rent = rent;
            UnlockType = unlockType;
            UnlockTournamentId = unlockTournamentId;
            UnlockGrade = unlockGrade;
        }

        public string Id { get; }
        public string Name { get; }
        public string SpeciesId { get; }
        public string LineageId { get; }
        public string Sire { get; }
        public string Dam { get; }
        public CharacterStats Stats { get; }
        public FurnaceStats Furnace { get; }
        public GrowthType GrowthType { get; }
        public Personality Personality { get; }
        public IReadOnlyList<GeneFactor> Factors { get; }
        /// <summary>【Q-34】借り賃（コイシ）。</summary>
        public int Rent { get; }
        public FamousUnlockType UnlockType { get; }
        public string UnlockTournamentId { get; }
        public int UnlockGrade { get; }
    }

    /// <summary>隠し配合（05 §11.3）。4代内に組がそろうと成立する。</summary>
    public sealed class HiddenPairDefinition
    {
        public HiddenPairDefinition(string id, string name, string a, string b, IReadOnlyDictionary<string, double> effect)
        {
            Id = id;
            Name = name;
            A = a;
            B = b;
            Effect = effect ?? new Dictionary<string, double>();
        }

        public string Id { get; }
        public string Name { get; }
        public string A { get; }
        public string B { get; }
        public IReadOnlyDictionary<string, double> Effect { get; }
    }

    /// <summary>始まりの葉っぱの系譜（種類ごと）。</summary>
    public sealed class StarterPedigree
    {
        public StarterPedigree(string speciesId, string lineageId, string sire, string dam)
        {
            SpeciesId = speciesId;
            LineageId = lineageId;
            Sire = sire;
            Dam = dam;
        }

        public string SpeciesId { get; }
        public string LineageId { get; }
        public string Sire { get; }
        public string Dam { get; }
    }

    /// <summary>葉統・祖先・名木・隠し配合の定義（Data/Lineage/pedigree.json）。</summary>
    public sealed class PedigreeCatalog
    {
        private readonly Dictionary<string, LineageDefinition> _lineages = new Dictionary<string, LineageDefinition>();
        private readonly Dictionary<string, AncestorDefinition> _ancestors = new Dictionary<string, AncestorDefinition>();
        private readonly Dictionary<string, FamousTreeDefinition> _famous = new Dictionary<string, FamousTreeDefinition>();

        public PedigreeCatalog(IReadOnlyList<LineageDefinition> lineages, IReadOnlyList<AncestorDefinition> ancestors, IReadOnlyList<FamousTreeDefinition> famousTrees,
            IReadOnlyList<HiddenPairDefinition> hiddenPairs, IReadOnlyList<StarterPedigree> starters)
        {
            Lineages = lineages;
            Ancestors = ancestors;
            FamousTrees = famousTrees;
            HiddenPairs = hiddenPairs;
            Starters = starters;
            foreach (var l in lineages) _lineages[l.Id] = l;
            foreach (var a in ancestors) _ancestors[a.Id] = a;
            foreach (var f in famousTrees) _famous[f.Id] = f;
        }

        public IReadOnlyList<LineageDefinition> Lineages { get; }
        public IReadOnlyList<AncestorDefinition> Ancestors { get; }
        public IReadOnlyList<FamousTreeDefinition> FamousTrees { get; }
        public IReadOnlyList<HiddenPairDefinition> HiddenPairs { get; }
        public IReadOnlyList<StarterPedigree> Starters { get; }

        public LineageDefinition Lineage(string id) => id != null && _lineages.TryGetValue(id, out var l) ? l : null;

        public AncestorDefinition Ancestor(string id) => id != null && _ancestors.TryGetValue(id, out var a) ? a : null;

        public FamousTreeDefinition Famous(string id) => id != null && _famous.TryGetValue(id, out var f) ? f : null;

        public StarterPedigree StarterFor(string speciesId) => Starters.FirstOrDefault(s => s.SpeciesId == speciesId);

        /// <summary>葉統の名前（不明なら空）。</summary>
        public string LineageName(string id) => Lineage(id)?.Name ?? string.Empty;

        /// <summary>祖先・名木の系譜の1マス。</summary>
        public PedigreeEntry Entry(string id)
        {
            var a = Ancestor(id);
            if (a != null) return new PedigreeEntry(a.Id, a.Name, a.LineageId, a.Famed);
            var f = Famous(id);
            if (f != null) return new PedigreeEntry(f.Id, f.Name, f.LineageId, true);
            return null;
        }

        /// <summary>祖先・名木の、その上の系譜（父 sire を A 側、母 dam を B 側）。</summary>
        public Pedigree PedigreeOf(string id)
        {
            string sire = Ancestor(id)?.Sire ?? Famous(id)?.Sire;
            string dam = Ancestor(id)?.Dam ?? Famous(id)?.Dam;
            return PedigreeOfParents(sire, dam, 0);
        }

        /// <summary>父 sire・母 dam を親に持つ系譜（始まりの葉っぱ・名木）。</summary>
        public Pedigree PedigreeOfParents(string sire, string dam) => PedigreeOfParents(sire, dam, 0);

        private Pedigree PedigreeOfParents(string sire, string dam, int depth)
        {
            if (depth >= 4) return Pedigree.Empty;
            return new Pedigree(SideOf(sire, depth), SideOf(dam, depth));
        }

        private PedigreeEntry[] SideOf(string id, int depth)
        {
            var entry = Entry(id);
            if (entry == null) return new PedigreeEntry[Pedigree.PerSide];
            string sire = Ancestor(id)?.Sire ?? Famous(id)?.Sire;
            string dam = Ancestor(id)?.Dam ?? Famous(id)?.Dam;
            return Pedigree.Lift(entry, PedigreeOfParents(sire, dam, depth + 1));
        }

        /// <summary>名葉の得意能力（名葉の記憶に使う）。名木は能力の上位2つ、大祖は共鳴効果の能力。</summary>
        public IReadOnlyList<StatType> StrongStats(string id)
        {
            var f = Famous(id);
            if (f != null)
            {
                return ((StatType[])Enum.GetValues(typeof(StatType))).OrderByDescending(t => f.Stats[t]).Take(2).ToList();
            }

            var a = Ancestor(id);
            if (a != null)
            {
                var list = new List<StatType>();
                foreach (var pair in a.Resonance)
                {
                    if (pair.Value <= 0 || !pair.Key.StartsWith("stats.", StringComparison.Ordinal)) continue;
                    if (Enum.TryParse(pair.Key.Substring(6), true, out StatType t)) list.Add(t);
                }

                return list;
            }

            return Array.Empty<StatType>();
        }

        /// <summary>名木を親木として借りる形にする（借り賃は接ぎ木で迎えるときに払う）。</summary>
        public ParentTree ToParentTree(FamousTreeDefinition f, int day)
        {
            var potential = new int[6];
            var types = (StatType[])Enum.GetValues(typeof(StatType));
            for (int i = 0; i < types.Length; i++) potential[i] = Math.Min(100, f.Stats[types[i]] + 8);
            return new ParentTree(f.Id, f.Name, null, f.SpeciesId, f.LineageId, 0, f.Stats, f.Furnace, Affinities.NeutralAll, f.GrowthType, f.Personality,
                f.Factors.Select(x => new GeneFactor(x.FactorId, x.Level, acquired: false)).ToList(), day, false)
            {
                Pedigree = PedigreeOf(f.Id),
                Famed = true,
                FamousTreeId = f.Id,
                Potential = new CharacterStats(potential[0], potential[1], potential[2], potential[3], potential[4], potential[5]),
            };
        }

        /// <summary>この大会の結果で解放される名木（まだ解放していないもの）。</summary>
        public IEnumerable<FamousTreeDefinition> NewlyUnlocked(ICollection<string> unlocked, string tournamentId, int grade, bool won)
        {
            foreach (var f in FamousTrees)
            {
                if (unlocked.Contains(f.Id)) continue;
                switch (f.UnlockType)
                {
                    case FamousUnlockType.Initial:
                        yield return f;
                        break;
                    case FamousUnlockType.EnterTournament:
                        if (f.UnlockTournamentId == tournamentId) yield return f;
                        break;
                    case FamousUnlockType.WinTournament:
                        if (won && f.UnlockTournamentId == tournamentId) yield return f;
                        break;
                    case FamousUnlockType.WinGrade:
                        if (won && grade >= f.UnlockGrade) yield return f;
                        break;
                }
            }
        }
    }
}
