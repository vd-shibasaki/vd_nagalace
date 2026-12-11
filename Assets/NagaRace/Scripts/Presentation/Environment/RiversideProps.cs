using UnityEngine;

namespace NagaRace.Presentation.Environment
{
    /// <summary>
    /// 川辺の「人の気配」がある小物（鳥居・のぼり・灯籠・柵・太鼓橋・桜・蓮の葉・ガマ・GOAL の門）。
    /// art_reference のコース資料（里のせせらぎ・滝と鳥居）に寄せた仮の形。正式な 3D アセットが来たら差し替える（06 §12）。
    /// 向きは right（川の右岸へ向かう水平ベクトル）と forward（流れの向き）で渡す。
    /// </summary>
    public static class RiversideProps
    {
        private static readonly Color ToriiRed = new Color(0.86f, 0.22f, 0.16f);
        private static readonly Color ToriiBlack = new Color(0.16f, 0.13f, 0.12f);
        private static readonly Color Wood = new Color(0.58f, 0.42f, 0.27f);
        private static readonly Color DarkWood = new Color(0.42f, 0.3f, 0.2f);
        private static readonly Color Stone = new Color(0.66f, 0.65f, 0.62f);

        /// <summary>鳥居。ground は2本の柱の真ん中の地面、across は柱が並ぶ向き（水平）。</summary>
        public static void Torii(MeshBuilder b, Vector3 ground, Vector3 across, float width, float height)
        {
            across.y = 0f;
            across.Normalize();
            var rotation = Quaternion.LookRotation(Vector3.Cross(across, Vector3.up), Vector3.up);
            if (EnvironmentArt.Place(b, "torii", 0, ground, rotation, new Vector3(width / EnvironmentArt.ToriiWidth, height / EnvironmentArt.ToriiHeight, 1f))) return;
            float half = width / 2f;
            foreach (float s in new[] { -1f, 1f })
            {
                var foot = ground + across * half * s;
                b.AddCylinder(foot + Vector3.down * 0.3f, 0.32f, 0.26f, height + 0.3f, 10, ToriiRed);
                b.AddCylinder(foot + Vector3.down * 0.3f, 0.42f, 0.42f, 0.7f, 10, ToriiBlack);
            }

            // 貫（下の横木）と笠木（上の反った横木）
            b.AddBox(ground + Vector3.up * height * 0.78f, new Vector3(width + 1.2f, 0.36f, 0.3f), rotation, ToriiRed);
            b.AddBox(ground + Vector3.up * (height + 0.15f), new Vector3(width + 2.4f, 0.42f, 0.56f), rotation, ToriiRed);
            for (int i = 0; i < 3; i++)
            {
                // 笠木の両端を少し反らせる（3段に分けて）
                float y = height + 0.55f + i * 0.04f;
                float w = width + 2.8f + i * 0.5f;
                b.AddBox(ground + Vector3.up * y, new Vector3(w, 0.22f, 0.66f - i * 0.05f), rotation, ToriiBlack);
            }

            b.AddBox(ground + Vector3.up * (height * 0.9f), new Vector3(0.5f, height * 0.18f, 0.34f), rotation, ToriiBlack);
        }

        /// <summary>のぼり旗（竹の竿＋縦長の旗）。</summary>
        public static void Banner(MeshBuilder b, Vector3 ground, Vector3 facing, Color cloth, float height = 4.2f)
        {
            facing.y = 0f;
            var rotation = Quaternion.LookRotation(facing.normalized, Vector3.up);
            if (EnvironmentArt.Place(b, "banner", BannerVariant(cloth), ground, rotation, Vector3.one * (height / 4.2f))) return;
            b.AddCylinder(ground, 0.07f, 0.06f, height, 6, new Color(0.72f, 0.66f, 0.42f));
            var side = rotation * Vector3.right;
            var center = ground + Vector3.up * (height * 0.58f) + side * 0.45f;
            b.AddBox(center, new Vector3(0.82f, height * 0.62f, 0.04f), rotation, cloth);
            // 白い縁取りの帯と、上の横棒
            b.AddBox(center + Vector3.up * (height * 0.25f), new Vector3(0.84f, 0.14f, 0.05f), rotation, Color.white);
            b.AddBox(ground + Vector3.up * (height * 0.9f) + side * 0.45f, new Vector3(0.95f, 0.06f, 0.06f), rotation, new Color(0.72f, 0.66f, 0.42f));
            // 旗の真ん中の丸い紋（葉っぱの印の代わり）
            b.AddBlob(center + rotation * Vector3.forward * 0.04f, new Vector3(0.24f, 0.24f, 0.03f), rotation, Color.white, Color.white, 0f, new System.Random(1));
        }

        /// <summary>のぼりのモデルの見た目違い（0 赤 / 1 白 / 2 緑 / 3 橙）を、布の色に近いものから選ぶ。</summary>
        private static int BannerVariant(Color cloth)
        {
            Color[] keys = { new Color(0.88f, 0.24f, 0.18f), new Color(0.98f, 0.95f, 0.88f), new Color(0.3f, 0.62f, 0.38f), new Color(0.95f, 0.62f, 0.2f) };
            int best = 0;
            float bestD = float.MaxValue;
            for (int i = 0; i < keys.Length; i++)
            {
                float d = Mathf.Abs(keys[i].r - cloth.r) + Mathf.Abs(keys[i].g - cloth.g) + Mathf.Abs(keys[i].b - cloth.b);
                if (d < bestD)
                {
                    bestD = d;
                    best = i;
                }
            }

            return best;
        }

        /// <summary>石灯籠。</summary>
        public static void Lantern(MeshBuilder b, Vector3 ground, System.Random r)
        {
            var rotation = Quaternion.Euler(0f, r.Next(90), 0f);
            if (EnvironmentArt.Place(b, "lantern", 0, ground, rotation, Vector3.one)) return;
            b.AddBox(ground + Vector3.up * 0.15f, new Vector3(0.9f, 0.3f, 0.9f), rotation, Stone * 0.9f);
            b.AddCylinder(ground + Vector3.up * 0.3f, 0.16f, 0.14f, 1.0f, 8, Stone);
            b.AddBox(ground + Vector3.up * 1.4f, new Vector3(0.7f, 0.5f, 0.7f), rotation, Stone, new Color(1f, 0.92f, 0.6f));
            b.AddBox(ground + Vector3.up * 1.48f, new Vector3(0.74f, 0.2f, 0.4f), rotation, new Color(1f, 0.85f, 0.45f));
            b.AddCone(ground + Vector3.up * 1.65f, 0.75f, 0.5f, 4, Stone * 0.95f, Stone);
        }

        /// <summary>
        /// 【2026-11-27】赤い提灯（木の柱の先に、赤い丸い提灯と黒い上下のふち）。城下町の石垣の上に並べる。
        /// </summary>
        public static void Chochin(MeshBuilder b, Vector3 ground, Vector3 facing, System.Random r)
        {
            float h = 2.1f + (float)r.NextDouble() * 0.3f;
            b.AddCylinder(ground, 0.07f, 0.06f, h, 5, DarkWood);
            var arm = Quaternion.LookRotation(new Vector3(facing.x, 0f, facing.z).normalized, Vector3.up);
            var tip = ground + Vector3.up * h + arm * Vector3.forward * 0.45f;
            b.AddBox(ground + Vector3.up * h + arm * Vector3.forward * 0.22f, new Vector3(0.06f, 0.06f, 0.5f), arm, DarkWood);
            var red = Color.Lerp(new Color(0.88f, 0.2f, 0.14f), new Color(0.96f, 0.32f, 0.18f), (float)r.NextDouble());
            var center = tip + Vector3.down * 0.42f;
            b.AddBlob(center, new Vector3(0.28f, 0.36f, 0.28f), Quaternion.identity, red, new Color(1f, 0.62f, 0.38f), 0.04f, r, smooth: true);
            b.AddCylinder(center + Vector3.up * 0.3f, 0.16f, 0.16f, 0.08f, 8, new Color(0.15f, 0.12f, 0.1f));
            b.AddCylinder(center + Vector3.down * 0.38f, 0.16f, 0.16f, 0.08f, 8, new Color(0.15f, 0.12f, 0.1f));
        }

        /// <summary>【2026-11-27】柳（細い幹から、長い枝が水の方へしだれる）。城下町の川べりに。</summary>
        public static void Willow(MeshBuilder b, Vector3 ground, float scale, System.Random r)
        {
            float h = (3.2f + (float)r.NextDouble() * 0.8f) * scale;
            b.AddCylinder(ground, 0.22f * scale, 0.14f * scale, h * 0.75f, 6, new Color(0.42f, 0.33f, 0.24f));
            var top = ground + Vector3.up * h * 0.8f;
            var green = Color.Lerp(new Color(0.55f, 0.74f, 0.3f), new Color(0.66f, 0.82f, 0.38f), (float)r.NextDouble());
            // 冠（小さめ）
            b.AddBlob(top + Vector3.up * 0.3f * scale, new Vector3(1.1f, 0.6f, 1.1f) * scale, Quaternion.identity, green * 0.9f, Color.Lerp(green, Color.white, 0.25f), 0.12f, r, smooth: true);
            // しだれる枝（縦に長いしずく形のかたまりを輪に）
            int strands = 9 + r.Next(4);
            for (int i = 0; i < strands; i++)
            {
                float a = i / (float)strands * Mathf.PI * 2f + (float)r.NextDouble() * 0.3f;
                float rad = (0.8f + (float)r.NextDouble() * 0.5f) * scale;
                float len = (1.6f + (float)r.NextDouble() * 0.8f) * scale;
                var c = top + new Vector3(Mathf.Cos(a) * rad, -len * 0.45f, Mathf.Sin(a) * rad);
                var col = Color.Lerp(green, new Color(0.72f, 0.86f, 0.42f), (float)r.NextDouble() * 0.5f);
                b.AddBlob(c, new Vector3(0.32f * scale, len * 0.55f, 0.32f * scale), Quaternion.Euler(0f, r.Next(360), 0f), col * 0.92f, col, 0.1f, r, smooth: true);
            }
        }

        /// <summary>【2026-11-27】竹やぶ（細い緑の竹を数本、上に笹の葉のかたまり）。</summary>
        public static void Bamboo(MeshBuilder b, Vector3 ground, float scale, System.Random r)
        {
            int culms = 5 + r.Next(4);
            for (int i = 0; i < culms; i++)
            {
                var foot = ground + new Vector3(((float)r.NextDouble() - 0.5f) * 1.6f, 0f, ((float)r.NextDouble() - 0.5f) * 1.6f) * scale;
                float h = (5.5f + (float)r.NextDouble() * 3f) * scale;
                var stem = Color.Lerp(new Color(0.42f, 0.62f, 0.3f), new Color(0.58f, 0.72f, 0.36f), (float)r.NextDouble());
                // 少し傾いた竹（節は太さの違う輪で）
                var lean = new Vector3(((float)r.NextDouble() - 0.5f) * 0.25f, 1f, ((float)r.NextDouble() - 0.5f) * 0.25f).normalized;
                int nodes = 5;
                for (int k = 0; k < nodes; k++)
                {
                    var p0 = foot + lean * (h * k / nodes);
                    b.AddCylinder(p0, 0.09f * scale, 0.08f * scale, h / nodes - 0.04f, 5, stem);
                    b.AddCylinder(p0 + lean * (h / nodes - 0.06f), 0.105f * scale, 0.105f * scale, 0.06f, 5, stem * 0.8f);
                }

                var leaf = Color.Lerp(new Color(0.36f, 0.6f, 0.28f), new Color(0.5f, 0.72f, 0.32f), (float)r.NextDouble());
                for (int k = 0; k < 3; k++)
                {
                    var c = foot + lean * h * (0.7f + 0.12f * k) + new Vector3(((float)r.NextDouble() - 0.5f) * 1.2f, 0f, ((float)r.NextDouble() - 0.5f) * 1.2f) * scale;
                    float s = (0.7f + (float)r.NextDouble() * 0.4f) * scale;
                    b.AddBlob(c, new Vector3(s, s * 0.5f, s), Quaternion.Euler(0f, r.Next(360), 0f), leaf * 0.9f, Color.Lerp(leaf, new Color(0.9f, 1f, 0.7f), 0.3f), 0.15f, r, smooth: true);
                }
            }
        }

        /// <summary>
        /// 【2026-11-27】赤い鉄橋（トラス）。a・c は両岸の橋台、deckY は橋の床の高さ（川面から十分上）。河川敷のコースに。
        /// </summary>
        public static void TrussBridge(MeshBuilder b, Vector3 a, Vector3 c, float groundY)
        {
            var red = new Color(0.78f, 0.22f, 0.16f);
            var dark = new Color(0.55f, 0.14f, 0.1f);
            var concrete = new Color(0.74f, 0.73f, 0.7f);
            var flat = new Vector3(c.x - a.x, 0f, c.z - a.z);
            float span = flat.magnitude;
            if (span < 4f) return;
            var dir = flat / span;
            var rotation = Quaternion.LookRotation(dir, Vector3.up);
            var side = rotation * Vector3.right;
            float deckY = groundY + 5.2f;
            float height = 3.6f;
            float width = 4.2f;
            var start = new Vector3(a.x, deckY, a.z);
            // 床と、両岸の橋台
            b.AddBox(start + dir * span / 2f, new Vector3(width, 0.35f, span), rotation, concrete * 0.9f, concrete);
            foreach (var foot in new[] { a, c })
            {
                b.AddBox(new Vector3(foot.x, (groundY + deckY) / 2f - 1f, foot.z), new Vector3(width + 0.6f, deckY - groundY + 2f, 2.2f), rotation, concrete * 0.85f, concrete);
            }

            // 川の中には橋脚を立てない（葉っぱが柱をすり抜けて見えないように。トラスだけで渡す）
            int bays = Mathf.Max(4, Mathf.RoundToInt(span / 4.5f));
            float bay = span / bays;

            foreach (float s in new[] { -1f, 1f })
            {
                var o = side * (width / 2f) * s;
                // 上下の弦
                b.AddBox(start + dir * span / 2f + o + Vector3.up * 0.3f, new Vector3(0.25f, 0.3f, span), rotation, dark, red);
                b.AddBox(start + dir * span / 2f + o + Vector3.up * height, new Vector3(0.28f, 0.3f, span - bay), rotation, dark, red);
                for (int i = 0; i <= bays; i++)
                {
                    var p = start + dir * (bay * i) + o;
                    // 縦の材
                    if (i > 0 && i < bays) b.AddBox(p + Vector3.up * height / 2f, new Vector3(0.2f, height, 0.2f), rotation, dark, red);
                    // 斜めの材（ジグザグ）
                    if (i < bays)
                    {
                        bool rising = i < bays / 2;
                        var lo = p + (rising ? Vector3.zero : dir * bay);
                        var hi = p + (rising ? dir * bay : Vector3.zero) + Vector3.up * height;
                        if (i == 0) hi = p + dir * bay + Vector3.up * height;
                        if (i == bays - 1) hi = p + Vector3.up * height;
                        var mid = (lo + hi) / 2f;
                        var tilt = Quaternion.LookRotation(hi - lo, side);
                        b.AddBox(mid + Vector3.up * 0.3f, new Vector3(0.18f, 0.18f, (hi - lo).magnitude), tilt, dark, red);
                    }
                }
            }

            // 上のつなぎ（両側の上弦をつなぐ横の材）
            for (int i = 1; i < bays; i += 2)
            {
                var p = start + dir * (bay * i) + Vector3.up * height;
                b.AddBox(p, new Vector3(width, 0.18f, 0.18f), rotation, dark, red);
            }
        }

        /// <summary>木の柵（岸に沿って start → end）。</summary>
        public static void Fence(MeshBuilder b, Vector3 start, Vector3 end)
        {
            var delta = end - start;
            float length = delta.magnitude;
            if (length < 0.5f) return;
            var rotation = Quaternion.LookRotation(new Vector3(delta.x, 0f, delta.z).normalized, Vector3.up);
            if (EnvironmentArt.Place(b, "fence", 0, (start + end) / 2f, rotation, new Vector3(1f, 1f, length / EnvironmentArt.FenceLength))) return;
            int posts = Mathf.Max(2, Mathf.CeilToInt(length / 2.2f) + 1);
            for (int i = 0; i < posts; i++)
            {
                var p = Vector3.Lerp(start, end, i / (float)(posts - 1));
                b.AddBox(p + Vector3.up * 0.55f, new Vector3(0.16f, 1.1f, 0.16f), rotation, DarkWood, Wood);
            }

            var mid = (start + end) / 2f;
            b.AddBox(mid + Vector3.up * 0.85f, new Vector3(0.1f, 0.12f, length), rotation, Wood);
            b.AddBox(mid + Vector3.up * 0.45f, new Vector3(0.1f, 0.12f, length), rotation, Wood);
        }

        /// <summary>桜の木（丸い花の塊）。</summary>
        public static void CherryTree(MeshBuilder b, Vector3 ground, float scale, System.Random r)
        {
            if (EnvironmentArt.Has("tree_cherry"))
            {
                float s = scale * (0.95f + (float)r.NextDouble() * 0.4f);
                EnvironmentArt.Place(b, "tree_cherry", r.Next(1000), ground, EnvironmentArt.RandomYaw(r), new Vector3(s, s * (0.9f + (float)r.NextDouble() * 0.2f), s));
                return;
            }

            float h = (2.4f + (float)r.NextDouble() * 1.2f) * scale;
            b.AddCylinder(ground, 0.24f * scale, 0.13f * scale, h * 0.65f, 6, new Color(0.38f, 0.27f, 0.22f));
            var pink = Color.Lerp(new Color(0.98f, 0.72f, 0.82f), new Color(1f, 0.84f, 0.9f), (float)r.NextDouble());
            int blobs = 3 + r.Next(3);
            for (int i = 0; i < blobs; i++)
            {
                var offset = new Vector3(((float)r.NextDouble() - 0.5f) * 1.6f, (float)r.NextDouble() * 0.8f, ((float)r.NextDouble() - 0.5f) * 1.6f) * scale;
                float s = (0.9f + (float)r.NextDouble() * 0.5f) * scale;
                b.AddBlob(ground + Vector3.up * h * 0.85f + offset, new Vector3(s, s * 0.8f, s), Quaternion.Euler(0, r.Next(360), 0), pink * 0.92f, Color.Lerp(pink, Color.white, 0.4f), 0.14f, r, smooth: true);
            }
        }

        /// <summary>蓮の葉のかたまり（水面に浮かぶ丸い葉＋ときどき桃色の花）。</summary>
        public static void LilyPads(MeshBuilder b, Vector3 water, System.Random r)
        {
            int count = 2 + r.Next(4);
            for (int i = 0; i < count; i++)
            {
                var p = water + new Vector3(((float)r.NextDouble() - 0.5f) * 2.2f, 0.02f, ((float)r.NextDouble() - 0.5f) * 2.2f);
                float radius = 0.35f + (float)r.NextDouble() * 0.35f;
                if (EnvironmentArt.Has("lilypad"))
                {
                    EnvironmentArt.Place(b, "lilypad", r.Next(1000), p, EnvironmentArt.RandomYaw(r), new Vector3(radius, 1f, radius));
                    if (r.NextDouble() < 0.15) EnvironmentArt.Place(b, "lotus", r, p + Vector3.up * 0.04f, EnvironmentArt.RandomYaw(r), 0.9f + (float)r.NextDouble() * 0.3f);
                    continue;
                }

                var green = Color.Lerp(new Color(0.32f, 0.6f, 0.28f), new Color(0.45f, 0.72f, 0.32f), (float)r.NextDouble());
                Disc(b, p, radius, green, Color.Lerp(green, new Color(0.9f, 1f, 0.6f), 0.3f), r.Next(360));
                if (r.NextDouble() < 0.3)
                {
                    var flower = new Color(1f, 0.62f, 0.78f);
                    for (int k = 0; k < 5; k++)
                    {
                        float a = k * Mathf.PI * 2f / 5f;
                        var petal = p + new Vector3(Mathf.Cos(a) * 0.1f, 0.1f, Mathf.Sin(a) * 0.1f);
                        b.AddBlob(petal, new Vector3(0.09f, 0.14f, 0.09f), Quaternion.Euler(Mathf.Cos(a) * 25f, 0f, Mathf.Sin(a) * 25f), flower, Color.white, 0.05f, r);
                    }

                    b.AddBlob(p + Vector3.up * 0.12f, Vector3.one * 0.05f, Quaternion.identity, new Color(1f, 0.85f, 0.3f), new Color(1f, 0.95f, 0.6f), 0f, r);
                }
            }
        }

        /// <summary>ガマ（茶色い穂のついた葦）。</summary>
        public static void Cattails(MeshBuilder b, Vector3 ground, float scale, System.Random r)
        {
            if (EnvironmentArt.Place(b, "cattails", r, ground, EnvironmentArt.RandomYaw(r), scale)) return;

            int count = 3 + r.Next(4);
            for (int i = 0; i < count; i++)
            {
                var p = ground + new Vector3(((float)r.NextDouble() - 0.5f) * 0.9f, 0, ((float)r.NextDouble() - 0.5f) * 0.9f) * scale;
                float h = (1.2f + (float)r.NextDouble() * 0.6f) * scale;
                b.AddCylinder(p, 0.03f * scale, 0.02f * scale, h, 4, new Color(0.45f, 0.62f, 0.3f));
                b.AddBlob(p + Vector3.up * (h * 0.86f), new Vector3(0.07f, 0.2f, 0.07f) * scale, Quaternion.identity, new Color(0.45f, 0.28f, 0.16f), new Color(0.55f, 0.36f, 0.2f), 0.05f, r, smooth: true);
                // 細長い葉
                b.AddCone(p, 0.06f * scale, h * 0.7f, 3, new Color(0.4f, 0.6f, 0.28f), new Color(0.6f, 0.72f, 0.35f));
            }
        }

        /// <summary>
        /// 太鼓橋（川をまたぐ赤い反り橋）。a と b は両岸の橋のたもと（地面）。rise は真ん中の高さ。
        /// </summary>
        public static void ArchBridge(MeshBuilder b, Vector3 a, Vector3 c, float rise, float deckWidth)
        {
            var span = c - a;
            var flat = new Vector3(span.x, 0f, span.z);
            var rotation = Quaternion.LookRotation(flat.normalized, Vector3.up);
            var groundMid = (a + c) / 2f;
            groundMid.y = Mathf.Min(a.y, c.y);
            if (EnvironmentArt.Place(b, "bridge", 0, groundMid, rotation,
                    new Vector3(deckWidth / 3.2f, rise / EnvironmentArt.BridgeRise, flat.magnitude / EnvironmentArt.BridgeSpan))) return;
            var side = rotation * Vector3.right;
            const int steps = 16;
            Vector3 Arc(float t) => Vector3.Lerp(a, c, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * rise);
            float stepLength = span.magnitude / steps;
            for (int i = 0; i < steps; i++)
            {
                float t0 = i / (float)steps;
                float t1 = (i + 1) / (float)steps;
                var p0 = Arc(t0);
                var p1 = Arc(t1);
                var center = (p0 + p1) / 2f;
                var tilt = Quaternion.LookRotation(p1 - p0, Vector3.up);
                b.AddBox(center, new Vector3(deckWidth, 0.3f, stepLength * 1.08f), tilt, DarkWood, Wood);
                // 欄干（赤）
                foreach (float s in new[] { -1f, 1f })
                {
                    b.AddBox(center + side * (deckWidth / 2f) * s + Vector3.up * 0.75f, new Vector3(0.14f, 0.14f, stepLength * 1.08f), tilt, ToriiRed);
                    if (i % 2 == 0) b.AddBox(p0 + side * (deckWidth / 2f) * s + Vector3.up * 0.4f, new Vector3(0.16f, 0.8f, 0.16f), rotation, ToriiRed);
                }
            }

            // 橋脚（たもとと中ほど）
            foreach (float t in new[] { 0.18f, 0.82f })
            {
                var top = Arc(t);
                foreach (float s in new[] { -1f, 1f })
                {
                    var foot = top + side * (deckWidth / 2f - 0.2f) * s;
                    float h = foot.y - Mathf.Min(a.y, c.y) + 1.5f;
                    b.AddCylinder(foot + Vector3.down * h, 0.2f, 0.18f, h, 6, DarkWood);
                }
            }
        }

        /// <summary>GOAL の門（市松模様の横断幕と紅白の柱）。across は柱が並ぶ向き。</summary>
        public static void GoalArch(MeshBuilder b, Vector3 ground, Vector3 across, float width)
        {
            across.y = 0f;
            across.Normalize();
            var rotation = Quaternion.LookRotation(Vector3.Cross(across, Vector3.up), Vector3.up);
            if (EnvironmentArt.Place(b, "gate_goal", 0, ground, rotation, new Vector3(width / EnvironmentArt.GateWidth, 1f, 1f))) return;
            float half = width / 2f;
            const float height = 5.2f;
            foreach (float s in new[] { -1f, 1f })
            {
                var foot = ground + across * half * s;
                for (int k = 0; k < 6; k++)
                {
                    // 紅白の柱
                    b.AddCylinder(foot + Vector3.up * (k * height / 6f - 0.3f), 0.3f, 0.3f, height / 6f, 10, k % 2 == 0 ? ToriiRed : Color.white);
                }

                b.AddBlob(foot + Vector3.up * (height + 0.1f), Vector3.one * 0.45f, Quaternion.identity, new Color(1f, 0.82f, 0.25f), new Color(1f, 0.95f, 0.6f), 0f, new System.Random(3), smooth: true);
            }

            // 市松模様の横断幕
            const int cells = 14;
            float cell = (width - 0.6f) / cells;
            for (int i = 0; i < cells; i++)
            {
                for (int j = 0; j < 2; j++)
                {
                    var center = ground + across * (-half + 0.3f + cell * (i + 0.5f)) + Vector3.up * (height - 0.45f - j * cell * 0.9f);
                    b.AddBox(center, new Vector3(cell, cell * 0.9f, 0.12f), rotation, (i + j) % 2 == 0 ? new Color(0.15f, 0.15f, 0.18f) : Color.white);
                }
            }

            b.AddBox(ground + Vector3.up * (height + 0.1f), new Vector3(width + 0.4f, 0.3f, 0.3f), rotation, ToriiRed);
        }

        /// <summary>
        /// 里の民家（白壁＋木の柱＋紺の瓦の切妻屋根。art_reference の里のせせらぎ）。ground は建物の中心の地面、facing は正面（川へ向ける）。
        /// </summary>
        public static void House(MeshBuilder b, Vector3 ground, Vector3 facing, float scale, System.Random r)
        {
            facing.y = 0f;
            var rotation = Quaternion.LookRotation(facing.normalized, Vector3.up);
            if (EnvironmentArt.Has("house"))
            {
                EnvironmentArt.Place(b, "house", r.Next(1000), ground, rotation, Vector3.one * scale);
                return;
            }

            var right = rotation * Vector3.right;
            var forward = rotation * Vector3.forward;
            float w = (4.2f + (float)r.NextDouble() * 1.6f) * scale;
            float d = (3.4f + (float)r.NextDouble() * 1.0f) * scale;
            float h = 2.4f * scale;
            var wall = Color.Lerp(new Color(0.95f, 0.92f, 0.84f), new Color(0.9f, 0.84f, 0.72f), (float)r.NextDouble());
            Color[] roofs = { new Color(0.24f, 0.32f, 0.5f), new Color(0.3f, 0.28f, 0.3f), new Color(0.55f, 0.27f, 0.2f) };
            var roof = roofs[r.Next(roofs.Length)];

            // 石の土台・白壁・木の柱と腰板
            b.AddBox(ground + Vector3.up * 0.15f, new Vector3(w + 0.4f, 0.6f, d + 0.4f), rotation, Stone * 0.9f);
            b.AddBox(ground + Vector3.up * (0.45f + h / 2f), new Vector3(w, h, d), rotation, wall);
            b.AddBox(ground + Vector3.up * (0.45f + h * 0.2f), new Vector3(w + 0.04f, h * 0.4f, d + 0.04f), rotation, Wood);
            foreach (float sx in new[] { -1f, 0f, 1f })
            {
                foreach (float sz in new[] { -1f, 1f })
                {
                    b.AddBox(ground + right * (w / 2f * sx) + forward * (d / 2f * sz) + Vector3.up * (0.45f + h / 2f), new Vector3(0.18f, h, 0.18f), rotation, DarkWood);
                }
            }

            // 正面の窓（障子の明かり）
            b.AddBox(ground + forward * (d / 2f + 0.03f) + Vector3.up * (0.45f + h * 0.62f), new Vector3(w * 0.42f, h * 0.32f, 0.06f), rotation, new Color(1f, 0.93f, 0.72f));

            // 切妻屋根（棟は左右方向）。軒を出して、少し反らせる
            float eave = 0.6f * scale;
            float ridge = 1.5f * scale;
            var top = ground + Vector3.up * (0.45f + h);
            var ridgeL = top + Vector3.up * ridge - right * (w / 2f + eave);
            var ridgeR = top + Vector3.up * ridge + right * (w / 2f + eave);
            foreach (float s in new[] { -1f, 1f })
            {
                var eaveL = top - right * (w / 2f + eave) + forward * ((d / 2f + eave) * s) - Vector3.up * 0.15f;
                var eaveR = top + right * (w / 2f + eave) + forward * ((d / 2f + eave) * s) - Vector3.up * 0.15f;
                var outward = (forward * s + Vector3.up).normalized;
                b.AddQuad(ridgeL, ridgeR, eaveR, eaveL, outward, roof);
                b.AddQuad(ridgeL - Vector3.up * 0.18f, ridgeR - Vector3.up * 0.18f, eaveR - Vector3.up * 0.18f, eaveL - Vector3.up * 0.18f, -outward, roof * 0.6f);
            }

            // 妻壁（三角）と棟木
            foreach (float s in new[] { -1f, 1f })
            {
                var c = top + right * (w / 2f * s);
                var a = c + forward * (d / 2f);
                var e = c - forward * (d / 2f);
                var p = c + Vector3.up * (ridge - 0.1f);
                var n = right * s;
                if (Vector3.Dot(Vector3.Cross(e - a, p - a), n) < 0f) b.AddFlatTriangle(a, p, e, wall);
                else b.AddFlatTriangle(a, e, p, wall);
            }

            b.AddBox(top + Vector3.up * (ridge + 0.05f), new Vector3(w + eave * 2f + 0.2f, 0.25f, 0.3f), rotation, roof * 0.75f);
        }

        /// <summary>水車（木の輪と小屋）。axle は軸の位置（岸の水際）、across は軸の向き（川を横切る向き）。</summary>
        public static void WaterWheel(MeshBuilder b, Vector3 axle, Vector3 across, float radius)
        {
            across.y = 0f;
            across.Normalize();
            if (EnvironmentArt.Place(b, "waterwheel", 0, axle, Quaternion.LookRotation(Vector3.Cross(across, Vector3.up), Vector3.up), Vector3.one * (radius / 2.3f))) return;
            var along = Vector3.Cross(Vector3.up, across).normalized;
            const int spokes = 12;
            float width = radius * 0.45f;
            for (int i = 0; i < spokes; i++)
            {
                float a = i * Mathf.PI * 2f / spokes;
                var dir = along * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a);
                var rot = Quaternion.LookRotation(across, dir);
                // 輻（スポーク）と羽根板
                b.AddBox(axle + dir * (radius * 0.5f), new Vector3(0.12f, radius, 0.12f), rot, DarkWood);
                b.AddBox(axle + dir * (radius * 0.95f), new Vector3(0.1f, radius * 0.28f, width), Quaternion.LookRotation(across, Vector3.Cross(across, dir)), Wood);
                // 外輪
                float a1 = (i + 1) * Mathf.PI * 2f / spokes;
                var p0 = axle + dir * radius;
                var p1 = axle + (along * Mathf.Cos(a1) + Vector3.up * Mathf.Sin(a1)) * radius;
                foreach (float s in new[] { -0.5f, 0.5f })
                {
                    var off = across * (width * s);
                    b.AddBox((p0 + p1) / 2f + off, new Vector3(0.12f, 0.16f, (p1 - p0).magnitude * 1.05f), Quaternion.LookRotation(p1 - p0, Vector3.Cross(p1 - p0, across)), DarkWood);
                }
            }

            b.AddCylinder(axle - across * (width * 0.8f), 0.18f, 0.18f, 0.01f, 8, DarkWood);
            b.AddBox(axle, new Vector3(0.3f, 0.3f, width * 1.6f), Quaternion.LookRotation(across), DarkWood);
            // 軸受けの柱
            b.AddBox(axle + across * (width * 0.75f) + Vector3.down * (radius * 0.5f), new Vector3(0.25f, radius + 0.4f, 0.25f), Quaternion.LookRotation(across), DarkWood);
        }

        /// <summary>水平な円盤（蓮の葉）。中心から少し切れ込みを入れる。</summary>
        private static void Disc(MeshBuilder b, Vector3 center, float radius, Color color, Color rim, int rotationDegrees)
        {
            const int sides = 12;
            float start = rotationDegrees * Mathf.Deg2Rad;
            for (int i = 0; i < sides; i++)
            {
                // 1つ分だけ切れ込み（蓮の葉の形）
                if (i == 0) continue;
                float a0 = start + i * Mathf.PI * 2f / sides;
                float a1 = start + (i + 1) * Mathf.PI * 2f / sides;
                var p0 = center + new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * radius;
                var p1 = center + new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * radius;
                int s = b.AddVertex(center + Vector3.up * 0.01f, Vector3.up, color);
                b.AddVertex(p1, Vector3.up, rim);
                b.AddVertex(p0, Vector3.up, rim);
                b.AddTriangle(s, s + 1, s + 2);
            }
        }
    }
}
