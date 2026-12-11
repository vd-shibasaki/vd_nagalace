using UnityEngine;

namespace NagaRace.Presentation.Environment
{
    /// <summary>
    /// 川辺の小物（木・茂み・葦・岩・花）を MeshBuilder に足す。06 §1 の「ゆるい・まるい」に合わせ、丸い塊と柔らかい色で作る。
    /// 乱数は呼び出し側の Seed 付き System.Random を使う（同じコースなら同じ景色）。
    /// </summary>
    public static class NatureProps
    {
        private static readonly Color[] LeafGreens =
        {
            new Color(0.40f, 0.66f, 0.30f), new Color(0.47f, 0.72f, 0.33f), new Color(0.33f, 0.58f, 0.28f), new Color(0.55f, 0.74f, 0.32f),
        };

        private static readonly Color[] AutumnTints =
        {
            new Color(0.93f, 0.62f, 0.24f), new Color(0.88f, 0.42f, 0.25f), new Color(0.95f, 0.78f, 0.30f),
        };

        private static readonly Color Trunk = new Color(0.47f, 0.34f, 0.24f);

        /// <summary>丸い広葉樹。たまに紅葉した木を混ぜる（モミジの世界観）。</summary>
        public static void RoundTree(MeshBuilder b, Vector3 ground, float scale, System.Random r)
        {
            if (EnvironmentArt.Has("tree_round"))
            {
                bool autumn = r.NextDouble() < 0.18 && EnvironmentArt.Has("tree_round_autumn");
                float s = scale * (0.8f + (float)r.NextDouble() * 0.45f);
                EnvironmentArt.Place(b, autumn ? "tree_round_autumn" : "tree_round", r.Next(1000), ground, EnvironmentArt.RandomYaw(r), new Vector3(s, s * (0.9f + (float)r.NextDouble() * 0.25f), s));
                return;
            }

            float h = (2.6f + (float)r.NextDouble() * 1.6f) * scale;
            b.AddCylinder(ground, 0.22f * scale, 0.14f * scale, h * 0.62f, 6, Trunk);
            var leaf = r.NextDouble() < 0.18 ? AutumnTints[r.Next(AutumnTints.Length)] : LeafGreens[r.Next(LeafGreens.Length)];
            var light = Color.Lerp(leaf, new Color(0.95f, 0.98f, 0.7f), 0.28f);
            int blobs = 2 + r.Next(3);
            for (int i = 0; i < blobs; i++)
            {
                var offset = new Vector3(((float)r.NextDouble() - 0.5f) * 1.2f, (float)r.NextDouble() * 0.7f, ((float)r.NextDouble() - 0.5f) * 1.2f) * scale;
                float s = (1.0f + (float)r.NextDouble() * 0.5f) * scale;
                b.AddBlob(ground + Vector3.up * h * 0.82f + offset, new Vector3(s, s * 0.85f, s), Quaternion.Euler(0, r.Next(360), 0), leaf * 0.9f, light, 0.12f, r, smooth: true);
            }
        }

        /// <summary>まるい針葉樹（重ねた円錐）。遠景・山すそに使う。</summary>
        public static void PineTree(MeshBuilder b, Vector3 ground, float scale, System.Random r)
        {
            if (EnvironmentArt.Has("tree_pine"))
            {
                float s = scale * (0.8f + (float)r.NextDouble() * 0.5f);
                EnvironmentArt.Place(b, "tree_pine", r.Next(1000), ground, EnvironmentArt.RandomYaw(r), new Vector3(s, s * (0.9f + (float)r.NextDouble() * 0.3f), s));
                return;
            }

            float h = (3.5f + (float)r.NextDouble() * 2.5f) * scale;
            b.AddCylinder(ground, 0.18f * scale, 0.12f * scale, h * 0.25f, 5, Trunk);
            var green = Color.Lerp(new Color(0.22f, 0.45f, 0.30f), new Color(0.30f, 0.55f, 0.32f), (float)r.NextDouble());
            for (int i = 0; i < 3; i++)
            {
                float y = h * (0.2f + i * 0.22f);
                float rad = (1.2f - i * 0.3f) * scale;
                b.AddCone(ground + Vector3.up * y, rad, h * 0.38f, 7, green, Color.Lerp(green, Color.white, 0.25f));
            }
        }

        /// <summary>低い茂み。</summary>
        public static void Bush(MeshBuilder b, Vector3 ground, float scale, System.Random r)
        {
            if (EnvironmentArt.Place(b, "bush", r, ground, EnvironmentArt.RandomYaw(r), scale * (0.9f + (float)r.NextDouble() * 0.4f))) return;

            var leaf = LeafGreens[r.Next(LeafGreens.Length)] * 0.95f;
            int blobs = 2 + r.Next(2);
            for (int i = 0; i < blobs; i++)
            {
                var offset = new Vector3(((float)r.NextDouble() - 0.5f) * 0.9f, 0, ((float)r.NextDouble() - 0.5f) * 0.9f) * scale;
                float s = (0.5f + (float)r.NextDouble() * 0.35f) * scale;
                b.AddBlob(ground + offset + Vector3.up * s * 0.45f, new Vector3(s, s * 0.7f, s), Quaternion.identity, leaf, Color.Lerp(leaf, Color.white, 0.2f), 0.15f, r, smooth: true);
            }
        }

        /// <summary>水辺の葦の束（細い円錐）。</summary>
        public static void Reeds(MeshBuilder b, Vector3 ground, float scale, System.Random r)
        {
            if (EnvironmentArt.Place(b, "reeds", r, ground, EnvironmentArt.RandomYaw(r), scale)) return;

            int count = 4 + r.Next(5);
            for (int i = 0; i < count; i++)
            {
                var p = ground + new Vector3(((float)r.NextDouble() - 0.5f) * 0.8f, 0, ((float)r.NextDouble() - 0.5f) * 0.8f) * scale;
                float h = (0.7f + (float)r.NextDouble() * 0.7f) * scale;
                var c = Color.Lerp(new Color(0.48f, 0.66f, 0.30f), new Color(0.72f, 0.74f, 0.40f), (float)r.NextDouble());
                b.AddCone(p, 0.05f * scale, h, 3, c, Color.Lerp(c, new Color(0.9f, 0.85f, 0.55f), 0.5f));
            }
        }

        /// <summary>
        /// 草の束（細い三角の葉を放射状に）。表裏の両面を張る。法線は上向きにして、草地と同じ明るさでなじませる。
        /// </summary>
        public static void GrassTuft(MeshBuilder b, Vector3 ground, float scale, System.Random r)
        {
            var root = Color.Lerp(new Color(0.27f, 0.47f, 0.21f), new Color(0.34f, 0.52f, 0.22f), (float)r.NextDouble());
            var tip = r.NextDouble() < 0.2 ? new Color(0.78f, 0.80f, 0.42f) : Color.Lerp(new Color(0.55f, 0.76f, 0.33f), new Color(0.66f, 0.82f, 0.38f), (float)r.NextDouble());
            int blades = 5 + r.Next(4);
            float turn = (float)r.NextDouble() * Mathf.PI * 2f;
            for (int i = 0; i < blades; i++)
            {
                float a = turn + i * Mathf.PI * 2f / blades + ((float)r.NextDouble() - 0.5f) * 0.6f;
                var outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var across = new Vector3(-outward.z, 0f, outward.x);
                float h = (0.28f + (float)r.NextDouble() * 0.3f) * scale;
                float w = 0.05f * scale;
                var p0 = ground - across * w + outward * 0.04f * scale;
                var p1 = ground + across * w + outward * 0.04f * scale;
                // 外へしなだれる
                var top = ground + outward * h * (0.35f + (float)r.NextDouble() * 0.3f) + Vector3.up * h;
                var n = Vector3.Lerp(Vector3.up, outward, 0.25f).normalized;
                int s = b.AddVertex(p0, n, root);
                b.AddVertex(p1, n, root);
                b.AddVertex(top, n, tip);
                b.AddTriangle(s, s + 1, s + 2);
                b.AddTriangle(s, s + 2, s + 1);
            }
        }

        /// <summary>岩。mossy なら上面に苔の緑を乗せる。</summary>
        public static void Rock(MeshBuilder b, Vector3 center, Vector3 size, System.Random r, bool mossy)
        {
            Rock(b, center, size, Quaternion.Euler(((float)r.NextDouble() - 0.5f) * 12f, r.Next(360), ((float)r.NextDouble() - 0.5f) * 12f), r, mossy);
        }

        /// <summary>向きを指定した岩（川の中の岩は流れに沿って伸ばす）。</summary>
        public static void Rock(MeshBuilder b, Vector3 center, Vector3 size, Quaternion rotation, System.Random r, bool mossy)
        {
            // 平たい岩（高さが幅の半分未満）は飛び石の形、そのほかは丸い岩（苔あり・なし）
            bool flatRock = size.y < Mathf.Min(size.x, size.z) * 0.5f;
            string key = flatRock && EnvironmentArt.Has("rock_flat") ? "rock_flat" : mossy ? "rock" : "rock_bare";
            if (EnvironmentArt.Place(b, key, r.Next(1000), center, rotation, size, Color.Lerp(Color.white, new Color(1.05f, 1.02f, 0.97f), (float)r.NextDouble()))) return;

            float shade = 0.55f + (float)r.NextDouble() * 0.15f;
            var stone = new Color(shade, shade * 0.98f, shade * 0.93f);
            var top = mossy ? Color.Lerp(stone, new Color(0.42f, 0.6f, 0.3f), 0.55f) : Color.Lerp(stone, Color.white, 0.15f);
            b.AddBlob(center, size, rotation, stone, top, 0.22f, r);
        }

        /// <summary>【2026-11-27】菜の花のかたまり（土手の黄色い花畑）。</summary>
        public static void RapeBlossoms(MeshBuilder b, Vector3 ground, System.Random r)
        {
            int count = 14 + r.Next(10);
            float radius = 1.6f + (float)r.NextDouble() * 1.4f;
            for (int i = 0; i < count; i++)
            {
                float a = (float)r.NextDouble() * Mathf.PI * 2f;
                float d = Mathf.Sqrt((float)r.NextDouble()) * radius;
                var p = ground + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
                float h = 0.35f + (float)r.NextDouble() * 0.3f;
                b.AddCylinder(p, 0.03f, 0.03f, h, 4, new Color(0.45f, 0.65f, 0.3f));
                var yellow = Color.Lerp(new Color(1f, 0.86f, 0.2f), new Color(1f, 0.93f, 0.4f), (float)r.NextDouble());
                b.AddBlob(p + Vector3.up * h, new Vector3(0.2f, 0.16f, 0.2f), Quaternion.identity, yellow, Color.Lerp(yellow, Color.white, 0.25f), 0.12f, r);
            }
        }

        /// <summary>小さな花（色の点）。</summary>
        public static void Flowers(MeshBuilder b, Vector3 ground, System.Random r)
        {
            if (EnvironmentArt.Place(b, "flowers", r, ground, EnvironmentArt.RandomYaw(r), 0.9f + (float)r.NextDouble() * 0.4f)) return;

            Color[] palette = { new Color(1f, 0.95f, 0.95f), new Color(1f, 0.85f, 0.35f), new Color(0.95f, 0.6f, 0.75f), new Color(0.7f, 0.75f, 1f) };
            var c = palette[r.Next(palette.Length)];
            // 遠目にも色の点として見える大きさにする（小さすぎると草地が単調に見える）
            int count = 5 + r.Next(6);
            for (int i = 0; i < count; i++)
            {
                var p = ground + new Vector3(((float)r.NextDouble() - 0.5f) * 1.8f, 0.16f, ((float)r.NextDouble() - 0.5f) * 1.8f);
                b.AddBlob(p, new Vector3(0.17f, 0.12f, 0.17f), Quaternion.identity, c, Color.Lerp(c, Color.white, 0.3f), 0.1f, r);
            }
        }
    }
}
