using UnityEngine;
using UnityEngine.UI;

namespace NagaRace.Presentation.Race
{
    /// <summary>仮 HUD 用の uGUI 部品をコードで組み立てる小さなヘルパー。正式 UI（M8）では Prefab に置き換える。</summary>
    internal static class UiFactory
    {
        public static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        public static Image Panel(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size, Color color)
        {
            var rect = Rect(name, parent, anchor, pivot, position, size);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            // 角丸（ホーム側の UI と同じ見た目にそろえる）
            image.sprite = NagaRace.Presentation.App.UiSprites.Rounded;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = size.y < 30f ? 6f : 2.4f;
            if (IsGlass(color))
            {
                // 【2026-11-27】HUD のガラス板は深い藍に（ホーム側の見出しの札とそろえる）。麻の葉をうすく、縁に細い金の線
                var ai = NagaRace.Presentation.App.UiKit.AiDeep;
                image.color = new Color(ai.r, ai.g, ai.b, Mathf.Clamp(color.a + 0.06f, 0f, 0.9f));
                var glassRim = AddGlassRim(image);
                // 縁は金に染める（Outline は半透明の板の裏に板の形の写しを描くので、板全体が茶色くにごる）
                if (glassRim != null) glassRim.color = new Color(1f, 0.84f, 0.5f, 1f);
                AddWafuTrim(image);
            }

            return image;
        }

        /// <summary>
        /// 板に麻の葉（うすく）を足す。麻の葉は角の丸みの内側だけに敷く（板の外にはみ出す子は切らない）。
        /// </summary>
        public static void AddWafuTrim(Image panel)
        {
            var pattern = NagaRace.Presentation.App.UiSprites.Asanoha;
            if (pattern == null) return;
            var holder = Rect("Asanoha", panel.transform, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            holder.anchorMin = Vector2.zero;
            holder.anchorMax = Vector2.one;
            float inset = Mathf.Min(8f, panel.rectTransform.rect.height * 0.2f);
            holder.offsetMin = new Vector2(inset, inset);
            holder.offsetMax = new Vector2(-inset, -inset);
            holder.SetAsFirstSibling();
            holder.gameObject.AddComponent<RectMask2D>();
            var layout = holder.gameObject.AddComponent<LayoutElement>();
            layout.ignoreLayout = true;
            var image = Rect("Pattern", holder, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero).gameObject.AddComponent<Image>();
            image.rectTransform.anchorMin = Vector2.zero;
            image.rectTransform.anchorMax = Vector2.one;
            image.rectTransform.offsetMin = Vector2.zero;
            image.rectTransform.offsetMax = Vector2.zero;
            image.sprite = pattern;
            image.type = Image.Type.Tiled;
            image.pixelsPerUnitMultiplier = 2f;
            image.color = new Color(1f, 1f, 1f, 0.07f);
            image.raycastTarget = false;
        }

        /// <summary>暗い半透明の板（HUD のガラス板）か。</summary>
        private static bool IsGlass(Color c)
        {
            // 画面全体のかげり（a 0.25 など）は含めない
            return c.a > 0.3f && c.a < 0.95f && Mathf.Max(c.r, Mathf.Max(c.g, c.b)) < 0.3f;
        }

        /// <summary>
        /// ガラス板の光（細い明るい縁と上のつや）を重ねる。板の色は今までどおり Image.color で変えられる
        /// （光は別の子なので、色を変えても縁が暗くならない）。UI 素材がなければ何もしない。
        /// </summary>
        public static Image AddGlassRim(Image panel)
        {
            var sprite = NagaRace.Presentation.App.UiSprites.GlassRim;
            if (sprite == null) return null;
            var rect = Rect("GlassRim", panel.transform, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.SetAsFirstSibling();
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = panel.pixelsPerUnitMultiplier;
            image.raycastTarget = false;
            return image;
        }

        public static Text Label(string name, Transform parent, Font font, int fontSize, TextAnchor alignment, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size, Color color)
        {
            var rect = Rect(name, parent, anchor, pivot, position, size);
            var text = rect.gameObject.AddComponent<NagaRace.Presentation.App.NagaText>();
            text.font = font;
            text.fontSize = fontSize;
            text.alignment = alignment;
            text.color = color;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.supportRichText = true;
            // 3D の上に出す明るい文字だけ縁取りする（白いパネル上の濃い文字には付けない）
            if (color.r + color.g + color.b > 2.0f)
            {
                // 細い縁＋下への影。Outline を太くすると、斜めにずらした4枚の重なりで線がつぶれてにじむ
                var outline = rect.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(0.02f, 0.1f, 0.12f, 0.55f);
                outline.effectDistance = new Vector2(1f, -1f);
                var shadow = rect.gameObject.AddComponent<Shadow>();
                shadow.effectColor = new Color(0.02f, 0.1f, 0.12f, 0.6f);
                shadow.effectDistance = new Vector2(0f, -2.5f);
            }

            return text;
        }

        /// <summary>2点を結ぶ細い線（Image を回転させて表現）。</summary>
        public static Image Line(string name, Transform parent, Vector2 from, Vector2 to, float thickness, Color color)
        {
            var delta = to - from;
            var rect = Rect(name, parent, Vector2.zero, new Vector2(0f, 0.5f), from, new Vector2(delta.magnitude, thickness));
            rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }
    }
}
