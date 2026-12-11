using System.Collections.Generic;
using NagaRace.Domain.Race;
using NagaRace.Presentation.Race;
using UnityEngine;

namespace NagaRace.Presentation.Environment
{
    /// <summary>区間ごとの見せ場の種類（art_reference のコース資料: 鳥居・村・水車・滝）。</summary>
    internal enum Showpiece
    {
        Torii,
        Village,
        WaterWheel,
        Waterfall,
    }

    /// <summary>岸の水ぎわの岩（水面の泡の輪と、岩のモデルの両方が同じ答えを使う）。Meters は川の中心からの横位置（符号つき）。</summary>
    internal readonly struct EdgeRock
    {
        public EdgeRock(FlowSegment segment, double offset, float meters, float radius, float height)
        {
            Segment = segment;
            Offset = offset;
            Meters = meters;
            Radius = radius;
            Height = height;
        }

        public FlowSegment Segment { get; }
        public double Offset { get; }
        public float Meters { get; }
        public float Radius { get; }
        public float Height { get; }
    }

    /// <summary>
    /// 岸の作りの計画（テーマ・石垣を置く所・水ぎわの岩・民家・見せ場の場所）。水面（岸の泡）と岸の小物の両方が同じ答えを使う。
    /// コース id から決まる乱数だけで決めるので、同じコースなら同じ景色になる。
    /// </summary>
    internal sealed class BankPlan
    {
        /// <summary>石垣のモデルの原点を置く横位置（川幅の端から外へ）。</summary>
        public const float WallExtra = 0.55f;

        private readonly RaceCourseGeometry _geometry;
        private readonly Dictionary<int, int> _nodeDegree = new Dictionary<int, int>();
        private readonly List<(FlowSegment segment, double from, double to, float side)> _reserved = new List<(FlowSegment, double, double, float)>();
        private readonly Dictionary<FlowSegment, List<EdgeRock>> _rocksBySegment = new Dictionary<FlowSegment, List<EdgeRock>>();

        public readonly List<(FlowSegment segment, double offset, float side, Showpiece kind)> Showpieces = new List<(FlowSegment, double, float, Showpiece)>();
        public readonly List<EdgeRock> EdgeRocks = new List<EdgeRock>();
        /// <summary>滝のコースの崖の滝（区間・位置・岸・大きさ）。</summary>
        public readonly List<(FlowSegment segment, double offset, float side, float scale)> BankFalls = new List<(FlowSegment, double, float, float)>();
        /// <summary>里の民家を置く所（川に面した1列目）。</summary>
        public readonly List<(FlowSegment segment, double offset, float side)> Houses = new List<(FlowSegment, double, float)>();

        public BankPlan(RaceCourseGeometry geometry, int seed)
        {
            _geometry = geometry;
            var course = geometry.Course;
            Theme = CourseThemes.Of(course);
            foreach (var segment in course.Segments)
            {
                _nodeDegree[segment.StartNode] = _nodeDegree.TryGetValue(segment.StartNode, out int a0) ? a0 + 1 : 1;
                _nodeDegree[segment.EndNode] = _nodeDegree.TryGetValue(segment.EndNode, out int a1) ? a1 + 1 : 1;
            }

            // 見せ場: スタート・ゴール以外の長い区間に1つずつ。種類はテーマから順に
            var random = new System.Random(seed ^ 0x2f1a);
            Showpiece[] kinds;
            switch (Theme)
            {
                case CourseTheme.Village: kinds = new[] { Showpiece.WaterWheel, Showpiece.Village, Showpiece.Torii, Showpiece.Village }; break;
                case CourseTheme.Rapids: kinds = new[] { Showpiece.Waterfall, Showpiece.Torii, Showpiece.Waterfall }; break;
                case CourseTheme.Town: kinds = new[] { Showpiece.Village, Showpiece.Torii, Showpiece.Village, Showpiece.WaterWheel }; break;
                case CourseTheme.Riverbed: kinds = new[] { Showpiece.Torii, Showpiece.Village }; break;
                case CourseTheme.Bamboo: kinds = new[] { Showpiece.Torii, Showpiece.WaterWheel, Showpiece.Torii, Showpiece.Village }; break;
                default: kinds = new[] { Showpiece.Waterfall, Showpiece.Torii }; break;
            }
            int kind = random.Next(kinds.Length);
            foreach (var segment in course.Segments)
            {
                if (segment == course.StartSegment || segment == course.GoalSegment || segment.Length < 90) continue;
                var piece = kinds[kind++ % kinds.Length];
                if (CourseThemes.Rocky(Theme, segment) && (piece == Showpiece.Village || piece == Showpiece.WaterWheel)) piece = Showpiece.Waterfall;
                double at = segment.Length * (0.35 + random.NextDouble() * 0.3);
                float side = random.NextDouble() < 0.5 ? -1f : 1f;
                Showpieces.Add((segment, at, side, piece));
                // 水車と滝は水際まで来るので、そこには石垣・岩を置かない
                if (piece == Showpiece.WaterWheel || piece == Showpiece.Waterfall) _reserved.Add((segment, at - 7, at + 7, side));
            }

            // 滝のコースは、崖の滝を両岸に交互に（参考画像の、いくつもの滝が流れ落ちる最終コース）
            if (Theme == CourseTheme.Falls && EnvironmentArt.Has("cliff_falls"))
            {
                float fallSide = 1f;
                foreach (var segment in course.Segments)
                {
                    if (!CourseThemes.Rocky(Theme, segment)) continue;
                    for (double offset = 30 + random.NextDouble() * 20; offset < segment.Length - 25; offset += 48 + random.NextDouble() * 30)
                    {
                        fallSide = -fallSide;
                        if (NearJunction(segment, offset, 25) || Reserved(segment, offset, fallSide)) continue;
                        _reserved.Add((segment, offset - 8, offset + 8, fallSide));
                        BankFalls.Add((segment, offset, fallSide, 1.3f + (float)random.NextDouble() * 0.6f));
                    }
                }
            }

            PlanHouses(random);
            PlanEdgeRocks(random);
        }

        public CourseTheme Theme { get; }

        /// <summary>丘の高さの倍率（滝のコースは深い谷、急流は山あい）。</summary>
        public float Hills
        {
            get
            {
                switch (Theme)
                {
                    case CourseTheme.Falls: return 1.7f;
                    case CourseTheme.Rapids: return 1.3f;
                    case CourseTheme.Bamboo: return 1.25f;
                    case CourseTheme.Town: return 0.7f;
                    case CourseTheme.Riverbed: return 0.5f;
                    default: return 1f;
                }
            }
        }

        public bool NearJunction(FlowSegment segment, double offset, double margin = 14)
        {
            return (offset < margin && _nodeDegree[segment.StartNode] > 2) || (offset > segment.Length - margin && _nodeDegree[segment.EndNode] > 2);
        }

        public bool Reserved(FlowSegment segment, double offset, float side)
        {
            foreach (var r in _reserved)
            {
                if (r.segment == segment && r.side == side && offset > r.from && offset < r.to) return true;
            }

            return false;
        }

        /// <summary>スタート・ゴールのにぎやかな所（どのテーマでも石垣と民家）。</summary>
        public bool Festive(FlowSegment segment, double offset)
        {
            var course = _geometry.Course;
            return (segment == course.StartSegment && offset < 90) || (segment == course.GoalSegment && offset > segment.Length - 130);
        }

        public bool Walled(FlowSegment segment, double offset, float side)
        {
            if (!EnvironmentArt.Has("bank_wall_high") && !EnvironmentArt.Has("bank_wall")) return false;
            // 分かれ道・合流のそばは、となりの水路をふさがないように置かない
            if (NearJunction(segment, offset)) return false;
            if (Reserved(segment, offset, side)) return false;
            if (Festive(segment, offset)) return true;
            if (CourseThemes.Rocky(Theme, segment) || segment.HasTag(SegmentTags.Whirlpool)) return false;
            // 城下町は切れ目なく石垣、河川敷は石垣なし（草の土手と小石の河原）
            if (Theme == CourseTheme.Town) return true;
            if (Theme == CourseTheme.Riverbed) return false;
            // 里の川はほとんど石垣。ところどころ岩の岸にして単調にしない。竹林は半分ほど
            float n = Mathf.PerlinNoise((float)offset * 0.011f + side * 17.3f + segment.StartNode * 3.1f, 5.3f + segment.EndNode * 1.7f);
            return n > (Theme == CourseTheme.Bamboo ? 0.5f : 0.2f);
        }

        /// <summary>石垣の土手の上の高さ（水面から）。石垣が無い・土手の外なら null。</summary>
        public float? FillHeight(FlowSegment segment, double offset, float side, float extra)
        {
            if (!Walled(segment, offset, side)) return null;
            float x = extra - WallExtra;
            if (x < 0.3f || x > 3.4f) return null;
            return TerrainStyle.BankTop;
        }

        /// <summary>水面の岸の泡の線の位置（川幅の端から外へ m）。石垣の足元か、岩の岸の水際。</summary>
        public float ShoreLine(FlowSegment segment, double offset, float side) => Walled(segment, offset, side) ? -0.12f : 0.25f;

        /// <summary>この区間の水ぎわの岩（泡の輪を水面に描くため）。</summary>
        public IReadOnlyList<EdgeRock> RocksOf(FlowSegment segment) => _rocksBySegment.TryGetValue(segment, out var list) ? list : (IReadOnlyList<EdgeRock>)System.Array.Empty<EdgeRock>();

        /// <summary>この所の近くに民家があるか（木で家を隠さないように）。</summary>
        public bool NearHouse(FlowSegment segment, double offset, float side, double range)
        {
            foreach (var h in Houses)
            {
                if (h.segment == segment && h.side == side && System.Math.Abs(h.offset - offset) < range) return true;
            }

            return false;
        }

        private void PlanHouses(System.Random random)
        {
            foreach (var segment in _geometry.Course.Segments)
            {
                // 河川敷は、スタート・ゴールのそばだけ（岩場と同じ）
                bool village = !CourseThemes.Rocky(Theme, segment) && Theme != CourseTheme.Riverbed;
                // 城下町は家がぎっしり、竹林はまばら
                double gap = Theme == CourseTheme.Town ? 16 : 28;
                double skip = Theme == CourseTheme.Town ? 0.1 : Theme == CourseTheme.Bamboo ? 0.7 : 0.45;
                for (double offset = 14 + random.NextDouble() * 10; offset < segment.Length - 12; offset += gap + random.NextDouble() * gap * 0.9)
                {
                    if (NearJunction(segment, offset, 20)) continue;
                    // 岩場のコースは、スタート・ゴールのそばだけ
                    if (!village && !Festive(segment, offset)) continue;
                    if (village && !Festive(segment, offset) && random.NextDouble() < skip) continue;
                    float side = random.NextDouble() < 0.5 ? -1f : 1f;
                    if (Reserved(segment, offset, side)) continue;
                    Houses.Add((segment, offset, side));
                    if (random.NextDouble() < 0.35 && !Reserved(segment, offset, -side)) Houses.Add((segment, offset + 1.5, -side));
                }
            }
        }

        private void PlanEdgeRocks(System.Random random)
        {
            foreach (var segment in _geometry.Course.Segments)
            {
                bool rocky = CourseThemes.Rocky(Theme, segment);
                var list = new List<EdgeRock>();

                void Add(double offset, float side, float r, float intrude)
                {
                    float half = _geometry.WidthAt(segment, offset) / 2f;
                    float meters = side * (half + r - intrude);
                    float h = r * (0.7f + (float)random.NextDouble() * 0.45f);
                    var rock = new EdgeRock(segment, offset, meters, r, h);
                    list.Add(rock);
                    EdgeRocks.Add(rock);
                }

                foreach (float side in new[] { -1f, 1f })
                {
                    double offset = 1.5 + random.NextDouble() * 2;
                    while (offset < segment.Length - 1)
                    {
                        if (Walled(segment, offset, side))
                        {
                            // 石垣の足元にも、ときどき岩
                            if (random.NextDouble() < 0.18 && !NearJunction(segment, offset, 20)) Add(offset, side, 0.6f + (float)random.NextDouble() * 0.5f, 0.45f);
                            offset += 3.0 + random.NextDouble() * 4.0;
                            continue;
                        }

                        if (NearJunction(segment, offset, 20) || Reserved(segment, offset, side))
                        {
                            offset += 2.0;
                            continue;
                        }

                        double step;
                        float r;
                        if (Theme == CourseTheme.Falls && rocky)
                        {
                            // 崖のふもとの岩（崖が水ぎわまで来るので、まばら）
                            step = 3.0 + random.NextDouble() * 3.5;
                            r = 0.8f + (float)random.NextDouble() * 0.9f;
                        }
                        else if (rocky)
                        {
                            // 岩場の急流: 大きな岩がぎっしり
                            step = 1.6 + random.NextDouble() * 1.6;
                            r = 1.0f + (float)random.NextDouble() * 1.4f;
                        }
                        else if (Theme == CourseTheme.Riverbed)
                        {
                            // 河川敷: 小石の河原なので、大きな岩はまばらに
                            step = 7.0 + random.NextDouble() * 6.0;
                            r = 0.5f + (float)random.NextDouble() * 0.5f;
                        }
                        else
                        {
                            step = 2.2 + random.NextDouble() * 2.0;
                            r = 0.7f + (float)random.NextDouble() * 0.8f;
                        }

                        Add(offset, side, r, 0.7f);
                        offset += step;
                    }
                }

                _rocksBySegment[segment] = list;
            }
        }
    }

    /// <summary>
    /// 岸の飾りつけ（石垣と土手の上の柵・のぼり・灯籠、崖、桜並木、区間ごとの見せ場、丘の林、滝の水、回る水車）。
    /// 参考画像の「岸に沿って物がぎっしり並んだ、囲まれた川辺」にするための配置。勝敗には影響しない。
    /// </summary>
    internal static class RiversideDressing
    {
        private static readonly Color[] Cloths =
        {
            new Color(0.88f, 0.24f, 0.18f), new Color(0.98f, 0.95f, 0.88f), new Color(0.3f, 0.62f, 0.38f), new Color(0.95f, 0.62f, 0.2f),
        };

        public delegate float GroundQuery(float x, float z, out float distance);

        /// <summary>高い石垣と、土手の上の柵・のぼり・灯籠・草花（参考画像の、石垣で囲まれた里の川）。</summary>
        public static void BankWalls(RaceCourseGeometry geometry, BankPlan plan, RiverDistance field, System.Random random, System.Func<float, MeshBuilder> chunk,
            System.Func<float, MeshBuilder> detail, Transform parent, Material material)
        {
            string key = EnvironmentArt.Has("bank_wall_high") ? "bank_wall_high" : "bank_wall";
            if (!EnvironmentArt.Has(key)) return;
            // 石垣は数が多いので、40 m ごとに「近い: 石を積んだモデル / 遠い: 軽いモデル」の LODGroup にする
            bool lite = key == "bank_wall_high" && EnvironmentArt.Has("bank_wall_high_lite");
            var lods = new LodChunks();
            float topY = TerrainStyle.BankTop - 0.05f;
            foreach (var segment in geometry.Course.Segments)
            {
                int index = 0;
                for (double offset = 1.8; offset < segment.Length - 1.0; offset += 3.6, index++)
                {
                    float half = geometry.WidthAt(segment, offset) / 2f;
                    var tangent = geometry.Tangent(segment.ProgressAt(offset));
                    foreach (float side in new[] { -1f, 1f })
                    {
                        if (!plan.Walled(segment, offset, side)) continue;
                        var p = geometry.Point(segment, offset, side * (half + BankPlan.WallExtra));
                        // ほかの水路（分岐）の水面にかからない所だけ
                        if (field(p.x, p.z) < 0.3f) continue;
                        var outer = geometry.Point(segment, offset, side * (half + 2.6f));
                        if (field(outer.x, outer.z) < 1.8f) continue;
                        // モデルは -X が川側。右岸は流れの向き、左岸は逆向きに置く
                        var rotation = EnvironmentArt.Facing(tangent * side);
                        int variant = random.Next(1000);
                        var scale = new Vector3(1f, 0.96f + (float)random.NextDouble() * 0.08f, 0.94f + (float)random.NextDouble() * 0.1f);
                        if (lite)
                        {
                            var (near, far) = lods.Get(p);
                            EnvironmentArt.Place(near, key, variant, p + Vector3.down * 0.08f, rotation, scale);
                            EnvironmentArt.Place(far, "bank_wall_high_lite", variant, p + Vector3.down * 0.08f, rotation, scale);
                        }
                        else EnvironmentArt.Place(chunk(p.z), key, variant, p + Vector3.down * 0.08f, rotation, scale);

                        // 土手の上: 柵（手すり）をところどころ、のぼりと灯籠、草花
                        float fenceNoise = Mathf.PerlinNoise((float)offset * 0.02f + side * 3.7f, segment.StartNode * 1.9f + 0.5f);
                        if (fenceNoise > 0.55f && EnvironmentArt.Has("fence_short"))
                        {
                            var f = geometry.Point(segment, offset, side * (half + 1.3f)) + Vector3.up * topY;
                            EnvironmentArt.Place(detail(f.z), "fence_short", 0, f, EnvironmentArt.Facing(tangent), new Vector3(1f, 1f, 0.95f));
                        }

                        var facing = geometry.Right(segment.ProgressAt(offset)) * -side;
                        if ((index + (side > 0 ? 3 : 0)) % 12 == 0)
                        {
                            var b = geometry.Point(segment, offset + 1.0, side * (half + 1.9f)) + Vector3.up * topY;
                            RiversideProps.Banner(chunk(b.z), b, facing, Cloths[(index / 12 + (side > 0 ? 1 : 0)) % Cloths.Length]);
                        }
                        else if (plan.Theme == CourseTheme.Town && index % 3 == (side > 0 ? 1 : 0))
                        {
                            // 城下町: 石垣の上に赤い提灯が並ぶ
                            var l = geometry.Point(segment, offset - 0.8, side * (half + 1.6f)) + Vector3.up * topY;
                            RiversideProps.Chochin(detail(l.z), l, facing, random);
                        }
                        else if (random.NextDouble() < (plan.Theme == CourseTheme.Bamboo ? 0.16 : 0.05))
                        {
                            var l = geometry.Point(segment, offset - 0.8, side * (half + 2.0f)) + Vector3.up * topY;
                            RiversideProps.Lantern(detail(l.z), l, random);
                        }

                        // 石垣の上の縁の茂み・花（いつも何か咲いている）
                        for (int k = 0; k < 1; k++)
                        {
                            if (random.NextDouble() < 0.35) continue;
                            var g = geometry.Point(segment, offset + (random.NextDouble() - 0.5) * 3.0, side * (half + 1.2f + (float)random.NextDouble() * 1.6f)) + Vector3.up * topY;
                            if (random.NextDouble() < 0.55) NatureProps.Bush(detail(g.z), g, 0.6f + (float)random.NextDouble() * 0.4f, random);
                            else NatureProps.Flowers(detail(g.z), g, random);
                        }
                    }
                }
            }

            lods.Build("BankWalls", parent, material);
        }

        /// <summary>水ぎわの岩（BankPlan.EdgeRocks）。水面の泡の輪と同じ場所に置く。後ろにもう1つ岩を重ねて、岩の岸にする。</summary>
        public static void EdgeBoulders(RaceCourseGeometry geometry, BankPlan plan, System.Random random, System.Func<float, MeshBuilder> chunk, System.Func<float, MeshBuilder> detail)
        {
            foreach (var rock in plan.EdgeRocks)
            {
                var segment = rock.Segment;
                var p = geometry.Point(segment, rock.Offset, rock.Meters);
                var rotation = Quaternion.Euler(((float)random.NextDouble() - 0.5f) * 14f, random.Next(360), ((float)random.NextDouble() - 0.5f) * 14f);
                bool mossy = random.NextDouble() < 0.6;
                // 水面より少し沈めて、水から突き出た岩に見せる
                NatureProps.Rock(chunk(p.z), p + Vector3.up * (rock.Height * 0.35f - 0.35f), new Vector3(rock.Radius, rock.Height, rock.Radius * (0.9f + (float)random.NextDouble() * 0.3f)), rotation, random, mossy);

                if (rock.Radius < 0.9f || plan.Theme == CourseTheme.Falls) continue;
                // 後ろ（岸の上）にもう1つ、上に乗る岩。岸の斜面を岩で埋める
                float side = Mathf.Sign(rock.Meters);
                float back = Mathf.Abs(rock.Meters) + rock.Radius * 0.8f + 0.4f;
                var q = geometry.Point(segment, rock.Offset + (random.NextDouble() - 0.5) * 1.5, side * back);
                float r2 = rock.Radius * (0.8f + (float)random.NextDouble() * 0.4f);
                NatureProps.Rock(chunk(q.z), q + Vector3.up * (TerrainStyle.BankTop * 0.55f), new Vector3(r2, r2 * 0.9f, r2), random, random.NextDouble() < 0.7);
                if (random.NextDouble() < 0.4)
                {
                    // 岩のすき間の草・小さな花
                    var g = geometry.Point(segment, rock.Offset + 1.0, side * (back + 0.6f)) + Vector3.up * (TerrainStyle.BankTop - 0.05f);
                    if (random.NextDouble() < 0.5) NatureProps.Bush(detail(g.z), g, 0.55f + (float)random.NextDouble() * 0.3f, random);
                    else NatureProps.Flowers(detail(g.z), g, random);
                }
            }
        }

        /// <summary>
        /// 崖。岩場の急流は岩の岸の後ろに（art_reference の岩場の急流）、滝のコースは水ぎわから切り立つ（滝・鳥居の最終コース）。
        /// 滝のコースの崖の上には松と桜。
        /// </summary>
        public static void Cliffs(RaceCourseGeometry geometry, BankPlan plan, System.Random random, System.Func<float, MeshBuilder> chunk, GroundQuery ground,
            Transform parent, Material material)
        {
            if (!EnvironmentArt.Has("cliff")) return;
            // 崖も数が多いので、遠い区切りは軽い崖（cliff_lite）に切り替える
            bool lite = EnvironmentArt.Has("cliff_lite");
            var lods = new LodChunks();
            void PlaceCliff(Vector3 at, Quaternion rotation, Vector3 scale)
            {
                int variant = random.Next(1000);
                if (!lite)
                {
                    EnvironmentArt.Place(chunk(at.z), "cliff", variant, at, rotation, scale);
                    return;
                }

                var (near, far) = lods.Get(at);
                EnvironmentArt.Place(near, "cliff", variant, at, rotation, scale);
                EnvironmentArt.Place(far, "cliff_lite", variant, at, rotation, scale);
            }

            foreach (var segment in geometry.Course.Segments)
            {
                if (!CourseThemes.Rocky(plan.Theme, segment)) continue;
                bool falls = plan.Theme == CourseTheme.Falls;
                double step = falls ? 5.4 : 6.0;
                for (double offset = 4 + random.NextDouble() * 2; offset < segment.Length - 4; offset += step)
                {
                    float half = geometry.WidthAt(segment, offset) / 2f;
                    var facingBase = geometry.Right(segment.ProgressAt(offset));
                    foreach (float side in new[] { -1f, 1f })
                    {
                        if (plan.Walled(segment, offset, side) || plan.NearJunction(segment, offset, 22) || plan.Reserved(segment, offset, side)) continue;
                        var facing = facingBase * -side;
                        if (falls)
                        {
                            // 水ぎわから切り立つ高い崖
                            if (random.NextDouble() < 0.12) continue;
                            float s = 1.15f + (float)random.NextDouble() * 0.6f;
                            float ys = 0.95f + (float)random.NextDouble() * 0.5f;
                            float extra = 1.0f + (float)random.NextDouble() * 0.6f;
                            var p = geometry.Point(segment, offset, side * (half + extra));
                            ground(p.x, p.z, out float d);
                            if (d < 0.4f) continue;
                            PlaceCliff(p + Vector3.down * 0.9f,
                                EnvironmentArt.Facing(facing) * Quaternion.Euler(0f, ((float)random.NextDouble() - 0.5f) * 24f, 0f), new Vector3(s, s * ys, s));
                            // 崖の上の木（松が多め、ときどき桜）
                            if (random.NextDouble() < 0.6)
                            {
                                var t = geometry.Point(segment, offset + (random.NextDouble() - 0.5) * 3.0, side * (half + extra + 2.2f * s));
                                float top = p.y + 4.6f * s * ys - 0.9f;
                                var at = new Vector3(t.x, top, t.z);
                                if (random.NextDouble() < 0.65) NatureProps.PineTree(chunk(t.z), at, 1.0f + (float)random.NextDouble() * 0.4f, random);
                                else RiversideProps.CherryTree(chunk(t.z), at, 1.3f + (float)random.NextDouble() * 0.4f, random);
                            }
                        }
                        else
                        {
                            // 岩の岸の後ろ（土手の上）に、ところどころ大きな崖
                            if (random.NextDouble() < 0.45) continue;
                            float s = 0.75f + (float)random.NextDouble() * 0.5f;
                            var p = geometry.Point(segment, offset, side * (half + 3.8f + (float)random.NextDouble() * 1.8f));
                            float y = ground(p.x, p.z, out float d);
                            if (d < 2.6f) continue;
                            PlaceCliff(new Vector3(p.x, y - 0.7f, p.z),
                                EnvironmentArt.Facing(facing) * Quaternion.Euler(0f, ((float)random.NextDouble() - 0.5f) * 30f, 0f), new Vector3(s, s * (0.8f + (float)random.NextDouble() * 0.5f), s));
                        }
                    }
                }
            }

            lods.Build("Cliffs", parent, material);
        }

        /// <summary>
        /// 岸のすぐ外の並木（参考画像の、川に枝を張り出す桜と松）。1列目は土手の縁、2列目は少し奥。民家の前は空ける。
        /// テーマで木の種類の割合を変える（里は桜、急流は松、滝は松と桜）。
        /// </summary>
        public static void BankTrees(RaceCourseGeometry geometry, BankPlan plan, System.Random random, System.Func<float, MeshBuilder> chunk, GroundQuery ground)
        {
            foreach (var segment in geometry.Course.Segments)
            {
                bool rocky = CourseThemes.Rocky(plan.Theme, segment);
                // 滝のコースの崖の所は、崖の上に木を置いている
                if (rocky && plan.Theme == CourseTheme.Falls) continue;
                // 河川敷は木がまばら（広い草の土手を見せる）
                double spacing = plan.Theme == CourseTheme.Riverbed ? 2.4 : 1.0;
                foreach (float side in new[] { -1f, 1f })
                {
                    for (double offset = 2 + random.NextDouble() * 3; offset < segment.Length; offset += (4.2 + random.NextDouble() * 2.8) * spacing)
                    {
                        if (plan.NearJunction(segment, offset, 8)) continue;
                        float half = geometry.WidthAt(segment, offset) / 2f;
                        bool house = plan.NearHouse(segment, offset, side, 5.5);
                        // 1列目（縁）。家の前はたまにだけ
                        if (!house || random.NextDouble() < 0.25)
                        {
                            float extra = (plan.Walled(segment, offset, side) ? 2.6f : rocky ? 3.6f : 3.0f) + (float)random.NextDouble() * 1.4f;
                            Tree(segment, offset, side, half, extra, rocky, true);
                        }

                        // 2列目（奥）
                        if (!house && random.NextDouble() < 0.55) Tree(segment, offset + random.NextDouble() * 2.0, side, half, 6.0f + (float)random.NextDouble() * 3.0f, rocky, false);
                    }
                }
            }

            void Tree(FlowSegment segment, double offset, float side, float half, float extra, bool rocky, bool edge)
            {
                var p = geometry.Point(segment, offset, side * (half + extra));
                float y = ground(p.x, p.z, out float d);
                if (d < extra - 1.5f || d < 1.8f) return;
                var at = new Vector3(p.x, y - 0.05f, p.z);
                double roll = random.NextDouble();
                // 【2026-11-27】城下町は柳、竹林は竹やぶ（どちらも1列目は多め、2列目も手で作る）
                if (!rocky && plan.Theme == CourseTheme.Town && roll < (edge ? 0.5 : 0.3))
                {
                    RiversideProps.Willow(chunk(p.z), at, 1.2f + (float)random.NextDouble() * 0.4f, random);
                    return;
                }

                if (!rocky && plan.Theme == CourseTheme.Bamboo && roll < 0.62)
                {
                    RiversideProps.Bamboo(chunk(p.z), at, 1.1f + (float)random.NextDouble() * 0.5f, random);
                    return;
                }

                double cherry = rocky ? 0.18 : plan.Theme == CourseTheme.Village ? 0.55 : plan.Theme == CourseTheme.Riverbed ? 0.25 : 0.35;
                double pine = rocky ? 0.62 : plan.Theme == CourseTheme.Bamboo ? 0.4 : 0.2;
                if (!edge && EnvironmentArt.Has("tree_lite_green"))
                {
                    // 2列目は1列目の陰になるので、軽い木（約 200 tris）で数をそろえる
                    string lite = roll < cherry ? "tree_lite_cherry" : roll < cherry + pine ? "tree_lite_pine" : "tree_lite_green";
                    float s = (lite == "tree_lite_pine" ? 1.3f : 1.45f) + (float)random.NextDouble() * 0.4f;
                    EnvironmentArt.Place(chunk(p.z), lite, 0, at, EnvironmentArt.RandomYaw(random), new Vector3(s, s * (0.9f + (float)random.NextDouble() * 0.25f), s));
                    return;
                }

                if (roll < cherry) RiversideProps.CherryTree(chunk(p.z), at, (edge ? 1.55f : 1.35f) + (float)random.NextDouble() * 0.55f, random);
                else if (roll < cherry + pine) NatureProps.PineTree(chunk(p.z), at, 1.05f + (float)random.NextDouble() * 0.45f, random);
                else NatureProps.RoundTree(chunk(p.z), at, 1.1f + (float)random.NextDouble() * 0.4f, random);
            }
        }

        /// <summary>里の民家（BankPlan.Houses）。土手の上、川に面して並べる。ときどき奥にもう1軒。</summary>
        public static void Houses(RaceCourseGeometry geometry, BankPlan plan, System.Random random, System.Func<float, MeshBuilder> chunk, GroundQuery ground)
        {
            foreach (var (segment, offset, side) in plan.Houses)
            {
                float half = geometry.WidthAt(segment, offset) / 2f;
                var toRiver = geometry.Right(segment.ProgressAt(offset)) * -side;
                var tangent = geometry.Tangent(segment.ProgressAt(offset));
                float extra = 6.2f + (float)random.NextDouble() * 1.2f;
                var p = geometry.Point(segment, offset, side * (half + extra));
                float y = ground(p.x, p.z, out float d);
                if (d < extra - 2f) continue;
                RiversideProps.House(chunk(p.z), new Vector3(p.x, y, p.z), toRiver + tangent * (float)(random.NextDouble() - 0.5) * 0.3f, 1.1f + (float)random.NextDouble() * 0.25f, random);
                if (random.NextDouble() < 0.3)
                {
                    var q = geometry.Point(segment, offset + 5 + random.NextDouble() * 3, side * (half + 13f + (float)random.NextDouble() * 3f));
                    float qy = ground(q.x, q.z, out float qd);
                    if (qd > 9f) RiversideProps.House(chunk(q.z), new Vector3(q.x, qy, q.z), toRiver, 1.05f + (float)random.NextDouble() * 0.25f, random);
                }

                // 家の脇ののぼり
                if (random.NextDouble() < 0.3)
                {
                    var b = geometry.Point(segment, offset + 3.6, side * (half + 3.4f));
                    float by = ground(b.x, b.z, out _);
                    RiversideProps.Banner(chunk(b.z), new Vector3(b.x, by, b.z), toRiver, Cloths[random.Next(Cloths.Length)]);
                }
            }
        }

        /// <summary>
        /// 川をまたぐ木の橋（参考画像のレース画面。くぐり抜ける橋）。本流（分岐の外）に一定の間隔で。
        /// 滝のコースは、川をまたぐ大きな赤い鳥居も。
        /// </summary>
        public static void Crossings(RaceCourseGeometry geometry, BankPlan plan, System.Random random, System.Func<float, MeshBuilder> chunk, GroundQuery ground)
        {
            var course = geometry.Course;
            double spacing;
            switch (plan.Theme)
            {
                case CourseTheme.Village: spacing = 170; break;
                case CourseTheme.Rapids: spacing = 260; break;
                case CourseTheme.Town: spacing = 115; break;
                case CourseTheme.Riverbed: spacing = 330; break;
                case CourseTheme.Bamboo: spacing = 200; break;
                default: spacing = 210; break;
            }
            double next = 110;
            double travelled = 0;
            int index = 0;
            foreach (var segment in course.Segments)
            {
                bool main = course.IsArticulationNode(segment.StartNode) && course.IsArticulationNode(segment.EndNode);
                for (double offset = 0; offset < segment.Length; offset += 5)
                {
                    double at = travelled + offset;
                    if (at < next) continue;
                    if (!main || offset < 25 || offset > segment.Length - 25 || segment.HasTag(SegmentTags.Waterfall)) continue;
                    if (segment == course.GoalSegment && offset > segment.Length - 60) continue;
                    if (plan.Reserved(segment, offset, -1f) || plan.Reserved(segment, offset, 1f)) continue;
                    next = at + spacing * (0.85 + random.NextDouble() * 0.3);
                    float half = geometry.WidthAt(segment, offset) / 2f;
                    bool torii = plan.Theme == CourseTheme.Falls && index % 2 == 0 && EnvironmentArt.Has("torii");
                    index++;
                    if (torii)
                    {
                        // 川をまたぐ大きな鳥居（柱は両岸の水ぎわ）
                        var center = geometry.Point(segment, offset, 0f);
                        var across = geometry.Right(segment.ProgressAt(offset));
                        float s = (half * 2f + 2.4f) / EnvironmentArt.ToriiWidth;
                        EnvironmentArt.Place(chunk(center.z), "torii", 0, center + Vector3.down * 0.6f, Quaternion.LookRotation(Vector3.Cross(across, Vector3.up), Vector3.up), Vector3.one * s);
                        continue;
                    }

                    var a = geometry.Point(segment, offset, -(half + 2.6f));
                    var c = geometry.Point(segment, offset, half + 2.6f);
                    float ay = ground(a.x, a.z, out float da);
                    float cy = ground(c.x, c.z, out float dc);
                    if (da < 1.5f || dc < 1.5f) continue;
                    a.y = ay;
                    c.y = cy;
                    if (plan.Theme == CourseTheme.Riverbed)
                    {
                        // 河川敷: 川をまたぐ赤い鉄橋（たもとの灯籠・のぼりは置かない）
                        RiversideProps.TrussBridge(chunk((a.z + c.z) / 2f), geometry.Point(segment, offset, -(half + 6f)), geometry.Point(segment, offset, half + 6f), Mathf.Max(ay, cy));
                        continue;
                    }

                    RiversideProps.ArchBridge(chunk((a.z + c.z) / 2f), a, c, 4.6f, 3.4f);
                    // 橋のたもとの灯籠とのぼり
                    foreach (float side in new[] { -1f, 1f })
                    {
                        var foot = geometry.Point(segment, offset + 2.6, side * (half + 2.4f));
                        float fy = ground(foot.x, foot.z, out _);
                        RiversideProps.Lantern(chunk(foot.z), new Vector3(foot.x, fy, foot.z), random);
                        var flag = geometry.Point(segment, offset - 2.8, side * (half + 2.2f));
                        float gy = ground(flag.x, flag.z, out _);
                        RiversideProps.Banner(chunk(flag.z), new Vector3(flag.x, gy, flag.z), geometry.Right(segment.ProgressAt(offset)) * -side, Cloths[index % Cloths.Length]);
                    }
                }

                travelled += segment.Length;
            }
        }

        /// <summary>
        /// 滝のコースの崖の滝（参考画像の、いくつもの滝が流れ落ちる最終コース）。両岸に交互に、間をあけて並べる。
        /// </summary>
        public static void FallsAlongBanks(RaceCourseGeometry geometry, BankPlan plan, System.Func<float, MeshBuilder> chunk, Transform parent, Material water, Material spray)
        {
            foreach (var (segment, offset, side, scale) in plan.BankFalls)
            {
                PlaceWaterfall(geometry, segment, offset, side, scale, chunk, parent, water, spray);
            }
        }

        private static void PlaceWaterfall(RaceCourseGeometry geometry, FlowSegment segment, double at, float side, float scale, System.Func<float, MeshBuilder> chunk, Transform parent,
            Material water, Material spray)
        {
            float half = geometry.WidthAt(segment, at) / 2f;
            var toRiver = geometry.Right(segment.ProgressAt(at)) * -side;
            // 滝つぼ（崖の前 約 2.5 m）が川の縁にかかるよう、崖の前面を岸の少し外に置く
            var foot = geometry.Point(segment, at, side * (half + 0.6f * scale));
            var rotation = EnvironmentArt.Facing(toRiver);
            EnvironmentArt.Place(chunk(foot.z), "cliff_falls", 0, foot + Vector3.down * 0.3f * scale, rotation, Vector3.one * scale);
            AddCascade(parent, water, spray, foot, rotation, scale);
        }

        /// <summary>
        /// 丘を林でおおう（針葉樹・丸い木・桜・紅葉の混ざった林のかたまり）。遠いほど数を間引く。
        /// </summary>
        /// <summary>
        /// 岩場・滝のコースの谷の斜面を林でうめる（崖の上・岩の岸の奥が、がらんとした草地に見えないように）。川に沿って片側ずつ。
        /// </summary>
        public static void ValleyForest(RaceCourseGeometry geometry, BankPlan plan, System.Random random, System.Func<float, MeshBuilder> chunk, GroundQuery ground)
        {
            if (plan.Theme == CourseTheme.Village || plan.Theme == CourseTheme.Town || plan.Theme == CourseTheme.Riverbed || !EnvironmentArt.Has("forest")) return;
            bool bamboo = plan.Theme == CourseTheme.Bamboo;
            foreach (var segment in geometry.Course.Segments)
            {
                for (double offset = random.NextDouble() * 6; offset < segment.Length; offset += 15 + random.NextDouble() * 7)
                {
                    float half = geometry.WidthAt(segment, offset) / 2f;
                    foreach (float side in new[] { -1f, 1f })
                    {
                        if (random.NextDouble() < 0.5) continue;
                        float extra = 11f + (float)random.NextDouble() * 24f;
                        var p = geometry.Point(segment, offset, side * (half + extra));
                        float y = ground(p.x, p.z, out float d);
                        if (d < 9f || TerrainStyle.OnPath(d)) continue;
                        float s = 1.1f + (float)random.NextDouble() * 0.5f;
                        if (bamboo && random.NextDouble() < 0.7)
                        {
                            // 竹林の古都: 谷の斜面は竹やぶ（いくつか寄せて大きなかたまりに）
                            for (int k = 0; k < 3; k++)
                            {
                                var q = p + new Vector3(((float)random.NextDouble() - 0.5f) * 5f, 0f, ((float)random.NextDouble() - 0.5f) * 5f);
                                float qy = ground(q.x, q.z, out _);
                                RiversideProps.Bamboo(chunk(q.z), new Vector3(q.x, qy - 0.1f, q.z), 1.3f + (float)random.NextDouble() * 0.6f, random);
                            }

                            continue;
                        }

                        EnvironmentArt.Place(chunk(p.z), "forest", random.Next(1000), new Vector3(p.x, y - 0.25f, p.z), EnvironmentArt.RandomYaw(random), new Vector3(s, s * (0.95f + (float)random.NextDouble() * 0.3f), s));
                    }
                }
            }
        }

        /// <summary>
        /// 【2026-11-27】河川敷の水ぎわ（小石の河原）と、土手の菜の花畑。石垣がないので、岸を小石と草で見せる。
        /// </summary>
        public static void Riverbed(RaceCourseGeometry geometry, BankPlan plan, System.Random random, System.Func<float, MeshBuilder> detail, GroundQuery ground)
        {
            if (plan.Theme != CourseTheme.Riverbed) return;
            var pebble = new Color(0.78f, 0.76f, 0.7f);
            foreach (var segment in geometry.Course.Segments)
            {
                if (CourseThemes.Rocky(plan.Theme, segment)) continue;
                foreach (float side in new[] { -1f, 1f })
                {
                    for (double offset = random.NextDouble(); offset < segment.Length; offset += 0.9 + random.NextDouble() * 0.6)
                    {
                        if (plan.NearJunction(segment, offset, 10) || plan.Reserved(segment, offset, side)) continue;
                        float half = geometry.WidthAt(segment, offset) / 2f;
                        // 小石: 水ぎわから外へ 4m の帯に、平たい石を散らす
                        for (int k = 0; k < 3; k++)
                        {
                            float extra = 0.2f + (float)random.NextDouble() * 4.2f;
                            var p = geometry.Point(segment, offset + (random.NextDouble() - 0.5), side * (half + extra));
                            float y = ground(p.x, p.z, out float d);
                            if (d < 0.1f) continue;
                            float r = 0.18f + (float)random.NextDouble() * 0.32f;
                            var c = Color.Lerp(pebble, new Color(0.62f, 0.6f, 0.56f), (float)random.NextDouble());
                            detail(p.z).AddBlob(new Vector3(p.x, y + r * 0.15f, p.z), new Vector3(r, r * 0.4f, r * 0.8f), Quaternion.Euler(0f, random.Next(360), 0f), c, Color.Lerp(c, Color.white, 0.25f), 0.12f, random, smooth: true);
                        }

                        // 菜の花: 土手の奥（8〜22m）に黄色いかたまり
                        if (random.NextDouble() < 0.22)
                        {
                            float extra = 8f + (float)random.NextDouble() * 14f;
                            var q = geometry.Point(segment, offset, side * (half + extra));
                            float qy = ground(q.x, q.z, out float qd);
                            if (qd > 6f && !TerrainStyle.OnPath(qd)) NatureProps.RapeBlossoms(detail(q.z), new Vector3(q.x, qy, q.z), random);
                        }
                    }
                }
            }
        }

        public static void Forests(RiverBounds bounds, System.Random random, System.Func<float, MeshBuilder> chunk, GroundQuery ground)
        {
            if (!EnvironmentArt.Has("forest")) return;
            float area = (bounds.MaxX - bounds.MinX) * (bounds.MaxZ - bounds.MinZ);
            int attempts = Mathf.Min(6000, Mathf.RoundToInt(area / 60f));
            for (int i = 0; i < attempts; i++)
            {
                float x = Mathf.Lerp(bounds.MinX, bounds.MaxX, (float)random.NextDouble());
                float z = Mathf.Lerp(bounds.MinZ, bounds.MaxZ, (float)random.NextDouble());
                float y = ground(x, z, out float d);
                if (d < 16f || TerrainStyle.OnPath(d)) continue;
                // 林の濃さ（まとまって出る）。遠くは間引く（どうせ霞むので、描画を軽く）
                float density = Mathf.PerlinNoise(x * 0.016f + 90f, z * 0.016f + 37f);
                float keep = (density - 0.1f) * 2.2f;
                if (random.NextDouble() > keep) continue;
                if (d > 34f) continue;
                float s = 1.1f + (float)random.NextDouble() * 0.6f;
                EnvironmentArt.Place(chunk(z), "forest", random.Next(1000), new Vector3(x, y - 0.25f, z), EnvironmentArt.RandomYaw(random), new Vector3(s, s * (0.9f + (float)random.NextDouble() * 0.3f), s));
            }

            // 遠くの斜面は、林のこずえの塊（丘のモデルを低くつぶしたもの）でまとめておおう。1つで林のかたまり数十個ぶんを軽く描ける
            if (!EnvironmentArt.Has("canopy")) return;
            int canopies = Mathf.Min(1500, Mathf.RoundToInt(area / 1400f));
            for (int i = 0; i < canopies; i++)
            {
                float x = Mathf.Lerp(bounds.MinX, bounds.MaxX, (float)random.NextDouble());
                float z = Mathf.Lerp(bounds.MinZ, bounds.MaxZ, (float)random.NextDouble());
                float y = ground(x, z, out float d);
                if (d < 44f) continue;
                float density = Mathf.PerlinNoise(x * 0.016f + 90f, z * 0.016f + 37f);
                if (random.NextDouble() > (density - 0.2f) * 2.2f) continue;
                float w = 13f + (float)random.NextDouble() * 13f;
                float h = 5f + (float)random.NextDouble() * 4f;
                EnvironmentArt.Place(chunk(z), "canopy", random.Next(1000), new Vector3(x, y - h * 0.4f, z), EnvironmentArt.RandomYaw(random), new Vector3(w, h, w * (0.75f + (float)random.NextDouble() * 0.3f)));
            }
        }

        /// <summary>遠くの1本の木（軽いモデル）。種類はランダム。モデルが無ければ false。</summary>
        public static bool LiteTree(MeshBuilder b, Vector3 ground, float scale, System.Random random)
        {
            if (!EnvironmentArt.Has("tree_lite_green")) return false;
            double roll = random.NextDouble();
            string key = roll < 0.4 ? "tree_lite_pine" : roll < 0.75 ? "tree_lite_green" : roll < 0.9 ? "tree_lite_cherry" : "tree_lite_autumn";
            return EnvironmentArt.Place(b, key, 0, ground, EnvironmentArt.RandomYaw(random), Vector3.one * scale * (0.9f + (float)random.NextDouble() * 0.4f));
        }

        /// <summary>区間ごとの見せ場（鳥居・村・水車・滝）。</summary>
        public static void Showpieces(RaceCourseGeometry geometry, BankPlan plan, System.Random random, System.Func<float, MeshBuilder> chunk, GroundQuery ground,
            Transform parent, Material terrain, Material water)
        {
            foreach (var (segment, at, side, kind) in plan.Showpieces)
            {
                double progress = segment.ProgressAt(at);
                var tangent = geometry.Tangent(progress);
                var toRiver = geometry.Right(progress) * -side;
                float half = geometry.WidthAt(segment, at) / 2f;

                Vector3 Bank(double offset, float extra)
                {
                    offset = System.Math.Max(0, System.Math.Min(segment.Length, offset));
                    var p = geometry.Point(segment, offset, side * (half + extra));
                    float y = ground(p.x, p.z, out _);
                    float? fill = plan.FillHeight(segment, offset, side, extra);
                    if (fill.HasValue) y = Mathf.Max(y, p.y + fill.Value);
                    return new Vector3(p.x, y, p.z);
                }

                switch (kind)
                {
                    case Showpiece.Torii:
                    {
                        var g = Bank(at, 9f);
                        RiversideProps.Torii(chunk(g.z), g, tangent, 5.2f, 5.6f);
                        foreach (float s in new[] { -1f, 1f })
                        {
                            var l = g + tangent.normalized * 5.0f * s;
                            l.y = ground(l.x, l.z, out _);
                            RiversideProps.Lantern(chunk(l.z), l, random);
                            var b = Bank(at + s * 7.5, 6.2f);
                            RiversideProps.Banner(chunk(b.z), b, toRiver, Cloths[s > 0 ? 0 : 3]);
                        }

                        break;
                    }

                    case Showpiece.Village:
                    {
                        for (int i = 0; i < 5; i++)
                        {
                            // 里のまとまり（土手の上の1列目と、その奥）
                            var h = Bank(at - 18 + i * 9 + random.NextDouble() * 3, (i % 2 == 0 ? 6.6f : 13f) + (float)random.NextDouble() * 1.5f);
                            RiversideProps.House(chunk(h.z), h, toRiver + tangent * (float)(random.NextDouble() - 0.5) * 0.4f, 1.1f + (float)random.NextDouble() * 0.25f, random);
                        }

                        for (int i = 0; i < 4; i++)
                        {
                            var b = Bank(at - 15 + i * 10, 3.4f);
                            RiversideProps.Banner(chunk(b.z), b, toRiver, Cloths[i % Cloths.Length]);
                        }

                        break;
                    }

                    case Showpiece.WaterWheel:
                    {
                        // 岸の段の前（水ぎわ）で回る。下半分は水につかる
                        var axle = geometry.Point(segment, at, side * (half + 0.15f));
                        axle.y += 1.4f;
                        var across = geometry.Right(progress) * side;
                        // 回すので、まとめたメッシュとは別のオブジェクトにする（見た目だけ）
                        var wheel = SpawnModel("waterwheel", parent, terrain, axle, Quaternion.LookRotation(Vector3.Cross(across, Vector3.up), Vector3.up), Vector3.one);
                        if (wheel != null) wheel.AddComponent<Spin>().Configure(Vector3.right, -28f * side);
                        else RiversideProps.WaterWheel(chunk(axle.z), axle, across, 2.3f);
                        var house = Bank(at + 1.5, 5.6f);
                        RiversideProps.House(chunk(house.z), house, toRiver, 1.2f, random);
                        break;
                    }

                    case Showpiece.Waterfall:
                    {
                        if (!EnvironmentArt.Has("cliff_falls")) break;
                        // 滝のコースは大きな滝、岩場の急流は岩の間の小さな滝
                        PlaceWaterfall(geometry, segment, at, side, plan.Theme == CourseTheme.Falls ? 1.7f : 1.0f, chunk, parent, water, terrain);
                        break;
                    }
                }
            }
        }

        /// <summary>モデルを、まとめたメッシュとは別の GameObject として置く（動かしたい物用）。モデルが無ければ null。</summary>
        public static GameObject SpawnModel(string key, Transform parent, Material material, Vector3 position, Quaternion rotation, Vector3 scale)
        {
            var mesh = EnvironmentArt.Catalog != null ? EnvironmentArt.Catalog.Get(key, 0) : null;
            if (mesh == null) return null;
            var go = new GameObject(key);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, rotation);
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        /// <summary>滝の段（高さ, 段の前面の z）。Tools/blender/make_environment.py の FALLS_TIERS と同じ（z = −Blender の y）。</summary>
        private static readonly (float top, float front)[] CascadeTiers = { (8.0f, -2.0f), (5.2f, -1.0f), (2.6f, 0.0f) };
        private const float CascadeWidth = 3.4f;

        /// <summary>
        /// 段になって幅広く落ちる滝の水（cliff_falls の3段の岩棚に合わせる）。水面シェーダーで、流れ落ちる白い筋・段の縁の泡・
        /// 滝つぼの白い泡を描き、滝つぼと中段にしぶきの粒（軽いパーティクル）を飛ばす。
        /// foot は崖の前面の下（水面の高さ）、rotation の +Z が川の側、scale は崖の大きさ。spray はしぶきの材質（頂点カラーの材質）。
        /// </summary>
        internal static void AddCascade(Transform parent, Material water, Material spray, Vector3 foot, Quaternion rotation, float scale)
        {
            if (water == null) return;
            var b = new MeshBuilder();
            var noise = new System.Random(7);
            const int columns = 9;
            float width = CascadeWidth;

            void Quad(int a, int c, int stride, int rows, int cols, bool both)
            {
                for (int i = 1; i < rows; i++)
                {
                    for (int j = 0; j < cols - 1; j++)
                    {
                        int p = a + (i - 1) * stride + j;
                        int q = a + i * stride + j;
                        b.AddTriangle(p, q, p + 1);
                        b.AddTriangle(p + 1, q, q + 1);
                        if (!both) continue;
                        b.AddTriangle(p, p + 1, q);
                        b.AddTriangle(p + 1, q + 1, q);
                    }
                }
            }

            // 列ごとの泡の強さ（筋の明暗）と、水の幕の出っ張り
            var columnFoam = new float[columns];
            var columnBulge = new float[columns];
            for (int j = 0; j < columns; j++)
            {
                columnFoam[j] = (float)noise.NextDouble();
                columnBulge[j] = (float)noise.NextDouble() * 0.12f;
            }

            for (int k = 0; k < CascadeTiers.Length; k++)
            {
                float top = CascadeTiers[k].top;
                float bottom = k + 1 < CascadeTiers.Length ? CascadeTiers[k + 1].top : 0f;
                float lip = CascadeTiers[k].front;
                float tierWidth = width * (0.92f + k * 0.06f);

                // 上の岩棚を流れる水（段の縁で白く泡立つ）
                float shelfBack = k == 0 ? lip - 1.6f : CascadeTiers[k - 1].front;
                int shelf = b.VertexCount;
                const int shelfRows = 4;
                for (int i = 0; i < shelfRows; i++)
                {
                    float t = i / (float)(shelfRows - 1);
                    float z = Mathf.Lerp(shelfBack, lip + 0.05f, t);
                    for (int j = 0; j < columns; j++)
                    {
                        float u = j / (float)(columns - 1) - 0.5f;
                        var local = new Vector3(u * tierWidth, top + 0.04f, z) * scale;
                        b.AddVertex(local, Vector3.up, new Color(0.7f, 0f, 0.3f, 0.8f), new Vector2(local.x, local.z * 1.5f), new Vector2(5f, 0.35f + t * 0.5f));
                    }
                }

                Quad(shelf, 0, columns, shelfRows, columns, false);

                // 落ちる水の幕（縁で前へ張り出し、下へ行くほど白く泡立つ）
                int curtain = b.VertexCount;
                const int rows = 10;
                float drop = top - bottom;
                for (int i = 0; i < rows; i++)
                {
                    float t = i / (float)(rows - 1);
                    float y = top + 0.04f - drop * t;
                    float z = lip + 0.08f + 0.55f * Mathf.Sin(t * Mathf.PI * 0.5f) * Mathf.Min(1f, drop / 2.6f);
                    for (int j = 0; j < columns; j++)
                    {
                        float u = j / (float)(columns - 1) - 0.5f;
                        float edge = Mathf.Abs(u) * 2f;
                        var local = new Vector3(u * tierWidth * (1f + t * 0.08f), y, z + columnBulge[j] * Mathf.Sin(t * Mathf.PI)) * scale;
                        float foam = Mathf.Clamp01(0.18f + columnFoam[j] * 0.3f + t * t * 0.65f + edge * edge * 0.35f);
                        var normal = new Vector3(0f, 0.25f, 1f).normalized;
                        b.AddVertex(local, normal, new Color(0.95f, 0f, 0.1f, 1f), new Vector2(local.x * 1.6f, t * drop * scale * 2.2f), new Vector2(11f, foam));
                    }
                }

                Quad(curtain, 0, columns, rows, columns, true);
            }

            // 滝つぼの白い泡（真ん中ほど白い）
            int center = b.AddVertex(new Vector3(0f, 0.05f, 0.9f) * scale, Vector3.up, new Color(0.5f, 0.6f, 0.2f, 1f), Vector2.zero, new Vector2(2f, 1f));
            const int ring = 16;
            for (int r = 1; r <= 2; r++)
            {
                for (int k = 0; k < ring; k++)
                {
                    float a = k / (float)ring * Mathf.PI * 2f;
                    float rx = (r == 1 ? 1.9f : 3.2f) * (1f + 0.15f * Mathf.Sin(a * 3f + r));
                    float rz = r == 1 ? 1.3f : 2.4f;
                    var p = new Vector3(Mathf.Cos(a) * rx, 0.05f, 0.9f + Mathf.Max(-0.8f, Mathf.Sin(a) * rz)) * scale;
                    b.AddVertex(p, Vector3.up, new Color(0.3f, 0.6f, 0.2f, 1f), new Vector2(p.x * 1.5f, p.z * 1.5f), new Vector2(2f, r == 1 ? 0.9f : 0.15f));
                }
            }

            for (int k = 0; k < ring; k++)
            {
                int k1 = (k + 1) % ring;
                b.AddTriangle(center, center + 1 + k1, center + 1 + k);
                b.AddTriangle(center + 1 + k, center + 1 + k1, center + 1 + ring + k);
                b.AddTriangle(center + 1 + k1, center + 1 + ring + k1, center + 1 + ring + k);
            }

            // 頂点は滝の足元からの位置。オブジェクトを足元に置いて向きを合わせる
            var go = b.ToGameObject("Waterfall", parent, water, castShadows: false);
            if (go == null) return;
            go.transform.SetPositionAndRotation(foot, rotation);
            go.GetComponent<MeshRenderer>().receiveShadows = false;
            // しぶきは水面の材質の「泡」で白く描く（頂点カラーの材質だと陰の側が暗く見えるため）
            AddSpray(go.transform, water, new Vector3(0f, 0.2f, 0.7f) * scale, CascadeWidth * scale, scale, 18f);
            AddSpray(go.transform, water, new Vector3(0f, CascadeTiers[2].top + 0.2f, CascadeTiers[2].front + 0.4f) * scale, CascadeWidth * scale * 0.9f, scale * 0.7f, 8f);
        }

        /// <summary>
        /// 粒用の小さなひし形（表と裏）。頂点カラーの材質は日の当たらない面が暗くなるので、法線は両面とも上向きにして、
        /// カメラへ向けて描く（ParticleSystemRenderSpace.View）と、いつも日なたの明るさで見える。色は粒の色（startColor）。
        /// </summary>
        internal static Mesh LitBit(string name)
        {
            var mb = new MeshBuilder();
            Vector3[] corners = { new Vector3(-0.5f, 0f, 0f), new Vector3(0f, 0.45f, 0f), new Vector3(0.5f, 0f, 0f), new Vector3(0f, -0.45f, 0f) };
            int start = mb.VertexCount;
            foreach (var c in corners) mb.AddVertex(c, Vector3.up, Color.white);
            mb.AddTriangle(start, start + 1, start + 2);
            mb.AddTriangle(start, start + 2, start + 3);
            mb.AddTriangle(start, start + 2, start + 1);
            mb.AddTriangle(start, start + 3, start + 2);
            return mb.Build(name);
        }

        /// <summary>しぶきの粒のメッシュ（水面シェーダー用。uv1.y = 1 で真っ白な泡、頂点カラーは流れの強さ）。</summary>
        private static Mesh FoamBit()
        {
            var mb = new MeshBuilder();
            Vector3[] corners = { new Vector3(-0.5f, 0f, 0f), new Vector3(0f, 0.45f, 0f), new Vector3(0.5f, 0f, 0f), new Vector3(0f, -0.45f, 0f) };
            foreach (var c in corners) mb.AddVertex(c, Vector3.up, new Color(0.3f, 0f, 0.2f, 0.5f), new Vector2(c.x, c.y), new Vector2(2f, 1f));
            mb.AddTriangle(0, 1, 2);
            mb.AddTriangle(0, 2, 3);
            mb.AddTriangle(0, 2, 1);
            mb.AddTriangle(0, 3, 2);
            return mb.Build("SprayBit");
        }

        /// <summary>しぶきの粒（白い小さな板が跳ねて落ちる）。見た目だけ。</summary>
        private static void AddSpray(Transform parent, Material material, Vector3 localPosition, float width, float scale, float rate)
        {
            var go = new GameObject("Spray");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.duration = 2f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.6f * scale, 3.2f * scale);
            main.startSize = new ParticleSystem.MinMaxCurve(0.18f * scale, 0.42f * scale);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f), new Color(0.86f, 0.95f, 1f));
            main.gravityModifier = 0.55f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 40;
            main.prewarm = true;
            var emission = ps.emission;
            emission.rateOverTime = rate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 28f;
            shape.radius = width * 0.45f;
            shape.radiusThickness = 1f;
            shape.scale = new Vector3(1f, 0.35f, 1f);
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.alignment = ParticleSystemRenderSpace.View;
            renderer.mesh = FoamBit();
            renderer.sharedMaterial = material;
            // 水面シェーダーは uv1.y を泡の強さとして読むので、メッシュの2つ目の UV も粒へ渡す
            renderer.SetActiveVertexStreams(new System.Collections.Generic.List<ParticleSystemVertexStream>
            {
                ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Normal, ParticleSystemVertexStream.Color,
                ParticleSystemVertexStream.UV, ParticleSystemVertexStream.UV2,
            });
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            ps.Play();
        }
    }

    /// <summary>
    /// 近い所は細かいモデル、遠い所は軽いモデルを見せる区切り（水平 40 m 四方ごとの LODGroup）。
    /// カメラから約 90 m より遠い区切りは軽いモデルに切り替わる（スマホの描画を軽くする）。
    /// </summary>
    internal sealed class LodChunks
    {
        private const float Size = 40f;
        /// <summary>区切りが画面の高さに占める割合がこれより小さくなったら軽いモデルへ（40 m の区切りで約 90 m）。</summary>
        private const float NearHeight = 0.35f;

        private readonly Dictionary<(int, int), (MeshBuilder near, MeshBuilder far)> _chunks = new Dictionary<(int, int), (MeshBuilder, MeshBuilder)>();

        public (MeshBuilder near, MeshBuilder far) Get(Vector3 p)
        {
            var key = (Mathf.FloorToInt(p.x / Size), Mathf.FloorToInt(p.z / Size));
            if (!_chunks.TryGetValue(key, out var pair)) _chunks[key] = pair = (new MeshBuilder(), new MeshBuilder());
            return pair;
        }

        public void Build(string name, Transform parent, Material material)
        {
            foreach (var pair in _chunks)
            {
                var group = new GameObject($"{name} {pair.Key.Item1},{pair.Key.Item2}");
                group.transform.SetParent(parent, false);
                var near = pair.Value.near.ToGameObject("Near", group.transform, material);
                var far = pair.Value.far.ToGameObject("Far", group.transform, material, castShadows: false);
                if (near == null || far == null) continue;
                var lodGroup = group.AddComponent<LODGroup>();
                lodGroup.SetLODs(new[]
                {
                    new LOD(NearHeight, new Renderer[] { near.GetComponent<Renderer>() }),
                    new LOD(0.004f, new Renderer[] { far.GetComponent<Renderer>() }),
                });
                lodGroup.RecalculateBounds();
            }
        }
    }

    /// <summary>川からの距離（水面の端から m）を返す。</summary>
    internal delegate float RiverDistance(float x, float z);

    /// <summary>景色を置く範囲。</summary>
    internal readonly struct RiverBounds
    {
        public RiverBounds(float minX, float maxX, float minZ, float maxZ)
        {
            MinX = minX;
            MaxX = maxX;
            MinZ = minZ;
            MaxZ = maxZ;
        }

        public float MinX { get; }
        public float MaxX { get; }
        public float MinZ { get; }
        public float MaxZ { get; }
    }
}
