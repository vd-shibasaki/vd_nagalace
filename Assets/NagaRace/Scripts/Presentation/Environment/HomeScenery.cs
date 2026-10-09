using UnityEngine;

namespace NagaRace.Presentation.Environment
{
    /// <summary>
    /// ホームの川辺の拠点（03 §2・06 §12）: 楕円の池、砂利の岸、草地の丘、木々・葦・岩・花。
    /// レースの川と同じ部品（水面シェーダー・地形の色・小物）で作り、世界観をそろえる。
    /// </summary>
    public static class HomeScenery
    {
        private const float PondRadiusX = 9f;
        private const float PondRadiusZ = 6f;
        private const float GroundRadius = 70f;

        public static void Build(Transform parent, Vector3 pondCenter, Material terrain, Material water)
        {
            BuildPond(parent, pondCenter, water);
            BuildGround(parent, pondCenter, terrain);
            BuildProps(parent, pondCenter, terrain);
        }

        /// <summary>池の縁からの距離（m のおおよそ）。池の中は負。</summary>
        private static float EdgeDistance(Vector3 center, float x, float z)
        {
            float dx = (x - center.x) / PondRadiusX;
            float dz = (z - center.z) / PondRadiusZ;
            return (Mathf.Sqrt(dx * dx + dz * dz) - 1f) * Mathf.Min(PondRadiusX, PondRadiusZ);
        }

        private static void BuildPond(Transform parent, Vector3 center, Material water)
        {
            var b = new MeshBuilder();
            const int rings = 10;
            const int sides = 40;
            int centerIndex = b.AddVertex(center, Vector3.up, new Color(0f, 0f, 0.9f, 0.05f), new Vector2(center.x, center.z), new Vector2(0.5f, 0f));
            for (int r = 1; r <= rings; r++)
            {
                // 縁より少し外まで広げ、岸の地形と自然に交わらせる
                float t = r / (float)rings * 1.12f;
                for (int s = 0; s < sides; s++)
                {
                    float a = s * Mathf.PI * 2f / sides;
                    var p = center + new Vector3(Mathf.Cos(a) * PondRadiusX * t, 0f, Mathf.Sin(a) * PondRadiusZ * t);
                    float depth = Mathf.Clamp01(1f - t * t) * 0.9f + 0.1f;
                    float foam = Mathf.Clamp01((t - 0.92f) / 0.15f) * 0.5f;
                    b.AddVertex(p, Vector3.up, new Color(0f, 0f, depth, 0.05f), new Vector2(p.x, p.z), new Vector2(0.5f, foam));
                }
            }

            for (int s = 0; s < sides; s++)
            {
                int a = 1 + s;
                int c = 1 + (s + 1) % sides;
                b.AddTriangle(centerIndex, c, a);
            }

            for (int r = 1; r < rings; r++)
            {
                int inner = 1 + (r - 1) * sides;
                int outer = 1 + r * sides;
                for (int s = 0; s < sides; s++)
                {
                    int s1 = (s + 1) % sides;
                    b.AddTriangle(inner + s, inner + s1, outer + s);
                    b.AddTriangle(inner + s1, outer + s1, outer + s);
                }
            }

            b.ToGameObject("Pond", parent, water, castShadows: false);
        }

        private static void BuildGround(Transform parent, Vector3 center, Material terrain)
        {
            const float cell = 1.6f;
            int n = Mathf.CeilToInt(GroundRadius * 2f / cell) + 1;
            var heights = new float[n, n];
            var colors = new Color[n, n];
            for (int iz = 0; iz < n; iz++)
            {
                for (int ix = 0; ix < n; ix++)
                {
                    float x = center.x - GroundRadius + ix * cell;
                    float z = center.z - GroundRadius + iz * cell;
                    float d = EdgeDistance(center, x, z);
                    heights[ix, iz] = TerrainStyle.Height(d, x, z) * 0.8f;
                    colors[ix, iz] = TerrainStyle.Color(d, x, z);
                }
            }

            var b = new MeshBuilder();
            for (int iz = 0; iz < n; iz++)
            {
                for (int ix = 0; ix < n; ix++)
                {
                    float x = center.x - GroundRadius + ix * cell;
                    float z = center.z - GroundRadius + iz * cell;
                    float hl = heights[Mathf.Max(0, ix - 1), iz];
                    float hr = heights[Mathf.Min(n - 1, ix + 1), iz];
                    float hd = heights[ix, Mathf.Max(0, iz - 1)];
                    float hu = heights[ix, Mathf.Min(n - 1, iz + 1)];
                    b.AddVertex(new Vector3(x, heights[ix, iz], z), new Vector3(hl - hr, 2f * cell, hd - hu).normalized, colors[ix, iz]);
                }

                if (iz > 0)
                {
                    int a = (iz - 1) * n;
                    int c = iz * n;
                    for (int ix = 0; ix < n - 1; ix++)
                    {
                        b.AddTriangle(a + ix, c + ix, a + ix + 1);
                        b.AddTriangle(a + ix + 1, c + ix, c + ix + 1);
                    }
                }
            }

            var go = b.ToGameObject("HomeGround", parent, terrain, castShadows: false);
            if (go != null) go.GetComponent<MeshRenderer>().receiveShadows = true;
        }

        private static void BuildProps(Transform parent, Vector3 center, Material material)
        {
            var random = new System.Random(20261009);
            var b = new MeshBuilder();

            // 池の縁: 葦と小石
            for (int i = 0; i < 46; i++)
            {
                float a = i / 46f * Mathf.PI * 2f + (float)random.NextDouble() * 0.1f;
                float t = 1.02f + (float)random.NextDouble() * 0.12f;
                var p = center + new Vector3(Mathf.Cos(a) * PondRadiusX * t, 0f, Mathf.Sin(a) * PondRadiusZ * t);
                // カメラ側（手前）の縁は葉っぱを隠さないよう低いものだけにする
                bool front = Mathf.Sin(a) < -0.35f;
                if (!front && random.NextDouble() < 0.55) NatureProps.Reeds(b, p, 1.0f + (float)random.NextDouble() * 0.5f, random);
                if (random.NextDouble() < 0.5) NatureProps.Rock(b, p + Vector3.up * 0.02f, new Vector3(0.38f, 0.24f, 0.32f) * (0.7f + (float)random.NextDouble()), random, mossy: random.NextDouble() < 0.4);
            }

            // 池に浮かぶ平たい岩（葉っぱが休めそうな場所）
            NatureProps.Rock(b, center + new Vector3(4.6f, -0.05f, 2.2f), new Vector3(1.3f, 0.35f, 1.0f), random, mossy: true);
            NatureProps.Rock(b, center + new Vector3(-5.2f, -0.05f, -0.8f), new Vector3(0.9f, 0.3f, 0.8f), random, mossy: false);

            // 奥と左右に木立、手前は低い茂みと花
            for (int i = 0; i < 260; i++)
            {
                float x = center.x + ((float)random.NextDouble() * 2f - 1f) * (GroundRadius - 4f);
                float z = center.z + ((float)random.NextDouble() * 2f - 1f) * (GroundRadius - 4f);
                float d = EdgeDistance(center, x, z);
                if (d < 2.5f) continue;
                float y = TerrainStyle.Height(d, x, z) * 0.8f - 0.05f;
                var ground = new Vector3(x, y, z);
                bool behind = z > center.z - 2f;
                double roll = random.NextDouble();
                if (behind && d > 5f && roll < 0.45)
                {
                    if (d > 22f && random.NextDouble() < 0.4) NatureProps.PineTree(b, ground, 1.0f + (float)random.NextDouble() * 0.6f, random);
                    else NatureProps.RoundTree(b, ground, 0.9f + (float)random.NextDouble() * 0.5f, random);
                }
                else if (roll < 0.62)
                {
                    NatureProps.Bush(b, ground, 0.8f + (float)random.NextDouble() * 0.6f, random);
                }
                else if (d < 18f)
                {
                    NatureProps.Flowers(b, ground, random);
                }
            }

            b.ToGameObject("HomeProps", parent, material);
        }
    }
}
