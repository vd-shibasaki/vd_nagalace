using UnityEngine;

namespace NagaRace.Presentation.Environment
{
    /// <summary>
    /// ホームの川辺の拠点（03 §2・06 §12。art_reference の「ホーム拠点（川辺のベース）」）:
    /// 楕円の池。奥の岸は石垣の土手で、その上に木の民家・桜・のぼり・灯籠が並び、奥の崖から滝が池へ落ちる。
    /// 右の岸に水車、左の岸に桟橋（木のデッキ）。まわりは桜と松の林。手前（カメラの側）は低い草花と岩だけにして、葉っぱを隠さない。
    /// レースの川と同じ部品（水面シェーダー・地形の色・背景モジュール）で作り、世界観をそろえる。
    /// </summary>
    public static class HomeScenery
    {
        private const float PondRadiusX = 9f;
        private const float PondRadiusZ = 6f;
        private const float GroundRadius = 70f;
        /// <summary>奥の土手の高さ（低い石垣 bank_wall の土手の上。BankPlan の LowTop と同じ）。</summary>
        private const float TerraceTop = 0.83f;

        // 見せ場の向き（池の中心から見た角度。0 = +X（右）、90 = 奥）
        private const float FallsAngle = 62f;
        private const float WheelAngle = 18f;
        private const float PierAngle = 166f;

        public static void Build(Transform parent, Vector3 pondCenter, Material terrain, Material water)
        {
            BuildPond(parent, pondCenter, water);
            BuildGround(parent, pondCenter, terrain);
            BuildProps(parent, pondCenter, terrain, water);
            // 奥に連なる青い雪山（ホームは霧が近いので、近く小さめに置く）
            RiverEnvironmentBuilder.Skyline(parent, terrain, new Vector3(pondCenter.x, -4f, pondCenter.z), 0.16f, 2.2f, 7731);
        }

        /// <summary>池の縁からの距離（m のおおよそ）。池の中は負。</summary>
        private static float EdgeDistance(Vector3 center, float x, float z)
        {
            float dx = (x - center.x) / PondRadiusX;
            float dz = (z - center.z) / PondRadiusZ;
            return (Mathf.Sqrt(dx * dx + dz * dz) - 1f) * Mathf.Min(PondRadiusX, PondRadiusZ);
        }

        /// <summary>奥の岸（土手のある側）の度合い 0〜1。</summary>
        private static float BackWeight(Vector3 center, float x, float z)
        {
            float dx = (x - center.x) / PondRadiusX;
            float dz = (z - center.z) / PondRadiusZ;
            float len = Mathf.Sqrt(dx * dx + dz * dz);
            if (len < 1e-4f) return 0f;
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, 0.62f, dz / len));
        }

        /// <summary>地面の高さ。手前と左右はなだらかな草地、奥は石垣の土手（段）から林の丘へ上がる。</summary>
        private static float Height(Vector3 center, float x, float z)
        {
            float d = EdgeDistance(center, x, z);
            float low = TerrainStyle.Height(d, x, z) * 0.8f;
            if (d < 0f) return low;
            float terrace;
            if (d < 0.9f) terrace = Mathf.Lerp(-0.2f, 0.05f, d / 0.9f);
            else if (d < 1.8f) terrace = Mathf.Lerp(0.05f, TerraceTop - 0.04f, Mathf.SmoothStep(0f, 1f, (d - 0.9f) / 0.9f));
            else terrace = TerraceTop - 0.04f + Mathf.Pow(Mathf.SmoothStep(0f, 1f, (d - 12f) / 30f), 1.2f) * (5f + Mathf.PerlinNoise(x * 0.03f, z * 0.03f) * 6f);
            return Mathf.Lerp(low, terrace, BackWeight(center, x, z));
        }

        /// <summary>池の縁（角度 deg）の点と、外向きの向き。</summary>
        private static Vector3 Edge(Vector3 center, float deg, float outward, out Vector3 normal)
        {
            float a = deg * Mathf.Deg2Rad;
            var p = center + new Vector3(Mathf.Cos(a) * PondRadiusX, 0f, Mathf.Sin(a) * PondRadiusZ);
            normal = new Vector3(Mathf.Cos(a) / PondRadiusX, 0f, Mathf.Sin(a) / PondRadiusZ).normalized;
            return p + normal * outward;
        }

        private static float AngleDistance(float a, float b) => Mathf.Abs(Mathf.DeltaAngle(a, b));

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
                    // 滝の落ちる所は白く泡立つ
                    float deg = a * Mathf.Rad2Deg;
                    foam = Mathf.Max(foam, Mathf.Clamp01(1f - AngleDistance(deg, FallsAngle) / 22f) * Mathf.Clamp01((t - 0.55f) / 0.3f) * 0.75f);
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
            var distances = new float[n, n];
            for (int iz = 0; iz < n; iz++)
            {
                for (int ix = 0; ix < n; ix++)
                {
                    float x = center.x - GroundRadius + ix * cell;
                    float z = center.z - GroundRadius + iz * cell;
                    float d = EdgeDistance(center, x, z);
                    heights[ix, iz] = Height(center, x, z);
                    // 奥の土手の急な所は岩の色（石垣のすき間から土が見えないように）
                    colors[ix, iz] = Color.Lerp(TerrainStyle.Color(d, x, z), TerrainStyle.RiverColor(d, x, z), BackWeight(center, x, z));
                    distances[ix, iz] = d;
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
                    b.AddVertex(new Vector3(x, heights[ix, iz], z), new Vector3(hl - hr, 2f * cell, hd - hu).normalized, colors[ix, iz], default, TerrainStyle.GroundUv(distances[ix, iz]));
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

        private static void BuildProps(Transform parent, Vector3 center, Material material, Material water)
        {
            var random = new System.Random(20261009);
            var b = new MeshBuilder();
            // のぼりは色の濃い布だけ（白い布は裏から見ると白い板に見えるため）
            Color[] cloths = { new Color(0.88f, 0.24f, 0.18f), new Color(0.3f, 0.62f, 0.38f), new Color(0.95f, 0.62f, 0.2f), new Color(0.88f, 0.24f, 0.18f) };

            Vector3 Ground(Vector3 p) => new Vector3(p.x, Height(center, p.x, p.z), p.z);
            bool NearShowpiece(float deg, float range) =>
                AngleDistance(deg, FallsAngle) < range || AngleDistance(deg, WheelAngle) < range * 0.8f || AngleDistance(deg, PierAngle) < range * 0.8f;

            // ---- 奥の岸: 石垣（低い石垣。上は土手）。土手の上にのぼり・灯籠・草花 ----
            bool walls = EnvironmentArt.Has("bank_wall");
            int wallIndex = 0;
            for (float deg = 34f; deg <= 146f; deg += 3.2f)
            {
                // 約 3.6 m ごと（楕円の縁の長さで間隔をそろえる）
                if (walls && AngleDistance(deg, FallsAngle) > 13f)
                {
                    var p = Edge(center, deg, 0.55f, out var normal);
                    float stepLength = (Edge(center, deg + 1f, 0.55f, out _) - p).magnitude;
                    // モデルは -X が池の側。+X（右）が外を向くよう、接線を前にする
                    var tangent = new Vector3(-normal.z, 0f, normal.x);
                    EnvironmentArt.Place(b, "bank_wall", random.Next(1000), p + Vector3.down * 0.06f, EnvironmentArt.Facing(tangent), new Vector3(1f, 1f, 0.95f));
                    deg += Mathf.Max(0f, 3.6f / Mathf.Max(0.05f, stepLength) - 3.2f);

                    var top = Ground(Edge(center, deg, 2.0f, out _));
                    if (wallIndex % 3 == 1) RiversideProps.Banner(b, top, -normal, cloths[(wallIndex / 3) % cloths.Length]);
                    else if (wallIndex % 3 == 2) RiversideProps.Lantern(b, Ground(Edge(center, deg, 1.6f, out _)), random);
                    var g = Ground(Edge(center, deg + 1.5f, 1.3f + (float)random.NextDouble() * 1.2f, out _));
                    if (random.NextDouble() < 0.5) NatureProps.Bush(b, g, 0.6f + (float)random.NextDouble() * 0.3f, random);
                    else NatureProps.Flowers(b, g, random);
                    wallIndex++;
                }
            }

            // ---- 奥の崖の滝（池へ落ちる）。崖のまわりに松と桜 ----
            if (EnvironmentArt.Has("cliff_falls"))
            {
                var foot = Edge(center, FallsAngle, 0.9f, out var normal);
                var rotation = EnvironmentArt.Facing(-normal);
                const float s = 0.95f;
                EnvironmentArt.Place(b, "cliff_falls", 0, foot + Vector3.down * 0.3f, rotation, Vector3.one * s);
                RiversideDressing.AddCascade(parent, water, material, foot, rotation, s);
                foreach (float side in new[] { -1f, 1f })
                {
                    var across = new Vector3(normal.z, 0f, -normal.x) * side;
                    var rock = foot + across * 4.6f + normal * 0.6f;
                    NatureProps.Rock(b, rock + Vector3.up * 0.4f, new Vector3(1.6f, 1.4f, 1.4f), random, mossy: true);
                }
            }

            // ---- 右の岸: 水車（回す）と、その後ろの水車小屋 ----
            {
                var axle = Edge(center, WheelAngle, -0.2f, out var normal);
                axle.y += 1.3f;
                var wheel = RiversideDressing.SpawnModel("waterwheel", parent, material, axle, Quaternion.LookRotation(new Vector3(-normal.z, 0f, normal.x), Vector3.up), Vector3.one);
                if (wheel != null) wheel.AddComponent<Spin>().Configure(Vector3.right, 26f);
                else RiversideProps.WaterWheel(b, axle, normal, 2.3f);
                var hut = Ground(Edge(center, WheelAngle + 4f, 4.6f, out _));
                RiversideProps.House(b, hut, -normal, 1.15f, random);
            }

            // ---- 左の岸: 桟橋（木のデッキ）。たもとにのぼりと灯籠 ----
            if (EnvironmentArt.Has("pier"))
            {
                var foot = Edge(center, PierAngle, 1.2f, out var normal);
                EnvironmentArt.Place(b, "pier", 0, Ground(foot) + Vector3.down * 0.25f, EnvironmentArt.Facing(-normal), new Vector3(1.1f, 1f, 0.75f));
                var across = new Vector3(normal.z, 0f, -normal.x);
                RiversideProps.Lantern(b, Ground(foot + normal * 1.2f + across * 1.8f), random);
                RiversideProps.Banner(b, Ground(foot + normal * 1.0f - across * 1.9f), -normal, cloths[0]);
            }

            // ---- 土手の上の民家（川に面して）。奥にもう1列 ----
            (float deg, float outward, float scale)[] houses = { (122f, 6.2f, 1.2f), (104f, 9.5f, 1.1f), (34f, 8.5f, 1.15f), (140f, 12f, 1.05f), (86f, 15f, 1.1f), (60f, 16f, 1.0f) };
            foreach (var (deg, outward, scale) in houses)
            {
                var p = Ground(Edge(center, deg, outward, out var normal));
                RiversideProps.House(b, p, -normal + new Vector3(0f, 0f, -0.4f), scale, random);
            }

            // ---- 土手の縁の桜（池に枝を張り出す。参考画像の、桜に囲まれた川辺） ----
            foreach (var deg in new[] { 42f, 84f, 112f, 138f, 158f, 172f, 8f, -8f })
            {
                if (NearShowpiece(deg, 8f)) continue;
                var p = Ground(Edge(center, deg, 2.6f + (float)random.NextDouble() * 1.0f, out _));
                RiversideProps.CherryTree(b, p + Vector3.down * 0.05f, 1.6f + (float)random.NextDouble() * 0.4f, random);
            }

            // ---- 池の縁: 手前は低い岩と葦、左右は大きめの岩 ----
            for (int i = 0; i < 52; i++)
            {
                float deg = i / 52f * 360f + (float)random.NextDouble() * 4f;
                float a = deg * Mathf.Deg2Rad;
                if (Mathf.Sin(a) > 0.45f) continue; // 奥は石垣
                if (NearShowpiece(deg, 10f)) continue;
                var p = Edge(center, deg, 0.2f + (float)random.NextDouble() * 0.6f, out _);
                bool front = Mathf.Sin(a) < -0.35f;
                if (!front && random.NextDouble() < 0.45) NatureProps.Reeds(b, p, 1.0f + (float)random.NextDouble() * 0.5f, random);
                if (!front && random.NextDouble() < 0.2) RiversideProps.Cattails(b, p, 1.0f, random);
                float rs = front ? 0.7f : 1.2f;
                if (random.NextDouble() < 0.6) NatureProps.Rock(b, p + Vector3.up * 0.05f, new Vector3(0.45f, 0.3f, 0.4f) * rs * (0.8f + (float)random.NextDouble()), random, mossy: random.NextDouble() < 0.5);
            }

            // 池に浮かぶ平たい岩と蓮の葉
            NatureProps.Rock(b, center + new Vector3(4.6f, -0.05f, 2.2f), new Vector3(1.3f, 0.35f, 1.0f), random, mossy: true);
            NatureProps.Rock(b, center + new Vector3(-5.2f, -0.05f, -0.8f), new Vector3(0.9f, 0.3f, 0.8f), random, mossy: false);
            foreach (var spot in new[] { new Vector3(-6.0f, 0f, 2.6f), new Vector3(6.6f, 0f, -1.4f), new Vector3(-2.6f, 0f, 4.2f), new Vector3(1.8f, 0f, 4.6f), new Vector3(-7.0f, 0f, -1.8f) })
            {
                RiversideProps.LilyPads(b, center + spot + Vector3.up * 0.02f, random);
            }

            // ---- 木: 奥と左右は桜と松がぎっしり、遠くは林のかたまり。手前は茂みと花だけ ----
            for (int i = 0; i < 900; i++)
            {
                float x = center.x + ((float)random.NextDouble() * 2f - 1f) * (GroundRadius - 4f);
                float z = center.z + ((float)random.NextDouble() * 2f - 1f) * (GroundRadius - 4f);
                float d = EdgeDistance(center, x, z);
                if (d < 2.2f) continue;
                float back = BackWeight(center, x, z);
                var ground = new Vector3(x, Height(center, x, z) - 0.05f, z);
                bool front = z < center.z - 3f;
                // 民家と見せ場のまわりは空ける
                bool blocked = false;
                foreach (var (deg, outward, _) in houses)
                {
                    var h = Edge(center, deg, outward, out _);
                    if ((new Vector2(h.x - x, h.z - z)).sqrMagnitude < 16f) blocked = true;
                }

                var falls = Edge(center, FallsAngle, 3f, out _);
                if ((new Vector2(falls.x - x, falls.z - z)).sqrMagnitude < 30f) blocked = true;
                if (blocked) continue;

                double roll = random.NextDouble();
                if (front)
                {
                    // カメラの側: 葉っぱを隠さない低い花だけ。カメラの通り道（池の正面）の外だけ木と茂み
                    bool corridor = Mathf.Abs(x - center.x) < 15f;
                    if (!corridor && d > 10f && roll < 0.12) NatureProps.RoundTree(b, ground, 1.0f + (float)random.NextDouble() * 0.4f, random);
                    else if (!corridor && roll < 0.22) NatureProps.Bush(b, ground, 0.7f + (float)random.NextDouble() * 0.5f, random);
                    else if (d < 14f && roll < 0.3) NatureProps.Flowers(b, ground, random);
                    continue;
                }

                if (d > 26f)
                {
                    if (roll < 0.06 && EnvironmentArt.Has("forest"))
                        EnvironmentArt.Place(b, "forest", random.Next(1000), ground + Vector3.down * 0.2f, EnvironmentArt.RandomYaw(random), Vector3.one * (1.1f + (float)random.NextDouble() * 0.5f));
                    continue;
                }

                // 池のまわり: 桜が多め、ときどき松・丸い木（奥ほど密に）
                if (roll < 0.22 + back * 0.12)
                {
                    double kind = random.NextDouble();
                    if (kind < 0.55) RiversideProps.CherryTree(b, ground, 1.35f + (float)random.NextDouble() * 0.5f, random);
                    else if (kind < 0.8) NatureProps.PineTree(b, ground, 1.0f + (float)random.NextDouble() * 0.5f, random);
                    else NatureProps.RoundTree(b, ground, 1.0f + (float)random.NextDouble() * 0.4f, random);
                }
                else if (roll < 0.36) NatureProps.Bush(b, ground, 0.7f + (float)random.NextDouble() * 0.5f, random);
                else if (d < 14f && roll < 0.46) NatureProps.Flowers(b, ground, random);
            }

            b.ToGameObject("HomeProps", parent, material);
        }
    }
}
