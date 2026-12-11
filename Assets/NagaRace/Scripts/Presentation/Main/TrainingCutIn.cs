using System;
using System.Collections.Generic;
using NagaRace.Presentation.App;
using UnityEngine;
using UnityEngine.UI;

namespace NagaRace.Presentation.Main
{
    /// <summary>
    /// 育成の演出（2026-11-27）。ならしをしたら、画面いっぱいでキャラがそのならしをする様子を見せ、
    /// 終わったら反応のひとことと成果のカードを出して完了にする（育成シミュレーションの「調教の様子 → 結果」の流れ）。
    /// 上下に藍の帯（麻の葉）、左上に朱の筆の帯でならしの名前、まわりに集中線。タップで先へ進む（演出を飛ばせる）。
    /// 見た目だけの演出で、育成の結果（TrainingResolver）は演出の前に決まっている。
    /// </summary>
    public sealed class TrainingCutIn : MonoBehaviour
    {
        /// <summary>キャラがならしを張り切ってする秒数。</summary>
        public const float ActionSeconds = 3.2f;
        private const float IntroSeconds = 0.45f;
        private const float TopHeight = 118f;
        private const float BottomHeight = 132f;

        /// <summary>成果のカードの1行（アイコン・文）。</summary>
        public struct Line
        {
            public Sprite Icon;
            public string Text;
            public Color? IconColor;
        }

        private RectTransform _root;
        private RectTransform _top;
        private RectTransform _bottom;
        private RectTransform _title;
        private Vector2 _titleBase;
        private RectTransform _lines;
        private readonly List<Image> _speedLines = new List<Image>();
        private Image _flash;
        private RectTransform _reaction;
        private RectTransform _card;
        private CanvasGroup _cardGroup;
        private readonly List<CanvasGroup> _cardLines = new List<CanvasGroup>();
        private Text _hint;
        private TrainingPerformer _performer;
        private Action _onClose;
        private float _time;
        private float _resultAt = -1f;
        private bool _closed;

        /// <summary>カメラがキャラを映す枠（演出の間は画面の中央。成果が出たら左へ寄せる）。</summary>
        public RectTransform Window { get; private set; }

        /// <summary>反応と成果のカードが出たか。</summary>
        public bool ShowingResult => _resultAt >= 0f;

        /// <summary>
        /// 演出を組み立てる。parent は画面いっぱいの入れ物。performer には呼び出し側で PlayAction(反応, ActionSeconds) を流す。
        /// </summary>
        /// <param name="reading">ならしの名前のふりがな（null なら「ならし」と出す）。</param>
        public static TrainingCutIn Create(RectTransform parent, string trainingName, string reading, string characterName, string reactionLine, bool good,
            IList<Line> lines, Action onClose)
        {
            var root = UiKit.Rect("TrainingCutIn", parent);
            UiKit.Stretch(root);
            var cutIn = root.gameObject.AddComponent<TrainingCutIn>();
            cutIn._root = root;
            cutIn._onClose = onClose;
            cutIn.Build(trainingName, reading, characterName, reactionLine, good, lines);
            cutIn.Apply();
            return cutIn;
        }

        /// <summary>演技をするキャラ（反応に入ったら成果を出す）。</summary>
        public void Bind(TrainingPerformer performer)
        {
            _performer = performer;
        }

        private void Build(string trainingName, string reading, string characterName, string reactionLine, bool good, IList<Line> lines)
        {
            // 画面のどこをタップしても先へ進む
            var catcher = _root.gameObject.AddComponent<Image>();
            catcher.color = new Color(0f, 0f, 0f, 0f);
            catcher.raycastTarget = true;
            _root.gameObject.AddComponent<Button>().onClick.AddListener(Advance);

            Window = UiKit.Rect("Window", _root);
            Window.anchorMin = new Vector2(0.2f, 0.12f);
            Window.anchorMax = new Vector2(0.8f, 0.9f);
            Window.offsetMin = Window.offsetMax = Vector2.zero;

            // 集中線（画面の外側から中央へ向かう白い細い線。中央のキャラにはかからない）
            _lines = UiKit.Rect("SpeedLines", _root);
            _lines.anchorMin = _lines.anchorMax = new Vector2(0.5f, 0.52f);
            var random = new System.Random(trainingName.GetHashCode());
            for (int i = 0; i < 36; i++)
            {
                var line = UiKit.Panel("Line", _lines, new Color(1f, 1f, 1f, 0.3f), rounded: false);
                var rect = line.rectTransform;
                rect.pivot = new Vector2(0.5f, 0f);
                rect.anchoredPosition = Vector2.zero;
                rect.sizeDelta = new Vector2(2f + (float)random.NextDouble() * 6f, 900f);
                rect.localRotation = Quaternion.Euler(0f, 0f, i * 10f + (float)random.NextDouble() * 6f);
                // 根元を中央から離す（子の位置を線の向きに押し出す）
                var inner = 430f + (float)random.NextDouble() * 160f;
                rect.anchoredPosition = (Vector2)(rect.localRotation * Vector3.up) * inner;
                _speedLines.Add(line);
            }

            // 上下の藍の帯（麻の葉・金の線）
            _top = Bar("Top", new Vector2(0f, 1f), TopHeight);
            var who = UiKit.Text("Who", _top, $"<b>{characterName}</b>　の ならし", 32, TextAnchor.MiddleLeft, new Color(1f, 0.95f, 0.82f));
            UiKit.Stretch(who.rectTransform, 64, 0, 40, 8);
            _bottom = Bar("Bottom", new Vector2(0f, 0f), BottomHeight);
            _hint = UiKit.Text("Hint", _bottom, "タップで先へ", 30, TextAnchor.MiddleRight, new Color(1f, 1f, 1f, 0.9f));
            UiKit.Stretch(_hint.rectTransform, 40, 8, 70, 0);

            // 左上: 朱の筆の帯にならしの名前（筆文字）。上に小さく金のふりがな（なければ「ならし」）
            _title = UiKit.Rect("Title", _root);
            _title.anchorMin = _title.anchorMax = new Vector2(0f, 1f);
            _title.pivot = new Vector2(0f, 1f);
            _title.sizeDelta = new Vector2(760f, 150f);
            _titleBase = new Vector2(40f, -TopHeight - 24f);
            var band = UiKit.BrushBandPanel("Band", _title, UiKit.Shu, 112f);
            band.rectTransform.anchorMin = new Vector2(0f, 0f);
            band.rectTransform.anchorMax = new Vector2(1f, 0f);
            band.rectTransform.pivot = new Vector2(0f, 0f);
            band.rectTransform.sizeDelta = new Vector2(0f, 112f);
            var name = UiKit.BrushText("Name", band.transform, trainingName, 72, TextAnchor.MiddleLeft, Color.white);
            UiKit.Stretch(name.rectTransform, 48, 0, 30, 8);
            name.horizontalOverflow = HorizontalWrapMode.Overflow;
            var nameShadow = name.gameObject.AddComponent<Outline>();
            nameShadow.effectColor = new Color(0.35f, 0.05f, 0.02f, 0.6f);
            nameShadow.effectDistance = new Vector2(2f, -2f);
            var kicker = UiKit.BrushText("Kicker", _title, reading ?? "ならし", 32, TextAnchor.UpperLeft, UiKit.GoldLine);
            kicker.rectTransform.anchorMin = new Vector2(0f, 1f);
            kicker.rectTransform.anchorMax = new Vector2(1f, 1f);
            kicker.rectTransform.pivot = new Vector2(0f, 1f);
            kicker.rectTransform.sizeDelta = new Vector2(0f, 40f);
            kicker.rectTransform.anchoredPosition = new Vector2(52f, 0f);
            kicker.gameObject.AddComponent<Outline>().effectColor = new Color(0.1f, 0.12f, 0.2f, 0.85f);

            // 反応のひとこと（キャラの足元。よい結果は朱、ほかは藍の筆の帯）
            _reaction = UiKit.Rect("Reaction", _root);
            _reaction.anchorMin = _reaction.anchorMax = new Vector2(0.34f, 0f);
            _reaction.pivot = new Vector2(0.5f, 0f);
            _reaction.anchoredPosition = new Vector2(0f, BottomHeight + 26f);
            _reaction.sizeDelta = new Vector2(820f, 104f);
            var plate = UiKit.BrushBandPanel("Plate", _reaction, good ? UiKit.Shu : UiKit.Ai, 104f);
            UiKit.Stretch(plate.rectTransform);
            var reaction = UiKit.BrushText("Text", plate.transform, reactionLine, 54, TextAnchor.MiddleCenter, Color.white);
            UiKit.Stretch(reaction.rectTransform, 30, 0, 30, 8);
            reaction.horizontalOverflow = HorizontalWrapMode.Overflow;
            reaction.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.35f);

            // 成果のカード（右）
            _card = UiKit.CardBox("Result", _root, null, 24, 10);
            _card.anchorMin = _card.anchorMax = new Vector2(1f, 0.5f);
            _card.pivot = new Vector2(1f, 0.5f);
            _card.sizeDelta = new Vector2(700f, 0f);
            _card.anchoredPosition = new Vector2(-70f, 10f);
            _cardGroup = _card.gameObject.AddComponent<CanvasGroup>();
            UiKit.TitleStrip(_card, "成果", null, null, 32, 56, UiSprites.Icon("growth"));
            foreach (var line in lines)
            {
                var text = UiKit.IconLine(_card, line.Icon, line.Text, 30, 48);
                if (line.IconColor.HasValue)
                {
                    var icon = text.transform.parent.Find("Icon");
                    if (icon != null) icon.GetComponent<Image>().color = line.IconColor.Value;
                }

                var group = text.transform.parent.gameObject.AddComponent<CanvasGroup>();
                _cardLines.Add(group);
            }

            // 結果が出た瞬間の白い光
            _flash = UiKit.Panel("Flash", _root, new Color(1f, 1f, 1f, 0f), rounded: false);
            UiKit.Stretch(_flash.rectTransform, -200, -200, -200, -200);
        }

        /// <summary>上か下の帯（anchor.y = 1 で上、0 で下）。戻り値は文字を置く中身（帯の子）。</summary>
        private RectTransform Bar(string name, Vector2 anchor, float height)
        {
            var bar = UiKit.Panel(name, _root, new Color(UiKit.AiDeep.r, UiKit.AiDeep.g, UiKit.AiDeep.b, 0.94f), rounded: false);
            var rect = bar.rectTransform;
            rect.anchorMin = new Vector2(0f, anchor.y);
            rect.anchorMax = new Vector2(1f, anchor.y);
            rect.pivot = new Vector2(0.5f, anchor.y);
            rect.sizeDelta = new Vector2(0f, height);
            rect.anchoredPosition = Vector2.zero;
            UiKit.AddPattern(bar, UiSprites.Asanoha, new Color(1f, 1f, 1f, 0.1f), 0.6f);
            // 画面の内側の縁に金の線
            var gold = UiKit.Panel("Gold", rect, UiKit.GoldLine, rounded: false);
            gold.rectTransform.anchorMin = new Vector2(0f, 1f - anchor.y);
            gold.rectTransform.anchorMax = new Vector2(1f, 1f - anchor.y);
            gold.rectTransform.pivot = new Vector2(0.5f, 1f - anchor.y);
            gold.rectTransform.sizeDelta = new Vector2(0f, 4f);
            var inner = UiKit.Rect("Inner", rect);
            UiKit.Stretch(inner);
            return inner;
        }

        /// <summary>タップ: 演技中なら結果へ飛ばす。結果が出たばかりなら出しきる。出しきっていれば閉じる。</summary>
        public void Advance()
        {
            if (_closed) return;
            if (_resultAt < 0f)
            {
                _time = Mathf.Max(_time, IntroSeconds);
                if (_performer != null) _performer.SkipToReaction();
                BeginResult();
                return;
            }

            if (_time - _resultAt < ResultRevealSeconds)
            {
                _resultAt = _time - ResultRevealSeconds;
                Apply();
                return;
            }

            Close();
        }

        /// <summary>演出を最後（成果が出そろった状態）まで進める（テスト・スクリーンショット用）。</summary>
        public void Finish()
        {
            if (_resultAt < 0f) Advance();
            _resultAt = _time - ResultRevealSeconds;
            Apply();
        }

        public void Close()
        {
            if (_closed) return;
            _closed = true;
            var onClose = _onClose;
            Destroy(gameObject);
            onClose?.Invoke();
        }

        private const float ResultRevealSeconds = 1.4f;

        private void BeginResult()
        {
            if (_resultAt >= 0f) return;
            _resultAt = _time;
            // キャラは左へ寄せ、右に成果のカードを出す
            Window.anchorMin = new Vector2(0.02f, 0.14f);
            Window.anchorMax = new Vector2(0.62f, 0.86f);
        }

        private void Update()
        {
            if (_closed) return;
            _time += Time.unscaledDeltaTime;
            if (_resultAt < 0f && _time > IntroSeconds && _performer != null && !_performer.IsActing) BeginResult();
            // キャラがいない（テストなど）ときは、演技の時間がたったら結果へ
            if (_resultAt < 0f && _performer == null && _time > ActionSeconds + IntroSeconds) BeginResult();
            Apply();
        }

        private void Apply()
        {
            float intro = Ease(Mathf.Clamp01(_time / IntroSeconds));
            ((RectTransform)_top.parent).anchoredPosition = new Vector2(0f, (1f - intro) * (TopHeight + 20f));
            ((RectTransform)_bottom.parent).anchoredPosition = new Vector2(0f, -(1f - intro) * (BottomHeight + 20f));
            float titleT = Mathf.Clamp01((_time - 0.12f) / 0.4f);
            _title.anchoredPosition = _titleBase + new Vector2(-900f * (1f - EaseOutBack(titleT)), 0f);

            bool result = _resultAt >= 0f;
            float r = result ? _time - _resultAt : 0f;

            // 集中線: 演技の間はちらちら、結果が出たら消える
            float lineAlpha = result ? Mathf.Clamp01(1f - r / 0.3f) : intro;
            for (int i = 0; i < _speedLines.Count; i++)
            {
                float flicker = 0.55f + 0.45f * Mathf.Sin(_time * 23f + i * 1.7f);
                var c = _speedLines[i].color;
                c.a = 0.32f * lineAlpha * flicker;
                _speedLines[i].color = c;
            }

            var flash = _flash.color;
            flash.a = result ? Mathf.Clamp01(0.55f * (1f - r / 0.3f)) : 0f;
            _flash.color = flash;

            float pop = result ? Mathf.Clamp01(r / 0.35f) : 0f;
            _reaction.gameObject.SetActive(result);
            _reaction.localScale = Vector3.one * Mathf.LerpUnclamped(0.6f, 1f, EaseOutBack(pop));

            float slide = result ? Ease(Mathf.Clamp01((r - 0.3f) / 0.35f)) : 0f;
            _card.gameObject.SetActive(result);
            _cardGroup.alpha = slide;
            _card.anchoredPosition = new Vector2(-70f + 260f * (1f - slide), 10f);
            for (int i = 0; i < _cardLines.Count; i++)
            {
                _cardLines[i].alpha = Mathf.Clamp01((r - 0.55f - i * 0.13f) / 0.2f);
            }

            bool ready = result && r >= ResultRevealSeconds;
            _hint.text = ready ? "タップで完了" : "タップで先へ";
            _hint.color = new Color(1f, 1f, 1f, ready ? 0.65f + 0.35f * Mathf.Sin(_time * 4f) : 0.55f);
        }

        private static float Ease(float t)
        {
            t = Mathf.Clamp01(t);
            float u = 1f - t;
            return 1f - u * u * u;
        }

        private static float EaseOutBack(float t)
        {
            t = Mathf.Clamp01(t);
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }
    }
}
