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

            // いま何をすればいいか
            var banner = UiKit.CardBox("Banner", _list, UiKit.CardHighlight, 18);
            if (day == session.Day)
            {
                UiKit.Label(banner, "<size=36><b>今日はレースの日！</b></size>\n出たい大会の「出走登録へ」を押しましょう。<color=#e0761a>★おすすめ</color> は今の実力で挑みやすい大会です。", 28);
            }
            else
            {
                UiKit.Label(banner, $"<size=36><b>次のレースの日まで あと{day - session.Day}日</b></size>\n今日は大会に出られません。それまでは育成で鍛えましょう。", 28);
                UiKit.Button(banner, "育成へ", () => Ui.Show<TrainingScreen>(), UiKit.Accent, 320, 76, 32);
            }
            for (int week = 0; week < 3; week++, day += b.Calendar.DaysPerWeek)
            {
                bool today = day == session.Day;
                var date = new GameDate(day, b.Calendar);
                UiKit.Label(_list, today ? $"<b>今日（{date.Label}）</b>" : $"<b>{date.Label}</b>（{day - session.Day}日後）", 32, today ? new Color32(0xE0, 0x76, 0x1A, 0xFF) : UiKit.TextColor);
                foreach (var offering in Services.RaceDay.Offerings(session, day, Ui.SelectedCharacter?.Id))
                {
                    BuildCard(offering, today);
                }
            }

            Tutorial.ShowOnce(Ui, "calendar");
        }

        private void BuildCard(TournamentOffering o, bool today)
        {
            var t = o.Tournament;
            var course = o.Course;
            var card = UiKit.CardBox($"Tournament {t.Id}", _list, o.Eligible ? UiKit.Card : new Color(0.92f, 0.93f, 0.93f, 0.95f));
            int danger = course.Segments.Max(s => s.Danger);
            bool recommended = today && t.Id == _recommendedId;
            UiKit.Label(card,
                $"<size=32><b>{t.Name}</b></size>　[{t.GradeLabel}]{(recommended ? "　<color=#e0761a><b>★おすすめ</b></color>" : string.Empty)}\n" +
                $"{course.Name}　{course.Distance:0}m　危険度 {new string('▲', danger)}　1着 <b>{t.Prize:N0}</b>コイシ" +
                (t.OncePerLife ? "　<color=#c0392b><b>一生に一度</b></color>" : string.Empty) +
                (o.Eligible ? string.Empty : $"\n<color=#8a9891>出走できません: {o.Reason}</color>"), 26);
            if (today && o.Eligible)
            {
                var buttons = UiKit.HStack("Buttons", card, 16, 64);
                var target = o;
                UiKit.Button(buttons, "出走登録へ", () =>
                {
                    Ui.Get<EntryScreen>().SetTournament(target.Tournament.Id);
                    Ui.Show<EntryScreen>();
                }, UiKit.Accent, 280, 60, 28);
            }
        }
    }

    /// <summary>
    /// SC-08 Race Entry。出走8体・自キャラの調子・適性・傷み・危険度・AI作戦（03 §6）。
    /// art_reference のレース前画面に寄せる: コースのカードとタグ・顔アイコンの出走表・大きな黄色の「レーススタート」。
    /// </summary>
    public sealed class EntryScreen : UiScreen
    {
        private string _tournamentId;
        private Text _title;
        private Text _course;
        private RectTransform _tags;
        private Image _playerIcon;
        private RawImage _playerFace;
        private Text _player;
        private Image _riskTag;
        /// <summary>危険度の盾のアイコン（UI 素材がなければ null）。</summary>
        private Image _riskIcon;
        private Text _riskText;
        private RectTransform _entrants;
        private Button _styleButton;
        private Button _autoButton;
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
            left.anchorMax = new Vector2(0.5f, 1);
            left.pivot = new Vector2(0, 1);
            left.offsetMin = new Vector2(0, left.offsetMin.y);
            left.offsetMax = new Vector2(-10, 0);
            _title = UiKit.Label(left, string.Empty, 46);
            _course = UiKit.Label(left, string.Empty, 26, UiKit.SubText);
            _tags = UiKit.HStack("Tags", left, 10, 40);
            UiKit.Panel("Line", left, UiKit.Line, rounded: false).gameObject.AddComponent<LayoutElement>().preferredHeight = 2;

            // 自キャラ（大きな顔アイコン＋様子）
            var player = UiKit.HStack("Player", left, 18, 150);
            _playerIcon = UiKit.LeafIcon(player, null, 140);
            // 調子は段階名を出さず、顔の表情で見せる（03 §6）
            _playerFace = UiKit.FacePortrait(player, 96);
            var playerText = UiKit.VStack("PlayerText", player, 6);
            playerText.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            _player = UiKit.Label(playerText, string.Empty, 27);
            var riskRow = UiKit.HStack("Risk", playerText, 10, 44);
            UiKit.Text("RiskLabel", riskRow, "<b>危険度</b>", 26).gameObject.AddComponent<LayoutElement>().preferredWidth = 100;
            _riskTag = UiKit.Tag(riskRow, "安全", UiKit.Accent, 26);
            _riskText = _riskTag.GetComponentInChildren<Text>();
            _riskIcon = UiKit.TagIcon(_riskTag, UiSprites.Risk(0), 38f);

            // 右: 出走表（顔アイコンつき）
            var right = UiKit.CardBox("Entrants", root, null, 22, 4);
            right.anchorMin = new Vector2(0.5f, 1);
            right.anchorMax = new Vector2(1, 1);
            right.pivot = new Vector2(0, 1);
            right.offsetMin = new Vector2(10, right.offsetMin.y);
            right.offsetMax = Vector2.zero;
            UiKit.Label(right, "<b>出走表</b>", 28);
            _entrants = UiKit.VStack("Rows", right, 2);

            var buttons = UiKit.HStack("Buttons", root, 20, 100);
            buttons.anchorMin = new Vector2(0, 0);
            buttons.anchorMax = new Vector2(1, 0);
            buttons.pivot = new Vector2(0.5f, 0);
            buttons.sizeDelta = new Vector2(0, 100);
            buttons.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleRight;
            UiKit.Button(buttons, "出走する子を変える", NextCharacter, UiKit.Muted, 300, 80, 28);
            _styleButton = UiKit.Button(buttons, "AI作戦", NextStyle, UiKit.Card, 280, 80, 28);
            _autoButton = UiKit.Button(buttons, "おまかせ炉", ToggleAuto, UiKit.Card, 280, 80, 28);
            UiKit.StartButton(buttons, "レーススタート", Enter);
        }

        public override void OnShow()
        {
            var c = Ui.SelectedCharacter;
            var settings = Services.Settings;
            UiKit.SetButtonLabel(_styleButton, $"AI作戦: {StyleLabel(settings.PlayerAiStyle)}");
            UiKit.SetButtonLabel(_autoButton, $"おまかせ炉: {(settings.AutoFurnace ? "ON" : "OFF")}");
            UiKit.Clear(_tags);
            UiKit.Clear(_entrants);
            if (c == null || _tournamentId == null)
            {
                _title.text = "出走できる葉っぱがいません";
                _course.text = string.Empty;
                _player.text = string.Empty;
                _prepared = null;
                return;
            }

            _prepared = Services.RaceDay.Prepare(Services.Session, _tournamentId, c.Id, settings.PlayerAiStyle, settings.AutoFurnace);
            var request = _prepared.Request;
            var b = Services.Balance;
            var risk = _prepared.Risk;
            _title.text = $"<b>{_prepared.Tournament.Name}</b>";
            _course.text = $"{request.Course.Name}　{request.Course.Distance:0}m";

            // コースの特徴のタグ
            UiKit.TagIcon(UiKit.Tag(_tags, $"天気 {WeatherForecast.WeatherLabel(request.Conditions.Weather)}", new Color(0.3f, 0.62f, 0.9f)), UiSprites.Weather((int)request.Conditions.Weather));
            UiKit.Tag(_tags, $"水量 {WeatherForecast.WaterLabel(request.Conditions.WaterLevel)}", new Color(0.24f, 0.55f, 0.75f));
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
            UiKit.SetFace(_playerFace, c.SpeciesId, c.Id, (int)ConditionFace(c.Condition));
            // 耐久・疲労は数値で出さない（Q-10, Q-22）。傷みの段階と様子の言葉で伝える
            _player.text = $"<size=38><b>{c.Name}</b></size>\n{GrowthProfile.Label(c.PhaseOn(Services.Session.Day))}期　{WoundLabel(c.Durability, c.MaxDurability)}"
                + $"\n適性: 激流 {UiKit.Rank(c.Affinities[AffinityType.Rapid], b)}　渦 {UiKit.Rank(c.Affinities[AffinityType.Whirlpool], b)}　狭所 {UiKit.Rank(c.Affinities[AffinityType.Narrow], b)}";
            _riskText.text = $"<b>{TrainingScreen.RiskLabel(risk.Level)}</b>";
            _riskTag.color = RiskColor(risk.Level);
            if (_riskIcon != null) _riskIcon.sprite = UiSprites.Risk((int)risk.Level);

            for (int i = 0; i < request.Entrants.Count; i++)
            {
                var e = request.Entrants[i];
                var row = UiKit.HStack($"Entrant{i}", _entrants, 12, 56);
                var number = UiKit.Text("Gate", row, $"<b>{i + 1}</b>", 24, TextAnchor.MiddleCenter, UiKit.SubText);
                number.gameObject.AddComponent<LayoutElement>().preferredWidth = 34;
                UiKit.LeafIcon(row, e.SpeciesId, 52, e.Id);
                string name = e.IsPlayer ? $"<color=#e0761a><b>{e.Name}</b></color>" : $"<b>{e.Name}</b>";
                var label = UiKit.Text("Name", row, $"{name}　<size=22>{HomeScreen.SpeciesName(e.SpeciesId)}</size>", 26);
                label.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
                var rank = UiKit.Text("Rank", row, $"流速 <b>{UiKit.Rank(e.Stats.FlowSpeed, b)}</b>", 24, TextAnchor.MiddleRight, UiKit.SubText);
                rank.gameObject.AddComponent<LayoutElement>().preferredWidth = 120;
            }

            Tutorial.ShowOnce(Ui, "entry");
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
        public static string WoundLabel(int durability, int maxDurability)
        {
            var balance = GameServices.Instance?.Balance;
            DamageStage stage;
            if (balance != null)
            {
                // レース中と同じ帯（耐久の値そのもの）で決める（嘘をつかない: 03 §1）
                stage = DamageStages.Of(durability, balance.Durability);
            }
            else
            {
                double r = durability / (double)System.Math.Max(1, maxDurability);
                stage = r >= 0.7 ? DamageStage.Healthy : r >= 0.4 ? DamageStage.Scratched : r >= 0.2 ? DamageStage.Damaged : r >= 0.1 ? DamageStage.Battered : DamageStage.Critical;
            }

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

        private void NextStyle()
        {
            Services.Settings.PlayerAiStyle = (AiStyle)(((int)Services.Settings.PlayerAiStyle + 1) % 3);
            OnShow();
        }

        private void ToggleAuto()
        {
            Services.Settings.AutoFurnace = !Services.Settings.AutoFurnace;
            OnShow();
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
                ("risk", _prepared.Risk.Level.ToString()), ("autoFurnace", Services.Settings.AutoFurnace), ("aiStyle", Services.Settings.PlayerAiStyle.ToString()));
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

    /// <summary>SC-10 Race Result（03 §8）。ロスト時の演出は Race シーン側で済ませてから来る。</summary>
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

        /// <summary>疲れの様子（Q-22: 数値は出さない）。</summary>
        public static string FatigueLabel(int fatigue)
        {
            if (fatigue < 30) return "元気";
            if (fatigue < 55) return "少し疲れた";
            if (fatigue < 75) return "<color=#e07a1f>疲れている</color>";
            return "<color=#d9442b>くたくた</color>";
        }

        private Text _text;
        private Text _next;

        public ResultScreen(MainUi ui) : base(ui)
        {
        }

        public override string Title => "リザルト";
        public override bool ShowBack => false;

        protected override void OnBuild(RectTransform root)
        {
            var card = UiKit.CardBox("Result", root);
            card.anchorMin = card.anchorMax = new Vector2(0.5f, 0.55f);
            card.sizeDelta = new Vector2(1100, 0);
            _text = UiKit.Label(card, string.Empty, 32, UiKit.TextColor, TextAnchor.UpperCenter);
            _next = UiKit.Label(card, string.Empty, 28, new Color32(0xE0, 0x76, 0x1A, 0xFF), TextAnchor.UpperCenter);

            var button = UiKit.Button(root, "ホームへ", () => Ui.ShowRoot<HomeScreen>(), UiKit.Accent, 360, 90, 36);
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0);
            rect.pivot = new Vector2(0.5f, 0);
            rect.anchoredPosition = new Vector2(0, 20);
            rect.sizeDelta = new Vector2(360, 90);
        }

        public override void OnShow()
        {
            var o = Services.LastOutcome;
            if (o == null)
            {
                _text.text = "結果がありません";
                return;
            }

            var a = o.Aftermath;
            var text = new StringBuilder();
            text.AppendLine($"<size=40><b>{o.Tournament.Name}</b></size>");
            if (o.Lost) text.AppendLine("<size=60><color=#3f72c4><b>LOST</b></color></size>");
            else if (o.Placing.PulledOut)
            {
                // 【Q-31】引き上げ: 着順・賞金なし。語り手は責めず、判断をねぎらう。調子が下がったことは表情で見せる
                text.AppendLine("<size=60><b>競走中止</b></size>");
                text.AppendLine("<color=#3f8f5a>「よく止めたね。この子はまた走れる」</color>");
            }
            else if (o.Placing.Retired) text.AppendLine("<size=60><b>リタイア</b></size>");
            else text.AppendLine($"<size=80><b>{o.Placing.Rank}</b></size><size=40>着</size>　{o.Placing.FormatTime()}");
            if (o.Won) text.AppendLine("<color=#e0761a><b>優勝！</b></color>");
            // 【Q-33・Q-34】賞金は葉っぱの獲得賞金と所持金の両方に入る
            if (o.Prize > 0) text.AppendLine($"賞金 <b>+{o.Prize:N0}</b>コイシ　（獲得賞金 {o.EarnedPrizeAfter:N0}コイシ）");
            if (o.Promoted) text.AppendLine($"<color=#e0761a><b>{NagaRace.Domain.Tournament.Grades.Label(o.PromotedGrade)}に出られるようになった！</b></color>");
            foreach (var name in o.UnlockedFamousTrees) text.AppendLine($"<color=#8a6d1f><b>名木「{name}」を借りられるようになった！</b></color>");
            text.AppendLine();
            // 耐久・疲労は数値で出さない（Q-10, Q-22）。傷みの段階と様子の言葉で伝える
            text.AppendLine($"葉っぱの様子 {EntryScreen.WoundLabel(a.DurabilityBefore, a.MaxDurabilityBefore)} → {EntryScreen.WoundLabel(a.DurabilityAfter, a.MaxDurabilityAfter)}"
                + (a.Injured ? "　<color=#d9442b>大怪我（傷が残った）</color>" : string.Empty));
            text.AppendLine($"疲れ {FatigueLabel(a.FatigueBefore)} → {FatigueLabel(a.FatigueAfter)}");
            if (a.FurnaceDurabilityLoss > 0) text.AppendLine($"<color=#e07a1f>炉耐久 -{a.FurnaceDurabilityLoss}</color>");
            if (o.Placing.MaxFurnaceSeconds > 0) text.AppendLine($"葉脈炉 最長 {o.Placing.MaxFurnaceSeconds:0.0}秒");
            // 【v1.2/Q-7】寿命が縮んだときは語り手が必ず伝える（日数は出さない。02 §6.3）
            string lifespan = LifespanLine(a.LifespanLostDays, a.LifespanLostByOverflow);
            if (lifespan != null) text.AppendLine(lifespan);
            if (o.Fallen) text.AppendLine("\n<color=#b5651d><b>レースを終えた夜、いのちを走りきって静かに散った</b></color>");
            if (o.ParentTree != null) text.AppendLine($"\n「{o.ParentTree.Name}」が親木園に加わった");
            _text.text = text.ToString();
            var next = Guide.Next(Ui);
            _next.text = $"次にやること: <b>{next.Title}</b>";
            Tutorial.ShowOnce(Ui, "result");
        }
    }
}
