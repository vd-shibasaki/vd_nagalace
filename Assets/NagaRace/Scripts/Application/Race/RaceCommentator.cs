using System.Collections.Generic;
using NagaRace.Domain.Race;

namespace NagaRace.Application.Race
{
    /// <summary>実況の重要度。高いものほど前の実況を早く押しのける。</summary>
    public enum CommentaryPriority
    {
        Low = 0,
        Normal = 1,
        High = 2,
    }

    /// <summary>実況の話し手（実況と解説の掛け合い）。</summary>
    public enum CommentarySpeaker
    {
        /// <summary>実況: カワウソのカワ太。テンポよく状況を伝える。</summary>
        Announcer,
        /// <summary>解説: カメのゲンさん。ときどき、ひとこと添える。</summary>
        Analyst,
    }

    /// <summary>実況の2人（表示名）。のちに音声を入れるときも、この2人の声にする。</summary>
    public static class CommentaryCast
    {
        public const string AnnouncerName = "カワ太";
        public const string AnnouncerRole = "実況";
        public const string AnalystName = "ゲンさん";
        public const string AnalystRole = "解説";

        public static string NameOf(CommentarySpeaker speaker) => speaker == CommentarySpeaker.Analyst ? AnalystName : AnnouncerName;
        public static string RoleOf(CommentarySpeaker speaker) => speaker == CommentarySpeaker.Analyst ? AnalystRole : AnnouncerRole;
    }

    /// <summary>実況の1行。</summary>
    public readonly struct CommentaryLine
    {
        public CommentaryLine(int tick, string text, CommentaryPriority priority, bool aboutPlayer, string key = null,
            CommentarySpeaker speaker = CommentarySpeaker.Announcer, string lineId = null)
        {
            Tick = tick;
            Text = text;
            Priority = priority;
            AboutPlayer = aboutPlayer;
            Key = key;
            Speaker = speaker;
            LineId = lineId;
        }

        public int Tick { get; }
        public string Text { get; }
        public CommentaryPriority Priority { get; }
        /// <summary>自分の葉っぱについての実況か（表示で強調する）。</summary>
        public bool AboutPlayer { get; }
        /// <summary>同じ種類の実況を続けて言わないためのキー（null なら制限なし）。</summary>
        public string Key { get; }
        public CommentarySpeaker Speaker { get; }
        /// <summary>
        /// 言い回しの番号（例: "ann.start.0"）。のちに音声を入れるとき、この番号ごとに収録した声を流す
        /// （名前・数字の部分は差し込みで読む）。
        /// </summary>
        public string LineId { get; }

        public override string ToString() => $"[{Tick}] {Priority} {CommentaryCast.NameOf(Speaker)}: {Text}";
    }

    /// <summary>
    /// レースの実況（文字）。RaceSimulator の RaceEvent と順位の変化から、実況（カワ太）と解説（ゲンさん）の掛け合いを作る。
    /// - シミュレーションの乱数は使わない（言い回しの選び分けは出した行数から決める）ので、同じレースなら同じ実況になる
    /// - 実況が詰まりすぎないように、最低間隔をあけ、その間に起きた出来事は重要度の高いものだけを残す
    /// - 何も起きない時間が続いたら、順位の状況を伝える。残り距離の節目（500m・200m）も伝える
    /// - 解説は実況のあとに少し間をおいて、ひとこと添える（言い損ねたら捨てる）
    /// </summary>
    public sealed class RaceCommentator
    {
        /// <summary>次の実況まであける最低秒数。</summary>
        public const double MinGapSeconds = 2.2;
        /// <summary>重要度 Low（状況説明・まわりの出来事）はゆっくり流す。</summary>
        public const double LowPriorityGapSeconds = 3.6;
        /// <summary>同じ種類の実況（同じ葉っぱの同じ出来事）を繰り返さない秒数。</summary>
        public const double RepeatSeconds = 8.0;
        /// <summary>重要度 High はこの秒数で前の実況を押しのけられる。</summary>
        public const double HighPriorityGapSeconds = 0.8;
        /// <summary>待っている実況がこの秒数を超えたら古いので捨てる。</summary>
        public const double PendingLifetimeSeconds = 3.0;
        /// <summary>何も起きない時間がこの秒数続いたら状況を伝える。</summary>
        public const double IdleSeconds = 7.0;
        /// <summary>この差（m）以内なら接戦と言う。</summary>
        public const double CloseGapMeters = 6.0;
        /// <summary>重要な実況をためておく上限（あふれたら古いものから捨てる）。</summary>
        public const int MaxImportantQueue = 3;
        /// <summary>解説が実況のあとに話し出すまでの秒数と、言い損ねたら捨てる秒数。</summary>
        public const double AnalystDelaySeconds = 1.8;
        public const double AnalystLifetimeSeconds = 5.0;

        private readonly RaceSimulator _simulator;
        private readonly int _playerIndex;
        private readonly List<CommentaryLine> _lines = new List<CommentaryLine>();
        private readonly Dictionary<string, int> _lastKeyTick = new Dictionary<string, int>();
        private int _processedEvents;
        private int _lastLineTick = int.MinValue;
        private CommentaryLine? _pending;
        private readonly Queue<CommentaryLine> _important = new Queue<CommentaryLine>();
        /// <summary>解説のひとこと（話し出す Tick と行）。1つだけ待たせる。</summary>
        private CommentaryLine? _analyst;
        private int _analystDueTick;
        private int _leaderIndex = -1;
        private int _leaderSinceTick;
        private int _announcedLeader = -1;
        private int _playerRank;
        private int _playerRankSinceTick;
        private int _announcedPlayerRank;
        private int _finishCount;
        private bool _started;
        private bool _halfwayCalled;
        private bool _finalStretchCalled;
        private bool _closeRaceCalled;
        private bool _call500;
        private bool _call200;

        public RaceCommentator(RaceSimulator simulator, int playerIndex)
        {
            _simulator = simulator;
            _playerIndex = playerIndex;
            _playerRank = _announcedPlayerRank = simulator.Racers[playerIndex].Rank;
        }

        /// <summary>これまでに出した実況（古い順）。</summary>
        public IReadOnlyList<CommentaryLine> Lines => _lines;

        private string PlayerName => Name(_playerIndex);

        /// <summary>
        /// 出走前（カウントダウン中）の掛け合い。レースの実況（Lines）には入れない。
        /// raceName は大会名（デバッグレースならコース名）。
        /// </summary>
        public IReadOnlyList<CommentaryLine> Intro(string raceName)
        {
            var course = _simulator.Course;
            int favorite = Favorite();
            string flow = FlowWord();
            var lines = new List<CommentaryLine>
            {
                new CommentaryLine(0, $"さあ{raceName}、まもなく発走です！ 実況はわたくし{CommentaryCast.AnnouncerName}、解説は{CommentaryCast.AnalystName}です。",
                    CommentaryPriority.High, false, null, CommentarySpeaker.Announcer, "ann.intro.0"),
                new CommentaryLine(0, $"よろしくのう。今日の{course.Name}は{flow}。注目は{Name(favorite)}じゃな。",
                    CommentaryPriority.High, favorite == _playerIndex, null, CommentarySpeaker.Analyst, "ana.intro.0"),
                new CommentaryLine(0, $"{PlayerName}はどう見ますか？",
                    CommentaryPriority.High, true, null, CommentarySpeaker.Announcer, "ann.intro.1"),
                new CommentaryLine(0, PlayerOutlook(), CommentaryPriority.High, true, null, CommentarySpeaker.Analyst, "ana.intro.1"),
            };
            return lines;
        }

        /// <summary>
        /// シミュレーションを進めたあとに呼ぶ。新しく出た実況の数を返す（Lines の末尾に追加される）。
        /// </summary>
        public int Update()
        {
            int before = _lines.Count;
            int tick = _simulator.Tick;

            if (!_started && tick > 0)
            {
                _started = true;
                Emit(new CommentaryLine(tick, Pick("さあ各葉っぱ、いっせいにスタートを切りました！", "スタートしました！ 8枚の葉っぱが流れに乗る！"),
                    CommentaryPriority.High, false, null, CommentarySpeaker.Announcer, "ann.start." + Variant()));
                Analyst(tick, Pick("そろったいいスタートじゃ。", "まずは落ち着いて流れを読むところじゃな。"), false, "ana.start." + Variant());
            }

            var events = _simulator.Events;
            for (; _processedEvents < events.Count; _processedEvents++) Consider(FromEvent(events[_processedEvents]));

            if (!_simulator.IsFinished)
            {
                Consider(FromPositions(tick));
                if (_pending == null && _important.Count == 0 && tick - _lastLineTick >= Ticks(IdleSeconds)) Consider(Situation(tick));
            }

            FlushPending(tick);
            return _lines.Count - before;
        }

        private void Consider(CommentaryLine? candidate)
        {
            if (candidate == null) return;
            var line = candidate.Value;
            if (line.Key != null && _lastKeyTick.TryGetValue(line.Key, out int last) && line.Tick - last < Ticks(RepeatSeconds)) return;
            // 重要な出来事（ゴール・炉・事故など）は取りこぼさないよう順番に並べる
            if (line.Priority == CommentaryPriority.High)
            {
                _important.Enqueue(line);
                if (_important.Count > MaxImportantQueue) _important.Dequeue();
                return;
            }

            // それ以外は1つだけ待たせる（待っているものより重要なら入れ替える。同じ重要度なら新しい方）
            if (_pending == null || line.Priority >= _pending.Value.Priority) _pending = line;
        }

        /// <summary>解説のひとことを予約する（実況の少しあと。前の予約は新しい方で上書き）。</summary>
        private void Analyst(int tick, string text, bool aboutPlayer, string lineId)
        {
            _analyst = new CommentaryLine(tick, text, CommentaryPriority.Normal, aboutPlayer, null, CommentarySpeaker.Analyst, lineId);
            _analystDueTick = tick + Ticks(AnalystDelaySeconds);
        }

        private void FlushPending(int tick)
        {
            // レースが終わったら Tick が進まないので、残っている重要な実況を間隔を待たずに全部出す
            if (_simulator.IsFinished)
            {
                while (_important.Count > 0) Emit(_important.Dequeue());
                // ゴールのあとの解説（ひとことだけ）
                if (_analyst != null) Emit(_analyst.Value);
                _analyst = null;
                _pending = null;
                return;
            }

            bool Waited(double seconds) => _lastLineTick == int.MinValue || tick - _lastLineTick >= Ticks(seconds);
            if (_important.Count > 0)
            {
                if (Waited(HighPriorityGapSeconds)) Emit(_important.Dequeue());
                return;
            }

            if (_analyst != null)
            {
                if (tick - _analyst.Value.Tick > Ticks(AnalystLifetimeSeconds))
                {
                    _analyst = null;
                }
                else if (tick >= _analystDueTick && Waited(AnalystDelaySeconds))
                {
                    Emit(_analyst.Value);
                    _analyst = null;
                    return;
                }
            }

            if (_pending == null) return;
            var line = _pending.Value;
            if (tick - line.Tick > Ticks(PendingLifetimeSeconds))
            {
                _pending = null;
                return;
            }

            if (!Waited(line.Priority == CommentaryPriority.Low ? LowPriorityGapSeconds : MinGapSeconds)) return;
            _pending = null;
            Emit(line);
        }

        private void Emit(CommentaryLine line)
        {
            _lines.Add(new CommentaryLine(_simulator.Tick, line.Text, line.Priority, line.AboutPlayer, line.Key, line.Speaker, line.LineId));
            _lastLineTick = _simulator.Tick;
            if (line.Key != null) _lastKeyTick[line.Key] = _simulator.Tick;
        }

        private CommentaryLine? FromEvent(RaceEvent e)
        {
            bool isPlayer = e.EntrantIndex == _playerIndex;
            string name = e.EntrantIndex >= 0 ? Name(e.EntrantIndex) : string.Empty;
            int t = e.Tick;
            switch (e.Type)
            {
                case RaceEventType.EnterSegment:
                {
                    if (e.Tick == 0) return null;
                    var segment = _simulator.Course.GetSegment(e.SegmentId);
                    bool leader = _simulator.Racers[e.EntrantIndex].Rank == 1;
                    if (segment.IsGoal && leader && !_finalStretchCalled)
                    {
                        _finalStretchCalled = true;
                        return Line(t, "ann.final", Pick($"最終直線！ 先頭は{name}！", $"さあ最終直線！ {name}が先頭で入ってきた！"), CommentaryPriority.High, isPlayer);
                    }

                    if (!IsShowPiece(segment) || !(isPlayer || leader)) return null;
                    string section = SectionName(segment);
                    if (isPlayer)
                    {
                        Analyst(t, Pick($"{section}は無理をせんことじゃ。", $"ここは流れをよく見るんじゃぞ。"), true, "ana.section." + Variant());
                        return Line(t, "ann.section.player", Pick($"{name}、{section}に突入！ ここが勝負どころ！", $"{name}が{section}へ！ うまく抜けられるか！"), CommentaryPriority.Normal, true);
                    }

                    return Line(t, "ann.section.leader", $"先頭の{name}、{section}に入った！", CommentaryPriority.Low, false);
                }
                case RaceEventType.BranchChoice:
                    if (!isPlayer) return null;
                    return Line(t, "ann.branch", $"{name}は「{SectionName(_simulator.Course.GetSegment(e.SegmentId))}」のルートを選んだ！", CommentaryPriority.Normal, true);
                case RaceEventType.Contact:
                {
                    bool involved = isPlayer || e.OtherIndex == _playerIndex;
                    if (!involved && !IsNotable(e.EntrantIndex)) return null;
                    string other = e.OtherIndex >= 0 ? Name(e.OtherIndex) : "前の葉っぱ";
                    return Line(t, "ann.contact", Pick($"{name}と{other}が接触！", $"おっと、{name}が{other}にぶつかった！"), involved ? CommentaryPriority.Normal : CommentaryPriority.Low, involved, Key("contact", e.EntrantIndex));
                }
                case RaceEventType.Stumble:
                    if (!isPlayer && !IsNotable(e.EntrantIndex)) return null;
                    return Line(t, "ann.stumble", Pick($"{name}、荒れた水面で姿勢を崩した！", $"{name}がバランスを崩す！"), isPlayer ? CommentaryPriority.Normal : CommentaryPriority.Low, isPlayer, Key("stumble", e.EntrantIndex));
                case RaceEventType.GoodFlow:
                    if (!isPlayer) return null;
                    return Line(t, "ann.goodflow", Pick($"{name}、いい流れをつかんだ！", $"{name}、流れに乗ってぐんぐん進む！"), CommentaryPriority.Low, true, Key("flow", e.EntrantIndex));
                // 【Q-17】川の横断面
                case RaceEventType.FlowCoreEntered:
                    if (!isPlayer && !IsNotable(e.EntrantIndex)) return null;
                    return Line(t, "ann.core", Pick($"{name}、流心に乗った！", $"{name}、速い筋をつかんだ！"), CommentaryPriority.Low, isPlayer, Key("core", e.EntrantIndex));
                case RaceEventType.RockHit:
                    if (!isPlayer && !IsNotable(e.EntrantIndex)) return null;
                    if (isPlayer) Analyst(t, Pick("あいたた。岩の手前で寄せたかったのう。", "岩は早めに見つけて避けるんじゃ。"), true, "ana.rock." + Variant());
                    return Line(t, "ann.rock", Pick($"{name}、岩にぶつかった！", $"ああっと、{name}が岩に当たる！"), isPlayer ? CommentaryPriority.Normal : CommentaryPriority.Low, isPlayer, Key("rock", e.EntrantIndex));
                case RaceEventType.BoostPad:
                    if (!isPlayer && !IsNotable(e.EntrantIndex)) return null;
                    if (isPlayer) Analyst(t, Pick("うまく加速の帯を拾ったのう！", "あの帯を通るのは上手い位置取りじゃ。"), true, "ana.boost." + Variant());
                    return Line(t, "ann.boost", Pick($"{name}、加速の帯に乗った！ ぐんと伸びる！", $"{name}、水の勢いで押し出される！"), isPlayer ? CommentaryPriority.Normal : CommentaryPriority.Low, isPlayer, Key("boost", e.EntrantIndex));
                case RaceEventType.HazardHit when (HazardKind)(int)e.Value == HazardKind.Blossom:
                    // 【2026-11-27】花いかだ（触れると少しの間速い）
                    if (!isPlayer && !IsNotable(e.EntrantIndex)) return null;
                    if (isPlayer) Analyst(t, Pick("花いかだは流れに乗って速いんじゃ。拾えたのは大きいぞ。", "いい所を通ったのう。花いかだは見つけたら拾いたい。"), true, "ana.blossom." + Variant());
                    return Line(t, "ann.blossom", Pick($"{name}、花いかだに乗った！ ふわっと加速！", $"{name}、花びらの流れをつかんだ！"), isPlayer ? CommentaryPriority.Normal : CommentaryPriority.Low, isPlayer, Key("blossom", e.EntrantIndex));
                case RaceEventType.HazardHit when (HazardKind)(int)e.Value == HazardKind.Mud:
                    // 【2026-11-27】泥のにごり（中にいる間は少し遅い）
                    if (!isPlayer && !IsNotable(e.EntrantIndex)) return null;
                    if (isPlayer) Analyst(t, "にごった所は水が重い。抜けるまで辛抱じゃ。", true, "ana.mud");
                    return Line(t, "ann.mud", Pick($"{name}、泥のにごりに入った！ 足が重い！", $"{name}、にごり水で伸びを欠く！"), isPlayer ? CommentaryPriority.Normal : CommentaryPriority.Low, isPlayer, Key("mud", e.EntrantIndex));
                case RaceEventType.Slipstream:
                {
                    // 【2026-11-27】すぐ前の相手の後ろについた（スリップストリーム）
                    bool involved = isPlayer || e.OtherIndex == _playerIndex;
                    if (!involved && !IsNotable(e.EntrantIndex)) return null;
                    string ahead = e.OtherIndex >= 0 ? Name(e.OtherIndex) : "前の葉っぱ";
                    if (isPlayer) Analyst(t, Pick("前の葉っぱの後ろは水が軽い。ここで力をためるんじゃ。", "後ろにつけば楽に進める。抜きどころを狙うんじゃな。"), true, "ana.slip." + Variant());
                    return Line(t, "ann.slip", Pick($"{name}、{ahead}の後ろにぴたり！ スリップストリームだ！", $"{name}が{ahead}の真後ろにつけた！ スリップストリームで迫る！"),
                        involved ? CommentaryPriority.Normal : CommentaryPriority.Low, involved, Key("slip", e.EntrantIndex));
                }
                case RaceEventType.HazardHit:
                {
                    if (!isPlayer && !IsNotable(e.EntrantIndex)) return null;
                    bool weed = (HazardKind)(int)e.Value == HazardKind.Weed;
                    if (isPlayer) Analyst(t, weed ? "水草に絡まると、なかなか抜けられんぞ。" : "流木はよく見て避けたいところじゃな。", true, weed ? "ana.weed" : "ana.log");
                    return weed
                        ? Line(t, "ann.weed", Pick($"{name}、水草に絡まった！ 足が重い！", $"{name}が水草の茂みに入ってしまった！"), isPlayer ? CommentaryPriority.Normal : CommentaryPriority.Low, isPlayer, Key("weed", e.EntrantIndex))
                        : Line(t, "ann.log", Pick($"{name}、流木にぶつかった！", $"ああっと、{name}が流木に当たる！"), isPlayer ? CommentaryPriority.Normal : CommentaryPriority.Low, isPlayer, Key("log", e.EntrantIndex));
                }
                case RaceEventType.ItemHit:
                {
                    bool involved = isPlayer || e.OtherIndex == _playerIndex;
                    if (!involved && !IsNotable(e.EntrantIndex)) return null;
                    string owner = e.OtherIndex >= 0 ? Name(e.OtherIndex) : "前の葉っぱ";
                    if (isPlayer) Analyst(t, "悪葉っぱのすぐ後ろは、いがに気をつけるんじゃ。", true, "ana.item");
                    return Line(t, "ann.item", Pick($"{name}、{owner}の落としたいがを踏んだ！", $"いたっ！ {name}がいがに当たった！"), involved ? CommentaryPriority.Normal : CommentaryPriority.Low, involved, Key("item", e.EntrantIndex));
                }
                case RaceEventType.RockSnag:
                    return Line(t, "ann.snag", Pick($"{name}、岩に引っかかった！ 動けない！", $"{name}が岩に引っかかってしまった！"), isPlayer ? CommentaryPriority.High : CommentaryPriority.Normal, isPlayer, Key("snag", e.EntrantIndex));
                case RaceEventType.EddyTrapped:
                    if (!isPlayer && !IsNotable(e.EntrantIndex)) return null;
                    return Line(t, "ann.eddy", Pick($"{name}、岩陰のよどみにつかまった！", $"{name}、よどみで足が止まる！"), CommentaryPriority.Low, isPlayer, Key("eddy", e.EntrantIndex));
                case RaceEventType.WhirlpoolCaught:
                    if (!isPlayer && !IsNotable(e.EntrantIndex)) return null;
                    return Line(t, "ann.whirl", Pick($"{name}、渦に巻かれた！", $"{name}がくるくる回されている！"), isPlayer ? CommentaryPriority.Normal : CommentaryPriority.Low, isPlayer, Key("whirl", e.EntrantIndex));
                case RaceEventType.FurnaceStart:
                    if (isPlayer)
                    {
                        bool prime = _simulator.Racers[e.EntrantIndex].Segment?.FurnaceZone == FurnaceZone.Prime;
                        Analyst(t, prime ? Pick("ここで使うか！ いい判断じゃ。", "勝負所での点火、見事じゃ！") : Pick("少し早くないかのう……？", "ここで使うのか。止めどきが大事じゃぞ。"), true, (prime ? "ana.furnace.good." : "ana.furnace.early.") + Variant());
                        return Line(t, "ann.furnace.player", Pick($"{name}、葉脈炉 始動！ 一気に加速！", $"出た！ {name}の葉脈炉！"), CommentaryPriority.High, true);
                    }

                    if (!IsNotable(e.EntrantIndex)) return null;
                    return Line(t, "ann.furnace.other", Pick($"{name}が葉脈炉を始動！", $"{name}も炉に火を入れた！"), CommentaryPriority.Normal, false, Key("furnace", e.EntrantIndex));
                case RaceEventType.FurnaceOverflow:
                    // 【Q-7】OVER FLOW に入った瞬間に、いのちを削っていることを伝える（日数は出さない。03 §7）
                    if (isPlayer)
                    {
                        Analyst(t, "いかん、引っ張りすぎじゃ……！ 葉っぱの体がもたんぞ。", true, "ana.overflow");
                        return Line(t, "ann.overflow.player", $"OVER FLOW！ {name}、いのちを削って引っ張るのか！？", CommentaryPriority.High, true);
                    }

                    if (!IsNotable(e.EntrantIndex)) return null;
                    return Line(t, "ann.overflow.other", $"{name}の炉がOVER FLOW！ 危ないぞ！", CommentaryPriority.Normal, false, Key("overflow", e.EntrantIndex));
                case RaceEventType.FurnaceRelease:
                    if (!isPlayer) return null;
                    return Line(t, "ann.release", $"{name}、炉を解除。{e.Value:0.0}秒の加速だった！", CommentaryPriority.Normal, true);
                case RaceEventType.FurnaceFailureOccurred:
                    // 炉停止以上は競走中止になる（続けて Retire の実況が出る）
                    if ((int)e.Value >= (int)FurnaceFailure.FurnaceDamage) return Line(t, "ann.failure.major", $"{name}の葉脈炉が故障！", CommentaryPriority.High, isPlayer);
                    return Line(t, "ann.failure.minor", $"{name}の葉脈炉にトラブル発生！", isPlayer ? CommentaryPriority.High : CommentaryPriority.Normal, isPlayer);
                case RaceEventType.CourseAccident:
                    return Line(t, "ann.accident", $"事故だ！ {name}が大きく流された！", CommentaryPriority.High, isPlayer);
                case RaceEventType.Retire:
                    return Line(t, "ann.retire", $"{name}、ここでリタイア……", CommentaryPriority.High, isPlayer);
                case RaceEventType.Lost:
                    return Line(t, "ann.lost", $"{name}……流れの向こうへ消えていった……", CommentaryPriority.High, isPlayer);
                // 【Q-31】引き上げ。責めず、判断をねぎらう
                case RaceEventType.PulledOut:
                    if (isPlayer) Analyst(t, "よく止めた。それも立派な判断じゃ。", true, "ana.pullout");
                    return Line(t, "ann.pullout", Pick($"{name}、ここで引き上げ！ 無理はさせない判断だ。", $"{name}が川から上がった。よく止めた！"), CommentaryPriority.High, isPlayer);
                // 【Q-10】傷みの段階が下がった（自分の葉っぱは必ず伝える）
                case RaceEventType.DamageStageDown:
                {
                    if (!isPlayer) return null;
                    switch ((DamageStage)(int)e.Value)
                    {
                        case DamageStage.Scratched: return Line(t, "ann.damage.1", $"{name}、かすり傷。まだまだ走れる！", CommentaryPriority.Normal, true);
                        case DamageStage.Damaged: return Line(t, "ann.damage.2", $"{name}の葉が傷んできた……！ 無理は禁物だ！", CommentaryPriority.High, true);
                        case DamageStage.Battered: return Line(t, "ann.damage.3", $"{name}、ぼろぼろだ！ このまま走らせるのか！？", CommentaryPriority.High, true);
                        case DamageStage.Critical: return Line(t, "ann.damage.4", $"{name}、もう限界かもしれない……！", CommentaryPriority.High, true);
                        default: return null;
                    }
                }
                case RaceEventType.SkillUsed:
                {
                    var used = (ObstructionSkill)(int)e.Value;
                    string skill = SkillName(used);
                    bool involved = isPlayer || e.OtherIndex == _playerIndex;
                    if (!involved && !IsNotable(e.EntrantIndex)) return null;
                    string text = e.OtherIndex >= 0 ? $"{name}の{skill}！ {Name(e.OtherIndex)}が巻き込まれた！" : $"{name}の{skill}！ 後ろの葉っぱは気をつけろ！";
                    return Line(t, "ann.skill." + used.ToString().ToLowerInvariant(), text, involved ? CommentaryPriority.Normal : CommentaryPriority.Low, involved);
                }
                case RaceEventType.Finish:
                {
                    _finishCount++;
                    if (isPlayer) Analyst(t, FinishRemark(_finishCount), true, "ana.finish." + System.Math.Min(_finishCount, 4));
                    if (_finishCount == 1)
                    {
                        string text = isPlayer ? $"{name}、1着でゴール！！ やりました！" : $"{name}、1着でゴール！";
                        return Line(t, isPlayer ? "ann.win.player" : "ann.win.other", text, CommentaryPriority.High, isPlayer);
                    }

                    if (isPlayer) return Line(t, "ann.finish.player", $"{name}、{_finishCount}着でゴール！ おつかれさま！", CommentaryPriority.High, true);
                    return null;
                }
                case RaceEventType.Timeout:
                    return Line(t, "ann.timeout", "ここでタイムアップ！ レース終了！", CommentaryPriority.High, false);
                default:
                    return null;
            }
        }

        /// <summary>先頭の入れ替わり・自分の順位の変化・折り返し・残り距離の節目・接戦。</summary>
        private CommentaryLine? FromPositions(int tick)
        {
            var leader = _simulator.RacerAtRank(1);
            if (leader.Index != _leaderIndex)
            {
                _leaderIndex = leader.Index;
                _leaderSinceTick = tick;
            }

            // 1秒以上先頭を保ったら「入れ替わった」と言う（抜きつ抜かれつで連呼しない）
            CommentaryLine? result = null;
            if (_leaderIndex != _announcedLeader && tick - _leaderSinceTick >= Ticks(_leaderIndex == _playerIndex ? 1.0 : 2.0))
            {
                bool first = _announcedLeader < 0;
                _announcedLeader = _leaderIndex;
                bool isPlayer = _leaderIndex == _playerIndex;
                string name = Name(_leaderIndex);
                if (!first || isPlayer)
                {
                    result = isPlayer
                        ? Line(tick, "ann.lead.player", Pick($"{name}が先頭に躍り出た！", $"{name}、ついに先頭へ！"), CommentaryPriority.High, true)
                        : Line(tick, "ann.lead.other", Pick($"先頭が入れ替わった！ {name}が前へ！", $"{name}が先頭を奪った！"), CommentaryPriority.Normal, false, "leader");
                }
            }

            var player = _simulator.Racers[_playerIndex];
            if (!player.IsOut)
            {
                if (player.Rank != _playerRank)
                {
                    _playerRank = player.Rank;
                    _playerRankSinceTick = tick;
                }

                if (_playerRank != _announcedPlayerRank && _playerRank != 1 && tick - _playerRankSinceTick >= Ticks(1.0))
                {
                    int previous = _announcedPlayerRank;
                    _announcedPlayerRank = _playerRank;
                    if (_playerRank < previous && result == null)
                        result = Line(tick, "ann.rank.up", $"{PlayerName}、{_playerRank}番手に浮上！", CommentaryPriority.Normal, true);
                    else if (_playerRank >= previous + 2 && result == null)
                        result = Line(tick, "ann.rank.down", $"{PlayerName}、{_playerRank}番手に下がった……ここから巻き返せるか", CommentaryPriority.Low, true);
                }
                else if (_playerRank == 1)
                {
                    _announcedPlayerRank = 1;
                }
            }

            if (result != null) return result;

            double distance = _simulator.Course.Distance;
            double leaderRemaining = (1.0 - leader.Progress) * distance;
            if (!_halfwayCalled && leader.Progress >= 0.5)
            {
                _halfwayCalled = true;
                Analyst(tick, HalfwayRemark(), true, "ana.half." + HalfwayVariant());
                return Line(tick, "ann.half", $"レースは折り返し！ 先頭は{Name(leader.Index)}、{PositionOfPlayer()}", CommentaryPriority.Low, false);
            }

            // 残り距離の節目（ダビスタの実況のように、残り500・200を伝える）
            if (!_call500 && distance > 900 && leaderRemaining <= 500 && leaderRemaining > 250 && !leader.IsOut)
            {
                _call500 = true;
                return Line(tick, "ann.remain500", $"残り500メートル！ 先頭は{Name(leader.Index)}！ {PositionOfPlayer()}", CommentaryPriority.Normal, false);
            }

            if (!_call200 && leaderRemaining <= 200 && leaderRemaining > 60 && !leader.IsOut)
            {
                _call200 = true;
                return Line(tick, "ann.remain200", Pick($"残り200！ {Name(leader.Index)}、このまま逃げ切るか！", $"残り200メートル！ 各葉っぱ、最後の追い込み！"), CommentaryPriority.Normal, false);
            }

            if (!_closeRaceCalled && leader.Progress >= 0.8 && !leader.IsOut)
            {
                var second = _simulator.RacerAtRank(2);
                if (!second.IsOut && (leader.Progress - second.Progress) * distance <= CloseGapMeters)
                {
                    _closeRaceCalled = true;
                    bool involved = leader.Index == _playerIndex || second.Index == _playerIndex;
                    Analyst(tick, "これは最後までわからんぞ！", involved, "ana.close");
                    return Line(tick, "ann.close", $"先頭争いは大接戦！ {Name(leader.Index)}と{Name(second.Index)}、ほぼ並んでいる！", involved ? CommentaryPriority.High : CommentaryPriority.Normal, involved);
                }
            }

            return null;
        }

        /// <summary>何も起きないときの状況説明。</summary>
        private CommentaryLine? Situation(int tick)
        {
            var player = _simulator.Racers[_playerIndex];
            if (player.IsOut) return null;
            var leader = _simulator.RacerAtRank(1);
            double remaining = (1.0 - leader.Progress) * _simulator.Course.Distance;
            if (player.Rank == 1)
            {
                double lead = (player.Progress - _simulator.RacerAtRank(2).Progress) * _simulator.Course.Distance;
                return Line(tick, "ann.situation.lead", $"{PlayerName}が先頭をキープ！ 2番手との差は{lead:0}m、残り{remaining:0}m！", CommentaryPriority.Low, true);
            }

            return Line(tick, "ann.situation", Pick($"先頭は{Name(leader.Index)}、{PositionOfPlayer()} 残り{remaining:0}m！", $"残り{remaining:0}m。{PositionOfPlayer()}"), CommentaryPriority.Low, true);
        }

        private string PositionOfPlayer()
        {
            var player = _simulator.Racers[_playerIndex];
            if (player.IsOut) return string.Empty;
            if (player.Rank == 1) return $"{PlayerName}が先頭！";
            double behind = (_simulator.RacerAtRank(player.Rank - 1).Progress - player.Progress) * _simulator.Course.Distance;
            return $"{PlayerName}は{player.Rank}番手、前とは{behind:0}m。";
        }

        private int HalfwayVariant()
        {
            var player = _simulator.Racers[_playerIndex];
            return player.IsOut ? 0 : player.Rank <= 3 ? 1 : 2;
        }

        private string HalfwayRemark()
        {
            switch (HalfwayVariant())
            {
                case 1: return $"{PlayerName}はいい位置じゃ。あとは炉の使いどころじゃな。";
                case 2: return $"{PlayerName}はまだ後ろ。勝負所で炉を使えば、まだ届くぞ。";
                default: return "ここからが本当の勝負じゃ。";
            }
        }

        private string FinishRemark(int rank)
        {
            if (rank == 1) return "見事な走りじゃった！ 育てた甲斐があったのう。";
            if (rank <= 3) return "よう粘った。表彰台じゃ、胸を張ってよいぞ。";
            return "今日は流れが向かんかった。次に向けて、また育ててやるんじゃな。";
        }

        /// <summary>出走前の、自分の葉っぱの見立て（能力の合計の順位で決める）。</summary>
        private string PlayerOutlook()
        {
            int rank = 1;
            int mine = StatTotal(_playerIndex);
            for (int i = 0; i < _simulator.Racers.Count; i++)
            {
                if (i != _playerIndex && StatTotal(i) > mine) rank++;
            }

            if (rank <= 2) return "力は上位じゃ。落ち着いて走れば勝ち負けじゃな。";
            if (rank <= 5) return "互角の勝負じゃ。位置取りと炉の使いどころがカギじゃぞ。";
            return "相手は手強い。じゃが流れ次第で、ひと泡吹かせられるぞ。";
        }

        private int Favorite()
        {
            int best = 0;
            for (int i = 1; i < _simulator.Racers.Count; i++)
            {
                if (StatTotal(i) > StatTotal(best)) best = i;
            }

            return best;
        }

        private int StatTotal(int index)
        {
            var s = _simulator.Racers[index].Entrant.Stats;
            return s.FlowSpeed + s.Acceleration + s.Stability + s.Buoyancy + s.Judgement + s.Toughness;
        }

        private string FlowWord()
        {
            // 【2026-11-27】天気が荒れている日は、天気を先に伝える
            switch (_simulator.Conditions.Weather)
            {
                case Weather.Typhoon: return "台風で大荒れ、水も増えておる。今日は無理は禁物";
                case Weather.HeavyRain: return "大雨で増水しておる";
                case Weather.Wind: return "風が強くて、あおられやすい";
            }

            double m = _simulator.Conditions.FlowSpeedMultiplier;
            if (m < 0.9) return "流れがゆるやか";
            if (m < 0.98) return "流れはおだやか";
            if (m < 1.03) return "ほどよい流れ";
            if (m < 1.08) return "流れが速い";
            return "とても速い流れ";
        }

        private static CommentaryLine Line(int tick, string lineId, string text, CommentaryPriority priority, bool aboutPlayer, string key = null) =>
            new CommentaryLine(tick, text, priority, aboutPlayer, key, CommentarySpeaker.Announcer, lineId);

        private string Name(int index) => _simulator.Racers[index].Entrant.Name;

        private int Ticks(double seconds) => (int)System.Math.Round(seconds * _simulator.TickRate);

        /// <summary>言い回しを出した行数で選ぶ（乱数を使わないので再現性に影響しない）。</summary>
        private string Pick(string a, string b) => (_lines.Count & 1) == 0 ? a : b;

        /// <summary>Pick で選んだ言い回しの番号（音声の番号に使う）。</summary>
        private int Variant() => _lines.Count & 1;

        private static string Key(string kind, int index) => kind + ":" + index;

        /// <summary>まわりの出来事を実況する相手か（先頭争い、または自分のすぐ前後）。</summary>
        private bool IsNotable(int index)
        {
            var racer = _simulator.Racers[index];
            if (racer.IsOut) return false;
            int playerRank = _simulator.Racers[_playerIndex].Rank;
            return racer.Rank <= 2 || System.Math.Abs(racer.Rank - playerRank) <= 1;
        }

        private static bool IsShowPiece(FlowSegment segment)
        {
            return segment.HasTag(SegmentTags.Rapid) || segment.HasTag(SegmentTags.Waterfall)
                || segment.HasTag(SegmentTags.Whirlpool) || segment.HasTag(SegmentTags.Narrow);
        }

        /// <summary>Segment の表示名（タグから決める）。</summary>
        public static string SectionName(FlowSegment segment)
        {
            if (segment.DisplayName != null) return segment.DisplayName;
            if (segment.HasTag(SegmentTags.Waterfall)) return "滝";
            if (segment.HasTag(SegmentTags.Whirlpool)) return "渦";
            if (segment.HasTag(SegmentTags.Shortcut)) return "近道";
            if (segment.HasTag(SegmentTags.Narrow)) return "狭い岩間";
            if (segment.HasTag(SegmentTags.Rapid)) return "激流";
            if (segment.HasTag(SegmentTags.Mud)) return "泥の流れ";
            if (segment.IsGoal) return "最終直線";
            return "穏やかな流れ";
        }

        public static string SkillName(ObstructionSkill skill)
        {
            switch (skill)
            {
                case ObstructionSkill.Ram: return "体当たり";
                case ObstructionSkill.Mud: return "泥はね";
                case ObstructionSkill.Whirl: return "渦おこし";
                case ObstructionSkill.Drop: return "いが落とし";
                default: return "炉冷まし";
            }
        }
    }
}
