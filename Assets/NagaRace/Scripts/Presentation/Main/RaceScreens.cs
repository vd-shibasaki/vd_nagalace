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
    /// <summary>SC-07 Race Calendar。今日と次のレースの日の大会（一本道にしない: 03 §5）。</summary>
    public sealed class CalendarScreen : UiScreen
    {
        private RectTransform _list;
        private string _recommendedId;

        public CalendarScreen(MainUi ui) : base(ui)
        {
        }

        public override string Title => "大会";

        protected override void OnBuild(RectTransform root)
        {
            _list = UiKit.ScrollList("List", root, 14);
            UiKit.Stretch((RectTransform)_list.parent);
        }

        public override void OnShow()
        {
            UiKit.Clear(_list);
            var session = Services.Session;
            var b = Services.Balance;
            int day = Services.RaceDay.NextRaceDay(session);
            var c = Ui.SelectedCharacter;
            _recommendedId = c != null && day == session.Day ? Guide.RecommendedTournament(c.Id)?.Tournament.Id : null;

            // いま何をすればいいか（【2026-11-27】朱の見出しの札＋ひとこと）
            var banner = UiKit.CardBox("Banner", _list, null, 18, 8);
            if (day == session.Day)
            {
                UiKit.TitleStrip(banner, "今日はレースの日！", null, UiKit.Shu, 34, 58, UiSprites.Icon("race"));
                UiKit.Label(banner, "出たい大会の「出走登録へ」を押しましょう。<color=#c93f2e><b>推</b></color> の判子は、今の実力で挑みやすい大会です。", 27);
            }
            else
            {
                UiKit.TitleStrip(banner, $"次のレースの日まで あと{day - session.Day}日", null, UiKit.Ai, 34, 58, UiSprites.Icon("calendar"));
                var row = UiKit.HStack("Row", banner, 16, 76);
                row.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
                var note = UiKit.Label(row, "今日は大会に出られません。それまでは育成で鍛えましょう。", 27);
                note.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
                UiKit.Button(row, "育成へ", () => Ui.Show<WeekPlanScreen>(), UiKit.Accent, 280, 72, 30);
            }

            for (int week = 0; week < 3; week++, day += b.Calendar.DaysPerWeek)
            {
                bool today = day == session.Day;
                var date = new GameDate(day, b.Calendar);
                // 日付の見出し（今日は朱、先の日は藍）
                var section = UiKit.VStack("Section", _list, 8);
                section.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(0, 0, 10, 0);
                UiKit.TitleStrip(section, today ? $"今日　{date.Label}" : date.Label, today ? "出走できる日" : $"{day - session.Day}日後", today ? UiKit.Shu : UiKit.Ai, 30, 52);
                foreach (var offering in Services.RaceDay.Offerings(session, day, Ui.SelectedCharacter?.Id))
                {
                    BuildCard(offering, today);
                }
            }

            Tutorial.ShowOnce(Ui, "calendar");
        }

        /// <summary>
        /// 大会の1行（【2026-11-27】番組表のように: 左に格の札、まん中に名前とコースの情報、右におすすめの判子と「出走登録へ」）。
        /// 出られない大会は薄くして、理由を右に出す。
        /// </summary>
        private void BuildCard(TournamentOffering o, bool today)
        {
            var t = o.Tournament;
            var course = o.Course;
            var card = UiKit.CardBox($"Tournament {t.Id}", _list, null, 16, 0);
            if (!o.Eligible) card.gameObject.AddComponent<CanvasGroup>().alpha = 0.72f;
            int danger = course.Segments.Max(s => s.Danger);
            bool recommended = today && t.Id == _recommendedId;

            var row = UiKit.HStack("Row", card, 18, 92);
            row.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
            row.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
            var grade = UiKit.IconImage(row, UiSprites.Grade(t.Grade - 1), 84);
            if (grade == null) UiKit.Tag(row, t.GradeLabel, UiKit.Ai, 22);

            var info = UiKit.VStack("Info", row, 2);
            info.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            UiKit.Text("Name", info, $"<size=34><b>{t.Name}</b></size>　<color=#8a6d1f>{t.GradeLabel}</color>" +
                (t.OncePerLife ? "　<color=#c0392b><b>一生に一度</b></color>" : string.Empty), 26).gameObject.AddComponent<LayoutElement>().preferredHeight = 46;
            var line = UiKit.HStack("Course", info, 18, 36);
            line.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
            UiKit.Text("River", line, $"{course.Name}　{course.Distance:0}m", 25, TextAnchor.MiddleLeft, UiKit.SubText).horizontalOverflow = HorizontalWrapMode.Overflow;
            UiKit.IconText(line, UiSprites.Risk(Mathf.Clamp(danger - 1, 0, 3)), $"危険度 {new string('▲', danger)}", 24, 32, UiKit.SubText);
            UiKit.IconText(line, UiSprites.Koishi, $"1着 <b>{t.Prize:N0}</b>コイシ", 24, 32, UiKit.TextColor);

            if (recommended) UiKit.Hanko(row, "推", 62);
            if (!o.Eligible)
            {
                var reason = UiKit.Text("Reason", row, $"出走できません\n<size=21>{o.Reason}</size>", 24, TextAnchor.MiddleRight, UiKit.SubText);
                reason.gameObject.AddComponent<LayoutElement>().preferredWidth = 520;
            }
            else if (today)
            {
                var target = o;
                UiKit.Button(row, "出走登録へ", () =>
                {
                    Ui.Get<EntryScreen>().SetTournament(target.Tournament.Id);
                    Ui.Show<EntryScreen>();
                }, UiKit.Accent, 300, 76, 30);
            }
        }
    }

    /// <summary>
    /// SC-08 Race Entry。出走8体・自キャラの調子・適性・傷み・危険度・AI作戦（03 §6）。
    /// art_reference のレース前画面に寄せる: コースのカードとタグ・顔アイコンの出走表・大きな黄色の「レーススタート」。
    /// 【16 U-06】出走表に印（予想）と得意な地形を出し、AI作戦は説明つきの3択にする（ダビスタの出馬表に当たる）。
    /// </summary>
    public sealed class EntryScreen : UiScreen
    {
        private static readonly AiStyle[] Styles = { AiStyle.Safe, AiStyle.Standard, AiStyle.Aggressive };

        private string _tournamentId;
        private Text _title;
        private Text _course;
        private RectTransform _tags;
        private Image _playerIcon;
        private Text _player;
        private Image _riskTag;
        /// <summary>危険度の盾のアイコン（UI 素材がなければ null）。</summary>
        private Image _riskIcon;
        private Text _riskText;
        private Text _narrator;
        private Text _styleDesc;
        private RectTransform _entrants;
        private readonly Button[] _styleButtons = new Button[3];
        private Button _autoButton;
        private Button _steerButton;
        private Button _changeButton;
        private PreparedRace _prepared;

        public EntryScreen(MainUi ui) : base(ui)
        {
        }

        public override string Title => "出走登録";

        public void SetTournament(string tournamentId)
        {
            _tournamentId = tournamentId;
        }

        protected override void OnBuild(RectTransform root)
        {
            // 左: コースのカード
            var left = UiKit.CardBox("Info", root, null, 26, 10);
            left.anchorMin = new Vector2(0, 1);
            left.anchorMax = new Vector2(0.44f, 1);
            left.pivot = new Vector2(0, 1);
            left.offsetMin = new Vector2(0, left.offsetMin.y);
            left.offsetMax = new Vector2(-10, 0);
            // 【2026-11-27】大会名は藍の見出しの札（筆文字）
            _title = UiKit.TitleStrip(left, string.Empty, null, null, 40, 72);
            _course = UiKit.Label(left, string.Empty, 26, UiKit.SubText);
            _tags = UiKit.HStack("Tags", left, 10, 40);
            UiKit.Panel("Line", left, UiKit.Line, rounded: false).gameObject.AddComponent<LayoutElement>().preferredHeight = 2;

            // 自キャラ（大きなアイコン＋様子）。【2026-11-27】横の顔だけの絵は出さない（アイコンと顔が二重になるため）
            var player = UiKit.HStack("Player", left, 18, 170);
            _playerIcon = UiKit.LeafIcon(player, null, 140);
            var playerText = UiKit.VStack("PlayerText", player, 6);
            playerText.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            _player = UiKit.Label(playerText, string.Empty, 26);
            var riskRow = UiKit.HStack("Risk", left, 10, 48);
            UiKit.Text("RiskLabel", riskRow, "<b>危険度</b>", 26).gameObject.AddComponent<LayoutElement>().preferredWidth = 100;
            _riskTag = UiKit.Tag(riskRow, "安全", UiKit.Accent, 26);
            _riskText = _riskTag.GetComponentInChildren<Text>();
            _riskIcon = UiKit.TagIcon(_riskTag, UiSprites.Risk(0), 38f);

            // AI作戦（3択。選んだ作戦の説明を下に出す。プレイヤーが川の進路に関われるのはここだけ: Q-16）
            var styleRow = UiKit.HStack("Styles", left, 12, 66);
            UiKit.Text("StyleLabel", styleRow, "<b>AI作戦</b>", 26).gameObject.AddComponent<LayoutElement>().preferredWidth = 100;
            for (int i = 0; i < Styles.Length; i++)
            {
                var style = Styles[i];
                _styleButtons[i] = UiKit.Button(styleRow, StyleLabel(style), () => SelectStyle(style), UiKit.Muted, 190, 62, 28);
            }

            _styleDesc = UiKit.Label(left, string.Empty, 23, UiKit.SubText);

            // 語り手のひとこと（予想の読み方を伝える）
            var bubble = UiKit.CardBox("Narrator", left, new Color32(0xEC, 0xF5, 0xF8, 0xFF), 18, 4);
            UiKit.Label(bubble, "<b>語り手</b>", 20, new Color32(0x3F, 0x72, 0xC4, 0xFF));
            _narrator = UiKit.Label(bubble, string.Empty, 25, new Color32(0x2F, 0x5F, 0x73, 0xFF));

            // 右: 出走表（顔アイコン・印・得意）
            var right = UiKit.CardBox("Entrants", root, null, 22, 2);
            right.anchorMin = new Vector2(0.44f, 1);
            right.anchorMax = new Vector2(1, 1);
            right.pivot = new Vector2(0, 1);
            right.offsetMin = new Vector2(10, right.offsetMin.y);
            right.offsetMax = Vector2.zero;
            UiKit.TitleStrip(right, "出走表", "8体立て");
            var header = UiKit.HStack("Header", right, 12, 40);
            Column(header, string.Empty, 22, UiKit.SubText, TextAnchor.MiddleLeft, 0, true);
            Column(header, "印", 22, UiKit.SubText, TextAnchor.MiddleCenter, 70);
            Column(header, "この川で得意", 22, UiKit.SubText, TextAnchor.MiddleCenter, 190);
            Column(header, "流速", 22, UiKit.SubText, TextAnchor.MiddleCenter, 80);
            _entrants = UiKit.VStack("Rows", right, 2);
            UiKit.Label(right, "◎○▲△ は、見えている能力と川の相性からの予想。調子や流れしだいで外れることもある。", 20, UiKit.SubText);

            // 下: おまかせ炉・進路・レーススタート
            var buttons = UiKit.HStack("Buttons", root, 20, 100);
            buttons.anchorMin = new Vector2(0, 0);
            buttons.anchorMax = new Vector2(1, 0);
            buttons.pivot = new Vector2(0.5f, 0);
            buttons.sizeDelta = new Vector2(0, 100);
            buttons.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleRight;
            _changeButton = UiKit.Button(buttons, "出走する子を変える", NextCharacter, UiKit.Muted, 300, 80, 28);
            _autoButton = UiKit.Button(buttons, "おまかせ炉", ToggleAuto, UiKit.Muted, 270, 80, 28);
            // 【Q-16 改】進路: おまかせ（位置取り AI）か、自分で左右に寄せるか
            _steerButton = UiKit.Button(buttons, "進路", ToggleSteer, UiKit.Muted, 270, 80, 28);
            UiKit.StartButton(buttons, "レーススタート", Enter);
        }

        private static Text Column(Transform row, string text, int size, Color color, TextAnchor align, float width, bool flexible = false)
        {
            var t = UiKit.Text("Column", row, text, size, align, color);
            var layout = t.gameObject.AddComponent<LayoutElement>();
            if (flexible) layout.flexibleWidth = 1;
            else layout.preferredWidth = width;
            return t;
        }

        public override void OnShow()
        {
            var c = Ui.SelectedCharacter;
            var settings = Services.Settings;
            RefreshStyleButtons(settings.PlayerAiStyle);
            UiKit.SetButtonLabel(_autoButton, $"おまかせ炉: {(settings.AutoFurnace ? "ON" : "OFF")}");
            UiKit.SetButtonColor(_autoButton, settings.AutoFurnace ? UiKit.Accent : UiKit.Muted);
            UiKit.SetButtonLabel(_steerButton, $"進路: {(settings.ManualSteer ? "自分で" : "おまかせ")}");
            UiKit.SetButtonColor(_steerButton, settings.ManualSteer ? UiKit.Accent : UiKit.Muted);
            // 【Q-23】現役は1体。切り替える相手がいないときはボタンを出さない
            _changeButton.gameObject.SetActive(Services.Session.Roster.Active.Count > 1);
            UiKit.Clear(_tags);
            UiKit.Clear(_entrants);
            if (c == null || _tournamentId == null)
            {
                _title.text = "出走できる葉っぱがいません";
                _course.text = string.Empty;
                _player.text = string.Empty;
                _narrator.text = string.Empty;
                _prepared = null;
                return;
            }

            _prepared = Services.RaceDay.Prepare(Services.Session, _tournamentId, c.Id, settings.PlayerAiStyle, settings.AutoFurnace, settings.ManualSteer);
            var request = _prepared.Request;
            var b = Services.Balance;
            var risk = _prepared.Risk;
            _title.text = _prepared.Tournament.Name;
            _course.text = $"{request.Course.Name}　{request.Course.Distance:0}m";

            // コースの特徴のタグ
            UiKit.TagIcon(UiKit.Tag(_tags, $"天気 {WeatherForecast.WeatherLabel(request.Conditions.Weather)}", new Color(0.3f, 0.62f, 0.9f)), UiSprites.Weather((int)request.Conditions.Weather));
            UiKit.Tag(_tags, $"水量 {WeatherForecast.WaterLabel(request.Conditions.WaterLevel)}", new Color(0.24f, 0.55f, 0.75f));
            // 格が上の大会ほど流れが速い（04 §2.2）
            UiKit.Tag(_tags, $"流れ {FlowSpeedLabel(request.Conditions.FlowSpeedMultiplier)}", new Color(0.2f, 0.5f, 0.82f));
            int prime = 0;
            bool rapid = false, whirl = false, branch = false;
            foreach (var s in request.Course.Segments)
            {
                if (s.FurnaceZone == NagaRace.Domain.Race.FurnaceZone.Prime) prime++;
                rapid |= s.HasTag(NagaRace.Domain.Race.SegmentTags.Rapid);
                whirl |= s.HasTag(NagaRace.Domain.Race.SegmentTags.Whirlpool);
                branch |= s.HasTag(NagaRace.Domain.Race.SegmentTags.Shortcut);
            }

            UiKit.TagIcon(UiKit.Tag(_tags, $"{_prepared.Tournament.GradeLabel}　1着 {_prepared.Tournament.Prize:N0}コイシ", new Color(0.85f, 0.55f, 0.15f)), UiSprites.Grade(_prepared.Tournament.Grade - 1));
            if (prime > 0) UiKit.Tag(_tags, $"勝負所 {prime}", new Color(0.92f, 0.62f, 0.12f));
            if (rapid) UiKit.Tag(_tags, "急流", new Color(0.35f, 0.7f, 0.9f));
            if (whirl) UiKit.Tag(_tags, "渦", new Color(0.45f, 0.4f, 0.75f));
            if (branch) UiKit.Tag(_tags, "近道", new Color(0.35f, 0.62f, 0.4f));

            UiKit.ApplyCharacterIcon(_playerIcon, c.SpeciesId, c.Id);
            // 耐久・疲労は数値で出さない（Q-10, Q-22）。傷みの段階と様子の言葉で伝える
            var mine = _prepared.Forecasts.FirstOrDefault(f => f.EntrantIndex == _prepared.PlayerIndex);
            string strong = mine?.Strength != null ? $"　得意 <color={UiKit.HexGood}><b>{EntryForecast.AffinityLabel(mine.Strength.Value)}</b></color>" : string.Empty;
            string weak = mine?.Weakness != null ? $"　苦手 <color={UiKit.HexBad}><b>{EntryForecast.AffinityLabel(mine.Weakness.Value)}</b></color>" : string.Empty;
            _player.text = $"<size=38><b>{c.Name}</b></size>\n{GrowthProfile.Label(c.PhaseOn(Services.Session.Day))}期　{WoundLabel(c.Durability, c.MaxDurability)}"
                + $"\n適性: 激流 {UiKit.Rank(c.Affinities[AffinityType.Rapid], b)}　渦 {UiKit.Rank(c.Affinities[AffinityType.Whirlpool], b)}　狭所 {UiKit.Rank(c.Affinities[AffinityType.Narrow], b)}"
                + (strong.Length + weak.Length > 0 ? $"\nこの川では{strong}{weak}" : string.Empty);
            // 色の札の上に載せるので、色なしの文字にする（RiskLabel は色付き）
            _riskText.text = $"<b>{risk.Label}</b>";
            _riskTag.color = RiskColor(risk.Level);
            if (_riskIcon != null) _riskIcon.sprite = UiSprites.Risk((int)risk.Level);
            _narrator.text = $"「{EntryForecast.NarratorComment(_prepared.Forecasts, request, _prepared.PlayerIndex)}」";

            for (int i = 0; i < request.Entrants.Count; i++)
            {
                BuildEntrantRow(i, request.Entrants[i], _prepared.Forecasts.FirstOrDefault(f => f.EntrantIndex == i), b);
            }

            Tutorial.ShowOnce(Ui, "entry");
        }

        private void BuildEntrantRow(int index, RaceEntrant e, EntrantForecast forecast, NagaRace.Domain.Balance.BalanceConfig b)
        {
            Color fill = e.IsPlayer ? new Color32(0xFF, 0xEE, 0xCC, 0xFF) : index % 2 == 0 ? new Color32(0xF3, 0xF8, 0xF4, 0xFF) : new Color32(0xFF, 0xFF, 0xFF, 0x00);
            var bg = UiKit.Panel($"Entrant{index}", _entrants, fill);
            var element = bg.gameObject.AddComponent<LayoutElement>();
            element.preferredHeight = 62;
            element.minHeight = 62;
            var row = UiKit.HStack("Row", bg.transform, 12, 62);
            UiKit.Stretch(row, 8, 0, 8, 0);
            var number = UiKit.Text("Gate", row, $"<b>{index + 1}</b>", 24, TextAnchor.MiddleCenter, UiKit.SubText);
            number.gameObject.AddComponent<LayoutElement>().preferredWidth = 34;
            UiKit.LeafIcon(row, e.SpeciesId, 54, e.Id);
            string name = e.IsPlayer ? $"<color={UiKit.HexHighlight}><b>{e.Name}</b></color>" : $"<b>{e.Name}</b>";
            Column(row, $"{name}　<size=22>{HomeScreen.SpeciesName(e.SpeciesId)}</size>", 26, UiKit.TextColor, TextAnchor.MiddleLeft, 0, true);
            var mark = forecast?.Mark ?? ForecastMark.None;
            Column(row, $"<b>{EntryForecast.MarkSymbol(mark)}</b>", 36, MarkColor(mark), TextAnchor.MiddleCenter, 70);
            bool hasStrength = forecast?.Strength != null;
            Column(row, hasStrength ? $"<b>{EntryForecast.AffinityLabel(forecast.Strength.Value)}</b>" : "―", 23,
                hasStrength ? (Color)new Color32(0x2F, 0x9E, 0x4F, 0xFF) : (Color)new Color32(0xB8, 0xC6, 0xBE, 0xFF), TextAnchor.MiddleCenter, 190);
            Column(row, $"<b>{UiKit.Rank(e.Stats.FlowSpeed, b)}</b>", 26, UiKit.SubText, TextAnchor.MiddleCenter, 80);
        }

        public static Color MarkColor(ForecastMark mark)
        {
            switch (mark)
            {
                case ForecastMark.Favorite: return new Color32(0xD9, 0x44, 0x2B, 0xFF);
                case ForecastMark.Rival: return new Color32(0x3F, 0x72, 0xC4, 0xFF);
                case ForecastMark.Outsider: return new Color32(0xE0, 0x76, 0x1A, 0xFF);
                default: return UiKit.SubText;
            }
        }

        private void RefreshStyleButtons(AiStyle selected)
        {
            for (int i = 0; i < Styles.Length; i++)
            {
                bool on = Styles[i] == selected;
                UiKit.SetButtonLabel(_styleButtons[i], on ? $"✓ {StyleLabel(Styles[i])}" : StyleLabel(Styles[i]));
                UiKit.SetButtonColor(_styleButtons[i], on ? UiKit.Accent : UiKit.Muted);
            }

            _styleDesc.text = $"<b>{StyleLabel(selected)}</b>: {EntryForecast.StyleSummary(selected)}";
        }

        /// <summary>調子の表情（絶好調 = わくわく … 絶不調 = しょんぼり）。</summary>
        public static NagaRace.Presentation.Characters.FaceExpression ConditionFace(Condition condition)
        {
            switch (condition)
            {
                case Condition.Excellent: return NagaRace.Presentation.Characters.FaceExpression.Excited;
                case Condition.Good: return NagaRace.Presentation.Characters.FaceExpression.Smug;
                case Condition.Poor: return NagaRace.Presentation.Characters.FaceExpression.Tired;
                case Condition.Terrible: return NagaRace.Presentation.Characters.FaceExpression.Sad;
                default: return NagaRace.Presentation.Characters.FaceExpression.Normal;
            }
        }

        /// <summary>傷みの段階（Q-10。耐久の帯 70 / 40 / 20 / 10）。</summary>
        public static DamageStage WoundStage(int durability, int maxDurability)
        {
            var balance = GameServices.Instance?.Balance;
            if (balance != null)
            {
                // レース中と同じ帯（耐久の値そのもの）で決める（嘘をつかない: 03 §1）
                return DamageStages.Of(durability, balance.Durability);
            }

            double r = durability / (double)System.Math.Max(1, maxDurability);
            return r >= 0.7 ? DamageStage.Healthy : r >= 0.4 ? DamageStage.Scratched : r >= 0.2 ? DamageStage.Damaged : r >= 0.1 ? DamageStage.Battered : DamageStage.Critical;
        }

        /// <summary>傷みの段階名（色つき）。</summary>
        public static string WoundLabel(int durability, int maxDurability)
        {
            var stage = WoundStage(durability, maxDurability);
            string label = DamageStages.Label(stage);
            switch (stage)
            {
                case DamageStage.Damaged: return $"<color=#e07a1f>{label}</color>";
                case DamageStage.Battered: return $"<color=#d9442b>{label}</color>";
                case DamageStage.Critical: return $"<color=#a02020>{label}</color>";
                default: return label;
            }
        }

        private static Color RiskColor(NagaRace.Domain.Race.RiskLevel level)
        {
            switch (level)
            {
                case NagaRace.Domain.Race.RiskLevel.Safe: return UiKit.Accent;
                case NagaRace.Domain.Race.RiskLevel.Caution: return UiKit.Warning;
                case NagaRace.Domain.Race.RiskLevel.Danger: return UiKit.Danger;
                default: return new Color(0.55f, 0.1f, 0.12f);
            }
        }

        private void NextCharacter()
        {
            var active = Services.Session.Roster.Active;
            if (active.Count == 0) return;
            int index = active.ToList().IndexOf(Ui.SelectedCharacter);
            Services.Settings.SelectedCharacterId = active[(index + 1) % active.Count].Id;
            OnShow();
        }

        /// <summary>AI作戦を選ぶ（前回の設定として記憶する: 03 §6）。</summary>
        public void SelectStyle(AiStyle style)
        {
            Services.Settings.PlayerAiStyle = style;
            OnShow();
        }

        private void ToggleAuto()
        {
            Services.Settings.AutoFurnace = !Services.Settings.AutoFurnace;
            OnShow();
        }

        private void ToggleSteer()
        {
            Services.Settings.ManualSteer = !Services.Settings.ManualSteer;
            OnShow();
        }

        /// <summary>大会の格による流れの速さの呼び名。</summary>
        public static string FlowSpeedLabel(double multiplier)
        {
            if (multiplier < 0.95) return "ゆるやか";
            if (multiplier < 1.02) return "ふつう";
            if (multiplier < 1.08) return "速い";
            return "とても速い";
        }

        public void Enter()
        {
            if (_prepared == null) return;
            if (_prepared.Risk.LostPossible)
            {
                Ui.Confirm($"危険度「{_prepared.Risk.Label}」\nこのレースではロストの可能性があります。出走しますか？", Go, "出走する", danger: true);
                return;
            }

            Go();
        }

        private void Go()
        {
            Services.PendingRace = _prepared;
            Services.SaveNow();
            Services.Log("race_start", ("tournament", _prepared.Tournament.Id), ("grade", _prepared.Tournament.Grade), ("character", _prepared.CharacterId),
                ("risk", _prepared.Risk.Level.ToString()), ("autoFurnace", Services.Settings.AutoFurnace), ("manualSteer", Services.Settings.ManualSteer), ("aiStyle", Services.Settings.PlayerAiStyle.ToString()));
            SceneFader.LoadScene("Race");
        }

        public static string StyleLabel(AiStyle style)
        {
            switch (style)
            {
                case AiStyle.Safe: return "安全";
                case AiStyle.Aggressive: return "攻める";
                default: return "標準";
            }
        }
    }

    /// <summary>
    /// SC-10 Race Result（03 §8）。ロスト時の演出は Race シーン側で済ませてから来る。
    /// 【16 U-10】1画面にまとめ、着順 → タイムと着差 → 語り手 → 賞金（数え上げ）→ 様子の変化 → 着順表 の順に出す。
    /// 着順表には出走前の印を並べ、予想と結果の違いが分かるようにする。
    /// </summary>
    public sealed class ResultScreen : UiScreen
    {
        /// <summary>
        /// 【v1.2/Q-7】寿命が縮んだときの語り手のひとこと（02 §6.3）。縮んでいなければ null。
        /// 日数は出さず、縮んだ量と固定で対応させる（嘘をつかない。13 v1.2）。
        /// </summary>
        public static string LifespanLine(int lostDays, bool byOverflow)
        {
            if (lostDays <= 0) return null;
            string line;
            if (lostDays >= 4) line = byOverflow ? "「炉を回しすぎた…。この子の晩年は、ずいぶん短くなってしまった」" : "「大きな無理をさせた。この子の晩年は、ずいぶん短くなってしまった」";
            else if (lostDays >= 2) line = byOverflow ? "「OVER FLOW で、いのちを削ってしまったね。晩年が短くなった」" : "「無理がたたって、晩年が少し短くなった」";
            else line = byOverflow ? "「少しだけ、いのちを削った。晩年がほんの少し短くなった」" : "「疲れたまま走らせた分、晩年がほんの少し短くなった」";
            return $"<color=#b5651d>{line}</color>";
        }

        private RevealSequence _reveal;
        private RaceDayOutcome _outcome;
        private Text _tournament;
        private RectTransform _placeBlock;
        private Image _laurel;
        private Text _place;
        private Image _icon;
        /// <summary>走った子（3D）を映す枠。後ろの 3D の池で、結果に合わせた顔と動きを見せる。</summary>
        private RectTransform _stageWindow;
        private Text _nameTime;
        private Text _margin;
        /// <summary>名前・タイム・着差のカード（3D の上でも読めるように板に載せる）。</summary>
        private RectTransform _runnerCard;
        private RectTransform _nextCard;
        private RectTransform _narratorCard;
        private Text _narrator;
        private RectTransform _gainsCard;
        private Text _prize;
        private Text _gainsDetail;
        private RectTransform _conditionCard;
        private Image _woundBefore;
        private Image _woundAfter;
        private Text _woundText;
        private Text _conditionDetail;
        private RectTransform _standingsCard;
        private RectTransform _standingsLeft;
        private RectTransform _standingsRight;
        private Text _next;

        public ResultScreen(MainUi ui) : base(ui)
        {
        }

        public override string Title => "リザルト";
        /// <summary>【2026-11-27】3D の池を見せる（走った子の顔見せ）。文字は札とカードに載せる。</summary>
        public override bool ShowBackground => false;
        public override bool ShowBack => false;

        protected override void OnBuild(RectTransform root)
        {
            _reveal = root.gameObject.AddComponent<RevealSequence>();

            // 左: 着順・名前・タイム・着差・語り手
            var left = UiKit.VStack("Left", root, 10);
            left.anchorMin = new Vector2(0, 0);
            left.anchorMax = new Vector2(0.36f, 1);
            left.offsetMin = new Vector2(0, 110);
            left.offsetMax = new Vector2(-14, 0);
            left.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.UpperCenter;
            // 【2026-11-27】大会名は藍の見出しの札。後ろは 3D の池（走った子が結果に合わせた顔をする）
            _tournament = UiKit.TitleStrip(left, string.Empty, null, null, 32, 56);

            _placeBlock = UiKit.Rect("Place", left);
            var placeLayout = _placeBlock.gameObject.AddComponent<LayoutElement>();
            placeLayout.preferredHeight = 330;
            placeLayout.minHeight = 330;
            _laurel = UiKit.Rect("Laurel", _placeBlock).gameObject.AddComponent<Image>();
            _laurel.rectTransform.anchorMin = _laurel.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            _laurel.rectTransform.sizeDelta = new Vector2(330, 330);
            // 【2026-11-27】月桂樹と着順は左に寄せ、右に走った子（3D）を立たせる
            _laurel.rectTransform.anchoredPosition = new Vector2(-110f, 0f);
            _laurel.sprite = UiSprites.Laurel != null ? UiSprites.Laurel : UiSprites.Ring;
            _laurel.preserveAspect = true;
            _laurel.raycastTarget = false;
            _place = UiKit.Text("Rank", _placeBlock, string.Empty, 150, TextAnchor.MiddleCenter);
            UiKit.Stretch(_place.rectTransform, -220, 0, 0, 30);
            var outline = _place.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.3f, 0.18f, 0.02f, 0.85f);
            outline.effectDistance = new Vector2(3f, -3f);
            _place.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(0f, -6f);

            // 着順の右下に、走った子。【2026-11-27】顔だけの絵はやめ、3D のキャラそのものが結果に合わせた顔をする
            // （3D が出せないとき＝テストなどは、全身のアイコン）
            var portrait = UiKit.Rect("Portrait", _placeBlock);
            portrait.anchorMin = portrait.anchorMax = new Vector2(0.5f, 0f);
            portrait.anchoredPosition = new Vector2(190, 70);
            portrait.sizeDelta = new Vector2(150, 150);
            _icon = UiKit.LeafIcon(portrait, null, 150);
            UiKit.Stretch(_icon.rectTransform);
            _stageWindow = UiKit.Rect("StageWindow", _placeBlock);
            _stageWindow.anchorMin = _stageWindow.anchorMax = new Vector2(0.5f, 0f);
            _stageWindow.anchoredPosition = new Vector2(205, 120);
            _stageWindow.sizeDelta = new Vector2(240, 240);

            _runnerCard = UiKit.CardBox("Runner", left, null, 16, 2);
            _nameTime = UiKit.Label(_runnerCard, string.Empty, 34, UiKit.TextColor, TextAnchor.UpperCenter);
            _margin = UiKit.Label(_runnerCard, string.Empty, 26, UiKit.SubText, TextAnchor.UpperCenter);
            _narratorCard = UiKit.CardBox("Narrator", left, new Color32(0xEC, 0xF5, 0xF8, 0xFF), 20, 4);
            UiKit.Label(_narratorCard, "<b>語り手</b>", 20, new Color32(0x3F, 0x72, 0xC4, 0xFF));
            _narrator = UiKit.Label(_narratorCard, string.Empty, 27, new Color32(0x2F, 0x5F, 0x73, 0xFF));

            // 右: 獲得と様子（横並び）・着順表
            var right = UiKit.VStack("Right", root, 16);
            right.anchorMin = new Vector2(0.36f, 0);
            right.anchorMax = new Vector2(1, 1);
            right.offsetMin = new Vector2(14, 110);
            right.offsetMax = Vector2.zero;
            var cards = UiKit.HStack("Cards", right, 16, 270);
            cards.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = true;
            cards.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.UpperLeft;

            _gainsCard = UiKit.CardBox("Gains", cards, null, 22, 6);
            UiKit.TitleStrip(_gainsCard, "獲得", null, null, 26, 46);
            var prizeRow = UiKit.HStack("Prize", _gainsCard, 12, 72);
            var koishi = UiKit.Rect("Koishi", prizeRow).gameObject.AddComponent<Image>();
            koishi.sprite = UiSprites.Koishi != null ? UiSprites.Koishi : UiSprites.Circle;
            koishi.color = UiSprites.Koishi != null ? Color.white : new Color(0.75f, 0.72f, 0.65f);
            koishi.preserveAspect = true;
            koishi.raycastTarget = false;
            var koishiLayout = koishi.gameObject.AddComponent<LayoutElement>();
            koishiLayout.preferredWidth = 64;
            koishiLayout.minWidth = 64;
            _prize = UiKit.Text("Value", prizeRow, string.Empty, 50, TextAnchor.MiddleLeft, new Color32(0xB0, 0x6A, 0x10, 0xFF));
            _prize.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            _gainsDetail = UiKit.Label(_gainsCard, string.Empty, 24);

            _conditionCard = UiKit.CardBox("Condition", cards, null, 22, 6);
            UiKit.TitleStrip(_conditionCard, "葉っぱの様子", null, null, 26, 46);
            var woundRow = UiKit.HStack("Wound", _conditionCard, 10, 64);
            _woundBefore = WoundIcon(woundRow);
            UiKit.Text("Arrow", woundRow, "→", 32, TextAnchor.MiddleCenter, UiKit.SubText).gameObject.AddComponent<LayoutElement>().preferredWidth = 40;
            _woundAfter = WoundIcon(woundRow);
            _woundText = UiKit.Text("Label", woundRow, string.Empty, 28);
            _woundText.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            _conditionDetail = UiKit.Label(_conditionCard, string.Empty, 23);
            // 横並びの2枚は高さをそろえる（中身の高さに合わせず、行の高さいっぱいにする）
            _gainsCard.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.Unconstrained;
            _conditionCard.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.Unconstrained;

            _standingsCard = UiKit.CardBox("Standings", right, null, 20, 6);
            UiKit.TitleStrip(_standingsCard, "着順", "印は出走前の予想", null, 26, 46);
            var columns = UiKit.HStack("Columns", _standingsCard, 24, 4 * 54 + 3 * 2);
            columns.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = true;
            _standingsLeft = UiKit.VStack("Left", columns, 2);
            _standingsRight = UiKit.VStack("Right", columns, 2);
            _nextCard = UiKit.CardBox("Next", right, null, 14, 0);
            _next = UiKit.Label(_nextCard, string.Empty, 26, new Color32(0xE0, 0x76, 0x1A, 0xFF), TextAnchor.UpperCenter);

            var button = UiKit.Button(root, "ホームへ", () => Ui.ShowRoot<HomeScreen>(), UiKit.Accent, 360, 90, 36);
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0);
            rect.pivot = new Vector2(0.5f, 0);
            rect.anchoredPosition = new Vector2(0, 8);
            rect.sizeDelta = new Vector2(360, 90);
        }

        private static Image WoundIcon(Transform row)
        {
            var image = UiKit.Rect("WoundIcon", row).gameObject.AddComponent<Image>();
            image.preserveAspect = true;
            image.raycastTarget = false;
            var layout = image.gameObject.AddComponent<LayoutElement>();
            layout.preferredWidth = 60;
            layout.minWidth = 60;
            return image;
        }

        private static void SetWound(Image image, DamageStage stage)
        {
            var sprite = UiSprites.Wound((int)stage);
            image.enabled = sprite != null;
            image.sprite = sprite;
        }

        public override void OnShow()
        {
            // 表示したあと LastOutcome は消される（AppBootstrap）ので、出し直しても同じ結果を見せられるよう覚えておく
            if (Services.LastOutcome != null) _outcome = Services.LastOutcome;
            var o = _outcome;
            _reveal.Clear();
            UiKit.Clear(_standingsLeft);
            UiKit.Clear(_standingsRight);
            if (o == null)
            {
                _tournament.text = "結果がありません";
                _placeBlock.gameObject.SetActive(false);
                _narratorCard.gameObject.SetActive(false);
                _place.text = string.Empty;
                _nameTime.text = _margin.text = _narrator.text = _prize.text = _gainsDetail.text = _woundText.text = _conditionDetail.text = _next.text = string.Empty;
                return;
            }

            _placeBlock.gameObject.SetActive(true);
            var a = o.Aftermath;
            var character = Services.Session.Roster.Find(o.Placing.EntrantId);
            string name = character?.Name ?? o.Standings.FirstOrDefault(s => s.IsPlayer)?.Name ?? "この子";
            _tournament.text = $"{o.Tournament.Name}　<size=24>{o.Tournament.GradeLabel}</size>";

            // 着順（1着は金・2着は銀・3着は銅。03 §7 リザルト）
            bool finished = o.Placing.Finished && !o.Lost && !o.Placing.PulledOut && !o.Placing.Retired;
            int rank = o.Placing.Rank;
            _laurel.color = !finished ? new Color(0.7f, 0.74f, 0.72f, 0.6f) : rank == 1 ? new Color(1f, 0.82f, 0.25f) : rank == 2 ? new Color(0.8f, 0.85f, 0.9f) : rank == 3 ? new Color(0.88f, 0.6f, 0.38f) : new Color(0.55f, 0.8f, 0.5f);
            if (o.Lost) _place.text = "<size=96><color=#3f72c4><b>LOST</b></color></size>";
            else if (o.Placing.PulledOut) _place.text = "<size=76><b>競走中止</b></size>";
            else if (o.Placing.Retired) _place.text = "<size=80><b>リタイア</b></size>";
            else _place.text = $"<b>{rank}</b><size=60><b>着</b></size>";
            _place.color = !finished ? UiKit.TextColor : rank == 1 ? new Color(1f, 0.86f, 0.2f) : rank == 2 ? new Color(0.92f, 0.94f, 0.97f) : rank == 3 ? new Color(0.95f, 0.62f, 0.32f) : Color.white;
            if (character != null)
            {
                UiKit.ApplyCharacterIcon(_icon, character.SpeciesId, character.Id);
            }

            ShowRunner(character, o);

            _nameTime.text = finished ? $"<b>{name}</b>　{o.Placing.FormatTime()}" : $"<b>{name}</b>";
            _margin.text = MarginText(o, finished);

            // 語り手: 引き上げはねぎらい、それ以外は着順と予想から
            string comment = o.Placing.PulledOut ? "よく止めたね。この子はまた走れる"
                : o.Lost ? "……この子のことは、ずっと忘れない"
                : o.Placing.Retired ? "最後まで走らせてあげられなかった。まずは休ませよう"
                : EntryForecast.ResultComment(rank, finished, o.ForecastRank, o.MarginSeconds);
            _narrator.text = comment != null ? $"「{comment}」" : string.Empty;
            _narratorCard.gameObject.SetActive(comment != null);

            // 獲得: 【Q-33・Q-34】賞金は葉っぱの獲得賞金と所持金の両方に入る
            var gains = new StringBuilder();
            if (o.Prize > 0) gains.AppendLine($"獲得賞金の合計 <b>{o.EarnedPrizeAfter:N0}</b>コイシ");
            else gains.AppendLine($"<color={UiKit.HexMuted}>賞金はなし</color>");
            if (o.Won) gains.AppendLine($"<color={UiKit.HexHighlight}><b>優勝！</b></color>");
            if (o.Promoted) gains.AppendLine($"<color={UiKit.HexHighlight}><b>{NagaRace.Domain.Tournament.Grades.Label(o.PromotedGrade)}に出られるようになった！</b></color>");
            foreach (var tree in o.UnlockedFamousTrees) gains.AppendLine($"<color=#8a6d1f><b>名木「{tree}」を借りられるようになった！</b></color>");
            _gainsDetail.text = gains.ToString().TrimEnd();
            _prize.text = o.Prize > 0 ? "+0" : "0";

            // 様子: 耐久・疲労は数値で出さない（Q-10, Q-22）。傷みの段階と語り手のひとことで伝える
            var before = EntryScreen.WoundStage(a.DurabilityBefore, a.MaxDurabilityBefore);
            var after = EntryScreen.WoundStage(a.DurabilityAfter, a.MaxDurabilityAfter);
            SetWound(_woundBefore, before);
            SetWound(_woundAfter, after);
            _woundText.text = before == after ? $"<b>{EntryScreen.WoundLabel(a.DurabilityAfter, a.MaxDurabilityAfter)}</b>のまま" : $"<b>{EntryScreen.WoundLabel(a.DurabilityAfter, a.MaxDurabilityAfter)}</b>に";
            var detail = new StringBuilder();
            if (a.Injured) detail.AppendLine($"<color={UiKit.HexBad}><b>大怪我（傷が残った）</b></color>");
            // 疲れは段階名で出さず、語り手のひとことで伝える（Q-22, 16 U-03）
            var fatigueLine = NarratorLines.FatigueChanged(a.FatigueBefore, a.FatigueAfter, name);
            if (fatigueLine != null) detail.AppendLine($"「{fatigueLine.Text}」");
            if (a.FurnaceDurabilityLoss > 0) detail.AppendLine($"<color={UiKit.HexWarn}>炉が少し傷んだ（炉耐久 -{a.FurnaceDurabilityLoss}）</color>");
            if (o.Placing.MaxFurnaceSeconds > 0) detail.AppendLine($"葉脈炉 最長 {o.Placing.MaxFurnaceSeconds:0.0}秒");
            // 【v1.2/Q-7】寿命が縮んだときは語り手が必ず伝える（日数は出さない。02 §6.3）
            string lifespan = LifespanLine(a.LifespanLostDays, a.LifespanLostByOverflow);
            if (lifespan != null) detail.AppendLine(lifespan);
            if (o.Fallen) detail.AppendLine("<color=#b5651d><b>レースを終えた夜、いのちを走りきって静かに散った</b></color>");
            if (o.ParentTree != null) detail.AppendLine($"「{o.ParentTree.Name}」が親木園に加わった");
            _conditionDetail.text = detail.ToString().TrimEnd();

            // 着順表（2列 × 4行。印つき）
            for (int i = 0; i < o.Standings.Count; i++)
            {
                BuildStandingRow(i < 4 ? _standingsLeft : _standingsRight, o.Standings[i]);
            }

            var next = Guide.Next(Ui);
            _next.text = $"次にやること: <b>{next.Title}</b>";

            // 順に出す（ぽんと着順 → 名前・着差 → 語り手 → 賞金を数え上げ → 様子 → 着順表）
            _reveal.Add(_placeBlock, 0.05f, 1.35f);
            _reveal.Add(_tournament.transform.parent, 0f, 1f);
            _reveal.Add(_runnerCard, 0.45f);
            _reveal.Add(_narratorCard, 0.85f);
            _reveal.Add(_gainsCard, 1.1f);
            if (o.Prize > 0) _reveal.AddCount(_prize, o.Prize, "+{0}", 1.25f);
            _reveal.Add(_conditionCard, 1.5f);
            _reveal.Add(_standingsCard, 1.8f);
            _reveal.Add(_nextCard, 2.1f, 1f);
            _reveal.Play();
            Tutorial.ShowOnce(Ui, "result");
        }

        /// <summary>演出を飛ばして最後の状態にする（テスト・スクショ用）。</summary>
        public void FinishReveal()
        {
            _reveal.Finish();
        }

        /// <summary>走った子を 3D で池のほとりに出し、結果に合わせた顔と動きをさせる。出せないときは全身のアイコン。</summary>
        private void ShowRunner(NagaRace.Domain.Characters.CharacterState character, RaceDayOutcome o)
        {
            bool live = character != null && !o.Lost && !o.Fallen && Ui.Stage != null;
            _icon.gameObject.SetActive(character != null && !live);
            _stageWindow.gameObject.SetActive(live);
            if (!live) return;
            var performer = Ui.Stage.ShowTraining(character, _stageWindow);
            performer.ShowFeeling(ResultFace(o), ResultReaction(o));
        }

        private static TrainingReaction ResultReaction(RaceDayOutcome o)
        {
            if (o.Placing.PulledOut || o.Placing.Retired) return TrainingReaction.Tired;
            if (o.Aftermath.Injured) return TrainingReaction.Hurt;
            if (o.Placing.Rank <= 3) return TrainingReaction.Grew;
            if (o.Placing.Rank >= 6) return TrainingReaction.NoGain;
            return TrainingReaction.None;
        }

        private static NagaRace.Presentation.Characters.FaceExpression ResultFace(RaceDayOutcome o)
        {
            if (o.Placing.PulledOut || o.Placing.Retired) return NagaRace.Presentation.Characters.FaceExpression.Tired;
            if (o.Aftermath.Injured) return NagaRace.Presentation.Characters.FaceExpression.Hurt;
            if (o.Won) return NagaRace.Presentation.Characters.FaceExpression.Joy;
            if (o.Placing.Rank <= 3) return NagaRace.Presentation.Characters.FaceExpression.Excited;
            if (o.Placing.Rank >= 6) return NagaRace.Presentation.Characters.FaceExpression.Sad;
            return NagaRace.Presentation.Characters.FaceExpression.Normal;
        }

        private static string MarginText(RaceDayOutcome o, bool finished)
        {
            if (!finished) return string.Empty;
            if (o.Placing.Rank == 1)
            {
                return o.MarginSeconds > 0 ? $"2着に <b>{o.MarginSeconds:0.00}秒</b> の差をつけた" : string.Empty;
            }

            return $"1着まで <b>{o.MarginSeconds:0.00}秒</b>";
        }

        private void BuildStandingRow(Transform parent, StandingRow s)
        {
            Color fill = s.IsPlayer ? new Color32(0xFF, 0xEE, 0xCC, 0xFF) : new Color32(0xF3, 0xF8, 0xF4, 0xFF);
            var bg = UiKit.Panel($"Rank{s.Rank}", parent, fill);
            var element = bg.gameObject.AddComponent<LayoutElement>();
            element.preferredHeight = 54;
            element.minHeight = 54;
            var row = UiKit.HStack("Row", bg.transform, 10, 54);
            UiKit.Stretch(row, 8, 0, 12, 0);
            var medal = s.Finished && s.Rank <= 3 ? UiSprites.Medal(s.Rank) : null;
            if (medal != null)
            {
                var image = UiKit.Rect("Medal", row).gameObject.AddComponent<Image>();
                image.sprite = medal;
                image.preserveAspect = true;
                image.raycastTarget = false;
                image.gameObject.AddComponent<LayoutElement>().preferredWidth = 44;
            }
            else
            {
                AddColumn(row, s.Finished ? $"<b>{s.Rank}</b>" : "―", 26, UiKit.SubText, TextAnchor.MiddleCenter, 44);
            }

            UiKit.LeafIcon(row, s.SpeciesId, 44, s.EntrantId);
            AddColumn(row, s.IsPlayer ? $"<color={UiKit.HexHighlight}><b>{s.Name}</b></color>" : $"<b>{s.Name}</b>", 24, UiKit.TextColor, TextAnchor.MiddleLeft, 0, true);
            AddColumn(row, $"<b>{EntryForecast.MarkSymbol(s.Mark)}</b>", 28, EntryScreen.MarkColor(s.Mark), TextAnchor.MiddleCenter, 40);
            AddColumn(row, s.TimeLabel, 22, UiKit.SubText, TextAnchor.MiddleRight, 130);
        }

        private static void AddColumn(Transform row, string text, int size, Color color, TextAnchor align, float width, bool flexible = false)
        {
            var t = UiKit.Text("Column", row, text, size, align, color);
            var layout = t.gameObject.AddComponent<LayoutElement>();
            if (flexible) layout.flexibleWidth = 1;
            else layout.preferredWidth = width;
        }
    }
}
