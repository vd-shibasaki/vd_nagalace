using System.Collections.Generic;

namespace NagaRace.Domain.Balance
{
    /// <summary>
    /// game_balance_defaults.json に対応するバランス設定。
    /// Domain は JSON ライブラリに依存しないため、読込は Infrastructure が行う（07 §10.1）。
    /// レンジ表記 double[2] は [能力0のときの値, 能力100のときの値]。
    /// </summary>
    public sealed class BalanceConfig
    {
        public string Version { get; set; }
        public RaceBalance Race { get; set; } = new RaceBalance();
        public StatsBalance Stats { get; set; } = new StatsBalance();
        public RouteBalance Route { get; set; } = new RouteBalance();
        public AffinityBalance Affinity { get; set; } = new AffinityBalance();
        public ConditionBalance Condition { get; set; } = new ConditionBalance();
        public FatigueBalance Fatigue { get; set; } = new FatigueBalance();
        public LaneBalance Lane { get; set; } = new LaneBalance();
        /// <summary>【Q-17】川の横断面（流れの地図・岩・位置取り。04 §5.2）。</summary>
        public FlowBalance Flow { get; set; } = new FlowBalance();
        public RaceConditionsBalance Conditions { get; set; } = new RaceConditionsBalance();
        public Dictionary<string, PersonalityBalance> Personality { get; set; } = new Dictionary<string, PersonalityBalance>();
        public Dictionary<string, AiStyleBalance> AiStyle { get; set; } = new Dictionary<string, AiStyleBalance>();
        public FurnaceBalance Furnace { get; set; } = new FurnaceBalance();
        public DurabilityBalance Durability { get; set; } = new DurabilityBalance();
        public LostBalance Lost { get; set; } = new LostBalance();
        public AftermathBalance Aftermath { get; set; } = new AftermathBalance();
        public RiskBalance Risk { get; set; } = new RiskBalance();
        public TrainingBalance Training { get; set; } = new TrainingBalance();
        public CalendarBalance Calendar { get; set; } = new CalendarBalance();
        /// <summary>【Q-33】獲得賞金による格付けと賞金の配分。</summary>
        public GradeBalance Grades { get; set; } = new GradeBalance();
        public WeatherBalance Weather { get; set; } = new WeatherBalance();
        public GrowthBalance Growth { get; set; } = new GrowthBalance();
        /// <summary>【v1.2/Q-36】寿命の縮み（02 §6.3, 04 §9.3）。</summary>
        public LifespanBalance Lifespan { get; set; } = new LifespanBalance();
        public GraftingBalance Grafting { get; set; } = new GraftingBalance();
        public ObstructionBalance Obstruction { get; set; } = new ObstructionBalance();
    }

    public sealed class RaceBalance
    {
        public int EntrantCount { get; set; }
        public double[] TargetDurationSeconds { get; set; }
        public double[] ChampionshipTargetDurationSeconds { get; set; }
        public int TickRate { get; set; }
        public double TimeoutSeconds { get; set; }
        public double SegmentSpeedJitter { get; set; }
        public double StartSpeedRatio { get; set; }
        public double GoodFlowEventThreshold { get; set; }
        public int CollisionBaseDurabilityDamage { get; set; }
    }

    public sealed class StatsBalance
    {
        public int Min { get; set; }
        public int Max { get; set; }
        public Dictionary<string, int> RankThresholds { get; set; } = new Dictionary<string, int>();
        public double[] FlowRateRange { get; set; }
        public double[] AccelRateRange { get; set; }
        public double[] RoughnessPenaltyByBuoyancy { get; set; }
        public double[] ContactSlowdownByStability { get; set; }
        public double[] StunSecondsByStability { get; set; }
        public double StunSpeedFactor { get; set; }
        public double DecelRate { get; set; }
        public double StumbleRatePerSecond { get; set; }
        public double[] StumbleHazardByStability { get; set; }
        public double StumbleSlowdown { get; set; }
        public double[] DamageMultiplierByToughness { get; set; }
        public double[] RouteNoiseByJudgement { get; set; }
        /// <summary>Segmentのゆらぎ抽選の偏り（指数）。1未満なら良い流れを引きやすい。</summary>
        public double[] GoodFlowSkewByJudgement { get; set; }
        public double[] BlockReactionSecondsByJudgement { get; set; }
    }

    public sealed class RouteBalance
    {
        public double DangerPenaltyPerLevel { get; set; }
        public double CrowdPenaltyPerRacer { get; set; }
        public double CrowdLookAheadMeters { get; set; }
        public int TrailingRankFrom { get; set; }
        public double TrailingDangerAversionMul { get; set; }
        public double StumbleTimeLossSeconds { get; set; }
    }

    public sealed class AffinityBalance
    {
        public double[] ModifierRange { get; set; }
        public DistanceBands DistanceBands { get; set; } = new DistanceBands();
        public double DeepWaterDepthMin { get; set; }
    }

    public sealed class DistanceBands
    {
        public double SprintMax { get; set; }
        public double LongMin { get; set; }
    }

    public sealed class ConditionBalance
    {
        public Dictionary<string, double> SpeedModifier { get; set; } = new Dictionary<string, double>();
    }

    public sealed class FatigueBalance
    {
        public double SpeedPenaltyStart { get; set; }
        public double SpeedPenaltyAtMax { get; set; }
    }

    public sealed class LaneBalance
    {
        public double RacerWidthMeters { get; set; }
        /// <summary>出走者の体の長さ（m）。前後にこれより近づくと重なりとして押し離す。</summary>
        public double RacerLengthMeters { get; set; }
        public double BlockDistanceMeters { get; set; }
        public double LateralSpeedPerSecond { get; set; }
        public double[] LateralSpeedMulByAgility { get; set; }
        /// <summary>【Q-16 改】「自分で」進路を操作するときの横移動の速さの倍率（AI と同じ能力の補正に掛ける）。</summary>
        public double ManualSteerSpeedMultiplier { get; set; } = 1.0;
        public double ContactSpeedDiffThreshold { get; set; }
        public double ClearLookAheadMeters { get; set; }
    }

    /// <summary>【Q-17】流れの地図・岩・位置取り AI（04 §5.2）。</summary>
    public sealed class FlowBalance
    {
        // ---- 岩 ----
        /// <summary>岩の脇の速い筋の幅（m）と上乗せ。</summary>
        public double SideLaneWidthMeters { get; set; }
        public double SideLaneBoost { get; set; }
        /// <summary>岩の手前のこの距離から、脇の速い筋が始まる（m）。</summary>
        public double SideLaneLeadMeters { get; set; }
        /// <summary>岩の裏のよどみの長さ（岩の幅に対する倍率）と、流速の減り。</summary>
        public double EddyLengthPerWidth { get; set; }
        public double EddySlow { get; set; }
        /// <summary>よどみの中での横移動の速さの倍率（反流で横に戻されにくい）。</summary>
        public double EddyLateralSpeedMultiplier { get; set; }
        /// <summary>水量ごとの岩の幅の倍率（水が少ないと岩が出る）。</summary>
        public Dictionary<string, double> RockWidthScaleByWaterLevel { get; set; } = new Dictionary<string, double>();
        /// <summary>水量ごとの引っかかりやすさの倍率。</summary>
        public Dictionary<string, double> RockSnagScaleByWaterLevel { get; set; } = new Dictionary<string, double>();
        /// <summary>岩に当たったときの減速（安定 0〜100 で補間）。</summary>
        public double[] RockSlowdownByStability { get; set; }
        public double RockDamage { get; set; }
        /// <summary>岩に当たったときに引っかかる確率（判断と浮力の平均 0〜100 で補間）。</summary>
        public double[] RockSnagChanceBySkill { get; set; }
        /// <summary>引っかかって止まる秒数の範囲と、その間の速度倍率。</summary>
        public double[] RockSnagSeconds { get; set; }
        public double RockSnagSpeedFactor { get; set; }

        // ---- 加速の帯 ----
        /// <summary>加速の帯に乗ったときの速さの上乗せ（例 0.18 = +18%）と、続く秒数。</summary>
        public double BoostPadSpeedBoost { get; set; }
        public double BoostPadSeconds { get; set; }
        /// <summary>乗った瞬間に、今の速さへ上乗せの何割を即座に足すか（0〜1。押し出される手応え）。</summary>
        public double BoostPadKick { get; set; }
        /// <summary>位置取り AI が加速の帯を狙う強さ（評価への加点）。</summary>
        public double BoostPadAttraction { get; set; }

        // ---- コースの邪魔物（流木・水草） ----
        /// <summary>流木にぶつかったときの減速（今の速さに対する割合）。</summary>
        public double LogSlowdown { get; set; }
        /// <summary>水草の茂みの中にいる間の流速の減り。</summary>
        public double WeedSlow { get; set; }
        /// <summary>位置取り AI が邪魔物（流木・水草・いが）を避ける強さ。</summary>
        public double HazardPenalty { get; set; }

        // ---- 川に浮かぶ物（2026-11-27） ----
        /// <summary>花いかだに触れたときに速い秒数（上乗せは加速の帯と同じ BoostPadSpeedBoost）。</summary>
        public double BlossomSeconds { get; set; }
        /// <summary>位置取り AI が花いかだを狙う強さ。</summary>
        public double BlossomAttraction { get; set; }
        /// <summary>泥のにごりの中にいる間の流速の減り。</summary>
        public double MudSlow { get; set; }

        // ---- 流心・岸・渦 ----
        /// <summary>流心で足される荒れ（姿勢崩れ）と、岸で減る荒れ。</summary>
        public double CoreRoughnessAdd { get; set; }
        public double BankRoughnessRelief { get; set; }
        /// <summary>渦の中での流速の減り（強さ1のとき）と、浮力による抜けやすさ（0〜1）。</summary>
        public double WhirlpoolSlow { get; set; }
        /// <summary>渦の中で足される荒れ（強さ1のとき）。</summary>
        public double WhirlpoolRoughnessAdd { get; set; }
        public double[] WhirlpoolReliefByBuoyancy { get; set; }

        // ---- 引き波（後ろにつくと少し速い。追い抜きの機会） ----
        public double WakeMinGapMeters { get; set; }
        public double WakeMaxGapMeters { get; set; }
        /// <summary>引き波の幅（出走者の幅に対する倍率）。</summary>
        public double WakeWidthRatio { get; set; }
        public double WakeBoost { get; set; }

        // ---- 位置取り AI ----
        public double PlanIntervalSeconds { get; set; }
        public int CandidateCount { get; set; }
        /// <summary>先を見る距離（m）。判断 0〜100 で補間。泥はね中は半分。</summary>
        public double[] LookAheadMetersByJudgement { get; set; }
        /// <summary>評価のぶれ。判断が高いほど小さい。</summary>
        public double[] NoiseByJudgement { get; set; }
        public double RockPenalty { get; set; }
        public double EddyPenalty { get; set; }
        public double WhirlpoolPenalty { get; set; }
        /// <summary>流心の荒れへの警戒（安定・浮力が低いほど効く）。</summary>
        public double CoreRoughPenalty { get; set; }
        /// <summary>前方の混雑1体あたりの減点。</summary>
        public double CongestionPenalty { get; set; }
        public double CongestionLookMeters { get; set; }
        /// <summary>横に移る距離あたりの減点。</summary>
        public double MoveCost { get; set; }
    }

    public sealed class RaceConditionsBalance
    {
        public Dictionary<string, double> WaterLevelFlowModifier { get; set; } = new Dictionary<string, double>();
        public double HighWaterRoughnessAdd { get; set; }
        public int HeavyRainDangerAdd { get; set; }
        /// <summary>【2026-11-27】天候ごとの危険度の上乗せ（キーは Weather 名）。書いてない天候は、大雨だけ HeavyRainDangerAdd を使う。</summary>
        public Dictionary<string, int> WeatherDangerAdd { get; set; } = new Dictionary<string, int>();
        /// <summary>
        /// 【16 B-01】天候ごとの水面の荒れの上乗せ（雨で荒れる → 浮力・安定が効く）。キーは Weather 名。
        /// </summary>
        public Dictionary<string, double> WeatherRoughnessAdd { get; set; } = new Dictionary<string, double>();
        /// <summary>【16 B-01】天候ごとの、姿勢を崩す確率の倍率（風であおられる → 安定が効く）。</summary>
        public Dictionary<string, double> WeatherStumbleMultiplier { get; set; } = new Dictionary<string, double>();
        /// <summary>【16 B-01】天候ごとの、区間ごとの速さのゆらぎの倍率（風・雨で読みにくい流れになる）。</summary>
        public Dictionary<string, double> WeatherJitterMultiplier { get; set; } = new Dictionary<string, double>();
    }

    public sealed class PersonalityBalance
    {
        public double DangerAversion { get; set; }
        public double ShortcutBonus { get; set; }
    }

    public sealed class AiStyleBalance
    {
        public double DangerAversionMul { get; set; }
        /// <summary>【Q-15】予熱で止める位置（安全ラインからのずれ。負ならラインの手前）。</summary>
        public double PreheatOffsetFromLine { get; set; }
        /// <summary>【Q-15】最終区間の勝負所のために残す予算の割合（0〜1）。</summary>
        public double FinalReserveRatio { get; set; }
        /// <summary>【Q-15】最終区間で予算を使い切った後、OVER FLOW に踏み込む秒数（0 なら踏み込まない）。</summary>
        public double FinalOverflowSeconds { get; set; }
    }

    public sealed class FurnaceBalance
    {
        public double[] OutputBoostRange { get; set; }
        public double[] IgnitionLagSecondsByStartup { get; set; }
        /// <summary>【Q-15】炉の予算の土台（秒）。炉能力「臨界」0〜100 で線形補間（04 §8.6）。</summary>
        public double[] BudgetSecondsByCritical { get; set; }
        /// <summary>【Q-15】調子ごとの予算の倍率。キーは Condition 名。</summary>
        public Dictionary<string, double> BudgetConditionMultiplier { get; set; } = new Dictionary<string, double>();
        public PreheatBalance Preheat { get; set; } = new PreheatBalance();
        /// <summary>【Q-15】勝負所の区分ごとのブースト倍率。キーは FurnaceZone 名。</summary>
        public Dictionary<string, double> ZoneBoostMultiplier { get; set; } = new Dictionary<string, double>();
        /// <summary>【Q-15】悪所（Poor）で炉を回しているときの姿勢崩れの倍率。</summary>
        public double PoorZoneStumbleMultiplier { get; set; } = 1.0;
        /// <summary>【Q-15】炉ボタンの脈の周期（秒）。脈の頂点でぴったり始動になる。</summary>
        public double PulsePeriodSeconds { get; set; }
        /// <summary>【Q-15】ぴったり始動の判定幅（頂点から ± 秒）。</summary>
        public double PerfectIgnitionWindowSeconds { get; set; }
        /// <summary>【Q-36】始動から何秒で rampAtFull に届くか。</summary>
        public double RampFullSeconds { get; set; }
        /// <summary>
        /// 1回の稼働で使った秒数 → 解除後の冷却秒数の表（[[使った秒, 冷却秒], ...]。間は線形補間、範囲の外は端の値）。
        /// 短く小出しにすれば冷却も短く、長く回すほど冷却が急に長くなる（04 §8.1）。
        /// </summary>
        public double[][] CooldownByActiveSeconds { get; set; }
        /// <summary>炉能力「冷却」0〜100 で冷却秒数に掛ける倍率。</summary>
        public double[] CooldownMultiplierByCooling { get; set; }
        public double[] FragilityByFurnaceDurability { get; set; }
        public double RampStart { get; set; }
        /// <summary>【Q-36】始動から RampFullSeconds 後のブースト倍率。</summary>
        public double RampAtFull { get; set; }
        public double RampMax { get; set; }
        public double RiskRampPerSecond { get; set; }
        public double DamageModifierAtZeroDurability { get; set; }
        public double FatigueModifierAtMax { get; set; }
        public FailureSeverityWeights FailureSeverityWeights { get; set; } = new FailureSeverityWeights();
        public double AccelMultiplier { get; set; }
        public double ContactSlowdownMultiplier { get; set; }
        /// <summary>炉の稼働中、前に詰まったときに横へ抜けるまでの反応時間の倍率（加速した葉っぱが集団の後ろで止まらないように）。</summary>
        public double BlockReactionMultiplier { get; set; } = 1.0;
        public double MinorSlowdown { get; set; }
        public double MinorStunSeconds { get; set; }
        public double BlowSlowdown { get; set; }
        public double BlowStunSeconds { get; set; }
        /// <summary>RiskZone 中にブーストが上限へ近づく速さ（秒）。</summary>
        public double RiskRampTimeConstantSeconds { get; set; }
        /// <summary>この進捗以降を最終区間とみなす。勝負所の無いコースでは、AI はここから炉を使う。</summary>
        public double NpcFinalStretchProgress { get; set; }
        /// <summary>AI の予熱の止め位置のぶれ（± ゲージの割合）。</summary>
        public double NpcPreheatNoise { get; set; }
    }

    /// <summary>【Q-15】スタート前の予熱（04 §8.6）。位置はゲージの 0〜1。</summary>
    public sealed class PreheatBalance
    {
        /// <summary>安全ラインの位置。炉耐久 0〜100 で線形補間。</summary>
        public double[] SafeLineByFurnaceDurability { get; set; }
        /// <summary>調子ごとの安全ラインのずれ。キーは Condition 名。</summary>
        public Dictionary<string, double> SafeLineConditionShift { get; set; } = new Dictionary<string, double>();
        /// <summary>ラインからこの幅より手前で止めたら FarMultiplier。ライン直前に向けて 1.0 まで上がる。</summary>
        public double NearWindow { get; set; }
        public double FarMultiplier { get; set; }
        /// <summary>ラインを超えたときの予算倍率 [超えた直後, ゲージ最大]。</summary>
        public double[] OverMultiplierRange { get; set; }
        /// <summary>押さなかったときの予算倍率。</summary>
        public double NoInputMultiplier { get; set; }
        /// <summary>ゲージ最大まで超えたときの「熱いまま」の大きさ（OVER FLOW の秒数相当）。</summary>
        public double HotStartMaxOverrunSeconds { get; set; }
    }

    public sealed class FailureSeverityWeights
    {
        public Dictionary<string, double> Short { get; set; } = new Dictionary<string, double>();
        public Dictionary<string, double> Long { get; set; } = new Dictionary<string, double>();
        public double LongOverrunSeconds { get; set; }
    }

    public sealed class DurabilityBalance
    {
        public int GoodMin { get; set; }
        public int LightDamageMin { get; set; }
        public int DamagedMin { get; set; }
        /// <summary>【Q-10】傷みの段階「ぼろぼろ」の下限（これ未満は「限界」）。</summary>
        public int CriticalMin { get; set; } = 10;
        public int DangerMin { get; set; }
        public double StumbleDamage { get; set; }
        public Dictionary<string, double> FailureDamage { get; set; } = new Dictionary<string, double>();
        /// <summary>危険度3以上の Segment で姿勢を崩したときに重大事故になる確率（危険度ごと）。</summary>
        public Dictionary<string, double> AccidentChanceOnStumbleByDanger { get; set; } = new Dictionary<string, double>();
        public double AccidentDamage { get; set; }
        /// <summary>耐久が lightDamageMin 未満のときの事故率倍率。</summary>
        public double LowDurabilityAccidentMultiplier { get; set; }
        /// <summary>耐久が十分なとき（lightDamageMin 以上）の事故率倍率。</summary>
        public double HealthyAccidentMultiplier { get; set; }
        /// <summary>1レースでこれ以上の耐久ダメージを受けると大怪我（最大耐久が下がる）。</summary>
        public double InjuryDamageThreshold { get; set; }
        public double InjuryMaxDurabilityLossRatio { get; set; }
        public int FurnaceDurabilityLossOnDamage { get; set; }
    }

    /// <summary>レース後の反映（疲労など）。</summary>
    public sealed class AftermathBalance
    {
        public double RaceFatigue { get; set; }
        public double FatiguePerFurnaceSecond { get; set; }
        public double FatiguePerOverflowSecond { get; set; }
    }

    /// <summary>
    /// 【v1.2/Q-7/Q-36】寿命の縮み（02 §6.3, 04 §9.3, 12 lifespanLoss）。既定値は仕様の暫定値。
    /// </summary>
    public sealed class LifespanBalance
    {
        /// <summary>RiskZone（OVER FLOW）合計1秒あたりの縮み日数（端数切り上げ）。</summary>
        public double OverflowDaysPerSecond { get; set; } = 1;
        /// <summary>OVER FLOW による1レースの縮みの上限（日）。</summary>
        public int OverflowMaxDays { get; set; } = 3;
        /// <summary>大怪我（最大耐久が下がる故障）1回の縮み（日）。</summary>
        public int MajorInjury { get; set; } = 4;
        /// <summary>高疲労での調教・出走1回の縮み（日）。</summary>
        public int HighFatigue { get; set; } = 1;
        /// <summary>高疲労とみなす疲労（以上）。</summary>
        public int HighFatigueThreshold { get; set; } = 70;
        /// <summary>紅葉期に必ず残す日数（引退か続けるかを選ぶ時間）。</summary>
        public int AutumnMinDays { get; set; } = 4;
        /// <summary>縮んだ時点から必ず残す寿命（日）。</summary>
        public int MinRemainingDays { get; set; } = 4;
    }

    /// <summary>出走前の危険度表示（04 §9.2）。</summary>
    public sealed class RiskBalance
    {
        public int CautionFatigueMin { get; set; }
        public int ExtremeFactorCount { get; set; }
    }

    public sealed class LostBalance
    {
        public int CandidateCourseDangerMin { get; set; }
        public int HardGuardCourseDangerMax { get; set; }
        public int HardGuardDurabilityMin { get; set; }
        public double ChanceOnCandidate { get; set; }
        /// <summary>【Q-30】激流事故（コース上の重大事故）での Lost 確率。未設定（0以下）なら ChanceOnCandidate。</summary>
        public double ChanceOnAccident { get; set; }
        /// <summary>【Q-30】葉脈炉の重大破損・耐久0の Blow での Lost 確率。未設定（0以下）なら ChanceOnCandidate。</summary>
        public double ChanceOnFurnace { get; set; }

        /// <summary>原因ごとの Lost 確率（02 §11 のロスト割合の目標に合わせて調整する）。</summary>
        public double ChanceFor(NagaRace.Domain.Race.DamageCause cause)
        {
            double chance = cause == NagaRace.Domain.Race.DamageCause.Accident ? ChanceOnAccident
                : cause == NagaRace.Domain.Race.DamageCause.Furnace ? ChanceOnFurnace
                : 0;
            return chance > 0 ? chance : ChanceOnCandidate;
        }
    }

    /// <summary>育成「ならし」（05 §3）。</summary>
    public sealed class TrainingBalance
    {
        public int FatigueMax { get; set; }
        public int HighFatigueThreshold { get; set; }
        /// <summary>重み1.0のならし1回で上がる能力の目安。</summary>
        public double BaseGain { get; set; }
        public double[] RandomRange { get; set; }
        public Dictionary<string, double> ConditionMultiplier { get; set; } = new Dictionary<string, double>();
        public double FatiguePenaltyStart { get; set; }
        public double FatigueMultiplierAtMax { get; set; }
        /// <summary>同じならしを続けたときの倍率（1回目, 2回目, ...）。最後の値がそれ以降に使われる。</summary>
        public double[] MonotonyMultipliers { get; set; }
        /// <summary>高い能力ほど伸びにくくする指数（1 - (値/上限)^指数）。</summary>
        public double DiminishingExponent { get; set; }
        public double StatSoftCap { get; set; }
        public double InjuryChancePerRisk { get; set; }
        public double InjuryFatigueMultiplierAtMax { get; set; }
        public double InjuryDamagePerRisk { get; set; }
        public int DailyDurabilityRecovery { get; set; }
        public int DailyFatigueRecovery { get; set; }
        public double ConditionDriftChance { get; set; }
        public double HighFatigueConditionDropChance { get; set; }
        public double BodyTraitThreshold { get; set; }
    }

    /// <summary>天気（季節ごとの出現率）と水量。</summary>
    public sealed class WeatherBalance
    {
        public Dictionary<string, Dictionary<string, double>> SeasonWeights { get; set; } = new Dictionary<string, Dictionary<string, double>>();
        public Dictionary<string, double> HighWaterChance { get; set; } = new Dictionary<string, double>();
        public Dictionary<string, double> LowWaterChance { get; set; } = new Dictionary<string, double>();
        /// <summary>
        /// 【Q-27】季節ごとの予報の外れやすさ（05 §12「天気予報」）。キーは Season 名。
        /// 既定は仕様の暫定値（春・冬 10% / 夏 15% / 秋 25%）。
        /// </summary>
        public Dictionary<string, double> ForecastMissChance { get; set; } = new Dictionary<string, double>
        {
            { "Spring", 0.10 },
            { "Summer", 0.15 },
            { "Autumn", 0.25 },
            { "Winter", 0.10 },
        };
    }

    /// <summary>成長フェーズ（02 §6, 09 M6）。</summary>
    public sealed class GrowthBalance
    {
        public Dictionary<string, GrowthTypeBalance> Types { get; set; } = new Dictionary<string, GrowthTypeBalance>();
        public Dictionary<string, double> TrainingMultiplier { get; set; } = new Dictionary<string, double>();
        public Dictionary<string, double> RaceSpeedMultiplier { get; set; } = new Dictionary<string, double>();
        public Dictionary<string, double> DailyDeclineChance { get; set; } = new Dictionary<string, double>();
        public string[] DeclineStats { get; set; }
    }

    /// <summary>悪葉っぱの妨害スキル（04 §10, 02 §13）。</summary>
    public sealed class ObstructionBalance
    {
        public string[] SpeciesIds { get; set; }
        public double GlobalCooldownSeconds { get; set; }
        public double MinProgress { get; set; }
        public RamBalance Ram { get; set; } = new RamBalance();
        public MudBalance Mud { get; set; } = new MudBalance();
        public WhirlBalance Whirl { get; set; } = new WhirlBalance();
        /// <summary>【Q-15】葉力妨害は「炉冷まし」に置き換え（04 §10）。</summary>
        public FurnaceCoolBalance FurnaceCool { get; set; } = new FurnaceCoolBalance();
        /// <summary>いが落とし: 自分の後ろの水面に、栗のいがを落としていく。</summary>
        public DropBalance Drop { get; set; } = new DropBalance();
    }

    /// <summary>【Q-15】葉力の廃止に伴い、代償はクールダウンと自分のバランス悪化だけ。</summary>
    public class SkillBalance
    {
        public double CooldownSeconds { get; set; }
    }

    public sealed class RamBalance : SkillBalance
    {
        public double RangeMeters { get; set; }
        public double TargetSlowdown { get; set; }
        public double TargetStunSeconds { get; set; }
        public double SelfSlowdown { get; set; }
        public double SelfStunSeconds { get; set; }
        public double Damage { get; set; }
    }

    public sealed class MudBalance : SkillBalance
    {
        public double RangeMeters { get; set; }
        public double DurationSeconds { get; set; }
        public double SpeedPenalty { get; set; }
        public double RouteNoiseMultiplier { get; set; }
        public double ReactionAddSeconds { get; set; }
    }

    public sealed class WhirlBalance : SkillBalance
    {
        public double DurationSeconds { get; set; }
        public double ZoneBehindFrom { get; set; }
        public double ZoneBehindTo { get; set; }
        public double RoughnessAdd { get; set; }
    }

    /// <summary>炉冷まし: 炉が稼働中の相手のブーストを一時的に下げる。予算は減らさない。</summary>
    public sealed class FurnaceCoolBalance : SkillBalance
    {
        public double RangeMeters { get; set; }
        public double DurationSeconds { get; set; }
        public double BoostMultiplier { get; set; }
    }

    /// <summary>いが落とし: 後ろの相手が当たると減速・姿勢崩れ（妨害扱い。Lost しない）。</summary>
    public sealed class DropBalance : SkillBalance
    {
        /// <summary>後ろにこの距離（m）以内の相手がいるときに落とす。</summary>
        public double TriggerBehindMeters { get; set; }
        /// <summary>自分の何 m 後ろに落とすか。</summary>
        public double DropBehindMeters { get; set; }
        /// <summary>水面に残る秒数。</summary>
        public double DurationSeconds { get; set; }
        public double WidthMeters { get; set; }
        public double LengthMeters { get; set; }
        public double Slowdown { get; set; }
        public double StunSeconds { get; set; }
        public double Damage { get; set; }
    }

    /// <summary>接ぎ木（05 §7〜9）。</summary>
    public sealed class GraftingBalance
    {
        public int CandidateCount { get; set; }
        public double[] ParentWeightRange { get; set; }
        /// <summary>系統の基準値へ寄せる割合。</summary>
        public double SpeciesPull { get; set; }
        public double VarianceSd { get; set; }
        /// <summary>若葉として生まれるときの能力の割合（育成で伸ばす前提）。</summary>
        public double ChildStartRatio { get; set; }
        public double FactorInheritChancePerLevel { get; set; }
        public int MaxFactors { get; set; }
        public int FactorBonusPerLevel { get; set; }
        public double MutationChance { get; set; }
        public double GrowthTypeRandomChance { get; set; }
        public double PersonalityRandomChance { get; set; }
        public CompatibilityBalance Compatibility { get; set; } = new CompatibilityBalance();
        /// <summary>後天因子のレベル1〜3の閾値。</summary>
        public int[] AcquiredFactorThresholds { get; set; }
    }

    public sealed class CompatibilityBalance
    {
        public double Base { get; set; }
        public double DifferentLineage { get; set; }
        public double SameSpecies { get; set; }
        public double FactorOverlapPenalty { get; set; }
        /// <summary>相性100のときのばらつきの縮小率。</summary>
        public double VarianceReductionAtMax { get; set; }
    }

    public sealed class GrowthTypeBalance
    {
        /// <summary>フェーズ名 → [最小日数, 最大日数]。</summary>
        public Dictionary<string, int[]> PhaseDays { get; set; } = new Dictionary<string, int[]>();
    }

    /// <summary>【Q-33】獲得賞金による格付け（02 §2.2）と賞金の配分（12）。</summary>
    public sealed class GradeBalance
    {
        /// <summary>重賞に出られる獲得賞金の下限（コイシ）。</summary>
        public int GradedMinPrize { get; set; } = 3000;
        /// <summary>G1 に出られる獲得賞金の下限（または重賞で1勝）。</summary>
        public int G1MinPrize { get; set; } = 8000;
        /// <summary>MOST HIGHER RIVER に出られる獲得賞金の下限（または G1 で1勝）。</summary>
        public int MostHigherRiverMinPrize { get; set; } = 20000;
        /// <summary>着順ごとの賞金の割合（1着 = 1.0）。この数より下の着順は賞金なし。</summary>
        public double[] PlaceRates { get; set; } = { 1.0, 0.4, 0.25 };
        /// <summary>格のキー（Debut / Local / Graded / G1 / MostHigherRiver）→ 流れの速さの倍率（04 §2.2）。</summary>
        public Dictionary<string, double> FlowSpeedMultiplier { get; set; } = new Dictionary<string, double>();
    }

    public sealed class CalendarBalance
    {
        public int DaysPerWeek { get; set; }
        public int WeeksPerSeason { get; set; }
        public int SeasonsPerYear { get; set; }
        public int TournamentIntervalDays { get; set; }
    }
}
