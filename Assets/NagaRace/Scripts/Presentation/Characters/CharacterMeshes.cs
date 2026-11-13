using System.Collections.Generic;
using NagaRace.Domain.Characters;
using UnityEngine;

namespace NagaRace.Presentation.Characters
{
    /// <summary>
    /// 仮キャラクターの形をコードで作る（正式モデルが来るまでの代わり。06）。
    /// - 冠: 頭の後ろに立つ葉っぱ（種族ごとの輪郭）
    /// - 舟: 乗っている葉っぱの舟
    /// - 顔: 体（球）の表面に沿った曲面。表情テクスチャを貼る
    /// どれも両面ポリゴンで、色は頂点カラー（VertexColorLit）。
    /// </summary>
    public static class CharacterMeshes
    {
        private static readonly Dictionary<string, Mesh> Cache = new Dictionary<string, Mesh>();

        /// <summary>葉っぱの冠。XY 平面（+Y が上）に広がり、ふちが少し +Z（顔の側）へ反る。大きさは直径およそ 2。</summary>
        /// <param name="pattern">模様（Q-41）。頂点カラーで描く。</param>
        /// <param name="strength">模様の濃さ（0〜1）。</param>
        public static Mesh Crown(LeafShape shape, Color leaf, LeafPattern pattern = LeafPattern.None, float strength = 0f)
        {
            strength = Mathf.Round(Mathf.Clamp01(strength) * 10f) / 10f;
            string key = $"crown {shape} {ColorUtility.ToHtmlStringRGB(leaf)} {pattern} {strength}";
            if (Cache.TryGetValue(key, out var cached) && cached != null) return cached;

            const int ringCount = 4;
            const int segments = 120;
            var vertices = new List<Vector3>();
            var colors = new List<Color>();
            var inner = Color.Lerp(leaf, Color.white, 0.12f);
            var edge = leaf * 0.88f;
            edge.a = 1f;
            vertices.Add(Vector3.zero);
            colors.Add(inner);
            for (int ring = 1; ring <= ringCount; ring++)
            {
                float t = ring / (float)ringCount;
                for (int i = 0; i < segments; i++)
                {
                    float angle = i * Mathf.PI * 2f / segments;
                    float r = CrownRadius(shape, angle) * t;
                    var p = new Vector3(Mathf.Cos(angle) * r, Mathf.Sin(angle) * r, 0f);
                    p.z = 0.22f * r * r;
                    vertices.Add(p);
                    // 葉脈: 葉先へ向かう筋を少し濃くする
                    float vein = Mathf.Pow(Mathf.Abs(Mathf.Cos(angle * VeinCount(shape) * 0.5f)), 40f) * t;
                    var c = Color.Lerp(inner, edge, t * t) * (1f - vein * 0.25f);
                    c = ApplyPattern(c, pattern, strength, p.x, p.y, t, angle, vein);
                    c.a = 1f;
                    colors.Add(c);
                }
            }

            var triangles = new List<int>();
            for (int i = 0; i < segments; i++)
            {
                int n = (i + 1) % segments;
                AddDoubleSided(triangles, 0, 1 + i, 1 + n);
            }

            for (int ring = 1; ring < ringCount; ring++)
            {
                int a0 = 1 + (ring - 1) * segments;
                int b0 = 1 + ring * segments;
                for (int i = 0; i < segments; i++)
                {
                    int n = (i + 1) % segments;
                    AddDoubleSided(triangles, a0 + i, b0 + i, b0 + n);
                    AddDoubleSided(triangles, a0 + i, b0 + n, a0 + n);
                }
            }

            var mesh = Build(key, vertices, colors, triangles);
            Cache[key] = mesh;
            return mesh;
        }

        /// <summary>
        /// 正式モデルの頂点カラーに模様（Q-41）を重ねたメッシュ（元のメッシュは変えない。同じ組み合わせは使い回す）。
        /// 葉の部分（uv0.x = 葉らしさ）にだけ掛ける。葉の中心は高さの 4 割あたりとみなす。
        /// </summary>
        public static Mesh PatternedModel(Mesh source, LeafPattern pattern, float strength)
        {
            strength = Mathf.Round(Mathf.Clamp01(strength) * 10f) / 10f;
            if (source == null || pattern == LeafPattern.None || strength <= 0f || !source.isReadable) return source;
            string key = $"model {source.GetInstanceID()} {pattern} {strength}";
            if (Cache.TryGetValue(key, out var cached) && cached != null) return cached;

            var mesh = Object.Instantiate(source);
            mesh.name = $"{source.name} {pattern}";
            var vertices = mesh.vertices;
            var colors = mesh.colors;
            // テクスチャを焼いたモデルはマスクが uv1（uv0 はテクスチャの座標）
            var uvs = mesh.uv2 != null && mesh.uv2.Length == vertices.Length ? mesh.uv2 : mesh.uv;
            if (colors.Length != vertices.Length || uvs.Length != vertices.Length) return source;
            var bounds = mesh.bounds;
            var center = new Vector2(0f, bounds.min.y + bounds.size.y * 0.42f);
            float radius = Mathf.Max(bounds.size.x, bounds.size.y) * 0.5f;
            for (int i = 0; i < vertices.Length; i++)
            {
                float leaf = uvs[i].x;
                if (leaf <= 0.01f) continue;
                float x = vertices[i].x / radius;
                float y = (vertices[i].y - center.y) / radius;
                float t = Mathf.Clamp01(Mathf.Sqrt(x * x + y * y));
                float angle = Mathf.Atan2(y, x);
                var patterned = ApplyPattern(colors[i], pattern, strength, x, y, t, angle, uvs[i].y);
                var c = Color.Lerp(colors[i], patterned, leaf);
                c.a = colors[i].a;
                colors[i] = c;
            }

            mesh.colors = colors;
            Cache[key] = mesh;
            return mesh;
        }

        /// <summary>模様の色（Q-41）。x, y は葉の上の位置、t は中心 0〜ふち 1。</summary>
        private static Color ApplyPattern(Color c, LeafPattern pattern, float strength, float x, float y, float t, float angle, float vein)
        {
            switch (pattern)
            {
                case LeafPattern.Variegated:
                {
                    // 斑入り: 白っぽいまだら
                    float n = Mathf.Sin(x * 7.3f + y * 3.1f) * Mathf.Sin(x * 2.7f - y * 6.4f) + 0.5f * Mathf.Sin(x * 11f + y * 9f);
                    float spot = Mathf.SmoothStep(0.15f, 0.45f, n) * t;
                    return Color.Lerp(c, new Color(1f, 0.97f, 0.84f), spot * strength);
                }
                case LeafPattern.Margin:
                    // 覆輪: ふちだけ明るい黄白
                    return Color.Lerp(c, new Color(1f, 0.95f, 0.7f), Mathf.SmoothStep(0.72f, 0.9f, t) * strength);
                case LeafPattern.Stripe:
                {
                    // 縞: 葉脈に沿った細い筋
                    float stripe = Mathf.Pow(Mathf.Abs(Mathf.Sin(angle * 9f)), 8f) * t;
                    return Color.Lerp(c, Color.Lerp(c, Color.white, 0.55f), stripe * strength);
                }
                case LeafPattern.Autumn:
                    // 紅葉: ふちへ向かって赤く染まる
                    return Color.Lerp(c, new Color(0.9f, 0.22f, 0.12f), Mathf.Pow(t, 1.6f) * strength * 0.85f);
                case LeafPattern.VeinGlow:
                    // 葉脈の光: 葉脈が明るく光る
                    return c + new Color(1f, 0.95f, 0.6f) * (vein * 1.6f * strength);
                default:
                    return c;
            }
        }

        /// <summary>葉っぱの舟。+Z が進行方向。長さ約 2.2・幅約 1.3。中央がくぼみ、両端と左右のふちが上がる。</summary>
        public static Mesh Boat(Color leaf)
        {
            string key = $"boat {ColorUtility.ToHtmlStringRGB(leaf)}";
            if (Cache.TryGetValue(key, out var cached) && cached != null) return cached;

            const int lengthSteps = 28;
            const int widthSteps = 12;
            const float halfLength = 1.1f;
            const float halfWidth = 0.65f;
            var vertices = new List<Vector3>();
            var colors = new List<Color>();
            var rim = Color.Lerp(leaf, Color.white, 0.2f);
            var middle = leaf * 0.78f;
            middle.a = 1f;
            for (int u = 0; u <= lengthSteps; u++)
            {
                float s = u / (float)lengthSteps * 2f - 1f;
                float width = halfWidth * Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Abs(s), 1.8f)), 0.75f);
                for (int v = 0; v <= widthSteps; v++)
                {
                    float w = v / (float)widthSteps * 2f - 1f;
                    float y = 0.32f * w * w * (width / halfWidth) + 0.28f * Mathf.Pow(Mathf.Abs(s), 3f);
                    vertices.Add(new Vector3(w * width, y, s * halfLength));
                    // 中央の太い葉脈（主脈）を明るく、ふちに向かって明るく
                    float midrib = Mathf.Exp(-w * w * 120f) * 0.35f;
                    var c = Color.Lerp(middle, rim, Mathf.Abs(w)) + new Color(midrib, midrib, midrib * 0.6f, 0f);
                    c.a = 1f;
                    colors.Add(c);
                }
            }

            var triangles = new List<int>();
            int row = widthSteps + 1;
            for (int u = 0; u < lengthSteps; u++)
            {
                for (int v = 0; v < widthSteps; v++)
                {
                    int a = u * row + v;
                    AddDoubleSided(triangles, a, a + row, a + row + 1);
                    AddDoubleSided(triangles, a, a + row + 1, a + 1);
                }
            }

            var mesh = Build(key, vertices, colors, triangles);
            Cache[key] = mesh;
            return mesh;
        }

        /// <summary>
        /// 顔を貼る曲面。半径 0.5 の球（Unity の Sphere と同じ）の +Z 側の一部を、少しだけ外へ浮かせたもの。
        /// uv は 0〜1（表情テクスチャの1マス）。体の子にすれば体の伸び縮みに合わせて曲がる。
        /// </summary>
        public static Mesh FacePatch()
        {
            const string key = "face patch";
            if (Cache.TryGetValue(key, out var cached) && cached != null) return cached;

            const int steps = 12;
            const float halfYaw = 58f;
            const float halfPitch = 52f;
            const float centerPitch = -6f;
            const float radius = 0.508f;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            for (int y = 0; y <= steps; y++)
            {
                float v = y / (float)steps;
                float pitch = (centerPitch + (v * 2f - 1f) * halfPitch) * Mathf.Deg2Rad;
                for (int x = 0; x <= steps; x++)
                {
                    float u = x / (float)steps;
                    // u が増えると、正面から見て右（-X）へ進む（テクスチャが左右反転しないように）
                    float yaw = -(u * 2f - 1f) * halfYaw * Mathf.Deg2Rad;
                    var n = new Vector3(Mathf.Sin(yaw) * Mathf.Cos(pitch), Mathf.Sin(pitch), Mathf.Cos(yaw) * Mathf.Cos(pitch));
                    vertices.Add(n * radius);
                    normals.Add(n);
                    uvs.Add(new Vector2(u, v));
                }
            }

            var triangles = new List<int>();
            int row = steps + 1;
            for (int y = 0; y < steps; y++)
            {
                for (int x = 0; x < steps; x++)
                {
                    int a = y * row + x;
                    // 外側（+Z）から見て表になる向き
                    triangles.Add(a);
                    triangles.Add(a + row);
                    triangles.Add(a + 1);
                    triangles.Add(a + 1);
                    triangles.Add(a + row);
                    triangles.Add(a + row + 1);
                }
            }

            var mesh = new Mesh { name = key };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            Cache[key] = mesh;
            return mesh;
        }

        /// <summary>葉の輪郭（中心からの距離）。angle は +X から反時計回り（π/2 が真上）。</summary>
        private static float CrownRadius(LeafShape shape, float angle)
        {
            float fromTop = angle - Mathf.PI / 2f;
            switch (shape)
            {
                case LeafShape.Maple:
                    // 5つのとがった裂片
                    return 0.55f + 0.45f * Mathf.Pow(Mathf.Abs(Mathf.Cos(2.5f * fromTop)), 3f);
                case LeafShape.Spiky:
                    // 7つの鋭い裂片
                    return 0.5f + 0.5f * Mathf.Pow(Mathf.Abs(Mathf.Cos(3.5f * fromTop)), 5f);
                case LeafShape.Sakura:
                    // 丸い5枚の花びら
                    return 0.7f + 0.3f * Mathf.Pow(Mathf.Abs(Mathf.Cos(2.5f * fromTop)), 0.7f);
                case LeafShape.Lotus:
                    // 丸い葉に小さな波
                    return 0.94f + 0.06f * Mathf.Cos(angle * 7f);
                case LeafShape.Ginkgo:
                {
                    // 上向きの扇。真ん中に切れ込み、下は細い
                    float a = Mathf.Abs(Mathf.DeltaAngle(0f, fromTop * Mathf.Rad2Deg));
                    if (a > 82f) return 0.32f;
                    float notch = 0.28f * Mathf.Exp(-a * a / 40f);
                    return 1f - notch + 0.04f * Mathf.Cos(angle * 14f);
                }
                default:
                    return 0.8f;
            }
        }

        private static float VeinCount(LeafShape shape)
        {
            switch (shape)
            {
                case LeafShape.Maple: return 5f;
                case LeafShape.Spiky: return 7f;
                case LeafShape.Sakura: return 5f;
                case LeafShape.Ginkgo: return 12f;
                default: return 9f;
            }
        }

        private static void AddDoubleSided(List<int> triangles, int a, int b, int c)
        {
            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
            triangles.Add(a);
            triangles.Add(c);
            triangles.Add(b);
        }

        private static Mesh Build(string name, List<Vector3> vertices, List<Color> colors, List<int> triangles)
        {
            // 裏面は頂点を複製して別の頂点にする（同じ頂点を共有すると表裏の法線が打ち消し合うため）
            int count = vertices.Count;
            var allVertices = new List<Vector3>(vertices);
            allVertices.AddRange(vertices);
            var allColors = new List<Color>(colors);
            allColors.AddRange(colors);
            var allTriangles = new List<int>();
            for (int i = 0; i < triangles.Count; i += 6)
            {
                allTriangles.Add(triangles[i]);
                allTriangles.Add(triangles[i + 1]);
                allTriangles.Add(triangles[i + 2]);
                allTriangles.Add(triangles[i + 3] + count);
                allTriangles.Add(triangles[i + 4] + count);
                allTriangles.Add(triangles[i + 5] + count);
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(allVertices);
            mesh.SetColors(allColors);
            mesh.SetTriangles(allTriangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
