using System.Linq;
using System.Text;
using NagaRace.Application.Game;
using NagaRace.Domain.Characters;
using NagaRace.Presentation.App;
using UnityEngine;

namespace NagaRace.Presentation.Main
{
    /// <summary>SC-04 Character List（現役とアルバム）。</summary>
    public sealed class CharactersScreen : UiScreen
    {
        private RectTransform _list;

        public CharactersScreen(MainUi ui) : base(ui)
        {
        }

        public override string Title => "葉っぱ一覧";

        protected override void OnBuild(RectTransform root)
        {
            _list = UiKit.ScrollList("List", root, 16);
            UiKit.Stretch((RectTransform)_list.parent);
        }

        public override void OnShow()
        {
            UiKit.Clear(_list);
            var session = Services.Session;
            var b = Services.Balance;
            UiKit.Label(_list, "<b>現役</b>", 34);
            foreach (var c in session.Roster.Active)
            {
                bool selected = Ui.SelectedCharacter == c;
                var card = UiKit.CardBox($"Card {c.Id}", _list, selected ? UiKit.SpeciesTint(c.SpeciesId, 0.22f) : UiKit.Card);
                var head = UiKit.HStack("Head", card, 16, 70);
                UiKit.LeafIcon(head, c.SpeciesId, 66, c.Id);
                UiKit.Label(head, $"<size=36><b>{c.Name}</b></size>", 30, UiKit.TextColor, TextAnchor.MiddleLeft);
                UiKit.Label(card,
                    $"{(selected ? "<color=#e0761a><b>選択中</b></color>　" : string.Empty)}{HomeScreen.SpeciesName(c.SpeciesId)} / {c.Generation}世代 / {GrowthProfile.Label(c.PhaseOn(session.Day))}期\n" +
                    $"{EntryScreen.WoundLabel(c.Durability, c.MaxDurability)}　戦績 {c.Record.Starts}戦{c.Record.Wins}勝　流速 {UiKit.Rank(c.Stats.FlowSpeed, b)} 加速 {UiKit.Rank(c.Stats.Acceleration, b)}\n" +
                    // 調子・疲れは段階名で出さず、語り手のひとことで伝える（Q-22, 16 U-03）
                    $"<color=#4a6b7a>{NarratorLines.Home(c, session.Day, b).Text}</color>", 26);
                var buttons = UiKit.HStack("Buttons", card, 16, 64);
                var target = c;
                UiKit.Button(buttons, "この子を選ぶ", () => Select(target), UiKit.Accent, 260, 60, 26);
                UiKit.Button(buttons, "詳しく見る", () => ShowDetail(target), UiKit.Muted, 260, 60, 26);
            }

            UiKit.Label(_list, " ", 10);
            UiKit.Label(_list, $"<b>思い出アルバム</b>（{session.Roster.Album.Count}枚）", 34);
            foreach (var entry in session.Roster.Album.Reverse())
            {
                string status = entry.Status == CharacterStatus.Lost ? "<color=#3f72c4>ロスト</color>" : entry.Status == CharacterStatus.Fallen ? "<color=#b5651d>散った</color>" : "引退";
                var card = UiKit.CardBox($"Album {entry.Id}", _list, new Color(0.94f, 0.95f, 0.97f, 0.97f));
                UiKit.Label(card, $"<b>{entry.Name}</b>　{status}　{entry.Record.Starts}戦{entry.Record.Wins}勝（{entry.BornDay}日目〜{entry.EndedDay}日目）\n<color=#8a9891>{entry.Comment}</color>", 24);
            }
        }

        private void Select(CharacterState c)
        {
            Services.Settings.SelectedCharacterId = c.Id;
            Services.SaveNow();
            Ui.Toast($"{c.Name} を選びました");
            OnShow();
        }

        private void ShowDetail(CharacterState c)
        {
            Services.Settings.SelectedCharacterId = c.Id;
            Ui.Show<CharacterDetailScreen>();
        }
    }

    /// <summary>SC-05 Character Detail（能力・適性・葉脈炉・特性・戦績・系譜）。</summary>
    public sealed class CharacterDetailScreen : UiScreen
    {
        private UnityEngine.UI.Image _leftCard;
        private UnityEngine.UI.Image _icon;
        private UnityEngine.UI.Text _name;
        private UnityEngine.UI.Text _sub;
        private UnityEngine.UI.Text _narrator;
        private RectTransform _stats;
        private RectTransform _furnace;
        private RectTransform _affinities;
        private UnityEngine.UI.Text _profile;
        private RectTransform _record;
        private UnityEngine.UI.Text _history;

        public CharacterDetailScreen(MainUi ui) : base(ui)
        {
        }

        public override string Title => "葉っぱの詳細";

        /// <summary>縦に伸びる中身をスクロールで見せるカード（左右の列）。</summary>
        private static RectTransform ScrollCard(RectTransform root, string name, float fromX, float toX, float bottom, out UnityEngine.UI.Image card)
        {
            var box = UiKit.CardBox(name, root, null, 22, 0);
            box.GetComponent<UnityEngine.UI.ContentSizeFitter>().verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.Unconstrained;
            box.anchorMin = new Vector2(fromX, 0);
            box.anchorMax = new Vector2(toX, 1);
            box.offsetMin = new Vector2(fromX > 0 ? 10 : 0, bottom);
            box.offsetMax = new Vector2(toX < 1 ? -10 : 0, 0);
            card = box.GetComponent<UnityEngine.UI.Image>();
            var content = UiKit.ScrollList("Scroll", box, 10);
            content.parent.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().flexibleHeight = 1;
            return content;
        }

        protected override void OnBuild(RectTransform root)
        {
            // 左: 顔と名前・語り手・能力・葉脈炉
            var left = ScrollCard(root, "Left", 0f, 0.48f, 0f, out _leftCard);
            var head = UiKit.HStack("Head", left, 16, 160);
            _icon = UiKit.LeafIcon(head, null, 150);
            // 【2026-11-27】アイコンの横の顔だけの絵は出さない（顔が二重になるため。出走登録と同じ）
            var names = UiKit.VStack("Names", head, 2);
            names.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().flexibleWidth = 1;
            names.GetComponent<UnityEngine.UI.VerticalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
            _name = UiKit.Label(names, string.Empty, 50);
            _sub = UiKit.Label(names, string.Empty, 23, UiKit.SubText);

            var bubble = UiKit.CardBox("Narrator", left, new Color32(0xEC, 0xF5, 0xF8, 0xFF), 16, 2);
            UiKit.Label(bubble, "<b>語り手</b>", 20, new Color32(0x3F, 0x72, 0xC4, 0xFF));
            _narrator = UiKit.Label(bubble, string.Empty, 25, new Color32(0x2F, 0x5F, 0x73, 0xFF));

            UiKit.SectionLabel(left, "能力", 24, UiSprites.Icon("growth"));
            _stats = UiKit.VStack("Stats", left, 4);
            UiKit.SectionLabel(left, "葉脈炉", 24, UiSprites.ParameterIcon("furnace.output"));
            _furnace = UiKit.HStack("Furnace", left, 10, 48);

            // 右: 適性・この子のこと・戦績（下に「引退させる」）
            var right = ScrollCard(root, "Right", 0.48f, 1f, 96f, out _);
            UiKit.SectionLabel(right, "適性", 24, UiSprites.ParameterIcon("affinity.rapid"));
            _affinities = UiKit.VStack("Affinities", right, 6);
            UiKit.SectionLabel(right, "この子のこと", 24, UiSprites.Icon("narrator"));
            _profile = UiKit.Label(right, string.Empty, 25);
            UiKit.SectionLabel(right, "戦績", 24, UiSprites.Icon("race"));
            _record = UiKit.HStack("Record", right, 12, 96);
            _record.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>().childForceExpandWidth = true;
            _history = UiKit.Label(right, string.Empty, 24);

            var buttons = UiKit.HStack("Buttons", root, 20, 80);
            buttons.anchorMin = new Vector2(1, 0);
            buttons.anchorMax = new Vector2(1, 0);
            buttons.pivot = new Vector2(1, 0);
            buttons.sizeDelta = new Vector2(300, 80);
            UiKit.Button(buttons, "引退させる", AskRetire, UiKit.Warning, 280, 76, 30);
        }

        public override void OnShow()
        {
            UiKit.Clear(_stats);
            UiKit.Clear(_furnace);
            UiKit.Clear(_affinities);
            UiKit.Clear(_record);
            var c = Ui.SelectedCharacter;
            if (c == null)
            {
                _name.text = "現役の葉っぱがいません";
                _sub.text = _narrator.text = _profile.text = _history.text = string.Empty;
                return;
            }

            var b = Services.Balance;
            _leftCard.color = Color.Lerp(UiKit.Card, UiKit.SpeciesColor(c.SpeciesId), 0.1f);
            UiKit.ApplyCharacterIcon(_icon, c.SpeciesId, c.Id);
            var lineage = Services.Lineage.Load();
            var training = Services.Trainings.Load();
            int day = Services.Session.Day;
            var phase = c.PhaseOn(day);

            _name.text = $"<b>{c.Name}</b>";
            _sub.text = $"{HomeScreen.SpeciesName(c.SpeciesId)}　{c.Generation}世代　{GrowthProfile.Label(phase)}期（{GrowthProfile.Label(c.Growth.Type)}）\n生まれて{c.AgeDays(day)}日　様子 {EntryScreen.WoundLabel(c.Durability, c.MaxDurability)}";
            // 調子・疲れ・寿命は段階名で出さず、語り手のひとことで伝える（Q-22, 16 U-03）
            _narrator.text = $"「{NarratorLines.Home(c, day, b).Text}」";

            foreach (StatType t in System.Enum.GetValues(typeof(StatType)))
            {
                UiKit.StatRow(_stats, StatLabel(t), c.Stats[t], b, 44f, $"stats.{t}");
            }

            FurnaceChip("出力", c.Furnace.Output, b, "furnace.output");
            FurnaceChip("起動", c.Furnace.Startup, b, "furnace.startup");
            FurnaceChip("臨界", c.Furnace.CriticalDuration, b, "furnace.criticalDuration");
            FurnaceChip("冷却", c.Furnace.Cooling, b, "furnace.cooling");
            FurnaceChip("炉耐久", c.Furnace.Durability, b, "furnace.durability");

            AffinityRow(("激流", AffinityType.Rapid), ("渦", AffinityType.Whirlpool), ("狭所", AffinityType.Narrow), ("深水", AffinityType.Deep));
            AffinityRow(("短距離", AffinityType.Sprint), ("中距離", AffinityType.Middle), ("長距離", AffinityType.Long));

            var profile = new StringBuilder();
            profile.AppendLine($"{Key("性格")}{PersonalityLabel(c.Personality)}");
            profile.AppendLine(Key("体質") + (c.BodyTraits.Count > 0 ? string.Join("・", c.BodyTraits.Select(id => training.FindBodyTrait(id)?.Name ?? id)) : "まだわからない"));
            profile.AppendLine(Key("因子") + (c.Factors.Count > 0 ? string.Join("・", c.Factors.Select(f => $"{lineage.Factor(f.FactorId)?.Name ?? f.FactorId} Lv{f.Level}")) : "なし"));
            if (c.MutationId != null) profile.AppendLine($"{Key("特異葉")}<color=#e0761a>{lineage.Mutation(c.MutationId)?.Name ?? c.MutationId}</color>");
            profile.AppendLine($"{Key("見た目")}{NagaRace.Presentation.Characters.AppearanceText.Describe(c.Appearance, c.MutationId)}");
            if (!string.IsNullOrEmpty(c.LineageId))
            {
                // 内部の ID（line-kouen など）ではなく、名前（紅炎）を出す
                string lineageName = Services.Grafting.Pedigrees.LineageName(c.LineageId);
                profile.AppendLine($"{Key("葉統")}{(string.IsNullOrEmpty(lineageName) ? "不明" : lineageName)}");
            }
            // 【Q-21】系譜と、誕生時に成立した配合理論
            if (c.Pedigree != null && c.Pedigree.SideA[0] != null)
            {
                profile.AppendLine($"{Key("系譜")}<size=22>{NagaRace.Presentation.Characters.TheoryText.Summary(c.Pedigree)}</size>");
            }

            if (c.Theories.Count > 0)
            {
                profile.AppendLine(Key("配合") + string.Join("・", c.Theories.Select(NagaRace.Presentation.Characters.TheoryText.Name)));
            }

            // 【Q-22】伸びしろは数値で出さず、語り手が段階で伝える
            string potential = PotentialComment(c);
            if (potential != null) profile.AppendLine($"<color=#3f8f5a>{potential}</color>");
            _profile.text = profile.ToString().TrimEnd();

            RecordTile(c.Record.Starts.ToString(), "出走");
            RecordTile(c.Record.Wins.ToString(), "勝利");
            RecordTile(c.Record.Top3.ToString(), "3着内");
            RecordTile($"{c.Record.MaxFurnaceSeconds:0.0}", "炉 最長（秒）");

            var history = new StringBuilder();
            if (c.Record.Retirements > 0 || c.Record.PulledOuts > 0)
            {
                history.AppendLine($"<color={UiKit.HexMuted}>リタイア {c.Record.Retirements}回　競走中止 {c.Record.PulledOuts}回</color>");
            }

            foreach (var h in c.Record.History.Reverse().Take(5))
            {
                // 【16 U-14】コースIDではなくコース名で出す
                string place = h.Retired ? "<color=#d9442b>リタイア</color>" : h.Rank == 1 ? $"<color={UiKit.HexHighlight}><b>1着</b></color>" : $"<b>{h.Rank}着</b>";
                history.AppendLine($"{h.Day}日目　{CourseName(h.CourseId)}　{place}");
            }

            if (c.Record.History.Count == 0) history.AppendLine($"<color={UiKit.HexMuted}>まだレースに出ていない</color>");
            _history.text = history.ToString().TrimEnd();
            Tutorial.ShowOnce(Ui, "detail");
        }

        private static string Key(string label)
        {
            return $"<color={UiKit.HexMuted}>{label}</color>　";
        }

        private string CourseName(string courseId)
        {
            try
            {
                return Services.Courses.Get(courseId)?.Name ?? courseId;
            }
            catch (System.Exception)
            {
                // 古いセーブで消えたコースなど
                return courseId;
            }
        }

        private void FurnaceChip(string label, int value, NagaRace.Domain.Balance.BalanceConfig b, string parameterKey)
        {
            var pair = UiKit.HStack(label, _furnace, 6, 44);
            pair.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>().childForceExpandHeight = false;
            pair.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
            UiKit.IconImage(pair, UiSprites.ParameterIcon(parameterKey), 34);
            UiKit.Text("Label", pair, label, 23, TextAnchor.MiddleRight, UiKit.SubText).gameObject.AddComponent<UnityEngine.UI.LayoutElement>().preferredWidth = label.Length * 24f;
            UiKit.RankChip(pair, UiKit.Rank(value, b), 38);
        }

        private void AffinityRow(params (string label, AffinityType type)[] items)
        {
            var b = Services.Balance;
            var c = Ui.SelectedCharacter;
            var row = UiKit.HStack("Row", _affinities, 18, 46);
            row.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>().childForceExpandHeight = false;
            row.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
            foreach (var (label, type) in items)
            {
                // 川の適性（激流・渦・狭所・深水）はアイコンを付ける。距離はアイコンなし
                UiKit.IconImage(row, UiSprites.ParameterIcon($"affinity.{type}"), 36);
                var t = UiKit.Text("Label", row, label, 25, TextAnchor.MiddleRight, UiKit.TextColor);
                t.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().preferredWidth = label.Length * 26f + 4f;
                UiKit.RankChip(row, UiKit.Rank(c.Affinities[type], b), 40);
            }
        }

        private void RecordTile(string value, string label)
        {
            var tile = UiKit.CardBox(label, _record, new Color32(0xF4, 0xF0, 0xE2, 0xFF), 10, 0);
            UiKit.Label(tile, $"<b>{value}</b>", 40, UiKit.Forest, TextAnchor.UpperCenter);
            UiKit.Label(tile, label, 20, UiKit.SubText, TextAnchor.UpperCenter);
        }

        private void AskRetire()
        {
            var c = Ui.SelectedCharacter;
            if (c == null) return;
            Ui.Confirm($"{c.Name} を引退させますか？\n\n引退すると親木に登録され、因子を安全に次の世代へ残せます。\n現役には戻れません。", () =>
            {
                var tree = Services.Retire.Retire(Services.Session, c.Id);
                Services.Log("retire", ("character", c.Id), ("starts", c.Record.Starts), ("wins", c.Record.Wins), ("phase", c.PhaseOn(Services.Session.Day).ToString()));
                Services.Settings.SelectedCharacterId = null;
                Services.SaveNow();
                Ui.Notify($"{c.Name} は引退しました。\n「{tree.Name}」が親木園に加わりました（因子 {tree.Factors.Count}個）。", () => Ui.ShowRoot<HomeScreen>());
            }, "引退させる");
        }

        public static string StatLabel(StatType t)
        {
            switch (t)
            {
                case StatType.FlowSpeed: return "流速";
                case StatType.Acceleration: return "加速";
                case StatType.Buoyancy: return "浮力";
                case StatType.Stability: return "安定";
                case StatType.Toughness: return "頑丈";
                default: return "判断";
            }
        }

        public static string PersonalityLabel(Personality p)
        {
            switch (p)
            {
                case Personality.Cautious: return "慎重";
                case Personality.Gambler: return "勝負師";
                default: return "標準";
            }
        }

        /// <summary>
        /// 【Q-22】伸びしろの語り手コメント（05 §11.4）。一番余裕のある能力と、頂に近い能力を教える。
        /// </summary>
        private static string PotentialComment(CharacterState c)
        {
            if (c.Potential == null) return null;
            var types = (StatType[])System.Enum.GetValues(typeof(StatType));
            var rooms = types.Select(t => (type: t, room: c.Potential[t] - c.Stats[t])).ToList();
            var most = rooms.OrderByDescending(r => r.room).First();
            var least = rooms.OrderBy(r => r.room).First();
            string Label(StatType t) => CharacterParameter.Parse("stats." + char.ToLowerInvariant(t.ToString()[0]) + t.ToString().Substring(1)).Label;
            string head = most.room >= 20 ? $"「{Label(most.type)}はまだまだ伸びそうだね」" : most.room >= 10 ? $"「{Label(most.type)}はもう少し伸びそうかな」" : "「どの力も、伸び方が落ち着いてきたね」";
            string tail = least.room < 10 ? $"「{Label(least.type)}はもう、ほとんど頂に来てる」" : string.Empty;
            return head + tail;
        }
    }
}
