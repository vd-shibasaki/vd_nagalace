using System;
using System.Collections.Generic;
using NagaRace.Application.Race;
using NagaRace.Domain.Race;
using Newtonsoft.Json.Linq;

namespace NagaRace.Infrastructure.Data
{
    /// <summary>コース JSON → <see cref="RaceCourse"/>（検証・進捗計算込み）。</summary>
    public static class JsonCourseParser
    {
        private static readonly Dictionary<string, SegmentTags> TagNames = new Dictionary<string, SegmentTags>(StringComparer.OrdinalIgnoreCase)
        {
            { "calm", SegmentTags.Calm },
            { "rapid", SegmentTags.Rapid },
            { "whirlpool", SegmentTags.Whirlpool },
            { "narrow", SegmentTags.Narrow },
            { "waterfall", SegmentTags.Waterfall },
            { "mud", SegmentTags.Mud },
            { "shortcut", SegmentTags.Shortcut },
            { "collision_heavy", SegmentTags.CollisionHeavy },
        };

        public static RaceCourse Parse(string json)
        {
            var root = JObject.Parse(json);
            string id = Required<string>(root, "id", "course");
            string name = root.Value<string>("name") ?? id;
            var segmentsToken = root["segments"] as JArray ?? throw new FormatException($"コース {id}: segments がありません。");

            var segments = new List<FlowSegment>();
            foreach (var token in segmentsToken)
            {
                var s = (JObject)token;
                string segmentId = Required<string>(s, "id", id);
                var next = new List<string>();
                foreach (var n in s["next"] as JArray ?? new JArray())
                {
                    next.Add(n.Value<string>());
                }

                segments.Add(new FlowSegment(
                    segmentId,
                    Required<double>(s, "length", segmentId),
                    Required<double>(s, "baseFlowSpeed", segmentId),
                    s.Value<double?>("waterDepth") ?? 0.4,
                    s.Value<double?>("roughness") ?? 0.0,
                    s.Value<int?>("danger") ?? 1,
                    s.Value<double?>("width") ?? 12.0,
                    ParseTags(s["tags"] as JArray, segmentId),
                    next,
                    ParseZone(s.Value<string>("furnaceZone"), segmentId),
                    ParseFlow(s["flow"] as JObject),
                    s.Value<string>("name")));
            }

            double[] target = null;
            if (root["targetDurationSeconds"] is JArray targetArray && targetArray.Count == 2)
            {
                target = new[] { targetArray[0].Value<double>(), targetArray[1].Value<double>() };
            }

            // 【Q-39】実在の川をおおまかに手で描いた中心線（見た目だけに使う）
            var path = ReadPath(root["path"]);
            // 【2026-11-27】スタートの手前（上流）とゴールの先（下流）の川。実在の川から作ったときは出典も入る（tools/fetch_river_paths.py）
            return RaceCourse.Build(id, name, segments, target, path)
                .WithSurroundings(ReadPath(root["pathBefore"]), ReadPath(root["pathAfter"]), root.Value<string>("pathSource"));
        }

        private static List<CoursePathPoint> ReadPath(JToken token)
        {
            var path = new List<CoursePathPoint>();
            foreach (var p in token as JArray ?? new JArray())
            {
                if (p is JArray xz && xz.Count == 2) path.Add(new CoursePathPoint(xz[0].Value<double>(), xz[1].Value<double>()));
            }

            return path;
        }

        /// <summary>【Q-17】流れの地図。省略時は平らな流れ。</summary>
        private static FlowProfile ParseFlow(JObject flow)
        {
            if (flow == null) return FlowProfile.Flat;
            double coreStart = 0, coreEnd = 0;
            if (flow["core"] is JArray core && core.Count == 2)
            {
                coreStart = core[0].Value<double>();
                coreEnd = core[1].Value<double>();
            }

            var whirlpools = new List<Whirlpool>();
            foreach (var w in flow["whirlpools"] as JArray ?? new JArray())
            {
                whirlpools.Add(new Whirlpool(
                    w.Value<double>("lateral"),
                    w.Value<double?>("radius") ?? 0.3,
                    w.Value<double?>("from") ?? 0.0,
                    w.Value<double?>("to") ?? 1.0,
                    w.Value<double?>("strength") ?? 0.5));
            }

            var rocks = new List<Rock>();
            foreach (var r in flow["rocks"] as JArray ?? new JArray())
            {
                rocks.Add(new Rock(
                    r.Value<double>("lateral"),
                    r.Value<double?>("width") ?? 1.5,
                    r.Value<double>("at"),
                    r.Value<double?>("length") ?? 3.0));
            }

            // 加速の帯（04 §5.2）
            var boosts = new List<BoostPad>();
            foreach (var b in flow["boosts"] as JArray ?? new JArray())
            {
                boosts.Add(new BoostPad(
                    b.Value<double>("lateral"),
                    b.Value<double?>("width") ?? 1.6,
                    b.Value<double>("at"),
                    b.Value<double?>("length") ?? 6.0));
            }

            // 流木・水草（04 §5.2）
            var hazards = new List<Hazard>();
            foreach (var h in flow["hazards"] as JArray ?? new JArray())
            {
                string kindName = h.Value<string>("kind") ?? "log";
                if (!Enum.TryParse(kindName, ignoreCase: true, out HazardKind kind)) throw new FormatException($"未知の邪魔物 '{kindName}'");
                hazards.Add(new Hazard(
                    kind,
                    h.Value<double>("lateral"),
                    h.Value<double?>("width") ?? (kind == HazardKind.Weed ? 3.0 : kind == HazardKind.Mud ? 3.4 : kind == HazardKind.Blossom ? 1.8 : 2.2),
                    h.Value<double>("at"),
                    h.Value<double?>("length") ?? (kind == HazardKind.Weed ? 8.0 : kind == HazardKind.Mud ? 7.0 : kind == HazardKind.Blossom ? 1.8 : 1.2)));
            }

            return new FlowProfile(
                coreStart,
                coreEnd,
                flow.Value<double?>("coreWidth") ?? 0.45,
                flow.Value<double?>("coreBoost") ?? 0.08,
                flow.Value<double?>("bankWidth") ?? 0.3,
                flow.Value<double?>("bankSlow") ?? 0.15,
                whirlpools,
                rocks,
                boosts,
                hazards);
        }

        private static FurnaceZone ParseZone(string value, string segmentId)
        {
            if (string.IsNullOrEmpty(value)) return FurnaceZone.Normal;
            if (Enum.TryParse(value, ignoreCase: true, out FurnaceZone zone)) return zone;
            throw new FormatException($"Segment {segmentId}: 未知の furnaceZone '{value}'");
        }

        private static SegmentTags ParseTags(JArray tags, string segmentId)
        {
            var result = SegmentTags.None;
            if (tags == null) return result;
            foreach (var t in tags)
            {
                string tagName = t.Value<string>();
                if (!TagNames.TryGetValue(tagName, out var tag))
                {
                    throw new FormatException($"Segment {segmentId}: 未知のタグ '{tagName}'");
                }

                result |= tag;
            }

            return result;
        }

        private static T Required<T>(JObject obj, string key, string context)
        {
            var token = obj[key];
            if (token == null || token.Type == JTokenType.Null)
            {
                throw new FormatException($"{context}: '{key}' がありません。");
            }

            return token.Value<T>();
        }
    }

    /// <summary>JSON 文字列群から読み込むコースリポジトリ。</summary>
    public sealed class JsonCourseRepository : ICourseRepository
    {
        private readonly Dictionary<string, RaceCourse> _courses = new Dictionary<string, RaceCourse>();

        public JsonCourseRepository(IEnumerable<string> jsons)
        {
            foreach (var json in jsons)
            {
                var course = JsonCourseParser.Parse(json);
                _courses[course.Id] = course;
            }
        }

        public IEnumerable<string> Ids => _courses.Keys;

        public RaceCourse Get(string courseId)
        {
            if (!_courses.TryGetValue(courseId, out var course))
            {
                throw new KeyNotFoundException($"コース '{courseId}' がありません。");
            }

            return course;
        }
    }
}
