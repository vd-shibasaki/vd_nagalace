using System;
using System.Collections.Generic;
using NagaRace.Application.Game;
using NagaRace.Domain.Tournament;
using Newtonsoft.Json.Linq;

namespace NagaRace.Infrastructure.Data
{
    /// <summary>tournaments.json → <see cref="TournamentCatalog"/>。</summary>
    public static class JsonTournamentParser
    {
        private static IReadOnlyList<NagaRace.Domain.Characters.GrowthPhase> ParsePhases(JArray array)
        {
            var list = new List<NagaRace.Domain.Characters.GrowthPhase>();
            if (array == null) return list;
            foreach (var token in array)
            {
                if (!Enum.TryParse(token.Value<string>(), out NagaRace.Domain.Characters.GrowthPhase phase)) throw new FormatException($"成長フェーズ '{token}' がありません。");
                list.Add(phase);
            }

            return list;
        }

        /// <summary>【2026-11-27】時間帯（Day / Morning / Evening / Night）。書いてなければ昼。</summary>
        private static TimeOfDay ParseTimeOfDay(string value, string id)
        {
            if (string.IsNullOrEmpty(value)) return TimeOfDay.Day;
            if (!Enum.TryParse(value, out TimeOfDay time)) throw new FormatException($"{id}: 未知の時間帯 '{value}'");
            return time;
        }

        public static TournamentCatalog Parse(string json)
        {
            var root = JObject.Parse(json);
            var list = new List<TournamentDefinition>();
            foreach (var token in root["tournaments"] as JArray ?? throw new FormatException("tournaments がありません。"))
            {
                var t = (JObject)token;
                list.Add(new TournamentDefinition(
                    t.Value<string>("id"),
                    t.Value<string>("name"),
                    t.Value<int>("grade"),
                    t.Value<string>("courseId"),
                    t.Value<int?>("npcStatOffset") ?? 0,
                    t.Value<int?>("prize") ?? 0,
                    ParsePhases(t["phases"] as JArray),
                    t.Value<bool?>("oncePerLife") ?? false,
                    ParseTimeOfDay(t.Value<string>("timeOfDay"), t.Value<string>("id"))));
            }

            var schedule = root["schedule"] as JObject ?? throw new FormatException("schedule がありません。");
            var weekly = new List<IReadOnlyList<string>>();
            foreach (var week in schedule["weekly"] as JArray ?? new JArray())
            {
                var ids = new List<string>();
                foreach (var id in (JArray)week) ids.Add(id.Value<string>());
                weekly.Add(ids);
            }

            var catalog = new TournamentCatalog(list, schedule.Value<int>("raceDayOfWeek"), weekly);
            foreach (var week in weekly)
            {
                foreach (var id in week) catalog.Get(id); // 未定義の大会を読込時に検出する
            }

            return catalog;
        }
    }

    public sealed class JsonTournamentCatalogRepository : ITournamentCatalogRepository
    {
        private readonly string _json;
        private TournamentCatalog _cache;

        public JsonTournamentCatalogRepository(string json)
        {
            _json = json;
        }

        public TournamentCatalog Load() => _cache ?? (_cache = JsonTournamentParser.Parse(_json));
    }
}
