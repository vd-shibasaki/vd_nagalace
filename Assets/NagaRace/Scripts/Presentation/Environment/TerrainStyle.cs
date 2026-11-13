using UnityEngine;

namespace NagaRace.Presentation.Environment
{
    /// <summary>
    /// 川（水面の端）からの距離 d で決める地形の高さと色（川・ホームの池で共通）。
    /// 濡れた砂 → 砂利の岸 → 草地 → なだらかな丘。遠くは少し青みがかる（空気遠近）。
    /// </summary>
    public static class TerrainStyle
    {
        /// <summary>川沿いの土の道の中心（川からの距離 m）。道の描画は VertexColorLit が画素ごとに行う。</summary>
        public const float PathCenter = 8.8f;

        /// <summary>土の道の上（木・茂みを置かない範囲）か。シェーダーの道の揺れ（±0.9m）を含めて広めに取る。</summary>
        public static bool OnPath(float d) => Mathf.Abs(d - PathCenter) < 2.4f;

        /// <summary>地形の頂点の uv1。x=1 で地面の作り込み（色むら・道）を有効にし、y に川からの距離を渡す。</summary>
        public static Vector2 GroundUv(float d) => new Vector2(1f, d);

        public static float Height(float d, float x, float z)
        {
            if (d < 0f) return -1.1f + Mathf.Clamp01(d + 1f) * 0.6f;
            float h;
            if (d < 1.2f) h = Mathf.Lerp(-0.3f, 0.06f, d / 1.2f);
            else if (d < 3.5f) h = Mathf.Lerp(0.06f, 0.28f, (d - 1.2f) / 2.3f);
            else
            {
                // 川から少し離れると丘が立ち上がり、谷の中を流れているように見せる
                float hill = Mathf.Pow(Mathf.SmoothStep(0f, 1f, (d - 3.5f) / 38f), 1.25f);
                float big = Mathf.PerlinNoise(x * 0.012f + 31.7f, z * 0.012f + 7.3f);
                h = 0.28f + hill * (4.5f + big * 9f);
            }

            float bumps = (Mathf.PerlinNoise(x * 0.11f, z * 0.11f) - 0.5f) * 0.35f * Mathf.Clamp01((d - 2f) / 6f);
            return h + bumps;
        }

        /// <summary>川岸の段（石垣・岩の上の土手）の高さ（水面から m）。Tools/blender/make_environment.py の BANK_TOP_HIGH − 0.1。</summary>
        public const float BankTop = 2.5f;

        /// <summary>
        /// レースの川の地形の高さ（参考画像の「石垣と岩に囲まれた川」）。水ぎわから 2 m で段の上（BankTop）まで上がり、
        /// 土手の上はほぼ平ら（家・桜・松を並べる）。川から 10 m より外は林におおわれた丘になる。hills は丘の高さの倍率（滝のコースは谷を深く）。
        /// </summary>
        public static float RiverHeight(float d, float x, float z, float hills)
        {
            if (d < 0f) return -1.1f + Mathf.Clamp01(d + 1f) * 0.6f;
            float h;
            // 立ち上がりは石垣の前面より奥（石垣の土手の下）から。3 m の格子で石垣の前に地面がはみ出さないように
            if (d < 0.9f) h = Mathf.Lerp(-0.3f, 0.05f, d / 0.9f);
            else if (d < 2.0f) h = Mathf.Lerp(0.05f, BankTop - 0.05f, Mathf.SmoothStep(0f, 1f, (d - 0.9f) / 1.1f));
            else
            {
                float hill = Mathf.Pow(Mathf.SmoothStep(0f, 1f, (d - 10f) / 34f), 1.2f);
                float big = Mathf.PerlinNoise(x * 0.012f + 31.7f, z * 0.012f + 7.3f);
                h = BankTop - 0.05f + hill * (6f + big * 10f) * hills;
            }

            float bumps = (Mathf.PerlinNoise(x * 0.11f, z * 0.11f) - 0.5f) * 0.3f * Mathf.Clamp01((d - 3f) / 6f);
            return h + bumps;
        }

        /// <summary>レースの川の地形の色。水ぎわの急な所は岩の灰色（遠くで石垣・岩が描かれなくても岸が岩に見える）。</summary>
        public static UnityEngine.Color RiverColor(float d, float x, float z)
        {
            if (d < 0f || d > 2.4f) return Color(d < 0f ? d : d + 2f, x, z);
            float m = Mathf.PerlinNoise(x * 0.4f, z * 0.4f);
            var stone = UnityEngine.Color.Lerp(new UnityEngine.Color(0.50f, 0.52f, 0.55f), new UnityEngine.Color(0.66f, 0.67f, 0.69f), m);
            return UnityEngine.Color.Lerp(stone, Color(4.5f, x, z), Mathf.SmoothStep(0f, 1f, (d - 1.5f) / 0.9f));
        }

        public static UnityEngine.Color Color(float d, float x, float z)
        {
            var bed = new UnityEngine.Color(0.40f, 0.42f, 0.36f);
            var wetSand = new UnityEngine.Color(0.56f, 0.51f, 0.40f);
            var pebble = new UnityEngine.Color(0.74f, 0.70f, 0.60f);
            var grassA = new UnityEngine.Color(0.40f, 0.64f, 0.30f);
            var grassB = new UnityEngine.Color(0.50f, 0.71f, 0.34f);
            var grassDeep = new UnityEngine.Color(0.33f, 0.56f, 0.29f);

            if (d < 0f) return bed;
            if (d < 1.4f) return UnityEngine.Color.Lerp(wetSand, pebble, d / 1.4f);
            float n = Mathf.PerlinNoise(x * 0.05f + 3.1f, z * 0.05f + 9.2f);
            float m = Mathf.PerlinNoise(x * 0.17f, z * 0.17f);
            var grass = UnityEngine.Color.Lerp(UnityEngine.Color.Lerp(grassDeep, grassA, n * 1.4f), grassB, Mathf.Clamp01((m - 0.55f) * 2.5f));
            if (d < 4.5f)
            {
                var stones = UnityEngine.Color.Lerp(pebble, pebble * 0.88f, m);
                return UnityEngine.Color.Lerp(stones, grass, Mathf.SmoothStep(0f, 1f, (d - 1.4f) / 3.1f));
            }

            // 遠くは少し青みがかる（空気遠近）
            return UnityEngine.Color.Lerp(grass, new UnityEngine.Color(0.45f, 0.62f, 0.45f), Mathf.Clamp01((d - 40f) / 35f) * 0.35f);
        }
    }
}
