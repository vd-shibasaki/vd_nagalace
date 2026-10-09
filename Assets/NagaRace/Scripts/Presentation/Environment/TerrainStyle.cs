using UnityEngine;

namespace NagaRace.Presentation.Environment
{
    /// <summary>
    /// 川（水面の端）からの距離 d で決める地形の高さと色（川・ホームの池で共通）。
    /// 濡れた砂 → 砂利の岸 → 草地 → なだらかな丘。遠くは少し青みがかる（空気遠近）。
    /// </summary>
    public static class TerrainStyle
    {
        public static float Height(float d, float x, float z)
        {
            if (d < 0f) return -1.1f + Mathf.Clamp01(d + 1f) * 0.6f;
            float h;
            if (d < 1.2f) h = Mathf.Lerp(-0.3f, 0.06f, d / 1.2f);
            else if (d < 3.5f) h = Mathf.Lerp(0.06f, 0.28f, (d - 1.2f) / 2.3f);
            else
            {
                float hill = Mathf.Pow(Mathf.SmoothStep(0f, 1f, (d - 3.5f) / 45f), 1.3f);
                float big = Mathf.PerlinNoise(x * 0.012f + 31.7f, z * 0.012f + 7.3f);
                h = 0.28f + hill * (3.5f + big * 7f);
            }

            float bumps = (Mathf.PerlinNoise(x * 0.11f, z * 0.11f) - 0.5f) * 0.35f * Mathf.Clamp01((d - 2f) / 6f);
            return h + bumps;
        }

        public static UnityEngine.Color Color(float d, float x, float z)
        {
            var bed = new UnityEngine.Color(0.40f, 0.42f, 0.36f);
            var wetSand = new UnityEngine.Color(0.56f, 0.51f, 0.40f);
            var pebble = new UnityEngine.Color(0.74f, 0.70f, 0.60f);
            var grassA = new UnityEngine.Color(0.43f, 0.67f, 0.31f);
            var grassB = new UnityEngine.Color(0.56f, 0.75f, 0.35f);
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
