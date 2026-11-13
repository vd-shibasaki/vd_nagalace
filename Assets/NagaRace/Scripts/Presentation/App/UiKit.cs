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
        // ---- 配色 ----
        public static readonly Color Background = new Color32(0xF4, 0xF8, 0xF2, 0xF8);
        public static readonly Color Card = new Color32(0xFF, 0xFF, 0xFF, 0xF4);
        public static readonly Color CardHighlight = new Color32(0xE2, 0xF4, 0xE5, 0xFA);
        /// <summary>メイン（緑）。決定ボタン。</summary>
        public static readonly Color Accent = new Color32(0x3F, 0xAE, 0x5A, 0xFF);
        public static readonly Color AccentDark = new Color32(0x2C, 0x86, 0x44, 0xFF);
        /// <summary>アクセント（オレンジ）。レースの日・おすすめなど、ここぞという所だけ。</summary>
        public static readonly Color Warning = new Color32(0xF0, 0x8A, 0x24, 0xFF);
        public static readonly Color Danger = new Color32(0xE2, 0x55, 0x3C, 0xFF);
        /// <summary>白ボタン（戻る・その他）。</summary>
        public static readonly Color Muted = new Color32(0xFF, 0xFF, 0xFF, 0xFF);
        public static readonly Color TextColor = new Color32(0x2E, 0x3D, 0x36, 0xFF);
        public static readonly Color SubText = new Color32(0x6D, 0x7D, 0x76, 0xFF);
        public static readonly Color Line = new Color32(0xD5, 0xE3, 0xD8, 0xFF);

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
            var image = Panel($"Button {label}", parent, decide ? fill : Muted);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            var colors = button.colors;
            colors.highlightedColor = new Color(0.96f, 0.96f, 0.96f, 1f);
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            colors.disabledColor = new Color(0.75f, 0.75f, 0.75f, 0.7f);
            button.colors = colors;
            if (onClick != null) button.onClick.AddListener(() => onClick());
            AddShadow(image.gameObject, decide ? 6f : 4f, decide ? 0.25f : 0.16f);
            bool art = StyleButton(image, decide, height);
            var outline = image.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(Accent.r, Accent.g, Accent.b, 0.55f);
            outline.effectDistance = new Vector2(2f, -2f);
            outline.enabled = !decide && !art;

            image.gameObject.AddComponent<TapTag>().Kind = decide ? TapKind.Decide : TapKind.Back;
            var layout = image.gameObject.AddComponent<LayoutElement>();
            layout.preferredWidth = width;
            layout.preferredHeight = height;
            layout.minHeight = height;
            var text = Text("Text", image.transform, $"<b>{label}</b>", fontSize, TextAnchor.MiddleCenter, decide ? Color.white : AccentDark);
            Stretch(text.rectTransform, 12, 4, 12, 6);
            if (art) AddTextShadow(text, decide);
            return button;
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
            var shadow = text.GetComponent<Shadow>() ?? text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = decide ? new Color(0.05f, 0.14f, 0.3f, 0.45f) : new Color(0f, 0f, 0f, 0f);
            shadow.effectDistance = new Vector2(0f, -2f);
        }

        /// <summary>
        /// ここ一番の大きな黄色いボタン（レーススタートなど。art_reference のレース前画面）。上から下へ明るい黄→オレンジ、濃い茶色の文字。
        /// </summary>
        public static Button StartButton(Transform parent, string label, Action onClick, float width = 440, float height = 100)
        {
            var image = Panel($"Button {label}", parent, Color.white);
            image.raycastTarget = true;
            image.gameObject.AddComponent<UiGradient>().Set(new Color(1f, 0.95f, 0.45f), new Color(1f, 0.7f, 0.14f));
            bool art = StyleButton(image, true, height);
            var outline = image.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.62f, 0.32f, 0.05f, 0.9f);
            outline.effectDistance = new Vector2(2.5f, -2.5f);
            outline.enabled = !art;
            AddShadow(image.gameObject, 7f, 0.3f);
            var button = image.gameObject.AddComponent<Button>();
            if (onClick != null) button.onClick.AddListener(() => onClick());
            image.gameObject.AddComponent<TapTag>().Kind = TapKind.Decide;
            var layout = image.gameObject.AddComponent<LayoutElement>();
            layout.preferredWidth = width;
            layout.preferredHeight = height;
            layout.minHeight = height;
            var text = Text("Text", image.transform, $"<b>{label}</b>", 42, TextAnchor.MiddleCenter, new Color(0.38f, 0.2f, 0.04f));
            Stretch(text.rectTransform, 8, 4, 8, 4);
            return button;
        }

        /// <summary>小さなタグ（角丸の色付き札。コースの特徴など）。</summary>
        public static Image Tag(Transform parent, string text, Color color, int fontSize = 22)
        {
            var image = Panel($"Tag {text}", parent, color);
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
        public static readonly Color GlassColor = new Color(0.05f, 0.12f, 0.18f, 0.72f);

        /// <summary>
        /// ガラス風の板（暗い紺の半透明に明るい細い縁）。3D の景色の上に、景色を隠しすぎずに情報を置くときに使う。
        /// 文字は白で置く。素材がなければ暗い半透明の角丸。
        /// </summary>
        public static Image GlassPanel(string name, Transform parent)
        {
            var image = Panel(name, parent, GlassColor);
            if (UiSprites.Glass != null)
            {
                image.sprite = UiSprites.Glass;
                image.color = Color.white;
                image.pixelsPerUnitMultiplier = 2.2f;
            }

            return image;
        }

        /// <summary>
        /// 小さな丸いピル（ガラス）にアイコン＋短い文字。ホームの上の帯など、控えめな情報表示に使う。
        /// 戻り値の Text を後から書き換える。icon が null ならアイコンなし。
        /// </summary>
        public static Text Pill(Transform parent, string text, Sprite icon, out Image iconImage, int fontSize = 24, float height = 52)
        {
            var image = Panel("Pill", parent, GlassColor);
            if (UiSprites.Pill != null)
            {
                image.sprite = UiSprites.Pill;
                image.color = Color.white;
                image.pixelsPerUnitMultiplier = 64f / height;
            }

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
        public static Image SectionLabel(Transform parent, string text, int fontSize = 24)
        {
            var row = HStack("Section", parent, 0, fontSize + 18);
            var tag = Tag(row, text, new Color(0.14f, 0.46f, 0.27f, 0.96f), fontSize);
            if (UiSprites.Tab != null)
            {
                tag.sprite = UiSprites.Tab;
                tag.pixelsPerUnitMultiplier = 1.4f;
            }

            AddShadow(tag.gameObject, 3f, 0.2f);
            return tag;
        }

        /// <summary>ボタンの見た目を決定 / 白に切り替える（状態で色が変わるボタン用）。</summary>
        public static void SetButtonColor(Button button, Color color)
        {
            bool decide = IsDecideColor(color);
            button.GetComponent<Image>().color = decide ? color : Muted;
            var text = button.GetComponentInChildren<Text>();
            if (text != null) text.color = decide ? Color.white : AccentDark;
            var frame = button.transform.Find("Frame");
            bool art = frame != null && UiSprites.ButtonFrame != null;
            if (art)
            {
                frame.GetComponent<Image>().sprite = decide ? UiSprites.ButtonFrame : UiSprites.ButtonFrameLight;
                if (text != null) AddTextShadow(text, decide);
            }

            var outline = button.GetComponent<Outline>();
            if (outline != null) outline.enabled = !decide && !art;
            var tag = button.GetComponent<TapTag>();
            if (tag != null) tag.Kind = decide ? TapKind.Decide : TapKind.Back;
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
            var image = Panel(name, parent, color ?? Card);
            if (UiSprites.Card != null)
            {
                image.sprite = UiSprites.Card;
                image.pixelsPerUnitMultiplier = 2.4f;
            }

            AddShadow(image.gameObject, 5f, 0.16f);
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

        /// <summary>決定ボタンの色か（緑・オレンジ・赤）。白・半透明は白ボタン扱い。</summary>
        private static bool IsDecideColor(Color c)
        {
            float max = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            float min = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
            return c.a > 0.9f && max - min > 0.25f;
        }
    }
}
