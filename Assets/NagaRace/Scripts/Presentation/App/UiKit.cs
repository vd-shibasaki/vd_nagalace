using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace NagaRace.Presentation.App
{
    /// <summary>タップエフェクトの種類（意思決定 / 戻る・その他 / アイコン）。</summary>
    public enum TapKind
    {
        Decide,
        Back,
        Icon,
    }

    /// <summary>ボタンに付けて、タップエフェクトの種類を伝える。</summary>
    public sealed class TapTag : MonoBehaviour
    {
        [SerializeField] private TapKind _kind;

        public TapKind Kind
        {
            get => _kind;
            set => _kind = value;
        }
    }

    /// <summary>
    /// UI 部品集。配色は「白 70% / 緑 25% / アクセント 5%」を基本にする（参考: ウマ娘のUI調査）。
    /// - ボタンは緑（決定）と白（戻る・その他）の2種類。押せるものにはすべて影を付けて立体感を出す
    /// - 角丸・丸ゴシックで「ゆるい・かわいい」世界観に合わせる
    /// 正式 UI（M9 以降）では Prefab へ置き換える前提で、画面ロジックからは見た目の作り方を隠す。
    /// </summary>
    public static class UiKit
    {
        // ---- 配色（2026-11 テーマ: 生成りの紙・森の緑・金。デザイン資料 04_UI_RACE/screen_samples.png に寄せる） ----
        public static readonly Color Background = new Color32(0xF6, 0xF3, 0xE8, 0xF8);
        /// <summary>カード（生成り）。</summary>
        public static readonly Color Card = new Color32(0xFF, 0xFD, 0xF7, 0xFA);
        public static readonly Color CardHighlight = new Color32(0xE9, 0xF5, 0xE6, 0xFC);
        /// <summary>カードの細い縁（あたたかい灰）。</summary>
        public static readonly Color CardBorder = new Color32(0xE4, 0xDA, 0xC2, 0xFF);
        /// <summary>メイン（緑）。決定ボタン。</summary>
        public static readonly Color Accent = new Color32(0x3C, 0xA8, 0x5F, 0xFF);
        public static readonly Color AccentDark = new Color32(0x1F, 0x6B, 0x44, 0xFF);
        /// <summary>森の緑（見出しのリボン・下のメニュー・ヘッダーのピル）。</summary>
        public static readonly Color Forest = new Color32(0x1D, 0x52, 0x3D, 0xFF);
        /// <summary>金（選択中・ここ一番の飾り）。</summary>
        public static readonly Color Gold = new Color32(0xF2, 0xB5, 0x3C, 0xFF);
        /// <summary>アクセント（オレンジ）。レースの日・おすすめなど、ここぞという所だけ。</summary>
        public static readonly Color Warning = new Color32(0xEE, 0x86, 0x22, 0xFF);
        public static readonly Color Danger = new Color32(0xE0, 0x52, 0x3A, 0xFF);
        /// <summary>白ボタン（戻る・その他）。生成りの地に緑の文字。</summary>
        public static readonly Color Muted = new Color32(0xFF, 0xFD, 0xF7, 0xFF);
        public static readonly Color TextColor = new Color32(0x24, 0x35, 0x2D, 0xFF);
        public static readonly Color SubText = new Color32(0x6B, 0x7C, 0x73, 0xFF);
        public static readonly Color Line = new Color32(0xE6, 0xDF, 0xCC, 0xFF);

        // リッチテキスト用の色
        public const string HexAccent = "#2c8644";
        public const string HexHighlight = "#e0761a";
        public const string HexGood = "#2f9e4f";
        public const string HexWarn = "#e07a1f";
        public const string HexBad = "#d9442b";
        public const string HexInfo = "#3f72c4";
        public const string HexMuted = "#8a9891";

        /// <summary>UI の文字に使うフォント（Bootstrap が設定する）。</summary>
        public static Font Font { get; set; }

        /// <summary>太字のフォント（全体が &lt;b&gt; の文字に使う。NagaText 参照）。Bootstrap が設定する。</summary>
        public static Font BoldFont { get; set; }

        /// <summary>種族ごとの見た目（顔アイコン）。AppBootstrap が設定する。null なら仮の葉っぱアイコン。</summary>
        public static NagaRace.Presentation.Characters.CharacterVisualCatalog Characters { get; set; }

        public static (Canvas canvas, RectTransform safeRoot) CreateCanvas(string name, int sortingOrder, Transform parent = null)
        {
            var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            if (parent != null) go.transform.SetParent(parent, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<AdaptiveCanvasScaler>();
            var safe = Rect("SafeArea", go.transform);
            Stretch(safe);
            safe.gameObject.AddComponent<Race.SafeAreaFitter>();
            EnsureEventSystem();
            return (canvas, safe);
        }

        /// <summary>uGUI ボタンを Input System で押せるようにする。</summary>
        public static void EnsureEventSystem()
        {
            if (EventSystem.current != null || UnityEngine.Object.FindFirstObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            UnityEngine.Object.DontDestroyOnLoad(go);
        }

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        public static void Stretch(RectTransform rect, float left = 0, float top = 0, float right = 0, float bottom = 0)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
        }

        /// <summary>角丸のパネル。</summary>
        public static Image Panel(string name, Transform parent, Color color, bool rounded = true)
        {
            var rect = Rect(name, parent);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            if (rounded)
            {
                image.sprite = UiSprites.Rounded;
                image.type = Image.Type.Sliced;
                image.pixelsPerUnitMultiplier = 2.2f;
            }

            return image;
        }

        /// <summary>柔らかい影（押せるもの・カードの立体感）。</summary>
        public static void AddShadow(GameObject go, float distance = 5f, float alpha = 0.18f)
        {
            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0.1f, 0.2f, 0.12f, alpha);
            shadow.effectDistance = new Vector2(0, -distance);
        }

        public static Text Text(string name, Transform parent, string text, int size, TextAnchor align = TextAnchor.MiddleLeft, Color? color = null)
        {
            var rect = Rect(name, parent);
            var t = rect.gameObject.AddComponent<NagaText>();
            t.font = Font;
            t.fontSize = size;
            t.alignment = align;
            t.color = color ?? TextColor;
            t.text = text;
            t.supportRichText = true;
            t.raycastTarget = false;
            t.lineSpacing = 1.05f;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        /// <summary>文字に合わせて高さが決まるラベル（縦並びの中で使う）。</summary>
        public static Text Label(Transform parent, string text, int size = 26, Color? color = null, TextAnchor align = TextAnchor.UpperLeft)
        {
            var t = Text("Label", parent, text, size, align, color);
            t.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return t;
        }

        /// <summary>
        /// ボタン。color が緑・オレンジ・赤なら「決定ボタン」（塗り＋白文字）、それ以外は「白ボタン」（白地＋緑文字＋緑の縁）。
        /// </summary>
        public static Button Button(Transform parent, string label, Action onClick, Color? color = null, float width = 280, float height = 72, int fontSize = 30)
        {
            var fill = color ?? Accent;
            bool decide = IsDecideColor(fill);
            var image = Panel($"Button {label}", parent, Color.white);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            var colors = button.colors;
            colors.highlightedColor = new Color(0.97f, 0.97f, 0.97f, 1f);
            colors.pressedColor = new Color(0.9f, 0.9f, 0.9f, 1f);
            colors.disabledColor = new Color(0.78f, 0.78f, 0.78f, 0.75f);
            button.colors = colors;
            if (onClick != null) button.onClick.AddListener(() => onClick());

            // 【2026-11 テーマ】なめらかな角丸 + 上が明るいグラデーション + 下の厚み（濃い色の影）+ ふんわりした落ち影
            image.sprite = UiSprites.Smooth;
            image.type = Image.Type.Sliced;
            // 【2026-11-27】角の丸みは控えめに（札・見出しの帯とそろえた、きりっとした形）
            image.pixelsPerUnitMultiplier = Mathf.Clamp(40f / (height * 0.2f), 0.8f, 5f);
            image.gameObject.AddComponent<UiGradient>();
            // 縁（Outline）は影より先に付ける（あとに付けると、影の形まで縁取ってしまう）
            image.gameObject.AddComponent<Outline>();
            image.gameObject.AddComponent<Shadow>();
            image.gameObject.AddComponent<Shadow>();
            image.gameObject.AddComponent<ButtonPress>();
            image.gameObject.AddComponent<TapTag>();

            var layout = image.gameObject.AddComponent<LayoutElement>();
            layout.preferredWidth = width;
            layout.preferredHeight = height;
            layout.minHeight = height;
            var text = Text("Text", image.transform, $"<b>{label}</b>", fontSize, TextAnchor.MiddleCenter, Color.white);
            Stretch(text.rectTransform, 12, 2, 12, 4);
            ApplyButtonSkin(button, fill);
            return button;
        }

        /// <summary>明るさを掛けた色（1 より大きいと明るく、小さいと暗く）。</summary>
        public static Color Shade(Color c, float k)
        {
            if (k >= 1f) return Color.Lerp(c, Color.white, k - 1f);
            return new Color(c.r * k, c.g * k, c.b * k, c.a);
        }

        /// <summary>
        /// ボタンの色を当てる（決定 = 色の塗りと白い文字 / それ以外 = 生成りの地と緑の文字）。
        /// 下の厚みと落ち影は Shadow 2つ、上下の明るさは UiGradient で付ける。
        /// </summary>
        private static void ApplyButtonSkin(Button button, Color fill)
        {
            bool decide = IsDecideColor(fill);
            var image = button.GetComponent<Image>();
            image.color = Color.white;
            // 【2026-11-27】緑の決定ボタンは、明るいミントから深い常盤の緑へ（藍と金の画面になじませる）
            if (decide && fill == Accent) fill = Tokiwa;
            var face = decide ? fill : Muted;
            var gradient = button.GetComponent<UiGradient>();
            if (gradient != null) gradient.Set(Shade(face, decide ? 1.22f : 1.0f), decide ? Shade(face, 0.86f) : new Color32(0xF3, 0xEE, 0xDF, 0xFF));
            // 細い金の縁（決定）/ 生成りの縁（白いボタン）
            var rim = button.GetComponent<Outline>();
            if (rim != null)
            {
                rim.effectColor = decide ? new Color(GoldLine.r, GoldLine.g, GoldLine.b, 0.95f) : new Color(GoldLine.r, GoldLine.g, GoldLine.b, 0.55f);
                rim.effectDistance = new Vector2(2f, -2f);
            }

            var shadows = button.GetComponents<Shadow>();
            // UiGradient のあとに付けた Shadow だけを使う（Outline は Shadow の子クラスなので除く）
            int n = 0;
            foreach (var s in shadows)
            {
                if (s is Outline) continue;
                if (n == 0)
                {
                    s.effectColor = decide ? Shade(fill, 0.62f) : new Color32(0xD6, 0xCB, 0xAE, 0xFF);
                    s.effectDistance = new Vector2(0f, decide ? -6f : -5f);
                    s.useGraphicAlpha = true;
                }
                else
                {
                    s.effectColor = new Color(0.08f, 0.16f, 0.1f, decide ? 0.18f : 0.1f);
                    s.effectDistance = new Vector2(0f, -12f);
                }

                n++;
            }

            var text = button.GetComponentInChildren<Text>();
            if (text != null)
            {
                text.color = decide ? Color.white : AccentDark;
                AddTextShadow(text, decide);
            }

            var tag = button.GetComponent<TapTag>();
            if (tag != null) tag.Kind = decide ? TapKind.Decide : TapKind.Back;
        }

        /// <summary>
        /// ボタンの見た目を UI 素材にする（塗り = この Image で染める・下 / 白い太縁と紺の縁取り = 子の Frame・上）。
        /// 素材がなければ何もしないで false。参考: race_ui_design.png のリザルトのボタン。
        /// </summary>
        public static bool StyleButton(Image image, bool decide, float height)
        {
            var fill = UiSprites.ButtonFill;
            var frame = decide ? UiSprites.ButtonFrame : UiSprites.ButtonFrameLight;
            if (fill == null || frame == null) return false;
            float ppu = ButtonPixelsPerUnit(height);
            image.sprite = fill;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = ppu;
            var rect = Rect("Frame", image.transform);
            Stretch(rect);
            var f = rect.gameObject.AddComponent<Image>();
            f.sprite = frame;
            f.type = Image.Type.Sliced;
            f.pixelsPerUnitMultiplier = ppu;
            f.raycastTarget = false;
            return true;
        }

        /// <summary>ボタンの高さに合わせた角の丸み（高さのおよそ 36%）。</summary>
        private static float ButtonPixelsPerUnit(float height)
        {
            return Mathf.Clamp(111f / Mathf.Max(1f, height), 1.05f, 3f);
        }

        /// <summary>塗りの上の文字に、紺の薄い影を付けて読みやすくする（白文字のときだけ）。</summary>
        private static void AddTextShadow(Text text, bool decide)
        {
            // Unity のオブジェクトは ?? で null 判定できないので明示的に比べる
            var shadow = text.GetComponent<Shadow>();
            if (shadow == null) shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = decide ? new Color(0.03f, 0.2f, 0.1f, 0.35f) : new Color(0f, 0f, 0f, 0f);
            shadow.effectDistance = new Vector2(0f, -2f);
            shadow.enabled = decide;
        }

        /// <summary>
        /// ここ一番の大きな黄色いボタン（レーススタートなど。art_reference のレース前画面）。上から下へ明るい黄→オレンジ、濃い茶色の文字。
        /// </summary>
        public static Button StartButton(Transform parent, string label, Action onClick, float width = 440, float height = 100)
        {
            var image = Panel($"Button {label}", parent, Color.white);
            image.raycastTarget = true;
            // 【2026-11 テーマ】金のグラデーション + 下の濃い琥珀の厚み + 落ち影 + 上半分のつや
            image.sprite = UiSprites.Smooth;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = Mathf.Clamp(40f / (height * 0.3f), 0.8f, 4f);
            image.gameObject.AddComponent<UiGradient>().Set(new Color(1f, 0.9f, 0.42f), new Color(1f, 0.66f, 0.12f));
            var lip = image.gameObject.AddComponent<Shadow>();
            lip.effectColor = new Color(0.78f, 0.45f, 0.04f, 1f);
            lip.effectDistance = new Vector2(0f, -7f);
            var drop = image.gameObject.AddComponent<Shadow>();
            drop.effectColor = new Color(0.25f, 0.14f, 0.02f, 0.22f);
            drop.effectDistance = new Vector2(0f, -14f);
            var shine = Panel("Shine", image.transform, new Color(1f, 1f, 1f, 0.28f));
            shine.sprite = UiSprites.Smooth;
            shine.pixelsPerUnitMultiplier = image.pixelsPerUnitMultiplier * 1.15f;
            shine.rectTransform.anchorMin = new Vector2(0f, 0.52f);
            shine.rectTransform.anchorMax = new Vector2(1f, 1f);
            shine.rectTransform.offsetMin = new Vector2(10f, 0f);
            shine.rectTransform.offsetMax = new Vector2(-10f, -6f);
            var button = image.gameObject.AddComponent<Button>();
            if (onClick != null) button.onClick.AddListener(() => onClick());
            image.gameObject.AddComponent<TapTag>().Kind = TapKind.Decide;
            image.gameObject.AddComponent<ButtonPress>();
            var layout = image.gameObject.AddComponent<LayoutElement>();
            layout.preferredWidth = width;
            layout.preferredHeight = height;
            layout.minHeight = height;
            var text = Text("Text", image.transform, $"<b>{label}</b>", 42, TextAnchor.MiddleCenter, new Color(0.36f, 0.19f, 0.03f));
            Stretch(text.rectTransform, 8, 4, 8, 4);
            var glow = text.gameObject.AddComponent<Shadow>();
            glow.effectColor = new Color(1f, 0.96f, 0.75f, 0.7f);
            glow.effectDistance = new Vector2(0f, -2f);
            return button;
        }

        /// <summary>小さなタグ（角丸の色付き札。コースの特徴など）。</summary>
        public static Image Tag(Transform parent, string text, Color color, int fontSize = 22)
        {
            var image = Panel($"Tag {text}", parent, color);
            // 【2026-11 テーマ】両端の丸いカプセル + 上が少し明るいグラデーション
            image.sprite = UiSprites.Capsule;
            image.pixelsPerUnitMultiplier = 126f / Mathf.Max(24f, fontSize + 16f);
            image.gameObject.AddComponent<UiGradient>().Set(Color.white, new Color(0.9f, 0.9f, 0.9f, 1f));
            var fitter = image.gameObject.AddComponent<HorizontalLayoutGroup>();
            fitter.padding = new RectOffset(16, 16, 4, 4);
            fitter.childControlWidth = true;
            fitter.childControlHeight = true;
            image.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            var t = Text("Text", image.transform, $"<b>{text}</b>", fontSize, TextAnchor.MiddleCenter, Color.white);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            // 横並びの中で間延びしないよう、文字の幅だけを取る
            var element = image.gameObject.AddComponent<LayoutElement>();
            element.flexibleWidth = 0;
            element.preferredWidth = t.preferredWidth + 32;
            return image;
        }

        /// <summary>HUD 風のガラス板の色（素材がないときの暗い半透明）。</summary>
        public static readonly Color GlassColor = new Color(0.05f, 0.16f, 0.12f, 0.7f);

        /// <summary>
        /// ガラス風の板（暗い紺の半透明に明るい細い縁）。3D の景色の上に、景色を隠しすぎずに情報を置くときに使う。
        /// 文字は白で置く。素材がなければ暗い半透明の角丸。
        /// </summary>
        public static Image GlassPanel(string name, Transform parent)
        {
            // 【2026-11 テーマ】森の緑のすりガラス + 明るい細い縁（紺の素材は使わない）
            var image = Panel(name, parent, GlassColor);
            image.sprite = UiSprites.Smooth;
            image.pixelsPerUnitMultiplier = 1.8f;
            image.gameObject.AddComponent<UiGradient>().Set(new Color(1.25f, 1.25f, 1.25f, 1f), new Color(0.85f, 0.85f, 0.85f, 1f));
            var rim = image.gameObject.AddComponent<Outline>();
            rim.effectColor = new Color(1f, 1f, 0.9f, 0.16f);
            rim.effectDistance = new Vector2(1.5f, -1.5f);
            return image;
        }

        /// <summary>
        /// 小さな丸いピル（ガラス）にアイコン＋短い文字。ホームの上の帯など、控えめな情報表示に使う。
        /// 戻り値の Text を後から書き換える。icon が null ならアイコンなし。
        /// </summary>
        public static Text Pill(Transform parent, string text, Sprite icon, out Image iconImage, int fontSize = 24, float height = 52)
        {
            // 【2026-11 テーマ】森の緑のすりガラスのカプセル
            var image = Panel("Pill", parent, GlassColor);
            image.sprite = UiSprites.Capsule;
            image.pixelsPerUnitMultiplier = 126f / height;
            var rim = image.gameObject.AddComponent<Outline>();
            rim.effectColor = new Color(1f, 1f, 0.9f, 0.16f);
            rim.effectDistance = new Vector2(1.5f, -1.5f);

            var layout = image.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(icon != null ? 8 : 20, 20, 4, 4);
            layout.spacing = 8;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            iconImage = null;
            if (icon != null)
            {
                iconImage = Rect("Icon", image.transform).gameObject.AddComponent<Image>();
                iconImage.sprite = icon;
                iconImage.preserveAspect = true;
                iconImage.raycastTarget = false;
                var ie = iconImage.gameObject.AddComponent<LayoutElement>();
                ie.preferredWidth = height - 8;
                ie.preferredHeight = height - 8;
            }

            var t = Text("Text", image.transform, text, fontSize, TextAnchor.MiddleLeft, Color.white);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            // 親が並べるときは親に任せ、単独で置くときだけ文字の幅に合わせる
            if (parent.GetComponent<LayoutGroup>() == null) image.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            var element = image.gameObject.AddComponent<LayoutElement>();
            element.preferredHeight = height;
            element.minHeight = height;
            element.flexibleWidth = 0;
            return t;
        }

        /// <summary>札の文字の前に小さなアイコンを入れる（天気・格・危険度など）。icon が null なら何もしない。戻り値はアイコンの Image。</summary>
        public static Image TagIcon(Image tag, Sprite icon, float size = 34f)
        {
            if (icon == null) return null;
            var rect = Rect("Icon", tag.transform);
            rect.SetAsFirstSibling();
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = icon;
            image.preserveAspect = true;
            image.raycastTarget = false;
            var element = rect.gameObject.AddComponent<LayoutElement>();
            element.preferredWidth = size;
            element.preferredHeight = size;
            var layout = tag.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = 6f;
            layout.padding = new RectOffset(8, layout.padding.right, layout.padding.top, layout.padding.bottom);
            layout.childAlignment = TextAnchor.MiddleCenter;
            var tagElement = tag.GetComponent<LayoutElement>();
            if (tagElement != null) tagElement.preferredWidth += size + 6f - 8f;
            return image;
        }

        /// <summary>
        /// 見出しの札（濃い緑の角丸に白い文字）。3D の景色の上に置いても読めるように、文字だけの見出しの代わりに使う。
        /// </summary>
        public static Image SectionLabel(Transform parent, string text, int fontSize = 24, Sprite icon = null)
        {
            // 【2026-11-26 和風】筆の帯の素材があれば、森の緑の筆の帯に白い筆文字
            if (UiSprites.BrushBand != null)
            {
                var title = BrushHeading(parent, text, icon, Forest, fontSize + 4, fontSize + 22);
                return title.transform.parent.GetComponent<Image>();
            }

            var row = HStack("Section", parent, 0, fontSize + 18);
            // 【2026-11 テーマ】森の緑のリボン + 左に金の点（デザイン資料の見出し札）
            var tag = Tag(row, text, Forest, fontSize);
            var dot = Rect("Dot", tag.transform).gameObject.AddComponent<Image>();
            dot.sprite = UiSprites.Circle;
            dot.color = Gold;
            dot.raycastTarget = false;
            dot.transform.SetAsFirstSibling();
            var dotLayout = dot.gameObject.AddComponent<LayoutElement>();
            dotLayout.preferredWidth = fontSize * 0.45f;
            dotLayout.preferredHeight = fontSize * 0.45f;
            var layout = tag.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = 10f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childForceExpandHeight = false;
            tag.GetComponent<LayoutElement>().preferredWidth += fontSize * 0.45f + 10f;
            AddShadow(tag.gameObject, 3f, 0.2f);
            return tag;
        }

        /// <summary>ボタンの見た目を決定 / 白に切り替える（状態で色が変わるボタン用）。</summary>
        public static void SetButtonColor(Button button, Color color)
        {
            ApplyButtonSkin(button, color);
        }

        public static void SetButtonLabel(Button button, string label)
        {
            button.GetComponentInChildren<Text>().text = $"<b>{label}</b>";
        }

        public static RectTransform VStack(string name, Transform parent, float spacing = 12, int padding = 0, bool expandWidth = true)
        {
            var rect = Rect(name, parent);
            var layout = rect.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = spacing;
            layout.padding = new RectOffset(padding, padding, padding, padding);
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = expandWidth;
            layout.childForceExpandHeight = false;
            layout.childAlignment = TextAnchor.UpperLeft;
            return rect;
        }

        public static RectTransform HStack(string name, Transform parent, float spacing = 12, float height = 72)
        {
            var rect = Rect(name, parent);
            var layout = rect.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = spacing;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = true;
            layout.childAlignment = TextAnchor.MiddleLeft;
            var element = rect.gameObject.AddComponent<LayoutElement>();
            element.preferredHeight = height;
            element.minHeight = height;
            // 縦並びの中で余った高さを受け取らない（タブやボタン列が引き伸ばされないように）
            element.flexibleHeight = 0;
            return rect;
        }

        /// <summary>縦スクロールのリスト。戻り値の content に子を追加する。</summary>
        public static RectTransform ScrollList(string name, Transform parent, float spacing = 12)
        {
            var viewport = Panel(name, parent, new Color(0, 0, 0, 0.001f), rounded: false);
            viewport.raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.scrollSensitivity = 40f;
            var content = VStack("Content", viewport.transform, spacing);
            content.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(6, 6, 4, 12);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            content.offsetMin = Vector2.zero;
            content.offsetMax = Vector2.zero;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = (RectTransform)viewport.transform;
            scroll.content = content;
            return content;
        }

        /// <summary>カード（白い角丸＋影の縦並び）。</summary>
        public static RectTransform CardBox(string name, Transform parent, Color? color = null, int padding = 22, float spacing = 6)
        {
            // 【2026-11 テーマ】生成りの紙のカード: 大きめの角丸 + あたたかい細い縁 + 下のうすい厚み + ふんわりした落ち影
            var image = Panel(name, parent, color ?? Card);
            image.sprite = UiSprites.Smooth;
            image.pixelsPerUnitMultiplier = 1.6f;
            // 【2026-11-26 和風】和紙のカードの素材があれば使う（色を指定されたカードは、その色で和紙を染める）
            // 【2026-11-27】すけるカード（金の二重線）があれば優先する（後ろの 3D がうっすら見える）
            var paper = UiSprites.CardGlass != null ? UiSprites.CardGlass : UiSprites.CardWafu;
            bool wafu = paper != null;
            if (wafu)
            {
                image.sprite = paper;
                image.pixelsPerUnitMultiplier = 1.3f;
                if (color == null || color.Value == Card) image.color = Color.white;
            }

            var border = image.gameObject.AddComponent<Outline>();
            border.effectColor = new Color(CardBorder.r, CardBorder.g, CardBorder.b, 0.75f);
            border.effectDistance = new Vector2(1.5f, -1.5f);
            border.enabled = !wafu;
            var lip = image.gameObject.AddComponent<Shadow>();
            lip.effectColor = new Color(0.55f, 0.48f, 0.32f, 0.16f);
            lip.effectDistance = new Vector2(0f, -4f);
            AddShadow(image.gameObject, 12f, 0.07f);
            var layout = image.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = spacing;
            layout.padding = new RectOffset(padding, padding, padding, padding);
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            image.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return image.rectTransform;
        }

        /// <summary>キャラの顔アイコン（見た目のカタログがあれば種族の全身アイコン、なければ系統色の葉っぱ）。</summary>
        public static Image LeafIcon(Transform parent, string speciesId, float size, string characterId = null)
        {
            var rect = Rect("LeafIcon", parent);
            rect.sizeDelta = new Vector2(size, size);
            var image = rect.gameObject.AddComponent<Image>();
            ApplyCharacterIcon(image, speciesId, characterId);
            image.preserveAspect = true;
            image.raycastTarget = false;
            var element = rect.gameObject.AddComponent<LayoutElement>();
            element.preferredWidth = size;
            element.preferredHeight = size;
            element.minWidth = size;
            return image;
        }

        /// <summary>
        /// キャラの顔（地の色の丸＋表情テクスチャの1マス）。調子・疲れなど数値で出さないものを表情で見せる（02 §8.1, Q-22）。
        /// 戻り値の RawImage に SetFace で表情を入れる。
        /// </summary>
        public static RawImage FacePortrait(Transform parent, float size)
        {
            // 横並びの中で高さを引き伸ばされても丸のままにするため、入れ物と丸を分ける
            var holder = Rect("FacePortrait", parent);
            var element = holder.gameObject.AddComponent<LayoutElement>();
            element.preferredWidth = size;
            element.minWidth = size;
            element.preferredHeight = size;
            var back = Rect("Back", holder);
            back.anchorMin = back.anchorMax = new Vector2(0.5f, 0.5f);
            back.sizeDelta = new Vector2(size, size);
            var circle = back.gameObject.AddComponent<Image>();
            circle.sprite = UiSprites.Circle;
            circle.raycastTarget = false;
            var faceRect = Rect("Face", back);
            faceRect.anchorMin = faceRect.anchorMax = new Vector2(0.5f, 0.5f);
            faceRect.sizeDelta = new Vector2(size * 1.08f, size * 1.08f);
            faceRect.anchoredPosition = new Vector2(0f, size * 0.04f);
            var face = faceRect.gameObject.AddComponent<RawImage>();
            face.raycastTarget = false;
            return face;
        }

        /// <summary>顔の表情を入れる（cell は表情テクスチャのマス番号。FaceExpression の値）。見た目がなければ非表示。</summary>
        public static void SetFace(RawImage face, string speciesId, string characterId, int cell)
        {
            var look = speciesId != null && Characters != null ? Characters.Find(speciesId, characterId) : null;
            var back = face.transform.parent.GetComponent<Image>();
            bool visible = look != null && look.Face != null && look.SpeciesId == speciesId;
            face.enabled = visible;
            back.enabled = visible;
            if (!visible) return;
            back.color = look.Skin;
            face.texture = look.Face;
            face.uvRect = new Rect((cell % 4) / 4f, (3 - cell / 4) / 4f, 0.25f, 0.25f);
        }

        /// <summary>アイコンの絵をキャラに合わせる（speciesId が null なら系統なしの葉っぱ）。</summary>
        public static void ApplyCharacterIcon(Image image, string speciesId, string characterId = null)
        {
            var look = speciesId != null && Characters != null ? Characters.Find(speciesId, characterId) : null;
            if (look != null && look.Icon != null && look.SpeciesId == speciesId)
            {
                image.sprite = look.Icon;
                image.color = Color.white;
            }
            else
            {
                image.sprite = UiSprites.LeafFace;
                image.color = SpeciesColor(speciesId);
            }
        }

        /// <summary>系統ごとの色（キャラごとに UI の色を変える）。</summary>
        public static Color SpeciesColor(string speciesId)
        {
            switch (speciesId)
            {
                case "maple": return new Color32(0xE5, 0x53, 0x3D, 0xFF);
                case "ginkgo": return new Color32(0xE9, 0xB5, 0x2F, 0xFF);
                case "lotus": return new Color32(0x4C, 0xAF, 0x6A, 0xFF);
                case "sakura": return new Color32(0xEC, 0x8F, 0xB0, 0xFF);
                case "acorn": return new Color32(0x9A, 0x6B, 0x3F, 0xFF);
                case "bad_leaf": return new Color32(0x7A, 0x5A, 0xA6, 0xFF);
                default: return Accent;
            }
        }

        /// <summary>系統色を薄めた背景色。</summary>
        public static Color SpeciesTint(string speciesId, float amount = 0.18f)
        {
            var c = SpeciesColor(speciesId);
            return new Color(Mathf.Lerp(1f, c.r, amount), Mathf.Lerp(1f, c.g, amount), Mathf.Lerp(1f, c.b, amount), 0.97f);
        }

        public static void Clear(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                UnityEngine.Object.Destroy(parent.GetChild(i).gameObject);
            }
        }

        /// <summary>ランクの色（S 赤 / A 橙 / B 青 / C 緑 / D 灰 / E 薄い灰）。</summary>
        public static Color RankColor(string rank)
        {
            switch (rank)
            {
                case "S": return new Color32(0xE2, 0x45, 0x3A, 0xFF);
                case "A": return new Color32(0xEE, 0x86, 0x22, 0xFF);
                case "B": return new Color32(0x3B, 0x86, 0xD6, 0xFF);
                case "C": return new Color32(0x3C, 0xA8, 0x5F, 0xFF);
                case "D": return new Color32(0x8A, 0x99, 0x90, 0xFF);
                default: return new Color32(0xB4, 0xBE, 0xB8, 0xFF);
            }
        }

        /// <summary>【2026-11 テーマ】ランクの丸い色バッジ（白い太字の S〜E）。</summary>
        public static Image RankChip(Transform parent, string rank, float size = 40f)
        {
            var image = Panel($"Rank {rank}", parent, RankColor(rank));
            image.sprite = UiSprites.Capsule;
            image.pixelsPerUnitMultiplier = 126f / size;
            image.gameObject.AddComponent<UiGradient>().Set(new Color(1.2f, 1.2f, 1.2f, 1f), new Color(0.92f, 0.92f, 0.92f, 1f));
            var lip = image.gameObject.AddComponent<Shadow>();
            lip.effectColor = Shade(RankColor(rank), 0.6f);
            lip.effectDistance = new Vector2(0f, -3f);
            var element = image.gameObject.AddComponent<LayoutElement>();
            element.preferredWidth = size;
            element.preferredHeight = size;
            element.minWidth = size;
            element.flexibleWidth = 0;
            var t = Text("Text", image.transform, $"<b>{rank}</b>", Mathf.RoundToInt(size * 0.62f), TextAnchor.MiddleCenter, Color.white);
            Stretch(t.rectTransform, 0, 0, 0, 2);
            return image;
        }

        /// <summary>
        /// 【2026-11 テーマ】能力の1行（名前・ランクのバッジ・値のバー・数値）。主能力の数値とランクは表示してよい（CLAUDE.md §12）。
        /// </summary>
        public static RectTransform StatRow(Transform parent, string label, int value, NagaRace.Domain.Balance.BalanceConfig balance, float height = 44f, string parameterKey = null)
        {
            var row = HStack($"Stat {label}", parent, 12, height);
            row.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
            row.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
            // 【2026-11-26】能力のアイコン（parameterKey は "stats.flowSpeed" など）
            IconImage(row, UiSprites.ParameterIcon(parameterKey), height - 2);
            var name = Text("Label", row, label, 26, TextAnchor.MiddleLeft, TextColor);
            name.gameObject.AddComponent<LayoutElement>().preferredWidth = 120;
            string rank = Rank(value, balance);
            RankChip(row, rank, height - 4);
            var track = Panel("Track", row, new Color32(0xEC, 0xE6, 0xD6, 0xFF));
            track.sprite = UiSprites.Capsule;
            track.pixelsPerUnitMultiplier = 126f / 16f;
            var trackLayout = track.gameObject.AddComponent<LayoutElement>();
            trackLayout.flexibleWidth = 1;
            trackLayout.preferredHeight = 16;
            var fill = Panel("Fill", track.transform, RankColor(rank));
            fill.sprite = UiSprites.Capsule;
            fill.pixelsPerUnitMultiplier = 126f / 16f;
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(value / 100f), 1f);
            fill.rectTransform.offsetMin = Vector2.zero;
            fill.rectTransform.offsetMax = Vector2.zero;
            fill.gameObject.AddComponent<UiGradient>().Set(new Color(1.25f, 1.25f, 1.25f, 1f), Color.white);
            var number = Text("Value", row, $"<b>{value}</b>", 24, TextAnchor.MiddleRight, SubText);
            number.gameObject.AddComponent<LayoutElement>().preferredWidth = 56;
            return row;
        }

        /// <summary>能力値の S〜E 表示（02 §4）。</summary>
        public static string Rank(int value, NagaRace.Domain.Balance.BalanceConfig balance)
        {
            var t = balance.Stats.RankThresholds;
            if (value >= t["S"]) return "S";
            if (value >= t["A"]) return "A";
            if (value >= t["B"]) return "B";
            if (value >= t["C"]) return "C";
            if (value >= t["D"]) return "D";
            return "E";
        }

        public static string Plus(double expected)
        {
            if (expected >= 2.5) return "+++";
            if (expected >= 1.2) return "++";
            if (expected > 0.2) return "+";
            return "±";
        }

        // ============================================================
        // 和風（2026-11-26）: 和紙の地・筆の見出し・朱の判子・アイコン付きの札
        // 特定の作品の意匠は写さず、一般的な和の意匠で作る。見出しだけ筆文字、本文は丸ゴシック。
        // ============================================================

        /// <summary>藍（見出しの帯・川の色）。</summary>
        public static readonly Color Ai = new Color32(0x27, 0x45, 0x73, 0xFF);
        /// <summary>朱（判子・ここ一番）。</summary>
        public static readonly Color Shu = new Color32(0xC9, 0x3F, 0x2E, 0xFF);
        /// <summary>墨（筆文字の見出し）。</summary>
        public static readonly Color Sumi = new Color32(0x2E, 0x2B, 0x27, 0xFF);
        /// <summary>和紙の地のカードの文字の下の薄い線。</summary>
        public static readonly Color WafuLine = new Color32(0xE2, 0xD3, 0xB0, 0xFF);

        /// <summary>見出しの筆文字（素材がなければ null。そのときは丸ゴシックで描く）。</summary>
        public static Font BrushFont => UiSprites.Art != null ? UiSprites.Art.BrushFont : null;

        /// <summary>筆文字の文字（見出し用。&lt;b&gt; は付けない）。</summary>
        public static Text BrushText(string name, Transform parent, string text, int size, TextAnchor align = TextAnchor.MiddleLeft, Color? color = null)
        {
            var t = Text(name, parent, text, size, align, color ?? Sumi);
            if (BrushFont != null)
            {
                t.font = BrushFont;
                t.fontStyle = FontStyle.Normal;
            }

            return t;
        }

        /// <summary>
        /// 和風のカード（和紙色の地に内側の細い二重線）。中身は縦に並ぶ。素材がなければ CardBox と同じ見た目。
        /// </summary>
        public static RectTransform WafuCard(string name, Transform parent, int padding = 22, float spacing = 8)
        {
            // CardBox が和紙の素材を使う（素材がなければ今までのカード）
            return CardBox(name, parent, null, padding, spacing);
        }

        /// <summary>
        /// 和風のカードを決まった場所に置く（縦並びにしない板）。中身は呼び出し側で置く。
        /// </summary>
        public static Image WafuPanel(string name, Transform parent)
        {
            var image = Panel(name, parent, Card);
            AddShadow(image.gameObject, 8f, 0.12f);
            var sprite = UiSprites.CardGlass != null ? UiSprites.CardGlass : UiSprites.CardWafu;
            if (sprite != null)
            {
                image.sprite = sprite;
                image.color = Color.white;
                image.pixelsPerUnitMultiplier = 1.3f;
            }

            return image;
        }

        /// <summary>
        /// 筆の帯の見出し（藍や森の緑の筆の跡に、白い筆文字。左にアイコン）。縦並びの中に置くと文字の幅だけの帯になる。
        /// 戻り値は文字（後から書き換えられる）。
        /// </summary>
        public static Text BrushHeading(Transform parent, string title, Sprite icon = null, Color? color = null, int fontSize = 32, float height = 58f)
        {
            // 【2026-11-27】麻の葉の素材があれば、カードの見出しの札（TitleStrip）にそろえる
            // 森の緑の見出しは藍にそろえる（朱は「今日やること」などの目立たせたい見出しなので残す）
            if (UiSprites.Asanoha != null) return TitleStrip(parent, title, null, color == null || color.Value == Forest ? Ai : color, fontSize, height, icon);

            var row = HStack("Heading", parent, 0, height);
            row.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
            var band = Panel("Band", row, color ?? Ai);
            var sprite = UiSprites.BrushBand;
            if (sprite != null)
            {
                band.sprite = sprite;
                band.pixelsPerUnitMultiplier = 96f / height * 1.6f;
            }
            else
            {
                band.sprite = UiSprites.Capsule;
                band.pixelsPerUnitMultiplier = 126f / height;
            }

            var layout = band.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(icon != null ? 22 : 34, 46, 2, 4);
            layout.spacing = 10;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            var element = band.gameObject.AddComponent<LayoutElement>();
            element.preferredHeight = height;
            element.minHeight = height;
            if (icon != null) IconImage(band.transform, icon, height - 14);
            var text = BrushText("Title", band.transform, title, fontSize, TextAnchor.MiddleLeft, Color.white);
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            var shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.3f);
            shadow.effectDistance = new Vector2(1f, -2f);
            return text;
        }

        /// <summary>
        /// 筆の帯を決まった場所に敷く（3D の上の見出しなど）。戻り値は帯の Image（中に文字やアイコンを置く）。
        /// </summary>
        public static Image BrushBandPanel(string name, Transform parent, Color color, float height)
        {
            var band = Panel(name, parent, color);
            var sprite = UiSprites.BrushBand;
            if (sprite != null)
            {
                band.sprite = sprite;
                band.pixelsPerUnitMultiplier = 96f / height * 1.6f;
            }

            return band;
        }

        /// <summary>アイコンの画像（縦横の大きさ固定）。sprite が null なら何も置かない。</summary>
        public static Image IconImage(Transform parent, Sprite sprite, float size)
        {
            if (sprite == null) return null;
            var image = Rect("Icon", parent).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            var element = image.gameObject.AddComponent<LayoutElement>();
            element.preferredWidth = size;
            element.preferredHeight = size;
            element.minWidth = size;
            element.minHeight = size;
            element.flexibleWidth = 0;
            return image;
        }

        /// <summary>
        /// アイコン＋文字の1行（文字の幅だけ取る）。アイコンがなければ文字だけ。戻り値は文字。
        /// </summary>
        public static Text IconText(Transform parent, Sprite icon, string text, int fontSize = 26, float iconSize = 0f, Color? color = null)
        {
            if (iconSize <= 0f) iconSize = fontSize * 1.45f;
            var row = Rect("IconText", parent);
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 8;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            var element = row.gameObject.AddComponent<LayoutElement>();
            element.minHeight = iconSize;
            element.preferredHeight = iconSize;
            element.flexibleWidth = 0;
            IconImage(row, icon, iconSize);
            var t = Text("Text", row, text, fontSize, TextAnchor.MiddleLeft, color);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            return t;
        }

        /// <summary>
        /// アイコン＋文（横いっぱいに広がり、長い文は折り返す）。縦並びの中で使う。戻り値は文字。
        /// </summary>
        public static Text IconLine(Transform parent, Sprite icon, string text, int fontSize = 26, float iconSize = 0f, Color? color = null)
        {
            if (iconSize <= 0f) iconSize = fontSize * 1.45f;
            var row = Rect("IconLine", parent);
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 10;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            row.gameObject.AddComponent<LayoutElement>().minHeight = iconSize;
            var image = IconImage(row, icon, iconSize);
            if (image == null && icon == null)
            {
                // アイコンがない行も、文の頭をそろえる
                var space = Rect("Space", row).gameObject.AddComponent<LayoutElement>();
                space.preferredWidth = iconSize;
            }

            var t = Text("Text", row, text, fontSize, TextAnchor.MiddleLeft, color);
            t.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            return t;
        }

        /// <summary>
        /// 生成りのカプセルにアイコン＋文字（ヘッダーの下の状態表示など。3D の上に置いても読める不透明の札）。戻り値は文字。
        /// </summary>
        public static Text InfoChip(Transform parent, Sprite icon, string text, int fontSize = 24, float height = 50f, Color? fill = null)
        {
            var image = Panel("Chip", parent, fill ?? new Color32(0xFF, 0xFC, 0xF2, 0xFF));
            image.sprite = UiSprites.Capsule;
            image.pixelsPerUnitMultiplier = 126f / height;
            var border = image.gameObject.AddComponent<Outline>();
            border.effectColor = new Color(WafuLine.r, WafuLine.g, WafuLine.b, 1f);
            border.effectDistance = new Vector2(1.5f, -1.5f);
            AddShadow(image.gameObject, 3f, 0.12f);
            var layout = image.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(icon != null ? 6 : 18, 20, 3, 3);
            layout.spacing = 8;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            var element = image.gameObject.AddComponent<LayoutElement>();
            element.preferredHeight = height;
            element.minHeight = height;
            element.flexibleWidth = 0;
            IconImage(image.transform, icon, height - 8);
            var t = Text("Text", image.transform, text, fontSize, TextAnchor.MiddleLeft, TextColor);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            return t;
        }

        /// <summary>朱の判子（四角に白い筆文字1〜2字。「推」= おすすめ など）。</summary>
        public static Image Hanko(Transform parent, string text, float size = 64f)
        {
            var image = Panel("Hanko", parent, Shu);
            var sprite = UiSprites.Hanko;
            if (sprite != null)
            {
                image.sprite = sprite;
                image.color = Color.white;
                image.type = Image.Type.Simple;
            }

            image.rectTransform.sizeDelta = new Vector2(size, size);
            image.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -6f);
            var element = image.gameObject.AddComponent<LayoutElement>();
            element.preferredWidth = size;
            element.preferredHeight = size;
            element.minWidth = size;
            element.flexibleWidth = 0;
            var t = BrushText("Text", image.transform, text, Mathf.RoundToInt(size * (text.Length > 1 ? 0.36f : 0.58f)), TextAnchor.MiddleCenter, new Color32(0xFF, 0xF4, 0xEA, 0xFF));
            t.lineSpacing = 0.85f;
            Stretch(t.rectTransform, 4, 4, 4, 6);
            return image;
        }

        /// <summary>小さな筆の札（朱・藍の筆の跡に白い筆文字。「おすすめ」「危険」など、カードの角に置く）。</summary>
        public static Image BrushTag(Transform parent, string text, Color color, int fontSize = 22, Sprite icon = null)
        {
            float height = fontSize + 16f;
            var band = BrushBandPanel($"BrushTag {text}", parent, color, height);
            if (UiSprites.BrushBand != null) band.pixelsPerUnitMultiplier = 96f / height * 2.2f;
            var layout = band.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(icon != null ? 10 : 18, 22, 1, 3);
            layout.spacing = 4;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            band.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            IconImage(band.transform, icon, height - 6);
            var t = BrushText("Text", band.transform, text, fontSize, TextAnchor.MiddleCenter, Color.white);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            return band;
        }

        /// <summary>
        /// 和紙の地に青海波を薄く重ねた背景を parent いっぱいに敷く（素材がなければ何もしないで false）。
        /// </summary>
        public static bool WafuBackdrop(Transform parent, Color? patternColor = null)
        {
            var washi = UiSprites.Washi;
            if (washi == null) return false;
            var paper = Panel("Washi", parent, Color.white, rounded: false);
            paper.sprite = washi;
            paper.type = Image.Type.Tiled;
            paper.pixelsPerUnitMultiplier = 1f;
            Stretch(paper.rectTransform);
            var wave = UiSprites.Seigaiha;
            if (wave != null)
            {
                // 下ほど濃くなる青海波（川の気配）。上は文字の邪魔をしないように薄く
                var pattern = Panel("Seigaiha", parent, patternColor ?? new Color(0.25f, 0.45f, 0.5f, 0.09f), rounded: false);
                pattern.sprite = wave;
                pattern.type = Image.Type.Tiled;
                pattern.pixelsPerUnitMultiplier = 0.85f;
                pattern.rectTransform.anchorMin = Vector2.zero;
                pattern.rectTransform.anchorMax = new Vector2(1f, 0.55f);
                pattern.rectTransform.offsetMin = Vector2.zero;
                pattern.rectTransform.offsetMax = Vector2.zero;
                pattern.gameObject.AddComponent<UiGradient>().Set(new Color(1f, 1f, 1f, 0f), Color.white);
            }

            return true;
        }

        // ============================================================
        // すける和風（2026-11-27）: 後ろの 3D を透かす地・すけるカード（金の二重線）・麻の葉の帯・見出しの札
        // 参考は「ゲームの情報画面らしい整理（帯の見出し・金の縁・斜めの色帯）」と「和柄の帯・朱と金の札」。
        // 特定の作品の意匠は写さず、一般的な和の意匠（麻の葉・金の縁・朱の菱）で作る。
        // ============================================================

        /// <summary>常盤の緑（緑の決定ボタン。2026-11-27）。</summary>
        public static readonly Color Tokiwa = new Color32(0x1E, 0x7A, 0x4C, 0xFF);

        /// <summary>深い藍（画面の見出し・下のメニュー・演出の帯）。</summary>
        public static readonly Color AiDeep = new Color32(0x1B, 0x2F, 0x52, 0xFF);
        /// <summary>金の縁の色。</summary>
        public static readonly Color GoldLine = new Color32(0xD9, 0xAE, 0x5C, 0xFF);

        /// <summary>
        /// host の形の中に和柄（麻の葉など）を薄く重ねる（host の形で切り抜く。並びには入らない）。
        /// host の子の一番下に置くので、文字やアイコンより奥に描かれる。素材がなければ何もしない。
        /// </summary>
        public static Image AddPattern(Image host, Sprite pattern, Color color, float scale = 1f)
        {
            if (pattern == null || host == null) return null;
            if (host.GetComponent<Mask>() == null) host.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            var image = Panel("Pattern", host.transform, color, rounded: false);
            image.sprite = pattern;
            image.type = Image.Type.Tiled;
            image.pixelsPerUnitMultiplier = 1f / Mathf.Max(0.1f, scale);
            Stretch(image.rectTransform);
            image.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            image.transform.SetAsFirstSibling();
            return image;
        }

        /// <summary>
        /// 画面の地（白い背景の代わり）: 後ろの 3D（ホームの池）を透かす、うすい和紙のベールと、右下の藍の斜めの帯（麻の葉と金の線）。
        /// 和紙の素材がなければ false（呼び出し側が今までの背景を敷く）。
        /// </summary>
        public static bool SeeThroughBackdrop(Transform parent)
        {
            var washi = UiSprites.Washi;
            if (washi == null) return false;
            // 藍のうすい影: 後ろの 3D を少し沈めて、明るいカードとの差をつける
            var tint = Panel("Tint", parent, new Color(AiDeep.r, AiDeep.g, AiDeep.b, 0.26f), rounded: false);
            Stretch(tint.rectTransform);
            // うすい和紙: 3D は見えるが、文字の後ろはやわらかく落ち着かせる（下ほど少し濃く）
            var veil = Panel("Veil", parent, new Color(1f, 0.985f, 0.95f, 0.3f), rounded: false);
            veil.sprite = washi;
            veil.type = Image.Type.Tiled;
            veil.pixelsPerUnitMultiplier = 1f;
            Stretch(veil.rectTransform);
            veil.gameObject.AddComponent<UiGradient>().Set(new Color(1f, 1f, 1f, 0.8f), new Color(1f, 1f, 1f, 1.3f));

            // 右下の藍の斜めの帯（「/」の向き）。左の縁に金と朱の細い線
            var band = Rect("Diagonal", parent);
            band.anchorMin = band.anchorMax = new Vector2(1f, 0f);
            band.pivot = new Vector2(0f, 0.5f);
            band.sizeDelta = new Vector2(1400f, 3000f);
            band.anchoredPosition = new Vector2(-900f, 0f);
            band.localRotation = Quaternion.Euler(0f, 0f, -28f);
            var fill = band.gameObject.AddComponent<Image>();
            fill.color = new Color(AiDeep.r, AiDeep.g, AiDeep.b, 0.62f);
            fill.raycastTarget = false;
            var pattern = Panel("Asanoha", band, new Color(1f, 1f, 1f, 0.13f), rounded: false);
            if (UiSprites.Asanoha != null)
            {
                pattern.sprite = UiSprites.Asanoha;
                pattern.type = Image.Type.Tiled;
                pattern.pixelsPerUnitMultiplier = 0.8f;
            }
            else
            {
                pattern.enabled = false;
            }

            Stretch(pattern.rectTransform);
            EdgeLine(band, GoldLine, 0f, 7f);
            EdgeLine(band, new Color(Shu.r, Shu.g, Shu.b, 0.85f), 18f, 3f);
            return true;
        }

        /// <summary>帯の左の縁の細い線（x は縁からの距離）。</summary>
        private static void EdgeLine(RectTransform band, Color color, float x, float width)
        {
            var line = Panel("Edge", band, color, rounded: false);
            line.rectTransform.anchorMin = new Vector2(0f, 0f);
            line.rectTransform.anchorMax = new Vector2(0f, 1f);
            line.rectTransform.pivot = new Vector2(0f, 0.5f);
            line.rectTransform.sizeDelta = new Vector2(width, 0f);
            line.rectTransform.anchoredPosition = new Vector2(x, 0f);
        }

        /// <summary>
        /// カードの見出しの札（藍の帯に麻の葉・左に朱の菱・下に金の線、白い筆文字）。縦並びの中で横いっぱいに広がる。
        /// right に文字を渡すと右端に小さく添える（「印は出走前の予想」など）。戻り値は見出しの文字。
        /// </summary>
        public static Text TitleStrip(Transform parent, string title, string right = null, Color? color = null, int fontSize = 28, float height = 50f, Sprite icon = null)
        {
            var strip = Panel("TitleStrip", parent, color ?? Ai);
            strip.sprite = UiSprites.Smooth;
            strip.type = Image.Type.Sliced;
            strip.pixelsPerUnitMultiplier = 5f;
            strip.gameObject.AddComponent<UiGradient>().Set(new Color(1.25f, 1.25f, 1.25f, 1f), new Color(0.88f, 0.88f, 0.88f, 1f));
            var element = strip.gameObject.AddComponent<LayoutElement>();
            element.preferredHeight = height;
            element.minHeight = height;
            AddPattern(strip, UiSprites.Asanoha, new Color(1f, 1f, 1f, 0.12f), 0.55f);

            // 下の金の線
            var gold = Panel("Gold", strip.transform, GoldLine, rounded: false);
            gold.rectTransform.anchorMin = new Vector2(0f, 0f);
            gold.rectTransform.anchorMax = new Vector2(1f, 0f);
            gold.rectTransform.pivot = new Vector2(0.5f, 0f);
            gold.rectTransform.sizeDelta = new Vector2(0f, 3f);
            gold.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;

            var layout = strip.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(18, 18, 2, 5);
            layout.spacing = 10;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            // 左の朱の菱（金の縁）
            var diamondHolder = Rect("Diamond", strip.transform);
            var diamondElement = diamondHolder.gameObject.AddComponent<LayoutElement>();
            diamondElement.preferredWidth = diamondElement.minWidth = height * 0.42f;
            diamondElement.preferredHeight = diamondElement.minHeight = height * 0.42f;
            var diamondRim = Panel("Rim", diamondHolder, GoldLine, rounded: false);
            diamondRim.rectTransform.anchorMin = diamondRim.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            diamondRim.rectTransform.sizeDelta = Vector2.one * height * 0.36f;
            diamondRim.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            var diamond = Panel("Fill", diamondRim.transform, Shu, rounded: false);
            Stretch(diamond.rectTransform, 3f, 3f, 3f, 3f);

            IconImage(strip.transform, icon, height - 12);
            var text = BrushText("Title", strip.transform, title, fontSize, TextAnchor.MiddleLeft, Color.white);
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            var shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0.05f, 0.4f);
            shadow.effectDistance = new Vector2(1f, -2f);
            if (!string.IsNullOrEmpty(right))
            {
                var note = Text("Note", strip.transform, right, Mathf.RoundToInt(fontSize * 0.72f), TextAnchor.MiddleRight, new Color(0.9f, 0.93f, 1f, 0.92f));
                note.horizontalOverflow = HorizontalWrapMode.Overflow;
            }

            return text;
        }

        /// <summary>決定ボタンの色か（緑・オレンジ・赤）。白・半透明は白ボタン扱い。</summary>
        private static bool IsDecideColor(Color c)
        {
            float max = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            float min = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
            return c.a > 0.9f && max - min > 0.25f;
        }
    }
}
