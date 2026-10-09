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
        private const float WaterRowSpacing = 1.5f;
        private const int WaterColumns = 19;
        /// <summary>水面を川幅より少し外まで広げ、岸の地形と自然に交わらせる。</summary>
        private const float WaterOverhang = 1.15f;
        private const float TerrainCell = 3f;
        private const float TerrainMargin = 75f;
        private const float BucketSize = 8f;
        private const float ChunkLength = 220f;

        private struct RiverSample
        {
            public Vector3 Position;
            public float HalfWidth;
        }

        public static Transform Build(RaceCourseGeometry geometry, FlowField flow, Material water, Material terrain, Material line)
        {
            var root = new GameObject("RiverEnvironment").transform;
            int seed = StableHash(geometry.Course.Id);

            BuildWater(geometry, flow, water, root);
            var samples = SampleRiver(geometry);
            var field = new DistanceField(samples);
            BuildTerrain(geometry, field, terrain, root, seed);
            BuildRiverRocks(geometry, flow, terrain, root, seed);
            BuildShoreAndVegetation(geometry, field, terrain, root, seed);
            BuildMountains(geometry, terrain, root, seed);
            BuildGates(geometry, terrain, line, root);
            return root;
        }

        // ---------------- 水面 ----------------

        private static void BuildWater(RaceCourseGeometry geometry, FlowField flow, Material material, Transform parent)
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
                        float foam = Foam(segment, flow, offset, meters, u);
                        b.AddVertex(position, Vector3.up, new Color(core, whirl, depth, rough), new Vector2(meters, distance), new Vector2((float)segment.BaseFlowSpeed * multiplier, foam));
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

            // ゴールの先の流れ（流れていく先が途切れないように）
            var goal = geometry.Course.GoalSegment;
            var runOut = new MeshBuilder();
            var start = geometry.Point(goal, goal.Length, 0f);
            var forward = geometry.Tangent(1.0);
            var right = geometry.Right(1.0);
            float half = (float)goal.Width / 2f;
            for (int i = 0; i <= 20; i++)
            {
                float d = i * 3f;
                for (int j = 0; j < WaterColumns; j++)
                {
                    float u = (-1f + 2f * j / (WaterColumns - 1)) * WaterOverhang;
                    var p = start + forward * d + right * u * half;
                    runOut.AddVertex(p, Vector3.up, new Color(0f, 0f, 0.6f * (1f - u * u), 0.1f), new Vector2(u * half, geometry.Length + d), new Vector2((float)goal.BaseFlowSpeed * 0.6f, Mathf.Clamp01((Mathf.Abs(u) - 0.8f) * 3f)));
                }

                if (i > 0)
                {
                    int a = (i - 1) * WaterColumns;
                    int c = i * WaterColumns;
                    for (int j = 0; j < WaterColumns - 1; j++)
                    {
                        runOut.AddTriangle(a + j, c + j, a + j + 1);
                        runOut.AddTriangle(a + j + 1, c + j, c + j + 1);
                    }
                }
            }

            runOut.ToGameObject("Water RunOut", parent, material, castShadows: false);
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

        private static float Foam(FlowSegment segment, FlowField flow, double offset, float meters, float u)
        {
            // 岸際の泡
            float foam = Mathf.Clamp01((Mathf.Abs(u) - 0.95f) / 0.2f) * 0.45f;
            if (segment.HasTag(SegmentTags.Waterfall)) foam = Mathf.Max(foam, 0.65f);
            else if (segment.HasTag(SegmentTags.Rapid)) foam = Mathf.Max(foam, 0.18f);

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

            // ゴールの先の流れ
            var goal = geometry.Course.GoalSegment;
            var end = geometry.Point(goal, goal.Length, 0f);
            for (int i = 1; i <= 20; i++)
            {
                samples.Add(new RiverSample { Position = end + geometry.Tangent(1.0) * (i * 3f), HalfWidth = (float)goal.Width / 2f });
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

        private static void BuildTerrain(RaceCourseGeometry geometry, DistanceField field, Material material, Transform parent, int seed)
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
            for (int iz = 0; iz < nzTotal; iz++)
            {
                float z = minZ + iz * TerrainCell;
                for (int ix = 0; ix < nx; ix++)
                {
                    float x = minX + ix * TerrainCell;
                    var (d, waterY) = field.Query(x, z, TerrainMargin + 10f);
                    heights[ix, iz] = waterY + TerrainStyle.Height(d, x, z);
                    colors[ix, iz] = TerrainStyle.Color(d, x, z);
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
                        b.AddVertex(new Vector3(x, heights[ix, iz], z), normal, colors[ix, iz]);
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

        private static void BuildShoreAndVegetation(RaceCourseGeometry geometry, DistanceField field, Material material, Transform parent, int seed)
        {
            var random = new System.Random(seed);
            var chunks = new Dictionary<int, MeshBuilder>();
            MeshBuilder Chunk(float z)
            {
                int key = Mathf.FloorToInt(z / ChunkLength);
                if (!chunks.TryGetValue(key, out var b)) chunks[key] = b = new MeshBuilder();
                return b;
            }

            float Ground(float x, float z, out float d)
            {
                var (distance, waterY) = field.Query(x, z, TerrainMargin + 10f);
                d = distance;
                return waterY + TerrainStyle.Height(distance, x, z);
            }

            // 岸に沿って: 小石・葦
            foreach (var segment in geometry.Course.Segments)
            {
                for (double offset = 2; offset < segment.Length; offset += 3.0)
                {
                    float half = geometry.WidthAt(segment, offset) / 2f;
                    foreach (float side in new[] { -1f, 1f })
                    {
                        if (random.NextDouble() < 0.45)
                        {
                            var p = geometry.Point(segment, offset, side * (half + 0.4f + (float)random.NextDouble() * 1.6f));
                            float y = Ground(p.x, p.z, out float d);
                            if (d >= 0.1f) NatureProps.Rock(Chunk(p.z), new Vector3(p.x, y + 0.05f, p.z), new Vector3(0.35f, 0.22f, 0.3f) * (0.6f + (float)random.NextDouble()), random, mossy: random.NextDouble() < 0.3);
                        }

                        if (random.NextDouble() < 0.3)
                        {
                            var p = geometry.Point(segment, offset, side * (half + 0.2f + (float)random.NextDouble() * 1.2f));
                            float y = Ground(p.x, p.z, out float d);
                            if (d >= 0.05f && d < 2.5f)
                            {
                                if (random.NextDouble() < 0.35) RiversideProps.Cattails(Chunk(p.z), new Vector3(p.x, y, p.z), 0.9f + (float)random.NextDouble() * 0.4f, random);
                                else NatureProps.Reeds(Chunk(p.z), new Vector3(p.x, y, p.z), 0.9f + (float)random.NextDouble() * 0.5f, random);
                            }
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
            int attempts = Mathf.Min(9000, Mathf.RoundToInt(area / 22f));
            for (int i = 0; i < attempts; i++)
            {
                float x = Mathf.Lerp(minX, maxX, (float)random.NextDouble());
                float z = Mathf.Lerp(minZ, maxZ, (float)random.NextDouble());
                float y = Ground(x, z, out float d);
                if (d < 4.5f) continue;
                // 林と草原がまとまって出るよう、低い周波数のノイズで密度を変える
                float density = Mathf.PerlinNoise(x * 0.018f + 50f, z * 0.018f + 11f);
                double roll = random.NextDouble();
                var ground = new Vector3(x, y - 0.05f, z);
                if (d > 9f && roll < density * 0.16)
                {
                    double kind = random.NextDouble();
                    if (d > 30f && kind < 0.45) NatureProps.PineTree(Chunk(z), ground, 0.9f + (float)random.NextDouble() * 0.7f, random);
                    // 川に近い所は桜を混ぜる（art_reference の里の川）
                    else if (d < 40f && kind < 0.32) RiversideProps.CherryTree(Chunk(z), ground, 0.85f + (float)random.NextDouble() * 0.5f, random);
                    else NatureProps.RoundTree(Chunk(z), ground, 0.8f + (float)random.NextDouble() * 0.6f, random);
                }
                else if (roll < 0.06 + density * 0.05)
                {
                    NatureProps.Bush(Chunk(z), ground, 0.8f + (float)random.NextDouble() * 0.7f, random);
                }
                else if (d < 25f && roll < 0.16)
                {
                    NatureProps.Flowers(Chunk(z), ground, random);
                }
            }

            BuildLandmarks(geometry, random, Chunk, Ground);

            foreach (var pair in chunks)
            {
                pair.Value.ToGameObject($"Nature {pair.Key}", parent, material);
            }
        }

        private delegate float GroundQuery(float x, float z, out float distance);

        /// <summary>
        /// 見せ場の小物: スタートとゴールの鳥居・灯籠・のぼり・柵、本流をまたぐ太鼓橋、穏やかな岸の蓮の葉（art_reference のコース資料）。
        /// </summary>
        private static void BuildLandmarks(RaceCourseGeometry geometry, System.Random random, System.Func<float, MeshBuilder> chunk, GroundQuery ground)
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
            Stretch(course.GoalSegment, course.GoalSegment.Length - 120, course.GoalSegment.Length - 4, true, 1f);

            // 本流（分岐の外）をまたぐ太鼓橋を2本まで
            int bridges = 0;
            var segments = course.Segments;
            for (int i = segments.Count / 3; i < segments.Count && bridges < 2; i += System.Math.Max(1, segments.Count / 3))
            {
                var segment = segments[i];
                if (segment.Length < 60 || segment == course.StartSegment || segment == course.GoalSegment) continue;
                if (!course.IsArticulationNode(segment.StartNode) || !course.IsArticulationNode(segment.EndNode)) continue;
                if (segment.HasTag(SegmentTags.Waterfall)) continue;
                double at = segment.Length * 0.5;
                var a = Bank(segment, at, -1f, 4.5f, out float da);
                var c = Bank(segment, at, 1f, 4.5f, out float dc);
                if (da < 1f || dc < 1f) continue;
                RiversideProps.ArchBridge(chunk((a.z + c.z) / 2f), a, c, 6.8f, 3.2f);
                bridges++;
            }

            // 穏やかな岸の蓮の葉
            foreach (var segment in segments)
            {
                if (segment.HasTag(SegmentTags.Rapid) || segment.HasTag(SegmentTags.Waterfall) || segment.HasTag(SegmentTags.Whirlpool)) continue;
                for (double offset = 6; offset < segment.Length; offset += 11.0)
                {
                    if (random.NextDouble() > 0.4) continue;
                    float side = random.NextDouble() < 0.5 ? -1f : 1f;
                    float half = geometry.WidthAt(segment, offset) / 2f;
                    var p = geometry.Point(segment, offset, side * (half - 0.8f - (float)random.NextDouble() * 0.8f));
                    RiversideProps.LilyPads(chunk(p.z), p, random);
                }
            }
        }

        private static void BuildMountains(RaceCourseGeometry geometry, Material material, Transform parent, int seed)
        {
            var random = new System.Random(seed ^ 0x6d7f);
            var b = new MeshBuilder();
            var center = geometry.Center(0.5);
            float reach = geometry.Length * 0.5f + 420f;
            for (int i = 0; i < 26; i++)
            {
                float angle = i / 26f * Mathf.PI * 2f + (float)random.NextDouble() * 0.15f;
                float radius = reach * (0.85f + (float)random.NextDouble() * 0.3f);
                var p = center + new Vector3(Mathf.Cos(angle) * radius * 0.55f, -6f, Mathf.Sin(angle) * radius);
                float w = 110f + (float)random.NextDouble() * 120f;
                float h = 55f + (float)random.NextDouble() * 95f;
                var body = Color.Lerp(new Color(0.42f, 0.56f, 0.52f), new Color(0.50f, 0.60f, 0.62f), (float)random.NextDouble());
                var top = h > 120f ? new Color(0.92f, 0.95f, 0.98f) : Color.Lerp(body, Color.white, 0.2f);
                b.AddBlob(p, new Vector3(w, h, w * 0.8f), Quaternion.Euler(0, random.Next(360), 0), body, top, 0.18f, random);
            }

            // ゴールの向こうに、ひときわ高い山（MOST HIGHER RIVER の源。最高峰を遠景に見せる: 02 §2）
            var far = geometry.Center(1.0) + geometry.Tangent(1.0) * 520f + Vector3.down * 10f;
            b.AddBlob(far, new Vector3(190f, 230f, 170f), Quaternion.Euler(0, 20, 0), new Color(0.46f, 0.55f, 0.62f), new Color(0.96f, 0.97f, 1f), 0.16f, random);
            b.ToGameObject("Mountains", parent, material, castShadows: false);
        }

        // ---------------- スタート・ゴール ----------------

        private static void BuildGates(RaceCourseGeometry geometry, Material terrain, Material line, Transform parent)
        {
            var course = geometry.Course;
            CreateLine("StartLine", geometry, course.StartSegment, 0.0, line, parent);
            CreateLine("GoalLine", geometry, course.GoalSegment, course.GoalSegment.Length, line, parent);

            var b = new MeshBuilder();
            AddGate(b, geometry, course.StartSegment, 0.0, new Color(0.30f, 0.62f, 0.85f));
            // ゴールは市松模様の GOAL の門（art_reference のゴールゲート）
            var goal = course.GoalSegment;
            double goalProgress = goal.ProgressAt(goal.Length);
            RiversideProps.GoalArch(b, geometry.Point(goal, goal.Length, 0f) + Vector3.down * 0.3f, geometry.Right(goalProgress), geometry.WidthAt(goal, goal.Length) + 3.2f);
            b.ToGameObject("Gates", parent, terrain);
        }

        private static void AddGate(MeshBuilder b, RaceCourseGeometry geometry, FlowSegment segment, double offset, Color banner)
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
