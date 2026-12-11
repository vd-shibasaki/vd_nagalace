using NagaRace.Application.Race;
using NagaRace.Presentation.App;
using UnityEngine;

namespace NagaRace.Presentation.Race
{
    /// <summary>
    /// 実況（カワウソのカワ太）と解説（カメのゲンさん）の顔アイコン。
    /// 絵は設定資料（art_reference/ながレース実況解説キャラクター設定資料.png）の表情3種を切り出したもの（UiArtCatalog）。
    /// 素材がないとき（テスト・カタログ未設定）は、コードで描いた仮の絵を使う。
    /// </summary>
    public static class CommentatorPortraits
    {
        private const int Size = 160;
        private static Sprite _announcer;
        private static Sprite _analyst;

        /// <summary>表情の番号。実況は 0 通常 / 1 興奮 / 2 笑い、解説は 0 通常 / 1 考え中 / 2 びっくり。</summary>
        public const int Normal = 0;

        /// <summary>話し手の顔。lineId（言い回しの番号）から表情を選ぶ。</summary>
        public static Sprite Of(CommentarySpeaker speaker, string lineId = null)
        {
            int mood = MoodOf(speaker, lineId);
            var art = speaker == CommentarySpeaker.Analyst ? UiSprites.Analyst(mood) : UiSprites.Announcer(mood);
            if (art != null) return art;
            if (speaker == CommentarySpeaker.Analyst) return _analyst != null ? _analyst : _analyst = Make("Analyst", DrawTurtle);
            return _announcer != null ? _announcer : _announcer = Make("Announcer", DrawOtter);
        }

        /// <summary>
        /// 言い回しの番号から表情を選ぶ（見た目だけ。レースには影響しない）。
        /// 実況: 自分の葉っぱの良い場面は笑い、盛り上がる場面は興奮、事故・ダメージなどは通常。
        /// 解説: 岩・引っ張りすぎ・接戦はびっくり、読み・助言は考え中、ほめる・ねぎらうは通常。
        /// </summary>
        public static int MoodOf(CommentarySpeaker speaker, string lineId)
        {
            if (string.IsNullOrEmpty(lineId)) return Normal;
            if (speaker == CommentarySpeaker.Analyst)
            {
                if (Starts(lineId, "ana.rock.", "ana.overflow", "ana.close")) return 2;
                if (Starts(lineId, "ana.intro.", "ana.start.", "ana.section.", "ana.furnace.early", "ana.half.", "ana.weed", "ana.log", "ana.item")) return 1;
                return Normal;
            }

            if (Starts(lineId, "ann.win.player", "ann.rank.up", "ann.lead.player", "ann.goodflow", "ann.boost")) return 2;
            if (Starts(lineId, "ann.intro.", "ann.start.", "ann.final", "ann.close", "ann.furnace.", "ann.overflow.", "ann.lead.other",
                    "ann.win.other", "ann.section.", "ann.skill.", "ann.core", "ann.finish.player")) return 1;
            return Normal;
        }

        private static bool Starts(string lineId, params string[] prefixes)
        {
            foreach (var prefix in prefixes)
            {
                if (lineId.StartsWith(prefix, System.StringComparison.Ordinal)) return true;
            }

            return false;
        }

        /// <summary>話し手ごとの帯の色（実況はオレンジ、解説は若草）。</summary>
        public static Color ColorOf(CommentarySpeaker speaker) =>
            speaker == CommentarySpeaker.Analyst ? new Color(0.36f, 0.62f, 0.32f) : new Color(0.93f, 0.5f, 0.16f);

        private delegate Color Painter(float x, float y);

        private static Sprite Make(string name, Painter painter)
        {
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[Size * Size];
            // 4点サンプルでふちをなめらかに
            for (int py = 0; py < Size; py++)
            {
                for (int px = 0; px < Size; px++)
                {
                    var c = new Color(0, 0, 0, 0);
                    for (int s = 0; s < 4; s++)
                    {
                        float x = (px + 0.25f + 0.5f * (s & 1)) / Size * 2f - 1f;
                        float y = (py + 0.25f + 0.5f * (s >> 1)) / Size * 2f - 1f;
                        var p = painter(x, y);
                        c.r += p.r * p.a;
                        c.g += p.g * p.a;
                        c.b += p.b * p.a;
                        c.a += p.a;
                    }

                    pixels[py * Size + px] = c.a > 0 ? new Color(c.r / c.a, c.g / c.a, c.b / c.a, c.a / 4f) : new Color(0, 0, 0, 0);
                }
            }

            texture.SetPixels(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), 100f);
        }

        private static bool Ellipse(float x, float y, float cx, float cy, float rx, float ry) =>
            (x - cx) * (x - cx) / (rx * rx) + (y - cy) * (y - cy) / (ry * ry) <= 1f;

        /// <summary>カワウソ: こげ茶の丸い顔、白っぽい口まわり、小さな耳、黒い鼻。マイク付き。</summary>
        private static Color DrawOtter(float x, float y)
        {
            var clear = new Color(0, 0, 0, 0);
            var fur = new Color(0.55f, 0.36f, 0.22f);
            var dark = new Color(0.36f, 0.22f, 0.13f);
            var muzzle = new Color(0.96f, 0.9f, 0.8f);
            var ink = new Color(0.12f, 0.08f, 0.06f);
            var c = clear;
            // 背景の丸（明るいクリーム）
            if (x * x + y * y <= 0.98f) c = new Color(1f, 0.93f, 0.78f);
            // 耳
            if (Ellipse(x, y, -0.56f, 0.5f, 0.17f, 0.15f) || Ellipse(x, y, 0.56f, 0.5f, 0.17f, 0.15f)) c = dark;
            if (Ellipse(x, y, -0.56f, 0.5f, 0.09f, 0.08f) || Ellipse(x, y, 0.56f, 0.5f, 0.09f, 0.08f)) c = new Color(0.85f, 0.6f, 0.5f);
            // 顔
            if (Ellipse(x, y, 0f, -0.02f, 0.68f, 0.6f)) c = fur;
            // 口まわり（白い）
            if (Ellipse(x, y, -0.17f, -0.22f, 0.24f, 0.2f) || Ellipse(x, y, 0.17f, -0.22f, 0.24f, 0.2f)) c = muzzle;
            // 目（黒目と光）
            if (Ellipse(x, y, -0.28f, 0.12f, 0.085f, 0.1f) || Ellipse(x, y, 0.28f, 0.12f, 0.085f, 0.1f)) c = ink;
            if (Ellipse(x, y, -0.25f, 0.16f, 0.03f, 0.035f) || Ellipse(x, y, 0.31f, 0.16f, 0.03f, 0.035f)) c = Color.white;
            // 鼻と口
            if (Ellipse(x, y, 0f, -0.1f, 0.1f, 0.065f)) c = ink;
            if (Ellipse(x, y, 0f, -0.33f, 0.09f, 0.06f) && y < -0.31f) c = new Color(0.86f, 0.33f, 0.33f);
            // ほっぺ
            if (Ellipse(x, y, -0.45f, -0.12f, 0.1f, 0.06f) || Ellipse(x, y, 0.45f, -0.12f, 0.1f, 0.06f)) c = Color.Lerp(c, new Color(1f, 0.55f, 0.5f), 0.6f);
            // ひげ
            for (int s = -1; s <= 1; s += 2)
            {
                for (int k = 0; k < 2; k++)
                {
                    float yy = -0.2f - k * 0.08f + (x * s - 0.4f) * 0.15f * (k == 0 ? 1f : -1f);
                    float xs = x * s;
                    if (xs > 0.38f && xs < 0.66f && Mathf.Abs(y - yy) < 0.012f) c = dark;
                }
            }

            // マイク（右下）
            if (Ellipse(x, y, 0.55f, -0.62f, 0.13f, 0.13f)) c = new Color(0.25f, 0.27f, 0.32f);
            if (Ellipse(x, y, 0.52f, -0.58f, 0.04f, 0.04f)) c = new Color(0.6f, 0.62f, 0.7f);
            if (x * x + y * y > 0.98f) c = clear;
            return c;
        }

        /// <summary>カメ: 若草色の丸い顔、甲羅の模様の帽子、白いまゆげ（年寄りの解説）。</summary>
        private static Color DrawTurtle(float x, float y)
        {
            var clear = new Color(0, 0, 0, 0);
            var skin = new Color(0.58f, 0.78f, 0.45f);
            var shell = new Color(0.45f, 0.33f, 0.2f);
            var shellLight = new Color(0.62f, 0.48f, 0.28f);
            var ink = new Color(0.12f, 0.1f, 0.06f);
            var c = clear;
            if (x * x + y * y <= 0.98f) c = new Color(0.86f, 0.95f, 0.88f);
            // 甲羅（頭の上の帽子のように）
            if (Ellipse(x, y, 0f, 0.42f, 0.74f, 0.42f) && y > 0.18f)
            {
                c = shell;
                // 六角っぽい模様
                float u = x * 3.2f;
                float v = (y - 0.42f) * 3.6f;
                float cell = Mathf.Abs(Mathf.Sin(u * 2.2f)) * Mathf.Abs(Mathf.Sin(v * 2.2f + u * 0.5f));
                if (cell > 0.35f) c = shellLight;
            }

            // 顔
            if (Ellipse(x, y, 0f, -0.1f, 0.6f, 0.5f) && y < 0.28f) c = skin;
            // 白いまゆげ
            if (Ellipse(x, y, -0.27f, 0.14f, 0.15f, 0.06f) || Ellipse(x, y, 0.27f, 0.14f, 0.15f, 0.06f)) c = new Color(0.98f, 0.98f, 0.95f);
            // 目（細めの、やさしい目）
            if (Ellipse(x, y, -0.25f, 0.0f, 0.075f, 0.085f) || Ellipse(x, y, 0.25f, 0.0f, 0.075f, 0.085f)) c = ink;
            if (Ellipse(x, y, -0.23f, 0.03f, 0.025f, 0.03f) || Ellipse(x, y, 0.27f, 0.03f, 0.025f, 0.03f)) c = Color.white;
            // 口（にっこり）
            if (Ellipse(x, y, 0f, -0.25f, 0.16f, 0.1f) && !Ellipse(x, y, 0f, -0.2f, 0.16f, 0.1f) && y < -0.22f) c = ink;
            // ほっぺ
            if (Ellipse(x, y, -0.42f, -0.18f, 0.09f, 0.055f) || Ellipse(x, y, 0.42f, -0.18f, 0.09f, 0.055f)) c = Color.Lerp(c, new Color(1f, 0.6f, 0.55f), 0.55f);
            // あごひげ
            if (Ellipse(x, y, 0f, -0.58f, 0.12f, 0.12f) && y < -0.5f) c = new Color(0.98f, 0.98f, 0.95f);
            if (x * x + y * y > 0.98f) c = clear;
            return c;
        }
    }
}
