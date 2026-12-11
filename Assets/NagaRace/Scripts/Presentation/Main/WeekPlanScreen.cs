using System.Collections.Generic;
using System.Linq;
using System.Text;
using NagaRace.Application.Game;
using NagaRace.Application.Training;
using NagaRace.Domain.Characters;
using NagaRace.Domain.Race;
using NagaRace.Domain.Training;
using NagaRace.Presentation.App;
using UnityEngine;
using UnityEngine.UI;

namespace NagaRace.Presentation.Main
{
    /// <summary>
    /// 【Q-27/16 U-01】週の予定（03 §4, 05 §12）。大会の前日までの予定を1画面で組み、まとめて進める。
    /// 予報が外れた・傷みが進んだ・寿命の段階が変わったときは、その日の前で止まって組み替えられる。
    /// 段取りは <see cref="WeekPlanUseCase"/>、ならしの計算は Domain にあり、この画面は表示と入力だけを持つ。
    /// </summary>
    public sealed class WeekPlanScreen : UiScreen
    {
        /// <summary>選んでいる日（和紙のカードを淡い金に染める）。</summary>
        private static readonly Color SelectedSlotColor = new Color(1f, 0.93f, 0.76f, 1f);

        private Text _narrator;
        private RectTransform _days;
        private RectTransform _palette;
        private Text _paletteNote;
        private RectTransform _paletteBox;
        private RectTransform _resultBox;
        /// <summary>まとめの行を並べる場所。</summary>
        private RectTransform _result;
        private Button _autoButton;
        private Button _runButton;
        private Button _singleButton;
        private Button _resultNext;
        private Button _resultHome;
        private WeekPlan _plan;
        private int _selected;
        private readonly List<Image> _slotImages = new List<Image>();

        public WeekPlanScreen(MainUi ui) : base(ui)
        {
        }

        public override string Title => "今週の予定";

        /// <summary>今の予定（テスト用）。</summary>
        public WeekPlan Plan => _plan;

        protected override void OnBuild(RectTransform root)
        {
            var column = UiKit.VStack("Column", root, 14);
            UiKit.Stretch(column);

            // 上: 語り手の予報のひとこと（和紙のカードに語り手のアイコン）
            var talk = UiKit.WafuCard("Narrator", column, 16, 4);
            var talkRow = UiKit.Rect("Row", talk);
            var talkLayout = talkRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            talkLayout.spacing = 16;
            talkLayout.childAlignment = TextAnchor.MiddleLeft;
            talkLayout.childControlWidth = true;
            talkLayout.childControlHeight = true;
            talkLayout.childForceExpandWidth = false;
            talkLayout.childForceExpandHeight = false;
            UiKit.IconImage(talkRow, UiSprites.Icon("narrator"), 64);
            var talkText = UiKit.VStack("Text", talkRow, 0);
            talkText.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            UiKit.BrushText("Who", talkText, "語り手", 24, TextAnchor.UpperLeft, UiKit.Ai).gameObject.AddComponent<LayoutElement>().preferredHeight = 30;
            _narrator = UiKit.Label(talkText, string.Empty, 26);

            // 中: 大会の前日までの日の枠（予報と、入れたならし）。タップで選んで、下のならしを入れる
            _days = UiKit.HStack("Days", column, 12, 236);
            _days.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = true;

            // 下: ならしの一覧（選んだ日に入れる） / 結果
            _paletteBox = UiKit.WafuCard("Palette", column, 16, 8);
            _paletteNote = UiKit.BrushHeading(_paletteBox, string.Empty, UiSprites.Icon("calendar"), UiKit.Ai, 26, 46);
            _palette = UiKit.Rect("Cards", _paletteBox);
            var grid = _palette.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(330, 92);
            grid.spacing = new Vector2(10, 10);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 5;
            var fitter = _palette.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _resultBox = UiKit.WafuCard("Result", column, 22, 8);
            UiKit.BrushHeading(_resultBox, "今週のまとめ", UiSprites.Icon("growth"), UiKit.Ai, 28, 50);
            _result = UiKit.VStack("Lines", _resultBox, 6);
            var resultButtons = UiKit.HStack("ResultButtons", _resultBox, 16, 76);
            _resultNext = UiKit.Button(resultButtons, "予定を組み直す", ShowPlanning, UiKit.Accent, 380, 72, 30);
            _resultHome = UiKit.Button(resultButtons, "ホームへ", () => Ui.ShowRoot<HomeScreen>(), UiKit.Muted, 380, 72, 30);

            var buttons = UiKit.HStack("Buttons", column, 16, 92);
            _autoButton = UiKit.Button(buttons, "語り手に組んでもらう", AutoFill, UiKit.Muted, 440, 88, 30);
            _singleButton = UiKit.Button(buttons, "1日ずつ選ぶ", () => Ui.Show<TrainingScreen>(), UiKit.Muted, 300, 88, 28);
            _runButton = UiKit.Button(buttons, "この予定で進める", Run, UiKit.Accent, 480, 88, 34);
        }

        public override void OnShow()
        {
            ShowPlanning();
        }

        /// <summary>予定を組む画面に戻す（空いた日は残し、過ぎた日は消す）。</summary>
        private void ShowPlanning()
        {
            var c = Ui.SelectedCharacter;
            var services = Services;
            _resultBox.gameObject.SetActive(false);
            _paletteBox.gameObject.SetActive(true);
            SetButtonsActive(true);
            if (c == null)
            {
                _plan = null;
                _narrator.text = "新しい若葉を迎えに行こう。親木園で待ってるよ。";
                UiKit.Clear(_days);
                UiKit.Clear(_palette);
                SetButtonsActive(false);
                return;
            }

            var fresh = services.WeekPlan.Empty(services.Session);
            // 組んであった予定は、まだ来ていない日だけ引き継ぐ
            if (_plan != null && _plan.RaceDay == fresh.RaceDay)
            {
                foreach (var day in fresh.Days)
                {
                    var old = _plan.Days.FirstOrDefault(d => d.Day == day.Day);
                    if (old != null) day.TrainingId = old.TrainingId;
                }
            }

            _plan = fresh;
            _selected = 0;
            if (_plan.Days.Count == 0)
            {
                _narrator.text = "今日は大会の日だ。予定はレースのあとで組もう。";
                UiKit.Clear(_days);
                UiKit.Clear(_palette);
                _paletteNote.text = string.Empty;
                SetButtonsActive(false);
                return;
            }

            _narrator.text = ForecastTalk(_plan, c);
            Rebuild();
        }

        private void SetButtonsActive(bool active)
        {
            _autoButton.gameObject.SetActive(active);
            _runButton.gameObject.SetActive(active);
            _singleButton.gameObject.SetActive(active);
        }

        /// <summary>語り手の予報（当たり方はどの語り手も同じ。言い回しだけ。05 §12）。</summary>
        private string ForecastTalk(WeekPlan plan, CharacterState c)
        {
            int wet = plan.Days.Count(d => d.Forecast == Weather.Rain || d.Forecast == Weather.HeavyRain);
            int sunny = plan.Days.Count(d => d.Forecast == Weather.Sunny);
            bool typhoon = plan.Days.Any(d => d.Forecast == Weather.Typhoon);
            string sky = typhoon ? "台風が来るかもしれない。外のならしは控えめに、川が荒れる日は無理をさせないで。"
                : wet >= 2 ? "雨の日が続きそう。水の中のならしが伸びそうだね。"
                : sunny >= 2 ? "晴れの日が多そう。日なたのならしにいい週だ。"
                : "空の様子がころころ変わりそう。予報は外れることもあるよ。";
            var home = NarratorLines.Home(c, Services.Session.Day, Services.Balance);
            string care = home.Tone != NarratorTone.Calm ? $"\n{HomeScreen.NarratorText(home, onLight: true)}" : string.Empty;
            return $"「大会まであと{plan.RaceDay - Services.Session.Day}日。{sky}」{care}";
        }

        private void Rebuild()
        {
            BuildDays();
            BuildPalette(Ui.SelectedCharacter);
        }

        /// <summary>日の枠。進めた日は「済」の判子を押し、本当の天気と一緒に薄く出す。</summary>
        private void BuildDays()
        {
            var c = Ui.SelectedCharacter;
            var catalog = Services.Trainings.Load();
            var b = Services.Balance;
            int today = Services.Session.Day;

            UiKit.Clear(_days);
            _slotImages.Clear();
            for (int i = 0; i < _plan.Days.Count; i++)
            {
                var day = _plan.Days[i];
                int index = i;
                bool done = day.Day < today;
                bool selected = !done && i == _selected;
                var slot = UiKit.WafuCard($"Day {day.Day}", _days, 12, 4);
                var image = slot.GetComponent<Image>();
                image.color = done ? new Color(0.86f, 0.86f, 0.84f, 1f) : selected ? SelectedSlotColor : Color.white;
                if (selected)
                {
                    var outline = slot.gameObject.AddComponent<Outline>();
                    outline.effectColor = UiKit.Shu;
                    outline.effectDistance = new Vector2(3f, -3f);
                }

                _slotImages.Add(image);

                // 1段目: 何日目（筆文字）と天気のアイコン
                var head = UiKit.HStack("Head", slot, 8, 40);
                head.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
                string when = day.Day == today ? "今日" : $"{day.Day - _plan.Days[0].Day + 1}日目";
                var whenText = UiKit.BrushText("When", head, when, 30, TextAnchor.MiddleLeft, done ? UiKit.SubText : UiKit.Sumi);
                whenText.horizontalOverflow = HorizontalWrapMode.Overflow;
                whenText.gameObject.AddComponent<LayoutElement>().preferredWidth = whenText.preferredWidth + 6;
                string forecast = day.Day <= today ? WeatherForecast.WeatherLabel(day.Forecast) : $"予報 {WeatherForecast.WeatherLabel(day.Forecast)}";
                UiKit.IconText(head, UiSprites.Weather((int)day.Forecast), $"<size=21>{forecast}</size>", 21, 36, UiKit.SubText);

                // 2段目: ならしの絵と名前
                var body = UiKit.HStack("Body", slot, 10, 92);
                body.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
                if (day.TrainingId != null)
                {
                    var def = catalog.Get(day.TrainingId);
                    var thumb = UiSprites.Training(def.Id);
                    if (thumb != null)
                    {
                        var pic = UiKit.IconImage(body, thumb, 88);
                        pic.GetComponent<LayoutElement>().preferredWidth = 132;
                        if (done) pic.color = new Color(1f, 1f, 1f, 0.6f);
                    }

                    var name = UiKit.Text("Name", body, $"<b>{def.Name}</b>", 28, TextAnchor.MiddleLeft, done ? UiKit.SubText : UiKit.TextColor);
                    name.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
                    var preview = NagaRace.Domain.Training.TrainingResolver.Preview(c, def, day.Forecast, c.PhaseOn(day.Day), b);
                    var effect = TrainingScreen.EffectRow(slot, def, preview, 19, 26f, TextAnchor.MiddleLeft);
                    effect.gameObject.AddComponent<LayoutElement>().preferredHeight = 30;
                    if (preview.Risk >= RiskLevel.Danger) UiKit.IconText(slot, UiSprites.Risk((int)preview.Risk), TrainingScreen.RiskLabel(preview.Risk), 20, 28);
                }
                else
                {
                    UiKit.Text("Empty", body, "<color=#9aa6a0>（空き）</color>", 28, TextAnchor.MiddleLeft).gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
                }

                if (done)
                {
                    // 済んだ日は朱の判子
                    var stamp = UiKit.Hanko(slot, "済", 56);
                    stamp.GetComponent<LayoutElement>().ignoreLayout = true;
                    var rect = stamp.rectTransform;
                    rect.anchorMin = rect.anchorMax = new Vector2(1f, 1f);
                    rect.pivot = new Vector2(1f, 1f);
                    rect.anchoredPosition = new Vector2(-10f, -8f);
                    continue;
                }

                var button = slot.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                button.onClick.AddListener(() => SelectDay(index));
            }

            var raceSlot = UiKit.WafuCard("Race", _days, 12, 6);
            raceSlot.GetComponent<Image>().color = new Color(1f, 0.88f, 0.8f, 1f);
            var raceHead = UiKit.HStack("Head", raceSlot, 8, 40);
            UiKit.BrushText("When", raceHead, _plan.RaceDay == today ? "今日" : $"{_plan.RaceDay - _plan.Days[0].Day + 1}日目", 30);
            var raceBody = UiKit.HStack("Body", raceSlot, 10, 92);
            raceBody.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
            UiKit.IconImage(raceBody, UiSprites.Icon("race"), 76);
            UiKit.BrushText("Race", raceBody, "大会", 50, TextAnchor.MiddleLeft, UiKit.Shu).gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            UiKit.Label(raceSlot, "<size=20>予定を終えたら出走へ</size>", 20, UiKit.SubText);
        }

        private void BuildPalette(CharacterState c)
        {
            var catalog = Services.Trainings.Load();
            var b = Services.Balance;
            var day = _plan.Days[_selected];
            string when = day.Day == Services.Session.Day ? "今日" : $"{day.Day - Services.Session.Day + 1}日目（予報 {WeatherForecast.WeatherLabel(day.Forecast)}）";
            _paletteNote.text = $"{when}に入れるならし";
            UiKit.Clear(_palette);
            foreach (var def in catalog.Trainings)
            {
                var preview = NagaRace.Domain.Training.TrainingResolver.Preview(c, def, day.Forecast, c.PhaseOn(day.Day), b);
                bool chosen = day.TrainingId == def.Id;
                var target = def;
                BuildPaletteTile(def, preview, chosen, () => Assign(target.Id));
            }
        }

        /// <summary>ならしの札（左に絵、右に名前と効果のアイコン。天気に合うものは「天気◎」、危険なものは危険度のアイコン）。</summary>
        private void BuildPaletteTile(TrainingDefinition def, TrainingPreview preview, bool chosen, System.Action onClick)
        {
            var tile = UiKit.WafuPanel($"Training {def.Id}", _palette);
            tile.raycastTarget = true;
            tile.color = chosen ? new Color(0.78f, 0.93f, 0.8f, 1f) : (UiSprites.CardWafu != null ? Color.white : UiKit.Card);
            if (chosen)
            {
                var outline = tile.gameObject.AddComponent<Outline>();
                outline.effectColor = UiKit.AccentDark;
                outline.effectDistance = new Vector2(3f, -3f);
            }

            var button = tile.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => onClick());
            tile.gameObject.AddComponent<ButtonPress>();
            tile.gameObject.AddComponent<TapTag>().Kind = TapKind.Icon;

            var row = UiKit.Rect("Row", tile.transform);
            UiKit.Stretch(row, 8, 6, 10, 6);
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 10;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            var thumb = UiSprites.Training(def.Id);
            if (thumb != null) UiKit.IconImage(row, thumb, 72).GetComponent<LayoutElement>().preferredWidth = 108;
            var texts = UiKit.VStack("Texts", row, 2);
            texts.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            string mark = preview.WeatherMultiplier > 1.05 ? "<color=#e0761a>★</color>" : string.Empty;
            string risk = preview.Risk >= RiskLevel.Caution ? $" <size=19>{TrainingScreen.RiskLabel(preview.Risk)}</size>" : string.Empty;
            var name = UiKit.Text("Name", texts, $"{mark}<b>{def.Name}</b>{risk}", 23, TextAnchor.MiddleLeft);
            name.horizontalOverflow = HorizontalWrapMode.Overflow;
            name.gameObject.AddComponent<LayoutElement>().preferredHeight = 34;
            var effect = TrainingScreen.EffectRow(texts, def, preview, 17, 24f, TextAnchor.MiddleLeft);
            effect.gameObject.AddComponent<LayoutElement>().preferredHeight = 28;
        }

        public void SelectDay(int index)
        {
            if (_plan == null || index < 0 || index >= _plan.Days.Count) return;
            _selected = index;
            Rebuild();
        }

        /// <summary>選んだ日にならしを入れ、次の空いた日へ進む。</summary>
        public void Assign(string trainingId)
        {
            if (_plan == null || _plan.Days.Count == 0) return;
            _plan.Days[_selected].TrainingId = trainingId;
            int next = _plan.Days.ToList().FindIndex(_selected + 1, d => d.TrainingId == null);
            if (next >= 0) _selected = next;
            Rebuild();
        }

        /// <summary>おまかせ: 語り手が空いた日を埋める（05 §5・§12）。プレイヤーはそのあと直せる。</summary>
        public void AutoFill()
        {
            var c = Ui.SelectedCharacter;
            if (c == null || _plan == null) return;
            foreach (var d in _plan.Days) d.TrainingId = null;
            Services.WeekPlan.AutoFill(Services.Session, c.Id, _plan);
            Ui.Toast("語り手が予定を組みました。気になる日はタップして変えられます");
            Rebuild();
        }

        /// <summary>予定で進める。危険な日があれば先に確認する（03 §4）。空いた日は休養にする。</summary>
        public void Run()
        {
            var c = Ui.SelectedCharacter;
            if (c == null || _plan == null || _plan.Days.Count == 0) return;
            var catalog = Services.Trainings.Load();
            var b = Services.Balance;
            var risky = _plan.Days.Where(d => d.TrainingId != null).Select(d => (d, preview: NagaRace.Domain.Training.TrainingResolver.Preview(c, catalog.Get(d.TrainingId), d.Forecast, c.PhaseOn(d.Day), b)))
                .Where(x => x.preview.NeedsConfirmation).ToList();
            if (risky.Count > 0)
            {
                bool lost = risky.Any(x => x.preview.LostPossible);
                string days = string.Join("、", risky.Select(x => $"{x.d.Day - Services.Session.Day + 1}日目の{catalog.Get(x.d.TrainingId).Name}"));
                Ui.Confirm($"{days} は危険です。{(lost ? "\n<color=#d9442b>ロストの可能性があります。</color>" : string.Empty)}\nこの予定で進めますか？", RunConfirmed, "進める", danger: true);
                return;
            }

            RunConfirmed();
        }

        private void RunConfirmed()
        {
            var c = Ui.SelectedCharacter;
            var catalog = Services.Trainings.Load();
            var run = Services.WeekPlan.Run(Services.Session, c.Id, _plan);
            Services.SaveNow();
            foreach (var d in run.Days)
            {
                Services.Log("training_choice", ("training", d.TrainingId), ("character", c.Id), ("weather", d.Weather.ToString()), ("source", "week_plan"));
            }

            Ui.RefreshHeader();
            if (run.Stop == WeekStopReason.Lost)
            {
                Ui.Notify($"<b>{c.Name}</b> は激しい流れの中へ消えていった…\n\n思い出はアルバムに残ります。", () => Ui.ShowRoot<HomeScreen>());
                return;
            }

            if (run.Stop == WeekStopReason.Fallen)
            {
                Ui.Notify($"<b>{c.Name}</b> は、いのちを走りきって静かに散った。\n\n{c.Record.Starts}戦{c.Record.Wins}勝。おつかれさま。", () => Ui.ShowRoot<HomeScreen>());
                return;
            }

            ShowResult(run, c, catalog);
        }

        /// <summary>まとめ（伸びた能力・体質・語り手のひとこと。05 §12「週の終わり」）。</summary>
        private void ShowResult(WeekRunResult run, CharacterState c, TrainingCatalog catalog)
        {
            // 予定を組んだときのお知らせが、まとめの語り手の欄に重なって残らないようにする
            Ui.HideToast();
            _paletteBox.gameObject.SetActive(false);
            SetButtonsActive(false);
            _resultBox.gameObject.SetActive(true);
            BuildDays();
            var talk = run.Stop == WeekStopReason.Completed ? NarratorLines.Home(c, Services.Session.Day, Services.Balance) : run.Line;
            _narrator.text = HomeScreen.NarratorText(talk, onLight: true);

            UiKit.Clear(_result);
            var totals = new Dictionary<string, int>();
            foreach (var d in run.Days)
            {
                var r = d.Result;
                string gains = r.StatDeltas.Count > 0
                    ? string.Join("　", r.StatDeltas.Select(p => $"{CharacterParameter.Parse(p.Key).Label}<color=#2f9e4f><b>+{p.Value}</b></color>"))
                    : (catalog.Get(d.TrainingId).Growth.Count > 0 ? "<color=#8a9891>あまり伸びなかった</color>" : "<color=#2f7fb0>ゆっくり休んだ</color>");
                UiKit.IconLine(_result, UiSprites.Weather((int)d.Weather), $"<b>{catalog.Get(d.TrainingId).Name}</b>　{gains}", 25, 36);
                foreach (var p in r.StatDeltas) totals[p.Key] = (totals.TryGetValue(p.Key, out int v) ? v : 0) + p.Value;
                foreach (var id in r.NewBodyTraits) UiKit.IconLine(_result, UiSprites.Icon("growth"), $"<color=#e0761a>体質「{catalog.FindBodyTrait(id)?.Name}」が身についた！</color>", 24, 32);
                if (r.Injury > 0) UiKit.IconLine(_result, UiSprites.Risk((int)RiskLevel.Danger), "<color=#d9442b>ケガをした（傷みが進んだ）</color>", 24, 32);
                string lifespan = ResultScreen.LifespanLine(r.LifespanLostDays, false);
                if (lifespan != null) UiKit.IconLine(_result, UiSprites.Icon("narrator"), lifespan, 24, 32);
            }

            if (totals.Count > 0)
            {
                // この週の伸び: 能力のアイコンの札を横に並べる
                var sum = UiKit.HStack("Totals", _result, 10, 56);
                sum.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
                var label = UiKit.BrushText("Label", sum, "この週の伸び", 28, TextAnchor.MiddleLeft, UiKit.Ai);
                label.horizontalOverflow = HorizontalWrapMode.Overflow;
                label.gameObject.AddComponent<LayoutElement>().preferredWidth = label.preferredWidth + 10;
                foreach (var p in totals)
                {
                    UiKit.InfoChip(sum, UiSprites.ParameterIcon(p.Key), $"{CharacterParameter.Parse(p.Key).Label} <color=#2f9e4f><b>+{p.Value}</b></color>", 24, 48);
                }
            }

            bool raceDay = Services.RaceDay.IsRaceDay(Services.Session);
            var narrator = UiSprites.Icon("narrator");
            if (run.Stop == WeekStopReason.Completed)
            {
                var line = NarratorLines.Home(c, Services.Session.Day, Services.Balance);
                UiKit.IconLine(_result, narrator, HomeScreen.NarratorText(line, onLight: true), 25, 40);
                if (raceDay) UiKit.IconLine(_result, UiSprites.Icon("race"), "<color=#e0761a><b>今日はレースの日！</b> ホームから大会に出よう</color>", 25, 40);
            }
            else
            {
                UiKit.IconLine(_result, narrator, $"<b>予定を止めました</b>　{HomeScreen.NarratorText(run.Line, onLight: true)}", 25, 40);
            }
            _resultNext.gameObject.SetActive(run.Stop != WeekStopReason.Completed && !raceDay);
            UiKit.SetButtonLabel(_resultHome, raceDay ? "ホームへ（大会に出る）" : "ホームへ");
        }
    }
}
