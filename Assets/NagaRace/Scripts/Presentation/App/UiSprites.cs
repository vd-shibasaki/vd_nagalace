using UnityEngine;

namespace NagaRace.Presentation.App
{
    /// <summary>
    /// UI 用のスプライト。Art（UiArtCatalog）に素材があればそれを、なければコードで描いた仮素材を返す。
    /// Resources に依存しない（Art は AppBootstrap / RacePresenter が SerializeField から渡す）。
    /// </summary>
    public static class UiSprites
    {
        /// <summary>UI 素材の一覧。null ならすべてコードで描いた仮素材。</summary>
        public static UiArtCatalog Art { get; set; }

        /// <summary>素材があればそれを、なければ fallback を返す（Unity の null 判定のため）。</summary>
        private static Sprite Pick(Sprite art, System.Func<Sprite> fallback)
        {
            return art != null ? art : fallback();
        }

        private static Sprite FromArt(System.Func<UiArtCatalog, Sprite> get)
        {
            if (Art == null) return null;
            var sprite = get(Art);
            return sprite != null ? sprite : null;
        }

        // ---- 素材だけにあるもの（なければ null。呼び出し側で今までの描き方にする） ----
        public static Sprite Card => FromArt(a => a.Card);
        public static Sprite Glass => FromArt(a => a.Glass);
        public static Sprite GlassRim => FromArt(a => a.GlassRim);
        public static Sprite ButtonFill => FromArt(a => a.ButtonFill);
        public static Sprite ButtonFrame => FromArt(a => a.ButtonFrame);
        public static Sprite ButtonFrameLight => FromArt(a => a.ButtonFrameLight);
        public static Sprite Pill => FromArt(a => a.Pill);
        public static Sprite Tab => FromArt(a => a.Tab);
        public static Sprite Bubble => FromArt(a => a.Bubble);
        public static Sprite BubbleTail => FromArt(a => a.BubbleTail);
        public static Sprite MinimapFrame => FromArt(a => a.MinimapFrame);
        public static Sprite RankSlot => FromArt(a => a.RankSlot);
        public static Sprite RankSlotBack => FromArt(a => a.RankSlotBack);
        public static Sprite FurnaceRing => FromArt(a => a.FurnaceRing);
        public static Sprite FurnaceCore => FromArt(a => a.FurnaceCore);
        public static Sprite FurnaceGloss => FromArt(a => a.FurnaceGloss);
        public static Sprite FurnaceEmblem => FromArt(a => a.FurnaceEmblem);
        public static Sprite FurnacePlate => FromArt(a => a.FurnacePlate);
        public static Sprite Laurel => FromArt(a => a.Laurel);
        public static Sprite Logo => FromArt(a => a.Logo);
        public static Sprite Koishi => FromArt(a => a.Koishi);

        /// <summary>葉っぱ（ナビ・ゲージの印）。素材がなければタップエフェクトと同じ葉。</summary>
        public static Sprite NavLeaf => Pick(FromArt(a => a.NavLeaf), () => Leaf);

        /// <summary>着順のメダル（1〜3 は金銀銅、それ以外は無地）。</summary>
        public static Sprite Medal(int rank) => FromArt(a => rank == 1 ? a.MedalGold : rank == 2 ? a.MedalSilver : rank == 3 ? a.MedalBronze : a.MedalPlain);

        /// <summary>ならしのカードの絵（なければ null。カードは文字だけになる）。</summary>
        public static Sprite Training(string trainingId) => FromArt(a => a.Training(trainingId));

        /// <summary>天気（0 晴 / 1 曇 / 2 雨 / 3 大雨 / 4 風）。</summary>
        public static Sprite Weather(int index) => FromArt(a => a.Weather(index));

        /// <summary>危険度（0 安全 / 1 注意 / 2 危険 / 3 極危険）。</summary>
        public static Sprite Risk(int index) => FromArt(a => a.Risk(index));

        /// <summary>格（0 新葉戦 / 1 地方 / 2 重賞 / 3 G1 / 4 MOST HIGHER RIVER）。</summary>
        public static Sprite Grade(int index) => FromArt(a => a.Grade(index));

        /// <summary>傷みの5段階（0 元気 … 4 限界）。</summary>
        public static Sprite Wound(int index) => FromArt(a => a.Wound(index));

        /// <summary>実況カワウソの顔（0 通常 / 1 興奮 / 2 笑い）。なければ null。</summary>
        public static Sprite Announcer(int index) => FromArt(a => a.Announcer(index));

        /// <summary>解説カメの顔（0 通常 / 1 考え中 / 2 びっくり）。なければ null。</summary>
        public static Sprite Analyst(int index) => FromArt(a => a.Analyst(index));

        // ---- 和風（tools/make_ui_wafu.py）。なければ null（呼び出し側は今までの見た目にする） ----
        public static Sprite Washi => FromArt(a => a.Washi);
        public static Sprite Seigaiha => FromArt(a => a.Seigaiha);
        public static Sprite BrushBand => FromArt(a => a.BrushBand);
        public static Sprite Hanko => FromArt(a => a.Hanko);
        public static Sprite CardWafu => FromArt(a => a.CardWafu);
        public static Sprite Asanoha => FromArt(a => a.Asanoha);
        public static Sprite CardGlass => FromArt(a => a.CardGlass);

        /// <summary>アイコン（"fatigue" / "race" / "calendar" / "narrator" / "growth" / "heal" など）。なければ null。</summary>
        public static Sprite Icon(string id) => FromArt(a => a.Icon(id));

        /// <summary>能力のアイコン（キーは "stats.flowSpeed" / "affinity.rapid" / "furnace.output" など）。なければ null。</summary>
        public static Sprite ParameterIcon(string parameterKey) =>
            string.IsNullOrEmpty(parameterKey) ? null : Icon(parameterKey.Replace('.', '_').ToLowerInvariant());

        private static Sprite _rounded;
        private static Sprite _roundedSmall;
        private static Sprite _circle;
        private static Sprite _leaf;
        private static Sprite _leafFace;
        private static Sprite _star;

        /// <summary>角丸（9スライス）。パネル・カード・ボタンに使う。</summary>
        public static Sprite Rounded => Pick(FromArt(a => a.Rounded), () => _rounded ?? (_rounded = CreateRounded(96, 30)));

        /// <summary>小さめの角丸（タグ・バッジ）。</summary>
        public static Sprite RoundedSmall => Pick(FromArt(a => a.RoundedSmall), () => _roundedSmall ?? (_roundedSmall = CreateRounded(48, 14)));

        public static Sprite Circle => _circle ?? (_circle = CreateShape(64, (x, y) => Inside(x, y, 0.5f, 0.5f, 0.48f) ? 1f : 0f));

        private static Sprite _smooth;
        private static Sprite _capsule;

        /// <summary>
        /// 【2026-11 テーマ】なめらかな大きめの角丸（9スライス・縁 40px）。カードとボタンに使う。
        /// 角の見た目の半径 = 40 / pixelsPerUnitMultiplier。
        /// </summary>
        public static Sprite Smooth => _smooth != null ? _smooth : (_smooth = CreateRounded(128, 40));

        /// <summary>【2026-11 テーマ】両端が丸いカプセル（9スライス・縁 63px）。タグ・ピル・ドックに使う。pixelsPerUnitMultiplier = 126 / 高さ。</summary>
        public static Sprite Capsule => _capsule != null ? _capsule : (_capsule = CreateRounded(128, 63));

        /// <summary>葉っぱ（タップエフェクト用）。</summary>
        public static Sprite Leaf => _leaf ?? (_leaf = CreateShape(64, LeafAlpha));

        /// <summary>顔つきの葉っぱ（ちびキャラの代わりのアイコン）。体の色は Image.color で系統色に染める。</summary>
        public static Sprite LeafFace => _leafFace ?? (_leafFace = CreateLeafFace(128));

        public static Sprite Star => _star ?? (_star = CreateShape(64, StarAlpha));

        private static Sprite _flame;
        private static Sprite _clock;
        private static Sprite _ring;
        private static Sprite _softCircle;

        /// <summary>炎（葉脈炉ボタン）。下が丸く、上が3つにゆらぐ。</summary>
        public static Sprite Flame => _flame ?? (_flame = CreateShape(96, FlameAlpha));

        /// <summary>時計（レースタイム）。</summary>
        public static Sprite Clock => Pick(FromArt(a => a.Clock), () => _clock ?? (_clock = CreateShape(64, ClockAlpha)));

        /// <summary>輪（ボタンの縁・自キャラの印）。</summary>
        public static Sprite Ring => _ring ?? (_ring = CreateShape(96, (x, y) =>
        {
            float d = Mathf.Sqrt((x - 0.5f) * (x - 0.5f) + (y - 0.5f) * (y - 0.5f));
            return d <= 0.49f && d >= 0.40f ? 1f : 0f;
        }));

        /// <summary>ふんわりした光の円（中心ほど濃い）。</summary>
        public static Sprite SoftCircle => _softCircle ?? (_softCircle = CreateShape(64, (x, y) =>
        {
            float d = Mathf.Sqrt((x - 0.5f) * (x - 0.5f) + (y - 0.5f) * (y - 0.5f)) * 2f;
            return Mathf.Clamp01(1f - d) * Mathf.Clamp01(1f - d);
        }));

        private static Sprite _house;
        private static Sprite _sprout;
        private static Sprite _trophy;
        private static Sprite _tree;

        /// <summary>家（ナビ: ホーム）。</summary>
        public static Sprite House => Pick(FromArt(a => a.NavHome), () => _house ?? (_house = CreateShape(96, (x, y) =>
        {
            bool roof = y >= 0.5f && y <= 0.9f && Mathf.Abs(x - 0.5f) <= (0.9f - y) * 1.15f;
            bool body = x >= 0.2f && x <= 0.8f && y >= 0.1f && y <= 0.55f;
            bool door = x >= 0.42f && x <= 0.58f && y >= 0.1f && y <= 0.34f;
            return (roof || body) && !door ? 1f : 0f;
        })));

        /// <summary>双葉（ナビ: 育成）。</summary>
        public static Sprite Sprout => Pick(FromArt(a => a.NavTraining), () => _sprout ?? (_sprout = CreateShape(96, (x, y) =>
        {
            bool stem = Mathf.Abs(x - 0.5f) <= 0.04f && y >= 0.1f && y <= 0.58f;
            bool ground = y >= 0.08f && y <= 0.16f && Mathf.Abs(x - 0.5f) <= 0.3f;
            return stem || ground || Ellipse(x, y, 0.32f, 0.64f, 0.2f, 0.11f, 30f) || Ellipse(x, y, 0.68f, 0.7f, 0.22f, 0.12f, -30f) ? 1f : 0f;
        })));

        /// <summary>トロフィー（ナビ: 大会）。</summary>
        public static Sprite Trophy => Pick(FromArt(a => a.NavTournament), () => _trophy ?? (_trophy = CreateShape(96, (x, y) =>
        {
            bool bowl = y >= 0.48f && y <= 0.9f && Ellipse(x, y, 0.5f, 0.9f, 0.3f, 0.44f, 0f);
            float dl = Mathf.Sqrt((x - 0.22f) * (x - 0.22f) + (y - 0.72f) * (y - 0.72f));
            float dr = Mathf.Sqrt((x - 0.78f) * (x - 0.78f) + (y - 0.72f) * (y - 0.72f));
            bool handles = (dl <= 0.12f && dl >= 0.06f && x < 0.3f) || (dr <= 0.12f && dr >= 0.06f && x > 0.7f);
            bool stem = Mathf.Abs(x - 0.5f) <= 0.06f && y >= 0.24f && y <= 0.5f;
            bool foot = Mathf.Abs(x - 0.5f) <= 0.22f && y >= 0.1f && y <= 0.24f;
            return bowl || handles || stem || foot ? 1f : 0f;
        })));

        /// <summary>木（ナビ: 親木園）。</summary>
        public static Sprite Tree => Pick(FromArt(a => a.NavTree), () => _tree ?? (_tree = CreateShape(96, (x, y) =>
        {
            bool crown = Inside(x, y, 0.5f, 0.64f, 0.27f) || Inside(x, y, 0.3f, 0.52f, 0.17f) || Inside(x, y, 0.7f, 0.52f, 0.17f);
            bool trunk = Mathf.Abs(x - 0.5f) <= 0.07f && y >= 0.1f && y <= 0.45f;
            return crown || trunk ? 1f : 0f;
        })));

        /// <summary>回転した楕円の内側か（角度は度）。</summary>
        private static bool Ellipse(float x, float y, float cx, float cy, float rx, float ry, float degrees)
        {
            float a = degrees * Mathf.Deg2Rad;
            float dx = x - cx;
            float dy = y - cy;
            float u = dx * Mathf.Cos(a) + dy * Mathf.Sin(a);
            float v = -dx * Mathf.Sin(a) + dy * Mathf.Cos(a);
            return (u * u) / (rx * rx) + (v * v) / (ry * ry) <= 1f;
        }

        private static Sprite CreateRounded(int size, int radius)
        {
            var texture = NewTexture(size);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0, Mathf.Max(radius - x - 0.5f, x + 0.5f - (size - radius)));
                    float dy = Mathf.Max(0, Mathf.Max(radius - y - 0.5f, y + 0.5f - (size - radius)));
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);
                    byte alpha = (byte)(255 * Mathf.Clamp01(radius - distance + 0.5f));
                    pixels[y * size + x] = new Color32(255, 255, 255, alpha);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply();
            var border = new Vector4(radius, radius, radius, radius);
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        }

        private static Sprite CreateShape(int size, System.Func<float, float, float> alpha)
        {
            var texture = NewTexture(size);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float a = 0;
                    // 4点サンプリングで縁をなめらかに
                    for (int s = 0; s < 4; s++)
                    {
                        float u = (x + 0.25f + 0.5f * (s % 2)) / size;
                        float v = (y + 0.25f + 0.5f * (s / 2)) / size;
                        a += alpha(u, v);
                    }

                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255 * a / 4f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateLeafFace(int size)
        {
            var texture = NewTexture(size);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size;
                    float v = (y + 0.5f) / size;
                    float body = LeafAlpha(u, v);
                    Color color = Color.white;
                    // 目（黒い楕円）とほっぺ。体の色は Image.color で乗算されるため、目は黒、ほっぺは薄い赤
                    if (Inside((u - 0.40f) * 1.6f + 0.40f, v, 0.40f, 0.50f, 0.055f) || Inside((u - 0.60f) * 1.6f + 0.60f, v, 0.60f, 0.50f, 0.055f))
                    {
                        color = new Color(0.12f, 0.12f, 0.12f);
                    }
                    else if (Inside(u, v, 0.31f, 0.40f, 0.05f) || Inside(u, v, 0.69f, 0.40f, 0.05f))
                    {
                        color = new Color(1f, 0.75f, 0.75f);
                    }
                    else if (Mathf.Abs(u - 0.5f) < 0.012f && v > 0.62f)
                    {
                        // 葉脈
                        color = new Color(0.82f, 0.82f, 0.82f);
                    }

                    pixels[y * size + x] = new Color(color.r, color.g, color.b, body);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>丸みのある葉の形（上が尖る）。</summary>
        private static float LeafAlpha(float u, float v)
        {
            float x = (u - 0.5f) * 2f;
            float y = (v - 0.45f) * 2f;
            // 下は丸く、上ほど細くなる
            float width = y < 0 ? Mathf.Sqrt(Mathf.Max(0, 1 - y * y * 1.2f)) * 0.85f : (1 - y / 1.05f) * 0.85f;
            return Mathf.Abs(x) <= width && y > -0.9f && y < 1.05f ? 1f : 0f;
        }

        /// <summary>炎: 丸い根元から伸びる3つの舌（真ん中が一番高い）。</summary>
        private static float FlameAlpha(float u, float v)
        {
            return Mathf.Max(Tongue(u, v, 0.5f, 0.3f, 0.26f, 0.66f, 0f),
                Mathf.Max(Tongue(u, v, 0.33f, 0.3f, 0.17f, 0.4f, -0.12f), Tongue(u, v, 0.67f, 0.3f, 0.17f, 0.4f, 0.12f)));
        }

        /// <summary>しずくを逆さにした炎の舌。lean で先端を左右に傾ける。</summary>
        private static float Tongue(float u, float v, float cx, float cy, float r, float height, float lean)
        {
            float dx = u - cx;
            float dy = v - cy;
            if (dy <= 0f) return dx * dx + dy * dy <= r * r ? 1f : 0f;
            float t = dy / height;
            if (t >= 1f) return 0f;
            float width = r * Mathf.Pow(1f - t, 1.4f) * Mathf.Sqrt(1f - t * 0.2f);
            float center = lean * t * t;
            return Mathf.Abs(dx - center) <= width ? 1f : 0f;
        }

        private static float ClockAlpha(float u, float v)
        {
            float x = u - 0.5f;
            float y = v - 0.5f;
            float d = Mathf.Sqrt(x * x + y * y);
            if (d > 0.48f) return 0f;
            if (d > 0.38f) return 1f;
            // 針（12時と3時）
            if (Mathf.Abs(x) < 0.04f && y > -0.02f && y < 0.28f) return 1f;
            if (Mathf.Abs(y) < 0.04f && x > -0.02f && x < 0.22f) return 1f;
            return 0f;
        }

        private static float StarAlpha(float u, float v)
        {
            float x = Mathf.Abs(u - 0.5f) * 2f;
            float y = Mathf.Abs(v - 0.5f) * 2f;
            // 4方向に伸びるキラキラ
            return Mathf.Pow(x, 0.5f) + Mathf.Pow(y, 0.5f) <= 1.05f ? 1f : 0f;
        }

        private static bool Inside(float u, float v, float cx, float cy, float r)
        {
            float dx = u - cx;
            float dy = v - cy;
            return dx * dx + dy * dy <= r * r;
        }

        private static Texture2D NewTexture(int size)
        {
            return new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
        }
    }
}
