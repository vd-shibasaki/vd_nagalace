using System;
using System.Collections.Generic;
using NagaRace.Domain.Race;
using NagaRace.Presentation.Race;
using UnityEngine;

namespace NagaRace.Presentation.Environment
{
    /// <summary>
    /// レースの川と川辺の景色を組み立てる（06 §12〜13【Q-17】）。
    /// - 水面: 流れの地図（流心・岸・岩・渦）を頂点データに入れ、見た目と内部の流れを一致させる
    /// - 地形: 川からの距離で高さと色を決める（砂利の岸 → 草地 → なだらかな丘）
    /// - 岩: 流れの地図の岩をそのまま置く。岸の小石・葦・茂み・木・花・遠くの山
    /// 勝敗には影響しない。乱数はコース id から決めるので、同じコースなら同じ景色になる。
    /// </summary>
    public static class RiverEnvironmentBuilder
    {
        private const float WaterRowSpacing = 1.2f;
        /// <summary>岸の岩のまわりの泡の輪が描けるよう、横は細かめに（約 0.6 m）。</summary>
        private const int WaterColumns = 25;
        /// <summary>水面を川幅より少し外まで広げ、岸の地形と自然に交わらせる。</summary>
        private const float WaterOverhang = 1.15f;
        private const float TerrainCell = 3f;
        private const float TerrainMargin = 75f;
        private const float BucketSize = 8f;
        private const float ChunkLength = 220f;
        /// <summary>草・花・茂み・小石・柵などの細かい物は短い区切りでまとめ、カメラから遠い区切りは描かない（EnvironmentArt.DetailLayer）。</summary>
        private const float DetailChunkLength = 40f;

        private struct RiverSample
        {
            public Vector3 Position;
            public float HalfWidth;
        }

        public static Transform Build(RaceCourseGeometry geometry, FlowField flow, Material water, Material terrain, Material line, Material glow = null)
        {
            var root = new GameObject("RiverEnvironment").transform;
            int seed = StableHash(geometry.Course.Id);
            var plan = new BankPlan(geometry, seed);

            BuildWater(geometry, flow, plan, water, root);
            var samples = SampleRiver(geometry);
            var field = new DistanceField(samples);
            BuildTerrain(geometry, field, plan, terrain, root, seed);
            // 実況席の場所を先に決めて、まわりに木や灯籠を置かないようにする（席そのものは観客と一緒に置く）
            var booth = PlanCommentaryBooth(geometry, field, plan);
            EnvironmentArt.ClearReserved();
            if (booth.HasValue)
            {
                EnvironmentArt.Reserve(booth.Value.position, 4.8f);
                EnvironmentArt.Reserve(booth.Value.position + booth.Value.rotation * Vector3.forward * 4.5f, 3f);
            }

            BuildRiverRocks(geometry, flow, terrain, root, seed);
            BuildBoostPads(geometry, flow, terrain, glow, root);
            BuildHazards(geometry, flow, terrain, root, seed);
            BuildShoreAndVegetation(geometry, field, plan, terrain, water, root, seed);
            EnvironmentArt.ClearReserved();
            BuildSpectators(geometry, field, plan, terrain, root, seed, booth);
            BuildMountains(geometry, terrain, root, seed);
            BuildSkyline(geometry, plan, terrain, root, seed);
            BuildFloatingPetals(geometry, flow, plan, terrain, root, seed);
            BuildGates(geometry, terrain, line, root);
#if UNITY_EDITOR
            // 背景の重さの目安（スマホ向けの調整用）
            // tris = 景色の合計（LODGroup の遠いモデルは別に数える。近い/遠いのどちらか片方しか描かれない）。
            // detail = そのうち細かい物のレイヤー（カメラから DetailCullDistance より遠いと描かない）
            long tris = 0;
            long farTris = 0;
            long detailTris = 0;
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>())
            {
                long n = filter.sharedMesh != null ? (long)filter.sharedMesh.GetIndexCount(0) / 3 : 0;
                if (filter.name == "Far") farTris += n;
                else tris += n;
                if (filter.gameObject.layer == EnvironmentArt.DetailLayer) detailTris += n;
            }

            var parts = new System.Text.StringBuilder();
            foreach (var pair in EnvironmentArt.PlacedTris) parts.Append($" {pair.Key}={pair.Value / 1000}k");
            EnvironmentArt.PlacedTris.Clear();
            UnityEngine.Debug.Log($"[NagaRace] 景色 {geometry.Course.Id}: {tris:N0} tris（うち細かい物 {detailTris:N0}。ほかに LOD の遠いモデル {farTris:N0}）/{parts}");
#endif
            return root;
        }

        // ---------------- 水面 ----------------

        private static void BuildWater(RaceCourseGeometry geometry, FlowField flow, BankPlan plan, Material material, Transform parent)
        {
            var segments = geometry.Course.Segments;
            for (int s = 0; s < segments.Count; s++)
            {
                var segment = segments[s];
                var b = new MeshBuilder();
                int rows = Mathf.Max(2, Mathf.CeilToInt((float)segment.Length / WaterRowSpacing) + 1);
                // 分岐・合流付近で面が重なってちらつかないよう、分岐の中の Segment だけ高さをわずかにずらす。
                // 分岐の外ではずらさない（つなぎ目に段差ができて線に見えるため）
                bool inBranch = !geometry.Course.IsArticulationNode(segment.StartNode) || !geometry.Course.IsArticulationNode(segment.EndNode);
                float layer = inBranch ? (s + 1) * 0.004f : 0f;
                for (int i = 0; i < rows; i++)
                {
                    double offset = segment.Length * i / (rows - 1);
                    double t = offset / segment.Length;
                    double progress = segment.ProgressAt(offset);
                    float halfWidth = geometry.WidthAt(segment, offset) / 2f;
                    float distance = (float)progress * geometry.Length;
                    for (int j = 0; j < WaterColumns; j++)
                    {
                        float u = (-1f + 2f * j / (WaterColumns - 1)) * WaterOverhang;
                        float meters = u * halfWidth;
                        var position = geometry.Point(segment, offset, meters) + Vector3.up * layer;
                        double lateral = Math.Max(-1.0, Math.Min(1.0, flow.LateralFromMeters(segment, meters)));
                        float multiplier = (float)flow.Multiplier(segment, offset, lateral);
                        float core = (float)segment.Flow.CoreProximity(lateral, t);
                        float whirl = WhirlIntensity(segment, lateral, t);
                        float depth = Mathf.Clamp01((float)segment.WaterDepth * 1.2f * (1f - u * u * 0.85f) + 0.1f);
                        float rough = Mathf.Clamp01((float)segment.Roughness + core * 0.15f);
                        float foam = Foam(segment, flow, plan, offset, meters, u);
                        // uv2 = (川幅の端から外へ何 m か, 岸の泡の線の位置 + 2)。泡の線を画素ごとに描くため。
                        // 線は石垣の足元か、砂の岸の水際（地形は端から約 1 m で水面より上に出る）。uv2 の無いメッシュ（池など）は泡の線なし
                        float shore = plan.ShoreLine(segment, offset, meters < 0f ? -1f : 1f);
                        // uv3.x = 流れの遅さ（岸の遅い帯・岩の裏のよどみ）。遅い所は水の色を変えて見せる（04 §5.2）
                        float slow = (float)flow.Slowness(segment, offset, lateral);
                        b.AddVertex(position, Vector3.up, new Color(core, whirl, depth, rough), new Vector2(meters, distance), new Vector2((float)segment.BaseFlowSpeed * multiplier, foam),
                            new Vector2(Mathf.Abs(meters) - halfWidth, shore + 2f), new Vector2(slow, 0f));
                    }

                    if (i > 0)
                    {
                        int a = (i - 1) * WaterColumns;
                        int c = i * WaterColumns;
                        for (int j = 0; j < WaterColumns - 1; j++)
                        {
                            b.AddTriangle(a + j, c + j, a + j + 1);
                            b.AddTriangle(a + j + 1, c + j, c + j + 1);
                        }
                    }
                }

                b.ToGameObject($"Water {segment.Id}", parent, material, castShadows: false);
            }

            // スタートの手前とゴールの先の流れ（川が途切れて見えないように。上流から流れてきて、下流へ流れていく）
            // 【2026-11-27】実在の川の続き（データがなければゆるく蛇行させて伸ばす）で、川が途切れないようにする
            var course = geometry.Course;
            BuildBeyondWater("Water LeadIn", geometry, -1f, geometry.WidthAt(course.StartSegment, 0.0) / 2f, (float)course.StartSegment.BaseFlowSpeed, material, parent);
            var goal = course.GoalSegment;
            BuildBeyondWater("Water RunOut", geometry, 1f, geometry.WidthAt(goal, goal.Length) / 2f, (float)goal.BaseFlowSpeed * 0.8f, material, parent);
        }

        /// <summary>
        /// コースの外の水面（見た目だけ）。sign = −1 でスタートの手前（上流）、+1 でゴールの先（下流）。川の形は geometry.BeyondCenter。
        /// 遠くでは少しずつ川幅を広げる（遠景で細い筋に見えないように）。
        /// </summary>
        private static void BuildBeyondWater(string name, RaceCourseGeometry geometry, float sign, float half, float flowSpeed, Material material, Transform parent)
        {
            var b = new MeshBuilder();
            float length = sign < 0f ? geometry.BeforeLength : geometry.AfterLength;
            int rows = Mathf.CeilToInt(length / 3f);
            float distance0 = sign < 0f ? 0f : geometry.Length;
            for (int i = 0; i <= rows; i++)
            {
                float d = length * i / rows;
                var center = geometry.BeyondCenter(sign * d);
                var right = geometry.BeyondRight(sign * d);
                float h = half * (1f + 0.25f * Mathf.Clamp01(d / 400f));
                for (int j = 0; j < WaterColumns; j++)
                {
                    float u = (-1f + 2f * j / (WaterColumns - 1)) * WaterOverhang;
                    var p = center + right * u * h;
                    float bank = Mathf.Clamp01((Mathf.Abs(u) - 0.7f) / 0.3f);
                    b.AddVertex(p, Vector3.up, new Color(0f, 0f, 0.6f * (1f - u * u), 0.1f), new Vector2(u * h, distance0 + sign * d),
                        new Vector2(flowSpeed * (1f - bank * 0.3f), Mathf.Clamp01((Mathf.Abs(u) - 0.8f) * 3f)),
                        new Vector2(Mathf.Abs(u * h) - h, 2.9f), new Vector2(bank * 0.6f, 0f));
                }

                if (i > 0)
                {
                    int a = (i - 1) * WaterColumns;
                    int c = i * WaterColumns;
                    for (int j = 0; j < WaterColumns - 1; j++)
                    {
                        // 上流へ伸ばすときは面の向きが裏返るので、三角形の順を入れ替える
                        if (sign > 0)
                        {
                            b.AddTriangle(a + j, c + j, a + j + 1);
                            b.AddTriangle(a + j + 1, c + j, c + j + 1);
                        }
                        else
                        {
                            b.AddTriangle(a + j, a + j + 1, c + j);
                            b.AddTriangle(a + j + 1, c + j + 1, c + j);
                        }
                    }
                }
            }

            b.ToGameObject(name, parent, material, castShadows: false);
        }

        private static float WhirlIntensity(FlowSegment segment, double lateral, double t)
        {
            float value = 0f;
            foreach (var w in segment.Flow.Whirlpools)
            {
                if (t < w.From - 0.05 || t > w.To + 0.05) continue;
                double along = Math.Min(t - (w.From - 0.05), (w.To + 0.05) - t) / 0.08;
                double across = 1.0 - Math.Abs(lateral - w.Lateral) / (w.Radius * 1.3);
                if (across <= 0) continue;
                value = Mathf.Max(value, (float)(Math.Min(1.0, along) * across * w.Strength));
            }

            if (segment.HasTag(SegmentTags.Whirlpool)) value = Mathf.Max(value, 0.15f);
            return Mathf.Clamp01(value);
        }

        private static float Foam(FlowSegment segment, FlowField flow, BankPlan plan, double offset, float meters, float u)
        {
            // 岸際の泡
            float foam = Mathf.Clamp01((Mathf.Abs(u) - 0.95f) / 0.2f) * 0.45f;
            if (segment.HasTag(SegmentTags.Waterfall)) foam = Mathf.Max(foam, 0.65f);
            else if (segment.HasTag(SegmentTags.Rapid)) foam = Mathf.Max(foam, 0.42f + (float)segment.Roughness * 0.2f);

            // 水ぎわの岩を囲む白い泡の輪と、下流へ伸びる泡の尾（参考画像の、岩に当たって白く砕ける流れ）
            foreach (var rock in plan.RocksOf(segment))
            {
                double along = offset - rock.Offset;
                if (along < -rock.Radius - 2.0 || along > rock.Radius + 6.0) continue;
                // 下流側は長く伸ばす
                double stretch = along > 0 ? 2.6 : 1.0;
                double dx = meters - rock.Meters;
                double dist = Math.Sqrt(dx * dx + (along / stretch) * (along / stretch)) - rock.Radius * 0.92;
                if (dist > 1.8) continue;
                float ring = dist < 0 ? 0.6f : Mathf.Clamp01(1f - (float)Math.Abs(dist - 0.25) / 1.5f) * 0.95f;
                foam = Mathf.Max(foam, ring);
            }

            // 岩のまわりの白波と、岩の裏のよどみの泡
            foreach (var rock in segment.Flow.Rocks)
            {
                double along = offset - rock.Offset;
                double eddy = flow.EddyLength(rock);
                if (along < -4 || along > rock.LengthMeters + eddy) continue;
                double dx = Math.Abs(meters - flow.LateralMeters(segment, rock.Lateral)) - flow.RockHalfWidth(rock);
                // 岩を囲む輪のように泡を出す（岩の真上は岩で隠れるので控えめ。四角い板に見えないように）
                float ring = dx < 0 ? 0.45f : Mathf.Clamp01(1f - (float)Math.Abs(dx - 0.3) / 1.6f) * 0.85f;
                float fade;
                if (along < 0) fade = Mathf.Clamp01((float)(along + 4) / 4f);
                else if (along <= rock.LengthMeters) fade = 1f;
                else fade = Mathf.Pow(Mathf.Clamp01(1f - (float)((along - rock.LengthMeters) / eddy)), 1.5f) * 0.75f;
                foam = Mathf.Max(foam, ring * fade);
            }

            return Mathf.Clamp01(foam);
        }

        // ---------------- 地形 ----------------

        private static List<RiverSample> SampleRiver(RaceCourseGeometry geometry)
        {
            var samples = new List<RiverSample>();
            foreach (var segment in geometry.Course.Segments)
            {
                int count = Mathf.Max(2, Mathf.CeilToInt((float)segment.Length / 2f) + 1);
                for (int i = 0; i < count; i++)
                {
                    double offset = segment.Length * i / (count - 1);
                    samples.Add(new RiverSample { Position = geometry.Point(segment, offset, 0f), HalfWidth = geometry.WidthAt(segment, offset) / 2f });
                }
            }

            // スタートの手前とゴールの先の流れ（BuildWater の LeadIn / RunOut と同じ所）
            var course = geometry.Course;
            float startHalf = geometry.WidthAt(course.StartSegment, 0.0) / 2f;
            for (float d = 2f; d <= geometry.BeforeLength; d += 2f)
            {
                samples.Add(new RiverSample { Position = geometry.BeyondCenter(-d), HalfWidth = startHalf * (1f + 0.25f * Mathf.Clamp01(d / 400f)) });
            }

            var goal = course.GoalSegment;
            float goalHalf = geometry.WidthAt(goal, goal.Length) / 2f;
            for (float d = 2f; d <= geometry.AfterLength; d += 2f)
            {
                samples.Add(new RiverSample { Position = geometry.BeyondCenter(d), HalfWidth = goalHalf * (1f + 0.25f * Mathf.Clamp01(d / 400f)) });
            }

            return samples;
        }

        /// <summary>川（水面の端）からの水平距離。水の中は負。z 方向のバケットで近いサンプルだけを見る。</summary>
        private sealed class DistanceField
        {
            private readonly Dictionary<int, List<RiverSample>> _buckets = new Dictionary<int, List<RiverSample>>();

            public DistanceField(List<RiverSample> samples)
            {
                MinX = float.MaxValue;
                MaxX = float.MinValue;
                MinZ = float.MaxValue;
                MaxZ = float.MinValue;
                foreach (var s in samples)
                {
                    int key = Mathf.FloorToInt(s.Position.z / BucketSize);
                    if (!_buckets.TryGetValue(key, out var list)) _buckets[key] = list = new List<RiverSample>();
                    list.Add(s);
                    MinX = Mathf.Min(MinX, s.Position.x);
                    MaxX = Mathf.Max(MaxX, s.Position.x);
                    MinZ = Mathf.Min(MinZ, s.Position.z);
                    MaxZ = Mathf.Max(MaxZ, s.Position.z);
                }
            }

            public float MinX { get; }
            public float MaxX { get; }
            public float MinZ { get; }
            public float MaxZ { get; }

            /// <summary>距離と、いちばん近い川の水面の高さ。</summary>
            public (float distance, float waterY) Query(float x, float z, float range)
            {
                int k0 = Mathf.FloorToInt((z - range) / BucketSize);
                int k1 = Mathf.FloorToInt((z + range) / BucketSize);
                float best = float.MaxValue;
                float y = 0f;
                for (int k = k0; k <= k1; k++)
                {
                    if (!_buckets.TryGetValue(k, out var list)) continue;
                    foreach (var s in list)
                    {
                        float dx = x - s.Position.x;
                        float dz = z - s.Position.z;
                        float d = Mathf.Sqrt(dx * dx + dz * dz) - s.HalfWidth;
                        if (d < best)
                        {
                            best = d;
                            y = s.Position.y;
                        }
                    }
                }

                return (best == float.MaxValue ? range : best, y);
            }
        }

        private static void BuildTerrain(RaceCourseGeometry geometry, DistanceField field, BankPlan plan, Material material, Transform parent, int seed)
        {
            float minX = field.MinX - TerrainMargin;
            float maxX = field.MaxX + TerrainMargin;
            float minZ = field.MinZ - 40f;
            float maxZ = field.MaxZ + 60f;
            int nx = Mathf.CeilToInt((maxX - minX) / TerrainCell) + 1;
            int nzTotal = Mathf.CeilToInt((maxZ - minZ) / TerrainCell) + 1;
            int rowsPerChunk = Mathf.CeilToInt(ChunkLength / TerrainCell);

            // 高さ・色を先に全部求める（チャンクの境目で法線がずれないように）
            var heights = new float[nx, nzTotal];
            var colors = new Color[nx, nzTotal];
            var distances = new float[nx, nzTotal];
            for (int iz = 0; iz < nzTotal; iz++)
            {
                float z = minZ + iz * TerrainCell;
                for (int ix = 0; ix < nx; ix++)
                {
                    float x = minX + ix * TerrainCell;
                    var (d, waterY) = field.Query(x, z, TerrainMargin + 10f);
                    heights[ix, iz] = waterY + TerrainStyle.RiverHeight(d, x, z, plan.Hills);
                    colors[ix, iz] = TerrainStyle.RiverColor(d, x, z);
                    distances[ix, iz] = d;
                }
            }

            for (int z0 = 0; z0 < nzTotal - 1; z0 += rowsPerChunk)
            {
                int z1 = Mathf.Min(nzTotal - 1, z0 + rowsPerChunk);
                var b = new MeshBuilder();
                for (int iz = z0; iz <= z1; iz++)
                {
                    for (int ix = 0; ix < nx; ix++)
                    {
                        float x = minX + ix * TerrainCell;
                        float z = minZ + iz * TerrainCell;
                        float hl = heights[Mathf.Max(0, ix - 1), iz];
                        float hr = heights[Mathf.Min(nx - 1, ix + 1), iz];
                        float hd = heights[ix, Mathf.Max(0, iz - 1)];
                        float hu = heights[ix, Mathf.Min(nzTotal - 1, iz + 1)];
                        var normal = new Vector3(hl - hr, 2f * TerrainCell, hd - hu).normalized;
                        b.AddVertex(new Vector3(x, heights[ix, iz], z), normal, colors[ix, iz], default, TerrainStyle.GroundUv(distances[ix, iz]));
                    }

                    if (iz > z0)
                    {
                        int a = (iz - z0 - 1) * nx;
                        int c = (iz - z0) * nx;
                        for (int ix = 0; ix < nx - 1; ix++)
                        {
                            b.AddTriangle(a + ix, c + ix, a + ix + 1);
                            b.AddTriangle(a + ix + 1, c + ix, c + ix + 1);
                        }
                    }
                }

                var go = b.ToGameObject($"Terrain {z0}", parent, material, castShadows: false);
                if (go != null) go.GetComponent<MeshRenderer>().receiveShadows = true;
            }
        }

        // ---------------- 岩・岸・草木 ----------------

        private static void BuildRiverRocks(RaceCourseGeometry geometry, FlowField flow, Material material, Transform parent, int seed)
        {
            var b = new MeshBuilder();
            var random = new System.Random(seed ^ 0x51ed);
            foreach (var segment in geometry.Course.Segments)
            {
                foreach (var rock in segment.Flow.Rocks)
                {
                    double center = rock.Offset + rock.LengthMeters / 2.0;
                    float meters = (float)flow.LateralMeters(segment, rock.Lateral);
                    var position = geometry.Point(segment, center, meters);
                    float half = (float)flow.RockHalfWidth(rock);
                    var size = new Vector3(half * 1.05f, half * 0.75f + 0.25f, (float)rock.LengthMeters * 0.45f);
                    var rotation = Quaternion.LookRotation(geometry.Tangent(segment.ProgressAt(center)));
                    NatureProps.Rock(b, position + Vector3.up * 0.05f, size, rotation, random, mossy: true);
                    // 岩のまわりに小さな石を添える
                    for (int i = 0; i < 2; i++)
                    {
                        var p = position + rotation * new Vector3(((float)random.NextDouble() - 0.5f) * half * 3f, -0.1f, ((float)random.NextDouble() - 0.5f) * (float)rock.LengthMeters);
                        NatureProps.Rock(b, p, Vector3.one * (0.25f + (float)random.NextDouble() * 0.25f), random, mossy: false);
                    }
                }
            }

            b.ToGameObject("River Rocks", parent, material);
        }

        /// <summary>
        /// 加速の帯（04 §5.2）: マリオカートのダッシュ板のように、遠くからでも一目で分かる見た目にする。
        /// - 水面に浮かぶオレンジの板（黄色い縁）
        /// - 板の上の光る矢印（＞＞＞）。手前から奥へ順に光が走る（BoostPadLights）
        /// - 板の上に浮かぶ大きな光る矢印の看板（上下にゆれる）
        /// </summary>
        private static void BuildBoostPads(RaceCourseGeometry geometry, FlowField flow, Material material, Material glow, Transform parent)
        {
            var b = new MeshBuilder();
            const int arrows = 3;
            var lights = new MeshBuilder[arrows];
            for (int k = 0; k < arrows; k++) lights[k] = new MeshBuilder();
            var signs = new MeshBuilder();
            var plate = new Color(1f, 0.5f, 0.08f);
            var rim = new Color(1f, 0.86f, 0.2f);
            var arrow = new Color(1f, 0.98f, 0.82f);
            bool any = false;
            foreach (var segment in geometry.Course.Segments)
            {
                foreach (var pad in segment.Flow.Boosts)
                {
                    any = true;
                    float center = (float)flow.LateralMeters(segment, pad.Lateral);
                    float half = (float)pad.WidthMeters / 2f;
                    double length = pad.LengthMeters;
                    Vector3 P(double along, float across, float lift) =>
                        geometry.Point(segment, Math.Max(0.0, Math.Min(segment.Length, pad.Offset + along)), center + across) + Vector3.up * lift;
                    void Quad(MeshBuilder m, Vector3 a, Vector3 c, Vector3 d, Vector3 e, Color color)
                    {
                        // 上から見える向きで2枚（裏返しで消えないように）
                        m.AddFlatTriangle(a, c, d, color);
                        m.AddFlatTriangle(a, d, e, color);
                        m.AddFlatTriangle(a, d, c, color);
                        m.AddFlatTriangle(a, e, d, color);
                    }

                    // 板と縁（前後を細かく分けて、曲がった川にも沿わせる）
                    int steps = Mathf.Max(1, Mathf.CeilToInt((float)length / 2f));
                    for (int i = 0; i < steps; i++)
                    {
                        double a0 = length * i / steps, a1 = length * (i + 1) / steps;
                        Quad(b, P(a0, -half - 0.25f, 0.12f), P(a1, -half - 0.25f, 0.12f), P(a1, half + 0.25f, 0.12f), P(a0, half + 0.25f, 0.12f), rim);
                        Quad(b, P(a0, -half, 0.14f), P(a1, -half, 0.14f), P(a1, half, 0.14f), P(a0, half, 0.14f), plate);
                    }

                    // 下流を向いた矢印（＞ を前へ3つ）。白い矢印の上に、光る矢印を重ねる
                    double pitch = length / arrows;
                    double tipDepth = Math.Min(pitch * 0.6, half * 1.0);
                    double thick = Math.Min(pitch * 0.28, 0.8);
                    float arm = half * 0.82f;
                    for (int k = 0; k < arrows; k++)
                    {
                        double back = pitch * k + (pitch - tipDepth) * 0.5;
                        double tip = back + tipDepth;
                        Quad(b, P(back, -arm, 0.17f), P(tip, 0f, 0.17f), P(tip - thick, 0f, 0.17f), P(back - thick, -arm, 0.17f), arrow);
                        Quad(b, P(back, arm, 0.17f), P(back - thick, arm, 0.17f), P(tip - thick, 0f, 0.17f), P(tip, 0f, 0.17f), arrow);
                        if (glow == null) continue;
                        GlowQuad(lights[k], P(back, -arm, 0.2f), P(tip, 0f, 0.2f), P(tip - thick, 0f, 0.2f), P(back - thick, -arm, 0.2f));
                        GlowQuad(lights[k], P(back, arm, 0.2f), P(back - thick, arm, 0.2f), P(tip - thick, 0f, 0.2f), P(tip, 0f, 0.2f));
                    }

                    // 浮かぶ看板の矢印（上流のカメラから見える向きで立てる。▲ の形で「この先、加速」）
                    if (glow != null)
                    {
                        var basePoint = P(length * 0.5, 0f, 3.4f);
                        var right = geometry.Right(segment.ProgressAt(pad.Offset + length * 0.5));
                        float s = Mathf.Clamp(half * 1.3f, 1.6f, 2.6f);
                        var up = Vector3.up;
                        // ▲ の外形（太い山形）
                        GlowQuad(signs, basePoint - right * s, basePoint + up * s * 1.1f, basePoint + up * s * 0.55f, basePoint - right * s * 0.45f - up * s * 0.2f);
                        GlowQuad(signs, basePoint + right * s, basePoint + right * s * 0.45f - up * s * 0.2f, basePoint + up * s * 0.55f, basePoint + up * s * 1.1f);
                        GlowQuad(signs, basePoint - right * s * 0.25f - up * s * 0.9f, basePoint + right * s * 0.25f - up * s * 0.9f,
                            basePoint + right * s * 0.25f + up * s * 0.2f, basePoint - right * s * 0.25f + up * s * 0.2f);
                    }
                }
            }

            if (!any) return;
            b.ToGameObject("Boost Pads", parent, material, castShadows: false);
            if (glow == null) return;
            var renderers = new Renderer[arrows];
            for (int k = 0; k < arrows; k++)
            {
                var go = lights[k].ToGameObject($"Boost Lights {k}", parent, glow, castShadows: false);
                renderers[k] = go != null ? go.GetComponent<Renderer>() : null;
            }

            var signObject = signs.ToGameObject("Boost Signs", parent, glow, castShadows: false);
            var animator = new GameObject("BoostPadLights").AddComponent<BoostPadLights>();
            animator.transform.SetParent(parent, false);
            animator.Configure(renderers, signObject != null ? signObject.GetComponent<Renderer>() : null);
        }

        /// <summary>加算合成の光の四角（両面）。SoftAdditive は uv.y = 0.5 でいちばん明るい。</summary>
        private static void GlowQuad(MeshBuilder m, Vector3 a, Vector3 c, Vector3 d, Vector3 e)
        {
            var uv = new Vector2(0f, 0.5f);
            int i = m.AddVertex(a, Vector3.up, Color.white, uv);
            m.AddVertex(c, Vector3.up, Color.white, uv);
            m.AddVertex(d, Vector3.up, Color.white, uv);
            m.AddVertex(e, Vector3.up, Color.white, uv);
            m.AddTriangle(i, i + 1, i + 2);
            m.AddTriangle(i, i + 2, i + 3);
        }

        /// <summary>
        /// コースの邪魔物（04 §5.2）。流木は水面に横たわる丸太（枝の切り株つき）、水草は濃い緑の茂みと浮き葉。
        /// どちらも水面の色と違う、はっきりした形にする（避けるかどうかを見て判断できるように）。
        /// </summary>
        private static void BuildHazards(RaceCourseGeometry geometry, FlowField flow, Material material, Transform parent, int seed)
        {
            var b = new MeshBuilder();
            var random = new System.Random(seed ^ 0x10a9);
            var bark = new Color(0.46f, 0.3f, 0.17f);
            var barkTop = new Color(0.6f, 0.42f, 0.25f);
            var ring = new Color(0.86f, 0.72f, 0.5f);
            foreach (var segment in geometry.Course.Segments)
            {
                foreach (var hazard in segment.Flow.Hazards)
                {
                    double centerAlong = hazard.Offset + hazard.LengthMeters / 2.0;
                    float center = (float)flow.LateralMeters(segment, hazard.Lateral);
                    var position = geometry.Point(segment, centerAlong, center);
                    var forward = geometry.Tangent(segment.ProgressAt(centerAlong));
                    var right = geometry.Right(segment.ProgressAt(centerAlong));
                    float half = (float)hazard.WidthMeters / 2f;
                    if (hazard.Kind == HazardKind.Log)
                    {
                        // 横向きの丸太（少し斜め）。円柱を横に倒して並べる
                        var axis = Quaternion.AngleAxis(((float)random.NextDouble() - 0.5f) * 20f, Vector3.up) * right;
                        float radius = Mathf.Min(0.42f, (float)hazard.LengthMeters * 0.4f);
                        var rotation = Quaternion.FromToRotation(Vector3.up, axis);
                        var start = position - axis * half + Vector3.up * 0.05f;
                        AddCylinderAlong(b, start, axis, half * 2f, radius, bark, barkTop, ring);
                        // 枝の切り株
                        for (int k = 0; k < 2; k++)
                        {
                            var p = start + axis * (half * (0.5f + k * 0.8f)) + Vector3.up * radius * 0.7f;
                            b.AddCylinder(p, 0.09f, 0.06f, 0.45f, 5, bark);
                        }

                        // 水しぶきの泡（丸太の上流側に白い帯）
                        var foam = new Color(0.95f, 0.98f, 1f);
                        b.AddFlatTriangle(start - forward * (radius + 0.3f) + Vector3.up * 0.08f, start + axis * half * 2f - forward * (radius + 0.3f) + Vector3.up * 0.08f, start + axis * half * 2f - forward * 0.1f + Vector3.up * 0.08f, foam);
                        b.AddFlatTriangle(start - forward * (radius + 0.3f) + Vector3.up * 0.08f, start + axis * half * 2f - forward * 0.1f + Vector3.up * 0.08f, start - forward * 0.1f + Vector3.up * 0.08f, foam);
                    }
                    else if (hazard.Kind == HazardKind.Blossom)
                    {
                        // 【2026-11-27】花いかだ: 浮き葉の上に、桜色の花びらを輪に重ねた花のかたまり（遠くからも桃色で目立つ）
                        float r = half;
                        var leafBase = new Color(0.36f, 0.66f, 0.3f);
                        var basePos = position + Vector3.up * 0.08f;
                        for (int s = 0; s < 10; s++)
                        {
                            float a0 = s / 10f * Mathf.PI * 2f, a1 = (s + 1) / 10f * Mathf.PI * 2f;
                            b.AddFlatTriangle(basePos, basePos + new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * r * 1.15f, basePos + new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * r * 1.15f, leafBase);
                        }

                        for (int ringIndex = 0; ringIndex < 2; ringIndex++)
                        {
                            int petals = ringIndex == 0 ? 7 : 5;
                            float ringR = r * (ringIndex == 0 ? 0.62f : 0.32f);
                            float h = 0.16f + ringIndex * 0.1f;
                            var petal = ringIndex == 0 ? new Color(1f, 0.72f, 0.82f) : new Color(1f, 0.84f, 0.9f);
                            for (int k = 0; k < petals; k++)
                            {
                                float a = (k + ringIndex * 0.5f) / petals * Mathf.PI * 2f + (float)random.NextDouble() * 0.2f;
                                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                                var c = basePos + dir * ringR + Vector3.up * h;
                                b.AddBlob(c, new Vector3(r * 0.42f, 0.1f, r * 0.26f), Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(-12f, 0f, 0f), petal, Color.white, 0.05f, random, smooth: true);
                            }
                        }

                        b.AddBlob(basePos + Vector3.up * 0.32f, new Vector3(r * 0.22f, 0.14f, r * 0.22f), Quaternion.identity, new Color(1f, 0.82f, 0.25f), new Color(1f, 0.95f, 0.55f), 0.05f, random, smooth: true);
                    }
                    else if (hazard.Kind == HazardKind.Mud)
                    {
                        // 【2026-11-27】泥のにごり: 水面に広がる茶色のにごり（ふちは薄く）と、ぷくぷくした泡
                        float len = (float)hazard.LengthMeters / 2f;
                        var mud = new Color(0.45f, 0.33f, 0.2f);
                        var mudLight = new Color(0.6f, 0.47f, 0.3f);
                        for (int k = 0; k < 18; k++)
                        {
                            float u = ((float)random.NextDouble() * 2f - 1f) * half * 0.75f;
                            float v = ((float)random.NextDouble() * 2f - 1f) * len * 0.75f;
                            var p = position + right * u + forward * v + Vector3.up * (0.07f + k * 0.002f);
                            float rr = 0.7f + (float)random.NextDouble() * 0.8f;
                            var col = Color.Lerp(mud, mudLight, (float)random.NextDouble() * 0.6f);
                            for (int s = 0; s < 8; s++)
                            {
                                float a0 = s / 8f * Mathf.PI * 2f, a1 = (s + 1) / 8f * Mathf.PI * 2f;
                                b.AddFlatTriangle(p, p + (right * Mathf.Cos(a1) + forward * Mathf.Sin(a1) * 1.4f) * rr, p + (right * Mathf.Cos(a0) + forward * Mathf.Sin(a0) * 1.4f) * rr, col);
                            }
                        }

                        for (int k = 0; k < 6; k++)
                        {
                            float u = ((float)random.NextDouble() * 2f - 1f) * half * 0.6f;
                            float v = ((float)random.NextDouble() * 2f - 1f) * len * 0.6f;
                            var p = position + right * u + forward * v + Vector3.up * 0.14f;
                            float s = 0.12f + (float)random.NextDouble() * 0.12f;
                            b.AddBlob(p, new Vector3(s, s * 0.7f, s), Quaternion.identity, mudLight, new Color(0.8f, 0.7f, 0.55f), 0.03f, random, smooth: true);
                        }
                    }
                    else
                    {
                        // 水草の茂み: 濃い緑の浮き葉を敷きつめ、葦のような草を立てる
                        var mat = new Color(0.18f, 0.42f, 0.16f);
                        float len = (float)hazard.LengthMeters / 2f;
                        for (int k = 0; k < 26; k++)
                        {
                            float u = ((float)random.NextDouble() * 2f - 1f) * half;
                            float v = ((float)random.NextDouble() * 2f - 1f) * len;
                            var p = position + right * u + forward * v + Vector3.up * 0.1f;
                            float r = 0.35f + (float)random.NextDouble() * 0.35f;
                            var leaf = Color.Lerp(mat, new Color(0.32f, 0.6f, 0.22f), (float)random.NextDouble());
                            for (int s = 0; s < 6; s++)
                            {
                                float a0 = s / 6f * Mathf.PI * 2f, a1 = (s + 1) / 6f * Mathf.PI * 2f;
                                b.AddFlatTriangle(p, p + new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * r, p + new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * r, leaf);
                            }
                        }

                        for (int k = 0; k < 14; k++)
                        {
                            float u = ((float)random.NextDouble() * 2f - 1f) * half * 0.8f;
                            float v = ((float)random.NextDouble() * 2f - 1f) * len * 0.8f;
                            NatureProps.Reeds(b, position + right * u + forward * v, 0.8f + (float)random.NextDouble() * 0.4f, random);
                        }
                    }
                }
            }

            b.ToGameObject("Hazards", parent, material);
        }

        /// <summary>軸に沿った円柱（丸太）。両端は年輪の色のふた。</summary>
        private static void AddCylinderAlong(MeshBuilder b, Vector3 start, Vector3 axis, float length, float radius, Color side, Color top, Color cap)
        {
            const int sides = 8;
            var n1 = Vector3.Cross(axis, Vector3.up).normalized;
            if (n1.sqrMagnitude < 0.01f) n1 = Vector3.forward;
            var n2 = Vector3.Cross(axis, n1).normalized;
            var end = start + axis * length;
            for (int s = 0; s < sides; s++)
            {
                float a0 = s / (float)sides * Mathf.PI * 2f, a1 = (s + 1) / (float)sides * Mathf.PI * 2f;
                var o0 = (n1 * Mathf.Cos(a0) + n2 * Mathf.Sin(a0)) * radius;
                var o1 = (n1 * Mathf.Cos(a1) + n2 * Mathf.Sin(a1)) * radius;
                var c = Vector3.Dot((o0 + o1).normalized, Vector3.up) > 0.3f ? top : side;
                b.AddFlatTriangle(start + o0, end + o0, end + o1, c);
                b.AddFlatTriangle(start + o0, end + o1, start + o1, c);
                b.AddFlatTriangle(start, start + o0, start + o1, cap);
                b.AddFlatTriangle(end, end + o1, end + o0, cap);
            }
        }

        /// <summary>
        /// 悪葉っぱの落としたいが（いが落とし）。栗のいがのような、とげとげの丸い実（茶色と緑）。見た目だけ。
        /// </summary>
        public static GameObject Burr(Vector3 position, Material material, int id)
        {
            var b = new MeshBuilder();
            var random = new System.Random(id * 7919 + 13);
            var body = new Color(0.45f, 0.34f, 0.12f);
            var spike = new Color(0.62f, 0.7f, 0.2f);
            b.AddBlob(Vector3.up * 0.22f, new Vector3(0.4f, 0.3f, 0.4f), Quaternion.identity, body, body * 1.2f, 0.1f, random);
            for (int k = 0; k < 22; k++)
            {
                float y = (float)random.NextDouble() * 1.2f - 0.3f;
                float a = (float)random.NextDouble() * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(a) * Mathf.Sqrt(1f - Mathf.Clamp(y * y, 0f, 0.9f)), y, Mathf.Sin(a) * Mathf.Sqrt(1f - Mathf.Clamp(y * y, 0f, 0.9f))).normalized;
                var basePoint = Vector3.up * 0.25f + Vector3.Scale(dir, new Vector3(0.36f, 0.26f, 0.36f));
                b.AddCone(basePoint, 0.07f, 0.3f, 4, spike, new Color(0.85f, 0.85f, 0.45f));
                // AddCone は上向きなので、向きを変えるかわりに外へ向けて足す（とげの向きは雑でよい）
            }

            var go = b.ToGameObject("Burr", null, material);
            go.transform.position = position + Vector3.up * 0.05f;
            return go;
        }

        /// <summary>
        /// 観客（スタートとゴールの岸）。丸い体に葉っぱの帽子の、小さな葉っぱの住人たち。
        /// 何人かずつのまとまりを、それぞれ別の拍子でぴょんぴょん跳ねさせる（CrowdBounce）。旗と、木の観客席も置く。
        /// </summary>
        private static void BuildSpectators(RaceCourseGeometry geometry, DistanceField field, BankPlan plan, Material material, Transform parent, int seed, Pose? boothPose)
        {
            var random = new System.Random(seed ^ 0x3c3c);
            var course = geometry.Course;
            Color[] bodies =
            {
                new Color(1f, 0.85f, 0.6f), new Color(0.98f, 0.75f, 0.7f), new Color(0.8f, 0.9f, 0.65f), new Color(0.95f, 0.92f, 0.8f),
                new Color(0.75f, 0.85f, 0.95f), new Color(1f, 0.8f, 0.45f),
            };
            Color[] hats =
            {
                new Color(0.9f, 0.3f, 0.2f), new Color(0.98f, 0.8f, 0.2f), new Color(0.35f, 0.7f, 0.3f), new Color(0.95f, 0.55f, 0.75f),
                new Color(0.6f, 0.4f, 0.2f), new Color(0.3f, 0.6f, 0.9f),
            };
            Color[] flags = { new Color(0.9f, 0.25f, 0.2f), new Color(1f, 0.85f, 0.2f), new Color(0.3f, 0.65f, 0.95f), new Color(0.98f, 0.98f, 0.95f) };
            var stands = new MeshBuilder();
            var groups = new List<Transform>();

            // 実況席（スタートの岸）。置いた場所の観客は置かない
            bool booth = boothPose.HasValue && BuildCommentaryBooth(boothPose.Value, material, parent);

            void Crowd(FlowSegment segment, double from, double to, float side)
            {
                from = Math.Max(0, from);
                to = Math.Min(segment.Length, to);
                for (double offset = from; offset < to; offset += 7.0)
                {
                    if (booth && segment == course.StartSegment && side == BoothSide && Math.Abs(offset - BoothOffset) < 6.0) continue;
                    float half = geometry.WidthAt(segment, offset) / 2f;
                    // 石垣のある岸は土手の上（少し遠く）、ない岸は水ぎわの少し上
                    float back = plan.Walled(segment, offset, side) ? 5.2f : 3.6f;
                    var p = geometry.Point(segment, offset, side * (half + back));
                    var (d, waterY) = field.Query(p.x, p.z, TerrainMargin + 10f);
                    if (d < 1.5f) continue;
                    float ground = waterY + TerrainStyle.RiverHeight(d, p.x, p.z, plan.Hills);
                    var facing = -geometry.Right(segment.ProgressAt(offset)) * side;
                    var along = geometry.Tangent(segment.ProgressAt(offset));
                    // 観客席（木の段）
                    var standCenter = new Vector3(p.x, ground, p.z);
                    var rotation = Quaternion.LookRotation(new Vector3(facing.x, 0f, facing.z));
                    stands.AddBox(standCenter + Vector3.up * 0.25f, new Vector3(6.4f, 0.5f, 1.4f), rotation, new Color(0.62f, 0.45f, 0.3f), new Color(0.72f, 0.55f, 0.36f));
                    stands.AddBox(standCenter + Vector3.up * 0.75f - facing * 1.3f, new Vector3(6.4f, 1.5f, 1.4f), rotation, new Color(0.58f, 0.42f, 0.28f), new Color(0.72f, 0.55f, 0.36f));

                    var group = new MeshBuilder();
                    for (int k = 0; k < 8; k++)
                    {
                        bool upper = k >= 4;
                        float x = (k % 4 - 1.5f) * 1.45f + ((float)random.NextDouble() - 0.5f) * 0.4f;
                        var local = along * x - facing * (upper ? 1.3f : 0f) + Vector3.up * (upper ? 1.5f : 0.5f);
                        var c = bodies[random.Next(bodies.Length)];
                        var hat = hats[random.Next(hats.Length)];
                        float size = 0.85f + (float)random.NextDouble() * 0.3f;
                        // 体（丸）・葉っぱの帽子・黒目
                        group.AddBlob(local + Vector3.up * 0.42f * size, new Vector3(0.36f, 0.42f, 0.34f) * size, Quaternion.identity, c, c, 0.02f, random, smooth: true);
                        group.AddCone(local + Vector3.up * 0.74f * size, 0.3f * size, 0.36f * size, 6, hat, hat * 1.15f);
                        var eye = local + Vector3.up * 0.5f * size + facing * 0.31f * size;
                        group.AddBlob(eye + along * 0.11f * size, Vector3.one * 0.05f * size, Quaternion.identity, new Color(0.1f, 0.08f, 0.06f), new Color(0.1f, 0.08f, 0.06f), 0f, random, smooth: true);
                        group.AddBlob(eye - along * 0.11f * size, Vector3.one * 0.05f * size, Quaternion.identity, new Color(0.1f, 0.08f, 0.06f), new Color(0.1f, 0.08f, 0.06f), 0f, random, smooth: true);
                        // 何人かは小旗を振る
                        if (random.NextDouble() < 0.4)
                        {
                            var stick = local + Vector3.up * 0.5f * size + along * 0.35f;
                            group.AddCylinder(stick, 0.025f, 0.025f, 1.0f, 4, new Color(0.5f, 0.35f, 0.2f));
                            var flag = flags[random.Next(flags.Length)];
                            var top = stick + Vector3.up * 1.0f;
                            group.AddFlatTriangle(top, top - Vector3.up * 0.35f, top + along * 0.5f - Vector3.up * 0.17f, flag);
                            group.AddFlatTriangle(top, top + along * 0.5f - Vector3.up * 0.17f, top - Vector3.up * 0.35f, flag);
                        }
                    }

                    var go = group.ToGameObject("Crowd", parent, material, castShadows: false);
                    if (go == null) continue;
                    // 位置を原点に寄せて、跳ねる動きは transform で付ける
                    go.transform.position = new Vector3(p.x, ground, p.z);
                    var bounce = go.AddComponent<CrowdBounce>();
                    bounce.Configure((float)random.NextDouble() * 6f, 1.6f + (float)random.NextDouble() * 1.4f);
                    groups.Add(go.transform);
                }
            }

            // スタートの両岸と、ゴール前の両岸（ゴールのほうが多い）
            Crowd(course.StartSegment, 6, 60, -1f);
            Crowd(course.StartSegment, 6, 60, 1f);
            var goal = course.GoalSegment;
            Crowd(goal, goal.Length - 110, goal.Length + 2, -1f);
            Crowd(goal, goal.Length - 110, goal.Length + 2, 1f);
            stands.ToGameObject("Stands", parent, material);
        }

        /// <summary>実況席を置く場所（スタート区間の始まりからの距離 m・岸の向き）と大きさ。右岸は鳥居・桟橋がなく空いている。</summary>
        private const double BoothOffset = 16.0;
        private const float BoothSide = 1f;
        private const float BoothScale = 1.6f;

        /// <summary>実況席の場所と向き（川のほうを向く）。モデル（tools/blender/make_commentators.py）が無ければ null。</summary>
        private static Pose? PlanCommentaryBooth(RaceCourseGeometry geometry, DistanceField field, BankPlan plan)
        {
            if (!EnvironmentArt.Has("commentary_booth") || !EnvironmentArt.Has("commentator_otter") || !EnvironmentArt.Has("commentator_turtle")) return null;
            var segment = geometry.Course.StartSegment;
            double offset = Math.Min(BoothOffset, segment.Length * 0.5);
            float side = BoothSide;
            float half = geometry.WidthAt(segment, offset) / 2f;
            // 観客席より少し奥（席の奥行きのぶん）。石垣のある岸は土手の上
            float back = plan.Walled(segment, offset, side) ? 6.2f : 4.6f;
            var p = geometry.Point(segment, offset, side * (half + back));
            var (d, waterY) = field.Query(p.x, p.z, TerrainMargin + 10f);
            float ground = waterY + TerrainStyle.RiverHeight(Mathf.Max(d, 1.5f), p.x, p.z, plan.Hills);
            var facing = -geometry.Right(segment.ProgressAt(offset)) * side;
            return new Pose(new Vector3(p.x, ground, p.z), EnvironmentArt.Facing(facing));
        }

        /// <summary>
        /// 実況席（実況カワウソ・解説カメ）を置く。2人は別の GameObject にして、CommentatorBooth で動かす。
        /// </summary>
        private static bool BuildCommentaryBooth(Pose pose, Material material, Transform parent)
        {
            var root = new GameObject("CommentaryBooth").transform;
            root.SetParent(parent, false);
            root.position = pose.position;
            root.rotation = pose.rotation;
            root.localScale = Vector3.one * BoothScale;

            GameObject Model(string key, string name, bool castShadows = true)
            {
                var b = new MeshBuilder();
                EnvironmentArt.Place(b, key, 0, Vector3.zero, Quaternion.identity, Vector3.one);
                return b.ToGameObject(name, root, material, castShadows);
            }

            // 葉っぱの屋根の影で2人の顔が暗くならないように、席は影を落とさない
            Model("commentary_booth", "Booth", castShadows: false);
            // 位置は make_commentators.py の OTTER_AT / TURTLE_AT（Blender の x は Unity で向きが逆になる）。
            // 川から見て、向かって左にカワウソ・右にカメ
            var otter = Model("commentator_otter", "Announcer").transform;
            otter.localPosition = new Vector3(0.6f, 0.4f, 0.02f);
            var turtle = Model("commentator_turtle", "Analyst").transform;
            turtle.localPosition = new Vector3(-0.6f, 0.45f, 0.02f);
            root.gameObject.AddComponent<CommentatorBooth>().Configure(otter, turtle);
            return true;
        }

        private static void BuildShoreAndVegetation(RaceCourseGeometry geometry, DistanceField field, BankPlan plan, Material material, Material water, Transform parent, int seed)
        {
            var random = new System.Random(seed);
            var chunks = new Dictionary<int, MeshBuilder>();
            MeshBuilder Chunk(float z)
            {
                int key = Mathf.FloorToInt(z / ChunkLength);
                if (!chunks.TryGetValue(key, out var b)) chunks[key] = b = new MeshBuilder();
                return b;
            }

            var details = new Dictionary<int, MeshBuilder>();
            MeshBuilder Detail(float z)
            {
                int key = Mathf.FloorToInt(z / DetailChunkLength);
                if (!details.TryGetValue(key, out var b)) details[key] = b = new MeshBuilder();
                return b;
            }

            float Ground(float x, float z, out float d)
            {
                var (distance, waterY) = field.Query(x, z, TerrainMargin + 10f);
                d = distance;
                return waterY + TerrainStyle.RiverHeight(distance, x, z, plan.Hills);
            }

            bool Walled(FlowSegment segment, double offset, float side) => plan.Walled(segment, offset, side);
            float Distance(float x, float z) => field.Query(x, z, 20f).Item1;

            // 岸の作り（RiversideDressing）: 高い石垣と土手の上の柵・のぼり、水ぎわの岩、崖、並木、民家、川をまたぐ橋・鳥居、崖の滝
            RiversideDressing.BankWalls(geometry, plan, Distance, random, Chunk, Detail, parent, material);
            RiversideDressing.EdgeBoulders(geometry, plan, random, Chunk, Detail);
            RiversideDressing.Cliffs(geometry, plan, random, Chunk, Ground, parent, material);
            RiversideDressing.BankTrees(geometry, plan, random, Chunk, Ground);
            RiversideDressing.Houses(geometry, plan, random, Chunk, Ground);
            RiversideDressing.Crossings(geometry, plan, random, Chunk, Ground);
            RiversideDressing.Riverbed(geometry, plan, random, Detail, Ground);
            RiversideDressing.FallsAlongBanks(geometry, plan, Chunk, parent, water, material);

            // 里の川の、岩の岸の水ぎわの葦・がま（石垣の所は無し）
            foreach (var segment in geometry.Course.Segments)
            {
                if (CourseThemes.Rocky(plan.Theme, segment)) continue;
                for (double offset = 2; offset < segment.Length; offset += 3.0)
                {
                    float half = geometry.WidthAt(segment, offset) / 2f;
                    foreach (float side in new[] { -1f, 1f })
                    {
                        if (Walled(segment, offset, side) || random.NextDouble() > 0.3) continue;
                        var p = geometry.Point(segment, offset, side * (half + 0.15f + (float)random.NextDouble() * 0.3f));
                        float y = Ground(p.x, p.z, out float d);
                        if (d < 0.05f || d > 0.6f) continue;
                        if (random.NextDouble() < 0.4) RiversideProps.Cattails(Detail(p.z), new Vector3(p.x, y, p.z), 1.0f + (float)random.NextDouble() * 0.4f, random);
                        else NatureProps.Reeds(Detail(p.z), new Vector3(p.x, y, p.z), 1.0f + (float)random.NextDouble() * 0.5f, random);
                    }
                }
            }

            // 岸の上の茂みと花（art_reference の、花と緑に縁取られた岸）。石垣のすぐ外から土の道の手前まで
            foreach (var segment in geometry.Course.Segments)
            {
                for (double offset = 1; offset < segment.Length; offset += 2.6)
                {
                    float half = geometry.WidthAt(segment, offset) / 2f;
                    foreach (float side in new[] { -1f, 1f })
                    {
                        if (random.NextDouble() > 0.3) continue;
                        bool walled = Walled(segment, offset, side);
                        var p = geometry.Point(segment, offset + random.NextDouble() * 2.0, side * (half + (walled ? 4.1f : 2.4f) + (float)random.NextDouble() * 3.4f));
                        float y = Ground(p.x, p.z, out float d);
                        if (d < 1.6f || TerrainStyle.OnPath(d)) continue;
                        var ground = new Vector3(p.x, y - 0.04f, p.z);
                        if (random.NextDouble() < 0.42) NatureProps.Bush(Detail(p.z), ground, 0.65f + (float)random.NextDouble() * 0.5f, random);
                        else NatureProps.Flowers(Detail(p.z), ground, random);
                    }
                }
            }

            // 川辺の草むら（地面が平らな一色に見えないよう、カメラから見える近さに細かく散らす）
            foreach (var segment in geometry.Course.Segments)
            {
                for (double offset = 0; offset < segment.Length; offset += 1.1)
                {
                    float half = geometry.WidthAt(segment, offset) / 2f;
                    foreach (float side in new[] { -1f, 1f })
                    {
                        for (int k = 0; k < 3; k++)
                        {
                            // 川に近いほど密に（2乗で寄せる）
                            float t = (float)random.NextDouble();
                            var p = geometry.Point(segment, offset + random.NextDouble() * 1.1, side * (half + 1.6f + t * t * 26f));
                            float y = Ground(p.x, p.z, out float d);
                            if (d < 1.4f || TerrainStyle.OnPath(d) && random.NextDouble() < 0.85) continue;
                            NatureProps.GrassTuft(Detail(p.z), new Vector3(p.x, y - 0.02f, p.z), 0.8f + (float)random.NextDouble() * 0.6f, random);
                        }
                    }
                }
            }

            // 川辺の草地: 茂み・花・木（川に近いほど低いもの、遠いほど高い木）
            float minX = field.MinX - TerrainMargin + 5f;
            float maxX = field.MaxX + TerrainMargin - 5f;
            float minZ = field.MinZ - 30f;
            float maxZ = field.MaxZ + 50f;
            float area = (maxX - minX) * (maxZ - minZ);
            int attempts = Mathf.Min(16000, Mathf.RoundToInt(area / 14f));
            for (int i = 0; i < attempts; i++)
            {
                float x = Mathf.Lerp(minX, maxX, (float)random.NextDouble());
                float z = Mathf.Lerp(minZ, maxZ, (float)random.NextDouble());
                float y = Ground(x, z, out float d);
                if (d < 3.6f || TerrainStyle.OnPath(d)) continue;
                // 林と草原がまとまって出るよう、低い周波数のノイズで密度を変える
                float density = Mathf.PerlinNoise(x * 0.018f + 50f, z * 0.018f + 11f);
                double roll = random.NextDouble();
                var ground = new Vector3(x, y - 0.05f, z);
                // 川の近くほど木を多くして、川を緑で囲む（だだっ広い草原に見えないように）
                float near = Mathf.Clamp01(1f - (d - 6f) / 30f);
                if (d > 6f && roll < density * 0.12 + near * 0.05)
                {
                    // 遠くは軽い木にする（スマホでの描画を軽く）
                    if (d > 42f && RiversideDressing.LiteTree(Chunk(z), ground, 1.0f + (float)random.NextDouble() * 0.4f, random)) continue;
                    double kind = random.NextDouble();
                    if (d > 30f && kind < 0.45) NatureProps.PineTree(Chunk(z), ground, 0.9f + (float)random.NextDouble() * 0.7f, random);
                    // 川に近い所は桜を混ぜる（art_reference の里の川）
                    else if (d < 40f && kind < 0.32) RiversideProps.CherryTree(Chunk(z), ground, 0.85f + (float)random.NextDouble() * 0.5f, random);
                    else NatureProps.RoundTree(Chunk(z), ground, 0.8f + (float)random.NextDouble() * 0.6f, random);
                }
                else if (roll < 0.035 + density * 0.03 + near * 0.04)
                {
                    NatureProps.Bush(Detail(z), ground, 0.8f + (float)random.NextDouble() * 0.8f, random);
                }
                else if (d < 30f && roll < 0.14)
                {
                    // 草地の細かな花はシェーダーが描くので、花のかたまりは間引いて置く
                    NatureProps.Flowers(Detail(z), ground, random);
                }
            }

            // 丘の林（斜面ががらんと見えないよう、林のかたまりでおおう）。モデルが無ければ1本ずつの木
            RiversideDressing.Forests(new RiverBounds(minX, maxX, minZ, maxZ), random, Chunk, Ground);
            RiversideDressing.ValleyForest(geometry, plan, random, Chunk, Ground);
            int forestAttempts = EnvironmentArt.Has("forest") ? 0 : Mathf.Min(9000, Mathf.RoundToInt(area / 40f));
            for (int i = 0; i < forestAttempts; i++)
            {
                float x = Mathf.Lerp(minX, maxX, (float)random.NextDouble());
                float z = Mathf.Lerp(minZ, maxZ, (float)random.NextDouble());
                float y = Ground(x, z, out float d);
                if (d < 24f) continue;
                float density = Mathf.PerlinNoise(x * 0.022f + 90f, z * 0.022f + 37f);
                if (random.NextDouble() > (density - 0.42f) * 2.2f) continue;
                var ground = new Vector3(x, y - 0.1f, z);
                if (random.NextDouble() < 0.6) NatureProps.PineTree(Chunk(z), ground, 1.0f + (float)random.NextDouble() * 0.8f, random);
                else NatureProps.RoundTree(Chunk(z), ground, 1.0f + (float)random.NextDouble() * 0.6f, random);
            }

            BuildLandmarks(geometry, plan, random, Chunk, Detail, Ground);
            RiversideDressing.Showpieces(geometry, plan, random, Chunk, Ground, parent, material, water);

            foreach (var pair in chunks)
            {
                pair.Value.ToGameObject($"Nature {pair.Key}", parent, material);
            }

            foreach (var pair in details)
            {
                // 細かい物は影を落とさない（数が多く、影の描画が重いため）。遠い区切りはカメラが描かない
                var go = pair.Value.ToGameObject($"Detail {pair.Key}", parent, material, castShadows: false);
                if (go != null) go.layer = EnvironmentArt.DetailLayer;
            }
        }

        private delegate float GroundQuery(float x, float z, out float distance);

        /// <summary>
        /// 見せ場の小物: スタートとゴールの鳥居・灯籠・のぼり・柵、本流をまたぐ太鼓橋、穏やかな岸の蓮の葉（art_reference のコース資料）。
        /// </summary>
        private static void BuildLandmarks(RaceCourseGeometry geometry, BankPlan plan, System.Random random, System.Func<float, MeshBuilder> chunk,
            System.Func<float, MeshBuilder> detail, GroundQuery ground)
        {
            var course = geometry.Course;
            Color[] cloths = { new Color(0.88f, 0.24f, 0.18f), new Color(0.98f, 0.95f, 0.88f), new Color(0.3f, 0.62f, 0.38f), new Color(0.95f, 0.62f, 0.2f) };

            Vector3 Bank(FlowSegment segment, double offset, float side, float extra, out float distance)
            {
                offset = System.Math.Max(0, System.Math.Min(segment.Length, offset));
                float half = geometry.WidthAt(segment, offset) / 2f;
                var p = geometry.Point(segment, offset, side * (half + extra));
                float y = ground(p.x, p.z, out distance);
                return new Vector3(p.x, y, p.z);
            }

            void Stretch(FlowSegment segment, double from, double to, bool withTorii, float toriiSide)
            {
                if (segment.Length < 20) return;
                from = System.Math.Max(0, from);
                to = System.Math.Min(segment.Length, to);
                int k = 0;
                for (double offset = from; offset < to; offset += 9.0, k++)
                {
                    foreach (float side in new[] { -1f, 1f })
                    {
                        // 石垣のある岸は、土手の上に柵・のぼりが並んでいる（RiversideDressing.BankWalls）
                        if (plan.Walled(segment, offset, side)) continue;
                        var p = Bank(segment, offset, side, 3.4f, out float d);
                        if (d < 2f) continue;
                        var facing = geometry.Right(segment.ProgressAt(offset)) * -side;
                        RiversideProps.Banner(chunk(p.z), p, facing, cloths[(k + (side > 0 ? 1 : 0)) % cloths.Length]);
                        var f0 = Bank(segment, offset, side, 2.1f, out float d0);
                        var f1 = Bank(segment, System.Math.Min(to, offset + 8.6), side, 2.1f, out float d1);
                        if (d0 > 1f && d1 > 1f) RiversideProps.Fence(chunk(f0.z), f0, f1);
                    }
                }

                if (!withTorii) return;
                double at = (from + to) / 2;
                var torii = Bank(segment, at, toriiSide, 8f, out float td);
                if (td < 4f) return;
                var along = geometry.Tangent(segment.ProgressAt(at));
                RiversideProps.Torii(chunk(torii.z), torii, along, 5.2f, 5.6f);
                foreach (float s in new[] { -1f, 1f })
                {
                    var lantern = torii + along.normalized * 5.2f * s;
                    lantern.y = ground(lantern.x, lantern.z, out _);
                    RiversideProps.Lantern(chunk(lantern.z), lantern, random);
                }
            }

            // スタート・ゴール付近のにぎわい
            Stretch(course.StartSegment, 4, 80, true, -1f);
            if (EnvironmentArt.Has("pier") && course.StartSegment.Length > 30)
            {
                var pier = Bank(course.StartSegment, 22, -1f, 0.2f, out float pd);
                if (pd > 0f)
                {
                    var facing = geometry.Right(course.StartSegment.ProgressAt(22));
                    EnvironmentArt.Place(chunk(pier.z), "pier", 0, pier + Vector3.up * 0.1f, EnvironmentArt.Facing(facing), new Vector3(1f, 1f, 0.42f));
                }
            }

            // 区間の始まりの看板（チェックポイントの目印。art_reference ⑧）
            if (EnvironmentArt.Has("sign"))
            {
                int k = 0;
                foreach (var segment in course.Segments)
                {
                    if (segment.Length < 40) continue;
                    float side = k++ % 2 == 0 ? 1f : -1f;
                    var p = Bank(segment, 8, side, 3.2f, out float sd);
                    if (sd < 2.4f) continue;
                    var facing = geometry.Right(segment.ProgressAt(8)) * -side - geometry.Tangent(segment.ProgressAt(8)) * 0.6f;
                    EnvironmentArt.Place(chunk(p.z), "sign", 0, p, EnvironmentArt.Facing(facing), Vector3.one);
                }
            }
            Stretch(course.GoalSegment, course.GoalSegment.Length - 120, course.GoalSegment.Length - 4, true, 1f);

            var segments = course.Segments;

            // 穏やかな岸の蓮の葉（里の川は多めに。参考画像の、スイレンの間をすり抜けるエリア）
            bool villageTheme = plan.Theme == CourseTheme.Village || plan.Theme == CourseTheme.Bamboo;
            foreach (var segment in segments)
            {
                if (segment.HasTag(SegmentTags.Rapid) || segment.HasTag(SegmentTags.Waterfall) || segment.HasTag(SegmentTags.Whirlpool)) continue;
                for (double offset = 6; offset < segment.Length; offset += villageTheme ? 8.0 : 12.0)
                {
                    if (random.NextDouble() > (villageTheme ? 0.5 : 0.3)) continue;
                    float side = random.NextDouble() < 0.5 ? -1f : 1f;
                    float half = geometry.WidthAt(segment, offset) / 2f;
                    var p = geometry.Point(segment, offset, side * (half - 0.8f - (float)random.NextDouble() * 0.8f));
                    RiversideProps.LilyPads(detail(p.z), p, random);
                }
            }
        }

        private static void BuildMountains(RaceCourseGeometry geometry, Material material, Transform parent, int seed)
        {
            var random = new System.Random(seed ^ 0x6d7f);
            var b = new MeshBuilder();
            var center = geometry.Center(0.5);
            float reach = geometry.Length * 0.5f + 420f;
            // 地平の連山はカメラについて行く BuildSkyline が描く。連山のモデルが無いときだけ、ここで山の輪を置く
            int ring = EnvironmentArt.Has("mountain_range") ? 0 : 26;
            for (int i = 0; i < ring; i++)
            {
                float angle = i / 26f * Mathf.PI * 2f + (float)random.NextDouble() * 0.15f;
                float radius = reach * (0.85f + (float)random.NextDouble() * 0.3f);
                var p = center + new Vector3(Mathf.Cos(angle) * radius * 0.55f, -6f, Mathf.Sin(angle) * radius);
                float w = 110f + (float)random.NextDouble() * 120f;
                float h = 55f + (float)random.NextDouble() * 95f;
                var body = Color.Lerp(new Color(0.42f, 0.56f, 0.52f), new Color(0.50f, 0.60f, 0.62f), (float)random.NextDouble());
                var top = h > 120f ? new Color(0.92f, 0.95f, 0.98f) : Color.Lerp(body, Color.white, 0.2f);
                if (EnvironmentArt.Place(b, "mountain", random.Next(1000), p, Quaternion.Euler(0, random.Next(360), 0), new Vector3(w, h * 1.25f, w * 0.8f))) continue;
                b.AddBlob(p, new Vector3(w, h, w * 0.8f), Quaternion.Euler(0, random.Next(360), 0), body, top, 0.18f, random);
            }

            // 川沿いの里山（緑の丘を川の両側に並べて、谷の中を流れているように見せる）
            var samples = SampleRiver(geometry);
            for (int i = 0; i < samples.Count; i += 60)
            {
                var s = samples[i];
                var next = samples[Mathf.Min(samples.Count - 1, i + 1)].Position - s.Position;
                if (next.sqrMagnitude < 0.01f) continue;
                var across = Vector3.Cross(Vector3.up, next.normalized);
                foreach (float side in new[] { -1f, 1f })
                {
                    float dist = s.HalfWidth + 150f + (float)random.NextDouble() * 70f;
                    var p = s.Position + across * (side * dist) + Vector3.down * 4f;
                    float w = 55f + (float)random.NextDouble() * 45f;
                    float h = 26f + (float)random.NextDouble() * 26f;
                    var forest = Color.Lerp(new Color(0.24f, 0.46f, 0.26f), new Color(0.36f, 0.56f, 0.3f), (float)random.NextDouble());
                    if (EnvironmentArt.Place(b, "hill", random.Next(1000), p, Quaternion.Euler(0, random.Next(360), 0), new Vector3(w, h, w * 0.9f))) continue;
                    b.AddBlob(p, new Vector3(w, h, w * 0.9f), Quaternion.Euler(0, random.Next(360), 0), forest * 0.85f, Color.Lerp(forest, new Color(0.6f, 0.75f, 0.4f), 0.3f), 0.12f, random, smooth: true);
                }
            }

            // ゴールの向こうに、ひときわ高い山（MOST HIGHER RIVER の源。最高峰を遠景に見せる: 02 §2）
            var far = geometry.Center(1.0) + geometry.Tangent(1.0) * 520f + Vector3.down * 10f;
            if (ring > 0 && !EnvironmentArt.Place(b, "mountain", 0, far, Quaternion.Euler(0, 20, 0), new Vector3(190f, 290f, 170f)))
                b.AddBlob(far, new Vector3(190f, 230f, 170f), Quaternion.Euler(0, 20, 0), new Color(0.46f, 0.55f, 0.62f), new Color(0.96f, 0.97f, 1f), 0.16f, random);
            b.ToGameObject("Mountains", parent, material, castShadows: false);
        }

        /// <summary>
        /// 地平に連なる青い雪山（参考画像の遠景）。カメラの水平位置について行くので、コースのどこからでも地平に見える。
        /// 手前の列は低く濃く、奥の列は高く霞ませて重ねる。滝のコースは山を高く。
        /// </summary>
        private static void BuildSkyline(RaceCourseGeometry geometry, BankPlan plan, Material material, Transform parent, int seed)
        {
            float tall = plan.Theme == CourseTheme.Falls ? 1.35f : plan.Theme == CourseTheme.Rapids ? 1.15f
                : plan.Theme == CourseTheme.Bamboo ? 1.1f : plan.Theme == CourseTheme.Riverbed ? 0.8f : plan.Theme == CourseTheme.Town ? 0.9f : 1f;
            // 高さはコースのいちばん低い水面より下に固定（ふもとは手前の丘と林に隠れる）
            float low = Mathf.Min(geometry.Center(0.0).y, geometry.Center(1.0).y);
            var center = geometry.Center(0.5);
            var go = Skyline(parent, material, new Vector3(center.x, low - 18f, center.z), 1f, tall, seed);
            if (go != null) go.AddComponent<SkylineFollow>().Configure(false, 0f);
        }

        /// <summary>
        /// 地平の連山（3列）を center のまわりに置く。distance は半径・幅の倍率（ホームは近く小さく）、tall は高さの倍率。
        /// 連山のモデルが無ければ null。ホームの景色（HomeScenery）からも使う。
        /// </summary>
        internal static GameObject Skyline(Transform parent, Material material, Vector3 center, float distance, float tall, int seed)
        {
            if (!EnvironmentArt.Has("mountain_range")) return null;
            var random = new System.Random(seed ^ 0x5a17);
            var b = new MeshBuilder();
            // (半径, 数, 幅の半分, 高さ)
            var layers = new[] { (400f, 15, 170f, 60f), (580f, 14, 230f, 105f), (800f, 12, 300f, 170f) };
            foreach (var (radius, count, halfWidth, height) in layers)
            {
                float start = (float)random.NextDouble() * Mathf.PI * 2f;
                for (int i = 0; i < count; i++)
                {
                    float angle = start + (i + (float)random.NextDouble() * 0.4f) / count * Mathf.PI * 2f;
                    var dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    float r = radius * distance * (0.94f + (float)random.NextDouble() * 0.12f);
                    float w = halfWidth * distance * (0.8f + (float)random.NextDouble() * 0.4f);
                    float h = height * distance * tall * (0.75f + (float)random.NextDouble() * 0.5f);
                    // 正面（連山の横長の面）を真ん中（カメラ）へ向ける
                    EnvironmentArt.Place(b, "mountain_range", random.Next(1000), dir * r, EnvironmentArt.Facing(-dir), new Vector3(w, h, w * 0.45f));
                }
            }

            var go = b.ToGameObject("Skyline", parent, material, castShadows: false);
            if (go == null) return null;
            go.GetComponent<MeshRenderer>().receiveShadows = false;
            go.transform.position = center;
            return go;
        }

        /// <summary>
        /// 桜の花びら（参考画像の、川面に浮かぶ花びらと宙を舞う花びら）。川面の花びらは岸寄りに散らし、宙の花びらはカメラのまわりで舞う。
        /// 岩場の急流は少なめ。
        /// </summary>
        private static void BuildFloatingPetals(RaceCourseGeometry geometry, FlowField flow, BankPlan plan, Material material, Transform parent, int seed)
        {
            var random = new System.Random(seed ^ 0x7e7a);
            float density = plan.Theme == CourseTheme.Rapids ? 0.35f : plan.Theme == CourseTheme.Riverbed ? 0.5f : 1f;
            var details = new Dictionary<int, MeshBuilder>();
            Color[] pinks = { new Color(1f, 0.78f, 0.86f), new Color(1f, 0.86f, 0.91f), new Color(0.98f, 0.68f, 0.8f) };
            foreach (var segment in geometry.Course.Segments)
            {
                bool rough = segment.HasTag(SegmentTags.Rapid) || segment.HasTag(SegmentTags.Waterfall);
                for (double offset = 0.5; offset < segment.Length; offset += 0.8)
                {
                    if (random.NextDouble() > density * (rough ? 0.3 : 1.0)) continue;
                    float half = geometry.WidthAt(segment, offset) / 2f;
                    // 岸寄りほど多く（よどみにたまる）
                    float u = 1f - (float)(random.NextDouble() * random.NextDouble());
                    float side = random.NextDouble() < 0.5 ? -1f : 1f;
                    var p = geometry.Point(segment, offset, side * u * (half - 0.2f)) + Vector3.up * 0.06f;
                    int key = Mathf.FloorToInt(p.z / DetailChunkLength);
                    if (!details.TryGetValue(key, out var b)) details[key] = b = new MeshBuilder();
                    float a = (float)random.NextDouble() * Mathf.PI * 2f;
                    float size = 0.13f + (float)random.NextDouble() * 0.08f;
                    var f = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * size;
                    var r = new Vector3(-f.z, 0f, f.x) * 0.7f;
                    var c = pinks[random.Next(pinks.Length)];
                    // 花びらの形（先がとがったひし形）
                    b.AddFlatTriangle(p - f, p + r, p + f * 0.8f, c);
                    b.AddFlatTriangle(p - f, p + f * 0.8f, p - r, c);
                }
            }

            foreach (var pair in details)
            {
                var go = pair.Value.ToGameObject($"Petals {pair.Key}", parent, material, castShadows: false);
                if (go != null) go.layer = EnvironmentArt.DetailLayer;
            }

            if (plan.Theme != CourseTheme.Rapids && plan.Theme != CourseTheme.Riverbed) AddPetalDrift(parent, material, plan.Theme == CourseTheme.Village || plan.Theme == CourseTheme.Town ? 14f : 9f);
        }

        /// <summary>宙を舞う桜の花びら（カメラのまわりの空間に、ゆっくり降らせる）。</summary>
        private static void AddPetalDrift(Transform parent, Material material, float rate)
        {
            // 表と裏のひし形。法線は上向きでカメラへ向けて描く（陰で暗くならないように。RiversideDressing.LitBit）
            var mesh = RiversideDressing.LitBit("Petal");

            var go = new GameObject("PetalDrift");
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.duration = 5f;
            main.startLifetime = 7f;
            main.startSpeed = 0.4f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.24f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.82f, 0.9f), new Color(1f, 0.66f, 0.8f));
            main.gravityModifier = 0.02f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 220;
            main.prewarm = true;
            var emission = ps.emission;
            emission.rateOverTime = rate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(34f, 9f, 34f);
            var rotation = ps.rotationOverLifetime;
            rotation.enabled = true;
            rotation.z = new ParticleSystem.MinMaxCurve(-2f, 2f);
            // ひらひら回って見えるよう、横幅を伸び縮みさせる
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.separateAxes = true;
            var flutter = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.25f, 0.35f), new Keyframe(0.5f, 1f), new Keyframe(0.75f, 0.35f), new Keyframe(1f, 1f));
            size.x = new ParticleSystem.MinMaxCurve(1f, flutter);
            size.y = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Constant(0f, 1f, 1f));
            size.z = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Constant(0f, 1f, 1f));
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.6f;
            noise.frequency = 0.3f;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.alignment = ParticleSystemRenderSpace.View;
            renderer.mesh = mesh;
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            // カメラの少し上で舞わせる（カメラについて行く）
            go.AddComponent<SkylineFollow>().Configure(true, 1.5f);
            ps.Play();
        }

        // ---------------- スタート・ゴール ----------------

        private static void BuildGates(RaceCourseGeometry geometry, Material terrain, Material line, Transform parent)
        {
            var course = geometry.Course;
            CreateLine("StartLine", geometry, course.StartSegment, 0.0, line, parent);
            CreateLine("GoalLine", geometry, course.GoalSegment, course.GoalSegment.Length, line, parent);

            var b = new MeshBuilder();
            // スタートの門（青い横断幕）。カメラ（上流）から正面が見えるよう、上流を向ける
            var startCenter = geometry.Point(course.StartSegment, 0.0, 0f);
            float startWidth = geometry.WidthAt(course.StartSegment, 0.0) + 3.2f;
            if (!EnvironmentArt.Place(b, "gate_start", 0, startCenter + Vector3.down * 0.3f, EnvironmentArt.Facing(-geometry.Tangent(course.StartSegment.ProgressAt(0.0))),
                    new Vector3(startWidth / EnvironmentArt.GateWidth, 1f, 1f)))
                AddGate(b, geometry, course.StartSegment, 0.0, new Color(0.30f, 0.62f, 0.85f));
            // ゴールは市松模様の GOAL の門（art_reference のゴールゲート）
            var goal = course.GoalSegment;
            double goalProgress = goal.ProgressAt(goal.Length);
            // 上流（カメラの側）へ正面を向ける
            var goalGround = geometry.Point(goal, goal.Length, 0f) + Vector3.down * 0.3f;
            RiversideProps.GoalArch(b, goalGround, -geometry.Right(goalProgress), geometry.WidthAt(goal, goal.Length) + 3.2f);
            b.ToGameObject("Gates", parent, terrain);
            if (EnvironmentArt.Has("gate_goal")) AddGoalText(goalGround, geometry.Tangent(goalProgress), parent);
        }

        /// <summary>ゴールの横断幕の真ん中（白い帯）に「GOAL!」の文字を置く（上流＝カメラの側から読める向き）。</summary>
        private static void AddGoalText(Vector3 ground, Vector3 tangent, Transform parent)
        {
            var font = NagaRace.Presentation.App.UiKit.BoldFont != null ? NagaRace.Presentation.App.UiKit.BoldFont : NagaRace.Presentation.App.UiKit.Font;
            if (font == null) return;
            var go = new GameObject("GoalText");
            go.transform.SetParent(parent, false);
            var flat = new Vector3(tangent.x, 0f, tangent.z).normalized;
            // 横断幕の布はゲートの上流側 0.36 m。その少し手前に浮かせる
            go.transform.position = ground + Vector3.up * 4.22f - flat * 0.48f;
            go.transform.rotation = Quaternion.LookRotation(-flat, Vector3.up);
            var text = go.AddComponent<TextMesh>();
            text.font = font;
            text.text = "GOAL!";
            text.fontSize = 96;
            text.characterSize = 0.1f;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.color = new Color(0.86f, 0.2f, 0.16f);
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        }

        private static void AddGate(MeshBuilder b,RaceCourseGeometry geometry, FlowSegment segment, double offset, Color banner)
        {
            float half = geometry.WidthAt(segment, offset) / 2f + 1.6f;
            var right = geometry.Right(segment.ProgressAt(offset));
            var center = geometry.Point(segment, offset, 0f);
            var wood = new Color(0.55f, 0.40f, 0.27f);
            var left = center - right * half;
            var rightPost = center + right * half;
            b.AddCylinder(left + Vector3.down * 0.3f, 0.22f, 0.18f, 4.6f, 7, wood);
            b.AddCylinder(rightPost + Vector3.down * 0.3f, 0.22f, 0.18f, 4.6f, 7, wood);

            // 横に渡した旗（板）
            var forward = Vector3.Cross(right, Vector3.up).normalized;
            var top = Vector3.up * 3.9f;
            var a = left + top;
            var c = rightPost + top;
            var down = Vector3.down * 0.9f;
            var thick = forward * 0.08f;
            b.AddFlatTriangle(a + thick, c + thick, c + down + thick, banner);
            b.AddFlatTriangle(a + thick, c + down + thick, a + down + thick, banner);
            b.AddFlatTriangle(c - thick, a - thick, a + down - thick, banner);
            b.AddFlatTriangle(c - thick, a + down - thick, c + down - thick, banner);
        }

        private static void CreateLine(string name, RaceCourseGeometry geometry, FlowSegment segment, double offset, Material material, Transform parent)
        {
            var line = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.Object.Destroy(line.GetComponent<Collider>());
            line.name = name;
            line.transform.SetParent(parent, false);
            double progress = segment.ProgressAt(offset);
            line.transform.position = geometry.Point(segment, offset, 0f) + Vector3.up * 0.06f;
            line.transform.rotation = Quaternion.LookRotation(geometry.Tangent(progress));
            line.transform.localScale = new Vector3((float)segment.Width + 2f, 0.06f, 0.5f);
            line.GetComponent<Renderer>().sharedMaterial = material;
        }

        private static int StableHash(string text)
        {
            unchecked
            {
                int hash = 23;
                foreach (char ch in text ?? string.Empty) hash = hash * 31 + ch;
                return hash & 0x7fffffff;
            }
        }
    }
}
