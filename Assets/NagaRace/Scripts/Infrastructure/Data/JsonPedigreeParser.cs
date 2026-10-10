using System;
using System.Collections.Generic;
using System.Linq;
using NagaRace.Application.Lineage;
using NagaRace.Domain.Characters;
using NagaRace.Domain.Lineage;
using Newtonsoft.Json.Linq;

namespace NagaRace.Infrastructure.Data
{
    /// <summary>pedigree.json → <see cref="PedigreeCatalog"/>（葉統・祖先・名木・隠し配合・始まりの葉っぱの系譜）。</summary>
    public static class JsonPedigreeParser
    {
        public static PedigreeCatalog Parse(string json)
        {
            var root = JObject.Parse(json);
            var lineages = (root["lineages"] as JArray ?? new JArray()).Cast<JObject>()
                .Select(l => new LineageDefinition(l.Value<string>("id"), l.Value<string>("name"), Strings(l["confluence"] as JArray)))
                .ToList();
            var ancestors = (root["ancestors"] as JArray ?? new JArray()).Cast<JObject>()
                .Select(a => new AncestorDefinition(
                    a.Value<string>("id"),
                    a.Value<string>("name"),
                    a.Value<string>("lineageId"),
                    a.Value<bool?>("famed") ?? false,
                    a.Value<bool?>("daiso") ?? false,
                    a.Value<string>("sire"),
                    a.Value<string>("dam"),
                    Numbers(a["resonance"] as JObject)))
                .ToList();
            var famous = (root["famousTrees"] as JArray ?? new JArray()).Cast<JObject>().Select(ParseFamous).ToList();
            var pairs = (root["hiddenPairs"] as JArray ?? new JArray()).Cast<JObject>()
                .Select(p => new HiddenPairDefinition(p.Value<string>("id"), p.Value<string>("name"), p.Value<string>("a"), p.Value<string>("b"), Numbers(p["effect"] as JObject)))
                .ToList();
            var starters = (root["starters"] as JArray ?? new JArray()).Cast<JObject>()
                .Select(s => new StarterPedigree(s.Value<string>("speciesId"), s.Value<string>("lineageId"), s.Value<string>("sire"), s.Value<string>("dam")))
                .ToList();

            var catalog = new PedigreeCatalog(lineages, ancestors, famous, pairs, starters);
            Validate(catalog);
            return catalog;
        }

        private static FamousTreeDefinition ParseFamous(JObject f)
        {
            var s = (f["stats"] as JArray)?.Select(v => v.Value<int>()).ToArray() ?? throw new FormatException("名木の stats がありません。");
            var fu = (f["furnace"] as JArray)?.Select(v => v.Value<int>()).ToArray() ?? throw new FormatException("名木の furnace がありません。");
            if (s.Length != 6 || fu.Length != 5) throw new FormatException($"名木 {f.Value<string>("id")} の stats / furnace の数が不正です。");
            var factors = (f["factors"] as JArray ?? new JArray())
                .Select(x => new GeneFactor(((JArray)x)[0].Value<string>(), ((JArray)x)[1].Value<int>(), acquired: false))
                .ToList();
            var unlock = f["unlock"] as JObject ?? new JObject();
            return new FamousTreeDefinition(
                f.Value<string>("id"),
                f.Value<string>("name"),
                f.Value<string>("speciesId"),
                f.Value<string>("lineageId"),
                f.Value<string>("sire"),
                f.Value<string>("dam"),
                new CharacterStats(s[0], s[1], s[2], s[3], s[4], s[5]),
                new FurnaceStats(fu[0], fu[1], fu[2], fu[3], fu[4]),
                Enum.TryParse(f.Value<string>("growthType"), out GrowthType g) ? g : GrowthType.Normal,
                Enum.TryParse(f.Value<string>("personality"), out Personality p) ? p : Personality.Normal,
                factors,
                f.Value<int?>("rent") ?? 0,
                Enum.TryParse(unlock.Value<string>("type"), out FamousUnlockType type) ? type : FamousUnlockType.Initial,
                unlock.Value<string>("tournamentId"),
                unlock.Value<int?>("grade") ?? 0);
        }

        /// <summary>系譜のつながり（sire / dam・葉統）が定義済みの id を指しているかを読込時に確かめる。</summary>
        private static void Validate(PedigreeCatalog c)
        {
            var errors = new List<string>();
            void Ref(string owner, string id)
            {
                if (id != null && c.Entry(id) == null) errors.Add($"{owner} → {id}");
            }

            void Line(string owner, string id)
            {
                if (id != null && c.Lineage(id) == null) errors.Add($"{owner} の葉統 {id}");
            }

            foreach (var a in c.Ancestors)
            {
                Ref(a.Id, a.Sire);
                Ref(a.Id, a.Dam);
                Line(a.Id, a.LineageId);
            }

            foreach (var f in c.FamousTrees)
            {
                Ref(f.Id, f.Sire);
                Ref(f.Id, f.Dam);
                Line(f.Id, f.LineageId);
            }

            foreach (var p in c.HiddenPairs)
            {
                Ref(p.Id, p.A);
                Ref(p.Id, p.B);
            }

            foreach (var s in c.Starters)
            {
                Ref(s.SpeciesId, s.Sire);
                Ref(s.SpeciesId, s.Dam);
                Line(s.SpeciesId, s.LineageId);
            }

            if (errors.Count > 0) throw new FormatException("pedigree.json の参照が見つかりません: " + string.Join(", ", errors));
        }

        private static IReadOnlyList<string> Strings(JArray array) => array?.Select(v => v.Value<string>()).ToList() ?? new List<string>();

        private static IReadOnlyDictionary<string, double> Numbers(JObject obj)
        {
            var dict = new Dictionary<string, double>();
            if (obj == null) return dict;
            foreach (var p in obj.Properties()) dict[p.Name] = p.Value.Value<double>();
            return dict;
        }
    }

    public sealed class JsonPedigreeCatalogRepository : IPedigreeCatalogRepository
    {
        private readonly string _json;
        private PedigreeCatalog _cache;

        public JsonPedigreeCatalogRepository(string json)
        {
            _json = json;
        }

        public PedigreeCatalog Load() => _cache ?? (_cache = JsonPedigreeParser.Parse(_json));
    }
}
