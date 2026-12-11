using NagaRace.Domain.Common;

namespace NagaRace.Domain.Race
{
    /// <summary>
    /// レース中の1出走者の状態。RaceSimulator だけが更新し、View は読み取りのみ行う。
    /// </summary>
    public sealed class RacerState
    {
        internal RacerState(int index, RaceEntrant entrant, ulong raceSeed)
        {
            Index = index;
            Entrant = entrant;
            RouteRandom = RandomStreams.Create(raceSeed, index, RandomStreamId.Route);
            MovementRandom = RandomStreams.Create(raceSeed, index, RandomStreamId.Movement);
            ContactRandom = RandomStreams.Create(raceSeed, index, RandomStreamId.Contact);
            FurnaceRandom = RandomStreams.Create(raceSeed, index, RandomStreamId.Furnace);
            EventRandom = RandomStreams.Create(raceSeed, index, RandomStreamId.Event);
            AutoControl = !entrant.IsPlayer || entrant.AutoFurnace;
            ManualSteer = entrant.IsPlayer && entrant.ManualSteer;
        }

        /// <summary>出走リスト上の番号。枠番を兼ねる。</summary>
        public int Index { get; }
        public RaceEntrant Entrant { get; }

        public FlowSegment Segment { get; internal set; }
        /// <summary>Segment 内の距離（m）。</summary>
        public double Offset { get; internal set; }
        /// <summary>分岐でこの次に進む予定の Segment。ゴールSegmentでは null。</summary>
        public FlowSegment PlannedNext { get; internal set; }

        /// <summary>横位置 -1〜+1（0 = 川の中央）。</summary>
        public double Lateral { get; internal set; }
        public double TargetLateral { get; internal set; }

        // ---- 流れの地図（04 §5.2【Q-17】） ----

        /// <summary>岩に引っかかって止まっている残り秒数。</summary>
        public double SnagRemaining { get; internal set; }
        /// <summary>岩の裏のよどみにいる。</summary>
        public bool InEddy { get; internal set; }
        /// <summary>渦の中にいる。</summary>
        public bool InWhirlpool { get; internal set; }
        /// <summary>流心に乗っている（流心への近さが 0.5 以上）。</summary>
        public bool InCore { get; internal set; }
        /// <summary>流心に乗っていた合計秒数（10 A-08）。</summary>
        public double CoreSeconds { get; internal set; }
        /// <summary>前の葉っぱの引き波に乗っている。</summary>
        public bool InWake { get; internal set; }
        /// <summary>【Q-16 改】進路を自分で操作している（位置取り AI・よける AI を使わない）。</summary>
        public bool ManualSteer { get; }
        /// <summary>今押している左右の寄せ（-1 左 / 0 なし / +1 右）。</summary>
        public int SteerDirection { get; internal set; }
        /// <summary>加速の帯の効果の残り秒数。</summary>
        public double BoostRemaining { get; internal set; }
        /// <summary>このレースで加速の帯に乗った回数。</summary>
        public int BoostPadHits { get; internal set; }
        internal BoostPad LastBoostPad { get; set; }
        /// <summary>このレースで流木・水草に当たった回数と、いがに当たった回数。</summary>
        public int HazardHits { get; internal set; }
        public int ItemHits { get; internal set; }
        /// <summary>水草の茂みの中にいる（絡まって遅い）。</summary>
        public bool InWeed { get; internal set; }
        /// <summary>【2026-11-27】泥のにごりの中にいる（少し遅い）。</summary>
        public bool InMud { get; internal set; }
        /// <summary>【2026-11-27】花いかだに触れた回数。</summary>
        public int BlossomHits { get; internal set; }
        /// <summary>【2026-11-27】引き波（スリップストリーム）に入った回数。</summary>
        public int SlipstreamHits { get; internal set; }
        internal int LastSlipstreamEventTick { get; set; } = int.MinValue / 2;
        internal Hazard LastHazard { get; set; }
        public int RockHits { get; internal set; }
        public int RockSnags { get; internal set; }
        internal Rock LastRockHit { get; set; }
        internal int NextLanePlanTick { get; set; }
        /// <summary>テスト用: 位置取り AI を止める（10 A-07 の比較対象）。</summary>
        internal bool LanePlanningDisabled { get; set; }
        internal double FlowMultiplierSum { get; set; }
        internal double FlowSampleSeconds { get; set; }

        /// <summary>このレースで乗っていた流れの平均の速さ（流速の倍率。10 A-08）。</summary>
        public double AverageFlowMultiplier => FlowSampleSeconds > 0 ? FlowMultiplierSum / FlowSampleSeconds : 1.0;
        internal int LastCoreEventTick { get; set; } = int.MinValue / 2;

        public double CurrentSpeed { get; internal set; }
        public double TargetSpeed { get; internal set; }

        /// <summary>コース全体の進捗 0〜1。</summary>
        public double Progress { get; internal set; }
        /// <summary>現在の順位（1始まり）。</summary>
        public int Rank { get; internal set; }

        public bool IsFinished { get; internal set; }

        /// <summary>耐久0・重大事故でリタイアした（Lost を含む）。</summary>
        public bool IsRetired { get; internal set; }
        /// <summary>Lost 判定でロストした（02 §11）。</summary>
        public bool IsLost { get; internal set; }
        internal int RetiredAtTick { get; set; }
        /// <summary>【Q-31】引き上げて棄権した（競走中止）。以後ダメージ・故障・Lost は起きない。</summary>
        public bool IsPulledOut { get; internal set; }
        internal int PulledOutAtTick { get; set; }

        /// <summary>レースから外れた（ゴール済み・リタイア・引き上げ）。</summary>
        public bool IsOut => IsFinished || IsRetired || IsPulledOut;

        // ---- 耐久（04 §6, §9） ----

        /// <summary>このレースで受けた耐久ダメージ。</summary>
        public double DurabilityDamage { get; internal set; }
        /// <summary>現在の耐久（出走時の耐久 − ダメージ）。</summary>
        public double CurrentDurability => System.Math.Max(0.0, Entrant.Durability - DurabilityDamage);
        /// <summary>【Q-10】今の傷みの段階。</summary>
        public DamageStage DamageStage { get; internal set; }
        public bool HadAccident { get; internal set; }

        // ---- 炉の使用記録（レース後の疲労・アルバムに使う） ----

        public double FurnaceSecondsTotal { get; internal set; }
        /// <summary>RiskZone にいた合計秒（寿命の縮みに使う。予熱オーバーは含めない。Q-36）。</summary>
        public double OverflowSecondsTotal { get; internal set; }
        public double MaxFurnaceSeconds { get; internal set; }
        /// <summary>炉耐久が減る故障（FurnaceDamage 以上）があった。</summary>
        public bool FurnaceDamaged { get; internal set; }
        public FurnaceFailure WorstFailure { get; internal set; }
        public double FinishTimeSeconds { get; internal set; }

        public double StunRemaining { get; internal set; }
        public bool IsBlocked { get; internal set; }

        internal double BlockedSeconds { get; set; }
        internal double SinceLaneChangeSeconds { get; set; }
        internal double SegmentJitter { get; set; } = 1.0;
        /// <summary>出走中に変化しない速度倍率（流速・調子・疲労・距離適性）。</summary>
        internal double StaticSpeedFactor { get; set; } = 1.0;
        internal bool NeedsRoutePlan { get; set; }

        // ---- 葉脈炉（04 §8・§8.6【Q-15】） ----

        public FurnacePhase FurnacePhase { get; internal set; } = FurnacePhase.Ready;
        /// <summary>今回の稼働の時間（Ignition 後から）。</summary>
        public double FurnaceActiveSeconds { get; internal set; }
        /// <summary>このレースの炉の予算（秒）。予熱で決まる。</summary>
        public double FurnaceBudgetSeconds { get; internal set; }
        /// <summary>予算の残り（秒）。0 になった後も回し続けると OVER FLOW。</summary>
        public double BudgetRemainingSeconds { get; internal set; }
        public double FurnaceCooldownRemaining { get; internal set; }
        /// <summary>今の冷却の全体の秒数（解除した時点で、使った秒数から決まる。HUD のゲージ用）。</summary>
        public double FurnaceCooldownTotal { get; internal set; }
        /// <summary>最後に起きた故障。</summary>
        public FurnaceFailure LastFailure { get; internal set; }
        /// <summary>AI が炉を操作するか（NPC と「おまかせ炉」）。プレイヤーが炉を操作すると false になる。</summary>
        public bool AutoControl { get; internal set; }

        /// <summary>予熱ゲージ上のこの個体の安全ライン（0〜1）。</summary>
        public double PreheatSafeLine { get; internal set; }
        /// <summary>予熱で止めた位置（0〜1）。押さなかった場合は null。</summary>
        public double? PreheatStop { get; internal set; }
        /// <summary>予熱が決まったか（最初の Tick で確定する）。</summary>
        public bool PreheatDecided { get; internal set; }
        /// <summary>「熱いまま」の大きさ（OVER FLOW の秒数相当）。0 なら安全にスタートした。</summary>
        public double HotStartOverrunSeconds { get; internal set; }
        public bool IsHotStart => HotStartOverrunSeconds > 0;
        /// <summary>予算0以降に回した累積秒（解除してもリセットしない。Q-36）。故障抽選の強さに使う。</summary>
        public double OverrunSeconds { get; internal set; }
        /// <summary>今回の稼働で RiskZone にいる秒数（ブーストの伸びに使う）。</summary>
        internal double RiskSecondsThisActivation { get; set; }
        /// <summary>今回の始動がぴったり始動だった。</summary>
        public bool PerfectIgnition { get; internal set; }

        public bool IsFurnaceActive => FurnacePhase == FurnacePhase.ActiveSafe || FurnacePhase == FurnacePhase.ActiveRisk;

        internal double FurnacePhaseSeconds { get; set; }

        // ---- 妨害（04 §10） ----

        /// <summary>妨害スキルを使う系統か（悪葉っぱ）。</summary>
        public bool IsObstructor { get; internal set; }
        /// <summary>泥はねを受けている残り秒数（判断が鈍る）。</summary>
        public double MudRemaining { get; internal set; }
        /// <summary>【Q-15】炉冷ましを受けている残り秒数（炉のブーストが下がる）。</summary>
        public double FurnaceCoolRemaining { get; internal set; }
        internal double[] SkillCooldowns { get; } = new double[5];
        internal double GlobalSkillCooldown { get; set; }

        internal IRandomProvider FurnaceRandom { get; }
        internal IRandomProvider EventRandom { get; }
        internal IRandomProvider RouteRandom { get; }
        internal IRandomProvider MovementRandom { get; }
        internal IRandomProvider ContactRandom { get; }
    }
}
