using System;
using System.Collections.Generic;
using System.Linq;
using NagaRace.Application.Game;
using NagaRace.Domain.Characters;
using NagaRace.Domain.Training;
using NagaRace.Presentation.App;
using UnityEngine;
using UnityEngine.UI;

namespace NagaRace.Presentation.Main
{
    /// <summary>「今日やること」の提案。</summary>
    public sealed class GuidedAction
    {
        public string Title { get; set; }
        public string Description { get; set; }
        public string ButtonLabel { get; set; }
        public Action Run { get; set; }
        public Color Color { get; set; } = UiKit.Accent;
    }

    /// <summary>
    /// 状況から「今日やること」を1つ決める。迷わず遊べることを優先し、ホームとリザルトで同じ提案を出す。
    /// </summary>
    public static class Guide
    {
        public static GuidedAction Next(MainUi ui)
        {
            var services = GameServices.Instance;
            var session = services.Session;
            var b = services.Balance;
            var c = ui.SelectedCharacter;

            if (c == null)
            {
                return new GuidedAction
                {
                    Title = "現役の葉っぱがいません",
                    Description = "引退した葉っぱは親木になります。親木園で接ぎ木して、新しい若葉を迎えましょう。",
                    ButtonLabel = "親木園へ",
                    Run = () => ui.Show<ParentTreeScreen>(),
                };
            }

            if (services.RaceDay.IsRaceDay(session))
            {
                var recommended = RecommendedTournament(c.Id);
                if (recommended != null)
                {
                    return new GuidedAction
                    {
                        Title = "今日はレースの日！",
                        Description = $"おすすめ: <b>{recommended.Tournament.Name}</b>（{recommended.Course.Name}）\n出走すると1日進みます。",
                        ButtonLabel = "大会に出る",
                        Run = () =>
                        {
                            ui.Get<EntryScreen>().SetTournament(recommended.Tournament.Id);
                            ui.Show<EntryScreen>();
                        },
                        Color = UiKit.Warning,
                    };
                }
            }

            int daysToRace = services.RaceDay.NextRaceDay(session) - session.Day;
            if (c.Fatigue >= 60)
            {
                return new GuidedAction
                {
                    Title = $"{c.Name} は疲れています",
                    Description = "疲れていると育成の伸びが落ち、ケガもしやすくなります。今日は休ませましょう。",
                    ButtonLabel = "休養する（1日進む）",
                    Run = () => ui.Get<HomeScreen>().Rest(),
                };
            }

            if (c.Durability < b.Durability.LightDamageMin)
            {
                return new GuidedAction
                {
                    Title = $"{c.Name} は傷んでいます",
                    Description = "傷んだままレースに出ると、事故やロストの危険が上がります。休養で回復しましょう。",
                    ButtonLabel = "休養する（1日進む）",
                    Run = () => ui.Get<HomeScreen>().Rest(),
                };
            }

            var phase = c.PhaseOn(session.Day);
            if (phase == GrowthPhase.Autumn || phase == GrowthPhase.Withered)
            {
                return new GuidedAction
                {
                    Title = $"{c.Name} は{GrowthProfile.Label(phase)}期です",
                    Description = "これから少しずつ能力が下がります。引退させて親木にすると、次の世代へつなげられます。",
                    ButtonLabel = "引退について見る",
                    Run = () => ui.Show<CharacterDetailScreen>(),
                    Color = UiKit.Accent,
                };
            }

            return new GuidedAction
            {
                Title = daysToRace == 0 ? "今日は出られる大会がありません" : $"次のレースまであと {daysToRace}日",
                Description = "大会の日までの予定を組みましょう。予報に合ったならしが伸びやすい（★）。語り手に組んでもらうこともできます。",
                ButtonLabel = "今週の予定を組む",
                Run = () => ui.Show<WeekPlanScreen>(),
            };
        }

        /// <summary>出られる大会のうち、ロストの危険がない一番上のグレード（なければ一番上）。</summary>
        public static TournamentOffering RecommendedTournament(string characterId)
        {
            var services = GameServices.Instance;
            var settings = services.Settings;
            var eligible = services.RaceDay.Offerings(services.Session, services.Session.Day, characterId).Where(o => o.Eligible).ToList();
            if (eligible.Count == 0) return null;
            var safe = eligible.Where(o => !services.RaceDay.Prepare(services.Session, o.Tournament.Id, characterId, settings.PlayerAiStyle, settings.AutoFurnace, settings.ManualSteer).Risk.LostPossible).ToList();
            return (safe.Count > 0 ? safe : eligible).OrderByDescending(o => o.Tournament.Grade).First();
        }
    }

    /// <summary>
    /// SC-03 Home。「今日やること」を中心に置き、迷わず次の行動を選べるようにする。
    /// 3D の背景（HomeStage）は川辺の小さな拠点。
    /// </summary>
    public sealed class HomeScreen : UiScreen
    {
        private RectTransform _leafTabs;
        private Text _characterName;
        private Text _character;
        private Text _characterDetail;
        /// <summary>能力のアイコンとランクの並び（名札の下）。</summary>
        private RectTransform _stats;
        private Text _date;
        private Image _weatherIcon;
        private Text _raceDays;
        private Text _coins;
        /// <summary>名札の全身アイコン（【2026-11-27】顔だけの丸い絵はやめた）。</summary>
        private Image _statusIcon;
        private Text _narrator;
        private RectTransform _week;
        private Text _actionTitle;
        private Text _actionDescription;
        private Button _actionButton;
        private GuidedAction _action;

        public HomeScreen(MainUi ui) : base(ui)
        {
        }

        public override string Title => "ホーム";
        public override bool ShowBack => false;
        public override bool ShowHeader => false;
        public override bool ShowBackground => false;

        /// <summary>現在の「今日やること」（テスト用）。</summary>
        public GuidedAction CurrentAction => _action;

        /// <summary>
        /// 主役は池のほとりの葉っぱ（HomeStage が画面の中央やや左に大きく映す）。
        /// UI は四隅に寄せ、小さなピル・アイコン＋短い文字にする（参考: race_ui_design.png のレース前画面、控えめな HUD）。
        /// 能力の詳しい数値・戦績は「詳しく見る」（葉っぱの詳細）へ。
        /// </summary>
        protected override void OnBuild(RectTransform root)
        {
            // 左上: 日付と天気・レースまで・コイシのピル
            var top = UiKit.HStack("TopPills", root, 10, 52);
            top.anchorMin = top.anchorMax = new Vector2(0, 1);
            top.pivot = new Vector2(0, 1);
            top.anchoredPosition = Vector2.zero;
            top.sizeDelta = new Vector2(1100, 52);
            // 【2026-11-26 和風】3D の上でも読めるよう、不透明の生成りの札にアイコン
            _date = UiKit.InfoChip(top, UiSprites.Weather(0), string.Empty, 24, 52);
            _weatherIcon = _date.transform.parent.Find("Icon")?.GetComponent<Image>();
            _raceDays = UiKit.InfoChip(top, UiSprites.Icon("race"), string.Empty, 24, 52);
            _coins = UiKit.InfoChip(top, UiSprites.Koishi, string.Empty, 24, 52);

            // その下: 育てる葉っぱの切り替え（小さな丸いタブ）
            _leafTabs = UiKit.HStack("LeafTabs", root, 10, 60);
            _leafTabs.anchorMin = _leafTabs.anchorMax = new Vector2(0, 1);
            _leafTabs.pivot = new Vector2(0, 1);
            _leafTabs.anchoredPosition = new Vector2(0, -66);
            _leafTabs.sizeDelta = new Vector2(760, 60);

            // 左下: 名札（和紙の板）。名前（筆文字）・種族と時期・様子、能力はアイコンとランクで1行に
            var plate = UiKit.WafuPanel("NamePlate", root);
            plate.rectTransform.anchorMin = plate.rectTransform.anchorMax = new Vector2(0, 0);
            plate.rectTransform.pivot = new Vector2(0, 0);
            plate.rectTransform.anchoredPosition = Vector2.zero;
            plate.rectTransform.sizeDelta = new Vector2(720, 210);
            var faceHolder = UiKit.Rect("FaceHolder", plate.transform);
            faceHolder.anchorMin = faceHolder.anchorMax = new Vector2(0, 1);
            faceHolder.pivot = new Vector2(0, 1);
            faceHolder.anchoredPosition = new Vector2(16, -14);
            faceHolder.sizeDelta = new Vector2(88, 88);
            // 【2026-11-27】顔だけの丸い絵はやめ、全身のアイコンにする（調子はキャラ（3D）の表情と「様子」の言葉で伝える: Q-22）
            _statusIcon = UiKit.LeafIcon(faceHolder, null, 88);
            UiKit.Stretch(_statusIcon.rectTransform);
            _characterName = UiKit.Text("Name", plate.transform, string.Empty, 42, TextAnchor.UpperLeft);
            Place(_characterName.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(120, -66), new Vector2(-170, -8));
            _character = UiKit.Text("Kind", plate.transform, string.Empty, 23, TextAnchor.UpperLeft, UiKit.SubText);
            Place(_character.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(122, -104), new Vector2(-16, -68));
            _characterDetail = UiKit.Text("Detail", plate.transform, string.Empty, 23, TextAnchor.MiddleLeft, UiKit.TextColor);
            Place(_characterDetail.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(22, 58), new Vector2(-16, 92));
            _stats = UiKit.HStack("Stats", plate.transform, 6, 40);
            _stats.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
            Place(_stats, new Vector2(0, 0), new Vector2(1, 0), new Vector2(18, 12), new Vector2(-16, 54));
            var detail = UiKit.Button(plate.transform, "詳しく見る", () => Ui.Show<CharacterDetailScreen>(), UiKit.Muted, 150, 56, 22);
            var detailRect = (RectTransform)detail.transform;
            detailRect.anchorMin = detailRect.anchorMax = new Vector2(1, 1);
            detailRect.pivot = new Vector2(1, 1);
            detailRect.anchoredPosition = new Vector2(-14, -16);
            detailRect.sizeDelta = new Vector2(150, 56);

            // 名札の上: 語り手のひとこと（【v1.2/U-02】数値で出さない様子を、段階と固定で対応する言葉で伝える）
            var bubble = UiKit.WafuPanel("Narrator", root);
            bubble.rectTransform.anchorMin = bubble.rectTransform.anchorMax = new Vector2(0, 0);
            bubble.rectTransform.pivot = new Vector2(0, 0);
            bubble.rectTransform.anchoredPosition = new Vector2(0, 220);
            bubble.rectTransform.sizeDelta = new Vector2(720, 104);
            var talkIcon = UiKit.IconImage(bubble.transform, UiSprites.Icon("narrator"), 64);
            if (talkIcon != null)
            {
                talkIcon.rectTransform.anchorMin = talkIcon.rectTransform.anchorMax = new Vector2(0, 0.5f);
                talkIcon.rectTransform.pivot = new Vector2(0, 0.5f);
                talkIcon.rectTransform.anchoredPosition = new Vector2(16, 0);
                talkIcon.rectTransform.sizeDelta = new Vector2(64, 64);
            }

            float textLeft = talkIcon != null ? 94 : 18;
            var who = UiKit.BrushText("Who", bubble.transform, "語り手", 22, TextAnchor.UpperLeft, UiKit.Ai);
            Place(who.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(textLeft, -40), new Vector2(-18, -10));
            _narrator = UiKit.Text("Line", bubble.transform, string.Empty, 25, TextAnchor.UpperLeft, UiKit.TextColor);
            Place(_narrator.rectTransform, new Vector2(0, 0), new Vector2(1, 1), new Vector2(textLeft, 10), new Vector2(-18, -42));

            // 右: 今週の流れ（小さな札）・今日やること・その他（狭い列にまとめる）
            var right = UiKit.VStack("Right", root, 12);
            right.anchorMin = new Vector2(1, 0);
            right.anchorMax = new Vector2(1, 1);
            right.pivot = new Vector2(1, 1);
            right.sizeDelta = new Vector2(560, 0);

            _week = UiKit.HStack("Week", right, 6, 56);
            _week.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = true;

            var actionCard = UiKit.WafuCard("TodayAction", right, 20, 8);
            UiKit.BrushHeading(actionCard, "今日やること", UiSprites.Icon("calendar"), UiKit.Shu, 28, 50);
            _actionTitle = UiKit.Label(actionCard, string.Empty, 32);
            _actionDescription = UiKit.Label(actionCard, string.Empty, 22, UiKit.SubText);
            _actionButton = UiKit.Button(actionCard, "育成する", () => _action?.Run(), UiKit.Accent, 500, 92, 38);

            var row1 = UiKit.HStack("Row1", right, 10, 60);
            row1.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = true;
            UiKit.Button(row1, "休養", Rest, UiKit.Muted, 160, 60, 26);
            UiKit.Button(row1, "設定", () => Ui.Show<SettingsScreen>(), UiKit.Muted, 160, 60, 26);
        }

        private static void Place(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
        }

        public override void OnShow()
        {
            BuildLeafTabs();
            BuildWeek();
            var c = Ui.SelectedCharacter;
            var b = Services.Balance;
            var session = Services.Session;
            var weather = session.TodayConditions(b);
            _date.text = $"{session.Date(b).Label}　{WeatherForecast.WeatherLabel(weather.Weather)}・水量{WeatherForecast.WaterLabel(weather.WaterLevel)}";
            if (_weatherIcon != null) _weatherIcon.sprite = UiSprites.Weather((int)weather.Weather);
            int nextRace = Services.RaceDay.NextRaceDay(session) - session.Day;
            _raceDays.text = nextRace == 0 ? "<color=#c93f2e><b>今日はレースの日</b></color>" : $"レースまで <color=#c93f2e><b>{nextRace}日</b></color>";
            _coins.text = $"{session.Coins:N0} コイシ";
            UiKit.Clear(_stats);
            if (c == null)
            {
                _characterName.text = "現役の葉っぱがいません";
                _character.text = string.Empty;
                _characterDetail.text = string.Empty;
            }
            else
            {
                var phase = c.PhaseOn(session.Day);
                // 紅葉期・枯葉期の残り日数は寿命の残りそのものなので出さない（Q-22。寿命は語り手で伝える）
                int left = phase < GrowthPhase.Autumn ? c.DaysLeftInPhase(session.Day) : -1;
                UiKit.ApplyCharacterIcon(_statusIcon, c.SpeciesId, c.Id);
                _characterName.text = $"<b>{c.Name}</b>";
                _character.text = $"{SpeciesName(c.SpeciesId)} / {c.Generation}世代　{GrowthProfile.Label(phase)}期{(left > 0 ? $"（あと{left}日）" : string.Empty)}";
                _characterDetail.text = $"様子 <b>{EntryScreen.WoundLabel(c.Durability, c.MaxDurability)}</b>　{c.Record.Starts}戦{c.Record.Wins}勝";
                // 能力: アイコンとランクのバッジ（主能力のランクは表示してよい。CLAUDE.md §12）
                foreach (var (key, value) in new[]
                         {
                             ("stats.flowSpeed", c.Stats.FlowSpeed), ("stats.acceleration", c.Stats.Acceleration), ("stats.buoyancy", c.Stats.Buoyancy),
                             ("stats.stability", c.Stats.Stability), ("stats.toughness", c.Stats.Toughness), ("stats.judgement", c.Stats.Judgement),
                         })
                {
                    var icon = UiSprites.ParameterIcon(key);
                    if (icon != null) UiKit.IconImage(_stats, icon, 38);
                    else UiKit.Text("Label", _stats, NagaRace.Domain.Characters.CharacterParameter.Parse(key).Label, 20).gameObject.AddComponent<LayoutElement>().preferredWidth = 44;
                    UiKit.RankChip(_stats, UiKit.Rank(value, b), 34);
                    UiKit.Rect("Gap", _stats).gameObject.AddComponent<LayoutElement>().preferredWidth = 6;
                }
            }

            _narrator.text = NarratorText(NarratorLines.Home(c, session.Day, b), onLight: true);

            _action = Guide.Next(Ui);
            _actionTitle.text = $"<b>{_action.Title}</b>";
            _actionDescription.text = _action.Description;
            UiKit.SetButtonLabel(_actionButton, _action.ButtonLabel);
            UiKit.SetButtonColor(_actionButton, _action.Color);
            Tutorial.ShowOnce(Ui, "home");
        }

        /// <summary>
        /// ホームでの顔（一番気になる様子を表情に出す: 傷みが重い → ボロボロ、疲れ → ぐったり、それ以外は調子）。
        /// </summary>
        public static NagaRace.Presentation.Characters.FaceExpression MoodFace(CharacterState c)
        {
            double wound = c.Durability / (double)System.Math.Max(1, c.MaxDurability);
            if (wound < 0.2) return NagaRace.Presentation.Characters.FaceExpression.Battered;
            if (c.Fatigue >= 55 || wound < 0.4) return NagaRace.Presentation.Characters.FaceExpression.Tired;
            return EntryScreen.ConditionFace(c.Condition);
        }

        /// <summary>語り手のひとことを、重さに合わせた色で出す（onLight: 明るいカードの上に出すとき）。</summary>
        public static string NarratorText(NarratorLine line, bool onLight = false)
        {
            if (line == null) return string.Empty;
            string color = onLight
                ? (line.Tone == NarratorTone.Warning ? "#d9442b" : line.Tone == NarratorTone.Notice ? "#b5651d" : "#2f5f73")
                : (line.Tone == NarratorTone.Warning ? "#ffb39a" : line.Tone == NarratorTone.Notice ? "#ffe08a" : "#ffffff");
            return $"<color={color}>「{line.Text}」</color>";
        }

        /// <summary>休養（1日進む）。</summary>
        public void Rest()
        {
            var c = Ui.SelectedCharacter;
            if (c == null) return;
            var result = Services.Training.Execute(Services.Session, c.Id, "rest");
            Services.SaveNow();
            Services.Log("training_choice", ("training", "rest"), ("character", c.Id), ("fatigueBefore", result.FatigueBefore));
            if (result.Fallen)
            {
                // 【v1.2】寿命で散る（02 §6.3）
                Ui.Notify($"<b>{c.Name}</b> は、いのちを走りきって静かに散った。\n\n{c.Record.Starts}戦{c.Record.Wins}勝。おつかれさま。", () => Ui.ShowRoot<HomeScreen>());
                return;
            }

            // 疲れの段階名は出さず、語り手のひとことで伝える（Q-22）
            var line = NarratorLines.FatigueChanged(result.FatigueBefore, result.FatigueAfter, c.Name);
            Ui.Toast($"{c.Name} はゆっくり休んだ　{(line != null ? $"「{line.Text}」" : string.Empty)}");
            Ui.RefreshHeader();
            OnShow();
        }

        private void BuildLeafTabs()
        {
            UiKit.Clear(_leafTabs);
            var selected = Ui.SelectedCharacter;
            foreach (var c in Services.Session.Roster.Active)
            {
                var target = c;
                bool isSelected = c == selected;
                var tab = UiKit.Button(_leafTabs, c.Name, () =>
                {
                    Services.Settings.SelectedCharacterId = target.Id;
                    Services.SaveNow();
                    OnShow();
                }, isSelected ? UiKit.SpeciesColor(c.SpeciesId) : UiKit.Muted, 200, 60, 24);
                var icon = UiKit.LeafIcon(tab.transform, c.SpeciesId, 44, c.Id);
                icon.GetComponent<LayoutElement>().ignoreLayout = true;
                icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = new Vector2(0, 0.5f);
                icon.rectTransform.anchoredPosition = new Vector2(30, 0);
                if (isSelected) icon.color = Color.white;
                tab.GetComponentInChildren<Text>().rectTransform.offsetMin = new Vector2(50, 4);
            }
        }

        /// <summary>今週の流れ（小さな札。今日は緑、レースの日はオレンジの文字）。</summary>
        private void BuildWeek()
        {
            UiKit.Clear(_week);
            var b = Services.Balance;
            var date = Services.Session.Date(b);
            int raceDay = Services.RaceDay.Catalog.RaceDayOfWeek;
            for (int d = 1; d <= b.Calendar.DaysPerWeek; d++)
            {
                bool today = d == date.DayOfWeek;
                bool race = d == raceDay;
                // 【2026-11-26】3D の上でも読めるよう、今日以外も不透明（生成り）にする
                var cell = UiKit.Panel($"Day{d}", _week, today ? UiKit.Accent : new Color32(0xFF, 0xFC, 0xF2, 0xFF));
                cell.gameObject.AddComponent<LayoutElement>().preferredWidth = 120;
                // 【2026-11 テーマ】週の札はカプセル。今日は明るい緑に下の厚み
                cell.sprite = UiSprites.Capsule;
                cell.pixelsPerUnitMultiplier = 126f / 56f;
                if (today)
                {
                    var lip = cell.gameObject.AddComponent<Shadow>();
                    lip.effectColor = UiKit.Shade(UiKit.Accent, 0.6f);
                    lip.effectDistance = new Vector2(0f, -4f);
                }
                else
                {
                    var border = cell.gameObject.AddComponent<Outline>();
                    border.effectColor = UiKit.WafuLine;
                    border.effectDistance = new Vector2(1.5f, -1.5f);
                }

                string label = today ? (race ? "<b>今日 レース！</b>" : "<b>今日 育成</b>") : (race ? $"{d}日目 <color=#c93f2e><b>レース</b></color>" : $"{d}日目");
                var text = UiKit.Text("Label", cell.transform, label, 21, TextAnchor.MiddleCenter, today ? Color.white : UiKit.TextColor);
                UiKit.Stretch(text.rectTransform, 4, 2, 4, 2);
            }
        }

        private static string Bar(int value, int max, bool higherIsWorse)
        {
            int filled = Mathf.Clamp(Mathf.RoundToInt(10f * value / Mathf.Max(1, max)), 0, 10);
            float ratio = (float)value / Mathf.Max(1, max);
            string color = higherIsWorse
                ? (ratio >= 0.6f ? "#d9442b" : ratio >= 0.4f ? "#e0761a" : "#2f9e4f")
                : (ratio < 0.2f ? "#d9442b" : ratio < 0.4f ? "#e07a1f" : "#2f9e4f");
            return $"<color={color}>{new string('■', filled)}</color><color=#d5ddd9>{new string('■', 10 - filled)}</color>";
        }

        public static string SpeciesName(string id)
        {
            switch (id)
            {
                case "maple": return "モミジ";
                case "ginkgo": return "イチョウ";
                case "lotus": return "ハス";
                case "sakura": return "サクラ";
                case "acorn": return "ドングリ";
                case "bad_leaf": return "悪葉っぱ";
                default: return id;
            }
        }

        public static string GradeLabel(int grade)
        {
            switch (grade)
            {
                case 0: return "まだ勝利なし";
                case 1: return "地方大会 制覇";
                case 2: return "Village Mountain City Cup 制覇";
                case 3: return "Mountain Shape Championship 制覇";
                case 4: return "Moon Mountain Masters 制覇";
                default: return "MOST HIGHER RIVER 制覇！";
            }
        }
    }
}
