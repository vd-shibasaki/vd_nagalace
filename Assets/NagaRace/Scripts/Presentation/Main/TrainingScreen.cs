using System.Collections.Generic;
using System.Linq;
using System.Text;
using NagaRace.Application.Game;
using NagaRace.Domain.Characters;
using NagaRace.Domain.Race;
using NagaRace.Domain.Training;
using NagaRace.Presentation.App;
using UnityEngine;
using UnityEngine.UI;

namespace NagaRace.Presentation.Main
{
    /// <summary>
    /// SC-06 Training（03 §4）。
    /// 1. カードを選ぶ（おすすめが最初から選ばれている）→ 2. 右のパネルで効果を確認 → 3.「このならしをする」で1日進む。
    /// 結果も同じ画面に出し、続けて育成するかホームへ戻るかを選べる。危険度が高い場合のみ確認ダイアログ。
    /// 左上の枠には育成中のキャラ（3D）を映し、選んだならしに合わせて動かす（TrainingPerformer）。
    /// </summary>
    public sealed class TrainingScreen : UiScreen
    {
        private RectTransform _status;
        private RectTransform _grid;
        /// <summary>右のパネルの中身（効果の確認 / 結果）。行を並べ直して作る。</summary>
        private RectTransform _detail;
        private Button _execute;
        private Button _again;
        private Button _home;
        private readonly Dictionary<string, Image> _cardImages = new Dictionary<string, Image>();
        private List<(TrainingDefinition def, TrainingPreview preview)> _previews = new List<(TrainingDefinition, TrainingPreview)>();
        private TrainingDefinition _selected;
        private string _recommendedId;
        private bool _showingResult;
        /// <summary>育成中のキャラを映す枠（3D が透けて見える）。</summary>
        private RectTransform _stageWindow;
        private Text _menuNote;
        private Text _stageCaption;
        /// <summary>演出の間は隠す、画面の中身（状態の帯・キャラの枠・カード・右のパネル）。</summary>
        private readonly List<GameObject> _body = new List<GameObject>();
        /// <summary>育成の演出を置く入れ物（画面いっぱい。見出しと下のメニューも隠す）。</summary>
        private RectTransform _cutInLayer;
        private TrainingCutIn _cutIn;

        /// <summary>カードの大きさ（絵は 3:2。幅 205 なら絵は 193×129）。</summary>
        private const float CardWidth = 205f;
        private const float CardHeight = 202f;
        private const float GridHeight = CardHeight * 2 + 10f;
        private const float CardNameHeight = 34f;
        private const float CardEffectHeight = 32f;
        /// <summary>カードの上の見出し帯（「ならしメニュー」と天気のひとこと）の高さ。</summary>
        private const float MenuHeaderHeight = 54f;
        /// <summary>上の状態の帯の高さ。</summary>
        private const float StatusHeight = 76f;

        public TrainingScreen(MainUi ui) : base(ui)
        {
        }

        public override string Title => "育成（ならし）";

        /// <summary>おすすめのならし（テスト用）。</summary>
        public string RecommendedId => _recommendedId;

        /// <summary>3D の池を見せる（白い背景を敷かない）。</summary>
        public override bool ShowBackground => false;

        /// <summary>育成の演出の最中か（テスト用）。</summary>
        public bool IsPerforming => _cutIn != null;

        /// <summary>育成の演出を最後（成果が出そろった状態）まで進める（テスト・スクリーンショット用）。</summary>
        public void SkipPerformance()
        {
            if (_cutIn != null) _cutIn.Finish();
        }

        /// <summary>育成の演出を閉じて、結果の画面に戻す（テスト用）。</summary>
        public void ClosePerformance()
        {
            if (_cutIn != null) _cutIn.Close();
        }

        /// <summary>キャラの下のひとこと（テスト用）。</summary>
        public string StageCaption => _stageCaption != null ? _stageCaption.text : string.Empty;

        protected override void OnBuild(RectTransform root)
        {
            // 【2026-11-26 和風】上: 不透明の和紙の帯に、名前（筆文字）と状態の札（アイコン付き）
            var top = UiKit.WafuPanel("Status", root);
            top.rectTransform.anchorMin = new Vector2(0, 1);
            top.rectTransform.anchorMax = new Vector2(1, 1);
            top.rectTransform.pivot = new Vector2(0.5f, 1);
            top.rectTransform.offsetMin = new Vector2(0, -StatusHeight);
            top.rectTransform.offsetMax = Vector2.zero;
            _status = UiKit.HStack("Chips", top.transform, 12, StatusHeight - 20);
            UiKit.Stretch(_status, 22, 10, 22, 10);
            _status.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;

            // 左上: 育成中のキャラを映す枠（中は透明。カメラがこの枠の中央にキャラを映す）
            _stageWindow = UiKit.Rect("StageWindow", root);
            _stageWindow.anchorMin = new Vector2(0, 0);
            _stageWindow.anchorMax = new Vector2(0.58f, 1);
            _stageWindow.offsetMin = new Vector2(0, GridHeight + MenuHeaderHeight + 14);
            _stageWindow.offsetMax = new Vector2(-10, -StatusHeight - 8);
            var captionHolder = UiKit.HStack("Caption", _stageWindow, 0, 54);
            captionHolder.anchorMin = new Vector2(0, 0);
            captionHolder.anchorMax = new Vector2(1, 0);
            captionHolder.pivot = new Vector2(0, 0);
            captionHolder.anchoredPosition = new Vector2(8, 10);
            captionHolder.sizeDelta = new Vector2(-16, 54);
            _stageCaption = UiKit.InfoChip(captionHolder, UiSprites.Icon("narrator"), string.Empty, 26, 54);

            // カードの上の見出し帯: 藍の筆の帯に「ならしメニュー」（筆文字）と、今日の天気で効果が変わること
            var header = UiKit.BrushBandPanel("MenuHeader", root, UiKit.Ai, MenuHeaderHeight);
            var headerRect = header.rectTransform;
            headerRect.anchorMin = new Vector2(0, 0);
            headerRect.anchorMax = new Vector2(0.58f, 0);
            headerRect.pivot = new Vector2(0.5f, 0);
            headerRect.offsetMin = new Vector2(-6, GridHeight + 6);
            headerRect.offsetMax = new Vector2(-4, GridHeight + 6 + MenuHeaderHeight);
            var headerTitle = UiKit.BrushText("Title", header.transform, "ならしメニュー", 32, TextAnchor.MiddleLeft, Color.white);
            UiKit.Stretch(headerTitle.rectTransform, 30, 0, 18, 4);
            _menuNote = UiKit.Text("Note", header.transform, string.Empty, 21, TextAnchor.MiddleRight);
            _menuNote.color = new Color(0.9f, 0.95f, 1f);
            UiKit.Stretch(_menuNote.rectTransform, 220, 2, 46, 4);

            // 左下: ならしのカード（5列 × 2段。上に名前・まん中に絵・下に主な効果）
            var gridRect = UiKit.Rect("Grid", root);
            gridRect.anchorMin = new Vector2(0, 0);
            gridRect.anchorMax = new Vector2(0.58f, 0);
            gridRect.pivot = new Vector2(0.5f, 0);
            gridRect.offsetMin = new Vector2(0, 0);
            gridRect.offsetMax = new Vector2(-10, GridHeight);
            var grid = gridRect.gameObject.AddComponent<GridLayoutGroup>();
            grid.childAlignment = TextAnchor.LowerCenter;
            grid.cellSize = new Vector2(CardWidth, CardHeight);
            grid.spacing = new Vector2(10, 10);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 5;
            _grid = gridRect;

            var detailPanel = UiKit.WafuPanel("Detail", root);
            var detailRect = detailPanel.rectTransform;
            detailRect.anchorMin = new Vector2(0.58f, 0);
            detailRect.anchorMax = new Vector2(1, 1);
            detailRect.offsetMin = new Vector2(10, 0);
            detailRect.offsetMax = new Vector2(0, -StatusHeight - 8);
            _detail = UiKit.VStack("DetailBody", detailRect, 8);
            _detail.anchorMin = new Vector2(0, 0);
            _detail.anchorMax = new Vector2(1, 1);
            _detail.offsetMin = new Vector2(30, 200);
            _detail.offsetMax = new Vector2(-30, -24);

            var buttons = UiKit.VStack("Buttons", detailRect, 10);
            buttons.anchorMin = new Vector2(0, 0);
            buttons.anchorMax = new Vector2(1, 0);
            buttons.pivot = new Vector2(0.5f, 0);
            buttons.offsetMin = new Vector2(26, 20);
            buttons.offsetMax = new Vector2(-26, 190);
            _execute = UiKit.Button(buttons, "このならしをする", ExecuteSelected, UiKit.Accent, 600, 96, 36);
            var row = UiKit.HStack("ResultButtons", buttons, 12, 84);
            row.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = true;
            _again = UiKit.Button(row, "もう1日育成する", () => { _showingResult = false; Rebuild(); }, UiKit.Accent, 300, 84, 30);
            _home = UiKit.Button(row, "ホームへ", () => Ui.ShowRoot<HomeScreen>(), UiKit.Muted, 240, 84, 30);

            _body.AddRange(new[] { top.gameObject, _stageWindow.gameObject, header.gameObject, gridRect.gameObject, detailPanel.gameObject });
            _cutInLayer = UiKit.Rect("CutInLayer", root);
            UiKit.Stretch(_cutInLayer);
        }

        public override void OnShow()
        {
            // 演出の途中で画面を離れていたら片付ける
            EndCutIn();
            _showingResult = false;
            _selected = null;
            Rebuild();
            Tutorial.ShowOnce(Ui, "training");
        }

        private void Rebuild()
        {
            UiKit.Clear(_grid);
            _cardImages.Clear();
            var c = Ui.SelectedCharacter;
            UiKit.Clear(_status);
            if (c == null)
            {
                UiKit.BrushText("Name", _status, "現役の葉っぱがいません", 34);
                UiKit.Clear(_detail);
                SetMode(result: true);
                return;
            }

            var session = Services.Session;
            var weather = session.TodayConditions(Services.Balance).Weather;
            int daysToRace = Services.RaceDay.NextRaceDay(session) - session.Day;
            BuildStatus(c, weather, daysToRace);

            _menuNote.text = $"今日の天気（<b>{WeatherForecast.WeatherLabel(weather)}</b>）で効果が変わります";
            var catalog = Services.Trainings.Load();
            _previews = catalog.Trainings.Select(t => (def: t, preview: Services.Training.Preview(session, c.Id, t.Id))).ToList();
            _recommendedId = _previews.OrderByDescending(p => Score(p.def, p.preview, c)).First().def.Id;
            if (!_showingResult) _selected = catalog.Get(_selected?.Id ?? _recommendedId);

            foreach (var (def, preview) in _previews)
            {
                BuildCard(def, preview);
            }

            Highlight();
            if (!_showingResult) ShowDetail();
            SetMode(_showingResult);
            UpdateStage(c);
        }

        /// <summary>育成中のキャラを池のほとりに出し、選んだならしの動きをさせる。</summary>
        private TrainingPerformer UpdateStage(CharacterState c)
        {
            var stage = Ui.Stage;
            if (stage == null || c == null || _selected == null) return null;
            var performer = stage.ShowTraining(c, _stageWindow);
            performer.Weary = c.Fatigue >= 60;
            performer.SetTraining(_selected.Id);
            if (!_showingResult) _stageCaption.text = _selected.Growth.Count == 0 ? $"<b>{c.Name}</b>　のんびりひと休み" : $"<b>{c.Name}</b>　{_selected.Name}の練習中";
            return performer;
        }

        /// <summary>上の帯: 名前（筆文字）と、成長期・様子・今日の天気・レースまでの日数の札。</summary>
        private void BuildStatus(CharacterState c, Weather weather, int daysToRace)
        {
            UiKit.LeafIcon(_status, c.SpeciesId, 52, c.Id);
            var name = UiKit.Text("Name", _status, $"<b>{c.Name}</b>", 34, TextAnchor.MiddleLeft);
            name.horizontalOverflow = HorizontalWrapMode.Overflow;
            name.gameObject.AddComponent<LayoutElement>().preferredWidth = name.preferredWidth + 12;
            UiKit.InfoChip(_status, UiSprites.Icon("growth"), $"{GrowthProfile.Label(c.PhaseOn(Services.Session.Day))}期", 24, 50);
            var stage = EntryScreen.WoundStage(c.Durability, c.MaxDurability);
            var wound = UiKit.InfoChip(_status, UiSprites.Wound((int)stage), $"様子 {EntryScreen.WoundLabel(c.Durability, c.MaxDurability)}", 24, 50);
            TintWound(wound.transform.parent, stage);
            UiKit.InfoChip(_status, UiSprites.Weather((int)weather), $"今日 <b>{WeatherForecast.WeatherLabel(weather)}</b>", 24, 50);
            UiKit.InfoChip(_status, UiSprites.Icon("race"), daysToRace == 0 ? "<color=#c93f2e><b>今日はレースの日</b></color>" : $"レースまで <b>{daysToRace}</b>日", 24, 50);
        }

        /// <summary>傷みの葉（白〜灰で描いてある）を段階の色に染める。chip は札かアイコン行（子に "Icon" がある）。</summary>
        internal static void TintWound(Transform chip, DamageStage stage)
        {
            var icon = chip.Find("Icon");
            if (icon == null) return;
            icon.GetComponent<Image>().color = WoundColor(stage);
        }

        internal static Color WoundColor(DamageStage stage)
        {
            switch (stage)
            {
                case DamageStage.Healthy: return new Color32(0x8C, 0xD0, 0x6A, 0xFF);
                case DamageStage.Scratched: return new Color32(0xC9, 0xD2, 0x5A, 0xFF);
                case DamageStage.Damaged: return new Color32(0xEE, 0xA0, 0x40, 0xFF);
                case DamageStage.Battered: return new Color32(0xE0, 0x60, 0x40, 0xFF);
                default: return new Color32(0xB0, 0x38, 0x30, 0xFF);
            }
        }

        private void BuildCard(TrainingDefinition def, TrainingPreview preview)
        {
            var card = UiKit.WafuPanel($"Card {def.Id}", _grid);
            card.raycastTarget = true;
            var outline = card.gameObject.AddComponent<Outline>();
            outline.effectColor = UiKit.Shu;
            outline.effectDistance = new Vector2(3f, -3f);
            outline.enabled = false;
            card.gameObject.AddComponent<TapTag>().Kind = TapKind.Icon;
            var button = card.gameObject.AddComponent<Button>();
            button.onClick.AddListener(() => Select(def.Id));
            _cardImages[def.Id] = card;

            // 上: 名前
            var title = UiKit.Text("Name", card.transform, $"<b>{def.Name}</b>", 25, TextAnchor.MiddleCenter);
            var nameRect = title.rectTransform;
            nameRect.anchorMin = new Vector2(0, 1);
            nameRect.anchorMax = new Vector2(1, 1);
            nameRect.pivot = new Vector2(0.5f, 1);
            nameRect.offsetMin = new Vector2(6, -CardNameHeight - 4);
            nameRect.offsetMax = new Vector2(-6, -4);
            title.horizontalOverflow = HorizontalWrapMode.Overflow;

            // まん中: ならしの絵（UiArtCatalog。なければ淡い色の板）と札
            var thumb = UiKit.Rect("Thumb", card.transform);
            UiKit.Stretch(thumb, 8, CardNameHeight + 4, 8, CardEffectHeight + 2);
            var sprite = UiSprites.Training(def.Id);
            if (sprite != null)
            {
                var image = thumb.gameObject.AddComponent<Image>();
                image.sprite = sprite;
                image.preserveAspect = true;
                image.raycastTarget = false;
            }
            else
            {
                var plate = UiKit.Panel("Plate", thumb, new Color(0.86f, 0.94f, 0.9f, 1f));
                UiKit.Stretch(plate.rectTransform);
            }

            if (def.Id == _recommendedId) CardTag(thumb, "おすすめ", UiKit.Shu, null, new Vector2(1, 1));
            else if (preview.WeatherMultiplier > 1.05) CardTag(thumb, "天気◎", UiKit.Ai, null, new Vector2(1, 1));
            if (preview.Risk >= RiskLevel.Danger)
            {
                CardTag(thumb, preview.Risk >= RiskLevel.Extreme ? "極危険" : "危険", preview.Risk >= RiskLevel.Extreme ? UiKit.Danger : UiKit.Warning,
                    UiSprites.Risk((int)preview.Risk), new Vector2(0, 0));
            }

            // 下: 主な効果（能力のアイコン＋伸び）
            var effect = EffectRow(card.transform, def, preview, 19, 26f);
            effect.anchorMin = new Vector2(0, 0);
            effect.anchorMax = new Vector2(1, 0);
            effect.pivot = new Vector2(0.5f, 0);
            effect.offsetMin = new Vector2(4, 4);
            effect.offsetMax = new Vector2(-4, CardEffectHeight + 2);
        }

        /// <summary>
        /// 主な効果を「能力のアイコン＋名前と伸び」で横に並べる（休養は回復のアイコン）。週の予定でも使う。
        /// </summary>
        internal static RectTransform EffectRow(Transform parent, TrainingDefinition def, TrainingPreview preview, int fontSize, float iconSize, TextAnchor align = TextAnchor.MiddleCenter)
        {
            var row = UiKit.Rect("Effect", parent);
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 6;
            layout.childAlignment = align;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            if (def.Growth.Count == 0)
            {
                UiKit.IconText(row, UiSprites.Icon("heal"), "疲れを回復", fontSize, iconSize);
                return row;
            }

            foreach (var p in def.Growth.OrderByDescending(p => p.Value).Take(2))
            {
                preview.ExpectedGains.TryGetValue(p.Key.Key, out double expected);
                var icon = UiSprites.ParameterIcon(p.Key.Key);
                string label = ShortLabel(p.Key.Label);
                UiKit.IconText(row, icon, icon != null ? $"{label}<color={StatColor(p.Key.Label)}><b>{UiKit.Plus(expected)}</b></color>" : $"<color={StatColor(p.Key.Label)}>◆</color>{label}{UiKit.Plus(expected)}", fontSize, iconSize);
            }

            return row;
        }

        /// <summary>カードの狭い欄に入れる短い名前。</summary>
        private static string ShortLabel(string label)
        {
            // アイコンで種類が分かるので、カードの狭い欄では「適性」「炉」を省く（「狭所適性」→「狭所」、「炉冷却」→「冷却」）
            if (label.EndsWith("適性")) return label.Substring(0, label.Length - 2);
            if (label.StartsWith("炉") && label.Length > 2) return label.Substring(1);
            return label;
        }

        /// <summary>カードの絵の角に置く小さな筆の札（おすすめ・天気・危険度）。corner は (0,0) 左下 / (1,1) 右上。</summary>
        private static void CardTag(RectTransform parent, string text, Color color, Sprite icon, Vector2 corner)
        {
            var tag = UiKit.BrushTag(parent, text, color, 20, icon);
            var rect = tag.rectTransform;
            rect.anchorMin = corner;
            rect.anchorMax = corner;
            rect.pivot = corner;
            rect.anchoredPosition = new Vector2(corner.x > 0.5f ? 2 : -2, corner.y > 0.5f ? -2 : 2);
            rect.sizeDelta = new Vector2(rect.sizeDelta.x, 36);
        }

        /// <summary>カードを選ぶ（まだ実行しない）。</summary>
        public void Select(string trainingId)
        {
            _showingResult = false;
            _selected = Services.Trainings.Load().Get(trainingId);
            Highlight();
            ShowDetail();
            SetMode(result: false);
            UpdateStage(Ui.SelectedCharacter);
        }

        private void Highlight()
        {
            foreach (var pair in _cardImages)
            {
                bool selected = _selected != null && pair.Key == _selected.Id;
                // 和紙のカードは白で描くので、選んだカードだけ淡い金に染める
                pair.Value.color = selected ? new Color(1f, 0.93f, 0.78f, 1f) : (UiSprites.CardWafu != null ? Color.white : UiKit.Card);
                pair.Value.GetComponent<Outline>().enabled = selected;
            }
        }

        private void ShowDetail()
        {
            if (_selected == null) return;
            var (def, preview) = _previews.First(p => p.def.Id == _selected.Id);
            UiKit.Clear(_detail);

            // 名前（筆文字）と、おすすめの判子
            // 【2026-11-27】名前の上にふりがな（漢字を含む名前だけ）
            string reading = Furigana(def);
            var titleRow = UiKit.HStack("Title", _detail, 16, reading != null ? 104 : 76);
            titleRow.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
            var nameBlock = UiKit.Rect("NameBlock", titleRow);
            var nameLayout = nameBlock.gameObject.AddComponent<VerticalLayoutGroup>();
            nameLayout.spacing = -2;
            nameLayout.childAlignment = TextAnchor.LowerLeft;
            nameLayout.childControlWidth = true;
            nameLayout.childControlHeight = true;
            nameLayout.childForceExpandWidth = false;
            nameLayout.childForceExpandHeight = false;
            if (reading != null)
            {
                var ruby = UiKit.Text("Reading", nameBlock, reading, 22, TextAnchor.LowerLeft, UiKit.SubText);
                ruby.horizontalOverflow = HorizontalWrapMode.Overflow;
                ruby.gameObject.AddComponent<LayoutElement>().preferredHeight = 28;
            }

            var title = UiKit.BrushText("Name", nameBlock, def.Name, 56);
            title.horizontalOverflow = HorizontalWrapMode.Overflow;
            title.gameObject.AddComponent<LayoutElement>().preferredHeight = 70;
            nameBlock.gameObject.AddComponent<LayoutElement>().preferredWidth = Mathf.Max(title.preferredWidth, 0f) + 8;
            if (def.Id == _recommendedId)
            {
                UiKit.Hanko(titleRow, "推", 60);
                var note = UiKit.Text("Note", titleRow, "<b>おすすめ</b>", 24, TextAnchor.MiddleLeft, UiKit.Shu);
                note.horizontalOverflow = HorizontalWrapMode.Overflow;
            }

            if (def.Growth.Count == 0)
            {
                UiKit.IconLine(_detail, UiSprites.Icon("heal"), "疲れと調子を回復します。", 28, 44);
            }
            else
            {
                UiKit.BrushHeading(_detail, "伸びる能力", UiSprites.Icon("growth"), UiKit.Ai, 26, 46);
                foreach (var pair in def.Growth)
                {
                    preview.ExpectedGains.TryGetValue(pair.Key.Key, out double expected);
                    UiKit.IconLine(_detail, UiSprites.ParameterIcon(pair.Key.Key),
                        $"{pair.Key.Label}　<color=#2f9e4f><size=32><b>{UiKit.Plus(expected)}</b></size></color>　<color=#8a9891>約 +{expected:0.0}</color>", 28, 44);
                }
            }

            UiKit.BrushHeading(_detail, "気をつけること", null, UiKit.Forest, 26, 46);
            UiKit.IconLine(_detail, UiSprites.Icon("fatigue"), $"疲れ　{FatigueCost(def.Fatigue)}", 26, 38);
            if (def.DurabilityRecovery > 0) UiKit.IconLine(_detail, UiSprites.Icon("heal"), "傷み　<color=#2f9e4f>少し治る</color>", 26, 38);
            UiKit.IconLine(_detail, UiSprites.Risk((int)preview.Risk), $"ケガの危険　{(def.Risk <= 0 ? "なし" : new string('▲', def.Risk))}　{RiskLabel(preview.Risk)}", 26, 38);
            var weather = Services.Session.TodayConditions(Services.Balance).Weather;
            if (preview.WeatherMultiplier > 1.05) UiKit.IconLine(_detail, UiSprites.Weather((int)weather), "<color=#e0761a>今日の天気に合っている（効果アップ）</color>", 26, 38);
            else if (preview.WeatherMultiplier < 0.95) UiKit.IconLine(_detail, UiSprites.Weather((int)weather), "<color=#8a9891>今日の天気には向いていない</color>", 26, 38);
            if (preview.Efficiency < 0.7 && def.Growth.Count > 0) UiKit.IconLine(_detail, UiSprites.Icon("fatigue"), "<color=#e07a1f>疲れや同じならしの連続で効率が落ちています</color>", 24, 38);
        }

        /// <summary>ふりがな（読みがあり、名前に漢字を含むときだけ。ひらがなだけの名前には付けない）。</summary>
        internal static string Furigana(TrainingDefinition def)
        {
            if (string.IsNullOrEmpty(def.Reading)) return null;
            foreach (char ch in def.Name)
            {
                if (ch >= 0x4E00 && ch <= 0x9FFF) return def.Reading;
            }

            return null;
        }

        private void ExecuteSelected()
        {
            if (_selected == null) return;
            var (def, preview) = _previews.First(p => p.def.Id == _selected.Id);
            Choose(def, preview);
        }

        public void Choose(TrainingDefinition def, TrainingPreview preview)
        {
            var c = Ui.SelectedCharacter;
            if (c == null) return;
            if (preview.NeedsConfirmation)
            {
                string message = preview.LostPossible
                    ? $"<color=#d9442b><b>極危険</b></color>\n{c.Name} は耐久が低く疲れ切っています。\nこのならしで<b>ロストする可能性</b>があります。本当に行いますか？"
                    : $"<color=#e07a1f><b>危険</b></color>\n「{def.Name}」はケガをしやすいならしです。行いますか？";
                Ui.Confirm(message, () => Execute(def, preview.LostPossible), "行う", danger: true);
                return;
            }

            Execute(def, false);
        }

        private void Execute(TrainingDefinition def, bool confirmedExtreme)
        {
            var c = Ui.SelectedCharacter;
            var weather = Services.Session.TodayConditions(Services.Balance).Weather.ToString();
            var result = Services.Training.Execute(Services.Session, c.Id, def.Id, confirmedExtreme);
            Services.SaveNow();
            Services.Log("training_choice", ("training", def.Id), ("character", c.Id), ("weather", weather), ("efficiency", System.Math.Round(result.Efficiency, 3)),
                ("fatigueBefore", result.FatigueBefore), ("injury", result.Injury), ("lost", result.Lost));
            Ui.RefreshHeader();

            if (result.Lost)
            {
                Ui.Notify($"<b>{c.Name}</b> は激しい流れの中へ消えていった…\n\n思い出はアルバムに残ります。", () => Ui.ShowRoot<HomeScreen>());
                return;
            }

            if (result.Fallen)
            {
                // 【v1.2】寿命で散る。ロストとは演出を分け、走りきった葉っぱとして見送る（02 §11.1）
                string tree = result.FallenTree != null ? $"\n「{result.FallenTree.Name}」が親木園に加わった。" : string.Empty;
                Ui.Notify($"<b>{c.Name}</b> は、いのちを走りきって静かに散った。\n\n{c.Record.Starts}戦{c.Record.Wins}勝。おつかれさま。{tree}", () => Ui.ShowRoot<HomeScreen>());
                return;
            }

            _showingResult = true;
            Rebuild();
            ShowResult(c, def, result);

            // 3D のキャラが張り切って動き、結果に合わせて反応する。
            // 【2026-11-27】画面いっぱいの演出で、ならしをする様子 → 反応 → 成果 を見せてから完了にする
            var reaction = ReactionOf(def, result);
            _stageCaption.text = $"<b>{c.Name}</b>　{ReactionLine(reaction)}";
            var performer = UpdateStage(c);
            performer?.PlayAction(reaction, TrainingCutIn.ActionSeconds);
            StartCutIn(c, def, result, reaction, performer);
        }

        /// <summary>育成の演出を始める（画面の中身・見出し・下のメニューを隠し、カメラはキャラに大きく寄る）。</summary>
        private void StartCutIn(CharacterState c, TrainingDefinition def, TrainingResult result, TrainingReaction reaction, TrainingPerformer performer)
        {
            EndCutIn();
            // 画面の入れ物（Root）は見出しと下のメニューの分だけ内側にあるので、その分を広げて画面いっぱいにする
            _cutInLayer.offsetMin = -Root.offsetMin;
            _cutInLayer.offsetMax = -Root.offsetMax;
            _cutInLayer.SetAsLastSibling();
            SetBodyVisible(false);
            Ui.HideToast();
            Ui.SetChromeHidden(true);
            bool good = reaction == TrainingReaction.Grew || reaction == TrainingReaction.Rested;
            _cutIn = TrainingCutIn.Create(_cutInLayer, def.Name, Furigana(def), c.Name, ReactionLine(reaction), good, CutInLines(c, def, result), () =>
            {
                _cutIn = null;
                SetBodyVisible(true);
                Ui.SetChromeHidden(false);
                UpdateStage(Ui.SelectedCharacter);
            });
            _cutIn.Bind(performer);
            if (performer != null) Ui.Stage.ShowTraining(c, _cutIn.Window);
        }

        /// <summary>演出が残っていれば、閉じたときの処理なしで片付ける。</summary>
        private void EndCutIn()
        {
            if (_cutIn != null)
            {
                Object.Destroy(_cutIn.gameObject);
                _cutIn = null;
            }

            SetBodyVisible(true);
            if (Ui.ChromeHidden && Ui.Current == this) Ui.SetChromeHidden(false);
        }

        private void SetBodyVisible(bool visible)
        {
            foreach (var go in _body) go.SetActive(visible);
        }

        /// <summary>演出の成果のカードに出す行（伸びた能力・回復・ケガ・様子の変化・身についた体質）。</summary>
        private List<TrainingCutIn.Line> CutInLines(CharacterState c, TrainingDefinition def, TrainingResult result)
        {
            var lines = new List<TrainingCutIn.Line>();
            foreach (var pair in result.StatDeltas)
            {
                var parameter = CharacterParameter.Parse(pair.Key);
                lines.Add(new TrainingCutIn.Line
                {
                    Icon = UiSprites.ParameterIcon(pair.Key),
                    Text = $"{parameter.Label}　<color=#2f9e4f><size=42><b>+{pair.Value}</b></size></color>",
                });
            }

            if (def.Growth.Count == 0) lines.Add(new TrainingCutIn.Line { Icon = UiSprites.Icon("heal"), Text = "疲れと調子が回復した" });
            else if (result.StatDeltas.Count == 0) lines.Add(new TrainingCutIn.Line { Icon = UiSprites.Icon("growth"), Text = "今日はあまり伸びなかった…" });
            if (result.Injury > 0) lines.Add(new TrainingCutIn.Line { Icon = UiSprites.Risk((int)RiskLevel.Danger), Text = "<color=#d9442b>ケガをした（傷みが進んだ）</color>" });
            var before = EntryScreen.WoundStage(result.DurabilityBefore, c.MaxDurability);
            var after = EntryScreen.WoundStage(result.DurabilityAfter, c.MaxDurability);
            if (before != after)
            {
                lines.Add(new TrainingCutIn.Line
                {
                    Icon = UiSprites.Wound((int)after),
                    IconColor = WoundColor(after),
                    Text = $"様子 {EntryScreen.WoundLabel(result.DurabilityBefore, c.MaxDurability)} → <b>{EntryScreen.WoundLabel(result.DurabilityAfter, c.MaxDurability)}</b>",
                });
            }

            foreach (var id in result.NewBodyTraits)
            {
                lines.Add(new TrainingCutIn.Line { Icon = UiSprites.Icon("growth"), Text = $"<color=#e0761a>体質「{Services.Trainings.Load().FindBodyTrait(id)?.Name}」が身についた！</color>" });
            }

            return lines;
        }

        /// <summary>ならしの結果を右のパネルに並べる（伸びた能力・様子・語り手のひとこと）。</summary>
        private void ShowResult(CharacterState c, TrainingDefinition def, TrainingResult result)
        {
            UiKit.Clear(_detail);
            var title = UiKit.BrushText("Title", _detail, $"「{def.Name}」をした！", 44);
            title.gameObject.AddComponent<LayoutElement>().preferredHeight = 70;
            if (result.StatDeltas.Count > 0)
            {
                UiKit.BrushHeading(_detail, "伸びた能力", UiSprites.Icon("growth"), UiKit.Ai, 26, 46);
                foreach (var pair in result.StatDeltas)
                {
                    var parameter = CharacterParameter.Parse(pair.Key);
                    UiKit.IconLine(_detail, UiSprites.ParameterIcon(pair.Key), $"{parameter.Label}　<color=#2f9e4f><size=34><b>+{pair.Value}</b></size></color>", 28, 44);
                }
            }
            else if (def.Growth.Count > 0)
            {
                UiKit.IconLine(_detail, UiSprites.Icon("growth"), "今日はあまり伸びなかった…", 28, 44);
            }

            var after = EntryScreen.WoundStage(result.DurabilityAfter, c.MaxDurability);
            var wound = UiKit.IconLine(_detail, UiSprites.Wound((int)after),
                $"様子 {EntryScreen.WoundLabel(result.DurabilityBefore, c.MaxDurability)} → <b>{EntryScreen.WoundLabel(result.DurabilityAfter, c.MaxDurability)}</b>", 26, 38);
            TintWound(wound.transform.parent, after);
            if (result.Injury > 0) UiKit.IconLine(_detail, UiSprites.Risk((int)RiskLevel.Danger), "<color=#d9442b>ケガをした（傷みが進んだ）</color>", 26, 38);

            // 疲れ・調子は段階名で出さず、語り手のひとことで伝える（Q-22, 16 U-03）
            var narrator = UiSprites.Icon("narrator");
            var fatigueLine = NarratorLines.FatigueChanged(result.FatigueBefore, result.FatigueAfter, c.Name);
            if (fatigueLine != null) UiKit.IconLine(_detail, narrator, HomeScreen.NarratorText(fatigueLine, onLight: true), 25, 38);
            var conditionLine = NarratorLines.ConditionChanged(result.ConditionBefore, result.ConditionAfter, c.Name);
            if (conditionLine != null) UiKit.IconLine(_detail, narrator, HomeScreen.NarratorText(conditionLine, onLight: true), 25, 38);
            foreach (var id in result.NewBodyTraits)
            {
                UiKit.IconLine(_detail, UiSprites.Icon("growth"), $"<color=#e0761a>体質「{Services.Trainings.Load().FindBodyTrait(id)?.Name}」が身についた！</color>", 25, 38);
            }

            if (result.PersonalityChanged) UiKit.IconLine(_detail, narrator, $"<color=#e0761a>性格が「{CharacterDetailScreen.PersonalityLabel(c.Personality)}」に変わった</color>", 25, 38);
            // 【v1.2】高疲労での調教で寿命が縮んだら、語り手が必ず伝える（02 §6.3）
            string lifespan = ResultScreen.LifespanLine(result.LifespanLostDays, false);
            if (lifespan != null) UiKit.IconLine(_detail, narrator, lifespan, 25, 38);
            bool raceDay = Services.RaceDay.IsRaceDay(Services.Session);
            UiKit.IconLine(_detail, UiSprites.Icon(raceDay ? "race" : "calendar"),
                raceDay ? "<color=#e0761a><b>今日はレースの日！</b> ホームから大会に出よう</color>" : "1日が過ぎた。", 26, 38);
        }

        /// <summary>ならしの結果 → 3D のキャラの反応。</summary>
        public static TrainingReaction ReactionOf(TrainingDefinition def, TrainingResult result)
        {
            if (result.Injury > 0) return TrainingReaction.Hurt;
            if (def.Growth.Count == 0) return TrainingReaction.Rested;
            if (result.FatigueAfter >= 80) return TrainingReaction.Tired;
            return result.StatDeltas.Count > 0 ? TrainingReaction.Grew : TrainingReaction.NoGain;
        }

        private static string ReactionLine(TrainingReaction reaction)
        {
            switch (reaction)
            {
                case TrainingReaction.Grew: return "ぐんと伸びた！";
                case TrainingReaction.NoGain: return "今日はいまいち…";
                case TrainingReaction.Tired: return "へとへと…休ませてあげよう";
                case TrainingReaction.Hurt: return "いたた…ケガをしてしまった";
                case TrainingReaction.Rested: return "すっかり元気になった！";
                default: return string.Empty;
            }
        }

        private void SetMode(bool result)
        {
            _execute.gameObject.SetActive(!result && Ui.SelectedCharacter != null);
            _again.transform.parent.gameObject.SetActive(result);
            // レースの日になったら「もう1日」より大会を優先させる
            bool raceDay = Services.Session != null && Services.RaceDay.IsRaceDay(Services.Session);
            UiKit.SetButtonLabel(_home, raceDay ? "ホームへ（大会へ）" : "ホームへ");
            _again.gameObject.SetActive(!raceDay);
            if (_selected != null) UiKit.SetButtonLabel(_execute, $"「{_selected.Name}」をする（1日進む）");
        }

        internal static string MainEffect(TrainingDefinition def, TrainingPreview preview)
        {
            if (def.Growth.Count == 0) return "疲れを回復";
            var best = def.Growth.OrderByDescending(p => p.Value).Take(2).Select(p =>
            {
                preview.ExpectedGains.TryGetValue(p.Key.Key, out double expected);
                return $"<color={StatColor(p.Key.Label)}>◆</color>{p.Key.Label}{UiKit.Plus(expected)}";
            });
            return string.Join(" ", best);
        }

        /// <summary>能力の印の色（炉 = 橙、水の適性・流れ = 青、体 = 緑）。参考画像の効果アイコンの色分けに合わせる。</summary>
        private static string StatColor(string label)
        {
            if (label.Contains("炉")) return "#e8742a";
            if (label.Contains("適性") || label.Contains("流") || label.Contains("浮") || label.Contains("渦")) return "#2a8fd8";
            return "#3aa05a";
        }

        /// <summary>おすすめ度: 期待される伸びの合計。疲れていれば休養、危険なものは下げる。</summary>
        private static double Score(TrainingDefinition def, TrainingPreview p, CharacterState c)
        {
            if (def.Growth.Count == 0) return c.Fatigue >= 60 ? 100 : c.Fatigue / 25.0;
            double gains = p.ExpectedGains.Values.Sum();
            return gains - (p.Risk >= RiskLevel.Danger ? 2.0 : 0);
        }

        public static string RiskLabel(RiskLevel level)
        {
            switch (level)
            {
                case RiskLevel.Caution: return "<color=#e0761a>注意</color>";
                case RiskLevel.Danger: return "<color=#e07a1f>危険</color>";
                case RiskLevel.Extreme: return "<color=#d9442b>極危険</color>";
                default: return "<color=#2f9e4f>安全</color>";
            }
        }

        /// <summary>ならしの疲れやすさ（Q-22: 数値は出さない）。</summary>
        private static string FatigueCost(int fatigue)
        {
            if (fatigue <= 0) return "<color=#2f9e4f>回復する</color>";
            if (fatigue < 8) return "少し";
            if (fatigue < 15) return "ふつう";
            return "<color=#e07a1f>たくさん</color>";
        }
    }
}
