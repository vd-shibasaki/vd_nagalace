using System;
using System.Collections.Generic;
using NagaRace.Presentation.App;
using UnityEngine;
using UnityEngine.UI;

namespace NagaRace.Presentation.Race
{
    /// <summary>リザルトの1行。</summary>
    public struct ResultRow
    {
        public int Rank;
        public string Name;
        public string Time;
        public Sprite Icon;
        public Color Color;
        public bool IsPlayer;
    }

    /// <summary>リザルトのボタン。</summary>
    public struct ResultButton
    {
        public string Label;
        public Color Color;
        public Action OnClick;
    }

    /// <summary>
    /// ゴール後のリザルト（art_reference のリザルト画面に寄せたもの）。
    /// 左: 月桂樹に囲まれた大きな着順と自キャラの名前・タイム / 右: 顔アイコンつきの着順表 / 下: 丸いボタン。
    /// 3D の自キャラ（ゴール後のカメラ）が左側に見えるよう、全体は覆わない。
    /// </summary>
    public sealed class RaceResultView
    {
        private static readonly Color Glass = new Color(0.04f, 0.1f, 0.13f, 0.62f);
        private static readonly Color Ink = new Color(0.32f, 0.16f, 0.04f);
        private static readonly Color PlayerRow = new Color(0.98f, 0.55f, 0.12f, 0.95f);

        private readonly GameObject _root;
        private readonly Font _font;
        private readonly Text _place;
        private readonly Text _player;
        private readonly Text _title;
        private readonly Text _course;
        private readonly RectTransform _list;
        private readonly RectTransform _buttons;
        private readonly RectTransform _laurel;
        /// <summary>語り手のひとことの吹き出し（UI 素材がなければ null）。</summary>
        private readonly Image _comment;
        private readonly Text _commentText;
        private float _age = -1f;

        public bool IsVisible => _root.activeSelf;

        /// <summary>今の着順の表示（テスト用）。</summary>
        public string PlaceLabel => _place.text;

        public RaceResultView(RectTransform parent, Font font)
        {
            _font = font;
            _root = UiFactory.Rect("RaceResult", parent, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero).gameObject;
            var root = (RectTransform)_root.transform;
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = Vector2.zero;
            root.offsetMax = Vector2.zero;

            // 画面の上下を少し暗くして文字を読みやすく
            var shade = UiFactory.Panel("Shade", root, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, new Color(0f, 0.05f, 0.08f, 0.25f));
            shade.sprite = null;
            shade.rectTransform.anchorMin = Vector2.zero;
            shade.rectTransform.anchorMax = Vector2.one;
            shade.rectTransform.offsetMin = Vector2.zero;
            shade.rectTransform.offsetMax = Vector2.zero;

            // タイトル
            var top = new Vector2(0.5f, 1f);
            _title = UiFactory.Label("Title", root, font, 72, TextAnchor.MiddleCenter, top, new Vector2(0.5f, 1f), new Vector2(-180f, -24f), new Vector2(600f, 100f), Color.white);
            Gradient(_title, new Color(1f, 1f, 1f), new Color(0.75f, 0.9f, 1f), new Color(0.1f, 0.3f, 0.55f));
            _title.text = "<b>リザルト</b>";
            var coursePill = UiFactory.Panel("CoursePill", root, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-40f, -40f), new Vector2(560f, 56f), Glass);
            _course = UiFactory.Label("Course", coursePill.transform, font, 26, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(540f, 56f), Color.white);

            // 左: 大きな着順と月桂樹
            var left = new Vector2(0f, 0.5f);
            _laurel = UiFactory.Rect("Laurel", root, left, new Vector2(0.5f, 0.5f), new Vector2(380f, 150f), new Vector2(420f, 300f));
            BuildLaurel(_laurel);
            _place = UiFactory.Label("Place", _laurel, font, 150, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 6f), new Vector2(420f, 220f), Color.white);
            Gradient(_place, new Color(1f, 0.97f, 0.6f), new Color(0.95f, 0.6f, 0.08f), Ink);
            _player = UiFactory.Label("Player", root, font, 34, TextAnchor.MiddleCenter, left, new Vector2(0.5f, 0.5f), new Vector2(380f, -40f), new Vector2(520f, 110f), Color.white);

            // 語り手のひとこと（白い吹き出し。素材がなければ名前の下に文字で）
            if (UiSprites.Bubble != null)
            {
                _comment = UiFactory.Panel("Comment", root, left, new Vector2(0.5f, 1f), new Vector2(380f, -110f), new Vector2(560f, 96f), Color.white);
                _comment.sprite = UiSprites.Bubble;
                _comment.pixelsPerUnitMultiplier = 1.4f;
                _comment.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0.1f, 0.2f, 0.3f);
                if (UiSprites.BubbleTail != null)
                {
                    var tail = UiFactory.Rect("Tail", _comment.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0f), new Vector2(-60f, -3f), new Vector2(30f, 30f)).gameObject.AddComponent<Image>();
                    tail.sprite = UiSprites.BubbleTail;
                    tail.raycastTarget = false;
                    tail.transform.localRotation = Quaternion.Euler(0f, 0f, 180f);
                }

                _commentText = UiFactory.Label("Text", _comment.transform, font, 26, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520f, 84f), new Color(0.12f, 0.3f, 0.55f));
                _commentText.horizontalOverflow = HorizontalWrapMode.Wrap;
                _comment.gameObject.SetActive(false);
            }

            // 右: 着順表
            var right = new Vector2(1f, 0.5f);
            var listPanel = UiFactory.Panel("List", root, right, new Vector2(1f, 0.5f), new Vector2(-40f, 30f), new Vector2(640f, 600f), Glass);
            _list = listPanel.rectTransform;

            // 下: ボタン
            _buttons = UiFactory.Rect("Buttons", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 36f), new Vector2(1400f, 96f));
            var layout = _buttons.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 28f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            _root.SetActive(false);
        }

        /// <param name="placeOverride">着順の代わりに出す言葉（競走中止など）。null なら着順。</param>
        /// <param name="comment">語り手のひとこと（名前の下に出す）。</param>
        public void Show(string course, int playerRank, string playerName, string playerTime, IReadOnlyList<ResultRow> rows, IReadOnlyList<ResultButton> buttons,
            string placeOverride = null, string comment = null)
        {
            _root.SetActive(true);
            _course.text = course;
            _place.text = placeOverride != null ? $"<size=84><b>{placeOverride}</b></size>" : $"<b>{playerRank}<size=80>{Suffix(playerRank)}</size></b>";
            bool bubble = _comment != null && comment != null;
            _player.text = $"<b>{playerName}</b>\n<size=30>{playerTime}</size>" + (comment != null && !bubble ? $"\n<size=26>{comment}</size>" : string.Empty);
            if (_comment != null)
            {
                _comment.gameObject.SetActive(bubble);
                if (bubble) _commentText.text = comment;
            }
            _laurel.gameObject.SetActive(true);
            foreach (Transform child in _laurel)
            {
                // 月桂樹の色: 1着は金、2着は銀、3着は銅、それ以下は緑
                if (child.name.StartsWith("Leaf", StringComparison.Ordinal))
                {
                    child.gameObject.SetActive(placeOverride == null);
                    child.GetComponent<Image>().color = LaurelColor(playerRank);
                }
            }

            BuildList(rows);
            BuildButtons(buttons);
            _age = 0f;
        }

        public void Hide()
        {
            _root.SetActive(false);
        }

        /// <summary>出てくるときの動き（着順が弾む）。RaceHud の Update から呼ぶ。</summary>
        public void Tick(float dt)
        {
            if (_age < 0f || !_root.activeSelf) return;
            _age += dt;
            float t = Mathf.Clamp01(_age / 0.3f);
            float overshoot = 1f + Mathf.Sin(t * Mathf.PI) * 0.15f;
            _laurel.localScale = Vector3.one * Mathf.Lerp(0.75f, 1f, 1f - (1f - t) * (1f - t)) * overshoot;
            _laurel.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.unscaledTime * 1.5f) * 2f);
            for (int i = 0; i < _list.childCount; i++)
            {
                // 行は上から順に滑り込む
                var row = (RectTransform)_list.GetChild(i);
                float rt = Mathf.Clamp01((_age - i * 0.04f) / 0.2f);
                row.anchoredPosition = new Vector2(20f + Mathf.Lerp(60f, 0f, 1f - (1f - rt) * (1f - rt)), row.anchoredPosition.y);
                var group = row.GetComponent<CanvasGroup>();
                if (group != null) group.alpha = Mathf.Lerp(0.35f, 1f, rt);
            }
        }

        private void BuildList(IReadOnlyList<ResultRow> rows)
        {
            foreach (Transform child in _list) UnityEngine.Object.Destroy(child.gameObject);
            const float rowHeight = 68f;
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                var row = UiFactory.Panel($"Row{i}", _list, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -24f - i * (rowHeight + 4f)), new Vector2(600f, rowHeight),
                    r.IsPlayer ? PlayerRow : new Color(1f, 1f, 1f, 0.12f));
                row.rectTransform.anchoredPosition = new Vector2(20f, row.rectTransform.anchoredPosition.y);
                row.gameObject.AddComponent<CanvasGroup>().alpha = 0.35f;
                var badge = UiFactory.Panel("Badge", row.transform, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(38f, 0f), new Vector2(48f, 48f), BadgeColor(r.Rank));
                badge.sprite = UiSprites.Circle;
                var medal = UiSprites.Medal(r.Rank);
                if (medal != null)
                {
                    // 金・銀・銅のメダル（4着以下は白銀の丸）
                    badge.sprite = medal;
                    badge.type = Image.Type.Simple;
                    badge.color = Color.white;
                    badge.rectTransform.sizeDelta = new Vector2(54f, 54f);
                }

                UiFactory.Label("Rank", badge.transform, _font, 28, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(48f, 48f), r.Rank <= 3 || medal != null ? Ink : Color.white).text = $"<b>{r.Rank}</b>";
                var icon = UiFactory.Rect("Icon", row.transform, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(108f, 2f), new Vector2(64f, 64f)).gameObject.AddComponent<Image>();
                icon.sprite = r.Icon != null ? r.Icon : UiSprites.Circle;
                icon.color = r.Icon != null ? Color.white : r.Color;
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                var name = UiFactory.Label("Name", row.transform, _font, 30, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(152f, 0f), new Vector2(260f, rowHeight), Color.white);
                name.text = $"<b>{r.Name}</b>";
                var time = UiFactory.Label("Time", row.transform, _font, 28, TextAnchor.MiddleRight, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(190f, rowHeight), Color.white);
                time.text = r.Time;
            }

            _list.sizeDelta = new Vector2(640f, rows.Count * (rowHeight + 4f) + 44f);
        }

        private void BuildButtons(IReadOnlyList<ResultButton> buttons)
        {
            foreach (Transform child in _buttons) UnityEngine.Object.Destroy(child.gameObject);
            if (buttons == null) return;
            foreach (var b in buttons)
            {
                var image = UiFactory.Panel(b.Label, _buttons, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(320f, 88f), b.Color);
                image.raycastTarget = true;
                // 塗り＋白い太縁と紺の縁取り（素材がなければ上下のグラデーション）
                if (!UiKit.StyleButton(image, true, 88f)) image.gameObject.AddComponent<UiGradient>().Set(Color.white, new Color(0.8f, 0.8f, 0.8f));
                image.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0.1f, 0.2f, 0.35f);
                image.gameObject.GetComponent<Shadow>().effectDistance = new Vector2(0f, -5f);
                image.gameObject.AddComponent<TapTag>().Kind = TapKind.Decide;
                var element = image.gameObject.AddComponent<LayoutElement>();
                element.preferredWidth = 320f;
                element.preferredHeight = 88f;
                var label = UiFactory.Label("Label", image.transform, _font, 34, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300f, 80f), Color.white);
                label.text = $"<b>{b.Label}</b>";
                var action = b.OnClick;
                image.gameObject.AddComponent<Button>().onClick.AddListener(() => action?.Invoke());
            }
        }

        /// <summary>月桂樹（葉を左右の弧に並べる）。</summary>
        private static void BuildLaurel(RectTransform parent)
        {
            if (UiSprites.Laurel != null)
            {
                // 1枚絵の月桂樹（名前を Leaf で始めて、着順の色で染める対象にする）
                var wreath = UiFactory.Rect("LeafWreath", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(380f, 380f)).gameObject.AddComponent<Image>();
                wreath.sprite = UiSprites.Laurel;
                wreath.raycastTarget = false;
                return;
            }

            const int leaves = 9;
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < leaves; i++)
                {
                    float a = Mathf.Lerp(-105f, 60f, i / (float)(leaves - 1)) * Mathf.Deg2Rad;
                    var position = new Vector2(Mathf.Cos(a) * 150f * side, Mathf.Sin(a) * 125f);
                    var leaf = UiFactory.Rect($"Leaf{side}{i}", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), position, new Vector2(42f, 58f)).gameObject.AddComponent<Image>();
                    leaf.sprite = UiSprites.Leaf;
                    leaf.raycastTarget = false;
                    // 葉先が弧に沿って上を向くように傾ける（右側は +a、左側は鏡写しで -a）
                    float z = a * Mathf.Rad2Deg * side;
                    leaf.transform.localRotation = Quaternion.Euler(0f, 0f, z);
                }
            }

        }

        private static void Gradient(Text text, Color top, Color bottom, Color outlineColor)
        {
            // 縁取り・影（Outline は Shadow の派生）を外して、グラデーションのあとに付け直す
            foreach (var effect in text.GetComponents<Shadow>()) UnityEngine.Object.DestroyImmediate(effect);
            text.gameObject.AddComponent<UiGradient>().Set(top, bottom);
            var outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = outlineColor;
            outline.effectDistance = new Vector2(3.5f, -3.5f);
            var outline2 = text.gameObject.AddComponent<Outline>();
            outline2.effectColor = outlineColor;
            outline2.effectDistance = new Vector2(-3f, 3f);
            var shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.35f);
            shadow.effectDistance = new Vector2(4f, -7f);
        }

        private static string Suffix(int rank)
        {
            if (rank % 100 >= 11 && rank % 100 <= 13) return "th";
            switch (rank % 10)
            {
                case 1: return "st";
                case 2: return "nd";
                case 3: return "rd";
                default: return "th";
            }
        }

        private static Color LaurelColor(int rank)
        {
            switch (rank)
            {
                case 1: return new Color(1f, 0.82f, 0.25f);
                case 2: return new Color(0.85f, 0.88f, 0.92f);
                case 3: return new Color(0.85f, 0.55f, 0.3f);
                default: return new Color(0.45f, 0.8f, 0.4f);
            }
        }

        private static Color BadgeColor(int rank)
        {
            switch (rank)
            {
                case 1: return new Color(1f, 0.82f, 0.25f);
                case 2: return new Color(0.85f, 0.88f, 0.92f);
                case 3: return new Color(0.88f, 0.6f, 0.35f);
                default: return new Color(0.15f, 0.22f, 0.28f, 0.9f);
            }
        }
    }
}
